using System.Diagnostics;
using UnityEngine;

namespace MASGame
{
    /// <summary>
    /// Cấu hình 1 – FSM baseline truyền thống (Mục 9.1), tương đương "NPC kịch bản":
    ///
    ///   Rảnh ──► Nhận ticket (ticket mở lâu nhất trên bảng) ──► Làm ──► (năng lượng thấp) ──► Nghỉ ở bếp ──► Rảnh
    ///     └──► (giao lưu cao / stress cao) ──► Giải trí ──► Rảnh
    ///
    /// Không gửi/nhận yêu cầu hỗ trợ, không review, không cân nhắc kỹ năng hay đồng đội.
    /// </summary>
    [RequireComponent(typeof(Employee), typeof(EmployeeController))]
    public class FsmBrain : MonoBehaviour
    {
        public enum State { Idle, Claiming, Working, Resting, Recreation }

        public float restThreshold = 30f;
        public float socialThreshold = 80f;
        public float stressThreshold = 85f;
        public State state;

        /// <summary>Tổng thời gian ra quyết định (đo chi phí FSM, Mục 9.3).</summary>
        public static double totalDecisionMs;
        public static long totalDecisions;

        Employee _e;
        EmployeeController _c;
        static readonly Stopwatch s_sw = new Stopwatch();

        void Awake()
        {
            _e = GetComponent<Employee>();
            _c = GetComponent<EmployeeController>();
        }

        void Update()
        {
            if (!_e.isPresent || !_e.Clock.running || _c.Busy || _e.env.InMeeting(_e.department) || Time.time < _retryAt) return;
            s_sw.Restart();
            Decide();
            s_sw.Stop();
            totalDecisionMs += s_sw.Elapsed.TotalMilliseconds;
            totalDecisions++;
        }

        void Decide()
        {
            if (_e.energy < restThreshold) { Go(State.Resting, EmployeeAction.RestKitchen); return; }
            if (_e.social > socialThreshold || _e.stress > stressThreshold) { Go(State.Recreation, EmployeeAction.Recreation); return; }

            var cur = _e.CurrentTicket;
            if (cur != null && !cur.IsDone) { Go(State.Working, EmployeeAction.Continue); return; }

            // Luật kịch bản: có khách đang chờ thì ra tiếp trước; còn lại nhận ticket mở được tạo sớm nhất,
            // không quan tâm loại hay kỹ năng.
            Ticket pick = null;
            foreach (var t in _e.Board.Tickets)
            {
                if (!_e.Board.IsAvailable(t)) continue;
                if (pick == null || (t.IsClient && !pick.IsClient) ||
                    (t.IsClient == pick.IsClient && t.createdTime < pick.createdTime)) pick = t;
            }
            if (pick != null) { Go(State.Claiming, EmployeeAction.ClaimTicket, pick); return; }

            Go(State.Recreation, Random.value < 0.5f ? EmployeeAction.Chat : EmployeeAction.Recreation);
        }

        void Go(State s, EmployeeAction a, Ticket t = null)
        {
            state = s;
            if (!_c.Execute(a, t)) _retryAt = Time.time + 0.5f;
        }

        float _retryAt;
    }
}
