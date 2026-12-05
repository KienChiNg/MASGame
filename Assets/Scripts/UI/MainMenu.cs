using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MASGame
{
    /// <summary>Menu chính: chọn chế độ chơi, cấu hình AI, khảo sát mù, thử nghiệm tự động, đo hiệu năng.</summary>
    public class MainMenu : MonoBehaviour
    {
        public OfficeEnvironment backdrop;

        /// <summary>Chế độ 2 người chơi đang tạm ẩn khỏi menu (code vẫn giữ). Đổi thành true để hiện lại.</summary>
        static readonly bool ShowTwoPlayer = false;

        /// <summary>Mục Nghiên cứu (khảo sát mù, thử nghiệm, đo hiệu năng) chỉ hiện khi chạy game với tham số -research.</summary>
        static bool ShowResearch => GameSettings.HasArg("-research");

        /// <summary>Trên web, đóng thẻ trình duyệt là thoát.</summary>
        static bool ShowQuit => Application.platform != RuntimePlatform.WebGLPlayer;

        void Start()
        {
            Time.timeScale = 1f;
            // Bản build chạy bằng dòng lệnh (huấn luyện / thử nghiệm) bỏ qua menu.
            var scene = GameSettings.ApplyCommandLine();
            if (scene != null && !GameSettings.startedFromMenu)
            {
                GameSettings.startedFromMenu = true;
                if (GameSettings.mode == GameMode.Experiment)
                    for (int i = 0; i < 1; i++) GameBootstrap.experimentQueue.Enqueue(GameSettings.aiConfig);
                SceneManager.LoadScene(scene);
                return;
            }
            if (backdrop != null) backdrop.Setup(GameMode.Single, AIConfig.FSM, 8, 7, 300f);   // văn phòng chạy nền phía sau menu
            Build();
        }

        void Build()
        {
            var canvas = UIFactory.Canvas("Menu", 10);
            // Bảng menu bên trái, văn phòng chạy thật ở phần còn lại.
            var box = UIFactory.Card(canvas.transform, "Box", new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, Vector2.zero, null, 16);
            box.rectTransform.pivot = new Vector2(0, 0.5f);
            box.rectTransform.anchoredPosition = new Vector2(48, 0);
            box.rectTransform.sizeDelta = new Vector2(600, (ShowQuit ? 500 : 446) + (ShowTwoPlayer ? 100 : 0) + (ShowResearch ? 212 : 0));
            UIFactory.VList(box.transform, 8, 28);

            var head = UIFactory.Rect(box.transform, "Head", Vector2.zero, Vector2.one);
            UIFactory.Size(head, -1, 92);
            var mark = UIFactory.Rounded(UIFactory.Box(head, "Mark", new Vector2(0, 0.5f), new Vector2(0, 0.5f), UIFactory.Rgb(36, 46, 72)), 14);
            mark.rectTransform.sizeDelta = new Vector2(72, 72);
            mark.rectTransform.anchoredPosition = new Vector2(36, 2);
            UIFactory.Icon(mark.transform, "office", 46, UIFactory.Rgb(242, 163, 58));
            var name = UIFactory.Title(head, "Văn Phòng <color=#f2a33a>Tác Nhân</color>", 47, TextAnchor.UpperLeft);
            name.rectTransform.offsetMin = new Vector2(90, 0);
            name.rectTransform.offsetMax = new Vector2(0, -6);
            var tag = UIFactory.Label(head, "Điều hành một studio có 8 nhân viên AI tự quyết định", 16, TextAnchor.LowerLeft, UIFactory.Dim);
            tag.rectTransform.offsetMin = new Vector2(90, 12);

            var fit = Camera.main != null ? Camera.main.GetComponent<CameraFit>() : null;
            if (fit != null && backdrop != null && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                fit.interactive = true;
                fit.insets = new Vector4(660, 20, 20, 20) * canvas.GetComponent<RectTransform>().localScale.x;
                _fit = fit;
                _canvas = canvas;
                _outdoor = OutdoorScenery.Create(backdrop, fit);
            }

            Section(box.transform, "Chơi đơn – bạn là Trưởng nhóm của Pixel Studio");
            Btn(box.transform, "Ngày đầu có hướng dẫn từng bước (nên chọn trước)", () => { GameSettings.forceTutorial = true; Play(GameMode.Single, AIConfig.MAPOCA_Full); }, UIFactory.Good);
            Btn(box.transform, "MAS đầy đủ: MA-POCA + A* + blackboard", () => Play(GameMode.Single, AIConfig.MAPOCA_Full), UIFactory.Accent);
            Btn(box.transform, "MA-POCA + A*, không giao tiếp", () => Play(GameMode.Single, AIConfig.MAPOCA_NoComm), UIFactory.Row);
            Btn(box.transform, "FSM truyền thống (baseline)", () => Play(GameMode.Single, AIConfig.FSM), UIFactory.Row);

            if (ShowTwoPlayer)
            {
                Section(box.transform, "Nhiều người chơi");
                Btn(box.transform, "2 người chơi cục bộ (Xanh vs Cam)", () => Play(GameMode.TwoPlayer, AIConfig.MAPOCA_Full), UIFactory.AccentOrange);
            }

            if (ShowResearch)
            {
                Section(box.transform, "Nghiên cứu (Chương 3)");
                Btn(box.transform, "Khảo sát mù: chơi 2 phiên A/B rồi đánh giá", StartBlindTest, UIFactory.Good);
                Btn(box.transform, "Chạy thử nghiệm tự động 3 cấu hình (50 ngày, ×30)", () => RunExperiments(50, 30f), UIFactory.Row);
                Btn(box.transform, "Đo hiệu năng (4 / 8 / 16 / 32 agent)", () => Play(GameMode.Benchmark, AIConfig.MAPOCA_Full), UIFactory.Row);
            }

            if (ShowQuit) Btn(box.transform, "Thoát", () =>
            {
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
            }, new Color(0.35f, 0.2f, 0.22f));
        }

        CameraFit _fit;
        Canvas _canvas;
        OutdoorScenery _outdoor;

        void Update()
        {
            if (_fit != null) _fit.insets = new Vector4(660, 20, 20, 20) * _canvas.scaleFactor;
        }

        static void Section(Transform p, string text)
        {
            var h = UIFactory.Rect(p, "Section", Vector2.zero, Vector2.one);
            UIFactory.Size(h, -1, 34);
            UIFactory.Title(h, text, 21, TextAnchor.LowerLeft, UIFactory.Dim);
        }

        static void Btn(Transform p, string label, Action a, Color c) => UIFactory.Size(UIFactory.Button(p, label, a, c, 18), -1, 48);

        static void Play(GameMode mode, AIConfig cfg)
        {
            GameSettings.mode = mode;
            GameSettings.aiConfig = cfg;
            GameSettings.employeeCount = 8;
            GameSettings.startedFromMenu = true;
            SceneManager.LoadScene("Office");
        }

        static void StartBlindTest()
        {
            GameSettings.participantId = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            // Thứ tự ngẫu nhiên FSM (cấu hình 1) và MAS (cấu hình 3), người chơi không biết phiên nào là phiên nào.
            bool fsmFirst = UnityEngine.Random.value < 0.5f;
            GameSettings.blindOrder = fsmFirst ? new[] { AIConfig.FSM, AIConfig.MAPOCA_Full } : new[] { AIConfig.MAPOCA_Full, AIConfig.FSM };
            GameSettings.blindSession = 0;
            Play(GameMode.BlindTest, GameSettings.blindOrder[0]);
        }

        static void RunExperiments(int days, float timeScale)
        {
            GameBootstrap.experimentQueue.Clear();
            GameBootstrap.experimentQueue.Enqueue(AIConfig.FSM);
            GameBootstrap.experimentQueue.Enqueue(AIConfig.MAPOCA_NoComm);
            GameBootstrap.experimentQueue.Enqueue(AIConfig.MAPOCA_Full);
            GameSettings.experimentDays = days;
            GameSettings.experimentTimeScale = timeScale;
            GameSettings.runLabel = "menu";
            Play(GameMode.Experiment, AIConfig.FSM);
        }
    }
}
