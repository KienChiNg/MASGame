using System;
using System.Collections.Generic;
using Unity.InferenceEngine;
using Unity.MLAgents;
using Unity.MLAgents.Policies;
using UnityEngine;

namespace MASGame.Heist
{
    /// <summary>
    /// Một màn đột nhập: bản đồ văn phòng ban đêm, 4 bảo vệ, 1 kẻ đột nhập, 3 tập tài liệu, 2 lối ra.
    /// Mọi thứ bước trong FixedUpdate với dt cố định để chơi, huấn luyện và thử nghiệm cho cùng kết quả.
    /// </summary>
    public class HeistEnv : MonoBehaviour
    {
        public const int DocsNeeded = 3;
        public const float DecisionInterval = 0.5f;

        [Header("Tham chiếu (tạo bởi HeistBuilder)")]
        public OfficeGrid grid;
        public Thief thief;
        public List<Guard> guards = new List<Guard>();
        public ModelAsset modelFull, modelNoComm;
        [Tooltip("Checkpoint để chọn model (dòng lệnh -sweep k)")] public ModelAsset[] sweep;
        public SpriteRenderer night;
        public SpriteRenderer[] docMarks = new SpriteRenderer[DocsNeeded];
        public SpriteRenderer[] exitMarks = new SpriteRenderer[2];

        [Header("Trạng thái")]
        public HeistMode mode;
        public GuardBrain brain = GuardBrain.Full;
        public bool visual = true;
        public float timeLimit = 240f;
        public HeistOutcome outcome;
        public bool running;

        public class Doc { public Vector2Int cell; public Vector2 pos; public bool taken; public int room; }

        public readonly List<Doc> docs = new List<Doc>();
        public readonly Vector2Int[] exits = new Vector2Int[2];
        public readonly HeistBlackboard board = new HeistBlackboard();
        public System.Random rng = new System.Random(1);

        public float T { get; private set; }
        public bool Comm => brain == GuardBrain.Full;
        public bool UsesML => brain != GuardBrain.FSM;
        public int Taken { get; private set; }
        public int Episode { get; private set; }

        /// <summary>Sự kiện cho HUD: (thời điểm, nội dung).</summary>
        public event Action<string> OnMessage;
        public event Action<HeistOutcome> OnEnd;

        // Thống kê của lượt (thử nghiệm).
        public float firstSpotT = -1f, caughtT = -1f;
        public int spotCount, exitBlocks;

        public static bool Trace = GameSettings.HasArg("-trace");
        SimpleMultiAgentGroup _group;
        float _lastSpotMsg = -99f, _lastSpotReward = -99f;
        float _nextDecision;
        int _seed;

        // ------------------------------------------------------------------ thiết lập

        public void Setup(HeistMode m, GuardBrain b, int seed, bool human)
        {
            mode = m;
            brain = b;
            _seed = seed;
            visual = m == HeistMode.Play;
            timeLimit = m == HeistMode.Train ? 150f : 240f;
            rng = new System.Random(seed);
            thief.env = this;
            thief.human = human;
            if (thief.mover == null) thief.mover = new Mover(grid, thief.transform);
            if (thief.bot == null) thief.bot = new ThiefBot(this, thief);
            foreach (var g in guards)
            {
                g.env = this;
                if (g.mover == null) g.mover = new Mover(grid, g.transform);
            }
            if (night) night.enabled = visual;
            foreach (var g in guards) if (g.cone) g.cone.gameObject.SetActive(visual);
            ConfigureBrains();
            ResetEpisode();
        }

