// WaterlineMenuController.cs
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[Serializable]
public class WaterlineTestState
{
    public string dir;
}

public class WaterlineMenuController : MonoBehaviour
{
    public const string MainMenuSceneName = "MainMenu_Waterline";
    private const float RefW = 1920f;
    private const float RefH = 1080f;
    public const string GameScene = "SampleScene";
    private const float MainY = (0.5f - 0.68f) * RefH;
    private const float SecondY = (0.5f - 0.79f) * RefH;
    private const float AuxY = (0.5f - 0.89f) * RefH;

    private Camera cam;
    private Canvas canvas;
    private RectTransform canvasRect;
    private GameObject uiRoot;
    private GameObject menuRoot;
    private CanvasGroup menuGroup;
    private RectTransform panelLayer;
    private WaterlinePanels panels;
    private WaterlineBackdrop backdrop;
    private WaterlineAudio audio;
    private WaterlineEnter enter;
    private WaterlineMenuTransition transition;
    private Image fade;
    private GameObject charObj;
    private GameObject titleObj;
    private Material charMat;
    private Material titleMat;
    private Material titleGlowMat;
    private Material titleGlowMat2;
    private TextMeshProUGUI versionText;
    private TextMeshProUGUI warningText;
    private TextMeshProUGUI noticeText;
    private float noticeUntil = -1f;
    private Vector3 charHome;
    private Vector3 titleHome;
    private float titleHalfW = 4.24f;
    private float dim;
    private float dimTarget;
    private float enterFade;
    private Color fadeBaseColor = Color.black;

    private WaterlineButton continueButton;
    private WaterlineButton newButton;
    private readonly List<WaterlineButton> auxButtons = new List<WaterlineButton>();
    private readonly List<WaterlineButton> allButtons = new List<WaterlineButton>();
    private WaterlineButton creditsButton;

    private bool redSea;
    private Material deepMat;
    private bool hasSave;
    private bool saveFileExists;
    private bool saveCorrupt;
    private bool ngplus;
    private int savedDay;
    private bool exiting;
    private bool blockMenu;
    private bool panelOpen;
    private float introTime;
    private float quitPendingAt = -1f;
    private GameObject focusBeforeEnter;
    private Action pendingAction;
    private float pendingAt = -1f;
    private WaterlineButton pendingButton;
    private readonly List<string> inputEvents = new List<string>();
    private readonly List<string> lifecycleEvents = new List<string>();

    public Camera Cam => cam;
    public Canvas UiCanvas => canvas;
    public RectTransform UiRootRect => canvasRect;
    public WaterlineBackdrop Backdrop => backdrop;
    public WaterlinePanels Panels => panels;
    public WaterlineAudio Audio => audio;
    public WaterlineEnter Enter => enter;
    public WaterlineMenuTransition Transition => transition;
    public bool PanelOpen => panels != null && panels.AnyVisible;
    public bool Exiting => exiting;
    public bool QuitPending => quitPendingAt >= 0f;
    public float IntroTime => introTime;
    public bool HasSaveState => hasSave;
    public bool SaveFileExistsState => saveFileExists;
    public bool SaveCorruptState => saveCorrupt;
    public int SavedDay => savedDay;
    public bool ContinueVisible => continueButton != null && continueButton.gameObject.activeSelf;
    public bool NewGameAtPrimary => newButton != null && Mathf.Abs(newButton.BasePosition.y - MainY) < 1f;
    public float EnterFade => enterFade;
    public bool NoticeVisible => noticeText != null && noticeText.gameObject.activeSelf;
    public string NoticeText => noticeText != null ? noticeText.text : "";

