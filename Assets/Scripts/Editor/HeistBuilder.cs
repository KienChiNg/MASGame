using System.Collections.Generic;
using System.IO;
using MASGame.Heist;
using Unity.InferenceEngine;
using Unity.MLAgents.Actuators;
using Unity.MLAgents.Policies;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace MASGame.EditorTools
{
    /// <summary>
    /// Dựng game "Đột nhập văn phòng" từ prefab văn phòng có sẵn: bỏ mọi thứ của game quản lý (nhân viên, Kanban,
    /// cửa hàng, đồng hồ...), giữ bản đồ, đồ đạc, lưới đi lại; thêm bảo vệ, kẻ đột nhập, tài liệu, lối ra.
    ///   Unity.exe -batchmode -quit -projectPath . -executeMethod MASGame.EditorTools.HeistBuilder.BuildGame
    /// </summary>
    public static class HeistBuilder
    {
        const string OfficePrefab = "Assets/Prefabs/Office.prefab";
        const string ArenaPrefab = "Assets/Prefabs/HeistArena.prefab";
        const string PlayScene = "Assets/Scenes/Heist.unity";
        const string TrainScene = "Assets/Scenes/HeistTraining.unity";
        const string MatPath = "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat";
        const string Icons = "Assets/Art/Habblaud/Icons/";
        public const string ModelFull = "Assets/ML/Models/Guard_full.onnx";
        public const string ModelNoComm = "Assets/ML/Models/Guard_nocomm.onnx";
        const int Guards = 4;
        static readonly string[] GuardLooks = { "employee_02", "employee_05", "employee_07", "employee_04" };
        static readonly HashSet<System.Type> Keep = new HashSet<System.Type>
            { typeof(OfficeGrid), typeof(DepthSort), typeof(InteractionPoint), typeof(SpriteAnimator2D) };

        [MenuItem("MASGame/Heist/Build Prefab + Scenes")]
        public static void BuildAll()
        {
            var prefab = BuildArena();
            BuildPlayScene(prefab);
            BuildTrainScene(prefab);
            AssetDatabase.SaveAssets();
            Debug.Log("[HeistBuilder] xong");
        }

        static GameObject BuildArena()
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(OfficePrefab);
            var root = (GameObject)PrefabUtility.InstantiatePrefab(src);
            PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            root.name = "HeistArena";
            foreach (var n in new[] { "Employees", "Shop", "Overlays" })
            {
                var c = root.transform.Find(n);
                if (c) Object.DestroyImmediate(c.gameObject);
            }
            // Bỏ mọi script của game quản lý (vài lượt vì có RequireComponent phụ thuộc nhau).
            for (int pass = 0; pass < 4; pass++)
                foreach (var mb in root.GetComponentsInChildren<MonoBehaviour>(true))
                    if (mb != null && !Keep.Contains(mb.GetType())) Object.DestroyImmediate(mb);

            var grid = root.GetComponent<OfficeGrid>();
            var env = root.AddComponent<HeistEnv>();
            env.grid = grid;
            env.modelFull = AssetDatabase.LoadAssetAtPath<ModelAsset>(ModelFull);
            env.modelNoComm = AssetDatabase.LoadAssetAtPath<ModelAsset>(ModelNoComm);
            var sweep = new List<string>();
            if (Directory.Exists("Assets/ML/Models/GuardSweep"))
                foreach (var f in Directory.GetFiles("Assets/ML/Models/GuardSweep", "*.onnx")) sweep.Add(f.Replace(Path.DirectorySeparatorChar, '/'));
            sweep.Sort(System.StringComparer.Ordinal);
            env.sweep = new ModelAsset[sweep.Count];
            for (int i = 0; i < sweep.Count; i++)
            {
                env.sweep[i] = AssetDatabase.LoadAssetAtPath<ModelAsset>(sweep[i]);
                Debug.Log($"[HeistBuilder] sweep {i}: {sweep[i]} {(env.sweep[i] != null ? "" : "(KHÔNG NẠP ĐƯỢC)")}");
            }
            env.alertIcon = LoadSprite(Icons + "icon_alert.png");
            env.questionIcon = LoadSprite(Icons + "icon_question.png");
            var pixel = LoadSprite("Assets/Art/Generated/pixel.png");

            // Đêm: lớp phủ tối toàn bản đồ.
            var night = SpriteGo(root.transform, "Night", pixel, Vector2.zero, 30000, mat);
            night.transform.localScale = new Vector3(OfficeLayout.Width, OfficeLayout.Height, 1f);
            env.night = night.GetComponent<SpriteRenderer>();
            env.night.color = new Color(0.02f, 0.03f, 0.10f, 0.74f);

            var marks = new GameObject("Marks").transform;
            marks.SetParent(root.transform, false);
            var box = LoadSprite(Icons + "icon_box.png");
            for (int i = 0; i < HeistEnv.DocsNeeded; i++)
                env.docMarks[i] = SpriteGo(marks, $"Doc{i}", box, Vector2.zero, 30010, mat).GetComponent<SpriteRenderer>();
            for (int i = 0; i < 2; i++)
            {
                var e = SpriteGo(marks, $"Exit{i}", pixel, Vector2.zero, 30008, mat);
                e.transform.localScale = new Vector3(2f, 0.45f, 1f);
                env.exitMarks[i] = e.GetComponent<SpriteRenderer>();
            }

            // Kẻ đột nhập.
            var thiefSet = LoadSet("client_01");
            var tg = Character(root.transform, "Thief", thiefSet, mat);
            var thief = tg.AddComponent<Thief>();
            thief.anim = tg.GetComponent<SpriteAnimator2D>();
            thief.env = env;
            env.thief = thief;

            // Bảo vệ.
            for (int i = 0; i < Guards; i++)
            {
                var go = Character(root.transform, $"Guard{i + 1}", LoadSet(GuardLooks[i]), mat);
                var g = go.AddComponent<Guard>();
                g.id = i;
                g.env = env;
                g.anim = go.GetComponent<SpriteAnimator2D>();

                var agent = go.AddComponent<GuardAgent>();
                var bp = go.GetComponent<BehaviorParameters>();
                bp.BehaviorName = GuardAgent.BehaviorName;
                bp.BrainParameters.VectorObservationSize = GuardAgent.ObsSize;
                bp.BrainParameters.NumStackedVectorObservations = 1;
                bp.BrainParameters.ActionSpec = ActionSpec.MakeDiscrete(Guard.Actions);
                bp.BehaviorType = BehaviorType.Default;
                agent.MaxStep = 0;
                agent.enabled = false;
                g.agent = agent;

                var mark = SpriteGo(go.transform, "Mark", null, new Vector2(0f, 2.1f), 30020, mat);
                g.mark = mark.GetComponent<SpriteRenderer>();
                g.mark.enabled = false;

                var cone = new GameObject("Cone", typeof(MeshFilter), typeof(MeshRenderer));
                cone.transform.SetParent(go.transform, false);
                var mr = cone.GetComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.sortingOrder = 30005;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                var vc = cone.AddComponent<VisionCone>();
                vc.guard = g;
                g.cone = vc;
                env.guards.Add(g);
            }

            Directory.CreateDirectory("Assets/Prefabs");
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, ArenaPrefab);
            Object.DestroyImmediate(root);
            return prefab;
        }

        static GameObject Character(Transform parent, string name, CharacterSpriteSet set, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var sr = go.AddComponent<SpriteRenderer>();
            if (mat) sr.sharedMaterial = mat;
            sr.sprite = set ? set.Portrait : null;
            var anim = go.AddComponent<SpriteAnimator2D>();
            anim.set = set;
            go.AddComponent<DepthSort>().origin = parent;
            return go;
        }

        static GameObject SpriteGo(Transform parent, string name, Sprite sprite, Vector2 localPos, int order, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var sr = go.AddComponent<SpriteRenderer>();
            if (mat) sr.sharedMaterial = mat;
            sr.sprite = sprite;
            sr.sortingOrder = order;
            return go;
        }

        static Sprite LoadSprite(string path)
        {
            var s = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (s == null) Debug.LogWarning("[HeistBuilder] thiếu sprite " + path);
            return s;
        }

        static CharacterSpriteSet LoadSet(string name) => AssetDatabase.LoadAssetAtPath<CharacterSpriteSet>($"Assets/Data/Characters/{name}.asset");

        static Camera MakeCamera()
        {
            var go = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = go.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = OfficeLayout.Height / 2f + 1f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.03f, 0.04f, 0.08f);
            cam.transform.position = new Vector3(OfficeLayout.Width / 2f, OfficeLayout.Height / 2f, -10f);
            return cam;
        }

        static void BuildPlayScene(GameObject prefab)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            MakeCamera();
            var arena = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            var game = new GameObject("HeistGame").AddComponent<HeistGame>();
            game.env = arena.GetComponent<HeistEnv>();
            new GameObject("MLStepper").AddComponent<MLStepper>();
            EditorSceneManager.SaveScene(scene, PlayScene);
        }

        static void BuildTrainScene(GameObject prefab)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            MakeCamera();
            new GameObject("HeistTrainingArea").AddComponent<HeistTrainingArea>().arenaPrefab = prefab;
            new GameObject("MLStepper").AddComponent<MLStepper>();
            EditorSceneManager.SaveScene(scene, TrainScene);
        }

        // ------------------------------------------------------------------ build

        public static void BuildGame() { BuildAll(); Build("Builds/Game/DotNhapVanPhong.exe", BuildTarget.StandaloneWindows64, PlayScene); }

        public static void BuildTrain() { BuildAll(); Build("Builds/Train/HeistTrain.exe", BuildTarget.StandaloneWindows64, TrainScene); }

        public static void BuildGameOnly() => Build("Builds/Game/DotNhapVanPhong.exe", BuildTarget.StandaloneWindows64, PlayScene);

        public static void BuildWeb()
        {
            const string dir = "Builds/Web";
            BuildAll();
            var so = new SerializedObject(Unsupported.GetSerializedAssetInterfaceSingleton("PlayerSettings"));
            var org = so.FindProperty("organizationId");
            string oldOrg = org.stringValue;
            org.stringValue = "";
            so.ApplyModifiedPropertiesWithoutUndo();
            var format = PlayerSettings.WebGL.compressionFormat;
            var fallback = PlayerSettings.WebGL.decompressionFallback;
            var template = PlayerSettings.WebGL.template;
            try
            {
                PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
                PlayerSettings.WebGL.decompressionFallback = true;
                PlayerSettings.WebGL.template = "PROJECT:Heist";
                PlayerSettings.WebGL.nameFilesAsHashes = true;
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
                Build(dir, BuildTarget.WebGL, PlayScene);
            }
            finally
            {
                org.stringValue = oldOrg;
                so.ApplyModifiedPropertiesWithoutUndo();
                PlayerSettings.WebGL.compressionFormat = format;
                PlayerSettings.WebGL.decompressionFallback = fallback;
                PlayerSettings.WebGL.template = template;
                AssetDatabase.SaveAssets();
            }
            if (!Directory.Exists(dir)) return;
            File.WriteAllText(dir + "/.nojekyll", "");
            File.WriteAllText(dir + "/LICENSES.txt", string.Join("\n\n\n",
                "######## Pixel art ########\n\n" + File.ReadAllText("Assets/Art/Habblaud/LICENSE.txt"),
                "######## VT323 ########\n\n" + File.ReadAllText("Assets/Resources/Fonts/VT323-OFL.txt"),
                "######## MASGame Sans ########\n\n" + File.ReadAllText("Assets/Resources/Fonts/MASGameSans-LICENSE.txt")));
        }

        static void Build(string path, BuildTarget target, params string[] scenes)
        {
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = scenes, locationPathName = path, target = target, options = BuildOptions.None });
            Debug.Log($"[HeistBuilder] {path}: {report.summary.result}, {report.summary.totalErrors} lỗi");
            if (Application.isBatchMode && report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) EditorApplication.Exit(1);
        }
    }
}
