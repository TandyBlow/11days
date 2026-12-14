// WaterlinePlayerTest.cs
#if !UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class WaterlinePlayerTestBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        var args = Environment.GetCommandLineArgs();
        string mode = Arg(args, "-wlMode", null);
        if (mode == null || UnityEngine.Object.FindObjectOfType<WaterlinePlayerTest>() != null) return;
        var go = new GameObject("[WaterlinePlayerTest]");
        UnityEngine.Object.DontDestroyOnLoad(go);
        go.AddComponent<WaterlinePlayerTest>().Init(mode, Arg(args, "-wlState", "save"),
            Arg(args, "-wlOut", "player_out"), Arg(args, "-wlSaveDir", null), Arg(args, "-wlDuration", "30"));
    }

    private static string Arg(string[] args, string key, string fallback)
    {
        for (int i = 0; i < args.Length - 1; i++)
            if (string.Equals(args[i], key, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
        return fallback;
    }
}

// 仅测试构建：挂在 AudioListener 上采集最终混音，供 observe 模式存档 WAV
public class WaterlineAudioTap : MonoBehaviour
{
    private static readonly List<float> buffer = new List<float>(48000 * 2 * 60);
    private static volatile bool recording;
    private static int sampleRate = 48000;
    private static int channelCount = 2;
    private static int savedFrames;
    private static WaterlineAudioTap instance;
    public static bool Recording => recording;
    public static int CapturedFrames { get { lock (buffer) return buffer.Count; } }

    private void Awake()
    {
        instance = this;
    }

    public static void EnsureAttached()
    {
        if (instance != null) return;
        var l = FindObjectOfType<AudioListener>();
        if (l == null) return;
        if (l.GetComponent<WaterlineAudioTap>() == null) l.gameObject.AddComponent<WaterlineAudioTap>();
    }

    public static void Begin()
    {
        if (recording) return;
        recording = true;
    }

    private void OnAudioFilterRead(float[] data, int channels)
    {
        if (!recording || instance != this) return;
        sampleRate = AudioSettings.outputSampleRate;
        channelCount = channels;
        lock (buffer)
        {
            for (int i = 0; i < data.Length; i++) buffer.Add(data[i]);
        }
    }

    public static void WriteWav(string path)
    {
        float[] copy;
        lock (buffer) copy = buffer.ToArray();
        int ch = channelCount > 0 ? channelCount : 2;
        int frames = copy.Length / ch;
        if (frames <= 0) return;
        using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write))
        using (var bw = new BinaryWriter(fs))
        {
            int dataBytes = frames * ch * 2;
            bw.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
            bw.Write(36 + dataBytes);
            bw.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));
            bw.Write(16);
            bw.Write((short)1);
            bw.Write((short)ch);
            bw.Write(sampleRate);
            bw.Write(sampleRate * ch * 2);
            bw.Write((short)(ch * 2));
            bw.Write((short)16);
            bw.Write(System.Text.Encoding.ASCII.GetBytes("data"));
            bw.Write(dataBytes);
            for (int i = 0; i < frames * ch; i++)
            {
                float v = Mathf.Clamp(copy[i], -1f, 1f);
                bw.Write((short)Mathf.RoundToInt(v * 32767f));
            }
        }
        savedFrames = frames;
    }

    public static string Summary()
    {
        return $"audioTap frames={savedFrames} sr={sampleRate} ch={channelCount} recording={recording}";
    }
}

public class WaterlinePlayerTest : MonoBehaviour
{
    private class Step
    {
        public float delay;
        public Action action;
        public Func<bool> until;
    }

    private readonly Queue<Step> steps = new Queue<Step>();
    private readonly StringBuilder log = new StringBuilder();
    private readonly List<float> samples = new List<float>(8192);
    private readonly List<long> allocSamples = new List<long>(8192);
    private readonly List<float> cpuFt = new List<float>(8192);
    private readonly List<float> gpuFt = new List<float>(8192);
    private FrameTiming[] frameTimings = new FrameTiming[1];

    private string mode;
    private string state;
    private string outDir;
    private string saveDir;
    private float duration;
    private WaterlineMenuController menu;
    private Step current;
    private float startedAt;
    private float stepAt;
    private bool prepared;
    private float finishAt = -1f;
    private int failures;

    private string snapInput = "";
    private string snapLife = "";
    private string snapEnter = "";
    private string snapAudio = "";

    private bool perfActive;
    private long gcStart;
    private long allocLast;
    private float perfWarm;
    private string perfLabel;
    private Unity.Profiling.ProfilerRecorder gcAllocRec;
    private long profAllocSum;
    private float switchAcc;
    private int switchIdx;
    private RenderTexture perfRt;
    private float observeNext;
    private string startFlagPath;
    private float nextAudioSaveAt;
    private bool audioStarted;

