using UnityEngine;

namespace MASGame
{
    /// <summary>
    /// Thứ tự vẽ cho góc nhìn 3/4: vật có điểm neo (chân/đáy) thấp hơn trên màn hình được vẽ sau.
    /// sortingOrder = -y * 100, nên 1 ô = 100 bậc; các độ lệch nhỏ (+1..+3) dùng cho ghế/lưng ghế.
    /// </summary>
    public class DepthSort : MonoBehaviour
    {
        public const int FloorOrder = -30000;
        public const int RugOrder = -29000;

        public static int Order(float y) => Mathf.RoundToInt(-y * 100f);

        [Tooltip("Cộng thêm vào thứ tự tính theo y")] public int bias;
        [Tooltip("!= 0: dùng giá trị này thay vì tính theo y (ví dụ khi đang ngồi trên ghế)")] public int overrideOrder;
        public bool isStatic;
        [Tooltip("Gốc văn phòng: thứ tự tính theo y tương đối, để nhiều văn phòng đặt chồng nhau vẫn đúng")] public Transform origin;

        SpriteRenderer _sr;

        void Awake()
        {
            _sr = GetComponent<SpriteRenderer>();
            Apply();
        }

        void LateUpdate()
        {
            if (!isStatic) Apply();
        }

        public void Apply()
        {
            if (_sr == null) return;
            float y = transform.position.y - (origin != null ? origin.position.y : 0f);
            _sr.sortingOrder = overrideOrder != 0 ? overrideOrder : Order(y) + bias;
        }
    }
}
