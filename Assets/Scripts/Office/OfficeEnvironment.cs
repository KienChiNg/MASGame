using System;
using System.Collections.Generic;
using Unity.InferenceEngine;
using Unity.MLAgents;
using Unity.MLAgents.Policies;
using UnityEngine;

namespace MASGame
{
    /// <summary>
    /// Một văn phòng hoàn chỉnh (môi trường MAS): lưới, bảng Kanban, đồng hồ, sinh ticket, sự kiện,
    /// nhân viên và bộ não của họ. Điều phối chu kỳ ngày, phần thưởng nhóm MA-POCA (Mục 6.3),
    /// hiệu ứng xã hội (Mục 5.3) và các hành động của người chơi (Mục 4.3).
    /// Nhiều văn phòng có thể chạy song song trong cùng scene (huấn luyện, benchmark).
    /// </summary>
    public class OfficeEnvironment : MonoBehaviour
    {
        [Header("Thành phần")]
        public OfficeGrid grid;
        public KanbanBoard board;
        public GameClock clock;
        public TicketSpawner spawner;
        public RandomEvents events;
        public DayLightOverlay daylight;
        public List<Employee> employees = new List<Employee>();
        public List<PurchasableSlot> shop = new List<PurchasableSlot>();
        public List<RoomOverlay> roomOverlays = new List<RoomOverlay>();
        public Vector2Int[] spawnCells = { new Vector2Int(3, 13), new Vector2Int(9, 13), new Vector2Int(14, 13), new Vector2Int(20, 13), new Vector2Int(27, 13), new Vector2Int(33, 13), new Vector2Int(24, 14), new Vector2Int(37, 14) };

        [Header("Model đã huấn luyện (MA-POCA)")]
        public ModelAsset modelFull;     // cấu hình 3
        public ModelAsset modelNoComm;   // cấu hình 2

        [Header("Cấu hình")]
        public GameMode mode = GameMode.Single;
        public AIConfig aiConfig = AIConfig.MAPOCA_Full;
        public int activeCount = 8;
        public int seed = 1;
        public bool eventsEnabled = true;

        [Header("Kinh tế / người chơi")]
        public int money = 300;
        public bool overtimeToday, leaveEarlyToday;
        bool _leftEarlyYesterday;   // về sớm hôm qua → sáng nay bớt stress nhiều hơn
        // Họp theo phòng ban (chơi đơn: cả đội là phòng 0). Mỗi phòng họp tối đa 1 lần/ngày.
        readonly float[] _meetingEnd = new float[2];
        readonly bool[] _metToday = new bool[2];

        /// <summary>Phòng ban đang họp.</summary>
        public bool InMeeting(int dept) => _metToday[dept] && clock.Now < _meetingEnd[dept];
        /// <summary>Phòng ban đã họp xong hôm nay: làm nhanh hơn tới hết ngày.</summary>
        public bool MeetingBuffOn(int dept) => _metToday[dept] && clock.Now >= _meetingEnd[dept];
        public bool MetToday(int dept) => _metToday[dept];
        public int praiseCount;   // số lần khen thành công từ đầu ván
        readonly Dictionary<int, float> _praiseCooldown = new Dictionary<int, float>();

        [Header("Theo dõi")]
        public float stressSampleSum, stressSampleTime;
        public int weekOnTime, weekOverdue, weekBugs;
        public List<DayReport> reports = new List<DayReport>();

        public bool Comm => aiConfig == AIConfig.MAPOCA_Full;
        public bool UsesML => aiConfig != AIConfig.FSM;
        public bool IsTwoPlayer => mode == GameMode.TwoPlayer;
        public bool AutoAdvance => mode == GameMode.Training || mode == GameMode.Experiment || mode == GameMode.Benchmark;
        public System.Random Rng { get; private set; } = new System.Random(1);
        public bool IsSetup { get; private set; }

        public event Action<DayReport> DayFinished;
        public event Action<string> Notice;

        SimpleMultiAgentGroup[] _groups;
        float _socialTimer;
        int _employeeIdCounter;

        [Serializable]
        public class DayReport
        {
            public int day;
            public int spawned, onTime, late, overdue, bugs, reviews, helpJoins, conflicts;
            public float satisfaction, avgStress, avgWait;
            public int dept0, dept1;
            public int clients, clientsServed, clientsLeft;
            public DayLoad load;
            public int points;
        }