    public void Init(string m, string s, string outPath, string savePath, string dur)
    {
        mode = m;
        state = s;
        saveDir = savePath;
        float.TryParse(dur, System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out duration);
        outDir = Path.IsPathRooted(outPath)
            ? outPath
            : Path.GetFullPath(Path.Combine(Application.dataPath, "..", outPath));
        Directory.CreateDirectory(outDir);
        startedAt = Time.realtimeSinceStartup;
        Log("player init mode=" + mode + " state=" + state + " out=" + outDir + " save=" + (saveDir ?? "none"));
        Log("screen=" + Screen.width + "x" + Screen.height + " company=" + Application.companyName +
            " product=" + Application.productName + " dataPath=" + Application.persistentDataPath);
        Log("saveFile=" + SaveManager.GetSaveFilePath() + " isolated=" + SaveManager.IsIsolated +
            " isolationRequired=" + SaveManager.IsolationRequired + " isolationFailed=" + SaveManager.IsolationFailed);
        startFlagPath = Path.Combine(outDir, "start_audio.flag");
        if (mode == "observe") Application.wantsToQuit += OnWantsToQuit;
        if (mode != "observe" && mode != "perf")
        {
            if (!SaveManager.IsIsolated || SaveManager.IsolationFailed)
                Log("ISOLATION FAIL - test must run with isolated save dir");
        }
    }

    private bool OnWantsToQuit()
    {
        try
        {
            if (mode == "observe" && audioStarted)
                WaterlineAudioTap.WriteWav(Path.Combine(outDir, "capture_audio.wav"));
        }
        catch (Exception e) { Debug.LogWarning("[WaterlinePlayerTest] audio flush: " + e.Message); }
        return true;
    }

    private void Update()
    {
        float now = Time.realtimeSinceStartup;
        if (finishAt > 0f)
        {
            if (now >= finishAt)
            {
                WriteLog();
                Application.Quit();
            }
            return;
        }

        if (!prepared)
        {
            if (menu == null)
            {
                menu = FindObjectOfType<WaterlineMenuController>();
                if (menu == null)
                {
                    if (now - startedAt > 20f) Fail("menu not found");
                    return;
                }
            }
            if (menu.IntroTime < 1.35f) return;
            prepared = true;
            BuildSteps();
            stepAt = now;
            observeNext = now + 1f;
        }

        Snapshot();
        if (mode == "observe")
        {
            WaterlineAudioTap.EnsureAttached();
            if (!audioStarted && File.Exists(startFlagPath))
            {
                audioStarted = true;
                WaterlineAudioTap.Begin();
                nextAudioSaveAt = now + 1f;
                Log("audio capture begin");
            }
            if (audioStarted && now >= nextAudioSaveAt)
            {
                nextAudioSaveAt = now + 0.6f;
                try { WaterlineAudioTap.WriteWav(Path.Combine(outDir, "capture_audio.wav")); }
                catch (Exception e) { Log("audio save failed " + e.Message); }
            }
        }
        if (perfActive) SampleFrame();
        if (mode == "observe" && now >= observeNext && menu != null)
        {
            observeNext = now + 0.5f;
            Log("[observe] " + menu.DebugSummary());
        }

        if (current == null)
        {
            if (steps.Count == 0) { Finish(); return; }
            current = steps.Dequeue();
            stepAt = now;
        }
        if (current.until != null && !current.until())
        {
            if (now - stepAt > 20f) Fail("timeout waiting step");
            return;
        }
        if (now - stepAt < current.delay) return;
        try { current.action?.Invoke(); }
        catch (Exception e) { Fail("step exception: " + e); return; }
        current = null;
    }

    private void Snapshot()
    {
        if (menu == null) return;
        snapInput = menu.DumpInputEvents();
        snapLife = menu.DumpLifecycleEvents();
        if (menu.Enter != null) snapEnter = menu.Enter.DumpTimeline();
        if (menu.Audio != null) snapAudio = menu.Audio.DumpEvents();
    }

    private void BuildSteps()
    {
        switch (mode)
        {
            case "perf": BuildPerf(); break;
            case "interaction": BuildInteraction(); break;
            case "stills": BuildStills(); break;
            case "enter": BuildEnter(); break;
            case "enterfail": BuildEnterFail(); break;
            case "ngplus": BuildNgPlus(); break;
            case "none": BuildNone(); break;
            case "corrupt": BuildCorrupt(); break;
            case "observe": Add(duration, () => { }); break;
            default: BuildStills(); break;
        }
        Log("steps " + steps.Count);
    }

