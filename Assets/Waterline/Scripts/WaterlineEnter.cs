// WaterlineEnter.cs
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public enum WaterlineEnterKind { Continue, NewGame }

// 相机下潜折射：只在进入游戏演出期间启用
public class WaterlineDiveRefract : MonoBehaviour
{
    private Material mat;
    public float Strength { get; private set; }

    private void Ensure()
    {
        if (mat != null) return;
        var shader = WaterlineField.LoadShader("WaterlineDiveRefract");
        if (shader != null)
        {
            mat = new Material(shader) { hideFlags = HideFlags.DontSave };
            mat.SetColor("_TintColor", SaveManager.HasCompletionFlag()
                ? new Color(0.06f, 0.012f, 0.008f, 1f) : new Color(0.01f, 0.03f, 0.05f, 1f));
        }
    }

    public void SetStrength(float value)
    {
        Ensure();
        Strength = value;
        if (mat != null) mat.SetFloat("_Strength", value);
        enabled = mat != null && value > 0.002f;
    }

    private void OnRenderImage(RenderTexture src, RenderTexture dst)
    {
        if (mat == null) { Graphics.Blit(src, dst); return; }
        Graphics.Blit(src, dst, mat);
    }

    private void OnDisable()
    {
        Strength = 0f;
        if (mat != null) mat.SetFloat("_Strength", 0f);
    }
}

// 深蓝遮罩：跨场景保留，场景切换后柔和淡出显现新场景
public class WaterlineDiveOverlay : MonoBehaviour
{
    private Canvas canvas;
    private Material mat;
    private Camera worldCam;
    private float alpha;
    private float ripple;
    private bool reveal;
    private float revealT;
    private float revealDur = 0.86f;
    private const string OriginScene = "MainMenu_Waterline";

    public bool Revealing => reveal;
    public float Alpha => alpha;

    public static WaterlineDiveOverlay Ensure(Camera cam)
    {
        var existing = FindObjectOfType<WaterlineDiveOverlay>();
        if (existing != null) { existing.AssignCamera(cam); return existing; }
        var go = new GameObject("[WaterlineDiveOverlay]");
        DontDestroyOnLoad(go);
        var overlay = go.AddComponent<WaterlineDiveOverlay>();
        overlay.Build(cam);
        return overlay;
    }

