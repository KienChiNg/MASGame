using System.Collections;
using UnityEngine;

namespace MASGame
{
    /// <summary>Tập hành động cấp cao rời rạc (Mục 5.4).</summary>
    public enum EmployeeAction
    {
        ClaimTicket = 0,    // nhận ticket i từ Kanban (rồi về bàn làm)
        Continue = 1,       // tiếp tục làm ticket hiện tại
        RequestHelp = 2,    // đăng yêu cầu hỗ trợ lên blackboard
        Help = 3,           // hỗ trợ đồng đội j
        Review = 4,         // review ticket đã xong
        RestKitchen = 5,    // nghỉ ở bếp
        Recreation = 6,     // nghỉ / chơi ở phòng giải trí
        Chat = 7,           // trò chuyện với đồng nghiệp
    }

    /// <summary>
    /// Thực thi hành động cấp cao: tìm điểm tương tác, đi tới bằng A* (qua <see cref="EmployeeMotor"/>),
    /// làm việc/nghỉ trong một khoảng giờ game rồi trả quyền quyết định cho bộ não.
    /// FSM (cấu hình 1) và MA-POCA (cấu hình 2, 3) dùng chung lớp này nên chỉ khác nhau ở phần ra quyết định.
    /// </summary>
    [RequireComponent(typeof(Employee))]
    public class EmployeeController : MonoBehaviour
    {
        [Tooltip("Mỗi lần Continue làm tối đa bao nhiêu giờ game trước khi hỏi lại bộ não")] public float workChunkHours = 0.75f;
        public float restHours = 0.45f;
        public float funHours = 0.5f;
        public float chatHours = 0.3f;
        public float reviewHours = 0.25f;

        Employee _e;
        Coroutine _routine;

        public bool Busy { get; private set; }
        /// <summary>
        /// Bộ não chỉ được ngắt khi đang ngồi làm việc (để xin hỗ trợ / đi nghỉ) hoặc đang nghỉ.
        /// Các bước ngắn như đi nhận ticket, tới giúp, review không được ngắt giữa chừng: nếu không,
        /// agent tự huỷ việc nhận ticket khi đứng ở bảng và học rằng "nhận ticket không bao giờ thành công".
        /// </summary>
        public bool Interruptible { get; private set; } = true;
        public EmployeeAction CurrentAction { get; private set; } = EmployeeAction.Continue;
        public bool HasAction => Busy;
        /// <summary>Hành động vừa kết thúc có thất bại không (để agent bị phạt nhẹ vì hành động vô ích).</summary>
        public bool LastActionFailed { get; private set; }
        public int ActionTargetId { get; private set; } = -1;

        Employee E => _e ? _e : (_e = GetComponent<Employee>());
        float HoursPerSecond => E.Clock.running ? E.Clock.GameHoursPerSecond : 0f;
        float Now => E.Clock.Now;

        static readonly InteractionType[] FunSpots =
            { InteractionType.Sofa, InteractionType.Arcade, InteractionType.PingPong, InteractionType.Beanbag };
        static readonly InteractionType[] ChatSpots =
            { InteractionType.Wander, InteractionType.KitchenSeat, InteractionType.WaterCooler };

        // ------------------------------------------------------------------ API cho bộ não

        /// <summary>Bắt đầu một hành động (ngắt hành động cũ). Trả về false nếu hành động không hợp lệ ngay lúc này.</summary>
        public bool Execute(EmployeeAction a, Ticket ticket = null, Employee mate = null)
        {
            if (!E.isPresent) return false;
            IEnumerator r = null;
            int target = -1;
            switch (a)
            {
                case EmployeeAction.ClaimTicket:
                    if (ticket == null || ticket.IsDone) return Fail();
                    r = ClaimRoutine(ticket); target = ticket.id; break;
                case EmployeeAction.Continue:
                    var cur = E.CurrentTicket;
                    if (cur == null || cur.IsDone) return Fail();
                    r = WorkRoutine(); target = cur.id; break;
                case EmployeeAction.RequestHelp:
                    if (!E.Board.RequestHelp(E.CurrentTicket, E.id, Now)) return Fail();
                    r = RaiseHandThenWork(); target = E.currentTicketId; break;
                case EmployeeAction.Help:
                    var t = mate != null ? mate.CurrentTicket : null;
                    if (mate == null || mate == E || !mate.isPresent || t == null || t.IsDone) return Fail();
                    r = HelpRoutine(t, mate); target = t.id; break;
                case EmployeeAction.Review:
                    var rv = E.Board.FindReviewable(E.id);
                    if (rv == null) return Fail();
                    r = ReviewRoutine(rv); target = rv.id; break;
                case EmployeeAction.RestKitchen: r = RestRoutine(); break;
                case EmployeeAction.Recreation: r = StayRoutine(FunSpots, funHours, Activity.Socializing, "music"); break;
                case EmployeeAction.Chat: r = StayRoutine(ChatSpots, chatHours, Activity.Socializing, "chat"); break;
            }
            Begin(a, r, target);
            return true;
        }

