// AudioManager.cs
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 全流程音频：音乐交叉淡入、环境声、音效池、音量设置。
/// 所有资源在 Resources/Audio 下，由 Tools/audio_gen.py 程序化生成（无第三方授权问题）。
/// </summary>
public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    public const string KeyMaster = "vol_master";
    public const string KeyMusic = "vol_music";
    public const string KeySfx = "vol_sfx";

    private const float MusicGain = 0.60f;
    private const float AmbienceGain = 0.55f;

    private AudioSource musicA;
    private AudioSource musicB;
    private AudioSource ambienceSource;
    private AudioSource[] sfxSources;
    private int sfxCursor;
    private bool musicAIsCurrent = true;
    private float musicFadeToken;
    private string currentMusicName;
    private float pendingMenuMusicDelay;
    private readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (Instance != null) return;
        var go = new GameObject("[AudioManager]");
        go.AddComponent<AudioManager>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
        BuildSources();
        SceneManager.sceneLoaded += HandleSceneLoaded;
        GameManager.OnDayStart += HandleDayStart;
        GameManager.OnDayEnd += HandleDayEnd;
    }

    private void Start()
    {
        // 直接从游戏场景进入 Play Mode 时，sceneLoaded 早于本对象创建，补一次场景音频。
        if (currentMusicName == null)
        {
            HandleSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }
    }

    private void OnDestroy()
    {
        if (Instance != this) return;
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        GameManager.OnDayStart -= HandleDayStart;
        GameManager.OnDayEnd -= HandleDayEnd;
    }

    private void BuildSources()
    {
        musicA = NewSource("MusicA", true);
        musicB = NewSource("MusicB", true);
        ambienceSource = NewSource("Ambience", true);
        sfxSources = new AudioSource[10];
        for (int i = 0; i < sfxSources.Length; i++) sfxSources[i] = NewSource("Sfx" + i, false);
    }

    private AudioSource NewSource(string name, bool loop)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var src = go.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.loop = loop;
        src.spatialBlend = 0f;
        return src;
    }

    // ------------------------------------------------------------------ volume
    public static float MasterVolume => PlayerPrefs.GetFloat(KeyMaster, 0.9f);
    public static float MusicVolume => PlayerPrefs.GetFloat(KeyMusic, 0.7f);
    public static float SfxVolume => PlayerPrefs.GetFloat(KeySfx, 0.9f);

    public void SetVolumes(float master, float music, float sfx)
    {
        PlayerPrefs.SetFloat(KeyMaster, Mathf.Clamp01(master));
        PlayerPrefs.SetFloat(KeyMusic, Mathf.Clamp01(music));
        PlayerPrefs.SetFloat(KeySfx, Mathf.Clamp01(sfx));
        PlayerPrefs.Save();
        ApplyMusicVolume();
        ambienceSource.volume = AmbienceGain * MasterVolume * 0.5f;
    }

    private float MusicTargetVolume => MusicGain * MasterVolume * MusicVolume;

    private void ApplyMusicVolume()
    {
        float v = MusicTargetVolume;
        if (musicAIsCurrent)
        {
            musicA.volume = v;
            musicB.volume = 0f;
        }
        else
        {
            musicB.volume = v;
            musicA.volume = 0f;
        }
    }

    // ------------------------------------------------------------------ sfx
    public static void PlaySfx(string clipName, float volume = 1f, float pitch = 1f)
    {
        if (Instance != null) Instance.PlaySfxInternal(clipName, volume, pitch);
    }

    private void PlaySfxInternal(string clipName, float volume, float pitch)
    {
        AudioClip clip = LoadClip("Audio/Sfx/", clipName);
        if (clip == null) return;

        var src = sfxSources[sfxCursor];
        sfxCursor = (sfxCursor + 1) % sfxSources.Length;
        src.pitch = pitch;
        src.volume = Mathf.Clamp01(volume) * SfxVolume * MasterVolume;
        src.clip = clip;
        src.Play();
    }

    // ------------------------------------------------------------------ music
    public static void PlayMusic(string clipName, float fade = 1.5f)
    {
        if (Instance != null) Instance.PlayMusicInternal(clipName, fade);
    }

    public static void PlayAmbience(string clipName, float volume = 0.5f, float fade = 2f)
    {
        if (Instance != null) Instance.PlayAmbienceInternal(clipName, volume, fade);
    }

    private void PlayMusicInternal(string clipName, float fade)
    {
        if (clipName == currentMusicName) return;
        AudioClip clip = LoadClip("Audio/Music/", clipName);
        if (clip == null) return;

        currentMusicName = clipName;
        AudioSource from = musicAIsCurrent ? musicA : musicB;
        AudioSource to = musicAIsCurrent ? musicB : musicA;
        musicAIsCurrent = !musicAIsCurrent;

        to.clip = clip;
        to.loop = true;
        to.volume = 0f;
        to.Play();

        musicFadeToken += 1f;
        StartCoroutine(Crossfade(from, to, fade, musicFadeToken));
    }

    private IEnumerator Crossfade(AudioSource from, AudioSource to, float duration, float token)
    {
        float target = MusicTargetVolume;
        float fromStart = from.volume;
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            if (token != musicFadeToken) yield break;
            float k = Mathf.Clamp01(t / Mathf.Max(0.01f, duration));
            to.volume = target * k;
            from.volume = fromStart * (1f - k);
            yield return null;
        }
        to.volume = target;
        from.Stop();
        from.clip = null;
    }

    private void PlayAmbienceInternal(string clipName, float volume, float fade)
    {
        if (ambienceSource.clip != null && ambienceSource.clip.name == clipName) return;
        AudioClip clip = LoadClip("Audio/Music/", clipName);
        if (clip == null) return;
        ambienceSource.clip = clip;
        ambienceSource.loop = true;
        ambienceSource.volume = 0f;
        ambienceSource.Play();
        StartCoroutine(FadeAmbience(volume * AmbienceGain * MasterVolume * 0.5f, fade));
    }

    private IEnumerator FadeAmbience(float target, float duration)
    {
        float start = ambienceSource.volume;
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            ambienceSource.volume = Mathf.Lerp(start, target, Mathf.Clamp01(t / Mathf.Max(0.01f, duration)));
            yield return null;
        }
        ambienceSource.volume = target;
    }

    // ------------------------------------------------------------------ scene flow
    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        HookButtons();
        string name = scene.name;
        if (name == "MainMenu" || name == "SplashScene")
        {
            ambienceSource.Stop();
            PlayAmbienceInternal("amb_sea", 0.5f, 2.5f);
            if (pendingMenuMusicDelay > 0f)
            {
                float delay = pendingMenuMusicDelay;
                pendingMenuMusicDelay = 0f;
                StartCoroutine(PlayMusicAfter("music_menu", delay, 2f));
            }
            else
            {
                PlayMusicInternal("music_menu", 2.2f);
            }
            return;
        }

        if (name == "SampleScene")
        {
            PlayAmbienceInternal("amb_sea", 0.55f, 2.5f);
            GameManager gm = GameManager.Instance;
            if (gm != null && gm.CurrentState == GameState.Finale) return;
            PlayMusicInternal(MusicForDay(gm != null ? gm.day : 1), 2.5f);
        }
    }

    private IEnumerator PlayMusicAfter(string clipName, float delay, float fade)
    {
        currentMusicName = null;
        yield return new WaitForSecondsRealtime(delay);
        PlayMusicInternal(clipName, fade);
    }

    private static string MusicForDay(int day)
    {
        if (day >= 6) return "music_unease";
        return "music_day";
    }

    private void HandleDayStart(int day)
    {
        PlaySfxInternal("day_start", 0.55f, 1f);
        if (GameManager.Instance != null && GameManager.Instance.CurrentState == GameState.Finale) return;
        PlayMusicInternal(day >= 6 ? "music_unease" : "music_day", 2.0f);
    }

    private void HandleDayEnd(int day)
    {
        PlaySfxInternal("day_end", 0.7f, 1f);
    }

    // ------------------------------------------------------------------ finale
    public void BeginFinale()
    {
        PlaySfxInternal("finale_start", 0.9f, 1f);
        PlayMusicInternal("music_finale", 1.2f);
        PlayAmbienceInternal("amb_wind", 0.35f, 3f);
    }

    public void PlayEndingSting(string ending)
    {
        string clip = ending == "true" ? "sting_true" : ending == "bad" ? "sting_bad" : "sting_good";
        AudioClip loaded = LoadClip("Audio/Music/", clip);
        float length = loaded != null ? loaded.length : 12f;

        musicFadeToken += 1f;
        StartCoroutine(FadeOutMusic(1.5f));
        StartCoroutine(PlaySting(loaded, length));
        pendingMenuMusicDelay = length * 0.8f;
    }

    private IEnumerator FadeOutMusic(float duration)
    {
        AudioSource a = musicA;
        AudioSource b = musicB;
        float va = a.volume;
        float vb = b.volume;
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            float k = 1f - Mathf.Clamp01(t / duration);
            a.volume = va * k;
            b.volume = vb * k;
            yield return null;
        }
        a.Stop();
        b.Stop();
        currentMusicName = null;
    }

    private IEnumerator PlaySting(AudioClip clip, float length)
    {
        if (clip == null) yield break;
        AudioSource src = musicAIsCurrent ? musicA : musicB;
        musicAIsCurrent = !musicAIsCurrent;
        src.clip = clip;
        src.loop = false;
        src.volume = MusicTargetVolume * 0.9f;
        src.Play();
        yield return new WaitForSecondsRealtime(length);
        src.Stop();
    }

    // ------------------------------------------------------------------ helpers
    private AudioClip LoadClip(string folder, string clipName)
    {
        string key = folder + clipName;
        if (clips.TryGetValue(key, out AudioClip cached)) return cached;
        AudioClip clip = Resources.Load<AudioClip>(key);
        clips[key] = clip;
        if (clip == null) Debug.LogWarning("[AudioManager] 缺少音频资源: " + key);
        return clip;
    }

    private void HookButtons()
    {
        // Button 之外，Toggle / Slider 也应该有点击音
        foreach (Selectable selectable in FindObjectsOfType<Selectable>(true))
        {
            if (selectable.GetComponent<UiSound>() == null) selectable.gameObject.AddComponent<UiSound>();
        }
    }
}
