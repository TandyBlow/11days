using System;
using System.Globalization;
using UnityEngine;

namespace Day10R7
{
    // Command-line switches and defaults for the R7 day-10 flow.
    public static class R7Day10Mode
    {
        public const string ConfigResource = "Day10R7/day10_r7_config";
        public const string SnapshotResourceDir = "Day10R7/snapshots/";
        public const string TestSnapshotResourceDir = "Day10R7/testsnaps/";
        public static readonly float[] Speeds = { 1f, 2f, 3f };

        private static int cachedUseR7 = -1;

        public static string ArgValue(string key)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++)
                if (args[i] == key) return args[i + 1];
            return null;
        }

        public static bool HasArg(string key)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
                if (args[i] == key) return true;
            return false;
        }

        public static bool LegacyRequested => HasArg("-legacyDay10");

        // Normal Player start uses R7; Editor keeps legacy unless -r7. Legacy scenarios stay unchanged.
        public static bool UseR7
        {
            get
            {
                if (cachedUseR7 >= 0) return cachedUseR7 == 1;
                bool on;
                if (LegacyRequested) on = false;
                else if (HasArg("-r7") || HasArg("-r1212inspect")) on = true;
                else
                {
                    string scen = ArgValue("-r5scenario");
                    if (!string.IsNullOrEmpty(scen)) on = scen.StartsWith("r7", StringComparison.Ordinal) || scen.StartsWith("r1212", StringComparison.Ordinal) || scen.StartsWith("r1213", StringComparison.Ordinal) || scen.StartsWith("r1214", StringComparison.Ordinal);
                    else on = !Application.isEditor;
                }
                cachedUseR7 = on ? 1 : 0;
                return on;
            }
        }

        public static void ResetStatics() { cachedUseR7 = -1; }

        public static string FixtureName
        {
            get
            {
                string v = ArgValue("-r7Town");
                if (HasArg("-r1212inspect") && (string.IsNullOrEmpty(v) || v == "live")) return "test_r1212_inspect";
                if (string.IsNullOrEmpty(v) || v == "live") return null;
                return v;
            }
        }

        public static bool QuickFixture => !string.IsNullOrEmpty(FixtureName);

        public static int Seed
        {
            get
            {
                string v = ArgValue("-r7Seed");
                int n;
                if (!string.IsNullOrEmpty(v) && int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out n)) return n;
                return -1;
            }
        }

        public static string EndingSchemeOverride => ArgValue("-r7EndingScheme");
        public static bool EmptyAsBad => HasArg("-r7EmptyAsBad");

        public static float InitialSpeed
        {
            get
            {
                string v = ArgValue("-r7Speed");
                float f;
                if (!string.IsNullOrEmpty(v) && float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out f) && f > 0f)
                    return Mathf.Clamp(f, 0.25f, 4f);
                return 1f;
            }
        }

        public static string DebugOutDir => ArgValue("-r7out") ?? ArgValue("-r5out");

        public static global::Day10.Day10Config BuildConfig(bool ngPlus)
        {
            TextAsset ta = Resources.Load<TextAsset>(ConfigResource);
            var cfg = global::Day10.Day10Config.Load(ta != null ? ta.text : null);
            string scheme = EndingSchemeOverride;
            cfg.endingScheme = string.IsNullOrEmpty(scheme) ? "a4_destroy" : scheme;
            cfg.endingNgPlus = ngPlus;
            int seed = Seed;
            if (seed >= 0) cfg.seed = seed;
            return cfg;
        }
    }
}
