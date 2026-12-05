using System.Collections.Generic;
using UnityEngine;

namespace MASGame
{
    public enum DaylightMode { Auto, Day, Night }

    /// <summary>
    /// Ngày và đêm theo giờ game: bầu trời đổi màu, đèn đường và đèn phòng bật khi trời tối, phòng không có người thì tối bớt,
    /// nắng chiếu qua cửa sổ, đèn xe, đom đóm. Cuối ngày trời tối dần phía sau báo cáo; sáng hôm sau có bình minh ngắn.
    /// Bảng màu và cách dựng bản đồ ánh sáng theo daylight.ts / lighting.ts của Habblaud (MIT). Chỉ là hình ảnh, không đổi giờ game.
    /// </summary>
    public class DayNight : MonoBehaviour
    {
        // giờ, độ tối (0–1), độ ấm (0–1), màu nhân ngoài trời
        static readonly float[,] Keys =
        {
            { 0f, 1f, 0f, 70, 84, 140 }, { 4.5f, 1f, 0f, 72, 86, 142 }, { 5.25f, 0.86f, 0.25f, 104, 100, 156 }, { 5.9f, 0.56f, 0.8f, 190, 146, 168 },
            { 6.5f, 0.2f, 1f, 255, 208, 174 }, { 7.25f, 0f, 0.35f, 255, 238, 220 }, { 8f, 0f, 0f, 255, 255, 255 }, { 16.25f, 0f, 0f, 255, 255, 255 },
            { 17.25f, 0.04f, 0.45f, 255, 236, 206 }, { 18f, 0.24f, 1f, 255, 202, 162 }, { 18.6f, 0.55f, 0.75f, 194, 148, 164 },
            { 19.25f, 0.85f, 0.3f, 110, 108, 162 }, { 20f, 1f, 0f, 80, 96, 150 }, { 24f, 1f, 0f, 70, 84, 140 },
        };
        static readonly Color LampTone = C(244, 220, 184), SunTone = C(255, 222, 184), VigilTone = C(138, 144, 180);
        static readonly Color LampWarm = C(255, 236, 196), StreetWarm = C(255, 214, 150), GrassTone = C(101, 160, 84);
        static Color C(int r, int g, int b) => new Color(r / 255f, g / 255f, b / 255f);

        const int Cell = 8;            // pixel bản đồ sáng trên mỗi ô
        const int LightOrder = 25000;  // trên mọi vật, dưới giao diện

        class Glow { public SpriteRenderer sr; public float strength; public System.Func<float> on; }
        class Beam { public MeshRenderer mr; public Mesh mesh; public Rect room; public float x, w, top; }
        class Alarm { public Transform glow, lamp; public int room; }
        class Fly { public Transform t; public SpriteRenderer sr; public Vector2 home; public float ph, sx, sy, blink; }

        public Camera cam;
        public DaylightMode Mode { get; private set; }
        /// <summary>0 = ban ngày, 1 = đêm hẳn.</summary>
        public float Night { get; private set; }
        public float Hour { get; private set; } = 12f;

        OfficeEnvironment _env;
        OutdoorScenery _out;
        Material _add;
        Sprite _radial;
        SpriteRenderer _map;
        Texture2D _tex;
        Color32[] _px;
        byte[] _area, _street, _lamp, _vig;
        int _w, _h;
        Color _outside = Color.white, _inside = Color.white, _dim = Color.white;
        float _warm, _nextPaint;
        float[] _lit;
        string _key = "";
        readonly List<Glow> _glows = new List<Glow>();
        readonly List<Beam> _beams = new List<Beam>();
        readonly List<Fly> _flies = new List<Fly>();
        readonly List<Alarm> _alarms = new List<Alarm>();
        float[] _cut, _cutSince;   // mất điện: 0 = có điện, 1 = tối hẳn; thời điểm (giây thực) đổi trạng thái gần nhất
        bool[] _cutOn;
        static readonly Color CutTone = C(38, 44, 78);
        float _evening = -1f, _dawn = -1f;
        int _day = -1;
        bool _sentHome;
        float _shownHour = -1f;

