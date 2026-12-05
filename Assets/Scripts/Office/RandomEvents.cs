using System;
using System.Collections.Generic;
using UnityEngine;

namespace MASGame
{
    /// <summary>
    /// Sự kiện ngẫu nhiên kiểm tra khả năng thích ứng (Mục 4.4) và đo "thời gian hồi phục" (Mục 9.2):
    ///   Server sập     → hồi phục khi ticket khẩn cấp xong
    ///   Khách đổi ý    → hồi phục khi ticket lấy lại tiến độ đã mất (hoặc xong)
    ///   Mất điện       → hồi phục khi mọi người bị mất chỗ đã làm việc lại ở bàn khác
    ///   Nhân viên ốm   → hồi phục khi ticket của người ốm có người khác nhận
    /// Lịch sự kiện mỗi ngày sinh từ seed theo ngày nên các cấu hình AI gặp cùng chuỗi sự kiện.
    /// </summary>
    public class RandomEvents : MonoBehaviour
    {
        public OfficeEnvironment env;
        [Tooltip("Số sự kiện trung bình mỗi ngày")] public float eventsPerDay = 1.2f;
        public float outageHours = 1.5f;

        [Serializable]
        public class Record
        {
            public RandomEventType type;
            public float start;
            public float resolved = -1f;
            public int ticketId = -1;
            public float targetProgress;
            public ZoneType zone;
            public int employeeId = -1;
            public bool powerBack;
            public readonly List<int> displaced = new List<int>();
            public float RecoveryHours(float now) => (resolved >= 0f ? resolved : now) - start;
        }

        readonly List<(float hour, RandomEventType type)> _schedule = new List<(float, RandomEventType)>();
        public readonly List<Record> today = new List<Record>();
        public event Action<Record, string> EventStarted;

        bool _enabled;

        public void BeginDay(bool enabled)
        {
            _enabled = enabled;
            _schedule.Clear();
            today.Clear();
            if (!enabled) return;
            var rng = new System.Random(env.seed * 104729 + env.clock.day * 13);
            // Số sự kiện ~ Poisson(eventsPerDay), giờ ngẫu nhiên 10:00–16:00.
            double l = Math.Exp(-eventsPerDay), p = 1.0;
            int n = -1;
            do { n++; p *= rng.NextDouble(); } while (p > l && n < 4);
            for (int i = 0; i < n; i++)
                _schedule.Add((10f + (float)rng.NextDouble() * 6f, (RandomEventType)rng.Next(4)));
            _schedule.RemoveAll(e => e.hour < env.clock.Hour);
            _schedule.Sort((a, b) => a.hour.CompareTo(b.hour));
        }

        void Update()
        {
            if (!_enabled || !env.IsSetup || !env.clock.running) return;
            float h = env.clock.Hour, now = env.clock.Now;
            while (_schedule.Count > 0 && _schedule[0].hour <= h)
            {
                var type = _schedule[0].type;
                _schedule.RemoveAt(0);
                Trigger(type);
            }
            foreach (var r in today)
            {
                if (r.type == RandomEventType.PowerOutage && !r.powerBack && now - r.start >= outageHours) RestorePower(r);
                if (r.resolved < 0f) CheckResolved(r, now);
            }
        }

