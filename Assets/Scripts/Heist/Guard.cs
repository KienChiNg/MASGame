using System.Collections.Generic;
using UnityEngine;

namespace MASGame.Heist
{
    /// <summary>
    /// Bảo vệ: tầng "đi như thế nào" (A*, tầm nhìn, nghe tiếng động). Tầng "làm gì" là một trong ba bộ não:
    /// FSM (<see cref="Decide"/>), hoặc <see cref="GuardAgent"/> học bằng MA-POCA, có hoặc không có bộ đàm (bảng chung).
    ///
    /// Hành động cấp cao (12): 0–8 tuần tra phòng k, 9 tới vị trí kẻ lạ được biết gần nhất, 10–11 canh lối ra 1 hoặc 2.
    /// </summary>
    public class Guard : MonoBehaviour
    {
        public const int Actions = 12, ActChase = 9, ActExit0 = 10;
        public const float Range = 6.5f, HalfFov = 50f, PatrolSpeed = 2.5f, ChaseSpeed = 3.4f, CatchDist = 0.7f;
        public const float MemorySeconds = 20f;

        public int id;
        public HeistEnv env;
        public Mover mover;
        public SpriteAnimator2D anim;
        public GuardAgent agent;
        public SpriteRenderer mark;
        public VisionCone cone;

        public Vector2 facing = Vector2.down;
        public float meter;
        public bool sees;
        public float seenT = -999f, heardT = -999f;
        public Vector2 seenPos, heardPos;
        public int action = -1;
        public readonly float[] visitT = new float[HeistGeo.RoomCount];

        int _room = -1;
        float _holdUntil, _replanAt, _scanBase;
        bool _arrived;
        string _dir = "down";
        readonly List<int> _route = new List<int>();
        int _routeIdx;

        public Vector2 Pos => transform.position;
        float T => env.T;
        public int Room => HeistGeo.RoomOf(env.grid.ZoneAt(mover.Cell));

        public void ResetFor(Vector2Int cell, System.Random rng)
        {
            mover.Stop();
            transform.position = env.grid.CellCenter(cell);
            facing = Vector2.down;
            meter = 0f;
            sees = false;
            seenT = heardT = -999f;
            action = -1;
            _room = -1;
            _lastDecT = -99f;
            _lastInfoT = -999f;
            _holdUntil = _replanAt = 0f;
            _arrived = false;
            for (int i = 0; i < visitT.Length; i++) visitT[i] = 0f;
            _route.Clear();
            for (int i = 0; i < HeistGeo.RoomCount; i++) _route.Add(i);
            for (int i = _route.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); (_route[i], _route[j]) = (_route[j], _route[i]); }
            _routeIdx = 0;
        }

        // ------------------------------------------------------------------ thông tin

        /// <summary>Vị trí kẻ lạ được biết gần nhất: tự thấy, tự nghe, hoặc (có bộ đàm) đồng đội báo.</summary>
        public bool Known(out Vector2 p, out float age, bool useBoard)
        {
            float t = -999f;
            p = default;
            if (seenT > t) { t = seenT; p = seenPos; }
            if (heardT > t) { t = heardT; p = heardPos; }
            if (useBoard && env.board.t > t) { t = env.board.t; p = env.board.pos; }
            age = T - t;
            return age < MemorySeconds;
        }

        public float Staleness(int room, bool useBoard) => Mathf.Clamp01((T - (useBoard ? Mathf.Max(visitT[room], env.board.roomT[room]) : visitT[room])) / 60f);

        // ------------------------------------------------------------------ bộ não FSM (truyền thống, không liên lạc)

        public int Decide()
        {
            if (Known(out _, out float age, false) && age < 8f) return ActChase;
            if (action >= 0 && action < ActChase && (mover.Moving || T < _holdUntil)) return action;
            _routeIdx = (_routeIdx + 1) % _route.Count;
            return _route[_routeIdx];
        }

        // ------------------------------------------------------------------ thực hiện hành động

        public void Execute(int a)
        {
            if (a < 0 || a >= Actions) return;
            if (a != action) { action = a; _replanAt = 0f; _arrived = false; if (a < ActChase) _room = -1; }
        }

        float _lastDecT = -99f, _lastInfoT = -999f;

        float InfoT => Mathf.Max(seenT, heardT, env.Comm ? env.board.t : -999f);

        /// <summary>
        /// Chỉ chọn lại hành động khi cần: vừa có tin mới (thấy, nghe, bộ đàm), xong việc đang làm, hoặc đã 4 giây.
        /// Tránh việc đổi lệnh liên tục mỗi 0,5 giây làm bảo vệ đi tới đi lui tại chỗ.
        /// </summary>
        public bool NeedsDecision()
        {
            if (action < 0 || InfoT > _lastInfoT || T - _lastDecT >= 4f) return true;
            if (action < ActChase) return !mover.Moving && T >= _holdUntil;
            if (action == ActChase) return !mover.Moving;
            return _arrived && T - _lastDecT >= 2f;
        }

