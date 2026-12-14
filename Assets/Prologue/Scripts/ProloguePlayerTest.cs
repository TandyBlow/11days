#if !UNITY_EDITOR
// ProloguePlayerTest.cs
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

// Player 内自动验收：截图 / 流程与分支 / 跳过 / 教学 / 近景 / 性能
public class ProloguePlayerTest : MonoBehaviour
{
    private string mode;
    private string outDir;
    private string variant;
    private string resArg;

    private PrologueDirector dir;
    private PrologueHandoff handoff;
    private GameManager gm;
    private BuildManager buildManager;
    private BuildMenuUI buildMenu;
    private UIManager ui;
    private PrologueAudio audioH;
    private bool lastOk;
    private readonly List<string> results = new List<string>();
    private int passCount, failCount;
    private int sceneLoadCount;
    private bool trackTimer;
    private int timerUpdatesDuringTail, timerUpdatesAfterTail;
    private float lastTimer, lastDur;

    // perf
    private bool perfActive;
    private readonly Dictionary<string, List<float>> perfSamples = new Dictionary<string, List<float>>();
    private readonly Dictionary<string, float> perfBudgets = new Dictionary<string, float>();
    private readonly StringBuilder perfRt = new StringBuilder();

    private static string Arg(string[] a, string key)
    {
        for (int i = 0; i < a.Length - 1; i++) if (a[i] == key) return a[i + 1];
        return null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Boot()
    {
        string[] args = Environment.GetCommandLineArgs();
        string m = Arg(args, "-plMode");
        if (string.IsNullOrEmpty(m)) return;
        string saveDir = Arg(args, "-wlSaveDir");
        if (string.IsNullOrEmpty(saveDir))
            saveDir = Path.Combine(Application.temporaryCachePath, "PrologueIsolation", "s_" + DateTime.UtcNow.Ticks);
        SaveManager.BeginIsolation(saveDir, true);
        var go = new GameObject("[ProloguePlayerTest]");
        DontDestroyOnLoad(go);
        var t = go.AddComponent<ProloguePlayerTest>();
        t.mode = m;
        t.outDir = Arg(args, "-plOut");
        if (string.IsNullOrEmpty(t.outDir)) t.outDir = Path.Combine(Application.temporaryCachePath, "PrologueTestOut");
        t.variant = Arg(args, "-plVariant") ?? "";
        t.resArg = Arg(args, "-plRes");
        Directory.CreateDirectory(t.outDir);
        SceneManager.sceneLoaded += (s, md) => { if (t != null) t.sceneLoadCount++; };
    }

    private void Start()
    {
        UnityEngine.Debug.Log($"[PLTEST] start mode={mode} variant={variant} res={resArg} screen={Screen.width}x{Screen.height} dataPath={Application.dataPath} saveRoot={(SaveManager.IsIsolated ? "isolated" : "NOT-ISOLATED")}");
        StartCoroutine(Run());
    }

    private void OnTimeUpdated(float cur, float dur)
    {
        if (!trackTimer) return;
        lastTimer = cur;
        lastDur = dur;
        if (PrologueBridge.TailActive) timerUpdatesDuringTail++;
        else timerUpdatesAfterTail++;
    }

    private void Update()
    {
        if (!perfActive) return;
        string key;
        if (PrologueDirector.Instance != null)
        {
            var d = PrologueDirector.Instance;
            key = d.CurrentCg <= 0 ? "prologue_black" : ("prologue_cg0" + d.CurrentCg);
        }
        else if (PrologueHandoff.Instance != null && !PrologueHandoff.Instance.TutorialStarted) key = "tail_reveal";
        else key = "tutorial";
        float dt = Time.unscaledDeltaTime;
        if (!perfSamples.TryGetValue(key, out var list)) { list = new List<float>(); perfSamples[key] = list; }
        if (list.Count < 2400) list.Add(dt);
    }

    private void Check(string name, bool ok, string detail = "")
    {
        if (ok) passCount++; else failCount++;
        string line = $"[PLCHECK] {(ok ? "PASS" : "FAIL")} {name} {detail}";
        results.Add(line);
        UnityEngine.Debug.Log(line);
    }

    private void Finish()
    {
        try
        {
            var sb = new StringBuilder();
            sb.AppendLine("mode=" + mode + " variant=" + variant + " pass=" + passCount + " fail=" + failCount);
            foreach (var l in results) sb.AppendLine(l);
            File.WriteAllText(Path.Combine(outDir, "summary_" + mode + "_" + (string.IsNullOrEmpty(variant) ? "default" : variant) + ".txt"), sb.ToString());
            if (perfActive) WritePerf();
        }
        catch (Exception e) { UnityEngine.Debug.LogError("[PLTEST] summary write failed: " + e); }
        UnityEngine.Debug.Log($"[PLTEST] done pass={passCount} fail={failCount}");
        Application.Quit(failCount > 0 ? 1 : 0);
    }

    // ------------------------------------------------------------------ helpers

    private IEnumerator Run()
    {
        if (mode == "stills") yield return RunStills();
        else if (mode == "flow") yield return RunFlow(variant);
        else if (mode == "closeups") yield return RunCloseups();
        else if (mode == "perf") yield return RunPerf();
        else if (mode == "clicks") yield return RunClicks();
        else Check("unknown_mode", false, mode);
        Finish();
    }

    private IEnumerator WaitFor(Func<bool> cond, float timeout)
    {
        float t0 = Time.unscaledTime;
        lastOk = false;
        while (Time.unscaledTime - t0 < timeout)
        {
            if (cond()) { lastOk = true; yield break; }
            yield return null;
        }
        lastOk = cond();
    }

    private IEnumerator StartPrologue(bool ngplus)
    {
        dir = null; handoff = null; gm = null;
        GameManager.ShouldLoadGame = false;
        GameManager.IsNewGamePlusPending = ngplus;
        PrologueBridge.ResetAll();
        SceneManager.LoadScene(PrologueSwitch.SceneName, LoadSceneMode.Single);
        yield return null;
        yield return null;
        float t0 = Time.unscaledTime;
        while (PrologueDirector.Instance == null && Time.unscaledTime - t0 < 5f) yield return null;
        dir = PrologueDirector.Instance;
    }

    private IEnumerator CompleteLineWait(float timeout = 12f)
    {
        float t0 = Time.unscaledTime;
        while (dir != null && !dir.Exiting && !dir.LineFullyShown &&
               dir.Phase != PrologueDirector.StagePhase.Choice && Time.unscaledTime - t0 < timeout)
        {
            dir.DebugAdvance();
            yield return null;
        }
        yield return null;
    }

    private IEnumerator AdvanceOutOfLine(float timeout = 12f)
    {
        // 先补全文本再推进当前台词
        yield return CompleteLineWait(timeout);
        if (dir == null) yield break;
        string id = dir.CurrentLineId;
        dir.DebugAdvance();
        float t0 = Time.unscaledTime;
        while (dir != null && dir.CurrentLineId == id && !dir.Exiting &&
               dir.Phase != PrologueDirector.StagePhase.Choice && Time.unscaledTime - t0 < timeout)
            yield return null;
    }

    private void DumpUiTexts(string tag)
    {
        foreach (Canvas c in FindObjectsOfType<Canvas>(true))
        {
            if (!c.gameObject.activeInHierarchy) continue;
            foreach (TextMeshProUGUI tmp in c.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                if (!tmp.gameObject.activeInHierarchy || string.IsNullOrEmpty(tmp.text)) continue;
                UnityEngine.Debug.Log($"[PLUI-TXT] {tag} canvas={c.name} obj={tmp.name} text={tmp.text} screen={Screen.width}x{Screen.height}");
            }
            foreach (UnityEngine.UI.Text txt in c.GetComponentsInChildren<UnityEngine.UI.Text>(true))
            {
                if (!txt.gameObject.activeInHierarchy || string.IsNullOrEmpty(txt.text)) continue;
                UnityEngine.Debug.Log($"[PLUI-TXT] {tag} canvas={c.name} obj={txt.name} text={txt.text}");
            }
        }
    }

    private void LogUiRect(string label, RectTransform rt)
    {
        if (rt == null) { UnityEngine.Debug.Log($"[PLUI] {label} null"); return; }
        Canvas canvas = rt.GetComponentInParent<Canvas>();
        Camera uiCam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
        Vector3 wc = rt.TransformPoint(rt.rect.center);
        Vector2 sp = RectTransformUtility.WorldToScreenPoint(uiCam, wc);
        UnityEngine.Debug.Log($"[PLUI] {label} center=({sp.x:F1},{sp.y:F1}) size=({rt.rect.width:F0}x{rt.rect.height:F0}) mode={(canvas != null ? canvas.renderMode.ToString() : "no-canvas")} screen={Screen.width}x{Screen.height}");
    }

    private IEnumerator CameraRestore()
    {
        if (dir != null && dir.Cam != null)
        {
            dir.Cam.targetTexture = null;
            dir.Cam.ResetAspect();
            dir.Cam.orthographicSize = 5.4f;
            dir.Cam.transform.position = new Vector3(0f, 0f, -10f);
        }
        yield return null;
    }

    private IEnumerator CaptureToFile(int w, int h, string file, float jpgQuality = 0f)
    {
        if (dir == null || dir.Cam == null) yield break;
        Camera cam = dir.Cam;
        RenderTexture rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32);
        cam.targetTexture = rt;
        cam.aspect = (float)w / h;
        Canvas.ForceUpdateCanvases();
        yield return null;
        yield return null;
        cam.Render();
        RenderTexture prev = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        RenderTexture.active = prev;
        cam.targetTexture = null;
        cam.ResetAspect();
        byte[] bytes = jpgQuality > 0f ? tex.EncodeToJPG((int)jpgQuality) : tex.EncodeToPNG();
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        File.WriteAllBytes(file, bytes);
        Destroy(tex);
        RenderTexture.ReleaseTemporary(rt);
        yield return null;
    }