    private void Build(Camera cam)
    {
        canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = cam;
        canvas.planeDistance = 1f;
        canvas.sortingOrder = 600;
        worldCam = cam;
        gameObject.AddComponent<GraphicRaycaster>();
        var imgGo = new GameObject("DeepBlue", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        imgGo.transform.SetParent(transform, false);
        var rt = (RectTransform)imgGo.transform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        var img = imgGo.GetComponent<Image>();
        var shader = WaterlineField.LoadShader("WaterlineDive");
        mat = shader != null ? new Material(shader) { hideFlags = HideFlags.DontSave } : null;
        if (mat != null)
        {
            bool red = SaveManager.HasCompletionFlag();
            mat.SetColor("_ColTop", red ? new Color(0.18f, 0.02f, 0.035f, 1f) : new Color(0.020f, 0.115f, 0.240f, 1f));
            mat.SetColor("_ColBottom", red ? new Color(0.04f, 0.004f, 0.008f, 1f) : new Color(0.002f, 0.040f, 0.110f, 1f));
            mat.SetColor("_GlowA", red ? new Color(0.42f, 0.12f, 0.10f, 1f) : new Color(0.10f, 0.28f, 0.44f, 1f));
            mat.SetColor("_GlowB", red ? new Color(0.55f, 0.20f, 0.16f, 1f) : new Color(0.16f, 0.38f, 0.55f, 1f));
        }
        img.material = mat;
        img.color = Color.white;
        img.raycastTarget = true;
        canvas.enabled = false;
    }

    public void AssignCamera(Camera cam)
    {
        if (cam == null) return;
        worldCam = cam;
        if (canvas != null) canvas.worldCamera = cam;
    }

    public void Show(float a, float r, Camera cam)
    {
        alpha = Mathf.Clamp01(a);
        ripple = Mathf.Clamp01(r);
        AssignCamera(cam);
        bool on = alpha > 0.001f;
        if (canvas != null && canvas.enabled != on) canvas.enabled = on;
        if (on && mat != null)
        {
            mat.SetFloat("_Alpha", alpha);
            mat.SetFloat("_Ripple", ripple);
        }
    }

    public void HideImmediate()
    {
        alpha = 0f;
        reveal = false;
        if (canvas != null) canvas.enabled = false;
    }

    private void Update()
    {
        if (reveal)
        {
            revealT += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(revealT / Mathf.Max(0.05f, revealDur));
            k = k * k * (3f - 2f * k);
            alpha = 1f - k;
            if (k >= 1f)
            {
                Destroy(gameObject);
                return;
            }
            Apply();
            return;
        }
        if (canvas != null && canvas.enabled && UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != OriginScene)
        {
            reveal = true;
            revealT = 0f;
            alpha = 1f;
            Apply();
        }
    }

    private void LateUpdate()
    {
        if (canvas == null || !canvas.enabled) return;
        if (worldCam == null || !worldCam.isActiveAndEnabled)
        {
            var cam = Camera.main;
            if (cam != null && cam != worldCam) AssignCamera(cam);
        }
    }

    private void Apply()
    {
        if (mat == null) return;
        Shader.SetGlobalFloat("_WTime", Time.unscaledTime);
        mat.SetFloat("_Alpha", alpha);
        mat.SetFloat("_Ripple", ripple);
        if (canvas != null && !canvas.enabled) canvas.enabled = alpha > 0.001f;
    }

    private void OnDestroy()
    {
        if (mat != null) Destroy(mat);
    }
}

// 场景加载期间保留主菜单最后渲染的画面，加载完成后在冻结背景上淡出新场景
public class WaterlineBackdropHold : MonoBehaviour
{
    public const float FadeDur = 0.85f;
    private RawImage image;
    private RenderTexture rt;
    private string originScene;
    private float fadeT = -1f;
    private float fadeDur = FadeDur;

    public static WaterlineBackdropHold Ensure(RenderTexture tex, string origin, float fadeDur = FadeDur)
    {
        var go = new GameObject("[WaterlineBackdropHold]");
        DontDestroyOnLoad(go);
        var hold = go.AddComponent<WaterlineBackdropHold>();
        hold.rt = tex;
        hold.originScene = origin;
        hold.fadeDur = Mathf.Max(0f, fadeDur);
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 600;
        var imgGo = new GameObject("Hold", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
        imgGo.transform.SetParent(go.transform, false);
        var rt2 = (RectTransform)imgGo.transform;
        rt2.anchorMin = Vector2.zero;
        rt2.anchorMax = Vector2.one;
        rt2.offsetMin = Vector2.zero;
        rt2.offsetMax = Vector2.zero;
        hold.image = imgGo.GetComponent<RawImage>();
        hold.image.texture = tex;
        hold.image.color = Color.white;
        hold.image.raycastTarget = false;
        return hold;
    }

    private void Update()
    {
        if (fadeT < 0f)
        {
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != originScene) fadeT = 0f;
            return;
        }
        fadeT += Time.unscaledDeltaTime;
        float k = fadeDur <= 0f ? 1f : Mathf.Clamp01(fadeT / fadeDur);
        k = k * k * (3f - 2f * k);
        if (image != null) image.color = new Color(1f, 1f, 1f, 1f - k);
        if (k >= 1f)
        {
            Release();
            Destroy(gameObject);
        }
    }

    private void Release()
    {
        if (rt != null)
        {
            RenderTexture.ReleaseTemporary(rt);
            rt = null;
        }
    }

