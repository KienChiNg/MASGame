using System.Collections.Generic;
using UnityEngine;

namespace MASGame
{
    /// <summary>Mức khối lượng việc của một ngày, định sẵn theo tuần (Mục 4.2).</summary>
    public enum DayLoad { Light, Normal, Busy, Peak }

    /// <summary>
    /// Sinh việc theo KẾ HOẠCH NGÀY: mỗi ngày có tổng điểm công việc định sẵn theo mức (nhẹ, vừa, bận, cao điểm);
    /// loại việc, độ khó, mức ưu tiên và giờ xuất hiện vẫn ngẫu nhiên. Tính theo điểm thay vì số việc, và giới hạn phần việc LỚN,
    /// nên hai ngày cùng mức luôn nặng như nhau. Các cờ allow* dùng cho curriculum huấn luyện (Mục 6.4).
    /// </summary>
    public class TicketSpawner : MonoBehaviour
    {
        public KanbanBoard board;
        public GameClock clock;

        /// <summary>Kế hoạch tuần: ngày 1 nhẹ để làm quen, ngày 5 cao điểm. Chạy quá 5 ngày (thử nghiệm) thì lặp lại.</summary>
        public static readonly DayLoad[] WeekPlan = { DayLoad.Light, DayLoad.Normal, DayLoad.Busy, DayLoad.Normal, DayLoad.Peak };

        [Tooltip("Tổng điểm công việc của một ngày mức Vừa, cho 6 nhân viên (tỉ lệ theo quy mô đội). 8 người: 376 điểm")]
        public float pointsPerDay = 282f;
        [Range(0f, 1f)] public float testDependencyChance = 0.45f;
        [Range(0f, 1f)] public float bigTicketChance = 0.12f;
        [Range(0f, 1f)] public float urgentChance = 0.15f;
        [Tooltip("Tỉ lệ việc Gặp khách trong các lượt sinh việc")] [Range(0f, 1f)] public float clientShare = 0.17f;
        [Range(0f, 1f)] public float bigClientChance = 0.2f;
        [Tooltip("Việc LỚN chiếm tối đa bao nhiêu phần tổng điểm trong ngày")] [Range(0f, 1f)] public float maxBigShare = 0.35f;
        [Tooltip("Phần điểm có sẵn trên bảng lúc 9:00 (ngày 1 hoặc bảng trống)")] [Range(0f, 1f)] public float morningShare = 0.35f;
        public bool allowDesign = true, allowTest = true, allowBig = true, allowClient = true;
        [Tooltip("Hệ số theo số nhân viên đang làm (env đặt)")] public float loadScale = 1f;
        public System.Random rng = new System.Random();

        /// <summary>Việc ra trước giờ này, để "Về sớm" không trốn được việc của cuối ngày.</summary>
        const float LastHour = 16.75f, LastClientHour = 15f;

        class Planned { public float hour; public TicketType type; public int diff, testDiff; public TicketPriority prio; public bool big; public float slack; }

        readonly List<Planned> _plan = new List<Planned>();
        bool _active;

        public DayLoad Load { get; private set; } = DayLoad.Normal;
        /// <summary>Tổng điểm đã lên kế hoạch cho hôm nay.</summary>
        public int PlannedPoints { get; private set; }
        public int PlannedLeft => _plan.Count;
        /// <summary>Hướng dẫn ngày đầu đang giữ việc lại.</summary>
        public bool Held { get; private set; }

        float R => (float)rng.NextDouble();

        public static DayLoad LoadOf(int day) => WeekPlan[(Mathf.Max(1, day) - 1) % WeekPlan.Length];

        public static float Factor(DayLoad l) => l switch { DayLoad.Light => 0.7f, DayLoad.Busy => 1.25f, DayLoad.Peak => 1.45f, _ => 1f };

        public static int Points(int diff, bool big) => (big ? 3 : 1) * diff * 10;

        // ------------------------------------------------------------------ lên kế hoạch

        /// <summary>Lên danh sách việc của cả ngày. <paramref name="morningBatch"/>: bảng đang trống thì có sẵn một phần việc lúc 9:00.</summary>
        public void BeginDay(DayLoad load, bool morningBatch)
        {
            Load = load;
            Held = false;
            _active = true;
            _plan.Clear();
            int budget = Mathf.RoundToInt(pointsPerDay * loadScale * Factor(load) / 10f) * 10;
            int left = budget, bigLeft = Mathf.RoundToInt(budget * maxBigShare), morning = morningBatch ? Mathf.RoundToInt(budget * morningShare) : 0;
            PlannedPoints = 0;
            while (left >= 10)
            {
                var p = Draw(left, ref bigLeft);
                int pts = Points(p.diff, p.big) + p.testDiff * 10;
                left -= pts;
                PlannedPoints += pts;
                if (morning > 0 && p.type != TicketType.Client) { p.hour = clock.startHour; morning -= pts; }
                else p.hour = Mathf.Lerp(clock.startHour + 0.1f, p.type == TicketType.Client ? LastClientHour : LastHour, R);
                _plan.Add(p);
            }
            _plan.Sort((a, b) => a.hour.CompareTo(b.hour));
            Release();   // đợt 9:00 có ngay trên bảng
        }