    // ------------------------------------------------------------------ stills

    private void BuildStills()
    {
        int main = (state == "none" || state == "corrupt") ? 1 : 0;
        Add(0.2f, () => SetAspect(1920, 1080));
        Add(0.25f, () => { Log("summary " + menu.DebugSummary()); Capture("player_" + state + "_1920.png", 1920, 1080); });
        Add(0.05f, () => menu.HoverButton(main, true));
        Add(0.8f, () => Capture("player_" + state + "_hover_1920.png", 1920, 1080));
        Add(0.05f, () => menu.HoverButton(main, false));
        Add(0.2f, () => SetAspect(1280, 720));
        Add(0.25f, () => Capture("player_" + state + "_1280.png", 1280, 720));
        Add(0.2f, () => SetAspect(2560, 1080));
        Add(0.25f, () => Capture("player_" + state + "_2560.png", 2560, 1080));
        Add(0.2f, () => SetAspect(1920, 1080));
        Add(0.2f, () => menu.ClickButton(3));
        Add(0.6f, () =>
        {
            Capture("player_" + state + "_settings_1920.png", 1920, 1080);
            bool ok = menu.Panels.CheckSettingsLayout(out string detail);
            Log("layout ok=" + ok + " " + detail);
            Log("settings focus=" + menu.Panels.DebugFocusedName + " duckK=" + DuckK() + " lowpass=" + Lowpass());
        });
        Add(0.1f, () => menu.ClosePanels());
        Add(0.3f, () => menu.ClickButton(2));
        Add(0.6f, () => Capture("player_" + state + "_help_1920.png", 1920, 1080));
        Add(0.1f, () => menu.ClosePanels());
        Add(0.3f, () => menu.ClickButton(5));
        Add(0.6f, () => Capture("player_" + state + "_credits_1920.png", 1920, 1080));
        Add(0.1f, () => menu.ClosePanels());
        Add(0.3f, () => menu.OpenQuitConfirm());
        Add(0.5f, () =>
        {
            Capture("player_" + state + "_confirm_1920.png", 1920, 1080);
            Log("confirm focus=" + menu.Panels.DebugFocusedName + " (default should be cancel)");
        });
        Add(0.1f, () => menu.ClosePanels());
        if (menu.SaveFileExistsState)
        {
            Add(0.3f, () => menu.ClickButton(1));
            Add(0.6f, () => Capture("player_" + state + "_overwrite_1920.png", 1920, 1080));
            Add(0.1f, () => menu.ConfirmCancelButton());
            Add(0.5f, () =>
            {
                var cur = UnityEngine.EventSystems.EventSystem.current;
                var go = cur != null ? cur.currentSelectedGameObject : null;
                Log("after cancel overwrite panel=" + menu.PanelOpen + " saveExists=" + SaveManager.HasSaveData() +
                    " focus=" + (go != null ? go.name : "none"));
            });
        }
    }

    // ------------------------------------------------------------------ direct interaction tests

    private int HoverTotal()
    {
        return menu.Audio.PlayedCount("wl_hover_1") + menu.Audio.PlayedCount("wl_hover_2") + menu.Audio.PlayedCount("wl_hover_3");
    }

    private float DuckK()
    {
        return AudioManager.Instance != null ? AudioManager.Instance.WaterlinePanelDuckK : -1f;
    }

    private bool Lowpass()
    {
        return AudioManager.Instance != null && AudioManager.Instance.MusicLowPassActive;
    }

    private void Check(string name, bool ok, string detail = "")
    {
        if (!ok) failures++;
        Log("CHECK " + name + " " + (ok ? "OK" : "FAIL") + (string.IsNullOrEmpty(detail) ? "" : " " + detail));
    }