    private void Awake()
    {
        PrologueHost.DestroyExisting();
        PrologueBridge.ResetAll();
        ApplyTestIsolation();
        // 从启动画面进来时，首帧遮罩用启动画面的同款灰，避免灰→黑闪一下
        if (SplashScreenController.CameFromSplash)
        {
            fadeBaseColor = SplashScreenController.BackdropColor;
            SplashScreenController.CameFromSplash = false;
        }
        redSea = SaveManager.HasCompletionFlag();
        ResolveCamera();
        backdrop = gameObject.AddComponent<WaterlineBackdrop>();
        BuildWorld();
        BuildCanvas();
        audio = gameObject.AddComponent<WaterlineAudio>();
        enter = gameObject.AddComponent<WaterlineEnter>();
        enter.Init(this, audio);
        transition = gameObject.AddComponent<WaterlineMenuTransition>();
        transition.Init(this, audio, fade);
        BuildMenu();
        panels = gameObject.AddComponent<WaterlinePanels>();
        panels.Init(canvas, panelLayer, audio, OnDimChanged);
        if (fade != null) fade.transform.SetAsLastSibling();
        ApplySaveState();
        Shader.SetGlobalFloat("_WaterY", WaterlineField.WaterlineY);
        Shader.SetGlobalFloat("_WTime", 0f);
        if (backdrop != null) backdrop.SetActive(true);
        for (int i = 0; i < allButtons.Count; i++) allButtons[i].BeginEntrance(0.25f + i * 0.09f);
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        float t = Time.unscaledTime;
        Shader.SetGlobalFloat("_WTime", t);

        if (WaterlineMenuTransition.LegacyDiveEnabled)
        {
            if (enter != null) enter.Tick(dt);
        }
        else if (transition != null) transition.Tick(dt);
        if (audio != null) audio.Tick(dt);

        if (charObj != null) charObj.transform.position = charHome;
        if (titleObj != null)
        {
            // 窄屏(4:3)把标题左移回画面内
            float halfW = cam != null ? cam.orthographicSize * cam.aspect : 9.6f;
            float maxX = halfW - 0.15f - titleHalfW;
            Vector3 home = titleHome;
            if (maxX > -halfW + 0.2f + titleHalfW) home.x = Mathf.Min(titleHome.x, maxX);
            float bob = Mathf.Sin(t * Mathf.PI * 2f / 8.5f) * 0.015f;
            titleObj.transform.position = home + new Vector3(0f, bob, 0f);
        }

        dim = Mathf.MoveTowards(dim, dimTarget, dt * 5f);
        enterFade = WaterlineMenuTransition.LegacyDiveEnabled && enter != null ? enter.Fade : 0f;
        if (menuGroup != null) menuGroup.alpha = (1f - dim) * (1f - enterFade);

        introTime += dt;
        float intro = Mathf.Clamp01(introTime / 0.9f);
        if (fade != null && quitPendingAt < 0f && (transition == null || !transition.Active))
            fade.color = new Color(fadeBaseColor.r, fadeBaseColor.g, fadeBaseColor.b, 1f - intro * intro * (3f - 2f * intro));
        if (titleMat != null)
        {
            float k = Mathf.Clamp01(introTime / 1.2f);
            float tf = k * k * (3f - 2f * k) * (1f - dim) * (1f - enterFade);
            titleMat.SetFloat("_Fade", tf);
            if (titleGlowMat != null)
                titleGlowMat.SetColor("_Color", redSea ? new Color(1f, 0.78f, 0.70f, 0.14f * tf) : new Color(0.58f, 0.84f, 1f, 0.14f * tf));
            if (titleGlowMat2 != null)
                titleGlowMat2.SetColor("_Color", redSea ? new Color(1f, 0.88f, 0.82f, 0.07f * tf) : new Color(0.80f, 0.94f, 1f, 0.07f * tf));
        }

        if (backdrop != null) backdrop.SetActive(true);
        if (pendingAction != null && t >= pendingAt)
        {
            var act = pendingAction;
            pendingAction = null;
            pendingAt = -1f;
            pendingButton = null;
            // 先解除本轮阻挡，否则菜单辅助按钮在回调里仍被 blockMenu 拦下
            PollPanels();
            act?.Invoke();
        }
        PollPanels();

        if (quitPendingAt >= 0f)
        {
            float left = quitPendingAt - t;
            float k = Mathf.Clamp01(1f - left / 0.36f);
            if (fade != null) fade.color = new Color(0f, 0f, 0f, k);
            if (left <= 0f) QuitNowExecute();
        }
        else
        {
            HandleKeyboard();
        }

        if (noticeText != null && noticeText.gameObject.activeSelf && t > noticeUntil)
            noticeText.gameObject.SetActive(false);
    }

    private void OnDimChanged(bool on)
    {
        dimTarget = on ? 1f : 0f;
    }

    private void LateUpdate()
    {
        if (cam == null || canvasRect == null) return;
        float w = RefH * cam.aspect;
        if (Mathf.Abs(canvasRect.sizeDelta.x - w) > 0.5f)
            canvasRect.sizeDelta = new Vector2(w, RefH);
    }

    // ------------------------------------------------------------------ setup