        public void Cycle() => Mode = (DaylightMode)(((int)Mode + 1) % 3);

        // ------------------------------------------------------------------ dựng

        public void Init(OfficeEnvironment env, OutdoorScenery outdoor, Material spriteMat)
        {
            _env = env;
            _out = outdoor;
            _add = new Material(Resources.Load<Shader>("Shaders/MASAdd"));
            _radial = Radial();
            _block = new MaterialPropertyBlock();
            var old = env.GetComponentInChildren<DayLightOverlay>(true);
            if (old != null) old.gameObject.SetActive(false);   // lớp phủ màu cũ, chỉ phủ trong nhà

            var wr = outdoor.World;
            _w = Mathf.RoundToInt(wr.width * Cell);
            _h = Mathf.RoundToInt(wr.height * Cell);
            _px = new Color32[_w * _h];
            _area = new byte[_w * _h]; _street = new byte[_w * _h]; _lamp = new byte[_w * _h]; _vig = new byte[_w * _h];
            _tex = new Texture2D(_w, _h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var go = new GameObject("LightMap");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = wr.position;
            _map = go.AddComponent<SpriteRenderer>();
            _map.sharedMaterial = new Material(Resources.Load<Shader>("Shaders/MASMultiply"));
            _map.sprite = Sprite.Create(_tex, new Rect(0, 0, _w, _h), Vector2.zero, Cell, 0, SpriteMeshType.FullRect);
            _map.sortingOrder = LightOrder;

            BakeMasks();
            BuildGlows();
            // Mất điện: lớp phủ phẳng trong prefab được thay bằng bản đồ sáng (tối cả tường, có chớp tắt) và đèn khẩn cấp.
            foreach (var o in env.roomOverlays) o.GetComponent<SpriteRenderer>().color = Color.clear;
            int n = OfficeLayout.Rooms.Length;
            _cut = new float[n + 2];
            _cutSince = new float[n + 2];
            _cutOn = new bool[n + 2];
            for (int i = 0; i < n; i++)
            {
                var r = OfficeLayout.Rooms[i];
                if (r.zone != ZoneType.WorkArea1 && r.zone != ZoneType.WorkArea2) continue;
                var red = C(255, 48, 36);
                foreach (float x in new[] { r.rect.x + 0.8f, r.rect.xMax - 0.8f })
                {
                    var at = new Vector2(x, env.grid.height - r.rect.y + 1.3f);
                    _alarms.Add(new Alarm { room = i + 1, glow = AddGlow(transform, at + Vector2.down * 1.5f, new Vector2(9f, 7f), red), lamp = AddGlow(transform, at, Vector2.one * 1.1f, C(255, 120, 96)) });
                }
            }
        }

        /// <summary>Phòng thứ i (0-based) theo OfficeLayout.Rooms → mã vùng i + 1; tường và cửa = phòng gần nhất coi như hành lang.</summary>
        void BakeMasks()
        {
            float H = _env.grid.height, W = _env.grid.width;
            var rooms = OfficeLayout.Rooms;
            _lit = new float[rooms.Length + 2];
            for (int i = 0; i < _lit.Length; i++) _lit[i] = 1f;
            byte shared = (byte)(rooms.Length + 1);
            Fill(new Rect(0, 0, W, H), shared);
            for (int i = 0; i < rooms.Length; i++)
            {
                var r = rooms[i].rect;
                var rect = new Rect(r.x - 0.5f, H - r.yMax, r.width + 1f, r.height + (r.y == 12 ? 0f : 1.6f));   // gồm cả mặt tường phía bắc
                if (r.y != 12) Fill(rect, (byte)(i + 1));
                var c = new Vector2(r.x + r.width / 2f, H - r.y - r.height * 0.45f);
                Each(rect, (k, p) =>
                {
                    float d = new Vector2((p.x - c.x) / (r.width * 0.62f), (p.y - c.y) / (r.height * 0.62f)).magnitude;
                    _vig[k] = (byte)(255f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.5f, 1.1f, d)));
                });
            }
            foreach (var l in _out.lamps) { Halo(_street, l + new Vector2(0f, -0.4f), 3.75f, 2.6f, 1f); Halo(_street, l + new Vector2(0f, 1.9f), 0.95f, 0.75f, 0.7f); }
            foreach (float x in new[] { -0.6f, W + 0.6f }) Halo(_street, new Vector2(x, H - 13.5f), 3.4f, 2.6f, 0.95f);   // ánh đèn hành lang hắt ra hai cửa
            foreach (var l in _out.Decor.lamps) Halo(_lamp, l + Vector2.up * 0.4f, 3f, 2.1f, 1f);
            foreach (var f in OfficeLayout.Furniture)
            {
                var p = new Vector2(f.x + 0.5f, H - f.row - 0.6f);
                if (f.sprite == "floor_lamp") Halo(_lamp, p, 3f, 2.1f, 1f);
                else if (f.sprite == "vending_machine" || f.sprite.StartsWith("arcade")) Halo(_lamp, p + Vector2.down * 0.4f, 1.6f, 1.1f, 0.8f);
            }
        }

