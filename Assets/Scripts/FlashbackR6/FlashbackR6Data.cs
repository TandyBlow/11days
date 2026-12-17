using System;
using System.Collections.Generic;
using UnityEngine;

namespace FlashbackR6
{
    [Serializable]
    public class FlashbackR6Line
    {
        public float begin;
        public float end;
        public string text;
    }

    [Serializable]
    public class FlashbackR6Shot
    {
        public int day;
        public float start;
        public float seconds;
        public string file;
        public string title;
        public float zoom;
        public float pivotX;
        public float soundAt;
        public string sound;
        public FlashbackR6Line[] lines;
    }

    [Serializable]
    public class FlashbackR6Timeline
    {
        public FlashbackR6Shot[] shots;
    }

    public class FlashbackR6DayPlan
    {
        public int day;
        public FlashbackR6Shot[] shots;
        public float total;

        public int ShotIndexAt(float time)
        {
            int idx = 0;
            for (int i = 0; i < shots.Length; i++)
                if (time >= shots[i].start) idx = i;
            return idx;
        }

        public float CueTime(int index)
        {
            return shots[index].start + shots[index].soundAt;
        }

        public FlashbackR6Line LineAt(int shotIndex, float localTime)
        {
            FlashbackR6Shot s = shots[shotIndex];
            if (s.lines == null) return null;
            for (int i = 0; i < s.lines.Length; i++)
            {
                FlashbackR6Line l = s.lines[i];
                if (localTime >= l.begin && localTime < l.end) return l;
            }
            return null;
        }
    }

    public enum FlashbackSubtitleSlot { Center, Left, Right }

    public struct FlashbackGlowConfig
    {
        public bool on;
        public float x;
        public float y;
        public float size;
        public Color color;
        public float alpha;
    }

    public struct FlashbackShotLook
    {
        public Color boxTone;
        public Color gradeTint;
        public float vignette;
        public float grain;
        public FlashbackGlowConfig glow;
        public FlashbackSubtitleSlot slot;
    }

    public static class FlashbackR6Data
    {
        public const string ResourceRoot = "FlashbackR6";
        public const string TimelineResource = "FlashbackR6/timeline";
        public const float FadeSeconds = 0.35f;
        public const float DissolveSeconds = 0.35f;
        public const float SkipHoldSeconds = 0.8f;
        public const float TapMaxSeconds = 0.6f;
        public const int Days = 4;

        public static string OverrideTimelineJson;

        private static FlashbackR6Timeline cached;
        private static bool loaded;

        public static void ResetCache()
        {
            cached = null;
            loaded = false;
            OverrideTimelineJson = null;
        }

        public static FlashbackR6Timeline LoadTimeline()
        {
            if (loaded && string.IsNullOrEmpty(OverrideTimelineJson)) return cached;
            FlashbackR6Timeline tl = null;
            string json = OverrideTimelineJson;
            if (string.IsNullOrEmpty(json))
            {
                TextAsset ta = Resources.Load<TextAsset>(TimelineResource);
                if (ta != null) json = ta.text;
            }
            if (!string.IsNullOrEmpty(json))
            {
                try { tl = JsonUtility.FromJson<FlashbackR6Timeline>(json); }
                catch (Exception e) { Debug.LogWarning("[FlashbackR6] timeline parse failed: " + e.Message); }
            }
            if (string.IsNullOrEmpty(OverrideTimelineJson))
            {
                cached = tl;
                loaded = true;
            }
            return tl;
        }

        public static bool TryLoadDay(int day, out FlashbackR6DayPlan plan)
        {
            plan = null;
            FlashbackR6Timeline tl = LoadTimeline();
            if (tl == null || tl.shots == null) return false;
            var list = new List<FlashbackR6Shot>();
            for (int i = 0; i < tl.shots.Length; i++)
            {
                FlashbackR6Shot s = tl.shots[i];
                if (s != null && s.day == day) list.Add(s);
            }
            if (list.Count == 0) return false;
            list.Sort((a, b) => a.start.CompareTo(b.start));
            float total = 0f;
            for (int i = 0; i < list.Count; i++)
            {
                FlashbackR6Shot s = list[i];
                if (string.IsNullOrEmpty(s.file) || s.seconds <= 0f || s.zoom < 1f || s.pivotX < 0f || s.pivotX > 1f)
                    return false;
                if (Mathf.Abs(s.start - total) > 0.001f) return false;
                total += s.seconds;
            }
            plan = new FlashbackR6DayPlan { day = day, shots = list.ToArray(), total = total };
            return true;
        }

