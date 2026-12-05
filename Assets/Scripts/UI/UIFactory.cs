using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace MASGame
{
    /// <summary>Tiện ích dựng uGUI bằng code (không cần thiết kế tay trong scene).</summary>
    public static class UIFactory
    {
        // Bảng màu theo giao diện Habblaud (MIT): panel tối trong suốt, viền mảnh, chữ sáng.
        // Project dùng không gian màu tuyến tính: cùng một alpha, màu sáng phủ lên nền tối trông đậm hơn web rất nhiều.
        // White / Tint đổi alpha sao cho kết quả trên nền panel giống hệt cách trình duyệt trộn màu.
        public static Color White(float a) => Tint(255, 255, 255, a);

        public static Color Tint(int r, int g, int b, float a)
        {
            var c = Rgb(r, g, b, a);
            if (a <= 0f || a >= 1f || QualitySettings.activeColorSpace != ColorSpace.Linear) return c;
            float baseL = 0.10f, top = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            float want = Mathf.GammaToLinearSpace(baseL + (top - baseL) * a), bl = Mathf.GammaToLinearSpace(baseL), tl = Mathf.GammaToLinearSpace(top);
            c.a = tl - bl < 0.001f ? a : Mathf.Clamp01((want - bl) / (tl - bl));
            return c;
        }

        public static readonly Color Bg = Rgb(18, 21, 29, 0.98f);
        public static readonly Color Panel = Rgb(20, 24, 33, 0.99f);
        public static readonly Color Soft = White(0.055f);
        public static readonly Color Line = Tint(160, 176, 210, 0.17f);
        public static readonly Color LineStrong = Tint(160, 176, 210, 0.28f);
        public static readonly Color Row = Rgb(43, 49, 63);
        public static readonly Color Accent = Rgb(47, 127, 209);
        public static readonly Color AccentText = Rgb(124, 200, 255);
        public static readonly Color AccentOrange = Rgb(226, 138, 52);
        public static readonly Color Good = Rgb(58, 160, 104);
        public static readonly Color Bad = Rgb(255, 107, 107);
        public static readonly Color Text = Rgb(232, 236, 245);
        public static readonly Color Dim = Rgb(154, 164, 184);
        public static readonly Color Gold = Rgb(255, 215, 106);
        // Trạng thái
        public static readonly Color Working = Rgb(79, 209, 139), Waiting = Rgb(255, 181, 71), Idle = Rgb(139, 152, 179), Resting = Rgb(106, 168, 255), Social = Rgb(201, 182, 255);

        public static Color Rgb(int r, int g, int b, float a = 1f) => new Color(r / 255f, g / 255f, b / 255f, a);

        static Font s_font;

        public static Font Font
        {
            get
            {
                if (s_font != null) return s_font;
#if UNITY_WEBGL && !UNITY_EDITOR
                s_font = Resources.Load<Font>("Fonts/MASGameSans-Regular");   // trình duyệt không có phông hệ thống
                if (s_font != null) return s_font;
#endif
                try { s_font = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI", "Arial", "Tahoma" }, 16); } catch { }
                if (s_font == null) s_font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return s_font;
            }
        }

        public static Canvas Canvas(string name, int order = 0)
        {
            var go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var c = go.GetComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = order;
            var s = go.GetComponent<CanvasScaler>();
            s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            s.referenceResolution = new Vector2(1920, 1080);
            s.matchWidthOrHeight = 0.5f;
            EnsureEventSystem();
            return c;
        }

        public static void EnsureEventSystem()
        {
            if (UnityEngine.Object.FindFirstObjectByType<EventSystem>() != null) return;
            var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            // Game chơi bằng chuột và phím tắt riêng. Nếu để mặc định, Enter sẽ bấm lại nút vừa bấm chuột
            // (nhảy 2 bước hướng dẫn, đổi GẤP thành Thấp, mua thêm đồ...).
            es.GetComponent<EventSystem>().sendNavigationEvents = false;
            UnityEngine.Object.DontDestroyOnLoad(es);
        }

        public static RectTransform Rect(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 offMin = default, Vector2 offMax = default)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.offsetMin = offMin;
            rt.offsetMax = offMax;
            return rt;
        }

        public static Image Box(Transform parent, string name, Vector2 aMin, Vector2 aMax, Color color, Vector2 offMin = default, Vector2 offMax = default)
        {
            var rt = Rect(parent, name, aMin, aMax, offMin, offMax);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            return img;
        }

        public static Text Label(Transform parent, string text, int size = 18, TextAnchor align = TextAnchor.MiddleLeft, Color? color = null)
        {
            var rt = Rect(parent, "Text", Vector2.zero, Vector2.one);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Font;
            t.fontSize = size;
            t.alignment = align;
            t.color = color ?? Text;
            t.text = text;
            t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.raycastTarget = false;
            return t;
        }

        public static Button Button(Transform parent, string label, Action onClick, Color? color = null, int size = 18)
        {
            var go = new GameObject("Button", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.color = color ?? Accent;
            Rounded(img, 8);
            var b = go.GetComponent<Button>();
            var cb = b.colors;
            cb.highlightedColor = new Color(1.15f, 1.15f, 1.15f, 1f);
            cb.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            cb.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.6f);
            b.colors = cb;
            if (onClick != null) b.onClick.AddListener(() => onClick());
            var t = Label(go.transform, label, size, TextAnchor.MiddleCenter);
            t.rectTransform.offsetMin = new Vector2(6, 2);
            t.rectTransform.offsetMax = new Vector2(-6, -2);
            return b;
        }

        // ------------------------------------------------------------------ bo góc, panel, icon, font pixel

        static readonly System.Collections.Generic.Dictionary<int, Sprite> s_round = new System.Collections.Generic.Dictionary<int, Sprite>();
        static readonly System.Collections.Generic.Dictionary<string, Sprite> s_icons = new System.Collections.Generic.Dictionary<string, Sprite>();

        /// <summary>Sprite 9 mảnh bo góc; ring > 0 = chỉ vẽ viền dày ring pixel.</summary>
        static Sprite Round(int radius, int ring)
        {
            int key = radius * 16 + ring;
            if (s_round.TryGetValue(key, out var sp) && sp != null) return sp;
            int n = radius * 2 + 4;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = Mathf.Max(0f, Mathf.Max(radius - (x + 0.5f), x + 0.5f - (n - radius))), dy = Mathf.Max(0f, Mathf.Max(radius - (y + 0.5f), y + 0.5f - (n - radius)));
                // khoảng cách vào trong tính từ mép bo
                float inside = dx > 0f || dy > 0f ? radius - Mathf.Sqrt(dx * dx + dy * dy) : radius;
                inside = Mathf.Min(inside, Mathf.Min(Mathf.Min(x + 0.5f, n - x - 0.5f), Mathf.Min(y + 0.5f, n - y - 0.5f)));
                float a = Mathf.Clamp01(inside + 0.5f);
                if (ring > 0) a *= Mathf.Clamp01(ring + 0.5f - inside);
                px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
            t.SetPixels32(px);
            t.Apply();
            int bd = radius + 1;
            return s_round[key] = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(bd, bd, bd, bd));
        }

        public static Image Rounded(Image img, int radius)
        {
            img.sprite = Round(radius, 0);
            img.type = Image.Type.Sliced;
            return img;
        }

        public static Image Ring(Transform parent, Color color, int radius, int thickness = 1)
        {
            var img = Box(parent, "Line", Vector2.zero, Vector2.one, color);
            img.sprite = Round(radius, thickness);
            img.type = Image.Type.Sliced;
            img.raycastTarget = false;
            var le = img.gameObject.AddComponent<LayoutElement>();
            le.ignoreLayout = true;
            return img;
        }

        /// <summary>Panel nổi: nền tối trong, góc bo 12, viền mảnh.</summary>
        public static Image Card(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 offMin, Vector2 offMax, Color? bg = null, int radius = 12)
        {
            var img = Rounded(Box(parent, name, aMin, aMax, bg ?? Bg, offMin, offMax), radius);
            Ring(img.transform, Line, radius);
            return img;
        }

        static Font s_pixelFont;
        public static Font PixelFont => s_pixelFont != null ? s_pixelFont : (s_pixelFont = Resources.Load<Font>("Fonts/VT323-Regular"));

        /// <summary>Nhãn cố định bằng font pixel (VT323, có đủ dấu tiếng Việt).</summary>
        public static Text Title(Transform parent, string text, int size, TextAnchor align = TextAnchor.MiddleLeft, Color? color = null)
        {
            var t = Label(parent, text, size, align, color);
            if (PixelFont != null) t.font = PixelFont;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        public static Sprite IconSprite(string name)
        {
            if (s_icons.TryGetValue(name, out var sp) && sp != null) return sp;
            var t = Resources.Load<Texture2D>("UI/" + name);
            if (t == null) { Debug.LogWarning("[UI] thiếu icon " + name); return null; }
            t.filterMode = FilterMode.Point;
            return s_icons[name] = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        }

        public static Image Icon(Transform parent, string name, float size, Color color)
        {
            var img = Box(parent, "Icon", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), color);
            img.sprite = IconSprite(name);
            img.preserveAspect = true;
            img.raycastTarget = false;
            img.rectTransform.sizeDelta = new Vector2(size, size);
            return img;
        }

        public static Button IconButton(Transform parent, string icon, Action onClick, float size = 40)
        {
            var b = Button(parent, "", onClick, new Color(1f, 1f, 1f, 0f), 12);
            Size(b, size, size);
            Icon(b.transform, icon, 20, Dim);
            var cb = b.colors;   // nền trong suốt: sáng nhẹ khi rê chuột
            b.transition = Selectable.Transition.None;
            b.gameObject.AddComponent<HoverTint>().Set(b.image, new Color(1f, 1f, 1f, 0f), White(0.09f));
            return b;
        }

        /// <summary>Chip vuông một chữ cái, màu theo loại (như chip tài khoản của Habblaud).</summary>
        public static Image Chip(Transform parent, string letter, Color color, float size)
        {
            var img = Rounded(Box(parent, "Chip", new Vector2(0, 0.5f), new Vector2(0, 0.5f), color), 5);
            img.raycastTarget = false;
            img.rectTransform.sizeDelta = new Vector2(size, size);
            var t = Label(img.transform, $"<b>{letter}</b>", Mathf.RoundToInt(size * 0.66f), TextAnchor.MiddleCenter, Rgb(18, 21, 29));
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return img;
        }

        static Sprite s_seg;
        /// <summary>Thanh chia đoạn (4 px đầy, 1 px hở). Trả về phần đầy; đặt giá trị bằng <see cref="SetMeter"/>.</summary>
        public static Image Meter(Transform parent, Vector2 aMin, Vector2 aMax, Vector2 offMin, Vector2 offMax, Color color)
        {
            var track = Rounded(Box(parent, "Meter", aMin, aMax, White(0.09f), offMin, offMax), 2);
            track.raycastTarget = false;
            if (s_seg == null)
            {
                var t = new Texture2D(5, 4, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
                var px = new Color32[20];
                for (int i = 0; i < 20; i++) px[i] = new Color32(255, 255, 255, (byte)(i % 5 == 4 ? 0 : 255));
                t.SetPixels32(px);
                t.Apply();
                s_seg = Sprite.Create(t, new Rect(0, 0, 5, 4), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            }
            var fill = Box(track.transform, "Fill", Vector2.zero, new Vector2(0, 1), color);
            fill.sprite = s_seg;
            fill.type = Image.Type.Tiled;
            fill.raycastTarget = false;
            return fill;
        }

        public static void SetMeter(Image fill, float v01)
        {
            float w = ((RectTransform)fill.transform.parent).rect.width;
            float v = w > 10f ? Mathf.Round(Mathf.Clamp01(v01) * w / 5f) * 5f / w : Mathf.Clamp01(v01);
            fill.rectTransform.anchorMax = new Vector2(v01 > 0.004f ? Mathf.Max(v, 5f / Mathf.Max(5f, w)) : 0f, 1f);
        }

        public static void SetLabel(Button b, string label) => b.GetComponentInChildren<Text>().text = label;

        public static VerticalLayoutGroup VList(Transform t, float spacing = 6, int pad = 8, bool expandHeight = false)
        {
            var v = t.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = spacing;
            v.padding = new RectOffset(pad, pad, pad, pad);
            v.childControlWidth = true;
            v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = expandHeight;
            return v;
        }

        public static HorizontalLayoutGroup HList(Transform t, float spacing = 6, int pad = 6)
        {
            var h = t.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = spacing;
            h.padding = new RectOffset(pad, pad, pad, pad);
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = true;
            return h;
        }

        public static LayoutElement Size(Component c, float prefW = -1, float prefH = -1, float flexW = -1)
        {
            var le = c.GetComponent<LayoutElement>();
            if (le == null) le = c.gameObject.AddComponent<LayoutElement>();   // không dùng ??: Unity trả "fake null"
            if (prefW >= 0) le.preferredWidth = prefW;
            if (prefH >= 0) { le.preferredHeight = prefH; le.minHeight = prefH; }
            if (flexW >= 0) le.flexibleWidth = flexW;
            return le;
        }

        /// <summary>Một khối nền trong layout, có chữ bên trong.</summary>
        public static Text RowText(Transform parent, string text, float height, Color bg, int size = 16)
        {
            var go = new GameObject("Row", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            go.GetComponent<Image>().color = bg;
            Size(go.transform, -1, height);
            var t = Label(go.transform, text, size);
            t.rectTransform.offsetMin = new Vector2(8, 2);
            t.rectTransform.offsetMax = new Vector2(-8, -2);
            return t;
        }

        public static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);
    }
}
