using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MASGame
{
    /// <summary>
    /// Các bảng nổi trên bản đồ, bố cục và kiểu dáng theo giao diện Habblaud (MIT): thanh trên, cột bên trái (bảng việc + nhân viên),
    /// nhật ký hoạt động ở dưới, bảng điều hành, và ngăn chi tiết nhân viên bên phải (GameHUD.Drawer.cs).
    /// Kích thước tính theo khung 1920×1080.
    /// </summary>
    public partial class GameHUD
    {
        const float TopH = 72, Gap = 12, SideW = 384, DrawerW = 432, FeedH = 228, FeedHead = 44, FeedW = 792;
        const int TicketRows = 17;

        public OfficeEnvironment env;
        public CameraFit cameraFit;

        class TicketRow { public Button button; public HoverTint hover; public Image stripe, fill, chip; public Text chipText, text, due; public CanvasGroup group; }
        class StaffRow { public Image bg; public HoverTint hover; public Image portrait, icon, dot, energy, stress; public Text name, info; public Button praise; }
        class FeedRow { public RectTransform rt; public Image face, icon, chip; public Text time, who, chipText, room, text; }
        struct FeedItem { public float hour; public Employee who; public TicketType? type; public string room, icon, text; public Color color; }

        Canvas _canvas;
        Text _clock, _stateText, _kanbanHeader, _money, _weekHead, _teamHead, _todayPct, _weekPct, _energyPct, _stressPct, _feedTicker, _staffCount;
        Image _stateDot, _dayBar, _todayBar, _weekBar, _energyBar, _stressBar, _ticketBar, _dayIcon;
        readonly Text[] _counter = new Text[5];
        HoverTint _clientTint;
        readonly List<TicketRow> _ticketRows = new List<TicketRow>();
        readonly List<Ticket> _rowTickets = new List<Ticket>();
        readonly List<StaffRow>[] _staffRows = { new List<StaffRow>(), new List<StaffRow>() };
        readonly List<Employee>[] _staffBound = { new List<Employee>(), new List<Employee>() };
        readonly List<Button> _speedButtons = new List<Button>();
        readonly List<float> _speedValues = new List<float>();
        readonly List<Button> _shopButtons = new List<Button>();
        readonly List<FeedRow> _feedRows = new List<FeedRow>();
        readonly List<FeedItem> _feed = new List<FeedItem>();
        readonly bool[] _typeHidden = new bool[4];
        readonly Image[] _typeFilter = new Image[4];
        readonly Text[] _deptHeader = new Text[2];
        InputField _search;
        ScrollRect _ticketScroll, _feedScroll;
        Button _meeting, _overtime, _early;
        Text _meetingText, _overtimeText, _earlyText;
        RectTransform _alert;
        Text _alertText, _loadText;
        Image _loadBg;
        int _forecastDay;
        RectTransform _side, _feedPanel, _actions, _feedBody, _modal, _toasts;
        Image _feedChevron;
        WorldOverlay _overlay;
        OutdoorScenery _outdoor;
        Employee _selected;
        Tutorial _tutorial;
        float _refresh, _speed = 1f;
        bool _paused, _sideOpen = true, _feedOpen = true, _feedDirty;

        bool TwoP => env.mode == GameMode.TwoPlayer;
        bool Blind => env.mode == GameMode.BlindTest;
        bool Typing => _search != null && _search.isFocused;

        // ------------------------------------------------------------------ dựng

        public void Build()
        {
            _canvas = UIFactory.Canvas("HUD", 10);
            var root = _canvas.transform;

            if (cameraFit != null)
            {
                cameraFit.interactive = true;
                if (_outdoor == null && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null) _outdoor = OutdoorScenery.Create(env, cameraFit);
            }

            _overlay = WorldOverlay.Create(root, env, this);
            BuildTopBar(root);
            if (TwoP) BuildTwoPlayerPanels(root);
            else
            {
                BuildSide(root);
                BuildFeed(root);
            }
            BuildActions(root);
            if (!TwoP) BuildDrawer(root);

            _toasts = UIFactory.Rect(root, "Toasts", new Vector2(0.5f, 1), new Vector2(0.5f, 1));
            _toasts.anchoredPosition = new Vector2(0, -TopH - 18);
            BuildAlert(root);
            _modal = UIFactory.Rect(root, "Modal", Vector2.zero, Vector2.one);

            env.board.MessagePosted += OnMessage;
            env.board.TicketAdded += OnTicketAdded;
            env.board.TicketCompleted += OnTicketDone;
            env.board.ClientLeft += OnClientGone;
            env.Notice += ShowNotice;
            if (env.events != null) env.events.EventStarted += OnEvent;
            env.DayFinished += OnDayFinished;
            UpdateInsets();

            // Bản FSM không xét mức ưu tiên nên không dạy chơi trên bản đó (trừ khi người chơi chọn nút hướng dẫn).
            if (env.mode == GameMode.Single && Tutorial.ShouldShow && (env.aiConfig != AIConfig.FSM || GameSettings.forceTutorial)) StartCoroutine(ShowTutorial());
        }

        System.Collections.IEnumerator ShowTutorial()
        {
            yield return null;   // đợi layout + camera khớp khung xong
            yield return null;
            _tutorial = Tutorial.Show(_canvas, env, this);
        }

        static RectTransform Group(Transform parent, float spacing = 1, int pad = 3)
        {
            var g = UIFactory.Rounded(UIFactory.Box(parent, "Group", Vector2.zero, Vector2.one, UIFactory.Soft), 10);
            UIFactory.Ring(g.transform, UIFactory.Line, 10);
            var h = UIFactory.HList(g.transform, spacing, pad);
            h.childAlignment = TextAnchor.MiddleCenter;
            return g.rectTransform;
        }

        void BuildTopBar(Transform root)
        {
            var top = UIFactory.Box(root, "Top", new Vector2(0, 1), new Vector2(1, 1), UIFactory.Bg, new Vector2(0, -TopH), Vector2.zero);
            UIFactory.Box(top.transform, "Edge", Vector2.zero, new Vector2(1, 0), UIFactory.Line, Vector2.zero, new Vector2(0, 1)).raycastTarget = false;
            // tiến độ ngày làm việc: vạch vàng dưới thanh trên
            _dayBar = UIFactory.Box(top.transform, "DayFill", Vector2.zero, new Vector2(0, 0), new Color(1f, 0.84f, 0.42f, 0.9f), Vector2.zero, new Vector2(0, 3));
            _dayBar.raycastTarget = false;

            var row = UIFactory.Rect(top.transform, "Row", Vector2.zero, Vector2.one, new Vector2(10, 8), new Vector2(-10, -8));
            UIFactory.HList(row, 12, 0);

            if (!TwoP) UIFactory.IconButton(row, "sidebar", () => { _sideOpen = !_sideOpen; _side.gameObject.SetActive(_sideOpen); UpdateInsets(); }, 40);

            // tên game + trạng thái
            var brand = UIFactory.Rect(row, "Brand", Vector2.zero, Vector2.one);
            UIFactory.Size(brand, 262);
            var mark = UIFactory.Rounded(UIFactory.Box(brand, "Mark", new Vector2(0, 0.5f), new Vector2(0, 0.5f), UIFactory.Rgb(36, 46, 72)), 9);
            mark.rectTransform.sizeDelta = new Vector2(44, 44);
            mark.rectTransform.anchoredPosition = new Vector2(22, 0);
            UIFactory.Icon(mark.transform, "office", 28, UIFactory.Rgb(242, 163, 58));
            var name = UIFactory.Title(brand, TwoP ? "Xanh <color=#f2a33a>vs</color> Cam" : "Văn Phòng <color=#f2a33a>Tác Nhân</color>", 27, TextAnchor.UpperLeft);
            name.rectTransform.offsetMin = new Vector2(54, 0);
            name.rectTransform.offsetMax = new Vector2(0, 3);
            var pill = UIFactory.Rounded(UIFactory.Box(brand, "State", Vector2.zero, Vector2.zero, UIFactory.Soft), 8);
            pill.rectTransform.pivot = Vector2.zero;
            pill.rectTransform.anchoredPosition = new Vector2(54, 0);
            pill.rectTransform.sizeDelta = new Vector2(200, 22);
            _stateDot = UIFactory.Rounded(UIFactory.Box(pill.transform, "Dot", new Vector2(0, 0.5f), new Vector2(0, 0.5f), UIFactory.Working), 2);
            _stateDot.rectTransform.sizeDelta = new Vector2(9, 9);
            _stateDot.rectTransform.anchoredPosition = new Vector2(11, 0);
            _clock = UIFactory.Label(pill.transform, "", 13);
            _clock.rectTransform.offsetMin = new Vector2(23, 0);

            // các con số
            var counters = Group(row);
            string[] labels = { "nhân viên", "đang làm", "đang nghỉ", "chờ nhận", "khách chờ" };
            Color[] cols = { UIFactory.Text, UIFactory.Working, UIFactory.Social, UIFactory.AccentText, UIFactory.Waiting };
            for (int i = 0; i < 5; i++)
            {
                var cell = UIFactory.Rounded(UIFactory.Box(counters, "Counter", Vector2.zero, Vector2.one, new Color(1, 1, 1, 0)), 8);
                UIFactory.Size(cell, 76);
                _counter[i] = UIFactory.Label(cell.transform, "0", 23, TextAnchor.UpperLeft, cols[i]);
                _counter[i].fontStyle = FontStyle.Bold;
                _counter[i].rectTransform.offsetMin = new Vector2(10, 0);
                _counter[i].rectTransform.offsetMax = new Vector2(0, 0);
                var l = UIFactory.Label(cell.transform, labels[i], 12, TextAnchor.LowerLeft, UIFactory.Dim);
                l.rectTransform.offsetMin = new Vector2(10, 3);
                if (i != 4) continue;
                _clientTint = cell.gameObject.AddComponent<HoverTint>();
                _clientTint.Set(cell, new Color(1, 1, 1, 0), UIFactory.White(0.08f));
                cell.gameObject.AddComponent<Button>().onClick.AddListener(FocusClient);
            }

            UIFactory.Size(UIFactory.Rect(row, "Spacer", Vector2.zero, Vector2.one), 4, -1, 1);

            // hai thẻ chỉ số
            var week = StatCard(row, "★", UIFactory.Rgb(242, 163, 58), out _weekHead, "Hôm nay", "Cả tuần", out _todayBar, out _todayPct, out _weekBar, out _weekPct);
            UIFactory.Size(week, 276);
            var team = StatCard(row, "$", UIFactory.Gold, out _teamHead, "Năng lượng", "Stress", out _energyBar, out _energyPct, out _stressBar, out _stressPct);
            UIFactory.Size(team, 276);

            var speed = Group(row);
            foreach (var (label, s) in new[] { ("", 0f), ("1x", 1f), ("2x", 2f), ("4x", 4f) })
            {
                var sb = UIFactory.Button(speed, label, () => SetSpeed(s), new Color(1, 1, 1, 0), 15);
                UIFactory.Size(sb, 42, 46);
                if (s == 0f) UIFactory.Icon(sb.transform, "pause", 16, UIFactory.Text);
                _speedButtons.Add(sb);
                _speedValues.Add(s);
            }

            var view = Group(row);
            UIFactory.IconButton(view, "overview", () => cameraFit.Overview());
            UIFactory.IconButton(view, "zoomOut", () => cameraFit.ZoomStep(-1));
            UIFactory.IconButton(view, "zoomIn", () => cameraFit.ZoomStep(1));

            var panels = Group(row);
            var day = UIFactory.IconButton(panels, "clock", () => { if (_outdoor != null) { _outdoor.Light.Cycle(); RefreshDayIcon(true); } });
            _dayIcon = day.transform.Find("Icon").GetComponent<Image>();
            if (!TwoP) UIFactory.IconButton(panels, "feed", ToggleFeed);
            UIFactory.IconButton(panels, "home", AskHome).name = "Home";
        }

        RectTransform StatCard(Transform parent, string letter, Color color, out Text head, string a, string b, out Image barA, out Text pctA, out Image barB, out Text pctB)
        {
            var card = UIFactory.Rounded(UIFactory.Box(parent, "StatCard", Vector2.zero, Vector2.one, UIFactory.Soft), 10);
            UIFactory.Ring(card.transform, UIFactory.Line, 10);
            var chip = UIFactory.Chip(card.transform, letter, color, 34);
            chip.rectTransform.sizeDelta = new Vector2(34, 46);
            chip.rectTransform.anchoredPosition = new Vector2(22, 0);
            head = UIFactory.Label(card.transform, "", 13, TextAnchor.UpperLeft);
            head.rectTransform.offsetMin = new Vector2(48, 0);
            head.rectTransform.offsetMax = new Vector2(-8, -3);
            (Image, Text) Line(string label, float y)
            {
                var l = UIFactory.Label(card.transform, label, 11, TextAnchor.MiddleLeft, UIFactory.Dim);
                Place(l.rectTransform, new Vector2(0, 0), new Vector2(0, 0), new Vector2(48, y), new Vector2(116, y + 14));
                var m = UIFactory.Meter(card.transform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(118, y + 3), new Vector2(-50, y + 11), UIFactory.Working);
                var t = UIFactory.Label(card.transform, "", 12, TextAnchor.MiddleRight);
                Place(t.rectTransform, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-48, y), new Vector2(-8, y + 14));
                return (m, t);
            }
            (barA, pctA) = Line(a, 20);
            (barB, pctB) = Line(b, 4);
            return card.rectTransform;
        }

        static void Place(RectTransform rt, Vector2 aMin, Vector2 aMax, Vector2 offMin, Vector2 offMax)
        {
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.offsetMin = offMin;
            rt.offsetMax = offMax;
        }

        // ------------------------------------------------------------------ cột bên trái

        static readonly (TicketType type, string letter, string name)[] Types =
            { (TicketType.Code, "C", "Code"), (TicketType.Design, "D", "Design"), (TicketType.Test, "T", "Test"), (TicketType.Client, "K", "Khách") };

        void BuildSide(Transform root)
        {
            var side = UIFactory.Card(root, "Side", Vector2.zero, new Vector2(0, 1), new Vector2(Gap, Gap), new Vector2(Gap + SideW, -TopH - Gap));
            _side = side.rectTransform;
            var v = UIFactory.VList(_side, 8, 10);

            var title = UIFactory.Title(Holder(_side, 24), "Văn phòng", 25);
            title.rectTransform.offsetMin = new Vector2(4, 0);

            // ô tìm kiếm
            var box = UIFactory.Rounded(UIFactory.Box(_side, "Search", Vector2.zero, Vector2.one, new Color(0, 0, 0, 0.28f)), 9);
            UIFactory.Size(box, -1, 36);
            UIFactory.Ring(box.transform, UIFactory.Line, 9);
            var si = UIFactory.Icon(box.transform, "search", 16, UIFactory.Dim);
            si.rectTransform.anchorMin = si.rectTransform.anchorMax = new Vector2(0, 0.5f);
            si.rectTransform.anchoredPosition = new Vector2(18, 0);
            var hint = UIFactory.Label(box.transform, "Tìm nhân viên hoặc việc", 14, TextAnchor.MiddleLeft, UIFactory.Dim);
            hint.rectTransform.offsetMin = new Vector2(36, 0);
            var txt = UIFactory.Label(box.transform, "", 14);
            txt.rectTransform.offsetMin = new Vector2(36, 0);
            txt.rectTransform.offsetMax = new Vector2(-34, 0);
            txt.supportRichText = false;
            _search = box.gameObject.AddComponent<InputField>();
            _search.textComponent = txt;
            _search.placeholder = hint;
            _search.targetGraphic = box;
            _search.transition = Selectable.Transition.None;
            _search.onValueChanged.AddListener(_ => Refresh());
            var key = UIFactory.Rounded(UIFactory.Box(box.transform, "Key", new Vector2(1, 0.5f), new Vector2(1, 0.5f), UIFactory.Soft), 4);
            key.rectTransform.sizeDelta = new Vector2(20, 20);
            key.rectTransform.anchoredPosition = new Vector2(-18, 0);
            key.raycastTarget = false;
            UIFactory.Label(key.transform, "/", 13, TextAnchor.MiddleCenter, UIFactory.Dim);

            // lọc theo loại việc
            var filters = Holder(_side, 30);
            var fh = UIFactory.HList(filters, 6, 0);
            fh.childForceExpandWidth = true;
            for (int i = 0; i < Types.Length; i++)
            {
                int k = i;
                var (type, letter, name) = Types[i];
                var f = UIFactory.Button(filters, name, () => { _typeHidden[k] = !_typeHidden[k]; Refresh(); }, UIFactory.Soft, 13);
                UIFactory.Size(f, 60, 30);
                UIFactory.Ring(f.transform, UIFactory.Line, 8);
                f.GetComponentInChildren<Text>().rectTransform.offsetMin = new Vector2(24, 0);
                var c = UIFactory.Chip(f.transform, letter, TypeColor(type), 18);
                c.rectTransform.anchoredPosition = new Vector2(15, 0);
                _typeFilter[i] = c;
            }

            BuildTicketCard(_side);
            BuildStaffCard(_side);
        }

        static RectTransform Holder(Transform parent, float h)
        {
            var r = UIFactory.Rect(parent, "Row", Vector2.zero, Vector2.one);
            UIFactory.Size(r, -1, h).flexibleHeight = 0;
            return r;
        }

        /// <summary>Khối có vạch màu bên trái, tên, số lượng (như khối "phòng" của Habblaud).</summary>
        RectTransform Section(Transform parent, string name, Color stripe, out Text head, out Text count)
        {
            var card = UIFactory.Rounded(UIFactory.Box(parent, "Section", Vector2.zero, Vector2.one, UIFactory.White(0.022f)), 10);
            UIFactory.Ring(card.transform, UIFactory.Line, 10);
            UIFactory.VList(card.transform, 2, 6);
            var h = Holder(card.transform, 24);
            var st = UIFactory.Rounded(UIFactory.Box(h, "Stripe", new Vector2(0, 0), new Vector2(0, 1), stripe, new Vector2(0, 3), new Vector2(4, -3)), 2);
            st.raycastTarget = false;
            head = UIFactory.Label(h, $"<b>{name}</b>", 16);
            head.rectTransform.offsetMin = new Vector2(12, 0);
            count = UIFactory.Label(h, "", 13, TextAnchor.MiddleRight, UIFactory.Dim);
            count.rectTransform.offsetMax = new Vector2(-4, 0);
            return card.rectTransform;
        }

        void BuildTicketCard(Transform parent)
        {
            var card = Section(parent, "Bảng việc", UIFactory.AccentText, out _, out _kanbanHeader);
            UIFactory.Size(card, -1, -1).flexibleHeight = 1;
            var barRow = Holder(card, 8);
            _ticketBar = UIFactory.Meter(barRow, Vector2.zero, Vector2.one, new Vector2(12, 1), new Vector2(-4, -1), UIFactory.Waiting);
            var hint = UIFactory.Label(Holder(card, 18), "Bấm một việc để đổi ưu tiên: Thấp, Thường, GẤP", 12, TextAnchor.MiddleLeft, UIFactory.Dim);
            hint.rectTransform.offsetMin = new Vector2(12, 0);

            var view = UIFactory.Box(card, "Viewport", Vector2.zero, Vector2.one, new Color(0, 0, 0, 0.001f));
            UIFactory.Size(view, -1, 60).flexibleHeight = 1;
            view.gameObject.AddComponent<RectMask2D>();
            var content = UIFactory.Rect(view.transform, "Content", new Vector2(0, 1), new Vector2(1, 1));
            content.pivot = new Vector2(0.5f, 1);
            UIFactory.VList(content, 2, 0);
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            _ticketScroll = Scroll(view, content);
            for (int i = 0; i < TicketRows; i++) AddTicketRow(content);
        }

        static ScrollRect Scroll(Image view, RectTransform content)
        {
            var s = view.gameObject.AddComponent<ScrollRect>();
            s.viewport = view.rectTransform;
            s.content = content;
            s.horizontal = false;
            s.movementType = ScrollRect.MovementType.Clamped;
            s.scrollSensitivity = 28;
            return s;
        }

        void AddTicketRow(Transform parent)
        {
            int index = _ticketRows.Count;
            var b = UIFactory.Button(parent, "", () => { if (index < _rowTickets.Count) env.CyclePriority(_rowTickets[index]); Refresh(); }, UIFactory.Soft, TwoP ? 12 : 13);
            UIFactory.Size(b, -1, 32);
            b.transition = Selectable.Transition.None;
            var row = new TicketRow { button = b, group = b.gameObject.AddComponent<CanvasGroup>(), hover = b.gameObject.AddComponent<HoverTint>() };
            row.hover.Set(b.image, UIFactory.Soft, UIFactory.White(0.11f));
            row.text = b.GetComponentInChildren<Text>();
            row.text.alignment = TextAnchor.MiddleLeft;
            row.text.horizontalOverflow = HorizontalWrapMode.Overflow;
            row.text.rectTransform.offsetMin = new Vector2(36, 0);
            row.text.rectTransform.offsetMax = new Vector2(-62, 0);
            // nền tiến độ (sau chữ) + vạch loại việc + chip chữ cái + hạn
            row.fill = UIFactory.Rounded(UIFactory.Box(b.transform, "Progress", Vector2.zero, new Vector2(0, 1), Color.clear), 8);
            row.fill.raycastTarget = false;
            row.fill.transform.SetSiblingIndex(0);
            row.stripe = UIFactory.Rounded(UIFactory.Box(b.transform, "Stripe", Vector2.zero, new Vector2(0, 1), Color.white, new Vector2(1, 6), new Vector2(4, -6)), 1);
            row.stripe.raycastTarget = false;
            row.chip = UIFactory.Chip(b.transform, "C", Color.white, 19);
            row.chip.rectTransform.anchoredPosition = new Vector2(20, 0);
            row.chipText = row.chip.GetComponentInChildren<Text>();
            row.due = UIFactory.Label(b.transform, "", 12, TextAnchor.MiddleRight, UIFactory.Dim);
            row.due.rectTransform.offsetMax = new Vector2(-8, 0);
            _ticketRows.Add(row);
        }

        void BuildStaffCard(Transform parent)
        {
            var card = Section(parent, "Nhân viên", UIFactory.Working, out _, out _staffCount);
            UIFactory.Size(card, -1, -1).flexibleHeight = 0;
            for (int i = 0; i < env.employees.Count; i++) AddStaffRow(card, 0);
        }

        void AddStaffRow(Transform parent, int dept)
        {
            int index = _staffRows[dept].Count;
            // Cả dòng là một nút: bấm để mở ngăn chi tiết.
            var card = UIFactory.Button(parent, "", () => { if (index < _staffBound[dept].Count) Select(_staffBound[dept][index]); }, new Color(1, 1, 1, 0));
            UIFactory.Size(card, -1, 50);
            card.transition = Selectable.Transition.None;
            Destroy(card.GetComponentInChildren<Text>().gameObject);
            var row = new StaffRow { bg = card.image, hover = card.gameObject.AddComponent<HoverTint>() };
            row.hover.Set(card.image, new Color(1, 1, 1, 0), UIFactory.White(0.07f));

            row.portrait = Avatar(card.transform, 40, out var frame);
            frame.anchorMin = frame.anchorMax = new Vector2(0, 0.5f);
            frame.anchoredPosition = new Vector2(26, 0);

            row.name = UIFactory.Label(card.transform, "", 15, TextAnchor.UpperLeft);
            row.name.rectTransform.offsetMin = new Vector2(54, 0);
            row.name.rectTransform.offsetMax = new Vector2(-92, -3);
            row.icon = UIFactory.Box(card.transform, "Act", new Vector2(0, 0), new Vector2(0, 0), Color.white);
            row.icon.preserveAspect = true;
            row.icon.raycastTarget = false;
            row.icon.rectTransform.sizeDelta = new Vector2(14, 14);
            row.icon.rectTransform.anchoredPosition = new Vector2(61, 18);
            row.info = UIFactory.Label(card.transform, "", 13, TextAnchor.LowerLeft, UIFactory.Dim);
            row.info.rectTransform.offsetMin = new Vector2(72, 10);
            row.info.rectTransform.offsetMax = new Vector2(-92, 0);

            // hai vạch mảnh: năng lượng (xanh) và stress (đỏ)
            Image Thin(float x0, float x1, Color c)
            {
                var tr = UIFactory.Box(card.transform, "Track", new Vector2(x0, 0), new Vector2(x1, 0), UIFactory.White(0.09f), new Vector2(x0 == 0f ? 54 : 2, 4), new Vector2(x1 == 1f ? -92 : -2, 7));
                tr.raycastTarget = false;
                var f = UIFactory.Box(tr.transform, "Fill", Vector2.zero, new Vector2(0, 1), c);
                f.raycastTarget = false;
                return f;
            }
            row.energy = Thin(0f, 0.45f, UIFactory.Working);
            row.stress = Thin(0.45f, 1f, UIFactory.Bad);

            row.praise = UIFactory.Button(card.transform, "Khen", () =>
            {
                if (index < _staffBound[dept].Count) env.Praise(_staffBound[dept][index]);
            }, UIFactory.Good, 13);
            Place((RectTransform)row.praise.transform, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-84, -14), new Vector2(-28, 14));
            row.dot = UIFactory.Rounded(UIFactory.Box(card.transform, "Dot", new Vector2(1, 0.5f), new Vector2(1, 0.5f), UIFactory.Idle), 2);
            row.dot.raycastTarget = false;
            row.dot.rectTransform.sizeDelta = new Vector2(11, 11);
            row.dot.rectTransform.anchoredPosition = new Vector2(-13, 0);
            _staffRows[dept].Add(row);
        }

        /// <summary>Khung chân dung: cắt phần đầu và vai của nhân vật.</summary>
        static Image Avatar(Transform parent, float size, out RectTransform frame)
        {
            var bg = UIFactory.Rounded(UIFactory.Box(parent, "Avatar", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), UIFactory.Rgb(52, 74, 104)), Mathf.RoundToInt(size * 0.18f));
            bg.raycastTarget = false;
            bg.gameObject.AddComponent<RectMask2D>();
            frame = bg.rectTransform;
            frame.sizeDelta = new Vector2(size, size);
            var img = UIFactory.Box(bg.transform, "Face", new Vector2(0.5f, 1), new Vector2(0.5f, 1), Color.white);
            img.raycastTarget = false;
            img.rectTransform.pivot = new Vector2(0.5f, 1);
            return img;
        }

        /// <summary>Đặt ảnh vào khung chân dung; hệ số nguyên để pixel vuông vắn.</summary>
        static void SetFace(Image face, Employee e)
        {
            var sp = e.motor.Anim.set != null ? e.motor.Anim.set.Portrait : null;
            if (sp == null || face.sprite == sp) return;
            face.sprite = sp;
            float frame = ((RectTransform)face.transform.parent).sizeDelta.y;
            // Sprite nhân vật: đầu bắt đầu thấp hơn mép trên vài pixel; phóng sao cho đầu và vai vừa khung.
            float k = Mathf.Max(1f, Mathf.Round(frame / 18f * 2f) / 2f);
            face.rectTransform.sizeDelta = sp.rect.size * k;
            face.rectTransform.anchoredPosition = new Vector2(0, HeadGap(sp) * k - frame * 0.08f);
        }

        static readonly Dictionary<Sprite, float> s_headGap = new Dictionary<Sprite, float>();

        /// <summary>Số pixel trống phía trên đầu nhân vật (đo từ lưới của sprite, không cần đọc texture).</summary>
        static float HeadGap(Sprite sp)
        {
            if (s_headGap.TryGetValue(sp, out var g)) return g;
            return s_headGap[sp] = Mathf.Clamp(sp.rect.height - 30f, 0f, 20f);   // thân cao khoảng 30 px, đứng sát mép dưới
        }

        // ------------------------------------------------------------------ nhật ký hoạt động

        void BuildFeed(Transform root)
        {
            var p = UIFactory.Card(root, "Feed", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            _feedPanel = p.rectTransform;
            var head = UIFactory.Button(_feedPanel, "", ToggleFeed, new Color(1, 1, 1, 0));
            Place((RectTransform)head.transform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(4, -FeedHead), new Vector2(-4, -2));
            Destroy(head.GetComponentInChildren<Text>().gameObject);
            var t = UIFactory.Title(head.transform, "Hoạt động", 22);
            t.rectTransform.offsetMin = new Vector2(12, 0);
            _feedTicker = UIFactory.Label(head.transform, "", 13, TextAnchor.MiddleLeft, UIFactory.Dim);
            _feedTicker.rectTransform.offsetMin = new Vector2(124, 0);
            _feedTicker.rectTransform.offsetMax = new Vector2(-50, 0);
            var chev = UIFactory.Rounded(UIFactory.Box(head.transform, "Chevron", new Vector2(1, 0.5f), new Vector2(1, 0.5f), UIFactory.Accent), 7);
            chev.rectTransform.sizeDelta = new Vector2(30, 28);
            chev.rectTransform.anchoredPosition = new Vector2(-20, 0);
            chev.raycastTarget = false;
            _feedChevron = UIFactory.Icon(chev.transform, "chevronDown", 14, Color.white);

            var view = UIFactory.Box(_feedPanel, "Viewport", Vector2.zero, Vector2.one, new Color(0, 0, 0, 0.001f), new Vector2(6, 6), new Vector2(-6, -FeedHead));
            view.gameObject.AddComponent<RectMask2D>();
            _feedBody = view.rectTransform;
            var content = UIFactory.Rect(view.transform, "Content", new Vector2(0, 1), new Vector2(1, 1));
            content.pivot = new Vector2(0.5f, 1);
            UIFactory.VList(content, 0, 0);
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            _feedScroll = Scroll(view, content);
            for (int i = 0; i < 40; i++) AddFeedRow(content);
        }

        void AddFeedRow(Transform parent)
        {
            var rt = Holder(parent, 29);
            var r = new FeedRow { rt = rt };
            Text Col(float x0, float x1, int size, Color? c = null)
            {
                var t = UIFactory.Label(rt, "", size, TextAnchor.MiddleLeft, c);
                t.horizontalOverflow = HorizontalWrapMode.Wrap;
                t.verticalOverflow = VerticalWrapMode.Truncate;
                if (x1 <= 0f) Place(t.rectTransform, Vector2.zero, Vector2.one, new Vector2(x0, 0), new Vector2(-6, 0));
                else Place(t.rectTransform, Vector2.zero, new Vector2(0, 1), new Vector2(x0, 0), new Vector2(x1, 0));
                return t;
            }
            r.time = Col(8, 56, 13, UIFactory.Dim);
            r.face = Avatar(rt, 23, out var frame);
            frame.anchorMin = frame.anchorMax = new Vector2(0, 0.5f);
            frame.anchoredPosition = new Vector2(72, 0);
            r.who = Col(92, 154, 14);
            r.chip = UIFactory.Chip(rt, "C", Color.white, 18);
            r.chip.rectTransform.anchoredPosition = new Vector2(168, 0);
            r.chipText = r.chip.GetComponentInChildren<Text>();
            r.room = Col(186, 300, 13, UIFactory.Dim);
            r.icon = UIFactory.Box(rt, "Icon", new Vector2(0, 0.5f), new Vector2(0, 0.5f), Color.white);
            r.icon.preserveAspect = true;
            r.icon.raycastTarget = false;
            r.icon.rectTransform.sizeDelta = new Vector2(17, 17);
            r.icon.rectTransform.anchoredPosition = new Vector2(314, 0);
            r.text = Col(332, 0, 14);
            _feedRows.Add(r);
            rt.gameObject.SetActive(false);
        }

        void ToggleFeed()
        {
            _feedOpen = !_feedOpen;
            UpdateInsets();
        }

        void AddFeed(Employee who, TicketType? type, string icon, string text, Color? color = null)
        {
            if (_feedRows.Count == 0) return;
            _feed.Add(new FeedItem
            {
                hour = env.clock.Hour, who = who, type = type, icon = icon, text = text, color = color ?? UIFactory.Text,
                room = who != null ? RoomName(who) : type == TicketType.Client ? "Sảnh" : "Bảng việc",
            });
            if (_feed.Count > _feedRows.Count) _feed.RemoveAt(0);
            _feedDirty = true;
        }

        void RefreshFeed()
        {
            if (!_feedDirty || _feedRows.Count == 0) return;
            _feedDirty = false;
            bool stick = _feedScroll.verticalNormalizedPosition < 0.05f || _feedScroll.content.rect.height <= _feedBody.rect.height + 2f;
            for (int i = 0; i < _feedRows.Count; i++)
            {
                var r = _feedRows[i];
                bool on = i < _feed.Count;
                r.rt.gameObject.SetActive(on);
                if (!on) continue;
                var f = _feed[i];
                r.time.text = GameClock.FormatTime(f.hour);
                r.face.transform.parent.gameObject.SetActive(f.who != null);
                if (f.who != null) SetFace(r.face, f.who);
                r.who.text = f.who != null ? $"<b>{f.who.displayName}</b>" : f.type == TicketType.Client ? "<b>Khách</b>" : "<b>Studio</b>";
                r.chip.gameObject.SetActive(f.type != null);
                if (f.type != null) { r.chip.color = TypeColor(f.type.Value); r.chipText.text = $"<b>{Letter(f.type.Value)}</b>"; }
                r.room.text = f.room;
                r.icon.sprite = WorldIcon(f.icon);
                r.icon.enabled = r.icon.sprite != null;
                r.text.text = f.text;
                r.text.color = f.color;
            }
            if (_feed.Count > 0) _feedTicker.text = _feedOpen ? "" : $"{(_feed[_feed.Count - 1].who != null ? _feed[_feed.Count - 1].who.displayName + ": " : "")}{_feed[_feed.Count - 1].text}";
            if (!stick) return;
            Canvas.ForceUpdateCanvases();
            _feedScroll.verticalNormalizedPosition = 0f;
        }

        // ------------------------------------------------------------------ bảng điều hành

        void BuildActions(Transform root)
        {
            var p = UIFactory.Card(root, "Actions", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            _actions = p.rectTransform;
            var t = UIFactory.Title(_actions, "Điều hành", 22, TextAnchor.UpperLeft);
            t.rectTransform.offsetMin = new Vector2(16, 0);
            t.rectTransform.offsetMax = new Vector2(0, -11);
            BuildForecast();
            _money = UIFactory.Label(_actions, "", 16, TextAnchor.UpperRight, UIFactory.Gold);
            _money.rectTransform.offsetMax = new Vector2(-16, -12);

            var row = UIFactory.Rect(_actions, "Orders", new Vector2(0, 1), new Vector2(1, 1), new Vector2(12, -FeedHead - 58), new Vector2(-12, -FeedHead));
            UIFactory.HList(row, 8, 0).childForceExpandWidth = true;
            if (!TwoP) _meeting = Order(row, "meeting", () => env.CallMeeting(), out _meetingText);
            _overtime = Order(row, "moon", () => env.SetOvertime(!env.overtimeToday), out _overtimeText);
            _early = Order(row, "home", () => env.SetLeaveEarly(!env.leaveEarlyToday), out _earlyText);

            var shop = UIFactory.Rect(_actions, "Shop", Vector2.zero, new Vector2(1, 1), new Vector2(12, 12), new Vector2(-12, -FeedHead - 68));
            UIFactory.HList(shop, 8, 0).childForceExpandWidth = true;
            foreach (var slot in env.shop)
            {
                var s = slot;
                var b = UIFactory.Button(shop, "", () => env.Buy(s), UIFactory.Soft, 13);
                UIFactory.Size(b, 100);
                UIFactory.Ring(b.transform, UIFactory.LineStrong, 8);
                string icon = s.displayName.Contains("cà phê") ? "coffee" : s.displayName.Contains("ofa") ? "sofa" : s.displayName.Contains("arcade") ? "arcade" : "desk";
                var ic = UIFactory.Icon(b.transform, icon, 22, UIFactory.Gold);
                ic.rectTransform.anchorMin = ic.rectTransform.anchorMax = new Vector2(0, 0.5f);
                ic.rectTransform.anchoredPosition = new Vector2(22, 0);
                var l = b.GetComponentInChildren<Text>();
                l.alignment = TextAnchor.MiddleLeft;
                l.rectTransform.offsetMin = new Vector2(42, 2);
                l.text = $"<b>{s.displayName}</b>  <color=#ffd76a>${s.price}</color>" + (string.IsNullOrEmpty(s.effect) ? "" : $"\n<size=12><color=#{UIFactory.Hex(UIFactory.Dim)}>{s.effect}</color></size>");
                _shopButtons.Add(b);
            }
        }

        static Button Order(Transform parent, string icon, Action onClick, out Text label)
        {
            var b = UIFactory.Button(parent, "", onClick, UIFactory.Row, 14);
            UIFactory.Size(b, 100);
            UIFactory.Ring(b.transform, UIFactory.LineStrong, 8);
            var ic = UIFactory.Icon(b.transform, icon, 20, UIFactory.Text);
            ic.rectTransform.anchorMin = ic.rectTransform.anchorMax = new Vector2(0, 0.5f);
            ic.rectTransform.anchoredPosition = new Vector2(24, 0);
            label = b.GetComponentInChildren<Text>();
            label.alignment = TextAnchor.MiddleLeft;
            label.rectTransform.offsetMin = new Vector2(44, 2);
            return b;
        }

        // ------------------------------------------------------------------ bố cục và camera

        /// <summary>Đặt nhật ký và bảng điều hành theo các bảng đang mở, rồi báo cho camera phần màn hình còn trống.</summary>
        void UpdateInsets()
        {
            if (TwoP)
            {
                Place(_actions, Vector2.zero, new Vector2(1, 0), new Vector2(Gap, Gap), new Vector2(-Gap, Gap + 150));
                SetInsets(412 + Gap, TopH, 412 + Gap, 330);
                return;
            }
            float left = Gap + (_sideOpen ? SideW + Gap : 0f);
            float h = _feedOpen ? FeedH : FeedHead;
            Place(_feedPanel, Vector2.zero, Vector2.zero, new Vector2(left, Gap), new Vector2(left + FeedW, Gap + h));
            Place(_actions, Vector2.zero, new Vector2(1, 0), new Vector2(left + FeedW + Gap, Gap), new Vector2(-Gap, Gap + FeedH));
            _feedBody.gameObject.SetActive(_feedOpen);
            _feedChevron.sprite = UIFactory.IconSprite(_feedOpen ? "chevronDown" : "chevronUp");
            _feedDirty = true;
            float right = _drawer != null && _drawer.gameObject.activeSelf ? DrawerW + Gap : 0f;
            SetInsets(left - Gap, TopH, right, FeedH + Gap + _bottomExtra);
        }

        void SetInsets(float l, float t, float r, float b)
        {
            if (cameraFit == null) return;
            _insets = new Vector4(l, t, r, b);
            cameraFit.insets = _insets * _canvas.scaleFactor;
        }

        Vector4 _insets;
        float _bottomExtra;

        /// <summary>Chiều cao dải hướng dẫn phía trên nhật ký; camera chừa chỗ để không che văn phòng.</summary>
        public void SetBottomExtra(float h)
        {
            if (_bottomExtra == h || TwoP || !gameObject.scene.isLoaded) return;
            _bottomExtra = h;
            UpdateInsets();
        }

        public Vector4 Insets => _insets;
        public float Scale => _canvas.scaleFactor;
        public CameraFit Cam => cameraFit;

        Vector2 _dragStart;
        bool _pressing, _dragging;

        /// <summary>Lăn chuột: phóng to / thu nhỏ tại con trỏ. Kéo: di chuyển. Bấm: chọn nhân viên. Bấm đúp: phóng tới chỗ đó.</summary>
        void HandleMouse()
        {
            var mouse = Mouse.current;
            var cam = Camera.main;
            if (mouse == null || cam == null || cameraFit == null) return;
            Vector2 sp = mouse.position.ReadValue();
            var es = EventSystem.current;
            bool overUi = es != null && es.IsPointerOverGameObject();
            float wheel = mouse.scroll.ReadValue().y;
            if (!overUi && Mathf.Abs(wheel) > 0.01f) cameraFit.ZoomAt(sp, wheel > 0f ? 1 : -1);

            if (!overUi && (mouse.leftButton.wasPressedThisFrame || mouse.middleButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame))
            {
                _pressing = true;
                _dragging = false;
                _dragStart = sp;
            }
            if (!_pressing) return;
            bool held = mouse.leftButton.isPressed || mouse.middleButton.isPressed || mouse.rightButton.isPressed;
            if (held)
            {
                if (!_dragging && (sp - _dragStart).magnitude > 6f) { _dragging = true; _lastDrag = _dragStart; }
                if (_dragging) { cameraFit.Pan(sp - _lastDrag); _lastDrag = sp; }
                return;
            }
            _pressing = false;
            if (!_dragging && mouse.leftButton.wasReleasedThisFrame) ClickMap(cam, sp);
        }

        Vector2 _lastDrag;
        float _lastClick;

        void ClickMap(Camera cam, Vector2 sp)
        {
            Vector2 w = cam.ScreenToWorldPoint(sp);
            Employee best = null;
            float bd = 1.1f;
            foreach (var e in env.employees)
            {
                if (!Visible(e)) continue;
                float d = Vector2.Distance(w, (Vector2)e.transform.position + Vector2.up * 0.9f);
                if (d < bd) { bd = d; best = e; }
            }
            bool dbl = Time.unscaledTime - _lastClick < 0.3f;
            _lastClick = Time.unscaledTime;
            if (best != null)
            {
                if (best != _selected) Select(best);
                if (dbl) cameraFit.SetFollow(best.transform);
            }
            else if (dbl) cameraFit.CenterOn(w);
            else ClearSelection();
        }

        public static bool Visible(Employee e) => e != null && e.gameObject.activeSelf && e.isPresent && e.motor.Anim.Renderer.enabled;

        void HandleCameraKeys(Keyboard k)
        {
            if (cameraFit == null) return;
            if (k.equalsKey.wasPressedThisFrame || k.numpadPlusKey.wasPressedThisFrame) cameraFit.ZoomStep(1);
            if (k.minusKey.wasPressedThisFrame || k.numpadMinusKey.wasPressedThisFrame) cameraFit.ZoomStep(-1);
            if (k.digit0Key.wasPressedThisFrame) cameraFit.Overview();
            if (k.fKey.wasPressedThisFrame && _selected != null) ToggleFollow();
            if (k.slashKey.wasPressedThisFrame && _search != null && _sideOpen) _search.ActivateInputField();
            var d = new Vector2((k.leftArrowKey.isPressed ? 1 : 0) - (k.rightArrowKey.isPressed ? 1 : 0), (k.downArrowKey.isPressed ? 1 : 0) - (k.upArrowKey.isPressed ? 1 : 0));
            if (d != Vector2.zero) cameraFit.Pan(d * (900f * Time.unscaledDeltaTime));
        }

        void FocusClient()
        {
            foreach (var t in env.board.Tickets)
            {
                if (t.IsDone || !t.IsClient || t.greeted) continue;
                RevealTicket(t);
                if (cameraFit != null) cameraFit.CenterOn((Vector2)env.transform.position + new Vector2(35.5f, 4.5f), 2.6f);
                return;
            }
        }

        // ------------------------------------------------------------------ cập nhật

        void Update()
        {
            if (cameraFit != null) cameraFit.insets = _insets * _canvas.scaleFactor;
            HandleKeys();
            HandleMouse();
            if (Time.unscaledTime < _refresh) return;
            _refresh = Time.unscaledTime + 0.2f;
            Refresh();
        }

        /// <summary>
        /// Chỉ để hiển thị: chèn Test đang chờ ngay dưới ticket Code của nó (nhân viên vẫn chưa nhận được).
        /// Chỉ dùng dòng còn trống, không đẩy việc đang mở ra khỏi bảng.
        /// </summary>
        void InsertLockedTickets()
        {
            foreach (var t in env.board.Tickets)
            {
                if (_rowTickets.Count >= _ticketRows.Count) return;
                if (t.IsDone || env.board.DependencyMet(t)) continue;
                int parent = _rowTickets.FindIndex(x => x.id == t.dependsOn);
                _rowTickets.Insert(parent >= 0 ? parent + 1 : _rowTickets.Count, t);
            }
        }

        /// <summary>Ticket đang phải chờ <paramref name="t"/> xong (null nếu không có).</summary>
        Ticket LockedBy(Ticket t)
        {
            foreach (var o in env.board.Tickets) if (o.dependsOn == t.id && !o.IsDone) return o;
            return null;
        }

        string Query => _search != null ? _search.text.Trim().ToLowerInvariant() : "";

        bool MatchTicket(Ticket t, string q)
        {
            if (_typeHidden[TypeIndex(t.type)]) return false;
            if (q.Length == 0) return true;
            string hay = $"#{t.id} {TypeName(t.type)} {(t.priority == TicketPriority.Urgent ? "gấp" : "")} {(t.ownerId >= 0 ? env.employees[t.ownerId].displayName : "chưa ai")}".ToLowerInvariant();
            return hay.Contains(q);
        }

        void Refresh()
        {
            var c = env.clock;
            string state = c.running ? $"Ngày {c.day}/{c.daysPerWeek}  ·  <b>{GameClock.FormatTime(c.Hour)}</b>{(c.IsOvertime ? "  làm thêm" : "")}{(_paused ? "  · dừng" : "")}" : $"Ngày {c.day}/{c.daysPerWeek}  ·  đã tan làm";
            _clock.text = Blind ? $"Phiên {(GameSettings.blindSession == 0 ? "A" : "B")}  ·  <b>{GameClock.FormatTime(c.Hour)}</b>" : state;
            _stateDot.color = !c.running ? UIFactory.Idle : _paused ? UIFactory.Waiting : UIFactory.Working;
            _dayBar.rectTransform.anchorMax = new Vector2(Mathf.Clamp01((c.Hour - c.startHour) / Mathf.Max(0.1f, c.endHour - c.startHour)), 0);

            RefreshTickets(out int open, out int locked, out int waiting, out int unclaimed);
            RefreshStaff();
            RefreshTop(waiting, unclaimed);
            RefreshActions();
            RefreshFeed();
            RefreshDrawer();
            RefreshDayIcon(false);
            RefreshAlert();
            RefreshForecast();
        }

        void RefreshTickets(out int open, out int locked, out int waiting, out int unclaimed)
        {
            var c = env.clock;
            env.board.GetOpenTopK(_ticketRows.Count, _rowTickets, false);
            InsertLockedTickets();
            string q = Query;
            if (!TwoP) _rowTickets.RemoveAll(t => !MatchTicket(t, q));
            open = waiting = locked = unclaimed = 0;
            foreach (var tk in env.board.Tickets)
            {
                if (tk.IsDone) continue;
                if (env.board.DependencyMet(tk)) open++; else locked++;
                if (tk.IsClient && !tk.greeted) waiting++;
                if (env.board.IsAvailable(tk)) unclaimed++;
            }
            if (_kanbanHeader != null) _kanbanHeader.text = $"{open} việc đang mở{(locked > 0 ? $", {locked} đang chờ" : "")}";
            var st = env.board.stats;
            if (_ticketBar != null) UIFactory.SetMeter(_ticketBar, st.spawned > 0 ? (st.completedOnTime + st.completedLate) / (float)Mathf.Max(1, st.completedOnTime + st.completedLate + open + locked) : 0f);
            for (int i = 0; i < _typeFilter.Length; i++) if (_typeFilter[i] != null) _typeFilter[i].color = _typeHidden[i] ? new Color(0.4f, 0.43f, 0.5f, 0.6f) : TypeColor(Types[i].type);

            for (int i = 0; i < _ticketRows.Count; i++)
            {
                var row = _ticketRows[i];
                bool on = i < _rowTickets.Count;
                row.button.gameObject.SetActive(on);
                if (!on) continue;
                var t = _rowTickets[i];
                var tc = TypeColor(t.type);
                row.stripe.color = t.priority == TicketPriority.Urgent ? UIFactory.Bad : new Color(tc.r, tc.g, tc.b, 0.55f);
                row.chip.color = tc;
                row.chipText.text = $"<b>{Letter(t.type)}</b>";
                row.fill.color = UIFactory.Tint((int)(tc.r * 255f), (int)(tc.g * 255f), (int)(tc.b * 255f), 0.26f);
                row.fill.rectTransform.anchorMax = new Vector2(t.Progress01, 1);
                row.fill.enabled = t.Progress01 > 0.05f;
                bool isLocked = !env.board.DependencyMet(t);
                row.group.alpha = isLocked ? 0.5f : 1f;
                row.hover.SetNormal(t.status == TicketStatus.Late ? UIFactory.Tint(255, 107, 107, 0.11f) : t.priority == TicketPriority.Urgent ? UIFactory.Tint(255, 107, 107, 0.06f) : UIFactory.Soft);
                string who = isLocked ? $"chờ #{t.dependsOn}" : t.ownerId >= 0 ? env.employees[t.ownerId].displayName + (t.helperIds.Count > 0 ? $"+{t.helperIds.Count}" : "") : $"<color=#{UIFactory.Hex(UIFactory.Dim)}>chưa ai</color>";
                string prio = t.priority == TicketPriority.Urgent ? "<color=#ff7b7b><b>GẤP</b></color>" : t.priority == TicketPriority.Low ? $"<color=#{UIFactory.Hex(UIFactory.Dim)}>Thấp</color>" : "Thường";
                string note = t.status == TicketStatus.Late ? "  <color=#ff7b7b><b>TRỄ</b></color>" : t.needsSupport && LockedBy(t) == null ? "  <color=#ffb547>cần giúp</color>" : "";
                if (t.IsClient && !t.greeted) note += "  <color=#c9b6ff>ở Sảnh</color>";
                var next = LockedBy(t);
                if (next != null && t.isBig && t.priority == TicketPriority.Normal) prio = "";   // dòng quá dài: bỏ chữ "Thường"
                if (next != null) note += $"  <color=#7ee08f>→ mở khóa #{next.id}</color>";
                row.text.text = $"<b>#{t.id}</b> <color=#ffd76a>{new string('*', t.difficulty)}</color>{(t.isBig ? " <b>LỚN</b>" : "")}  {prio}  {who}{note}";
                float left = t.deadline - c.Now;
                row.due.text = DeadlineText(t.deadline);
                row.due.color = t.status == TicketStatus.Late ? UIFactory.Bad : left < 1f ? UIFactory.Waiting : UIFactory.Dim;
            }
        }

        void RefreshStaff()
        {
            string q = Query;
            // Gõ trúng tên ai thì chỉ hiện người đó ("hà" không được khớp với "hành lang"); không trúng tên nào thì tìm theo việc và phòng.
            bool byName = q.Length > 0 && env.employees.Exists(e => e.gameObject.activeSelf && e.displayName.ToLowerInvariant().StartsWith(q));
            int present = 0;
            for (int d = 0; d < (TwoP ? 2 : 1); d++)
            {
                _staffBound[d].Clear();
                foreach (var e in env.employees)
                {
                    if (!e.gameObject.activeSelf || (TwoP && e.department != d)) continue;
                    if (e.isPresent) present++;
                    if (!TwoP && q.Length > 0 && !(byName ? e.displayName.ToLowerInvariant().StartsWith(q) : $"{ActivityName(e)} {RoomName(e)}".ToLowerInvariant().Contains(q))) continue;
                    _staffBound[d].Add(e);
                }
                var rows = _staffRows[d];
                for (int i = 0; i < rows.Count; i++)
                {
                    bool on = i < _staffBound[d].Count;
                    rows[i].bg.gameObject.SetActive(on);
                    if (on) FillStaff(rows[i], _staffBound[d][i]);
                }
                if (TwoP)
                    _deptHeader[d].text = $"<b>{(d == 0 ? "NGƯỜI CHƠI 1 – XANH" : "NGƯỜI CHƠI 2 – CAM")}</b>\nTicket đúng hạn tuần: <b>{env.board.DeptScore(d)}</b>";
            }
            if (_staffCount != null) _staffCount.text = $"{present} có mặt";
        }

        void FillStaff(StaffRow r, Employee e)
        {
            SetFace(r.portrait, e);
            string mood = e.mood > 0.3f ? "  <color=#7ee08f>☺</color>" : e.mood < -0.3f ? "  <color=#ff8a80>☹</color>" : "";
            r.name.text = $"<b>{e.displayName}</b>{mood}  <size=12><color=#{UIFactory.Hex(UIFactory.Dim)}>C{e.skillCode} D{e.skillDesign} T{e.skillTest}</color></size>";
            r.icon.sprite = WorldIcon(ActivityIcon(e));
            r.icon.enabled = r.icon.sprite != null && env.clock.running;
            r.info.rectTransform.offsetMin = new Vector2(r.icon.enabled ? 72 : 54, 10);
            r.info.text = !e.isPresent ? "<color=#ff8a80>vắng (ốm)</color>" : env.clock.running ? Cap(ActivityName(e)) : "Đã tan làm";
            SetBar(r.energy, e.energy / 100f);
            SetBar(r.stress, e.stress / 100f);
            r.dot.color = env.clock.running ? StatusColor(e) : UIFactory.Idle;
            r.praise.interactable = env.CanPraise(e) && env.clock.running;
            r.hover.SetNormal(e == _selected ? UIFactory.Tint(124, 200, 255, 0.16f) : e.stress > 70f ? UIFactory.Tint(255, 107, 107, 0.13f) : new Color(1, 1, 1, 0));
        }

        static void SetBar(Image fill, float v01) => fill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(v01), 1);

        void RefreshTop(int waiting, int unclaimed)
        {
            int total = 0, work = 0, rest = 0;
            float energy = 0f, stress = 0f;
            foreach (var e in env.employees)
            {
                if (!e.gameObject.activeSelf || !e.isPresent) continue;
                total++;
                if (!env.clock.running) { energy += e.energy; stress += e.stress; continue; }
                energy += e.energy;
                stress += e.stress;
                if (e.activity == Activity.Working || e.activity == Activity.Reviewing) work++;
                else if (e.activity == Activity.Resting || e.activity == Activity.Socializing) rest++;
            }
            int[] v = { total, work, rest, unclaimed, waiting };
            for (int i = 0; i < 5; i++) _counter[i].text = v[i].ToString();
            _clientTint.SetNormal(waiting > 0 ? UIFactory.Tint(255, 181, 71, 0.18f) : new Color(1, 1, 1, 0));
            _counter[4].color = waiting > 0 ? UIFactory.Waiting : UIFactory.Dim;

            var s = env.board.stats;
            int on = s.completedOnTime, due = s.completedOnTime + s.overdue;
            // Điểm tuần tính cả hôm nay (các ngày trước đã cộng vào week* khi hết ngày).
            bool counted = !env.clock.running && env.reports.Count > 0 && env.reports[env.reports.Count - 1].day == env.clock.day;
            int won = env.weekOnTime + (counted ? 0 : on), wdue = env.weekOnTime + env.weekOverdue + env.weekBugs + (counted ? 0 : due);
            float today = due > 0 ? on / (float)due : 0f, week = wdue > 0 ? won / (float)wdue : 0f;
            int stars = week >= 0.8f ? 3 : week >= 0.65f ? 2 : week >= 0.5f ? 1 : 0;
            _weekHead.text = $"<b>Đúng hạn</b>  <color=#7ee08f>{on}</color> · trễ <color=#ff8a80>{s.overdue}</color>    <color=#ffd76a>{new string('★', stars)}</color><color=#5b6478>{new string('★', 3 - stars)}</color>";
            SetPct(_todayBar, _todayPct, today, due > 0, GoodColor(today));
            SetPct(_weekBar, _weekPct, week, wdue > 0, GoodColor(week));
            _teamHead.text = $"<color=#ffd76a><b>${env.money}</b></color>   <color=#{UIFactory.Hex(UIFactory.Dim)}>{(Blind ? "Pixel Studio" : TwoP ? "Hai phòng ban" : "cả đội, trung bình")}</color>";
            if (total > 0)
            {
                energy /= total;
                stress /= total;
                SetPct(_energyBar, _energyPct, energy / 100f, true, energy > 45f ? UIFactory.Working : energy > 25f ? UIFactory.Waiting : UIFactory.Bad);
                SetPct(_stressBar, _stressPct, stress / 100f, true, stress < 40f ? UIFactory.Working : stress < 65f ? UIFactory.Waiting : UIFactory.Bad);
            }
            for (int i = 0; i < _speedButtons.Count; i++)
            {
                bool active = _paused ? _speedValues[i] == 0f : _speedValues[i] == _speed;
                _speedButtons[i].image.color = active ? UIFactory.Accent : UIFactory.White(0.02f);
            }
        }

        static Color GoodColor(float v) => v >= 0.65f ? UIFactory.Working : v >= 0.5f ? UIFactory.Waiting : UIFactory.Bad;

        static void SetPct(Image bar, Text t, float v, bool has, Color c)
        {
            bar.color = c;
            UIFactory.SetMeter(bar, has ? v : 0f);
            t.text = has ? $"<b>{v * 100f:0}%</b>" : "–";
            t.color = has ? c : UIFactory.Dim;
        }

        void RefreshActions()
        {
            bool run = env.clock.running;
            string dim = UIFactory.Hex(UIFactory.Dim);
            if (_meeting != null)
            {
                _meeting.interactable = !env.MetToday(0) && run;
                _meetingText.text = env.InMeeting(0) ? "<b>Đang họp...</b>" : env.MeetingBuffOn(0)
                    ? $"<b>Đã họp hôm nay</b>\n<size=12><color=#7ee08f>nhanh +{(OfficeEnvironment.MeetingBuff - 1f) * 100f:0}%</color></size>" : $"<b>Gọi họp</b>\n<size=12><color=#d6e6fb>1 lần mỗi ngày</color></size>";
                _meeting.image.color = env.MetToday(0) ? UIFactory.Row : UIFactory.Accent;
            }
            _overtimeText.text = $"<b>Làm thêm giờ: {(env.overtimeToday ? "Bật" : "Tắt")}</b>\n<size=12><color=#{(env.overtimeToday ? "ffffff" : dim)}>tới 20:00, stress tăng</color></size>";
            _earlyText.text = $"<b>Về sớm: {(env.leaveEarlyToday ? "Bật" : "Tắt")}</b>\n<size=12><color=#{(env.leaveEarlyToday ? "ffffff" : dim)}>17:00, mai bớt stress</color></size>";
            _overtime.image.color = env.overtimeToday ? UIFactory.AccentOrange : UIFactory.Row;
            _early.image.color = env.leaveEarlyToday ? UIFactory.Good : UIFactory.Row;
            for (int i = 0; i < _shopButtons.Count; i++)
            {
                _shopButtons[i].gameObject.SetActive(!env.shop[i].purchased);
                _shopButtons[i].interactable = env.money >= env.shop[i].price;   // không đủ tiền: mờ đi
            }
            _money.text = $"<b>${env.money}</b>";
        }

        void RefreshDayIcon(bool announce)
        {
            if (_outdoor == null || _dayIcon == null) return;
            var m = _outdoor.Light.Mode;
            _dayIcon.sprite = UIFactory.IconSprite(m == DaylightMode.Auto ? "clock" : m == DaylightMode.Day ? "sun" : "moon");
            _dayIcon.color = m == DaylightMode.Auto ? UIFactory.Dim : UIFactory.Gold;
            if (announce) Toast(m == DaylightMode.Auto ? "Ánh sáng theo giờ trong game" : m == DaylightMode.Day ? "Ánh sáng: luôn ban ngày" : "Ánh sáng: luôn ban đêm");
        }

        // ------------------------------------------------------------------ chữ và màu dùng chung

        /// <summary>Hạn tính theo giờ làm việc: phần vượt quá giờ tan làm chuyển sang sáng hôm sau (giống lúc sang ngày mới).</summary>
        string DeadlineText(float deadline)
        {
            var c = env.clock;
            float h = deadline - (c.day - 1) * 24f;
            float end = Mathf.Max(c.endHour, c.Hour);
            return h <= end ? GameClock.FormatTime(h) : "mai " + GameClock.FormatTime(c.startHour + h - end);
        }

        public static Color TypeColor(TicketType t) => t switch
        {
            TicketType.Design => UIFactory.Rgb(240, 130, 180),
            TicketType.Test => UIFactory.Rgb(95, 201, 125),
            TicketType.Client => UIFactory.Rgb(176, 138, 240),
            _ => UIFactory.Rgb(92, 158, 240),
        };

        static string TypeName(TicketType t) => t switch
        {
            TicketType.Design => "Design",
            TicketType.Test => "Test",
            TicketType.Client => "Gặp khách",
            _ => "Code",
        };

        static string Letter(TicketType t) => Types[TypeIndex(t)].letter;
        static int TypeIndex(TicketType t) => t switch { TicketType.Design => 1, TicketType.Test => 2, TicketType.Client => 3, _ => 0 };
        static string Cap(string s) => s.Length > 0 ? char.ToUpper(s[0]) + s.Substring(1) : s;

        public static string ActivityName(Employee e)
        {
            var t = e.CurrentTicket;
            return e.activity switch
            {
                Activity.Working => t != null ? (t.IsClient ? $"tiếp khách #{t.id}" : $"làm {TypeName(t.type)} #{t.id}") : "làm việc",
                Activity.Walking => "đang đi",
                Activity.Resting => "nghỉ ngơi",
                Activity.Socializing => "giải trí, trò chuyện",
                Activity.Meeting => "họp",
                Activity.Reviewing => "review",
                _ => "rảnh",
            };
        }

        public static string ActivityIcon(Employee e) => !e.isPresent ? "zzz" : e.activity switch
        {
            Activity.Working => e.CurrentTicket != null && e.CurrentTicket.IsClient ? "chat" : "lightning",
            Activity.Resting => "coffee",
            Activity.Socializing => "music",
            Activity.Meeting => "chat",
            Activity.Reviewing => "idea",
            Activity.Walking => null,
            _ => "hourglass",
        };

        public static Color StatusColor(Employee e) => !e.isPresent ? UIFactory.Rgb(107, 114, 128) : e.stress > 70f ? UIFactory.Bad : e.activity switch
        {
            Activity.Working or Activity.Reviewing => UIFactory.Working,
            Activity.Resting => UIFactory.Resting,
            Activity.Socializing => UIFactory.Social,
            Activity.Meeting => UIFactory.Waiting,
            _ => UIFactory.Idle,
        };

        public static string RoomName(Employee e)
        {
            var c = e.motor.Cell;
            foreach (var r in OfficeLayout.Rooms) if (r.rect.Contains(c)) return r.name;
            return "Hành lang";
        }

        static Dictionary<string, Sprite> s_worldIcons;

        /// <summary>Icon pixel màu dùng trên đầu nhân vật (tim, sao, cà phê...), dùng lại trong bong bóng và nhật ký.</summary>
        public Sprite WorldIcon(string name)
        {
            if (s_worldIcons == null || s_worldIcons.Count == 0)
            {
                s_worldIcons = new Dictionary<string, Sprite>();
                var src = env.employees.Count > 0 ? env.employees[0].icon : null;
                if (src != null) foreach (var i in src.icons) s_worldIcons[i.name] = i.sprite;
            }
            return name != null && s_worldIcons.TryGetValue(name, out var sp) ? sp : null;
        }

        // ------------------------------------------------------------------ khối lượng hôm nay và dự báo ngày mai

        public const float ForecastHour = 16f;

        public static string LoadName(DayLoad l) => l switch { DayLoad.Light => "Nhẹ", DayLoad.Busy => "Bận", DayLoad.Peak => "Cao điểm", _ => "Vừa" };
        public static Color LoadColor(DayLoad l) => l switch { DayLoad.Light => UIFactory.Working, DayLoad.Busy => UIFactory.Waiting, DayLoad.Peak => UIFactory.Bad, _ => UIFactory.AccentText };
        public static string LoadTag(DayLoad l) => $"<color=#{UIFactory.Hex(LoadColor(l))}><b>{LoadName(l)}</b></color>";

        /// <summary>So với ngày vừa, theo tổng điểm công việc.</summary>
        static string LoadCompare(DayLoad l)
        {
            int d = Mathf.RoundToInt((TicketSpawner.Factor(l) - 1f) * 100f);
            return d == 0 ? "bằng ngày thường" : d > 0 ? $"nhiều hơn ngày thường {d}%" : $"ít hơn ngày thường {-d}%";
        }

        static string LoadAdvice(DayLoad l) => l switch
        {
            DayLoad.Light => "Có thể cho đội nghỉ bớt hoặc dọn nốt việc tồn.",
            DayLoad.Busy => "Nên dọn bớt việc tồn hôm nay, và họp ngay 9:00 sáng mai.",
            DayLoad.Peak => "Nên mua đồ và cho đội khoẻ lại trước; mai họp sớm và tính chuyện làm thêm giờ.",
            _ => "Cứ giữ nhịp như hôm nay.",
        };

        /// <summary>Ngày mai có trong kế hoạch tuần không (ngày cuối tuần, khảo sát thì không).</summary>
        bool HasTomorrow => !Blind && env.clock.day < env.clock.daysPerWeek;

        void BuildForecast()
        {
            _loadBg = UIFactory.Rounded(UIFactory.Box(_actions, "Forecast", new Vector2(0, 1), new Vector2(0, 1), UIFactory.Soft), 8);
            _loadBg.raycastTarget = false;
            _loadBg.rectTransform.pivot = new Vector2(0, 1);
            _loadBg.rectTransform.anchoredPosition = new Vector2(118, -9);
            _loadText = UIFactory.Label(_loadBg.transform, "", 15);
            _loadText.horizontalOverflow = HorizontalWrapMode.Overflow;
            _loadText.rectTransform.offsetMin = new Vector2(12, 0);
        }

        void RefreshForecast()
        {
            if (_loadText == null) return;
            bool known = HasTomorrow && (env.clock.Hour >= ForecastHour || !env.clock.running);
            var next = env.LoadOf(env.clock.day + 1);
            string dim = UIFactory.Hex(UIFactory.Dim);
            _loadText.text = $"<color=#{dim}>Hôm nay</color> {LoadTag(env.spawner.Load)}" + (known ? $"   <color=#{dim}>·  Ngày mai</color> {LoadTag(next)}" : HasTomorrow ? $"   <color=#{dim}>·  Ngày mai: báo lúc 16:00</color>" : "");
            _loadBg.rectTransform.sizeDelta = new Vector2(_loadText.preferredWidth + 24, 27);
            if (!known || !env.clock.running || _forecastDay == env.clock.day) return;
            _forecastDay = env.clock.day;
            Toast($"Dự báo ngày mai: {LoadName(next).ToLowerInvariant()}, {LoadCompare(next)}. {LoadAdvice(next)}");
            AddFeed(null, null, "idea", $"Dự báo ngày mai: {LoadName(next).ToLowerInvariant()}, {LoadCompare(next)}", LoadColor(next));
        }

        // ------------------------------------------------------------------ cảnh báo mất điện

        /// <summary>1,2 giờ → "1 giờ 12 phút" (giờ trong game).</summary>
        public static string Duration(float hours)
        {
            int m = Mathf.CeilToInt(Mathf.Max(0f, hours) * 60f);
            return m >= 60 ? $"{m / 60} giờ{(m % 60 > 0 ? $" {m % 60} phút" : "")}" : $"{m} phút";
        }

        /// <summary>Thanh cảnh báo cố định phía dưới bản đồ, còn hiện chừng nào còn mất điện. Bấm vào để xem phòng đó.</summary>
        void BuildAlert(Transform root)
        {
            var b = UIFactory.Button(root, "", FocusOutage, UIFactory.Rgb(255, 198, 64), 17);
            b.name = "OutageAlert";
            _alert = (RectTransform)b.transform;
            _alert.anchorMin = _alert.anchorMax = new Vector2(0.5f, 0);
            _alert.pivot = new Vector2(0.5f, 0);
            UIFactory.Ring(_alert, UIFactory.Rgb(150, 92, 0), 8, 2);
            var plate = UIFactory.Rounded(UIFactory.Box(_alert, "Plate", new Vector2(0, 0.5f), new Vector2(0, 0.5f), UIFactory.Rgb(40, 30, 12)), 7);
            plate.raycastTarget = false;
            plate.rectTransform.sizeDelta = new Vector2(34, 34);
            plate.rectTransform.anchoredPosition = new Vector2(24, 0);
            var ic = UIFactory.Box(_alert, "Bolt", new Vector2(0, 0.5f), new Vector2(0, 0.5f), Color.white);
            ic.sprite = WorldIcon("lightning");
            ic.preserveAspect = true;
            ic.raycastTarget = false;
            ic.rectTransform.sizeDelta = new Vector2(26, 26);
            ic.rectTransform.anchoredPosition = new Vector2(24, 0);
            _alertText = b.GetComponentInChildren<Text>();
            _alertText.alignment = TextAnchor.MiddleLeft;
            _alertText.color = UIFactory.Rgb(48, 30, 0);
            _alertText.horizontalOverflow = HorizontalWrapMode.Overflow;
            _alertText.rectTransform.offsetMin = new Vector2(50, 0);
            _alert.gameObject.SetActive(false);
        }

        void RefreshAlert()
        {
            string t = "";
            int working = 0;
            if (env.events != null)
                foreach (var r in OfficeLayout.Rooms)
                {
                    float left = env.events.OutageLeft(r.zone);
                    if (left < 0f) continue;
                    foreach (var p in env.grid.points) if (p.type == InteractionType.Desk && p.zone == r.zone) working++;
                    t += (t.Length > 0 ? "   ·   " : "") + $"<b>{r.name} mất điện</b>, còn {Duration(left)}";
                }
            bool on = t.Length > 0;
            if (_alert.gameObject.activeSelf != on) _alert.gameObject.SetActive(on);
            if (!on) return;
            _alertText.text = t + $"  <size=14>({working} bàn không dùng được)</size>";
            _alert.sizeDelta = new Vector2(_alertText.preferredWidth + 70, 44);
            _alert.anchoredPosition = new Vector2((_insets.x - _insets.z) * 0.5f, _insets.w + 10);
        }

        void FocusOutage()
        {
            if (cameraFit == null || env.events == null) return;
            foreach (var r in OfficeLayout.Rooms)
                if (env.events.OutageLeft(r.zone) >= 0f) { cameraFit.CenterOn((Vector2)env.transform.position + new Vector2(r.rect.center.x, env.grid.height - r.rect.center.y), 2.6f); return; }
        }

        void OnEvent(RandomEvents.Record r, string msg)
        {
            if (r.type != RandomEventType.PowerOutage) return;
            string[] cries = { "Ơ, mất điện rồi!", "Chưa kịp lưu bài!", "Tối om thế này?", "Đi tìm bàn khác thôi" };
            for (int i = 0; i < r.displaced.Count; i++) _overlay.Say(env.employees[r.displaced[i]], "alert", cries[i % cries.Length]);
        }

        // ------------------------------------------------------------------ tin nhắn và thông báo

        static string MessageIcon(string m)
        {
            if (m.StartsWith("Tôi nhận")) return "check";
            if (m.StartsWith("Cần hỗ trợ")) return "alert";
            if (m.StartsWith("Để tôi giúp") || m.StartsWith("Tôi làm cùng")) return "wave";
            if (m.StartsWith("Tôi đi nghỉ")) return "coffee";
            if (m.StartsWith("Đã review")) return "idea";
            if (m.StartsWith("Cảm ơn")) return "heart";
            if (m.StartsWith("Sao lại")) return "storm";
            return "chat";
        }

        static TicketType? TypeOfMessage(KanbanBoard board, string m)
        {
            int i = m.IndexOf('#');
            if (i < 0) return null;
            int j = i + 1;
            while (j < m.Length && char.IsDigit(m[j])) j++;
            var t = int.TryParse(m.Substring(i + 1, j - i - 1), out int id) ? board.Get(id) : null;
            return t?.type;
        }

        void OnMessage(KanbanBoard.Message m)
        {
            string icon = MessageIcon(m.text);
            if (m.senderId < 0 || m.senderId >= env.employees.Count)
            {
                AddFeed(null, TypeOfMessage(env.board, m.text), "alert", m.text, UIFactory.Waiting);
                Toast(m.text);
                return;
            }
            var who = env.employees[m.senderId];
            AddFeed(who, TypeOfMessage(env.board, m.text), icon, m.text);
            if (who.isPresent) _overlay.Say(who, icon, m.text);
        }

        void OnTicketAdded(Ticket t) => AddFeed(null, t.type, t.IsClient ? "wave" : "box", t.IsClient ? $"Khách tới Sảnh, chờ tới {DeadlineText(t.deadline)}" : $"Việc mới #{t.id}: {TypeName(t.type)}, hạn {DeadlineText(t.deadline)}", UIFactory.AccentText);

        void OnTicketDone(Ticket t)
        {
            var who = t.ownerId >= 0 && t.ownerId < env.employees.Count ? env.employees[t.ownerId] : null;
            AddFeed(who, t.type, t.CompletedOnTime ? "star" : "sweat", $"Xong #{t.id} {(t.CompletedOnTime ? "đúng hạn" : "nhưng trễ")}", t.CompletedOnTime ? UIFactory.Working : UIFactory.Bad);
        }

        void OnClientGone(Ticket t) => AddFeed(null, t.type, "storm", $"Khách #{t.id} bỏ về", UIFactory.Bad);

        /// <summary>Thông báo nổi giữa phía trên bản đồ, tự mất sau 4 giây.</summary>
        void Toast(string msg)
        {
            if (_toasts == null) return;
            for (int i = _toasts.childCount - 1; i >= 0; i--)   // trùng nội dung: làm mới
                if (_toasts.GetChild(i).GetComponentInChildren<Text>().text == msg) DestroyImmediate(_toasts.GetChild(i).gameObject);
            while (_toasts.childCount > 2) DestroyImmediate(_toasts.GetChild(0).gameObject);
            var box = UIFactory.Card(_toasts, "Toast", new Vector2(0.5f, 1), new Vector2(0.5f, 1), Vector2.zero, Vector2.zero, UIFactory.Rgb(28, 33, 45, 0.97f), 10);
            box.raycastTarget = false;
            box.rectTransform.pivot = new Vector2(0.5f, 1);
            var bar = UIFactory.Rounded(UIFactory.Box(box.transform, "Bar", Vector2.zero, new Vector2(0, 1), UIFactory.Waiting, new Vector2(6, 9), new Vector2(10, -9)), 2);
            bar.raycastTarget = false;
            var t = UIFactory.Label(box.transform, msg, 16, TextAnchor.MiddleLeft);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.rectTransform.offsetMin = new Vector2(20, 0);
            box.rectTransform.sizeDelta = new Vector2(t.preferredWidth + 38, 40);
            Destroy(box.gameObject, 4f * Mathf.Max(1f, Time.timeScale));
            for (int i = 0; i < _toasts.childCount; i++) ((RectTransform)_toasts.GetChild(i)).anchoredPosition = new Vector2(0, -(_toasts.childCount - 1 - i) * 46f);
            _toasts.anchoredPosition = new Vector2((_insets.x - _insets.z) * 0.5f, -TopH - 16);
        }

        // ------------------------------------------------------------------ dành cho hướng dẫn ngày đầu (Tutorial)

        public float Speed => _speed;
        public bool Paused => _paused;
        public Employee Selected => _selected;
        public void RefreshNow() => Refresh();
        static RectTransform Rt(Component c) => c != null ? (RectTransform)c.transform : null;
        public RectTransform MeetingButton => Rt(_meeting);
        public RectTransform OvertimeButton => Rt(_overtime);
        public RectTransform EarlyButton => Rt(_early);
        public RectTransform ViewButtons => _speedButtons.Count > 0 ? (RectTransform)_dayIcon.transform.parent.parent.parent.Find("Group") : null;

        /// <summary>Mở cột bên, bỏ lọc và cuộn tới dòng của một việc (để chỉ cho người chơi).</summary>
        public void RevealTicket(Ticket t)
        {
            if (TwoP) return;
            if (!_sideOpen) { _sideOpen = true; _side.gameObject.SetActive(true); UpdateInsets(); }
            for (int i = 0; i < _typeHidden.Length; i++) _typeHidden[i] = false;
            _search.text = "";
            Refresh();
            Canvas.ForceUpdateCanvases();
            int k = _rowTickets.IndexOf(t);
            float over = _ticketScroll.content.rect.height - _ticketScroll.viewport.rect.height;
            _ticketScroll.verticalNormalizedPosition = k < 0 || over <= 0f ? 1f : 1f - Mathf.Clamp01((k * 34f - _ticketScroll.viewport.rect.height * 0.4f) / over);
        }

        public RectTransform TicketRowOf(Ticket t)
        {
            int i = _rowTickets.IndexOf(t);
            return i >= 0 && i < _ticketRows.Count ? Rt(_ticketRows[i].button) : null;
        }

        StaffRow StaffRowOf(Employee e)
        {
            int i = _staffBound[0].IndexOf(e);
            return i >= 0 && i < _staffRows[0].Count ? _staffRows[0][i] : null;
        }

        public RectTransform StaffCard(Employee e) => Rt(StaffRowOf(e)?.bg);
        public RectTransform PraiseButton(Employee e) => Rt(StaffRowOf(e)?.praise);

        public RectTransform SpeedButton(float speed)
        {
            int i = _speedValues.IndexOf(speed);
            return i >= 0 ? Rt(_speedButtons[i]) : null;
        }

        /// <summary>Nút mua đồ đầu tiên và cuối cùng còn hiện (để khoanh cả dãy).</summary>
        public bool ShopButtons(out RectTransform first, out RectTransform last)
        {
            first = last = null;
            foreach (var b in _shopButtons)
            {
                if (!b.gameObject.activeSelf) continue;
                if (first == null) first = Rt(b);
                last = Rt(b);
            }
            return first != null;
        }

        public RectTransform AffordableShopButton()
        {
            foreach (var b in _shopButtons) if (b.gameObject.activeSelf && b.interactable) return Rt(b);
            return null;
        }
    }
}
