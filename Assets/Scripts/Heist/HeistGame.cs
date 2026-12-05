using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UI = MASGame.UIFactory;

namespace MASGame.Heist
{
    /// <summary>
    /// Khởi động game "Đột nhập văn phòng": màn chọn bảo vệ, HUD, tạm dừng, kết thúc.
    /// Dòng lệnh: -config 1|2|3, -autoplay (máy chơi thay người), -shots thư_mục (chụp màn hình rồi thoát),
    /// -heist-exp -episodes N -seed S -out file.csv (thử nghiệm tự động, không giao diện).
    /// </summary>
    public class HeistGame : MonoBehaviour
    {
        public HeistEnv env;

        GuardBrain _brain = GuardBrain.Full;
        bool _autoplay;
        Canvas _canvas;
        GameObject _start, _end, _pause, _hud;
        Text _docs, _time, _status, _cfg, _endTitle, _endBody, _hint, _autoLabel;
        Image _meter;
        readonly List<(float t, string s)> _feed = new List<(float, string)>();
        Text _feedText;
        string _shots;
        int _seed;

        static readonly string[] BrainNames = { "", "Bảo vệ thường (FSM)", "Bảo vệ AI, không liên lạc", "Bảo vệ AI có bộ đàm (MAS)" };

        void Start()
        {
            Application.targetFrameRate = 60;
            _seed = System.Environment.TickCount & 0xFFFF;
            if (GameSettings.HasArg("-heist-exp")) { StartCoroutine(Experiment()); return; }

            int cfg = int.Parse(GameSettings.Arg("-config", "3"));
            _brain = (GuardBrain)Mathf.Clamp(cfg, 1, 3);
            _autoplay = GameSettings.HasArg("-autoplay");
            _shots = GameSettings.Arg("-shots", null);
            FitCamera();
            BuildUI();
            MakeHalo();
            env.OnMessage += Push;
            env.OnEnd += ShowEnd;
            env.Setup(HeistMode.Play, _brain, _seed, !_autoplay);
            env.running = false;   // chờ người chơi chọn
            if (_autoplay || _shots != null) Begin(_brain);
            if (_shots != null) StartCoroutine(Shots());
            string menuShot = GameSettings.Arg("-menushot", null);
            if (menuShot != null) StartCoroutine(MenuShot(menuShot));
        }

        void FitCamera()
        {
            var cam = Camera.main;
            if (cam == null) return;
            Vector2 o = env.grid.transform.position;
            cam.orthographic = true;
            cam.orthographicSize = OfficeLayout.Height / 2f + 1.6f;
            cam.transform.position = new Vector3(o.x + OfficeLayout.Width / 2f, o.y + OfficeLayout.Height / 2f + 0.9f, -10f);
            float needW = OfficeLayout.Width / 2f + 0.5f;
            if (cam.orthographicSize * cam.aspect < needW) cam.orthographicSize = needW / cam.aspect;
        }

        // ------------------------------------------------------------------ luồng chơi

        void Begin(GuardBrain b)
        {
            _brain = b;
            _seed++;
            _feed.Clear();
            env.Setup(HeistMode.Play, b, _seed, !_autoplay);
            _start.SetActive(false);
            _end.SetActive(false);
            _hud.SetActive(true);
            _cfg.text = BrainNames[(int)b] + (_autoplay ? "  ·  máy tự chơi" : "");
            Time.timeScale = 1f;
            Push(b == GuardBrain.Full ? "Bảo vệ có bộ đàm: ai thấy bạn, cả đội sẽ biết." :
                 b == GuardBrain.NoComm ? "Bảo vệ AI tự học, nhưng không liên lạc với nhau." : "Bảo vệ tuần tra theo luật cố định.");
        }

        void ShowEnd(HeistOutcome o)
        {
            _end.SetActive(true);
            _endTitle.text = o == HeistOutcome.Escaped ? "THOÁT THÀNH CÔNG!" : o == HeistOutcome.Caught ? "BỊ BẮT!" : "HẾT GIỜ: TRỜI ĐÃ SÁNG";
            _endTitle.color = o == HeistOutcome.Escaped ? UI.Working : UI.Bad;
            _endBody.text = $"Bảo vệ: {BrainNames[(int)_brain]}\nThời gian: {Clock(env.T)}   ·   Tài liệu: {env.Taken}/{HeistEnv.DocsNeeded}   ·   Bị phát hiện: {env.spotCount} lần";
        }