    private void OnDestroy() { Release(); }
}

public class WaterlineEnter : MonoBehaviour
{
    private WaterlineMenuController ctl;
    private WaterlineAudio audio;
    private Camera cam;
    private WaterlineDiveRefract refract;
    private WaterlineDiveOverlay overlay;
    private RenderTexture holdRt;
    private RectTransform fxRoot;
    private readonly List<Image> bubbles = new List<Image>();
    private float[] bubbleStart;
    private float[] bubbleDur;
    private float[] bubbleX;
    private float[] bubbleDrift;
    private float[] bubbleSize;
    private float[] bubbleSeed;

    private AsyncOperation loadOp;
    private Action<WaterlineEnterKind> onCommit;
    private WaterlineEnterKind kind;
    private bool active;
    private bool prologuePath;
    private bool paused;
    private float pausedT;
    private float t;
    private bool loadingStarted;
    private bool committed;
    private bool activating;
    private bool failed;
    private bool forceFailOnce;
    private bool silent;
    private float tBurstLock, tDiveEnd, tCoverStart, tCoverEnd, tRevealAt, tLoadStart;
    private float enterFade;
    private Color diveBg = new Color(0f, 0.055f, 0.13f);
    private Color bubbleTint = new Color(0.86f, 0.97f, 1f);
    private Vector3 camHome;
    private float orthoHome;
    private Color bgHome;
    private float timeout = 25f;
    private bool loggedDive, loggedRefract, loggedRefractOff, loggedCover, loggedReveal, loggedWait;
    private readonly List<string> timeline = new List<string>();

    public bool Active => active;
    public bool Failed => failed;
    public bool Paused => paused;
    public float Fade => enterFade;
    public float TimeNow => paused ? pausedT : t;
    public bool LoadingStarted => loadingStarted;
    public bool Committed => committed;
    public WaterlineEnterKind Kind => kind;
    public float Progress => loadOp != null ? loadOp.progress : 0f;

    public void Init(WaterlineMenuController controller, WaterlineAudio wlAudio)
    {
        ctl = controller;
        audio = wlAudio;
        cam = controller.Cam;
    }

    public void ForceNextFailure() { forceFailOnce = true; }

    private void ConfigureTimeline(WaterlineEnterKind k)
    {
        if (k == WaterlineEnterKind.Continue)
        {
            tBurstLock = 0.14f; tDiveEnd = 0.54f;
            tCoverStart = 0.42f; tCoverEnd = 0.68f;
            tRevealAt = 0.95f; tLoadStart = 0.04f;
        }
        else if (PrologueSwitch.Enabled)
        {
            // 序章新游戏：下潜到深蓝后盖满再切场景
            tBurstLock = 0.25f; tDiveEnd = 3.60f;
            tCoverStart = 2.70f; tCoverEnd = 3.90f;
            tRevealAt = 4.40f; tLoadStart = 0.10f;
        }
        else
        {
            tBurstLock = 0.20f; tDiveEnd = 0.80f;
            tCoverStart = 0.62f; tCoverEnd = 1.02f;
            tRevealAt = 1.40f; tLoadStart = 0.15f;
        }
    }

    public bool Begin(WaterlineEnterKind k, WaterlineButton source, Action<WaterlineEnterKind> commit, bool pauseAtZero = false, bool silentMode = false)
    {
        if (active) return false;
        kind = k;
        onCommit = commit;
        silent = silentMode;
        active = true;
        failed = false;
        paused = false;
        committed = false;
        activating = false;
        loadingStarted = false;
        loadOp = null;
        t = 0f;
        pausedT = 0f;
        enterFade = 0f;
        loggedDive = loggedRefract = loggedRefractOff = loggedCover = loggedReveal = loggedWait = false;
        timeline.Clear();
        prologuePath = k == WaterlineEnterKind.NewGame && PrologueSwitch.Enabled;
        ConfigureTimeline(k);
        cam = ctl.Cam;
        camHome = cam.transform.position;
        orthoHome = cam.orthographicSize;
        bgHome = cam.backgroundColor;
        bool redDive = SaveManager.HasCompletionFlag();
        diveBg = redDive ? new Color(0.06f, 0.008f, 0.012f) : new Color(0f, 0.055f, 0.13f);
        bubbleTint = redDive ? new Color(1f, 0.84f, 0.78f) : new Color(0.86f, 0.97f, 1f);
        EnsureFx();
        source?.HoldForEnter();
        source?.PlayBurst();
        if (!silent)
        {
            if (prologuePath) PrologueAudio.BeginDiveFromMenu();
            else if (audio != null) audio.CueDive(k == WaterlineEnterKind.Continue ? "continue" : "newgame");
        }
        Log($"begin kind={k} short={k == WaterlineEnterKind.Continue} silent={silent} camY={camHome.y:F2} ortho={orthoHome:F2}");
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
        if (prologuePath) PrologueHost.DestroyExisting();
        active = false;
        paused = false;
        failed = false;
        committed = false;
        loadingStarted = false;
        loadOp = null;
        Log("debug-cancel");
    }