        /// <summary>Ép mọi ngày về một mức khối lượng (khảo sát mù: mức Vừa); null = theo kế hoạch tuần.</summary>
        [NonSerialized] public DayLoad? forcedLoad;
        public DayLoad LoadOf(int day) => forcedLoad ?? TicketSpawner.LoadOf(day);

        // ------------------------------------------------------------------ khởi tạo

        void Awake()
        {
            board.departmentOf = id => id >= 0 && id < employees.Count ? employees[id].department : -1;
            board.TicketCompleted += OnTicketCompleted;
            board.TicketOverdue += OnTicketOverdue;
            board.ClaimConflict += OnClaimConflict;
            board.ClientLeft += OnClientLeft;
            clock.DayEnded += OnDayEnded;
            for (int i = 0; i < employees.Count; i++)
            {
                employees[i].id = i;
                employees[i].env = this;
            }
        }

        /// <summary>Cấu hình môi trường rồi bắt đầu ngày 1.</summary>
        public void Setup(GameMode m, AIConfig cfg, int count, int rngSeed, float realSecondsPerDay)
        {
            mode = m;
            aiConfig = cfg;
            activeCount = Mathf.Clamp(count, 2, employees.Count);
            seed = rngSeed;
            clock.realSecondsPerDay = realSecondsPerDay;
            Rng = new System.Random(seed);
            _lastDayEndNow = 0f;
            board.ResetAll();
            reports.Clear();
            weekOnTime = weekOverdue = weekBugs = 0;
            money = 300;
            praiseCount = 0;
            overtimeToday = leaveEarlyToday = _leftEarlyYesterday = false;
            _praiseCooldown.Clear();

            var staffRng = new System.Random(seed * 31 + 7);
            for (int i = 0; i < employees.Count; i++)
            {
                var e = employees[i];
                e.Randomize(staffRng, activeCount);
                e.department = IsTwoPlayer ? (i < activeCount / 2 ? 0 : 1) : 0;
            }
            ConfigureBrains();
            IsSetup = true;
            StartDay(1);
        }

        void ConfigureBrains()
        {
            if (UsesML && FindFirstObjectByType<MLStepper>() == null) new GameObject("MLStepper").AddComponent<MLStepper>();

            if (UsesML && _groups == null)
                _groups = new[] { new SimpleMultiAgentGroup(), new SimpleMultiAgentGroup() };

            ModelAsset model = aiConfig == AIConfig.MAPOCA_Full ? modelFull : modelNoComm;
            foreach (var e in employees)
            {
                var fsm = e.GetComponent<FsmBrain>();
                var agent = e.GetComponent<EmployeeAgent>();
                var bp = e.GetComponent<BehaviorParameters>();
                fsm.enabled = !UsesML;
                if (!UsesML) { agent.enabled = false; continue; }

                if (mode == GameMode.Training) bp.BehaviorType = BehaviorType.Default;
                else if (model != null) { bp.BehaviorType = BehaviorType.InferenceOnly; bp.Model = model; bp.InferenceDevice = InferenceDevice.Default; }
                else bp.BehaviorType = BehaviorType.HeuristicOnly;
                agent.enabled = true;
            }
            if (UsesML && mode != GameMode.Training && model == null)
                Debug.LogWarning($"[Office] Chưa có model cho cấu hình {aiConfig}: dùng heuristic thay cho policy MA-POCA.");
        }

        // ------------------------------------------------------------------ chu kỳ ngày

