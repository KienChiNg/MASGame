using System;
using System.Collections.Generic;
using UnityEngine;

namespace MASGame
{
    /// <summary>Bộ animation của một nhân vật: mỗi hàng (stand_down, walk_left, type_up...) là một dãy frame.</summary>
    [CreateAssetMenu(menuName = "MASGame/Character Sprite Set")]
    public class CharacterSpriteSet : ScriptableObject
    {
        [Serializable]
        public class Row
        {
            public string name;
            public float frameSeconds = 0.5f;
            public Sprite[] frames;
        }

        public List<Row> rows = new List<Row>();
        Dictionary<string, Row> _map;

        public Row Get(string name)
        {
            if (_map == null || _map.Count != rows.Count)
            {
                _map = new Dictionary<string, Row>();
                foreach (var r in rows) _map[r.name] = r;
            }
            return name != null && _map.TryGetValue(name, out var row) ? row : null;
        }

        public Sprite Portrait => Get("stand_down")?.frames[0];
    }
}
