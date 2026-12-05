using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MASGame
{
    /// <summary>
    /// Khởi động scene Office theo <see cref="GameSettings"/>: chơi đơn, 2 người chơi, khảo sát mù,
    /// chạy thử nghiệm tự động (Mục 9.2) hoặc đo hiệu năng (Mục 9.3).
    /// </summary>
    public class GameBootstrap : MonoBehaviour
    {
        public OfficeEnvironment env;
        public GameObject officePrefab;
        public CameraFit cameraFit;

        [Header("Thử nghiệm tự động")]
        public static readonly Queue<AIConfig> experimentQueue = new Queue<AIConfig>();
        public int[] benchmarkAgentCounts = { 4, 8, 16, 32 };
        public float benchmarkWarmup = 3f, benchmarkSeconds = 12f;

        Text _status;

        void Start()
        {
            Application.runInBackground = true;
            Time.timeScale = 1f;
            if (!GameSettings.startedFromMenu && GameSettings.mode == GameMode.Single && GameSettings.ApplyCommandLine() == null)
                GameSettings.aiConfig = AIConfig.MAPOCA_Full;   // mở thẳng scene trong Editor

            switch (GameSettings.mode)
            {
                case GameMode.Experiment: StartCoroutine(RunExperiments()); break;
                case GameMode.Benchmark: StartCoroutine(RunBenchmark()); break;
                case GameMode.BlindTest:
                {
                    var cfg = GameSettings.blindOrder[Mathf.Clamp(GameSettings.blindSession, 0, 1)];
                    // Cùng một ngày cho cả 2 phiên. Seed 2064: độ khó gần trung bình nhất với cả FSM và MAS trong 40 ngày đã đo
                    // (Experiments/survey_day). Ngày 5 phút như lúc huấn luyện và thử nghiệm.
                    env.forcedLoad = DayLoad.Normal;   // ngày 1 trong kế hoạch tuần là ngày nhẹ; khảo sát cần ngày bình thường
                    env.Setup(GameMode.BlindTest, cfg, 8, 2064, 300f);
                    env.clock.daysPerWeek = 1;
                    BuildHUD();
                    break;
                }
                default:
                    env.Setup(GameSettings.mode, GameSettings.aiConfig, GameSettings.mode == GameMode.TwoPlayer ? 8 : GameSettings.employeeCount,
                              Random.Range(1, 100000), 300f);
                    BuildHUD();
                    break;
            }
        }

        void BuildHUD()
        {
            var hud = gameObject.AddComponent<GameHUD>();
            hud.env = env;
            hud.cameraFit = cameraFit;
            hud.Build();
        }

        Text StatusPanel()
        {
            var c = UIFactory.Canvas("Status", 20);
            var box = UIFactory.Box(c.transform, "Box", new Vector2(0, 1), new Vector2(0, 1), UIFactory.Bg);
            box.rectTransform.pivot = new Vector2(0, 1);
            box.rectTransform.sizeDelta = new Vector2(760, 200);
            box.rectTransform.anchoredPosition = new Vector2(16, -16);
            var t = UIFactory.Label(box.transform, "", 20, TextAnchor.UpperLeft);
            t.rectTransform.offsetMin = new Vector2(16, 60);
            t.rectTransform.offsetMax = new Vector2(-16, -12);
            var btn = UIFactory.Button(box.transform, "Dừng và về menu", () => { Time.timeScale = 1f; SceneManager.LoadScene("MainMenu"); }, UIFactory.Row);
            var rt = (RectTransform)btn.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0, 0);
            rt.pivot = new Vector2(0, 0);
            rt.sizeDelta = new Vector2(240, 40);
            rt.anchoredPosition = new Vector2(16, 12);
            return t;
        }

        // ------------------------------------------------------------------ Mục 9.2: chạy tự động N ngày cho mỗi cấu hình

        IEnumerator RunExperiments()
        {
            _status = StatusPanel();
            if (experimentQueue.Count == 0) experimentQueue.Enqueue(GameSettings.aiConfig);
            var metrics = env.GetComponent<MetricsRecorder>();
            var files = new List<string>();

            while (experimentQueue.Count > 0)
            {
                var cfg = experimentQueue.Dequeue();
                bool done = false;
                int days = GameSettings.experimentDays;
                void OnDay(OfficeEnvironment.DayReport r)
                {
                    if (r.day >= days) done = true;
                    else env.StartDay(r.day + 1);
                }
                env.DayFinished += OnDay;
                env.Setup(GameMode.Experiment, cfg, GameSettings.employeeCount, GameSettings.experimentSeed, 300f);   // cùng seed cho mọi cấu hình
                metrics.Open(GameSettings.runLabel);
                files.Add(metrics.filePath);
                Time.timeScale = GameSettings.experimentTimeScale;
                float t0 = Time.realtimeSinceStartup;
                while (!done)
                {
                    _status.text = $"<b>Thử nghiệm tự động</b> – cấu hình {(int)cfg}: {GameSettings.ConfigLabel(cfg)}\n" +
                                   $"Ngày {env.clock.day}/{days}  ·  tốc độ ×{Time.timeScale:0}  ·  {Time.realtimeSinceStartup - t0:0}s\n" +
                                   $"Còn trong hàng đợi: {experimentQueue.Count} cấu hình\nFile: {Path.GetFileName(metrics.filePath)}";
                    yield return null;
                }
                env.DayFinished -= OnDay;
                Debug.Log($"[Experiment] Xong cấu hình {cfg}: {metrics.filePath}");
            }
            Time.timeScale = 1f;
            env.clock.running = false;
            _status.text = "<b>Đã chạy xong thử nghiệm.</b>\n" + string.Join("\n", files.ConvertAll(Path.GetFileName)) +
                           $"\nThư mục: {GameSettings.OutputDir}\nPhân tích: analysis/analyze_results.py";
            if (Application.isBatchMode) Application.Quit(0);
        }

        // ------------------------------------------------------------------ Mục 9.3: FPS và chi phí ra quyết định

        IEnumerator RunBenchmark()
        {
            _status = StatusPanel();
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            string path = Path.Combine(GameSettings.OutputDir, "performance.csv");
            File.WriteAllText(path, "config,config_name,agents,offices,avg_fps,avg_frame_ms,decisions,ms_per_decision,model\n");
            var c = CultureInfo.InvariantCulture;
            var configs = new[] { AIConfig.FSM, AIConfig.MAPOCA_Full };
            env.gameObject.SetActive(false);
            var extra = new List<OfficeEnvironment>();

            foreach (var cfg in configs)
            foreach (int agents in benchmarkAgentCounts)
            {
                int offices = Mathf.CeilToInt(agents / 4f);
                foreach (var o in extra) Destroy(o.gameObject);
                extra.Clear();
                yield return null;
                for (int i = 0; i < offices; i++)
                {
                    var go = Instantiate(officePrefab, new Vector3((i % 4) * 44f, -(i / 4) * 31f, 0f), Quaternion.identity);
                    var e = go.GetComponent<OfficeEnvironment>();
                    e.Setup(GameMode.Benchmark, cfg, 4, 100 + i, 300f);
                    extra.Add(e);
                }
                if (cameraFit != null) { cameraFit.grid = null; FrameAll(offices); }

                _status.text = $"<b>Đo hiệu năng</b> – {GameSettings.ConfigLabel(cfg)}, {agents} agent ({offices} văn phòng)\nKhởi động...";
                yield return new WaitForSecondsRealtime(benchmarkWarmup);
                FsmBrain.totalDecisionMs = 0; FsmBrain.totalDecisions = 0;
                MLStepper.ResetStats();
                int frames = 0;
                float t0 = Time.realtimeSinceStartup;
                while (Time.realtimeSinceStartup - t0 < benchmarkSeconds)
                {
                    frames++;
                    _status.text = $"<b>Đo hiệu năng</b> – {GameSettings.ConfigLabel(cfg)}, {agents} agent\nĐang đo: {Time.realtimeSinceStartup - t0:0.0}/{benchmarkSeconds}s";
                    yield return null;
                }
                float elapsed = Time.realtimeSinceStartup - t0;
                float fps = frames / elapsed;
                long decisions = cfg == AIConfig.FSM ? FsmBrain.totalDecisions : EmployeeAgent.totalDecisions - MLStepper.decisionsAtStart;
                double msPer = cfg == AIConfig.FSM ? (decisions > 0 ? FsmBrain.totalDecisionMs / decisions : 0) : MLStepper.MsPerDecision;
                bool hasModel = cfg == AIConfig.FSM || (extra.Count > 0 && extra[0].modelFull != null);
                File.AppendAllText(path, string.Join(",", (int)cfg, cfg, offices * 4, offices, fps.ToString("F1", c), (1000f / fps).ToString("F2", c),
                    decisions, msPer.ToString("F4", c), cfg == AIConfig.FSM ? "-" : hasModel ? "onnx" : "heuristic") + "\n");
            }
            foreach (var o in extra) Destroy(o.gameObject);
            _status.text = $"<b>Đã đo xong hiệu năng.</b>\n{path}";
            Debug.Log($"[Benchmark] {path}");
            if (Application.isBatchMode) Application.Quit(0);
        }

        void FrameAll(int offices)
        {
            var cam = cameraFit.GetComponent<Camera>();
            int cols = Mathf.Min(offices, 4), rows = Mathf.CeilToInt(offices / 4f);
            float w = cols * 44f, h = rows * 31f;
            cam.transform.position = new Vector3(w / 2f - 2f, -h / 2f + 31f - 2f, -10f);
            cam.orthographicSize = Mathf.Max(h / 2f, w / (2f * cam.aspect)) + 1f;
        }
    }
}
