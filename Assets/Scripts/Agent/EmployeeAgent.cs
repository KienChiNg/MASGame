using System.Collections.Generic;
using Unity.MLAgents;
using Unity.MLAgents.Actuators;
using Unity.MLAgents.Sensors;
using UnityEngine;

namespace MASGame
{
    /// <summary>
    /// Tác nhân học tăng cường (cấu hình 2 và 3, Mục 9.1), huấn luyện bằng MA-POCA.
    ///
    /// Quan sát (Mục 6.2, 121 chiều):
    ///   bản thân 14 | thời gian 2 | ticket hiện tại 9 | top-5 ticket 5×9 | 7 đồng đội ×7 | tổng quan bảng 2
    /// Hành động (Mục 5.4): 3 nhánh rời rạc [8 hành động, 5 chỉ số ticket i, 7 chỉ số đồng đội j].
    /// Khi <see cref="OfficeEnvironment.Comm"/> = false (cấu hình 2), các trường lấy từ blackboard
    /// (ai đã nhận ticket, ai cần hỗ trợ, ticket chờ review) bị đặt về 0 và danh sách ticket không lọc ticket đã có người nhận.
    /// </summary>
    [RequireComponent(typeof(Employee), typeof(EmployeeController))]
    public class EmployeeAgent : Agent
    {
        public const string BehaviorName = "OfficeWorker";
        public const int K = 5;
        public const int MaxMates = 7;   // tối đa 8 nhân viên mỗi văn phòng
        public const int ObsSize = 14 + 2 + 9 + K * 9 + MaxMates * 7 + 2;   // 121
        public static readonly int[] Branches = { 8, K, MaxMates };

        [Tooltip("Giây (thời gian game đã scale) giữa hai quyết định khi đứng yên")] public float decisionInterval = 1.5f;

        Employee _e;
        EmployeeController _c;
        readonly List<Ticket> _top = new List<Ticket>();
        readonly List<Employee> _mates = new List<Employee>();
        float _nextDecision;

        public static long totalDecisions;

        bool Comm => _e.env.Comm;
        float Now => _e.Clock.Now;

        public override void Initialize()
        {
            _e = GetComponent<Employee>();
            _c = GetComponent<EmployeeController>();
        }

        /// <summary>Môi trường gọi mỗi frame: xin quyết định khi đứng yên đủ lâu hoặc vừa xong việc.</summary>
        public void Tick()
        {
            if (!_e.isPresent || !_e.Clock.running || _e.env.InMeeting(_e.department)) return;
            if (_e.motor.IsMoving) return;
            if (_c.Busy && (!_c.Interruptible || Time.time < _nextDecision)) return;
            _nextDecision = Time.time + decisionInterval;
            RequestDecision();
        }

        readonly HashSet<int> _failedClaims = new HashSet<int>();   // trí nhớ cá nhân của heuristic (không phải giao tiếp)

        void Refresh()
        {
            _e.Board.GetOpenTopK(K, _top, Comm, _e.id, Now);
            _mates.Clear();
            foreach (var m in _e.env.employees)
            {
                if (m == _e || !m.gameObject.activeInHierarchy) continue;
                if (_mates.Count < MaxMates) _mates.Add(m);
            }
        }

        // ------------------------------------------------------------------ quan sát

        public override void CollectObservations(VectorSensor s)
        {
            if (_e == null) Initialize();
            Refresh();
            // Bản thân (14)
            s.AddObservation(_e.energy / 100f);
            s.AddObservation(_e.social / 100f);
            s.AddObservation(_e.stress / 100f);
            s.AddObservation(_e.mood);
            s.AddObservation(_e.skillCode / 5f);
            s.AddObservation(_e.skillDesign / 5f);
            s.AddObservation(_e.skillTest / 5f);
            for (int i = 0; i < 6; i++) s.AddObservation(_e.Has((PersonalityTrait)i) ? 1f : 0f);
            var cur = _e.CurrentTicket;
            bool has = cur != null && !cur.IsDone;
            s.AddObservation(has ? 1f : 0f);

            // Thời gian (2)
            s.AddObservation(_e.Clock.Day01);
            s.AddObservation(_e.Clock.IsOvertime ? 1f : 0f);

            // Ticket hiện tại (9)
            AddType(s, has ? cur.type : (TicketType?)null);
            s.AddObservation(has ? cur.Progress01 : 0f);
            s.AddObservation(has ? TimeLeft(cur) : 0f);
            s.AddObservation(has && Comm && cur.needsSupport ? 1f : 0f);
            s.AddObservation(has && Comm ? Mathf.Min(cur.helperIds.Count, 3) / 3f : 0f);
            s.AddObservation(has && cur.isBig ? 1f : 0f);

            // Top-K ticket (K × 9)
            for (int i = 0; i < K; i++)
            {
                var t = i < _top.Count ? _top[i] : null;
                s.AddObservation(t != null ? 1f : 0f);
                AddType(s, t?.type);
                s.AddObservation(t != null ? t.difficulty / 3f : 0f);
                s.AddObservation(t != null ? (int)t.priority / 2f : 0f);
                s.AddObservation(t != null ? TimeLeft(t) : 0f);
                s.AddObservation(t != null && t.isBig ? 1f : 0f);
            }

            // Đồng đội (MaxMates × 7)
            for (int j = 0; j < MaxMates; j++)
            {
                var m = j < _mates.Count ? _mates[j] : null;
                bool here = m != null && m.isPresent;
                s.AddObservation(here ? 1f : 0f);
                s.AddObservation(here ? Mathf.Min(1f, Vector2.Distance(m.transform.position, transform.position) / 30f) : 0f);
                s.AddObservation(here && (m.activity == Activity.Working || m.activity == Activity.Reviewing) ? 1f : 0f);
                s.AddObservation(here && (m.activity == Activity.Resting || m.activity == Activity.Socializing) ? 1f : 0f);
                var mt = here ? m.CurrentTicket : null;
                s.AddObservation(Comm && mt != null && mt.needsSupport ? 1f : 0f);
                s.AddObservation(m != null && m.id == _e.friendId ? 1f : 0f);
                s.AddObservation(m != null && m.id == _e.rivalId ? 1f : 0f);
            }

            // Tổng quan bảng (2)
            s.AddObservation(Mathf.Min(_top.Count, K) / (float)K);
            s.AddObservation(Comm && _e.Board.FindReviewable(_e.id) != null ? 1f : 0f);
        }