        public Record Trigger(RandomEventType type)
        {
            var board = env.board;
            float now = env.clock.Now;
            var r = new Record { type = type, start = now };
            string msg;
            switch (type)
            {
                case RandomEventType.ServerDown:
                {
                    var t = env.spawner.SpawnEmergency();
                    r.ticketId = t.id;
                    msg = $"Server sập! Ticket khẩn cấp #{t.id}, hạn 1,4 giờ.";
                    break;
                }
                case RandomEventType.ClientChangedRequirements:
                {
                    Ticket pick = null;
                    foreach (var t in board.Tickets) if (!t.IsDone && t.progress > 0f && (pick == null || t.progress > pick.progress)) pick = t;
                    if (pick == null) return null;
                    r.ticketId = pick.id;
                    r.targetProgress = pick.progress;
                    board.ResetProgress(pick, 0.5f);
                    msg = $"Khách đổi yêu cầu: ticket #{pick.id} mất một nửa tiến độ.";
                    break;
                }
                case RandomEventType.PowerOutage:
                {
                    var zone = env.Rng.NextDouble() < 0.5 ? ZoneType.WorkArea1 : ZoneType.WorkArea2;
                    r.zone = zone;
                    foreach (var p in env.grid.points)
                    {
                        if (p.zone != zone || p.type != InteractionType.Desk) continue;
                        p.disabled = true;
                        if (p.occupantId >= 0) r.displaced.Add(p.occupantId);
                    }
                    foreach (var id in r.displaced)
                    {
                        var e = env.employees[id];
                        e.controller.Interrupt();
                        e.motor.LeavePoint();
                        e.activity = Activity.Idle;   // nếu không, sự kiện bị tính là đã hồi phục ngay khung hình sau
                    }
                    foreach (var o in env.roomOverlays) if (o.zone == zone) o.SetDark(true, env.grid);
                    msg = $"Mất điện ở {(zone == ZoneType.WorkArea1 ? "Khu làm việc 1" : "Khu làm việc 2")} trong {outageHours:0.#} giờ.";
                    break;
                }
                default:
                {
                    var candidates = new List<Employee>();
                    int present = 0;
                    foreach (var e in env.employees) if (e.gameObject.activeSelf && e.isPresent) { candidates.Add(e); present++; }
                    if (present <= 2) return null;
                    var sick = candidates[env.Rng.Next(candidates.Count)];
                    r.employeeId = sick.id;
                    r.ticketId = sick.currentTicketId;
                    sick.controller.SendHome(true);
                    msg = $"{sick.displayName} bị ốm và về nhà.";
                    break;
                }
            }
            today.Add(r);
            env.board.Post(-1, msg, now);
            EventStarted?.Invoke(r, msg);
            env.RaiseNotice(msg);
            return r;
        }

        /// <summary>Số giờ game còn mất điện ở một khu; -1 nếu đang có điện. Dùng để hiển thị.</summary>
        public float OutageLeft(ZoneType zone)
        {
            float left = -1f;
            if (!env.clock.running) return left;
            foreach (var r in today)
                if (r.type == RandomEventType.PowerOutage && !r.powerBack && r.zone == zone) left = Mathf.Max(left, r.start + outageHours - env.clock.Now);
            return left;
        }

        void RestorePower(Record r)
        {
            r.powerBack = true;
            foreach (var o in today)   // khu này vừa mất điện thêm lần nữa thì chờ lần đó xong
                if (o != r && o.type == RandomEventType.PowerOutage && o.zone == r.zone && !o.powerBack) return;
            foreach (var p in env.grid.points) if (p.zone == r.zone) p.disabled = false;
            foreach (var o in env.roomOverlays) if (o.zone == r.zone) o.SetDark(false, env.grid);
            env.RaiseNotice($"{(r.zone == ZoneType.WorkArea1 ? "Khu làm việc 1" : "Khu làm việc 2")} đã có điện lại.");
        }

        void CheckResolved(Record r, float now)
        {
            var board = env.board;
            switch (r.type)
            {
                case RandomEventType.ServerDown:
                    var t = board.Get(r.ticketId);
                    if (t == null || t.IsDone) r.resolved = now;
                    break;
                case RandomEventType.ClientChangedRequirements:
                    var c = board.Get(r.ticketId);
                    if (c == null || c.IsDone || c.progress >= r.targetProgress) r.resolved = now;
                    break;
                case RandomEventType.PowerOutage:
                    bool allBack = true;
                    foreach (var id in r.displaced)
                    {
                        var e = env.employees[id];
                        if (e.isPresent && e.activity != Activity.Working) { allBack = false; break; }
                    }
                    if (allBack && (r.displaced.Count == 0 || now > r.start)) r.resolved = now;
                    break;
                case RandomEventType.EmployeeSick:
                    var s = board.Get(r.ticketId);
                    if (s == null || s.IsDone || s.IsClaimed) r.resolved = now;
                    break;
            }
        }

        public void EndDay()
        {
            // Khôi phục điện, hồi phục chưa xong thì tính tới cuối ngày.
            foreach (var p in env.grid.points) p.disabled = false;
            foreach (var r in today) if (r.resolved < 0f) r.resolved = env.clock.Now;
        }

        public float AvgRecoveryHours()
        {
            if (today.Count == 0) return 0f;
            float s = 0f;
            foreach (var r in today) s += r.RecoveryHours(env.clock.Now);
            return s / today.Count;
        }
    }
}
