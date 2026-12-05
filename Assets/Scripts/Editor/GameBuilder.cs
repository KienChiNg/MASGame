using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace MASGame.EditorTools
{
    /// <summary>
    /// Build bản game. Chạy từ menu, hoặc khi Editor đang đóng:
    ///   Unity.exe -batchmode -quit -projectPath . -executeMethod MASGame.EditorTools.GameBuilder.BuildFinal
    /// </summary>
    public static class GameBuilder
    {
        static readonly string[] Scenes = { "Assets/Scenes/MainMenu.unity", "Assets/Scenes/Office.unity", "Assets/Scenes/Training.unity" };

        [MenuItem("MASGame/Build Game (Builds/Final)")]
        public static void BuildFinal() => Build("Builds/Final/MASGame.exe");

        /// <summary>Bản thử tự chơi ngày 1 có hướng dẫn (TutorialSelfTest): chạy với tham số -shots &lt;thư mục&gt;.</summary>
        [MenuItem("MASGame/Build Self-Test (Builds/SelfTest)")]
        public static void BuildSelfTest() => Build("Builds/SelfTest/MASGame.exe", "MASGAME_SELFTEST");

        /// <summary>Dựng lại prefab và scene từ code rồi build cả bản chơi lẫn bản thử. Dùng cho dòng lệnh trên bản sao project.</summary>
        public static void RebuildAndBuildBoth()
        {
            OfficeSceneBuilder.BuildAll();
            BuildSelfTest();
            BuildFinal();
        }

        /// <summary>
        /// Bản web để đưa lên GitHub Pages. Pages không gửi Content-Encoding cho tệp nén sẵn, nên cần decompressionFallback.
        /// Cài đặt web chỉ đổi trong lúc build rồi trả lại.
        /// </summary>
        [MenuItem("MASGame/Build Web (Builds/Web)")]
        public static void BuildWeb()
        {
            const string dir = "Builds/Web";
            var format = PlayerSettings.WebGL.compressionFormat;
            var fallback = PlayerSettings.WebGL.decompressionFallback;
            var template = PlayerSettings.WebGL.template;
            var hashes = PlayerSettings.WebGL.nameFilesAsHashes;
            string org = SetOrganization("");   // trang web công khai: không nhúng tên tài khoản Unity vào tệp dữ liệu
            try
            {
                PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
                PlayerSettings.WebGL.decompressionFallback = true;
                PlayerSettings.WebGL.template = "PROJECT:MASGame";
                PlayerSettings.WebGL.nameFilesAsHashes = true;   // bản mới không lẫn với tệp cũ trong bộ nhớ đệm trình duyệt
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
                Build(dir, BuildTarget.WebGL, new[] { Scenes[0], Scenes[1] });
            }
            finally
            {
                SetOrganization(org);
                PlayerSettings.WebGL.compressionFormat = format;
                PlayerSettings.WebGL.decompressionFallback = fallback;
                PlayerSettings.WebGL.template = template;
                PlayerSettings.WebGL.nameFilesAsHashes = hashes;
            }
            if (!Directory.Exists(dir)) return;
            File.WriteAllText(dir + "/.nojekyll", "");
            File.WriteAllText(dir + "/LICENSES.txt", string.Join("\n\n\n",
                "######## Pixel art ########\n\n" + File.ReadAllText("Assets/Art/Habblaud/LICENSE.txt"),
                "######## VT323 ########\n\n" + File.ReadAllText("Assets/Resources/Fonts/VT323-OFL.txt"),
                "######## MASGame Sans ########\n\n" + File.ReadAllText("Assets/Resources/Fonts/MASGameSans-LICENSE.txt")));
        }

        static string SetOrganization(string value)
        {
            var so = new SerializedObject(Unsupported.GetSerializedAssetInterfaceSingleton("PlayerSettings"));
            var p = so.FindProperty("organizationId");
            string old = p.stringValue;
            p.stringValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            return old;
        }

        static void Build(string path, params string[] defines) => Build(path, BuildTarget.StandaloneWindows64, Scenes, defines);

        static void Build(string path, BuildTarget target, string[] scenes, params string[] defines)
        {
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = path,
                target = target,
                options = BuildOptions.None,
                extraScriptingDefines = defines,
            });
            Debug.Log($"[GameBuilder] {path}: {report.summary.result}, {report.summary.totalErrors} lỗi");
            if (Application.isBatchMode && report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) EditorApplication.Exit(1);
        }
    }
}
