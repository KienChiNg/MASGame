using System;
using System.Collections.Generic;
using UnityEngine;

namespace MASGame
{
    /// <summary>
    /// Tầng "đi như thế nào" (Mục 6.1): nhận đích là một <see cref="InteractionPoint"/>, tìm đường A* trên
    /// <see cref="OfficeGrid"/>, đi theo từng ô với animation đi bộ đúng hướng, tới nơi thì phát pose của điểm.
    /// </summary>
    [RequireComponent(typeof(SpriteAnimator2D), typeof(DepthSort))]
    public class EmployeeMotor : MonoBehaviour
    {
        public OfficeGrid grid;
        public Employee employee;
        [Tooltip("Ô / giây")] public float speed = 3f;
        [Tooltip("Tiền tố hàng đi bộ: walk, run, walk_coffee, walk_papers")] public string walkRow = "walk";

        readonly List<Vector2Int> _path = new List<Vector2Int>();
        int _next;
        Vector2 _final;
        Action _onArrive;
        string _dir = "down";

        SpriteAnimator2D _anim;
        DepthSort _sort;

        public InteractionPoint CurrentPoint { get; private set; }
        public InteractionPoint TargetPoint { get; private set; }
        public bool IsMoving { get; private set; }
        public Vector2Int Cell => grid.WorldToCell(transform.position);
        public SpriteAnimator2D Anim => _anim ? _anim : (_anim = GetComponent<SpriteAnimator2D>());
        int Id => employee ? employee.id : GetInstanceID();

        void Awake()
        {
            _anim = GetComponent<SpriteAnimator2D>();
            _sort = GetComponent<DepthSort>();
        }

        /// <summary>Đi tới điểm tương tác (đặt chỗ trước để người khác không tranh). Trả về false nếu không tới được.</summary>
        public bool GoTo(InteractionPoint p, Action onArrive = null)
        {
            if (p == null) return false;
            if (p == CurrentPoint && !IsMoving) { onArrive?.Invoke(); return true; }
            if (!p.Reserve(Id)) return false;
            if (!StartPath(p.cell, p.StandPosition, onArrive)) { p.Release(Id); return false; }
            if (TargetPoint != null && TargetPoint != p) TargetPoint.Release(Id);
            TargetPoint = p;
            return true;
        }

        public bool GoToCell(Vector2Int cell, Action onArrive = null)
        {
            if (TargetPoint != null) { TargetPoint.Release(Id); TargetPoint = null; }
            return StartPath(cell, grid.CellCenter(cell), onArrive);
        }

        bool StartPath(Vector2Int cell, Vector2 final, Action onArrive)
        {
            var start = Cell;
            if (!grid.IsWalkable(start)) start = NearestWalkable(start);
            if (!GridPathfinder.FindPath(grid, start, cell, _path)) return false;
            LeavePoint();
            _next = _path.Count > 1 ? 1 : 0;
            _final = final;
            _onArrive = onArrive;
            IsMoving = true;
            return true;
        }

        /// <summary>Rời điểm đang dùng: trả chỗ, hiện lại nhân vật, bỏ thứ tự vẽ cố định.</summary>
        public void LeavePoint()
        {
            if (CurrentPoint != null) CurrentPoint.Release(Id);
            CurrentPoint = null;
            _sort.overrideOrder = 0;
            Anim.Renderer.enabled = true;
        }

        /// <summary>Huỷ đường đang đi (giữ nguyên chỗ đang ngồi nếu có).</summary>
        public void CancelMove()
        {
            if (TargetPoint != null) { TargetPoint.Release(Id); TargetPoint = null; }
            _onArrive = null;
            if (!IsMoving) return;
            IsMoving = false;
            _path.Clear();
            Anim.Play($"stand_{_dir}");
        }

        /// <summary>Đặt ngay nhân vật vào một ô (đầu ngày, quay lại sau khi ốm).</summary>
        public void Teleport(Vector2Int cell)
        {
            CancelMove();
            LeavePoint();
            transform.position = grid.CellCenter(cell);
            _dir = "down";
            Anim.Play("stand_down", true);
        }

        public void Face(string dir) { _dir = dir; if (!IsMoving && CurrentPoint == null) Anim.Play($"stand_{dir}"); }

        void Update()
        {
            if (!IsMoving) return;
            Vector2 pos = transform.position;
            Vector2 target = _next < _path.Count - 1 ? grid.CellCenter(_path[_next]) : _final;
            Vector2 delta = target - pos;
            float step = speed * Time.deltaTime;

            if (delta.sqrMagnitude > 1e-6f)
            {
                _dir = Mathf.Abs(delta.x) > Mathf.Abs(delta.y) ? (delta.x > 0 ? "right" : "left") : (delta.y > 0 ? "up" : "down");
                Anim.Play($"{walkRow}_{_dir}");
            }

            if (delta.magnitude <= step)
            {
                transform.position = target;
                if (_next < _path.Count - 1) { _next++; return; }
                Arrive();
            }
            else transform.position = pos + delta.normalized * step;
        }

        void Arrive()
        {
            IsMoving = false;
            var p = TargetPoint;
            TargetPoint = null;
            if (p != null)
            {
                CurrentPoint = p;
                p.Occupy(Id);
                transform.position = p.StandPosition;
                Anim.Play(p.pose, true);
                _sort.overrideOrder = p.sortingOrderOverride;
                Anim.Renderer.enabled = !p.hideCharacter;
            }
            else Anim.Play($"stand_{_dir}");

            var cb = _onArrive;
            _onArrive = null;
            cb?.Invoke();
        }

        Vector2Int NearestWalkable(Vector2Int c)
        {
            for (int r = 1; r < 4; r++)
            for (int dy = -r; dy <= r; dy++)
            for (int dx = -r; dx <= r; dx++)
            {
                var n = new Vector2Int(c.x + dx, c.y + dy);
                if (grid.IsWalkable(n)) return n;
            }
            return c;
        }
    }
}
