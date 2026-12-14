// WaterlineCapture.cs
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Recorder;
using UnityEditor.Recorder.Input;
using UnityEditor.SceneManagement;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class WaterlineCapture
{
    [InitializeOnLoadMethod]
    private static void Hook()
    {
        EditorApplication.playModeStateChanged -= OnPlayModeChanged;
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
    }

    private static void OnPlayModeChanged(PlayModeStateChange change)
    {
        if (change != PlayModeStateChange.EnteredPlayMode) return;
        var args = Environment.GetCommandLineArgs();
        string mode = Arg(args, "-wlMode", null);
        if (mode == null) return;
        if (UnityEngine.Object.FindObjectOfType<WaterlineCaptureDriver>() != null) return;
        var go = new GameObject("[WaterlineCapture]");
        UnityEngine.Object.DontDestroyOnLoad(go);
        var driver = go.AddComponent<WaterlineCaptureDriver>();
        driver.Init(mode, Arg(args, "-wlState", "none"), ResolveOut(Arg(args, "-wlOut", "_simshots/waterline")));
    }

    // Called once from -executeMethod to prepare the session and enter play mode.
    public static void Run()
    {
        var args = Environment.GetCommandLineArgs();
        string mode = Arg(args, "-wlMode", "stills");
        string state = Arg(args, "-wlState", "none");
        string outDir = ResolveOut(Arg(args, "-wlOut", "_simshots/waterline"));
        Directory.CreateDirectory(outDir);
        PrepareState(state);
        WaterlineMenuEditor.ConfigureTextures();
        if (!File.Exists(WaterlineMenuEditor.ScenePath)) WaterlineMenuEditor.CreateScene();
        EditorSceneManager.OpenScene(WaterlineMenuEditor.ScenePath);
        Debug.Log("[WaterlineCapture] run mode=" + mode + " state=" + state + " out=" + outDir);
        EditorApplication.isPlaying = true;
    }

    private static string ResolveOut(string dir)
    {
        return Path.IsPathRooted(dir) ? dir : Path.GetFullPath(Path.Combine(Application.dataPath, "..", dir));
    }

    private static void PrepareState(string name)
    {
        string root = Path.GetFullPath(Path.Combine(Application.dataPath, "../_simshots/waterline_saves"));
        string dir = Path.Combine(root, name);
        Directory.CreateDirectory(dir);
        string save = Path.Combine(dir, "savegame.json");
        string flag = Path.Combine(dir, "ngplus.unlocked");
        if (File.Exists(save)) File.Delete(save);
        if (File.Exists(flag)) File.Delete(flag);
        if (name == "corrupt")
        {
            File.WriteAllText(save, "{ \"version\": 1, \"day\": ");
        }
        if (name == "save" || name == "ngplus")
        {
            var data = new SaveData
            {
                version = SaveData.CurrentVersion,
                day = name == "ngplus" ? 5 : 7,
                money = 120,
                goods = 3,
                population = 2,
                isNewGamePlus = name == "ngplus",
                placedBuildings = new List<BuildingSaveData>(),
                unlockedBuildingNames = new List<string>()
            };
            File.WriteAllText(save, JsonUtility.ToJson(data, true));
            if (name == "ngplus") File.Create(flag).Dispose();
        }
        string stateFile = Path.GetFullPath(Path.Combine(Application.dataPath, "../_simshots/waterline_test_state.json"));
        File.WriteAllText(stateFile, JsonUtility.ToJson(new WaterlineTestState { dir = dir }, true));
        Debug.Log("[WaterlineCapture] state dir " + dir);
    }

    internal static string Arg(string[] args, string key, string fallback)
    {
        for (int i = 0; i < args.Length - 1; i++)
            if (string.Equals(args[i], key, StringComparison.OrdinalIgnoreCase))
                return args[i + 1];
        return fallback;
    }
}

public class WaterlineCaptureDriver : MonoBehaviour
{
    private class Step
    {
        public float delay;
        public Action action;
        public Func<bool> until;
    }

