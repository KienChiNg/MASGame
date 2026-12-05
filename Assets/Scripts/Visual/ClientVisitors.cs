using System.Collections.Generic;
using UnityEngine;

namespace MASGame
{
    /// <summary>
    /// Nhân vật khách hàng cho loại việc "Gặp khách" – CHỈ để hiển thị, không phải tác nhân:
    /// khách vào Sảnh và đứng chờ → khi có nhân viên ra đón thì đi vào Phòng họp → xong (hoặc chờ quá lâu) thì ra về.
    /// Khách không chiếm điểm tương tác nào nên không ảnh hưởng tới hành vi nhân viên; bị tắt khi huấn luyện,
    /// thử nghiệm tự động và đo hiệu năng.
    /// </summary>
    public class ClientVisitors : MonoBehaviour
    {
        public OfficeEnvironment env;
        public CharacterSpriteSet set;
        public Material material;
        public float speed = 2.6f;

        static readonly Vector2Int Entrance = new Vector2Int(38, 13);   // ngay trong cửa kính phía đông của hành lang
        static readonly Vector2Int[] LobbySpots =
        {
            new Vector2Int(33, 22), new Vector2Int(37, 22), new Vector2Int(32, 22), new Vector2Int(37, 23),
            new Vector2Int(36, 23), new Vector2Int(32, 23),
        };
        static readonly Vector2Int[] GuestSpots =
            { new Vector2Int(23, 4), new Vector2Int(25, 4), new Vector2Int(23, 7), new Vector2Int(25, 7) };

        /// <summary>Ô khách cần đứng hoặc đi qua: không được đặt đồ trang trí.</summary>
        public static IEnumerable<Vector2Int> StandingCells
        {
            get
            {
                yield return Entrance;
                foreach (var c in LobbySpots) yield return c;
                foreach (var c in GuestSpots) yield return c;
            }
        }

        enum Phase { Arriving, Waiting, ToMeeting, InMeeting, Leaving, WalkingOut }

        class Visitor
        {
            public Ticket ticket;
            public EmployeeMotor motor;
            public StatusIcon icon;
            public Phase phase;
            public int lobby = -1, guest = -1;
            public float walked;   // quãng đã đi trên đường ngoài nhà
        }

        readonly List<Visitor> _visitors = new List<Visitor>();
        bool _hooked;

        bool Active => env != null && env.IsSetup && !env.AutoAdvance && set != null;

        void Update()
        {
            if (!_hooked && env != null && env.board != null)
            {
                env.board.TicketAdded += OnTicketAdded;
                _hooked = true;
            }
            for (int i = _visitors.Count - 1; i >= 0; i--) Step(_visitors[i]);
        }

        void OnDestroy()
        {
            if (_hooked && env != null && env.board != null) env.board.TicketAdded -= OnTicketAdded;
        }

        void OnTicketAdded(Ticket t)
        {
            if (!t.IsClient || !Active) return;
            var go = new GameObject($"Khách #{t.id}");
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            if (material) sr.sharedMaterial = material;
            var anim = go.AddComponent<SpriteAnimator2D>();
            anim.set = set;
            go.AddComponent<DepthSort>().origin = env.transform;
            var motor = go.AddComponent<EmployeeMotor>();
            motor.grid = env.grid;
            motor.speed = speed;
            motor.Teleport(Entrance);
            if (_outdoor == null) _outdoor = env.GetComponentInChildren<OutdoorScenery>();
            bool outdoor = _outdoor != null;
            if (outdoor) motor.transform.position = env.transform.position + (Vector3)_outdoor.GuestPath[0];

            var v = new Visitor { ticket = t, motor = motor };
            // Biểu tượng nhỏ trên đầu khách (dùng chung bộ icon của nhân viên).
            var src = env.employees.Count > 0 ? env.employees[0].icon : null;
            if (src != null)
            {
                var ig = new GameObject("StatusIcon");
                ig.transform.SetParent(go.transform, false);
                ig.transform.localPosition = src.transform.localPosition;
                var isr = ig.AddComponent<SpriteRenderer>();
                isr.sharedMaterial = src.GetComponent<SpriteRenderer>().sharedMaterial;
                v.icon = ig.AddComponent<StatusIcon>();
                v.icon.icons = src.icons;
                v.icon.target = sr;
            }
            v.lobby = FreeSlot(LobbySpots, true);
            var cell = v.lobby >= 0 ? LobbySpots[v.lobby] : Entrance + Vector2Int.left;
            v.phase = outdoor ? Phase.Arriving : Phase.Waiting;
            if (!outdoor) motor.GoToCell(cell, () => motor.Anim.Play("wait_up", true));
            if (v.icon) v.icon.Show("question", 2.5f);
            _visitors.Add(v);
        }