        /// <summary>Một lượt việc ngẫu nhiên, thu nhỏ lại nếu vượt số điểm còn lại.</summary>
        Planned Draw(int left, ref int bigLeft)
        {
            var p = new Planned { slack = R };
            if (allowClient && R < clientShare)
            {
                p.type = TicketType.Client;
                p.big = allowBig && R < bigClientChance;
                p.diff = p.big ? 1 : 1 + rng.Next(2);
            }
            else
            {
                float r = R;
                p.type = allowDesign && r < 0.3f ? TicketType.Design : allowTest && r >= 0.3f && r < 0.42f ? TicketType.Test : TicketType.Code;
                p.diff = 1 + rng.Next(3);
                p.prio = R < urgentChance ? TicketPriority.Urgent : R < 0.3f ? TicketPriority.Low : TicketPriority.Normal;
                p.big = allowBig && R < bigTicketChance;
            }
            if (p.type == TicketType.Client) p.prio = TicketPriority.Normal;
            if (p.big && (Points(p.diff, true) > bigLeft || Points(p.diff, true) > left)) p.big = false;
            while (p.diff > 1 && Points(p.diff, p.big) > left) p.diff--;
            if (p.big) bigLeft -= Points(p.diff, true);
            if (p.type == TicketType.Code && allowTest && R < testDependencyChance)
            {
                int test = Mathf.Max(1, p.diff - 1);
                if (Points(p.diff, p.big) + test * 10 <= left) p.testDiff = test;
            }
            return p;
        }

        // ------------------------------------------------------------------ ra việc đúng giờ

        void Update()
        {
            if (_active && clock.running && !Held) Release();
        }

        void Release()
        {
            while (_plan.Count > 0 && _plan[0].hour <= clock.Hour)
            {
                var p = _plan[0];
                _plan.RemoveAt(0);
                Spawn(p);
            }
        }

        /// <summary>Giữ việc lại trong lúc hướng dẫn (chỉ có việc do hướng dẫn đưa ra).</summary>
        public void Hold() => Held = true;

        /// <summary>Thả việc: những việc lẽ ra đã ra được rải lại trong phần còn lại của ngày, không dồn cùng lúc.</summary>
        public void Resume()
        {
            if (!Held) return;
            Held = false;
            foreach (var p in _plan)
            {
                if (p.hour > clock.Hour) continue;
                float last = Mathf.Max(clock.Hour + 0.2f, p.type == TicketType.Client ? LastClientHour : LastHour);
                p.hour = Mathf.Lerp(clock.Hour + 0.1f, last, R);
            }
            _plan.Sort((a, b) => a.hour.CompareTo(b.hour));
        }

        void Spawn(Planned p)
        {
            float now = clock.Now;
            if (p.type == TicketType.Client) { AddClient(p.diff, p.big); return; }
            float hours = p.diff * Mathf.Lerp(1.3f, 2.3f, p.slack) * (p.big ? 1.6f : 1f) * (p.prio == TicketPriority.Urgent ? 0.65f : 1f);
            var t = board.AddTicket(p.type, p.diff, p.prio, now, now + hours, -1, p.big);
            if (p.testDiff > 0) board.AddTicket(TicketType.Test, p.testDiff, p.prio, now, now + hours + 1.5f, t.id);
        }

        /// <summary>
        /// "Gặp khách": khách đến Sảnh, cần người đón rồi họp ở Phòng họp. Khách không chờ quá hạn (bỏ về ngay).
        /// Hạn tính cả đường đi Sảnh → Phòng họp (~0,8 giờ game) cộng thời gian họp, còn dư khoảng 1 giờ để chờ người rảnh.
        /// Khách lớn: lượng việc gấp 3 – một người tiếp một mình sẽ không kịp hạn.
        /// </summary>
        Ticket AddClient(int diff, bool big)
        {
            float now = clock.Now;
            return board.AddTicket(TicketType.Client, diff, TicketPriority.Normal, now, now + (big ? 3.2f : 1.6f + diff * 1.0f), -1, big);
        }

        /// <summary>Thêm một khách ngay bây giờ, ngoài kế hoạch (dùng cho bài test).</summary>
        public Ticket SpawnClient() => AddClient(1 + rng.Next(2), false);

        /// <summary>Sự kiện "server sập": ticket Code khẩn cấp, deadline rất ngắn (ngoài kế hoạch).</summary>
        public Ticket SpawnEmergency()
        {
            float now = clock.Now;
            return board.AddTicket(TicketType.Code, 2, TicketPriority.Urgent, now, now + 1.4f, -1, false, true);
        }
    }
}
