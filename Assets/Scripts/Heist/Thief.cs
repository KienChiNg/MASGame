using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MASGame.Heist
{
    /// <summary>Kẻ đột nhập: người chơi điều khiển bằng bàn phím, hoặc <see cref="ThiefBot"/> (huấn luyện, thử nghiệm, tự chơi).</summary>
    public class Thief : MonoBehaviour
    {
        public const float WalkSpeed = 3f, RunSpeed = 4.2f, NoiseRadius = 4.5f;

        public HeistEnv env;
        public SpriteAnimator2D anim;
        public Mover mover;
        public ThiefBot bot;
        public bool human;
        public bool running;
        public int carried;

        string _dir = "up";
        float _noiseT;
        Vector2 _vel;

        public Vector2 Pos => transform.position;
        public Vector2 Velocity => _vel;

        public void ResetFor(Vector2Int cell)
        {
            mover.Stop();
            transform.position = env.grid.CellCenter(cell);
            carried = 0;
            running = false;
            _noiseT = 0f;
            _dir = "up";
            bot?.Reset();
        }

        public void Tick(float dt)
        {
            if (human)
            {
                Vector2 input = ReadInput(out running);
                _vel = MoveFree(input * (running ? RunSpeed : WalkSpeed), dt);
            }
            else
            {
                bot.Tick();
                running = bot.Running;
                mover.Step(dt, running ? RunSpeed : WalkSpeed);
                _vel = mover.Velocity;
            }
            if (running && _vel.sqrMagnitude > 0.5f)
            {
                _noiseT -= dt;
                if (_noiseT <= 0f) { env.MakeNoise(Pos, NoiseRadius); _noiseT = 0.7f; }
            }
            if (env.visual) HeistGeo.Animate(anim, _vel, ref _dir, running);
        }

        static Vector2 ReadInput(out bool run)
        {
            run = false;
            var k = Keyboard.current;
            if (k == null) return Vector2.zero;
            Vector2 v = Vector2.zero;
            if (k.aKey.isPressed || k.leftArrowKey.isPressed) v.x -= 1;
            if (k.dKey.isPressed || k.rightArrowKey.isPressed) v.x += 1;
            if (k.wKey.isPressed || k.upArrowKey.isPressed) v.y += 1;
            if (k.sKey.isPressed || k.downArrowKey.isPressed) v.y -= 1;
            run = k.leftShiftKey.isPressed || k.rightShiftKey.isPressed;
            return v.sqrMagnitude > 1f ? v.normalized : v;
        }

        /// <summary>Đi tự do có va chạm với tường và đồ đạc, trượt dọc theo vật cản.</summary>
        Vector2 MoveFree(Vector2 vel, float dt)
        {
            Vector2 p = Pos, start = p;
            var g = env.grid;
            var px = p + new Vector2(vel.x * dt, 0f);
            if (HeistGeo.Free(g, px)) p = px;
            var py = p + new Vector2(0f, vel.y * dt);
            if (HeistGeo.Free(g, py)) p = py;
            transform.position = new Vector3(p.x, p.y, transform.position.z);
            return (p - start) / Mathf.Max(dt, 1e-5f);
        }
    }

    /// <summary>
    /// Kẻ đột nhập tự động: đi lấy tài liệu gần nhất, né khi đường phía trước nằm trong tầm nhìn bảo vệ,
    /// bị phát hiện thì chạy xa bảo vệ, đủ 3 tài liệu thì ra lối thoát gần nhất. Đóng vai người chơi khi huấn luyện và thử nghiệm.
    /// </summary>
    public class ThiefBot
    {
        enum S { Go, Hide, Flee, Wait }

        readonly HeistEnv _env;
        readonly Thief _me;
        S _s;
        float _until, _replan, _recheck;
        readonly Queue<Vector2Int> _q = new Queue<Vector2Int>();
        readonly Dictionary<Vector2Int, int> _seen = new Dictionary<Vector2Int, int>();

        public bool Running => _s == S.Flee;
        public string State => _s.ToString();

        public ThiefBot(HeistEnv env, Thief me) { _env = env; _me = me; }

        public void Reset() { _s = S.Go; _until = _replan = 0f; _lastCarried = 0; _progressT = 0f; }

        float T => _env.T;
        System.Random Rng => _env.rng;

        int _lastCarried;
        float _progressT;

        /// <summary>Kẹt quá lâu không lấy thêm được gì thì liều hơn, như người chơi thật.</summary>
        bool Bold => T - _progressT > 25f;

        public void Tick()
        {
            if (_me.carried != _lastCarried) { _lastCarried = _me.carried; _progressT = T; }
            if (_env.ThiefHunted)
            {
                if (_s != S.Flee || T > _replan || !_me.mover.Moving) { Flee(); _s = S.Flee; _replan = T + 1.5f; }
                return;
            }
            if (_s == S.Flee) { HideNow(); return; }   // vừa cắt đuôi: nấp một lúc
            if (_s == S.Hide || _s == S.Wait)
            {
                if (T < _until)
                {
                    if (_s == S.Hide && T > _recheck && Close(_me.Pos, 6f)) { float u = _until; HideNow(); _until = Mathf.Max(u, _until); }
                    return;
                }
                _s = S.Go;
                _me.mover.Stop();
            }

            if (_me.mover.Moving && _me.mover.Velocity.sqrMagnitude > 0.01f)
            {
                var ahead = _me.Pos + _me.mover.Velocity.normalized * 2.5f;
                bool danger = Bold ? _env.Watched(_me.Pos, 0f) : _env.Watched(ahead, 1.5f) || _env.Watched(_me.Pos, 1.5f) || Close(_me.Pos, 4.5f);
                if (danger) { HideNow(); return; }
            }
            if (!_me.mover.Moving || T > _replan)
            {
                _me.mover.GoTo(Goal());
                _replan = T + 3f;
                if (Rng.NextDouble() < 0.04) { _s = S.Wait; _until = T + 0.5f + (float)Rng.NextDouble() * 1.5f; _me.mover.Stop(); }
            }
        }

        Vector2Int Goal()
        {
            Vector2Int best = _env.exits[0];
            float bestD = float.MaxValue;
            if (_me.carried < HeistEnv.DocsNeeded)
            {
                foreach (var d in _env.docs)
                {
                    if (d.taken) continue;
                    float dist = (d.pos - _me.Pos).sqrMagnitude;
                    if (dist < bestD) { bestD = dist; best = d.cell; }
                }
                return best;
            }
            foreach (var e in _env.exits)
            {
                float dist = (_env.grid.CellCenter(e) - _me.Pos).sqrMagnitude;
                if (dist < bestD) { bestD = dist; best = e; }
            }
            return best;
        }

        /// <summary>Tìm ô gần nhất (theo BFS) không bị bảo vệ nào nhìn thấy rồi nấp ở đó một lúc.</summary>
        void HideNow()
        {
            var g = _env.grid;
            var start = HeistGeo.NearestWalkable(g, _me.mover.Cell);
            _q.Clear();
            _seen.Clear();
            _q.Enqueue(start);
            _seen[start] = 0;
            Vector2Int? pick = null;
            float bestS = float.MinValue;
            while (_q.Count > 0)
            {
                var c = _q.Dequeue();
                int d = _seen[c];
                if (d >= 2)
                {
                    var cp = g.CellCenter(c);
                    float s = NearestGuard(cp) - (_env.Watched(cp, 2f) ? 100f : 0f) - (Close(cp, 5f) ? 20f : 0f) - 0.15f * d;
                    if (s > bestS) { bestS = s; pick = c; }
                }
                if (d >= 12) continue;
                foreach (var n in new[] { c + Vector2Int.right, c + Vector2Int.left, c + Vector2Int.up, c + Vector2Int.down })
                {
                    if (!g.IsWalkable(n) || _seen.ContainsKey(n)) continue;
                    _seen[n] = d + 1;
                    _q.Enqueue(n);
                }
            }
            if (pick is Vector2Int p) _me.mover.GoTo(p);
            else _me.mover.Stop();
            _s = S.Hide;
            _until = T + 1.5f + (float)Rng.NextDouble() * 1.5f;
            _recheck = T + 0.75f;
        }

        float NearestGuard(Vector2 p)
        {
            float m = float.MaxValue;
            foreach (var gd in _env.guards) m = Mathf.Min(m, (gd.Pos - p).magnitude);
            return m;
        }

        /// <summary>Có bảo vệ ở gần trong tầm mắt (hướng nào cũng tính): người chơi thật nhìn thấy cả bản đồ nên cũng né được.</summary>
        bool Close(Vector2 p, float r)
        {
            foreach (var gd in _env.guards)
                if ((gd.Pos - p).magnitude < r && HeistGeo.LineOfSight(_env.grid, gd.Pos, p)) return true;
            return false;
        }

        /// <summary>Chạy tới ô xa các bảo vệ nhất trong vài ô ngẫu nhiên; đủ tài liệu thì ưu tiên lối thoát.</summary>
        void Flee()
        {
            Vector2Int best = _me.mover.Cell;
            float bestS = float.MinValue;
            for (int i = 0; i < 16; i++)
            {
                var c = _env.RandomCellIn(Rng.Next(HeistGeo.RoomCount));
                float s = Score(_env.grid.CellCenter(c));
                if (s > bestS) { bestS = s; best = c; }
            }
            if (_me.carried >= HeistEnv.DocsNeeded)
                foreach (var e in _env.exits)
                {
                    float s = Score(_env.grid.CellCenter(e)) + 6f;
                    if (s > bestS) { bestS = s; best = e; }
                }
            _me.mover.GoTo(best);
        }

        float Score(Vector2 p)
        {
            float minG = float.MaxValue;
            foreach (var g in _env.guards)
            {
                float dg = (g.Pos - p).magnitude;
                // Đích nằm phía sau bảo vệ (phải chạy ngang qua) thì bị trừ điểm.
                if (Vector2.Dot(g.Pos - _me.Pos, p - _me.Pos) > 0f && (g.Pos - _me.Pos).magnitude < (p - _me.Pos).magnitude) dg *= 0.3f;
                minG = Mathf.Min(minG, dg);
            }
            return minG - 0.15f * (p - _me.Pos).magnitude;
        }
    }
}
