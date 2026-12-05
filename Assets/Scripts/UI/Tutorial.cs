using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace MASGame
{
    /// <summary>
    /// Ngày đầu tiên có hướng dẫn (chơi đơn, lượt chơi đầu). Gồm 2 phần:
    ///   1. Từng bước: mỗi bước giao MỘT thao tác, mũi tên chỉ đúng chỗ cần bấm, game dừng chờ người chơi làm xong.
    ///      Xen kẽ là các bước "quan sát": game chạy, thanh dưới bản đồ nói đang chờ điều gì.
    ///   2. Tự chơi tới hết ngày 1: thanh mục tiêu + gợi ý theo tình hình thật trên bảng việc và nhân viên.
    /// Báo cáo cuối ngày 1 chấm mục tiêu (<see cref="DayOneSummary"/>).
    /// Trong phần 1 không sinh việc ngẫu nhiên; cả ngày 1 không có sự kiện bất ngờ.
    /// Phím: Enter = nút chính, Esc = bỏ qua toàn bộ hướng dẫn.
    /// </summary>
    public class Tutorial : MonoBehaviour
    {
        public const string PrefKey = "masgame_tutorial_done_v3";
        const int GoalOnTime = 3, GoalClients = 1, GoalPraise = 2;

        class Step
        {
            public string title, body, task;     // task: việc phải làm (null = chỉ đọc)
            public Func<Rect?> target;           // vùng cần khoanh; null = không khoanh
            public Func<RectTransform> click;    // chỗ cần bấm (mũi tên)
            public Func<bool> done;              // đã làm xong chưa; null = bước chỉ đọc
            public Func<string> result;          // giải thích sau khi làm xong
            public Action enter;
            public Func<Ticket> assist;          // quan sát: việc phải có người nhận, xem EnsureClaimed
            public bool watch;                   // bước quan sát: game chạy, dùng thanh dưới bản đồ
            public float timeout;                // quan sát quá lâu (giây thực): cho đi tiếp
            public string timeoutText;
        }

        static readonly Color Gold = new Color(1f, 0.82f, 0.3f, 1f);

        OfficeEnvironment _env;
        GameHUD _hud;
        Canvas _canvas;
        RectTransform _root, _frame, _card, _bar;
        readonly Image[] _shade = new Image[4];
        Image _blocker, _taskBox;
        Text _title, _body, _counter, _task, _pointer, _barTitle, _barText;
        Button _next, _skipStep, _barNext;
        readonly List<Step> _steps = new List<Step>();
        int _i = -1;
        bool _done, _free;
        float _watchTime, _assistAt, _doneAt, _hintAt;
        Func<Rect?> _hintTarget;
        Ticket _ticket, _client;
        Employee _praise;
        int _praiseStart;

        public static bool ShouldShow => GameSettings.forceTutorial || PlayerPrefs.GetInt(PrefKey, 0) == 0;

        // Dùng cho bản tự kiểm tra (TutorialSelfTest).
        public int StepIndex => _i;
        public int StepCount => _steps.Count;
        public bool FreePlay => _free;
        public bool StepDone => _done;
        public string StepTitle => _i >= 0 && _i < _steps.Count ? _steps[_i].title : "";
        public string BarText => _barText.text;

        /// <summary>Tâm vùng đang được gợi ý lúc tự chơi (pixel màn hình).</summary>
        public Vector2? HintCenter => _free && _hintTarget?.Invoke() is Rect r ? r.center * _canvas.scaleFactor : (Vector2?)null;

        /// <summary>Nút người chơi cần bấm lúc này (null = đang chờ game chạy).</summary>
        public RectTransform NextClick
        {
            get
            {
                if (_free || _i < 0 || _i >= _steps.Count) return null;
                var s = _steps[_i];
                if (s.watch) return _barNext.gameObject.activeInHierarchy ? (RectTransform)_barNext.transform : null;
                return _done || s.done == null ? (RectTransform)_next.transform : s.click?.Invoke();
            }
        }

        public static Tutorial Show(Canvas canvas, OfficeEnvironment env, GameHUD hud)
        {
            var go = new GameObject("Tutorial", typeof(RectTransform));
            go.transform.SetParent(canvas.transform, false);
            var t = go.AddComponent<Tutorial>();
            t.Init(canvas, env, hud);
            return t;
        }

        // ------------------------------------------------------------------ dựng giao diện

        void Init(Canvas canvas, OfficeEnvironment env, GameHUD hud)
        {
            _canvas = canvas;
            _env = env;
            _hud = hud;
            _root = (RectTransform)transform;
            _root.anchorMin = Vector2.zero;
            _root.anchorMax = Vector2.one;
            _root.offsetMin = _root.offsetMax = Vector2.zero;
            _root.SetAsLastSibling();

            for (int k = 0; k < 4; k++)
            {
                _shade[k] = UIFactory.Box(_root, "Shade", Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.62f));
                _shade[k].rectTransform.pivot = Vector2.zero;
            }
            // Chặn bấm vào vùng khoanh ở bước chỉ đọc hoặc khi đã làm xong (bấm thêm lần nữa sẽ đổi GẤP thành Thấp).
            _blocker = UIFactory.Box(_root, "Blocker", Vector2.zero, Vector2.zero, Color.clear);
            _blocker.rectTransform.pivot = Vector2.zero;

            _frame = UIFactory.Rect(_root, "Frame", Vector2.zero, Vector2.zero);
            _frame.pivot = Vector2.zero;
            foreach (var (a0, a1) in new[]
                     {
                         (new Vector2(0, 1), new Vector2(1, 1)), (new Vector2(0, 0), new Vector2(1, 0)),
                         (new Vector2(0, 0), new Vector2(0, 1)), (new Vector2(1, 0), new Vector2(1, 1)),
                     })
                UIFactory.Box(_frame, "Edge", a0, a1, Gold, new Vector2(-4, -4), new Vector2(4, 4)).raycastTarget = false;

            BuildCard();
            BuildBar();

            _pointer = UIFactory.Label(_root, "▼", 46, TextAnchor.LowerCenter, Gold);
            _pointer.rectTransform.anchorMin = _pointer.rectTransform.anchorMax = Vector2.zero;
            _pointer.rectTransform.pivot = new Vector2(0.5f, 0f);
            _pointer.rectTransform.sizeDelta = new Vector2(80, 60);
            _pointer.verticalOverflow = VerticalWrapMode.Overflow;
            var outline = _pointer.gameObject.AddComponent<Outline>();
            outline.effectColor = Color.black;
            outline.effectDistance = new Vector2(2, -2);

            BuildSteps();
            _env.spawner.Hold();                                     // chỉ có việc do hướng dẫn đưa ra
            if (_env.events != null) _env.events.BeginDay(false);    // ngày 1 không có sự kiện bất ngờ
            Go(0);
        }

        void BuildCard()
        {
            var card = UIFactory.Box(_root, "Card", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Color(0.12f, 0.13f, 0.18f, 0.98f));
            _card = card.rectTransform;
            _card.sizeDelta = new Vector2(640, 400);
            UIFactory.Rounded(card, 14);
            UIFactory.Ring(card.transform, UIFactory.LineStrong, 14);
            UIFactory.Rounded(UIFactory.Box(_card, "Accent", new Vector2(0, 1), new Vector2(1, 1), Gold, new Vector2(16, -5), new Vector2(-16, 0)), 2);
            _title = UIFactory.Title(_card, "", 33, TextAnchor.UpperLeft, Gold);
            _title.rectTransform.offsetMin = new Vector2(26, 0);
            _title.rectTransform.offsetMax = new Vector2(-110, -20);
            _counter = UIFactory.Label(_card, "", 16, TextAnchor.UpperRight, UIFactory.Dim);
            _counter.rectTransform.offsetMin = new Vector2(26, 0);
            _counter.rectTransform.offsetMax = new Vector2(-26, -28);
            _body = UIFactory.Label(_card, "", 20, TextAnchor.UpperLeft);
            _body.rectTransform.offsetMin = new Vector2(26, 146);
            _body.rectTransform.offsetMax = new Vector2(-26, -68);

            _taskBox = UIFactory.Box(_card, "Task", new Vector2(0, 0), new Vector2(1, 0), UIFactory.Accent, new Vector2(20, 76), new Vector2(-20, 140));
            UIFactory.Rounded(_taskBox, 9);
            _task = UIFactory.Label(_taskBox.transform, "", 20, TextAnchor.MiddleLeft, Color.white);
            _task.rectTransform.offsetMin = new Vector2(14, 2);
            _task.rectTransform.offsetMax = new Vector2(-14, -2);

            var btns = UIFactory.Rect(_card, "Buttons", new Vector2(0, 0), new Vector2(1, 0), new Vector2(20, 14), new Vector2(-20, 64));
            UIFactory.HList(btns, 10, 0);
            UIFactory.Size(UIFactory.Button(btns, "Bỏ qua hướng dẫn", SkipAll, UIFactory.Row, 15), 170);
            UIFactory.Size(UIFactory.Rect(btns, "Spacer", Vector2.zero, Vector2.one), 10, -1, 1);
            _skipStep = UIFactory.Button(btns, "Bỏ qua bước này", () => Go(_i + 1), UIFactory.Row, 15);
            UIFactory.Size(_skipStep, 160);
            _next = UIFactory.Button(btns, "Tiếp ▶", () => Go(_i + 1), UIFactory.Good, 19);
            UIFactory.Size(_next, 200);
        }

        /// <summary>Thanh hướng dẫn dưới bản đồ: dùng khi game đang chạy nên không che văn phòng.</summary>
        void BuildBar()
        {
            var bar = UIFactory.Box(_root, "Bar", new Vector2(0, 0), new Vector2(1, 0), new Color(0.12f, 0.13f, 0.18f, 0.97f), new Vector2(408, 252), new Vector2(-12, 336));
            bar.raycastTarget = false;
            _bar = bar.rectTransform;
            UIFactory.Rounded(bar, 12);
            UIFactory.Ring(bar.transform, UIFactory.LineStrong, 12);
            var acc = UIFactory.Rounded(UIFactory.Box(_bar, "Accent", new Vector2(0, 0), new Vector2(0, 1), Gold, new Vector2(7, 10), new Vector2(11, -10)), 2);
            acc.raycastTarget = false;
            _barTitle = UIFactory.Label(_bar, "", 18, TextAnchor.UpperLeft, Gold);
            _barTitle.rectTransform.offsetMin = new Vector2(20, 0);
            _barTitle.rectTransform.offsetMax = new Vector2(-180, -6);
            _barText = UIFactory.Label(_bar, "", 18, TextAnchor.UpperLeft);
            _barText.rectTransform.offsetMin = new Vector2(20, 0);
            _barText.rectTransform.offsetMax = new Vector2(-180, -32);
            _barNext = UIFactory.Button(_bar, "Tiếp ▶", () => Go(_i + 1), UIFactory.Good, 18);
            var rt = (RectTransform)_barNext.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(1, 0.5f);
            rt.sizeDelta = new Vector2(150, 46);
            rt.anchoredPosition = new Vector2(-88, 0);
        }

        // ------------------------------------------------------------------ nội dung từng bước

        string NameOf(int id) => id >= 0 && id < _env.employees.Count ? _env.employees[id].displayName : "Một nhân viên";

        void BuildSteps()
        {
            _steps.Add(new Step
            {
                title = "Ngày đầu làm Trưởng nhóm",
                body = "Bạn quản lý <b>8 nhân viên</b>. Họ <b>tự chọn việc và tự làm</b>.\n\n" +
                       "Phần của bạn: chỉ ra việc nào cần làm trước, giữ cho mọi người đỡ căng thẳng và đừng để khách chờ.\n\n" +
                       "<b>Mục tiêu:</b> hết 5 ngày có từ một nửa số việc xong đúng hạn. Càng nhiều việc đúng hạn, càng nhiều sao.",
            });

            _steps.Add(new Step
            {
                title = "Làm quen nhân viên",
                body = "Nửa dưới của cột bên trái là đội của bạn. Bấm vào một người để xem ngăn chi tiết, trong đó có:\n" +
                       "<color=#7ee08f>Năng lượng</color>: thấp thì đi nghỉ.\n" +
                       "<color=#ff8a80>Stress</color>: cao thì làm chậm và dễ sinh lỗi.\n" +
                       "<color=#8fb4ff>Giao lưu</color>: cao thì muốn đi trò chuyện.",
                task = "Bấm vào thẻ nhân viên có mũi tên.",
                enter = () => _hud.ClearSelection(),
                target = () => Ui(_hud.StaffCard(_env.employees[0])),
                click = () => _hud.StaffCard(_env.employees[0]),
                done = () => _hud.Selected != null,
                result = () => $"Ngăn bên phải cho biết mọi thứ về <b>{_hud.Selected?.displayName}</b>. Mũi tên trên bản đồ chỉ chỗ người đó đang đứng; nút <b>Theo dõi</b> cho camera đi theo.\n\n" +
                               "Bấm thẳng vào một người trên bản đồ cũng được. Lăn chuột để phóng to, thu nhỏ; kéo chuột để di chuyển bản đồ.",
            });

            _steps.Add(new Step
            {
                title = "Quan sát: nhân viên tự nhận việc",
                body = "Nhân viên tự chọn việc, đi tới bảng Kanban (khung vàng) để nhận, rồi về bàn làm.",
                target = () => Room(ZoneType.KanbanWall),
                watch = true,
                done = () => ClaimedCount() >= 2,
                result = () => "Đã có người nhận việc. Tên người làm hiện trên từng dòng ở cột bên trái.",
                timeout = 40f, timeoutText = "Cả đội còn đang đi lại. Bạn có thể xem tiếp hoặc sang bước sau.",
            });

            _steps.Add(new Step
            {
                title = "Đặt việc GẤP",
                body = "Một việc mới vừa tới. Mỗi dòng ghi: loại việc, độ khó (<color=#ffd76a>*</color>), mức ưu tiên, người làm và <b>hạn chót</b>.\n\n" +
                       "Việc <color=#ff6b6b><b>GẤP</b></color> được đưa lên đầu bảng để nhân viên thấy trước.",
                task = "Bấm vào dòng có mũi tên để đổi từ Thường sang GẤP.",
                enter = () => _ticket = AddGuidedTicket(TicketType.Code),
                target = () => Ui(_hud.TicketRowOf(_ticket)),
                click = () => _hud.TicketRowOf(_ticket),
                done = () => _ticket.priority == TicketPriority.Urgent,
                result = () => $"Việc <b>#{_ticket.id}</b> giờ là <color=#ff6b6b><b>GẤP</b></color> và được xếp lên đầu bảng.\n\n" +
                               "Mỗi lần bấm, mức ưu tiên xoay vòng: Thấp, Thường, GẤP. Đừng đặt GẤP cho mọi việc. Việc nào đã <color=#ff6b6b>TRỄ</color> thì hạ xuống <b>Thấp</b> để nhường người cho việc còn kịp.",
            });

            _steps.Add(new Step
            {
                title = "Quan sát: chờ người nhận việc gấp",
                body = "Ai rảnh có thể tới nhận. Người đang làm dở sẽ làm xong rồi mới nhận việc mới.",
                target = () => Ui(_hud.TicketRowOf(_ticket)),
                watch = true,
                assist = () => _ticket,
                done = () => _ticket.claimedTime >= 0f,
                result = () => $"{NameOf(_ticket.ownerId)} đã nhận việc gấp.",
                timeout = 40f, timeoutText = "Chưa ai nhận vì còn bận. Việc này vẫn nằm ở đầu bảng. Bạn cứ sang bước sau.",
            });

            _steps.Add(new Step
            {
                title = "Khen để giảm stress",
                body = "Nút <color=#7ee08f><b>Khen</b></color> giảm stress và thêm năng lượng cho một người.\n\n" +
                       "Mỗi người chỉ khen được <b>1 lần mỗi giờ</b> trong game, nên hãy để dành cho người đang căng nhất.",
                task = "Bấm nút Khen có mũi tên.",
                enter = () => { _praiseStart = _env.praiseCount; _praise = MostStressed(); },
                target = () => _praise != null ? Ui(_hud.StaffCard(_praise)) : null,
                click = () => _praise != null ? _hud.PraiseButton(_praise) : null,
                done = () => _praise == null || _env.praiseCount > _praiseStart,
                result = () =>
                {
                    if (_praise == null) return "Mọi người vừa được khen rồi, để lúc khác nhé.";
                    string s = $"<b>{_praise.displayName}</b> bớt stress và khoẻ hơn.";
                    if (_praise.rivalId >= 0 && _praise.rivalId < _env.employees.Count)
                        s += $"\n\nNhưng <b>{NameOf(_praise.rivalId)}</b> là đối thủ của {_praise.displayName}. Nếu đang có mặt, người này sẽ ghen và căng thêm một chút.";
                    return s;
                },
            });

            _steps.Add(new Step
            {
                title = "Gọi họp",
                body = "Cả đội dừng tay khoảng <b>25 phút</b> trong game để họp. Sau đó mọi người làm <b>nhanh hơn 50% tới hết ngày</b>. Mỗi ngày họp được 1 lần.\n\n" +
                       "Vì vậy nên họp ngay đầu ngày. Tránh gọi khi có việc sắp trễ hoặc khách đang chờ.",
                task = "Bấm nút Gọi họp.",
                target = () => Ui(_hud.MeetingButton),
                click = () => _hud.MeetingButton,
                done = () => _env.MetToday(0),
                result = () => "Mọi người sẽ tạm dừng việc để vào phòng họp. Phần việc đã làm không bị mất.",
            });

            _steps.Add(new Step
            {
                title = "Quan sát: cuộc họp",
                body = "Cả đội đang vào Phòng họp (khung vàng).",
                target = () => Room(ZoneType.MeetingRoom),
                watch = true,
                done = () => !_env.InMeeting(0),
                result = () => "Họp xong! Cả đội làm nhanh hơn 50% tới hết ngày.",
                timeout = 40f, timeoutText = "Cuộc họp sắp xong.",
            });

            _steps.Add(new Step
            {
                title = "Chỉnh tốc độ",
                body = "Một ngày làm việc 9:00–18:00 dài khoảng <b>5 phút</b> ở tốc độ 1x.\n\n" +
                       "Khi mọi việc ổn, tăng tốc cho nhanh. Khi rối, nhấn phím <b>Space</b> để tạm dừng. Lúc tạm dừng bạn vẫn đặt GẤP và khen được.",
                task = "Bấm nút 2x.",
                target = () => Ui(_hud.SpeedButton(2f)),
                click = () => _hud.SpeedButton(2f),
                done = () => !_hud.Paused && _hud.Speed == 2f,
                result = () => "Từ giờ game chạy nhanh gấp đôi. Bạn đổi lại lúc nào cũng được.",
            });

            _steps.Add(new Step
            {
                title = "Có khách tới!",
                body = "Một khách vừa tới <b>Sảnh</b>. Khách chỉ chờ <b>vài giờ</b> trong game, quá hạn là bỏ về. Tiếp khách xong được <b>gấp đôi tiền</b>.\n\n" +
                       "Việc <color=#c39bff><b>Gặp khách</b></color> cũng nằm trên bảng như mọi việc khác.",
                task = "Bấm vào dòng Gặp khách để đặt GẤP.",
                enter = () => _client = AddGuidedTicket(TicketType.Client),
                target = () => Ui(_hud.TicketRowOf(_client)),
                click = () => _hud.TicketRowOf(_client),
                done = () => _client.priority == TicketPriority.Urgent,
                result = () => "Tốt! Giờ xem ai sẽ ra Sảnh đón khách.",
            });

            _steps.Add(new Step
            {
                title = "Quan sát: đón khách",
                body = "Người nhận việc sẽ ra Sảnh (khung vàng) đón, rồi đưa khách vào Phòng họp.",
                target = () => Room(ZoneType.Lobby),
                watch = true,
                assist = () => _client,
                done = () => _client.greeted || _client.IsDone || _client.clientLeft,
                result = () => _client.clientLeft
                    ? "Khách chờ lâu quá nên đã bỏ về. Lần sau hãy đặt GẤP ngay khi thấy khách ở Sảnh."
                    : $"{NameOf(_client.ownerId)} đã đón khách và đang vào Phòng họp.",
                timeout = 50f, timeoutText = "Chưa ai rảnh để đón. Khách vẫn đang chờ. Bạn có thể xem tiếp hoặc sang bước sau.",
            });

            _steps.Add(new Step
            {
                title = "Mua đồ cho văn phòng",
                body = "Mỗi việc hoàn thành đem về <color=#ffd76a><b>tiền</b></color> (số màu vàng ở thanh trên). Đồ mới giúp nhân viên hồi phục nhanh hơn, tác dụng ghi ngay trên nút.\n\n" +
                       "Nút mờ là chưa đủ tiền. Giá khá cao, nên hãy chọn món cần nhất trước: đội hay mệt thì mua máy cà phê, hay căng thẳng thì mua sofa.",
                target = () => _hud.ShopButtons(out var a, out var b) ? Union(Ui(a), Ui(b)) : null,
            });

            _steps.Add(new Step
            {
                title = "Cuối ngày",
                body = "<b>18:00</b> là tan làm. Hai nút này đổi giờ về:\n" +
                       "<b>Làm thêm giờ</b>: làm tới 20:00 để kịp việc, nhưng mệt hơn.\n" +
                       "<b>Về sớm</b>: nghỉ lúc 17:00, hôm sau bớt stress.\n\n" +
                       "Việc đã quá hạn khi hết ngày sẽ bị khách huỷ.\n" +
                       "Từ <b>16:00</b>, mục Điều hành báo trước <b>ngày mai</b> nhẹ, vừa, bận hay cao điểm để bạn quyết định.",
                target = () => Union(Ui(_hud.OvertimeButton), Ui(_hud.EarlyButton)),
            });

            _steps.Add(new Step
            {
                title = "Giờ tới lượt bạn!",
                body = "Hãy tự điều hành tới hết ngày 1. Mục tiêu:\n" +
                       $"1. Hoàn thành <b>{GoalOnTime} việc</b> đúng hạn\n" +
                       $"2. Tiếp xong <b>{GoalClients} khách</b>\n" +
                       $"3. Khen nhân viên <b>{GoalPraise} lần</b>\n\n" +
                       "Thanh dưới bản đồ luôn cho biết nên làm gì tiếp theo.",
            });
        }

        /// <summary>Việc do hướng dẫn đưa ra: dễ, mức Thường, hạn rộng để người mới kịp thao tác.</summary>
        Ticket AddGuidedTicket(TicketType type)
        {
            float now = _env.clock.Now;
            var t = _env.board.AddTicket(type, 1, TicketPriority.Normal, now, now + 3.5f);
            _hud.RevealTicket(t);
            return t;
        }

        /// <summary>
        /// Chỉ dùng trong hướng dẫn: sau vài giây mà AI chưa ai nhận việc mẫu thì giao cho người ít bận nhất,
        /// để thao tác đúng của người mới luôn có kết quả. Từ phần tự chơi trở đi AI quyết định hoàn toàn.
        /// </summary>
        void EnsureClaimed(Ticket t)
        {
            if (!_env.board.IsAvailable(t) || _env.InMeeting(0)) return;
            if (t.reservedBy >= 0 && _env.clock.Now <= t.reservedUntil) return;   // đã có người báo nhận
            foreach (var e in _env.employees)                                     // hoặc đang trên đường đi nhận
                if (e.controller.Busy && e.controller.CurrentAction == EmployeeAction.ClaimTicket && e.controller.ActionTargetId == t.id) return;
            Vector2 goal = RoomCenter(t.IsClient ? ZoneType.Lobby : ZoneType.KanbanWall);
            Employee best = null;
            float bestScore = float.MinValue;
            foreach (var e in _env.employees)
            {
                if (!e.gameObject.activeSelf || !e.isPresent) continue;
                var cur = e.CurrentTicket;
                bool holding = cur != null && !cur.IsDone;
                float score = e.energy * 0.2f - Vector2.Distance(e.transform.position, goal) * 3f - (holding ? 200f : 0f) - (holding && cur.ownerId == e.id ? 200f : 0f);
                if (score > bestScore) { bestScore = score; best = e; }
            }
            if (best != null) best.controller.Execute(EmployeeAction.ClaimTicket, t);
        }

        Vector2 RoomCenter(ZoneType z)
        {
            foreach (var r in OfficeLayout.Rooms)
                if (r.zone == z) return _env.grid.CellCenter(new Vector2Int(r.rect.x + r.rect.width / 2, r.rect.y + r.rect.height / 2));
            return Vector2.zero;
        }

        int ClaimedCount()
        {
            int n = 0;
            foreach (var t in _env.board.Tickets) if (t.claimedTime >= 0f) n++;
            return n;
        }

        Employee MostStressed()
        {
            Employee best = null;
            foreach (var e in _env.employees)
                if (e.gameObject.activeSelf && _env.CanPraise(e) && (best == null || e.stress > best.stress)) best = e;
            return best;
        }

        // ------------------------------------------------------------------ điều khiển bước

        void Go(int i)
        {
            if (_free) return;
            if (i >= _steps.Count) { StartFreePlay(); return; }
            _i = i;
            _done = false;
            _watchTime = 0f;
            _assistAt = 5f;
            var s = _steps[i];
            s.enter?.Invoke();
            if (i > 1) _hud.ClearSelection();              // đóng ngăn chi tiết mở ở bước 2
            if (s.watch && _hud.Cam != null) _hud.Cam.Overview();   // khung vàng trỏ vào phòng: cần thấy cả văn phòng

            _card.gameObject.SetActive(!s.watch);
            _bar.gameObject.SetActive(s.watch);
            if (s.watch)
            {
                _barTitle.text = s.title;
                _barText.text = s.body;
                _barNext.gameObject.SetActive(false);
                _hud.SetSpeed(_hud.Speed);   // chạy tiếp ở tốc độ đang chọn
            }
            else
            {
                _hud.SetSpeed(0f);
                _title.text = s.title;
                _body.text = s.body;
                _counter.text = $"{i + 1} / {_steps.Count}";
                _taskBox.gameObject.SetActive(s.task != null);
                _taskBox.color = UIFactory.Accent;
                _task.text = $"<b>Việc cần làm:</b> {s.task}";
                _next.gameObject.SetActive(s.done == null);
                _skipStep.gameObject.SetActive(s.done != null);
                UIFactory.SetLabel(_next, i == _steps.Count - 1 ? "Bắt đầu ▶" : "Tiếp ▶");
            }
            Layout();
        }

        void Complete(Step s)
        {
            _done = true;
            _doneAt = Time.unscaledTime;
            string text = s.result?.Invoke() ?? "";
            if (s.watch)
            {
                _barTitle.text = "<color=#7ee08f>✔ " + s.title.Replace("Quan sát: ", "") + "</color>";
                _barText.text = text;
                _barNext.gameObject.SetActive(true);
                return;
            }
            _body.text = text;
            _taskBox.color = new Color(0.20f, 0.50f, 0.30f, 1f);
            _task.text = "<b>✔ Làm đúng rồi!</b>";
            _skipStep.gameObject.SetActive(false);
            _next.gameObject.SetActive(true);
        }

        // LateUpdate: chạy sau khi EventSystem và HUD đã xử lý cú bấm trong cùng khung hình.
        void LateUpdate()
        {
            if (_hud.HoldsKeys) return;   // đang hỏi về menu
            if (!_env.clock.running) { HideAll(); _hud.SetBottomExtra(0f); return; }   // hết ngày: nhường chỗ cho báo cáo
            // dải hướng dẫn nằm giữa cột bên và ngăn chi tiết
            _bar.offsetMin = new Vector2(_hud.Insets.x + 12f, _bar.offsetMin.y);
            _bar.offsetMax = new Vector2(-_hud.Insets.z - 12f, _bar.offsetMax.y);
            _hud.SetBottomExtra(_bar.gameObject.activeSelf || !_free ? 96f : 0f);
            var k = Keyboard.current;
            if (!_free && k != null && k.escapeKey.wasPressedThisFrame) { SkipAll(); return; }
            if (_free) { UpdateFreePlay(); return; }

            var s = _steps[_i];
            if (!_done && s.done != null && s.done()) Complete(s);
            if (s.watch)
            {
                if (_done)
                {
                    if (Time.unscaledTime - _doneAt > 5f) { Go(_i + 1); return; }
                }
                else
                {
                    if (!_hud.Paused) _watchTime += Time.unscaledDeltaTime;
                    if (s.assist != null && _watchTime > _assistAt) { _assistAt = _watchTime + 3f; EnsureClaimed(s.assist()); }
                    bool late = _watchTime > s.timeout;
                    _barText.text = _hud.Paused ? "Game đang tạm dừng. Nhấn Space hoặc bấm 1x để chạy tiếp." : late ? s.timeoutText : s.body;
                    _barNext.gameObject.SetActive(late);
                }
            }
            else if (!_hud.Paused || Time.timeScale != 0f) _hud.SetSpeed(0f);   // đang đọc / đang thao tác: luôn dừng giờ

            if (k != null && (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame))
            {
                var b = s.watch ? _barNext : _next;
                if (b.gameObject.activeInHierarchy) { Go(_i + 1); return; }
            }
            Layout();
        }

        void StartFreePlay()
        {
            _free = true;
            MarkDone();
            _env.spawner.Resume();
            _card.gameObject.SetActive(false);
            foreach (var sh in _shade) sh.gameObject.SetActive(false);
            _blocker.gameObject.SetActive(false);
            _pointer.gameObject.SetActive(false);
            _bar.gameObject.SetActive(true);
            _barNext.gameObject.SetActive(true);
            _barNext.image.color = UIFactory.Row;
            UIFactory.SetLabel(_barNext, "Ẩn gợi ý");
            _barNext.onClick.RemoveAllListeners();
            _barNext.onClick.AddListener(HideAll);   // chỉ ẩn: báo cáo cuối ngày vẫn chấm mục tiêu
            _hud.SetSpeed(_hud.Speed);
        }

        void OnDestroy() { if (_hud != null) _hud.SetBottomExtra(0f); }

        void SkipAll()
        {
            MarkDone();
            _env.spawner.Resume();
            if (_env.events != null) _env.events.BeginDay(_env.eventsEnabled);
            _hud.SetSpeed(_hud.Speed);
            Destroy(gameObject);
        }

        static void MarkDone()
        {
            PlayerPrefs.SetInt(PrefKey, 1);
            PlayerPrefs.Save();
            GameSettings.forceTutorial = false;
        }

        void HideAll()
        {
            for (int c = 0; c < _root.childCount; c++) _root.GetChild(c).gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ tự chơi tới hết ngày 1

        static string Goal(string name, int v, int goal) =>
            v >= goal ? $"<color=#7ee08f>✔ {name} {v}/{goal}</color>" : $"<color=#e8eaf0>{name} {v}/{goal}</color>";

        string Goals(int onTime, int clients) =>
            Goal("Đúng hạn", onTime, GoalOnTime) + "     " + Goal("Tiếp khách", clients, GoalClients) + "     " + Goal("Khen", _env.praiseCount, GoalPraise);

        void UpdateFreePlay()
        {
            if (!_bar.gameObject.activeSelf) return;   // người chơi đã ẩn gợi ý
            if (Time.unscaledTime >= _hintAt)
            {
                _hintAt = Time.unscaledTime + 0.5f;
                var st = _env.board.stats;
                _barTitle.text = "MỤC TIÊU NGÀY 1:   " + Goals(st.completedOnTime, st.clientsServed);
                _barText.text = "<b>Gợi ý:</b> " + Hint(out _hintTarget);
            }
            var r = _hintTarget?.Invoke();
            _frame.gameObject.SetActive(r != null);
            if (r != null) SetRect(_frame, r.Value);
        }

        /// <summary>Việc đáng làm nhất lúc này, kèm vùng cần khoanh trên màn hình.</summary>
        string Hint(out Func<Rect?> target)
        {
            Ticket client = null, late = null, waiting = null;
            int open = 0;
            foreach (var t in _env.board.Tickets)
            {
                if (t.IsDone) continue;
                open++;
                if (t.IsClient && _env.board.IsAvailable(t) && t.priority == TicketPriority.Urgent) waiting = t;
                if (t.status == TicketStatus.Late) { if (t.priority != TicketPriority.Low && late == null) late = t; continue; }
                if (t.IsClient && _env.board.IsAvailable(t) && t.priority != TicketPriority.Urgent && (client == null || t.deadline < client.deadline)) client = t;
            }
            var urgent = client ?? late;
            if (urgent != null)
            {
                if (_hud.TicketRowOf(urgent) == null) _hud.RevealTicket(urgent);
                target = () => Ui(_hud.TicketRowOf(urgent));
                return client != null
                    ? $"khách đang chờ ở Sảnh. Bấm dòng <b>#{urgent.id}</b> cho tới khi hiện GẤP."
                    : $"việc <b>#{urgent.id}</b> đã trễ. Bấm dòng đó cho tới khi hiện Thấp, để mọi người lo việc còn kịp.";
            }
            if (!_env.MetToday(0) && _env.clock.Hour < 14f)
            {
                target = () => Ui(_hud.MeetingButton);
                return "hôm nay chưa họp. Bấm Gọi họp để cả đội làm nhanh hơn tới hết ngày.";
            }
            var e = MostStressed();
            if (e != null && (e.stress > 50f || _env.praiseCount < GoalPraise))
            {
                target = () => Ui(_hud.PraiseButton(e));
                return e.stress > 50f ? $"<b>{e.displayName}</b> đang căng thẳng. Bấm Khen." : $"khen thêm một người để đạt mục tiêu, ví dụ <b>{e.displayName}</b>.";
            }
            if (_env.clock.Hour > 16.5f && open >= 5 && !_env.overtimeToday)
            {
                target = () => Ui(_hud.OvertimeButton);
                return $"sắp hết giờ mà còn {open} việc. Có thể bật Làm thêm giờ, đổi lại cả đội mệt hơn.";
            }
            if (waiting != null)
            {
                target = null;   // không khoanh dòng này: bấm thêm lần nữa là GẤP thành Thấp
                return $"khách <b>#{waiting.id}</b> đã đặt GẤP, đang chờ người rảnh ra đón. Không cần bấm gì thêm.";
            }
            target = null;
            return "chưa có gì cần xử lý. Cứ quan sát, hoặc bấm 2x / 4x cho nhanh.";
        }

        /// <summary>Phần thêm vào báo cáo cuối ngày 1: chấm mục tiêu và giải thích cách tính sao.</summary>
        public string DayOneSummary(OfficeEnvironment.DayReport rep)
        {
            int stars = _env.WeekStars();
            var sb = new StringBuilder();
            sb.AppendLine("\n<b><color=#ffd76a>MỤC TIÊU NGÀY 1</color></b>");
            sb.AppendLine(Goals(rep.onTime, rep.clientsServed));
            sb.AppendLine();
            sb.AppendLine(stars > 0
                ? $"Nếu giữ được mức hôm nay, cuối tuần bạn nhận <color=#ffd76a>{new string('★', stars)}</color>."
                : "Hôm nay chưa đủ mức giữ hợp đồng. Còn 4 ngày để gỡ lại!");
            sb.AppendLine("<size=17>Mốc đúng hạn cả tuần: 50% ★  ·  65% ★★  ·  80% ★★★. Mỗi lỗi khách phát hiện tính như một việc trễ.</size>");
            sb.AppendLine("<size=17>Hôm nay là ngày nhẹ. Từ ngày 2 việc nhiều hơn, có thể có sự kiện bất ngờ và không còn gợi ý.</size>");
            sb.Append("\n<b>Mỗi ngày nhớ:</b> sáng gọi họp · khách tới thì đặt GẤP · việc đã trễ thì hạ Thấp · cuối ngày còn nhiều việc thì làm thêm giờ.");
            return sb.ToString();
        }

        // ------------------------------------------------------------------ bố cục

        void Layout()
        {
            var s = _steps[_i];
            Vector2 size = _root.rect.size;
            Rect? t = s.target?.Invoke();
            bool dim = !s.watch;
            foreach (var sh in _shade) sh.gameObject.SetActive(dim);
            _frame.gameObject.SetActive(t != null);
            _blocker.gameObject.SetActive(dim && t != null && (_done || s.done == null));

            var c = dim && !_done ? s.click?.Invoke() : null;
            _pointer.gameObject.SetActive(c != null && c.gameObject.activeInHierarchy);
            if (_pointer.gameObject.activeSelf)
            {
                var cr = CanvasRect(c);
                float bob = Mathf.Abs(Mathf.Sin(Time.unscaledTime * 4f)) * 14f;
                bool below = cr.yMax + 80f > size.y;   // nút sát mép trên màn hình: chỉ từ dưới lên
                _pointer.text = below ? "▲" : "▼";
                _pointer.rectTransform.anchoredPosition = new Vector2(cr.center.x, below ? cr.yMin - 66f - bob : cr.yMax + 4f + bob);
            }

            if (t == null)
            {
                if (!dim) return;
                SetRect(_shade[0].rectTransform, new Rect(0, 0, size.x, size.y));
                for (int k = 1; k < 4; k++) SetRect(_shade[k].rectTransform, Rect.zero);
                _card.anchoredPosition = Vector2.zero;
                return;
            }
            var r = t.Value;
            r.xMin = Mathf.Max(0, r.xMin); r.yMin = Mathf.Max(0, r.yMin);
            r.xMax = Mathf.Min(size.x, r.xMax); r.yMax = Mathf.Min(size.y, r.yMax);
            SetRect(_frame, r);
            if (!dim) return;
            SetRect(_blocker.rectTransform, r);
            SetRect(_shade[0].rectTransform, new Rect(0, 0, size.x, r.yMin));                       // dưới
            SetRect(_shade[1].rectTransform, new Rect(0, r.yMax, size.x, size.y - r.yMax));          // trên
            SetRect(_shade[2].rectTransform, new Rect(0, r.yMin, r.xMin, r.height));                 // trái
            SetRect(_shade[3].rectTransform, new Rect(r.xMax, r.yMin, size.x - r.xMax, r.height));   // phải

            // Thẻ luôn nằm ngoài vùng khoanh và chừa chỗ cho mũi tên: cạnh trái/phải với cột bên, trên/dưới với thanh ngang.
            Vector2 cs = _card.sizeDelta;
            float left = r.xMin, right = size.x - r.xMax, under = r.yMin, above = size.y - r.yMax;
            bool sidePanel = r.width < 460f && (r.xMax < 430f || (under > 100f && above > 64f));   // cột bên trái: thẻ luôn nằm bên phải cột
            Vector2 p;
            if (sidePanel)
                p = new Vector2(right >= left ? r.xMax + 50 + cs.x / 2 : r.xMin - 50 - cs.x / 2, Mathf.Clamp(r.center.y, cs.y / 2 + 20, size.y - cs.y / 2 - 20));
            else
                p = new Vector2(Mathf.Clamp(r.center.x, cs.x / 2 + 20, size.x - cs.x / 2 - 20), above >= under ? r.yMax + 100 + cs.y / 2 : r.yMin - 100 - cs.y / 2);
            _card.anchoredPosition = p - size / 2;
        }

        static void SetRect(RectTransform rt, Rect r)
        {
            rt.anchoredPosition = r.position;
            rt.sizeDelta = new Vector2(Mathf.Max(0, r.width), Mathf.Max(0, r.height));
        }

        Rect? Ui(RectTransform rt) => rt != null && rt.gameObject.activeInHierarchy ? CanvasRect(rt) : (Rect?)null;

        Rect? Room(ZoneType z)
        {
            foreach (var r in OfficeLayout.Rooms)
                if (r.zone == z) return WorldCellsToCanvas(r.rect);
            return null;
        }

        Rect CanvasRect(RectTransform rt)
        {
            var corners = new Vector3[4];
            rt.GetWorldCorners(corners);   // canvas overlay: world = pixel màn hình
            return ScreenToCanvas(Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y));
        }

        Rect ScreenToCanvas(Rect screen)
        {
            float s = _canvas.scaleFactor > 0f ? _canvas.scaleFactor : 1f;
            return new Rect(screen.x / s, screen.y / s, screen.width / s, screen.height / s);
        }

        Rect? WorldCellsToCanvas(RectInt cells)
        {
            var cam = Camera.main;
            if (cam == null || _env == null) return null;
            var g = _env.grid;
            Vector2 a = g.CellCenter(new Vector2Int(cells.xMin, cells.yMax - 1)) - new Vector2(0.5f, 0.5f);
            Vector2 b = g.CellCenter(new Vector2Int(cells.xMax - 1, cells.yMin)) + new Vector2(0.5f, 0.5f);
            Vector3 sa = cam.WorldToScreenPoint(a), sb = cam.WorldToScreenPoint(b);
            return ScreenToCanvas(Rect.MinMaxRect(Mathf.Min(sa.x, sb.x), Mathf.Min(sa.y, sb.y), Mathf.Max(sa.x, sb.x), Mathf.Max(sa.y, sb.y)));
        }

        static Rect? Union(Rect? a, Rect? b)
        {
            if (a == null) return b;
            if (b == null) return a;
            return Rect.MinMaxRect(Mathf.Min(a.Value.xMin, b.Value.xMin), Mathf.Min(a.Value.yMin, b.Value.yMin),
                                   Mathf.Max(a.Value.xMax, b.Value.xMax), Mathf.Max(a.Value.yMax, b.Value.yMax));
        }
    }
}