        void Update()
        {
            var k = Keyboard.current;
            if (k != null && k.escapeKey.wasPressedThisFrame && !_start.activeSelf && !_end.activeSelf) SetPause(!_pause.activeSelf);
            if (_hud == null || !_hud.activeSelf) return;

            _docs.text = $"Tài liệu  <b>{env.Taken}/{HeistEnv.DocsNeeded}</b>";
            float left = Mathf.Max(0f, env.timeLimit - env.T);
            _time.text = Clock(left);
            _time.color = left < 30f ? UI.Bad : UI.Text;
            int a = env.Alert;
            _status.text = a == 2 ? "BỊ PHÁT HIỆN" : a == 1 ? "Bị nghi ngờ" : "An toàn";
            _status.color = a == 2 ? UI.Bad : a == 1 ? UI.Waiting : UI.Working;
            UI.SetMeter(_meter, env.MaxMeter);
            _meter.color = a == 2 ? UI.Bad : UI.Waiting;
            _hint.text = env.Taken >= HeistEnv.DocsNeeded ? "Đủ tài liệu! Chạy ra một trong hai lối thoát (ô xanh)." :
                "WASD / mũi tên: đi  ·  Shift: chạy (gây tiếng động)  ·  Esc: tạm dừng";

            var sb = new StringBuilder();
            for (int i = Mathf.Max(0, _feed.Count - 4); i < _feed.Count; i++)
            {
                float age = Time.time - _feed[i].t;
                if (age > 9f) continue;
                sb.AppendLine(_feed[i].s);
            }
            _feedText.text = sb.ToString();
        }

        void SetPause(bool on)
        {
            _pause.SetActive(on);
            Time.timeScale = on ? 0f : 1f;
        }

        void Push(string s) => _feed.Add((Time.time, s));

        static string Clock(float s) => $"{(int)(s / 60f):00}:{(int)(s % 60f):00}";

        /// <summary>Vầng sáng đèn pin quanh kẻ đột nhập, để người chơi luôn thấy nhân vật của mình trong bóng tối.</summary>
        void MakeHalo()
        {
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = new Vector2(x - n / 2f + 0.5f, y - n / 2f + 0.5f).magnitude / (n / 2f);
                float a = Mathf.Clamp01(1f - d);
                px[y * n + x] = new Color32(255, 255, 255, (byte)(a * a * 255f));
            }
            tex.SetPixels32(px);
            tex.Apply();
            var go = new GameObject("Halo");
            go.transform.SetParent(env.thief.transform, false);
            go.transform.localPosition = new Vector3(0f, 0.5f, 0f);
            go.transform.localScale = Vector3.one * 4.5f;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
            sr.sharedMaterial = env.night ? env.night.sharedMaterial : null;
            sr.color = new Color(1f, 0.92f, 0.7f, 0.42f);
            sr.sortingOrder = 30001;
        }

        // ------------------------------------------------------------------ giao diện

