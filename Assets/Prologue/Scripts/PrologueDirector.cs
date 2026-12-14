// PrologueDirector.cs
using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 序章舞台：黑场呼唤 → CG01 苏醒对话 → 牵手起身 CG02 → 岛屿回眸 CG03 → 穿云进入 SampleScene
public class PrologueDirector : MonoBehaviour
{
    public static PrologueDirector Instance;

    public enum StagePhase { Idle, BlackCall, Wake, Cg, Choice, Hand, Transition, Exiting }

    public StagePhase Phase { get; private set; }
    public int CurrentCg { get; private set; }
    public string CurrentLineId { get; private set; } = "";
    public string CurrentDisplayText { get; private set; } = "";
    public bool LineFullyShown { get; private set; }
    public bool Exiting { get; private set; }
    public bool SkipRequested => skipRequested;
    public int Branch { get; private set; }
    public int BlinkCount { get; private set; }
    public int MouthSwitchCount { get; private set; }
    public bool AutoBlink { get; private set; }
    public bool HandHintVisible => handHintAlpha > 0.02f;
    public bool ChoiceVisible => choiceRoot != null && choiceRoot.gameObject.activeSelf && choiceAlpha > 0.02f;
    public Camera Cam => cam;

    private const float RefH = 1080f;
    private const float CharInterval = 0.055f;
    private const float MouthCadence = 0.10f;
    private const float HandHintDelay = 2.8f;
    private const float BlinkHalf = 0.0f;
    private const float BlinkClosed = 0.055f;
    private const float BlinkHalf2 = 0.128f;
    private const float BlinkEnd = 0.176f;

    private PrologueJson json;
    private ProloguePoint[] handPoly;
    private bool plusMode;
    private PrologueHost host;
    private PrologueAudio audioHost;

    private Camera cam;
    private Canvas canvas;
    private RectTransform canvasRect;
    private float canvasWidth = 1920f;

    private RawImage fillRaw;
    private Material fillMat;
    private RectTransform cgFrame;
    private RectTransform cgRoot;
    private RawImage backdropRaw, kiraRaw;
    private Material backdropMat, kiraMat;
    private RawImage eyeHalf, eyeClosed, mouthRest, mouthSmall, mouthWide, mouthRound;

    private RawImage eyelidRaw, cloudRaw, flashRaw;
    private Material eyelidMat, cloudMat;

    private RectTransform callRoot;
    private CanvasGroup callGroup;
    private TextMeshProUGUI callText;

    private RectTransform dialogueRoot;
    private CanvasGroup dialogueGroup;
    private RawImage dialogueBg;
    private Material dialogueMat;
    private TextMeshProUGUI dialogueTag, dialogueText;
    private RectTransform dialogueIndicator;
    private Image dialogueIndicatorImg;
    private float dialogueAlpha, dialogueTargetAlpha;
    private int dialogueCg;

    private RectTransform choiceRoot;
    private CanvasGroup choiceGroup;
    private RawImage[] choiceBg = new RawImage[2];
    private Material[] choiceMat = new Material[2];
    private TextMeshProUGUI[] choiceText = new TextMeshProUGUI[2];
    private RectTransform choiceHint;
    private TextMeshProUGUI choiceHintText;
    private float choiceAlpha;
    private int choiceSelected;
    private int choiceHover = -1;

    private RectTransform handHintRoot;
    private CanvasGroup handHintGroup;
    private RawImage handHintRing;
    private Material handHintMat;
    private TextMeshProUGUI handHintText;
    private float handHintAlpha, handHintTarget;

    private RectTransform skipRect;
    private RawImage skipBg;
    private Material skipMat;
    private TextMeshProUGUI skipText;

    private CgTex[] cgCache = new CgTex[4];
    private class CgTex
    {
        public Texture2D orig, plate, mask, weights, kira;
        public Texture2D eyeHalf, eyeClosed, mouthRest, mouthSmall, mouthWide, mouthRound;
    }

    // 阶段摄像机运动
    private float stageTime;
    private float motionAmp;
    private bool cloudCoverActive;
    private float flashAlpha;
    private float flashRate;

    // 眨眼
    private bool blinkActive;
    private float blinkStart;
    private float nextBlinkAt;
    public float DebugBlinkInterval = -1f;

    // 口型
    private int mouthShape = -1; // -1 original, 0 Rest, 1 Small, 2 Wide, 3 Round
    private int mouthLastShape = -1;
    private float mouthTimer;
    private bool mouthInPause;
    private int mouthSeq;

    // 输入
    private float now;
    private bool started;
    private bool skipRequested;
    private bool frameClick, frameAdvanceKey, frameSkipKey, frameLeft, frameRight;
    private bool clickUsed, advanceKeyUsed, leftUsed, rightUsed;
    private Vector2 clickPos;
    private float prevH;
    private bool pendingClick;
    private Vector2 pendingClickPos;
    private bool debugAdvance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoAttach()
    {
        var scene = SceneManager.GetActiveScene();
        if (scene.name != PrologueSwitch.SceneName) return;
        if (FindObjectOfType<PrologueDirector>() == null)
            new GameObject("[PrologueDirector]").AddComponent<PrologueDirector>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        PrologueBridge.ResetAll();
        PrologueBridge.SessionActive = true;
        PrologueBridge.TailActive = true;
        PrologueBridge.MenuEnterPending = false;
        Application.targetFrameRate = -1;
        json = PrologueData.Load();
        plusMode = GameManager.IsNewGamePlusPending;
        handPoly = json != null ? json.handPolygonTopLeft : new ProloguePoint[0];
        host = PrologueHost.Create();
        audioHost = host != null ? host.Audio : null;
        BuildCamera();
        BuildCanvas();
        BuildLayers();
        BuildUi();
    }

    private void Start()
    {
        started = true;
        if (audioHost != null && !audioHost.ShoreScheduled && audioHost.DiveCount == 0)
        {
            AudioManager.BeginPrologueMute();
            audioHost.ScheduleShore(0.6f, 2.6f);
        }
        StartCoroutine(StoryRoutine());
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (fillMat != null) Destroy(fillMat);
        if (backdropMat != null) Destroy(backdropMat);
        if (kiraMat != null) Destroy(kiraMat);
        if (eyelidMat != null) Destroy(eyelidMat);
        if (cloudMat != null) Destroy(cloudMat);
        if (dialogueMat != null) Destroy(dialogueMat);
        if (skipMat != null) Destroy(skipMat);
        if (handHintMat != null) Destroy(handHintMat);
        for (int i = 0; i < 2; i++) if (choiceMat[i] != null) Destroy(choiceMat[i]);
    }

    // ------------------------------------------------------------------ build