        /// <summary>Ngắt mọi việc đang làm (sự kiện, hết ngày, đổi bộ não).</summary>
        public void Interrupt()
        {
            // Đổi ý giữa đường: trả lại chỗ đã giữ trên blackboard để người khác nhận được ngay.
            if (Busy && CurrentAction == EmployeeAction.ClaimTicket)
            {
                var t = E.Board.Get(ActionTargetId);
                if (t != null && t.reservedBy == E.id && !t.IsClaimed) t.reservedBy = -1;
            }
            if (_routine != null) StopCoroutine(_routine);
            _routine = null;
            Busy = false;
            E.motor.walkRow = "walk";
            E.motor.CancelMove();
        }

        /// <summary>Họp: về phòng họp, ở đó tới thời điểm <paramref name="until"/>.</summary>
        public void AttendMeeting(float until)
        {
            if (!E.isPresent) return;
            Begin(EmployeeAction.Chat, MeetingRoutine(until), -1);
        }

        /// <summary>Ốm / về nhà: rời văn phòng, trả ticket.</summary>
        public void SendHome(bool sick)
        {
            Interrupt();
            if (sick && E.currentTicketId >= 0)
            {
                E.Board.Release(E.CurrentTicket, E.id);
                E.currentTicketId = -1;
            }
            E.isPresent = false;
            E.activity = Activity.Absent;
            E.motor.LeavePoint();
            E.motor.Anim.Renderer.enabled = false;
            if (E.icon) E.icon.Hide();
        }

        public void ReturnToOffice(Vector2Int cell)
        {
            Interrupt();
            E.isPresent = true;
            E.motor.LeavePoint();
            E.motor.Teleport(cell);
            E.motor.Anim.Renderer.enabled = true;
            E.activity = Activity.Idle;
        }

        // ------------------------------------------------------------------ nội bộ

        bool Fail()
        {
            LastActionFailed = true;
            return false;
        }

        void Begin(EmployeeAction a, IEnumerator r, int target)
        {
            Interrupt();
            CurrentAction = a;
            ActionTargetId = target;
            LastActionFailed = false;
            Busy = true;
            Interruptible = a == EmployeeAction.Continue || a == EmployeeAction.RestKitchen ||
                            a == EmployeeAction.Recreation || a == EmployeeAction.Chat;
            _routine = StartCoroutine(Wrap(r));
        }

        IEnumerator Wrap(IEnumerator inner)
        {
            yield return inner;
            if (LastActionFailed) yield return new WaitForSeconds(0.3f);   // tránh thử lại liên tục mỗi frame
            Busy = false;
            _routine = null;
            if (E.activity != Activity.Absent) E.activity = Activity.Idle;
        }

        /// <summary>Đi tới điểm loại <paramref name="type"/> gần nhất còn trống. False nếu không có/không tới được.</summary>
        IEnumerator GoTo(InteractionType type, Vector2? near = null, System.Action<bool> done = null)
        {
            var p = E.Office.FindFreePoint(type, near ?? (Vector2)transform.position, E.id);
            if (p == null || !E.motor.GoTo(p)) { done?.Invoke(false); yield break; }
            while (E.motor.IsMoving)
            {
                E.TickNeeds(Time.deltaTime * HoursPerSecond, Activity.Walking);
                yield return null;
            }
            done?.Invoke(E.motor.CurrentPoint == p);
        }

        IEnumerator Stay(float hours, Activity activity)
        {
            for (float h = 0f; h < hours; )
            {
                float dh = Time.deltaTime * HoursPerSecond;
                h += dh;
                E.TickNeeds(dh, activity);
                yield return null;
            }
        }