        public static bool Validate(FlashbackR6Timeline tl, out string error)
        {
            error = "";
            if (tl == null || tl.shots == null || tl.shots.Length == 0) { error = "no shots"; return false; }
            var days = new HashSet<int>();
            for (int i = 0; i < tl.shots.Length; i++)
            {
                FlashbackR6Shot s = tl.shots[i];
                if (s == null) { error = "null shot " + i; return false; }
                days.Add(s.day);
                if (string.IsNullOrEmpty(s.file)) { error = "missing file " + i; return false; }
                if (s.seconds <= 0f) { error = "bad seconds " + i; return false; }
                if (s.zoom < 1f) { error = "bad zoom " + i; return false; }
                if (s.pivotX < 0f || s.pivotX > 1f) { error = "bad pivotX " + i; return false; }
                if (s.soundAt < 0f || s.soundAt >= s.seconds) { error = "bad soundAt " + i; return false; }
                if (s.lines != null)
                    for (int k = 0; k < s.lines.Length; k++)
                    {
                        FlashbackR6Line l = s.lines[k];
                        if (l == null || string.IsNullOrEmpty(l.text)) { error = "bad line " + i + "/" + k; return false; }
                        if (l.begin < 0f || l.end <= l.begin || l.end > s.seconds) { error = "line range " + i + "/" + k; return false; }
                    }
            }
            foreach (int d in days)
            {
                FlashbackR6DayPlan p;
                if (!TryLoadDay(d, out p)) { error = "day plan invalid " + d; return false; }
            }
            return true;
        }

        public static float ZoomAt(FlashbackR6Shot shot, float localTime, bool reduceMotion)
        {
            if (shot == null || reduceMotion) return 1f;
            float v = Mathf.Clamp01(localTime / Mathf.Max(0.001f, shot.seconds));
            float e = v * v * (3f - 2f * v);
            return 1f + (shot.zoom - 1f) * e;
        }

        public static float FadeAlphaAt(float time, float total)
        {
            if (time <= 0f || time >= total) return 0f;
            float k = Mathf.Clamp01(time / FadeSeconds);
            float e = Mathf.Clamp01((total - time) / FadeSeconds);
            return Mathf.Min(Smooth(k), Smooth(e));
        }

        public static float Smooth(float k)
        {
            k = Mathf.Clamp01(k);
            return k * k * (3f - 2f * k);
        }

        public static string ArtResourcePath(string file)
        {
            if (string.IsNullOrEmpty(file)) return "";
            string f = file.Replace('\\', '/');
            if (f.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) f = f.Substring(0, f.Length - 4);
            return "FlashbackR6/" + f;
        }

        public static string ArtStem(string file)
        {
            if (string.IsNullOrEmpty(file)) return "";
            string f = file.Replace('\\', '/');
            int i = f.LastIndexOf('/');
            if (i >= 0) f = f.Substring(i + 1);
            if (f.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) f = f.Substring(0, f.Length - 4);
            return f;
        }

        public static bool IsDissolveInto(int day, int shotIndex)
        {
            return day == 8 && shotIndex == 2;
        }

        public static bool IsDialogueShot(string file)
        {
            string s = ArtStem(file);
            return s == "D04_03" || s == "D06_04" || s == "D08_04";
        }

        private static string Stem(string file) { return ArtStem(file); }