    // ------------------------------------------------------------------ stills

    private IEnumerator RunStills()
    {
        var resList = new List<Vector2Int>();
        if (string.IsNullOrEmpty(resArg) || resArg == "all")
        {
            resList.Add(new Vector2Int(1280, 720));
            resList.Add(new Vector2Int(1920, 1080));
            resList.Add(new Vector2Int(2560, 1080));
        }
        else
        {
            string[] parts = resArg.Split('x');
            resList.Add(new Vector2Int(int.Parse(parts[0]), int.Parse(parts[1])));
        }
        foreach (var res in resList)
            yield return StillsAtResolution(res.x, res.y);
        Check("stills_complete", true);
    }

    private IEnumerator Shot(int w, int h, string folder, string name, bool subsetSkip)
    {
        bool subset = w != 1280 || h != 720;
        if (subsetSkip && subset) yield break;
        if (!name.StartsWith("03_") && !name.StartsWith("14_") && !name.StartsWith("15_"))
            yield return new WaitForSecondsRealtime(0.3f);
        string path = Path.Combine(outDir, "stills", $"{w}x{h}", folder, name + ".png");
        yield return CaptureToFile(w, h, path);
        UnityEngine.Debug.Log($"[PLTEST] shot {path}");
    }

    private IEnumerator StillsAtResolution(int w, int h)
    {
        yield return StartPrologue(false);
        Check($"stills_{w}x{h}_director", dir != null);
        yield return WaitFor(() => dir != null && dir.CurrentLineId == "call", 6f);
        yield return CompleteLineWait();
        yield return Shot(w, h, "00_black", "01_call", false);

        yield return AdvanceOutOfLine();
        yield return WaitFor(() => dir.CurrentLineId == "call2", 4f);
        yield return CompleteLineWait();
        yield return Shot(w, h, "00_black", "02_call2", true);

        dir.DebugAdvance();
        yield return WaitFor(() => dir.Phase == PrologueDirector.StagePhase.Transition, 3f);
        yield return new WaitForSecondsRealtime(0.42f);
        yield return Shot(w, h, "01_cg01", "03_eyelid_opening", true);

        yield return WaitFor(() => dir.Phase == PrologueDirector.StagePhase.Cg && dir.CurrentLineId == "awake", 8f);
        yield return CompleteLineWait();
        yield return Shot(w, h, "01_cg01", "04_awake", false);

        yield return AdvanceOutOfLine();
        yield return WaitFor(() => dir.CurrentLineId == "beach", 4f);
        yield return CompleteLineWait();
        yield return Shot(w, h, "01_cg01", "05_beach", false);

        dir.DebugAdvance();
        yield return WaitFor(() => dir.Phase == PrologueDirector.StagePhase.Choice && dir.ChoiceVisible, 4f);
        yield return Shot(w, h, "01_cg01", "06_choice", false);
        dir.DebugChoose(1);
        yield return WaitFor(() => dir.CurrentLineId == "answerB", 5f);
        yield return CompleteLineWait();
        yield return Shot(w, h, "01_cg01", "07_answerB", true);

        yield return AdvanceOutOfLine();
        yield return WaitFor(() => dir.CurrentLineId == "intro", 4f);
        yield return CompleteLineWait();
        yield return Shot(w, h, "01_cg01", "08_intro", false);

        dir.DebugAdvance();
        yield return WaitFor(() => dir.CurrentCg == 2 && dir.CurrentLineId == "hand", 9f);
        yield return CompleteLineWait();
        yield return Shot(w, h, "02_cg02", "09_hand_line", false);

        yield return new WaitForSecondsRealtime(3.15f);
        yield return Shot(w, h, "02_cg02", "10_hand_hint", true);

        dir.DebugInjectClick(dir.DebugHandScreenPoint());
        yield return WaitFor(() => dir.CurrentCg == 3 && dir.CurrentLineId == "view", 9f);
        yield return CompleteLineWait();
        yield return Shot(w, h, "03_cg03", "11_view", false);

        yield return AdvanceOutOfLine();
        yield return WaitFor(() => dir.CurrentLineId == "dream", 4f);
        yield return CompleteLineWait();
        yield return Shot(w, h, "03_cg03", "12_dream", false);

        yield return AdvanceOutOfLine();
        yield return WaitFor(() => dir.CurrentLineId == "invite", 4f);
        yield return CompleteLineWait();
        yield return Shot(w, h, "03_cg03", "13_invite", false);

        dir.DebugAdvance();
        yield return WaitFor(() => dir != null && dir.Exiting && dir.DebugCloudActive && dir.DebugCloudProgress >= 0.42f, 4f);
        yield return Shot(w, h, "04_transition", "14_cloud_mid", false);
        yield return WaitFor(() => dir == null || !dir.DebugCloudActive || dir.DebugCloudProgress >= 0.90f, 4f);
        if (dir != null) yield return Shot(w, h, "04_transition", "15_cloud_near_full", true);

        yield return WaitFor(() => SceneManager.GetActiveScene().name == "SampleScene", 10f);
        Check($"stills_{w}x{h}_reached_game", SceneManager.GetActiveScene().name == "SampleScene");
        yield return new WaitForSecondsRealtime(0.3f);
        yield return null;
    }

    // ------------------------------------------------------------------ flow

    private IEnumerator RunFlow(string v)
    {
        if (v == "ngplus")
        {
            yield return FlowStoryAndTutorial(true, 0, false, false);
        }
        else if (v == "fullA")
        {
            yield return FlowStoryAndTutorial(false, 0, false, false);
        }
        else if (v == "fullB")
        {
            yield return FlowStoryAndTutorial(false, 1, false, false);
        }
        else if (v == "cancel_road")
        {
            yield return FlowStoryAndTutorial(false, 0, true, false);
        }
        else if (v == "skip_black")
        {
            yield return FlowSkip("black");
        }
        else if (v == "skip_cg1")
        {
            yield return FlowSkip("cg1");
        }
        else if (v == "skip_hand")
        {
            yield return FlowSkip("hand");
        }
        else if (v == "skip_tail")
        {
            yield return FlowSkip("tail");
        }
        else if (v == "doubleclick")
        {
            yield return FlowDoubleClick();
        }
        else if (v == "hand_key")
        {
            yield return FlowHandKey();
        }
        else if (v == "continue")
        {
            yield return FlowContinue();
        }
        else
        {
            Check("unknown_variant", false, v);
        }
    }