        public void MarkDecided() { _lastDecT = T; _lastInfoT = InfoT; }

        bool Fresh(out Vector2 p) { bool k = Known(out p, out float age, env.Comm); return k && age < 4f; }

        public void Tick(float dt)
        {
            int room = Room;
            if (room >= 0) { visitT[room] = T; if (env.Comm) env.board.roomT[room] = T; }

            float speed = PatrolSpeed;
            if (action == ActChase)
            {
                if (Known(out var p, out _, env.Comm) && T >= _replanAt)
                {
                    var c = env.grid.WorldToCell(p);
                    if (!mover.Moving || mover.Goal != c) { mover.GoTo(c); _arrived = false; }
                    _replanAt = T + 0.3f;
                }
                if (Fresh(out _)) speed = ChaseSpeed;
            }
            else if (action >= ActExit0)
            {
                if (!mover.Moving && !_arrived && T >= _replanAt)
                {
                    var exit = env.exits[action - ActExit0];
                    mover.GoTo(exit + new Vector2Int(env.rng.Next(-2, 3), -1 - env.rng.Next(3)));
                    _replanAt = T + 1f;
                }
            }
            else if (action >= 0)
            {
                if (_room != action || (!mover.Moving && T >= _holdUntil))
                {
                    _room = action;
                    _holdUntil = mover.GoTo(env.RandomCellIn(action)) ? float.MaxValue : T + 0.5f;
                }
            }

            if (mover.Step(dt, speed))
            {
                _arrived = true;
                _scanBase = Mathf.Atan2(facing.y, facing.x);
                if (action >= 0 && action < ActChase) _holdUntil = T + 1f + (float)env.rng.NextDouble();
            }

            // Hướng nhìn: theo hướng đi, nhìn thẳng vào kẻ lạ, hoặc quét qua lại khi đứng yên.
            if (sees) facing = (env.thief.Pos - Pos).normalized;
            else if (mover.Velocity.sqrMagnitude > 0.05f) facing = Vector2.Lerp(facing, mover.Velocity.normalized, Mathf.Clamp01(dt * 10f)).normalized;
            else
            {
                float a = _scanBase + Mathf.Sin(T * 1.6f + id) * 1.2f;
                facing = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            }
            if (env.visual) HeistGeo.Animate(anim, mover.Velocity, ref _dir, speed > PatrolSpeed, facing);
        }

        /// <summary>Nhìn thấy kẻ lạ: thanh nghi ngờ đầy dần khi kẻ lạ ở trong tầm nhìn; ở rất gần thì thấy ngay.</summary>
        public void Perceive(float dt, Thief thief)
        {
            Vector2 d = thief.Pos - Pos;
            float dist = d.magnitude;
            bool los = dist <= Range + 0.5f && HeistGeo.LineOfSight(env.grid, Pos, thief.Pos);
            bool near = dist < 1.5f && los;
            bool inCone = los && dist <= Range && Vector2.Angle(facing, d) <= HalfFov;

            if (near) meter = 1f;
            else if (inCone) meter = Mathf.Min(1f, meter + dt * (0.6f + 2.2f * (1f - dist / Range)) * (thief.running ? 1.3f : 1f));
            else meter = Mathf.Max(0f, Mathf.Min(meter, 0.99f) - dt * 0.35f);

            bool was = sees;
            sees = meter >= 1f && (near || inCone);
            if (sees)
            {
                seenT = T;
                seenPos = thief.Pos;
                if (env.Comm) env.board.Report(thief.Pos, T, id);
                if (!was) env.OnSpotted(this);
            }
        }

        public void Hear(Vector2 p)
        {
            heardT = T;
            heardPos = p + new Vector2((float)env.rng.NextDouble() * 2f - 1f, (float)env.rng.NextDouble() * 2f - 1f);
            if (env.Comm) env.board.Report(heardPos, T, id);
        }

        /// <summary>Điểm này có đang nằm trong tầm nhìn của bảo vệ không (kẻ đột nhập tự động dùng để né).</summary>
        public bool Watches(Vector2 p, float margin)
        {
            Vector2 d = p - Pos;
            float dist = d.magnitude;
            if (dist > Range + margin) return false;
            if (dist > 3f && Vector2.Angle(facing, d) > HalfFov + 40f) return false;   // ở gần thì quay lại là thấy
            return HeistGeo.LineOfSight(env.grid, Pos, p);
        }
    }
}
