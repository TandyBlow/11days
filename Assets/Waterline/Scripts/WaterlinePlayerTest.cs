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
            Arg(args, "-wlOut", "player_out"), Arg(args, "-wlSaveDir", null));
    }

    private static string Arg(string[] args, string key, string fallback)
    {
        for (int i = 0; i < args.Length - 1; i++)
            if (string.Equals(args[i], key, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
        return fallback;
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

    private string mode;
    private string state;
    private string outDir;
    private string saveDir;
    private WaterlineMenuController menu;
    private Step current;
    private float startedAt;
    private float stepAt;
    private bool prepared;
    private float finishAt = -1f;

    private bool perfActive;
    private long gcStart;
    private float perfWarm;
    private int perfIndex;
    private string perfLabel;
    private float switchAcc;
    private int switchIdx;

    public void Init(string m, string s, string outPath, string savePath)
    {
        mode = m;
        state = s;
        saveDir = savePath;
        outDir = Path.IsPathRooted(outPath)
            ? outPath
            : Path.GetFullPath(Path.Combine(Application.dataPath, "..", outPath));
        Directory.CreateDirectory(outDir);
        startedAt = Time.realtimeSinceStartup;
        Log("player init mode=" + mode + " state=" + state + " out=" + outDir + " save=" + (saveDir ?? "none"));
        Log("screen=" + Screen.width + "x" + Screen.height + " isolated=" + SaveManager.IsIsolated +
            " isolationFailed=" + SaveManager.IsolationFailed);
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
            if (UnityEngine.EventSystems.EventSystem.current != null)
                UnityEngine.EventSystems.EventSystem.current.enabled = false;
            BuildSteps();
            stepAt = now;
        }

        if (perfActive) SampleFrame();

        if (current == null)
        {
            if (steps.Count == 0) { Finish(); return; }
            current = steps.Dequeue();
            stepAt = now;
        }
        if (current.until != null && !current.until())
        {
            if (now - stepAt > 12f) Fail("timeout waiting step");
            return;
        }
        if (now - stepAt < current.delay) return;
        try { current.action?.Invoke(); }
        catch (Exception e) { Fail("step exception: " + e); return; }
        current = null;
    }

    private void BuildSteps()
    {
        switch (mode)
        {
            case "perf": BuildPerf(); break;
            case "interaction": BuildInteraction(); break;
            case "continue": BuildContinue(); break;
            case "newgame": BuildNewGame(); break;
            default: BuildStills(); break;
        }
        Log("steps " + steps.Count);
    }

    private void BuildStills()
    {
        Add(0.2f, () => SetAspect(1920, 1080));
        Add(0.2f, () => Capture("player_" + state + "_1920.png", 1920, 1080));
        Add(0.05f, () => menu.HoverButton(state == "none" ? 1 : 0, true));
        Add(0.8f, () => Capture("player_" + state + "_hover_1920.png", 1920, 1080));
        Add(0.05f, () => menu.HoverButton(state == "none" ? 1 : 0, false));
        Add(0.2f, () => SetAspect(1280, 720));
        Add(0.2f, () => Capture("player_" + state + "_1280.png", 1280, 720));
        Add(0.2f, () => SetAspect(2560, 1080));
        Add(0.2f, () => Capture("player_" + state + "_2560.png", 2560, 1080));
    }

    private void SetAspect(int w, int h)
    {
        if (menu != null && menu.Cam != null) menu.Cam.aspect = (float)w / h;
    }

    private void BuildInteraction()
    {
        Add(0.2f, () => Capture("player_default_1920.png", 1920, 1080));
        int first = state == "none" ? 1 : 0;

        Add(0.1f, () => menu.HoverButton(first, true));
        Add(0.4f, () => Capture("player_hover_1920.png", 1920, 1080));
        Add(0.2f, () => menu.HoverButton(first, false));

        Add(0.1f, () => menu.SelectButton(first, true));
        Add(0.4f, () => Capture("player_key_1920.png", 1920, 1080));
        Add(0.1f, () => menu.SelectButton(first, false));

        Add(0.1f, () => menu.OpenSettingsPanel());
        Add(0.4f, () => Capture("player_settings_1920.png", 1920, 1080));
        Add(0.1f, () => VerifyPanel(true, "settings"));
        Add(0.1f, () => VerifyVolume());
        Add(0.1f, () => menu.ClosePanels());
        Add(0.2f, () => VerifyPanel(false, "settings closed"));

        Add(0.1f, () => menu.OpenHelpPanel());
        Add(0.3f, () => Capture("player_help_1920.png", 1920, 1080));
        Add(0.1f, () => menu.ClosePanels());
        Add(0.1f, () => menu.OpenCreditsPanel());
        Add(0.3f, () => Capture("player_credits_1920.png", 1920, 1080));
        Add(0.1f, () => menu.ClosePanels());

        Add(0.1f, () => menu.OpenQuitConfirm());
        Add(0.3f, () => Capture("player_confirm_1920.png", 1920, 1080));
        Add(0.1f, () => menu.ClosePanels());
        Add(0.2f, () => VerifyPanel(false, "confirm closed"));

        Add(0.1f, () => menu.ClickButton(3));
        Add(0.4f, () => VerifyPanel(true, "settings by click"));
        Add(0.1f, () => menu.ClosePanels());
        Add(0.1f, () => menu.ClickButton(5));
        Add(0.4f, () => VerifyPanel(true, "credits by click"));
        Add(0.1f, () => menu.ClosePanels());
    }

    private void BuildPerf()
    {
        Add(0.2f, () =>
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            Log("perf vsync=0 target=-1");
        });
        Add(0.4f, () => StartPerf("1280", 1280, 720, 6f));
        Add(7.0f, () => StartPerf("1920", 1920, 1080, 6f));
        Add(7.0f, () => StartPerf("2560", 2560, 1080, 6f));
        Add(7.0f, () => StartPerfHover());
        Add(7.0f, () => StartPerfSwitch());
        Add(7.0f, () => StartPerfPanel());
        Add(7.0f, () => { });
    }

    private RenderTexture perfRt;

    private void StartPerf(string label, int w, int h, float seconds)
    {
        EndPerf();
        if (perfRt != null) { perfRt.Release(); Destroy(perfRt); }
        perfRt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
        perfRt.Create();
        menu.Cam.targetTexture = perfRt;
        menu.Cam.aspect = (float)w / h;
        samples.Clear();
        gcStart = GC.GetTotalMemory(false);
        perfWarm = Time.realtimeSinceStartup + 0.5f;
        perfActive = true;
        perfLabel = label;
        Log("perf " + label + " rt=" + w + "x" + h + " warmup");
        samples.Clear();
    }

    private void StartPerfHover()
    {
        EndPerf();
        if (perfRt != null) { menu.Cam.targetTexture = null; perfRt.Release(); Destroy(perfRt); }
        perfRt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
        perfRt.Create();
        menu.Cam.targetTexture = perfRt;
        menu.Cam.aspect = 1920f / 1080f;
        samples.Clear();
        gcStart = GC.GetTotalMemory(false);
        perfWarm = Time.realtimeSinceStartup + 0.8f;
        perfActive = true;
        perfLabel = "1920-hover";
        menu.HoverButton(state == "none" ? 1 : 0, true);
        Log("perf 1920-hover warmup");
        samples.Clear();
    }

    private void StartPerfPanel()
    {
        EndPerf();
        if (perfRt == null)
        {
            perfRt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
            perfRt.Create();
        }
        menu.Cam.targetTexture = perfRt;
        menu.Cam.aspect = 1920f / 1080f;
        menu.ClosePanels();
        samples.Clear();
        gcStart = GC.GetTotalMemory(false);
        perfWarm = Time.realtimeSinceStartup + 0.5f;
        perfActive = true;
        perfLabel = "1920-panel";
        menu.OpenSettingsPanel();
        Log("perf 1920-panel warmup");
        samples.Clear();
    }

    private void EndPerf()
    {
        if (!perfActive) return;
        perfActive = false;
        if (samples.Count == 0) { Log("perf " + perfLabel + " no samples"); return; }
        samples.Sort();
        float median = samples[samples.Count / 2] * 1000f;
        float p95 = samples[Mathf.Clamp((int)(samples.Count * 0.95f), 0, samples.Count - 1)] * 1000f;
        float avg = 0f;
        for (int i = 0; i < samples.Count; i++) avg += samples[i];
        avg = avg / samples.Count * 1000f;
        long gc = GC.GetTotalMemory(false) - gcStart;
        Log($"perf {perfLabel} frames={samples.Count} avgMs={avg:F2} medMs={median:F2} p95Ms={p95:F2} " +
            $"gcKBperFrame={gc / 1024f / Mathf.Max(1, samples.Count):F1} vsync={QualitySettings.vSyncCount}");
        menu.HoverButton(state == "none" ? 1 : 0, false);
        menu.ClosePanels();
        if (perfRt != null) menu.Cam.targetTexture = null;
        for (int i = 0; i < 6; i++) menu.HoverButton(i, false);
    }

    private void StartPerfSwitch()
    {
        EndPerf();
        if (perfRt != null) { menu.Cam.targetTexture = null; perfRt.Release(); Destroy(perfRt); }
        perfRt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
        perfRt.Create();
        menu.Cam.targetTexture = perfRt;
        menu.Cam.aspect = 1920f / 1080f;
        samples.Clear();
        gcStart = GC.GetTotalMemory(false);
        perfWarm = Time.realtimeSinceStartup + 0.5f;
        perfActive = true;
        perfLabel = "1920-switch";
        switchAcc = 0f;
        switchIdx = 0;
        menu.HoverButton(state == "none" ? 1 : 0, true);
        Log("perf 1920-switch warmup");
        samples.Clear();
    }

    private void SampleFrame()
    {
        if (Time.realtimeSinceStartup < perfWarm) return;
        float dt = Time.unscaledDeltaTime;
        samples.Add(dt);
        if (perfLabel == "1920-switch")
        {
            switchAcc += dt;
            if (switchAcc >= 0.09f)
            {
                switchAcc = 0f;
                int a = state == "none" ? 1 : 0;
                int b = state == "none" ? 2 : 1;
                switchIdx ^= 1;
                menu.HoverButton(switchIdx == 0 ? a : b, false);
                menu.HoverButton(switchIdx == 0 ? b : a, true);
            }
        }
    }

    private void BuildContinue()
    {
        Add(0.2f, () => menu.ClickButton(0));
        Add(0f, () => Log("waiting game scene"),
            () => SceneManager.GetActiveScene().name == "SampleScene" && GameManager.Instance != null);
        Add(2.0f, () =>
        {
            var gm = GameManager.Instance;
            Log($"enter game day={gm.day} ngplus={gm.isNewGamePlus} isolated={SaveManager.IsIsolated}");
            CaptureGame("player_continue_game_1920.png");
        });
    }

    private void BuildNewGame()
    {
        Add(0.2f, () => menu.ClickButton(1));
        Add(0.3f, () =>
        {
            if (menu.PanelOpen) menu.ConfirmNewGame();
        });
        Add(0f, () => Log("waiting game scene"),
            () => SceneManager.GetActiveScene().name == "SampleScene" && GameManager.Instance != null);
        Add(2.0f, () =>
        {
            var gm = GameManager.Instance;
            Log($"new game day={gm.day} ngplus={gm.isNewGamePlus} isolated={SaveManager.IsIsolated}");
            CaptureGame("player_newgame_game_1920.png");
        });
    }

    private void VerifyPanel(bool expect, string label)
    {
        Log("panel " + label + " open=" + menu.PanelOpen + " expect=" + expect +
            (menu.PanelOpen == expect ? " OK" : " MISMATCH"));
    }

    private void VerifyVolume()
    {
        var sliders = FindObjectsOfType<Slider>();
        Log("volume sliders=" + sliders.Length);
        if (sliders.Length == 0) { Log("volume MISMATCH no slider"); return; }
        float m0 = AudioManager.MasterVolume, mu0 = AudioManager.MusicVolume;
        float s0 = AudioManager.SfxVolume, v0 = AudioManager.VoiceVolume;
        Log($"volume before master={m0:F2} music={mu0:F2} sfx={s0:F2} voice={v0:F2}");
        float[] before = { m0, mu0, s0, v0 };
        var slidersCopy = new List<Slider>(sliders);
        slidersCopy.Sort((a, b) => a.transform.position.y.CompareTo(b.transform.position.y));
        bool anyOk = false;
        for (int i = 0; i < slidersCopy.Count && i < 4; i++)
        {
            var sl = slidersCopy[i];
            float old = sl.value;
            float target = old > 0.5f ? 0.33f : 0.66f;
            sl.value = target;
            PlayerPrefs.Save();
            float m = AudioManager.MasterVolume, mu = AudioManager.MusicVolume, sfx = AudioManager.SfxVolume, vo = AudioManager.VoiceVolume;
            float[] now = { m, mu, sfx, vo };
            int changed = 0;
            for (int k = 0; k < 4; k++) if (Mathf.Abs(now[k] - before[k]) > 0.01f) changed++;
            bool ok = changed == 1 && Mathf.Abs(sl.value - target) < 0.01f;
            Log($"volume slider{i} value {old:F2}->{sl.value:F2} target={target:F2} changed={changed} " +
                $"master={m:F2} music={mu:F2} sfx={sfx:F2} voice={vo:F2} prefM={PlayerPrefs.GetFloat(AudioManager.KeyMaster, -1f):F2} " +
                (ok ? "OK" : "MISMATCH"));
            if (ok) anyOk = true;
            sl.value = old;
            PlayerPrefs.Save();
        }
        Log("volume restored master=" + AudioManager.MasterVolume.ToString("F2") + " music=" + AudioManager.MusicVolume.ToString("F2") +
            " sfx=" + AudioManager.SfxVolume.ToString("F2") + " voice=" + AudioManager.VoiceVolume.ToString("F2") +
            (Mathf.Abs(AudioManager.MasterVolume - m0) < 0.01f && Mathf.Abs(AudioManager.MusicVolume - mu0) < 0.01f &&
             Mathf.Abs(AudioManager.SfxVolume - s0) < 0.01f && Mathf.Abs(AudioManager.VoiceVolume - v0) < 0.01f ? " OK" : " MISMATCH"));
        Log("volume result " + (anyOk ? "OK" : "MISMATCH"));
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
        Log("FAIL " + message);
        Finish();
    }

    private void Finish()
    {
        EndPerf();
        finishAt = Time.realtimeSinceStartup + 0.5f;
    }

    private void WriteLog()
    {
        try { File.WriteAllText(Path.Combine(outDir, "player_" + mode + "_" + state + ".log"), log.ToString()); }
        catch (Exception e) { Debug.LogWarning("[WaterlinePlayerTest] " + e.Message); }
        Debug.Log(log.ToString());
    }

    private void Log(string message)
    {
        string line = "[" + DateTime.Now.ToString("HH:mm:ss") + "] " + message;
        log.AppendLine(line);
        Debug.Log("[WaterlinePlayerTest] " + message);
    }
}
#endif
