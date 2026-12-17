using System;
using UnityEngine;

namespace FlashbackR6
{
    public static class FlashbackR6Runtime
    {
        public static FlashbackR6Player Player { get { return player; } }
        public static bool IsShowing { get { return player != null && player.Showing; } }
        public static FlashbackFinishReason LastOutcome { get; private set; }
        public static bool LastFellBack { get; private set; }
        public static string LastFallbackReason { get; private set; } = "";
        public static int ShowRequests { get; private set; }
        public static int ShowStarts { get; private set; }
        public static int ShowFinishes { get; private set; }
        public static int DuplicateIgnored { get; private set; }
        private static FlashbackR6Player player;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            player = null;
            LastOutcome = FlashbackFinishReason.None;
            LastFellBack = false;
            LastFallbackReason = "";
            ShowRequests = 0;
            ShowStarts = 0;
            ShowFinishes = 0;
            DuplicateIgnored = 0;
            FlashbackR6Player.BackgroundPauseEnabled = true;
            FlashbackR6Data.ResetCache();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoShowcaseFromArgs()
        {
            if (FlashbackR6Options.HasArg("-fbR6scenario")) return;
            string dayArg = FlashbackR6Options.ArgValue("-fbR6Day");
            if (string.IsNullOrEmpty(dayArg)) dayArg = FlashbackR6Options.ArgValue("-fbR6Showcase");
            int day;
            if (string.IsNullOrEmpty(dayArg) || !int.TryParse(dayArg, out day)) return;
            if (day != 4 && day != 6 && day != 8) return;
            FlashbackR6Options opts = FlashbackR6Options.FromCommandLine();
            FlashbackR6Player p = EnsurePlayer();
            if (p != null) p.ScheduleAutoShow(day, opts);
        }

        public static FlashbackR6Player EnsurePlayer()
        {
            if (player != null) return player;
            if (!Application.isPlaying) return null;
            FlashbackR6Player existing = UnityEngine.Object.FindObjectOfType<FlashbackR6Player>();
            if (existing != null)
            {
                player = existing;
                return player;
            }
            var go = new GameObject("[FlashbackR6]");
            UnityEngine.Object.DontDestroyOnLoad(go);
            player = go.AddComponent<FlashbackR6Player>();
            return player;
        }

        public static bool IsAvailableFor(int day)
        {
            if (FreeBuildMode.Active) return false;
            if (day != 4 && day != 6 && day != 8) return false;
            FlashbackR6DayPlan plan;
            return FlashbackR6Data.TryLoadDay(day, out plan);
        }

        public static bool TryShow(int day, Action<FlashbackFinishReason> onDone, FlashbackR6Options overrideOptions = null)
        {
            ShowRequests++;
            if (IsShowing)
            {
                DuplicateIgnored++;
                Debug.LogWarning("[FlashbackR6] 已在播放，忽略重复触发 day=" + day);
                return false;
            }
            if (FreeBuildMode.Active) return false;
            FlashbackR6Options opts = overrideOptions ?? FlashbackR6Options.FromCommandLine();
            FlashbackR6DayPlan plan;
            if (!FlashbackR6Data.TryLoadDay(day, out plan))
            {
                LastFellBack = true;
                LastFallbackReason = "timeline-missing day=" + day;
                return false;
            }
            if (opts.startShot < 0 || opts.startShot >= plan.shots.Length) opts.startShot = 0;
            FlashbackR6Shot first = plan.shots[opts.startShot];
            if (opts.ArtMissing(FlashbackR6Data.ArtStem(first.file)))
            {
                LastFellBack = true;
                LastFallbackReason = "art-missing " + FlashbackR6Data.ArtStem(first.file);
                return false;
            }
            FlashbackR6Player p = EnsurePlayer();
            if (p == null) return false;
            bool ok = p.BeginShow(plan, opts, reason =>
            {
                LastOutcome = reason;
                LastFellBack = reason == FlashbackFinishReason.Fallback;
                if (LastFellBack) LastFallbackReason = "runtime-missing " + p.LastMissingArt;
                ShowFinishes++;
                if (onDone != null) onDone(reason);
            });
            if (ok) ShowStarts++;
            return ok;
        }

        public static bool DebugStartShowcase(int day, FlashbackR6Options opts, Action<FlashbackFinishReason> onDone = null)
        {
            return TryShow(day, onDone, opts);
        }

        public static void Abort()
        {
            if (player != null && player.Showing) player.DebugRequestFinish(FlashbackFinishReason.Aborted);
        }
    }
}