    private readonly Queue<Step> steps = new Queue<Step>();
    private readonly StringBuilder log = new StringBuilder();
    private Step current;
    private float stepAt;
    private string mode;
    private string state;
    private string outDir;
    private WaterlineMenuController menu;
    private RecorderController recorder;
    private float startedAt;
    private bool prepared;
    private float finishAt = -1f;
    private int exitCode;
    private EventSystem es;

    private RectTransform cursor;
    private Vector2 cursorPos;
    private Vector2 cursorTarget;
    private int hoveredIndex = -1;
    private bool perfActive;
    private float ftSum;
    private float ftMax;
    private float ftMin;
    private int ftCount;
    private long gcSum;
    private long gcHeapStart;
    private ProfilerRecorder gcRec;
    private RenderTexture perfRt;
    private string snapInput = "";
    private string snapLife = "";
    private string snapEnter = "";
    private string snapAudio = "";

    private void Snapshot()
    {
        if (menu == null) return;
        snapInput = menu.DumpInputEvents();
        snapLife = menu.DumpLifecycleEvents();
        if (menu.Enter != null) snapEnter = menu.Enter.DumpTimeline();
        if (menu.Audio != null) snapAudio = menu.Audio.DumpEvents();
    }

    public void Init(string m, string s, string o)
    {
        mode = m;
        state = s;
        outDir = o;
        startedAt = Time.realtimeSinceStartup;
        Log("driver init mode=" + m + " state=" + s + " out=" + o);
    }

    private void Update()
    {
        float now = Time.realtimeSinceStartup;
        if (finishAt > 0f)
        {
            if (now >= finishAt)
            {
                if (recorder != null) { recorder.StopRecording(); recorder = null; }
                WriteLog();
                EditorApplication.Exit(exitCode);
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
                    if (now - startedAt > 25f) Fail("menu not found");
                    return;
                }
            }
            if (menu.IntroTime < 1.35f) return;
            prepared = true;
            es = EventSystem.current;
            if (es != null) es.enabled = false;
            BuildSteps();
            stepAt = now;
        }

        UpdateCursor();
        Snapshot();
        if (perfActive)
        {
            float dt = Time.unscaledDeltaTime;
            ftSum += dt;
            ftCount++;
            if (dt > ftMax) ftMax = dt;
            if (dt < ftMin) ftMin = dt;
            if (gcRec.Valid) gcSum += gcRec.LastValue;
        }
        if (current == null)
        {
            if (steps.Count == 0) { Finish(0); return; }
            current = steps.Dequeue();
            stepAt = now;
        }