        public void StartDay(int day)
        {
            _metToday[0] = _metToday[1] = false;
            if (mode == GameMode.Training)
            {
                ApplyCurriculum();
                board.ResetAll();
                var r = new System.Random(Rng.Next());
                foreach (var e in employees) e.Randomize(r, activeCount);
                // Ngẫu nhiên hoá bố trí đồ đạc (Mục 6.4): mỗi món mua thêm có/không ngẫu nhiên.
                foreach (var slot in shop) { if (r.NextDouble() < 0.5) slot.Activate(grid); else slot.Deactivate(grid); }
            }
            else
            {
                board.BeginDay();
                // Deadline tính theo GIỜ LÀM VIỆC: thời gian ngoài giờ (từ lúc tan làm hôm trước tới 9:00 hôm nay)
                // không được trừ vào hạn của ticket dở dang. Nếu không, mọi ticket chuyển ngày đều trễ ngay lúc 9:00.
                float startNow = (day - 1) * 24f + clock.startHour;
                if (_lastDayEndNow > 0f && startNow > _lastDayEndNow) board.ShiftOpenTickets(startNow - _lastDayEndNow);
            }

            spawner.rng = new System.Random(seed * 7919 + day);
            spawner.loadScale = activeCount / 6f;
            clock.endHour = overtimeToday ? 20f : leaveEarlyToday ? 17f : GameClock.NormalEnd;
            stressSampleSum = stressSampleTime = 0f;

            for (int i = 0; i < employees.Count; i++)
            {
                var e = employees[i];
                bool active = i < activeCount;
                e.gameObject.SetActive(active);
                if (!active) continue;
                e.department = IsTwoPlayer ? (i < activeCount / 2 ? 0 : 1) : 0;   // nhân viên cho mượn quay về phòng cũ
                if (day > 1 && mode != GameMode.Training)
                {
                    // Nghỉ qua đêm.
                    e.energy = Mathf.Max(e.energy, 85f + (float)Rng.NextDouble() * 15f);
                    e.stress *= _leftEarlyYesterday ? 0.3f : 0.5f;
                    e.social *= 0.6f;
                }
                if (e.currentTicketId >= 0 && board.Get(e.currentTicketId) == null) e.currentTicketId = -1;
                e.controller.ReturnToOffice(spawnCells[i % spawnCells.Length]);
            }
            foreach (var p in grid.points) p.ClearAll();
            foreach (var o in roomOverlays) o.SetDark(false, grid);

            RegisterAgents();
            clock.BeginDay(day);
            // Huấn luyện: mỗi episode một mức ngẫu nhiên để policy gặp đủ ngày nhẹ lẫn ngày cao điểm.
            spawner.BeginDay(mode == GameMode.Training ? (DayLoad)Rng.Next(4) : LoadOf(day), mode == GameMode.Training || day == 1);
            if (events != null) events.BeginDay(eventsEnabled && (mode != GameMode.Training || _curEvents));
        }

        void RegisterAgents()
        {
            if (!UsesML || _groups == null) return;
            foreach (var e in employees)
            {
                if (!e.gameObject.activeSelf) continue;
                var a = e.GetComponent<EmployeeAgent>();
                var g = _groups[IsTwoPlayer ? e.department : 0];
                var other = _groups[IsTwoPlayer ? 1 - e.department : 1];
                other.UnregisterAgent(a);
                g.RegisterAgent(a);
            }
        }

        bool _curEvents = true;

        /// <summary>Tham số curriculum do mlagents-learn gửi xuống (Mục 6.4).</summary>
        void ApplyCurriculum()
        {
            var p = Academy.Instance.EnvironmentParameters;
            activeCount = Mathf.Clamp(Mathf.RoundToInt(p.GetWithDefault("employee_count", activeCount)), 2, employees.Count);
            bool allTypes = p.GetWithDefault("ticket_types", 3f) > 1.5f;
            spawner.allowDesign = allTypes;
            spawner.allowTest = allTypes;
            spawner.allowClient = allTypes;
            spawner.allowBig = p.GetWithDefault("big_tickets", 1f) > 0.5f;
            _curEvents = p.GetWithDefault("events", 1f) > 0.5f;
            aiConfig = p.GetWithDefault("comm", 1f) > 0.5f ? AIConfig.MAPOCA_Full : AIConfig.MAPOCA_NoComm;
        }

        float _lastDayEndNow;