    private void BuildInteraction()
    {
        Add(0.2f, () => Capture("player_interaction_default_1920.png", 1920, 1080));
        // 1) 悬停停留 70ms 出声，慢移出 0.45s 后放音
        Add(0.3f, () => menu.HoverButton(0, true));
        Add(0.04f, () => Check("hover-before-70ms", HoverTotal() == 0, "count=" + HoverTotal()));
        Add(0.20f, () => Check("hover-after-dwell", HoverTotal() == 1, "count=" + HoverTotal()));
        Add(0.40f, () => menu.HoverButton(0, false));
        Add(0.10f, () => Check("release-after-dwell", menu.Audio.PlayedCount("wl_release") == 1,
            "count=" + menu.Audio.PlayedCount("wl_release")));
        // 2) 快速扫过：不悬停，不放音
        Add(0.30f, () => menu.HoverButton(2, true));
        Add(0.03f, () => menu.HoverButton(2, false));
        Add(0.03f, () => menu.HoverButton(3, true));
        Add(0.03f, () => menu.HoverButton(3, false));
        Add(0.05f, () => Check("fast-sweep-silent", HoverTotal() == 1 && menu.Audio.PlayedCount("wl_release") == 1,
            "hover=" + HoverTotal() + " release=" + menu.Audio.PlayedCount("wl_release")));
        // 3) 全局间隔 140ms：停 0.09s 出声，移出后立刻进下一项 → 被间隔挡掉
        Add(0.05f, () => menu.HoverButton(4, true));
        Add(0.09f, () => menu.HoverButton(4, false));
        Add(0.01f, () => menu.HoverButton(5, true));
        Add(0.12f, () => menu.HoverButton(5, false));
        Add(0.05f, () => Check("hover-gap", HoverTotal() == 2, "count=" + HoverTotal()));
        // 4) 点击设置：只响 wl_open，不额外 pop；双击只开一次
        Add(0.30f, () => menu.ClickButton(3));
        Add(0.05f, () => menu.ClickButton(3));
        Add(0.50f, () =>
        {
            Check("open-once", menu.Audio.PlayedCount("wl_open") == 1 && menu.PanelOpen, "open=" + menu.Audio.PlayedCount("wl_open"));
            Check("no-pop-on-open", menu.Audio.PlayedCount("wl_pop_1") + menu.Audio.PlayedCount("wl_pop_2") == 0);
            Check("panel-duck", DuckK() > 0.5f && Lowpass(), "duckK=" + DuckK() + " cutoff=" + AudioManager.Instance.MusicLowPassCutoff);
            menu.Panels.CheckSettingsLayout(out string detail);
            Log("layout " + detail);
            Capture("player_interaction_settings_1920.png", 1920, 1080);
        });
        // 5) 滑块：改一次值只在静止后响一次；归零后无声；初始化不响
        Add(0.10f, () => Check("slider-init-silent", menu.Audio.PlayedCount("wl_slider") == 0));
        Add(0.05f, () => menu.Panels.SetSliderValueSilent(0, 0.5f));
        Add(0.40f, () => Check("slider-silent-api", menu.Audio.PlayedCount("wl_slider") == 0));
        Add(0.05f, () =>
        {
            var sliders = menu.Panels.DebugSliders;
            if (sliders.Length == 4) sliders[0].value = 0.80f;
            Log("slider master set 0.80 -> volume=" + AudioManager.MasterVolume.ToString("F2"));
        });
        Add(0.40f, () => Check("slider-cue-once", menu.Audio.PlayedCount("wl_slider") == 1, "count=" + menu.Audio.PlayedCount("wl_slider")));
        Add(0.05f, () => { var s = menu.Panels.DebugSliders; if (s.Length == 4) s[0].value = 0f; });
        Add(0.40f, () =>
        {
            Check("slider-mute-silent", menu.Audio.PlayedCount("wl_slider") == 2 && AudioManager.MasterVolume < 0.001f,
                "count=" + menu.Audio.PlayedCount("wl_slider") + " master=" + AudioManager.MasterVolume.ToString("F3"));
        });
        Add(0.05f, () => { var s = menu.Panels.DebugSliders; if (s.Length == 4) s[0].value = 0.9f; });
        Add(0.40f, () => Log("slider restored master=" + AudioManager.MasterVolume.ToString("F2") +
                              " pref=" + PlayerPrefs.GetFloat(AudioManager.KeyMaster, -1f).ToString("F2")));
        // 6) 关闭面板：wl_close，滤镜与压低复原，焦点回到设置按钮
        Add(0.05f, () => menu.ClosePanelsAnimated());
        Add(0.80f, () =>
        {
            Check("close-cue", menu.Audio.PlayedCount("wl_close") == 1, "close=" + menu.Audio.PlayedCount("wl_close"));
            Check("duck-restored", DuckK() <= 0.001f && !Lowpass(), "duckK=" + DuckK() + " lowpass=" + Lowpass());
            Check("panel-closed", !menu.PanelOpen);
        });
        // 7) 反复开关不留残留
        for (int i = 0; i < 3; i++)
        {
            Add(0.10f, () => menu.ClickButton(2));
            Add(0.25f, () => menu.ClosePanelsAnimated());
            Add(0.30f, () => { });
        }
        Add(0.30f, () =>
        {
            Check("repeat-open-close", menu.Audio.PlayedCount("wl_open") == 4 && menu.Audio.PlayedCount("wl_close") == 4,
                "open=" + menu.Audio.PlayedCount("wl_open") + " close=" + menu.Audio.PlayedCount("wl_close"));
            Check("repeat-restored", DuckK() <= 0.001f && !Lowpass() && !menu.PanelOpen,
                "duckK=" + DuckK() + " lowpass=" + Lowpass());
        });
        // 8) 确认弹窗默认焦点在取消；取消播放 wl_close；选中按钮时打开再关闭恢复原焦点
        Add(0.10f, () => menu.SelectButton(3, true));
        Add(0.20f, () => menu.ClickButton(3));
        Add(0.40f, () => { Log("focus-in-panel=" + menu.Panels.DebugFocusedName); menu.ClosePanelsAnimated(); });
        Add(0.50f, () =>
        {
            var es = UnityEngine.EventSystems.EventSystem.current;
            string focused = es != null && es.currentSelectedGameObject != null ? es.currentSelectedGameObject.name : "none";
            Log("focus-restored=" + focused);
        });
        Add(0.05f, () => menu.SelectButton(3, false));
        Add(0.10f, () => menu.OpenQuitConfirm());
        Add(0.40f, () =>
        {
            Check("confirm-default-cancel", menu.Panels.DebugFocusedName.StartsWith("取消"), "focus=" + menu.Panels.DebugFocusedName);
            Capture("player_interaction_confirm_1920.png", 1920, 1080);
        });
        Add(0.05f, () => menu.ConfirmCancelButton());
        Add(0.50f, () =>
        {
            Check("confirm-cancel-closes", !menu.PanelOpen && menu.Audio.PlayedCount("wl_pop_1") + menu.Audio.PlayedCount("wl_pop_2") == 0,
                "panel=" + menu.PanelOpen);
        });
        // 9) 覆盖询问：取消不进场，不播音效 pop/dive；取消后存档仍在
        Add(0.10f, () => menu.ClickButton(1));
        Add(0.50f, () =>
        {
            Log("overwrite-panel=" + menu.Panels.PanelName + " focus=" + menu.Panels.DebugFocusedName);
            Check("overwrite-ask-open", menu.PanelOpen && menu.Panels.PanelName == "WaterlineConfirm");
            Check("overwrite-ask-no-pop", menu.Audio.PlayedCount("wl_pop_1") + menu.Audio.PlayedCount("wl_pop_2") == 0);
            Check("overwrite-ask-no-dive", menu.Audio.PlayedCount("wl_dive") == 0);
            Capture("player_interaction_overwrite_1920.png", 1920, 1080);
        });
        Add(0.05f, () => menu.ConfirmCancelButton());
        Add(0.80f, () =>
        {
            Check("overwrite-cancel-stays", !menu.PanelOpen && !menu.Exiting && SaveManager.HasSaveData() && SceneManager.GetActiveScene().name == "MainMenu_Waterline");
            Check("overwrite-cancel-no-dive", menu.Audio.PlayedCount("wl_dive") == 0);
            Log("summary " + menu.DebugSummary());
        });
    }