        if (current.until != null && !current.until()) return;
        if (now - stepAt < current.delay) return;
        try
        {
            current.action?.Invoke();
        }
        catch (Exception e)
        {
            Fail("step exception: " + e);
            return;
        }
        current = null;
    }

    private void BuildSteps()
    {
        steps.Clear();
        switch (mode)
        {
            case "noui":
            case "noveo":
            case "noevo": BuildNoUiVideo(); break;
            case "interaction": BuildInteraction(); break;
            case "perf": BuildPerf(false); break;
            case "perfhover": BuildPerf(true); break;
            case "continue": BuildContinue(); break;
            case "newgame": BuildNewGame(); break;
            case "bubble": BuildBubble(); break;
            case "anim": BuildAnim(); break;
            case "wide": BuildWide(); break;
            case "panels": BuildPanels(); break;
            case "enter": BuildEnterStills(); break;
            default: BuildStills(); break;
        }
        Log("steps " + steps.Count);
    }

    private void BuildStills()
    {
        Add(0.2f, () => SetAspect(1920, 1080));
        Add(0.25f, () => { Log("summary " + menu.DebugSummary()); Capture("menu_" + state + "_1920.png"); });
        Add(0.05f, () => menu.HoverButton((state == "none" || state == "corrupt") ? 1 : 0, true));
        Add(0.7f, () => Capture("menu_" + state + "_hover_1920.png"));
        Add(0.05f, () => menu.HoverButton((state == "none" || state == "corrupt") ? 1 : 0, false));
        Add(0.05f, () => SetEs(true));
        Add(0.05f, () => menu.SelectButton((state == "none" || state == "corrupt") ? 1 : 0, true));
        Add(0.7f, () => Capture("menu_" + state + "_key_1920.png"));
        Add(0.05f, () => menu.SelectButton((state == "none" || state == "corrupt") ? 1 : 0, false));
        Add(0.05f, () => SetEs(false));
        Add(1.0f, () => SetAspect(1280, 720));
        Add(0.25f, () => Capture("menu_" + state + "_1280.png"));
        Add(0.05f, () => SetAspect(2560, 1080));
        Add(0.25f, () => Capture("menu_" + state + "_2560.png"));
        Add(0.05f, () => SetAspect(1920, 1080));
        Add(0.05f, () => menu.OpenSettingsPanel());
        Add(0.8f, () =>
        {
            Capture("menu_" + state + "_settings_1920.png");
            menu.Panels.CheckSettingsLayout(out string detail);
            Log("layout " + detail);
        });
        Add(0.05f, () => menu.ClosePanels());
        Add(0.05f, () => menu.OpenHelpPanel());
        Add(0.8f, () => Capture("menu_" + state + "_help_1920.png"));
        Add(0.05f, () => menu.ClosePanels());
        Add(0.05f, () => menu.OpenCreditsPanel());
        Add(0.8f, () => Capture("menu_" + state + "_credits_1920.png"));
        Add(0.05f, () => menu.ClosePanels());
        Add(0.05f, () => menu.OpenQuitConfirm());
        Add(0.8f, () => Capture("menu_" + state + "_confirm_1920.png"));
        Add(0.05f, () => menu.ClosePanels());
        if (menu.SaveFileExistsState)
        {
            Add(0.05f, () => menu.ClickButton(1));
            Add(0.8f, () => Capture("menu_" + state + "_overwrite_1920.png"));
            Add(0.05f, () => menu.ClosePanels());
        }
    }

    private void BuildEnterStills()
    {
        Add(0.2f, () => SetAspect(1920, 1080));
        float[] shortT = { 0.05f, 0.16f, 0.30f, 0.44f, 0.58f, 0.78f, 1.10f };
        for (int i = 0; i < shortT.Length; i++)
        {
            float tt = shortT[i];
            Add(i == 0 ? 0.1f : 0.08f, () => menu.DebugEnterStill(WaterlineEnterKind.Continue, tt));
            Add(0.10f, () => Capture("enter_continue_" + tt.ToString("00.00").Replace(".", "") + ".png"));
            Add(0.02f, () => menu.DebugEndEnterStill());
            Add(0.05f, () => { });
        }
        float[] longT = { 0.05f, 0.20f, 0.36f, 0.52f, 0.66f, 0.80f, 0.94f, 1.06f, 1.22f, 1.44f, 1.90f, 2.60f };
        for (int i = 0; i < longT.Length; i++)
        {
            float tt = longT[i];
            Add(i == 0 ? 0.1f : 0.08f, () => menu.DebugEnterStill(WaterlineEnterKind.NewGame, tt));
            Add(0.10f, () => Capture("enter_newgame_" + tt.ToString("00.00").Replace(".", "") + ".png"));
            Add(0.02f, () => menu.DebugEndEnterStill());
            Add(0.05f, () => { });
        }
    }

    private void BuildBubble()
    {
        int index = (state == "none" || state == "corrupt") ? 1 : 0;
        Add(0.2f, () => SetAspect(1920, 1080));
        Add(0.2f, () => menu.HoverButton(index, true));
        Add(0.05f, () => Capture("bubble_enter_005.png"));
        Add(0.05f, () => Capture("bubble_enter_010.png"));
        Add(0.08f, () => Capture("bubble_enter_018.png"));
        Add(0.10f, () => Capture("bubble_enter_028.png"));
        Add(0.30f, () => Capture("bubble_enter_058.png"));
        Add(1.20f, () => Capture("bubble_hold_a.png"));
        Add(1.70f, () => Capture("bubble_hold_b.png"));
        Add(0.05f, () => CaptureBackdrop("bubble_backdrop.png"));
        Add(0.05f, () => menu.HoverButton(index, false));
        Add(0.08f, () => Capture("bubble_exit_008.png"));
        Add(0.16f, () => Capture("bubble_exit_024.png"));
        Add(0.36f, () => Capture("bubble_exit_060.png"));
        Add(0.30f, () => Capture("bubble_exit_090.png"));
        Add(0.30f, () => menu.BurstButton(index));
        Add(0.04f, () => Capture("bubble_burst_004.png"));
        Add(0.10f, () => Capture("bubble_burst_014.png"));
        Add(0.18f, () => Capture("bubble_burst_032.png"));
        Add(0.28f, () => Capture("bubble_burst_060.png"));
        Add(0.4f, () => menu.ClosePanels());

        // 快速扫过：不应残留
        Add(0.3f, () => menu.HoverButton(2, true));
        Add(0.08f, () => menu.HoverButton(2, false));
        Add(0.02f, () => menu.HoverButton(3, true));
        Add(0.08f, () => menu.HoverButton(3, false));
        Add(0.02f, () => menu.HoverButton(4, true));
        Add(0.08f, () => menu.HoverButton(4, false));
        Add(0.02f, () => menu.HoverButton(1, true));
        Add(0.10f, () => menu.HoverButton(1, false));
        Add(0.10f, () => menu.HoverButton(0, true));
        Add(0.10f, () => menu.HoverButton(0, false));
        Add(0.6f, () => Capture("bubble_after_sweep.png"));
    }

    private void BuildAnim()
    {
        Add(0.2f, () => SetAspect(1920, 1080));
        Add(0.2f, () => { menu.SetUiVisible(false); menu.SetTitleVisible(false); });
        Add(0.8f, () => { });
        for (int i = 0; i < 16; i++)
        {
            int frame = i;
            Add(i == 0 ? 0f : 0.6f, () => Capture("anim_" + frame.ToString("00") + ".png"));
        }
        Add(1.0f, () => { menu.SetUiVisible(true); menu.SetTitleVisible(true); });
    }

    private void BuildWide()
    {
        Add(0.2f, () => SetAspect(2560, 1080));
        Add(0.25f, () => Capture("wide_" + state + "_2560.png"));
        Add(0.05f, () => menu.HoverButton((state == "none" || state == "corrupt") ? 1 : 0, true));
        Add(0.8f, () => Capture("wide_" + state + "_hover_2560.png"));
        Add(0.05f, () => menu.HoverButton((state == "none" || state == "corrupt") ? 1 : 0, false));
        Add(0.05f, () => SetAspect(1920, 1080));
        Add(0.25f, () => Capture("wide_" + state + "_1920.png"));
    }

    private void BuildPanels()
    {
        Add(0.2f, () => SetAspect(1920, 1080));
        Add(0.2f, () => menu.OpenSettingsPanel());
        Add(0.9f, () => Capture("panel_settings_1920.png"));
        Add(0.05f, () => menu.ClosePanels());
        Add(0.2f, () => menu.OpenHelpPanel());
        Add(0.9f, () => Capture("panel_help_1920.png"));
        Add(0.05f, () => menu.ClosePanels());
        Add(0.2f, () => menu.OpenCreditsPanel());
        Add(0.9f, () => Capture("panel_credits_1920.png"));
        Add(0.05f, () => menu.ClosePanels());
        Add(0.2f, () => menu.OpenQuitConfirm());
        Add(0.9f, () => Capture("panel_confirm_1920.png"));
        Add(0.05f, () => menu.ClosePanels());
        Add(0.3f, () => menu.OpenSettingsPanel());
        Add(0.35f, () => menu.ClosePanels());
        Add(0.05f, () => Capture("panel_after_close_1920.png"));
    }

    private void BuildNoUiVideo()
    {
        Add(0.2f, () => { menu.SetUiVisible(false); menu.SetTitleVisible(false); });
        Add(0.8f, () => StartRecording(Path.Combine(outDir, "bg_20s_no_ui"), 1920, 1080, false));
        Add(20f, () => StopRecording());
        Add(1f, () => { menu.SetUiVisible(true); menu.SetTitleVisible(true); });
    }

    private void BuildInteraction()
    {
        Add(0.1f, () => SetAspect(1920, 1080));
        Add(0.4f, () => StartRecording(Path.Combine(outDir, "interaction_1080"), 1920, 1080, true));
        int first = (state == "none" || state == "corrupt") ? 1 : 0;
        HoverTo(first, 1.4f);
        Add(0.2f, () => menu.HoverButton(first, false));
        HoverTo(1, 1.2f);
        Add(0.2f, () => menu.HoverButton(1, false));
        HoverTo(3, 0.8f);
        Add(0.2f, () => menu.ClickButton(3));
        Add(1.8f, () => menu.ClosePanelsAnimated());
        HoverTo(2, 0.8f);
        Add(0.2f, () => menu.ClickButton(2));
        Add(1.8f, () => menu.ClosePanelsAnimated());
        HoverTo(5, 0.8f);
        Add(0.2f, () => menu.ClickButton(5));
        Add(1.8f, () => menu.ClosePanelsAnimated());
        HoverTo(4, 0.8f);
        Add(0.2f, () => menu.ClickButton(4));
        Add(1.8f, () => menu.ClosePanelsAnimated());
        HoverTo(1, 0.8f);
        Add(0.2f, () => menu.ClickButton(1));
        Add(1.8f, () => menu.ClosePanelsAnimated());
        Add(0.1f, () => SetEs(true));
        Add(0.4f, () => menu.SelectButton(first, true));
        Add(1.0f, () => menu.SelectButton(first, false));
        Add(0.1f, () => SetEs(false));
        HoverTo(0, 1.2f);
        Add(0.2f, () => menu.HoverButton(0, false));
        Add(0.4f, () => SetCursorVisible(false));
        Add(0.4f, () => StopRecording());
    }

    private void BuildContinue()
    {
        Add(0.2f, () => SetAspect(1920, 1080));
        Add(0.2f, () => menu.ClickButton(0));
        Add(0f, () => Log("waiting game scene"),
            () => SceneManager.GetActiveScene().name == "SampleScene" && GameManager.Instance != null);
        Add(0.3f, () =>
        {
            var gm = GameManager.Instance;
            Log($"enter game day={gm.day} ngplus={gm.isNewGamePlus}");
        });
        Add(1.5f, () =>
        {
            CaptureMainCamera("game_from_menu_" + state + "_1920.png");
        });
    }

    private void BuildNewGame()
    {
        Add(0.2f, () => SetAspect(1920, 1080));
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
            Log($"new game day={gm.day} ngplus={gm.isNewGamePlus}");
            CaptureMainCamera("game_newgame_" + state + "_1920.png");
        });
    }

    private void HoverTo(int index, float hold)
    {
        Add(0f, () =>
        {
            if (hoveredIndex >= 0 && hoveredIndex != index) menu.HoverButton(hoveredIndex, false);
            hoveredIndex = index;
            SetCursorTarget(index);
        });
        Add(0.55f, () => menu.HoverButton(index, true));
        Add(hold, () => { });
    }

    private void BuildPerf(bool hover)
    {
        Add(0.3f, () => SetAspect(1920, 1080));
        if (hover)
        {
            Add(0.2f, () => menu.HoverButton((state == "none" || state == "corrupt") ? 1 : 0, true));
            Add(0.6f, () => { });
        }
        Add(2.0f, () =>
        {
            perfRt = new RenderTexture(1920, 1080, 24);
            perfRt.Create();
            var cam = Camera.main;
            if (cam != null) cam.targetTexture = perfRt;
            gcRec = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            gcHeapStart = GC.GetTotalMemory(false);
            ftSum = 0f; ftMax = 0f; ftMin = 999f; ftCount = 0; gcSum = 0;
            perfActive = true;
            Log("perf start rt=" + perfRt.width + "x" + perfRt.height + " vsync=" + QualitySettings.vSyncCount + " hover=" + hover);
        });
        Add(10f, () =>
        {
            perfActive = false;
            float avg = ftCount > 0 ? ftSum / ftCount : 0f;
            Log($"perf frames={ftCount} avgMs={avg * 1000f:F2} minMs={ftMin * 1000f:F2} maxMs={ftMax * 1000f:F2} fps={(avg > 0 ? 1f / avg : 0f):F1} gcValid={gcRec.Valid} gcPerFrame={(gcSum / Mathf.Max(1, ftCount)):F0} heapDeltaMB={((GC.GetTotalMemory(false) - gcHeapStart) / 1048576f):F2}");
            if (gcRec.Valid) gcRec.Dispose();
            var cam = Camera.main;
            if (cam != null) cam.targetTexture = null;
            if (perfRt != null)
            {
                perfRt.Release();
                Destroy(perfRt);
            }
        });
    }

    private void SetEs(bool on)
    {
        if (es != null) es.enabled = on;
    }

    private void Add(float delay, Action action, Func<bool> until = null)
    {
        steps.Enqueue(new Step { delay = delay, action = action, until = until });
    }

    // ------------------------------------------------------------------ cursor

    private void EnsureCursor()
    {
        if (cursor != null || menu == null || menu.UiRootRect == null) return;
        var go = new GameObject("CaptureCursor", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(menu.UiRootRect, false);
        cursor = (RectTransform)go.transform;
        cursor.anchorMin = cursor.anchorMax = new Vector2(0.5f, 0.5f);
        cursor.pivot = new Vector2(0.5f, 0.5f);
        cursor.sizeDelta = new Vector2(16f, 16f);
        var img = go.GetComponent<Image>();
        img.sprite = WaterlineField.LoadSprite("dot_soft");
        img.color = new Color(1f, 1f, 1f, 0.75f);
        img.raycastTarget = false;
        cursorPos = cursorTarget = Vector2.zero;
    }

    private void SetCursorTarget(int index)
    {
        EnsureCursor();
        if (cursor == null) return;
        cursor.gameObject.SetActive(true);
        cursorTarget = menu.ButtonCanvasPosition(index);
    }

    private void SetCursorVisible(bool visible)
    {
        if (cursor != null) cursor.gameObject.SetActive(visible);
    }

    private void UpdateCursor()
    {
        if (cursor == null) return;
        float k = 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime);
        cursorPos = Vector2.Lerp(cursorPos, cursorTarget, k);
        cursor.anchoredPosition = cursorPos;
        cursor.SetAsLastSibling();
    }

    // ------------------------------------------------------------------ capture

    private void SetAspect(int w, int h)
    {
        if (menu != null) menu.Cam.aspect = (float)w / h;
    }

    private void Capture(string file)
    {
        if (menu == null) return;
        int w = 1920, h = 1080;
        if (file.Contains("_1280")) { w = 1280; h = 720; }
        else if (file.Contains("_2560")) { w = 2560; h = 1080; }
        CaptureCamera(menu.Cam, w, h, Path.Combine(outDir, file));
    }

    private void CaptureMainCamera(string file)
    {
        var cam = Camera.main;
        if (cam == null) { Log("no main camera"); return; }
        CaptureCamera(cam, 1920, 1080, Path.Combine(outDir, file));
    }

    private void CaptureBackdrop(string file)
    {
        var tex = menu != null && menu.Backdrop != null ? menu.Backdrop.Texture : null;
        if (tex == null) { Log("no backdrop"); return; }
        var prev = RenderTexture.active;
        RenderTexture.active = tex;
        var read = new Texture2D(tex.width, tex.height, TextureFormat.RGB24, false);
        read.ReadPixels(new Rect(0, 0, tex.width, tex.height), 0, 0);
        read.Apply();
        File.WriteAllBytes(Path.Combine(outDir, file), read.EncodeToPNG());
        RenderTexture.active = prev;
        Destroy(read);
        Log("capture " + file + " rt=" + tex.width + "x" + tex.height);
    }

    private void CaptureCamera(Camera cam, int w, int h, string path)
    {
        if (cam == null) return;
        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
        var prev = cam.targetTexture;
        float prevAspect = cam.aspect;
        cam.targetTexture = rt;
        cam.aspect = (float)w / h;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        cam.targetTexture = prev;
        cam.aspect = prevAspect;
        RenderTexture.active = null;
        Destroy(tex);
        Destroy(rt);
        Log("capture " + Path.GetFileName(path));
    }

    // ------------------------------------------------------------------ recorder

    private void StartRecording(string file, int w, int h, bool ui)
    {
        StopRecording();
        var settings = ScriptableObject.CreateInstance<RecorderControllerSettings>();
        settings.SetRecordModeToManual();
        settings.FrameRate = 30f;
        settings.CapFrameRate = true;

        var movie = ScriptableObject.CreateInstance<MovieRecorderSettings>();
        movie.name = "WaterlineMovie";
        movie.Enabled = true;
        movie.OutputFile = file;
#pragma warning disable CS0618
        movie.OutputFormat = MovieRecorderSettings.VideoRecorderOutputFormat.MP4;
        movie.VideoBitRateMode = VideoBitrateMode.High;
#pragma warning restore CS0618
        movie.CaptureAudio = true;
        var input = new CameraInputSettings
        {
            Source = ImageSource.MainCamera,
            CaptureUI = false,
            OutputWidth = w,
            OutputHeight = h
        };
        movie.ImageInputSettings = input;
        settings.AddRecorderSettings(movie);

        recorder = new RecorderController(settings);
        recorder.PrepareRecording();
        bool ok = recorder.StartRecording();
        Log("record start " + ok + " " + Path.GetFileName(file));
    }

    private void StopRecording()
    {
        if (recorder == null) return;
        recorder.StopRecording();
        recorder = null;
        Log("record stop");
    }

    // ------------------------------------------------------------------ finish

    private void Fail(string message)
    {
        Log("FAIL " + message);
        Finish(1);
    }

    private void Finish(int code)
    {
        exitCode = code;
        finishAt = Time.realtimeSinceStartup + 0.6f;
    }

    private void WriteLog()
    {
        try
        {
            string stateFile = Path.GetFullPath(Path.Combine(Application.dataPath, "../_simshots/waterline_test_state.json"));
            if (File.Exists(stateFile)) File.Delete(stateFile);
            var extra = new StringBuilder();
            extra.AppendLine("--- input ---").Append(snapInput);
            extra.AppendLine("--- lifecycle ---").Append(snapLife);
            extra.AppendLine("--- audio ---").Append(snapAudio);
            extra.AppendLine("--- enter ---").Append(snapEnter);
            File.WriteAllText(Path.Combine(outDir, "capture_" + mode + "_" + state + ".log"),
                log.ToString() + extra.ToString());
        }
        catch (Exception e)
        {
            Debug.LogWarning("[Waterline] finish cleanup: " + e.Message);
        }
    }

    private void Log(string message)
    {
        string line = "[" + DateTime.Now.ToString("HH:mm:ss") + "] " + message;
        log.AppendLine(line);
        Debug.Log("[WaterlineCapture] " + message);
    }
}
