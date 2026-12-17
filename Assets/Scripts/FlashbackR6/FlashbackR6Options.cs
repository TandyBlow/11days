using System;
using UnityEngine;

namespace FlashbackR6
{
    public static class FlashbackR6Prefs
    {
        public const string ReduceMotionKey = "fb_reduce_motion";

        public static bool ReduceMotionSetting
        {
            get { return PlayerPrefs.GetInt(ReduceMotionKey, 0) == 1; }
            set { PlayerPrefs.SetInt(ReduceMotionKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }
    }

    public class FlashbackR6Options
    {
        public bool fxZoom = true;
        public bool fxLight = true;
        public bool fxParticles = true;
        public bool fxDissolve = true;
        public bool reduceMotion;
        public int startShot;
        public bool loop;
        public int debugDay;
        public string simMissingArt = "";
        public string simMissingAudio = "";
        public bool injectInput;
        public bool debugSkipCaptureBlackout;

        public static string ArgValue(string key)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (string.Equals(args[i], key, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
            return null;
        }

        public static bool HasArg(string key)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
                if (string.Equals(args[i], key, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        public static FlashbackR6Options FromCommandLine()
        {
            var o = new FlashbackR6Options();
            string fx = ArgValue("-fbR6FxOff");
            if (!string.IsNullOrEmpty(fx))
            {
                foreach (string raw in fx.Split(','))
                {
                    string n = raw.Trim().ToLowerInvariant();
                    if (n == "all") { o.fxZoom = o.fxLight = o.fxParticles = o.fxDissolve = false; }
                    else if (n == "zoom" || n == "camera") o.fxZoom = false;
                    else if (n == "light" || n == "grade" || n == "local") o.fxLight = false;
                    else if (n == "particles" || n == "motes") o.fxParticles = false;
                    else if (n == "dissolve") o.fxDissolve = false;
                }
            }
            o.reduceMotion = HasArg("-fbR6ReduceMotion") || FlashbackR6Prefs.ReduceMotionSetting;
            string shot = ArgValue("-fbR6Shot");
            int sh;
            if (!string.IsNullOrEmpty(shot) && int.TryParse(shot, out sh)) o.startShot = Mathf.Max(0, sh - 1);
            o.loop = HasArg("-fbR6Loop");
            string day = ArgValue("-fbR6Day");
            int d;
            if (!string.IsNullOrEmpty(day) && int.TryParse(day, out d)) o.debugDay = d;
            o.simMissingArt = ArgValue("-fbR6SimMissingArt") ?? "";
            o.simMissingAudio = ArgValue("-fbR6SimMissingAudio") ?? "";
            return o;
        }

        public FlashbackR6Options Clone()
        {
            return (FlashbackR6Options)MemberwiseClone();
        }

        public bool ArtMissing(string stem)
        {
            if (string.IsNullOrEmpty(simMissingArt)) return false;
            if (simMissingArt == "all") return true;
            string st = FlashbackR6Data.ArtStem(stem);
            foreach (string raw in simMissingArt.Split(','))
            {
                string t = raw.Trim();
                if (t.Length == 0) continue;
                if (string.Equals(FlashbackR6Data.ArtStem(t), st, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        public bool AudioMissing(string stem, string clip)
        {
            if (string.IsNullOrEmpty(simMissingAudio)) return false;
            if (simMissingAudio == "all") return true;
            string st = FlashbackR6Data.ArtStem(stem);
            foreach (string raw in simMissingAudio.Split(','))
            {
                string t = raw.Trim();
                if (t.Length == 0) continue;
                if (string.Equals(t, st, StringComparison.OrdinalIgnoreCase)) return true;
                if (string.Equals(t, clip, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }
    }
}
