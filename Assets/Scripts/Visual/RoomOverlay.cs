using UnityEngine;

namespace MASGame
{
    /// <summary>Lớp tối phủ một phòng khi mất điện (Mục 4.4); màn hình máy tính trong phòng cũng tắt theo.</summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class RoomOverlay : MonoBehaviour
    {
        public ZoneType zone;
        SpriteRenderer _sr;

        public void SetDark(bool dark, OfficeGrid grid)
        {
            if (_sr == null) _sr = GetComponent<SpriteRenderer>();
            _sr.enabled = dark;
        }
    }
}