        void AddType(VectorSensor s, TicketType? t)
        {
            s.AddObservation(t == TicketType.Code ? 1f : 0f);
            s.AddObservation(t == TicketType.Design ? 1f : 0f);
            s.AddObservation(t == TicketType.Test ? 1f : 0f);
            s.AddObservation(t == TicketType.Client ? 1f : 0f);
        }

        float TimeLeft(Ticket t) => Mathf.Clamp((t.deadline - Now) / 4f, -1f, 1f);

        // ------------------------------------------------------------------ mặt nạ hành động

        public override void WriteDiscreteActionMask(IDiscreteActionMask mask)
        {
            var cur = _e.CurrentTicket;
            bool has = cur != null && !cur.IsDone;
            bool anyMateWork = false;
            foreach (var m in _mates) if (m.isPresent && m.CurrentTicket != null && !m.CurrentTicket.IsDone) anyMateWork = true;

            // Mỗi người giữ một ticket mỗi lúc: đang có việc dở thì không nhận việc mới / đi giúp (tránh bỏ dở ticket).
            mask.SetActionEnabled(0, (int)EmployeeAction.ClaimTicket, !has && _top.Count > 0);
            mask.SetActionEnabled(0, (int)EmployeeAction.Continue, has);
            mask.SetActionEnabled(0, (int)EmployeeAction.RequestHelp, has && !(Comm && cur.needsSupport));
            mask.SetActionEnabled(0, (int)EmployeeAction.Help, !has && (Comm ? anyMateWork : _mates.Count > 0));
            if (Comm) mask.SetActionEnabled(0, (int)EmployeeAction.Review, _e.Board.FindReviewable(_e.id) != null);

            for (int i = 1; i < K; i++) mask.SetActionEnabled(1, i, i < _top.Count);
            for (int j = 1; j < MaxMates; j++) mask.SetActionEnabled(2, j, j < _mates.Count);
        }

        // ------------------------------------------------------------------ hành động + phần thưởng cá nhân

        public override void OnActionReceived(ActionBuffers actions)
        {
            totalDecisions++;
            var d = actions.DiscreteActions;
            var a = (EmployeeAction)d[0];
            int i = d[1], j = d[2];

            ShapeRewards();

            Ticket ticket = a == EmployeeAction.ClaimTicket && i < _top.Count ? _top[i] : null;
            Employee mate = a == EmployeeAction.Help && j < _mates.Count ? _mates[j] : null;

            // Hành động trùng với việc đang làm → để yên (không ngắt).
            if (_c.Busy)
            {
                bool working = _c.CurrentAction == EmployeeAction.Continue || _c.CurrentAction == EmployeeAction.ClaimTicket ||
                               _c.CurrentAction == EmployeeAction.Help || _c.CurrentAction == EmployeeAction.RequestHelp;
                if (a == EmployeeAction.Continue && working) return;
                if (a == _c.CurrentAction && a != EmployeeAction.ClaimTicket && a != EmployeeAction.Help) return;
                if (a == EmployeeAction.ClaimTicket && ticket != null && ticket.id == _c.ActionTargetId) return;
            }
            if (a == EmployeeAction.ClaimTicket && ticket != null && ticket.id == _e.currentTicketId) a = EmployeeAction.Continue;

            if (!_c.Execute(a, ticket, mate)) AddReward(-0.02f);   // hành động vô ích
        }

