using System;
using System.Collections.Generic;
using UnityEngine;

namespace MASGame
{
    /// <summary>
    /// Blackboard chung của văn phòng (Mục 5.5): ticket, người giữ, tiến độ, yêu cầu hỗ trợ, tin nhắn.
    /// Cấu hình 2 (không giao tiếp) vẫn dùng chung dữ liệu này nhưng agent không được quan sát
    /// các trường phối hợp (ai đã nhận, ai cần hỗ trợ) – xem EmployeeAgent.
    /// </summary>
    public class KanbanBoard : MonoBehaviour
    {
        public struct Message
        {
            public int senderId;
            public string text;
            public float time;
        }

        /// <summary>Số liệu trong ngày (reset mỗi ngày), dùng cho báo cáo và CSV (Mục 9.2).</summary>
        [Serializable]
        public struct DayStats
        {
            public int spawned, completedOnTime, completedLate, overdue, claimConflicts, helpRequests, helpJoins, helpCompletions, bugs, reviews, cancelled;
            public int clients, clientsServed, clientsLeft;   // loại việc "Gặp khách"
            public int points;                                // tổng điểm công việc mới trong ngày
            public float waitSum; public int waitCount;
            public float AvgWait => waitCount > 0 ? waitSum / waitCount : 0f;
            public int Completed => completedOnTime + completedLate;
        }

        readonly List<Ticket> _tickets = new List<Ticket>();
        readonly List<Message> _messages = new List<Message>();
        readonly Dictionary<int, float> _workDone = new Dictionary<int, float>();
        readonly int[] _deptScore = new int[2];
        int _nextId = 1;

        public DayStats stats;
        public IReadOnlyList<Ticket> Tickets => _tickets;
        public IReadOnlyList<Message> Messages => _messages;
        public Func<int, int> departmentOf;          // employeeId → phòng ban (2 người chơi)

        public event Action<Ticket> TicketAdded;
        public event Action<Ticket, int> TicketClaimed;
        public event Action<Ticket> TicketCompleted;
        public event Action<Ticket> TicketOverdue;
        public event Action<Ticket, int> ClaimConflict;
        public event Action<Ticket, int> HelpRequested;
        public event Action<Ticket, int> HelpJoined;
        public event Action<Message> MessagePosted;

        public int DeptScore(int d) => d >= 0 && d < 2 ? _deptScore[d] : 0;
        public float WorkDone(int employeeId) => _workDone.TryGetValue(employeeId, out var w) ? w : 0f;

        public Ticket AddTicket(TicketType type, int difficulty, TicketPriority priority, float now, float deadline,
                                int dependsOn = -1, bool isBig = false, bool fromEvent = false)
        {
            var t = new Ticket
            {
                id = _nextId++,
                type = type,
                difficulty = Mathf.Clamp(difficulty, 1, 3),
                priority = priority,
                workload = (isBig ? 3f : 1f) * Mathf.Clamp(difficulty, 1, 3) * 10f,
                createdTime = now,
                deadline = deadline,
                dependsOn = dependsOn,
                isBig = isBig,
                fromEvent = fromEvent,
            };
            _tickets.Add(t);
            stats.spawned++;
            stats.points += Mathf.RoundToInt(t.workload);
            if (t.IsClient) stats.clients++;
            TicketAdded?.Invoke(t);
            return t;
        }

        public Ticket Get(int id)
        {
            if (id < 0) return null;
            for (int i = 0; i < _tickets.Count; i++) if (_tickets[i].id == id) return _tickets[i];
            return null;
        }

        public bool DependencyMet(Ticket t)
        {
            if (t.dependsOn < 0) return true;
            var dep = Get(t.dependsOn);
            return dep == null || dep.IsDone;
        }

        /// <summary>Ticket có thể nhận: chưa ai giữ, chưa xong, phụ thuộc đã xong.</summary>
        public bool IsAvailable(Ticket t) => !t.IsDone && !t.IsClaimed && DependencyMet(t);

        bool ReservedByOther(Ticket t, int employeeId, float now) => t.reservedBy >= 0 && t.reservedBy != employeeId && now <= t.reservedUntil;

        /// <summary>
        /// Giữ chỗ ticket trên blackboard ngay khi quyết định nhận ("Tôi nhận ticket #x", Mục 5.5),
        /// để người khác không tranh trong lúc mình đi tới bảng. Chỉ dùng khi có giao tiếp.
        /// </summary>
        public bool Reserve(Ticket t, int employeeId, float now, float hours = 0.5f)
        {
            if (t == null || !IsAvailable(t) || ReservedByOther(t, employeeId, now)) return false;
            t.reservedBy = employeeId;
            t.reservedUntil = now + hours;
            Post(employeeId, $"Tôi nhận ticket #{t.id}", now);
            return true;
        }