        void ConfigureBrains()
        {
            if (UsesML && FindFirstObjectByType<MLStepper>() == null) new GameObject("MLStepper").AddComponent<MLStepper>();
            if (UsesML && _group == null) _group = new SimpleMultiAgentGroup();
            var model = brain == GuardBrain.Full ? modelFull : modelNoComm;
            int k = int.Parse(GameSettings.Arg("-sweep", "-1"));
            if (k >= 0 && sweep != null && k < sweep.Length) model = sweep[k];
            foreach (var g in guards)
            {
                var a = g.agent;
                if (a == null) continue;
                if (!UsesML) { if (_group != null) _group.UnregisterAgent(a); a.enabled = false; continue; }
                var bp = a.GetComponent<BehaviorParameters>();
                if (mode == HeistMode.Train) bp.BehaviorType = BehaviorType.Default;
                else if (model != null) { bp.BehaviorType = BehaviorType.InferenceOnly; bp.Model = model; bp.InferenceDevice = InferenceDevice.Default; }
                else bp.BehaviorType = BehaviorType.HeuristicOnly;
                a.enabled = true;
            }
            if (UsesML && mode != HeistMode.Train && model == null)
                Debug.LogWarning($"[Heist] Chưa có model cho {brain}: bảo vệ dùng heuristic.");
        }

        public void ResetEpisode()
        {
            Episode++;
            if (mode == HeistMode.Train)
            {
                var p = Academy.Instance.EnvironmentParameters;
                brain = p.GetWithDefault("comm", 1f) > 0.5f ? GuardBrain.Full : GuardBrain.NoComm;
                timeLimit = p.GetWithDefault("time_limit", 150f);
            }
            T = 0f;
            Taken = 0;
            outcome = HeistOutcome.None;
            firstSpotT = caughtT = -1f;
            spotCount = exitBlocks = 0;
            _lastSpotMsg = _lastSpotReward = -99f;
            board.Clear();
            _nextDecision = 0f;

            // Lối ra: cửa sau ở bếp và cửa chính ở sảnh (hàng sàn cuối, sát tường ngoài).
            exits[0] = HeistGeo.NearestWalkable(grid, new Vector2Int(4 + rng.Next(3), 25));
            exits[1] = HeistGeo.NearestWalkable(grid, new Vector2Int(34 + rng.Next(3), 25));

            // Tài liệu: 3 phòng khác nhau (không ở bếp, sảnh, hành lang), mỗi tập ở một điểm tương tác ngẫu nhiên.
            docs.Clear();
            var rooms = new List<int>();
            for (int i = 0; i < HeistGeo.RoomCount; i++)
            {
                var z = OfficeLayout.Rooms[i].zone;
                if (z != ZoneType.Kitchen && z != ZoneType.Lobby && z != ZoneType.Hallway) rooms.Add(i);
            }
            Shuffle(rooms);
            for (int k = 0; k < DocsNeeded; k++)
            {
                int room = rooms[k];
                var cell = DocCellIn(room);
                docs.Add(new Doc { cell = cell, pos = grid.CellCenter(cell), room = room });
            }

            int start = rng.Next(2);
            thief.ResetFor(exits[start]);
            var tp = grid.CellCenter(exits[start]);
            for (int i = 0; i < guards.Count; i++)
            {
                Vector2Int c = exits[start];
                for (int tries = 0; tries < 40; tries++)
                {
                    c = RandomCellIn(rng.Next(HeistGeo.RoomCount));
                    if ((grid.CellCenter(c) - tp).magnitude > 12f) break;
                }
                guards[i].id = i;
                guards[i].ResetFor(c, rng);
                guards[i].Execute(rng.Next(HeistGeo.RoomCount));
            }
            if (UsesML) foreach (var g in guards) if (g.agent && g.agent.enabled) _group.RegisterAgent(g.agent);
            RefreshMarks();
            running = true;
        }

        Vector2Int DocCellIn(int room)
        {
            var zone = OfficeLayout.Rooms[room].zone;
            var pts = new List<InteractionPoint>();
            foreach (var p in grid.points) if (p.zone == zone && grid.IsWalkable(p.cell)) pts.Add(p);
            if (pts.Count > 0) return pts[rng.Next(pts.Count)].cell;
            return RandomCellIn(room);
        }

        public Vector2Int RandomCellIn(int room)
        {
            var r = OfficeLayout.Rooms[room].rect;
            for (int i = 0; i < 40; i++)
            {
                var c = new Vector2Int(r.x + rng.Next(r.width), r.y + rng.Next(r.height));
                if (grid.IsWalkable(c)) return c;
            }
            return HeistGeo.NearestWalkable(grid, new Vector2Int(r.x + r.width / 2, r.y + r.height / 2));
        }

