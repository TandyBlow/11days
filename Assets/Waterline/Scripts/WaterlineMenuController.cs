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
    private Image fade;
    private GameObject charObj;
    private GameObject titleObj;
    private Material charMat;
    private Material titleMat;
    private Vector3 charHome;
    private Vector3 titleHome;

    private WaterlineButton continueButton;
    private WaterlineButton newButton;
    private readonly List<WaterlineButton> auxButtons = new List<WaterlineButton>();
    private readonly List<WaterlineButton> allButtons = new List<WaterlineButton>();
    private WaterlineButton creditsButton;

    private GameObject creditsRoot;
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

    private void Awake()
    {
        ApplyTestIsolation();
        ResolveCamera();
        BuildWorld();
        BuildCanvas();
        BuildMenu();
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
            float bob = Mathf.Sin(t * Mathf.PI * 2f / 7.2f) * 0.05f;
            charObj.transform.position = charHome + new Vector3(0f, bob, 0f);
        }
        if (titleObj != null)
        {
            float bob = Mathf.Sin(t * Mathf.PI * 2f / 8.5f) * 0.015f;
            titleObj.transform.position = titleHome + new Vector3(0f, bob, 0f);
        }

        introTime += dt;
        float intro = Mathf.Clamp01(introTime / 0.9f);
        if (fade != null) fade.color = new Color(0f, 0f, 0f, 1f - intro * intro * (3f - 2f * intro));
        if (titleMat != null)
        {
            float k = Mathf.Clamp01(introTime / 1.2f);
            titleMat.SetFloat("_Fade", k * k * (3f - 2f * k));
        }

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

        var charTex = WaterlineField.LoadTexture("char_above");
        var weightTex = WaterlineField.LoadTexture("char_above_weights");
        charMat = WaterlineField.NewMaterial(WaterlineField.LoadShader("WaterlineChar"));
        if (charMat != null)
        {
            charMat.SetTexture("_MainTex", charTex);
            charMat.SetFloat("_SwayAmp", 0.08f);
            charMat.SetFloat("_Fade", 1f);
            charMat.SetColor("_Tint", Color.white);
        }
        float charW = 1671f * WaterlineField.Unit;
        float charH = 280f * WaterlineField.Unit;
        var charMesh = WaterlineField.Grid(charW, charH, 417, 70, weightTex);
        charObj = WaterlineField.RendererObject("Character", charMesh, charMat, 10, transform);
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

        var surfaceMat = WaterlineField.NewMaterial(WaterlineField.LoadShader("WaterlineSurface"));
        var surface = WaterlineField.RendererObject("WaterSurface", WaterlineField.Quad(34f, 0.9f), surfaceMat, 20, transform);
        surface.transform.position = new Vector3(0f, WaterlineField.WaterlineY, 0.02f);

        var causticMat = WaterlineField.NewMaterial(WaterlineField.LoadShader("WaterlineCaustics"));
        var caustics = WaterlineField.RendererObject("UnderwaterCaustics", WaterlineField.Quad(34f, 6.4f), causticMat, 30, transform);
        caustics.transform.position = new Vector3(0f, WaterlineField.WaterlineY - 3.15f, 0.03f);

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
        var version = MakeText(canvasRect, "Version", "v1.1 · 玉振翼工作室", 20f,
            new Vector2(30f, 20f), new Vector2(420f, 30f), new Color(0.92f, 0.97f, 1f, 0.72f),
            TextAlignmentOptions.Left);
        version.rectTransform.anchorMin = version.rectTransform.anchorMax = new Vector2(0f, 0f);
        version.rectTransform.pivot = new Vector2(0f, 0f);
        version.rectTransform.anchoredPosition = new Vector2(30f, 18f);
    }

    private void BuildMenu()
    {
        continueButton = CreateMenuButton("ContinueButton", "继续", new Vector2(0f, (0.5f - 0.68f) * RefH),
            new Vector2(560f, 84f), 56f, 0.0f, false, OnContinue, 1.7f);
        newButton = CreateMenuButton("NewGameButton", "新游戏", new Vector2(0f, (0.5f - 0.79f) * RefH),
            new Vector2(560f, 84f), 56f, 1.9f, false, OnNewGame, 3.4f);

        float auxY = (0.5f - 0.89f) * RefH;
        auxButtons.Add(CreateMenuButton("HelpButton", "玩法", new Vector2(-260f, auxY),
            new Vector2(150f, 46f), 34f, 3.0f, true, OnHelp, 5.1f));
        auxButtons.Add(CreateMenuButton("SettingsButton", "设置", new Vector2(0f, auxY),
            new Vector2(150f, 46f), 34f, 4.2f, true, OnSettings, 0.8f));
        auxButtons.Add(CreateMenuButton("QuitButton", "退出", new Vector2(260f, auxY),
            new Vector2(150f, 46f), 34f, 5.4f, true, OnQuit, 2.6f));

        creditsButton = CreateMenuButton("CreditsButton", "素材鸣谢", Vector2.zero,
            new Vector2(150f, 36f), 22f, 0.6f, true, OnCredits, 4.4f);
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
        go.transform.SetParent(canvasRect, false);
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
        bubbleRt.sizeDelta = new Vector2(size.x + 80f, compact ? 76f : 120f);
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
        ringRt.sizeDelta = new Vector2(compact ? 70f : 130f, compact ? 70f : 130f);
        ringRt.anchoredPosition = Vector2.zero;
        var ringImg = ringGo.GetComponent<Image>();
        ringImg.sprite = WaterlineField.LoadSprite("ring_soft");
        ringImg.color = new Color(0.85f, 0.97f, 1f, 0f);
        ringImg.raycastTarget = false;

        var text = MakeText(rt, "Label", label, fontSize, Vector2.zero, size, Color.white,
            TextAlignmentOptions.Center);
        text.characterSpacing = compact ? 6f : 10f;
        text.enableWordWrapping = false;
        text.overflowMode = TextOverflowModes.Overflow;
        text.outlineWidth = 0.05f;
        text.outlineColor = new Color(0.62f, 0.84f, 1f, 0.30f);
        var mat = text.fontMaterial;
        mat.EnableKeyword("UNDERLAY_ON");
        mat.SetColor("_UnderlayColor", new Color(0.05f, 0.20f, 0.35f, 0.20f));
        mat.SetFloat("_UnderlayOffsetY", -0.25f);
        mat.SetFloat("_UnderlayDilate", 0.20f);
        mat.SetFloat("_UnderlaySoftness", 0.35f);
        text.color = new Color(0.90f, 0.97f, 1f, 0.92f);

        var wb = go.AddComponent<WaterlineButton>();
        var dot = WaterlineField.LoadSprite("dot_soft");
        wb.Initialize(button, text, bubbleImg, bubbleRt, bubbleMat, ringImg, dot, phase, compact);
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
            continueButton.SetLabel(hasSave && savedDay > 0 ? $"继续 · 第 {savedDay} 日" : "继续");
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
        bool open = OverlayPanels.SettingsVisible || OverlayPanels.HelpVisible || creditsRoot != null;
        if (open == panelOpen) return;
        panelOpen = open;
        blockMenu = open;
        for (int i = 0; i < allButtons.Count; i++) allButtons[i].SetBlocked(open);
    }

    private void HandleKeyboard()
    {
        if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.DownArrow))
        {
            var es = EventSystem.current;
            if (es != null && es.currentSelectedGameObject == null)
                es.SetSelectedGameObject((hasSave ? continueButton : newButton).Button.gameObject);
        }
        if (!Input.GetKeyDown(KeyCode.Escape)) return;
        if (creditsRoot != null) { CloseCredits(); return; }
        if (OverlayPanels.SettingsVisible) { OverlayPanels.HideSettings(); return; }
        if (OverlayPanels.HelpVisible) OverlayPanels.HideHelp();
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
        OverlayPanels.ShowHelp(canvas);
    }

    private void OnSettings()
    {
        if (blockMenu) return;
        OverlayPanels.ShowSettings(canvas);
    }

    private void OnQuit()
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
        if (creditsRoot != null) return;
        var root = UiKit.CreateRect("CreditsOverlay", canvasRect);
        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        root.offsetMin = Vector2.zero;
        root.offsetMax = Vector2.zero;
        UiKit.AddImage(root, null, new Color(0.03f, 0.03f, 0.04f, 0.78f), true);
        creditsRoot = root.gameObject;

        var card = UiKit.CreatePanel(root, "Card", new Vector2(1180f, 620f));
        UiKit.CreateText(card, "Title", "素材鸣谢", 40f, new Vector2(0f, 240f),
            new Vector2(800f, 60f), UiKit.Ink);
        const string body =
            "音乐\n" +
            "Dreamy Flashback · Floating Cities · Darkest Child\n" +
            "Five Armies · Heartbreaking · Virtutes Instrumenti\n" +
            "作曲：Kevin MacLeod（incompetech.com）\n" +
            "授权：Creative Commons Attribution 4.0\n" +
            "https://creativecommons.org/licenses/by/4.0/\n\n" +
            "环境声与音效\n" +
            "本项目程序化生成（Tools/audio_gen.py）\n\n" +
            "字体：MaoKenZhuYuanTi / Noto Serif CJK SC（SIL OFL 1.1）";
        var text = UiKit.CreateText(card, "Body", body, 24f, new Vector2(0f, -10f),
            new Vector2(1040f, 430f), new Color(0.26f, 0.22f, 0.18f));
        text.lineSpacing = 10f;
        var close = UiKit.CreateButton(card, "关闭", new Vector2(220f, 60f), new Vector2(0f, -250f),
            CloseCredits, 24f);
        var label = close.GetComponentInChildren<TextMeshProUGUI>();
        if (label != null) label.color = UiKit.Ink;
    }

    private void CloseCredits()
    {
        if (creditsRoot != null)
        {
            Destroy(creditsRoot);
            creditsRoot = null;
        }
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
        if (es == null || b == null) return;
        es.SetSelectedGameObject(on ? b.Button.gameObject : null);
    }

    public void ClickButton(int index)
    {
        var b = ButtonAt(index);
        if (b == null || b.Button == null) return;
        b.PlayBurst();
        b.Button.onClick.Invoke();
    }

    public void OpenSettingsPanel() => OnSettings();
    public void ClosePanels()
    {
        if (creditsRoot != null) CloseCredits();
        if (OverlayPanels.SettingsVisible) OverlayPanels.HideSettings();
        if (OverlayPanels.HelpVisible) OverlayPanels.HideHelp();
    }

    public string DebugSummary()
    {
        return $"save={hasSave} day={savedDay} ngplus={ngplus} exiting={exiting}";
    }

    public float IntroTime => introTime;
    public bool HasSaveState => hasSave;
    public int SavedDay => savedDay;
}