        IEnumerator ClaimRoutine(Ticket t)
        {
            // Có blackboard: báo "Tôi nhận ticket #x" ngay để người khác không tranh khi mình đang đi tới bảng.
            if (E.env.Comm && !E.Board.Reserve(t, E.id, Now)) { LastActionFailed = true; yield break; }
            // "Gặp khách": lễ tân báo có khách, người nhận đi thẳng ra Sảnh (không cần ghé bảng Kanban).
            if (!t.IsClient)
            {
                bool ok = false;
                yield return GoTo(InteractionType.Kanban, null, r => ok = r);
                if (!ok) { LastActionFailed = true; yield break; }
                yield return Stay(0.05f, Activity.Idle);
            }

            if (!E.Board.TryClaim(t, E.id, Now))
            {
                LastActionFailed = true;
                if (E.icon) E.icon.Show("question", 1.5f);
                yield break;
            }
            // Bỏ ticket cũ (nếu đổi việc) để người khác nhận.
            if (E.currentTicketId >= 0 && E.currentTicketId != t.id) E.Board.Release(E.CurrentTicket, E.id);
            E.currentTicketId = t.id;
            if (E.icon) E.icon.Show("check", 1.5f);
            yield return WorkRoutine();
        }

        IEnumerator HelpRoutine(Ticket t, Employee mate)
        {
            if (!E.Board.JoinAsHelper(t, E.id, Now)) { LastActionFailed = true; yield break; }
            if (E.currentTicketId >= 0 && E.currentTicketId != t.id) E.Board.Release(E.CurrentTicket, E.id);
            E.currentTicketId = t.id;
            if (E.icon) E.icon.Show("heart", 1.5f);
            yield return WorkRoutine(mate.transform.position);
        }

        IEnumerator RaiseHandThenWork()
        {
            if (E.icon) E.icon.Show("alert", 2.5f);
            bool seated = E.motor.CurrentPoint != null && E.motor.CurrentPoint.type == InteractionType.Desk;
            E.motor.Anim.Play(seated ? "raise_hand_seated_up" : "raise_hand_down", true);
            yield return Stay(0.08f, Activity.Working);
            yield return WorkRoutine();
        }

        IEnumerator WorkRoutine(Vector2? near = null)
        {
            var t = E.CurrentTicket;
            if (t == null || t.IsDone) yield break;

            // "Gặp khách": người nhận ra Sảnh đón khách (một lần), rồi họp ở Phòng họp thay vì ngồi bàn.
            var place = t.IsClient ? InteractionType.MeetingSeat : InteractionType.Desk;
            if (t.IsClient && !t.greeted && t.ownerId == E.id)
            {
                bool met = false;
                E.motor.walkRow = "walk";
                yield return GoTo(InteractionType.Reception, null, r => met = r);
                if (E.CurrentTicket != t) yield break;   // khách đã bỏ về trong lúc đi
                if (met)
                {
                    E.motor.Anim.Play("talk_down", true);
                    yield return Stay(0.05f, Activity.Working);
                }
                t.greeted = true;
                E.Board.Post(E.id, "Mời anh/chị vào phòng họp", Now);
                if (E.icon) E.icon.Show("chat", 1.5f);
            }
            if (E.motor.CurrentPoint == null || E.motor.CurrentPoint.type != place || E.motor.CurrentPoint.disabled)
            {
                bool ok = false;
                yield return GoTo(place, near, r => ok = r);
                // Mất điện một khu thì không đủ bàn cho 8 người: làm tạm ở phòng họp (chậm hơn) thay vì đứng chờ bàn trống.
                if (!ok && !t.IsClient) yield return GoTo(InteractionType.MeetingSeat, null, r => ok = r);
                if (!ok) yield return GoTo(InteractionType.Wander, null, r => ok = r);   // phòng họp cũng kín chỗ
                if (!ok) { LastActionFailed = true; yield break; }
            }
            bool atDesk = E.motor.CurrentPoint.type == InteractionType.Desk;
            if (!t.IsClient) E.motor.Anim.Play(atDesk ? "type_up" : "read_papers_down", true);
            else if (E.motor.CurrentPoint.type == InteractionType.Wander) E.motor.Anim.Play("talk_down", true);
            float place01 = t.IsClient || atDesk ? 1f : 0.75f;
            Interruptible = true;   // đã ngồi vào bàn: từ đây bộ não có thể đổi ý (xin hỗ trợ, đi nghỉ)

            for (float h = 0f; h < workChunkHours; )
            {
                t = E.CurrentTicket;
                if (t == null || t.IsDone) break;
                float dh = Time.deltaTime * HoursPerSecond;
                h += dh;
                E.TickNeeds(dh, Activity.Working);
                if (t.deadline - Now < 1f) E.stress = Mathf.Min(100f, E.stress + 5f * dh);   // gần deadline
                float work = E.WorkRate(t.type) * place01 * dh;
                E.env.OnWorkProgress(E, t, work);
                if (E.Board.AddProgress(t, E.id, work, Now, E.BugChance))
                {
                    if (E.icon) E.icon.Show("star", 2f);
                    E.motor.Anim.Play("cheer_down", true);
                    yield return Stay(0.04f, Activity.Idle);
                    break;
                }
                if (E.energy <= 0f) break;
                yield return null;
            }
            t = E.CurrentTicket;
            if (t != null && t.IsDone) E.currentTicketId = -1;
        }