    private IEnumerator FlowStoryAndTutorial(bool ngplus, int choiceIdx, bool cancelRoad, bool quickBlink)
    {
        yield return StartPrologue(ngplus);
        Check("director_ready", dir != null);
        if (dir == null) yield break;
        if (quickBlink) dir.DebugBlinkInterval = 1.0f;
        yield return WaitFor(() => dir.CurrentLineId == "call", 6f);
        Check("call_started", lastOk);
        Check("text_call", dir.CurrentDisplayText == "……醒醒。", dir.CurrentDisplayText);
        yield return CompleteLineWait();
        Check("call_complete", dir.LineFullyShown);
        yield return AdvanceOutOfLine();
        yield return WaitFor(() => dir.CurrentLineId == "call2", 4f);
        Check("call2_started", lastOk);
        yield return CompleteLineWait();

        // CG01 苏醒：脚本睁闭眼序列
        var eyeSeq = new List<int>();
        int lastEye = -1;
        dir.DebugAdvance();
        float tEye = Time.unscaledTime;
        while (dir.Phase != PrologueDirector.StagePhase.Cg && Time.unscaledTime - tEye < 9f)
        {
            int e = dir.DebugEyeMode;
            if (e != lastEye) { eyeSeq.Add(e); lastEye = e; }
            yield return null;
        }
        string seqStr = string.Join(",", eyeSeq.ConvertAll(x => x.ToString()).ToArray());
        Check("wake_eye_sequence", dir.Phase == PrologueDirector.StagePhase.Cg && seqStr.Contains("2") && seqStr.Contains("1,0,1,2") && seqStr.EndsWith("0"), "seq=" + seqStr);
        yield return WaitFor(() => dir.CurrentLineId == "awake" && dir.LineFullyShown, 5f);
        Check("awake_line", lastOk);
        string expAwake = ngplus ? "……早上好。" : "啊，醒了！";
        Check("text_awake", dir.CurrentDisplayText == expAwake, dir.CurrentDisplayText);
        Check("mouth_moved_on_awake", dir.MouthSwitchCount > 0, "switches=" + dir.MouthSwitchCount);
        Check("mouth_idle_original", dir.DebugMouthShape == -1, "shape=" + dir.DebugMouthShape);

        yield return AdvanceOutOfLine();
        yield return WaitFor(() => dir.CurrentLineId == "beach", 4f);
        yield return CompleteLineWait();
        string expBeach = ngplus ? "这回倒是醒得挺早。" : "你怎么又在这儿睡着啦？";
        Check("text_beach", dir.CurrentDisplayText == expBeach, dir.CurrentDisplayText);

        // 选项
        dir.DebugAdvance();
        yield return WaitFor(() => dir.Phase == PrologueDirector.StagePhase.Choice && dir.ChoiceVisible, 4f);
        Check("choice_visible", lastOk);
        Vector2 cA = dir.DebugChoiceScreenCenter(0), cB = dir.DebugChoiceScreenCenter(1);
        Check("choice_layout_two_rows", cA.y > cB.y + 20f && Mathf.Abs(cA.x - cB.x) < 2f && cA.y < Screen.height && cB.y > 0f,
            $"A={cA} B={cB} screen={Screen.width}x{Screen.height}");
        Check("choice_hit_mapping", dir.DebugChoiceHitAt(cA) == 0 && dir.DebugChoiceHitAt(cB) == 1 && dir.DebugChoiceHitAt(new Vector2(4f, 4f)) == -1);
        dir.DebugChoose(choiceIdx);
        yield return WaitFor(() => dir.CurrentLineId == (choiceIdx == 0 ? "answerA" : "answerB"), 5f);
        Check("branch_selected", lastOk && dir.Branch == choiceIdx + 1, "branch=" + dir.Branch);
        yield return CompleteLineWait();
        string expAns = choiceIdx == 0 ? (ngplus ? "……还是没想起来呀。" : "……我是琪拉呀。")
                                       : (ngplus ? "还是那片海滩呀。" : "海滩呀。你……连这里也忘了？");
        Check("text_answer", dir.CurrentDisplayText == expAns, dir.CurrentDisplayText);

        yield return AdvanceOutOfLine();
        yield return WaitFor(() => dir.CurrentLineId == "intro", 4f);
        yield return CompleteLineWait();
        string expIntro = ngplus ? "没关系。我们重新认识一下吧，我叫琪拉。" : "那我们重新认识一下吧。我叫琪拉，是这座岛的神明！";
        Check("text_intro", dir.CurrentDisplayText == expIntro, dir.CurrentDisplayText);

        // CG02 牵手
        dir.DebugAdvance();
        yield return WaitFor(() => dir.CurrentCg == 2 && dir.CurrentLineId == "hand" && dir.LineFullyShown, 9f);
        Check("cg02_hand_line", lastOk);
        int blinkAtCg2 = dir.BlinkCount;
        float cg2ShownAt = Time.unscaledTime;
        Check("hand_hint_hidden_initially", !dir.HandHintVisible);
        Check("auto_blink_on", dir.AutoBlink);
        yield return new WaitForSecondsRealtime(0.6f);
        Vector2 palm = dir.DebugHandScreenPoint();
        Vector2 blank = new Vector2(Screen.width * 0.82f, Screen.height * 0.86f);
        Check("hand_center_in_polygon", dir.PointInHand(palm), palm.ToString());
        Check("blank_outside_polygon", !dir.PointInHand(blank), blank.ToString());
        dir.DebugInjectClick(blank);
        yield return new WaitForSecondsRealtime(0.3f);
        Check("blank_click_no_advance", dir.CurrentLineId == "hand" && dir.Phase == PrologueDirector.StagePhase.Hand);
        Check("hand_hint_hidden_before_delay", !dir.HandHintVisible);
        float hintAt = -1f;
        float th = Time.unscaledTime;
        while (Time.unscaledTime - th < 5f && !dir.HandHintVisible)
        {
            yield return null;
        }
        if (dir.HandHintVisible && hintAt < 0f) hintAt = Time.unscaledTime - cg2ShownAt;
        Check("hand_hint_after_idle", dir.HandHintVisible && hintAt >= 2.6f, $"hintAt={hintAt:F2}");
        dir.DebugInjectClick(blank);
        yield return new WaitForSecondsRealtime(0.2f);
        Check("blank_after_hint_no_advance", dir.CurrentLineId == "hand");
        // 自然眨眼应在 3~7 秒
        float tb = Time.unscaledTime;
        while (Time.unscaledTime - tb < 8f && dir.BlinkCount == blinkAtCg2) yield return null;
        float blinkDelay = Time.unscaledTime - cg2ShownAt;
        Check("blink_natural_interval", dir.BlinkCount > blinkAtCg2 && blinkDelay >= 2.8f && blinkDelay <= 8.0f, $"delay={blinkDelay:F2}");
        // 点掌
        dir.DebugInjectClick(palm);
        yield return WaitFor(() => dir.CurrentCg == 3 || dir.Exiting, 5f);
        Check("palm_click_advances", lastOk && dir.Branch == choiceIdx + 1);
        audioH = PrologueHost.Instance != null ? PrologueHost.Instance.Audio : null;
        Check("rise_once", audioH != null && audioH.RiseCount == 1, audioH != null ? audioH.RiseCount.ToString() : "no-audio");
        yield return WaitFor(() => dir.CurrentCg == 3 && dir.CurrentLineId == "view", 9f);
        Check("cg03_view_starts", lastOk);

        // CG03 台词 + 标点口型停顿（自然打字，观察 dream）
        yield return CompleteLineWait();
        Check("text_view", dir.CurrentDisplayText == "怎么样？很漂亮吧？", dir.CurrentDisplayText);
        yield return AdvanceOutOfLine();
        yield return WaitFor(() => dir.CurrentLineId == "dream", 4f);
        bool sawClosed = false, sawOpen = false;
        float td = Time.unscaledTime;
        while (dir != null && !dir.LineFullyShown && !dir.Exiting && Time.unscaledTime - td < 8f)
        {
            int ms = dir.DebugMouthShape;
            if (ms == 0 && !dir.LineFullyShown) sawClosed = true;
            if (ms >= 1) sawOpen = true;
            yield return null;
        }
        Check("mouth_punctuation_pause", sawClosed && sawOpen, $"closed={sawClosed} open={sawOpen}");
        Check("text_dream", dir.CurrentDisplayText == "你看，田边那块空地，再盖几间小屋就好了。", dir.CurrentDisplayText);
        yield return AdvanceOutOfLine();
        yield return WaitFor(() => dir.CurrentLineId == "invite", 4f);
        yield return CompleteLineWait();
        Check("text_invite", dir.CurrentDisplayText == "要不要留下来帮我？我们一起，把这里变成一座热热闹闹的小镇吧！", dir.CurrentDisplayText);

        // 穿云 → SampleScene
        int loadsBeforeExit = sceneLoadCount;
        timerUpdatesDuringTail = 0; timerUpdatesAfterTail = 0; lastTimer = -1f; lastDur = -1f;
        trackTimer = true;
        GameManager.OnTimeUpdated += OnTimeUpdated;
        dir.DebugAdvance();
        yield return WaitFor(() => SceneManager.GetActiveScene().name == "SampleScene" && PrologueHandoff.Instance != null, 10f);
        Check("entered_sample_scene", lastOk);
        handoff = PrologueHandoff.Instance;
        gm = GameManager.Instance;
        ui = UIManager.Instance;
        Check("single_sample_scene", sceneLoadCount == loadsBeforeExit + 1, $"loads={sceneLoadCount - loadsBeforeExit}");
        Check("tail_flags", PrologueBridge.TailActive && !PrologueBridge.TutorialActive && gm != null && gm.day == 1 && gm.money == 300 && gm.goods == 50,
            gm != null ? $"day={gm.day} money={gm.money} goods={gm.goods}" : "no-gm");
        Check("fade_transparent", ui != null && ui.fadeScreen != null && ui.fadeScreen.color.a < 0.02f);
        Check("cloud_audio_once", PrologueHost.Instance != null && PrologueHost.Instance.Audio.CloudCount == 1, PrologueHost.Instance != null ? PrologueHost.Instance.Audio.CloudCount.ToString() : "no-host");

        yield return WaitFor(() => handoff != null && handoff.TitleAlpha > 0.5f, 6f);
        Check("title_shown_with_sign_glow", lastOk && handoff.SignShowing && handoff.BuildButtonGlow);
        Check("dawn_once", PrologueHost.Instance != null && PrologueHost.Instance.Audio.DawnCount == 1, PrologueHost.Instance != null ? PrologueHost.Instance.Audio.DawnCount.ToString() : "no-host");
        Check("no_day_banner", GameObject.Find("DayBanner") == null);
        Check("no_morning_bubble", KiraController.Instance == null || !KiraController.Instance.SpeechBubbleVisible);
        Check("no_pause_button_during_tail", GameObject.Find("PauseButton") == null);
        Check("timer_frozen_during_tail", timerUpdatesDuringTail == 0 && timerUpdatesAfterTail == 0, $"tail={timerUpdatesDuringTail} after={timerUpdatesAfterTail}");
        float tailElapsed = handoff.TailTime;
        Check("tail_timeline", tailElapsed > 1.5f && tailElapsed < 4.5f, $"t={tailElapsed:F2}");

        yield return WaitFor(() => handoff.TutorialStarted, 8f);
        Check("tutorial_started", lastOk && handoff.TutorialStep == 0 && !PrologueBridge.TailActive && PrologueBridge.TutorialActive && PrologueBridge.TutorialRoadTab);
        Check("title_hidden_at_tutorial", handoff.TitleAlpha < 0.01f);
        Check("sign_showing_at_tutorial", handoff.SignShowing);
        yield return new WaitForSecondsRealtime(0.2f);
        Check("skip_hidden_at_tutorial", PrologueHost.Instance != null && !PrologueHost.Instance.SkipRect.gameObject.activeInHierarchy);
        yield return new WaitForSecondsRealtime(1.0f);
        Check("day_timer_runs_after_tail", timerUpdatesAfterTail > 0 && lastTimer < 119.6f && lastTimer > 108f, $"timer={lastTimer:F2} dur={lastDur:F1} updates={timerUpdatesAfterTail}");
        Check("no_day_banner_later", GameObject.Find("DayBanner") == null);
        Check("objective_step0", handoff.ObjectiveText.Contains("建造") && handoff.BuildButtonGlow, handoff.ObjectiveText);
        DumpUiTexts("tutorial");

        buildMenu = FindObjectOfType<BuildMenuUI>();
        buildManager = BuildManager.Instance;
        Check("refs_ok", buildMenu != null && buildManager != null && gm != null);
        if (buildMenu == null || buildManager == null) yield break;
        LogUiRect("buildButton", buildMenu.BuildButtonRect);

        // 打开建造菜单
        buildMenu.ToggleMenu();
        yield return WaitFor(() => handoff.TutorialStep == 1, 3f);
        Check("step1_road_tab_prompt", lastOk && BuildMenuUI.IsAnyMenuOpen && handoff.RoadTabGlow, handoff.ObjectiveText);
        int roadTab = -1, selTab = -1;
        for (int i = 0; i < buildMenu.Tabs.Count; i++)
        {
            if (buildMenu.Tabs[i].Category == BuildingType.Road) roadTab = i;
            if (buildMenu.Tabs[i].Toggle != null && buildMenu.Tabs[i].Toggle.isOn) selTab = i;
        }
        Check("road_tab_default", roadTab >= 0 && selTab == roadTab, $"roadTab={roadTab} selTab={selTab}");
        if (roadTab >= 0 && buildMenu.Tabs[roadTab].Toggle != null) LogUiRect("roadTab", buildMenu.Tabs[roadTab].Toggle.GetComponent<RectTransform>());
        if (buildMenu.ContentParent != null && buildMenu.ContentParent.childCount >= 1) LogUiRect("roadCard0", buildMenu.ContentParent.GetChild(0) as RectTransform);
        yield return new WaitForSecondsRealtime(0.9f);
        if (roadTab >= 0 && buildMenu.Tabs[roadTab].Toggle != null) LogUiRect("roadTabSettled", buildMenu.Tabs[roadTab].Toggle.GetComponent<RectTransform>());
        if (buildMenu.ContentParent != null && buildMenu.ContentParent.childCount >= 1) LogUiRect("roadCard0Settled", buildMenu.ContentParent.GetChild(0) as RectTransform);
        Check("road_card_present", buildMenu.ContentParent != null && buildMenu.ContentParent.childCount >= 1, "cards=" + (buildMenu.ContentParent != null ? buildMenu.ContentParent.childCount : -1));

        BuildingData roadData = null;
        var db = Resources.Load<BuildingDatabase>("BuildingDatabase");
        if (db != null)
            foreach (var b in db.allBuildings)
                if (b != null && b.buildingType == BuildingType.Road && !b.isTrueVersion && b.unlockDay <= 1) { roadData = b; break; }
        Check("road_data_found", roadData != null);
        if (roadData == null) yield break;
        // 选路：等价于点击道路卡片（卡片会关闭菜单并进入建造模式）
        buildMenu.CloseMenuIfOpen();
        gm.RequestEnterBuildMode(roadData);
        yield return WaitFor(() => handoff.TutorialStep == 2, 3f);
        Check("step2_build_mode", lastOk && gm.CurrentState == GameState.Building && buildManager.SelectedBuilding == roadData && buildManager.HasPreview);
        Check("tab_glow_off", !handoff.RoadTabGlow);

        // 无效落点不推进
        buildManager.HandleTapOnGrid(new Vector3(500f, 500f, 0f));
        yield return null; yield return null;
        Check("invalid_place_no_advance", handoff.TutorialStep == 2 && gm.CurrentState == GameState.Building);

        if (cancelRoad)
        {
            // 取消建造（走右下角“取消”按钮同一入口）
            buildMenu.ToggleMenu();
            yield return WaitFor(() => handoff.TutorialStep == 0, 3f);
            Check("cancel_returns_step0", lastOk && handoff.ObjectiveText.Contains("还没铺路") && !buildManager.InBuildMode && gm.CurrentState == GameState.Normal, handoff.ObjectiveText);
            buildMenu.ToggleMenu();
            yield return WaitFor(() => handoff.TutorialStep == 1, 3f);
            Check("reopen_menu_step1", lastOk);
            buildMenu.CloseMenuIfOpen();
            gm.RequestEnterBuildMode(roadData);
            yield return WaitFor(() => handoff.TutorialStep == 2, 3f);
            Check("reenter_build_step2", lastOk && gm.CurrentState == GameState.Building && buildManager.HasPreview);
        }

        // 有效空地
        GridSystem grid = buildManager.GetGrid();
        int px = -1, py = -1;
        for (int y = grid.height - 3; y >= 2 && px < 0; y--)
            for (int x = 2; x < grid.width - 2; x++)
                if (grid.CanBuildArea(x, y, roadData.width, roadData.height)) { px = x; py = y; break; }
        Check("valid_cell_found", px >= 0, $"cell={px},{py}");
        if (px < 0) yield break;
        Vector3 cellWorld = grid.GetWorldPosition(px, py);
        Camera mainCam = Camera.main;
        Vector3 cellSp = mainCam != null ? mainCam.WorldToScreenPoint(cellWorld) : Vector3.zero;
        if (mainCam != null)
        {
            int vx = -1, vy = -1; Vector3 vsp = Vector3.zero;
            for (int y = 2; y < grid.height - 2 && vx < 0; y++)
                for (int x = 2; x < grid.width - 2; x++)
                    if (grid.CanBuildArea(x, y, roadData.width, roadData.height))
                    {
                        Vector3 wsp = mainCam.WorldToScreenPoint(grid.GetWorldPosition(x, y));
                        if (wsp.x > Screen.width * 0.28f && wsp.x < Screen.width * 0.78f && wsp.y > Screen.height * 0.28f && wsp.y < Screen.height * 0.72f)
                        { vx = x; vy = y; vsp = wsp; break; }
                    }
            UnityEngine.Debug.Log($"[PLUI] roadCellVisible screen=({vsp.x:F1},{vsp.y:F1}) cell=({vx},{vy}) screenSize={Screen.width}x{Screen.height}");
        }
        UnityEngine.Debug.Log($"[PLUI] roadCell screen=({cellSp.x:F1},{cellSp.y:F1}) cell=({px},{py}) screenSize={Screen.width}x{Screen.height}");
        LogUiRect("cancelButtonBefore", buildMenu.BuildButtonRect);
        buildManager.HandleTapOnGrid(cellWorld);
        Check("preview_then_place", buildManager.HasPreview && handoff.TutorialStep == 2);
        buildManager.HandleTapOnGrid(cellWorld);
        yield return null; yield return null;
        Check("road_placed_step3", handoff.TutorialStep == 3 && gm.CurrentState == GameState.Building && gm.totalBuildingsPlaced >= 1, handoff.ObjectiveText);
        Check("step3_cancel_hint", handoff.ObjectiveText.Contains("取消") && handoff.BuildButtonGlow);
        yield return new WaitForSecondsRealtime(0.7f);
        Check("sign_lowered", !handoff.SignShowing);
        if (!buildManager.HasPreview)
        {
            int qx = -1, qy = -1;
            for (int y = 2; y < grid.height - 2 && qx < 0; y++)
                for (int x = 2; x < grid.width - 2; x++)
                    if (grid.CanBuildArea(x, y, roadData.width, roadData.height) && (x != px || y != py)) { qx = x; qy = y; break; }
            if (qx >= 0) buildManager.HandleTapOnGrid(grid.GetWorldPosition(qx, qy));
            yield return null;
        }
        Check("chain_preview_visible", buildManager.HasPreview && handoff.TutorialStep == 3 && gm.CurrentState == GameState.Building);

        // 退出连续铺路（走右下角“取消”按钮同一入口）
        buildMenu.ToggleMenu();
        yield return WaitFor(() => handoff.TutorialStep == 4, 3f);
        Check("step4_after_exit", lastOk && gm.CurrentState == GameState.Normal);
        yield return new WaitForSecondsRealtime(0.4f);
        string post = handoff.ObjectiveText;
        bool bubbleNow = handoff.DebugBubbleScreenInfo(out Vector2 bspNow, out int secsNow);
        if (bubbleNow) UnityEngine.Debug.Log($"[PLUI] bubble screen=({bspNow.x:F1},{bspNow.y:F1}) screenSize={Screen.width}x{Screen.height}");
        Check("postroad_hint_matches_state", bubbleNow
            ? post.Contains("冒泡泡啦") && post.Contains("租金")
            : !post.Contains("冒泡泡啦") && (post.Contains("冒泡泡") || post.Contains("稍等")),
            $"bubble={bubbleNow} post={post}");

        // 等住宅冒泡
        bool bubble = false;
        float tw = Time.unscaledTime;
        while (Time.unscaledTime - tw < 34f && handoff.TutorialStep == 4)
        {
            if (handoff.DebugBubbleScreenInfo(out Vector2 sp, out int secs)) { bubble = true; break; }
            yield return null;
        }
        yield return new WaitForSecondsRealtime(0.35f);
        Check("bubble_appeared", bubble && handoff.ObjectiveText.Contains("冒泡泡啦"), handoff.ObjectiveText);
        BuildingInstance target = null;
        foreach (PlacedObject placed in grid.GetAllPlacedObjects())
        {
            BuildingInstance inst = placed.GetInstance();
            if (inst == null) continue;
            BuildingData d = inst.GetBuildingData();
            if (d != null && d.buildingType == BuildingType.Residential && inst.CurrentState == BuildingInstance.BuildingState.rewardsRequired && inst.IsConnectedToRoad)
            { target = inst; break; }
        }
        Check("bubble_target_found", target != null);
        if (target != null)
        {
            int moneyBefore = gm.money;
            target.HandleInteraction();
            yield return new WaitForSecondsRealtime(0.6f);
            Check("rent_collected", gm.totalMoneyCollected > 0 && gm.money > moneyBefore, $"money {moneyBefore}->{gm.money} collected={gm.totalMoneyCollected}");
            Check("tutorial_finished", !PrologueBridge.TutorialActive && !PrologueBridge.TutorialRoadTab && !PrologueBridge.SessionActive);
            yield return new WaitForSecondsRealtime(0.5f);
            Check("host_cleaned", PrologueHost.Instance == null);
            var card = GameObject.Find("ObjectiveCard");
            Transform hudTextT = card != null ? card.transform.Find("Text") : null;
            var hudText = hudTextT != null ? hudTextT.GetComponent<TextMeshProUGUI>() : null;
            string hudObj = hudText != null ? hudText.text : "";
            Check("hud_hint_released", !string.IsNullOrEmpty(hudObj) && !hudObj.Contains("冒泡泡啦") && !hudObj.Contains("路铺好了"), "hud=" + hudObj);
            Check("day1_still_running", gm.day == 1 && lastTimer > 0f && lastTimer < 118f, $"timer={lastTimer:F2}");
            Check("no_morning_bubble_after_tutorial", KiraController.Instance == null || !KiraController.Instance.SpeechBubbleVisible);
        }
        trackTimer = false;
        GameManager.OnTimeUpdated -= OnTimeUpdated;
    }