        void BuildUI()
        {
            _canvas = UI.Canvas("HeistUI", 10);
            var root = _canvas.transform;

            // HUD trên cùng.
            _hud = UI.Rect(root, "HUD", Vector2.zero, Vector2.one).gameObject;
            var bar = UI.Card(_hud.transform, "Top", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-640, -74), new Vector2(640, -10));
            var h = UI.HList(bar.transform, 18, 10);
            h.childAlignment = TextAnchor.MiddleCenter;
            _docs = Cell(bar.transform, 200, 24);
            _time = Cell(bar.transform, 100, 28);
            _time.alignment = TextAnchor.MiddleCenter;
            var st = UI.Rect(bar.transform, "Status", Vector2.zero, Vector2.one);
            UI.Size(st, 230);
            _status = UI.Label(st, "", 22, TextAnchor.UpperLeft);
            _status.rectTransform.offsetMax = new Vector2(0, -2);
            _meter = UI.Meter(st, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 6), new Vector2(0, 13), UI.Waiting);
            _cfg = Cell(bar.transform, 440, 18);
            _cfg.color = UI.AccentText;

            var feed = UI.Rect(_hud.transform, "Feed", new Vector2(0, 0), new Vector2(0, 0), new Vector2(20, 54), new Vector2(760, 190));
            _feedText = UI.Label(feed, "", 20, TextAnchor.LowerLeft);
            _feedText.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.8f);
            var hint = UI.Rect(_hud.transform, "Hint", new Vector2(0, 0), new Vector2(1, 0), new Vector2(20, 12), new Vector2(-20, 46));
            _hint = UI.Label(hint, "", 18, TextAnchor.MiddleCenter, UI.Dim);
            _hint.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.8f);
            _hud.SetActive(false);

            // Màn bắt đầu.
            _start = Panel(root, "Start", 820, 640, out var sv);
            Line(sv, "ĐỘT NHẬP VĂN PHÒNG", 44, 60, TextAnchor.MiddleCenter, UI.Gold, true);
            Line(sv, "Nửa đêm, bạn lẻn vào văn phòng Pixel Studio. Lấy <b>3 tập tài liệu</b> (biểu tượng hộp) rồi thoát ra " +
                     "một trong <b>hai lối thoát</b> (ô xanh) trước khi trời sáng. Tránh vùng nhìn của bảo vệ, nấp sau đồ đạc; " +
                     "chạy thì nhanh nhưng gây tiếng động.", 21, 120, TextAnchor.UpperLeft, UI.Text);
            Line(sv, "Chọn đội bảo vệ:", 20, 30, TextAnchor.MiddleLeft, UI.Dim);
            Choice(sv, GuardBrain.FSM, "Dễ: mỗi người tuần tra theo lộ trình cố định, không liên lạc.", UI.Row);
            Choice(sv, GuardBrain.NoComm, "Vừa: AI tự học cách tuần tra, nhưng mỗi người tự lo.", UI.Row);
            Choice(sv, GuardBrain.Full, "Khó: AI có bộ đàm. Một người thấy bạn, cả đội cùng đuổi và chặn lối ra.", UI.Accent);
            var auto = UI.Button(sv, "", () => { _autoplay = !_autoplay; RefreshAuto(); }, UI.Row, 17);
            UI.Size(auto, -1, 40);
            _autoLabel = auto.GetComponentInChildren<Text>();
            RefreshAuto();

            // Kết thúc.
            _end = Panel(root, "End", 760, 330, out var ev);
            _endTitle = Line(ev, "", 46, 70, TextAnchor.MiddleCenter, UI.Bad, true);
            _endBody = Line(ev, "", 21, 70, TextAnchor.MiddleCenter, UI.Text);
            var row = UI.Rect(ev, "Buttons", Vector2.zero, Vector2.one);
            UI.Size(row, -1, 60);
            UI.HList(row, 16, 4).childForceExpandWidth = true;
            UI.Button(row, "Chơi lại", () => Begin(_brain), UI.Accent, 22);
            UI.Button(row, "Chọn bảo vệ khác", ToMenu, UI.Row, 22);
            _end.SetActive(false);

            // Tạm dừng.
            _pause = Panel(root, "Pause", 520, 250, out var pv);
            Line(pv, "TẠM DỪNG", 40, 60, TextAnchor.MiddleCenter, UI.Text, true);
            var b1 = UI.Button(pv, "Tiếp tục", () => SetPause(false), UI.Accent, 22); UI.Size(b1, -1, 52);
            var b2 = UI.Button(pv, "Về màn chọn bảo vệ", () => { SetPause(false); ToMenu(); }, UI.Row, 22); UI.Size(b2, -1, 52);
            _pause.SetActive(false);
        }

        void RefreshAuto() => _autoLabel.text = _autoplay ? "Chế độ xem: máy điều khiển kẻ đột nhập  (bấm để tự chơi)" : "Bạn điều khiển kẻ đột nhập  (bấm để xem máy tự chơi)";

        void ToMenu()
        {
            env.running = false;
            _end.SetActive(false);
            _hud.SetActive(false);
            _start.SetActive(true);
        }

        void Choice(Transform parent, GuardBrain b, string desc, Color color)
        {
            var btn = UI.Button(parent, "", () => Begin(b), color, 22);
            UI.Size(btn, -1, 74);
            var t = btn.GetComponentInChildren<Text>();
            t.alignment = TextAnchor.MiddleLeft;
            t.rectTransform.offsetMin = new Vector2(18, 4);
            t.text = $"<b>{BrainNames[(int)b]}</b>\n<size=17>{desc}</size>";
        }

        static GameObject Panel(Transform root, string name, float w, float hgt, out Transform content)
        {
            var dim = UI.Box(root, name, Vector2.zero, Vector2.one, new Color(0.02f, 0.03f, 0.06f, 0.55f));
            var card = UI.Card(dim.transform, "Card", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-w / 2, -hgt / 2), new Vector2(w / 2, hgt / 2));
            UI.VList(card.transform, 10, 26);
            content = card.transform;
            return dim.gameObject;
        }

        static Text Line(Transform parent, string text, int size, float height, TextAnchor align, Color color, bool title = false)
        {
            var r = UI.Rect(parent, "Line", Vector2.zero, Vector2.one);
            UI.Size(r, -1, height);
            var t = title ? UI.Title(r, text, size + 8, align, color) : UI.Label(r, text, size, align, color);
            return t;
        }

        static Text Cell(Transform parent, float w, int size)
        {
            var r = UI.Rect(parent, "Cell", Vector2.zero, Vector2.one);
            UI.Size(r, w);
            return UI.Label(r, "", size, TextAnchor.MiddleLeft);
        }

        // ------------------------------------------------------------------ kiểm thử tự động

        System.Collections.IEnumerator Shots()
        {
            Directory.CreateDirectory(_shots);
            float[] at = { 2f, 10f, 25f, 45f, 70f };
            int i = 0;
            while (env.running || i == 0)
            {
                if (i < at.Length && env.T >= at[i]) { ScreenCapture.CaptureScreenshot(Path.Combine(_shots, $"t{i}_{(int)env.T}s.png")); i++; }
                yield return null;
            }
            yield return new WaitForSecondsRealtime(0.5f);
            ScreenCapture.CaptureScreenshot(Path.Combine(_shots, $"end_{env.outcome}.png"));
            Debug.Log($"[HeistShots] outcome={env.outcome} t={env.T:F1} docs={env.Taken} spots={env.spotCount}");
            yield return new WaitForSecondsRealtime(1f);
            Application.Quit();
        }

        System.Collections.IEnumerator MenuShot(string path)
        {
            yield return new WaitForSecondsRealtime(1.5f);
            ScreenCapture.CaptureScreenshot(path);
            yield return new WaitForSecondsRealtime(1f);
            Application.Quit();
        }

        /// <summary>Thử nghiệm: N lượt kẻ đột nhập tự động đấu với cấu hình bảo vệ đã chọn, ghi CSV.</summary>
        System.Collections.IEnumerator Experiment()
        {
            int cfg = int.Parse(GameSettings.Arg("-config", "3"));
            int episodes = int.Parse(GameSettings.Arg("-episodes", "100"));
            int seed = int.Parse(GameSettings.Arg("-seed", "12345"));
            string outPath = GameSettings.Arg("-out", $"heist_config{cfg}.csv");
            Time.timeScale = float.Parse(GameSettings.Arg("-timescale", "20"), CultureInfo.InvariantCulture);
            Time.maximumDeltaTime = 0.5f;
            var brain = (GuardBrain)cfg;
            var sb = new StringBuilder("config,episode,seed,outcome,time,docs,first_spot,spots\n");
            int caught = 0, escaped = 0;
            for (int ep = 0; ep < episodes; ep++)
            {
                env.Setup(HeistMode.Experiment, brain, seed + ep * 101, false);
                while (env.running) yield return null;
                if (env.outcome == HeistOutcome.Caught) caught++;
                if (env.outcome == HeistOutcome.Escaped) escaped++;
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0},{1},{2},{3},{4:F1},{5},{6:F1},{7}",
                    cfg, ep, seed + ep * 101, env.outcome, env.T, env.Taken, env.firstSpotT, env.spotCount));
            }
            File.WriteAllText(outPath, sb.ToString());
            Debug.Log($"[HeistExp] config={cfg} episodes={episodes} caught={caught} escaped={escaped} timeup={episodes - caught - escaped} -> {outPath}");
            Application.Quit();
        }
    }
}
