using System;
using System.Collections.Generic;
using UnityEngine;

namespace MASGame
{
    /// <summary>Icon nhỏ trên đầu nhân viên (cà phê, zzz, cảnh báo, chat...), thay cho bong bóng thoại.</summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class StatusIcon : MonoBehaviour
    {
        [Serializable] public struct Entry { public string name; public Sprite sprite; }

        public List<Entry> icons = new List<Entry>();
        public SpriteRenderer target;          // nhân vật, để icon luôn vẽ trên nhân vật
        public float bobAmplitude = 0.06f;

        SpriteRenderer _sr;
        float _hideAt = -1f;
        Vector3 _base;

        void Awake()
        {
            _sr = GetComponent<SpriteRenderer>();
            _base = transform.localPosition;
            _sr.enabled = false;
        }

        public void Show(string name, float seconds = 2f)
        {
            foreach (var e in icons)
            {
                if (e.name != name) continue;
                _sr.sprite = e.sprite;
                _sr.enabled = true;
                _hideAt = seconds > 0f ? Time.time + seconds : -1f;
                return;
            }
        }

        public void Hide() => _sr.enabled = false;

        void LateUpdate()
        {
            if (!_sr.enabled) return;
            if (_hideAt > 0f && Time.time >= _hideAt) { _sr.enabled = false; return; }
            transform.localPosition = _base + Vector3.up * (Mathf.Sin(Time.time * 4f) * bobAmplitude);
            if (target) _sr.sortingOrder = target.sortingOrder + 10;
        }
    }
}
