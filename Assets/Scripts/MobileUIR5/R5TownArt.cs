using System.Collections.Generic;
using UnityEngine;

namespace MobileUIR5
{
    // R12.1.3 single-resolution town art: combo badges 256, status icons 128, Kira base + RGBA eye patches.
    public static class R5TownArt
    {
        public const int KiraSize = 640;
        public const int EyeLeft = 240;
        public const int EyeTop = 190;
        public const int EyeW = 160;
        public const int EyeH = 100;

        private static readonly Dictionary<string, Sprite> comboSprites = new Dictionary<string, Sprite>();
        private static readonly Dictionary<string, Sprite> statusSprites = new Dictionary<string, Sprite>();
        private static readonly Dictionary<string, Texture2D> bases = new Dictionary<string, Texture2D>();
        private static readonly Dictionary<string, Texture2D> patches = new Dictionary<string, Texture2D>();
        private static readonly Dictionary<string, Texture2D> composites = new Dictionary<string, Texture2D>();
        private static readonly Dictionary<string, Sprite> compositeSprites = new Dictionary<string, Sprite>();
        private static int compositeDay = -1;

        public static Sprite ComboBadge(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            Sprite sp;
            if (comboSprites.TryGetValue(id, out sp) && sp != null) return sp;
            sp = LoadSprite("R1213/Combo/" + id);
            comboSprites[id] = sp;
            return sp;
        }

        // 播种/收获无框旧画风，仍从 R123 加载，按普通状态图标渲染
        private static readonly HashSet<string> R123StatusIcons = new HashSet<string>
        {
            "sow", "harvest",
        };

        public static bool IsBubbleStatus(string id)
        {
            return false;
        }

        public static Sprite StatusIcon(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (id == "build") return null;
            if (id == "road_off" || id == "warning") id = "road_off";
            else if (id == "restock") id = "stock_empty";
            else if (id == "collect") id = "revenue_up";
            Sprite sp;
            if (statusSprites.TryGetValue(id, out sp) && sp != null) return sp;
            sp = LoadSprite((R123StatusIcons.Contains(id) ? "R123/Status/" : "R1213/Status/") + id);
            statusSprites[id] = sp;
            return sp;
        }

        private static Sprite LoadSprite(string path)
        {
            Texture2D tex = Resources.Load<Texture2D>(path);
            if (tex == null) return null;
            return Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Texture2D Base(string pose)
        {
            Texture2D t;
            if (bases.TryGetValue(pose, out t) && t != null) return t;
            t = Resources.Load<Texture2D>("R1213/Kira/Base/" + pose);
            bases[pose] = t;
            return t;
        }

        private static Texture2D Patch(string pose, int day)
        {
            if (pose == "Joy" || day <= 1) return null;
            string key = pose + "_D" + day.ToString("00");
            Texture2D t;
            if (patches.TryGetValue(key, out t) && t != null) return t;
            t = Resources.Load<Texture2D>("R1213/Kira/Patch/" + key);
            patches[key] = t;
            return t;
        }

        // Rebuild RGBA pixels for a pose/day: start from Base, replace nonzero-alpha patch pixels at Unity (240,350).
        public static Texture2D BuildComposite(string pose, int day, bool cached)
        {
            string key = pose + "_D" + day.ToString("00");
            if (cached)
            {
                if (compositeDay != day) ResetComposites(day);
                Texture2D hit;
                if (composites.TryGetValue(key, out hit) && hit != null) return hit;
            }
            Texture2D b = Base(pose);
            if (b == null) return null;
            Color32[] basePix = b.GetPixels32();
            Color32[] pix = new Color32[basePix.Length];
            System.Array.Copy(basePix, pix, basePix.Length);
            Texture2D patch = Patch(pose, day);
            if (patch != null)
            {
                Color32[] pp = patch.GetPixels32();
                int bottom = KiraSize - EyeTop - EyeH;
                for (int py = 0; py < EyeH; py++)
                {
                    int srcRow = py * EyeW;
                    int dstRow = (bottom + py) * KiraSize + EyeLeft;
                    for (int px = 0; px < EyeW; px++)
                    {
                        Color32 c = pp[srcRow + px];
                        if (c.a > 0) pix[dstRow + px] = c;
                    }
                }
            }
            var tex = new Texture2D(KiraSize, KiraSize, TextureFormat.RGBA32, false, false);
            tex.name = "Kira_" + key;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.SetPixels32(pix);
            tex.Apply(false, false);
            if (cached) composites[key] = tex;
            return tex;
        }

        private static void ResetComposites(int day)
        {
            foreach (var kv in composites) if (kv.Value != null) Object.Destroy(kv.Value);
            composites.Clear();
            compositeSprites.Clear();
            compositeDay = day;
        }

        public static Sprite KiraSprite(string pose, int day)
        {
            if (compositeDay != day) ResetComposites(day);
            string key = pose + "_D" + day.ToString("00");
            Sprite sp;
            if (compositeSprites.TryGetValue(key, out sp) && sp != null) return sp;
            Texture2D tex = BuildComposite(pose, day, true);
            if (tex == null) return null;
            sp = Sprite.Create(tex, new Rect(0f, 0f, KiraSize, KiraSize), new Vector2(0.5f, 0.5f), 100f);
            compositeSprites[key] = sp;
            return sp;
        }

        public static void Reset()
        {
            foreach (var kv in composites) if (kv.Value != null) Object.Destroy(kv.Value);
            composites.Clear();
            compositeSprites.Clear();
            compositeDay = -1;
            bases.Clear();
            patches.Clear();
            comboSprites.Clear();
            statusSprites.Clear();
        }
    }
}
