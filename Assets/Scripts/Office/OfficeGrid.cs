using System.Collections.Generic;
using UnityEngine;

namespace MASGame
{
    /// <summary>
    /// Lưới ô (1 ô = 1 unit = 16 px) của một văn phòng. Ô (x, row): x tăng sang phải, row tăng xuống dưới
    /// (giống bố cục ASCII). Gốc thế giới là góc dưới-trái của lưới tại transform.position, nên có thể đặt
    /// nhiều văn phòng cạnh nhau để huấn luyện song song.
    /// </summary>
    public class OfficeGrid : MonoBehaviour
    {
        public int width;
        public int height;
        [SerializeField] bool[] _walkable;
        [SerializeField] ZoneType[] _zones;

        public readonly List<InteractionPoint> points = new List<InteractionPoint>();

        public void Init(int w, int h)
        {
            width = w;
            height = h;
            _walkable = new bool[w * h];
            _zones = new ZoneType[w * h];
            for (int i = 0; i < _zones.Length; i++) _zones[i] = ZoneType.Outside;
        }

        void Awake()
        {
            points.Clear();
            GetComponentsInChildren(true, points);
        }

        public bool InBounds(Vector2Int c) => c.x >= 0 && c.y >= 0 && c.x < width && c.y < height;
        int Idx(Vector2Int c) => c.y * width + c.x;

        public bool IsWalkable(Vector2Int c) => InBounds(c) && _walkable[Idx(c)];
        public void SetWalkable(Vector2Int c, bool v) { if (InBounds(c)) _walkable[Idx(c)] = v; }
        public ZoneType ZoneAt(Vector2Int c) => InBounds(c) ? _zones[Idx(c)] : ZoneType.Outside;
        public void SetZone(Vector2Int c, ZoneType z) { if (InBounds(c)) _zones[Idx(c)] = z; }

        Vector2 Origin => transform.position;

        /// <summary>Tâm ô trong thế giới.</summary>
        public Vector2 CellCenter(Vector2Int c) => Origin + new Vector2(c.x + 0.5f, height - 1 - c.y + 0.5f);

        /// <summary>Đáy (cạnh dưới) của hàng <paramref name="row"/> theo y thế giới.</summary>
        public float RowBottom(int row) => Origin.y + (height - 1 - row);

        public Vector2Int WorldToCell(Vector2 w)
        {
            var l = w - Origin;
            return new Vector2Int(Mathf.FloorToInt(l.x), height - 1 - Mathf.FloorToInt(l.y));
        }

        /// <summary>Điểm trống gần nhất của một loại; đồ người chơi mua thêm (tốt hơn) được chọn trước.</summary>
        public InteractionPoint FindFreePoint(InteractionType type, Vector2 near, int requesterId = -1)
        {
            InteractionPoint best = null;
            float bestD = float.MaxValue;
            foreach (var p in points)
            {
                if (p.type != type || !p.IsFreeFor(requesterId)) continue;
                float d = (p.StandPosition - near).sqrMagnitude;
                bool better = best == null || (p.IsUpgrade != best.IsUpgrade ? p.IsUpgrade : d < bestD);
                if (better) { bestD = d; best = p; }
            }
            return best;
        }

        void OnDrawGizmosSelected()
        {
            if (_walkable == null) return;
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                var c = new Vector2Int(x, y);
                Gizmos.color = IsWalkable(c) ? new Color(0f, 1f, 0f, 0.15f) : new Color(1f, 0f, 0f, 0.25f);
                Gizmos.DrawCube(CellCenter(c), new Vector3(0.95f, 0.95f, 0f));
            }
        }
    }
}
