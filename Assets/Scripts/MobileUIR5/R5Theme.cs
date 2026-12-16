using System;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace MobileUIR5
{
    public static class R5Colors
    {
        public static Color Hex(string hex, float a = 1f)
        {
            Color c;
            ColorUtility.TryParseHtmlString("#" + hex, out c);
            c.a = a;
            return c;
        }

        public static readonly Color DeepInk = Hex("0E2F7C");
        public static readonly Color InkSoft = Hex("3F5E96");
        public static readonly Color Paper = Hex("FCF4E4");
        public static readonly Color PaperShade = Hex("F3E4C8");
        public static readonly Color Teal = Hex("10BEC6");
        public static readonly Color TealDark = Hex("0A8F9A");
        public static readonly Color Mint = Hex("C8F4C2");
        public static readonly Color MintLine = Hex("7BE8C6");
        public static readonly Color Coral = Hex("FC7058");
        public static readonly Color CoralDark = Hex("D9483A");
        public static readonly Color GlyphBlue = Hex("3464AC");
        public static readonly Color LockGray = Hex("B0B0B8");
        public static readonly Color Amber = Hex("F2A93B");
        public static readonly Color Shadow = new Color(0.12f, 0.2f, 0.31f, 0.18f);

        public static Color A(Color c, float a)
        {
            c.a = a;
            return c;
        }
    }

    public static class R5Fonts
    {
        private static TMP_FontAsset serif;
        private static TMP_FontAsset round;

        private static void EnsureFallback(TMP_FontAsset target, TMP_FontAsset fallback)
        {
            if (target == null || fallback == null || fallback == target) return;
            if (target.fallbackFontAssetTable == null)
                target.fallbackFontAssetTable = new System.Collections.Generic.List<TMP_FontAsset>();
            if (!target.fallbackFontAssetTable.Contains(fallback))
                target.fallbackFontAssetTable.Add(fallback);
        }

        public static TMP_FontAsset Round
        {
            get
            {
                if (round == null)
                {
                    round = Resources.Load<TMP_FontAsset>("MaoKenZhuYuanTi-MaokenZhuyuanTi-2 SDF");
                    TMP_FontAsset fb = Serif;
                    if (round != null && fb != null && fb != round) EnsureFallback(round, fb);
                }
                return round;
            }
        }

        public static TMP_FontAsset Serif
        {
            get
            {
                if (serif != null) return serif;
                Font font = Resources.Load<Font>("Waterline/Fonts/NotoSerifCJKsc-Light");
                if (font != null)
                {
                    serif = TMP_FontAsset.CreateFontAsset(font, 96, 8, GlyphRenderMode.SDFAA,
                        2048, 2048, AtlasPopulationMode.Dynamic, true);
                    if (serif != null) serif.name = "R5Serif SDF";
                }
                if (serif == null) serif = Round;
                return serif;
            }
        }

        public static void Reset()
        {
            serif = null;
            round = null;
        }
    }

    public struct R5Metrics
    {
        public float W;      // safe rect width in root-local units
        public float H;      // safe rect height in root-local units
        public float u;      // 1080p design scale (design px -> local units)
        public float FullW;
        public float FullH;
        public Rect safeNorm;
    }

    public static class R5Clock
    {
        private static readonly string[] DayNames =
        {
            "", "第一日", "第二日", "第三日", "第四日", "第五日",
            "第六日", "第七日", "第八日", "第九日", "第十日",
        };

        public static string DayName(int day)
        {
            if (day >= 1 && day < DayNames.Length) return DayNames[day];
            return "第" + day + "日";
        }

        // day portion maps 06:00..18:00, night portion maps 18:00..06:00
        public static void Map(float elapsedSeconds, float daySeconds, float nightSeconds, out int hour, out int minute, out bool night)
        {
            daySeconds = Mathf.Max(1f, daySeconds);
            nightSeconds = Mathf.Clamp(nightSeconds, 0f, daySeconds - 1f);
            if (nightSeconds <= 0f) nightSeconds = daySeconds * (1f / 3f);
            float dayPart = daySeconds - nightSeconds;
            float e = Mathf.Clamp(elapsedSeconds, 0f, daySeconds);
            float minutes;
            if (e < dayPart)
            {
                night = false;
                minutes = 6f * 60f + (e / dayPart) * 12f * 60f;
            }
            else
            {
                night = true;
                minutes = 18f * 60f + ((e - dayPart) / nightSeconds) * 12f * 60f;
            }
            minutes = Mathf.Repeat(minutes, 24f * 60f);
            int total = Mathf.FloorToInt(minutes + 1e-3f);
            hour = (total / 60) % 24;
            minute = total % 60;
        }

        public static string Format(int hour, int minute)
        {
            return hour.ToString("00", CultureInfo.InvariantCulture) + ":" + minute.ToString("00", CultureInfo.InvariantCulture);
        }
    }

    public static class R5Fmt
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static string Int(double v)
        {
            return Math.Round(v).ToString("0", Inv);
        }

        public static string Num(double v)
        {
            double r = Math.Round(v);
            if (Math.Abs(v - r) < 0.05) return r.ToString("0", Inv);
            return v.ToString("0.#", Inv);
        }

        public static string Num2(double v)
        {
            double r = Math.Round(v);
            if (Math.Abs(v - r) < 0.005) return r.ToString("0", Inv);
            return v.ToString("0.##", Inv);
        }

        public static string Pct(double v)
        {
            if (Math.Abs(v) < 0.0005) return "0%";
            return (v > 0 ? "+" : "") + (v * 100.0).ToString("0.#", Inv) + "%";
        }

        public static string Signed(double v)
        {
            string s = Num2(Math.Abs(v));
            return (v >= 0 ? "+" : "-") + s;
        }
    }
}