    private IEnumerator FlowSkip(string where)
    {
        yield return StartPrologue(false);
        Check("director_ready", dir != null);
        if (dir == null) yield break;
        if (where == "black")
        {
            yield return WaitFor(() => dir.CurrentLineId == "call" && !dir.LineFullyShown, 6f);
            yield return new WaitForSecondsRealtime(0.15f);
            dir.DebugSkip();
        }
        else if (where == "cg1")
        {
            yield return WaitFor(() => dir.CurrentLineId == "beach" && dir.LineFullyShown, 12f);
            dir.DebugSkip();
        }
        else if (where == "hand")
        {
            yield return WaitFor(() => dir.CurrentCg == 2 && dir.CurrentLineId == "hand" && dir.LineFullyShown, 12f);
            yield return new WaitForSecondsRealtime(0.4f);
            dir.DebugSkip();
        }
        else if (where == "tail")
        {
            yield return FlowToTailQuick();
            yield return WaitFor(() => handoff != null && handoff.TitleAlpha > 0.1f, 5f);
            Check("tail_ready", lastOk, handoff != null ? handoff.DebugState() : "no-handoff");
            handoff.DebugSkipTail();
            float ts = Time.unscaledTime;
            yield return WaitFor(() => handoff.TutorialStarted, 4f);
            Check("tail_skip_fast", lastOk && Time.unscaledTime - ts < 2.2f, $"dt={Time.unscaledTime - ts:F2}");
            Check("tail_skip_flags", !PrologueBridge.SkippedStory && PrologueBridge.TutorialActive && handoff.TutorialStep == 0 && handoff.SignShowing, handoff.DebugState());
            Check("tail_skip_obj", handoff.ObjectiveText.Contains("建造") && handoff.BuildButtonGlow, handoff.ObjectiveText);
            yield return FinishCheckHostAlive();
            yield break;
        }
        yield return WaitFor(() => SceneManager.GetActiveScene().name == "SampleScene" && PrologueHandoff.Instance != null, 10f);
        Check("skip_entered_game", lastOk);
        handoff = PrologueHandoff.Instance;
        gm = GameManager.Instance;
        Check("skip_flag", PrologueBridge.SkippedStory);
        float t0 = Time.unscaledTime;
        yield return WaitFor(() => handoff != null && handoff.TutorialStarted, 5f);
        Check("skip_tutorial_fast", lastOk && Time.unscaledTime - t0 < 3.0f, $"dt={Time.unscaledTime - t0:F2}");
        Check("skip_no_title", handoff.TitleAlpha < 0.01f && !handoff.SignShowing);
        Check("skip_no_dawn", PrologueHost.Instance == null || PrologueHost.Instance.Audio.DawnCount == 0);
        Check("skip_step0", handoff.TutorialStep == 0 && PrologueBridge.TutorialActive && handoff.ObjectiveText.Contains("建造") && handoff.BuildButtonGlow, handoff.ObjectiveText);
        Check("skip_cleanup", PrologueDirector.Instance == null);
        yield return FinishCheckHostAlive();
    }

