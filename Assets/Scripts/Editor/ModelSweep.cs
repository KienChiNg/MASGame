using System.IO;
using Unity.InferenceEngine;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace MASGame.EditorTools
{
    /// <summary>
    /// Chọn model theo hiệu quả thật trong game (Mục 6.5): mỗi checkpoint .onnx cần một bản build riêng
    /// (ModelAsset không nạp được từ file lúc chạy), sau đó chạy thử nghiệm 10 ngày headless cho từng bản.
    ///   ModelSweep.BuildVariant("ML/results/office_full_v8/OfficeWorker/OfficeWorker-1500000.onnx", true, "full_v8_1500k")
    /// → Builds/Sweep/full_v8_1500k/MASGame.exe
    /// </summary>
    public static class ModelSweep
    {
        const string OfficePrefabPath = "Assets/Prefabs/Office.prefab";
        const string SweepModelDir = "Assets/ML/Models/Sweep";

        public static string BuildVariant(string onnxPath, bool full, string name)
        {
            if (!File.Exists(onnxPath)) return $"không có {onnxPath}";
            Directory.CreateDirectory(SweepModelDir);
            string dst = $"{SweepModelDir}/{name}.onnx";
            File.Copy(onnxPath, dst, true);
            AssetDatabase.ImportAsset(dst, ImportAssetOptions.ForceUpdate);
            var model = AssetDatabase.LoadAssetAtPath<ModelAsset>(dst);
            if (model == null) return $"không nạp được {dst}";

            var root = PrefabUtility.LoadPrefabContents(OfficePrefabPath);
            var env = root.GetComponent<OfficeEnvironment>();
            var keepFull = env.modelFull;
            var keepNo = env.modelNoComm;
            if (full) env.modelFull = model; else env.modelNoComm = model;
            PrefabUtility.SaveAsPrefabAsset(root, OfficePrefabPath);
            PrefabUtility.UnloadPrefabContents(root);

            string outPath = $"Builds/Sweep/{name}/MASGame.exe";
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/MainMenu.unity", "Assets/Scenes/Office.unity", "Assets/Scenes/Training.unity" },
                locationPathName = outPath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            });

            // Trả prefab về model chính thức.
            root = PrefabUtility.LoadPrefabContents(OfficePrefabPath);
            env = root.GetComponent<OfficeEnvironment>();
            env.modelFull = keepFull;
            env.modelNoComm = keepNo;
            PrefabUtility.SaveAsPrefabAsset(root, OfficePrefabPath);
            PrefabUtility.UnloadPrefabContents(root);
            return $"{name}: {report.summary.result} ({report.summary.totalTime.TotalSeconds:0}s)";
        }
    }
}
