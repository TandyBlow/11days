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
    private const float RefW = 1920f;
    private const float RefH = 1080f;
    private const string GameScene = "SampleScene";

    private Camera cam;
    private Canvas canvas;
    private RectTransform canvasRect;
    private GameObject uiRoot;
    private GameObject menuRoot;
    private CanvasGroup menuGroup;
    private RectTransform panelLayer;
    private WaterlinePanels panels;
    private WaterlineBackdrop backdrop;
    private Image fade;
    private GameObject charObj;
    private GameObject titleObj;
    private Material charMat;
    private Material titleMat;
    private Material titleGlowMat;
    private Material titleGlowMat2;
    private Vector3 charHome;
    private Vector3 titleHome;
    private float dim;
    private float dimTarget;

    private WaterlineButton continueButton;
    private WaterlineButton newButton;
    private readonly List<WaterlineButton> auxButtons = new List<WaterlineButton>();
    private readonly List<WaterlineButton> allButtons = new List<WaterlineButton>();
    private WaterlineButton creditsButton;

    private bool hasSave;
    private bool ngplus;
    private int savedDay;
    private bool exiting;
    private bool blockMenu;
    private bool panelOpen;
    private float introTime;
    private bool loadStarted;

    public Camera Cam => cam;
    public Canvas UiCanvas => canvas;
    public RectTransform UiRootRect => canvasRect;
    public WaterlineBackdrop Backdrop => backdrop;

    private void Awake()
    {
        ApplyTestIsolation();
        ResolveCamera();
        backdrop = gameObject.AddComponent<WaterlineBackdrop>();
        BuildWorld();
        BuildCanvas();
        BuildMenu();
        panels = gameObject.AddComponent<WaterlinePanels>();
        panels.Init(canvas, panelLayer, OnDimChanged);
        if (fade != null) fade.transform.SetAsLastSibling();
        ApplySaveState();
        Shader.SetGlobalFloat("_WaterY", WaterlineField.WaterlineY);
        Shader.SetGlobalFloat("_WTime", 0f);
        for (int i = 0; i < allButtons.Count; i++) allButtons[i].BeginEntrance(0.25f + i * 0.09f);
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        float t = Time.unscaledTime;
        Shader.SetGlobalFloat("_WTime", t);

        if (charObj != null)
        {
            float bob = Mathf.Sin(t * Mathf.PI * 2f / 9.5f) * 0.022f;
            float drift = Mathf.Sin(t * Mathf.PI * 2f / 13.0f) * 0.010f;
            charObj.transform.position = charHome + new Vector3(drift, bob, 0f);
        }
        if (titleObj != null)
        {
            float bob = Mathf.Sin(t * Mathf.PI * 2f / 8.5f) * 0.015f;
            titleObj.transform.position = titleHome + new Vector3(0f, bob, 0f);
        }

        dim = Mathf.MoveTowards(dim, dimTarget, dt * 5f);
        if (menuGroup != null) menuGroup.alpha = 1f - dim;

        introTime += dt;
        float intro = Mathf.Clamp01(introTime / 0.9f);
        if (fade != null) fade.color = new Color(0f, 0f, 0f, 1f - intro * intro * (3f - 2f * intro));
        if (titleMat != null)
        {
            float k = Mathf.Clamp01(introTime / 1.2f);
            float tf = k * k * (3f - 2f * k) * (1f - dim);
            titleMat.SetFloat("_Fade", tf);
            if (titleGlowMat != null)
                titleGlowMat.SetColor("_Color", new Color(0.58f, 0.84f, 1f, 0.42f * tf));
            if (titleGlowMat2 != null)
                titleGlowMat2.SetColor("_Color", new Color(0.80f, 0.94f, 1f, 0.26f * tf));
        }

        bool anyBubble = false;
        for (int i = 0; i < allButtons.Count; i++)
        {
            if (allButtons[i].BubbleVisible) { anyBubble = true; break; }
        }
        if (backdrop != null) backdrop.SetActive(anyBubble);

        if (exiting && !loadStarted)
        {
            float k = Mathf.Clamp01((introTime - exitStart) / 0.55f);
            if (fade != null) fade.color = new Color(0f, 0f, 0f, k);
            if (k >= 1f)
            {
                loadStarted = true;
                SceneManager.LoadScene(GameScene);
            }
        }

        PollPanels();
        HandleKeyboard();

        if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == null &&
            (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.UpArrow) ||
             Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.Tab)))
        {
            var first = continueButton != null && continueButton.Button.interactable ? continueButton : newButton;
            if (first != null && !blockMenu) EventSystem.current.SetSelectedGameObject(first.gameObject);
        }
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

    private float exitStart;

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
            else if (testMode || testBuild)
            {
                SaveManager.IsolationFailed = true;
                Debug.LogError("[Waterline] player test has no -wlSaveDir; save access blocked.");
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
        var bgTex = WaterlineField.LoadTexture("bg_wide");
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

        var charTex = WaterlineField.LoadTexture("char_above");
        var weightTex = WaterlineField.LoadTexture("char_above_weights");
        var motionTex = WaterlineField.LoadTexture("char_motion");
        charMat = WaterlineField.NewMaterial(WaterlineField.LoadShader("WaterlineChar"));
        if (charMat != null)
        {
            charMat.SetTexture("_MainTex", charTex);
            charMat.SetFloat("_SwayAmp", 1f);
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

        var titleTex = WaterlineField.LoadTexture("title");
        titleMat = WaterlineField.NewMaterial(WaterlineField.LoadShader("WaterlineTitle"));
        if (titleMat != null)
        {
            titleMat.SetTexture("_MainTex", titleTex);
            titleMat.SetFloat("_Fade", 0f);
        }
        float titleW = 738f * WaterlineField.Unit;
        float titleH = 212f * WaterlineField.Unit;
        titleObj = WaterlineField.RendererObject("Title", WaterlineField.Quad(titleW, titleH), titleMat, 50, transform);
        titleHome = new Vector3(WaterlineField.WorldX(1243f), WaterlineField.WorldY(158f), 0.01f);
        titleObj.transform.position = titleHome;

        var glowMat = WaterlineField.NewMaterial(WaterlineField.LoadShader("WaterlineParticle"));
        if (glowMat != null)
        {
            var glowSprite = WaterlineField.LoadSprite("dot_soft");
            if (glowSprite != null) glowMat.SetTexture("_MainTex", glowSprite.texture);
            glowMat.SetColor("_Color", new Color(0.58f, 0.84f, 1f, 0.42f));
            titleGlowMat = glowMat;
            var glow = WaterlineField.RendererObject("TitleGlow",
                WaterlineField.Quad(titleW * 1.78f, titleH * 2.55f), glowMat, 48, titleObj.transform);
            glow.transform.localPosition = new Vector3(0f, 0f, 0.004f);

            var glow2 = WaterlineField.NewMaterial(WaterlineField.LoadShader("WaterlineParticle"));
            if (glow2 != null)
            {
                if (glowSprite != null) glow2.SetTexture("_MainTex", glowSprite.texture);
                glow2.SetColor("_Color", new Color(0.80f, 0.94f, 1f, 0.26f));
                titleGlowMat2 = glow2;
                var core = WaterlineField.RendererObject("TitleGlowCore",
                    WaterlineField.Quad(titleW * 1.12f, titleH * 1.58f), glow2, 49, titleObj.transform);
                core.transform.localPosition = new Vector3(0f, 0f, 0.005f);
            }
        }

        var surfaceMat = WaterlineField.NewMaterial(WaterlineField.LoadShader("WaterlineSurface"));
        var surface = WaterlineField.RendererObject("WaterSurface", WaterlineField.Quad(34f, 0.9f), surfaceMat, 20, transform);
        surface.transform.position = new Vector3(0f, WaterlineField.WaterlineY, 0.02f);
        surface.layer = WaterlineBackdrop.Layer;

        var causticMat = WaterlineField.NewMaterial(WaterlineField.LoadShader("WaterlineCaustics"));
        var caustics = WaterlineField.RendererObject("UnderwaterCaustics", WaterlineField.Quad(34f, 6.4f), causticMat, 30, transform);
        caustics.transform.position = new Vector3(0f, WaterlineField.WaterlineY - 3.15f, 0.03f);
        caustics.layer = WaterlineBackdrop.Layer;

        BuildBubbles();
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
        fade.color = Color.black;
        fade.raycastTarget = false;
        fadeGo.transform.SetAsLastSibling();

        BuildTexts();
    }

    private void BuildTexts()
    {
        var version = MakeText(menuRoot.transform, "Version", "v1.1 · 玉振翼工作室", 20f,
            new Vector2(30f, 20f), new Vector2(420f, 30f), new Color(0.92f, 0.97f, 1f, 0.72f),
            TextAlignmentOptions.Left);
        version.rectTransform.anchorMin = version.rectTransform.anchorMax = new Vector2(0f, 0f);
        version.rectTransform.pivot = new Vector2(0f, 0f);
        version.rectTransform.anchoredPosition = new Vector2(30f, 18f);
    }

    private void BuildMenu()
    {
        continueButton = CreateMenuButton("ContinueButton", "继续", new Vector2(0f, (0.5f - 0.68f) * RefH),
            new Vector2(620f, 92f), 66f, 0.0f, false, OnContinue, 1.7f);
        newButton = CreateMenuButton("NewGameButton", "新游戏", new Vector2(0f, (0.5f - 0.79f) * RefH),
            new Vector2(620f, 92f), 66f, 1.9f, false, OnNewGame, 3.4f);

        float auxY = (0.5f - 0.89f) * RefH;
        auxButtons.Add(CreateMenuButton("HelpButton", "玩法", new Vector2(-270f, auxY),
            new Vector2(180f, 52f), 40f, 3.0f, true, OnHelp, 5.1f));
        auxButtons.Add(CreateMenuButton("SettingsButton", "设置", new Vector2(0f, auxY),
            new Vector2(180f, 52f), 40f, 4.2f, true, OnSettings, 0.8f));
        auxButtons.Add(CreateMenuButton("QuitButton", "退出", new Vector2(270f, auxY),
            new Vector2(180f, 52f), 40f, 5.4f, true, OnQuit, 2.6f));

        creditsButton = CreateMenuButton("CreditsButton", "素材鸣谢", Vector2.zero,
            new Vector2(180f, 40f), 26f, 0.6f, true, OnCredits, 4.4f);
        var cr = (RectTransform)creditsButton.transform;
        cr.anchorMin = cr.anchorMax = new Vector2(1f, 0f);
        cr.pivot = new Vector2(1f, 0f);
        cr.anchoredPosition = new Vector2(-30f, 16f);

        var navC = new Navigation { mode = Navigation.Mode.Explicit };
        var navN = new Navigation { mode = Navigation.Mode.Explicit };
        navC.selectOnDown = newButton.Button;
        navC.selectOnUp = newButton.Button;
        navN.selectOnUp = newButton.Button;
        navN.selectOnDown = auxButtons[1].Button;
        continueButton.Button.navigation = navC;
        newButton.Button.navigation = navN;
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

    private WaterlineButton CreateMenuButton(string name, string label, Vector2 position, Vector2 size,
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
        bubbleRt.sizeDelta = new Vector2(size.x + 140f, compact ? 76f : 120f);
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
        mat.SetColor("_UnderlayColor", new Color(0.48f, 0.80f, 1f, 0.38f));
        mat.SetFloat("_UnderlayOffsetX", 0f);
        mat.SetFloat("_UnderlayOffsetY", 0f);
        mat.SetFloat("_UnderlayDilate", 0.46f);
        mat.SetFloat("_UnderlaySoftness", 0.60f);
        text.color = new Color(0.90f, 0.97f, 1f, 0.96f);

        var wb = go.AddComponent<WaterlineButton>();
        var dot = WaterlineField.LoadSprite("dot_soft");
        var bubbleSprite = WaterlineField.LoadSprite("bubble_small");
        wb.Initialize(button, text, bubbleImg, bubbleRt, bubbleMat, ringImg, dot, bubbleSprite, phase, compact);
        go.AddComponent<UiSound>();
        button.onClick.AddListener(() =>
        {
            wb.PlayBurst();
            onClick?.Invoke();
        });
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
        hasSave = SaveManager.HasSaveData();
        savedDay = 0;
        if (hasSave)
        {
            var data = SaveManager.LoadGame();
            if (data != null) savedDay = data.day;
        }
        ngplus = SaveManager.HasCompletionFlag();

        if (continueButton != null)
        {
            continueButton.SetLabel(hasSave && savedDay > 0 ? $"继续 · 第{savedDay}日" : "继续");
            continueButton.SetDisabled(!hasSave);
        }
        if (newButton != null)
        {
            newButton.SetLabel(ngplus ? "新的循环" : "新游戏");
            newButton.SetEmphasized(!hasSave);
        }
    }

    // ------------------------------------------------------------------ interaction

    private void PollPanels()
    {
        bool open = panels != null && panels.AnyVisible;
        if (open == panelOpen) return;
        panelOpen = open;
        blockMenu = open;
        for (int i = 0; i < allButtons.Count; i++) allButtons[i].SetBlocked(open);
    }

    private void HandleKeyboard()
    {
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (panels != null && panels.AnyVisible) panels.Close();
            return;
        }
        if (panels != null && panels.AnyVisible) return;
        if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.DownArrow))
        {
            var es = EventSystem.current;
            if (es != null && es.currentSelectedGameObject == null)
                es.SetSelectedGameObject((hasSave ? continueButton : newButton).Button.gameObject);
        }
    }

    private void OnContinue()
    {
        if (!hasSave || exiting) return;
        var save = SaveManager.LoadGame();
        GameManager.ShouldLoadGame = true;
        GameManager.IsNewGamePlusPending = save != null && save.isNewGamePlus;
        StartExit();
    }

    private void OnNewGame()
    {
        if (exiting) return;
        if (hasSave && savedDay > 0)
        {
            panels.ShowConfirm("开始新的循环", $"第 {savedDay} 日的存档会被删除，无法恢复。",
                "开始新游戏", StartNewGame);
            return;
        }
        StartNewGame();
    }

    private void StartNewGame()
    {
        GameManager.IsNewGamePlusPending = SaveManager.HasCompletionFlag();
        SaveManager.DeleteSaveData();
        GameManager.ShouldLoadGame = false;
        StartExit();
    }

    private void StartExit()
    {
        if (exiting) return;
        exiting = true;
        exitStart = introTime;
        if (fade != null) fade.raycastTarget = true;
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
        AudioManager.PlaySfx("ui_click", 0.8f);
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

    public void HoverButton(int index, bool on)
    {
        var b = ButtonAt(index);
        if (b == null) return;
        if (on) b.SimulateEnter();
        else b.SimulateExit();
    }

    public void SelectButton(int index, bool on)
    {
        var es = EventSystem.current;
        var b = ButtonAt(index);
        if (b == null) return;
        if (es == null) { b.SimulateSelect(on); return; }
        es.SetSelectedGameObject(on ? b.Button.gameObject : null);
    }

    public void ClickButton(int index)
    {
        var b = ButtonAt(index);
        if (b == null || b.Button == null) return;
        b.PlayBurst();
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
        panels?.CloseAllImmediate();
        StartNewGame();
    }
    public bool PanelOpen => panels != null && panels.AnyVisible;
    public void ClosePanels() => panels?.CloseAllImmediate();
    public void ClosePanelsAnimated() => panels?.Close();

    public string DebugSummary()
    {
        return $"save={hasSave} day={savedDay} ngplus={ngplus} exiting={exiting}";
    }

    public float IntroTime => introTime;
    public bool HasSaveState => hasSave;
    public int SavedDay => savedDay;
}
