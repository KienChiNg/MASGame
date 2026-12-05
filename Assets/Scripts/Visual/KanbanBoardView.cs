using System.Collections.Generic;
using UnityEngine;

namespace MASGame
{
    /// <summary>
    /// Vẽ post-it lên whiteboard theo dữ liệu <see cref="KanbanBoard"/>: 3 cột Cần làm / Đang làm / Xong.
    /// Màu theo loại ticket (Code xanh dương, Design hồng, Test xanh lá); quá hạn hoặc cần hỗ trợ có viền đỏ/cam.
    /// </summary>
    public class KanbanBoardView : MonoBehaviour
    {
        public KanbanBoard board;
        [Tooltip("Vùng bảng tính bằng pixel sprite, gốc ở góc trên-trái sprite (x, y, w, h)")] public RectInt boardRectPx;
        [Tooltip("Góc trên-trái sprite so với transform, đơn vị pixel")] public Vector2 spriteTopLeftPx;
        public int sortingOrder;
        public float refreshSeconds = 0.25f;

        const float PPU = 16f;
        static Sprite s_pixel;
        readonly List<SpriteRenderer> _pool = new List<SpriteRenderer>();
        float _next;

        static readonly Color CodeC = new Color(0.36f, 0.56f, 0.88f);
        static readonly Color DesignC = new Color(0.90f, 0.48f, 0.66f);
        static readonly Color TestC = new Color(0.36f, 0.74f, 0.44f);
        static readonly Color ClientC = new Color(0.62f, 0.42f, 0.86f);
        static readonly Color LateC = new Color(0.86f, 0.25f, 0.22f);
        static readonly Color HelpC = new Color(0.98f, 0.62f, 0.15f);

        static Sprite Pixel
        {
            get
            {
                if (s_pixel) return s_pixel;
                var tex = new Texture2D(1, 1) { filterMode = FilterMode.Point };
                tex.SetPixel(0, 0, Color.white);
                tex.Apply();
                s_pixel = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0f, 1f), PPU);
                return s_pixel;
            }
        }

        void Update()
        {
            if (board == null || Time.time < _next) return;
            _next = Time.time + refreshSeconds;
            Redraw();
        }

        void Redraw()
        {
            int used = 0;
            int colW = boardRectPx.width / 3;
            var counts = new int[3];
            const int noteW = 4, noteH = 3, gap = 1;
            int perRow = Mathf.Max(1, (colW - gap) / (noteW + gap));
            int maxRows = Mathf.Max(1, (boardRectPx.height - 2) / (noteH + gap));

            foreach (var t in board.Tickets)
            {
                int col = t.IsDone ? 2 : (t.IsClaimed ? 1 : 0);
                int i = counts[col]++;
                if (i >= perRow * maxRows) continue;      // cột đầy: bỏ bớt
                int px = boardRectPx.x + col * colW + gap + (i % perRow) * (noteW + gap);
                int py = boardRectPx.y + 2 + (i / perRow) * (noteH + gap);

                var c = t.type == TicketType.Design ? DesignC : t.type == TicketType.Test ? TestC : t.type == TicketType.Client ? ClientC : CodeC;
                if (t.IsDone) c = Color.Lerp(c, Color.white, 0.45f);
                Note(used++, px, py, noteW, noteH, c);
                if (!t.IsDone && (t.status == TicketStatus.Late || t.needsSupport))
                    Note(used++, px, py, noteW, 1, t.status == TicketStatus.Late ? LateC : HelpC);
                if (t.priority == TicketPriority.Urgent && !t.IsDone)
                    Note(used++, px + noteW - 1, py + noteH - 1, 1, 1, LateC);
            }
            for (int i = used; i < _pool.Count; i++) _pool[i].enabled = false;
        }

        void Note(int index, int px, int py, int w, int h, Color c)
        {
            while (_pool.Count <= index)
            {
                var go = new GameObject("note");
                go.transform.SetParent(transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = Pixel;
                _pool.Add(sr);
            }
            var r = _pool[index];
            r.enabled = true;
            r.color = c;
            r.sortingOrder = sortingOrder + 1;
            r.transform.localPosition = new Vector3((spriteTopLeftPx.x + px) / PPU, (spriteTopLeftPx.y - py) / PPU, 0f);
            r.transform.localScale = new Vector3(w, h, 1f);
        }
    }
}
