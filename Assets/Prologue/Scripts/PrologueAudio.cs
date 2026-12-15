// PrologueAudio.cs
using UnityEngine;

// 序章声音：Dive/Rise/Cloud/Dawn 单次播放，ShoreLoop 循环并由闷转亮
public class PrologueAudio : MonoBehaviour
{
    public const float DiveGain = 0.75f;
    public const float ShoreGain = 0.66f;
    public const float RiseGain = 0.80f;
    public const float CloudGain = 0.72f;
    public const float DawnGain = 0.85f;

    private AudioSource oneShot;
    private AudioSource shore;
    private AudioLowPassFilter shoreLow;
    private AudioClip diveClip, shoreClip, riseClip, cloudClip, dawnClip;
    private float shoreTimer, shoreFadeDur, shoreDelay;
    private bool shoreFading;
    public bool ShoreScheduled => shoreFading;
    public int DiveCount, RiseCount, CloudCount, DawnCount;
    public float ShoreVolume => shore != null ? shore.volume : 0f;
    public float ShoreCutoff => shoreLow != null ? shoreLow.cutoffFrequency : 0f;

    private void Awake()
    {
        oneShot = gameObject.AddComponent<AudioSource>();
        oneShot.playOnAwake = false;
        oneShot.loop = false;
        oneShot.spatialBlend = 0f;
        oneShot.volume = 1f;
        var shoreGo = new GameObject("Shore");
        shoreGo.transform.SetParent(transform, false);
        shore = shoreGo.AddComponent<AudioSource>();
        shore.playOnAwake = false;
        shore.loop = true;
        shore.spatialBlend = 0f;
        shore.volume = 0f;
        shoreLow = shoreGo.AddComponent<AudioLowPassFilter>();
        shoreLow.cutoffFrequency = 420f;
        shoreLow.lowpassResonanceQ = 0.8f;
        diveClip = Resources.Load<AudioClip>("Prologue/Audio/Dive");
        shoreClip = Resources.Load<AudioClip>("Prologue/Audio/ShoreLoop");
        riseClip = Resources.Load<AudioClip>("Prologue/Audio/Rise");
        cloudClip = Resources.Load<AudioClip>("Prologue/Audio/Cloud");
        dawnClip = Resources.Load<AudioClip>("Prologue/Audio/Dawn");
    }

    // 菜单点击确认时立即响 Dive，ShoreLoop 在黑场前后由闷转亮
    public static void BeginDiveFromMenu()
    {
        PrologueAudio a = PrologueHost.EnsureAudio();
        if (a == null) return;
        AudioManager.BeginPrologueMute();
        a.PlayDive();
        a.ScheduleShore(3.25f, 3.2f);
    }

    public static void StopAllStatic()
    {
        if (PrologueHost.Instance != null) PrologueHost.Instance.Audio.StopAll();
    }

    public void PlayDive()
    {
        if (diveClip == null) return;
        DiveCount++;
        oneShot.PlayOneShot(diveClip, DiveGain);
    }

    public void ScheduleShore(float delay, float fadeDur)
    {
        if (shoreClip == null) return;
        shoreDelay = Mathf.Max(0f, delay);
        shoreFadeDur = Mathf.Max(0.05f, fadeDur);
        shoreTimer = 0f;
        shore.clip = shoreClip;
        shore.loop = true;
        shore.volume = 0f;
        shoreLow.cutoffFrequency = 420f;
        if (!shore.isPlaying) shore.Play();
        shoreFading = true;
    }

    public void PlayRise()
    {
        if (riseClip == null) return;
        RiseCount++;
        oneShot.PlayOneShot(riseClip, RiseGain);
    }

    public void PlayCloud()
    {
        if (cloudClip == null) return;
        CloudCount++;
        oneShot.PlayOneShot(cloudClip, CloudGain);
    }

    public void PlayDawn()
    {
        if (dawnClip == null) return;
        DawnCount++;
        oneShot.PlayOneShot(dawnClip, DawnGain);
    }

    public void StopAll()
    {
        shoreFading = false;
        if (shore != null) { shore.Stop(); shore.volume = 0f; }
        if (shoreLow != null) shoreLow.cutoffFrequency = 420f;
        if (oneShot != null) oneShot.Stop();
    }

    public void StopShore()
    {
        shoreFading = false;
        if (shore != null) { shore.Stop(); shore.volume = 0f; }
        if (shoreLow != null) shoreLow.cutoffFrequency = 420f;
    }

    private void Update()
    {
        if (!shoreFading || shore == null) return;
        shoreTimer += Time.unscaledDeltaTime;
        if (shoreTimer < shoreDelay) return;
        float k = Mathf.Clamp01((shoreTimer - shoreDelay) / shoreFadeDur);
        float e = k * k * (3f - 2f * k);
        shore.volume = ShoreGain * e;
        shoreLow.cutoffFrequency = Mathf.Exp(Mathf.Lerp(Mathf.Log(420f), Mathf.Log(22000f), e));
        if (k >= 1f) shoreFading = false;
    }
}