        void Fill(Rect r, byte v) => Each(r, (k, p) => _area[k] = v);

        void Each(Rect r, System.Action<int, Vector2> f)
        {
            var o = _out.World.position;
            int x0 = Mathf.Clamp(Mathf.RoundToInt((r.xMin - o.x) * Cell), 0, _w), x1 = Mathf.Clamp(Mathf.RoundToInt((r.xMax - o.x) * Cell), 0, _w);
            int y0 = Mathf.Clamp(Mathf.RoundToInt((r.yMin - o.y) * Cell), 0, _h), y1 = Mathf.Clamp(Mathf.RoundToInt((r.yMax - o.y) * Cell), 0, _h);
            for (int y = y0; y < y1; y++)
            for (int x = x0; x < x1; x++) f(y * _w + x, new Vector2(o.x + (x + 0.5f) / Cell, o.y + (y + 0.5f) / Cell));
        }

        /// <summary>Quầng sáng elip: đậm ở tâm, tắt dần ra mép (0,35 → 0,8; 0,7 → 0,3 như bản gốc).</summary>
        void Halo(byte[] mask, Vector2 c, float rx, float ry, float a)
        {
            Each(new Rect(c.x - rx, c.y - ry, rx * 2f, ry * 2f), (k, p) =>
            {
                float d = new Vector2((p.x - c.x) / rx, (p.y - c.y) / ry).magnitude;
                if (d >= 1f) return;
                float v = d < 0.35f ? Mathf.Lerp(1f, 0.8f, d / 0.35f) : d < 0.7f ? Mathf.Lerp(0.8f, 0.3f, (d - 0.35f) / 0.35f) : Mathf.Lerp(0.3f, 0f, (d - 0.7f) / 0.3f);
                mask[k] = (byte)Mathf.Max(mask[k], 255f * v * a);
            });
        }

        static Sprite Radial()
        {
            const int n = 64;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = new Vector2(x + 0.5f - n / 2f, y + 0.5f - n / 2f).magnitude / (n / 2f);
                float a = d >= 1f ? 0f : d < 0.4f ? Mathf.Lerp(0.9f, 0.35f, d / 0.4f) : Mathf.Lerp(0.35f, 0f, (d - 0.4f) / 0.6f);
                px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
            t.SetPixels32(px);
            t.Apply();
            return Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
        }

        /// <summary>Quầng cộng sáng; size tính bằng ô. Trả về transform để điều khiển riêng.</summary>
        public Transform AddGlow(Transform parent, Vector2 pos, Vector2 size, Color color)
        {
            var go = new GameObject("Glow");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sharedMaterial = _add;
            sr.sprite = _radial;
            _tints[sr] = color;
            sr.enabled = false;
            sr.sortingOrder = LightOrder + 10;
            return go.transform;
        }

        void Glowing(Vector2 pos, Vector2 size, Color color, float strength, System.Func<float> on = null) =>
            _glows.Add(new Glow { sr = AddGlow(transform, pos, size, color).GetComponent<SpriteRenderer>(), strength = strength, on = on });

