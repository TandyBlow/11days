// WaterlineMenuTransition.cs
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// R12.4.1 生产菜单转场：当前菜单画面直接扭曲并淡入黑屏，黑幕覆盖场景切换直到目标就绪。
// 旧入水动画仍在 WaterlineEnter.cs，可用 -wlLegacyDive 独立恢复（见 openspec 的 02_素材与恢复）。
public class WaterlineMenuTransition : MonoBehaviour
{
    private const float LoadTimeout = 25f;
    private const float BlackMinHold = 0.12f;
    private const float PeakDistort = 1.35f;
    private float DistortEnd = 0.55f;
    private float BlackStart = 0.10f;
    private float BlackEnd = 0.62f;
    private float LoadAt = 0.05f;
    private float loadHold;

    private WaterlineMenuController ctl;
    private WaterlineAudio audio;
    private Image fade;
    private WaterlineDiveRefract refract;
    private Camera cam;
    private AsyncOperation loadOp;
    private Action<WaterlineEnterKind> onCommit;
    private WaterlineEnterKind kind;
    private string targetScene = "";
    private bool active, paused, failed, committed, loadingStarted, activating;
    private bool forceFailOnce;
    private float t, pausedT;
    private int loadRetries;
    private bool loggedBlack, loggedWait;
    private readonly List<string> timeline = new List<string>();

    public bool Active => active;
    public bool Paused => paused;
    public bool Failed => failed;
    public bool Committed => committed;
    public bool LoadingStarted => loadingStarted;
    public float TimeNow => paused ? pausedT : t;
    public float DistortStrength { get; private set; }
    public float CoverAlpha { get; private set; }
    public string TargetScene => targetScene;
    public bool LegacyUnused => audio == null;

    public static bool LegacyDiveEnabled
    {
        get
        {
            try { return Array.IndexOf(Environment.GetCommandLineArgs(), "-wlLegacyDive") >= 0; }
            catch { return false; }
        }
    }

    public void Init(WaterlineMenuController controller, WaterlineAudio wlAudio, Image fadeImage)
    {
        ctl = controller;
        audio = wlAudio;
        fade = fadeImage;
    }

    public void ForceNextFailure() { forceFailOnce = true; }

    public bool Begin(WaterlineEnterKind k, WaterlineButton source, Action<WaterlineEnterKind> commit, bool pauseAtZero = false, bool silentMode = false)
    {
        if (active) return false;
        kind = k;
        onCommit = commit;
        ApplyKindTimeline(k);
        loadHold = ReadLoadHold();
        active = true;
        failed = false;
        paused = false;
        committed = false;
        activating = false;
        loadingStarted = false;
        loadOp = null;
        t = 0f;
        pausedT = 0f;
        loadRetries = 0;
        loggedBlack = loggedWait = false;
        timeline.Clear();
        cam = ctl.Cam;
        if (cam != null)
        {
            refract = cam.GetComponent<WaterlineDiveRefract>();
            if (refract == null) refract = cam.gameObject.AddComponent<WaterlineDiveRefract>();
            refract.SetStrength(0f);
        }
        targetScene = (k == WaterlineEnterKind.NewGame && PrologueSwitch.Enabled) ? PrologueSwitch.SceneName : WaterlineMenuController.GameScene;
        source?.HoldForEnter();
        source?.PlayBurst();
        Log($"begin kind={k} target={targetScene} silent={silentMode}");
        if (pauseAtZero)
        {
            paused = true;
            pausedT = 0f;
            ApplyState(0f);
        }
        return true;
    }

    public void DebugSetPaused(bool on, float at)
    {
        paused = on;
        pausedT = at;
        if (on) ApplyState(at);
        else t = Mathf.Max(t, at);
    }

    public void DebugCancel()
    {
        if (!active && !paused) return;
        ResetVisuals();
        active = false;
        paused = false;
        failed = false;
        committed = false;
        loadingStarted = false;
        activating = false;
        loadOp = null;
        Log("debug-cancel");
    }

    public void Tick(float dt)
    {
        if (!active) return;
        if (paused) { ApplyState(pausedT); return; }
        if (dt > 0.05f) dt = 0.05f;
        t += dt;
        ApplyState(t);
        if (failed) return;
        if (!loadingStarted && t >= LoadAt) StartLoad();
        if (loadingStarted && !committed && !failed)
        {
            bool ready = loadOp != null && (loadOp.progress >= 0.9f || loadOp.isDone);
            if (t >= BlackEnd && !loggedBlack)
            {
                loggedBlack = true;
                Log($"black-full t={t:F3} ready={ready} progress={(loadOp != null ? loadOp.progress : 0f):F2}");
            }
            if (t >= BlackEnd + BlackMinHold + loadHold && ready) Commit();
            else if (t >= BlackEnd && !ready && !loggedWait)
            {
                loggedWait = true;
                Log($"wait-load t={t:F3} progress={(loadOp != null ? loadOp.progress : 0f):F2}");
            }
            else if (t >= BlackEnd && !ready && t >= BlackEnd + LoadTimeout * (loadRetries + 1))
            {
                // 暗场后不再切回菜单：保持黑幕重试加载
                RetryLoad();
            }
        }
    }

