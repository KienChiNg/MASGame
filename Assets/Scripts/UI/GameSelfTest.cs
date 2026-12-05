#if MASGAME_SELFTEST
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MASGame
{
    /// <summary>
    /// Các bài tự kiểm tra ngoài ngày 1 (chỉ có trong bản build thử): -test rules|keys|skip|week|idle|fsm|two|blind -out thư_mục
    ///   rules: luật chơi (về sớm, mất điện, họp, khen, hạn hiển thị)   keys: phím Enter/Space trong hướng dẫn
    ///   skip : bỏ qua hướng dẫn     week/idle/fsm: chơi 5 ngày có / không có thao tác     two, blind: chế độ khác
    /// </summary>
    public class GameSelfTest : MonoBehaviour
    {
        string _test, _dir;
        int _errors;
        StreamWriter _log;
        OfficeEnvironment _env;
        GameHUD _hud;
        Keyboard _kb;
        readonly Dictionary<string, int> _seen = new Dictionary<string, int>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!GameSettings.HasArg("-test")) return;
            var go = new GameObject("GameSelfTest");
            DontDestroyOnLoad(go);
            go.AddComponent<GameSelfTest>().StartCoroutine("Run");
        }

        void Log(string s) { _log.WriteLine(s); _log.Flush(); }
        void Check(bool ok, string what) { if (!ok) _errors++; Log((ok ? "  ok   " : "  LỖI  ") + what); }

        /// <summary>Lỗi lặp lại nhiều khung hình chỉ ghi lần đầu.</summary>
        void FailOnce(string key, string what)
        {
            _seen.TryGetValue(key, out int n);
            _seen[key] = n + 1;
            if (n == 0) { _errors++; Log("  LỖI  " + what); }
        }

        IEnumerator Run()
        {
            _test = GameSettings.Arg("-test", "rules");
            _dir = GameSettings.Arg("-out", "selftest");
            Directory.CreateDirectory(_dir);
            _log = new StreamWriter(Path.Combine(_dir, _test + ".txt"));
            Application.runInBackground = true;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            Application.logMessageReceived += (m, st, t) => { if (t == LogType.Exception || t == LogType.Error) FailOnce(m, m + "\n" + st); };
            int oldPref = PlayerPrefs.GetInt(Tutorial.PrefKey, 0);
            yield return new WaitForSecondsRealtime(1.5f);

            switch (_test)
            {
                case "rules": yield return Rules(); break;
                case "keys": yield return Keys(); break;
                case "skip": yield return Skip(); break;
                case "week": yield return Week(AIConfig.MAPOCA_Full, true); break;
                case "idle": yield return Week(AIConfig.MAPOCA_Full, false); break;
                case "fsm": yield return Week(AIConfig.FSM, true); break;
                case "two": yield return Two(); break;
                case "blind": yield return Blind(); break;
                case "load": yield return Loads(); break;
                case "outage": yield return Outage(); break;
                case "end": yield return WeekEnd(); break;   // bấm đúp ở báo cáo không được lọt sang bảng kế tiếp
                case "look": yield return Look(); break;     // chụp các góc nhìn: toàn cảnh, phóng to, ngăn chi tiết, hoàng hôn, đêm
                case "day_fsm": yield return Days(AIConfig.FSM); break;        // độ khó của từng ngày ứng viên cho khảo sát mù
                case "day_mas": yield return Days(AIConfig.MAPOCA_Full); break;
                default: yield return Strategy(_test); break;   // đo tác dụng của từng loại thao tác
            }

            PlayerPrefs.SetInt(Tutorial.PrefKey, oldPref);
            PlayerPrefs.Save();
            foreach (var kv in _seen) if (kv.Value > 1) Log($"  (lặp {kv.Value} lần) {kv.Key.Split('\n')[0]}");
            Log(_errors == 0 ? "KẾT QUẢ: ĐẠT" : $"KẾT QUẢ: {_errors} LỖI");
            _log.Close();
            Application.Quit(_errors);
        }

        IEnumerator Load(GameMode mode, AIConfig cfg, bool tutorial)
        {
            PlayerPrefs.SetInt(Tutorial.PrefKey, 1);
            GameSettings.mode = mode;
            GameSettings.aiConfig = cfg;
            GameSettings.startedFromMenu = true;
            GameSettings.forceTutorial = tutorial;
            SceneManager.LoadScene("Office");
            yield return new WaitForSecondsRealtime(1.5f);
            _env = FindFirstObjectByType<OfficeEnvironment>();
            _hud = FindFirstObjectByType<GameHUD>();
        }

        IEnumerator Hours(float h)
        {
            float end = _env.clock.Now + h;
            while (_env.clock.running && _env.clock.Now < end) yield return null;
        }

        IEnumerator Press(Key key)
        {
            if (_kb == null) _kb = InputSystem.AddDevice<Keyboard>("TestKeyboard");   // bàn phím thật bị tắt khi cửa sổ không có tiêu điểm
            _kb.MakeCurrent();
            InputSystem.QueueStateEvent(_kb, new KeyboardState(key));
            yield return null; yield return null;
            _kb.MakeCurrent();
            InputSystem.QueueStateEvent(_kb, new KeyboardState());
            yield return null; yield return null;
        }

        /// <summary>Bấm chuột thật (qua hàng đợi Input System) để nút được "chọn" như khi người chơi bấm.</summary>
        IEnumerator MouseClick(RectTransform rt)
        {
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            Vector2 p = (c[0] + c[2]) * 0.5f;
            InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = p });
            yield return null; yield return null;
            InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = p }.WithButton(MouseButton.Left));
            yield return null; yield return null;
            InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = p });
            yield return null; yield return null;
        }

        static Button ButtonWith(string label)
        {
            foreach (var b in FindObjectsByType<Button>(FindObjectsSortMode.None))
            {
                var t = b.GetComponentInChildren<Text>();
                if (t != null && t.text.Contains(label)) return b;
            }
            return null;
        }

        // ------------------------------------------------------------------ luật chơi

        IEnumerator Rules()
        {
            yield return Load(GameMode.Single, AIConfig.MAPOCA_Full, false);
            _env.events.BeginDay(false);
            _hud.SetSpeed(10f);

            Log("Khen");
            var e = _env.employees[0];
            e.stress = 60f;
            int n = _env.praiseCount;
            Check(_env.Praise(e) && e.stress <= 46f && _env.praiseCount == n + 1, "khen giảm 15 stress");
            Check(!_env.Praise(e) && _env.praiseCount == n + 1, "không khen lại được trong 1 giờ");

            Log("Họp");
            Check(_env.CallMeeting(), "gọi họp được");
            yield return Hours(0.45f);
            Check(!_env.InMeeting(0), "họp tự kết thúc sau 0,4 giờ");
            Check(!_env.CallMeeting(), "không họp lần hai trong ngày");
            yield return Hours(0.3f);
            Check(e.speedMultiplier > 1.3f, $"sau họp làm nhanh hơn (hệ số {e.speedMultiplier:0.00})");

            Log("Mất điện");
            var rec = _env.events.Trigger(RandomEventType.PowerOutage);
            _env.events.enabled = true;
            typeof(RandomEvents).GetField("_enabled", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(_env.events, true);
            int working = rec.displaced.Count;
            yield return Hours(0.1f);
            Check(working == 0 || rec.resolved < 0f || rec.resolved - rec.start > 0.02f, $"{working} người mất chỗ không bị tính là hồi phục ngay (hồi phục sau {(rec.resolved - rec.start):0.000} giờ)");
            Check(DisabledDesks() > 0, "đang mất điện: bàn bị khoá");
            yield return Hours(_env.events.outageHours + 0.1f);
            Check(DisabledDesks() == 0, $"có điện lại sau {_env.events.outageHours} giờ (còn {DisabledDesks()} bàn bị khoá)");

            Log("Các sự kiện khác");
            Check(_env.events.Trigger(RandomEventType.ServerDown) != null, "server sập");
            _env.events.Trigger(RandomEventType.ClientChangedRequirements);
            var sick = _env.events.Trigger(RandomEventType.EmployeeSick);
            Check(sick != null && !_env.employees[sick.employeeId].isPresent, "nhân viên ốm rời văn phòng");

            Log("Đồ mua thêm");
            Check(_env.shop.Count == 3, $"có 3 món để mua (đang có {_env.shop.Count})");
            _env.money = 300;
            foreach (var s in _env.shop) Check(!_env.Buy(s), $"tiền khởi điểm không mua được {s.displayName} (${s.price})");
            _env.money = 100000;
            foreach (var s in _env.shop) Check(_env.Buy(s) && s.purchased, $"mua {s.displayName}: {s.effect}");
            Faster("máy cà phê hồi năng lượng", InteractionType.Coffee, Activity.Resting, x => x.energy);
            Faster("sofa giảm stress", InteractionType.Sofa, Activity.Resting, x => x.stress);
            Faster("arcade giảm stress", InteractionType.Arcade, Activity.Socializing, x => x.stress);
            Faster("arcade giảm nhu cầu giao lưu", InteractionType.Arcade, Activity.Socializing, x => x.social);

            Log("Test chờ Code");
            var code = _env.board.AddTicket(TicketType.Code, 1, TicketPriority.Urgent, _env.clock.Now, _env.clock.Now + 2f);
            var test = _env.board.AddTicket(TicketType.Test, 1, TicketPriority.Urgent, _env.clock.Now, _env.clock.Now + 3f, code.id);
            _hud.RefreshNow();
            var codeRow = _hud.TicketRowOf(code);
            var testRow = _hud.TicketRowOf(test);
            Check(codeRow != null && codeRow.GetComponentInChildren<Text>().text.Contains($"mở khóa #{test.id}"), "dòng Code ghi mở khóa Test nào");
            Check(testRow != null && testRow.GetComponentInChildren<Text>().text.Contains($"chờ #{code.id}"), "dòng Test ghi đang chờ Code nào");
            Check(testRow != null && testRow.GetComponent<CanvasGroup>().alpha < 1f && codeRow.GetComponent<CanvasGroup>().alpha == 1f, "chỉ dòng Test bị làm mờ");
            Check(!_env.board.IsAvailable(test), "nhân viên vẫn chưa nhận được Test");
            foreach (var s in _env.shop) s.Deactivate(_env.grid);
            _hud.RefreshNow();
            yield return null;
            ScreenCapture.CaptureScreenshot(Path.Combine(_dir, "locked_shop.png"));
            yield return new WaitForSecondsRealtime(0.4f);

            Log("Hạn chót hiển thị");
            _env.board.AddTicket(TicketType.Code, 1, TicketPriority.Urgent, _env.clock.Now, (_env.clock.day - 1) * 24f + 20f);   // quá 18:00 hai giờ làm việc
            _hud.RefreshNow();
            bool wrong = false;
            foreach (var t in FindObjectsByType<Text>(FindObjectsSortMode.None)) if (t.text == "20:00") wrong = true;
            Check(!wrong, "hạn rơi vào sau giờ tan làm phải hiện giờ của ngày mai, không hiện 20:00");

            Log("Về sớm");
            yield return RestOfDay(false);
            float normal = _ratio;
            yield return RestOfDay(true);
            Check(Mathf.Abs(_endHour - 17f) < 0.05f, $"về sớm: tan làm lúc {_endHour:0.00}");
            Check(_ratio < normal - 0.1f, $"sáng hôm sau stress còn {_ratio:P0} (ngày thường còn {normal:P0}) - về sớm phải thấp hơn");

            Log("Làm thêm giờ");
            _env.SetOvertime(true);
            while (_env.clock.running) yield return null;
            Check(Mathf.Abs(_env.clock.Hour - 20f) < 0.05f, $"làm thêm: tan làm lúc {_env.clock.Hour:0.00}");
        }

        /// <summary>So mức hồi phục của cùng một người ở đồ có sẵn và đồ mua thêm (trả lại chỗ cũ sau khi đo).</summary>
        void Faster(string what, InteractionType type, Activity act, System.Func<Employee, float> stat)
        {
            var who = _env.employees[0];
            var prop = typeof(EmployeeMotor).GetProperty("CurrentPoint");
            var old = who.motor.CurrentPoint;
            float Gain(bool upgrade)
            {
                InteractionPoint at = null;
                foreach (var p in _env.grid.points) if (p.type == type && p.isActiveAndEnabled && p.IsUpgrade == upgrade) at = p;
                if (at == null) return -1f;
                prop.SetValue(who.motor, at);
                who.coffeeBoost = at.energyBoost;
                who.energy = who.stress = who.social = 50f;
                who.TickNeeds(0.1f, act);
                return Mathf.Abs(stat(who) - 50f);
            }
            float a = Gain(false), b = Gain(true);
            prop.SetValue(who.motor, old);
            who.coffeeBoost = 1f;
            Check(a > 0f && b > a * 1.25f, $"{what}: {a:0.00} lên {b:0.00} mỗi 0,1 giờ");
            var spot = _env.grid.FindFreePoint(type, who.transform.position);
            Check(spot != null && spot.IsUpgrade, $"{type}: nhân viên chọn món mới trước");
        }

        float _ratio, _endHour;

        IEnumerator RestOfDay(bool early)
        {
            _env.SetLeaveEarly(early);
            while (_env.clock.running) yield return null;
            _endHour = _env.clock.Hour;
            foreach (var e in _env.employees) e.stress = 60f;
            _env.StartDay(_env.clock.day + 1);
            _ratio = _env.employees[0].stress / 60f;
            _env.events.BeginDay(false);
            yield return null;
        }

        int DisabledDesks()
        {
            int n = 0;
            foreach (var p in _env.grid.points) if (p.disabled) n++;
            return n;
        }

        // ------------------------------------------------------------------ phím trong hướng dẫn

        IEnumerator Keys()
        {
            yield return Load(GameMode.Single, AIConfig.MAPOCA_Full, true);
            var tut = FindFirstObjectByType<Tutorial>();
            yield return MouseClick(tut.NextClick);
            Check(tut.StepIndex == 1, $"bấm chuột Tiếp: sang bước 2 (đang ở {tut.StepIndex + 1})");
            yield return MouseClick(tut.NextClick);
            yield return null;
            Check(tut.StepIndex == 1 && tut.StepDone, "bấm thẻ nhân viên: bước 2 xong");
            yield return Press(Key.Enter);
            Check(tut.StepIndex == 2, $"Enter chỉ sang đúng 1 bước (đang ở {tut.StepIndex + 1}, cần 3)");
            while (tut.StepIndex == 2 && !tut.StepDone) yield return null;
            yield return Press(Key.Enter);
            Check(tut.StepIndex == 3, $"Enter sang bước Đặt GẤP (đang ở {tut.StepIndex + 1}, cần 4)");
            yield return new WaitForSecondsRealtime(0.4f);
            yield return MouseClick(tut.NextClick);
            Check(tut.StepDone, "bấm dòng việc: thành GẤP");
            Ticket urgent = null;
            foreach (var t in _env.board.Tickets) if (urgent == null || t.id > urgent.id) urgent = t;
            yield return Press(Key.Space);
            Check(Time.timeScale == 0f, "Space không làm game chạy trong lúc đang đọc thẻ");
            yield return Press(Key.Enter);
            Check(urgent.priority == TicketPriority.Urgent, $"Enter không đổi ngược ưu tiên của việc vừa bấm (đang là {urgent.priority})");
            Check(tut.StepIndex == 4, $"Enter sang đúng bước 5 (đang ở {tut.StepIndex + 1})");
            yield return Press(Key.Space);
            Check(Time.timeScale == 0f, "Space tạm dừng được ở bước quan sát");
            yield return Press(Key.Space);
            Check(Time.timeScale > 0f, "Space chạy tiếp");
        }

        IEnumerator Skip()
        {
            yield return Load(GameMode.Single, AIConfig.MAPOCA_Full, true);
            yield return Press(Key.Escape);
            yield return null;
            Check(FindFirstObjectByType<Tutorial>() == null, "Esc bỏ qua hướng dẫn");
            Check(Time.timeScale == 1f && _env.clock.running, $"game chạy tiếp ở 1x (đang {Time.timeScale}x)");
            Check(!_env.spawner.Held && _env.spawner.PlannedLeft > 0, $"việc mới lại ra bình thường (còn {_env.spawner.PlannedLeft} việc trong kế hoạch)");
            Check(PlayerPrefs.GetInt(Tutorial.PrefKey, 0) == 1, "lần sau không tự hiện lại");
            _hud.SetSpeed(15f);
            float t0 = Time.realtimeSinceStartup;
            while (_env.clock.running && Time.realtimeSinceStartup - t0 < 60f) yield return null;
            yield return new WaitForSecondsRealtime(0.5f);
            Check(ButtonWith("Bắt đầu ngày tiếp theo") != null, "hết ngày có báo cáo");
        }

        // ------------------------------------------------------------------ bấm đúp ở bảng cuối ngày / cuối tuần

        /// <summary>Bấm đúp thật nhanh, lệch <paramref name="dx"/> pixel so với giữa nút.</summary>
        IEnumerator DoubleClick(RectTransform rt, float dx)
        {
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            Vector2 p = (Vector2)(c[0] + c[2]) * 0.5f + new Vector2(dx, 0);
            for (int i = 0; i < 2; i++)
            {
                InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = p });
                yield return null;
                InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = p }.WithButton(MouseButton.Left));
                yield return new WaitForSecondsRealtime(0.05f);
                InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = p });
                yield return new WaitForSecondsRealtime(0.1f);
            }
        }

        IEnumerator Loads()
        {
            yield return Load(GameMode.Single, AIConfig.MAPOCA_Full, false);
            Log("Kế hoạch tuần, 200 seed");
            float perDay = _env.spawner.pointsPerDay * 8f / 6f;
            for (int d = 1; d <= 5; d++)
            {
                int min = 9999, max = 0, nMin = 999, nMax = 0, bigMax = 0;
                float lateHour = 0f;
                for (int seed = 0; seed < 200; seed++)
                {
                    _env.board.ResetAll();
                    _env.spawner.rng = new System.Random(seed * 7919 + d);
                    _env.spawner.loadScale = 8f / 6f;
                    _env.spawner.BeginDay(TicketSpawner.LoadOf(d), d == 1);
                    int pts = _env.spawner.PlannedPoints;
                    min = Mathf.Min(min, pts); max = Mathf.Max(max, pts);
                    var plan = (System.Collections.IList)typeof(TicketSpawner).GetField("_plan", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(_env.spawner);
                    int n = _env.board.Tickets.Count, big = 0;
                    foreach (var t in _env.board.Tickets) if (t.isBig) big += Mathf.RoundToInt(t.workload);
                    foreach (var o in plan)
                    {
                        var ty = o.GetType();
                        n += (int)ty.GetField("testDiff").GetValue(o) > 0 ? 2 : 1;
                        if ((bool)ty.GetField("big").GetValue(o)) big += 30 * (int)ty.GetField("diff").GetValue(o);
                        lateHour = Mathf.Max(lateHour, (float)ty.GetField("hour").GetValue(o));
                    }
                    nMin = Mathf.Min(nMin, n); nMax = Mathf.Max(nMax, n); bigMax = Mathf.Max(bigMax, big);
                }
                float want = perDay * TicketSpawner.Factor(TicketSpawner.LoadOf(d));
                Check(min == max && Mathf.Abs(min - want) <= 5.1f && bigMax <= want * 0.36f && lateHour <= 16.76f,
                    $"ngày {d} {LoadLabel(d)}: luôn {min}–{max} điểm, {nMin}–{nMax} việc, việc LỚN nhiều nhất {bigMax} điểm, việc cuối ra lúc {lateHour:0.0} giờ");
            }

            Log("Ra việc đúng kế hoạch và dự báo");
            yield return Load(GameMode.Single, AIConfig.FSM, false);
            _env.eventsEnabled = false;
            _env.events.BeginDay(false);
            int planned = _env.spawner.PlannedPoints;
            Check(_env.spawner.Load == DayLoad.Light, "ngày 1 là ngày nhẹ");
            string Panel() => GameObject.Find("Forecast").GetComponentInChildren<Text>().text;
            _hud.SetSpeed(12f);
            while (_env.clock.Hour < 15.5f) yield return null;
            Check(Panel().Contains("báo lúc 16:00") && !Panel().Contains("Vừa"), "trước 16:00 chưa lộ ngày mai");
            while (_env.clock.Hour < 16.2f) yield return null;
            _hud.SetSpeed(1f);
            yield return Shot("load_1_forecast", 0.5f);
            Check(Panel().Contains("Ngày mai") && Panel().Contains("Vừa"), "sau 16:00 báo ngày mai: vừa");
            _hud.SetSpeed(15f);
            while (_env.clock.running) yield return null;
            var rep = _env.reports[_env.reports.Count - 1];
            Check(rep.points == planned && _env.spawner.PlannedLeft == 0, $"ra đủ {rep.points}/{planned} điểm đã lên kế hoạch");
            yield return Shot("load_2_report", 1f);
            for (int d = 2; d <= 5; d++)
            {
                yield return new WaitForSecondsRealtime(0.4f);
                yield return MouseClick((RectTransform)ButtonWith("Bắt đầu ngày tiếp theo").transform);
                yield return new WaitForSecondsRealtime(0.3f);
                Check(_env.spawner.Load == TicketSpawner.LoadOf(d), $"ngày {d}: {_env.spawner.Load}");
                _hud.SetSpeed(15f);
                while (_env.clock.running) yield return null;
                if (d == 4) yield return Shot("load_3_peak_tomorrow", 1f);
                yield return new WaitForSecondsRealtime(0.7f);
            }
            yield return Shot("load_4_last_day", 0.5f);
        }

        static string LoadLabel(int d) => "(" + GameHUD.LoadName(TicketSpawner.LoadOf(d)) + ")";

        IEnumerator Outage()
        {
            yield return Load(GameMode.Single, AIConfig.MAPOCA_Full, false);
            _env.events.BeginDay(true);
            typeof(RandomEvents).GetField("_schedule", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(_env.events, new List<(float, RandomEventType)>());
            var light = FindFirstObjectByType<DayNight>();
            _hud.SetSpeed(6f);
            while (_env.clock.Hour < 11.5f) yield return null;
            _hud.SetSpeed(1f);
            var r = _env.events.Trigger(RandomEventType.PowerOutage);
            while (r.displaced.Count == 0 && _env.events.today.Count < 2) r = _env.events.Trigger(RandomEventType.PowerOutage);   // ưu tiên khu có người ngồi để thấy phản ứng
            yield return Shot("outage_1_start", 0.3f);
            yield return Shot("outage_2", 2f);
            Check(light.CutOf(r.zone) > 0.95f, $"phòng tối hẳn (độ tối {light.CutOf(r.zone):0.00})");
            var alert = GameObject.Find("OutageAlert");
            Check(alert != null && alert.GetComponentInChildren<Text>().text.Contains("mất điện"), "có thanh cảnh báo: " + (alert != null ? alert.GetComponentInChildren<Text>().text : "-"));
            yield return Fps("lúc mất điện");
            if (alert != null) yield return MouseClick((RectTransform)alert.transform);
            yield return Shot("outage_3_focus", 1f);
            _hud.Cam.Overview();
            _hud.SetSpeed(4f);
            float until = r.start + _env.events.outageHours + 0.3f;
            while (_env.clock.Now < until) yield return null;
            yield return new WaitForSecondsRealtime(1f);
            Check(light.CutOf(r.zone) < 0.01f && GameObject.Find("OutageAlert") == null, "có điện lại: phòng sáng, cảnh báo biến mất");
            yield return Shot("outage_4_back");
        }

        IEnumerator HomeConfirm()
        {
            Log("Xác nhận về menu");
            yield return Load(GameMode.Single, AIConfig.FSM, false);
            var home = (RectTransform)GameObject.Find("Home").transform;
            _hud.SetSpeed(2f);
            yield return MouseClick(home);
            Check(_hud.Confirming && Time.timeScale == 0f && SceneManager.GetActiveScene().name == "Office", "bấm nút nhà: hiện popup, game dừng, chưa rời ván");
            yield return Shot("home_confirm");
            yield return MouseClick((RectTransform)ButtonWith("Chơi tiếp").transform);
            yield return null;
            Check(!_hud.Confirming && Time.timeScale == 2f, $"Chơi tiếp: đóng popup, chạy lại đúng tốc độ 2x (đang {Time.timeScale}x)");
            yield return Press(Key.Escape);
            Check(_hud.Confirming, "Esc cũng mở popup");
            yield return Press(Key.Space);
            Check(Time.timeScale == 0f, "Space không làm game chạy khi đang hỏi");
            yield return Press(Key.Escape);
            Check(!_hud.Confirming && Time.timeScale == 2f, "Esc lần nữa: chơi tiếp");
            _hud.SetSpeed(0f);
            yield return MouseClick(home);
            yield return new WaitForSecondsRealtime(0.7f);
            yield return MouseClick((RectTransform)ButtonWith("Chơi tiếp").transform);
            Check(Time.timeScale == 0f, "đang tạm dừng từ trước thì vẫn giữ tạm dừng");
            yield return MouseClick(home);
            yield return new WaitForSecondsRealtime(0.7f);
            yield return MouseClick((RectTransform)ButtonWith("Về menu").transform);
            yield return new WaitForSecondsRealtime(1f);
            Check(SceneManager.GetActiveScene().name == "MainMenu" && Time.timeScale == 1f, "xác nhận thì về menu");

            yield return Load(GameMode.Single, AIConfig.MAPOCA_Full, true);
            var tut = FindFirstObjectByType<Tutorial>();
            for (int i = 0; i < 4; i++) { yield return MouseClick(tut.NextClick); yield return new WaitForSecondsRealtime(0.3f); if (tut.StepIndex == 2) break; }
            _hud.AskHome();
            yield return new WaitForSecondsRealtime(0.7f);
            int step = tut.StepIndex;
            yield return Press(Key.Enter);
            yield return Press(Key.Escape);
            yield return null;
            Check(tut != null && tut.StepIndex == step && !_hud.Confirming, "trong hướng dẫn: Esc chỉ đóng popup, không bỏ qua hướng dẫn");
        }

        IEnumerator WeekEnd()
        {
            yield return HomeConfirm();
            Log("Bấm đúp ở bảng cuối tuần");
            foreach (float dx in new[] { 90f, -90f, 0f })
            {
                yield return Load(GameMode.Single, AIConfig.FSM, false);
                _env.clock.daysPerWeek = 1;
                _hud.SetSpeed(20f);
                while (_env.clock.running) yield return null;
                yield return new WaitForSecondsRealtime(1.2f);
                var env = _env;
                var b = ButtonWith("Xem kết quả tuần");
                Check(b != null, "có nút Xem kết quả tuần");
                yield return DoubleClick((RectTransform)b.transform, dx);
                yield return new WaitForSecondsRealtime(1.5f);
                bool same = env != null && SceneManager.GetActiveScene().name == "Office" && !env.clock.running;
                Check(same && ButtonWith("Về menu") != null, $"bấm đúp lệch {dx:0}: vẫn ở bảng kết quả tuần (đang ở cảnh {SceneManager.GetActiveScene().name}{(same ? "" : ", ván đã bị bỏ")})");
                if (!same) continue;
                if (ButtonWith("Về menu") == null) { yield return Shot($"end_miss_{dx}"); continue; }
                if (dx == 90f) yield return Shot("end_result");
                yield return MouseClick((RectTransform)ButtonWith("Về menu").transform);
                yield return new WaitForSecondsRealtime(1f);
                Check(SceneManager.GetActiveScene().name == "MainMenu", "đợi rồi bấm Về menu thì về menu");
            }
        }

        // ------------------------------------------------------------------ hình ảnh, camera, ngăn chi tiết

        IEnumerator Shot(string name, float wait = 0.8f)
        {
            yield return new WaitForSecondsRealtime(wait);
            ScreenCapture.CaptureScreenshot(Path.Combine(_dir, name + ".png"));
            yield return new WaitForSecondsRealtime(0.3f);
        }

        IEnumerator Wheel(Vector2 at, float dy)
        {
            InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = at, scroll = new Vector2(0, dy) });
            yield return null; yield return null;
            InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = at });
            yield return new WaitForSecondsRealtime(0.3f);
        }

        /// <summary>FPS khi chơi thật (bỏ giới hạn đồng bộ màn hình); khung chậm nhất cho biết có giật không.</summary>
        IEnumerator Fps(string when)
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            yield return new WaitForSecondsRealtime(0.5f);
            int n = 0;
            float t0 = Time.realtimeSinceStartup, worst = 0f;
            while (Time.realtimeSinceStartup - t0 < 4f) { yield return null; n++; worst = Mathf.Max(worst, Time.unscaledDeltaTime); }
            float fps = n / (Time.realtimeSinceStartup - t0);
            Check(fps > 100f && worst < 0.06f, $"FPS {when}: {fps:0}, khung chậm nhất {worst * 1000f:0} ms");
        }

        IEnumerator Look()
        {
            yield return Load(GameMode.Single, AIConfig.MAPOCA_Full, false);
            var fit = _hud.Cam;
            var light = FindFirstObjectByType<DayNight>();
            Check(FindFirstObjectByType<OutdoorScenery>() != null && light != null, "có cảnh ngoài trời và ngày đêm");
            var decor = FindFirstObjectByType<RoomDecor>();
            Check(decor != null && decor.Count > 70 && decor.AllReachable(), $"có {(decor != null ? decor.Count : 0)} món trang trí, mọi điểm làm việc vẫn tới được");
            Check(decor != null && decor.notBlocked.Count == 0, "không món nào bịt đường" + (decor != null && decor.notBlocked.Count > 0 ? ": " + string.Join(", ", decor.notBlocked) : ""));
            yield return Shot("look_1_start", 1f);
            _hud.SetSpeed(8f);
            _env.spawner.SpawnClient();
            while (_env.clock.Hour < 10.3f) yield return null;
            _hud.SetSpeed(1f);
            yield return Shot("look_2_overview", 1.2f);

            yield return Fps("ban ngày");
            Log("Phóng to, thu nhỏ, kéo");
            float z0 = fit.Zoom;
            var mid = new Vector2(Screen.width * 0.55f, Screen.height * 0.6f);
            Vector3 under = Camera.main.ScreenToWorldPoint(mid);
            for (int i = 0; i < 4; i++) yield return Wheel(mid, 120f);
            Check(fit.Zoom > z0 * 1.8f, $"lăn chuột phóng to ({z0:0.00} lên {fit.Zoom:0.00})");
            Check(Vector2.Distance(under, Camera.main.ScreenToWorldPoint(mid)) < 0.6f, "điểm dưới con trỏ đứng yên khi phóng");
            yield return Shot("look_3_zoom");
            Vector3 c0 = Camera.main.transform.position;
            InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = mid }.WithButton(MouseButton.Left));
            yield return null; yield return null;
            for (int i = 1; i <= 6; i++) { InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = mid + new Vector2(30f * i, 0) }.WithButton(MouseButton.Left)); yield return null; yield return null; }
            InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = mid + new Vector2(180f, 0) });
            yield return null; yield return null;
            Check(Camera.main.transform.position.x < c0.x - 1f, "kéo chuột di chuyển bản đồ");
            Check(_hud.Selected == null, "kéo không tính là bấm chọn");
            for (int i = 0; i < 14; i++) yield return Wheel(mid, -120f);
            yield return Shot("look_4_far");
            fit.Overview();
            yield return new WaitForSecondsRealtime(0.6f);
            Check(fit.AtOverview && Mathf.Abs(fit.Zoom - z0) < 0.02f, "nút toàn cảnh đưa về đúng khung ban đầu");

            Log("Ngăn chi tiết");
            var who = _env.employees[2];
            yield return MouseClick(_hud.StaffCard(who));
            Check(_hud.Selected == who, "bấm dòng nhân viên mở ngăn chi tiết");
            yield return Shot("look_5_drawer");
            foreach (var r in _env.OfficeCornersOnScreen()) Check(r.x > _hud.Insets.x * _hud.Scale - 2f && r.x < Screen.width - _hud.Insets.z * _hud.Scale + 2f, $"văn phòng không bị bảng che (x = {r.x:0})");
            fit.SetFollow(who.transform);
            yield return Shot("look_6_follow", 1.2f);
            yield return MouseClick((RectTransform)GameObject.Find("Drawer").GetComponentInChildren<Button>().transform);
            Check(_hud.Selected == null, "nút đóng ngăn chi tiết");
            fit.Overview();

            Log("Hoàng hôn và đêm");
            _env.SetOvertime(true);
            _hud.SetSpeed(14f);
            while (_env.clock.Hour < 18.15f) yield return null;
            _hud.SetSpeed(1f);
            yield return Shot("look_7_dusk");
            Check(light.Night > 0.1f && light.Night < 0.7f, $"18 giờ trời bắt đầu tối (độ tối {light.Night:0.00})");
            _hud.SetSpeed(10f);
            while (_env.clock.Hour < 19.7f) yield return null;
            _hud.SetSpeed(1f);
            yield return Shot("look_8_night");
            yield return Fps("ban đêm");
            Check(light.Night > 0.85f, $"19:40 trời tối hẳn (độ tối {light.Night:0.00})");
            fit.CenterOn((Vector2)_env.transform.position + new Vector2(38f, 12f), 3.2f);
            yield return Shot("look_9_night_door", 1.2f);
            fit.Overview();
            _hud.SetSpeed(8f);
            while (_env.clock.running) yield return null;
            yield return Shot("look_10_report", 3.5f);
            float n1 = light.Night;
            yield return MouseClick((RectTransform)ButtonWith("Bắt đầu ngày tiếp theo").transform);
            yield return Shot("look_11_dawn", 0.9f);
            yield return new WaitForSecondsRealtime(3f);
            Check(n1 > 0.9f && light.Night < 0.05f, $"qua đêm rồi sáng lại ({n1:0.00} về {light.Night:0.00})");
            int hidden = 0;
            foreach (var e in _env.employees) if (e.gameObject.activeSelf && e.isPresent && !e.motor.Anim.Renderer.enabled) hidden++;
            Check(hidden == 0, "sáng hôm sau mọi người hiện lại");

            Log("Tìm kiếm");
            _hud.SetSpeed(0f);
            var input = FindFirstObjectByType<InputField>();
            input.text = who.displayName.ToLowerInvariant();
            yield return new WaitForSecondsRealtime(0.4f);
            Check(_hud.StaffCard(who) != null && _hud.StaffCard(_env.employees[0]) == null, "gõ tên thì chỉ còn người đó");
            input.text = "";
            yield return new WaitForSecondsRealtime(0.4f);
            Check(_hud.StaffCard(_env.employees[0]) != null, "xoá chữ thì hiện lại đủ");
        }

        // ------------------------------------------------------------------ chơi cả tuần

        IEnumerator Week(AIConfig cfg, bool act)
        {
            yield return Load(GameMode.Single, cfg, false);
            var wait = new List<float>[] { new List<float>(), new List<float>(), new List<float>() };
            int urgentBugs = 0;
            _env.board.TicketClaimed += (t, id) => { if (!t.IsClient) wait[(int)t.priority].Add(_env.clock.Now - t.createdTime); };
            for (int day = 1; day <= 5; day++)
            {
                _hud.SetSpeed(12f);
                float next = 0f;
                while (_env.clock.running)
                {
                    Invariants();
                    if (act && _env.clock.Now > next) { next = _env.clock.Now + 0.25f; Act(); }
                    yield return null;
                }
                var r = _env.reports[_env.reports.Count - 1];
                Log($"ngày {r.day}: mới {r.spawned}, đúng hạn {r.onTime}, quá hạn {r.overdue}, lỗi {r.bugs}, khách {r.clientsServed}/{r.clients}, hỗ trợ {r.helpJoins}, stress {r.avgStress:0}, tiền {_env.money}");
                yield return new WaitForSecondsRealtime(0.6f);
                if (day == 5) ScreenCapture.CaptureScreenshot(Path.Combine(_dir, _test + "_day5.png"));
                yield return new WaitForSecondsRealtime(0.4f);
                var b = ButtonWith(day < 5 ? "Bắt đầu ngày tiếp theo" : "Xem kết quả tuần");
                Check(b != null, $"có nút sau báo cáo ngày {day}");
                if (b != null) yield return MouseClick((RectTransform)b.transform);
                yield return new WaitForSecondsRealtime(0.4f);
                if (day < 5) Check(_env.clock.day == day + 1 && _env.clock.running, $"sang ngày {day + 1}");
            }
            ScreenCapture.CaptureScreenshot(Path.Combine(_dir, _test + "_result.png"));
            yield return new WaitForSecondsRealtime(0.5f);
            string Avg(List<float> l) { float s = 0; foreach (var x in l) s += x; return l.Count == 0 ? "-" : $"{s / l.Count:0.00} giờ ({l.Count} việc)"; }
            Log($"chờ tới khi có người nhận: Thấp {Avg(wait[0])}, Thường {Avg(wait[1])}, GẤP {Avg(wait[2])}");
            Log($"KẾT TUẦN: {_env.weekOnTime}/{_env.weekOnTime + _env.weekOverdue} đúng hạn ({100f * _env.weekOnTime / Mathf.Max(1, _env.weekOnTime + _env.weekOverdue):0}%), lỗi {_env.weekBugs + urgentBugs}, sao {_env.WeekStars()}");
            var again = ButtonWith("Chơi lại");
            Check(again != null, "có nút Chơi lại");
            if (again == null) yield break;
            yield return MouseClick((RectTransform)again.transform);
            yield return new WaitForSecondsRealtime(1.5f);
            _env = FindFirstObjectByType<OfficeEnvironment>();
            Check(_env.clock.day == 1 && _env.clock.running && Time.timeScale == 1f, $"chơi lại từ ngày 1 (ngày {_env.clock.day}, chạy {_env.clock.running}, {Time.timeScale}x)");
        }

        /// <summary>Người chơi làm theo đúng lời khuyên của hướng dẫn.</summary>
        void Act()
        {
            if (!_env.MetToday(0) && _env.clock.Hour > 9.25f) _env.CallMeeting();
            ActDrop();
            ActPraise();
            ActShop();
        }

        string Describe(Employee e)
        {
            var c = e.controller;
            var cell = e.motor.Cell;
            var t = e.CurrentTicket;
            int reach = 0, total = 0;
            var path = new List<Vector2Int>();
            foreach (var p in _env.grid.points) { total++; if (GridPathfinder.FindPath(_env.grid, cell, p.cell, path)) reach++; }
            return $"energy {e.energy:0} stress {e.stress:0} social {e.social:0} | ô {cell} đi được {_env.grid.IsWalkable(cell)}, tới được {reach}/{total} điểm | " +
                   $"busy {c.Busy} action {c.CurrentAction} ngắt được {c.Interruptible} thất bại {c.LastActionFailed} đích #{c.ActionTargetId} | moving {e.motor.IsMoving} " +
                   $"điểm {(e.motor.CurrentPoint ? e.motor.CurrentPoint.type.ToString() : "-")} | việc {(t != null ? t.ToString() : "-")} | họp {_env.InMeeting(0)} đã họp {_env.MetToday(0)}";
        }

        readonly Dictionary<Employee, (Vector3 pos, float since)> _still = new Dictionary<Employee, (Vector3, float)>();

        /// <summary>Những điều luôn phải đúng khi game chạy.</summary>
        void Invariants()
        {
            float now = _env.clock.Now;
            if (_env.clock.Hour < 9.1f) _still.Clear();   // sang ngày mới: giờ tuyệt đối nhảy qua đêm
            foreach (var e in _env.employees)
            {
                if (!e.gameObject.activeSelf || !e.isPresent) { _still.Remove(e); continue; }
                var t = e.CurrentTicket;
                if (e.currentTicketId >= 0 && t == null) FailOnce("ticket_mat", $"{e.displayName} giữ việc #{e.currentTicketId} không còn trên bảng");
                if (t != null && !t.IsDone && !t.IsWorker(e.id)) FailOnce("khong_phai_nguoi_lam", $"{e.displayName} đang giữ #{t.id} nhưng bảng không ghi tên");
                if (!_still.TryGetValue(e, out var st) || (st.pos - e.transform.position).sqrMagnitude > 0.01f || now < st.since) _still[e] = (e.transform.position, now);
                else if (e.activity != Activity.Idle) _still[e] = (e.transform.position, now);
                else if (now - st.since > 1f) FailOnce("dung_yen", $"{e.displayName} đứng không 1 giờ lúc {GameClock.FormatTime(_env.clock.Hour)}, {Describe(e)}");
            }
            foreach (var t in _env.board.Tickets)
            {
                if (t.IsDone) continue;
                if (t.ownerId >= 0 && _env.employees[t.ownerId].currentTicketId != t.id) FailOnce("chu_bo_viec", $"#{t.id} ghi {_env.employees[t.ownerId].displayName} làm, nhưng người đó không giữ việc này");
                foreach (var h in t.helperIds) if (_env.employees[h].currentTicketId != t.id) FailOnce("nguoi_giup_ma", $"#{t.id} ghi {_env.employees[h].displayName} đang giúp, nhưng không phải");
            }
            foreach (var r in _env.events.today)
                if (r.type == RandomEventType.PowerOutage && now - r.start > _env.events.outageHours + 0.1f)
                    foreach (var p in _env.grid.points)
                        if (p.zone == r.zone && p.disabled && !OtherOutage(r, now)) { FailOnce("mat_dien", $"mất điện lúc {r.start % 24f:0.0} giờ, tới {now % 24f:0.0} giờ vẫn chưa có lại"); break; }
        }

        bool OtherOutage(RandomEvents.Record r, float now)
        {
            foreach (var o in _env.events.today)
                if (o != r && o.type == RandomEventType.PowerOutage && o.zone == r.zone && now - o.start <= _env.events.outageHours + 0.1f) return true;
            return false;
        }

        // ------------------------------------------------------------------ thao tác của người chơi có tác dụng không

        /// <summary>
        /// Chơi -weeks tuần với các seed giống nhau giữa các chiến thuật, chỉ khác thao tác được dùng:
        ///   s_idle, s_urgent (đặt GẤP theo lời khuyên), s_praise, s_shop, s_meet (họp 9:15 và 13:00), s_over (làm thêm mỗi ngày),
        ///   s_all (tất cả trừ làm thêm), s_coin (tung đồng xu: nửa số việc GẤP, nửa Thường, so sánh trong cùng ván).
        /// </summary>
        IEnumerator Strategy(string name)
        {
            yield return Load(GameMode.Single, AIConfig.MAPOCA_Full, false);
            int weeks = int.Parse(GameSettings.Arg("-weeks", "12"));
            int first = int.Parse(GameSettings.Arg("-seed", "1000"));
            // Ghép nhiều thao tác: s_smart+praise+shop+meet1...
            var parts = new HashSet<string>(name.Substring(2).Split('+'));
            bool Has(string p) => parts.Contains(p);
            var coin = new Dictionary<int, bool>();
            int[] on = new int[2], tot = new int[2], claims = new int[2];
            float[] wait = new float[2];
            var rng = new System.Random(5);
            _env.board.TicketAdded += t =>
            {
                if (name != "s_coin" || t.IsClient || t.fromEvent || t.dependsOn >= 0) return;
                bool up = rng.Next(2) == 0;
                coin[t.id] = up;
                t.priority = up ? TicketPriority.Urgent : TicketPriority.Normal;
            };
            void Score(Ticket t, bool ok) { if (coin.TryGetValue(t.id, out var u)) { tot[u ? 1 : 0]++; if (ok) on[u ? 1 : 0]++; coin.Remove(t.id); } }
            _env.board.TicketCompleted += t => Score(t, t.CompletedOnTime);
            _env.board.TicketOverdue += t => Score(t, false);
            _env.board.TicketClaimed += (t, id) => { if (coin.TryGetValue(t.id, out var u)) { claims[u ? 1 : 0]++; wait[u ? 1 : 0] += _env.clock.Now - t.createdTime; } };

            var ratios = new List<float>();
            int[] stars = new int[4];
            for (int w = 0; w < weeks; w++)
            {
                coin.Clear();
                _still.Clear();
                _seen.Clear();
                foreach (var s in _env.shop) s.Deactivate(_env.grid);
                _env.Setup(GameMode.Single, AIConfig.MAPOCA_Full, 8, first + w, 300f);
                for (int day = 1; day <= 5; day++)
                {
                    if (day > 1) _env.StartDay(day);
                    if (Has("over")) _env.SetOvertime(true);
                    if (Has("overbusy") && _env.LoadOf(day) >= DayLoad.Busy) _env.SetOvertime(true);   // chỉ làm thêm ngày bận / cao điểm
                    if (Has("overprep") && (_env.LoadOf(day) >= DayLoad.Busy || (day < 5 && _env.LoadOf(day + 1) >= DayLoad.Busy))) _env.SetOvertime(true);   // thêm cả hôm trước đó
                    bool m1 = false, m2 = false;
                    float next = 0f;
                    Time.timeScale = 25f;
                    while (_env.clock.running)
                    {
                        Invariants();
                        if (_env.clock.Now > next)
                        {
                            next = _env.clock.Now + 0.25f;
                            if (Has("urgent")) ActUrgent();
                            if (Has("drop")) ActDrop();
                            if (Has("early")) ActEarly(false);
                            if (Has("smart")) ActEarly(true);
                            if (Has("praise")) ActPraise();
                            if (Has("shop")) ActShop();
                            if ((Has("meet1") || Has("meet2")) && !m1 && _env.clock.Hour > 9.25f) m1 = _env.CallMeeting();
                            if (Has("meet2") && !m2 && _env.clock.Hour > 13f) m2 = _env.CallMeeting();
                        }
                        yield return null;
                    }
                    int owned = 0;
                    foreach (var s in _env.shop) if (s.purchased) owned++;
                    Log($"M {name} {first + w} {day} {_env.money} {owned}");   // tiền và số đồ đã mua cuối ngày
                }
                float r = _env.weekOnTime / (float)Mathf.Max(1, _env.weekOnTime + _env.weekOverdue);
                ratios.Add(r);
                stars[_env.WeekStars()]++;
                Log($"W {name} {first + w} {r:0.000} {_env.weekBugs} {_env.WeekStars()}");
            }
            float sum = 0f;
            foreach (var r in ratios) sum += r;
            Log($"TB {name}: {100f * sum / ratios.Count:0.0}% đúng hạn, sao 0/1/2/3 = {stars[0]}/{stars[1]}/{stars[2]}/{stars[3]}");
            if (name == "s_coin")
                for (int u = 0; u < 2; u++)
                    Log($"  {(u == 1 ? "GẤP" : "Thường")}: {100f * on[u] / Mathf.Max(1, tot[u]):0.0}% đúng hạn ({tot[u]} việc), chờ nhận {wait[u] / Mathf.Max(1, claims[u]):0.00} giờ");
        }

        /// <summary>Chạy ngày 1 của -weeks seed liên tiếp, mỗi seed 6 lần, không có thao tác người chơi. Dùng để chọn ngày cho khảo sát mù.</summary>
        IEnumerator Days(AIConfig cfg)
        {
            yield return Load(GameMode.Single, cfg, false);
            int n = int.Parse(GameSettings.Arg("-weeks", "10")), first = int.Parse(GameSettings.Arg("-seed", "2026"));
            for (int i = 0; i < n; i++)
                for (int rep = 0; rep < 6; rep++)
                {
                    _env.forcedLoad = DayLoad.Normal;   // như khảo sát mù
                    _env.Setup(GameMode.Single, cfg, 8, first + i, 300f);
                    Time.timeScale = 25f;
                    while (_env.clock.running) yield return null;
                    var r = _env.reports[_env.reports.Count - 1];
                    Log($"D {_test} {first + i} {rep} {r.onTime} {r.overdue} {r.spawned} {r.clients} {_env.events.today.Count}");
                }
        }

        void ActUrgent()
        {
            float now = _env.clock.Now;
            foreach (var t in _env.board.Tickets)
            {
                if (!_env.board.IsAvailable(t) || t.priority == TicketPriority.Urgent || t.status == TicketStatus.Late) continue;
                if (t.IsClient || t.deadline - now < 1.5f) while (t.priority != TicketPriority.Urgent) _env.CyclePriority(t);
            }
        }

        /// <summary>
        /// Đặt GẤP sớm: khách, và việc chưa ai nhận còn 1–3 giờ. <paramref name="dropLate"/>: hạ việc đã trễ xuống Thấp
        /// (trễ rồi thì làm trước hay sau cũng vẫn tính là trễ, nên nhường người cho việc còn kịp).
        /// </summary>
        void ActEarly(bool dropLate)
        {
            float now = _env.clock.Now;
            foreach (var t in _env.board.Tickets)
            {
                if (t.IsDone) continue;
                if (t.status == TicketStatus.Late) { if (dropLate) while (t.priority != TicketPriority.Low) _env.CyclePriority(t); continue; }
                if (!_env.board.IsAvailable(t)) continue;
                float left = t.deadline - now;
                if (t.IsClient || (left > 1f && left < 3f)) while (t.priority != TicketPriority.Urgent) _env.CyclePriority(t);
            }
        }

        /// <summary>Chỉ hai việc dễ nhớ: khách thì GẤP, việc đã trễ thì hạ xuống Thấp.</summary>
        void ActDrop()
        {
            foreach (var t in _env.board.Tickets)
            {
                if (t.IsDone) continue;
                if (t.status == TicketStatus.Late) while (t.priority != TicketPriority.Low) _env.CyclePriority(t);
                else if (t.IsClient) while (t.priority != TicketPriority.Urgent) _env.CyclePriority(t);
            }
        }

        void ActPraise()
        {
            Employee best = null;
            foreach (var e in _env.employees) if (e.gameObject.activeSelf && _env.CanPraise(e) && e.stress > 30f && (best == null || e.stress > best.stress)) best = e;
            if (best != null) _env.Praise(best);
        }

        void ActShop()
        {
            foreach (var s in _env.shop) if (!s.purchased && _env.money >= s.price) { _env.Buy(s); break; }
        }

        // ------------------------------------------------------------------ chế độ khác

        IEnumerator Two()
        {
            yield return Load(GameMode.TwoPlayer, AIConfig.MAPOCA_Full, false);
            Check(FindFirstObjectByType<Tutorial>() == null, "2 người chơi không hiện hướng dẫn chơi đơn");
            int Dept(int d) { int n = 0; foreach (var e in _env.employees) if (e.gameObject.activeSelf && e.department == d) n++; return n; }
            Check(Dept(0) == 4 && Dept(1) == 4, $"chia đội {Dept(0)} và {Dept(1)}");
            int p = _env.praiseCount;
            yield return Press(Key.W);
            Check(_env.praiseCount == p + 1, "phím W: Xanh khen");
            yield return Press(Key.O);
            Check(_env.praiseCount == p + 2, "phím O: Cam khen");
            yield return Press(Key.E);
            Check(Dept(0) == 3 && Dept(1) == 5, $"phím E: Xanh cho mượn 1 người ({Dept(0)} và {Dept(1)})");
            yield return Press(Key.Q);
            Check(_env.InMeeting(0) && !_env.InMeeting(1), "phím Q: chỉ Xanh họp, Cam không bị ảnh hưởng");
            ScreenCapture.CaptureScreenshot(Path.Combine(_dir, "two.png"));
            _hud.SetSpeed(12f);
            yield return Hours(0.6f);
            Check(_env.MeetingBuffOn(0) && !_env.MeetingBuffOn(1), "họp xong chỉ Xanh được tăng tốc");
            while (_env.clock.running) { Invariants(); yield return null; }
            yield return new WaitForSecondsRealtime(0.5f);
            ScreenCapture.CaptureScreenshot(Path.Combine(_dir, "two_report.png"));
            yield return new WaitForSecondsRealtime(0.5f);
            var b = ButtonWith("Bắt đầu ngày tiếp theo");
            Check(b != null, "có báo cáo cuối ngày");
            if (b != null) yield return MouseClick((RectTransform)b.transform);
            yield return new WaitForSecondsRealtime(0.5f);
            Check(Dept(0) == 4 && Dept(1) == 4, "người cho mượn về lại đội cũ");
        }

        IEnumerator Blind()
        {
            GameSettings.blindOrder = new[] { AIConfig.FSM, AIConfig.MAPOCA_Full };
            GameSettings.blindSession = 0;
            GameSettings.participantId = "selftest";
            yield return Load(GameMode.BlindTest, AIConfig.FSM, false);
            for (int s = 0; s < 2; s++)
            {
                Check(_env.aiConfig == GameSettings.blindOrder[s], $"phiên {(s == 0 ? "A" : "B")} dùng {_env.aiConfig}");
                foreach (var t in FindObjectsByType<Text>(FindObjectsSortMode.None))
                    if (t.text.Contains("FSM") || t.text.Contains("POCA")) Check(false, "khảo sát mù lộ tên AI: " + t.text);
                _hud.SetSpeed(12f);
                while (_env.clock.running) { Invariants(); yield return null; }
                yield return new WaitForSecondsRealtime(0.7f);
                if (s == 0) ScreenCapture.CaptureScreenshot(Path.Combine(_dir, "blind_survey.png"));
                yield return new WaitForSecondsRealtime(0.4f);
                foreach (var b in FindObjectsByType<Button>(FindObjectsSortMode.None))
                    if (b.transform.parent.name == "Likert" && b.GetComponentInChildren<Text>().text == "4") b.onClick.Invoke();
                yield return null;
                var send = ButtonWith("Gửi đánh giá");
                Check(send != null && send.interactable, "trả lời đủ thì gửi được");
                if (send != null) yield return MouseClick((RectTransform)send.transform);
                yield return new WaitForSecondsRealtime(0.9f);
                if (s == 1) break;
                var nextB = ButtonWith("Bắt đầu phiên B");
                Check(nextB != null, "có nút sang phiên B");
                if (nextB == null) yield break;
                yield return MouseClick((RectTransform)nextB.transform);
                yield return new WaitForSecondsRealtime(1.5f);
                _env = FindFirstObjectByType<OfficeEnvironment>();
                _hud = FindFirstObjectByType<GameHUD>();
            }
            Check(ButtonWith("Về menu") != null, "kết thúc khảo sát");
        }
    }
}
#endif
