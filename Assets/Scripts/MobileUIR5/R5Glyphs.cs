using System.Collections.Generic;
using UnityEngine;

namespace MobileUIR5
{
    // Runtime vector glyphs for UI symbols missing from the 31-sprite pack.
    public static class R5Glyphs
    {
        private static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

        private static Sprite Build(string key, int size, System.Func<float, float, float> alpha)
        {
            Sprite sp;
            if (cache.TryGetValue(key, out sp) && sp != null) return sp;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave
            };
            Color32[] px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float a = Mathf.Clamp01(alpha((x + 0.5f) / size, (y + 0.5f) / size));
                    px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, false);
            sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            sp.hideFlags = HideFlags.DontSave;
            cache[key] = sp;
            return sp;
        }

        // GLSL-style edge smoothstep (Unity Mathf.SmoothStep interpolates instead)
        private static float SS(float e0, float e1, float x)
        {
            float t = Mathf.Clamp01((x - e0) / (e1 - e0));
            return t * t * (3f - 2f * t);
        }

        private static float Seg(float px, float py, float ax, float ay, float bx, float by, float halfWidth)
        {
            float vx = bx - ax, vy = by - ay;
            float wx = px - ax, wy = py - ay;
            float len2 = vx * vx + vy * vy;
            float t = len2 > 0f ? Mathf.Clamp01((wx * vx + wy * vy) / len2) : 0f;
            float dx = px - (ax + vx * t), dy = py - (ay + vy * t);
            float d = Mathf.Sqrt(dx * dx + dy * dy);
            return 1f - SS(halfWidth - 0.5f / 64f, halfWidth + 0.5f / 64f, d);
        }

        private static float Circle(float cx, float cy, float r, float px, float py, float aa = 0.02f)
        {
            float d = Mathf.Sqrt((px - cx) * (px - cx) + (py - cy) * (py - cy));
            return 1f - SS(r - aa, r + aa, d);
        }

        public static Sprite Circle()
        {
            return Build("circle", 96, (x, y) => Circle(0.5f, 0.5f, 0.48f, x, y, 0.03f));
        }

        public static Sprite Ring()
        {
            return Build("ring", 96, (x, y) =>
            {
                float d = Mathf.Sqrt((x - 0.5f) * (x - 0.5f) + (y - 0.5f) * (y - 0.5f));
                return Mathf.Clamp01((0.48f - d) / 0.03f) * Mathf.Clamp01((d - 0.39f) / 0.03f);
            });
        }

        public static Sprite Dot()
        {
            return Build("dot", 32, (x, y) => Circle(0.5f, 0.5f, 0.42f, x, y, 0.05f));
        }

        // dir: 0 right, 1 left, 2 down, 3 up
        public static Sprite Chevron(int dir)
        {
            return Build("chev" + dir, 64, (x, y) =>
            {
                float a = Seg(x, y, 0.36f, 0.2f, 0.66f, 0.5f, 0.075f);
                float b = Seg(x, y, 0.66f, 0.5f, 0.36f, 0.8f, 0.075f);
                float v = Mathf.Max(a, b);
                if (dir == 1) v = Mathf.Max(Seg(x, y, 1f - 0.36f, 0.2f, 1f - 0.66f, 0.5f, 0.075f), Seg(x, y, 1f - 0.66f, 0.5f, 1f - 0.36f, 0.8f, 0.075f));
                else if (dir == 2) v = Mathf.Max(Seg(x, y, 0.2f, 0.64f, 0.5f, 0.34f, 0.075f), Seg(x, y, 0.5f, 0.34f, 0.8f, 0.64f, 0.075f));
                else if (dir == 3) v = Mathf.Max(Seg(x, y, 0.2f, 0.36f, 0.5f, 0.66f, 0.075f), Seg(x, y, 0.5f, 0.66f, 0.8f, 0.36f, 0.075f));
                return v;
            });
        }

        // filled triangle pointing up
        public static Sprite ArrowUp()
        {
            return Build("arrow_up", 64, (x, y) =>
            {
                float half = (0.84f - y) * 0.5f;
                float d = Mathf.Abs(x - 0.5f) - half;
                float tip = Mathf.Clamp01((y - 0.12f) / 0.03f) * Mathf.Clamp01((0.88f - y) / 0.03f);
                return (1f - SS(-0.02f, 0.02f, d)) * tip;
            });
        }

        public static Sprite Check()
        {
            return Build("check", 64, (x, y) =>
            {
                float a = Seg(x, y, 0.16f, 0.5f, 0.42f, 0.24f, 0.085f);
                float b = Seg(x, y, 0.42f, 0.24f, 0.86f, 0.74f, 0.085f);
                return Mathf.Max(a, b);
            });
        }

        public static Sprite Cross()
        {
            return Build("cross", 64, (x, y) =>
            {
                float a = Seg(x, y, 0.2f, 0.2f, 0.8f, 0.8f, 0.08f);
                float b = Seg(x, y, 0.2f, 0.8f, 0.8f, 0.2f, 0.08f);
                return Mathf.Max(a, b);
            });
        }

        // 2x2 diamond grid: isometric footprint glyph
        public static Sprite DiamondGrid()
        {
            return Build("diamond_grid", 96, (x, y) =>
            {
                float v = 0f;
                float[] cx = { 0.29f, 0.71f, 0.29f, 0.71f };
                float[] cy = { 0.29f, 0.29f, 0.71f, 0.71f };
                for (int i = 0; i < 4; i++)
                {
                    float r = 0.165f;
                    float a = Seg(x, y, cx[i], cy[i] + r, cx[i] + r, cy[i], 0.05f);
                    float b = Seg(x, y, cx[i] + r, cy[i], cx[i], cy[i] - r, 0.05f);
                    float c = Seg(x, y, cx[i], cy[i] - r, cx[i] - r, cy[i], 0.05f);
                    float d = Seg(x, y, cx[i] - r, cy[i], cx[i], cy[i] + r, 0.05f);
                    v = Mathf.Max(v, Mathf.Max(Mathf.Max(a, b), Mathf.Max(c, d)));
                }
                return v;
            });
        }

        public static Sprite Dots()
        {
            // ellipses sized for a 2:1 stretched rect so dots stay round on screen
            return Build("dots", 128, (x, y) =>
            {
                float v = 0f;
                for (int i = 0; i < 3; i++)
                {
                    float ex = (x - (0.2f + i * 0.3f)) / 0.105f;
                    float ey = (y - 0.5f) / 0.2f;
                    float d = Mathf.Sqrt(ex * ex + ey * ey);
                    v = Mathf.Max(v, 1f - SS(0.86f, 1.02f, d));
                }
                return v;
            });
        }

        // rounded pill highlight (sliced-friendly)
        public static Sprite SoftRect(float alpha)
        {
            string key = "softrect" + Mathf.RoundToInt(alpha * 100f);
            Sprite sp;
            if (cache.TryGetValue(key, out sp) && sp != null) return sp;
            sp = MenuSpriteFactory.CreateRoundedRect(14, 1, alpha, alpha);
            cache[key] = sp;
            return sp;
        }
    }
}
