using System.Collections.Generic;
using UnityEngine;

namespace FlashbackR6
{
    public class FlashbackR6Audio
    {
        private class Bed
        {
            public AudioSource src;
            public float level;
            public float target;
            public float speed;
        }

        private class CueSpec
        {
            public string clip;
            public float volume;
            public bool stopPen;
            public bool windFade;
            public bool wavesReturn;
        }

        private GameObject root;
        private AudioSource sea;
        private AudioSource wind;
        private AudioSource cicada;
        private AudioSource pen;
        private readonly List<AudioSource> foley = new List<AudioSource>();
        private readonly float[] foleyBase = new float[6];
        private int foleyCursor;
        private float penBase = 0.62f;
        private Bed seaBed, windBed, cicadaBed;
        private readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        private readonly List<string> loadedPaths = new List<string>();
        private FlashbackR6Options options;
        private FlashbackR6DayPlan plan;
        private float fade = 1f;
        private bool paused;
        private bool windFadeActive;
        private float windFadeFrom, windFadeTo, windFadeT, windFadeDur;
        private bool wavesActive;
        private float wavesFrom, wavesTo, wavesT, wavesDur;

        public readonly List<string> MissingClips = new List<string>();
        public readonly List<string> CueLog = new List<string>();
        public List<string> LoadedPaths { get { return loadedPaths; } }
        public float DuckFactor { get; private set; } = 1f;

        public void Begin(Transform parent, FlashbackR6DayPlan dayPlan, FlashbackR6Options opts)
        {
            plan = dayPlan;
            options = opts ?? new FlashbackR6Options();
            int day = plan.day;
            if (root == null)
            {
                root = new GameObject("[FlashbackR6Audio]");
                root.transform.SetParent(parent, false);
                sea = MakeSource("Sea", true);
                wind = MakeSource("Wind", true);
                cicada = MakeSource("Cicada", true);
                pen = MakeSource("Pen", false);
                for (int i = 0; i < 6; i++) foley.Add(MakeSource("Foley" + i, false));
                seaBed = new Bed { src = sea };
                windBed = new Bed { src = wind };
                cicadaBed = new Bed { src = cicada };
            }
            root.SetActive(true);
            MissingClips.Clear();
            CueLog.Clear();
            paused = false;
            fade = 0f;
            windFadeActive = false;
            wavesActive = false;

            AssignLoop(sea, LoadClip("Audio/Music/amb_sea", "amb_sea"));
            AssignLoop(wind, LoadClip("Audio/Music/amb_wind", "amb_wind"));
            AssignLoop(cicada, LoadClip("FlashbackR6/Audio/amb_cicada", "amb_cicada"));

            if (day == 4)
            {
                SetBed(seaBed, 0.50f); SetBed(windBed, 0.16f); SetBed(cicadaBed, 0.30f);
                DuckFactor = 0.50f;
            }
            else if (day == 6)
            {
                SetBed(seaBed, 0.28f); SetBed(windBed, 0.38f); SetBed(cicadaBed, 0f);
                DuckFactor = 0.32f;
            }
            else
            {
                SetBed(seaBed, 0.42f); SetBed(windBed, 0.30f); SetBed(cicadaBed, 0f);
                DuckFactor = 0.22f;
            }
            ApplyVolumes();
            if (AudioManager.Instance != null && DuckFactor < 0.999f)
                AudioManager.SetFlashbackDuck(DuckFactor);
        }

