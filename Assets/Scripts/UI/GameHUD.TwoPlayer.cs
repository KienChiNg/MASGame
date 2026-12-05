using UnityEngine;
using UnityEngine.UI;

namespace MASGame
{
    /// <summary>Hai cột phòng ban và bảng việc chung của chế độ 2 người chơi (đang tạm ẩn khỏi menu, xem MainMenu.ShowTwoPlayer).</summary>
    public partial class GameHUD
    {
        void BuildTwoPlayerPanels(Transform root)
        {
            for (int d = 0; d < 2; d++)
            {
                int dept = d;
                bool left = d == 0;
                var col = UIFactory.Card(root, $"Dept{d}", new Vector2(left ? 0 : 1, 0), new Vector2(left ? 0 : 1, 1),
                    new Vector2(left ? Gap : -400 - Gap, 174), new Vector2(left ? 400 + Gap : -Gap, -TopH - Gap));
                UIFactory.VList(col.transform, 4, 8);
                var color = dept == 0 ? UIFactory.Accent : UIFactory.AccentOrange;
                _deptHeader[d] = UIFactory.RowText(col.transform, "", 60, color, 20);
                var keys = dept == 0 ? "Q / W / E" : "I / O / P";
                UIFactory.RowText(col.transform, $"<size=13>Phím {keys}: họp phòng · khen người mệt nhất · cho mượn</size>", 28, UIFactory.Soft);
                var btns = UIFactory.Rect(col.transform, "Btns", Vector2.zero, Vector2.one);
                UIFactory.Size(btns, -1, 44).flexibleHeight = 0;   // không giãn theo cột
                UIFactory.HList(btns, 6, 0);
                UIFactory.Size(UIFactory.Button(btns, "Họp phòng", () => env.CallMeeting(dept), color, 16), 120);
                UIFactory.Size(UIFactory.Button(btns, "Khen", () => PraiseTired(dept), color, 16), 90);
                UIFactory.Size(UIFactory.Button(btns, "Cho mượn", () => env.Lend(dept), color, 16), 120);
                for (int i = 0; i < env.employees.Count; i++) AddStaffRow(col.transform, dept);
            }
            // Bảng việc chung ở giữa, phía trên bảng điều hành
            var mid = UIFactory.Card(root, "Kanban", Vector2.zero, new Vector2(1, 0), new Vector2(424, 174), new Vector2(-424, 174 + 150));
            var grid = mid.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(348, 32);
            grid.spacing = new Vector2(6, 4);
            grid.padding = new RectOffset(8, 8, 8, 8);
            for (int i = 0; i < 12; i++) AddTicketRow(mid.transform);
        }
    }
}
