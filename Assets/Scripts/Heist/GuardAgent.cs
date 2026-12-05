using Unity.MLAgents;
using Unity.MLAgents.Actuators;
using Unity.MLAgents.Sensors;
using UnityEngine;

namespace MASGame.Heist
{
    /// <summary>
    /// Bảo vệ học bằng MA-POCA (cấu hình 2 và 3). Chọn 1 trong 12 hành động cấp cao mỗi 0,5 giây; A* lo đường đi.
    ///
    /// Quan sát (72): vị trí 2 | hướng nhìn 2 | phòng 9 | đang thấy 1 | vị trí thấy 2 | vị trí biết (cờ, dx, dy, tuổi) 4 |
    /// độ lâu chưa kiểm tra từng phòng 9 | tài liệu đã mất 1 | thời gian 1 | 2 lối ra 4 | hành động hiện tại 12 |
    /// 5 đồng đội × (có mặt, dx, dy, ý định, đang thấy) 25.
    /// Không bộ đàm (cấu hình 2): không đọc bảng chung, chỉ thấy đồng đội trong tầm mắt, không biết ý định của họ.
    /// </summary>
    [RequireComponent(typeof(Guard))]
    public class GuardAgent : Agent
    {
        public const string BehaviorName = "Guard";
        public const int MaxMates = 5;
        public const int ObsSize = 2 + 2 + 9 + 1 + 2 + 4 + 9 + 1 + 1 + 4 + Guard.Actions + MaxMates * 5;   // 72

        public static long totalDecisions;

        Guard _g;
        HeistEnv Env => _g.env;

        public override void Initialize() => _g = GetComponent<Guard>();

        Vector2 Rel(Vector2 p) => (p - _g.Pos) / 20f;

        public override void CollectObservations(VectorSensor s)
        {
            var env = Env;
            var grid = env.grid;
            bool comm = env.Comm;
            Vector2 local = (Vector2)_g.transform.position - (Vector2)grid.transform.position;
            s.AddObservation(local.x / OfficeLayout.Width);
            s.AddObservation(local.y / OfficeLayout.Height);
            s.AddObservation(_g.facing);
            s.AddOneHotObservation(Mathf.Max(0, _g.Room), HeistGeo.RoomCount);

            s.AddObservation(_g.sees ? 1f : 0f);
            s.AddObservation(_g.sees ? Rel(env.thief.Pos) : Vector2.zero);

            bool known = _g.Known(out var kp, out float age, comm);
            s.AddObservation(known ? 1f : 0f);
            s.AddObservation(known ? Rel(kp) : Vector2.zero);
            s.AddObservation(known ? Mathf.Clamp01(age / Guard.MemorySeconds) : 1f);

            for (int r = 0; r < HeistGeo.RoomCount; r++) s.AddObservation(_g.Staleness(r, comm));
            s.AddObservation(env.Taken / (float)HeistEnv.DocsNeeded);
            s.AddObservation(Mathf.Clamp01(env.T / env.timeLimit));
            foreach (var e in env.exits) s.AddObservation(Rel(grid.CellCenter(e)));
            s.AddOneHotObservation(Mathf.Clamp(_g.action, 0, Guard.Actions - 1), Guard.Actions);

            int n = 0;
            foreach (var m in env.guards)
            {
                if (m == _g || n >= MaxMates) continue;
                n++;
                bool visible = comm || (((m.Pos - _g.Pos).magnitude <= Guard.Range) && HeistGeo.LineOfSight(grid, _g.Pos, m.Pos));
                s.AddObservation(visible ? 1f : 0f);
                s.AddObservation(visible ? Rel(m.Pos) : Vector2.zero);
                s.AddObservation(comm ? (m.action + 1) / (float)Guard.Actions : 0f);
                s.AddObservation(comm && m.sees ? 1f : 0f);
            }
            for (; n < MaxMates; n++) { s.AddObservation(0f); s.AddObservation(Vector2.zero); s.AddObservation(0f); s.AddObservation(0f); }
        }

        public override void WriteDiscreteActionMask(IDiscreteActionMask mask)
        {
            if (!_g.Known(out _, out _, Env.Comm)) mask.SetActionEnabled(0, Guard.ActChase, false);
        }

        public override void OnActionReceived(ActionBuffers actions)
        {
            totalDecisions++;
            _g.Execute(actions.DiscreteActions[0]);
        }

        /// <summary>
        /// Luật phối hợp viết tay (dùng khi chưa có model): ai biết vị trí kẻ lạ thì 2 người gần nhất đuổi,
        /// người thứ ba chặn lối ra gần kẻ lạ nhất; còn lại tuần tra phòng lâu chưa ai kiểm tra.
        /// </summary>
        public override void Heuristic(in ActionBuffers actionsOut)
        {
            var a = actionsOut.DiscreteActions;
            var env = Env;
            bool comm = env.Comm;
            if (_g.Known(out var kp, out float age, comm) && age < 10f)
            {
                int rank = 0;
                float myD = (_g.Pos - kp).sqrMagnitude;
                foreach (var m in env.guards) if (m != _g && (m.Pos - kp).sqrMagnitude < myD) rank++;
                if (!comm || rank < 2) { a[0] = Guard.ActChase; return; }
                int near = (env.grid.CellCenter(env.exits[0]) - kp).sqrMagnitude < (env.grid.CellCenter(env.exits[1]) - kp).sqrMagnitude ? 0 : 1;
                a[0] = Guard.ActExit0 + (rank == 2 ? near : 1 - near);
                return;
            }
            if (_g.action >= 0 && _g.action < Guard.ActChase && _g.mover.Moving) { a[0] = _g.action; return; }
            int best = 0;
            float bestS = -1f;
            for (int r = 0; r < HeistGeo.RoomCount; r++)
            {
                bool taken = false;
                if (comm) foreach (var m in env.guards) if (m != _g && m.action == r) taken = true;
                float s = _g.Staleness(r, comm) - (taken ? 1f : 0f) + (float)env.rng.NextDouble() * 0.1f;
                if (s > bestS) { bestS = s; best = r; }
            }
            a[0] = best;
        }
    }
}