        private AudioSource MakeSource(string name, bool loop)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root.transform, false);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = loop;
            s.spatialBlend = 0f;
            s.volume = 0f;
            return s;
        }

        private void AssignLoop(AudioSource src, AudioClip clip)
        {
            if (src == null) return;
            src.Stop();
            src.clip = clip;
            src.loop = true;
            if (clip != null) src.Play();
        }

        private void SetBed(Bed bed, float level)
        {
            bed.level = level;
            bed.target = level;
            bed.speed = 0f;
        }

        private AudioClip LoadClip(string resource, string key)
        {
            if (clips.TryGetValue(resource, out AudioClip cached)) return cached;
            if (options != null && options.AudioMissing("", key))
            {
                MissingClips.Add(key);
                Debug.LogWarning("[FlashbackR6] missing audio (simulated): " + key);
                clips[resource] = null;
                return null;
            }
            AudioClip clip = Resources.Load<AudioClip>(resource);
            if (clip == null)
            {
                MissingClips.Add(key);
                Debug.LogWarning("[FlashbackR6] missing audio clip: " + resource);
                clips[resource] = null;
                return null;
            }
            clips[resource] = clip;
            loadedPaths.Add(resource);
            return clip;
        }

        private CueSpec CueFor(int dayValue, int shotIndex)
        {
            if (dayValue == 4)
            {
                if (shotIndex == 0) return new CueSpec { clip = "amb_grass_wind", volume = 0.50f };
                if (shotIndex == 1) return new CueSpec { clip = "foley_pen_wood", volume = 0.68f };
                if (shotIndex == 2) return new CueSpec { clip = "foley_cloth", volume = 0.60f };
            }
            else if (dayValue == 6)
            {
                if (shotIndex == 0) return new CueSpec { clip = "foley_window_knock", volume = 0.62f };
                if (shotIndex == 1) return new CueSpec { clip = "foley_pen_scratch", volume = 0.62f };
                if (shotIndex == 2) return new CueSpec { clip = "foley_pen_stop", volume = 0.62f, stopPen = true };
                if (shotIndex == 3) return new CueSpec { clip = "foley_door_hinge", volume = 0.66f };
            }
            else if (dayValue == 8)
            {
                if (shotIndex == 0) return new CueSpec { clip = "foley_curtain", volume = 0.58f };
                if (shotIndex == 1) return new CueSpec { clip = "foley_dry_leaves", volume = 0.58f };
                if (shotIndex == 2) return new CueSpec { clip = "foley_fire_soft", volume = 0.64f };
                if (shotIndex == 3) return new CueSpec { clip = "", windFade = true };
                if (shotIndex == 4) return new CueSpec { clip = "", wavesReturn = true };
            }
            return null;
        }

        public void OnShotEntered(int shotIndex)
        {
            int day = plan != null ? plan.day : 0;
            if (day == 4)
            {
                if (shotIndex == 1) { SetTarget(cicadaBed, 0.10f, 0.4f); SetTarget(windBed, 0.12f, 0.4f); SetTarget(seaBed, 0.44f, 0.4f); }
                else if (shotIndex == 2) { SetTarget(cicadaBed, 0.15f, 0.4f); SetTarget(windBed, 0.20f, 0.4f); SetTarget(seaBed, 0.50f, 0.4f); }
            }
            else if (day == 6)
            {
                if (shotIndex == 1) { SetTarget(windBed, 0.50f, 0.5f); SetTarget(seaBed, 0.24f, 0.5f); }
                else if (shotIndex == 2) { SetTarget(windBed, 0.34f, 0.35f); SetTarget(seaBed, 0.24f, 0.35f); }
                else if (shotIndex == 3) { SetTarget(windBed, 0.34f, 0.35f); SetTarget(seaBed, 0.30f, 0.35f); }
            }
        }

        private void SetTarget(Bed bed, float target, float seconds)
        {
            if (bed == null) return;
            bed.target = target;
            bed.speed = Mathf.Abs(target - bed.level) / Mathf.Max(0.05f, seconds);
        }

        public void OnCue(int shotIndex, float elapsed)
        {
            if (plan == null || shotIndex < 0 || shotIndex >= plan.shots.Length) return;
            int day = plan.day;
            CueSpec spec = CueFor(day, shotIndex);
            if (spec == null) return;
            if (spec.stopPen && pen != null) pen.Stop();
            if (spec.windFade)
            {
                windFadeActive = true;
                windFadeFrom = windBed.level;
                windFadeTo = 0.05f;
                windFadeT = 0f;
                windFadeDur = 3.4f;
                windBed.target = 0.05f; windBed.level = windFadeFrom; windBed.speed = 0f;
                CueLog.Add(day + "/" + shotIndex + " t=" + elapsed.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " windFade");
            }
            if (spec.wavesReturn)
            {
                wavesActive = true;
                wavesFrom = seaBed.level;
                wavesTo = 0.72f;
                wavesT = 0f;
                wavesDur = 1.4f;
                seaBed.target = 0.55f; seaBed.level = wavesFrom; seaBed.speed = 0f;
                SetTarget(windBed, 0.05f, 0.6f);
                CueLog.Add(day + "/" + shotIndex + " t=" + elapsed.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " wavesReturn");
            }
            if (string.IsNullOrEmpty(spec.clip)) return;
            string key = spec.clip;
            string stem = FlashbackR6Data.ArtStem(plan.shots[shotIndex].file);
            if (options != null && options.AudioMissing(stem, key))
            {
                MissingClips.Add(key);
                CueLog.Add(day + "/" + shotIndex + " " + key + " MISSING");
                Debug.LogWarning("[FlashbackR6] missing audio (simulated) " + stem + " " + key);
                return;
            }
            AudioClip clip = LoadClip("FlashbackR6/Audio/" + key, key);
            if (clip == null)
            {
                CueLog.Add(day + "/" + shotIndex + " " + key + " MISSING");
                return;
            }
            if (key == "foley_pen_scratch")
            {
                pen.Stop();
                pen.clip = clip;
                pen.loop = false;
                penBase = spec.volume;
                pen.volume = Effective(penBase, true);
                pen.time = 0f;
                pen.Play();
            }
            else
            {
                int idx = foleyCursor;
                AudioSource src = foley[idx];
                foleyCursor = (foleyCursor + 1) % foley.Count;
                src.Stop();
                src.clip = clip;
                src.loop = false;
                src.pitch = 1f;
                foleyBase[idx] = spec.volume;
                src.volume = Effective(spec.volume, true);
                src.time = 0f;
                src.Play();
            }
            CueLog.Add(day + "/" + shotIndex + " t=" + elapsed.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " " + key);
        }

        public void OnLoop()
        {
            if (pen != null) pen.Stop();
            for (int i = 0; i < foley.Count; i++) foley[i].Stop();
            windFadeActive = false;
            wavesActive = false;
            CueLog.Add("loop");
        }

        public void Tick(float dt)
        {
            if (paused) return;
            TickBed(seaBed, dt);
            TickBed(windBed, dt);
            TickBed(cicadaBed, dt);
            if (windFadeActive)
            {
                windFadeT += dt;
                float k = Mathf.Clamp01(windFadeT / windFadeDur);
                windBed.level = Mathf.Lerp(windFadeFrom, windFadeTo, FlashbackR6Data.Smooth(k));
                if (k >= 1f) windFadeActive = false;
            }
            if (wavesActive)
            {
                wavesT += dt;
                float k = Mathf.Clamp01(wavesT / wavesDur);
                seaBed.level = Mathf.Lerp(wavesFrom, wavesTo, FlashbackR6Data.Smooth(k));
                if (k >= 1f) wavesActive = false;
            }
            ApplyVolumes();
        }

        private void TickBed(Bed bed, float dt)
        {
            if (bed == null || bed.speed <= 0f) return;
            bed.level = Mathf.MoveTowards(bed.level, bed.target, bed.speed * dt);
            if (Mathf.Approximately(bed.level, bed.target)) bed.speed = 0f;
        }

        private float Effective(float level, bool foleyCue)
        {
            float m = AudioManager.MasterVolume;
            if (foleyCue) m *= AudioManager.SfxVolume;
            return Mathf.Clamp01(level * m * fade);
        }

        private void ApplyVolumes()
        {
            if (sea != null) sea.volume = Effective(seaBed.level, false);
            if (wind != null) wind.volume = Effective(windBed.level, false);
            if (cicada != null) cicada.volume = Effective(cicadaBed.level, false);
            if (pen != null && pen.isPlaying) pen.volume = Effective(penBase, true);
            for (int i = 0; i < foley.Count; i++)
                if (foley[i].isPlaying) foley[i].volume = Effective(foleyBase[i], true);
        }

        public void SetFade(float alpha)
        {
            fade = Mathf.Clamp01(alpha);
            ApplyVolumes();
        }

        public void Pause()
        {
            if (paused) return;
            paused = true;
            PauseSource(sea); PauseSource(wind); PauseSource(cicada); PauseSource(pen);
            for (int i = 0; i < foley.Count; i++) PauseSource(foley[i]);
        }

        public void Resume()
        {
            if (!paused) return;
            paused = false;
            UnpauseSource(sea); UnpauseSource(wind); UnpauseSource(cicada); UnpauseSource(pen);
            for (int i = 0; i < foley.Count; i++) UnpauseSource(foley[i]);
        }

        private static void PauseSource(AudioSource s)
        {
            if (s != null && s.isPlaying) s.Pause();
        }

        private static void UnpauseSource(AudioSource s)
        {
            if (s != null) s.UnPause();
        }

        public void StopAndRelease()
        {
            if (root != null)
            {
                if (sea != null) sea.Stop();
                if (wind != null) wind.Stop();
                if (cicada != null) cicada.Stop();
                if (pen != null) pen.Stop();
                for (int i = 0; i < foley.Count; i++) foley[i].Stop();
            }
            if (AudioManager.Instance != null && DuckFactor < 0.999f)
                AudioManager.SetFlashbackDuck(1f);
            DuckFactor = 1f;
            foreach (var kv in clips)
                if (kv.Value != null && kv.Key.StartsWith("FlashbackR6/")) Resources.UnloadAsset(kv.Value);
            clips.Clear();
        }

        public void Dispose()
        {
            StopAndRelease();
            if (root != null)
            {
                Object.Destroy(root);
                root = null;
                sea = wind = cicada = pen = null;
                foley.Clear();
            }
        }

        public string DebugSummary()
        {
            return "missing=" + string.Join(",", MissingClips.ToArray()) + " loaded=" + loadedPaths.Count +
                   " cues=" + CueLog.Count + " paused=" + paused;
        }
    }
}
