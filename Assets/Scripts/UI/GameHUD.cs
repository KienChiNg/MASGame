using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MASGame
{
    /// <summary>
    /// Giao diện người chơi (Trưởng nhóm): bảng Kanban (đặt ưu tiên), nhân viên (khen thưởng), gọi họp,
    /// làm thêm giờ / về sớm, cửa hàng đồ đạc, tốc độ, bong bóng thoại, báo cáo cuối ngày, kết quả tuần,
    /// bảng điều khiển 2 người chơi và phiếu khảo sát Likert cho chế độ khảo sát mù.
    /// </summary>
    public partial class GameHUD : MonoBehaviour
    {
        // ------------------------------------------------------------------ điều khiển

        public void SetSpeed(float s)
        {
            _paused = s == 0f;
            if (!_paused) _speed = s;
            Time.timeScale = _paused ? 0f : _speed;
        }

        void HandleKeys()
        {
            var k = Keyboard.current;
            if (k == null || Typing) return;
            if (k.escapeKey.wasPressedThisFrame && _tutorial == null) { if (Confirming) CancelHome(); else AskHome(); return; }
            if (Confirming) { if (k.escapeKey.wasPressedThisFrame) CancelHome(); return; }
            HandleCameraKeys(k);
            if (k.spaceKey.wasPressedThisFrame) SetSpeed(_paused ? _speed : 0f);
            if (!TwoP) return;
            if (k.qKey.wasPressedThisFrame) env.CallMeeting(0);
            if (k.wKey.wasPressedThisFrame) PraiseTired(0);
            if (k.eKey.wasPressedThisFrame) env.Lend(0);
            if (k.iKey.wasPressedThisFrame) env.CallMeeting(1);
            if (k.oKey.wasPressedThisFrame) PraiseTired(1);
            if (k.pKey.wasPressedThisFrame) env.Lend(1);
        }

        void PraiseTired(int dept)
        {
            Employee pick = null;
            foreach (var e in env.employees)
                if (e.gameObject.activeSelf && e.isPresent && e.department == dept && (pick == null || e.mood < pick.mood)) pick = e;
            env.Praise(pick);
        }

        void ShowNotice(string msg)
        {
            Toast(msg);
        }

        // ------------------------------------------------------------------ báo cáo cuối ngày / tuần

        void OnDayFinished(OfficeEnvironment.DayReport rep)
        {
            if (Blind) { ShowSurvey(); return; }
            bool last = env.clock.day >= env.clock.daysPerWeek;
            var sb = new StringBuilder();
            sb.AppendLine($"<size=30><b>BÁO CÁO CUỐI NGÀY {rep.day}</b></size>\n");
            sb.AppendLine($"Khối lượng: {LoadTag(rep.load)}   ·   {rep.spawned} việc mới, {rep.points} điểm công việc");
            sb.AppendLine($"Hoàn thành đúng hạn: <color=#7ee08f>{rep.onTime}</color>   ·   hoàn thành trễ: {rep.late}");
            sb.AppendLine($"Trễ hạn: <color=#ff8a80>{rep.overdue}</color>   ·   lỗi khách phát hiện: {rep.bugs}   ·   đã review: {rep.reviews}");
            if (rep.clients > 0)
                sb.AppendLine($"Khách đến: {rep.clients}   ·   được tiếp: <color=#c39bff>{rep.clientsServed}</color>   ·   bỏ về: <color=#ff8a80>{rep.clientsLeft}</color>");
            sb.AppendLine($"Lượt hỗ trợ nhau: {rep.helpJoins}   ·   tranh giành ticket: {rep.conflicts}");
            sb.AppendLine($"Stress trung bình: {rep.avgStress:0}   ·   chờ nhận việc TB: {rep.avgWait:0.00} giờ");
            sb.AppendLine($"\nMức hài lòng của khách: <b>{rep.satisfaction:P0}</b>");
            if (!last)
            {
                var next = env.LoadOf(rep.day + 1);
                sb.AppendLine($"\n<size=24>NGÀY MAI: {LoadTag(next)}</size>   <size=17>({LoadCompare(next)})</size>\n<size=17>{LoadAdvice(next)}</size>");
            }
            if (TwoP) sb.AppendLine($"\nXanh: {rep.dept0}  –  Cam: {rep.dept1} ticket đúng hạn (cả tuần)");
            bool guided = _tutorial != null;   // ngày 1 có hướng dẫn: chấm mục tiêu và giải thích cách tính sao
            if (guided) { sb.Append(_tutorial.DayOneSummary(rep)); Destroy(_tutorial.gameObject); _tutorial = null; }
            var box = Modal(sb.ToString(), last ? "Xem kết quả tuần" : "Bắt đầu ngày tiếp theo", () =>
            {
                if (last) ShowWeekResult();
                else { CloseModal(); env.StartDay(env.clock.day + 1); }
            });
            box.sizeDelta = guided ? new Vector2(920, 850) : new Vector2(820, 620);
        }

        void ShowWeekResult()
        {
            int stars = env.WeekStars();
            var sb = new StringBuilder();
            sb.AppendLine("<size=34><b>KẾT THÚC TUẦN LÀM VIỆC</b></size>\n");
            sb.AppendLine(stars > 0
                ? $"<size=40><color=#ffd76a>{new string('★', stars)}{new string('☆', 3 - stars)}</color></size>\nKhách hàng giữ hợp đồng với Pixel Studio!"
                : "<size=30><color=#ff8a80>Mất hợp đồng</color></size>\nKhách hàng không hài lòng với tiến độ.");
            sb.AppendLine($"\nĐúng hạn cả tuần: {env.weekOnTime}   ·   trễ hạn: {env.weekOverdue}   ·   lỗi: {env.weekBugs}");
            sb.AppendLine($"Điểm tuần: <b>{env.WeekScore:P0}</b>   <size=16>(mỗi lỗi tính như một việc trễ; mốc 50% ★  65% ★★  80% ★★★)</size>");
            if (TwoP)
            {
                int a = env.board.DeptScore(0), b = env.board.DeptScore(1);
                sb.AppendLine($"\n<b>{(a == b ? "HOÀ" : a > b ? "NGƯỜI CHƠI 1 (XANH) THẮNG" : "NGƯỜI CHƠI 2 (CAM) THẮNG")}</b>  {a} – {b}");
            }
            Modal(sb.ToString(), "Chơi lại", () => SceneManager.LoadScene(SceneManager.GetActiveScene().name),
                  "Về menu", () => SceneManager.LoadScene("MainMenu"));
        }

        RectTransform Modal(string body, string ok, Action onOk, string alt = null, Action onAlt = null)
        {
            CloseModal();
            var dim = UIFactory.Box(_modal, "Dim", Vector2.zero, Vector2.one, new Color(0, 0, 0, 0.55f));
            var box = UIFactory.Card(dim.transform, "Box", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, UIFactory.Panel, 14);
            box.rectTransform.sizeDelta = new Vector2(760, 560);
            var t = UIFactory.Label(box.transform, body, 20, TextAnchor.UpperCenter);
            t.rectTransform.offsetMin = new Vector2(30, 90);
            t.rectTransform.offsetMax = new Vector2(-30, -30);
            var btns = UIFactory.Rect(box.transform, "Btns", new Vector2(0, 0), new Vector2(1, 0), new Vector2(30, 20), new Vector2(-30, 76));
            UIFactory.HList(btns, 12, 0).childAlignment = TextAnchor.MiddleCenter;
            UIFactory.Size(UIFactory.Button(btns, ok, onOk), 300);
            if (alt != null) UIFactory.Size(UIFactory.Button(btns, alt, onAlt, UIFactory.Row), 220);
            StartCoroutine(Unlock(btns.gameObject.AddComponent<CanvasGroup>()));
            return box.rectTransform;
        }

        /// <summary>
        /// Nút của bảng vừa hiện bị khoá nửa giây: bảng sau nằm đúng chỗ bảng trước, nếu không thì bấm đúp "Xem kết quả tuần"
        /// sẽ trúng luôn "Về menu" hoặc "Chơi lại" trước khi kịp thấy kết quả.
        /// </summary>
        static System.Collections.IEnumerator Unlock(CanvasGroup g)
        {
            g.interactable = false;
            g.alpha = 0.5f;
            yield return new WaitForSecondsRealtime(0.5f);
            if (g == null) yield break;
            g.interactable = true;
            g.alpha = 1f;
        }

        // ------------------------------------------------------------------ xác nhận về menu

        /// <summary>Đang hỏi "về menu?": game dừng, hướng dẫn và phím tắt không phản ứng.</summary>
        public bool Confirming { get; private set; }
        /// <summary>Popup đang mở hoặc vừa đóng trong khung hình này (để hướng dẫn không nhận lại cùng phím Esc).</summary>
        public bool HoldsKeys => Confirming || Time.frameCount == _closedFrame;
        int _closedFrame = -1;
        bool _pausedBefore;

        public void AskHome()
        {
            if (Confirming || _modal.childCount > 0) return;   // đang có báo cáo / khảo sát
            Confirming = true;
            _pausedBefore = _paused;
            SetSpeed(0f);
            _modal.SetAsLastSibling();   // trên cả dải hướng dẫn
            string lose = Blind ? "Phiên khảo sát này sẽ bị bỏ và phải làm lại từ đầu." : $"Bạn đang ở ngày {env.clock.day}/{env.clock.daysPerWeek}. Game không lưu ván đang chơi, về menu là mất tiến độ tuần này.";
            var box = Modal($"<size=30><b>Về menu chính?</b></size>\n\n{lose}", "Chơi tiếp", CancelHome, "Về menu", () => SceneManager.LoadScene("MainMenu"));
            box.sizeDelta = new Vector2(640, 290);
        }

        void CancelHome()
        {
            if (!Confirming) return;
            Confirming = false;
            _closedFrame = Time.frameCount;
            CloseModal();
            if (!_pausedBefore) SetSpeed(_speed);
        }

        void CloseModal()
        {
            for (int i = _modal.childCount - 1; i >= 0; i--) Destroy(_modal.GetChild(i).gameObject);
        }

        // ------------------------------------------------------------------ khảo sát mù (Mục 9.4)

        static readonly string[] Questions =
        {
            "Nhân viên hành xử có chân thực / \"có hồn\" không?",
            "Văn phòng có sống động không?",
            "Hành vi nhân viên có khó đoán (theo nghĩa tích cực) không?",
            "Trò chơi có thú vị không?",
            "Bạn có cảm thấy nhân viên phối hợp với nhau không?",
        };

        void ShowSurvey()
        {
            CloseModal();
            var answers = new int[Questions.Length];
            var dim = UIFactory.Box(_modal, "Dim", Vector2.zero, Vector2.one, new Color(0, 0, 0, 0.6f));
            var box = UIFactory.Card(dim.transform, "Survey", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, UIFactory.Panel, 14);
            box.rectTransform.sizeDelta = new Vector2(980, 720);
            UIFactory.VList(box.transform, 8, 24);
            string session = GameSettings.blindSession == 0 ? "A" : "B";
            UIFactory.RowText(box.transform, $"<b>PHIẾU ĐÁNH GIÁ – PHIÊN {session}</b>   <size=15>(1 = hoàn toàn không đồng ý, 5 = hoàn toàn đồng ý)</size>", 44, UIFactory.Bg, 22);
            var buttons = new List<Button>[Questions.Length];
            Button submit = null;
            for (int q = 0; q < Questions.Length; q++)
            {
                int qi = q;
                UIFactory.RowText(box.transform, $"{q + 1}. {Questions[q]}", 34, UIFactory.Panel, 18);
                var row = UIFactory.Rect(box.transform, "Likert", Vector2.zero, Vector2.one);
                UIFactory.Size(row, -1, 46);
                UIFactory.HList(row, 10, 0).childAlignment = TextAnchor.MiddleCenter;
                buttons[q] = new List<Button>();
                for (int v = 1; v <= 5; v++)
                {
                    int val = v;
                    var b = UIFactory.Button(row, v.ToString(), null, UIFactory.Row, 20);
                    UIFactory.Size(b, 90);
                    b.onClick.AddListener(() =>
                    {
                        answers[qi] = val;
                        for (int k = 0; k < 5; k++) buttons[qi][k].image.color = k + 1 == val ? UIFactory.Accent : UIFactory.Row;
                        submit.interactable = Array.TrueForAll(answers, a => a > 0);
                    });
                    buttons[q].Add(b);
                }
            }
            submit = UIFactory.Button(box.transform, "Gửi đánh giá", () => SubmitSurvey(answers), UIFactory.Good, 20);
            UIFactory.Size(submit, -1, 50);
            submit.interactable = false;
        }

        void SubmitSurvey(int[] answers)
        {
            string path = Path.Combine(GameSettings.OutputDir, "survey.csv");
            if (!File.Exists(path)) File.WriteAllText(path, "participant,session,order,config,q1_realistic,q2_lively,q3_unpredictable,q4_fun,q5_coordination,timestamp\n");
            var order = $"{(int)GameSettings.blindOrder[0]}-{(int)GameSettings.blindOrder[1]}";
            File.AppendAllText(path, string.Join(",", GameSettings.participantId, GameSettings.blindSession == 0 ? "A" : "B", order,
                (int)env.aiConfig, answers[0], answers[1], answers[2], answers[3], answers[4],
                DateTime.Now.ToString("s", CultureInfo.InvariantCulture)) + "\n");

            if (GameSettings.blindSession == 0)
            {
                GameSettings.blindSession = 1;
                Modal("<size=28><b>Cảm ơn!</b></size>\n\nTiếp theo là <b>Phiên B</b>: cùng văn phòng, cùng ngày làm việc,\nchỉ khác cách nhân viên ra quyết định.",
                      "Bắt đầu phiên B", () => SceneManager.LoadScene("Office"));
            }
            else
            {
                Modal("<size=30><b>Hoàn thành khảo sát</b></size>\n\nCảm ơn bạn đã tham gia!\nCâu trả lời đã được lưu vào Experiments/survey.csv.",
                      "Về menu", () => SceneManager.LoadScene("MainMenu"));
            }
        }

        void OnDestroy()
        {
            if (env == null) return;
            env.board.MessagePosted -= OnMessage;
            env.Notice -= ShowNotice;
            env.DayFinished -= OnDayFinished;
            if (env.events != null) env.events.EventStarted -= OnEvent;
            env.board.TicketAdded -= OnTicketAdded;
            env.board.TicketCompleted -= OnTicketDone;
            env.board.ClientLeft -= OnClientGone;
            Time.timeScale = 1f;
        }
    }
}