    private void BuildCamera()
    {
        var cgo = new GameObject("PrologueCamera");
        cgo.transform.SetParent(transform, false);
        cgo.transform.position = new Vector3(0f, 0f, -10f);
        cam = cgo.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 5.4f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.008f, 0.014f, 0.028f, 1f);
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 100f;
        cam.depth = 0;
        cgo.AddComponent<AudioListener>();
    }

    private void BuildCanvas()
    {
        var go = new GameObject("PrologueCanvas", typeof(RectTransform));
        go.transform.SetParent(transform, false);
        go.transform.localPosition = Vector3.zero;
        go.transform.localScale = Vector3.one * 0.01f;
        canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = cam;
        canvas.sortingOrder = 100;
        canvasRect = (RectTransform)go.transform;
        canvasRect.anchorMin = canvasRect.anchorMax = new Vector2(0.5f, 0.5f);
        canvasRect.pivot = new Vector2(0.5f, 0.5f);
        canvasRect.anchoredPosition = Vector2.zero;
        canvasRect.sizeDelta = new Vector2(1920f, RefH);
        canvasWidth = 1920f;
    }

    private static RawImage AddRaw(Transform parent, string name)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
        go.transform.SetParent(parent, false);
        var raw = go.GetComponent<RawImage>();
        raw.raycastTarget = false;
        raw.uvRect = new Rect(0f, 0f, 1f, 1f);
        raw.color = Color.white;
        return raw;
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    private Material NewMat(string shaderName)
    {
        var sh = Resources.Load<Shader>("Prologue/Shaders/" + shaderName);
        if (sh == null) Debug.LogError("[Prologue] missing shader " + shaderName);
        return sh != null ? new Material(sh) { hideFlags = HideFlags.DontSave } : null;
    }

    private void BuildLayers()
    {
        fillRaw = AddRaw(canvasRect, "Fill");
        Stretch((RectTransform)fillRaw.transform);
        fillMat = NewMat("PrologueFill");
        fillRaw.material = fillMat;
        fillRaw.color = Color.white;

        cgFrame = new GameObject("CgFrame", typeof(RectTransform)).GetComponent<RectTransform>();
        cgFrame.SetParent(canvasRect, false);
        cgFrame.anchorMin = cgFrame.anchorMax = new Vector2(0.5f, 0.5f);
        cgFrame.pivot = new Vector2(0.5f, 0.5f);
        cgFrame.anchoredPosition = Vector2.zero;
        cgFrame.sizeDelta = Vector2.zero;

        cgRoot = new GameObject("CgRoot", typeof(RectTransform)).GetComponent<RectTransform>();
        cgRoot.SetParent(cgFrame, false);
        cgRoot.anchorMin = cgRoot.anchorMax = new Vector2(0.5f, 0.5f);
        cgRoot.pivot = new Vector2(0.5f, 0.5f);
        cgRoot.anchoredPosition = Vector2.zero;
        cgRoot.sizeDelta = new Vector2(PrologueData.Width, PrologueData.Height);
        cgRoot.localScale = Vector3.one * PrologueData.StageScale;

        backdropRaw = AddRaw(cgRoot, "Backdrop");
        PlaceFull(backdropRaw.rectTransform);
        backdropMat = NewMat("PrologueBackdrop");
        backdropRaw.material = backdropMat;

        kiraRaw = AddRaw(cgRoot, "Kira");
        PlaceFull(kiraRaw.rectTransform);
        kiraMat = NewMat("PrologueKira");
        kiraRaw.material = kiraMat;

        eyeHalf = AddRaw(cgRoot, "EyeHalf");
        eyeClosed = AddRaw(cgRoot, "EyeClosed");
        mouthRest = AddRaw(cgRoot, "MouthRest");
        mouthSmall = AddRaw(cgRoot, "MouthSmall");
        mouthWide = AddRaw(cgRoot, "MouthWide");
        mouthRound = AddRaw(cgRoot, "MouthRound");
        foreach (var r in new[] { eyeHalf, eyeClosed, mouthRest, mouthSmall, mouthWide, mouthRound })
            r.gameObject.SetActive(false);

        eyelidRaw = AddRaw(canvasRect, "EyelidVeil");
        Stretch((RectTransform)eyelidRaw.transform);
        eyelidRaw.texture = Texture2D.whiteTexture;
        eyelidMat = NewMat("PrologueVeil");
        eyelidMat.SetFloat("_Mode", 0f);
        eyelidMat.SetFloat("_Progress", 1f);
        eyelidRaw.material = eyelidMat;
        eyelidRaw.gameObject.SetActive(false);

        cloudRaw = AddRaw(canvasRect, "CloudVeil");
        Stretch((RectTransform)cloudRaw.transform);
        cloudRaw.texture = Texture2D.whiteTexture;
        cloudMat = NewMat("PrologueVeil");
        cloudMat.SetFloat("_Mode", 1f);
        cloudMat.SetFloat("_Progress", 0f);
        cloudRaw.material = cloudMat;
        cloudRaw.gameObject.SetActive(false);

        flashRaw = AddRaw(canvasRect, "Flash");
        Stretch((RectTransform)flashRaw.transform);
        flashRaw.texture = Texture2D.whiteTexture;
        flashRaw.material = null;
        flashRaw.color = new Color(1f, 0.98f, 0.92f, 0f);
        flashRaw.gameObject.SetActive(false);

        cgFrame.gameObject.SetActive(false);
        fillRaw.gameObject.SetActive(false);
    }

    private static void PlaceFull(RectTransform rt)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(0f, 0f);
        rt.sizeDelta = new Vector2(PrologueData.Width, PrologueData.Height);
    }

    private static void PlacePatch(RectTransform rt, PatchBox box)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(box.left, -box.top);
        rt.sizeDelta = new Vector2(box.width, box.height);
    }

    private void BuildUi()
    {
        // 黑场呼唤字幕
        callRoot = new GameObject("CallRoot", typeof(RectTransform), typeof(CanvasGroup)).GetComponent<RectTransform>();
        callRoot.SetParent(canvasRect, false);
        callRoot.anchorMin = callRoot.anchorMax = new Vector2(0.5f, 0.5f);
        callRoot.pivot = new Vector2(0.5f, 0.5f);
        callRoot.anchoredPosition = new Vector2(0f, -170f);
        callRoot.sizeDelta = new Vector2(1500f, 240f);
        callGroup = callRoot.GetComponent<CanvasGroup>();
        callGroup.alpha = 0f;
        callText = UiKit.CreateText(callRoot, "CallText", "", 52f, Vector2.zero, new Vector2(1460f, 200f),
            new Color(0.93f, 0.96f, 1f, 1f));
        callText.font = Serif;
        callText.enableWordWrapping = false;
        callText.characterSpacing = 10f;
        callText.lineSpacing = 0f;
        callText.raycastTarget = false;
        callRoot.gameObject.SetActive(false);

        // 对话框
        dialogueRoot = new GameObject("Dialogue", typeof(RectTransform), typeof(CanvasGroup)).GetComponent<RectTransform>();
        dialogueRoot.SetParent(canvasRect, false);
        dialogueRoot.anchorMin = dialogueRoot.anchorMax = new Vector2(0.5f, 0.5f);
        dialogueRoot.pivot = new Vector2(0.5f, 0.5f);
        dialogueRoot.sizeDelta = new Vector2(900f, 220f);
        dialogueGroup = dialogueRoot.GetComponent<CanvasGroup>();
        dialogueGroup.alpha = 0f;
        dialogueGroup.blocksRaycasts = false;
        dialogueBg = AddRaw(dialogueRoot, "Bg");
        Stretch(dialogueBg.rectTransform);
        dialogueBg.texture = Texture2D.whiteTexture;
        dialogueMat = NewMat("ProloguePanel");
        dialogueMat.SetColor("_Color", new Color(0.035f, 0.065f, 0.115f, 0.80f));
        dialogueMat.SetColor("_RimColor", new Color(1f, 0.92f, 0.78f, 0.45f));
        dialogueMat.SetFloat("_Radius", 28f);
        dialogueBg.material = dialogueMat;
        dialogueTag = UiKit.CreateText(dialogueRoot, "Tag", "琪拉", 25f, Vector2.zero, new Vector2(140f, 34f),
            new Color(1f, 0.88f, 0.66f, 0.96f), TextAlignmentOptions.Left);
        dialogueTag.font = Serif;
        dialogueTag.enableWordWrapping = false;
        dialogueTag.characterSpacing = 6f;
        dialogueText = UiKit.CreateText(dialogueRoot, "Text", "", 38f, Vector2.zero, new Vector2(800f, 150f),
            new Color(0.99f, 0.97f, 0.92f, 1f), TextAlignmentOptions.TopLeft);
        dialogueText.font = Serif;
        dialogueText.enableWordWrapping = true;
        dialogueText.lineSpacing = 14f;
        dialogueText.overflowMode = TextOverflowModes.Overflow;
        dialogueIndicator = new GameObject("Indicator", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)).GetComponent<RectTransform>();
        dialogueIndicator.SetParent(dialogueRoot, false);
        dialogueIndicator.anchorMin = dialogueIndicator.anchorMax = new Vector2(1f, 0f);
        dialogueIndicator.pivot = new Vector2(0.5f, 0.5f);
        dialogueIndicator.anchoredPosition = new Vector2(-30f, 24f);
        dialogueIndicator.sizeDelta = new Vector2(14f, 14f);
        dialogueIndicatorImg = dialogueIndicator.GetComponent<Image>();
        dialogueIndicatorImg.sprite = UiKit.DotSprite;
        dialogueIndicatorImg.color = new Color(1f, 0.9f, 0.68f, 0.9f);
        dialogueIndicatorImg.raycastTarget = false;
        dialogueRoot.gameObject.SetActive(false);

        // 选项
        choiceRoot = new GameObject("Choices", typeof(RectTransform), typeof(CanvasGroup)).GetComponent<RectTransform>();
        choiceRoot.SetParent(canvasRect, false);
        choiceRoot.anchorMin = choiceRoot.anchorMax = new Vector2(0.5f, 0.5f);
        choiceRoot.pivot = new Vector2(0.5f, 0.5f);
        choiceRoot.anchoredPosition = Vector2.zero;
        choiceRoot.sizeDelta = new Vector2(600f, 300f);
        choiceGroup = choiceRoot.GetComponent<CanvasGroup>();
        choiceGroup.alpha = 0f;
        choiceGroup.blocksRaycasts = false;
        for (int i = 0; i < 2; i++)
        {
            var b = AddRaw(choiceRoot, "Choice" + (i == 0 ? "A" : "B"));
            b.texture = Texture2D.whiteTexture;
            var rt = b.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(560f, 92f);
            var mat = NewMat("ProloguePanel");
            mat.SetVector("_Size", new Vector4(560f, 92f, 0f, 0f));
            mat.SetFloat("_Radius", 30f);
            mat.SetColor("_Color", new Color(0.035f, 0.065f, 0.115f, 0.82f));
            mat.SetColor("_RimColor", new Color(1f, 0.92f, 0.78f, 0.45f));
            b.material = mat;
            choiceBg[i] = b;
            choiceMat[i] = mat;
            var label = UiKit.CreateText(rt, "Label", "", 36f, new Vector2(0f, 0f), new Vector2(480f, 70f),
                new Color(0.99f, 0.97f, 0.92f, 1f));
            label.font = Serif;
            label.enableWordWrapping = false;
            label.characterSpacing = 4f;
            choiceText[i] = label;
        }
        choiceHint = new GameObject("Hint", typeof(RectTransform)).GetComponent<RectTransform>();
        choiceHint.SetParent(choiceRoot, false);
        choiceHint.anchorMin = choiceHint.anchorMax = new Vector2(0.5f, 0.5f);
        choiceHint.sizeDelta = new Vector2(620f, 40f);
        choiceHintText = UiKit.CreateText(choiceHint, "Text", "点击选择 · A/D 切换 · 空格/回车 确认", 22f,
            Vector2.zero, new Vector2(600f, 34f), new Color(0.99f, 0.96f, 0.9f, 0.85f));
        choiceHintText.font = Serif;
        choiceHintText.enableWordWrapping = false;
        choiceHintText.characterSpacing = 3f;
        choiceRoot.gameObject.SetActive(false);

        // 手掌提示
        handHintRoot = new GameObject("HandHint", typeof(RectTransform), typeof(CanvasGroup)).GetComponent<RectTransform>();
        handHintRoot.SetParent(canvasRect, false);
        handHintRoot.anchorMin = handHintRoot.anchorMax = new Vector2(0.5f, 0.5f);
        handHintRoot.pivot = new Vector2(0.5f, 0.5f);
        handHintRoot.sizeDelta = new Vector2(500f, 500f);
        handHintGroup = handHintRoot.GetComponent<CanvasGroup>();
        handHintGroup.alpha = 0f;
        handHintGroup.blocksRaycasts = false;
        handHintRing = AddRaw(handHintRoot, "Ring");
        handHintRing.texture = Texture2D.whiteTexture;
        handHintRing.rectTransform.anchorMin = handHintRing.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        handHintRing.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        handHintRing.rectTransform.anchoredPosition = Vector2.zero;
        handHintRing.rectTransform.sizeDelta = new Vector2(440f, 440f);
        handHintMat = NewMat("PrologueGlow");
        handHintMat.SetVector("_Size", new Vector4(440f, 440f, 0f, 0f));
        handHintMat.SetFloat("_Radius", 220f);
        handHintMat.SetFloat("_Core", 0.05f);
        handHintMat.SetColor("_Color", new Color(1f, 0.9f, 0.62f, 0.9f));
        handHintRing.material = handHintMat;
        handHintText = UiKit.CreateText(handHintRoot, "HintText", "点击琪拉的手", 30f,
            new Vector2(0f, 250f), new Vector2(420f, 44f), new Color(1f, 0.96f, 0.86f, 0.95f));
        handHintText.font = Serif;
        handHintText.enableWordWrapping = false;
        handHintText.characterSpacing = 6f;
        handHintText.outlineWidth = 0.18f;
        handHintText.outlineColor = new Color(0.05f, 0.09f, 0.16f, 0.7f);
        handHintRoot.gameObject.SetActive(false);

        // 跳过
        var sgo = new GameObject("SkipButton", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
        sgo.transform.SetParent(canvasRect, false);
        skipRect = (RectTransform)sgo.transform;
        skipRect.anchorMin = skipRect.anchorMax = new Vector2(1f, 1f);
        skipRect.pivot = new Vector2(1f, 1f);
        skipRect.anchoredPosition = new Vector2(-36f, -30f);
        skipRect.sizeDelta = new Vector2(148f, 54f);
        skipBg = sgo.GetComponent<RawImage>();
        skipBg.texture = Texture2D.whiteTexture;
        skipBg.raycastTarget = false;
        skipMat = NewMat("ProloguePanel");
        skipMat.SetVector("_Size", new Vector4(148f, 54f, 0f, 0f));
        skipMat.SetFloat("_Radius", 25f);
        skipMat.SetColor("_Color", new Color(0.03f, 0.06f, 0.11f, 0.58f));
        skipMat.SetColor("_RimColor", new Color(1f, 0.92f, 0.78f, 0.42f));
        skipBg.material = skipMat;
        skipText = UiKit.CreateText(skipRect, "Label", "跳过 ›", 27f, Vector2.zero, new Vector2(134f, 44f),
            new Color(0.99f, 0.95f, 0.86f, 0.95f));
        skipText.font = Serif;
        skipText.enableWordWrapping = false;
        skipText.characterSpacing = 4f;
    }

    private static TMP_FontAsset Serif
    {
        get
        {
            var f = WaterlineFonts.MenuFont;
            return f != null ? f : UiKit.Font;
        }
    }

    // ------------------------------------------------------------------ cg assets

    private CgTex LoadCg(int cg)
    {
        if (cg < 1 || cg > 3) return null;
        if (cgCache[cg] != null) return cgCache[cg];
        string k = PrologueData.CgKey(cg);
        var t = new CgTex
        {
            orig = Resources.Load<Texture2D>("Prologue/" + k),
            plate = Resources.Load<Texture2D>("Prologue/" + k + "_plate"),
            mask = Resources.Load<Texture2D>("Prologue/" + k + "_mask"),
            weights = Resources.Load<Texture2D>("Prologue/" + k + "_weights"),
            kira = Resources.Load<Texture2D>("Prologue/" + k + "_kira"),
            eyeHalf = Resources.Load<Texture2D>("Prologue/" + k + "_eyes_half"),
            eyeClosed = Resources.Load<Texture2D>("Prologue/" + k + "_eyes_closed"),
            mouthRest = Resources.Load<Texture2D>("Prologue/" + k + "_mouth_rest"),
            mouthSmall = Resources.Load<Texture2D>("Prologue/" + k + "_mouth_small"),
            mouthWide = Resources.Load<Texture2D>("Prologue/" + k + "_mouth_wide"),
            mouthRound = Resources.Load<Texture2D>("Prologue/" + k + "_mouth_round"),
        };
        cgCache[cg] = t;
        return t;
    }

    private void SetupCg(int cg)
    {
        CurrentCg = cg;
        CgTex t = LoadCg(cg);
        if (t == null) return;
        fillRaw.gameObject.SetActive(true);
        cgFrame.gameObject.SetActive(true);
        fillRaw.texture = t.orig;
        fillMat.SetTexture("_MainTex", t.orig);
        backdropMat.SetTexture("_Backdrop", t.plate);
        backdropMat.SetTexture("_Mask", t.mask);
        kiraRaw.texture = t.kira;
        kiraMat.SetTexture("_MainTex", t.kira);
        kiraMat.SetTexture("_Weights", t.weights);
        PatchBox eb = PrologueData.EyeBox(cg);
        PatchBox mb = PrologueData.MouthBox(cg);
        PlacePatch(eyeHalf.rectTransform, eb);
        PlacePatch(eyeClosed.rectTransform, eb);
        PlacePatch(mouthRest.rectTransform, mb);
        PlacePatch(mouthSmall.rectTransform, mb);
        PlacePatch(mouthWide.rectTransform, mb);
        PlacePatch(mouthRound.rectTransform, mb);
        eyeHalf.texture = t.eyeHalf;
        eyeClosed.texture = t.eyeClosed;
        mouthRest.texture = t.mouthRest;
        mouthSmall.texture = t.mouthSmall;
        mouthWide.texture = t.mouthWide;
        mouthRound.texture = t.mouthRound;
        SetEyes(0);
        SetMouth(-1);
        stageTime = 0f;
        motionAmp = 0f;
        cgFrame.localScale = Vector3.one;
        cgFrame.anchoredPosition = Vector2.zero;
    }

    private void SetEyes(int mode)
    {
        // 0 原画睁开, 1 半闭, 2 闭眼
        if (eyeHalf != null) eyeHalf.gameObject.SetActive(mode == 1);
        if (eyeClosed != null) eyeClosed.gameObject.SetActive(mode == 2);
    }

    private void SetMouth(int shape)
    {
        if (shape == mouthShape) return;
        mouthShape = shape;
        if (mouthRest != null) mouthRest.gameObject.SetActive(shape == 0);
        if (mouthSmall != null) mouthSmall.gameObject.SetActive(shape == 1);
        if (mouthWide != null) mouthWide.gameObject.SetActive(shape == 2);
        if (mouthRound != null) mouthRound.gameObject.SetActive(shape == 3);
        if (shape >= 1) MouthSwitchCount++;
    }

    // ------------------------------------------------------------------ story

    private PrologueLine Line(string id)
    {
        return PrologueData.Find(json, id);
    }

    private IEnumerator Wait(float seconds)
    {
        float t = 0f;
        while (t < seconds)
        {
            if (skipRequested) yield break;
            t += Time.unscaledDeltaTime;
            yield return null;
        }
    }

    private IEnumerator StoryRoutine()
    {
        Phase = StagePhase.BlackCall;
        // 等水线下潜遮罩淡出，黑场安稳后再起第一句
        yield return Wait(0.55f);
        if (skipRequested) { yield return CloudCoverExit(true); yield break; }

        yield return PlayLine(Line("call"));
        if (skipRequested) { yield return CloudCoverExit(true); yield break; }
        yield return PlayLine(Line("call2"));
        if (skipRequested) { yield return CloudCoverExit(true); yield break; }

        yield return EnterCg1();
        if (skipRequested) { yield return CloudCoverExit(true); yield break; }
        yield return PlayLine(Line("awake"));
        if (skipRequested) { yield return CloudCoverExit(true); yield break; }
        yield return PlayLine(Line("beach"));
        if (skipRequested) { yield return CloudCoverExit(true); yield break; }

        yield return ChoiceRoutine();
        if (skipRequested) { yield return CloudCoverExit(true); yield break; }
        yield return PlayLine(Line(Branch == 1 ? "answerA" : "answerB"));
        if (skipRequested) { yield return CloudCoverExit(true); yield break; }
        yield return PlayLine(Line("intro"));
        if (skipRequested) { yield return CloudCoverExit(true); yield break; }

        yield return SwapWithEyelids(2, 0.30f, 0.44f);
        if (skipRequested) { yield return CloudCoverExit(true); yield break; }
        yield return PlayLine(Line("hand"), true);
        if (skipRequested) { yield return CloudCoverExit(true); yield break; }

        // 牵手起身：Rise 起音 + 闭眼上抬再睁开到岛
        if (audioHost != null) audioHost.PlayRise();
        yield return Wait(0.24f);
        if (skipRequested) { yield return CloudCoverExit(true); yield break; }
        yield return SwapWithEyelids(3, 0.24f, 0.68f);
        if (skipRequested) { yield return CloudCoverExit(true); yield break; }
        yield return PlayLine(Line("view"));
        if (skipRequested) { yield return CloudCoverExit(true); yield break; }
        yield return PlayLine(Line("dream"));
        if (skipRequested) { yield return CloudCoverExit(true); yield break; }
        yield return PlayLine(Line("invite"));
        if (skipRequested) { yield return CloudCoverExit(true); yield break; }
        yield return CloudCoverExit(false);
    }

    private IEnumerator EnterCg1()
    {
        Phase = StagePhase.Transition;
        SetCallVisible(false);
        SetupCg(1);
        SetEyes(2);
        SetMouth(-1);
        AutoBlink = false;
        eyelidMat.SetFloat("_Mode", 0f);
        eyelidMat.SetFloat("_Progress", 1f);
        eyelidRaw.gameObject.SetActive(true);
        float dur = 1.15f, t = 0f;
        while (t < dur)
        {
            if (skipRequested) yield break;
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / dur);
            k = k * k * (3f - 2f * k);
            eyelidMat.SetFloat("_Progress", 1f - k);
            yield return null;
        }
        eyelidRaw.gameObject.SetActive(false);
        yield return Wait(0.10f);
        // 短暂睁眼 → 闭上 → 完全睁开
        SetEyes(1); yield return Wait(0.22f);
        if (skipRequested) yield break;
        SetEyes(0); yield return Wait(0.42f);
        if (skipRequested) yield break;
        SetEyes(1); yield return Wait(0.09f);
        if (skipRequested) yield break;
        SetEyes(2); yield return Wait(0.36f);
        if (skipRequested) yield break;
        SetEyes(1); yield return Wait(0.09f);
        if (skipRequested) yield break;
        SetEyes(0); yield return Wait(0.14f);
        if (skipRequested) yield break;
        AutoBlink = !DebugNoBlink;
        nextBlinkAt = now + (DebugBlinkInterval > 0f ? DebugBlinkInterval : UnityEngine.Random.Range(3f, 7f));
        Phase = StagePhase.Cg;
    }

    private bool DebugNoBlink; // 测试可关闭自动眨眼

    private IEnumerator SwapWithEyelids(int toCg, float closeDur, float openDur)
    {
        Phase = StagePhase.Transition;
        AutoBlink = false;
        HideDialogue();
        SetMouth(-1);
        SetEyes(0);
        FillFlash(0f);
        eyelidMat.SetFloat("_Mode", 0f);

        float t = 0f;
        eyelidRaw.gameObject.SetActive(true);
        while (t < closeDur)
        {
            if (skipRequested) yield break;
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / closeDur);
            eyelidMat.SetFloat("_Progress", k * k * (3f - 2f * k));
            yield return null;
        }
        eyelidMat.SetFloat("_Progress", 1f);
        SetupCg(toCg);
        yield return null;
        yield return null;
        t = 0f;
        while (t < openDur)
        {
            if (skipRequested) yield break;
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / openDur);
            k = k * k * (3f - 2f * k);
            eyelidMat.SetFloat("_Progress", 1f - k);
            yield return null;
        }
        eyelidRaw.gameObject.SetActive(false);
        AutoBlink = !DebugNoBlink;
        nextBlinkAt = now + (DebugBlinkInterval > 0f ? DebugBlinkInterval : UnityEngine.Random.Range(3f, 7f));
        Phase = StagePhase.Cg;
    }

    private const float LeadIn = 0.12f;

    private void PrepareCall(string text)
    {
        dialogueTargetAlpha = 0f;
        dialogueRoot.gameObject.SetActive(false);
        callRoot.gameObject.SetActive(true);
        callGroup.alpha = 1f;
        callText.text = text;
        callText.maxVisibleCharacters = 0;
        callText.ForceMeshUpdate();
    }

    private void SetCallVisible(bool on)
    {
        if (callRoot != null && callRoot.gameObject.activeSelf != on) callRoot.gameObject.SetActive(on);
    }

    private IEnumerator PlayLine(PrologueLine line, bool handGate = false)
    {
        if (line == null) yield break;
        CurrentLineId = line.id;
        LineFullyShown = false;
        bool isCall = line.cg <= 0 || CurrentCg <= 0;
        string text = PrologueData.TextFor(line, plusMode);
        CurrentDisplayText = text;
        int total = text.Length;
        var times = new float[total];
        float tt = LeadIn;
        for (int i = 0; i < total; i++)
        {
            times[i] = tt;
            tt += CharInterval;
            tt += PrologueData.PauseAfter(text[i]);
        }
        TMP_Text targetText;
        if (isCall)
        {
            Phase = StagePhase.BlackCall;
            PrepareCall(text);
            targetText = callText;
        }
        else
        {
            Phase = handGate ? StagePhase.Hand : StagePhase.Cg;
            ConfigureDialogue(line.cg, text);
            targetText = dialogueText;
            targetText.text = text;
            targetText.maxVisibleCharacters = 0;
            targetText.ForceMeshUpdate();
            dialogueIndicator.gameObject.SetActive(false);
        }
        SetMouth(-1);
        mouthLastShape = -1;
        mouthTimer = 0f;
        mouthInPause = false;

        float elapsed = 0f;
        int shown = 0;
        while (shown < total)
        {
            if (skipRequested) yield break;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            elapsed += dt;
            int ns = 0;
            while (ns < total && elapsed >= times[ns]) ns++;
            if (ns != shown)
            {
                shown = ns;
                targetText.maxVisibleCharacters = shown;
            }
            UpdateTypingMouth(text, times, elapsed, dt);
            if (ConsumeAdvanceInput())
            {
                shown = total;
                targetText.maxVisibleCharacters = total;
                break;
            }
            yield return null;
        }
        if (skipRequested) yield break;
        SetMouth(-1);
        LineFullyShown = true;
        if (!isCall && dialogueIndicator != null) dialogueIndicator.gameObject.SetActive(true);

        if (handGate)
        {
            float waitStart = now;
            bool hintOn = false;
            Phase = StagePhase.Hand;
            while (true)
            {
                if (skipRequested) yield break;
                if (!hintOn && now - waitStart >= HandHintDelay)
                {
                    hintOn = true;
                    handHintTarget = 1f;
                    if (handHintRoot != null) handHintRoot.gameObject.SetActive(true);
                }
                if (ConsumeAdvanceKey()) break;
                if (frameClick && !clickUsed)
                {
                    clickUsed = true;
                    if (PointInHand(clickPos)) break;
                }
                yield return null;
            }
            handHintTarget = 0f;
            yield break;
        }

        while (true)
        {
            if (skipRequested) yield break;
            if (ConsumeAdvanceInput()) break;
            yield return null;
        }
    }

    private void UpdateTypingMouth(string text, float[] times, float elapsed, float dt)
    {
        int n = text.Length;
        int shown = 0;
        while (shown < n && elapsed >= times[shown]) shown++;
        if (shown <= 0) { SetMouth(-1); return; }
        int last = shown - 1;
        char lastChar = text[last];
        float nextTime = shown < n ? times[shown] : float.MaxValue;
        float gap = nextTime - times[last];
        bool pause = PrologueData.IsPunctuation(lastChar) || (shown < n && gap > CharInterval + 0.03f);
        if (pause)
        {
            mouthInPause = true;
            SetMouth(0);
            mouthTimer = 0f;
            mouthLastShape = -1;
            return;
        }
        if (mouthInPause)
        {
            mouthInPause = false;
            mouthTimer = 0f;
        }
        mouthTimer -= dt;
        if (mouthTimer <= 0f && shown < n)
        {
            mouthTimer = MouthCadence;
            int shape = PrologueData.MouthForChar(lastChar, mouthSeq++);
            if (shape == mouthLastShape) shape = shape == 1 ? 2 : 1;
            mouthLastShape = shape;
            SetMouth(shape);
        }
    }

    private void ConfigureDialogue(int cg, string text)
    {
        Rect r = PrologueData.DialogueRect(cg);
        float w = (r.xMax - r.xMin) * PrologueData.StageScale;
        float h = (r.yMax - r.yMin) * PrologueData.StageScale;
        Vector2 c = PrologueData.OrigToCanvas((r.xMin + r.xMax) * 0.5f, (r.yMin + r.yMax) * 0.5f);
        dialogueCg = cg;
        dialogueRoot.anchoredPosition = c;
        dialogueRoot.sizeDelta = new Vector2(w, h);
        dialogueMat.SetVector("_Size", new Vector4(w, h, 0f, 0f));
        dialogueMat.SetFloat("_Radius", 28f);
        dialogueTag.rectTransform.anchoredPosition = new Vector2(-w * 0.5f + 86f, h * 0.5f - 34f);
        dialogueTag.rectTransform.sizeDelta = new Vector2(120f, 30f);
        float fontSize = cg == 1 ? 38f : (cg == 2 ? 34f : 35f);
        dialogueText.fontSize = fontSize;
        float textW = w - 76f;
        float textH = h - 76f;
        dialogueText.rectTransform.anchoredPosition = new Vector2(0f, -16f);
        dialogueText.rectTransform.sizeDelta = new Vector2(textW, textH);
        dialogueIndicator.anchoredPosition = new Vector2(w * 0.5f - 28f, -h * 0.5f + 24f);
        if (!dialogueRoot.gameObject.activeSelf) dialogueRoot.gameObject.SetActive(true);
        dialogueTargetAlpha = 1f;
    }

    private void HideDialogue()
    {
        dialogueTargetAlpha = 0f;
        if (dialogueIndicator != null) dialogueIndicator.gameObject.SetActive(false);
    }

    private IEnumerator ChoiceRoutine()
    {
        Phase = StagePhase.Choice;
        PrologueLine line = Line("choice");
        string la = line != null ? line.a : "你是谁？";
        string lb = line != null ? line.b : "这里是哪里？";
        if (string.IsNullOrEmpty(la)) la = "你是谁？";
        if (string.IsNullOrEmpty(lb)) lb = "这里是哪里？";
        HideDialogue();
        // 等旧台词淡出，避免与选项重叠
        float waitFade = 0f;
        while (dialogueAlpha > 0.06f && waitFade < 0.25f) { waitFade += Time.unscaledDeltaTime; yield return null; }
        Rect r = PrologueData.DialogueRect(1);
        Vector2 c = PrologueData.OrigToCanvas((r.xMin + r.xMax) * 0.5f, (r.yMin + r.yMax) * 0.5f);
        choiceRoot.anchoredPosition = c + new Vector2(0f, 6f);
        choiceText[0].text = la;
        choiceText[1].text = lb;
        choiceBg[0].rectTransform.anchoredPosition = new Vector2(0f, 50f);
        choiceBg[1].rectTransform.anchoredPosition = new Vector2(0f, -50f);
        choiceHintText.text = "点击选择 · A/D 切换 · 空格/回车 确认";
        choiceHint.anchoredPosition = new Vector2(0f, -128f);
        choiceSelected = 0;
        choiceHover = -1;
        choiceAlpha = 0f;
        choiceGroup.alpha = 0f;
        choiceRoot.gameObject.SetActive(true);
        // 鼠标悬停定位
        Vector2[] mouseLocal = new Vector2[2];
        float pressedAt = now;
        bool chosen = false;
        int result = 0;
        while (!chosen)
        {
            if (skipRequested) yield break;
            if (ConsumeLeft()) choiceSelected = 0;
            if (ConsumeRight()) choiceSelected = 1;
            if (Time.unscaledTime > pressedAt + 0.25f)
            {
                if (frameClick && !clickUsed)
                {
                    int hit = ChoiceHit(clickPos);
                    if (hit >= 0)
                    {
                        clickUsed = true;
                        choiceSelected = hit;
                        result = hit + 1;
                        chosen = true;
                    }
                }
            }
            if (!chosen && ConsumeAdvanceKey())
            {
                result = choiceSelected + 1;
                chosen = true;
            }
            if (!chosen) yield return null;
        }
        Branch = result;
        // 确认反馈后收起
        float t = 0f;
        while (t < 0.16f)
        {
            t += Time.unscaledDeltaTime;
            yield return null;
        }
        choiceRoot.gameObject.SetActive(false);
        choiceAlpha = 0f;
        Phase = StagePhase.Cg;
    }

    private int ChoiceHit(Vector2 screenPos)
    {
        for (int i = 0; i < 2; i++)
        {
            if (i == 1 && choiceHover == 0) { }
            if (RectTransformUtility.RectangleContainsScreenPoint(choiceBg[i].rectTransform, screenPos, cam))
                return i;
        }
        return -1;
    }

    private bool ConsumeLeft()
    {
        if (frameLeft && !leftUsed) { leftUsed = true; return true; }
        return false;
    }

    private bool ConsumeRight()
    {
        if (frameRight && !rightUsed) { rightUsed = true; return true; }
        return false;
    }

    // ------------------------------------------------------------------ hand

    public bool PointInHand(Vector2 screenPos)
    {
        if (cgRoot == null || CurrentCg != 2 || handPoly == null || handPoly.Length < 3) return false;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(cgRoot, screenPos, cam, out Vector2 local)) return false;
        float ox = local.x + PrologueData.Width * 0.5f;
        float oy = PrologueData.Height * 0.5f - local.y;
        if (ox < 0f || ox > PrologueData.Width || oy < 0f || oy > PrologueData.Height) return false;
        bool inside = false;
        int n = handPoly.Length;
        for (int i = 0, j = n - 1; i < n; j = i++)
        {
            float xi = handPoly[i].x, yi = handPoly[i].y;
            float xj = handPoly[j].x, yj = handPoly[j].y;
            if (((yi > oy) != (yj > oy)) && (ox < (xj - xi) * (oy - yi) / (yj - yi) + xi))
                inside = !inside;
        }
        return inside;
    }

    private Vector2 HandCentroidOrig()
    {
        if (handPoly == null || handPoly.Length == 0) return new Vector2(693f, 770f);
        float sx = 0f, sy = 0f;
        for (int i = 0; i < handPoly.Length; i++) { sx += handPoly[i].x; sy += handPoly[i].y; }
        return new Vector2(sx / handPoly.Length, sy / handPoly.Length);
    }

    public Vector2 DebugHandScreenPoint()
    {
        Vector2 c = HandCentroidOrig();
        Vector2 local = PrologueData.OrigToCanvas(c.x, c.y);
        Vector3 world = cgRoot.TransformPoint(new Vector3(local.x, local.y, 0f));
        Vector3 sp = cam.WorldToScreenPoint(world);
        return new Vector2(sp.x, sp.y);
    }

    public bool DebugHandScreenPointInPolygon()
    {
        return PointInHand(DebugHandScreenPoint());
    }

    public Vector2 DebugChoiceScreenCenter(int i)
    {
        if (choiceBg[i] == null) return Vector2.zero;
        Vector3 sp = RectTransformUtility.WorldToScreenPoint(cam, choiceBg[i].rectTransform.position);
        return new Vector2(sp.x, sp.y);
    }

    public int DebugChoiceHitAt(Vector2 screenPos)
    {
        return ChoiceHit(screenPos);
    }

    public bool DebugDialogueBounds(out Vector2 min, out Vector2 max)
    {
        min = max = Vector2.zero;
        if (dialogueRoot == null || !dialogueRoot.gameObject.activeSelf) return false;
        Vector3[] corners = new Vector3[4];
        dialogueRoot.GetWorldCorners(corners);
        min = new Vector2(float.MaxValue, float.MaxValue);
        max = new Vector2(float.MinValue, float.MinValue);
        for (int i = 0; i < 4; i++)
        {
            Vector3 sp = cam.WorldToScreenPoint(corners[i]);
            min = Vector2.Min(min, new Vector2(sp.x, sp.y));
            max = Vector2.Max(max, new Vector2(sp.x, sp.y));
        }
        return true;
    }

    public Vector3 FaceWorld(int cg)
    {
        if (cgRoot == null) return Vector3.zero;
        Vector2 orig = PrologueData.FaceCenterOrig(cg);
        return cgRoot.TransformPoint(new Vector3(orig.x - PrologueData.Width * 0.5f, PrologueData.Height * 0.5f - orig.y, 0f));
    }

    // ------------------------------------------------------------------ cloud exit

    private IEnumerator CloudCoverExit(bool skipped)
    {
        if (Exiting) yield break;
        Exiting = true;
        Phase = StagePhase.Exiting;
        skipRequested = false;
        AutoBlink = false;
        handHintTarget = 0f;
        HideDialogue();
        SetCallVisible(false);
        choiceRoot.gameObject.SetActive(false);
        hideSkip = true;
        PrologueBridge.SkippedStory = skipped;
        PrologueBridge.TailActive = true;
        PrologueBridge.SessionActive = true;
        PrologueBridge.TutorialActive = false;
        PrologueBridge.TutorialRoadTab = false;
        if (audioHost != null)
        {
            audioHost.StopShore();
            audioHost.PlayCloud();
        }
        cloudCoverActive = true;
        eyelidRaw.gameObject.SetActive(false);
        cloudRaw.gameObject.SetActive(true);
        cloudMat.SetFloat("_Mode", 1f);
        cloudMat.SetFloat("_Aspect", canvasWidth / RefH);
        float dur = skipped ? 0.55f : 1.15f;
        float t = 0f;
        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / dur);
            k = k * k * (3f - 2f * k);
            cloudMat.SetFloat("_Progress", k);
            yield return null;
        }
        cloudMat.SetFloat("_Progress", 1f);
        yield return null;
        // 常驻云幕接管，随后加载真实游戏场景
        if (host != null)
        {
            host.ShowVeil(1f);
            host.SetSkipVisible(false);
        }
        PrologueBridge.InPrologue = false;
        AsyncOperation op = SceneManager.LoadSceneAsync("SampleScene");
        while (op != null && !op.isDone) yield return null;
    }

    private bool hideSkip;

    private void RequestSkip(string reason)
    {
        if (Exiting || skipRequested || !CanSkip()) return;
        skipRequested = true;
        LineFullyShown = false;
        Debug.Log($"[Prologue] skip requested ({reason}) phase={Phase} line={CurrentLineId}");
    }

    private bool CanSkip()
    {
        return started && !Exiting && (Phase == StagePhase.BlackCall || Phase == StagePhase.Wake || Phase == StagePhase.Cg ||
            Phase == StagePhase.Choice || Phase == StagePhase.Hand || Phase == StagePhase.Transition);
    }

    // ------------------------------------------------------------------ input

    private void LatchInput()
    {
        frameClick = Input.GetMouseButtonDown(0) || pendingClick;
        clickPos = pendingClick ? pendingClickPos : (Vector2)Input.mousePosition;
        pendingClick = false;
        float h = Input.GetAxisRaw("Horizontal");
        frameLeft = (h < -0.5f && prevH >= -0.5f) || Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow);
        frameRight = (h > 0.5f && prevH <= 0.5f) || Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow);
        prevH = h;
        frameAdvanceKey = Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) ||
                          Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.JoystickButton0) || debugAdvance;
        debugAdvance = false;
        frameSkipKey = Input.GetKeyDown(KeyCode.Escape);
        clickUsed = false;
        advanceKeyUsed = false;
        leftUsed = false;
        rightUsed = false;
        if (!Exiting && !skipRequested && CanSkip())
        {
            if (frameSkipKey)
            {
                advanceKeyUsed = true;
                RequestSkip("key");
            }
            else if (frameClick && skipRect != null && !hideSkip &&
                     RectTransformUtility.RectangleContainsScreenPoint(skipRect, clickPos, cam))
            {
                clickUsed = true;
                RequestSkip("click");
            }
        }
    }

    private bool ConsumeAdvanceInput()
    {
        bool click = frameClick && !clickUsed;
        if (click) clickUsed = true;
        bool key = frameAdvanceKey && !advanceKeyUsed;
        if (key) advanceKeyUsed = true;
        return click || key;
    }

    private bool ConsumeAdvanceKey()
    {
        if (frameAdvanceKey && !advanceKeyUsed) { advanceKeyUsed = true; return true; }
        return false;
    }

    // ------------------------------------------------------------------ frame

    private void Update()
    {
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
        now += dt;
        UpdateCanvasSize();
        LatchInput();

        // 镜头缓推与局部动态幅度
        if (CurrentCg >= 1 && cgFrame.gameObject.activeSelf && !cloudCoverActive)
        {
            stageTime += dt;
            float s, x, y;
            if (CurrentCg == 1)
            {
                float p = Mathf.Clamp01(stageTime / 26f);
                s = Mathf.Lerp(1.012f, 1.045f, p);
                x = Mathf.Lerp(-8f, 10f, p);
                y = Mathf.Lerp(3f, -3f, p);
            }
            else if (CurrentCg == 2)
            {
                float p = Mathf.Clamp01(stageTime / 20f);
                s = Mathf.Lerp(1.015f, 1.07f, p);
                x = Mathf.Lerp(8f, -14f, p);
                y = Mathf.Lerp(2f, -8f, p);
            }
            else
            {
                float p = Mathf.Clamp01(stageTime / 24f);
                s = Mathf.Lerp(1.01f, 1.05f, p);
                x = Mathf.Lerp(-4f, 6f, p);
                y = Mathf.Lerp(-4f, 4f, p);
            }
            cgFrame.localScale = new Vector3(s, s, 1f);
            cgFrame.anchoredPosition = new Vector2(x, y);
        }
        float ampTarget = CurrentCg >= 1 && cgFrame.gameObject.activeSelf && !Exiting ? 1f : 0f;
        motionAmp = Mathf.MoveTowards(motionAmp, ampTarget, dt * 1.2f);
        if (backdropMat != null)
        {
            backdropMat.SetFloat("_PLTime", Time.unscaledTime);
            backdropMat.SetFloat("_Amp", motionAmp);
        }
        if (kiraMat != null)
        {
            kiraMat.SetFloat("_PLTime", Time.unscaledTime);
            kiraMat.SetFloat("_Amp", motionAmp);
        }

        UpdateFace(dt);
        UpdateUiState(dt);
    }

    private void LateUpdate()
    {
        frameClick = false;
        frameAdvanceKey = false;
        frameSkipKey = false;
        frameLeft = false;
        frameRight = false;
    }

    private void UpdateCanvasSize()
    {
        float aspect = cam != null && cam.aspect > 0.1f ? cam.aspect : 16f / 9f;
        float w = RefH * aspect;
        if (Mathf.Abs(w - canvasWidth) > 0.5f)
        {
            canvasWidth = w;
            canvasRect.sizeDelta = new Vector2(w, RefH);
        }
        if (fillMat != null) fillMat.SetFloat("_Aspect", aspect);
        if (eyelidMat != null) eyelidMat.SetFloat("_Aspect", aspect);
        if (cloudMat != null) cloudMat.SetFloat("_Aspect", aspect);
    }

    private void UpdateFace(float dt)
    {
        if (Exiting || CurrentCg < 1) return;
        if (AutoBlink && !blinkActive && Phase != StagePhase.Transition)
        {
            if (now >= nextBlinkAt)
            {
                blinkActive = true;
                blinkStart = now;
                BlinkCount++;
                float interval = DebugBlinkInterval > 0f ? DebugBlinkInterval : UnityEngine.Random.Range(3f, 7f);
                nextBlinkAt = now + interval;
            }
        }
        if (blinkActive)
        {
            float e = now - blinkStart;
            if (e < BlinkClosed) SetEyes(1);
            else if (e < BlinkHalf2) SetEyes(2);
            else if (e < BlinkEnd) SetEyes(1);
            else { SetEyes(0); blinkActive = false; }
        }
    }

    private void UpdateUiState(float dt)
    {
        // 跳过按钮悬停
        if (skipMat != null)
        {
            bool hover = !hideSkip && skipRect != null && RectTransformUtility.RectangleContainsScreenPoint(skipRect, Input.mousePosition, cam);
            skipMat.SetFloat("_Highlight", Mathf.MoveTowards(skipMat.GetFloat("_Highlight"), hover ? 1f : 0f, dt * 8f));
        }
        // 对话框淡入淡出
        dialogueAlpha = Mathf.MoveTowards(dialogueAlpha, dialogueTargetAlpha, dt * (dialogueTargetAlpha > dialogueAlpha ? 6f : 9f));
        if (dialogueGroup != null) dialogueGroup.alpha = dialogueAlpha;
        if (dialogueRoot != null && dialogueRoot.gameObject.activeSelf && dialogueAlpha <= 0.001f && dialogueTargetAlpha <= 0f)
            dialogueRoot.gameObject.SetActive(false);
        if (dialogueIndicator != null && dialogueIndicator.gameObject.activeSelf)
        {
            float a = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 5.5f);
            var c = dialogueIndicatorImg.color; c.a = a; dialogueIndicatorImg.color = c;
        }
        // 选项显示与悬停
        if (choiceRoot != null && choiceRoot.gameObject.activeSelf)
        {
            choiceAlpha = Mathf.MoveTowards(choiceAlpha, 1f, dt * 6f);
            choiceGroup.alpha = choiceAlpha;
            if (Phase == StagePhase.Choice)
            {
                int hoverI = -1;
                for (int i = 0; i < 2; i++)
                    if (RectTransformUtility.RectangleContainsScreenPoint(choiceBg[i].rectTransform, Input.mousePosition, cam))
                        hoverI = i;
                for (int i = 0; i < 2; i++)
                {
                    bool lit = hoverI >= 0 ? hoverI == i : choiceSelected == i;
                    choiceMat[i].SetFloat("_Highlight", Mathf.MoveTowards(choiceMat[i].GetFloat("_Highlight"), lit ? 1f : 0f, dt * 9f));
                    choiceBg[i].rectTransform.localScale = Vector3.one * Mathf.Lerp(1f, 1.025f, choiceMat[i].GetFloat("_Highlight"));
                }
            }
        }
        // 手掌提示与悬停
        handHintAlpha = Mathf.MoveTowards(handHintAlpha, handHintTarget, dt * 3f);
        if (handHintGroup != null) handHintGroup.alpha = handHintAlpha;
        if (handHintRoot != null && handHintRoot.gameObject.activeSelf && handHintAlpha <= 0.001f && handHintTarget <= 0f)
            handHintRoot.gameObject.SetActive(false);
        if (Phase == StagePhase.Hand && CurrentCg == 2)
        {
            Vector2 hc = HandCentroidOrig();
            handHintRoot.anchoredPosition = PrologueData.OrigToCanvas(hc.x, hc.y);
            if (handHintMat != null)
            {
                bool hover = PointInHand(Input.mousePosition);
                handHintMat.SetFloat("_Pulse", hover ? 1f : 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 2.8f));
                handHintMat.SetFloat("_Core", hover ? 0.14f : 0.05f);
            }
        }
        // 闪光
        if (flashAlpha > 0.001f)
        {
            flashAlpha = Mathf.MoveTowards(flashAlpha, 0f, dt * flashRate);
            if (flashAlpha <= 0.001f) flashRaw.gameObject.SetActive(false);
            var c = flashRaw.color; c.a = flashAlpha; flashRaw.color = c;
        }
    }

    private void FillFlash(float alpha)
    {
        flashAlpha = Mathf.Clamp01(alpha);
        if (flashAlpha > 0.001f) flashRaw.gameObject.SetActive(true);
        var c = flashRaw.color; c.a = flashAlpha; flashRaw.color = c;
    }

    private void ConfigureCameraForDebug(int cg, float ortho, Vector3 pos)
    {
        cam.orthographicSize = ortho;
        cam.transform.position = pos;
    }

    // ------------------------------------------------------------------ debug api

    public void DebugAdvance()
    {
        debugAdvance = true;
    }

    public void DebugSetEyes(int mode)
    {
        AutoBlink = false;
        blinkActive = false;
        SetEyes(mode);
    }

    public void DebugSetMouth(int shape)
    {
        SetMouth(shape);
    }

    public int DebugEyeMode => eyeClosed != null && eyeClosed.gameObject.activeSelf ? 2 : (eyeHalf != null && eyeHalf.gameObject.activeSelf ? 1 : 0);
    public int DebugMouthShape => mouthShape;
    public bool DebugCloudActive => cloudRaw != null && cloudRaw.gameObject.activeSelf;
    public float DebugCloudProgress => cloudMat != null ? cloudMat.GetFloat("_Progress") : 0f;
    public bool DebugDialogueVisible => dialogueRoot != null && dialogueRoot.gameObject.activeSelf && dialogueAlpha > 0.05f;

    public void DebugInjectClick(Vector2 screenPos)
    {
        pendingClick = true;
        pendingClickPos = screenPos;
    }

    public void DebugChoose(int index)
    {
        if (Phase != StagePhase.Choice) return;
        Branch = Mathf.Clamp(index, 0, 1) + 1;
        choiceSelected = Mathf.Clamp(index, 0, 1);
        // 通过下一帧的确认键走同一出口
        debugAdvance = true;
    }

    public void DebugSkip()
    {
        RequestSkip("debug");
    }

    public void DebugSetAutoBlink(bool on)
    {
        DebugNoBlink = !on;
        AutoBlink = on && CurrentCg >= 1 && !Exiting && Phase != StagePhase.Transition;
        if (on) nextBlinkAt = now + (DebugBlinkInterval > 0f ? DebugBlinkInterval : 3f);
    }

    public void DebugTriggerBlink()
    {
        if (CurrentCg < 1 || Exiting) return;
        blinkActive = true;
        blinkStart = now;
        BlinkCount++;
    }

    public string DebugState()
    {
        return $"phase={Phase} cg={CurrentCg} line={CurrentLineId} full={LineFullyShown} branch={Branch} " +
               $"exiting={Exiting} skip={skipRequested} blink={BlinkCount} mouth={MouthSwitchCount} " +
               $"eyes={(eyeClosed != null && eyeClosed.gameObject.activeSelf ? 2 : eyeHalf != null && eyeHalf.gameObject.activeSelf ? 1 : 0)} " +
               $"mouthShape={mouthShape} plus={plusMode}";
    }
}