    public void Tick(float dt)
    {
        if (!active) return;
        if (paused)
        {
            ApplyState(pausedT);
            return;
        }
        if (dt > 0.05f) dt = 0.05f; // 首帧卡顿不能跳过下潜
        t += dt;
        ApplyState(t);
        if (failed) return;
        if (!loadingStarted && t >= tLoadStart) StartLoad();
        if (loadingStarted && !committed && !failed)
        {
            bool ready = loadOp != null && loadOp.progress >= 0.9f;
            if (t >= tRevealAt && !loggedReveal)
            {
                loggedReveal = true;
                Log($"reveal t={t:F3} ready={ready} progress={(loadOp != null ? loadOp.progress : 0f):F2}");
            }
            if (t >= tRevealAt && ready)
            {
                Commit();
            }
            else if (t >= tRevealAt && !ready && !loggedWait)
            {
                loggedWait = true;
                Log($"wait-load t={t:F3} progress={(loadOp != null ? loadOp.progress : 0f):F2}");
            }
            else if (t > tRevealAt + timeout)
            {
                Fail("load-timeout");
            }
        }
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
            loadOp = UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(
                prologuePath ? PrologueSwitch.SceneName : WaterlineMenuController.GameScene);
            if (loadOp == null) { Fail("load-op-null"); return; }
            loadOp.allowSceneActivation = false;
            Log($"load-start progress={loadOp.progress:F2}");
        }
        catch (Exception e)
        {
            Fail("load-exception: " + e.Message);
        }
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
        Log($"commit kind={kind} t={t:F3} loadProgress={loadOp.progress:F2}");
        if (overlay != null) overlay.Show(1f, 1f, cam);
        CaptureBackdrop();
        // 遮罩不跨场景：定格帧已含深蓝，交给 BackdropHold 淡出
        if (overlay != null) overlay.HideImmediate();
        loadOp.allowSceneActivation = true;
    }

    private void CaptureBackdrop()
    {
        if (cam == null) return;
        if (fxRoot != null) fxRoot.gameObject.SetActive(false);
        int w = Mathf.Max(2, Screen.width), h = Mathf.Max(2, Screen.height);
        holdRt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
        holdRt.filterMode = FilterMode.Bilinear;
        RenderTexture prev = cam.targetTexture;
        cam.targetTexture = holdRt;
        cam.Render();
        cam.targetTexture = prev;
        // 序章自带深蓝→黑场过渡，不再叠一层淡出遮罩
        WaterlineBackdropHold.Ensure(holdRt, WaterlineMenuController.MainMenuSceneName,
            prologuePath ? 0f : WaterlineBackdropHold.FadeDur);
        holdRt = null;
    }

    private void Fail(string reason)
    {
        if (failed) return;
        failed = true;
        active = false;
        paused = false;
        loadingStarted = false;
        committingCancel();
        ResetVisuals();
        if (prologuePath) PrologueHost.DestroyExisting();
        Log($"fail reason={reason}");
        ctl.OnEnterFailed(reason);
    }

    private void committingCancel()
    {
        committed = false;
        activating = false;
        if (loadOp != null)
        {
            try { loadOp.allowSceneActivation = false; } catch { }
            loadOp = null;
        }
    }

