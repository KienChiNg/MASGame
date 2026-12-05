using System.Collections.Generic;
using UnityEngine;

namespace MASGame
{
    /// <summary>
    /// Đồ đạc người chơi có thể mua và đặt vào văn phòng (Mục 4.3). Khi mua: hiện đồ, mở điểm tương tác,
    /// chặn ô dưới chân đồ trong lưới A* – nhân viên phải thích nghi đường đi và thói quen nghỉ (Mục 8.7).
    /// </summary>
    public class PurchasableSlot : MonoBehaviour
    {
        public string displayName;
        public int price = 200;
        [Tooltip("Tác dụng, ghi trên nút mua")] public string effect;
        public bool purchased;
        public List<Vector2Int> blockedCells = new List<Vector2Int>();

        public void Activate(OfficeGrid grid)
        {
            purchased = true;
            gameObject.SetActive(true);
            foreach (var c in blockedCells) grid.SetWalkable(c, false);
        }

        /// <summary>Gỡ đồ (dùng khi ngẫu nhiên hoá bố trí đồ đạc mỗi episode huấn luyện).</summary>
        public void Deactivate(OfficeGrid grid)
        {
            purchased = false;
            gameObject.SetActive(false);
            foreach (var c in blockedCells) grid.SetWalkable(c, true);
        }
    }
}