        /// <summary>
        /// Top-K ticket chưa xong, ưu tiên cao trước rồi deadline gần trước.
        /// <paramref name="onlyAvailable"/> = true (nhìn thấy blackboard): bỏ ticket đã có người nhận hoặc đã được người khác giữ chỗ.
        /// </summary>
        public int GetOpenTopK(int k, List<Ticket> result, bool onlyAvailable, int requesterId = -1, float now = 0f)
        {
            result.Clear();
            foreach (var t in _tickets)
            {
                if (t.IsDone || !DependencyMet(t)) continue;
                if (onlyAvailable && (t.IsClaimed || ReservedByOther(t, requesterId, now))) continue;
                result.Add(t);
            }
            result.Sort((a, b) =>
            {
                int p = b.priority.CompareTo(a.priority);
                return p != 0 ? p : a.deadline.CompareTo(b.deadline);
            });
            if (result.Count > k) result.RemoveRange(k, result.Count - k);
            return result.Count;
        }

        /// <summary>Nhận ticket. Nếu đã có người khác giữ: tính 1 lần tranh giành và trả về false.</summary>
        public bool TryClaim(Ticket t, int employeeId, float now)
        {
            if (t == null || t.IsDone || !DependencyMet(t)) return false;
            if (t.ownerId == employeeId) return true;
            if (t.IsClaimed || ReservedByOther(t, employeeId, now))
            {
                stats.claimConflicts++;
                ClaimConflict?.Invoke(t, employeeId);
                return false;
            }
            bool announced = t.reservedBy == employeeId;
            t.reservedBy = -1;
            t.ownerId = employeeId;
            if (t.claimedTime < 0f)
            {
                t.claimedTime = now;
                stats.waitSum += now - t.createdTime;
                stats.waitCount++;
            }
            if (t.status == TicketStatus.Open) t.status = TicketStatus.InProgress;
            TicketClaimed?.Invoke(t, employeeId);
            if (!announced) Post(employeeId, $"Tôi nhận ticket #{t.id}", now);
            return true;
        }

        /// <summary>Bỏ ticket (ốm, đổi việc). Nếu có người hỗ trợ thì người đó thành chủ ticket.</summary>
        public void Release(Ticket t, int employeeId)
        {
            if (t == null || t.IsDone) return;
            if (t.helperIds.Remove(employeeId)) return;
            if (t.ownerId != employeeId) return;
            if (t.helperIds.Count > 0) { t.ownerId = t.helperIds[0]; t.helperIds.RemoveAt(0); return; }
            t.ownerId = -1;
            t.needsSupport = false;
            if (t.status != TicketStatus.Late) t.status = TicketStatus.Open;
        }

        public bool RequestHelp(Ticket t, int employeeId, float now)
        {
            if (t == null || t.IsDone || t.needsSupport || !t.IsWorker(employeeId)) return false;
            t.needsSupport = true;
            if (t.status != TicketStatus.Late) t.status = TicketStatus.NeedsSupport;
            stats.helpRequests++;
            HelpRequested?.Invoke(t, employeeId);
            Post(employeeId, $"Cần hỗ trợ ticket #{t.id}", now);
            return true;
        }

        public bool JoinAsHelper(Ticket t, int employeeId, float now)
        {
            if (t == null || t.IsDone || !t.IsClaimed || t.IsWorker(employeeId)) return false;
            t.helperIds.Add(employeeId);
            bool answered = t.needsSupport;
            t.needsSupport = false;
            if (t.status == TicketStatus.NeedsSupport) t.status = TicketStatus.InProgress;
            stats.helpJoins++;
            HelpJoined?.Invoke(t, employeeId);
            Post(employeeId, answered ? $"Để tôi giúp ticket #{t.id}" : $"Tôi làm cùng ticket #{t.id}", now);
            return true;
        }

        /// <summary>Cộng tiến độ. Trả về true nếu lần cộng này hoàn thành ticket.</summary>
        public bool AddProgress(Ticket t, int employeeId, float amount, float now, float bugChance)
        {
            if (t == null || t.IsDone || amount <= 0f) return false;
            float add = Mathf.Min(amount, t.workload - t.progress);
            t.progress += add;
            _workDone[employeeId] = WorkDone(employeeId) + add;
            if (t.progress < t.workload - 1e-4f) return false;

            t.progress = t.workload;
            t.status = TicketStatus.Done;
            t.completedTime = now;
            t.needsSupport = false;
            // Gặp khách không sinh lỗi phần mềm và không cần review.
            t.hasBug = !t.IsClient && UnityEngine.Random.value < bugChance;
            if (t.IsClient) { t.reviewed = true; stats.clientsServed++; }
            if (t.completedTime <= t.deadline) stats.completedOnTime++; else stats.completedLate++;
            if (t.helperIds.Count > 0) stats.helpCompletions++;
            int dept = departmentOf != null ? departmentOf(employeeId) : -1;
            t.department = dept;
            if (dept >= 0 && dept < 2 && t.CompletedOnTime) _deptScore[dept]++;
            TicketCompleted?.Invoke(t);
            return true;
        }

