using System;
using System.Collections.Generic;
using UnityEngine;

namespace Day10R7
{
    // R9 battle lighting presets (two candidate parameter sets, compared on the same save/camera).
    public static class R9BattleLighting
    {
        public class Preset
        {
            public string name;
            public float saturation, contrast, lift, gain, greenScale, vignette, gradeBlend;
            public Color shadowTint, highlightTint;
            public Color dayTint, rimColor, sunColor, sky, islandMul, oceanMul;
            public float rimStrength, sunStrength, night, windowGlow;
        }

        public static readonly Preset[] Presets =
        {
            new Preset
            {
                name = "A_cold_clear",
                saturation = 0.90f, contrast = 1.10f, lift = 0.004f, gain = 0.74f, greenScale = 0.94f, vignette = 0.38f, gradeBlend = 1f,
                shadowTint = new Color(0.50f, 0.64f, 1.22f, 1f), highlightTint = new Color(0.70f, 0.82f, 1.14f, 1f),
                dayTint = new Color(0.54f, 0.68f, 1.02f, 1f), rimColor = new Color(0.48f, 0.68f, 1.0f, 1f), sunColor = new Color(0.55f, 0.70f, 1.0f, 1f),
                rimStrength = 0.22f, sunStrength = 0.26f, night = 0.55f, windowGlow = 1.1f,
                sky = new Color(0.045f, 0.065f, 0.130f, 1f), islandMul = new Color(0.34f, 0.43f, 0.72f, 1f), oceanMul = new Color(0.25f, 0.36f, 0.64f, 1f),
            },
            new Preset
            {
                name = "B_moon_soft",
                saturation = 0.94f, contrast = 1.06f, lift = 0.012f, gain = 0.82f, greenScale = 0.96f, vignette = 0.30f, gradeBlend = 1f,
                shadowTint = new Color(0.60f, 0.73f, 1.19f, 1f), highlightTint = new Color(0.82f, 0.90f, 1.10f, 1f),
                dayTint = new Color(0.64f, 0.76f, 1.03f, 1f), rimColor = new Color(0.56f, 0.74f, 1.0f, 1f), sunColor = new Color(0.64f, 0.77f, 1.0f, 1f),
                rimStrength = 0.28f, sunStrength = 0.34f, night = 0.45f, windowGlow = 1.0f,
                sky = new Color(0.075f, 0.100f, 0.185f, 1f), islandMul = new Color(0.45f, 0.55f, 0.82f, 1f), oceanMul = new Color(0.34f, 0.46f, 0.74f, 1f),
            },
        };

        public static int DefaultPreset = 0;
        public static int ResolvePreset()
        {
            string a = R7Day10Mode.ArgValue("-r9light");
            if (!string.IsNullOrEmpty(a))
            {
                if (a == "A" || a == "a" || a == "0") return 0;
                if (a == "B" || a == "b" || a == "1") return 1;
            }
            return DefaultPreset;
        }

        public static string ActiveName { get { return Presets[Mathf.Clamp(DefaultPreset, 0, Presets.Length - 1)].name; } }

        public static Dictionary<string, object> Describe(int idx)
        {
            Preset p = Presets[Mathf.Clamp(idx, 0, Presets.Length - 1)];
            return new Dictionary<string, object>
            {
                ["preset"] = p.name,
                ["grade"] = new Dictionary<string, object> { ["saturation"] = p.saturation, ["contrast"] = p.contrast, ["lift"] = p.lift, ["gain"] = p.gain, ["greenScale"] = p.greenScale, ["vignette"] = p.vignette, ["shadowTint"] = new List<object> { p.shadowTint.r, p.shadowTint.g, p.shadowTint.b }, ["highlightTint"] = new List<object> { p.highlightTint.r, p.highlightTint.g, p.highlightTint.b } },
                ["shader"] = new Dictionary<string, object> { ["dayTint"] = new List<object> { p.dayTint.r, p.dayTint.g, p.dayTint.b }, ["rimColor"] = new List<object> { p.rimColor.r, p.rimColor.g, p.rimColor.b }, ["rimStrength"] = p.rimStrength, ["sunColor"] = new List<object> { p.sunColor.r, p.sunColor.g, p.sunColor.b }, ["sunStrength"] = p.sunStrength, ["night"] = p.night, ["windowGlow"] = p.windowGlow },
                ["env"] = new Dictionary<string, object> { ["sky"] = new List<object> { p.sky.r, p.sky.g, p.sky.b }, ["islandMul"] = new List<object> { p.islandMul.r, p.islandMul.g, p.islandMul.b }, ["oceanMul"] = new List<object> { p.oceanMul.r, p.oceanMul.g, p.oceanMul.b } },
            };
        }
    }
}
