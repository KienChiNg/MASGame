using System.Collections.Generic;
using UnityEngine;

namespace MASGame.Heist
{
    public enum HeistMode { Play, Train, Experiment }

    /// <summary>Ba cấu hình bảo vệ để so sánh, giống ba cấu hình của game văn phòng.</summary>
    public enum GuardBrain { FSM = 1, NoComm = 2, Full = 3 }

    public enum HeistOutcome { None, Caught, Escaped, TimeUp }

    /// <summary>Bảng chung (blackboard) của đội bảo vệ: "bộ đàm". Chỉ cấu hình MAS đầy đủ dùng.</summary>
    public class HeistBlackboard
    {
        public Vector2 pos;
        public float t = -999f;
        public int reporter = -1;
        public readonly float[] roomT = new float[HeistGeo.RoomCount];

        public void Clear()
        {
            t = -999f;
            reporter = -1;
            for (int i = 0; i < roomT.Length; i++) roomT[i] = 0f;
        }

        public void Report(Vector2 p, float time, int guard)
        {
            if (time < t) return;
            pos = p;
            t = time;
            reporter = guard;
        }
    }

    /// <summary>Hình học trên lưới văn phòng: tầm nhìn, ô gần nhất, chỉ số phòng.</summary>
    public static class HeistGeo
    {
        public static readonly int RoomCount = OfficeLayout.Rooms.Length;   // 9

        public static int RoomOf(ZoneType z)
        {
            for (int i = 0; i < OfficeLayout.Rooms.Length; i++) if (OfficeLayout.Rooms[i].zone == z) return i;
            return -1;
        }

        /// <summary>Đường nhìn giữa hai điểm thế giới: bị chặn bởi tường và đồ đạc (ô không đi được).</summary>
        public static bool LineOfSight(OfficeGrid g, Vector2 a, Vector2 b)
        {
            Vector2 d = b - a;
            int steps = Mathf.CeilToInt(d.magnitude / 0.25f);
            for (int i = 1; i < steps; i++)
                if (!g.IsWalkable(g.WorldToCell(a + d * (i / (float)steps)))) return false;
            return true;
        }

        public static Vector2Int NearestWalkable(OfficeGrid g, Vector2Int c)
        {
            if (g.IsWalkable(c)) return c;
            for (int r = 1; r < 6; r++)
            for (int dy = -r; dy <= r; dy++)
            for (int dx = -r; dx <= r; dx++)
            {
                var n = new Vector2Int(c.x + dx, c.y + dy);
                if (g.IsWalkable(n)) return n;
            }
            return c;
        }

        /// <summary>Ô trống của nhân vật hình tròn bán kính 0,3 ô.</summary>
        public static bool Free(OfficeGrid g, Vector2 p)
        {
            const float r = 0.3f;
            return g.IsWalkable(g.WorldToCell(p + new Vector2(-r, -r))) && g.IsWalkable(g.WorldToCell(p + new Vector2(r, -r))) &&
                   g.IsWalkable(g.WorldToCell(p + new Vector2(-r, r))) && g.IsWalkable(g.WorldToCell(p + new Vector2(r, r)));
        }

        public static string Dir(Vector2 v) => Mathf.Abs(v.x) > Mathf.Abs(v.y) ? (v.x > 0 ? "right" : "left") : (v.y > 0 ? "up" : "down");

        public static void Animate(SpriteAnimator2D anim, Vector2 vel, ref string dir, bool run, Vector2? look = null)
        {
            if (anim == null) return;
            if (vel.sqrMagnitude > 0.05f)
            {
                dir = Dir(vel);
                anim.Play((run ? "run_" : "walk_") + dir);
            }
            else
            {
                if (look is Vector2 l && l.sqrMagnitude > 0.01f) dir = Dir(l);
                anim.Play("stand_" + dir);
            }
        }
    }

    /// <summary>Đi theo đường A* từng ô với tốc độ cho trước (bước bằng tay, không dùng Update).</summary>
    public class Mover
    {
        readonly OfficeGrid _grid;
        readonly Transform _t;
        readonly List<Vector2Int> _path = new List<Vector2Int>();
        int _next;
        Vector2 _final;

        public bool Moving { get; private set; }
        public Vector2 Velocity { get; private set; }
        public Vector2Int Goal { get; private set; }

        public Mover(OfficeGrid grid, Transform t) { _grid = grid; _t = t; }

        public Vector2Int Cell => _grid.WorldToCell(_t.position);

        public bool GoTo(Vector2Int cell)
        {
            cell = HeistGeo.NearestWalkable(_grid, cell);
            var start = HeistGeo.NearestWalkable(_grid, Cell);
            if (!GridPathfinder.FindPath(_grid, start, cell, _path)) { Stop(); return false; }
            _next = _path.Count > 1 ? 1 : 0;
            _final = _grid.CellCenter(cell);
            Goal = cell;
            Moving = true;
            return true;
        }

        public void Stop()
        {
            Moving = false;
            _path.Clear();
            Velocity = Vector2.zero;
        }

        /// <summary>Đi một bước; trả về true nếu vừa tới đích.</summary>
        public bool Step(float dt, float speed)
        {
            if (!Moving) { Velocity = Vector2.zero; return false; }
            Vector2 pos = _t.position, start = pos;
            float budget = speed * dt;
            while (budget > 1e-5f && Moving)
            {
                Vector2 target = _next < _path.Count - 1 ? _grid.CellCenter(_path[_next]) : _final;
                Vector2 d = target - pos;
                float m = d.magnitude;
                if (m <= budget)
                {
                    pos = target;
                    budget -= m;
                    if (_next < _path.Count - 1) _next++;
                    else Moving = false;
                }
                else
                {
                    pos += d / m * budget;
                    budget = 0f;
                }
            }
            _t.position = new Vector3(pos.x, pos.y, _t.position.z);
            Velocity = (pos - start) / Mathf.Max(dt, 1e-5f);
            return !Moving;
        }
    }
}
