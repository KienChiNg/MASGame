using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MASGame
{
    /// <summary>
    /// Những thứ nổi trên bản đồ, luôn sắc nét ở mọi mức zoom: biển tên phòng, nhãn tên nhân viên và bong bóng thoại / hoạt động.
    /// Mọi thứ tranh nhau chỗ trên màn hình: đặt theo thứ tự ưu tiên, cái đến sau thu lại chỉ còn icon hoặc ẩn đi.
    /// Ở mức toàn cảnh, mỗi phòng chỉ hiện chữ của một bong bóng (tối đa 4), còn lại là icon. Quy tắc và kích thước theo overlay.ts của Habblaud (MIT).
    /// </summary>
    [DefaultExecutionOrder(50)]   // sau CameraFit
    public class WorldOverlay : MonoBehaviour
    {
        const float BubbleH = 27, BubbleMaxW = 290, LabelH = 20;
        const float SaySeconds = 3.5f, RecentSeconds = 4f;

        enum Tone { Info, Say, Alert }

        class Bubble
        {
            public RectTransform rt, tail;
            public Image bg, ring, tailImg, icon;
            public Text text;
            public CanvasGroup group;
            // dữ liệu khung hình
            public Vector2 head;
            public string iconName, msg;
            public Tone tone;
            public int prio, room;
            public float alpha, changed;
            public bool chip;
        }

        class Label { public RectTransform rt; public Image bg, dot; public Text text; public Employee who; public float w; }
        class Pill { public RectTransform rt; public Image bg, bolt; public GameObject boltPlate; public string name; public Text text, count; public Image countBg; public string shown; public OfficeLayout.Room room; public bool work; public float nameW; }
        class Speech { public string icon, text; public float at; }
        class Act { public string text, icon; public float at = -99f; }

        OfficeEnvironment _env;
        GameHUD _hud;
        RectTransform _root, _marker;
        readonly List<Bubble> _bubbles = new List<Bubble>();
        readonly List<Bubble> _live = new List<Bubble>();
        readonly List<Label> _labels = new List<Label>();
        readonly List<Pill> _pills = new List<Pill>();
        readonly List<Rect> _placed = new List<Rect>();
        readonly Dictionary<Employee, Speech> _says = new Dictionary<Employee, Speech>();
        readonly Dictionary<Employee, Act> _acts = new Dictionary<Employee, Act>();
        ClientVisitors _clients;
        int _used;
        float _scale = 1f;
        Vector2 _half;
        Camera _cam;

        public static WorldOverlay Create(Transform canvas, OfficeEnvironment env, GameHUD hud)
        {
            var rt = UIFactory.Rect(canvas, "WorldOverlay", Vector2.zero, Vector2.one);
            var o = rt.gameObject.AddComponent<WorldOverlay>();
            o._root = rt;
            o._env = env;
            o._hud = hud;
            o._clients = env.GetComponentInChildren<ClientVisitors>(true);
            o.Build();
            return o;
        }

        static Color Accent(ZoneType z) => z switch
        {
            ZoneType.WorkArea1 => UIFactory.Rgb(92, 158, 240),
            ZoneType.WorkArea2 => UIFactory.Rgb(95, 201, 125),
            _ => UIFactory.Rgb(242, 179, 61),
        };

        void Build()
        {
            foreach (var r in OfficeLayout.Rooms)
            {
                if (r.zone == ZoneType.Hallway) continue;
                bool work = r.zone == ZoneType.WorkArea1 || r.zone == ZoneType.WorkArea2 || r.zone == ZoneType.MeetingRoom;
                var bg = UIFactory.Rounded(UIFactory.Box(_root, "Pill", Vector2.one * 0.5f, Vector2.one * 0.5f, UIFactory.Rgb(22, 27, 40, work ? 0.9f : 0.66f)), 8);
                bg.raycastTarget = false;
                var p = new Pill { rt = bg.rectTransform, bg = bg, room = r, work = work, name = work ? $"<b>{r.name}</b>" : r.name };
                if (work)
                {
                    var st = UIFactory.Rounded(UIFactory.Box(bg.transform, "Stripe", Vector2.zero, new Vector2(0, 1), Accent(r.zone), Vector2.zero, new Vector2(5, 0)), 2);
                    st.raycastTarget = false;
                }
                p.text = UIFactory.Label(bg.transform, work ? $"<b>{r.name}</b>" : r.name, work ? 15 : 13, TextAnchor.MiddleLeft, UIFactory.Rgb(243, 245, 250));
                p.text.horizontalOverflow = HorizontalWrapMode.Overflow;
                p.text.rectTransform.offsetMin = new Vector2(work ? 13 : 9, 0);
                p.nameW = p.text.preferredWidth;
                if (work)
                {
                    p.countBg = UIFactory.Rounded(UIFactory.Box(bg.transform, "Count", new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Color(1, 1, 1, 0.16f)), 5);
                    p.countBg.raycastTarget = false;
                    p.countBg.rectTransform.sizeDelta = new Vector2(20, 18);
                    p.countBg.rectTransform.anchoredPosition = new Vector2(-15, 0);
                    p.count = UIFactory.Label(p.countBg.transform, "", 13, TextAnchor.MiddleCenter);
                }
                var plate = UIFactory.Rounded(UIFactory.Box(bg.transform, "Bolt", new Vector2(0, 0.5f), new Vector2(0, 0.5f), UIFactory.Rgb(40, 30, 12)), 5);
                plate.raycastTarget = false;
                plate.rectTransform.sizeDelta = new Vector2(24, 24);
                plate.rectTransform.anchoredPosition = new Vector2(18, 0);
                p.boltPlate = plate.gameObject;
                p.bolt = UIFactory.Box(plate.transform, "Icon", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Color.white);
                p.bolt.preserveAspect = true;
                p.bolt.raycastTarget = false;
                p.bolt.rectTransform.sizeDelta = new Vector2(19, 19);
                p.boltPlate.SetActive(false);
                p.shown = p.name;
                _pills.Add(p);
            }
            foreach (var e in _env.employees)
            {
                var bg = UIFactory.Rounded(UIFactory.Box(_root, "Name", Vector2.one * 0.5f, Vector2.one * 0.5f, UIFactory.Rgb(22, 26, 38, 0.82f)), 9);
                bg.raycastTarget = false;
                var l = new Label { rt = bg.rectTransform, bg = bg, who = e };
                l.dot = UIFactory.Rounded(UIFactory.Box(bg.transform, "Dot", new Vector2(0, 0.5f), new Vector2(0, 0.5f), Color.white), 4);
                l.dot.raycastTarget = false;
                l.dot.rectTransform.sizeDelta = new Vector2(9, 9);
                l.dot.rectTransform.anchoredPosition = new Vector2(10, 0);
                l.text = UIFactory.Label(bg.transform, $"<b>{e.displayName}</b>", 13, TextAnchor.MiddleLeft, UIFactory.Rgb(245, 247, 251));
                l.text.horizontalOverflow = HorizontalWrapMode.Overflow;
                l.text.rectTransform.offsetMin = new Vector2(18, 0);
                l.w = l.text.preferredWidth + 26;
                l.rt.sizeDelta = new Vector2(l.w, LabelH);
                _labels.Add(l);
            }
            var m = UIFactory.Label(_root, "▼", 26, TextAnchor.MiddleCenter, UIFactory.AccentText);
            _marker = m.rectTransform;
            _marker.anchorMin = _marker.anchorMax = Vector2.one * 0.5f;
            _marker.sizeDelta = new Vector2(40, 30);
            m.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.7f);
        }

        public void Say(Employee who, string icon, string text) => _says[who] = new Speech { icon = icon, text = text, at = Time.unscaledTime };

        // ------------------------------------------------------------------ mỗi khung hình

        Vector2 Screen2(Vector2 world) => ((Vector2)_cam.WorldToScreenPoint(world) - _half) / _scale;

        bool Overlaps(Rect r)
        {
            foreach (var p in _placed) if (p.Overlaps(r)) return true;
            return false;
        }

        // Sau CameraFit (cùng LateUpdate, thứ tự mặc định) để nhãn không trễ một khung khi kéo bản đồ.
        void LateUpdate()
        {
            _cam = Camera.main;
            if (_cam == null) return;
            _scale = _hud.Scale;
            _half = new Vector2(Screen.width, Screen.height) * 0.5f;
            _placed.Clear();
            _live.Clear();
            _used = 0;
            bool close = _hud.Cam == null || _hud.Cam.RelativeZoom > 1.6f;

            DrawPills();
            foreach (var l in _labels) Collect(l.who);
            CollectClients();
            if (!close) Ration();

            _live.Sort((a, b) => b.prio != a.prio ? b.prio.CompareTo(a.prio) : b.changed.CompareTo(a.changed));
            foreach (var b in _live) PlaceBubble(b);
            // ưu tiên cao vẽ sau (nằm trên)
            for (int i = _live.Count - 1; i >= 0; i--) _live[i].rt.SetAsLastSibling();
            for (int i = _used; i < _bubbles.Count; i++) _bubbles[i].rt.gameObject.SetActive(false);
            DrawLabels();
        }

        void DrawPills()
        {
            float H = _env.grid.height;
            Vector2 o = _env.transform.position;
            foreach (var p in _pills)
            {
                var r = p.room.rect;
                int n = 0;
                if (p.work)
                {
                    foreach (var e in _env.employees) if (GameHUD.Visible(e) && r.Contains(e.motor.Cell)) n++;
                    p.countBg.gameObject.SetActive(n > 0);
                    p.count.text = n.ToString();
                }
                float w = p.nameW + (p.work ? 22 + (n > 0 ? 24 : 0) : 18), h = p.work ? 26 : 21;
                // Mất điện: biển tên phòng thành biển cảnh báo vàng nhấp nháy, có đếm ngược.
                float left = _env.events != null ? _env.events.OutageLeft(p.room.zone) : -1f;
                bool cut = left >= 0f;
                string want = cut ? $"<b>MẤT ĐIỆN</b>  còn {GameHUD.Duration(left)}" : p.name;
                if (p.shown != want)
                {
                    p.shown = want;
                    p.text.text = want;
                    p.text.color = cut ? UIFactory.Rgb(48, 30, 0) : UIFactory.Rgb(243, 245, 250);
                    p.text.rectTransform.offsetMin = new Vector2(cut ? 36 : p.work ? 13 : 9, 0);
                    p.nameW = p.text.preferredWidth;
                    p.bolt.sprite = _hud.WorldIcon("lightning");
                    p.boltPlate.SetActive(cut);
                }
                if (cut)
                {
                    p.countBg.gameObject.SetActive(false);
                    w = p.nameW + 48;
                    h = 32;
                }
                p.bg.color = cut ? Color.Lerp(UIFactory.Rgb(255, 207, 74), UIFactory.Rgb(255, 140, 60), 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 4.2f)) : UIFactory.Rgb(22, 27, 40, p.work ? 0.9f : 0.66f);
                var c = Screen2(o + new Vector2(r.x + r.width * 0.5f, H - r.y + 1.75f)) + Vector2.up * (h * 0.5f + 1f);
                p.rt.sizeDelta = new Vector2(Mathf.Round(w), h);
                p.rt.anchoredPosition = new Vector2(Mathf.Round(c.x), Mathf.Round(c.y));
                _placed.Add(new Rect(c.x - w * 0.5f, c.y - h * 0.5f, w, h));
            }
        }

        static int RoomIndex(Vector2Int cell)
        {
            for (int i = 0; i < OfficeLayout.Rooms.Length; i++) if (OfficeLayout.Rooms[i].rect.Contains(cell)) return i;
            return -1;
        }

        void Collect(Employee e)
        {
            if (!GameHUD.Visible(e)) return;
            float now = Time.unscaledTime;
            if (!_acts.TryGetValue(e, out var act)) _acts[e] = act = new Act();
            var t = e.CurrentTicket;
            string text = e.activity switch
            {
                Activity.Working => t != null && !t.IsDone ? (t.IsClient ? $"Tiếp khách #{t.id}" : $"Làm {t.type} #{t.id}") : null,
                Activity.Reviewing => "Đang review",
                Activity.Resting => "Uống cà phê, nghỉ",
                Activity.Socializing => "Giải trí",
                Activity.Meeting => "Đang họp",
                _ => null,
            };
            string icon = GameHUD.ActivityIcon(e);
            if (text != act.text) { act.text = text; act.icon = icon; act.at = now; }

            bool selected = e == _hud.Selected;
            Vector2 head = (Vector2)e.transform.position + Vector2.up * 1.95f;
            int room = RoomIndex(e.motor.Cell);
            if (_says.TryGetValue(e, out var s) && now - s.at < SaySeconds)
            {
                float a = Mathf.Min(1f, Mathf.Min((now - s.at) / 0.12f, (SaySeconds - now + s.at) / 0.3f));
                Add(head, s.icon, s.text, s.icon == "alert" ? Tone.Alert : Tone.Say, selected ? 95 : s.icon == "alert" ? 85 : 60, room, a, s.at);
                return;
            }
            if (e.stress > 80f && e.activity != Activity.Meeting) { Add(head, "sweat", "Căng thẳng quá", Tone.Alert, 80, room, 1f, act.at); return; }
            if (act.text == null) return;
            if (selected) Add(head, act.icon, t != null && !t.IsDone && e.activity == Activity.Working ? $"{act.text} · {t.Progress01 * 100f:0}%" : act.text, Tone.Info, 90, room, 1f, act.at);
            else if (e.activity == Activity.Working || e.activity == Activity.Reviewing || now - act.at < RecentSeconds)
                Add(head, act.icon, act.text, Tone.Info, now - act.at < RecentSeconds ? 50 : 30, room, 1f, act.at);
        }

        void CollectClients()
        {
            if (_clients == null) return;
            foreach (var (ticket, pos, inside) in _clients.Waiting())
            {
                if (!inside) continue;
                float left = ticket.deadline - _env.clock.Now;
                Add(pos + Vector2.up * 1.95f, "wave", left < 1f ? "Sắp bỏ về!" : "Đang chờ tiếp", Tone.Alert, 88, -2, 1f, ticket.createdTime);
            }
        }

        void Add(Vector2 world, string icon, string msg, Tone tone, int prio, int room, float alpha, float changed)
        {
            var head = Screen2(world);
            if (Mathf.Abs(head.x) > _root.rect.width * 0.5f + 100f || Mathf.Abs(head.y) > _root.rect.height * 0.5f + 60f) return;
            if (_used == _bubbles.Count) _bubbles.Add(Make());
            var b = _bubbles[_used++];
            b.head = head; b.iconName = icon; b.msg = msg; b.tone = tone; b.prio = prio; b.room = room; b.alpha = alpha; b.changed = changed; b.chip = false;
            _live.Add(b);
        }

        /// <summary>Toàn cảnh: mỗi phòng một bong bóng có chữ, tối đa 4; còn lại chỉ icon.</summary>
        void Ration()
        {
            _live.Sort((a, b) => b.prio != a.prio ? b.prio.CompareTo(a.prio) : b.changed.CompareTo(a.changed));
            int total = 0, mask = 0;
            foreach (var b in _live)
            {
                if (b.prio >= 80) continue;
                int bit = 1 << (b.room + 2);
                if (total < 4 && (mask & bit) == 0) { total++; mask |= bit; }
                else b.chip = true;
            }
        }

        static Sprite s_tail;

        Bubble Make()
        {
            var rt = UIFactory.Rect(_root, "Bubble", Vector2.one * 0.5f, Vector2.one * 0.5f);
            var b = new Bubble { rt = rt, group = rt.gameObject.AddComponent<CanvasGroup>() };
            b.group.blocksRaycasts = false;
            b.group.interactable = false;
            var shadow = UIFactory.Rounded(UIFactory.Box(rt, "Shadow", Vector2.zero, Vector2.one, UIFactory.Rgb(16, 20, 32, 0.25f), new Vector2(0, -3), new Vector2(0, -3)), 9);
            shadow.raycastTarget = false;
            if (s_tail == null)
            {
                const int w = 12, h = 8;
                var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float half = (y + 0.5f) / h * (w / 2f);   // nhọn ở dưới
                    t.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(half - Mathf.Abs(x + 0.5f - w / 2f) + 0.5f)));
                }
                t.Apply();
                s_tail = Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(0.5f, 1f));
            }
            b.tailImg = UIFactory.Box(rt, "Tail", new Vector2(0.5f, 0), new Vector2(0.5f, 0), Color.white);
            b.tailImg.sprite = s_tail;
            b.tailImg.raycastTarget = false;
            b.tail = b.tailImg.rectTransform;
            b.tail.pivot = new Vector2(0.5f, 1);
            b.tail.sizeDelta = new Vector2(12, 8);
            b.bg = UIFactory.Rounded(UIFactory.Box(rt, "Bg", Vector2.zero, Vector2.one, Color.white), 9);
            b.bg.raycastTarget = false;
            b.ring = UIFactory.Ring(rt, Color.black, 9);
            b.icon = UIFactory.Box(rt, "Icon", new Vector2(0, 0.5f), new Vector2(0, 0.5f), Color.white);
            b.icon.preserveAspect = true;
            b.icon.raycastTarget = false;
            b.icon.rectTransform.sizeDelta = new Vector2(17, 17);
            b.text = UIFactory.Label(rt, "", 15, TextAnchor.MiddleLeft);
            b.text.horizontalOverflow = HorizontalWrapMode.Overflow;
            b.text.rectTransform.offsetMin = new Vector2(30, 1);
            return b;
        }

        static readonly Dictionary<string, float> s_width = new Dictionary<string, float>();

        float Fill(Bubble b)
        {
            bool icon = _hud.WorldIcon(b.iconName) != null;
            if (b.chip) return 30f;
            if (b.text.text != b.msg) b.text.text = b.msg;
            if (!s_width.TryGetValue(b.msg, out float tw))
            {
                if (s_width.Count > 600) s_width.Clear();
                s_width[b.msg] = tw = b.text.preferredWidth;
            }
            return Mathf.Min(BubbleMaxW, tw + (icon ? 39f : 18f));
        }

        void PlaceBubble(Bubble b)
        {
            float w = Fill(b);
            float lim = _root.rect.width * 0.5f - 4f;
            Rect At(float width, float up) => new Rect(Mathf.Clamp(b.head.x - width * 0.5f, -lim, lim - width), b.head.y + 9f + up, width, BubbleH);
            var r = At(w, 0f);
            if (Overlaps(r))
            {
                if (b.prio >= 80 && !Overlaps(At(w, BubbleH + 6f))) r = At(w, BubbleH + 6f);   // cảnh báo: nhích lên một bậc
                else if (!b.chip)
                {
                    b.chip = true;
                    r = At(30f, 0f);
                }
                if (Overlaps(r) && b.prio < 80) { b.rt.gameObject.SetActive(false); return; }
            }
            _placed.Add(r);

            b.rt.gameObject.SetActive(true);
            b.rt.sizeDelta = new Vector2(Mathf.Round(r.width), BubbleH);
            b.rt.anchoredPosition = new Vector2(Mathf.Round(r.center.x), Mathf.Round(r.center.y));
            b.rt.localScale = Vector3.one * (b.tone == Tone.Alert ? 1f + Mathf.Sin(Time.unscaledTime * 6f) * 0.02f : 1f);
            b.group.alpha = b.alpha;
            var bg = b.tone == Tone.Alert ? UIFactory.Rgb(255, 207, 74) : b.tone == Tone.Say ? Color.white : UIFactory.Rgb(255, 253, 248);
            b.bg.color = bg;
            b.tailImg.color = bg;
            b.ring.color = b.tone == Tone.Alert ? UIFactory.Rgb(197, 143, 16) : UIFactory.Rgb(40, 48, 66, 0.30f);
            b.tail.anchoredPosition = new Vector2(Mathf.Clamp(b.head.x - r.center.x, -r.width * 0.5f + 12f, r.width * 0.5f - 12f), 1f);
            b.text.enabled = !b.chip;
            b.text.color = b.tone == Tone.Alert ? UIFactory.Rgb(59, 42, 0) : UIFactory.Rgb(35, 42, 54);
            var sp = _hud.WorldIcon(b.iconName);
            b.icon.sprite = sp;
            b.icon.enabled = sp != null;
            b.icon.rectTransform.anchoredPosition = new Vector2(b.chip ? 15f : 17f, 0);
            b.text.rectTransform.offsetMin = new Vector2(sp != null ? 30f : 9f, 1);
        }

        void DrawLabels()
        {
            foreach (var l in _labels)
            {
                bool on = GameHUD.Visible(l.who);
                if (on)
                {
                    bool sel = l.who == _hud.Selected;
                    var c = Screen2((Vector2)l.who.transform.position + Vector2.down * 0.12f) + Vector2.down * (LabelH * 0.5f + 1f);
                    var r = new Rect(c.x - l.w * 0.5f, c.y - LabelH * 0.5f, l.w, LabelH);
                    if (Overlaps(r) && !sel) { var r2 = r; r2.y -= LabelH * 0.7f; if (Overlaps(r2)) on = false; else { r = r2; c.y -= LabelH * 0.7f; } }
                    if (on)
                    {
                        _placed.Add(r);
                        l.rt.anchoredPosition = new Vector2(Mathf.Round(c.x), Mathf.Round(c.y));
                        l.bg.color = sel ? UIFactory.Rgb(18, 96, 140, 0.95f) : UIFactory.Rgb(22, 26, 38, 0.82f);
                        l.dot.color = GameHUD.StatusColor(l.who);
                    }
                }
                if (l.rt.gameObject.activeSelf != on) l.rt.gameObject.SetActive(on);
            }
            var s = _hud.Selected;
            bool m = GameHUD.Visible(s);
            _marker.gameObject.SetActive(m);
            if (!m) return;
            _marker.anchoredPosition = Screen2((Vector2)s.transform.position + Vector2.up * 1.95f) + Vector2.up * (54f + Mathf.Sin(Time.unscaledTime * 5f) * 4f);
            _marker.SetAsLastSibling();
        }
    }
}