    private IEnumerator FinishCheckHostAlive()
    {
        yield return new WaitForSecondsRealtime(0.3f);
        Check("host_tail_skip_alive", PrologueHost.Instance != null, "");
        Check("day1_state", GameManager.Instance != null && GameManager.Instance.day == 1 && GameManager.Instance.CurrentState == GameState.Normal);
    }

    private IEnumerator FlowToTailQuick()
    {
        yield return StartPrologue(false);
        if (dir == null) yield break;
        dir.DebugBlinkInterval = 1.0f;
        yield return WaitFor(() => dir.CurrentLineId == "call", 6f);
        yield return AdvanceOutOfLine();
        yield return WaitFor(() => dir.CurrentLineId == "call2", 4f);
        yield return AdvanceOutOfLine();
        yield return WaitFor(() => dir.CurrentLineId == "awake" && dir.LineFullyShown, 9f);
        yield return AdvanceOutOfLine();
        yield return WaitFor(() => dir.CurrentLineId == "beach", 4f);
        yield return CompleteLineWait(); dir.DebugAdvance();
        yield return WaitFor(() => dir.Phase == PrologueDirector.StagePhase.Choice && dir.ChoiceVisible, 4f);
        dir.DebugChoose(0);
        yield return WaitFor(() => dir.CurrentLineId == "answerA", 5f);
        yield return AdvanceOutOfLine();
        yield return WaitFor(() => dir.CurrentLineId == "intro", 4f);
        yield return AdvanceOutOfLine();
        yield return WaitFor(() => dir.CurrentCg == 2 && dir.CurrentLineId == "hand", 9f);
        yield return CompleteLineWait();
        dir.DebugInjectClick(dir.DebugHandScreenPoint());
        yield return WaitFor(() => dir.CurrentCg == 3 && dir.CurrentLineId == "view", 9f);
        yield return CompleteLineWait(); dir.DebugAdvance();
        yield return WaitFor(() => dir.CurrentLineId == "dream", 4f);
        yield return CompleteLineWait(); dir.DebugAdvance();
        yield return WaitFor(() => dir.CurrentLineId == "invite", 4f);
        yield return CompleteLineWait(); dir.DebugAdvance();
        yield return WaitFor(() => SceneManager.GetActiveScene().name == "SampleScene" && PrologueHandoff.Instance != null, 10f);
        handoff = PrologueHandoff.Instance;
    }

