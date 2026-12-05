using System.Collections.Generic;
using UnityEngine;

namespace MASGame
{
    /// <summary>
    /// Bố cục mặc định của văn phòng "Pixel Studio" (Mục 3 kịch bản), 40 x 27 ô.
    ///
    ///   hàng 0-1   tường ngoài (dày 2 ô để hiện mặt tường phía bắc)
    ///   hàng 2-9   Khu làm việc 1 | Bảng Kanban | Phòng họp | Khu làm việc 2
    ///   hàng 10-11 tường + cửa
    ///   hàng 12-14 Hành lang
    ///   hàng 15-16 tường + cửa
    ///   hàng 17-25 Bếp | Phòng giải trí | Nhà vệ sinh | Sảnh
    ///   hàng 26    tường ngoài
    ///
    /// Toạ độ là (x, row) với row tính từ trên xuống. Đồ đạc đặt theo góc trên-trái của footprint;
    /// đồ gắn tường đặt theo ô trái của đoạn tường và hàng sàn đầu tiên của phòng.
    /// </summary>
    public static class OfficeLayout
    {
        public const int Width = 40;
        public const int Height = 27;

        public struct Room
        {
            public string name;
            public ZoneType zone;
            public RectInt rect;        // x, row, w, h
            public string floor;        // tên sprite trong Floors/
            public string wall;         // kiểu tường (Walls/wall_face_<wall>)
            public string chairVariant, deskVariant;
        }

        public struct Place
        {
            public string sprite;       // tên sprite trong Furniture/
            public int x, row;
            public float dx;            // lệch neo theo x (ví dụ ghế căn giữa bàn 2 ô)
            public Place(string sprite, int x, int row, float dx = 0f) { this.sprite = sprite; this.x = x; this.row = row; this.dx = dx; }
        }

        public struct Point
        {
            public InteractionType type;
            public int x, row;
            public string pose;
            public string seatSprite;   // != null: điểm nằm trên ghế (ngồi), dùng neo ghế + sort giữa đệm và lưng
            public float dx;
            public bool hide;
            public Point(InteractionType type, int x, int row, string pose, string seatSprite = null, float dx = 0f, bool hide = false)
            { this.type = type; this.x = x; this.row = row; this.pose = pose; this.seatSprite = seatSprite; this.dx = dx; this.hide = hide; }
        }

        public static readonly Room[] Rooms =
        {
            new Room { name = "Khu làm việc 1", zone = ZoneType.WorkArea1,   rect = new RectInt(1, 2, 12, 8),  floor = "floor_carpet_theme0", wall = "theme0", deskVariant = "white", chairVariant = "blue" },
            new Room { name = "Bảng Kanban",    zone = ZoneType.KanbanWall,  rect = new RectInt(14, 2, 6, 8),  floor = "floor_carpet_theme3", wall = "theme3" },
            new Room { name = "Phòng họp",      zone = ZoneType.MeetingRoom, rect = new RectInt(21, 2, 8, 8),  floor = "floor_carpet_theme8", wall = "meeting" },
            new Room { name = "Khu làm việc 2", zone = ZoneType.WorkArea2,   rect = new RectInt(30, 2, 9, 8),  floor = "floor_carpet_theme2", wall = "theme2", deskVariant = "wood", chairVariant = "green" },
            new Room { name = "Hành lang",      zone = ZoneType.Hallway,     rect = new RectInt(1, 12, 38, 3), floor = "floor_concrete",      wall = "theme6" },
            new Room { name = "Bếp",            zone = ZoneType.Kitchen,     rect = new RectInt(1, 17, 10, 9), floor = "floor_tile_check",    wall = "kitchen" },
            new Room { name = "Phòng giải trí", zone = ZoneType.Recreation,  rect = new RectInt(12, 17, 13, 9), floor = "floor_wood",         wall = "lounge" },
            new Room { name = "Nhà vệ sinh",    zone = ZoneType.Bathroom,    rect = new RectInt(26, 17, 5, 9), floor = "floor_tile_white",    wall = "bathroom" },
            new Room { name = "Sảnh",           zone = ZoneType.Lobby,       rect = new RectInt(32, 17, 7, 9), floor = "floor_marble",        wall = "lobby" },
        };

        /// <summary>Ô cửa (sàn hành lang) xuyên qua tường dày 2 ô.</summary>
        public static readonly RectInt[] Doors =
        {
            new RectInt(6, 10, 2, 2), new RectInt(16, 10, 2, 2), new RectInt(24, 10, 2, 2), new RectInt(34, 10, 2, 2),
            new RectInt(9, 15, 2, 2), new RectInt(18, 15, 2, 2), new RectInt(28, 15, 1, 2), new RectInt(35, 15, 2, 2),
        };

        /// <summary>Đồ người chơi mua thêm (Mục 4.3): ẩn cho tới khi mua.</summary>
        public class Slot
        {
            public string name;
            public int price;
            public string effect;
            public float energyBoost = 1f, stressBoost = 1f, socialBoost = 1f;
            public readonly List<Place> furniture = new List<Place>();
            public readonly List<Point> points = new List<Point>();
        }