    private void ApplyKindTimeline(WaterlineEnterKind k)
    {
        if (k == WaterlineEnterKind.Continue)
        {
            LoadAt = 0.04f; DistortEnd = 0.54f; BlackStart = 0.42f; BlackEnd = 0.68f;
        }
        else if (PrologueSwitch.Enabled)
        {
            LoadAt = 0.10f; DistortEnd = 3.60f; BlackStart = 2.70f; BlackEnd = 3.90f;
        }
        else
        {
            LoadAt = 0.15f; DistortEnd = 0.80f; BlackStart = 0.62f; BlackEnd = 1.02f;
        }
    }

    private static float ReadLoadHold()
    {
        try
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++)
                if (args[i] == "-r1243loadhold")
                {
                    float v;
                    if (float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v))
                        return Mathf.Clamp(v, 0f, 8f);
                }
        }
        catch { }
        return 0f;
    }

    private void StartLoad()
    {
        loadingStarted = true;
        if (forceFailOnce)
        {
            forceFailOnce = false;
            Fail("forced-test-failure");
            return;
        }
        try
        {
            loadOp = SceneManager.LoadSceneAsync(targetScene);
            if (loadOp == null) { Fail("load-op-null"); return; }
            loadOp.allowSceneActivation = false;
            Log($"load-start target={targetScene} progress={loadOp.progress:F2}");
        }
        catch (Exception e)
        {
            Fail("load-exception: " + e.Message);
        }
    }

    private void RetryLoad()
    {
        loadRetries++;
        Log($"reload t={t:F3} attempt={loadRetries} progress={(loadOp != null ? loadOp.progress : 0f):F2}");
        loadingStarted = false;
        loadOp = null;
        StartLoad();
    }

    private void Commit()
    {
        committed = true;
        try
        {
            onCommit?.Invoke(kind);
        }
        catch (Exception e)
        {
            committed = false;
            Fail("commit-exception: " + e.Message);
            return;
        }
        if (failed) return;
        activating = true;
        Log($"commit kind={kind} t={t:F3} loadProgress={(loadOp != null ? loadOp.progress : 0f):F2}");
        if (fade != null) fade.color = Color.black;
        if (refract != null) refract.SetStrength(0f);
        // 黑幕跨场景：先立幕再激活，目标场景就绪后由幕布自行淡出
        R1241Curtain.Show(1f, true);
        R1241Curtain.HoldUntilReady(targetScene, 0.5f, 15f);
        try { loadOp.allowSceneActivation = true; }
        catch (Exception e) { Log("activate-exception " + e.Message); }
    }

    private void Fail(string reason)
    {
        if (failed) return;
        failed = true;
        active = false;
        paused = false;
        loadingStarted = false;
        activating = false;
        committed = false;
        if (loadOp != null)
        {
            try { loadOp.allowSceneActivation = false; } catch { }
            loadOp = null;
        }
        ResetVisuals();
        Log($"fail reason={reason}");
        ctl.OnEnterFailed(reason);
    }

    private void ResetVisuals()
    {
        DistortStrength = 0f;
        CoverAlpha = 0f;
        if (refract != null) refract.SetStrength(0f);
        if (fade != null) fade.color = new Color(0f, 0f, 0f, 0f);
        R1241Curtain.HideImmediate();
    }

    private void ApplyState(float time)
    {
        float d = Mathf.Clamp01(time / DistortEnd);
        d = d * d * (3f - 2f * d);
        DistortStrength = d * PeakDistort;
        if (refract != null) refract.SetStrength(DistortStrength);
        float b = Mathf.Clamp01((time - BlackStart) / (BlackEnd - BlackStart));
        b = b * b * (3f - 2f * b);
        CoverAlpha = b;
        if (fade != null) fade.color = new Color(0f, 0f, 0f, b);
    }

    private void Log(string message)
    {
        string line = $"{DateTime.Now:HH:mm:ss.fff} t={TimeNow:F3} {message}";
        timeline.Add(line);
        Debug.Log("[WaterlineTransition] " + line);
    }

    public string DumpTimeline()
    {
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < timeline.Count; i++) sb.AppendLine(timeline[i]);
        return sb.ToString();
    }

    public string DebugSummary()
    {
        return $"transition active={active} paused={paused} kind={kind} t={TimeNow:F2} distort={DistortStrength:F2} cover={CoverAlpha:F2} " +
               $"target={targetScene} loading={loadingStarted} committed={committed} failed={failed}";
    }
}
