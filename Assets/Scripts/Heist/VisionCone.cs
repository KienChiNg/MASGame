using UnityEngine;

namespace MASGame.Heist
{
    /// <summary>Vẽ vùng nhìn của bảo vệ: hình quạt bị tường và đồ đạc cắt; vàng nhạt → cam (nghi ngờ) → đỏ (phát hiện).</summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class VisionCone : MonoBehaviour
    {
        const int Rays = 28;
        public Guard guard;

        Mesh _mesh;
        readonly Vector3[] _v = new Vector3[Rays + 2];
        readonly Color[] _c = new Color[Rays + 2];
        int[] _tri;

        void Awake()
        {
            _mesh = new Mesh { name = "VisionCone" };
            _mesh.MarkDynamic();
            _tri = new int[Rays * 3];
            for (int i = 0; i < Rays; i++) { _tri[i * 3] = 0; _tri[i * 3 + 1] = i + 2; _tri[i * 3 + 2] = i + 1; }
            GetComponent<MeshFilter>().sharedMesh = _mesh;
        }

        void LateUpdate()
        {
            if (guard == null || guard.env == null) return;
            var grid = guard.env.grid;
            Vector2 o = guard.Pos + new Vector2(0f, 0.3f);
            transform.position = new Vector3(o.x, o.y, 0f);
            float baseA = Mathf.Atan2(guard.facing.y, guard.facing.x);
            float half = Guard.HalfFov * Mathf.Deg2Rad;

            Color col = guard.sees ? new Color(1f, 0.25f, 0.2f, 0.34f)
                      : guard.meter > 0.05f ? Color.Lerp(new Color(1f, 0.85f, 0.4f, 0.22f), new Color(1f, 0.5f, 0.15f, 0.32f), guard.meter)
                      : new Color(1f, 0.95f, 0.6f, 0.17f);
            _v[0] = Vector3.zero;
            _c[0] = col;
            var far = new Color(col.r, col.g, col.b, col.a * 0.35f);
            for (int i = 0; i <= Rays; i++)
            {
                float a = baseA - half + 2f * half * i / Rays;
                var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                float len = 0f;
                while (len < Guard.Range && grid.IsWalkable(grid.WorldToCell(o + d * (len + 0.2f)))) len += 0.2f;
                len = Mathf.Max(len, 0.4f);
                _v[i + 1] = d * len;
                _c[i + 1] = Color.Lerp(col, far, len / Guard.Range);
            }
            _mesh.vertices = _v;
            _mesh.colors = _c;
            _mesh.triangles = _tri;
            _mesh.RecalculateBounds();
        }
    }
}
