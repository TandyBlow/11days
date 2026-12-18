using UnityEngine;

namespace Day10R7
{
    // R7.2 opening audio layer: separate music/sfx sources honoring player volume prefs.
    public class R72Audio : MonoBehaviour
    {
        AudioSource focusSrc, floodSrc, sfxSrc;
        AudioClip focusClip, knock1, knock2, breakClip, surgeClip, floodClip, chimeClip;
        bool focusOn, floodOn;
        float focusCov, floodGain = 1f;
        float surgeAt = -1f;

        public bool FocusStarted => focusOn;
        public bool FloodStarted => floodOn;
        public float FocusVolume => focusSrc != null ? focusSrc.volume : 0f;

        public void Setup()
        {
            focusClip = Resources.Load<AudioClip>("Day10R7/AudioR72/01_focus_loop");
            knock1 = Resources.Load<AudioClip>("Day10R7/AudioR72/02_knock");
            knock2 = Resources.Load<AudioClip>("Day10R7/AudioR72/03_knock_heavy");
            breakClip = Resources.Load<AudioClip>("Day10R7/AudioR72/04_door_break");
            surgeClip = Resources.Load<AudioClip>("Day10R7/AudioR72/05_surge");
            floodClip = Resources.Load<AudioClip>("Day10R7/AudioR72/06_flood_loop");
            chimeClip = Resources.Load<AudioClip>("Day10R7/AudioR72/chime");
            focusSrc = Make("R72Focus", true);
            floodSrc = Make("R72Flood", true);
            sfxSrc = Make("R72Sfx", false);
        }

        AudioSource Make(string name, bool loop)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = loop;
            s.spatialBlend = 0f;
            s.volume = 1f;
            return s;
        }

        static float SfxScale(float gain) { return Mathf.Clamp01(gain * AudioManager.SfxVolume * AudioManager.MasterVolume); }
        static float MusicScale(float gain) { return Mathf.Clamp01(gain * AudioManager.MusicVolume * AudioManager.MasterVolume); }

        public void StartFocusLoop()
        {
            if (focusOn || focusSrc == null || focusClip == null) return;
            focusOn = true;
            focusSrc.clip = focusClip;
            focusSrc.loop = true;
            focusSrc.volume = 0f;
            focusSrc.time = 0f;
            focusSrc.Play();
        }

        public void SetFocusCoverage(float cov)
        {
            focusCov = Mathf.Clamp01(cov);
        }

        public void StopFocusLoop()
        {
            focusOn = false;
            if (focusSrc != null) { focusSrc.Stop(); focusSrc.clip = null; }
        }

        public void PlayKnock(int which)
        {
            AudioClip c = which == 1 ? knock1 : knock2;
            if (c == null || sfxSrc == null) return;
            sfxSrc.PlayOneShot(c, SfxScale(which == 1 ? 1.08f : 1.12f));
        }

        public void PlayChime()
        {
            if (chimeClip == null || sfxSrc == null) return;
            sfxSrc.PlayOneShot(chimeClip, SfxScale(0.9f));
        }

        public void PlayAuxSfx(string name, float gain)
        {
            AudioClip c = Resources.Load<AudioClip>("Audio/Sfx/" + name);
            if (c == null || sfxSrc == null) return;
            sfxSrc.PlayOneShot(c, SfxScale(gain));
        }

        public void PlayBreakSequence(float floodGainScale = 1f)
        {
            StopFocusLoop();
            if (sfxSrc != null && breakClip != null) sfxSrc.PlayOneShot(breakClip, SfxScale(1.05f));
            surgeAt = Time.unscaledTime + 0.04f;
            floodGain = Mathf.Clamp01(floodGainScale);
            if (floodSrc != null && floodClip != null && !floodOn)
            {
                floodOn = true;
                floodSrc.clip = floodClip;
                floodSrc.loop = true;
                floodSrc.time = 0f;
                floodSrc.volume = 0f;
                floodSrc.Play();
            }
        }

        public void StopFlood()
        {
            floodOn = false;
            surgeAt = -1f;
            if (floodSrc != null) { floodSrc.Stop(); floodSrc.clip = null; }
        }

        public void StopAll()
        {
            StopFocusLoop();
            StopFlood();
            if (sfxSrc != null) sfxSrc.Stop();
        }

        void Update()
        {
            float udt = Time.unscaledDeltaTime;
            if (focusOn && focusSrc != null)
            {
                float k = Mathf.Pow(Mathf.Clamp01(focusCov / 0.75f), 1.25f);
                float target = MusicScale(Mathf.Lerp(0.04f, 0.95f, k));
                focusSrc.volume = Mathf.MoveTowards(focusSrc.volume, target, udt * 1.8f);
            }
            if (floodOn && floodSrc != null)
            {
                float target = MusicScale(0.95f * floodGain);
                floodSrc.volume = Mathf.MoveTowards(floodSrc.volume, target, udt * 4f);
            }
            if (surgeAt >= 0f && Time.unscaledTime >= surgeAt)
            {
                surgeAt = -1f;
                if (sfxSrc != null && surgeClip != null) sfxSrc.PlayOneShot(surgeClip, SfxScale(1.0f));
            }
        }
    }

    // R7.2 midnight screen grade; overlay HUD renders after OnRenderImage so UI stays clean.
    public class R72NightGrade : MonoBehaviour
    {
        Material mat;
        public float strength = 1f;

        void Ensure()
        {
            if (mat != null) return;
            Shader sh = Resources.Load<Shader>("Shaders/R72Night");
            if (sh != null) mat = new Material(sh);
        }

        void OnRenderImage(RenderTexture src, RenderTexture dst)
        {
            Ensure();
            if (mat == null) { Graphics.Blit(src, dst); return; }
            mat.SetFloat("_Strength", strength);
            Graphics.Blit(src, dst, mat);
        }

        void OnDestroy()
        {
            if (mat != null) Destroy(mat);
        }
    }

    // Soft knee limiter on the final mix; ceiling ~0.92, never hard clips.
    public class R72SoftLimiter : MonoBehaviour
    {
        public float knee = 0.78f;
        public float ceiling = 0.94f;
        public long processed;

        void OnAudioFilterRead(float[] data, int channels)
        {
            float range = ceiling - knee;
            for (int i = 0; i < data.Length; i++)
            {
                float x = data[i];
                float a = x < 0f ? -x : x;
                if (a > knee)
                {
                    float y = knee + range * (float)System.Math.Tanh((a - knee) / range);
                    data[i] = x < 0f ? -y : y;
                }
            }
            processed += data.Length;
        }
    }
}