        public static readonly List<Slot> Slots = new List<Slot>();
        public static readonly List<Place> Furniture = new List<Place>();
        public static readonly List<Place> WallItems = new List<Place>();
        public static readonly List<Place> Rugs = new List<Place>();
        public static readonly List<Point> Points = new List<Point>();

        static OfficeLayout()
        {
            // ---------------- Khu làm việc 1 và 2: 2 dãy bàn, ghế ở phía nam (ngồi quay lưng về camera, gõ phím)
            int seed = 0;
            void DeskRow(int[] xs, int row, string desk, string chair)
            {
                foreach (var x in xs)
                {
                    Furniture.Add(new Place($"desk_{desk}_v{seed++ % 6}", x, row));
                    Furniture.Add(new Place($"office_chair_{chair}", x, row + 1, 0.5f));
                    Points.Add(new Point(InteractionType.Desk, x, row + 1, "type_up", $"office_chair_{chair}", 0.5f));
                }
            }
            DeskRow(new[] { 2, 5, 8 }, 4, "white", "blue");
            DeskRow(new[] { 2, 5, 8 }, 7, "white", "blue");
            DeskRow(new[] { 31, 34 }, 4, "wood", "green");
            DeskRow(new[] { 31, 34 }, 7, "wood", "green");

            Furniture.Add(new Place("bookshelf_v0", 10, 2));
            Furniture.Add(new Place("plant_tall_monstera_v0", 12, 2));
            Furniture.Add(new Place("printer", 12, 9));
            WallItems.Add(new Place("window", 2, 2));
            WallItems.Add(new Place("clock", 5, 2));
            WallItems.Add(new Place("window", 6, 2));
            WallItems.Add(new Place("poster_code", 8, 2));

            Furniture.Add(new Place("binder_shelf_v1", 38, 2));
            Furniture.Add(new Place("plant_tall_ficus_v1", 37, 9));
            WallItems.Add(new Place("window", 31, 2));
            WallItems.Add(new Place("window", 35, 2));
            WallItems.Add(new Place("poster_rocket", 33, 2));

            // ---------------- Bảng Kanban: whiteboard 3 ô trên tường bắc, 3 chỗ đứng trước bảng
            WallItems.Add(new Place("whiteboard", 15, 2));
            for (int x = 15; x <= 17; x++) Points.Add(new Point(InteractionType.Kanban, x, 3, "stand_up"));
            Furniture.Add(new Place("plant_tall_palm_v0", 19, 2));
            Furniture.Add(new Place("plant_small_flower_v0", 14, 9));
            WallItems.Add(new Place("clock", 18, 2));

            // ---------------- Phòng họp: bàn 3x2, 4 ghế đẩu hai bên
            Furniture.Add(new Place("meeting_table_v0", 23, 5));
            foreach (var r in new[] { 5, 6 })
            {
                Furniture.Add(new Place("stool", 22, r));
                Furniture.Add(new Place("stool", 26, r));
                Points.Add(new Point(InteractionType.MeetingSeat, 22, r, "sit_right", "stool"));
                Points.Add(new Point(InteractionType.MeetingSeat, 26, r, "sit_left", "stool"));
            }
            WallItems.Add(new Place("tv", 23, 2));
            WallItems.Add(new Place("whiteboard", 25, 2));
            Furniture.Add(new Place("plant_tall_bonsai_v2", 21, 2));
            Furniture.Add(new Place("plant_small_fern_v1", 28, 9));

            // ---------------- Hành lang
            Furniture.Add(new Place("plant_tall_palm_v1", 1, 12));
            Furniture.Add(new Place("plant_tall_monstera_v1", 38, 12));
            Furniture.Add(new Place("water_cooler", 12, 12));
            Points.Add(new Point(InteractionType.WaterCooler, 12, 13, "use_up"));
            WallItems.Add(new Place("poster_ship_it", 10, 12));
            WallItems.Add(new Place("painting_v0", 20, 12));
            WallItems.Add(new Place("poster_bug", 28, 12));
            WallItems.Add(new Place("painting_v1", 30, 12));
            foreach (var x in new[] { 4, 15, 22, 31 }) Points.Add(new Point(InteractionType.Wander, x, 13, "talk_down"));

            // ---------------- Bếp: quầy dọc tường bắc, 2 máy cà phê, 2 bàn cà phê
            Furniture.Add(new Place("counter_drawers", 1, 17));
            Furniture.Add(new Place("counter_sink", 2, 17));
            Furniture.Add(new Place("coffee_machine_s0", 3, 17));
            Furniture.Add(new Place("coffee_machine_s0", 4, 17));
            Furniture.Add(new Place("microwave", 5, 17));
            Furniture.Add(new Place("counter_plain", 6, 17));
            Furniture.Add(new Place("fridge", 7, 17));
            Furniture.Add(new Place("vending_machine", 8, 17));
            Points.Add(new Point(InteractionType.Coffee, 3, 18, "use_up"));
            Points.Add(new Point(InteractionType.Coffee, 4, 18, "use_up"));
            foreach (var tx in new[] { 3, 7 })
            {
                Furniture.Add(new Place("cafe_table", tx, 21));
                Furniture.Add(new Place("cafe_chair_right", tx - 1, 21));
                Furniture.Add(new Place("cafe_chair_left", tx + 1, 21));
                Points.Add(new Point(InteractionType.KitchenSeat, tx - 1, 21, "sit_right", "cafe_chair_right"));
                Points.Add(new Point(InteractionType.KitchenSeat, tx + 1, 21, "sit_left", "cafe_chair_left"));
            }
            Furniture.Add(new Place("plant_small_succulent_v2", 10, 25));
            Furniture.Add(new Place("trash_bin", 1, 25));

            // ---------------- Phòng giải trí: TV + sofa, bóng bàn, arcade, ghế lười
            WallItems.Add(new Place("tv", 15, 17));
            Rugs.Add(new Place("rug_blue_5x3", 13, 19));
            Furniture.Add(new Place("coffee_table_v0", 15, 19));
            Furniture.Add(new Place("sofa_up", 14, 21));
            for (int x = 14; x <= 16; x++) Points.Add(new Point(InteractionType.Sofa, x, 21, "sit_up", "sofa_up"));
            Furniture.Add(new Place("pingpong_table", 19, 21));
            Points.Add(new Point(InteractionType.PingPong, 18, 21, "play_right"));
            Points.Add(new Point(InteractionType.PingPong, 22, 21, "play_left"));
            Furniture.Add(new Place("arcade", 22, 17));
            Furniture.Add(new Place("arcade", 23, 17));
            Points.Add(new Point(InteractionType.Arcade, 22, 18, "game_up"));
            Points.Add(new Point(InteractionType.Arcade, 23, 18, "game_up"));
            Furniture.Add(new Place("beanbag_red", 13, 24));
            Furniture.Add(new Place("beanbag_yellow", 15, 24));
            Points.Add(new Point(InteractionType.Beanbag, 13, 24, "phone_seated_down", "beanbag_red"));
            Points.Add(new Point(InteractionType.Beanbag, 15, 24, "phone_seated_down", "beanbag_yellow"));
            Furniture.Add(new Place("plant_tall_monstera_v2", 12, 17));
            Furniture.Add(new Place("floor_lamp", 24, 25));

            // ---------------- Nhà vệ sinh: 2 buồng
            Furniture.Add(new Place("toilet_stall_s0", 26, 17));
            Furniture.Add(new Place("toilet_stall_s0", 29, 17));
            Points.Add(new Point(InteractionType.Toilet, 26, 19, "stand_up", hide: true));
            Points.Add(new Point(InteractionType.Toilet, 30, 19, "stand_up", hide: true));
            Furniture.Add(new Place("plant_small_fern_v0", 30, 25));

            // ---------------- Sảnh: quầy lễ tân, ghế chờ
            Furniture.Add(new Place("reception_desk", 34, 20));
            Furniture.Add(new Place("bench", 33, 24));
            Furniture.Add(new Place("plant_tall_palm_v2", 32, 17));
            Furniture.Add(new Place("plant_tall_ficus_v0", 38, 17));
            Points.Add(new Point(InteractionType.Reception, 35, 19, "stand_down"));
            WallItems.Add(new Place("window", 33, 17));
            WallItems.Add(new Place("clock", 38, 17));

            // ---------------- Phòng họp: thêm 4 chỗ đứng để đủ 8 người khi gọi họp
            Points.Add(new Point(InteractionType.MeetingSeat, 24, 7, "stand_up"));
            Points.Add(new Point(InteractionType.MeetingSeat, 24, 4, "stand_down"));
            Points.Add(new Point(InteractionType.MeetingSeat, 21, 5, "stand_right"));
            Points.Add(new Point(InteractionType.MeetingSeat, 27, 6, "stand_left"));

            // ---------------- Đồ có thể mua (giá đặt cao để phải chọn món nào trước)
            var coffee = new Slot { name = "Máy cà phê mới", price = 2500, effect = "hồi năng lượng nhanh hơn 30%", energyBoost = 1.3f };
            coffee.furniture.Add(new Place("coffee_machine_s1", 19, 12));
            coffee.points.Add(new Point(InteractionType.Coffee, 19, 13, "use_up"));
            Slots.Add(coffee);

            var sofa = new Slot { name = "Sofa mới", price = 2000, effect = "nghỉ ở đó giảm stress nhanh hơn 30%", stressBoost = 1.3f };
            sofa.furniture.Add(new Place("sofa_down", 19, 24));
            for (int x = 19; x <= 21; x++) sofa.points.Add(new Point(InteractionType.Sofa, x, 24, "sit_down", "sofa_down"));
            Slots.Add(sofa);

            var arcade = new Slot { name = "Máy arcade mới", price = 3000, effect = "giảm stress, nhu cầu giao lưu nhanh hơn 30%", stressBoost = 1.3f, socialBoost = 1.3f };
            arcade.furniture.Add(new Place("arcade", 21, 17));
            arcade.points.Add(new Point(InteractionType.Arcade, 21, 18, "game_up"));
            Slots.Add(arcade);
        }
    }
}
