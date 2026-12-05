using System;
using System.IO;
using UnityEngine;

namespace MASGame
{
    /// <summary>Ba cấu hình AI để so sánh (Mục 9.1).</summary>
    public enum AIConfig
    {
        FSM = 1,            // FSM + A* (baseline truyền thống)
        MAPOCA_NoComm = 2,  // MA-POCA + A*, không thấy blackboard
        MAPOCA_Full = 3,    // MA-POCA + A* + blackboard (MAS đầy đủ)
    }

    public enum GameMode
    {
        Single,         // 1 người chơi
        TwoPlayer,      // 2 người chơi cục bộ (Mục 7)
        BlindTest,      // khảo sát mù FSM vs MAS (Mục 9.4)
        Experiment,     // chạy tự động N ngày, ghi CSV (Mục 9.2)
        Benchmark,      // đo FPS / chi phí AI (Mục 9.3)
        Training,       // huấn luyện ML-Agents (Mục 6.4)
    }

    /// <summary>Lựa chọn từ menu hoặc dòng lệnh, giữ qua các lần nạp scene.</summary>
    public static class GameSettings
    {
        public static GameMode mode = GameMode.Single;
        public static AIConfig aiConfig = AIConfig.MAPOCA_Full;
        public static int employeeCount = 8;
        public static int experimentDays = 200;
        public static float experimentTimeScale = 20f;
        public static string runLabel = "";
        public static int experimentSeed = 12345;   // cùng seed cho mọi cấu hình; đổi seed để chạy lặp lại độc lập
        public static bool startedFromMenu;
        /// <summary>Bật từ nút "Hướng dẫn chơi" trong menu: hiện lại hướng dẫn kể cả khi đã xem.</summary>
        public static bool forceTutorial;

        // Khảo sát mù: thứ tự 2 phiên và người tham gia hiện tại.
        public static string participantId = "";
        public static AIConfig[] blindOrder = { AIConfig.FSM, AIConfig.MAPOCA_Full };
        public static int blindSession;   // 0 = phiên A, 1 = phiên B

        /// <summary>Thư mục ghi CSV: <project>/Experiments trong Editor, cạnh file .exe khi build.</summary>
        public static string OutputDir
        {
            get
            {
                var root = Application.isEditor ? Path.GetDirectoryName(Application.dataPath) : Path.GetDirectoryName(Application.dataPath);
                var dir = Path.Combine(root ?? ".", "Experiments");
                Directory.CreateDirectory(dir);
                return dir;
            }
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        static string[] Args => Array.Empty<string>();   // bản web không có dòng lệnh
#else
        static string[] Args => Environment.GetCommandLineArgs();
#endif

        public static bool HasArg(string name) => Array.IndexOf(Args, name) >= 0;

        public static string Arg(string name, string def)
        {
            var args = Args;
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : def;
        }

        /// <summary>
        /// Đọc tham số dòng lệnh của bản build:
        ///   -train                        → scene huấn luyện
        ///   -experiment -config 1|2|3 -days 200 -timescale 20 -label x
        ///   -benchmark
        /// Trả về tên scene cần nạp, hoặc null nếu chơi bình thường.
        /// </summary>
        public static string ApplyCommandLine()
        {
            if (HasArg("-train")) { mode = GameMode.Training; return "Training"; }
            if (HasArg("-experiment") || HasArg("-benchmark"))
            {
                mode = HasArg("-benchmark") ? GameMode.Benchmark : GameMode.Experiment;
                aiConfig = (AIConfig)int.Parse(Arg("-config", "3"));
                experimentDays = int.Parse(Arg("-days", "200"));
                experimentTimeScale = float.Parse(Arg("-timescale", "20"), System.Globalization.CultureInfo.InvariantCulture);
                employeeCount = int.Parse(Arg("-employees", "8"));
                runLabel = Arg("-label", "");
                experimentSeed = int.Parse(Arg("-seed", "12345"));
                return "Office";
            }
            return null;
        }

        public static string ConfigLabel(AIConfig c) => c switch
        {
            AIConfig.FSM => "FSM + A*",
            AIConfig.MAPOCA_NoComm => "MA-POCA + A* (không giao tiếp)",
            _ => "MA-POCA + A* + blackboard",
        };
    }
}
