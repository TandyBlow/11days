// PrologueDirector.cs
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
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
    private const float HandHintDelay = 2.0f;
    // 半闭 55ms → 全闭 73ms → 半睁 48ms；每段至少渲染一帧，低帧率不漏闭眼帧
    private const float BlinkHalfClosedDur = 0.055f;
    private const float BlinkClosedDur = 0.073f;
    private const float BlinkHalfOpenDur = 0.048f;

    private PrologueJson json;
    private ProloguePoint[] handPoly;
    private bool plusMode;
    private PrologueHost host;
    private PrologueAudio audioHost;

    private Camera cam;
    private Color openBgFrom;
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

    private PrologueDialogueView dialogue;
    private int dialogueCg = -1;
    private float dialogueAlpha;

    private RectTransform choiceRoot;
    private RectTransform[] choiceRowRect = new RectTransform[2];
    private RawImage[] choicePaperBg = new RawImage[2];
    private RawImage[] choiceBrush = new RawImage[2];
    private TextMeshProUGUI[] choiceText = new TextMeshProUGUI[2];
    private float[] choiceSelT = new float[2];
    private float choiceAlpha;
    private int choiceSelected;
    private int choiceHover = -1;

    private RawImage palmRaw;
    private Material palmMat;
    private Texture2D palmMaskTex;
    private float palmStrength, palmHover;

    private float handHintAlpha, handHintTarget;
    private PrologueSkipView skipView;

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
    private int blinkStage;
    private float blinkStageStart;
    private int blinkStageFrames;
    private float faceVisibleSince = -1f;
    private float firstFaceVisibleAt = -1f;
    private float firstBlinkAt = -1f;
    private float lastBlinkAt = -1f;
    public float DebugBlinkInterval = -1f;
    public float FirstBlinkAt => firstBlinkAt;

    private struct BlinkRow { public float faceVisibleAt, blinkAt, interval; public int count; }
    private readonly List<BlinkRow> blinkRows = new List<BlinkRow>(32);
    private string blinkLogPath;
    private bool blinkLogResolved;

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
        StartCoroutine(MarkReadyAfterFirstFrame());
        StartCoroutine(StoryRoutine());
    }

    private IEnumerator MarkReadyAfterFirstFrame()
    {
        yield return new WaitForEndOfFrame();
        R1241Readiness.PrologueReady = true;
        Debug.Log("[R1241Ready] prologue ready frame=" + Time.frameCount);
    }

    private void OnDestroy()
    {
        WriteBlinkLog();
        if (Instance == this) Instance = null;
        if (fillMat != null) Destroy(fillMat);
        if (backdropMat != null) Destroy(backdropMat);
        if (kiraMat != null) Destroy(kiraMat);
        if (eyelidMat != null) Destroy(eyelidMat);
        if (cloudMat != null) Destroy(cloudMat);
        if (palmMat != null) Destroy(palmMat);
        if (dialogue != null) dialogue.Dispose();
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
        // 承接水线下潜遮罩的深蓝，开场由本场景自己压暗到黑场
        openBgFrom = SaveManager.HasCompletionFlag()
            ? new Color(0.10f, 0.011f, 0.019f, 1f)
            : new Color(0.010f, 0.068f, 0.155f, 1f);
        cam.backgroundColor = openBgFrom;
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

        palmRaw = AddRaw(cgRoot, "PalmGlow");
        PlaceFull(palmRaw.rectTransform);
        palmMat = NewMat("ProloguePalm");
        palmMaskTex = PrologueR2Ui.Tex("UI/PalmMask");
        palmRaw.texture = palmMaskTex;
        palmRaw.material = palmMat;
        palmRaw.color = Color.white;
        if (palmMat != null) palmMat.SetFloat("_Strength", 0f);
        palmRaw.gameObject.SetActive(false);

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

        // R2 纸面对话框
        dialogue = new PrologueDialogueView(canvasRect, cam);
        dialogue.Root.SetSiblingIndex(cgFrame.GetSiblingIndex() + 1);
        BuildChoices();
        skipView = PrologueSkipView.Create(canvasRect);
    }

    private void BuildChoices()
    {
        choiceRoot = PrologueR2Ui.Rect("Choices", dialogue.PaperRoot);
        PrologueR2Ui.TopLeft(choiceRoot, 40f, 44f, 700f, 212f);
        for (int i = 0; i < 2; i++)
        {
            var row = PrologueR2Ui.Rect("Choice" + (i == 0 ? "A" : "B"), choiceRoot);
            PrologueR2Ui.TopLeft(row, 0f, i * 90f, 620f, 84f);
            choiceRowRect[i] = row;
            var bg = PrologueR2Ui.Raw(row, "Paper", PrologueR2Ui.Tex("UI/White"), null);
            PrologueR2Ui.Stretch(bg.rectTransform);
            bg.color = new Color(1f, 0.995f, 0.975f, 0.97f);
            choicePaperBg[i] = bg;
            var br = PrologueR2Ui.Raw(row, "Brush", PrologueR2Ui.Tex("UI/Name"), null);
            PrologueR2Ui.Stretch(br.rectTransform);
            br.color = new Color(1f, 1f, 1f, 0f);
            choiceBrush[i] = br;
            var label = PrologueR2Ui.Text(row, "Label", "", 34f, PrologueR2Ui.Ink, TextAlignmentOptions.Center);
            var lr = label.rectTransform;
            lr.anchorMin = lr.anchorMax = new Vector2(0.5f, 0.5f);
            lr.pivot = new Vector2(0.5f, 0.5f);
            lr.anchoredPosition = Vector2.zero;
            lr.sizeDelta = new Vector2(560f, 70f);
            label.characterSpacing = 2f;
            choiceText[i] = label;
        }
        choiceRoot.gameObject.SetActive(false);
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
        // 超宽屏两侧的 Fill 也使用新背景，避免露出旧海湾
        fillRaw.texture = t.plate;
        fillMat.SetTexture("_MainTex", t.plate);
        backdropRaw.texture = t.plate;
        backdropMat.SetTexture("_MainTex", t.plate);
        backdropMat.SetTexture("_Mask", t.mask);
        kiraRaw.texture = t.kira;
        kiraMat.SetTexture("_MainTex", t.kira);
        kiraMat.SetTexture("_Weights", t.weights);
        if (palmMat != null)
        {
            palmMat.SetTexture("_MainTex", palmMaskTex);
            palmMat.SetTexture("_KiraTex", t.kira);
            palmMat.SetFloat("_Strength", 0f);
        }
        if (palmRaw != null) palmRaw.gameObject.SetActive(false);
        palmStrength = 0f;
        palmHover = 0f;
        handHintAlpha = 0f;
        handHintTarget = 0f;
        dialogueCg = -1;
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

    private IEnumerator FadeFromDive(float seconds)
    {
        Color to = new Color(0.008f, 0.014f, 0.028f, 1f);
        float t = 0f;
        while (t < seconds)
        {
            if (skipRequested) yield break;
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / seconds);
            k = k * k * (3f - 2f * k);
            if (cam != null) cam.backgroundColor = Color.Lerp(openBgFrom, to, k);
            yield return null;
        }
        if (cam != null) cam.backgroundColor = to;
    }

    private IEnumerator StoryRoutine()
    {
        Phase = StagePhase.BlackCall;
        // 水线深蓝在本场景内压暗成黑场，黑场安稳后再起第一句
        yield return FadeFromDive(0.55f);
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
        yield return PlayLine(Line("usual"));
        if (skipRequested) { yield return CloudCoverExit(true); yield break; }

        yield return ChoiceRoutine();
        if (skipRequested) { yield return CloudCoverExit(true); yield break; }
        yield return PlayLine(Line(Branch == 1 ? "answerA" : "answerB"));
        if (skipRequested) { yield return CloudCoverExit(true); yield break; }
        yield return PlayLine(Line(Branch == 1 ? "answerA2" : "answerB2"));
        if (skipRequested) { yield return CloudCoverExit(true); yield break; }
        yield return PlayLine(Line("intro"));
        if (skipRequested) { yield return CloudCoverExit(true); yield break; }
        // 说完“我叫琪拉”后才更新名牌
        if (dialogue != null) dialogue.SetName("琪拉");
        yield return PlayLine(Line("intro2"));
        if (skipRequested) { yield return CloudCoverExit(true); yield break; }

        yield return SwapWithEyelids(2, 0.30f, 0.44f);
        if (skipRequested) { yield return CloudCoverExit(true); yield break; }
        yield return PlayLine(Line("hand"));
        if (skipRequested) { yield return CloudCoverExit(true); yield break; }
        yield return PlayLine(Line("hand2"), true);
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
        yield return PlayLine(Line("dream2"));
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
        // 首次出现保持正常睁眼，不再做“闭眼→睁→闭→睁”的固定动作
        SetEyes(0);
        SetMouth(-1);
        AutoBlink = false;
        EndBlink();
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
        faceVisibleSince = now;
        if (firstFaceVisibleAt < 0f) firstFaceVisibleAt = now;
        yield return Wait(0.30f);
        if (skipRequested) yield break;
        AutoBlink = !DebugNoBlink;
        // 首次眨眼从脸真正露出算起 2–4 秒内
        nextBlinkAt = faceVisibleSince + BlinkDelaySeconds();
        Phase = StagePhase.Cg;
    }

    private float BlinkDelaySeconds()
    {
        return DebugBlinkInterval > 0f ? DebugBlinkInterval : UnityEngine.Random.Range(2f, 4f);
    }

    private void EndBlink()
    {
        blinkActive = false;
        blinkStage = 0;
        blinkStageFrames = 0;
        SetEyes(0);
    }

    private bool DebugNoBlink; // 测试可关闭自动眨眼

    private IEnumerator SwapWithEyelids(int toCg, float closeDur, float openDur)
    {
        Phase = StagePhase.Transition;
        AutoBlink = false;
        EndBlink();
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
        faceVisibleSince = now;
        AutoBlink = !DebugNoBlink;
        // 眨眼计时只看脸露出时刻，不受对白推进快慢影响
        nextBlinkAt = now + BlinkDelaySeconds();
        Phase = StagePhase.Cg;
    }

    private const float LeadIn = 0.12f;

    private void PrepareCall(string text)
    {
        if (dialogue != null) dialogue.Hide(false);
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
        if (isCall)
        {
            Phase = StagePhase.BlackCall;
            PrepareCall(text);
            callText.text = text;
            callText.maxVisibleCharacters = 0;
            callText.ForceMeshUpdate();
            int total = text.Length;
            var times = PrologueData.BuildCharTimes(text, CharInterval, LeadIn);
            float elapsed = 0f;
            int shown = 0;
            while (shown < total)
            {
                if (skipRequested) yield break;
                float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
                elapsed += dt;
                int ns = 0;
                while (ns < total && elapsed >= times[ns]) ns++;
                if (ns != shown) { shown = ns; callText.maxVisibleCharacters = shown; }
                if (ConsumeAdvanceInput()) { callText.maxVisibleCharacters = total; break; }
                yield return null;
            }
            if (skipRequested) yield break;
            LineFullyShown = true;
            while (true)
            {
                if (skipRequested) yield break;
                if (ConsumeAdvanceInput()) break;
                yield return null;
            }
            yield break;
        }

        Phase = handGate ? StagePhase.Hand : StagePhase.Cg;
        bool fresh = !dialogue.Active || dialogue.Alpha <= 0.05f || dialogueCg != line.cg;
        dialogueCg = line.cg;
        dialogue.SetCanvasSize(canvasWidth, RefH);
        dialogue.Show(line.cg, text, fresh);
        SetMouth(-1);
        mouthLastShape = -1;
        mouthTimer = 0f;
        mouthInPause = false;

        while (true)
        {
            if (skipRequested) yield break;
            if (dialogue.IsTyping)
            {
                if (ConsumeAdvanceInput()) dialogue.FinishTyping();
            }
            else
            {
                LineFullyShown = dialogue.LineComplete;
                if (handGate)
                {
                    // 牵手句不要求额外“推进”点击，整句显示完直接进入牵手等待
                    if (dialogue.LineComplete) break;
                    if (ConsumeAdvanceInput()) dialogue.Advance();
                }
                else if (ConsumeAdvanceInput())
                {
                    if (dialogue.Advance()) break;
                }
            }
            yield return null;
        }
        if (skipRequested) yield break;
        SetMouth(-1);
        LineFullyShown = true;

        if (handGate)
        {
            dialogue.NextAllowed = false;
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
            dialogue.NextAllowed = true;
        }
    }

    private void UpdateTypingMouthFromView(float dt)
    {
        if (dialogue == null || !dialogue.IsTyping) return;
        if (CurrentCg < 1 || Exiting) return;
        string text = dialogue.PageText;
        int shown = dialogue.Shown;
        if (string.IsNullOrEmpty(text) || shown <= 0) { SetMouth(-1); return; }
        if (shown > text.Length) shown = text.Length;
        int last = shown - 1;
        char lastChar = text[last];
        if (lastChar == '\n') { SetMouth(0); return; }
        var times = dialogue.CharTimes;
        float nextTime = shown < times.Length ? times[shown] : float.MaxValue;
        float gap = nextTime - times[last];
        bool pause = PrologueData.IsPunctuation(lastChar) || (shown < times.Length && gap > CharInterval + 0.03f);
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
        if (mouthTimer <= 0f && shown < times.Length)
        {
            mouthTimer = MouthCadence;
            int shape = PrologueData.MouthForChar(lastChar, mouthSeq++);
            if (shape == mouthLastShape) shape = shape == 1 ? 2 : 1;
            mouthLastShape = shape;
            SetMouth(shape);
        }
    }

    private void HideDialogue()
    {
        if (dialogue != null) dialogue.Hide(false);
    }

    private IEnumerator ChoiceRoutine()
    {
        Phase = StagePhase.Choice;
        PrologueLine line = Line("choice");
        string la = line != null ? line.a : "你是谁？";
        string lb = line != null ? line.b : "这里是哪里？";
        if (string.IsNullOrEmpty(la)) la = "你是谁？";
        if (string.IsNullOrEmpty(lb)) lb = "这里是哪里？";
        dialogue.SetCanvasSize(canvasWidth, RefH);
        if (!dialogue.Active || dialogue.Alpha <= 0.05f)
        {
            dialogueCg = 1;
            dialogue.Show(1, "", true);
        }
        else
        {
            dialogue.Show(1, "", false);
        }
        dialogue.NextAllowed = false;
        choiceText[0].text = la;
        choiceText[1].text = lb;
        choiceSelected = 0;
        choiceHover = -1;
        choiceAlpha = 0f;
        choiceSelT[0] = 0f;
        choiceSelT[1] = 0f;
        choiceRoot.gameObject.SetActive(true);
        float pressedAt = now;
        bool chosen = false;
        int result = 0;
        while (!chosen)
        {
            if (skipRequested) yield break;
            if (ConsumeLeft()) choiceSelected = 0;
            if (ConsumeRight()) choiceSelected = 1;
            if (Time.unscaledTime > pressedAt + 0.25f && frameClick && !clickUsed)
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
            if (!chosen && ConsumeAdvanceKey())
            {
                result = choiceSelected + 1;
                chosen = true;
            }
            if (!chosen) yield return null;
        }
        Branch = result;
        float t = 0f;
        while (t < 0.18f)
        {
            t += Time.unscaledDeltaTime;
            yield return null;
        }
        choiceRoot.gameObject.SetActive(false);
        dialogue.NextAllowed = true;
        choiceAlpha = 0f;
        Phase = StagePhase.Cg;
    }

    private int ChoiceHit(Vector2 screenPos)
    {
        for (int i = 0; i < 2; i++)
        {
            if (choiceRowRect[i] != null && choiceRowRect[i].gameObject.activeInHierarchy &&
                RectTransformUtility.RectangleContainsScreenPoint(choiceRowRect[i], screenPos, cam))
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
        if (choiceRowRect[i] == null) return Vector2.zero;
        Vector3 sp = RectTransformUtility.WorldToScreenPoint(cam, choiceRowRect[i].position);
        return new Vector2(sp.x, sp.y);
    }

    public int DebugChoiceHitAt(Vector2 screenPos)
    {
        return ChoiceHit(screenPos);
    }

    public bool DebugDialogueBounds(out Vector2 min, out Vector2 max)
    {
        min = max = Vector2.zero;
        if (dialogue == null || !dialogue.Active || dialogue.PaperRawRect == null) return false;
        Vector3[] corners = new Vector3[4];
        dialogue.PaperRawRect.GetWorldCorners(corners);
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

    public bool DebugDialogueOverlapsHand()
    {
        if (!DebugDialogueBounds(out Vector2 mn, out Vector2 mx) || handPoly == null) return false;
        for (int i = 0; i < handPoly.Length; i++)
        {
            Vector2 local = PrologueData.OrigToCanvas(handPoly[i].x, handPoly[i].y);
            Vector3 w = cgRoot.TransformPoint(new Vector3(local.x, local.y, 0f));
            Vector3 sp = cam.WorldToScreenPoint(w);
            if (sp.x >= mn.x && sp.x <= mx.x && sp.y >= mn.y && sp.y <= mx.y) return true;
        }
        return false;
    }

    public Vector2 DebugTextOriginScreen()
    {
        if (dialogue == null || dialogue.DebugBodyText == null) return Vector2.zero;
        Rect br = dialogue.DebugBodyText.rectTransform.rect;
        Vector3 world = dialogue.DebugBodyText.rectTransform.TransformPoint(new Vector3(br.xMin, br.yMax, 0f));
        Vector3 sp = cam.WorldToScreenPoint(world);
        return new Vector2(sp.x, sp.y);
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
        EndBlink();
        handHintTarget = 0f;
        HideDialogue();
        SetCallVisible(false);
        choiceRoot.gameObject.SetActive(false);
        hideSkip = true;
        if (dialogue != null) dialogue.SetName("琪拉");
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
        // 常驻云幕接管，随后加载真实游戏场景；云幕保持不透明直到 SampleScene 就绪
        if (host != null)
        {
            host.ShowVeil(1f);
            host.SetSkipVisible(false);
        }
        PrologueBridge.InPrologue = false;
        WriteBlinkLog();
        AsyncOperation op = SceneManager.LoadSceneAsync("SampleScene");
        if (op != null)
        {
            while (op.progress < 0.9f) yield return null;
            op.allowSceneActivation = true;
            while (!op.isDone) yield return null;
        }
        // 场景激活后由 PrologueHandoff/QuickToBoard 等 R1241Readiness 再揭幕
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
            else if (frameClick && skipView != null && !hideSkip && skipView.Contains(clickPos, cam))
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
        if (dialogue != null)
        {
            dialogue.Tick(dt, Time.unscaledTime);
            if (CurrentCg >= 1 && dialogue.Active && dialogue.Alpha > 0.05f) UpdateTypingMouthFromView(dt);
            if (dialogue.Active && !dialogue.IsTyping && Phase != StagePhase.Choice && mouthShape >= 0) SetMouth(-1);
        }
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
        if (dialogue != null) dialogue.SetCanvasSize(canvasWidth, RefH);
        if (skipView != null) skipView.Root.anchoredPosition = new Vector2(-20f, -12f);
    }

    private void TriggerBlink()
    {
        blinkActive = true;
        blinkStart = now;
        blinkStage = 1;
        blinkStageStart = now;
        blinkStageFrames = 0;
        SetEyes(1);
        BlinkCount++;
        float since = lastBlinkAt >= 0f ? now - lastBlinkAt : (faceVisibleSince >= 0f ? now - faceVisibleSince : 0f);
        if (firstBlinkAt < 0f && firstFaceVisibleAt >= 0f) firstBlinkAt = now - firstFaceVisibleAt;
        lastBlinkAt = now;
        blinkRows.Add(new BlinkRow
        {
            faceVisibleAt = faceVisibleSince,
            blinkAt = now,
            interval = since,
            count = BlinkCount
        });
        float interval = DebugBlinkInterval > 0f ? DebugBlinkInterval : UnityEngine.Random.Range(3f, 7f);
        nextBlinkAt = now + interval;
        Debug.Log($"[Prologue] blink t={now:F2} count={BlinkCount} face_visible_since={faceVisibleSince:F2}");
        WriteBlinkLog();
    }

    private void ResolveBlinkLog()
    {
        if (blinkLogResolved) return;
        blinkLogResolved = true;
        try
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-r123blinklog") { blinkLogPath = args[i + 1]; return; }
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-r123record") { blinkLogPath = Path.Combine(args[i + 1], "blink_timeline.csv"); return; }
        }
        catch { blinkLogPath = null; }
    }

    private void WriteBlinkLog()
    {
        ResolveBlinkLog();
        if (string.IsNullOrEmpty(blinkLogPath)) return;
        try
        {
            string dir = Path.GetDirectoryName(blinkLogPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
            var inv = CultureInfo.InvariantCulture;
            var sb = new StringBuilder();
            sb.Append("face_visible_at,blink_at,interval_s,count\n");
            for (int i = 0; i < blinkRows.Count; i++)
            {
                var r = blinkRows[i];
                sb.Append(r.faceVisibleAt.ToString("F3", inv)).Append(',')
                  .Append(r.blinkAt.ToString("F3", inv)).Append(',')
                  .Append(r.interval.ToString("F3", inv)).Append(',')
                  .Append(r.count.ToString(inv)).Append('\n');
            }
            File.WriteAllText(blinkLogPath, sb.ToString(), new UTF8Encoding(false));
        }
        catch { }
    }

    private void UpdateFace(float dt)
    {
        if (Exiting || CurrentCg < 1) return;
        if (AutoBlink && !blinkActive && Phase != StagePhase.Transition)
        {
            if (now >= nextBlinkAt) TriggerBlink();
        }
        if (blinkActive)
        {
            if (Phase == StagePhase.Transition) { EndBlink(); return; }
            blinkStageFrames++;
            float dur = blinkStage == 2 ? BlinkClosedDur : blinkStage == 3 ? BlinkHalfOpenDur : BlinkHalfClosedDur;
            if (blinkStageFrames >= 1 && now - blinkStageStart >= dur)
            {
                if (blinkStage >= 3) EndBlink();
                else
                {
                    blinkStage++;
                    blinkStageStart = now;
                    blinkStageFrames = 0;
                    SetEyes(blinkStage == 2 ? 2 : 1);
                }
            }
        }
    }

    private void UpdateUiState(float dt)
    {
        if (skipView != null)
        {
            bool shown = !hideSkip && !Exiting;
            skipView.SetVisible(shown);
            if (shown)
            {
                bool hover = skipView.Contains(Input.mousePosition, cam);
                skipView.UpdateVisual(dt, hover);
            }
        }
        dialogueAlpha = dialogue != null && dialogue.Active ? dialogue.Alpha : 0f;
        if (choiceRoot != null && choiceRoot.gameObject.activeSelf)
        {
            choiceAlpha = Mathf.MoveTowards(choiceAlpha, 1f, dt * 7f);
            int hoverI = -1;
            if (Phase == StagePhase.Choice)
            {
                for (int i = 0; i < 2; i++)
                    if (RectTransformUtility.RectangleContainsScreenPoint(choiceRowRect[i], Input.mousePosition, cam))
                        hoverI = i;
            }
            choiceHover = hoverI;
            for (int i = 0; i < 2; i++)
            {
                bool lit = Phase == StagePhase.Choice ? (hoverI >= 0 ? hoverI == i : choiceSelected == i) : choiceSelected == i;
                choiceSelT[i] = Mathf.MoveTowards(choiceSelT[i], lit ? 1f : 0f, dt * 9f);
                float t = choiceSelT[i];
                if (choicePaperBg[i] != null) choicePaperBg[i].color = new Color(1f, 0.995f, 0.975f, 0.97f * (1f - t) * choiceAlpha);
                if (choiceBrush[i] != null) choiceBrush[i].color = new Color(1f, 1f, 1f, t * choiceAlpha);
                if (choiceText[i] != null)
                {
                    var c = Color.Lerp(PrologueR2Ui.Ink, Color.white, t);
                    c.a = Mathf.Max(0.01f, choiceAlpha);
                    choiceText[i].color = c;
                }
                if (choiceRowRect[i] != null)
                    choiceRowRect[i].localScale = Vector3.one * Mathf.Lerp(0.94f, 1f, choiceAlpha) * Mathf.Lerp(1f, 1.03f, t * 0.5f);
            }
        }
        // 手掌柔光提示
        handHintAlpha = Mathf.MoveTowards(handHintAlpha, handHintTarget, dt * 2.4f);
        bool palmOn = CurrentCg == 2 && palmRaw != null && handHintAlpha > 0.001f && !Exiting;
        if (palmRaw != null && palmRaw.gameObject.activeSelf != palmOn) palmRaw.gameObject.SetActive(palmOn);
        if (palmOn)
        {
            float hover = Phase == StagePhase.Hand && PointInHand(Input.mousePosition) ? 1f : 0f;
            palmHover = Mathf.MoveTowards(palmHover, hover, dt * 5f);
            palmStrength = handHintAlpha;
            if (palmMat != null)
            {
                palmMat.SetFloat("_Strength", palmStrength);
                palmMat.SetFloat("_Hover", palmHover);
                palmMat.SetFloat("_PLTime", Time.unscaledTime);
            }
        }
        else
        {
            palmStrength = 0f;
            palmHover = 0f;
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
    public int DebugBlinkStage => blinkActive ? blinkStage : 0;
    public float DebugNextBlinkAt => nextBlinkAt;
    public float DebugBlinkStart => blinkStart;
    public float DebugFaceVisibleSince => faceVisibleSince;
    public int DebugMouthShape => mouthShape;
    public bool DebugTyping => (dialogue != null && dialogue.IsTyping) || (Phase == StagePhase.BlackCall && !LineFullyShown);
    public bool DebugPalmRaycast => palmRaw != null && palmRaw.raycastTarget;
    public bool DebugCloudActive => cloudRaw != null && cloudRaw.gameObject.activeSelf;
    public float DebugCloudProgress => cloudMat != null ? cloudMat.GetFloat("_Progress") : 0f;
    public bool DebugDialogueVisible => dialogue != null && dialogue.Active && dialogueAlpha > 0.05f;
    public string DebugNameLabel => dialogue != null ? dialogue.NameLabel : "";
    public bool DebugNextVisible => dialogue != null && dialogue.Active && dialogue.NextVisible && dialogue.NextAllowed && dialogue.NextAlpha > 0.5f;
    public float DebugPaperReveal => dialogue != null ? dialogue.Reveal : 0f;
    public float DebugWaveOffset => dialogue != null ? dialogue.WaveOffset : 0f;
    public float DebugNextOffset => dialogue != null ? dialogue.NextOffset : 0f;
    public float DebugDialogueFontSize => dialogue != null ? dialogue.BodyFontSize : 0f;
    public PrologueLineInfo DebugDialogueInfo => dialogue != null ? dialogue.DebugInfo : default(PrologueLineInfo);
    public float DebugPalmStrength => palmStrength;
    public bool DebugPalmVisible => palmRaw != null && palmRaw.gameObject.activeSelf;
    public float DebugHandHintAlpha => handHintAlpha;
    public RectTransform DebugSkipRect => skipView != null ? skipView.Root : null;
    public int DebugChoiceHover => choiceHover;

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
        TriggerBlink();
    }

    public void DebugSetBlinkInterval(float seconds)
    {
        DebugBlinkInterval = seconds;
    }

    public string DebugState()
    {
        return $"phase={Phase} cg={CurrentCg} line={CurrentLineId} full={LineFullyShown} branch={Branch} " +
               $"exiting={Exiting} skip={skipRequested} blink={BlinkCount} mouth={MouthSwitchCount} " +
               $"eyes={(eyeClosed != null && eyeClosed.gameObject.activeSelf ? 2 : eyeHalf != null && eyeHalf.gameObject.activeSelf ? 1 : 0)} " +
               $"mouthShape={mouthShape} plus={plusMode}";
    }
}