    // ------------------------------------------------------------------ enter flows

    private void WaitGameAndLog(string label)
    {
        Add(0f, () => Log("waiting game scene " + label),
            () => SceneManager.GetActiveScene().name == "SampleScene" && GameManager.Instance != null);
        Add(0.4f, () =>
        {
            var gm = GameManager.Instance;
            Log($"{label} game day={gm.day} ngplus={gm.isNewGamePlus} hasSave={SaveManager.HasSaveData()} isolated={SaveManager.IsIsolated}");
        });
        Add(1.8f, () => CaptureGame("player_" + label + "_game_1920.png"));
    }

    private void BuildEnter()
    {
        // 继续（第7日）：双击只提交一次
        Add(0.2f, () => menu.ClickButton(0));
        Add(0.06f, () => menu.ClickButton(0));
        Add(0.05f, () => Log("after-double-click " + menu.DebugSummary()));
        WaitGameAndLog("continue");
    }

    private void BuildEnterFail()
    {
        Add(0.2f, () => { menu.SelectButton(0, true); });
        Add(0.30f, () => menu.DebugForceFailEnterOnce());
        Add(0.05f, () => menu.ClickButton(0));
        Add(1.20f, () =>
        {
            var es = UnityEngine.EventSystems.EventSystem.current;
            string focused = es != null && es.currentSelectedGameObject != null ? es.currentSelectedGameObject.name : "none";
            Check("fail-stays-in-menu", !menu.Exiting && SceneManager.GetActiveScene().name == "MainMenu_Waterline");
            Check("fail-input-back", !menu.PanelOpen && focused == "ContinueButton", "focus=" + focused);
            Check("fail-music-back", DuckK() <= 0.001f && !Lowpass(), "duckK=" + DuckK());
            Check("fail-save-kept", SaveManager.HasSaveData());
            Check("fail-notice", menu.NoticeVisible, "notice=" + menu.NoticeText);
            Capture("player_enterfail_recovered_1920.png", 1920, 1080);
            Log("after-fail " + menu.DebugSummary());
        });
        Add(0.10f, () => menu.ClickButton(0));
        WaitGameAndLog("enterfail-retry");
    }

