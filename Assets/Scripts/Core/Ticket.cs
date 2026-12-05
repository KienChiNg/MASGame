using System;
using System.Collections.Generic;

namespace MASGame
{
    /// <summary>Một yêu cầu công việc trên bảng Kanban (Mục 4.2). Mọi mốc thời gian là giờ game tuyệt đối (GameClock.Now).</summary>
    [Serializable]
    public class Ticket
    {
        public int id;
        public TicketType type;
        public int difficulty;              // 1..3
        public TicketPriority priority;
        public float workload;              // điểm công việc cần làm
        public float progress;
        public float createdTime;
        public float deadline;
        public float claimedTime = -1f;     // lần đầu có người nhận (đo thời gian chờ)
        public float completedTime = -1f;
        public int dependsOn = -1;          // Test phụ thuộc Code
        public bool isBig;                  // cần >= 2 người mới kịp hạn
        public bool fromEvent;              // sinh ra bởi sự kiện (server sập)
        public TicketStatus status = TicketStatus.Open;
        public int ownerId = -1;
        public int reservedBy = -1;         // đã báo "Tôi nhận ticket #x" trên blackboard nhưng chưa tới bảng (chỉ khi có giao tiếp)
        public float reservedUntil;
        public readonly List<int> helperIds = new List<int>();
        public bool needsSupport;
        public bool reviewed;
        public bool hasBug;                 // lỗi ẩn, chỉ lộ ra cuối ngày nếu chưa review
        public bool bugCounted;
        public int department = -1;         // phòng ban được ghi công (chế độ 2 người chơi)
        public bool greeted;                // "Gặp khách": đã có người ra Sảnh đón khách
        public bool clientLeft;             // "Gặp khách": quá hạn, khách bỏ về

        public bool IsClient => type == TicketType.Client;

        public float Progress01 => workload <= 0f ? 1f : Math.Min(1f, progress / workload);
        public bool IsDone => status == TicketStatus.Done;
        public bool IsClaimed => ownerId >= 0;
        public bool IsOverdue(float now) => !IsDone && now > deadline;
        public bool CompletedOnTime => IsDone && completedTime <= deadline;
        public int WorkerCount => (ownerId >= 0 ? 1 : 0) + helperIds.Count;

        public float PriorityFactor => priority switch
        {
            TicketPriority.Low => 0.5f,
            TicketPriority.Urgent => 2f,
            _ => 1f,
        };

        public bool IsWorker(int employeeId) => ownerId == employeeId || helperIds.Contains(employeeId);

        public override string ToString() => $"#{id} {type} d{difficulty} {priority} {status} {Progress01:P0}";
    }
}
