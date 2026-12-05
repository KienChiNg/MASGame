using System.Collections.Generic;
using UnityEngine;

namespace MASGame
{
    /// <summary>
    /// A* trên lưới ô của <see cref="OfficeGrid"/> (giải thuật cổ điển của đề án, Mục 2.2):
    /// 8 hướng, không cắt góc tường, heuristic octile, open set là binary heap.
    /// </summary>
    public static class GridPathfinder
    {
        const float Diag = 1.41421356f;
        static readonly Vector2Int[] Dirs =
        {
            new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1),
            new Vector2Int(1, 1), new Vector2Int(1, -1), new Vector2Int(-1, 1), new Vector2Int(-1, -1),
        };

        // Bộ đệm dùng lại giữa các lần gọi (không cấp phát mỗi lần tìm đường).
        static float[] s_g;
        static int[] s_parent;
        static int[] s_stamp;
        static bool[] s_closed;
        static int s_run;
        static readonly List<(float f, int idx)> s_heap = new List<(float, int)>();

        /// <summary>Số ô đã mở rộng ở lần tìm gần nhất (để đo hiệu năng, Mục 9.3).</summary>
        public static int LastExpanded { get; private set; }

        public static bool FindPath(OfficeGrid grid, Vector2Int start, Vector2Int goal, List<Vector2Int> path)
        {
            path.Clear();
            LastExpanded = 0;
            if (!grid.InBounds(start) || !grid.IsWalkable(goal)) return false;
            if (start == goal) { path.Add(goal); return true; }

            int w = grid.width, n = grid.width * grid.height;
            if (s_g == null || s_g.Length < n)
            {
                s_g = new float[n]; s_parent = new int[n]; s_stamp = new int[n]; s_closed = new bool[n];
            }
            s_run++;
            s_heap.Clear();

            int si = start.y * w + start.x, gi = goal.y * w + goal.x;
            Touch(si);
            s_g[si] = 0f;
            s_parent[si] = -1;
            Push(H(start, goal), si);

            while (s_heap.Count > 0)
            {
                int cur = Pop();
                if (s_closed[cur]) continue;
                s_closed[cur] = true;
                LastExpanded++;
                if (cur == gi) break;

                var c = new Vector2Int(cur % w, cur / w);
                for (int d = 0; d < Dirs.Length; d++)
                {
                    var nb = c + Dirs[d];
                    if (!grid.IsWalkable(nb)) continue;
                    bool diag = d >= 4;
                    // Không cắt góc: cả hai ô kề cạnh phải đi được.
                    if (diag && (!grid.IsWalkable(new Vector2Int(nb.x, c.y)) || !grid.IsWalkable(new Vector2Int(c.x, nb.y)))) continue;

                    int ni = nb.y * w + nb.x;
                    Touch(ni);
                    if (s_closed[ni]) continue;
                    float g = s_g[cur] + (diag ? Diag : 1f);
                    if (g >= s_g[ni]) continue;
                    s_g[ni] = g;
                    s_parent[ni] = cur;
                    Push(g + H(nb, goal), ni);
                }
            }

            if (s_stamp[gi] != s_run || !s_closed[gi]) return false;
            for (int i = gi; i >= 0; i = s_parent[i]) path.Add(new Vector2Int(i % w, i / w));
            path.Reverse();
            return true;
        }

        static void Touch(int i)
        {
            if (s_stamp[i] == s_run) return;
            s_stamp[i] = s_run;
            s_g[i] = float.MaxValue;
            s_closed[i] = false;
            s_parent[i] = -1;
        }

        static float H(Vector2Int a, Vector2Int b)
        {
            int dx = Mathf.Abs(a.x - b.x), dy = Mathf.Abs(a.y - b.y);
            return (dx + dy) + (Diag - 2f) * Mathf.Min(dx, dy);
        }

        static void Push(float f, int idx)
        {
            s_heap.Add((f, idx));
            int i = s_heap.Count - 1;
            while (i > 0)
            {
                int p = (i - 1) >> 1;
                if (s_heap[p].f <= s_heap[i].f) break;
                (s_heap[p], s_heap[i]) = (s_heap[i], s_heap[p]);
                i = p;
            }
        }

        static int Pop()
        {
            int top = s_heap[0].idx;
            int last = s_heap.Count - 1;
            s_heap[0] = s_heap[last];
            s_heap.RemoveAt(last);
            int i = 0;
            while (true)
            {
                int l = 2 * i + 1, r = l + 1, m = i;
                if (l < s_heap.Count && s_heap[l].f < s_heap[m].f) m = l;
                if (r < s_heap.Count && s_heap[r].f < s_heap[m].f) m = r;
                if (m == i) break;
                (s_heap[m], s_heap[i]) = (s_heap[i], s_heap[m]);
                i = m;
            }
            return top;
        }
    }
}
