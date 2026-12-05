using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Unity.InferenceEngine;
using Unity.MLAgents.Actuators;
using Unity.MLAgents.Policies;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MASGame.EditorTools
{
    /// <summary>
    /// Dựng toàn bộ nội dung game từ <see cref="OfficeLayout"/> và sprite Habblaud:
    ///   Prefabs/Employee.prefab  – nhân viên: sprite, A*, controller, FSM, ML-Agents
    ///   Prefabs/Office.prefab    – một văn phòng hoàn chỉnh (môi trường MAS), dùng cho game, huấn luyện song song, benchmark
    ///   Scenes/MainMenu, Office, Training
    /// Menu: MASGame > Build All. Chạy lại bất cứ lúc nào.
    /// </summary>
    public static class OfficeSceneBuilder
    {
        const string Art = HabblaudArtImporter.Root;
        const string EmployeePrefabPath = "Assets/Prefabs/Employee.prefab";
        const string OfficePrefabPath = "Assets/Prefabs/Office.prefab";
        const string CharDataDir = "Assets/Data/Characters";
        const string PixelPath = "Assets/Art/Generated/pixel.png";
        const string ModelFullPath = "Assets/ML/Models/OfficeWorker_full.onnx";
        const string ModelNoCommPath = "Assets/ML/Models/OfficeWorker_nocomm.onnx";
        const string SpriteMatPath = "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat";
        const string CapStyle = "theme6";
        static readonly Color BgColor = new Color(0.10f, 0.11f, 0.15f);

        const string ClientId = "client_01";
        static readonly (string id, string name)[] Staff =
        {
            ("employee_01", "Lan"), ("employee_02", "Minh"), ("employee_03", "Hà"),
            ("employee_04", "Dũng"), ("employee_05", "Chi"), ("employee_06", "Khoa"),
            ("employee_07", "Mai"), ("employee_08", "Tuấn"),
        };

        [Serializable] class FurnMeta
        {
            public string name, kind, variant, mount, rectName;
            public int state, seed, fw, fh, w, h, ax, ay, rx, ry, rw, rh;
            public bool blocks, seat, hasFront;
        }
        [Serializable] class FurnList { public FurnMeta[] items; }
        [Serializable] class SheetRow { public string name; public int frames; public int frameMs; }
        [Serializable] class SheetInfo { public int cellW, cellH, pivotX, pivotY, cols; public SheetRow[] rows; }

        static Material s_mat;
        static Dictionary<string, FurnMeta> s_meta;
        static Sprite s_pixel;
        static int s_warnings;

        [MenuItem("MASGame/Build All (prefabs + scenes)")]
        public static void BuildAll()
        {
            s_warnings = 0;
            s_meta = JsonUtility.FromJson<FurnList>(File.ReadAllText(Art + "Furniture/_furniture_list.json")).items.ToDictionary(m => m.name);
            s_mat = AssetDatabase.LoadAssetAtPath<Material>(SpriteMatPath);
            s_pixel = EnsurePixelSprite();

            var sets = BuildCharacterSets();
            var employeePrefab = BuildEmployeePrefab(sets[0]);

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var officePrefab = BuildOfficePrefab(employeePrefab, sets);

            BuildMenuScene(officePrefab);
            BuildOfficeScene(officePrefab);
            BuildTrainingScene(officePrefab);
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene("Assets/Scenes/MainMenu.unity", true),
                new EditorBuildSettingsScene("Assets/Scenes/Office.unity", true),
                new EditorBuildSettingsScene("Assets/Scenes/Training.unity", true),
            };
            EditorSceneManager.OpenScene("Assets/Scenes/Office.unity");
            Debug.Log($"[OfficeBuilder] Xong: Office.prefab ({OfficeLayout.Furniture.Count + OfficeLayout.WallItems.Count} đồ đạc, " +
                      $"{OfficeLayout.Points.Count} điểm tương tác, {OfficeLayout.Slots.Count} đồ có thể mua), 3 scene, {s_warnings} cảnh báo. " +
                      $"Model: full={(File.Exists(ModelFullPath) ? "có" : "chưa")}, nocomm={(File.Exists(ModelNoCommPath) ? "có" : "chưa")}.");
        }

        /// <summary>Chỉ cập nhật model .onnx vào prefab (sau khi huấn luyện).</summary>
        [MenuItem("MASGame/Assign Trained Models")]
        public static void AssignModels()
        {
            var root = PrefabUtility.LoadPrefabContents(OfficePrefabPath);
            var env = root.GetComponent<OfficeEnvironment>();
            env.modelFull = AssetDatabase.LoadAssetAtPath<ModelAsset>(ModelFullPath);
            env.modelNoComm = AssetDatabase.LoadAssetAtPath<ModelAsset>(ModelNoCommPath);
            PrefabUtility.SaveAsPrefabAsset(root, OfficePrefabPath);
            PrefabUtility.UnloadPrefabContents(root);
            Debug.Log($"[OfficeBuilder] Model: full={env.modelFull != null}, nocomm={env.modelNoComm != null}");
        }

        // ================================================================== scene

        static Camera MakeCamera(string name, int depth, bool main)
        {
            var go = new GameObject(name);
            if (main) go.tag = "MainCamera";
            var cam = go.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = OfficeLayout.Height / 2f + 0.5f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = BgColor;
            cam.depth = depth;
            cam.transform.position = new Vector3(OfficeLayout.Width / 2f, OfficeLayout.Height / 2f, -10f);
            return cam;
        }

        static void BuildMenuScene(GameObject officePrefab)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cam = MakeCamera("Main Camera", 0, true);
            var office = (GameObject)PrefabUtility.InstantiatePrefab(officePrefab);
            cam.gameObject.AddComponent<CameraFit>().grid = office.GetComponent<OfficeGrid>();
            var menu = new GameObject("MainMenu").AddComponent<MainMenu>();
            menu.backdrop = office.GetComponent<OfficeEnvironment>();
            EditorSceneManager.SaveScene(scene, "Assets/Scenes/MainMenu.unity");
        }

        static void BuildOfficeScene(GameObject officePrefab)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var bg = MakeCamera("Background Camera", -10, false);
            bg.cullingMask = 0;
            var cam = MakeCamera("Main Camera", 0, true);
            var office = (GameObject)PrefabUtility.InstantiatePrefab(officePrefab);
            var fit = cam.gameObject.AddComponent<CameraFit>();
            fit.grid = office.GetComponent<OfficeGrid>();
            var boot = new GameObject("GameBootstrap").AddComponent<GameBootstrap>();
            boot.env = office.GetComponent<OfficeEnvironment>();
            boot.officePrefab = officePrefab;
            boot.cameraFit = fit;
            EditorSceneManager.SaveScene(scene, "Assets/Scenes/Office.unity");
        }

        static void BuildTrainingScene(GameObject officePrefab)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            MakeCamera("Main Camera", 0, true);
            var area = new GameObject("TrainingArea").AddComponent<TrainingArea>();
            area.officePrefab = officePrefab;
            EditorSceneManager.SaveScene(scene, "Assets/Scenes/Training.unity");
        }

        // ================================================================== prefab văn phòng

        static GameObject BuildOfficePrefab(GameObject employeePrefab, List<CharacterSpriteSet> sets)
        {
            int W = OfficeLayout.Width, H = OfficeLayout.Height;
            var root = new GameObject("Office");
            var grid = root.AddComponent<OfficeGrid>();
            grid.Init(W, H);
            var board = root.AddComponent<KanbanBoard>();
            var clock = root.AddComponent<GameClock>();
            var spawner = root.AddComponent<TicketSpawner>();
            var events = root.AddComponent<RandomEvents>();
            var metrics = root.AddComponent<MetricsRecorder>();
            var env = root.AddComponent<OfficeEnvironment>();
            spawner.board = board; spawner.clock = clock;
            env.grid = grid; env.board = board; env.clock = clock; env.spawner = spawner; env.events = events;
            events.env = env; metrics.env = env;
            env.modelFull = AssetDatabase.LoadAssetAtPath<ModelAsset>(ModelFullPath);
            env.modelNoComm = AssetDatabase.LoadAssetAtPath<ModelAsset>(ModelNoCommPath);

            Transform floors = Child(root, "Floors"), walls = Child(root, "Walls"), furn = Child(root, "Furniture"),
                      pts = Child(root, "InteractionPoints"), shop = Child(root, "Shop"), overlays = Child(root, "Overlays"),
                      staff = Child(root, "Employees");

            foreach (var room in OfficeLayout.Rooms)
            {
                MarkFloor(grid, room.rect, room.zone);
                TiledSprite(floors, room.name, Art + $"Floors/{room.floor}.png", room.rect, H, DepthSort.FloorOrder);
            }
            foreach (var d in OfficeLayout.Doors)
            {
                MarkFloor(grid, d, ZoneType.Hallway);
                TiledSprite(floors, "Door", Art + "Floors/floor_concrete.png", d, H, DepthSort.FloorOrder);
            }
            for (int r = 0; r < H; r++)
            for (int x = 0; x < W; x++)
                if (!grid.IsWalkable(new Vector2Int(x, r))) grid.SetZone(new Vector2Int(x, r), ZoneType.Wall);

            BuildWalls(grid, walls, LoadCapColors(), W, H);

            foreach (var p in OfficeLayout.Rugs)
            {
                var sp = Load<Sprite>(Art + $"Rugs/{p.sprite}.png");
                if (!sp) continue;
                float fw = sp.rect.width / 16f, fh = sp.rect.height / 16f;
                SpriteGo(furn, p.sprite, sp, new Vector2(p.x + fw / 2f, H - (p.row + fh)), DepthSort.RugOrder);
            }
            foreach (var p in OfficeLayout.Furniture) PlaceFurniture(grid, furn, p, H, board, false, null);
            foreach (var p in OfficeLayout.WallItems) PlaceFurniture(grid, furn, p, H, board, true, null);
            foreach (var p in OfficeLayout.Points) MakePoint(grid, pts, p, H);

            // Đồ có thể mua: ẩn tới khi người chơi mua.
            foreach (var s in OfficeLayout.Slots)
            {
                var go = new GameObject(s.name);
                go.transform.SetParent(shop, false);
                var slot = go.AddComponent<PurchasableSlot>();
                slot.displayName = s.name;
                slot.price = s.price;
                slot.effect = s.effect;
                foreach (var p in s.furniture) PlaceFurniture(grid, go.transform, p, H, board, false, slot.blockedCells);
                foreach (var p in s.points) MakePoint(grid, go.transform, p, H);
                foreach (var ip in go.GetComponentsInChildren<InteractionPoint>(true))
                {
                    ip.energyBoost = s.energyBoost;
                    ip.stressBoost = s.stressBoost;
                    ip.socialBoost = s.socialBoost;
                }
                foreach (var c in slot.blockedCells) grid.SetWalkable(c, true);   // chưa mua: vẫn đi qua được
                env.shop.Add(slot);
                go.SetActive(false);
            }

            // Lớp phủ ánh sáng theo giờ + phòng mất điện.
            var day = SpriteGo(overlays, "DayLight", s_pixel, Vector2.zero, 30000);
            day.transform.localScale = new Vector3(W, H, 1f);
            var dl = day.AddComponent<DayLightOverlay>();
            dl.clock = clock;
            env.daylight = dl;
            foreach (var room in OfficeLayout.Rooms)
            {
                if (room.zone != ZoneType.WorkArea1 && room.zone != ZoneType.WorkArea2) continue;
                var o = SpriteGo(overlays, $"Outage_{room.zone}", s_pixel, new Vector2(room.rect.x, H - (room.rect.y + room.rect.height)), 29990);
                o.transform.localScale = new Vector3(room.rect.width, room.rect.height, 1f);
                var sr = o.GetComponent<SpriteRenderer>();
                sr.color = new Color(0.02f, 0.03f, 0.10f, 0.62f);
                sr.enabled = false;
                var ro = o.AddComponent<RoomOverlay>();
                ro.zone = room.zone;
                env.roomOverlays.Add(ro);
            }

            // Khách hàng (chỉ hiển thị) cho loại việc "Gặp khách".
            var visitors = root.AddComponent<ClientVisitors>();
            visitors.env = env;
            visitors.set = sets[sets.Count - 1];
            visitors.material = s_mat;

            // Nhân viên.
            var icons = LoadIcons();
            for (int i = 0; i < Staff.Length; i++)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(employeePrefab, staff);
                go.name = $"{Staff[i].name} ({Staff[i].id})";
                var e = go.GetComponent<Employee>();
                e.id = i;
                e.displayName = Staff[i].name;
                e.env = env;
                go.GetComponent<EmployeeMotor>().grid = grid;
                go.GetComponent<DepthSort>().origin = root.transform;
                go.GetComponent<SpriteAnimator2D>().set = sets[i];
                go.GetComponent<SpriteRenderer>().sprite = sets[i].Portrait;
                e.icon.icons = icons;
                go.transform.localPosition = grid.CellCenter(env.spawnCells[i]);
                env.employees.Add(e);
            }

            Directory.CreateDirectory(Path.GetDirectoryName(OfficePrefabPath));
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, OfficePrefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            return prefab;
        }

        static void MakePoint(OfficeGrid grid, Transform parent, OfficeLayout.Point p, int H)
        {
            var go = new GameObject($"P_{p.type}_{p.x}_{p.row}");
            go.transform.SetParent(parent, false);
            var ip = go.AddComponent<InteractionPoint>();
            ip.type = p.type;
            ip.cell = new Vector2Int(p.x, p.row);
            ip.zone = grid.ZoneAt(ip.cell);
            ip.pose = p.pose;
            ip.hideCharacter = p.hide;
            float rowBottom = H - 1 - p.row;
            Vector2 pos = new Vector2(p.x + 0.5f, rowBottom + 0.45f);
            if (p.seatSprite != null && s_meta.TryGetValue(p.seatSprite, out var seat))
            {
                pos = new Vector2(seat.fw == 1 ? p.x + 0.5f + p.dx : p.x + 0.5f, rowBottom + 0.3f);
                ip.sortingOrderOverride = DepthSort.Order(rowBottom) + 2;   // giữa đệm (+0) và lưng ghế (+3)
            }
            go.transform.localPosition = pos;
            if (!grid.IsWalkable(ip.cell)) Warn($"Điểm {go.name} nằm trên ô không đi được");
        }

        // ================================================================== tường

        static void BuildWalls(OfficeGrid grid, Transform parent, Dictionary<string, Color> caps, int W, int H)
        {
            var covered = new bool[W, H];
            string StyleBelow(int x, int r)
            {
                var z = grid.ZoneAt(new Vector2Int(x, r + 1));
                foreach (var room in OfficeLayout.Rooms) if (room.zone == z) return room.wall;
                return CapStyle;
            }
            bool IsWall(int x, int r) => x >= 0 && r >= 0 && x < W && r < H && !grid.IsWalkable(new Vector2Int(x, r));
            bool FloorBelow(int x, int r) => r + 1 < H && grid.IsWalkable(new Vector2Int(x, r + 1));

            for (int r = 0; r < H; r++)
            {
                int x = 0;
                while (x < W)
                {
                    if (!(IsWall(x, r) && FloorBelow(x, r))) { x++; continue; }
                    string style = StyleBelow(x, r);
                    int x0 = x;
                    while (x < W && IsWall(x, r) && FloorBelow(x, r) && StyleBelow(x, r) == style) x++;
                    TiledSprite(parent, $"WallFace_{style}", Art + $"Walls/wall_face_{style}.png", new RectInt(x0, r - 1, x - x0, 2), H, DepthSort.Order(H - 1 - r));
                    for (int i = x0; i < x; i++) { covered[i, r] = true; if (r > 0) covered[i, r - 1] = true; }
                }
            }
            int last = H - 1;
            for (int x = 0; x < W; x++) if (IsWall(x, last)) covered[x, last] = true;
            TiledSprite(parent, "WallSouth", Art + $"Walls/wall_south_{CapStyle}.png", new RectInt(0, last, W, 1), H, DepthSort.Order(0));

            var cap = caps.TryGetValue(CapStyle, out var c) ? c : new Color(0.33f, 0.36f, 0.43f);
            for (int r = 0; r < H; r++)
            for (int x = 0; x < W; x++)
            {
                if (!IsWall(x, r) || covered[x, r]) continue;
                var go = SpriteGo(parent, "Cap", s_pixel, new Vector2(x, H - 1 - r), DepthSort.Order(H - 1 - r));
                go.GetComponent<SpriteRenderer>().color = cap;
            }
        }

        // ================================================================== đồ đạc

        static void PlaceFurniture(OfficeGrid grid, Transform parent, OfficeLayout.Place p, int H, KanbanBoard board, bool wall, List<Vector2Int> blockedOut)
        {
            if (!s_meta.TryGetValue(p.sprite, out var m)) { Warn($"Không có đồ đạc '{p.sprite}'"); return; }
            var sp = Load<Sprite>(Art + $"Furniture/{p.sprite}.png");
            if (!sp) return;

            float ax = p.x + m.fw / 2f + p.dx;
            float ay = wall ? H - p.row : H - (p.row + m.fh);
            int order = DepthSort.Order(ay) + (wall ? 2 : 0);
            var go = SpriteGo(parent, p.sprite, sp, new Vector2(ax, ay), order);

            if (m.hasFront)
            {
                var fs = Load<Sprite>(Art + $"Furniture/{p.sprite}_front.png");
                if (fs) SpriteGo(go.transform, "front", fs, Vector2.zero, order + 3);
            }

            if (!wall && m.blocks)
                for (int y = p.row; y < p.row + m.fh; y++)
                for (int x = p.x; x < p.x + m.fw; x++)
                {
                    grid.SetWalkable(new Vector2Int(x, y), false);
                    blockedOut?.Add(new Vector2Int(x, y));
                }

            if (m.kind == "whiteboard" && m.rectName == "board")
            {
                var view = go.AddComponent<KanbanBoardView>();
                view.board = board;
                view.boardRectPx = new RectInt(m.rx, m.ry, m.rw, m.rh);
                view.spriteTopLeftPx = new Vector2(-m.ax, m.ay);
                view.sortingOrder = order;
            }
        }

        // ================================================================== nhân vật

        static List<CharacterSpriteSet> BuildCharacterSets()
        {
            var info = JsonUtility.FromJson<SheetInfo>(File.ReadAllText(Art + "Characters/_sheet.json"));
            Directory.CreateDirectory(CharDataDir);
            var result = new List<CharacterSpriteSet>();
            foreach (var id in Staff.Select(s => s.id).Append(ClientId))
            {
                var sprites = AssetDatabase.LoadAllAssetsAtPath(Art + $"Characters/{id}.png").OfType<Sprite>().ToDictionary(s => s.name);
                string path = $"{CharDataDir}/{id}.asset";
                var set = AssetDatabase.LoadAssetAtPath<CharacterSpriteSet>(path);
                if (set == null) { set = ScriptableObject.CreateInstance<CharacterSpriteSet>(); AssetDatabase.CreateAsset(set, path); }
                set.rows.Clear();
                foreach (var row in info.rows)
                {
                    var frames = new Sprite[row.frames];
                    for (int f = 0; f < row.frames; f++)
                        if (!sprites.TryGetValue($"{id}_{row.name}_{f}", out frames[f])) Warn($"Thiếu sprite {id}_{row.name}_{f}");
                    set.rows.Add(new CharacterSpriteSet.Row { name = row.name, frameSeconds = row.frameMs / 1000f, frames = frames });
                }
                EditorUtility.SetDirty(set);
                result.Add(set);
            }
            AssetDatabase.SaveAssets();
            return result;
        }

        static GameObject BuildEmployeePrefab(CharacterSpriteSet defaultSet)
        {
            var go = new GameObject("Employee");
            var sr = go.AddComponent<SpriteRenderer>();
            if (s_mat) sr.sharedMaterial = s_mat;
            sr.sprite = defaultSet.Portrait;
            go.AddComponent<SpriteAnimator2D>().set = defaultSet;
            go.AddComponent<DepthSort>();
            var e = go.AddComponent<Employee>();
            var motor = go.AddComponent<EmployeeMotor>();
            motor.employee = e;
            e.motor = motor;
            e.controller = go.AddComponent<EmployeeController>();
            go.AddComponent<FsmBrain>();

            // ML-Agents: 121 quan sát, 3 nhánh rời rạc [8, 5, 7].
            var agent = go.AddComponent<EmployeeAgent>();
            var bp = go.GetComponent<BehaviorParameters>();
            bp.BehaviorName = EmployeeAgent.BehaviorName;
            bp.BrainParameters.VectorObservationSize = EmployeeAgent.ObsSize;
            bp.BrainParameters.NumStackedVectorObservations = 1;
            bp.BrainParameters.ActionSpec = ActionSpec.MakeDiscrete(EmployeeAgent.Branches);
            bp.BehaviorType = BehaviorType.Default;
            agent.MaxStep = 0;
            agent.enabled = false;

            var iconGo = new GameObject("StatusIcon");
            iconGo.transform.SetParent(go.transform, false);
            iconGo.transform.localPosition = new Vector3(0f, 2.05f, 0f);
            var isr = iconGo.AddComponent<SpriteRenderer>();
            if (s_mat) isr.sharedMaterial = s_mat;
            var icon = iconGo.AddComponent<StatusIcon>();
            icon.target = sr;
            e.icon = icon;

            Directory.CreateDirectory(Path.GetDirectoryName(EmployeePrefabPath));
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, EmployeePrefabPath);
            UnityEngine.Object.DestroyImmediate(go);
            return prefab;
        }

        static List<StatusIcon.Entry> LoadIcons()
        {
            var list = new List<StatusIcon.Entry>();
            foreach (var guid in AssetDatabase.FindAssets("t:Sprite", new[] { Art + "Icons" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var sp = Load<Sprite>(path);
                if (sp) list.Add(new StatusIcon.Entry { name = Path.GetFileNameWithoutExtension(path).Replace("icon_", ""), sprite = sp });
            }
            return list;
        }

        // ================================================================== tiện ích

        static void MarkFloor(OfficeGrid grid, RectInt r, ZoneType zone)
        {
            for (int y = r.y; y < r.y + r.height; y++)
            for (int x = r.x; x < r.x + r.width; x++)
            {
                grid.SetWalkable(new Vector2Int(x, y), true);
                grid.SetZone(new Vector2Int(x, y), zone);
            }
        }

        static void TiledSprite(Transform parent, string name, string spritePath, RectInt cells, int H, int order)
        {
            var sp = Load<Sprite>(spritePath);
            if (!sp) return;
            var go = SpriteGo(parent, name, sp, new Vector2(cells.x, H - cells.y), order);
            var sr = go.GetComponent<SpriteRenderer>();
            sr.drawMode = SpriteDrawMode.Tiled;
            sr.tileMode = SpriteTileMode.Continuous;
            sr.size = new Vector2(cells.width, cells.height);
        }

        /// <summary>Tạo sprite tại toạ độ cục bộ của văn phòng (gốc văn phòng ở (0,0) khi dựng prefab).</summary>
        static GameObject SpriteGo(Transform parent, string name, Sprite sprite, Vector2 localPos, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var sr = go.AddComponent<SpriteRenderer>();
            if (s_mat) sr.sharedMaterial = s_mat;
            sr.sprite = sprite;
            sr.sortingOrder = order;
            return go;
        }

        static Transform Child(GameObject root, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root.transform, false);
            return go.transform;
        }

        static T Load<T>(string path) where T : UnityEngine.Object
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            if (a == null) Warn($"Không tải được {path}");
            return a;
        }

        static void Warn(string msg) { s_warnings++; Debug.LogWarning("[OfficeBuilder] " + msg); }

        static Dictionary<string, Color> LoadCapColors()
        {
            var result = new Dictionary<string, Color>();
            var text = File.ReadAllText(Art + "Walls/_walls.json");
            foreach (Match m in Regex.Matches(text, "\"(\\w+)\":\\s*\\{[^}]*?\"cap\":\\s*\"(#[0-9a-fA-F]{6})\""))
                if (ColorUtility.TryParseHtmlString(m.Groups[2].Value, out var c)) result[m.Groups[1].Value] = c;
            return result;
        }

        static Sprite EnsurePixelSprite()
        {
            if (!File.Exists(PixelPath))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(PixelPath));
                var tex = new Texture2D(1, 1);
                tex.SetPixel(0, 0, Color.white);
                File.WriteAllBytes(PixelPath, tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(PixelPath);
            }
            var ti = (TextureImporter)AssetImporter.GetAtPath(PixelPath);
            var st = new TextureImporterSettings();
            ti.ReadTextureSettings(st);
            if (ti.textureType != TextureImporterType.Sprite || st.spriteMode != (int)SpriteImportMode.Single || ti.spritePixelsPerUnit != 1f)
            {
                ti.textureType = TextureImporterType.Sprite;
                ti.ReadTextureSettings(st);
                st.spriteMode = (int)SpriteImportMode.Single;
                st.spriteAlignment = (int)SpriteAlignment.BottomLeft;
                st.spritePixelsPerUnit = 1f;
                st.filterMode = FilterMode.Point;
                ti.SetTextureSettings(st);
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(PixelPath);
        }
    }
}
