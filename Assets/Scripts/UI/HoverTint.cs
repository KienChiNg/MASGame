using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MASGame
{
    /// <summary>Đổi màu nền khi rê chuột, dùng cho nút / dòng có nền trong suốt (Button chỉ nhân màu nên không sáng lên được).</summary>
    public class HoverTint : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        Image _img;
        Color _normal, _hover;
        bool _over;

        public void Set(Image img, Color normal, Color hover)
        {
            _img = img;
            _normal = normal;
            _hover = hover;
            Apply();
        }

        /// <summary>Đổi màu nền gốc (đang chọn, cảnh báo...).</summary>
        public void SetNormal(Color c)
        {
            if (_normal == c) return;
            _normal = c;
            Apply();
        }

        void Apply() { if (_img != null) _img.color = _over ? Color.Lerp(_normal, new Color(_hover.r, _hover.g, _hover.b, Mathf.Max(_normal.a, _hover.a)), 0.6f) : _normal; }
        public void OnPointerEnter(PointerEventData e) { _over = true; Apply(); }
        public void OnPointerExit(PointerEventData e) { _over = false; Apply(); }
        void OnDisable() { _over = false; Apply(); }
    }
}