        void BuildGlows()
        {
            float H = _env.grid.height;
            var warm = C(255, 207, 122);
            var cool = C(127, 184, 255);
            foreach (var l in _out.lamps) Glowing(l + Vector2.up * 1.85f, Vector2.one * 1.75f, warm, 0.6f);
            foreach (var p in _env.grid.points)
            {
                if (p.type != InteractionType.Desk) continue;
                var point = p;
                Vector2 local = p.transform.position - _env.transform.position;
                Glowing(local + Vector2.up * 1.5f, Vector2.one * 3f, cool, 0.35f, () => point.occupantId >= 0 && !point.disabled ? 1f : 0f);
            }
            foreach (var f in OfficeLayout.Furniture)
            {
                var pos = new Vector2(f.x + 0.5f, H - f.row);
                if (f.sprite == "floor_lamp") Glowing(pos + Vector2.up * 1.1f, Vector2.one * 2f, warm, 0.5f);
                else if (f.sprite == "vending_machine" || f.sprite.StartsWith("arcade")) Glowing(pos + Vector2.up * 0.3f, Vector2.one * 3f, cool, 0.25f);
            }
            foreach (var l in _out.Decor.lamps) Glowing(l + Vector2.up * 2.1f, Vector2.one * 2f, warm, 0.5f);
            foreach (var w in OfficeLayout.WallItems)
            {
                if (w.sprite == "tv") Glowing(new Vector2(w.x + 1f, H - w.row + 0.2f), Vector2.one * 3.5f, cool, 0.3f);
                if (w.sprite != "window") continue;
                foreach (var r in OfficeLayout.Rooms)
                    if (r.rect.y == w.row && w.x >= r.rect.x && w.x < r.rect.xMax && w.row < 12)   // chỉ tường bắc nhìn ra ngoài trời
                        _beams.Add(MakeBeam(new Rect(r.rect.x, H - r.rect.yMax, r.rect.width, r.rect.height), w.x + 0.2f, 1.6f, H - w.row));
            }
            for (int i = 0; i < 26 && _out.greens.Count > 0; i++)
            {
                var home = _out.greens[Random.Range(0, _out.greens.Count)] + new Vector2(Random.Range(-0.9f, 0.9f), Random.Range(0.3f, 1.2f));
                var t = AddGlow(transform, home, Vector2.one * 0.5f, C(216, 255, 122));
                _flies.Add(new Fly { t = t, sr = t.GetComponent<SpriteRenderer>(), home = home, ph = Random.value * 6.28f, sx = Random.Range(0.25f, 0.6f), sy = Random.Range(0.3f, 0.7f), blink = Random.Range(0.6f, 1.5f) });
            }
        }

        Beam MakeBeam(Rect room, float x, float w, float top)
        {
            var go = new GameObject("Sunbeam");
            go.transform.SetParent(transform, false);
            var mesh = new Mesh();
            mesh.vertices = new Vector3[4];
            mesh.uv = new[] { Vector2.one * 0.5f, Vector2.one * 0.5f, Vector2.one * 0.5f, Vector2.one * 0.5f };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            var m = new Material(_add) { mainTexture = Texture2D.whiteTexture };
            mr.sharedMaterial = m;
            mr.sortingOrder = DepthSort.RugOrder + 50;   // trên sàn và thảm, dưới đồ đạc và người
            return new Beam { mr = mr, mesh = mesh, room = room, x = x, w = w, top = top };
        }

        // ------------------------------------------------------------------ cập nhật

        public void SetCarLight(Transform beam, Transform tail)
        {
            SetAlpha(beam, Night > 0.2f ? 0.55f * Night : 0f);
            SetAlpha(tail, Night > 0.2f ? 0.8f * Night : 0f);
        }

        public void Forget(Transform a, Transform b) { _tints.Remove(a.GetComponent<SpriteRenderer>()); _tints.Remove(b.GetComponent<SpriteRenderer>()); }

        static readonly int TintId = Shader.PropertyToID("_Tint");
        readonly Dictionary<SpriteRenderer, Color> _tints = new Dictionary<SpriteRenderer, Color>();
        MaterialPropertyBlock _block;