        IEnumerator ReviewRoutine(Ticket t)
        {
            bool ok = false;
            yield return GoTo(InteractionType.MeetingSeat, null, r => ok = r);
            if (!ok) yield return GoTo(InteractionType.Desk, null, r => ok = r);
            if (!ok) { LastActionFailed = true; yield break; }
            E.motor.Anim.Play(E.motor.CurrentPoint.type == InteractionType.Desk ? "read_seated_up" : "read_papers_down", true);
            if (E.icon) E.icon.Show("idea", 1.5f);
            yield return Stay(reviewHours, Activity.Reviewing);
            if (!t.reviewed) E.Board.MarkReviewed(t, E.id, Now);
            else LastActionFailed = true;
        }

        IEnumerator RestRoutine()
        {
            if (E.icon) E.icon.Show("coffee", 2f);
            E.Board.Post(E.id, "Tôi đi nghỉ 10 phút", Now);
            bool ok = false;
            E.coffeeBoost = 1f;
            yield return GoTo(InteractionType.Coffee, null, r => ok = r);
            if (ok)
            {
                E.coffeeBoost = E.motor.CurrentPoint.energyBoost;
                yield return Stay(0.08f, Activity.Resting);
                E.motor.walkRow = "walk_coffee";
            }
            var seat = Random.value < 0.6f ? InteractionType.KitchenSeat : InteractionType.Sofa;
            yield return GoTo(seat, null, r => ok = r);
            if (!ok) yield return GoTo(InteractionType.Wander, null, r => ok = r);
            if (ok && E.motor.CurrentPoint != null && E.motor.CurrentPoint.type == InteractionType.Wander)
                E.motor.Anim.Play("drink_coffee_down", true);
            yield return Stay(restHours, Activity.Resting);
            E.motor.walkRow = "walk";
        }

        IEnumerator StayRoutine(InteractionType[] spots, float hours, Activity activity, string iconName)
        {
            if (E.icon) E.icon.Show(iconName, 2f);
            bool ok = false;
            // Thử các điểm theo thứ tự ngẫu nhiên; người Lười thích sofa.
            int start = E.Has(PersonalityTrait.Lazy) && spots == FunSpots ? 0 : Random.Range(0, spots.Length);
            for (int i = 0; i < spots.Length && !ok; i++)
                yield return GoTo(spots[(start + i) % spots.Length], null, r => ok = r);
            if (!ok) { LastActionFailed = true; yield break; }
            yield return Stay(hours, activity);
        }

        IEnumerator MeetingRoutine(float until)
        {
            E.motor.walkRow = "walk_papers";
            bool ok = false;
            yield return GoTo(InteractionType.MeetingSeat, null, r => ok = r);
            if (!ok) yield return GoTo(InteractionType.Wander, null, r => ok = r);
            E.motor.walkRow = "walk";
            if (E.motor.CurrentPoint != null && E.motor.CurrentPoint.type == InteractionType.Wander) E.motor.Anim.Play("talk_down", true);
            yield return Stay(Mathf.Max(0.05f, until - Now), Activity.Meeting);
        }
    }
}