    private void ApplyTestIsolation()
    {
#if UNITY_EDITOR
        try
        {
            string path = Path.GetFullPath(Path.Combine(Application.dataPath, "../_simshots/waterline_test_state.json"));
            if (!File.Exists(path)) return;
            var state = JsonUtility.FromJson<WaterlineTestState>(File.ReadAllText(path));
            if (state != null && !string.IsNullOrEmpty(state.dir))
                SaveManager.BeginIsolation(state.dir, true);
        }
        catch (Exception e)
        {
            Debug.LogWarning("[Waterline] test state read failed: " + e.Message);
        }
#else
        try
        {
            var args = Environment.GetCommandLineArgs();
            string dir = null;
            bool testMode = false;
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "-wlSaveDir") dir = args[i + 1];
                else if (args[i] == "-wlMode") testMode = true;
            }
            string exeDir = Path.GetDirectoryName(Application.dataPath);
            bool testBuild = exeDir != null && File.Exists(Path.Combine(exeDir, "waterline_test_build.txt"));
            if (!string.IsNullOrEmpty(dir)) SaveManager.BeginIsolation(dir, true);
            else if (testMode)
            {
                SaveManager.IsolationFailed = true;
                Debug.LogError("[Waterline] player test has no -wlSaveDir; save access blocked.");
            }
            else if (testBuild)
            {
                // 测试构建 company 带后缀，persistentDataPath 与正式档分离，可直接体验
                bool prefsIsolated = Application.companyName.EndsWith("_WLTest");
                Debug.Log($"[Waterline] test build launch company={Application.companyName} " +
                          $"prefsIsolated={prefsIsolated} dataPath={Application.persistentDataPath}");
                if (!prefsIsolated) SaveManager.IsolationFailed = true;
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning("[Waterline] player isolation failed: " + e.Message);
        }
#endif
    }

    private void ResolveCamera()
    {
        cam = Camera.main;
        if (cam == null)
        {
            var go = new GameObject("Main Camera");
            go.tag = "MainCamera";
            cam = go.AddComponent<Camera>();
        }
        cam.orthographic = true;
        cam.orthographicSize = WaterlineField.CameraSize;
        cam.transform.position = new Vector3(0f, 0f, -10f);
        cam.transform.rotation = Quaternion.identity;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.55f, 0.76f, 0.92f);
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 100f;
    }

    private void BuildWorld()
    {
        var bgTex = WaterlineField.LoadTexture(redSea ? "bg_red_wide" : "bg_wide");
        var flowTex = WaterlineField.LoadTexture("flow_mask");
        var bgMat = WaterlineField.NewMaterial(WaterlineField.LoadShader("WaterlineBg"));
        if (bgMat != null)
        {
            bgMat.SetTexture("_MainTex", bgTex);
            bgMat.SetTexture("_FlowMask", flowTex);
            bgMat.SetFloat("_FlowPixels", 7f);
        }
        var bg = WaterlineField.RendererObject("Background", WaterlineField.Quad(25.6f, 10.8f), bgMat, -1000, transform);
        bg.transform.position = new Vector3(0f, 0f, 0.2f);
        bg.layer = WaterlineBackdrop.Layer;

        // 下潜时背景板以下的深水延伸：按世界纵坐标展开贴图，顶部接海面底边、底部融入遮罩
        deepMat = WaterlineField.NewMaterial(WaterlineField.LoadShader("WaterlineDeep"));
        if (deepMat != null)
        {
            var deepTex = WaterlineField.LoadTexture(redSea ? "deep_red" : "deep_blue");
            if (deepTex != null) deepMat.SetTexture("_MainTex", deepTex);
            if (bgTex != null) deepMat.SetTexture("_BgTex", bgTex);
            deepMat.SetVector("_BgSize", new Vector4(25.6f, 10.8f, 0f, 0f));
            deepMat.SetFloat("_BlendDepth", 2.4f);
            deepMat.SetColor("_TopColor", redSea ? new Color(0.224f, 0.008f, 0.043f, 1f) : new Color(0f, 0.231f, 0.443f, 1f));
            deepMat.SetColor("_BottomColor", redSea ? new Color(0.06f, 0.004f, 0.012f, 1f) : new Color(0f, 0.04f, 0.11f, 1f));
            deepMat.SetColor("_GlowColor", redSea ? new Color(0.42f, 0.10f, 0.10f, 1f) : new Color(0.10f, 0.30f, 0.48f, 1f));
            deepMat.SetFloat("_DepthTop", -5.38f);
            deepMat.SetFloat("_DepthRange", 12f);
            deepMat.SetFloat("_PlaneWidth", 34f);
        }
        var deep = WaterlineField.RendererObject("DeepWater", WaterlineField.Quad(34f, 22f), deepMat, -1001, transform);
        deep.transform.position = new Vector3(0f, -5.38f - 11f, 0.21f);
        deep.layer = WaterlineBackdrop.Layer;

        // 红海没有琪拉：不创建角色层与运动权重
        if (!redSea)
        {
            var charTex = WaterlineField.LoadTexture("char_above");
            var weightTex = WaterlineField.LoadTexture("char_above_weights");
            var motionTex = WaterlineField.LoadTexture("char_motion");
            charMat = WaterlineField.NewMaterial(WaterlineField.LoadShader("WaterlineChar"));
            if (charMat != null)
            {
                charMat.SetTexture("_MainTex", charTex);
                // 关闭人物网格形变：保持原画轮廓稳定
                charMat.SetFloat("_SwayAmp", 0f);
                charMat.SetFloat("_Fade", 1f);
                charMat.SetColor("_Tint", Color.white);
            }
            float charW = 1671f * WaterlineField.Unit;
            float charH = 280f * WaterlineField.Unit;
            var charMesh = WaterlineField.Grid(charW, charH, 417, 70, weightTex, motionTex);
            charObj = WaterlineField.RendererObject("Character", charMesh, charMat, 10, transform);
            charObj.layer = WaterlineBackdrop.Layer;
            charHome = new Vector3(0f, WaterlineField.WorldY(390f), 0f);
            charObj.transform.position = charHome;
        }

        var titleTex = WaterlineField.LoadTexture("title");
        titleMat = WaterlineField.NewMaterial(WaterlineField.LoadShader("WaterlineTitle"));
        if (titleMat != null)
        {
            titleMat.SetTexture("_MainTex", titleTex);
            titleMat.SetFloat("_Fade", 0f);
        }
        float titleW = 738f * WaterlineField.Unit;
        float titleH = 212f * WaterlineField.Unit;
        titleHalfW = titleW * 0.5f;
        titleObj = WaterlineField.RendererObject("Title", WaterlineField.Quad(titleW, titleH), titleMat, 50, transform);
        titleHome = new Vector3(WaterlineField.WorldX(1243f), WaterlineField.WorldY(158f), 0.01f);
        titleObj.transform.position = titleHome;

        var glowMat = WaterlineField.NewMaterial(WaterlineField.LoadShader("WaterlineParticle"));
        if (glowMat != null)
        {
            var glowSprite = WaterlineField.LoadSprite("dot_soft");
            if (glowSprite != null) glowMat.SetTexture("_MainTex", glowSprite.texture);
            glowMat.SetColor("_Color", redSea ? new Color(1f, 0.78f, 0.70f, 0.14f) : new Color(0.58f, 0.84f, 1f, 0.14f));
            titleGlowMat = glowMat;
            var glow = WaterlineField.RendererObject("TitleGlow",
                WaterlineField.Quad(titleW * 1.78f, titleH * 2.55f), glowMat, 48, titleObj.transform);
            glow.transform.localPosition = new Vector3(0f, 0f, 0.004f);

            var glow2 = WaterlineField.NewMaterial(WaterlineField.LoadShader("WaterlineParticle"));
            if (glow2 != null)
            {
                if (glowSprite != null) glow2.SetTexture("_MainTex", glowSprite.texture);
                glow2.SetColor("_Color", redSea ? new Color(1f, 0.88f, 0.82f, 0.07f) : new Color(0.80f, 0.94f, 1f, 0.07f));
                titleGlowMat2 = glow2;
                var core = WaterlineField.RendererObject("TitleGlowCore",
                    WaterlineField.Quad(titleW * 1.12f, titleH * 1.58f), glow2, 49, titleObj.transform);
                core.transform.localPosition = new Vector3(0f, 0f, 0.005f);
            }
        }

        var surfaceMat = WaterlineField.NewMaterial(WaterlineField.LoadShader("WaterlineSurface"));
        if (surfaceMat != null) surfaceMat.SetColor("_Tint", redSea ? new Color(1f, 0.86f, 0.80f, 1f) : Color.white);
        var surface = WaterlineField.RendererObject("WaterSurface", WaterlineField.Quad(34f, 0.9f), surfaceMat, 20, transform);
        surface.transform.position = new Vector3(0f, WaterlineField.WaterlineY, 0.02f);
        surface.layer = WaterlineBackdrop.Layer;

        if (!redSea)
        {
            var causticMat = WaterlineField.NewMaterial(WaterlineField.LoadShader("WaterlineCaustics"));
            var caustics = WaterlineField.RendererObject("UnderwaterCaustics", WaterlineField.Quad(34f, 6.4f), causticMat, 30, transform);
            caustics.transform.position = new Vector3(0f, WaterlineField.WaterlineY - 3.15f, 0.03f);
            caustics.layer = WaterlineBackdrop.Layer;
            BuildBubbles();
        }
    }

    private void BuildBubbles()
    {
        var dot = WaterlineField.LoadTexture("bubble_small");
        var mat = WaterlineField.NewMaterial(WaterlineField.LoadShader("WaterlineParticle"));
        if (mat != null)
        {
            mat.SetTexture("_MainTex", dot);
            mat.SetColor("_Color", Color.white);
        }
        var go = new GameObject("UnderwaterBubbles");
        go.transform.SetParent(transform, false);
        go.transform.position = new Vector3(0f, WaterlineField.WaterlineY - 2.0f, -0.1f);
        go.layer = WaterlineBackdrop.Layer;
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.loop = true;
        main.prewarm = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(7f, 13f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.07f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.018f, 0.050f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.82f, 0.95f, 1f, 0.38f));
        main.maxParticles = 90;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var emission = ps.emission;
        emission.rateOverTime = 7f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(13f, 3.6f, 0.1f);
        shape.position = new Vector3(0f, -1.8f, 0f);
        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.06f;
        noise.frequency = 0.12f;
        noise.scrollSpeed = 0.05f;
        var color = ps.colorOverLifetime;
        color.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(new[]
        {
            new GradientColorKey(new Color(0.8f, 0.95f, 1f), 0f),
            new GradientColorKey(new Color(0.8f, 0.95f, 1f), 1f)
        }, new[]
        {
            new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.35f, 0.15f),
            new GradientAlphaKey(0.25f, 0.7f), new GradientAlphaKey(0f, 1f)
        });
        color.color = grad;
        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = mat;
        renderer.sortingOrder = 40;
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
    }

    private void BuildCanvas()
    {
        var go = new GameObject("WaterlineUI", typeof(Canvas), typeof(GraphicRaycaster));
        go.transform.SetParent(transform, false);
        canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = cam;
        canvas.sortingOrder = 100;
        canvasRect = (RectTransform)go.transform;
        canvasRect.pivot = new Vector2(0.5f, 0.5f);
        canvasRect.sizeDelta = new Vector2(RefW, RefH);
        canvasRect.localScale = new Vector3(0.01f, 0.01f, 0.01f);
        canvasRect.localPosition = new Vector3(0f, 0f, -0.5f);
        uiRoot = go;

        if (FindObjectOfType<EventSystem>() == null)
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

        var menuGo = new GameObject("MenuRoot", typeof(RectTransform), typeof(CanvasGroup));
        menuGo.transform.SetParent(canvasRect, false);
        var menuRt = (RectTransform)menuGo.transform;
        menuRt.anchorMin = Vector2.zero;
        menuRt.anchorMax = Vector2.one;
        menuRt.offsetMin = Vector2.zero;
        menuRt.offsetMax = Vector2.zero;
        menuRoot = menuGo;
        menuGroup = menuGo.GetComponent<CanvasGroup>();

        var panelsGo = new GameObject("PanelLayer", typeof(RectTransform));
        panelsGo.transform.SetParent(canvasRect, false);
        panelLayer = (RectTransform)panelsGo.transform;
        panelLayer.anchorMin = Vector2.zero;
        panelLayer.anchorMax = Vector2.one;
        panelLayer.offsetMin = Vector2.zero;
        panelLayer.offsetMax = Vector2.zero;

        var fadeGo = new GameObject("Fade", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        fadeGo.transform.SetParent(canvasRect, false);
        var fr = (RectTransform)fadeGo.transform;
        fr.anchorMin = Vector2.zero;
        fr.anchorMax = Vector2.one;
        fr.offsetMin = Vector2.zero;
        fr.offsetMax = Vector2.zero;
        fade = fadeGo.GetComponent<Image>();
        fade.color = fadeBaseColor;
        fade.raycastTarget = false;
        fadeGo.transform.SetAsLastSibling();

        BuildTexts();
    }

    private void BuildTexts()
    {
        versionText = MakeText(menuRoot.transform, "Version", "玉振翼工作室", 20f,
            new Vector2(30f, 20f), new Vector2(420f, 30f), new Color(0.92f, 0.97f, 1f, 0.72f),
            TextAlignmentOptions.Left);
        versionText.rectTransform.anchorMin = versionText.rectTransform.anchorMax = new Vector2(0f, 0f);
        versionText.rectTransform.pivot = new Vector2(0f, 0f);
        versionText.rectTransform.anchoredPosition = new Vector2(30f, 18f);

        warningText = MakeText(menuRoot.transform, "SaveWarning", "", 25f,
            new Vector2(0f, (0.5f - 0.955f) * RefH), new Vector2(900f, 36f),
            new Color(1f, 0.85f, 0.62f, 0.95f), TextAlignmentOptions.Center);
        warningText.enableWordWrapping = false;
        warningText.gameObject.SetActive(false);

        noticeText = MakeText(menuRoot.transform, "Notice", "", 27f,
            new Vector2(0f, (0.5f - 0.955f) * RefH), new Vector2(900f, 36f),
            new Color(1f, 0.88f, 0.70f, 0.96f), TextAlignmentOptions.Center);
        noticeText.enableWordWrapping = false;
        noticeText.gameObject.SetActive(false);
    }

    private void BuildMenu()
    {
        continueButton = CreateMenuButton(0, "ContinueButton", "继续", new Vector2(0f, MainY),
            new Vector2(620f, 92f), 66f, 0.0f, false, OnContinue, 1.7f);
        newButton = CreateMenuButton(1, "NewGameButton", "新游戏", new Vector2(0f, SecondY),
            new Vector2(620f, 92f), 66f, 1.9f, false, OnNewGame, 3.4f);

        auxButtons.Add(CreateMenuButton(2, "HelpButton", "玩法", new Vector2(-270f, AuxY),
            new Vector2(180f, 52f), 40f, 3.0f, true, OnHelp, 5.1f));
        auxButtons.Add(CreateMenuButton(3, "SettingsButton", "设置", new Vector2(0f, AuxY),
            new Vector2(180f, 52f), 40f, 4.2f, true, OnSettings, 0.8f));
        auxButtons.Add(CreateMenuButton(4, "QuitButton", "退出", new Vector2(270f, AuxY),
            new Vector2(180f, 52f), 40f, 5.4f, true, OnQuit, 2.6f));

        creditsButton = CreateMenuButton(5, "CreditsButton", "素材鸣谢", Vector2.zero,
            new Vector2(180f, 40f), 26f, 0.6f, true, OnCredits, 4.4f);
        var cr = (RectTransform)creditsButton.transform;
        cr.anchorMin = cr.anchorMax = new Vector2(1f, 0f);
        cr.pivot = new Vector2(1f, 0f);
        cr.anchoredPosition = new Vector2(-30f, 16f);
    }

    private WaterlineButton CreateMenuButton(int index, string name, string label, Vector2 position, Vector2 size,
        float fontSize, float depth, bool compact, Action onClick, float phase)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(menuRoot.transform, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = position;

        var hit = go.GetComponent<Image>();
        hit.color = new Color(1f, 1f, 1f, 0f);
        hit.raycastTarget = true;

        var button = go.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        button.targetGraphic = hit;

        var bubbleMat = WaterlineField.NewMaterial(WaterlineField.LoadShader("WaterlineBubble"));
        var bubbleGo = new GameObject("Bubble", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        bubbleGo.transform.SetParent(rt, false);
        var bubbleRt = (RectTransform)bubbleGo.transform;
        bubbleRt.anchorMin = bubbleRt.anchorMax = new Vector2(0.5f, 0.5f);
        bubbleRt.pivot = new Vector2(0.5f, 0.5f);
        bubbleRt.sizeDelta = new Vector2(size.x + 140f + (compact ? 48f : 88f), (compact ? 76f : 120f) + (compact ? 32f : 52f));
        bubbleRt.anchoredPosition = Vector2.zero;
        var bubbleImg = bubbleGo.GetComponent<Image>();
        bubbleImg.material = bubbleMat;
        bubbleImg.color = Color.white;
        bubbleImg.raycastTarget = false;
        bubbleGo.transform.SetSiblingIndex(0);

        var ringGo = new GameObject("BurstRing", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        ringGo.transform.SetParent(rt, false);
        var ringRt = (RectTransform)ringGo.transform;
        ringRt.anchorMin = ringRt.anchorMax = new Vector2(0.5f, 0.5f);
        ringRt.pivot = new Vector2(0.5f, 0.5f);
        ringRt.sizeDelta = new Vector2(compact ? 76f : 140f, compact ? 76f : 140f);
        ringRt.anchoredPosition = Vector2.zero;
        var ringImg = ringGo.GetComponent<Image>();
        ringImg.sprite = WaterlineField.LoadSprite("ring_soft");
        ringImg.color = new Color(0.85f, 0.97f, 1f, 0f);
        ringImg.raycastTarget = false;

        var text = MakeText(rt, "Label", label, fontSize, Vector2.zero, size, Color.white,
            TextAlignmentOptions.Center);
        text.fontStyle = FontStyles.Bold;
        text.characterSpacing = compact ? (fontSize < 30f ? 1.5f : 2.5f) : 1.5f;
        text.enableWordWrapping = false;
        text.overflowMode = TextOverflowModes.Overflow;
        text.outlineWidth = 0f;
        text.enableVertexGradient = true;
        text.colorGradient = new VertexGradient(
            new Color(1f, 1f, 1f, 1f), new Color(1f, 1f, 1f, 1f),
            new Color(0.70f, 0.88f, 1f, 1f), new Color(0.70f, 0.88f, 1f, 1f));
        var mat = text.fontMaterial;
        mat.EnableKeyword("UNDERLAY_ON");
        mat.SetColor("_UnderlayColor", redSea ? new Color(0.42f, 0.05f, 0.07f, 0.42f) : new Color(0.48f, 0.80f, 1f, 0.38f));
        mat.SetFloat("_UnderlayOffsetX", 0f);
        mat.SetFloat("_UnderlayOffsetY", 0f);
        mat.SetFloat("_UnderlayDilate", 0.46f);
        mat.SetFloat("_UnderlaySoftness", 0.60f);
        text.color = new Color(0.90f, 0.97f, 1f, 0.96f);

        var wb = go.AddComponent<WaterlineButton>();
        var dot = WaterlineField.LoadSprite("dot_soft");
        var bubbleSprite = WaterlineField.LoadSprite("bubble_small");
        wb.Initialize(button, text, bubbleImg, bubbleRt, bubbleMat, ringImg, dot, bubbleSprite, phase, compact,
            audio, index);
        wb.SetReleaseHandler(() => OnButtonReleased(wb, onClick));
        button.onClick.AddListener(() => HandleMenuClick(wb, onClick));
        allButtons.Add(wb);
        return wb;
    }

    private TextMeshProUGUI MakeText(Transform parent, string name, string content, float size,
        Vector2 pos, Vector2 rect, Color color, TextAlignmentOptions align)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = rect;
        rt.anchoredPosition = pos;
        var text = go.AddComponent<TextMeshProUGUI>();
        text.text = content;
        text.fontSize = size;
        text.color = color;
        text.alignment = align;
        text.raycastTarget = false;
        text.enableWordWrapping = false;
        text.overflowMode = TextOverflowModes.Overflow;
        var font = WaterlineFonts.MenuFont;
        if (font != null) text.font = font;
        return text;
    }

    private void ApplySaveState()
    {
        saveFileExists = SaveManager.HasSaveData();
        saveCorrupt = false;
        hasSave = false;
        savedDay = 0;
        string warning = "";
        if (saveFileExists)
        {
            SaveManager.SaveLoadInfo info = SaveManager.LoadGameDetailed();
            int resumeDay = info.data != null ? SaveManager.GetResumeDay(info.data) : 0;
            if (info.data != null && resumeDay > 0)
            {
                hasSave = true;
                savedDay = resumeDay;
                if (info.RestoredFromBackup)
                    warning = $"主存档损坏或缺失，将从备份恢复到 Day {savedDay}";
            }
            else
            {
                saveCorrupt = true;
                warning = "存档读取失败，原存档已保留";
            }
        }
        ngplus = SaveManager.HasCompletionFlag();

        if (continueButton != null)
        {
            continueButton.SetLabel(hasSave ? $"继续 · Day {savedDay}" : "继续");
            continueButton.SetDisabled(!hasSave);
            continueButton.gameObject.SetActive(saveFileExists);
        }
        if (newButton != null)
        {
            newButton.SetLabel(PrologueSwitch.Enabled ? "新的一天" : "新游戏");
            newButton.SetEmphasized(!saveFileExists);
        }
        ApplyLayout();
        if (warningText != null)
        {
            warningText.text = warning;
            warningText.gameObject.SetActive(warning.Length > 0);
        }
    }

    private void ApplyLayout()
    {
        if (continueButton == null || newButton == null || auxButtons.Count < 3) return;
        float auxY = saveFileExists ? AuxY : SecondY;
        if (saveFileExists)
        {
            continueButton.SetLayoutPosition(new Vector2(0f, MainY));
            newButton.SetLayoutPosition(new Vector2(0f, SecondY));
        }
        else
        {
            newButton.SetLayoutPosition(new Vector2(0f, MainY));
        }
        for (int i = 0; i < 3; i++)
            auxButtons[i].SetLayoutPosition(new Vector2((i - 1) * 270f, auxY));

        var navN = new Navigation { mode = Navigation.Mode.Explicit };
        navN.selectOnUp = saveFileExists ? continueButton.Button : newButton.Button;
        navN.selectOnDown = auxButtons[1].Button;
        newButton.Button.navigation = navN;

        if (saveFileExists)
        {
            var navC = new Navigation { mode = Navigation.Mode.Explicit };
            navC.selectOnUp = newButton.Button;
            navC.selectOnDown = newButton.Button;
            continueButton.Button.navigation = navC;
        }

        var navH = new Navigation { mode = Navigation.Mode.Explicit };
        navH.selectOnUp = newButton.Button;
        navH.selectOnLeft = auxButtons[2].Button;
        navH.selectOnRight = auxButtons[1].Button;
        auxButtons[0].Button.navigation = navH;
        var navS = new Navigation { mode = Navigation.Mode.Explicit };
        navS.selectOnUp = newButton.Button;
        navS.selectOnLeft = auxButtons[0].Button;
        navS.selectOnRight = auxButtons[2].Button;
        auxButtons[1].Button.navigation = navS;
        var navQ = new Navigation { mode = Navigation.Mode.Explicit };
        navQ.selectOnUp = newButton.Button;
        navQ.selectOnLeft = auxButtons[1].Button;
        navQ.selectOnRight = auxButtons[0].Button;
        auxButtons[2].Button.navigation = navQ;
        var navCr = new Navigation { mode = Navigation.Mode.Explicit };
        navCr.selectOnUp = auxButtons[2].Button;
        creditsButton.Button.navigation = navCr;
    }

    // ------------------------------------------------------------------ interaction

    private void HandleMenuClick(WaterlineButton wb, Action action)
    {
        if (exiting || quitPendingAt >= 0f || blockMenu || pendingAction != null) return;
        // 指针点击走按下鼓泡、松开破裂、约 250ms 后动作，这里只处理键盘触发
        if (wb != null && wb.IsPointerEventClick) return;
        audio?.MarkClick(wb);
        wb?.PlayBurst();
        LogInput($"click #{wb?.SlotIndex} {wb?.name}");
        action?.Invoke();
    }

    private void OnButtonReleased(WaterlineButton wb, Action action)
    {
        if (exiting || quitPendingAt >= 0f || blockMenu || pendingAction != null) return;
        audio?.MarkClick(wb);
        LogInput($"release #{wb?.SlotIndex} {wb?.name}");
        pendingButton = wb;
        pendingAction = action;
        pendingAt = Time.unscaledTime + 0.25f;
        blockMenu = true;
        for (int i = 0; i < allButtons.Count; i++) allButtons[i].SetBlocked(true);
    }

    private void PollPanels()
    {
        bool open = panels != null && panels.AnyVisible;
        panelOpen = open;
        bool wantBlock = open || exiting || quitPendingAt >= 0f || pendingAction != null;
        if (wantBlock != blockMenu)
        {
            blockMenu = wantBlock;
            for (int i = 0; i < allButtons.Count; i++) allButtons[i].SetBlocked(wantBlock);
        }
    }

    private void HandleKeyboard()
    {
        if (exiting || quitPendingAt >= 0f) return;
        if (panels != null && panels.AnyVisible) return;
        if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.DownArrow) ||
            Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.Tab))
        {
            var es = EventSystem.current;
            if (es != null && es.currentSelectedGameObject == null)
            {
                var first = hasSave ? continueButton : newButton;
                if (first != null)
                {
                    es.SetSelectedGameObject(first.gameObject);
                    LogInput("key-nav-first");
                }
            }
        }
    }

    private void OnContinue()
    {
        if (exiting || !hasSave) return;
        var save = SaveManager.LoadGame();
        if (save == null || SaveManager.GetResumeDay(save) <= 0)
        {
            ApplySaveState();
            ShowNotice("存档读取失败，原存档已保留");
            return;
        }
        BeginEnter(WaterlineEnterKind.Continue, continueButton);
    }

    private void OnNewGame()
    {
        if (exiting) return;
        if (saveFileExists)
        {
            if (saveCorrupt)
            {
                panels.ShowConfirm("存档无法读取", "原存档无法读取，文件已原样保留。重新开始会覆盖它，无法恢复。", "重新开始", ConfirmNewGameAction);
                return;
            }
            panels.ShowConfirm("重新开始？", $"重新开始后，第 {savedDay} 天的进度会被覆盖，无法恢复。", "重新开始", ConfirmNewGameAction);
            return;
        }
        BeginEnter(WaterlineEnterKind.NewGame, newButton);
    }

    private void ConfirmNewGameAction()
    {
        if (exiting) return;
        BeginEnter(WaterlineEnterKind.NewGame, newButton);
    }

    private void BeginEnter(WaterlineEnterKind kind, WaterlineButton source)
    {
        if (exiting) return;
        var es = EventSystem.current;
        focusBeforeEnter = audio != null && audio.CurrentFocus != null
            ? audio.CurrentFocus.gameObject
            : (es != null ? es.currentSelectedGameObject : null);
        exiting = true;
        blockMenu = true;
        introTime = Mathf.Max(introTime, 2f);
        if (noticeText != null) noticeText.gameObject.SetActive(false);
        for (int i = 0; i < allButtons.Count; i++) allButtons[i].SetBlocked(true);
        bool legacy = WaterlineMenuTransition.LegacyDiveEnabled;
        bool ok = legacy ? enter.Begin(kind, source, CommitEnter) : transition.Begin(kind, source, CommitEnter);
        if (!ok)
        {
            exiting = false;
            blockMenu = false;
            for (int i = 0; i < allButtons.Count; i++) allButtons[i].SetBlocked(false);
            return;
        }
        LogLifecycle($"begin-enter kind={kind} source={source?.name}");
    }

    private void CommitEnter(WaterlineEnterKind kind)
    {
        if (kind == WaterlineEnterKind.Continue)
        {
            var save = SaveManager.LoadGame();
            int resumeDay = SaveManager.GetResumeDay(save);
            if (save == null || resumeDay <= 0) throw new Exception("save-unreadable");
            PrologueBridge.ResetAll();
            GameManager.ShouldLoadGame = true;
            GameManager.IsNewGamePlusPending = save.isNewGamePlus;
            LogLifecycle($"commit continue day={resumeDay} ngplus={save.isNewGamePlus}");
        }
        else
        {
            bool ng = SaveManager.HasCompletionFlag();
            if (SaveManager.HasSaveData())
            {
                bool deleted = SaveManager.DeleteSaveData();
                if (!deleted || SaveManager.HasSaveData()) throw new Exception("delete-save-failed");
                LogLifecycle("commit newgame save-deleted");
            }
            PrologueBridge.ResetAll();
            PrologueBridge.MenuEnterPending = PrologueSwitch.Enabled;
            GameManager.IsNewGamePlusPending = ng;
            GameManager.ShouldLoadGame = false;
            LogLifecycle($"commit newgame ngplus={ng} prologue={PrologueSwitch.Enabled}");
        }
    }

    // 供 WaterlineEnter 失败时回调
    public void OnEnterFailed(string reason)
    {
        pendingAction = null;
        pendingAt = -1f;
        pendingButton = null;
        exiting = false;
        blockMenu = false;
        for (int i = 0; i < allButtons.Count; i++)
        {
            allButtons[i].ClearEnterHold();
            allButtons[i].SetBlocked(false);
        }
        dimTarget = 0f;
        ApplySaveState();
        var es = EventSystem.current;
        if (audio != null) audio.OnEnterFailed();
        if (es != null && focusBeforeEnter != null && focusBeforeEnter.activeInHierarchy)
        {
            var target = focusBeforeEnter;
            if (audio != null) audio.Suppress(() => es.SetSelectedGameObject(target));
            else es.SetSelectedGameObject(target);
        }
        focusBeforeEnter = null;
        ShowNotice("进入游戏失败，请重试");
        LogLifecycle("enter-failed " + reason);
    }

    private void OnHelp()
    {
        if (blockMenu) return;
        panels.ShowHelp();
    }

    private void OnSettings()
    {
        if (blockMenu) return;
        panels.ShowSettings();
    }

    private void OnQuit()
    {
        if (blockMenu) return;
        panels.ShowConfirm("退出游戏", "确定要离开这片海面吗？", "退出", QuitNow);
    }

    private void QuitNow()
    {
        if (quitPendingAt >= 0f) return;
        audio?.CuePop("quit-confirm");
        exiting = true;
        blockMenu = true;
        for (int i = 0; i < allButtons.Count; i++) allButtons[i].SetBlocked(true);
        if (fade != null) fade.raycastTarget = true;
        quitPendingAt = Time.unscaledTime + 0.36f;
        LogLifecycle("quit-pending");
    }

    private void QuitNowExecute()
    {
        quitPendingAt = -1f;
        LogLifecycle("quit");
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void OnCredits()
    {
        if (blockMenu) return;
        panels.ShowCredits();
    }

    private void ShowNotice(string text)
    {
        if (noticeText == null) return;
        noticeText.text = text;
        noticeText.gameObject.SetActive(true);
        noticeUntil = Time.unscaledTime + 2.6f;
    }

    private void LogInput(string message)
    {
        string line = $"{DateTime.Now:HH:mm:ss.fff} u={Time.unscaledTime:F3} {message}";
        inputEvents.Add(line);
        Debug.Log("[WaterlineInput] " + line);
    }

    private void LogLifecycle(string message)
    {
        string line = $"{DateTime.Now:HH:mm:ss.fff} u={Time.unscaledTime:F3} {message}";
        lifecycleEvents.Add(line);
        Debug.Log("[WaterlineLifecycle] " + line);
    }

    // ------------------------------------------------------------------ test hooks

    public void SetUiVisible(bool visible)
    {
        if (uiRoot != null) uiRoot.SetActive(visible);
    }

    public void SetTitleVisible(bool visible)
    {
        if (titleObj != null) titleObj.SetActive(visible);
    }

    public string[] ButtonNames => new[] { "continue", "newgame", "help", "settings", "quit", "credits" };

    public Vector2 ButtonCanvasPosition(int index)
    {
        var b = ButtonAt(index);
        if (b == null || canvasRect == null) return Vector2.zero;
        return canvasRect.InverseTransformPoint(((RectTransform)b.transform).position);
    }

    private WaterlineButton ButtonAt(int index)
    {
        switch (index)
        {
            case 0: return continueButton;
            case 1: return newButton;
            case 2: return auxButtons[0];
            case 3: return auxButtons[1];
            case 4: return auxButtons[2];
            case 5: return creditsButton;
            default: return null;
        }
    }

    public WaterlineButton ButtonRef(int index) => ButtonAt(index);

    public void HoverButton(int index, bool on)
    {
        var b = ButtonAt(index);
        if (b == null) return;
        if (on) { b.SimulateEnter(); LogInput($"hover-on #{index}"); }
        else { b.SimulateExit(); LogInput($"hover-off #{index}"); }
    }

    public void SelectButton(int index, bool on)
    {
        var es = EventSystem.current;
        var b = ButtonAt(index);
        if (b == null) return;
        if (es == null) { b.SimulateSelect(on); return; }
        es.SetSelectedGameObject(on ? b.Button.gameObject : null);
        LogInput(on ? $"select #{index}" : "select-off");
    }

    public void ClickButton(int index)
    {
        var b = ButtonAt(index);
        if (b == null || b.Button == null) return;
        if (!b.gameObject.activeInHierarchy || !b.Button.interactable) { LogInput($"click-skip #{index} inactive/disabled"); return; }
        LogInput($"click-invoke #{index}");
        b.Button.onClick.Invoke();
    }

    public void BurstButton(int index)
    {
        var b = ButtonAt(index);
        if (b != null) b.PlayBurst();
    }

    public void OpenSettingsPanel() => OnSettings();
    public void OpenHelpPanel() => OnHelp();
    public void OpenCreditsPanel() => OnCredits();
    public void OpenQuitConfirm() => OnQuit();
    public void ConfirmNewGame()
    {
        panels?.CloseForEnter();
        ConfirmNewGameAction();
    }

    public void ConfirmOkButton()
    {
        if (panels != null && panels.DebugOkButton != null) panels.DebugOkButton.onClick.Invoke();
    }

    public void ConfirmCancelButton()
    {
        if (panels != null && panels.DebugCancelButton != null) panels.DebugCancelButton.onClick.Invoke();
    }

    public void ClosePillButton()
    {
        if (panels != null && panels.DebugClosePill != null) panels.DebugClosePill.onClick.Invoke();
    }

    public void ClosePanels() => panels?.CloseAllImmediate();
    public void ClosePanelsAnimated() => panels?.Close("test-close");

    public void DebugForceFailEnterOnce()
    {
        if (WaterlineMenuTransition.LegacyDiveEnabled) enter?.ForceNextFailure();
        else transition?.ForceNextFailure();
        LogLifecycle("force-fail-armed");
    }

    // 进场时间轴静帧：静默开始并冻结在 time
    public void DebugEnterStill(WaterlineEnterKind kind, float time)
    {
        panels?.CloseForEnter();
        if (audio != null) { audio.OnEnterFailed(); audio.ResetFocusForRetry(); }
        exiting = true;
        blockMenu = true;
        for (int i = 0; i < allButtons.Count; i++) allButtons[i].SetBlocked(true);
        var source = kind == WaterlineEnterKind.Continue ? continueButton : newButton;
        bool legacy = WaterlineMenuTransition.LegacyDiveEnabled;
        bool ok = legacy ? enter.Begin(kind, source, null, pauseAtZero: true, silentMode: true)
                         : transition.Begin(kind, source, null, pauseAtZero: true, silentMode: true);
        if (ok)
        {
            if (legacy) enter.DebugSetPaused(true, time);
            else transition.DebugSetPaused(true, time);
        }
        LogLifecycle($"debug-enter-still kind={kind} t={time:F2} ok={ok}");
    }

    public void DebugEndEnterStill()
    {
        if (WaterlineMenuTransition.LegacyDiveEnabled) enter?.DebugCancel();
        else transition?.DebugCancel();
        exiting = false;
        blockMenu = false;
        for (int i = 0; i < allButtons.Count; i++)
        {
            allButtons[i].ClearEnterHold();
            allButtons[i].SetBlocked(false);
        }
        if (fade != null) fade.color = new Color(0f, 0f, 0f, 0f);
        R1241Curtain.HideImmediate();
        LogLifecycle("debug-enter-still-end");
    }

    public string DumpEnterTimeline()
    {
        if (WaterlineMenuTransition.LegacyDiveEnabled) return enter != null ? enter.DumpTimeline() : "";
        return transition != null ? transition.DumpTimeline() : "";
    }

    public string DebugSummary()
    {
        return $"redSea={redSea} saveFile={saveFileExists} hasSave={hasSave} corrupt={saveCorrupt} day={savedDay} ngplus={ngplus} " +
               $"continueVisible={ContinueVisible} exiting={exiting} panel={PanelOpen} dim={dim:F2} " +
               $"{enter?.DebugSummary()} {transition?.DebugSummary()} audio[{audio?.DebugSummary()}]";
    }

    public string DumpInputEvents()
    {
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < inputEvents.Count; i++) sb.AppendLine(inputEvents[i]);
        return sb.ToString();
    }

    public string DumpLifecycleEvents()
    {
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < lifecycleEvents.Count; i++) sb.AppendLine(lifecycleEvents[i]);
        return sb.ToString();
    }
}
