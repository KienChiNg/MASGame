namespace MASGame
{
    /// <summary>Client = "Gặp khách": đón khách ở Sảnh rồi họp ở Phòng họp, hạn ngắn, không dùng kỹ năng chuyên môn.</summary>
    public enum TicketType { Code, Design, Test, Client }
    public enum TicketPriority { Low, Normal, Urgent }
    public enum TicketStatus { Open, InProgress, NeedsSupport, Done, Late }

    public enum AgentState
    {
        Idle,
        MovingToKanban,
        MovingToDesk,
        Working,
        MovingToSupport,
        Supporting,
        PostingHelpRequest,
        MovingToKitchen,
        InKitchen,
        MovingToRecreation,
        InRecreation,
        Chatting,
        MovingToMeeting,
        InMeeting,
        Sick
    }

    public enum PersonalityTrait
    {
        Hardworking,    // thưởng thêm khi làm việc
        Extrovert,      // nhu cầu giao lưu tăng nhanh
        Competitive,    // thưởng khi tự hoàn thành ticket khó
        Lazy,           // năng lượng giảm nhanh
        Helpful,        // thưởng khi hỗ trợ đồng đội
        Perfectionist   // làm chậm hơn, ít lỗi hơn
    }

    public enum ZoneType
    {
        WorkArea1,
        WorkArea2,
        KanbanWall,
        Kitchen,
        MeetingRoom,
        Recreation,
        Bathroom,
        Lobby,
        Hallway,
        Wall,
        Outside
    }

    public enum FurnitureType
    {
        Desk,
        CoffeeMachine,
        Sofa,
        PingPongTable,
        ArcadeMachine,
        MeetingTable,
        KanbanBoard
    }

    public enum RandomEventType
    {
        ServerDown,
        ClientChangedRequirements,
        PowerOutage,
        EmployeeSick
    }

    public enum GameResult { InProgress, Won1Star, Won2Star, Won3Star, Lost }
}
