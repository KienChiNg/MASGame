using System;
using System.Collections.Generic;
using UnityEngine;

namespace MASGame
{
    /// <summary>
    /// Cảnh ngoài trời quanh văn phòng: cỏ, cây, hàng rào, sân ngồi, vỉa hè, đèn đường, phố có xe chạy và cửa chính.
    /// CHỈ để hiển thị: dựng lúc chạy, không chạm vào lưới đi lại, không có trong huấn luyện / thử nghiệm / đo hiệu năng.
    /// Hình và bố cục xuất từ Habblaud (MIT) bằng Tools/HabblaudArtExport/export-outdoor.ts.
    /// </summary>
    public class OutdoorScenery : MonoBehaviour
    {
        [Serializable] class SpriteInfo { public string name; public int ax, ay, w, h; }
        [Serializable] class Prop { public string s; public int x, y; }
        [Serializable] class Bounds { public int x, y, w, h; }
        [Serializable] class Data { public Bounds bounds; public int streetY, streetH; public float walkX; public SpriteInfo[] sprites; public Prop[] props; }

        class Car { public SpriteRenderer sr; public Transform beam, tail; public float speed; public int dir; }

        const float T = 16f;
        Data _data;
        Material _mat;
        readonly Dictionary<string, Sprite> _sprites = new Dictionary<string, Sprite>();
        readonly List<Car> _cars = new List<Car>();
        float _nextCar;

        /// <summary>Vùng có hình, toạ độ cục bộ của văn phòng (y hướng lên).</summary>
        public Rect World { get; private set; }
        /// <summary>Chân các cột đèn (toạ độ cục bộ).</summary>
        public readonly List<Vector2> lamps = new List<Vector2>();
        /// <summary>Chỗ cây cối cho đom đóm.</summary>
        public readonly List<Vector2> greens = new List<Vector2>();
        /// <summary>Đường khách đi bộ từ vỉa hè vào cửa đông của hành lang (toạ độ cục bộ, điểm cuối là ô đầu tiên trong nhà).</summary>
        public Vector2[] GuestPath { get; private set; }
        public RoomDecor Decor { get; private set; }
        public DayNight Light { get; private set; }

        public static OutdoorScenery Create(OfficeEnvironment env, CameraFit fit)
        {
            var go = new GameObject("Outdoor");
            go.transform.SetParent(env.transform, false);
            var o = go.AddComponent<OutdoorScenery>();
            o.Build(env);
            fit.world = o.World;
            var cam = fit.GetComponent<Camera>();
            o.Light.cam = cam;
            return o;
        }

        void Build(OfficeEnvironment env)
        {
            _data = JsonUtility.FromJson<Data>(Resources.Load<TextAsset>("Outdoor/outdoor").text);
            _mat = env.employees[0].GetComponent<SpriteRenderer>().sharedMaterial;
            float H = env.grid.height;
            var b = _data.bounds;
            World = new Rect(b.x, H - b.y - b.h, b.w, b.h);
            float hall = H - 13.5f;
            GuestPath = new[] { new Vector2(_data.walkX, -4f), new Vector2(_data.walkX, hall), new Vector2(env.grid.width - 1.5f, hall) };

            var ground = Resources.Load<Texture2D>("Outdoor/ground");
            ground.filterMode = FilterMode.Point;
            Add("ground", Sprite.Create(ground, new Rect(0, 0, ground.width, ground.height), Vector2.zero, T, 0, SpriteMeshType.FullRect), World.position, DepthSort.FloorOrder - 10);

            foreach (var s in _data.sprites)
            {
                var tex = Resources.Load<Texture2D>("Outdoor/" + s.name);
                if (tex == null) { Debug.LogWarning("[Outdoor] thiếu " + s.name); continue; }
                tex.filterMode = FilterMode.Point;
                _sprites[s.name] = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2((float)s.ax / s.w, (float)(s.h - s.ay) / s.h), T, 0, SpriteMeshType.FullRect);
            }
            foreach (var p in _data.props)
            {
                if (!_sprites.TryGetValue(p.s, out var sp)) continue;
                var pos = new Vector2(p.x / T, H - p.y / T);
                Add(p.s, sp, pos, DepthSort.Order(pos.y));
                if (p.s == "lamp") lamps.Add(pos);
                else if (p.s.StartsWith("tree") || p.s.StartsWith("bush") || p.s.StartsWith("flowers")) greens.Add(pos);
            }
            Decor = RoomDecor.Create(env, _mat);

            Light = gameObject.AddComponent<DayNight>();
            Light.Init(env, this, _mat);
        }

        SpriteRenderer Add(string name, Sprite sp, Vector2 pos, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = pos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sharedMaterial = _mat;
            sr.sprite = sp;
            sr.sortingOrder = order;
            return sr;
        }

        void Update()
        {
            // Xe chạy theo giờ thực (không phóng vút khi tăng tốc game), đứng lại khi tạm dừng.
            float dt = Time.timeScale > 0f ? Mathf.Min(0.1f, Time.unscaledDeltaTime) : 0f;
            if (dt <= 0f) return;
            _nextCar -= dt;
            if (_nextCar <= 0f && _cars.Count < 5) { SpawnCar(); _nextCar = UnityEngine.Random.Range(2.5f, 7f); }
            float H = World.yMax + _data.bounds.y;   // chiều cao văn phòng
            for (int i = _cars.Count - 1; i >= 0; i--)
            {
                var c = _cars[i];
                var p = c.sr.transform.localPosition;
                p.x += c.dir * c.speed * dt;
                c.sr.transform.localPosition = p;
                Light.SetCarLight(c.beam, c.tail);
                if (p.x > World.xMin - 3f && p.x < World.xMax + 3f) continue;
                Light.Forget(c.beam, c.tail);
                Destroy(c.sr.gameObject);
                _cars.RemoveAt(i);
            }
        }

        void SpawnCar()
        {
            float H = World.yMax + _data.bounds.y;
            int dir = UnityEngine.Random.value < 0.5f ? 1 : -1;
            float y = H - (_data.streetY + _data.streetH * (dir > 0 ? 0.86f : 0.40f)) / T;   // đi bên phải đường
            var sp = _sprites[$"car_{UnityEngine.Random.Range(0, 6)}"];
            var sr = Add("car", sp, new Vector2(dir > 0 ? World.xMin - 2f : World.xMax + 2f, y), DepthSort.Order(y));
            sr.flipX = dir < 0;
            var car = new Car { sr = sr, dir = dir, speed = UnityEngine.Random.Range(2.4f, 4.3f) };
            car.beam = Light.AddGlow(sr.transform, new Vector2(dir * 2.4f, 0.45f), new Vector2(2.9f, 1f), new Color(1f, 0.95f, 0.77f));
            car.tail = Light.AddGlow(sr.transform, new Vector2(-dir * 1f, 0.4f), new Vector2(0.5f, 0.5f), new Color(1f, 0.29f, 0.23f));
            _cars.Add(car);
        }
    }
}