        void Shuffle<TItem>(List<TItem> l)
        {
            for (int i = l.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); (l[i], l[j]) = (l[j], l[i]); }
        }

        // ------------------------------------------------------------------ vòng lặp

        void FixedUpdate()
        {
            if (!running) return;
            float dt = Time.fixedDeltaTime;
            T += dt;

            if (T >= _nextDecision)
            {
                _nextDecision = T + DecisionInterval;
                foreach (var g in guards)
                {
                    if (!g.NeedsDecision()) continue;
                    g.MarkDecided();
                    if (UsesML && g.agent != null && g.agent.enabled) g.agent.RequestDecision();
                    else g.Execute(g.Decide());
                }
            }

            if (Trace && T % 0.5f < dt)
            {
                var sb = new System.Text.StringBuilder();
                sb.Append($"[T] {T:F1} thief {thief.Pos.x:F1},{thief.Pos.y:F1} {thief.bot.State} c{thief.carried} |");
                foreach (var g in guards) sb.Append($" G{g.id} {g.Pos.x:F1},{g.Pos.y:F1} a{g.action} m{g.meter:F2}{(g.sees ? " SEES" : "")} d{(g.Pos - thief.Pos).magnitude:F1} |");
                Debug.Log(sb.ToString());
            }
            thief.Tick(dt);
            foreach (var g in guards) g.Tick(dt);
            foreach (var g in guards) g.Perceive(dt, thief);

            // Nhặt tài liệu.
            foreach (var d in docs)
            {
                if (d.taken || (d.pos - thief.Pos).magnitude > 0.8f) continue;
                d.taken = true;
                Taken++;
                thief.carried++;
                MakeNoise(d.pos, 2.5f);
                if (mode == HeistMode.Train) _group.AddGroupReward(-0.25f);
                Say($"Kẻ đột nhập lấy được tài liệu {Taken}/{DocsNeeded}");
                RefreshMarks();
            }

            // Bị bắt / thoát / hết giờ.
            foreach (var g in guards)
                if ((g.Pos - thief.Pos).magnitude < Guard.CatchDist) { End(HeistOutcome.Caught, g); return; }
            if (thief.carried >= DocsNeeded)
                foreach (var e in exits)
                    if ((grid.CellCenter(e) - thief.Pos).magnitude < 0.9f) { End(HeistOutcome.Escaped, null); return; }
            if (T >= timeLimit) End(HeistOutcome.TimeUp, null);
        }

        void LateUpdate()
        {
            if (!visual) return;
            foreach (var g in guards)
            {
                if (g.mark == null) continue;
                bool alert = g.sees || (T - g.seenT < 3f);
                bool sus = !alert && (g.meter > 0.05f || T - g.heardT < 3f || (Comm && T - board.t < 3f));
                g.mark.enabled = alert || sus;
                g.mark.sprite = alert ? alertIcon : questionIcon;
            }
            if (docMarks != null)
                for (int i = 0; i < docMarks.Length && i < docs.Count; i++)
                    if (docMarks[i]) { docMarks[i].transform.position = docs[i].pos + new Vector2(0f, 0.7f + Mathf.Sin(Time.time * 3f + i) * 0.1f); docMarks[i].transform.localScale = Vector3.one * 1.4f; }
        }

        public Sprite alertIcon, questionIcon;

        void RefreshMarks()
        {
            if (docMarks != null)
                for (int i = 0; i < docMarks.Length; i++)
                    if (docMarks[i]) docMarks[i].enabled = visual && i < docs.Count && !docs[i].taken;
            for (int i = 0; i < exitMarks.Length; i++)
            {
                if (!exitMarks[i]) continue;
                exitMarks[i].enabled = visual;
                exitMarks[i].transform.position = grid.CellCenter(exits[i]) + new Vector2(-1f, -0.5f);   // sprite 1 điểm ảnh, neo góc dưới-trái
                exitMarks[i].color = thief.carried >= DocsNeeded ? new Color(0.3f, 1f, 0.5f, 0.95f) : new Color(0.3f, 1f, 0.5f, 0.45f);
            }
        }

