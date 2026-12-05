using UnityEngine;

namespace MASGame
{
    /// <summary>Ánh sáng đổi theo giờ (Mục 3): sáng, trưa, chiều, tối khi làm thêm giờ. Lớp phủ màu trên toàn văn phòng.</summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class DayLightOverlay : MonoBehaviour
    {
        public GameClock clock;

        static readonly (float hour, Color color)[] Keys =
        {
            (9f,  new Color(1.00f, 0.85f, 0.55f, 0.10f)),   // sáng: nắng vàng nhẹ
            (12f, new Color(1.00f, 1.00f, 1.00f, 0.00f)),   // trưa
            (16f, new Color(1.00f, 0.70f, 0.40f, 0.10f)),   // chiều
            (18f, new Color(0.95f, 0.45f, 0.30f, 0.22f)),   // hoàng hôn
            (19f, new Color(0.10f, 0.12f, 0.35f, 0.40f)),   // tối (làm thêm giờ)
            (20f, new Color(0.05f, 0.06f, 0.20f, 0.50f)),
        };

        SpriteRenderer _sr;

        void Awake() => _sr = GetComponent<SpriteRenderer>();

        void LateUpdate()
        {
            if (clock == null) return;
            _sr.color = Evaluate(clock.Hour);
        }

        public static Color Evaluate(float h)
        {
            if (h <= Keys[0].hour) return Keys[0].color;
            for (int i = 1; i < Keys.Length; i++)
                if (h <= Keys[i].hour)
                    return Color.Lerp(Keys[i - 1].color, Keys[i].color, Mathf.InverseLerp(Keys[i - 1].hour, Keys[i].hour, h));
            return Keys[Keys.Length - 1].color;
        }
    }
}
