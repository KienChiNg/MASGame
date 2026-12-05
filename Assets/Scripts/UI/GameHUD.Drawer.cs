using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MASGame
{
    /// <summary>
    /// Ngăn chi tiết nhân viên bên phải (mở khi bấm một nhân viên): chân dung, trạng thái, theo dõi / đưa vào giữa, khen,
    /// việc đang làm, chỉ số, kỹ năng, tính cách, bạn thân và đối thủ, những câu vừa nói. Bố cục theo ngăn "Agente" của Habblaud (MIT).
    /// </summary>
    public partial class GameHUD
    {
        RectTransform _drawer;
        Image _dFace, _dDot, _dNowIcon, _dTaskBar;
        Text _dName, _dRole, _dRoom, _dState, _dNow, _dNowSub, _dTask, _dTaskPct, _dFollowText, _dPraiseText, _dSaid;
        Button _dFollow, _dPraise, _dFriend, _dRival;
        readonly Image[] _dNeed = new Image[3], _dSkill = new Image[3];
        readonly Text[] _dNeedText = new Text[3], _dSkillText = new Text[3];
        RectTransform _dTraits;
        Employee _drawn;

        void BuildDrawer(Transform root)
        {
            var d = UIFactory.Card(root, "Drawer", new Vector2(1, 0), new Vector2(1, 1), new Vector2(-Gap - DrawerW, Gap + FeedH + Gap), new Vector2(-Gap, -TopH - Gap));
            _drawer = d.rectTransform;
            var bar = UIFactory.Rect(_drawer, "Bar", new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -44), Vector2.zero);
            UIFactory.Box(bar, "Edge", Vector2.zero, new Vector2(1, 0), UIFactory.Line, Vector2.zero, new Vector2(0, 1)).raycastTarget = false;
            var kind = UIFactory.Title(bar, "Nhân viên", 21, TextAnchor.MiddleLeft, UIFactory.Dim);
            kind.rectTransform.offsetMin = new Vector2(18, 0);
            var close = UIFactory.IconButton(bar, "close", ClearSelection, 36);
            Place((RectTransform)close.transform, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-42, -18), new Vector2(-6, 18));

            var view = UIFactory.Box(_drawer, "Viewport", Vector2.zero, Vector2.one, new Color(0, 0, 0, 0.001f), new Vector2(0, 8), new Vector2(0, -45));
            view.gameObject.AddComponent<RectMask2D>();
            var body = UIFactory.Rect(view.transform, "Body", new Vector2(0, 1), new Vector2(1, 1));
            body.pivot = new Vector2(0.5f, 1);
            UIFactory.VList(body, 7, 16);
            body.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            Scroll(view, body);

            // đầu ngăn: chân dung + tên
            var hero = Holder(body, 88);
            _dFace = Avatar(hero, 84, out var frame);
            frame.anchorMin = frame.anchorMax = new Vector2(0, 0.5f);
            frame.anchoredPosition = new Vector2(42, 0);
            _dName = Line(hero, 25, 98, 2, 34);
            _dRole = Line(hero, 14, 98, 36, 20, UIFactory.Dim);
            _dRoom = Line(hero, 14, 98, 60, 20, UIFactory.Dim);

            // trạng thái + nút
            var st = Holder(body, 34);
            _dDot = UIFactory.Rounded(UIFactory.Box(st, "Dot", new Vector2(0, 0.5f), new Vector2(0, 0.5f), UIFactory.Working), 2);
            _dDot.rectTransform.sizeDelta = new Vector2(12, 12);
            _dDot.rectTransform.anchoredPosition = new Vector2(7, 0);
            _dState = UIFactory.Label(st, "", 15);
            _dState.rectTransform.offsetMin = new Vector2(22, 0);
            _dState.rectTransform.offsetMax = new Vector2(-232, 0);
            _dState.fontStyle = FontStyle.Bold;
            _dFollow = Small(st, "follow", "Theo dõi", ToggleFollow, -232, -116, out _dFollowText);
            Small(st, "center", "Vào giữa", () => { if (_selected != null && cameraFit != null) cameraFit.CenterOn((Vector2)_selected.transform.position + Vector2.up * 0.8f); }, -110, 0, out _);

            _dPraise = UIFactory.Button(body, "", () => { if (_selected != null) env.Praise(_selected); Refresh(); }, UIFactory.Good, 15);
            UIFactory.Size(_dPraise, -1, 42);
            _dPraiseText = _dPraise.GetComponentInChildren<Text>();
            var hi = UIFactory.Icon(_dPraise.transform, "heart", 18, Color.white);
            hi.rectTransform.anchorMin = hi.rectTransform.anchorMax = new Vector2(0, 0.5f);
            hi.rectTransform.anchoredPosition = new Vector2(24, 0);

            Head(body, "Hiện tại");
            var now = Holder(body, 42);
            var box = UIFactory.Rounded(UIFactory.Box(now, "Box", new Vector2(0, 0.5f), new Vector2(0, 0.5f), UIFactory.Soft), 9);
            UIFactory.Ring(box.transform, UIFactory.Line, 9);
            box.rectTransform.sizeDelta = new Vector2(40, 40);
            box.rectTransform.anchoredPosition = new Vector2(20, 0);
            _dNowIcon = UIFactory.Box(box.transform, "Icon", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Color.white);
            _dNowIcon.preserveAspect = true;
            _dNowIcon.rectTransform.sizeDelta = new Vector2(24, 24);
            _dNow = Line(now, 16, 52, 1, 21);
            _dNowSub = Line(now, 13, 52, 22, 18, UIFactory.Dim);
            var task = Holder(body, 24);
            _dTask = Line(task, 13, 0, 0, 16, UIFactory.Dim);
            _dTaskPct = UIFactory.Label(task, "", 13, TextAnchor.UpperRight);
            _dTaskBar = UIFactory.Meter(task, Vector2.zero, new Vector2(1, 0), new Vector2(0, 0), new Vector2(0, 6), UIFactory.Waiting);

            Head(body, "Chỉ số");
            string[] needs = { "Năng lượng", "Stress", "Cần giao lưu" };
            for (int i = 0; i < 3; i++) _dNeed[i] = Gauge(body, needs[i], out _dNeedText[i]);

            Head(body, "Kỹ năng và tính cách");
            string[] skills = { "Code", "Design", "Test" };
            for (int i = 0; i < 3; i++) { _dSkill[i] = Gauge(body, skills[i], out _dSkillText[i]); _dSkill[i].color = TypeColor(Types[i].type); }
            _dTraits = Holder(body, 28);
            UIFactory.HList(_dTraits, 6, 0);

            Head(body, "Quan hệ");
            var rel = Holder(body, 32);
            _dFriend = Small(rel, "heart", "", () => SelectId(_selected != null ? _selected.friendId : -1), 0, 0, out _);
            Place((RectTransform)_dFriend.transform, Vector2.zero, new Vector2(0.5f, 1), Vector2.zero, new Vector2(-4, 0));
            _dRival = Small(rel, "warn", "", () => SelectId(_selected != null ? _selected.rivalId : -1), 0, 0, out _);
            Place((RectTransform)_dRival.transform, new Vector2(0.5f, 0), Vector2.one, new Vector2(4, 0), Vector2.zero);

            Head(body, "Vừa nói");
            _dSaid = UIFactory.Label(Holder(body, 80), "", 13, TextAnchor.UpperLeft, UIFactory.Dim);
            _dSaid.lineSpacing = 1.15f;
            _drawer.gameObject.SetActive(false);
        }

        static Text Line(Transform parent, int size, float x, float y, float h, Color? c = null)
        {
            var t = UIFactory.Label(parent, "", size, TextAnchor.MiddleLeft, c);
            t.verticalOverflow = VerticalWrapMode.Overflow;
            Place(t.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(x, -y - h), new Vector2(0, -y));
            return t;
        }

        static Button Small(Transform parent, string icon, string label, System.Action onClick, float x0, float x1, out Text text)
        {
            var b = UIFactory.Button(parent, label, onClick, UIFactory.Soft, 13);
            UIFactory.Ring(b.transform, UIFactory.LineStrong, 8);
            Place((RectTransform)b.transform, new Vector2(1, 0), new Vector2(1, 1), new Vector2(x0, 1), new Vector2(x1, -1));
            var ic = UIFactory.Icon(b.transform, icon, 15, UIFactory.Dim);
            ic.rectTransform.anchorMin = ic.rectTransform.anchorMax = new Vector2(0, 0.5f);
            ic.rectTransform.anchoredPosition = new Vector2(17, 0);
            text = b.GetComponentInChildren<Text>();
            text.alignment = TextAnchor.MiddleLeft;
            text.rectTransform.offsetMin = new Vector2(31, 0);
            return b;
        }

        static void Head(Transform body, string title)
        {
            var h = Holder(body, 36);
            UIFactory.Box(h, "Edge", new Vector2(0, 1), Vector2.one, UIFactory.Line, new Vector2(0, -6), new Vector2(0, -5)).raycastTarget = false;
            var t = UIFactory.Title(h, title, 21, TextAnchor.LowerLeft);
            t.rectTransform.offsetMin = new Vector2(0, 1);
        }

        static Image Gauge(Transform body, string label, out Text value)
        {
            var h = Holder(body, 18);
            UIFactory.Label(h, label, 14, TextAnchor.MiddleLeft, UIFactory.Dim);
            var m = UIFactory.Meter(h, Vector2.zero, Vector2.one, new Vector2(108, 5), new Vector2(-44, -5), UIFactory.Working);
            value = UIFactory.Label(h, "", 14, TextAnchor.MiddleRight);
            return m;
        }

        // ------------------------------------------------------------------ chọn nhân viên

        void Select(Employee e)
        {
            _selected = _selected == e ? null : e;
            if (cameraFit != null && cameraFit.Follow != null) cameraFit.SetFollow(_selected != null ? _selected.transform : null);
            ShowDrawer();
        }

        void SelectId(int id)
        {
            if (id >= 0 && id < env.employees.Count && env.employees[id] != _selected) Select(env.employees[id]);
        }

        public void ClearSelection()
        {
            if (_selected == null) return;
            _selected = null;
            if (cameraFit != null && cameraFit.Follow != null) cameraFit.SetFollow(null);
            ShowDrawer();
        }

        void ShowDrawer()
        {
            if (_drawer == null) return;
            bool on = _selected != null;
            if (_drawer.gameObject.activeSelf != on)
            {
                _drawer.gameObject.SetActive(on);
                UpdateInsets();
            }
            Refresh();
        }

        void ToggleFollow()
        {
            if (cameraFit == null || _selected == null) return;
            cameraFit.SetFollow(cameraFit.Follow == _selected.transform ? null : _selected.transform);
            Refresh();
        }

        static Color NeedColor(float v, bool highIsBad) => highIsBad ? (v < 45f ? UIFactory.Working : v < 70f ? UIFactory.Waiting : UIFactory.Bad) : (v > 45f ? UIFactory.Working : v > 25f ? UIFactory.Waiting : UIFactory.Bad);

        void RefreshDrawer()
        {
            var e = _selected;
            if (_drawer == null || e == null || !_drawer.gameObject.activeSelf) return;
            if (_drawn != e)
            {
                _drawn = e;
                SetFace(_dFace, e);
                _dName.text = $"<b>{e.displayName}</b>";
                for (int i = _dTraits.childCount - 1; i >= 0; i--) Destroy(_dTraits.GetChild(i).gameObject);
                foreach (var t in e.traits)
                {
                    var chip = UIFactory.Rounded(UIFactory.Box(_dTraits, "Trait", Vector2.zero, Vector2.one, UIFactory.Tint(170, 140, 255, 0.20f)), 9);
                    var l = UIFactory.Label(chip.transform, Employee.TraitName(t), 13, TextAnchor.MiddleCenter, UIFactory.Rgb(215, 200, 255));
                    l.horizontalOverflow = HorizontalWrapMode.Overflow;
                    UIFactory.Size(chip, l.preferredWidth + 20);
                }
            }
            int best = Mathf.Max(e.skillCode, Mathf.Max(e.skillDesign, e.skillTest));
            _dRole.text = best == e.skillCode ? "Mạnh nhất: Code" : best == e.skillDesign ? "Mạnh nhất: Design" : "Mạnh nhất: Test";
            _dRoom.text = e.isPresent ? $"Đang ở <color=#{UIFactory.Hex(UIFactory.AccentText)}><b>{RoomName(e)}</b></color>" : "Đã về nhà";
            _dDot.color = StatusColor(e);
            string mood = e.mood > 0.3f ? "vui vẻ" : e.mood < -0.3f ? "mệt mỏi" : "bình thường";
            _dState.text = !e.isPresent ? "Nghỉ ốm" : e.stress > 70f ? "Căng thẳng" : Cap(mood);
            bool following = cameraFit != null && cameraFit.Follow == e.transform;
            _dFollowText.text = following ? "Bỏ theo dõi" : "Theo dõi";
            _dFollow.image.color = following ? UIFactory.Accent : UIFactory.Soft;
            bool can = env.CanPraise(e) && env.clock.running;
            _dPraise.interactable = can;
            _dPraiseText.text = can ? "<b>Khen</b>  <size=13>(giảm 15 stress, thêm 10 năng lượng)</size>" : "Vừa khen rồi, đợi 1 giờ trong game";

            var tk = e.CurrentTicket;
            _dNowIcon.sprite = WorldIcon(ActivityIcon(e));
            _dNowIcon.enabled = _dNowIcon.sprite != null;
            _dNow.text = $"<b>{Cap(ActivityName(e))}</b>";
            bool has = tk != null && !tk.IsDone;
            bool helper = has && tk.ownerId != e.id;
            _dNowSub.text = has ? (helper && tk.ownerId >= 0 ? $"đang giúp {env.employees[tk.ownerId].displayName}" : tk.helperIds.Count > 0 ? $"có {tk.helperIds.Count} người giúp" : "làm một mình") : "chưa giữ việc nào";
            _dTask.transform.parent.gameObject.SetActive(has);
            if (has)
            {
                _dTask.text = $"#{tk.id} {TypeName(tk.type)}, hạn {DeadlineText(tk.deadline)}{(tk.status == TicketStatus.Late ? "  <color=#ff7b7b><b>TRỄ</b></color>" : "")}";
                _dTaskPct.text = $"<b>{tk.Progress01 * 100f:0}%</b>";
                _dTaskBar.color = TypeColor(tk.type);
                UIFactory.SetMeter(_dTaskBar, tk.Progress01);
            }

            float[] need = { e.energy, e.stress, e.social };
            for (int i = 0; i < 3; i++)
            {
                _dNeed[i].color = i == 2 && e.social < 70f ? UIFactory.Resting : NeedColor(need[i], i > 0);
                UIFactory.SetMeter(_dNeed[i], need[i] / 100f);
                _dNeedText[i].text = $"{need[i]:0}";
            }
            int[] skill = { e.skillCode, e.skillDesign, e.skillTest };
            for (int i = 0; i < 3; i++)
            {
                UIFactory.SetMeter(_dSkill[i], skill[i] / 5f);
                _dSkillText[i].text = $"{skill[i]}/5";
            }
            Relation(_dFriend, "Bạn thân", e.friendId);
            Relation(_dRival, "Đối thủ", e.rivalId);

            var said = new List<string>();
            var msgs = env.board.Messages;
            for (int i = msgs.Count - 1; i >= 0 && said.Count < 4; i--)
                if (msgs[i].senderId == e.id) said.Add($"<color=#{UIFactory.Hex(UIFactory.Idle)}>{GameClock.FormatTime(Mathf.Repeat(msgs[i].time, 24f))}</color>  {msgs[i].text}");
            _dSaid.text = said.Count > 0 ? string.Join("\n", said) : "Chưa nói gì hôm nay.";
        }

        void Relation(Button b, string label, int id)
        {
            bool on = id >= 0 && id < env.employees.Count && env.employees[id].gameObject.activeSelf;
            b.interactable = on;
            b.GetComponentInChildren<Text>().text = $"{label}: <b>{(on ? env.employees[id].displayName : "không có")}</b>";
        }
    }
}