        void SetAlpha(Transform t, float a)
        {
            var sr = t.GetComponent<SpriteRenderer>();
            sr.enabled = a > 0.01f;
            if (!sr.enabled || !_tints.TryGetValue(sr, out var c)) return;
            c.a = a * 0.42f;   // cộng sáng trong không gian tuyến tính mạnh hơn web
            sr.GetPropertyBlock(_block);
            _block.SetColor(TintId, c);
            sr.SetPropertyBlock(_block);
        }

        void Update()
        {
            float dt = Mathf.Min(0.1f, Time.unscaledDeltaTime);
            float want = TargetHour(dt);
            // Đổi chế độ ngày/đêm: chuyển dần thay vì nhảy.
            if (_shownHour < 0f) _shownHour = want;
            else if (Mathf.Abs(want - _shownHour) > 0.6f) _shownHour = Mathf.MoveTowards(_shownHour, want, dt * Mathf.Max(5f, Mathf.Abs(want - _shownHour) * 2.5f));
            else _shownHour = want;
            Hour = _shownHour;
            Evaluate(Hour);
            if (cam != null) cam.backgroundColor = GrassTone * _outside;

            UpdateRooms(dt);
            bool cut = UpdateOutage();
            foreach (var g in _glows) SetAlpha(g.sr.transform, Night > 0.2f ? g.strength * Night * (g.on != null ? g.on() : 1f) : 0f);
            UpdateBeams();
            UpdateFlies();

            bool neutral = Night < 0.005f && _outside.b > 0.995f && !cut;
            _map.enabled = !neutral;
            if (neutral || Time.unscaledTime < _nextPaint) return;
            string key = $"{Mathf.Round(Night * 120f)}|{Mathf.Round(_outside.r * 90f)}|{Mathf.Round(_outside.b * 90f)}";
            foreach (var l in _lit) key += "|" + Mathf.Round(l * 16f);
            foreach (var l in _cut) key += "|" + Mathf.Round(l * 10f);
            if (key == _key) return;
            _key = key;
            _nextPaint = Time.unscaledTime + (cut ? 0.06f : 0.12f);
            Paint();
        }

        /// <summary>Giờ để vẽ: theo đồng hồ game; hết ngày thì trời tối dần tới 22:30, sang ngày mới thì có bình minh.</summary>
        float TargetHour(float dt)
        {
            if (Mode == DaylightMode.Day) return 13.5f;
            if (Mode == DaylightMode.Night) return 22.5f;
            var c = _env.clock;
            if (c.running)
            {
                if (_evening >= 0f) { _evening = -1f; _dawn = 0f; }
                _day = c.day;
                _sentHome = false;
                if (_dawn >= 0f)
                {
                    _dawn += dt / 2.2f;
                    if (_dawn >= 1f) _dawn = -1f;
                    else return Mathf.Lerp(5.4f, c.Hour, Mathf.SmoothStep(0f, 1f, _dawn));
                }
                return c.Hour;
            }
            if (_day < 0) return c.Hour;
            if (_evening < 0f) _evening = c.Hour;
            _evening = Mathf.MoveTowards(_evening, 22.5f, dt * 0.9f);
            // Tối hẳn: nhân viên đã về nhà (StartDay sẽ hiện họ lại).
            if (_evening > 19.4f && !_sentHome)
            {
                _sentHome = true;
                foreach (var e in _env.employees)
                {
                    if (!e.gameObject.activeSelf) continue;
                    e.motor.Anim.Renderer.enabled = false;
                    if (e.icon) e.icon.Hide();
                }
            }
            return _evening;
        }