        public static FlashbackShotLook LookFor(string file)
        {
            string s = Stem(file);
            var look = new FlashbackShotLook
            {
                boxTone = new Color(0.11f, 0.12f, 0.13f),
                gradeTint = new Color(1f, 1f, 1f, 0f),
                vignette = 0.30f,
                grain = 0.045f,
                glow = new FlashbackGlowConfig { on = false },
                slot = FlashbackSubtitleSlot.Center,
            };
            switch (s)
            {
                case "D04_01":
                    look.boxTone = new Color(0.185f, 0.201f, 0.182f);
                    look.gradeTint = new Color(1.00f, 0.86f, 0.58f, 0.07f);
                    look.vignette = 0.24f; look.grain = 0.040f;
                    break;
                case "D04_02":
                    look.boxTone = new Color(0.217f, 0.218f, 0.236f);
                    look.gradeTint = new Color(1.00f, 0.88f, 0.62f, 0.06f);
                    look.vignette = 0.26f; look.grain = 0.042f;
                    break;
                case "D04_03":
                    look.boxTone = new Color(0.194f, 0.206f, 0.199f);
                    look.gradeTint = new Color(1.00f, 0.88f, 0.64f, 0.06f);
                    look.vignette = 0.26f; look.grain = 0.042f;
                    look.slot = FlashbackSubtitleSlot.Right;
                    break;
                case "D06_01":
                    look.boxTone = new Color(0.197f, 0.161f, 0.178f);
                    look.gradeTint = new Color(0.98f, 0.80f, 0.70f, 0.05f);
                    look.vignette = 0.34f; look.grain = 0.048f;
                    break;
                case "D06_02":
                    look.boxTone = new Color(0.170f, 0.129f, 0.146f);
                    look.gradeTint = new Color(0.98f, 0.80f, 0.72f, 0.05f);
                    look.vignette = 0.34f; look.grain = 0.048f;
                    break;
                case "D06_03":
                    look.boxTone = new Color(0.227f, 0.163f, 0.169f);
                    look.gradeTint = new Color(1.00f, 0.84f, 0.72f, 0.05f);
                    look.vignette = 0.32f; look.grain = 0.048f;
                    break;
                case "D06_04":
                    look.boxTone = new Color(0.191f, 0.143f, 0.169f);
                    look.gradeTint = new Color(1.00f, 0.84f, 0.74f, 0.05f);
                    look.vignette = 0.30f; look.grain = 0.045f;
                    look.slot = FlashbackSubtitleSlot.Left;
                    break;
                case "D08_01":
                    look.boxTone = new Color(0.065f, 0.076f, 0.115f);
                    look.gradeTint = new Color(0.56f, 0.68f, 1.00f, 0.06f);
                    look.vignette = 0.40f; look.grain = 0.052f;
                    break;
                case "D08_02":
                    look.boxTone = new Color(0.097f, 0.108f, 0.159f);
                    look.gradeTint = new Color(0.62f, 0.72f, 1.00f, 0.05f);
                    look.vignette = 0.40f; look.grain = 0.052f;
                    break;
                case "D08_03":
                    look.boxTone = new Color(0.074f, 0.089f, 0.140f);
                    look.gradeTint = new Color(0.66f, 0.72f, 0.98f, 0.04f);
                    look.vignette = 0.42f; look.grain = 0.052f;
                    look.glow = new FlashbackGlowConfig
                    {
                        on = true, x = 0.476f, y = 0.594f, size = 0.42f,
                        color = new Color(1f, 0.62f, 0.24f), alpha = 0.30f
                    };
                    break;
                case "D08_04":
                    look.boxTone = new Color(0.123f, 0.120f, 0.181f);
                    look.gradeTint = new Color(0.62f, 0.70f, 1.00f, 0.05f);
                    look.vignette = 0.38f; look.grain = 0.050f;
                    break;
                case "D08_05":
                    look.boxTone = new Color(0.045f, 0.064f, 0.111f);
                    look.gradeTint = new Color(0.54f, 0.66f, 1.00f, 0.06f);
                    look.vignette = 0.44f; look.grain = 0.054f;
                    break;
            }
            return look;
        }

        // image-normalized (top-left) protected boxes: eyes, hands, board
        public static Rect[] ProtectedRects(string file)
        {
            switch (Stem(file))
            {
                case "D04_03":
                    return new[] { new Rect(0.44f, 0.08f, 0.26f, 0.50f), new Rect(0.36f, 0.82f, 0.12f, 0.18f) };
                case "D06_04":
                    return new[] { new Rect(0.46f, 0.10f, 0.30f, 0.50f), new Rect(0.42f, 0.68f, 0.48f, 0.32f) };
                case "D08_04":
                    return new[] { new Rect(0.40f, 0.10f, 0.36f, 0.50f) };
                default:
                    return new Rect[0];
            }
        }

        public static string DayLabel(int day)
        {
            if (day == 4) return "第四日 童年的约定";
            if (day == 6) return "第六日 隐瞒与不安";
            if (day == 8) return "第八日 月光下的决定";
            return "第 " + day + " 日";
        }
    }
}