        int FreeSlot(Vector2Int[] spots, bool lobby)
        {
            for (int i = 0; i < spots.Length; i++)
            {
                if (!env.grid.IsWalkable(spots[i])) continue;
                bool used = false;
                foreach (var v in _visitors) if ((lobby ? v.lobby : v.guest) == i) used = true;
                if (!used) return i;
            }
            return -1;
        }

        void Step(Visitor v)
        {
            var t = v.ticket;
            bool gone = t.clientLeft || env.board.Get(t.id) != t;   // bỏ về, hoặc bảng đã được làm mới (ván mới)
            if (v.phase == Phase.Arriving || v.phase == Phase.WalkingOut) { StepOutside(v, t.IsDone || gone); return; }
            if (v.phase != Phase.Leaving && (t.IsDone || gone))
            {
                v.phase = Phase.Leaving;
                v.lobby = v.guest = -1;
                if (v.icon) v.icon.Show(t.IsDone ? "heart" : "storm", 2f);
                var m = v.motor;
                if (!m.GoToCell(Entrance, () => Exit(v))) Remove(v);
                return;
            }
            switch (v.phase)
            {
                case Phase.Waiting:
                    if (!t.greeted) return;
                    v.phase = Phase.ToMeeting;
                    v.lobby = -1;
                    v.guest = FreeSlot(GuestSpots, false);
                    var cell = v.guest >= 0 ? GuestSpots[v.guest] : new Vector2Int(24, 8);
                    string pose = cell.y <= 4 ? "talk_down" : "talk_up";
                    v.motor.GoToCell(cell, () => { v.phase = Phase.InMeeting; v.motor.Anim.Play(pose, true); });
                    break;
            }
        }

        OutdoorScenery _outdoor;

        void Exit(Visitor v)
        {
            if (_outdoor == null) { Remove(v); return; }
            v.phase = Phase.WalkingOut;
            v.walked = PathLength();
        }

        float PathLength()
        {
            float sum = 0f;
            var p = _outdoor.GuestPath;
            for (int i = 1; i < p.Length; i++) sum += Vector2.Distance(p[i - 1], p[i]);
            return sum;
        }

        /// <summary>Đi theo đường dạo giữa vỉa hè và cửa hành lang (ngoài lưới đi lại nên tự di chuyển). Đi ra tới vỉa hè thì biến mất.</summary>
        void StepOutside(Visitor v, bool over)
        {
            bool goIn = v.phase == Phase.Arriving && !over;
            float total = PathLength();
            v.walked = Mathf.MoveTowards(v.walked, goIn ? total : 0f, speed * 1.5f * Time.deltaTime);
            var p = _outdoor.GuestPath;
            float d = v.walked;
            int i = 1;
            while (i < p.Length - 1 && d > Vector2.Distance(p[i - 1], p[i])) { d -= Vector2.Distance(p[i - 1], p[i]); i++; }
            Vector2 dir = (p[i] - p[i - 1]).normalized;
            v.motor.transform.position = env.transform.position + (Vector3)(p[i - 1] + dir * d);
            if (!goIn) dir = -dir;
            v.motor.Anim.Play(Mathf.Abs(dir.x) > 0.5f ? (dir.x > 0f ? "walk_right" : "walk_left") : dir.y > 0f ? "walk_up" : "walk_down");
            if (goIn && v.walked >= total - 0.01f)
            {
                v.phase = Phase.Waiting;
                var motor = v.motor;
                motor.GoToCell(v.lobby >= 0 ? LobbySpots[v.lobby] : Entrance + Vector2Int.left, () => motor.Anim.Play("wait_up", true));
            }
            else if (!goIn && v.walked <= 0.01f) Remove(v);
        }

        /// <summary>Khách chưa được đón: việc, vị trí, đã vào trong nhà chưa (để vẽ bong bóng nhắc).</summary>
        public IEnumerable<(Ticket ticket, Vector2 pos, bool inside)> Waiting()
        {
            foreach (var v in _visitors)
                if ((v.phase == Phase.Waiting || v.phase == Phase.Arriving) && !v.ticket.greeted && !v.ticket.IsDone && !v.ticket.clientLeft)
                    yield return (v.ticket, v.motor.transform.position, v.phase == Phase.Waiting);
        }

        void Remove(Visitor v)
        {
            _visitors.Remove(v);
            if (v.motor) Destroy(v.motor.gameObject);
        }
    }
}
