using UnityEngine;

namespace MASGame
{
    /// <summary>
    /// Camera nhìn văn phòng. Mặc định chỉ giữ cả văn phòng trong khung. Khi <see cref="interactive"/> bật (lúc chơi),
    /// camera phủ toàn màn hình và cho phóng to / thu nhỏ / kéo / theo dõi nhân viên; "toàn cảnh" căn văn phòng vào phần
    /// màn hình không bị bảng điều khiển che (<see cref="insets"/>). Cách căn khung và mức zoom theo camera.ts của Habblaud (MIT).
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [ExecuteAlways]
    public class CameraFit : MonoBehaviour
    {
        public const float Ppu = 16f;
        const float MaxZoom = 6f;

        public OfficeGrid grid;
        public float margin = 0.5f;
        [Tooltip("Vùng màn hình dành cho văn phòng khi không tương tác")] public Rect viewport = new Rect(0, 0, 1, 1);

        [System.NonSerialized] public bool interactive;
        /// <summary>Phần màn hình bị giao diện che (pixel): trái, trên, phải, dưới.</summary>
        [System.NonSerialized] public Vector4 insets;
        /// <summary>Vùng thế giới có hình (để không kéo ra ngoài).</summary>
        [System.NonSerialized] public Rect world = new Rect(-26, -22, 92, 67);

        Camera _cam;
        Vector2 _center, _from, _to;
        float _zoom = 1f, _zoomFrom, _zoomTo, _t0 = -1f, _dur;
        bool _overview = true, _first = true;
        Vector4 _lastInsets;
        Vector2Int _lastScreen;

        public Transform Follow { get; private set; }
        public float Zoom => _zoom;
        public bool AtOverview => _overview;
        /// <summary>Tỉ lệ so với mức toàn cảnh (1 = toàn cảnh).</summary>
        public float RelativeZoom => _zoom / Mathf.Max(0.01f, OverviewZoom());

        Vector2 Origin => grid != null ? (Vector2)grid.transform.position : Vector2.zero;

        void LateUpdate()
        {
            if (grid == null) return;
            if (_cam == null) _cam = GetComponent<Camera>();
            if (!interactive || !Application.isPlaying) { FitAll(); return; }

            _cam.rect = new Rect(0, 0, 1, 1);
            var screen = new Vector2Int(Screen.width, Screen.height);
            if (_overview && (_first || _lastInsets != insets || _lastScreen != screen)) Overview(_first || _lastScreen != screen ? 0f : 0.35f);
            _first = false;
            _lastInsets = insets;
            _lastScreen = screen;

            if (_t0 >= 0f)
            {
                float t = _dur <= 0f ? 1f : Mathf.Clamp01((Time.unscaledTime - _t0) / _dur);
                float k = t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) / 2f;
                // Nội suy zoom theo cấp số nhân để tốc độ phóng đều mắt.
                _zoom = _zoomFrom * Mathf.Pow(_zoomTo / _zoomFrom, k);
                _center = Vector2.Lerp(_from, _to, k);
                if (t >= 1f) _t0 = -1f;
            }
            else if (Follow != null)
                _center = Vector2.Lerp(_center, (Vector2)Follow.position + Vector2.up * 0.8f - FreeOffset(_zoom), 1f - Mathf.Exp(-Time.unscaledDeltaTime * 6f));

            Clamp();
            _cam.orthographicSize = Screen.height / (2f * Ppu * _zoom);
            float px = 1f / (Ppu * _zoom);
            transform.position = new Vector3(Mathf.Round(_center.x / px) * px, Mathf.Round(_center.y / px) * px, -10f);
        }

        void FitAll()
        {
            _cam.rect = viewport;
            float w = grid.width + margin * 2f, h = grid.height + margin * 2f;
            _cam.orthographicSize = Mathf.Max(h / 2f, w / (2f * Mathf.Max(0.01f, _cam.aspect)));
            Vector3 c = Origin + new Vector2(grid.width / 2f, grid.height / 2f);
            transform.position = new Vector3(c.x, c.y, -10f);
        }

        // ------------------------------------------------------------------ khung nhìn

        float FreeW => Mathf.Max(80f, Screen.width - insets.x - insets.z);
        float FreeH => Mathf.Max(80f, Screen.height - insets.y - insets.w);