    private IEnumerator FlowHandKey()
    {
        yield return StartPrologue(false);
        if (dir == null) yield break;
        dir.DebugBlinkInterval = 1.0f;
        yield return WaitFor(() => dir.CurrentLineId == "call", 6f);
        yield return AdvanceOutOfLine();
        yield return WaitFor(() => dir.CurrentLineId == "call2", 4f);
        yield return AdvanceOutOfLine();
        yield return WaitFor(() => dir.CurrentLineId == "awake" && dir.LineFullyShown, 9f);
        yield return AdvanceOutOfLine();
        yield return WaitFor(() => dir.CurrentLineId == "beach", 4f);
        yield return CompleteLineWait(); dir.DebugAdvance();
        yield return WaitFor(() => dir.Phase == PrologueDirector.StagePhase.Choice && dir.ChoiceVisible, 4f);
        // 键盘：左右切换 + 确认，选 A（默认已是 A，按左保持 A）
        dir.DebugAdvance();
        yield return WaitFor(() => dir.CurrentLineId == "answerA", 5f);
        Check("keyboard_choice_A", lastOk && dir.Branch == 1);
        yield return AdvanceOutOfLine();
        yield return WaitFor(() => dir.CurrentLineId == "intro", 4f);
        yield return AdvanceOutOfLine();
        yield return WaitFor(() => dir.CurrentCg == 2 && dir.CurrentLineId == "hand" && dir.LineFullyShown, 9f);
        // 键盘确认键伸手（不点击）
        yield return new WaitForSecondsRealtime(0.3f);
        dir.DebugAdvance();
        yield return WaitFor(() => dir.CurrentCg == 3 || dir.Exiting, 5f);
        Check("keyboard_hand_confirm", lastOk);
        Check("keyboard_hand_rise", PrologueHost.Instance != null && PrologueHost.Instance.Audio.RiseCount == 1);
        yield return WaitFor(() => dir.CurrentLineId == "view", 8f);
        Check("keyboard_reaches_cg3", lastOk);
    }

    private IEnumerator FlowDoubleClick()
    {
        yield return StartPrologue(false);
        if (dir == null) yield break;
        dir.DebugBlinkInterval = 1.0f;
        yield return WaitFor(() => dir.CurrentLineId == "call", 6f);
        // 连点：一帧内补全，多帧连点只推进一行
        yield return CompleteLineWait();
        dir.DebugInjectClick(new Vector2(Screen.width * 0.5f, Screen.height * 0.5f));
        dir.DebugAdvance();
        yield return null;
        yield return null;
        Check("double_click_single_advance", dir.CurrentLineId == "call2", dir.DebugState());
        // 双跳：连续两次 skip 只走一次退出
        dir.DebugSkip();
        dir.DebugSkip();
        yield return WaitFor(() => dir == null || dir.Exiting, 2f);
        Check("double_skip_single_exit", dir != null && dir.Exiting);
        int loads0 = sceneLoadCount;
        yield return WaitFor(() => SceneManager.GetActiveScene().name == "SampleScene" && PrologueHandoff.Instance != null, 10f);
        Check("exit_loaded_once", lastOk && sceneLoadCount == loads0 + 1, $"loads={sceneLoadCount - loads0}");
        handoff = PrologueHandoff.Instance;
        float t0 = Time.unscaledTime;
        yield return WaitFor(() => handoff != null && handoff.TutorialStarted, 5f);
        Check("exit_tutorial_started", lastOk && handoff.TutorialStep == 0 && PrologueBridge.SkippedStory && PrologueBridge.TutorialActive);
        Check("single_scene_after_exit", SceneManager.sceneCount == 1, "count=" + SceneManager.sceneCount);
    }

    private IEnumerator FlowContinue()
    {
        // 模拟主菜单“继续”：直接读档进入 SampleScene，绕过序章
        PrologueBridge.ResetAll();
        GameManager.ShouldLoadGame = true;
        GameManager.IsNewGamePlusPending = false;
        SceneManager.LoadScene("SampleScene", LoadSceneMode.Single);
        yield return null; yield return null;
        gm = GameManager.Instance;
        Check("continue_no_handoff", FindObjectOfType<PrologueHandoff>() == null && !PrologueBridge.TailActive && !PrologueBridge.SessionActive);
        Check("continue_loaded_save", gm != null && gm.day > 1, gm != null ? "day=" + gm.day : "no-gm");
        ui = UIManager.Instance;
        yield return new WaitForSecondsRealtime(0.25f);
        Check("continue_opening_fade_runs", ui != null && ui.fadeScreen != null && ui.fadeScreen.color.a > 0.05f && ui.fadeScreen.raycastTarget,
            ui != null && ui.fadeScreen != null ? $"a={ui.fadeScreen.color.a:F2}" : "no-ui");
        yield return new WaitForSecondsRealtime(1.0f);
        Check("continue_opening_fade_finished", ui != null && ui.fadeScreen != null && ui.fadeScreen.color.a < 0.02f && !ui.fadeScreen.raycastTarget,
            ui != null && ui.fadeScreen != null ? $"a={ui.fadeScreen.color.a:F2}" : "no-ui");
    }