        void OnDayEnded(int day)
        {
            _lastDayEndNow = clock.Now;
            foreach (var e in employees) if (e.gameObject.activeSelf) e.controller.Interrupt();
            if (events != null) events.EndDay();

            int bugs = board.CountBugsAtDayEnd();
            // Khách huỷ ticket đã trễ (lúc huấn luyện bảng được xoá mỗi ngày, nên điều này cũng giữ phân phối giống nhau).
            if (mode != GameMode.Training)
            {
                board.CancelOverdue();
                foreach (var e in employees) if (e.currentTicketId >= 0 && board.Get(e.currentTicketId) == null) e.currentTicketId = -1;
            }
            var s = board.stats;
            float sat = Mathf.Clamp01(s.completedOnTime / (float)Mathf.Max(1, s.completedOnTime + s.overdue) - 0.1f * bugs);
            GroupReward(-0.3f * bugs, -1);
            GroupReward(2f * sat, -1);

            var rep = new DayReport
            {
                day = day, spawned = s.spawned, onTime = s.completedOnTime, late = s.completedLate, overdue = s.overdue,
                bugs = bugs, reviews = s.reviews, helpJoins = s.helpJoins, conflicts = s.claimConflicts,
                satisfaction = sat, avgStress = stressSampleTime > 0f ? stressSampleSum / stressSampleTime : 0f, avgWait = s.AvgWait,
                dept0 = board.DeptScore(0), dept1 = board.DeptScore(1),
                clients = s.clients, clientsServed = s.clientsServed, clientsLeft = s.clientsLeft,
                load = spawner.Load, points = s.points,
            };
            reports.Add(rep);
            weekOnTime += s.completedOnTime;
            weekOverdue += s.overdue;
            weekBugs += bugs;

            GetComponent<MetricsRecorder>()?.RecordDay(rep);

            if (UsesML && _groups != null) foreach (var g in _groups) g.EndGroupEpisode();
            _leftEarlyYesterday = leaveEarlyToday;
            overtimeToday = leaveEarlyToday = false;
            DayFinished?.Invoke(rep);

            if (mode == GameMode.Training) StartDay(day + 1);
        }

        public bool WeekOver => clock.day >= clock.daysPerWeek && !clock.running;

        /// <summary>
        /// Điểm tuần 0–1: tỉ lệ việc đúng hạn, mỗi lỗi khách phát hiện tính như thêm một việc trễ.
        /// (Trước đây mỗi lỗi trừ thẳng 3 điểm %: tuần nào cũng có 7–10 lỗi nên 68% đúng hạn vẫn 0 sao.)
        /// </summary>
        public float WeekScore => weekOnTime / (float)Mathf.Max(1, weekOnTime + weekOverdue + weekBugs);

        /// <summary>Đánh giá cuối tuần của khách hàng (Mục 3): 0 = mất hợp đồng, 1-3 sao.</summary>
        public int WeekStars()
        {
            float ratio = WeekScore;
            return ratio >= 0.8f ? 3 : ratio >= 0.65f ? 2 : ratio >= 0.5f ? 1 : 0;
        }

        // ------------------------------------------------------------------ phần thưởng nhóm (MA-POCA)

        void GroupReward(float r, int dept)
        {
            if (!UsesML || _groups == null || r == 0f) return;
            if (dept < 0 || !IsTwoPlayer) { _groups[0].AddGroupReward(r); if (IsTwoPlayer) _groups[1].AddGroupReward(r); }
            else _groups[dept].AddGroupReward(r);
        }

        EmployeeAgent AgentOf(int id) => id >= 0 && id < employees.Count ? employees[id].GetComponent<EmployeeAgent>() : null;

        void OnTicketCompleted(Ticket t)
        {
            int dept = t.ownerId >= 0 ? employees[t.ownerId].department : -1;
            GroupReward(t.CompletedOnTime ? 1f * t.PriorityFactor : 0.2f, dept);
            if (!AutoAdvance) money += (t.CompletedOnTime ? 50 : 20) * t.difficulty * (t.IsClient ? 2 : 1);   // khách trả nhiều

            if (!UsesML) return;
            foreach (var h in t.helperIds)
            {
                var a = AgentOf(h);
                if (a != null && a.enabled) a.AddReward(0.2f * (employees[h].Has(PersonalityTrait.Helpful) ? 1.5f : 1f));
            }
            var owner = AgentOf(t.ownerId);
            if (owner != null && owner.enabled && t.difficulty == 3 && t.helperIds.Count == 0 && employees[t.ownerId].Has(PersonalityTrait.Competitive))
                owner.AddReward(0.1f);
        }

        /// <summary>
        /// Phần thưởng dày (dense shaping) cho mỗi điểm công việc: giúp agent sớm biết làm việc là tốt,
        /// thay vì chỉ nhận thưởng khi ticket xong nhiều giờ game sau. Việc cho ticket đã trễ được thưởng ít hơn.
        /// Ticket ~20 điểm → tổng ~+0,06, nhỏ so với +1 khi hoàn thành đúng hạn.
        /// </summary>
        public void OnWorkProgress(Employee e, Ticket t, float work)
        {
            if (!UsesML) return;
            var a = e.GetComponent<EmployeeAgent>();
            if (a == null || !a.enabled) return;
            a.AddReward(0.003f * work * (clock.Now > t.deadline ? 0.3f : 1f) * t.PriorityFactor);
        }