    private void BuildNgPlus()
    {
        // 存档在第5日，带通关标记：先取消覆盖，再确认 → 新循环
        Add(0.2f, () => menu.ClickButton(1));
        Add(0.50f, () =>
        {
            Log("confirm title focus=" + menu.Panels.DebugFocusedName);
            Check("ngplus-ask-open", menu.PanelOpen);
            Capture("player_ngplus_overwrite_1920.png", 1920, 1080);
        });
        Add(0.05f, () => menu.ConfirmCancelButton());
        Add(0.70f, () =>
        {
            Check("ngplus-cancel-stays", !menu.PanelOpen && !menu.Exiting && SaveManager.HasSaveData() && !menu.Audio.DiveLocked);
            Check("ngplus-cancel-no-dive", menu.Audio.PlayedCount("wl_dive") == 0);
        });
        Add(0.10f, () => menu.ClickButton(1));
        Add(0.50f, () => menu.ConfirmOkButton());
        WaitGameAndLog("ngplus");
    }

    private void BuildNone()
    {
        Add(0.2f, () => menu.ClickButton(1));
        Add(0.40f, () => Check("none-direct-no-confirm", menu.Exiting && !menu.PanelOpen, menu.DebugSummary()));
        WaitGameAndLog("none");
    }

    private void BuildCorrupt()
    {
        Add(0.2f, () =>
        {
            Check("corrupt-warning", menu.SaveCorruptState && menu.ContinueVisible, menu.DebugSummary());
            Check("corrupt-continue-disabled", menu.Audio != null && menu.ButtonRef(0).Button.interactable == false);
            Capture("player_corrupt_1920.png", 1920, 1080);
        });
        Add(0.05f, () => menu.ClickButton(0));
        Add(0.30f, () => Check("corrupt-continue-click-ignored", !menu.Exiting && menu.PanelOpen == false));
        Add(0.05f, () => menu.HoverButton(0, true));
        Add(0.30f, () => Check("corrupt-hover-no-sound", HoverTotal() == 0, "hover=" + HoverTotal()));
        Add(0.05f, () => menu.HoverButton(0, false));
        Add(0.10f, () => menu.ClickButton(1));
        Add(0.50f, () =>
        {
            Check("corrupt-protect-ask", menu.PanelOpen && menu.Panels.PanelName == "WaterlineConfirm", menu.DebugSummary());
            Capture("player_corrupt_overwrite_1920.png", 1920, 1080);
        });
        Add(0.05f, () => menu.ConfirmCancelButton());
        Add(0.60f, () => Check("corrupt-cancel-keeps-file", SaveManager.HasSaveData() && !menu.PanelOpen));
        Add(0.10f, () => menu.ClickButton(1));
        Add(0.50f, () => menu.ConfirmOkButton());
        WaitGameAndLog("corrupt");
    }

    // ------------------------------------------------------------------ perf