        void End(HeistOutcome o, Guard by)
        {
            outcome = o;
            running = false;
            if (o == HeistOutcome.Caught) caughtT = T;
            if (mode == HeistMode.Train)
            {
                float r = o == HeistOutcome.Caught ? 1f + 0.5f * (1f - T / timeLimit) : o == HeistOutcome.Escaped ? -1f : 0f;   // hết giờ không thưởng: phải bắt mới có điểm
                _group.AddGroupReward(r);
                if (o == HeistOutcome.TimeUp) _group.GroupEpisodeInterrupted();
                else _group.EndGroupEpisode();
                ResetEpisode();
                return;
            }
            if (UsesML && _group != null) _group.GroupEpisodeInterrupted();
            Say(o == HeistOutcome.Caught ? $"Bảo vệ {by.id + 1} đã bắt được kẻ đột nhập!" :
                o == HeistOutcome.Escaped ? "Kẻ đột nhập đã thoát ra ngoài!" : "Trời sáng: hết giờ.");
            foreach (var g in guards) { g.mover.Stop(); }
            OnEnd?.Invoke(o);
        }

        // ------------------------------------------------------------------ cảm nhận

        public void OnSpotted(Guard g)
        {
            spotCount++;
            if (firstSpotT < 0f) firstSpotT = T;
            if (mode == HeistMode.Train && T - _lastSpotReward > 5f) { _lastSpotReward = T; _group.AddGroupReward(0.05f); }
            if (T - _lastSpotMsg < 4f) return;
            _lastSpotMsg = T;
            Say(Comm ? $"Bảo vệ {g.id + 1} (bộ đàm): thấy kẻ lạ ở {RoomName(thief.Pos)}!" : $"Bảo vệ {g.id + 1}: thấy kẻ lạ ở {RoomName(thief.Pos)}!");
        }

        public void MakeNoise(Vector2 p, float radius)
        {
            foreach (var g in guards)
            {
                float d = (g.Pos - p).magnitude;
                float r = HeistGeo.LineOfSight(grid, g.Pos, p) ? radius : radius * 0.6f;   // tường làm tiếng nhỏ đi
                if (d <= r && T - g.heardT > 1f) g.Hear(p);
            }
        }

        /// <summary>Có bảo vệ nào đang nhìn điểm này không.</summary>
        public bool Watched(Vector2 p, float margin)
        {
            foreach (var g in guards) if (g.Watches(p, margin)) return true;
            return false;
        }

        /// <summary>Kẻ đột nhập đang bị truy đuổi: có bảo vệ thấy, hoặc vừa thấy và còn ở gần.</summary>
        public bool ThiefHunted
        {
            get
            {
                foreach (var g in guards)
                    if (g.sees || (T - g.seenT < 2.5f && (g.Pos - thief.Pos).magnitude < 9f)) return true;
                return false;
            }
        }

        public string RoomName(Vector2 p)
        {
            int r = HeistGeo.RoomOf(grid.ZoneAt(grid.WorldToCell(p)));
            return r >= 0 ? OfficeLayout.Rooms[r].name.ToLowerInvariant() : "cửa phòng";
        }

        void Say(string s) { if (visual) OnMessage?.Invoke(s); }

        /// <summary>Mức báo động của người chơi: 0 an toàn, 1 bị nghi ngờ, 2 bị phát hiện.</summary>
        public int Alert
        {
            get
            {
                int a = 0;
                foreach (var g in guards)
                {
                    if (g.sees || T - g.seenT < 2f) return 2;
                    if (g.meter > 0.05f) a = 1;
                }
                return a;
            }
        }

        public float MaxMeter
        {
            get { float m = 0f; foreach (var g in guards) m = Mathf.Max(m, g.meter); return m; }
        }
    }
}
