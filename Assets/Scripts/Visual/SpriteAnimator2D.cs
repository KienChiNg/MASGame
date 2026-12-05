using UnityEngine;

namespace MASGame
{
    /// <summary>Phát một hàng animation của <see cref="CharacterSpriteSet"/> (lặp vô hạn).</summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class SpriteAnimator2D : MonoBehaviour
    {
        public CharacterSpriteSet set;
        public string current = "stand_down";
        [Tooltip("Hàng dự phòng khi không có hàng được yêu cầu")] public string fallback = "stand_down";

        SpriteRenderer _sr;
        CharacterSpriteSet.Row _row;
        float _t;
        int _frame;

        public SpriteRenderer Renderer => _sr ? _sr : (_sr = GetComponent<SpriteRenderer>());

        void OnEnable() => Play(current, true);

        public void Play(string rowName, bool restart = false)
        {
            if (set == null) return;
            if (!restart && rowName == current && _row != null) return;
            var row = set.Get(rowName) ?? set.Get(fallback);
            if (row == null || row.frames == null || row.frames.Length == 0) return;
            current = rowName;
            _row = row;
            _t = 0f;
            _frame = 0;
            Renderer.sprite = row.frames[0];
        }

        void Update()
        {
            if (_row == null || _row.frames.Length < 2) return;
            _t += Time.deltaTime;
            if (_t < _row.frameSeconds) return;
            _t -= _row.frameSeconds;
            _frame = (_frame + 1) % _row.frames.Length;
            Renderer.sprite = _row.frames[_frame];
        }
    }
}
