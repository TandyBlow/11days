using System.Collections.Generic;
using UnityEngine;

namespace MobileUIR5
{
    public static class R5Sprites
    {
        private static readonly Dictionary<string, Sprite> map = new Dictionary<string, Sprite>();

        public static void Reset()
        {
            map.Clear();
        }

        public static Sprite Get(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            Sprite s;
            if (map.TryGetValue(name, out s)) return s;
            s = Resources.Load<Sprite>("MobileUIR5/Sprites/" + name);
            map[name] = s;
            return s;
        }

        public static bool Has(string name)
        {
            return Get(name) != null;
        }
    }
}