        void ShapeRewards()
        {
            if (_e.stress > 80f) AddReward(-0.01f);
            if (_e.energy <= 1f) AddReward(-0.05f);
            // "Giao lưu khi đang rảnh" (Mục 6.3): rảnh = không giữ ticket VÀ trên bảng không còn ticket nào nhận được.
            // (Nếu chỉ xét "không giữ ticket", policy học được cách tán gẫu để ăn điểm thay vì làm việc – reward hacking.)
            bool idle = _e.currentTicketId < 0 && !AnyAvailableTicket();
            if (idle && _e.activity == Activity.Socializing && _e.env.NearbyCount(_e, 3f) > 0)
                AddReward(0.005f * (_e.Has(PersonalityTrait.Extrovert) ? 2f : 1f));
            if (_e.Has(PersonalityTrait.Hardworking))
            {
                if (_e.activity == Activity.Working) AddReward(0.003f);
                else if (_e.activity == Activity.Resting || _e.activity == Activity.Socializing) AddReward(-0.002f);
            }
        }

        bool AnyAvailableTicket()
        {
            foreach (var t in _e.Board.Tickets) if (_e.Board.IsAvailable(t)) return true;
            return false;
        }

        // ------------------------------------------------------------------ heuristic (dùng khi chưa có model)

        public override void Heuristic(in ActionBuffers actionsOut)
        {
            if (_e == null) Initialize();
            Refresh();
            var d = actionsOut.DiscreteActions;
            d[1] = 0; d[2] = 0;
            var cur = _e.CurrentTicket;
            bool has = cur != null && !cur.IsDone;

            // Quán tính: đang nghỉ / giải trí / review thì làm cho xong, đang làm thì làm tiếp (tránh chạy qua chạy lại).
            if (_c.Busy)
            {
                var ca = _c.CurrentAction;
                if (ca == EmployeeAction.RestKitchen || ca == EmployeeAction.Recreation || ca == EmployeeAction.Chat || ca == EmployeeAction.Review)
                { d[0] = (int)ca; return; }
                // Đang làm / đang đi nhận ticket / đang tới giúp: "Continue" được bỏ qua nên việc đang làm không bị ngắt.
                if (_e.energy >= 12f) { d[0] = (int)EmployeeAction.Continue; return; }
            }

            if (_e.energy < 25f) { d[0] = (int)EmployeeAction.RestKitchen; return; }
            if (_e.social > 85f || _e.stress > 85f) { d[0] = (int)EmployeeAction.Recreation; return; }
            if (has)
            {
                bool tight = cur.isBig || cur.deadline - Now < 1.5f;
                if (Comm && tight && !cur.needsSupport && cur.helperIds.Count == 0 && cur.Progress01 < 0.5f && cur.ownerId == _e.id)
                    d[0] = (int)EmployeeAction.RequestHelp;
                else d[0] = (int)EmployeeAction.Continue;
                return;
            }
            if (Comm)
                for (int j = 0; j < _mates.Count; j++)
                {
                    var mt = _mates[j].CurrentTicket;
                    if (_mates[j].isPresent && mt != null && mt.needsSupport) { d[0] = (int)EmployeeAction.Help; d[2] = j; return; }
                }
            if (Comm && _e.Has(PersonalityTrait.Perfectionist) && _e.Board.FindReviewable(_e.id) != null) { d[0] = (int)EmployeeAction.Review; return; }
            if (!_c.Busy && _c.LastActionFailed && _c.CurrentAction == EmployeeAction.ClaimTicket) _failedClaims.Add(_c.ActionTargetId);
            if (_failedClaims.Count > 50) _failedClaims.Clear();
            if (_top.Count > 0)
            {
                int best = -1;
                float bestS = float.MinValue;
                for (int i = 0; i < _top.Count; i++)
                {
                    var t = _top[i];
                    if (!Comm && _failedClaims.Contains(t.id)) continue;   // không thấy blackboard: tránh ticket đã giành hụt
                    float s = t.PriorityFactor * 2f + _e.Skill(t.type) - (t.deadline - Now) * 0.3f;
                    if (_e.Has(PersonalityTrait.Competitive)) s += t.difficulty * 0.5f;
                    if (t.IsClient) s += _e.Has(PersonalityTrait.Extrovert) ? 1.5f : 0.5f;   // khách không chờ lâu
                    if (s > bestS) { bestS = s; best = i; }
                }
                if (best >= 0) { d[0] = (int)EmployeeAction.ClaimTicket; d[1] = best; return; }
            }
            if (Comm && _e.Board.FindReviewable(_e.id) != null) { d[0] = (int)EmployeeAction.Review; return; }
            d[0] = Random.value < 0.5f ? (int)EmployeeAction.Chat : (int)EmployeeAction.Recreation;
        }
    }
}
