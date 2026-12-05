using System;
using System.Collections.Generic;
using UnityEngine;

namespace MASGame
{
    /// <summary>
    /// Đồ trang trí thêm trong các phòng, khung cửa từng phòng, và cửa kính ra vào ở hai đầu hành lang (bố cục hành lang theo
    /// corridor.ts của Habblaud, MIT). Dựng lúc chơi: huấn luyện, thử nghiệm và đo hiệu năng vẫn dùng văn phòng gốc.
    /// Món nào chiếm sàn thì chặn ô dưới chân để nhân viên không đi xuyên qua, nhưng chỉ khi mọi điểm làm việc vẫn tới được.
    /// </summary>
    public class RoomDecor : MonoBehaviour
    {
        [Serializable] class Info { public string name; public int w, h, fw, fh; public float ax, ay; public bool blocks; }
        [Serializable] class Data { public Info[] items; }

        OfficeEnvironment _env;
        Material _mat;
        float _h;
        readonly Dictionary<string, Info> _info = new Dictionary<string, Info>();
        readonly Dictionary<string, Sprite> _sprites = new Dictionary<string, Sprite>();
        readonly HashSet<Vector2Int> _reserved = new HashSet<Vector2Int>();

        /// <summary>Đèn cây đặt thêm (toạ độ cục bộ), để DayNight thắp sáng.</summary>
        public readonly List<Vector2> lamps = new List<Vector2>();
        /// <summary>Món không chặn được ô vì sẽ bịt đường (chỉ để kiểm tra).</summary>
        public readonly List<string> notBlocked = new List<string>();
        public int Count { get; private set; }

        public static RoomDecor Create(OfficeEnvironment env, Material mat)
        {
            var go = new GameObject("Decor");
            go.transform.SetParent(env.transform, false);
            var d = go.AddComponent<RoomDecor>();
            d._env = env;
            d._mat = mat;
            d._h = env.grid.height;
            d.Build();
            return d;
        }