        /// <summary>Khách bỏ về: người đang tiếp trở lại rảnh để nhận việc khác.</summary>
        void OnClientLeft(Ticket t)
        {
            foreach (var e in employees) if (e.currentTicketId == t.id) e.currentTicketId = -1;
            if (!AutoAdvance) Notice?.Invoke("Khách chờ lâu quá nên đã bỏ về!");
        }

        void OnTicketOverdue(Ticket t) => GroupReward(-1f, t.ownerId >= 0 ? employees[t.ownerId].department : -1);

        void OnClaimConflict(Ticket t, int employeeId)
        {
            var a = AgentOf(employeeId);
            if (a != null && a.enabled) a.AddReward(-0.1f);
        }

        // ------------------------------------------------------------------ mô phỏng xã hội

        void Update()
        {
            if (!IsSetup || !clock.running) return;
            board.Tick(clock.Now);

            float dh = Time.deltaTime * clock.GameHoursPerSecond;
            int present = 0;
            float stressSum = 0f;
            foreach (var e in employees)
            {
                if (!e.gameObject.activeSelf || !e.isPresent) continue;
                present++;
                stressSum += e.stress;
            }
            if (present > 0) { stressSampleSum += stressSum / present * dh; stressSampleTime += dh; }


            _socialTimer -= Time.deltaTime;
            if (_socialTimer <= 0f)
            {
                float hours = (0.25f - _socialTimer) * clock.GameHoursPerSecond;
                _socialTimer = 0.25f;
                ApplySocialEffects(hours);
            }

            if (UsesML)
                foreach (var e in employees)
                    if (e.gameObject.activeSelf) e.GetComponent<EmployeeAgent>().Tick();
        }

        /// <summary>Mục 5.3: bạn thân / đối thủ ngồi gần, stress lan truyền.</summary>
        void ApplySocialEffects(float hours)
        {
            foreach (var e in employees)
            {
                if (!e.gameObject.activeSelf || !e.isPresent) continue;
                float speed = MeetingBuffOn(e.department) ? MeetingBuff : 1f;
                foreach (var o in employees)
                {
                    if (o == e || !o.gameObject.activeSelf || !o.isPresent) continue;
                    float d = Vector2.Distance(o.transform.position, e.transform.position);
                    if (d > 3f) continue;
                    if (o.stress > 70f) e.stress += 3f * hours;                         // stress lan truyền
                    bool bothWork = o.activity == Activity.Working && e.activity == Activity.Working;
                    if (o.id == e.friendId && (bothWork || e.activity == Activity.Socializing)) e.moodBonus = Mathf.Min(0.5f, e.moodBonus + 0.1f * hours);
                    if (o.id == e.rivalId && bothWork) { speed += 0.1f; e.stress += 2f * hours; } // đối thủ: nhanh hơn nhưng căng hơn
                }
                e.stress = Mathf.Clamp(e.stress, 0f, 100f);
                e.speedMultiplier = speed;
            }
        }

        public int NearbyCount(Employee e, float radius)
        {
            int n = 0;
            foreach (var o in employees)
                if (o != e && o.gameObject.activeSelf && o.isPresent && Vector2.Distance(o.transform.position, e.transform.position) <= radius) n++;
            return n;
        }

        // ------------------------------------------------------------------ hành động người chơi (Mục 4.3)

        public void CyclePriority(Ticket t)
        {
            if (t == null || t.IsDone) return;
            t.priority = (TicketPriority)(((int)t.priority + 1) % 3);
        }

        public bool CanPraise(Employee e) =>
            e != null && e.isPresent && !(_praiseCooldown.TryGetValue(e.id, out var until) && clock.Now < until);

        public bool Praise(Employee e)
        {
            if (e == null || !e.isPresent) return false;
            if (_praiseCooldown.TryGetValue(e.id, out var until) && clock.Now < until) { Notice?.Invoke($"Vừa khen {e.displayName} rồi, đợi một lúc nữa."); return false; }
            _praiseCooldown[e.id] = clock.Now + 1f;
            praiseCount++;
            e.moodBonus = Mathf.Min(0.8f, e.moodBonus + 0.4f);
            e.stress = Mathf.Max(0f, e.stress - 15f);
            e.energy = Mathf.Min(100f, e.energy + 10f);
            if (e.icon) e.icon.Show("heart", 2f);
            board.Post(e.id, "Cảm ơn sếp!", clock.Now);
            if (e.rivalId >= 0 && e.rivalId < employees.Count)
            {
                var r = employees[e.rivalId];
                if (r.gameObject.activeSelf && r.isPresent)
                {
                    r.stress = Mathf.Min(100f, r.stress + 10f);
                    r.moodBonus -= 0.2f;
                    if (r.icon) r.icon.Show("storm", 2f);
                    board.Post(r.id, $"Sao lại khen {e.displayName}...", clock.Now);
                }
            }
            return true;
        }