        /// <summary>Lùi tiến độ (sự kiện "khách đổi yêu cầu").</summary>
        public void ResetProgress(Ticket t, float fraction)
        {
            if (t == null || t.IsDone) return;
            t.progress *= Mathf.Clamp01(1f - fraction);
        }

        /// <summary>Ticket đã xong nhưng chưa review (ứng viên cho hành động Review).</summary>
        public Ticket FindReviewable(int excludeEmployee = -1)
        {
            foreach (var t in _tickets)
                if (t.IsDone && !t.reviewed && !t.bugCounted && t.ownerId != excludeEmployee) return t;
            return null;
        }

        public void MarkReviewed(Ticket t, int reviewerId, float now)
        {
            if (t == null || t.reviewed) return;
            t.reviewed = true;
            t.hasBug = false;
            stats.reviews++;
            Post(reviewerId, $"Đã review ticket #{t.id}", now);
        }

        /// <summary>Đánh dấu ticket quá hạn. Gọi mỗi frame khi đồng hồ chạy.</summary>
        public void Tick(float now)
        {
            bool anyLeft = false;
            foreach (var t in _tickets)
            {
                if (t.IsDone || t.status == TicketStatus.Late || now <= t.deadline) continue;
                t.status = TicketStatus.Late;
                stats.overdue++;
                TicketOverdue?.Invoke(t);
                if (t.IsClient) anyLeft = true;
            }
            // Khách không chờ: quá hạn là bỏ về ngay, ticket bị gỡ khỏi bảng (người đang tiếp quay về làm việc khác).
            if (!anyLeft) return;
            for (int i = _tickets.Count - 1; i >= 0; i--)
            {
                var t = _tickets[i];
                if (!t.IsClient || t.IsDone || t.status != TicketStatus.Late) continue;
                t.clientLeft = true;
                _tickets.RemoveAt(i);
                stats.cancelled++;
                stats.clientsLeft++;
                ClientLeft?.Invoke(t);
            }
        }

        public event Action<Ticket> ClientLeft;

        /// <summary>Cuối ngày: ticket xong mà có lỗi và chưa review → khách phát hiện lỗi. Trả về số lỗi mới.</summary>
        public int CountBugsAtDayEnd()
        {
            int n = 0;
            foreach (var t in _tickets)
            {
                if (!t.IsDone || t.bugCounted) continue;
                t.bugCounted = true;
                if (t.hasBug && !t.reviewed) n++;
            }
            stats.bugs += n;
            return n;
        }

        /// <summary>
        /// Cuối ngày khách huỷ các ticket đã trễ hạn (đã tính vào "trễ hạn" lúc quá deadline).
        /// Tránh ticket trễ chất đống qua nhiều ngày, che mất ticket mới trên bảng. Trả về số ticket bị huỷ.
        /// </summary>
        public int CancelOverdue()
        {
            // Khách chưa được tiếp xong cũng ra về khi văn phòng đóng cửa.
            foreach (var t in _tickets)
                if (t.IsClient && !t.IsDone && t.status != TicketStatus.Late) { t.clientLeft = true; stats.clientsLeft++; stats.overdue++; ClientLeft?.Invoke(t); }   // khách bỏ về luôn tính là trễ
            int n = _tickets.RemoveAll(t => !t.IsDone && (t.status == TicketStatus.Late || t.IsClient));
            stats.cancelled += n;
            return n;
        }

        /// <summary>Dời mốc thời gian của ticket chưa xong (bỏ qua giờ ngoài giờ làm khi chuyển ngày).</summary>
        public void ShiftOpenTickets(float hours)
        {
            foreach (var t in _tickets)
            {
                if (t.IsDone) continue;
                t.deadline += hours;
                t.createdTime += hours;
                if (t.claimedTime >= 0f) t.claimedTime += hours;
                if (t.reservedBy >= 0) t.reservedUntil += hours;
            }
        }

        /// <summary>Đầu ngày mới: xoá ticket đã xong, reset số liệu ngày (ticket dở dang được giữ lại).</summary>
        public void BeginDay()
        {
            _tickets.RemoveAll(t => t.IsDone);
            _messages.Clear();
            _workDone.Clear();
            stats = default;
        }

        public void ResetAll()
        {
            _tickets.Clear();
            _messages.Clear();
            _workDone.Clear();
            _deptScore[0] = _deptScore[1] = 0;
            _nextId = 1;
            stats = default;
        }

        public void Post(int senderId, string text, float now)
        {
            var m = new Message { senderId = senderId, text = text, time = now };
            _messages.Add(m);
            if (_messages.Count > 100) _messages.RemoveAt(0);
            MessagePosted?.Invoke(m);
        }
    }
}