        /// <summary>Độ lệch (đơn vị thế giới) từ tâm màn hình tới tâm vùng trống.</summary>
        Vector2 FreeOffset(float zoom) => new Vector2(insets.x - insets.z, insets.w - insets.y) * 0.5f / (Ppu * zoom);

        /// <summary>Văn phòng + biển tên phòng phía trên + hàng rào, lối vào phía dưới.</summary>
        Rect Building => new Rect(Origin.x - 0.5f, Origin.y - 2.2f, grid.width + 1f, grid.height + 4f);

        float OverviewZoom()
        {
            var b = Building;
            return Mathf.Clamp(Mathf.Min((FreeW - 24f) / (b.width * Ppu), (FreeH - 12f) / (b.height * Ppu)), 0.3f, MaxZoom);
        }

        /// <summary>Thu nhỏ nhất: vẫn phủ kín màn hình bằng cảnh ngoài trời.</summary>
        float MinZoom => Mathf.Min(OverviewZoom(), Mathf.Max(Screen.width / (world.width * Ppu), Screen.height / (world.height * Ppu)));

        void Animate(Vector2 center, float zoom, float dur)
        {
            _from = _center; _to = center;
            _zoomFrom = Mathf.Max(0.01f, _zoom); _zoomTo = Mathf.Clamp(zoom, MinZoom, MaxZoom);
            _t0 = Time.unscaledTime; _dur = dur;
            if (dur <= 0f) { _zoom = _zoomTo; _center = center; _t0 = -1f; }
        }

        public void Overview(float dur = 0.4f)
        {
            Follow = null;
            _overview = true;
            float z = OverviewZoom();
            Animate(Building.center - FreeOffset(z), z, dur);
        }

        public void ZoomStep(int dir) => ZoomAt(new Vector2(insets.x + FreeW * 0.5f, insets.w + FreeH * 0.5f), dir);

        /// <summary>Phóng một nấc, giữ nguyên điểm đang nằm dưới con trỏ.</summary>
        public void ZoomAt(Vector2 screen, int dir)
        {
            float cur = _t0 >= 0f ? _zoomTo : _zoom;
            Vector2 c = _t0 >= 0f ? _to : _center;
            float z = Mathf.Clamp(cur * Mathf.Pow(1.25f, dir), MinZoom, MaxZoom);
            Vector2 d = (screen - new Vector2(Screen.width, Screen.height) * 0.5f) / Ppu;
            _overview = false;
            Animate(Follow != null ? c : c + d / cur - d / z, z, 0.16f);
        }

        public void Pan(Vector2 screenDelta)
        {
            Follow = null;
            _overview = false;
            _t0 = -1f;
            _center -= screenDelta / (Ppu * _zoom);
            Clamp();
        }

        /// <summary>Đưa một người / một chỗ vào giữa vùng trống. Không thu nhỏ nếu đang phóng to hơn.</summary>
        public void CenterOn(Vector2 target, float minZoom = 3f)
        {
            Follow = null;
            _overview = false;
            float z = Mathf.Max(_zoom, minZoom);
            Animate(target - FreeOffset(z), z, 0.4f);
        }

        public void SetFollow(Transform t)
        {
            if (t == null) { Follow = null; return; }
            CenterOn((Vector2)t.position + Vector2.up * 0.8f);
            Follow = t;
        }

        /// <summary>Giữ vùng trống nằm trong cảnh; nếu cảnh nhỏ hơn vùng trống thì căn giữa.</summary>
        void Clamp()
        {
            float s = Ppu * _zoom;
            float l = (-Screen.width * 0.5f + insets.x) / s, r = (Screen.width * 0.5f - insets.z) / s;
            float b = (-Screen.height * 0.5f + insets.w) / s, t = (Screen.height * 0.5f - insets.y) / s;
            var w = new Rect(world.position + Origin, world.size);
            _center.x = w.width <= r - l ? w.center.x - (l + r) * 0.5f : Mathf.Clamp(_center.x, w.xMin - l, w.xMax - r);
            _center.y = w.height <= t - b ? w.center.y - (b + t) * 0.5f : Mathf.Clamp(_center.y, w.yMin - b, w.yMax - t);
        }
    }
}
