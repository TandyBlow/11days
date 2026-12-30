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
    public const string KeyMasterMute = "vol_master_mute";
    public const string KeyMusicMute = "vol_music_mute";
    public const string KeySfxMute = "vol_sfx_mute";
    public const string KeyVoiceMute = "vol_voice_mute";

    private const float MusicGain = 0.60f;
    private const float AmbienceGain = 1.0f;

    private AudioSource musicA;
    private AudioSource musicB;
    private AudioSource ambienceSource;
    private AudioSource ambienceBirds;
    private AudioSource ambienceWind;
    private AudioSource heartbeatSource;
    private AudioSource voiceSource;
    private AudioSource[] sfxSources;
    private float heartbeatTarget;
    private float heartbeatPitchTarget = 1f;
    private bool heartbeatWanted;
    private float musicDuck = 1f;
    private float flashbackDuck = 1f;
    private AudioLowPassFilter musicLowA;
    private AudioLowPassFilter musicLowB;
    private float panelDuckK;
    private float panelDuckTarget;
    private const float PanelDuckFactor = 0.7079458f;
    public static event System.Action<string, float, float> SfxPlayed;
    private int duckToken;
    private int sfxCursor;
    private bool musicAIsCurrent = true;
    private float musicFadeToken;
    private string currentMusicName;
    private bool prologueMute;
    private float pendingMenuMusicDelay;
    private float seaLevel = 0.7f;
    private float birdLevel;
    private float windLevel;
    private float heartbeatBase = 0.55f;
    private float voiceBase = 1f;
    private readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
    private readonly Dictionary<string, float> lastSfxAt = new Dictionary<string, float>();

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
        StartCoroutine(EnsureAmbience());
    }

    private IEnumerator EnsureAmbience()
    {
        // 场景加载极早期 Resources 可能还没就绪；一帧后补一次
        yield return null;
        if (ambienceSource.clip == null) PlayAmbienceInternal("amb_sea", 0.7f, 1.5f);
        if (ambienceBirds.clip == null) PlayLoopLayer(ambienceBirds, "amb_birds", birdLevel, 1.5f);
        if (ambienceWind.clip == null) PlayLoopLayer(ambienceWind, "amb_wind", windLevel, 1.5f);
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
        musicLowA = NewMusicLowPass(musicA);
        musicLowB = NewMusicLowPass(musicB);
        ambienceSource = NewSource("Ambience", true);
        ambienceBirds = NewSource("AmbienceBirds", true);
        ambienceWind = NewSource("AmbienceWind", true);
        heartbeatSource = NewSource("Heartbeat", true);
        voiceSource = NewSource("Voice", false);
        voiceSource.gameObject.AddComponent<VoiceMeter>();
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

    private static AudioLowPassFilter NewMusicLowPass(AudioSource src)
    {
        var lp = src.gameObject.AddComponent<AudioLowPassFilter>();
        lp.cutoffFrequency = 22000f;
        lp.lowpassResonanceQ = 1f;
        lp.enabled = false;
        return lp;
    }

    // ------------------------------------------------------------------ volume
    public static float MasterVolume => PlayerPrefs.GetFloat(KeyMaster, 0.9f);
    public static float MusicVolume => PlayerPrefs.GetFloat(KeyMusic, 0.7f);
    public static float SfxVolume => PlayerPrefs.GetFloat(KeySfx, 0.9f);
    public static float VoiceVolume => PlayerPrefs.GetFloat("audio.voice", 0.95f);

    public static bool MasterMuted => PlayerPrefs.GetInt(KeyMasterMute, 0) == 1;
    public static bool MusicMuted => PlayerPrefs.GetInt(KeyMusicMute, 0) == 1;
    public static bool SfxMuted => PlayerPrefs.GetInt(KeySfxMute, 0) == 1;
    public static bool VoiceMuted => PlayerPrefs.GetInt(KeyVoiceMute, 0) == 1;
    private static float MasterEff => MasterMuted ? 0f : MasterVolume;
    private static float MusicEff => MusicMuted ? 0f : MusicVolume;
    private static float SfxEff => SfxMuted ? 0f : SfxVolume;
    private static float VoiceEff => VoiceMuted ? 0f : VoiceVolume;

    public static float GetChannelVolume(int channel)
    {
        switch (channel)
        {
            case 0: return MasterVolume;
            case 1: return MusicVolume;
            case 2: return SfxVolume;
            default: return VoiceVolume;
        }
    }

    public static bool IsMuted(int channel)
    {
        switch (channel)
        {
            case 0: return MasterMuted;
            case 1: return MusicMuted;
            case 2: return SfxMuted;
            default: return VoiceMuted;
        }
    }

    public static void SetChannelVolume(int channel, float value)
    {
        value = Mathf.Clamp01(value);
        float m = MasterVolume, mu = MusicVolume, s = SfxVolume, v = VoiceVolume;
        switch (channel)
        {
            case 0: m = value; break;
            case 1: mu = value; break;
            case 2: s = value; break;
            default: v = value; break;
        }
        if (Instance != null)
        {
            Instance.SetVolumes(m, mu, s, v);
            return;
        }
        PlayerPrefs.SetFloat(KeyMaster, m);
        PlayerPrefs.SetFloat(KeyMusic, mu);
        PlayerPrefs.SetFloat(KeySfx, s);
        PlayerPrefs.SetFloat("audio.voice", v);
        PlayerPrefs.Save();
    }

    public static void SetMuted(int channel, bool muted)
    {
        string key = channel == 0 ? KeyMasterMute : channel == 1 ? KeyMusicMute : channel == 2 ? KeySfxMute : KeyVoiceMute;
        PlayerPrefs.SetInt(key, muted ? 1 : 0);
        PlayerPrefs.Save();
        if (Instance != null) Instance.ApplyMuteState();
    }

    private void ApplyMuteState()
    {
        ApplyMusicVolume();
        ApplyAmbienceLevels();
        ApplyVoiceLevel();
        if (heartbeatWanted && heartbeatSource != null) heartbeatTarget = heartbeatBase * SfxEff * MasterEff;
    }

    public void SetVolumes(float master, float music, float sfx)
    {
        SetVolumes(master, music, sfx, VoiceVolume);
    }

    public void SetVolumes(float master, float music, float sfx, float voice)
    {
        PlayerPrefs.SetFloat(KeyMaster, Mathf.Clamp01(master));
        PlayerPrefs.SetFloat(KeyMusic, Mathf.Clamp01(music));
        PlayerPrefs.SetFloat(KeySfx, Mathf.Clamp01(sfx));
        PlayerPrefs.SetFloat("audio.voice", Mathf.Clamp01(voice));
        PlayerPrefs.Save();
        ApplyMusicVolume();
        ApplyAmbienceLevels();
        ApplyVoiceLevel();
    }

    private void ApplyVoiceLevel()
    {
        if (voiceSource == null) return;
        voiceSource.volume = voiceBase * VoiceEff * MasterEff;
    }

    // 琪拉语音：同一时间只播一条；新台词会打断上一条
    public static void PlayVoice(AudioClip clip, float volume = 1f)
    {
        Instance?.PlayVoiceInternal(clip, volume);
    }

    public static void StopVoice()
    {
        if (Instance != null && Instance.voiceSource != null) Instance.voiceSource.Stop();
    }

    public static bool IsVoicePlaying =>
        Instance != null && Instance.voiceSource != null && Instance.voiceSource.isPlaying;

    public static float VoiceLevel => VoiceMeter.Level;

    private void PlayVoiceInternal(AudioClip clip, float volume)
    {
        if (clip == null || voiceSource == null) return;
        voiceSource.Stop();
        voiceSource.clip = clip;
        voiceBase = Mathf.Clamp01(volume);
        voiceSource.volume = voiceBase * VoiceEff * MasterEff;
        voiceSource.Play();
    }

    private float MusicTargetVolume =>
        MusicGain * MasterEff * MusicEff * musicDuck * Mathf.Pow(PanelDuckFactor, panelDuckK) * flashbackDuck;

    public float FlashbackDuckFactor => flashbackDuck;

    // 闪回 R6 演出期间压低菜单音乐与环境声，结束后传 1 复原
    public static void SetFlashbackDuck(float factor)
    {
        if (Instance != null) Instance.SetFlashbackDuckInternal(factor);
    }

    private void SetFlashbackDuckInternal(float factor)
    {
        flashbackDuck = Mathf.Clamp01(factor);
        ApplyMusicVolume();
        if (prologueMute) return;
        float m = MasterEff * AmbienceGain * flashbackDuck;
        if (ambienceSource != null) ambienceSource.volume = seaLevel * m;
        if (ambienceBirds != null) ambienceBirds.volume = birdLevel * m;
        if (ambienceWind != null) ambienceWind.volume = windLevel * m;
    }

    public bool HeartbeatPlaying => heartbeatSource != null && heartbeatSource.isPlaying;
    public float HeartbeatVolume => heartbeatSource != null ? heartbeatSource.volume : 0f;
    public float MusicDuckFactor => musicDuck;
    public float WaterlinePanelDuckK => panelDuckK;
    public bool MusicLowPassActive => (musicLowA != null && musicLowA.enabled) || (musicLowB != null && musicLowB.enabled);
    public float MusicLowPassCutoff => musicLowA != null ? musicLowA.cutoffFrequency : 22000f;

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

    private void Update()
    {
        UpdatePanelDuck(Time.unscaledDeltaTime);
        if (prologueMute)
        {
            if (musicA != null) musicA.volume = 0f;
            if (musicB != null) musicB.volume = 0f;
            if (ambienceSource != null) ambienceSource.volume = 0f;
            if (ambienceBirds != null) ambienceBirds.volume = 0f;
            if (ambienceWind != null) ambienceWind.volume = 0f;
        }
        if (heartbeatSource == null) return;
        heartbeatSource.volume = Mathf.MoveTowards(heartbeatSource.volume, heartbeatTarget, Time.unscaledDeltaTime * 0.5f);
        heartbeatSource.pitch = Mathf.MoveTowards(heartbeatSource.pitch, heartbeatPitchTarget, Time.unscaledDeltaTime * 0.1f);
        if (!heartbeatWanted && heartbeatSource.isPlaying && heartbeatSource.volume <= 0.001f) heartbeatSource.Stop();
    }

    private void UpdatePanelDuck(float dt)
    {
        if (Mathf.Approximately(panelDuckK, panelDuckTarget)) return;
        panelDuckK = Mathf.MoveTowards(panelDuckK, panelDuckTarget, dt * 2.4f);
        if (panelDuckK <= 0.0005f) panelDuckK = 0f;
        bool on = panelDuckK > 0f;
        if (musicLowA != null) musicLowA.enabled = on;
        if (musicLowB != null) musicLowB.enabled = on;
        float cutoff = on
            ? Mathf.Exp(Mathf.Lerp(Mathf.Log(22000f), Mathf.Log(4800f), panelDuckK))
            : 22000f;
        if (musicLowA != null) musicLowA.cutoffFrequency = cutoff;
        if (musicLowB != null) musicLowB.cutoffFrequency = cutoff;
        ApplyMusicVolume();
    }

    // 水线菜单弹窗期间：音乐约 -3dB + 温和低通；关闭或切场后完全复原
    public static void SetWaterlinePanelDuck(bool on)
    {
        if (Instance != null) Instance.SetWaterlinePanelDuckInternal(on);
    }

    private void SetWaterlinePanelDuckInternal(bool on)
    {
        panelDuckTarget = on ? 1f : 0f;
        if (!on && panelDuckK <= 0.0005f) ResetWaterlinePanelDuck();
    }

    private void ResetWaterlinePanelDuck()
    {
        panelDuckTarget = 0f;
        panelDuckK = 0f;
        if (musicLowA != null) { musicLowA.enabled = false; musicLowA.cutoffFrequency = 22000f; }
        if (musicLowB != null) { musicLowB.enabled = false; musicLowB.cutoffFrequency = 22000f; }
        ApplyMusicVolume();
    }

    // ------------------------------------------------------------------ sfx
    // 序章下潜：菜单音乐与环境声让位给 Dive / ShoreLoop
    public static void BeginPrologueMute()
    {
        if (Instance != null) Instance.BeginPrologueMuteInternal();
    }

    private void BeginPrologueMuteInternal()
    {
        if (prologueMute) return;
        prologueMute = true;
        StartCoroutine(PrologueMuteRoutine(0.7f));
    }

    private IEnumerator PrologueMuteRoutine(float fade)
    {
        float t = 0f;
        float mA = musicA.volume, mB = musicB.volume, aS = ambienceSource.volume, aB = ambienceBirds.volume, aW = ambienceWind.volume;
        while (t < fade)
        {
            t += Time.unscaledDeltaTime;
            float k = 1f - Mathf.Clamp01(t / fade);
            musicA.volume = mA * k;
            musicB.volume = mB * k;
            ambienceSource.volume = aS * k;
            ambienceBirds.volume = aB * k;
            ambienceWind.volume = aW * k;
            yield return null;
        }
        musicA.Stop();
        musicB.Stop();
        ambienceSource.Stop();
        ambienceBirds.Stop();
        ambienceWind.Stop();
        currentMusicName = null;
        pendingMenuMusicDelay = 0f;
    }

    public static void PlaySfx(string clipName, float volume = 1f, float pitch = 1f)
    {
        if (Instance != null) Instance.PlaySfxInternal(clipName, volume, pitch);
    }

    private void PlaySfxInternal(string clipName, float volume, float pitch)
    {
        AudioClip clip = LoadClip("Audio/Sfx/", clipName);
        if (clip == null) return;
        // 连续点击同一音效时避免相位叠加成噪音
        if (lastSfxAt.TryGetValue(clipName, out float last) && Time.unscaledTime - last < 0.03f) return;
        lastSfxAt[clipName] = Time.unscaledTime;

        float vol = Mathf.Clamp01(volume) * SfxEff * MasterEff;
        if (vol <= 0.0001f) return;
        var src = sfxSources[sfxCursor];
        sfxCursor = (sfxCursor + 1) % sfxSources.Length;
        src.pitch = pitch;
        src.volume = vol;
        src.clip = clip;
        src.Play();
        SfxPlayed?.Invoke(clipName, src.volume, Time.realtimeSinceStartup);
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
        AudioClip clip = LoadClip("Audio/Music/", clipName);
        if (clip == null) return;
        if (ambienceSource.clip == null || ambienceSource.clip.name != clipName)
        {
            ambienceSource.clip = clip;
            ambienceSource.loop = true;
            ambienceSource.volume = 0f;
            ambienceSource.Play();
        }
        seaLevel = volume;
        StartCoroutine(FadeSource(ambienceSource, seaLevel * AmbienceGain * MasterEff, fade));
    }

    private void PlayLoopLayer(AudioSource src, string clipName, float level, float fade)
    {
        AudioClip clip = LoadClip("Audio/Music/", clipName);
        if (clip == null) return;
        if (src.clip == null || src.clip.name != clipName)
        {
            src.clip = clip;
            src.loop = true;
            src.volume = 0f;
            src.Play();
        }
        StartCoroutine(FadeSource(src, level * AmbienceGain * MasterEff, fade));
    }

    private IEnumerator FadeSource(AudioSource src, float target, float duration)
    {
        float start = src.volume;
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            src.volume = Mathf.Lerp(start, target, Mathf.Clamp01(t / Mathf.Max(0.01f, duration)));
            yield return null;
        }
        src.volume = target;
    }

    private void ApplyAmbienceLevels()
    {
        float m = MasterEff * AmbienceGain * flashbackDuck;
        if (ambienceSource != null) ambienceSource.volume = seaLevel * m;
        if (ambienceBirds != null) ambienceBirds.volume = birdLevel * m;
        if (ambienceWind != null) ambienceWind.volume = windLevel * m;
    }

    private void SetAmbienceForDay(int day)
    {
        if (day <= 3) { seaLevel = 0.7f; birdLevel = 0.5f; windLevel = 0.15f; }
        else if (day <= 6) { seaLevel = 0.65f; birdLevel = 0.22f; windLevel = 0.32f; }
        else if (day < 10) { seaLevel = 0.6f; birdLevel = 0.05f; windLevel = 0.5f; }
        else { seaLevel = 0.45f; birdLevel = 0f; windLevel = 0.65f; }
        PlayLoopLayer(ambienceBirds, "amb_birds", birdLevel, 2.5f);
        PlayLoopLayer(ambienceWind, "amb_wind", windLevel, 2.5f);
        StartCoroutine(FadeSource(ambienceSource, seaLevel * AmbienceGain * MasterEff, 2.5f));
    }

    // ------------------------------------------------------------------ scene flow
    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        HookButtons();
        string name = scene.name;
        if (prologueMute && name != "MainMenu_Waterline") prologueMute = false;
        if (name != "MainMenu_Waterline") ResetWaterlinePanelDuck();
        if (name == "MainMenu" || name == "SplashScene" || name == "MainMenu_Waterline")
        {
            PlayAmbienceInternal("amb_sea", 0.6f, 2.5f);
            PlayLoopLayer(ambienceBirds, "amb_birds", 0.2f, 2.5f);
            PlayLoopLayer(ambienceWind, "amb_wind", 0f, 1.5f);
            if (pendingMenuMusicDelay > 0f)
            {
                float delay = pendingMenuMusicDelay;
                pendingMenuMusicDelay = 0f;
                StartCoroutine(PlayMusicAfter("music_menu_real", delay, 2f));
            }
            else
            {
                PlayMusicInternal("music_menu_real", 2.2f);
            }
            return;
        }

        if (name == "SampleScene")
        {
            PlayAmbienceInternal("amb_sea", 0.7f, 2.5f);
            GameManager gm = GameManager.Instance;
            if (gm != null && gm.CurrentState == GameState.Finale)
            {
                SetFinaleAmbience();
                return;
            }
            SetAmbienceForDay(gm != null ? gm.day : 1);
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
        if (day >= 6) return "music_unease_real";
        return "music_day_real";
    }

    private void HandleDayStart(int day)
    {
        if (!PrologueBridge.SessionActive) PlaySfxInternal("day_start", 0.55f, 1f);
        if (GameManager.Instance != null && GameManager.Instance.CurrentState == GameState.Finale) return;
        SetAmbienceForDay(day);
        PlayMusicInternal(day >= 6 ? "music_unease_real" : "music_day_real", 2.0f);
    }

    private void HandleDayEnd(int day)
    {
        PlaySfxInternal("day_end", 0.7f, 1f);
    }

    // ------------------------------------------------------------------ heartbeat / duck
    public static void BeginHeartbeat()
    {
        if (Instance != null) Instance.BeginHeartbeatInternal();
    }

    private void BeginHeartbeatInternal()
    {
        AudioClip clip = LoadClip("Audio/Sfx/", "heartbeat");
        if (clip == null) return;
        if (heartbeatSource.clip != clip)
        {
            heartbeatSource.clip = clip;
            heartbeatSource.loop = true;
        }
        heartbeatWanted = true;
        heartbeatBase = 0.55f;
        heartbeatTarget = heartbeatBase * SfxEff * MasterEff;
        heartbeatPitchTarget = 1f;
        if (!heartbeatSource.isPlaying)
        {
            heartbeatSource.volume = 0f;
            heartbeatSource.pitch = 1f;
            heartbeatSource.Play();
        }
    }

    public static void SetHeartbeatIntensity(float intensity)
    {
        if (Instance != null) Instance.SetHeartbeatIntensityInternal(intensity);
    }

    private void SetHeartbeatIntensityInternal(float intensity)
    {
        intensity = Mathf.Clamp01(intensity);
        heartbeatBase = Mathf.Lerp(0.35f, 0.85f, intensity);
        heartbeatTarget = heartbeatBase * SfxEff * MasterEff;
        heartbeatPitchTarget = Mathf.Lerp(0.94f, 1.18f, intensity);
    }

    public static void StopHeartbeat()
    {
        if (Instance != null) Instance.StopHeartbeatInternal();
    }

    private void StopHeartbeatInternal()
    {
        heartbeatWanted = false;
        heartbeatTarget = 0f;
    }

    // 临时压低当前音乐；结束后自动恢复
    public static void DuckMusic(float factor, float seconds)
    {
        if (Instance != null) Instance.DuckMusicInternal(factor, seconds);
    }

    private void DuckMusicInternal(float factor, float seconds)
    {
        duckToken++;
        StartCoroutine(DuckRoutine(Mathf.Clamp01(factor), Mathf.Max(0.2f, seconds), duckToken));
    }

    private IEnumerator DuckRoutine(float factor, float duration, int token)
    {
        float attack = Mathf.Min(0.25f, duration * 0.25f);
        float restore = Mathf.Min(0.6f, duration * 0.4f);
        // 连续压低时也要恢复到满音量，不能把上一档的 0.3 当成基准
        const float start = 1f;
        float t = 0f;
        while (t < attack)
        {
            if (token != duckToken) yield break;
            t += Time.unscaledDeltaTime;
            musicDuck = Mathf.Lerp(start, factor, t / attack);
            ApplyMusicVolume();
            yield return null;
        }
        yield return new WaitForSecondsRealtime(Mathf.Max(0f, duration - attack - restore));
        if (token != duckToken) yield break;
        t = 0f;
        while (t < restore)
        {
            if (token != duckToken) yield break;
            t += Time.unscaledDeltaTime;
            musicDuck = Mathf.Lerp(factor, start, t / restore);
            ApplyMusicVolume();
            yield return null;
        }
        musicDuck = start;
        ApplyMusicVolume();
    }

    // 终局最后一击后的低频收束，复用开场音效降调
    public static void PlayFinaleSting()
    {
        if (Instance != null) Instance.PlaySfxInternal("finale_start", 0.75f, 0.75f);
    }

    // ------------------------------------------------------------------ finale
    public void BeginFinale()
    {
        PlaySfxInternal("finale_start", 0.9f, 1f);
        PlayMusicInternal("music_finale_real", 1.2f);
        SetFinaleAmbience();
    }

    // R7.2 开场：立刻切断全部音乐、环境、心跳与音效，供黑屏和演出静音使用
    public static void R72CutAllNow()
    {
        if (Instance != null) Instance.R72CutAllNowInternal();
    }

    private void R72CutAllNowInternal()
    {
        StopAllCoroutines();
        musicFadeToken += 1f; duckToken += 1;
        prologueMute = false; pendingMenuMusicDelay = 0f;
        musicDuck = 1f; flashbackDuck = 1f;
        panelDuckK = 0f; panelDuckTarget = 0f;
        if (musicLowA != null) { musicLowA.enabled = false; musicLowA.cutoffFrequency = 22000f; }
        if (musicLowB != null) { musicLowB.enabled = false; musicLowB.cutoffFrequency = 22000f; }
        heartbeatWanted = false; heartbeatTarget = 0f; heartbeatPitchTarget = 1f;
        AudioSource[] all = { musicA, musicB, ambienceSource, ambienceBirds, ambienceWind, heartbeatSource, voiceSource };
        foreach (AudioSource s in all)
        {
            if (s == null) continue;
            s.volume = 0f;
            s.Stop();
        }
        if (sfxSources != null) foreach (AudioSource s in sfxSources) if (s != null) { s.Stop(); s.clip = null; }
        currentMusicName = null;
    }

    // R7.1 开场：先淡出音乐只留风浪，战斗接管时再进终局音乐与心跳
    public static void BeginR71ColdAmbience()
    {
        if (Instance != null) Instance.BeginR71ColdAmbienceInternal();
    }

    private void BeginR71ColdAmbienceInternal()
    {
        musicFadeToken += 1f;
        StartCoroutine(FadeOutMusic(2.2f));
        seaLevel = 0.42f; birdLevel = 0f; windLevel = 0.78f;
        StartCoroutine(FadeSource(ambienceSource, seaLevel * AmbienceGain * MasterEff, 2.2f));
        StartCoroutine(FadeSource(ambienceBirds, 0f, 1.6f));
        PlayLoopLayer(ambienceWind, "amb_wind", windLevel, 2.4f);
    }

    public static void BeginR71BattleMusic()
    {
        if (Instance != null) Instance.BeginR71BattleMusicInternal();
    }

    private void BeginR71BattleMusicInternal()
    {
        PlayMusicInternal("music_finale_real", 1.6f);
        SetFinaleAmbience();
        BeginHeartbeatInternal();
    }

    private void SetFinaleAmbience()
    {
        seaLevel = 0.4f;
        birdLevel = 0f;
        windLevel = 0.7f;
        StartCoroutine(FadeSource(ambienceSource, seaLevel * AmbienceGain * MasterEff, 3f));
        StartCoroutine(FadeSource(ambienceBirds, 0f, 2f));
        PlayLoopLayer(ambienceWind, "amb_wind", windLevel, 3f);
    }

    public void PlayEndingSting(string ending)
    {
        StopHeartbeatInternal();
        duckToken++;
        musicDuck = 1f;
        string clip = ending == "true" ? "sting_true_real" : ending == "bad" ? "sting_bad_real" : "sting_good_real";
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
        if (clip == null)
        {
            Debug.LogWarning("[AudioManager] 缺少音频资源: " + key);
            return null;
        }
        clips[key] = clip;
        return clip;
    }

    private void HookButtons()
    {
        // Button 之外，Toggle / Slider 也应该有点击音
        foreach (Selectable selectable in FindObjectsOfType<Selectable>(true))
        {
            // 水线菜单自管音效，不挂旧 ui_hover/ui_click 自动监听
            if (selectable.gameObject.scene.name == "MainMenu_Waterline") continue;
            if (selectable.GetComponent<UiSound>() == null) selectable.gameObject.AddComponent<UiSound>();
        }
    }
}
