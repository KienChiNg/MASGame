using UnityEngine;

namespace MASGame
{
    public enum InteractionType
    {
        Desk,           // ngồi làm ticket
        Kanban,         // đứng trước bảng để nhận ticket
        Coffee,         // máy cà phê
        KitchenSeat,    // ghế bàn cà phê
        Sofa,
        Arcade,
        PingPong,
        Beanbag,
        MeetingSeat,
        Toilet,
        Sink,
        WaterCooler,
        Reception,
        Wander,         // điểm đứng/trò chuyện ở hành lang
    }

    /// <summary>
    /// Vị trí tương tác trong văn phòng: nhân viên tìm đường A* tới <see cref="cell"/>, đặt nhân vật ở
    /// <see cref="StandPosition"/> và phát animation <see cref="pose"/>. Mỗi điểm chỉ một người dùng.
    /// </summary>
    public class InteractionPoint : MonoBehaviour
    {
        public InteractionType type;
        public ZoneType zone;
        public Vector2Int cell;
        [Tooltip("Tên hàng animation trong sprite sheet, ví dụ type_up, sit_down, drink_coffee_up")]
        public string pose = "stand_down";
        [Tooltip("Ghi đè sortingOrder khi đang dùng (ghế: giữa đệm và lưng ghế). 0 = tự tính theo y.")]
        public int sortingOrderOverride;
        public bool hideCharacter;          // ví dụ buồng vệ sinh đóng cửa
        [Tooltip("Tạm không dùng được (mất điện)")] public bool disabled;

        [Header("Đồ mua thêm: hệ số hồi phục khi dùng chỗ này (1 = như đồ có sẵn)")]
        public float energyBoost = 1f;
        public float stressBoost = 1f;
        public float socialBoost = 1f;
        public bool IsUpgrade => energyBoost > 1f || stressBoost > 1f || socialBoost > 1f;

        public int occupantId = -1;
        public int reservedById = -1;

        public Vector2 StandPosition => transform.position;

        public bool IsFreeFor(int id) =>
            !disabled && isActiveAndEnabled &&
            (occupantId < 0 || occupantId == id) && (reservedById < 0 || reservedById == id);

        public void ClearAll() { occupantId = -1; reservedById = -1; }

        public bool Reserve(int id)
        {
            if (!IsFreeFor(id)) return false;
            reservedById = id;
            return true;
        }

        public void Occupy(int id) { occupantId = id; reservedById = id; }

        public void Release(int id)
        {
            if (occupantId == id) occupantId = -1;
            if (reservedById == id) reservedById = -1;
        }

        void OnDrawGizmos()
        {
            Gizmos.color = occupantId >= 0 ? Color.red : Color.cyan;
            Gizmos.DrawWireSphere(transform.position, 0.2f);
        }
    }
}