    // ------------------------------------------------------------------ clicks

    private IEnumerator RunClicks()
    {
        int[][] res = { new[] { 1280, 720 }, new[] { 1920, 1080 }, new[] { 2560, 1080 } };
        foreach (int[] r in res) yield return ClicksAtResolution(r[0], r[1]);
        Check("clicks_complete", true);
    }

    private IEnumerator ClicksAtResolution(int w, int h)
    {
        yield return StartPrologue(false);
        if (dir == null) { Check($"clicks_{w}x{h}_director", false); yield break; }
        Camera cam = dir.Cam;
        RenderTexture rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32);
        cam.targetTexture = rt;
        cam.aspect = (float)w / h;
        yield return null; yield return null;
        dir.DebugBlinkInterval = 1.2f;
        yield return WaitFor(() => dir.CurrentLineId == "call", 6f);
        yield return AdvanceOutOfLine();
        yield return WaitFor(() => dir.CurrentLineId == "call2", 4f);
        yield return AdvanceOutOfLine();
        yield return WaitFor(() => dir.CurrentLineId == "awake" && dir.LineFullyShown, 9f);
        yield return AdvanceOutOfLine();
        yield return WaitFor(() => dir.CurrentLineId == "beach", 4f);
        yield return CompleteLineWait();
        dir.DebugAdvance();
        yield return WaitFor(() => dir.Phase == PrologueDirector.StagePhase.Choice && dir.ChoiceVisible, 4f);
        Vector2 cA = dir.DebugChoiceScreenCenter(0), cB = dir.DebugChoiceScreenCenter(1);
        bool inScreen = cA.x > 0 && cA.x < w && cA.y > 0 && cA.y < h && cB.x > 0 && cB.x < w && cB.y > 0 && cB.y < h;
        Check($"clicks_{w}x{h}_choice_centers", inScreen && dir.DebugChoiceHitAt(cA) == 0 && dir.DebugChoiceHitAt(cB) == 1, $"A={cA} B={cB}");
        yield return new WaitForSecondsRealtime(0.3f);
        dir.DebugInjectClick(cB);
        yield return WaitFor(() => dir.CurrentLineId == "answerB" && dir.Branch == 2, 3f);
        Check($"clicks_{w}x{h}_choice_click_b", lastOk, $"line={dir.CurrentLineId} branch={dir.Branch}");
        yield return CompleteLineWait();
        yield return AdvanceOutOfLine();
        yield return WaitFor(() => dir.CurrentLineId == "intro", 4f);
        yield return CompleteLineWait();
        dir.DebugDialogueBounds(out Vector2 dmin, out Vector2 dmax);
        Vector3 faceSp = cam.WorldToScreenPoint(dir.FaceWorld(1));
        bool faceInBox = faceSp.x >= dmin.x && faceSp.x <= dmax.x && faceSp.y >= dmin.y && faceSp.y <= dmax.y;
        Check($"clicks_{w}x{h}_dialogue_bounds", dmin.x >= -1f && dmin.y >= -1f && dmax.x <= w + 1f && dmax.y <= h + 1f && !faceInBox,
            $"min={dmin} max={dmax} face=({faceSp.x:F0},{faceSp.y:F0})");
        dir.DebugAdvance();
        yield return WaitFor(() => dir.CurrentCg == 2 && dir.CurrentLineId == "hand" && dir.LineFullyShown, 9f);
        Vector2 palm = dir.DebugHandScreenPoint();
        bool palmIn = palm.x > 0 && palm.x < w && palm.y > 0 && palm.y < h;
        bool cornerOut = !dir.PointInHand(new Vector2(w - 12f, 12f));
        Check($"clicks_{w}x{h}_hand_center", palmIn && dir.PointInHand(palm) && cornerOut, $"palm={palm}");
        dir.DebugDialogueBounds(out Vector2 hmin, out Vector2 hmax);
        bool palmInDialogue = palm.x >= hmin.x && palm.x <= hmax.x && palm.y >= hmin.y && palm.y <= hmax.y;
        Check($"clicks_{w}x{h}_dialogue_avoids_hand", hmin.x >= -1f && hmin.y >= -1f && hmax.x <= w + 1f && hmax.y <= h + 1f && !palmInDialogue,
            $"min={hmin} max={hmax} palm={palm}");
        dir.DebugInjectClick(new Vector2(w - 12f, 12f));
        yield return new WaitForSecondsRealtime(0.2f);
        Check($"clicks_{w}x{h}_blank_no_advance", dir.CurrentLineId == "hand");
        dir.DebugInjectClick(palm);
        yield return WaitFor(() => dir.CurrentCg == 3, 4f);
        Check($"clicks_{w}x{h}_hand_click_advances", dir.CurrentCg == 3);
        cam.targetTexture = null;
        cam.ResetAspect();
        RenderTexture.ReleaseTemporary(rt);
        yield return null;
    }

    // ------------------------------------------------------------------ closeups

    private IEnumerator RunCloseups()
    {
        Directory.CreateDirectory(Path.Combine(outDir, "closeups"));
        // CG01
        yield return StartPrologue(false);
        if (dir == null) { Check("closeup_director", false); yield break; }
        yield return WaitFor(() => dir.CurrentLineId == "call", 6f);
        yield return AdvanceOutOfLine();
        yield return WaitFor(() => dir.CurrentLineId == "call2", 4f);
        yield return AdvanceOutOfLine();
        yield return WaitFor(() => dir.CurrentLineId == "awake" && dir.LineFullyShown, 9f);
        yield return AdvanceOutOfLine();
        yield return WaitFor(() => dir.CurrentLineId == "beach", 4f);
        yield return CompleteLineWait(); dir.DebugAdvance();
        yield return WaitFor(() => dir.Phase == PrologueDirector.StagePhase.Choice && dir.ChoiceVisible, 4f);
        dir.DebugChoose(0);
        yield return WaitFor(() => dir.CurrentLineId == "answerA", 5f);
        yield return AdvanceOutOfLine();
        yield return WaitFor(() => dir.CurrentLineId == "intro" && !dir.LineFullyShown, 4f);
        yield return CloseupSegment(1, "intro");
        yield return AdvanceOutOfLine();

        // CG02
        yield return WaitFor(() => dir.CurrentCg == 2 && dir.CurrentLineId == "hand" && !dir.LineFullyShown, 9f);
        yield return CloseupSegment(2, "hand");
        dir.DebugInjectClick(dir.DebugHandScreenPoint());

        // CG03
        yield return WaitFor(() => dir.CurrentCg == 3 && dir.CurrentLineId == "view" && !dir.LineFullyShown, 9f);
        yield return CloseupSegment(3, "view");
        Check("closeups_complete", true);
    }

    private IEnumerator CloseupSegment(int cg, string leadLine)
    {
        if (dir == null) yield break;
        Camera cam = dir.Cam;
        Vector3 face = dir.FaceWorld(cg);
        cam.orthographicSize = PrologueData.FaceCloseupOrtho(cg);
        cam.transform.position = new Vector3(face.x, face.y, -10f);
        const int W = 1280, H = 720;
        RenderTexture rt = RenderTexture.GetTemporary(W, H, 24, RenderTextureFormat.ARGB32);
        cam.targetTexture = rt;
        cam.aspect = (float)W / H;
        string folder = Path.Combine(outDir, "closeups", "cg0" + cg);
        Directory.CreateDirectory(folder);

        int frame = 0;
        float startT = Time.unscaledTime;
        float nextSample = 0f;
        bool triggeredIdle = false;
        bool advanced = false;
        int blinksAtStart = dir.BlinkCount;
        Texture2D tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        float dur = cg == 1 ? 6.0f : 5.2f;
        while (Time.unscaledTime - startT < dur)
        {
            float local = Time.unscaledTime - startT;
            // 自然说话：首句自然打完后，CG01/CG03 再推进到下一句看更多口型
            if (!advanced && cg == 3 && leadLine == "view" && local > 1.4f && dir.LineFullyShown)
            {
                dir.DebugAdvance();
                advanced = true;
            }
            if (!triggeredIdle && local > (cg == 1 ? 3.0f : (cg == 2 ? 1.6f : 3.2f)))
            {
                triggeredIdle = true;
                dir.DebugTriggerBlink();
            }
            if (local > nextSample)
            {
                nextSample += 1f / 30f;
                cam.Render();
                RenderTexture prev = RenderTexture.active;
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
                tex.Apply();
                RenderTexture.active = prev;
                File.WriteAllBytes(Path.Combine(folder, $"f_{frame:D4}.jpg"), tex.EncodeToJPG(88));
                frame++;
            }
            yield return null;
        }
        // 近景静帧：眼 3 态 x 口 5 态
        cam.Render();
        yield return AssertCloseupStills(cam, rt, tex, cg, folder, W, H);
        Destroy(tex);
        cam.targetTexture = null;
        cam.ResetAspect();
        RenderTexture.ReleaseTemporary(rt);
        cam.orthographicSize = 5.4f;
        cam.transform.position = new Vector3(0f, 0f, -10f);
        dir.DebugSetEyes(0);
        dir.DebugSetMouth(-1);
        dir.DebugSetAutoBlink(true);
        UnityEngine.Debug.Log($"[PLTEST] closeup cg0{cg} frames={frame} blinks={dir.BlinkCount - blinksAtStart} mouthSwitches={dir.MouthSwitchCount}");
        Check($"closeup_cg0{cg}_blinked", dir.BlinkCount > blinksAtStart, $"blinks={dir.BlinkCount - blinksAtStart}");
        Check($"closeup_cg0{cg}_mouthed", dir.MouthSwitchCount > 0, $"mouth={dir.MouthSwitchCount}");
        yield return null;
    }

    private IEnumerator AssertCloseupStills(Camera cam, RenderTexture rt, Texture2D tex, int cg, string folder, int W, int H)
    {
        dir.DebugSetAutoBlink(false);
        string[] eyeNames = { "open", "half", "closed" };
        for (int i = 0; i < 3; i++)
        {
            dir.DebugSetEyes(i);
            yield return null;
            cam.Render();
            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(Path.Combine(folder, $"still_eyes_{eyeNames[i]}.jpg"), tex.EncodeToJPG(90));
        }
        dir.DebugSetEyes(0);
        string[] mouthNames = { "rest", "small", "wide", "round", "original" };
        int[] mouthShapes = { 0, 1, 2, 3, -1 };
        for (int i = 0; i < mouthShapes.Length; i++)
        {
            dir.DebugSetMouth(mouthShapes[i]);
            yield return null;
            cam.Render();
            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(Path.Combine(folder, $"still_mouth_{mouthNames[i]}.jpg"), tex.EncodeToJPG(90));
        }
    }

    // ------------------------------------------------------------------ perf

    private IEnumerator RunPerf()
    {
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = -1;
        perfActive = true;
        yield return StartPrologue(false);
        if (dir == null) { Check("perf_director", false); yield break; }
        dir.DebugBlinkInterval = 1.2f;
        yield return WaitFor(() => dir.CurrentLineId == "call", 6f);
        yield return new WaitForSecondsRealtime(1.5f);
        yield return AdvanceOutOfLine();
        yield return WaitFor(() => dir.CurrentLineId == "call2", 4f);
        yield return AdvanceOutOfLine();
        yield return WaitFor(() => dir.CurrentLineId == "awake" && dir.LineFullyShown, 9f);
        yield return new WaitForSecondsRealtime(2.0f);
        yield return AdvanceOutOfLine();
        yield return WaitFor(() => dir.CurrentLineId == "beach", 4f);
        yield return new WaitForSecondsRealtime(2.0f);
        dir.DebugAdvance();
        yield return WaitFor(() => dir.Phase == PrologueDirector.StagePhase.Choice && dir.ChoiceVisible, 4f);
        dir.DebugChoose(0);
        yield return WaitFor(() => dir.CurrentLineId == "answerA", 5f);
        yield return AdvanceOutOfLine();
        yield return WaitFor(() => dir.CurrentLineId == "intro", 4f);
        yield return new WaitForSecondsRealtime(2.5f);
        yield return AdvanceOutOfLine();
        yield return WaitFor(() => dir.CurrentCg == 2 && dir.CurrentLineId == "hand", 9f);
        yield return new WaitForSecondsRealtime(2.0f);
        // 近景/多分辨率 RT 渲染成本
        float origOrtho = dir.Cam.orthographicSize;
        Vector3 origPos = dir.Cam.transform.position;
        int[,] res = { { 1280, 720 }, { 1920, 1080 }, { 2560, 1080 } };
        for (int r = 0; r < 3; r++)
        {
            int w = res[r, 0], h = res[r, 1];
            RenderTexture rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32);
            dir.Cam.targetTexture = rt;
            dir.Cam.aspect = (float)w / h;
            yield return null; yield return null;
            var sw = new Stopwatch();
            double sumMs = 0, maxMs = 0; int n = 90;
            float t0 = Time.unscaledTime;
            for (int i = 0; i < n; i++)
            {
                sw.Restart();
                dir.Cam.Render();
                double ms = sw.Elapsed.TotalMilliseconds;
                sumMs += ms; if (ms > maxMs) maxMs = ms;
                yield return null;
            }
            float elapsed = Time.unscaledTime - t0;
            perfRt.AppendLine($"rt_{w}x{h}: render_ms_avg={sumMs / n:F2} render_ms_max={maxMs:F2} frame_ms_avg={elapsed * 1000f / n:F2} fps={n / Mathf.Max(0.001f, elapsed):F1}");
            dir.Cam.targetTexture = null;
            dir.Cam.ResetAspect();
            RenderTexture.ReleaseTemporary(rt);
            yield return null;
        }
        dir.Cam.orthographicSize = origOrtho;
        dir.Cam.transform.position = origPos;
        yield return new WaitForSecondsRealtime(1.5f);
        dir.DebugInjectClick(dir.DebugHandScreenPoint());
        yield return WaitFor(() => dir.CurrentCg == 3 && dir.CurrentLineId == "view", 9f);
        yield return new WaitForSecondsRealtime(2.5f);
        yield return AdvanceOutOfLine();
        yield return WaitFor(() => dir.CurrentLineId == "dream", 4f);
        yield return CompleteLineWait(); dir.DebugAdvance();
        yield return WaitFor(() => dir.CurrentLineId == "invite", 4f);
        yield return CompleteLineWait(); dir.DebugAdvance();
        yield return WaitFor(() => SceneManager.GetActiveScene().name == "SampleScene" && PrologueHandoff.Instance != null, 10f);
        handoff = PrologueHandoff.Instance;
        if (handoff != null)
        {
            yield return WaitFor(() => handoff.TutorialStarted, 8f);
            yield return new WaitForSecondsRealtime(2.0f);
        }
        perfActive = false;
        WritePerf();
        Check("perf_ran", true);
    }

    private void WritePerf()
    {
        var sb = new StringBuilder();
        sb.AppendLine("prologue perf (vsync=0, targetFrameRate=-1, window=" + Screen.width + "x" + Screen.height + ")");
        foreach (var kv in perfSamples)
        {
            var l = kv.Value;
            if (l.Count == 0) continue;
            l.Sort();
            double sum = 0; foreach (var x in l) sum += x;
            float avg = (float)(sum / l.Count);
            float p95 = l[Mathf.Min(l.Count - 1, (int)(l.Count * 0.95f))];
            float max = l[l.Count - 1];
            sb.AppendLine($"{kv.Key}: frames={l.Count} frame_ms_avg={avg * 1000f:F2} p95={p95 * 1000f:F2} max={max * 1000f:F2} fps_avg={1f / Mathf.Max(0.0001f, avg):F1}");
        }
        sb.Append(perfRt.ToString());
        File.WriteAllText(Path.Combine(outDir, "perf.txt"), sb.ToString());
        UnityEngine.Debug.Log("[PLTEST] perf written\n" + sb);
    }
}
#endif