        void Evaluate(float h)
        {
            h = Mathf.Repeat(h, 24f);
            int n = Keys.GetLength(0), i = 0;
            while (i < n - 2 && Keys[i + 1, 0] <= h) i++;
            float u = Mathf.InverseLerp(Keys[i, 0], Keys[i + 1, 0], h);
            Night = Mathf.Lerp(Keys[i, 1], Keys[i + 1, 1], u);
            _warm = Mathf.Lerp(Keys[i, 2], Keys[i + 1, 2], u);
            _outside = Color.Lerp(new Color(Keys[i, 3], Keys[i, 4], Keys[i, 5]) / 255f, new Color(Keys[i + 1, 3], Keys[i + 1, 4], Keys[i + 1, 5]) / 255f, u);
            _outside.a = 1f;
            _inside = Color.Lerp(Color.Lerp(Color.white, LampTone, Night), SunTone, _warm * (1f - Night) * 0.55f);
            _dim = Color.Lerp(Color.white, VigilTone, Night);
        }

        /// <summary>Phòng có người thì sáng đèn; hành lang và sảnh luôn sáng.</summary>
        void UpdateRooms(float dt)
        {
            var rooms = OfficeLayout.Rooms;
            for (int i = 0; i < rooms.Length; i++)
            {
                bool on = rooms[i].zone == ZoneType.Lobby || rooms[i].zone == ZoneType.Hallway;
                if (!on)
                    foreach (var e in _env.employees)
                    {
                        if (!e.gameObject.activeSelf || !e.isPresent || _sentHome) continue;
                        var c = e.motor.Cell;
                        if (rooms[i].rect.Contains(c)) { on = true; break; }
                    }
                _lit[i + 1] = Mathf.MoveTowards(_lit[i + 1], on ? 1f : 0f, dt * 2.5f);
            }
        }

        /// <summary>Đèn chớp tắt khoảng 1,4 giây rồi tắt hẳn; có điện lại thì nháy hai nhịp rồi sáng. Trả về true nếu có phòng đang tối.</summary>
        bool UpdateOutage()
        {
            bool any = false;
            float now = Time.unscaledTime;
            for (int i = 0; i < OfficeLayout.Rooms.Length; i++)
            {
                var z = OfficeLayout.Rooms[i].zone;
                bool on = _env.events != null && _env.events.OutageLeft(z) >= 0f;
                if (on != _cutOn[i + 1]) { _cutOn[i + 1] = on; _cutSince[i + 1] = now; }
                float t = now - _cutSince[i + 1];
                _cut[i + 1] = on ? (t < 1.4f ? (Mathf.Repeat(t * (4f + t * 3f), 1f) < 0.55f ? 1f : 0.1f) : 1f)
                                 : (_cutSince[i + 1] > 0f && t < 0.7f ? (Mathf.Repeat(t * 4.3f, 1f) < 0.5f ? 0f : 0.8f) : 0f);
                any |= _cut[i + 1] > 0f;
            }
            foreach (var a in _alarms)
            {
                float t = now - _cutSince[a.room];
                float pulse = _cutOn[a.room] && t > 1.2f ? 0.5f + 0.5f * Mathf.Sin(now * 4.2f) : 0f;
                SetAlpha(a.glow, pulse * 0.55f);
                SetAlpha(a.lamp, _cutOn[a.room] && t > 1.2f ? 0.5f + pulse * 1.6f : 0f);
            }
            return any;
        }

        /// <summary>Độ tối do mất điện của một khu (0–1), cho bài test.</summary>
        public float CutOf(ZoneType z)
        {
            for (int i = 0; i < OfficeLayout.Rooms.Length; i++) if (OfficeLayout.Rooms[i].zone == z) return _cut[i + 1];
            return 0f;
        }

