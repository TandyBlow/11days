using System;
using System.Globalization;
using UnityEngine;

namespace MobileUIR5
{
    public static class R5SafeArea
    {
        // -r5safe "l,t,r,b" normalized insets for notch / punch-hole / gesture simulation
        public static string ArgValue(string key)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (string.Equals(args[i], key, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
            return null;
        }

        public static Rect? TestOverride;

        public static Rect GetNormalized()
        {
            if (TestOverride.HasValue) return TestOverride.Value;
            string ov = ArgValue("-r5safe");
            if (!string.IsNullOrEmpty(ov))
            {
                string[] p = ov.Split(',');
                if (p.Length == 4)
                {
                    float l, t, r, b;
                    if (float.TryParse(p[0], NumberStyles.Float, CultureInfo.InvariantCulture, out l)
                        && float.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out t)
                        && float.TryParse(p[2], NumberStyles.Float, CultureInfo.InvariantCulture, out r)
                        && float.TryParse(p[3], NumberStyles.Float, CultureInfo.InvariantCulture, out b))
                    {
                        return Rect.MinMaxRect(Mathf.Clamp01(l), Mathf.Clamp01(b), 1f - Mathf.Clamp01(r), 1f - Mathf.Clamp01(t));
                    }
                }
            }
            if (Screen.width <= 0 || Screen.height <= 0) return new Rect(0f, 0f, 1f, 1f);
            Rect sa = Screen.safeArea;
            return new Rect(sa.xMin / Screen.width, sa.yMin / Screen.height, sa.width / Screen.width, sa.height / Screen.height);
        }

        public static void ApplyInset(RectTransform safeRoot, Rect rootRect, Rect norm)
        {
            safeRoot.anchorMin = Vector2.zero;
            safeRoot.anchorMax = Vector2.one;
            safeRoot.offsetMin = new Vector2(norm.xMin * rootRect.width, norm.yMin * rootRect.height);
            safeRoot.offsetMax = new Vector2(-(1f - norm.xMax) * rootRect.width, -(1f - norm.yMax) * rootRect.height);
        }
    }
}