    private void ResetVisuals()
    {
        enterFade = 0f;
        if (cam != null)
        {
            cam.transform.position = camHome;
            cam.orthographicSize = orthoHome;
            cam.backgroundColor = bgHome;
        }
        if (fxRoot != null) fxRoot.gameObject.SetActive(false);
        if (refract != null) refract.SetStrength(0f);
        if (overlay != null) overlay.HideImmediate();
        if (holdRt != null)
        {
            RenderTexture.ReleaseTemporary(holdRt);
            holdRt = null;
        }
    }

    public void OnEnterSucceededCleanup()
    {
        // scene activation destroys this object; nothing persistent left besides overlay reveal
    }

    // ------------------------------------------------------------------ visuals

    private void EnsureFx()
    {
        cam = ctl.Cam;
        if (cam != null)
        {
            refract = cam.GetComponent<WaterlineDiveRefract>();
            if (refract == null) refract = cam.gameObject.AddComponent<WaterlineDiveRefract>();
            refract.SetStrength(0f);
            overlay = WaterlineDiveOverlay.Ensure(cam);
            overlay.AssignCamera(cam);
            overlay.HideImmediate();
        }
        if (fxRoot == null)
        {
            var go = new GameObject("DiveFx", typeof(RectTransform));
            go.transform.SetParent(ctl.UiRootRect, false);
            fxRoot = (RectTransform)go.transform;
            fxRoot.anchorMin = Vector2.zero;
            fxRoot.anchorMax = Vector2.one;
            fxRoot.offsetMin = Vector2.zero;
            fxRoot.offsetMax = Vector2.zero;
            fxRoot.SetAsLastSibling();
            var bubbleSprite = WaterlineField.LoadSprite("bubble_small");
            var dotSprite = WaterlineField.LoadSprite("dot_soft");
            var rng = new System.Random(1403);
            int count = 26;
            bubbleStart = new float[count];
            bubbleDur = new float[count];
            bubbleX = new float[count];
            bubbleDrift = new float[count];
            bubbleSize = new float[count];
            bubbleSeed = new float[count];
            for (int i = 0; i < count; i++)
            {
                var bgo = new GameObject("Bubble" + i, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                bgo.transform.SetParent(fxRoot, false);
                var brt = (RectTransform)bgo.transform;
                brt.anchorMin = brt.anchorMax = new Vector2(0.5f, 0.5f);
                brt.pivot = new Vector2(0.5f, 0.5f);
                var img = bgo.GetComponent<Image>();
                img.sprite = i % 3 == 0 ? dotSprite : bubbleSprite;
                img.raycastTarget = false;
                img.color = new Color(bubbleTint.r, bubbleTint.g, bubbleTint.b, 0f);
                bubbleStart[i] = 0.10f + (float)rng.NextDouble() * 0.42f;
                bubbleDur[i] = 0.42f + (float)rng.NextDouble() * 0.34f;
                bubbleX[i] = ((float)rng.NextDouble() - 0.5f) * 1900f;
                bubbleDrift[i] = ((float)rng.NextDouble() - 0.5f) * 220f;
                bubbleSize[i] = 8f + (float)rng.NextDouble() * 22f;
                bubbleSeed[i] = (float)rng.NextDouble() * 6.28f;
                bubbles.Add(img);
                brt.gameObject.SetActive(false);
            }
        }
        if (fxRoot != null) fxRoot.gameObject.SetActive(true);
    }

    private void ApplyState(float time)
    {
        if (cam == null) return;
        float dur = Mathf.Max(0.01f, tDiveEnd - tBurstLock);
        float d = Mathf.Clamp01((time - tBurstLock) / dur);
        float s = d * d * (3f - 2f * d);
        enterFade = s;

        // 菜单相机原地下潜，不换背景贴图
        float sink = -9.2f * d * d;
        cam.transform.position = new Vector3(camHome.x, camHome.y + sink, camHome.z);
        cam.orthographicSize = Mathf.Lerp(orthoHome, orthoHome * 0.90f, d * d);
        cam.backgroundColor = Color.Lerp(bgHome, diveBg, Mathf.Clamp01(d * 1.25f));
        if (d > 0f && !loggedDive)
        {
            loggedDive = true;
            Log($"dive-start d={d:F2} sink={sink:F2} ortho={cam.orthographicSize:F2}");
        }

        // 折射只在下潜段出现，盖满前收掉
        float rs = 0f;
        float rIn = tBurstLock;
        float rFull = tBurstLock + 0.20f;
        float rOut = Mathf.Max(rFull + 0.04f, tCoverEnd - 0.30f);
        if (time > rIn && time < tCoverEnd + 0.04f)
        {
            float up = Mathf.Clamp01((time - rIn) / Mathf.Max(0.01f, rFull - rIn));
            float down = 1f - Mathf.Clamp01((time - rOut) / Mathf.Max(0.01f, tCoverEnd + 0.04f - rOut)) * 0.35f;
            float fadeOut = 1f - Mathf.Clamp01((time - (tCoverEnd - 0.18f)) / 0.22f);
            rs = up * down * fadeOut;
        }
        if (refract != null) refract.SetStrength(rs * 0.92f);
        if (rs > 0.02f && !loggedRefract)
        {
            loggedRefract = true;
            Log($"refract-on rs={rs:F2}");
        }
        else if (rs <= 0.02f && loggedRefract && !loggedRefractOff)
        {
            loggedRefractOff = true;
            Log($"refract-off t={time:F3}");
        }

        // 深蓝遮罩在下潜末段盖满；加载慢时保持满并起波纹
        float cov = Mathf.Clamp01((time - tCoverStart) / Mathf.Max(0.01f, tCoverEnd - tCoverStart));
        float cover = cov * cov * (3f - 2f * cov);
        bool waiting = loadingStarted && (loadOp == null || loadOp.progress < 0.9f) && time > tCoverEnd;
        if (overlay != null) overlay.Show(cover, waiting ? 1f : 0.55f, cam);
        if (cover >= 0.999f && !loggedCover)
        {
            loggedCover = true;
            Log($"cover-full t={time:F3} waiting={waiting}");
        }

        if (fxRoot != null)
        {
            int visible = 0;
            for (int i = 0; i < bubbles.Count; i++)
            {
                float p = (time - bubbleStart[i]) / bubbleDur[i];
                bool on = p > 0f && p < 1f;
                if (bubbles[i].gameObject.activeSelf != on) bubbles[i].gameObject.SetActive(on);
                if (!on) continue;
                visible++;
                float e = p * p * (3f - 2f * p);
                float y = Mathf.Lerp(-640f, 640f, p * p * 0.55f + p * 0.45f);
                float x = bubbleX[i] + bubbleDrift[i] * p + Mathf.Sin(p * 9f + bubbleSeed[i]) * 26f;
                var brt = (RectTransform)bubbles[i].transform;
                brt.anchoredPosition = new Vector2(x, y);
                float sz = bubbleSize[i] * (0.7f + 0.5f * p);
                brt.sizeDelta = new Vector2(sz, sz);
                var c = bubbles[i].color;
                c.a = Mathf.Sin(Mathf.Clamp01(p) * Mathf.PI) * 0.62f;
                bubbles[i].color = c;
            }
        }
    }

    private void Log(string message)
    {
        string line = $"{DateTime.Now:HH:mm:ss.fff} t={TimeNow:F3} {message}";
        timeline.Add(line);
        Debug.Log("[WaterlineEnter] " + line);
    }

    public string DumpTimeline()
    {
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < timeline.Count; i++) sb.AppendLine(timeline[i]);
        return sb.ToString();
    }

    public string DebugSummary()
    {
        return $"enter active={active} paused={paused} kind={kind} t={TimeNow:F2} fade={enterFade:F2} " +
               $"loading={loadingStarted} committed={committed} progress={Progress:F2} failed={failed}";
    }
}