        void Paint()
        {
            int n = OfficeLayout.Rooms.Length;
            var baseCol = new Color[n + 2];
            baseCol[0] = _outside;
            for (int i = 0; i < n; i++) baseCol[i + 1] = Color.Lerp(Color.Lerp(_dim, _inside, _lit[i + 1]), CutTone, _cut[i + 1]);
            baseCol[n + 1] = Color.Lerp(_inside, _dim, 0.18f);
            float k = Mathf.Clamp01((Night - 0.12f) / 0.5f);
            for (int p = 0; p < _px.Length; p++)
            {
                int a = _area[p];
                var c = baseCol[a];
                float r = c.r, g = c.g, b = c.b;
                if (a > 0)
                {
                    if (_vig[p] > 0)
                    {
                        float v = _vig[p] / 255f * Night * (a <= n ? _lit[a] * (1f - _cut[a]) : 0f);
                        r *= 1f - 0.17f * v; g *= 1f - 0.23f * v; b *= 1f - 0.31f * v;
                    }
                    if (_lamp[p] > 0 && k > 0f && _cut[a] < 0.5f) Lighten(ref r, ref g, ref b, LampWarm, _lamp[p] / 255f * k);
                }
                if (_street[p] > 0 && k > 0f && a == 0) Lighten(ref r, ref g, ref b, StreetWarm, _street[p] / 255f * k);
                _px[p] = new Color32((byte)(r * 255f), (byte)(g * 255f), (byte)(b * 255f), 255);
            }
            _tex.SetPixels32(_px);
            _tex.Apply(false);
        }

        static void Lighten(ref float r, ref float g, ref float b, Color c, float a)
        {
            r = Mathf.Max(r, r + (c.r - r) * a); g = Mathf.Max(g, g + (c.g - g) * a); b = Mathf.Max(b, b + (c.b - b) * a);
        }

        /// <summary>Vệt nắng qua cửa sổ: ngắn lúc trưa, dài và cam vào sáng sớm / chiều muộn; sáng ngả tây, chiều ngả đông.</summary>
        void UpdateBeams()
        {
            float h = Mathf.Repeat(Hour, 24f);
            bool on = h > 6.1f && h < 18.4f;
            float p = Mathf.Clamp01((h - 6f) / 12f), elev = Mathf.Sin(p * Mathf.PI);
            float len = Mathf.Clamp(18f + (1f - elev) * 70f, 18f, 88f) / 16f;
            float skew = Mathf.Clamp(-Mathf.Cos(p * Mathf.PI) * 0.9f, -0.9f, 0.9f);
            float edge = Mathf.Min(Mathf.Clamp01((h - 6.1f) / 0.6f), Mathf.Clamp01((18.4f - h) / 0.6f));
            float golden = Mathf.Max(0f, Mathf.Max(1f - Mathf.Abs(h - 7.2f) / 1.6f, 1f - Mathf.Abs(h - 17.2f) / 1.6f));
            float alpha = edge * (0.12f + 0.2f * golden) * 0.55f;
            var col = Color.Lerp(C(255, 226, 160), C(255, 150, 64), _warm);
            foreach (var b in _beams)
            {
                b.mr.enabled = on;
                if (!on) continue;
                // Không cho nắng xuyên tường: rút ngắn khi chạm mép phòng.
                float l = Mathf.Min(len, b.top - b.room.yMin);
                if (skew < 0f) l = Mathf.Min(l, (b.x - b.room.xMin) / -skew); else if (skew > 0f) l = Mathf.Min(l, (b.room.xMax - b.x - b.w) / skew);
                l = Mathf.Max(0.2f, l);
                float dx = skew * l;
                b.mesh.vertices = new[] { new Vector3(b.x, b.top), new Vector3(b.x + b.w, b.top), new Vector3(b.x + b.w + dx, b.top - l), new Vector3(b.x + dx, b.top - l) };
                var c0 = new Color(col.r, col.g, col.b, alpha * 0.9f);
                var c1 = new Color(col.r, col.g, col.b, 0f);
                b.mesh.colors = new[] { c0, c0, c1, c1 };
                b.mesh.RecalculateBounds();
            }
        }

        void UpdateFlies()
        {
            float k = Mathf.Clamp01((Night - 0.6f) / 0.4f), t = Time.unscaledTime;
            foreach (var f in _flies)
            {
                float on = Mathf.Sin(t * f.blink + f.ph * 3f);
                float a = k <= 0f || on <= 0.2f ? 0f : Mathf.Pow((on - 0.2f) / 0.8f, 2f) * k;
                SetAlpha(f.t, a);
                f.t.localPosition = f.home + new Vector2(Mathf.Sin(t * f.sx + f.ph) * 0.45f, Mathf.Cos(t * f.sy + f.ph * 1.7f) * 0.25f);
            }
        }
    }
}