        void Build()
        {
            foreach (var i in JsonUtility.FromJson<Data>(Resources.Load<TextAsset>("Decor/decor").text).items) _info[i.name] = i;
            // Ô không được đặt đồ: điểm tương tác, chỗ xuất hiện đầu ngày, chỗ dành cho đồ mua thêm, chỗ khách đứng.
            foreach (var p in _env.grid.GetComponentsInChildren<InteractionPoint>(true)) _reserved.Add(p.cell);
            foreach (var c in _env.spawnCells) _reserved.Add(c);
            foreach (var s in _env.shop) foreach (var c in s.blockedCells) _reserved.Add(c);
            foreach (var c in ClientVisitors.StandingCells) _reserved.Add(c);

            CorridorEnds();
            foreach (var d in OfficeLayout.Doors) DoorFrame(d);

            // ---------------- Khu làm việc 1
            F("floor_lamp", 1, 2); F("filing_cabinet", 12, 4); F("plant_small_flower_v2", 12, 5); F("filing_cabinet", 12, 6); F("trash_bin", 1, 9);
            F("plant_small_succulent_v0", 4, 9);

            // ---------------- Bảng Kanban: góc trao đổi hai bên, giữa phòng để trống cho lối đi
            Rug("rug_purple_5x3", 14.5f, 5f); F("binder_shelf_v2", 14, 2); F("armchair_right", 14, 6); F("armchair_left", 19, 6);
            F("floor_lamp", 19, 9); F("plant_small_fern_v2", 19, 5);

            // ---------------- Phòng họp
            Rug("rug_blue_5x3", 22f, 4.6f); F("bookshelf_v1", 27, 2); F("floor_lamp", 21, 9); F("plant_tall_ficus_v2", 28, 4);

            // ---------------- Khu làm việc 2: góc đọc sách
            Rug("rug_green_3x2", 36f, 5f); F("armchair_left", 38, 5); F("cafe_table", 37, 5); F("filing_cabinet", 37, 2); F("floor_lamp", 38, 4);
            F("trash_bin", 30, 9); F("plant_small_flower_v1", 33, 9);

            // ---------------- Hành lang: thảm dài từng đoạn, ghế băng, cây xen kẽ hai bên
            Rug("runner_0", 2f, 12.95f); Rug("runner_1", 15f, 12.95f); Rug("runner_2", 28f, 12.95f);
            F("bench", 8, 12); F("bench", 26, 12);
            F("plant_small_fern_v0", 14, 12); F("plant_tall_bonsai_v0", 23, 12); F("plant_small_flower_v0", 33, 12);
            F("plant_tall_palm_v2", 13, 14); F("plant_small_succulent_v1", 5, 14); F("plant_small_flower_v2", 22, 14); F("plant_tall_monstera_v0", 31, 14);
            Art("painting-rio", 14f, 12); Art("painting-sunflowers", 22.6f, 12); Art("painting-mountains", 2.6f, 12); Art("poster-rocket", 37f, 12);

            // ---------------- Bếp
            F("cafe_table", 5, 24); F("cafe_chair_right", 4, 24); F("cafe_chair_left", 6, 24);
            F("plant_tall_palm_v1", 1, 20); F("plant_small_flower_v1", 10, 22); Rug("rug_orange_3x2", 3.5f, 18.4f);

            // ---------------- Phòng giải trí
            F("bookshelf_v3", 13, 17); F("armchair_right", 12, 20); F("floor_lamp", 12, 22); F("plant_tall_bonsai_v1", 24, 20);
            Rug("rug_orange_3x2", 13f, 23.4f); Rug("rug_green_5x3", 17.8f, 20.2f); Art("poster-cat", 20.4f, 17); F("plant_small_succulent_v2", 24, 22);

            // ---------------- Nhà vệ sinh
            F("sink", 30, 21); F("sink", 30, 22); Rug("rug_blue_3x2", 27f, 22.4f); F("trash_bin", 26, 21); F("plant_small_succulent_v0", 26, 25);

            // ---------------- Sảnh: chỗ ngồi chờ
            Rug("rug_orange_5x3", 33f, 21.8f); F("armchair_left", 38, 24); F("armchair_left", 38, 21); F("coffee_table_v1", 36, 25); F("floor_lamp", 38, 25);
            F("plant_small_flower_v0", 32, 25);
        }

        // ------------------------------------------------------------------ cửa

        /// <summary>Hai đầu hành lang: bỏ đoạn tường, lát sàn, dựng vách kính chừa lối đi ở giữa.</summary>
        void CorridorEnds()
        {
            int W = _env.grid.width;
            foreach (var sr in _env.GetComponentsInChildren<SpriteRenderer>(true))
            {
                if (sr.name != "Cap") continue;
                int x = Mathf.RoundToInt(sr.transform.localPosition.x), r = Mathf.RoundToInt(_h - 1 - sr.transform.localPosition.y);
                if ((x == 0 || x == W - 1) && r >= 12 && r <= 14) sr.enabled = false;
            }
            var floor = Resources.Load<Texture2D>("Decor/corridor_floor");
            foreach (int x in new[] { 0, W - 1 })
            {
                var sp = Sprite.Create(floor, new Rect(0, 0, floor.width, floor.height), Vector2.zero, 16f, 0, SpriteMeshType.FullRect);
                Put("EntranceFloor", sp, new Vector2(x, _h - 15), DepthSort.FloorOrder + 1);
                Glass("glass_partition_end", x, 12);
                Glass("glass_partition_end", x, 14);
            }
        }

        void Glass(string name, int x, int row)
        {
            var i = _info[name];
            float y = _h - row - 1;
            Put(name, Get(name), new Vector2(x + i.fw / 2f, y), DepthSort.Order(y));
        }