    private void BuildPerf()
    {
        Add(0.2f, () =>
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            long p0 = GC.GetAllocatedBytesForCurrentThread();
            byte[] probe = new byte[1 << 20];
            long probeBytes = GC.GetAllocatedBytesForCurrentThread() - p0;
            p0 = GC.GetTotalMemory(false);
            GC.KeepAlive(probe);
            probe = null;
            gcAllocRec = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory, "GC Allocated In Frame");
            Log($"perf env device={SystemInfo.deviceModel} cpu={SystemInfo.processorType} cores={SystemInfo.processorCount} " +
                $"gpu={SystemInfo.graphicsDeviceName} vramMB={SystemInfo.graphicsMemorySize} ramMB={SystemInfo.systemMemorySize} " +
                $"res={Screen.currentResolution.width}x{Screen.currentResolution.height} vsync={QualitySettings.vSyncCount} " +
                $"target=-1 ftEnabled={FrameTimingManager.IsFeatureEnabled()} " +
                $"allocApiProbe1MB={probeBytes} profilerGcRecValid={gcAllocRec.Valid}");
        });
        Add(0.5f, () => StartPerf("1280x720-idle", 1280, 720, 6f, 0));
        Add(6.8f, () => StartPerf("1920x1080-idle", 1920, 1080, 6f, 0));
        Add(6.8f, () => StartPerf("2560x1080-idle", 2560, 1080, 6f, 0));
        Add(6.8f, () => StartPerf("1920x1080-hover", 1920, 1080, 6f, 1));
        Add(6.8f, () => StartPerf("1920x1080-switch", 1920, 1080, 6f, 2));
        Add(6.8f, () => StartPerf("1920x1080-panel", 1920, 1080, 6f, 3));
        Add(6.8f, () =>
        {
            EndPerf();
            if (gcAllocRec.IsRunning) gcAllocRec.Dispose();
        });
    }

    private void StartPerf(string label, int w, int h, float seconds, int kind)
    {
        EndPerf();
        if (perfRt != null) { perfRt.Release(); Destroy(perfRt); }
        perfRt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
        perfRt.Create();
        menu.Cam.targetTexture = perfRt;
        menu.Cam.aspect = (float)w / h;
        samples.Clear();
        allocSamples.Clear();
        profAllocSum = 0;
        cpuFt.Clear();
        gpuFt.Clear();
        gcStart = GC.GetTotalMemory(false);
        allocLast = GC.GetAllocatedBytesForCurrentThread();
        perfWarm = Time.realtimeSinceStartup + 0.8f;
        perfActive = true;
        perfLabel = label + " dur=" + seconds.ToString("F1");
        switchAcc = 0f;
        switchIdx = 0;
        if (kind == 1) menu.HoverButton((state == "none" || state == "corrupt") ? 1 : 0, true);
        else if (kind == 2) menu.HoverButton((state == "none" || state == "corrupt") ? 1 : 0, true);
        else if (kind == 3) { menu.ClosePanels(); menu.OpenSettingsPanel(); }
        Log("perf " + label + " rt=" + w + "x" + h + " warmup");
    }

    private void EndPerf()
    {
        if (!perfActive) return;
        perfActive = false;
        if (menu != null)
        {
            menu.Cam.targetTexture = null;
            menu.HoverButton(0, false);
            menu.HoverButton(1, false);
            menu.HoverButton(2, false);
            menu.ClosePanels();
        }
        if (samples.Count == 0) { Log("perf " + perfLabel + " no samples"); return; }
        int profFrames = samples.Count;
        samples.Sort();
        int n = samples.Count;
        float avg = 0f;
        for (int i = 0; i < n; i++) avg += samples[i];
        avg = avg / n * 1000f;
        float med = samples[n / 2] * 1000f;
        float p95 = samples[Mathf.Clamp((int)(n * 0.95f), 0, n - 1)] * 1000f;
        float p99 = samples[Mathf.Clamp((int)(n * 0.99f), 0, n - 1)] * 1000f;
        long heapDelta = GC.GetTotalMemory(false) - gcStart;
        double allocAvg = 0, allocP95 = 0;
        if (allocSamples.Count > 0)
        {
            var sorted = new List<long>(allocSamples);
            sorted.Sort();
            double aSum = 0;
            for (int i = 0; i < sorted.Count; i++) aSum += sorted[i];
            allocAvg = aSum / sorted.Count;
            allocP95 = sorted[Mathf.Clamp((int)(sorted.Count * 0.95f), 0, sorted.Count - 1)];
        }
        float cpuAvg = 0f, cpuP95 = 0f, gpuAvg = 0f, gpuP95 = 0f;
        if (cpuFt.Count > 0)
        {
            cpuFt.Sort();
            double s = 0;
            for (int i = 0; i < cpuFt.Count; i++) s += cpuFt[i];
            cpuAvg = (float)(s / cpuFt.Count);
            cpuP95 = cpuFt[Mathf.Clamp((int)(cpuFt.Count * 0.95f), 0, cpuFt.Count - 1)];
        }
        if (gpuFt.Count > 0)
        {
            gpuFt.Sort();
            double s = 0;
            for (int i = 0; i < gpuFt.Count; i++) s += gpuFt[i];
            gpuAvg = (float)(s / gpuFt.Count);
            gpuP95 = gpuFt[Mathf.Clamp((int)(gpuFt.Count * 0.95f), 0, gpuFt.Count - 1)];
        }
        Log($"perf {perfLabel} frames={n} avgMs={avg:F2} medMs={med:F2} p95Ms={p95:F2} p99Ms={p99:F2} fps={(avg > 0 ? 1000f / avg : 0f):F1} " +
            $"allocBPerFrameAvg={allocAvg:F0} allocBPerFrameP95={allocP95:F0} allocSamples={allocSamples.Count} " +
            $"profGcBPerFrame={(gcAllocRec.IsRunning && gcAllocRec.Valid ? (profAllocSum / (double)Mathf.Max(1, profFrames)) : -1):F0} " +
            $"gen0={GC.CollectionCount(0)} heapNetKB={(heapDelta / 1024f):F1} " +
            $"frameTimingCpuN={cpuFt.Count} cpuMsAvg={cpuAvg:F2} cpuMsP95={cpuP95:F2} gpuMsAvg={gpuAvg:F2} gpuMsP95={gpuP95:F2}");
    }

    private void SampleFrame()
    {
        float now = Time.realtimeSinceStartup;
        long alloc = GC.GetAllocatedBytesForCurrentThread();
        long delta = alloc - allocLast;
        allocLast = alloc;
        if (now < perfWarm) return;
        float dt = Time.unscaledDeltaTime;
        samples.Add(dt);
        allocSamples.Add(delta);
        if (gcAllocRec.Valid) profAllocSum += gcAllocRec.LastValue;
        if (perfLabel != null && perfLabel.StartsWith("1920x1080-switch"))
        {
            switchAcc += dt;
            if (switchAcc >= 0.09f)
            {
                switchAcc = 0f;
                int a = (state == "none" || state == "corrupt") ? 1 : 0;
                int b = (state == "none" || state == "corrupt") ? 2 : 1;
                switchIdx ^= 1;
                menu.HoverButton(switchIdx == 0 ? a : b, false);
                menu.HoverButton(switchIdx == 0 ? b : a, true);
            }
        }
        if (FrameTimingManager.IsFeatureEnabled())
        {
            FrameTimingManager.GetLatestTimings(1, frameTimings);
            if (frameTimings.Length > 0 && frameTimings[0].cpuFrameTime > 0f)
            {
                cpuFt.Add((float)frameTimings[0].cpuFrameTime);
                gpuFt.Add((float)frameTimings[0].gpuFrameTime);
            }
        }
    }

    // ------------------------------------------------------------------ helpers

    private void SetAspect(int w, int h)
    {
        if (menu != null && menu.Cam != null) menu.Cam.aspect = (float)w / h;
    }

    private void Add(float delay, Action action, Func<bool> until = null)
    {
        steps.Enqueue(new Step { delay = delay, action = action, until = until });
    }

    private void Capture(string file, int w, int h)
    {
        if (menu == null) return;
        CaptureCamera(menu.Cam, w, h, file);
    }

    private void CaptureGame(string file)
    {
        var cam = Camera.main;
        if (cam == null) cam = FindObjectOfType<Camera>();
        CaptureCamera(cam, 1920, 1080, file);
    }

    private void CaptureCamera(Camera cam, int w, int h, string file)
    {
        if (cam == null) { Log("capture skipped no camera " + file); return; }
        var prev = cam.targetTexture;
        float prevAspect = cam.aspect;
        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
        cam.targetTexture = rt;
        cam.aspect = (float)w / h;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        File.WriteAllBytes(Path.Combine(outDir, file), tex.EncodeToPNG());
        cam.targetTexture = prev;
        cam.aspect = prevAspect;
        RenderTexture.active = null;
        Destroy(tex);
        Destroy(rt);
        Log("capture " + file);
    }

    private void Fail(string message)
    {
        failures++;
        Log("FAIL " + message);
        Finish();
    }

    private void Finish()
    {
        EndPerf();
        if (mode == "observe" && audioStarted)
        {
            try { WaterlineAudioTap.WriteWav(Path.Combine(outDir, "capture_audio.wav")); }
            catch (Exception e) { Log("audio save failed " + e.Message); }
            Log(WaterlineAudioTap.Summary());
        }
        if (failures > 0) Log("RESULT FAILURES=" + failures);
        else Log("RESULT OK");
        finishAt = Time.realtimeSinceStartup + 0.5f;
    }

    private void WriteLog()
    {
        try
        {
            var sb = new StringBuilder(log.ToString());
            sb.AppendLine("--- input ---").Append(snapInput);
            sb.AppendLine("--- lifecycle ---").Append(snapLife);
            sb.AppendLine("--- audio ---").Append(snapAudio);
            sb.AppendLine("--- enter ---").Append(snapEnter);
            File.WriteAllText(Path.Combine(outDir, "player_" + mode + "_" + state + ".log"), sb.ToString());
        }
        catch (Exception e) { Debug.LogWarning("[WaterlinePlayerTest] " + e.Message); }
        Debug.Log(log.ToString());
    }

    private void Log(string message)
    {
        string line = "[" + DateTime.Now.ToString("HH:mm:ss.fff") + "] " + message;
        log.AppendLine(line);
        Debug.Log("[WaterlinePlayerTest] " + message);
    }
}
#endif
