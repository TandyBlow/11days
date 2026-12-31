using System.Collections.Generic;
using UnityEngine;

namespace MobileUIR5
{
    // R12.4 掉落与资源栏统一符号（正式素材 Resources/R124/Drops）。
    public static class R5DropArt
    {
        private static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

        public static Sprite Icon(string res)
        {
            string n = res == "funds" ? "coin" : res == "goods" ? "goods" : "xp";
            Sprite sp;
            if (cache.TryGetValue(n, out sp)) return sp;
            sp = Resources.Load<Sprite>("R124/Drops/drop_" + n);
            cache[n] = sp;
            return sp;
        }

        public static int BarIndex(string res)
        {
            if (res == "funds") return 0;
            if (res == "xp") return 3;
            return 2;
        }

        public static string Qty(string res, double amount)
        {
            if (res == "funds") return "¥" + R5Fmt.Num2(amount);
            return "+" + R5Fmt.Num2(amount);
        }

        public static string Label(string res)
        {
            return res == "funds" ? "金币" : res == "goods" ? "货物" : "经验";
        }

        public static void Reset()
        {
            cache.Clear();
        }
    }
}