        /// <summary>
        /// Họp làm cả đội mất khoảng 1 giờ làm việc (đi lại, họp, quay về bàn), nên phải cho lại nhiều hơn thế thì mới đáng gọi.
        /// Mức cũ (10% trong 2 giờ) khiến gọi họp luôn lỗ: đo trên 16 tuần, họp mỗi ngày giảm 4 điểm % đúng hạn.
        /// </summary>
        public const float MeetingBuff = 1.5f;

        /// <summary>Gọi họp: tất cả (hoặc một phòng ban) về phòng họp 0.4 giờ, sau đó làm nhanh hơn tới hết ngày. Mỗi ngày 1 lần.</summary>
        public bool CallMeeting(int dept = -1)
        {
            if (!clock.running) return false;
            int d = Mathf.Max(0, dept);
            if (_metToday[d]) { Notice?.Invoke("Hôm nay đã họp rồi. Mỗi ngày chỉ họp 1 lần."); return false; }
            _metToday[d] = true;
            _meetingEnd[d] = clock.Now + 0.4f;
            foreach (var e in employees)
                if (e.gameObject.activeSelf && e.isPresent && (dept < 0 || e.department == dept)) e.controller.AttendMeeting(_meetingEnd[d]);
            board.Post(-1, "Trưởng nhóm gọi họp nhanh", clock.Now);
            return true;
        }

        public void SetOvertime(bool on)
        {
            overtimeToday = on;
            if (on) leaveEarlyToday = false;
            ApplyEndHour();
        }

        public void SetLeaveEarly(bool on)
        {
            leaveEarlyToday = on;
            if (on) overtimeToday = false;
            ApplyEndHour();
        }

        void ApplyEndHour()
        {
            float end = overtimeToday ? 20f : leaveEarlyToday ? 17f : GameClock.NormalEnd;
            if (clock.running) clock.endHour = Mathf.Max(end, clock.Hour + 0.01f);
        }

        public bool Buy(PurchasableSlot slot)
        {
            if (slot == null || slot.purchased) return false;
            if (money < slot.price) { Notice?.Invoke($"Không đủ tiền mua {slot.displayName} (${slot.price})."); return false; }
            money -= slot.price;
            slot.Activate(grid);
            Notice?.Invoke($"Đã mua {slot.displayName}.");
            return true;
        }

        /// <summary>2 người chơi: cho phòng ban kia mượn một nhân viên đến hết ngày.</summary>
        public Employee Lend(int fromDept)
        {
            Employee pick = null;
            foreach (var e in employees)
                if (e.gameObject.activeSelf && e.isPresent && e.department == fromDept && e.currentTicketId < 0) { pick = e; break; }
            if (pick == null)
                foreach (var e in employees)
                    if (e.gameObject.activeSelf && e.isPresent && e.department == fromDept) { pick = e; break; }
            if (pick == null) return null;
            int count = 0;
            foreach (var e in employees) if (e.gameObject.activeSelf && e.department == fromDept) count++;
            if (count <= 1) { Notice?.Invoke("Phòng ban chỉ còn 1 người, không thể cho mượn."); return null; }
            pick.department = 1 - fromDept;
            RegisterAgents();
            board.Post(pick.id, $"Tôi sang hỗ trợ phòng ban {(pick.department == 0 ? "Xanh" : "Cam")}", clock.Now);
            return pick;
        }

        public void RaiseNotice(string msg) => Notice?.Invoke(msg);

#if MASGAME_SELFTEST
        /// <summary>Hai góc văn phòng trên màn hình (bài test kiểm tra không bị giao diện che).</summary>
        public Vector2[] OfficeCornersOnScreen()
        {
            var cam = Camera.main;
            Vector2 o = transform.position;
            return new Vector2[] { cam.WorldToScreenPoint(o), cam.WorldToScreenPoint(o + new Vector2(grid.width, grid.height)) };
        }
#endif
    }
}