        /// <summary>Khung cửa trắng quanh ô cửa; kéo giãn theo bề rộng cửa (cửa nhà vệ sinh chỉ rộng 1 ô).</summary>
        void DoorFrame(RectInt d)
        {
            var tex = Resources.Load<Texture2D>("Decor/door_frame");
            if (!_sprites.TryGetValue("door_frame*", out var sp))
                _sprites["door_frame*"] = sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 1f / tex.height), 16f, 0, SpriteMeshType.FullRect, new Vector4(6, 2, 6, 6));
            float y = _h - d.yMax;
            var sr = Put("DoorFrame", sp, new Vector2(d.x + d.width / 2f, y), DepthSort.Order(y) + 2);
            sr.drawMode = SpriteDrawMode.Sliced;
            sr.size = new Vector2(d.width + 6f / 16f, tex.height / 16f);
        }

        // ------------------------------------------------------------------ đặt đồ

        Sprite Get(string name)
        {
            if (_sprites.TryGetValue(name, out var sp)) return sp;
            var i = _info[name.EndsWith("_front") ? name.Substring(0, name.Length - 6) : name];
            var tex = Resources.Load<Texture2D>("Decor/" + name);
            return _sprites[name] = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(i.ax / i.w, (i.h - i.ay) / i.h), 16f, 0, SpriteMeshType.FullRect);
        }

        SpriteRenderer Put(string name, Sprite sp, Vector2 pos, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = pos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sharedMaterial = _mat;
            sr.sprite = sp;
            sr.sortingOrder = order;
            Count++;
            return sr;
        }

        /// <summary>Đồ đặt sàn tại ô (x, row). Bỏ qua nếu ô đã có đồ hoặc là chỗ cần để trống.</summary>
        void F(string name, int x, int row)
        {
            var i = _info[name];
            var cells = new List<Vector2Int>();
            for (int k = 0; k < Mathf.Max(1, i.fw); k++) cells.Add(new Vector2Int(x + k, row));
            foreach (var c in cells)
                if (!_env.grid.IsWalkable(c) || _reserved.Contains(c)) { Debug.LogWarning($"[Decor] bỏ qua {name} tại {x},{row}: ô {c} đang dùng"); return; }
            float y = _h - row - 1;
            Put(name, Get(name), new Vector2(x + i.fw / 2f, y), DepthSort.Order(y));
            if (name == "floor_lamp") lamps.Add(new Vector2(x + 0.5f, y));

            foreach (var c in cells) _env.grid.SetWalkable(c, false);
            if (AllReachable()) return;
            foreach (var c in cells) _env.grid.SetWalkable(c, true);
            notBlocked.Add($"{name} {x},{row}");
        }

        void Rug(string name, float x, float row)
        {
            var i = _info[name];
            Put(name, Get(name), new Vector2(x + i.w / 32f, _h - row - i.h / 16f), DepthSort.RugOrder - 10);
        }

        /// <summary>Tranh treo tường: tâm tranh ở giữa mặt tường phía trên hàng <paramref name="row"/>.</summary>
        void Art(string name, float x, int row)
        {
            var i = _info[name];
            float y = _h - row;
            Put(name, Get(name), new Vector2(x + i.w / 32f - 0.5f, y + 1.1f), DepthSort.Order(y) + 2);
        }

        readonly List<Vector2Int> _path = new List<Vector2Int>();

        /// <summary>Từ giữa hành lang vẫn đi tới được mọi điểm làm việc, chỗ khách đứng và chỗ xuất hiện.</summary>
        public bool AllReachable()
        {
            var from = new Vector2Int(20, 13);
            foreach (var c in _reserved)
            {
                if (!_env.grid.IsWalkable(c)) continue;   // ô dành cho đồ mua thêm đang nằm sẵn dưới đồ khác
                if (!GridPathfinder.FindPath(_env.grid, from, c, _path)) return false;
            }
            return true;
        }
    }
}
