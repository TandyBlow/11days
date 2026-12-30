// PrologueR2Ui.cs
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public static class PrologueR2Ui
{
    public static readonly Color Ink = new Color(25f / 255f, 46f / 255f, 86f / 255f, 1f);
    public static readonly Color SkipInk = new Color(0.10f, 0.17f, 0.33f, 1f);
    public const float RevealSeconds = 0.30f;

    public static TMP_FontAsset Serif
    {
        get
        {
            var f = WaterlineFonts.MenuFont;
            return f != null ? f : UiKit.Font;
        }
    }

    public static Texture2D Tex(string rel)
    {
        return Resources.Load<Texture2D>("Prologue/" + rel);
    }

    public static RectTransform Rect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    public static void TopLeft(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(w, h);
    }

    public static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    public static RawImage Raw(Transform parent, string name, Texture tex, Material mat = null)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
        go.transform.SetParent(parent, false);
        var raw = go.GetComponent<RawImage>();
        raw.raycastTarget = false;
        raw.uvRect = new Rect(0f, 0f, 1f, 1f);
        raw.texture = tex;
        raw.material = mat;
        raw.color = Color.white;
        return raw;
    }

    public static TextMeshProUGUI Text(Transform parent, string name, string text, float size, Color color,
        TextAlignmentOptions align = TextAlignmentOptions.Center)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var t = go.GetComponent<TextMeshProUGUI>();
        t.font = Serif;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.text = text;
        t.raycastTarget = false;
        t.enableWordWrapping = false;
        t.overflowMode = TextOverflowModes.Overflow;
        return t;
    }

    public static void SetLineStep(TextMeshProUGUI tmp, float stepPx)
    {
        if (tmp == null || tmp.font == null) return;
        string backup = tmp.text;
        tmp.text = "国\n国";
        tmp.lineSpacing = 0f;
        tmp.ForceMeshUpdate();
        float s0 = tmp.textInfo.lineCount >= 2
            ? tmp.textInfo.lineInfo[1].baseline - tmp.textInfo.lineInfo[0].baseline : 0f;
        tmp.lineSpacing = 50f;
        tmp.ForceMeshUpdate();
        float s50 = tmp.textInfo.lineCount >= 2
            ? tmp.textInfo.lineInfo[1].baseline - tmp.textInfo.lineInfo[0].baseline : 0f;
        float k = (s50 - s0) / 50f;
        tmp.lineSpacing = (k > 0.001f && s0 > 0.1f) ? Mathf.Clamp((stepPx - s0) / k, 0f, 200f) : 0f;
        tmp.text = backup;
        tmp.ForceMeshUpdate();
    }

    public static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);
}

// 共用跳过按钮：白纸云朵 + 深蓝“跳过” + 箭头
public class PrologueSkipView
{
    public RectTransform Root { get; private set; }
    private RawImage bg;
    private TextMeshProUGUI label;
    private float highlight;

    public static PrologueSkipView Create(RectTransform parent)
    {
        var v = new PrologueSkipView();
        var root = PrologueR2Ui.Rect("SkipButton", parent);
        root.anchorMin = root.anchorMax = new Vector2(1f, 1f);
        root.pivot = new Vector2(1f, 1f);
        root.anchoredPosition = new Vector2(-20f, -12f);
        root.sizeDelta = new Vector2(178f, 84f);
        v.Root = root;

        v.bg = PrologueR2Ui.Raw(root, "Paper", PrologueR2Ui.Tex("UI/White"), null);
        PrologueR2Ui.Stretch(v.bg.rectTransform);
        v.bg.color = new Color(1f, 1f, 1f, 0.94f);

        v.label = PrologueR2Ui.Text(root, "Label", "跳过", 30f, PrologueR2Ui.SkipInk, TextAlignmentOptions.Center);
        var lr = v.label.rectTransform;
        lr.anchorMin = lr.anchorMax = new Vector2(0.5f, 0.5f);
        lr.pivot = new Vector2(0.5f, 0.5f);
        lr.anchoredPosition = new Vector2(-18f, 0f);
        lr.sizeDelta = new Vector2(106f, 46f);
        v.label.characterSpacing = 3f;
        v.label.fontStyle = FontStyles.Normal;

        var chev = PrologueR2Ui.Raw(root, "Chevron", PrologueR2Ui.Tex("UI/Skip"), null);
        var cr = chev.rectTransform;
        cr.anchorMin = cr.anchorMax = new Vector2(0.5f, 0.5f);
        cr.pivot = new Vector2(0.5f, 0.5f);
        cr.anchoredPosition = new Vector2(44f, 1f);
        cr.sizeDelta = new Vector2(32f, 22f);
        root.gameObject.SetActive(false);
        return v;
    }

    public void SetVisible(bool visible)
    {
        if (Root.gameObject.activeSelf != visible) Root.gameObject.SetActive(visible);
        if (!visible) highlight = 0f;
    }

    public bool Contains(Vector2 screenPos, Camera cam)
    {
        return Root.gameObject.activeInHierarchy &&
               RectTransformUtility.RectangleContainsScreenPoint(Root, screenPos, cam);
    }

    public void UpdateVisual(float dt, bool hover)
    {
        highlight = Mathf.MoveTowards(highlight, hover ? 1f : 0f, dt * 8f);
        Root.localScale = Vector3.one * Mathf.Lerp(1f, 1.045f, highlight);
        if (bg != null) bg.color = new Color(1f, 1f, 1f, Mathf.Lerp(0.90f, 1f, highlight));
        if (label != null) label.color = Color.Lerp(PrologueR2Ui.SkipInk, new Color(0.06f, 0.11f, 0.24f, 1f), highlight);
    }
}

// R2 对话纸面视图：纸/波浪/名牌/月牙/正文/Next，正文先排后显，避免逐字回流
public class PrologueDialogueView
{
    public RectTransform Root { get; private set; }
    public RectTransform PaperRoot { get; private set; }
    public RectTransform PaperRawRect => paperRaw != null ? paperRaw.rectTransform : null;
    public PrologueData.DialogueLayout Layout { get; private set; }
    public float Reveal { get; private set; }
    public float Alpha { get; private set; }
    public float WaveOffset { get; private set; }
    public float NextOffset { get; private set; }
    public bool IsTyping { get; private set; }
    public bool PageComplete { get; private set; }
    public bool LineComplete { get; private set; }
    public bool NextVisible { get; private set; }
    public float NextAlpha => nextAlpha;
    public bool NextAllowed = true;
    public void Dispose()
    {
        if (paperMat != null) Object.Destroy(paperMat);
    }
    public string RawText { get; private set; }
    public string PageText => pageText;
    public float[] CharTimes => times;
    public float Elapsed => elapsed;
    public int Shown => shown;
    public int PageCount => pages.Count;
    public int PageIndex => pageIndex;
    public int FontSize => Mathf.RoundToInt(Layout.fontSize);
    public float BodyFontSize => bodyText != null ? bodyText.fontSize : 0f;
    public bool Active => Root != null && Root.gameObject.activeSelf;
    public string WrappedText => string.Join("\n", pages.ToArray());

    private RawImage paperRaw, waveRaw, nameRaw, crestRaw, nextRaw;
    private Material paperMat;
    private TextMeshProUGUI nameText, bodyText;
    private Vector2 waveBase, nextBase;
    private float targetAlpha;
    private float revealTarget;
    private int cg = -1;
    private string wrappedFull = "";
    private List<string> pages = new List<string>();
    private int pageIndex;
    private string pageText = "";
    private float[] times = new float[0];
    private float elapsed;
    private int shown;
    private float nextAlpha;
    private float canvasW = 1920f, canvasH = 1080f;

    private CanvasGroup group;
    private bool overlayHidden;

    public PrologueDialogueView(Transform parent, Camera worldCamForSkip)
    {
        Root = PrologueR2Ui.Rect("DialogueR2", parent);
        PrologueR2Ui.Stretch(Root);
        group = Root.gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;
        group.alpha = 0f;

        PaperRoot = PrologueR2Ui.Rect("PaperRoot", Root);
        PaperRoot.anchorMin = PaperRoot.anchorMax = new Vector2(0f, 1f);
        PaperRoot.pivot = new Vector2(0f, 1f);
        PaperRoot.localScale = Vector3.one * PrologueData.StageScale;
        PaperRoot.sizeDelta = new Vector2(1000f, 253f);

        var sh = Resources.Load<Shader>("Prologue/Shaders/ProloguePaper");
        paperMat = sh != null ? new Material(sh) { hideFlags = HideFlags.DontSave } : null;
        paperRaw = PrologueR2Ui.Raw(PaperRoot, "Paper", PrologueR2Ui.Tex("UI/Paper"), paperMat);
        paperRaw.rectTransform.anchorMin = paperRaw.rectTransform.anchorMax = new Vector2(0f, 1f);
        paperRaw.rectTransform.pivot = new Vector2(0f, 1f);
        paperRaw.rectTransform.anchoredPosition = Vector2.zero;
        paperRaw.rectTransform.sizeDelta = new Vector2(1000f, 253f);
        if (paperMat != null) paperMat.SetFloat("_Seed", 1.7f);

        waveRaw = PrologueR2Ui.Raw(PaperRoot, "Wave", PrologueR2Ui.Tex("UI/Wave"), null);
        nameRaw = PrologueR2Ui.Raw(PaperRoot, "NameBrush", PrologueR2Ui.Tex("UI/Name"), null);
        crestRaw = PrologueR2Ui.Raw(PaperRoot, "Crest", PrologueR2Ui.Tex("UI/Crest"), null);

        nameText = PrologueR2Ui.Text(PaperRoot, "Name", "???", 34f, Color.white, TextAlignmentOptions.Center);
        bodyText = PrologueR2Ui.Text(PaperRoot, "Body", "", 36f, PrologueR2Ui.Ink, TextAlignmentOptions.TopLeft);
        bodyText.enableWordWrapping = false;
        bodyText.overflowMode = TextOverflowModes.Overflow;
        bodyText.richText = false;
        bodyText.paragraphSpacing = 0f;

        nextRaw = PrologueR2Ui.Raw(PaperRoot, "Next", PrologueR2Ui.Tex("UI/Next"), null);
        nextRaw.color = new Color(1f, 1f, 1f, 0f);

        foreach (var rt in new[] { waveRaw.rectTransform, nameRaw.rectTransform, crestRaw.rectTransform, nextRaw.rectTransform,
                     nameText.rectTransform, bodyText.rectTransform })
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
        }
        Root.gameObject.SetActive(false);
    }

    public void SetName(string displayName)
    {
        if (nameText != null) nameText.text = string.IsNullOrEmpty(displayName) ? "???" : displayName;
    }

    public string NameLabel => nameText != null ? nameText.text : "";

    public void Place(int newCg, float width, float height)
    {
        canvasW = width;
        canvasH = height;
        bool changed = newCg != cg;
        cg = newCg;
        Layout = PrologueData.GetDialogueLayout(newCg);
        var L = Layout;
        float s = PrologueData.StageScale;
        float frameW = PrologueData.Width * s;
        float frameH = PrologueData.Height * s;
        float frameLeft = (width - frameW) * 0.5f;
        float frameTop = (height - frameH) * 0.5f;
        // 窄屏(4:3)时对话框不能跟随舞台左缘滑出画面
        float fit = Mathf.Min(1f, (width - 24f) / Mathf.Max(1f, L.paperW * s));
        float px = frameLeft + L.paperX * s;
        float py = frameTop + L.paperY * s;
        float maxLeft = Mathf.Max(12f, width - L.paperW * s * fit - 12f);
        px = Mathf.Clamp(px, 12f, maxLeft);
        py = Mathf.Max(8f, py);
        float ls = (L.scale > 0.01f ? L.scale : 1f) * fit;
        PaperRoot.anchoredPosition = new Vector2(px, -py);
        PaperRoot.sizeDelta = new Vector2(L.paperW, L.paperH);
        PaperRoot.localScale = Vector3.one * (s * ls);
        if (paperRaw != null) paperRaw.rectTransform.sizeDelta = new Vector2(L.paperW, L.paperH);

        float ox = L.paperX, oy = L.paperY;
        PrologueR2Ui.TopLeft(waveRaw.rectTransform, L.waveX - ox, L.waveY - oy, L.waveW, L.waveH);
        waveBase = waveRaw.rectTransform.anchoredPosition;
        PrologueR2Ui.TopLeft(nameRaw.rectTransform, L.nameX - ox, L.nameY - oy, L.nameW, L.nameH);
        PrologueR2Ui.TopLeft(crestRaw.rectTransform, L.crestX - ox, L.crestY - oy, L.crestW, L.crestH);
        float nameLeft = L.crestX - ox + L.crestW + 12f;
        float nameCy = L.nameY - oy + L.nameH * 0.42f;
        PrologueR2Ui.TopLeft(nameText.rectTransform, nameLeft, nameCy - 28f, 220f, 56f);
        nameText.alignment = TextAlignmentOptions.Left;
        nameText.fontSize = L.nameFontSize;
        nameText.fontStyle = FontStyles.Bold;
        nameText.characterSpacing = 6f;
        bodyText.font = PrologueR2Ui.Serif;
        bodyText.fontSize = L.fontSize;
        PrologueR2Ui.TopLeft(bodyText.rectTransform, L.textX - ox, L.textY - oy, L.textMaxWidth + 20f, L.textH);
        PrologueR2Ui.SetLineStep(bodyText, L.lineStep);
        PrologueR2Ui.TopLeft(nextRaw.rectTransform, L.nextX - ox, L.nextY - oy, L.nextW, L.nextH);
        nextBase = nextRaw.rectTransform.anchoredPosition;
        if (changed)
        {
            pageText = "";
            bodyText.text = "";
        }
    }

    public void SetCanvasSize(float width, float height)
    {
        if (cg >= 1 && (Mathf.Abs(width - canvasW) > 0.5f || Mathf.Abs(height - canvasH) > 0.5f))
            Place(cg, width, height);
        else { canvasW = width; canvasH = height; }
    }

    public float MeasureWidth(string s)
    {
        bodyText.text = s;
        bodyText.ForceMeshUpdate();
        return bodyText.preferredWidth;
    }

    public void SetOverlayHidden(bool hidden)
    {
        overlayHidden = hidden;
        if (Root == null) return;
        if (hidden) { if (Root.gameObject.activeSelf) Root.gameObject.SetActive(false); }
        else if (!Root.gameObject.activeSelf && Alpha > 0.001f && targetAlpha > 0f) Root.gameObject.SetActive(true);
    }

    public void Show(int newCg, string rawText, bool freshReveal)
    {
        if (!Root.gameObject.activeSelf) Root.gameObject.SetActive(true);
        if (newCg != cg || Layout.paperW <= 0f) Place(newCg, canvasW, canvasH);
        RawText = rawText ?? "";
        wrappedFull = PrologueData.WrapAndPaginate(RawText, Layout, MeasureWidth, out pages);
        pageIndex = 0;
        if (freshReveal)
        {
            Reveal = 0f;
            Alpha = 0f;
            revealTarget = 1f;
        }
        else
        {
            Reveal = 1f;
            revealTarget = 1f;
            Alpha = Mathf.Max(Alpha, 0.85f);
        }
        targetAlpha = 1f;
        group.alpha = Alpha;
        StartPage();
    }

    private void StartPage()
    {
        pageText = pageIndex < pages.Count ? pages[pageIndex] : "";
        bodyText.text = pageText;
        bodyText.maxVisibleCharacters = 0;
        bodyText.ForceMeshUpdate();
        times = PrologueData.BuildCharTimes(pageText, 0.055f, 0.12f);
        elapsed = 0f;
        shown = 0;
        IsTyping = pageText.Length > 0;
        PageComplete = !IsTyping;
        LineComplete = PageComplete && pageIndex >= pages.Count - 1;
        NextVisible = LineComplete;
        if (PageComplete) bodyText.maxVisibleCharacters = pageText.Length;
    }

    public void FinishTyping()
    {
        if (!IsTyping) return;
        elapsed = 1e6f;
        shown = pageText.Length;
        bodyText.maxVisibleCharacters = pageText.Length;
        IsTyping = false;
        PageComplete = true;
        LineComplete = pageIndex >= pages.Count - 1;
        NextVisible = LineComplete;
    }

    // 完成当前页后调用：还有下一页返回 false 并开始下一页
    public bool Advance()
    {
        if (IsTyping) { FinishTyping(); return false; }
        if (pageIndex < pages.Count - 1)
        {
            pageIndex++;
            StartPage();
            return false;
        }
        return true;
    }

    public void Hide(bool immediate)
    {
        targetAlpha = 0f;
        NextVisible = false;
        if (immediate)
        {
            Alpha = 0f;
            if (group != null) group.alpha = 0f;
            if (Root.gameObject.activeSelf) Root.gameObject.SetActive(false);
        }
    }

    public void Tick(float dt, float time)
    {
        if (Root == null) return;
        if (!Root.gameObject.activeSelf && !overlayHidden) return;
        Alpha = Mathf.MoveTowards(Alpha, targetAlpha, dt * (targetAlpha > Alpha ? 6.5f : 9f));
        if (group != null) group.alpha = Alpha;
        if (targetAlpha <= 0f && Alpha <= 0.001f)
        {
            Root.gameObject.SetActive(false);
            return;
        }
        if (revealTarget > 0f && Reveal < 1f)
        {
            Reveal = Mathf.MoveTowards(Reveal, 1f, dt / PrologueR2Ui.RevealSeconds);
            if (paperMat != null) paperMat.SetFloat("_Reveal", Reveal);
        }
        // 波浪独立缓动 1–3px，正文保持不动
        WaveOffset = Mathf.Sin(time * 1.05f) * 1.55f + Mathf.Sin(time * 0.61f + 1.3f) * 0.55f;
        if (waveRaw != null) waveRaw.rectTransform.anchoredPosition = waveBase + new Vector2(0f, WaveOffset);
        if (IsTyping)
        {
            elapsed += dt;
            int vis = 0;
            while (vis < times.Length && elapsed >= times[vis]) vis++;
            if (vis != shown)
            {
                shown = vis;
                bodyText.maxVisibleCharacters = shown;
            }
            if (shown >= pageText.Length)
            {
                IsTyping = false;
                PageComplete = true;
                LineComplete = pageIndex >= pages.Count - 1;
                NextVisible = LineComplete;
            }
        }
        nextAlpha = Mathf.MoveTowards(nextAlpha, NextVisible && NextAllowed ? 1f : 0f, dt * 5f);
        NextOffset = Mathf.Sin(time * 2.05f) * 2.2f;
        if (nextRaw != null)
        {
            nextRaw.color = new Color(1f, 1f, 1f, nextAlpha);
            nextRaw.rectTransform.anchoredPosition = nextBase + new Vector2(0f, NextOffset);
        }
        if (overlayHidden && Root.gameObject.activeSelf) Root.gameObject.SetActive(false);
    }

    public PrologueLineInfo DebugInfo => new PrologueLineInfo
    {
        visible = Root.gameObject.activeSelf && Alpha > 0.05f,
        pageText = pageText,
        wrapped = wrappedFull,
        pages = pages.Count,
        nextVisible = NextVisible,
        reveal = Reveal,
        waveOffset = WaveOffset,
    };

    public TMP_Text DebugBodyText => bodyText;
    public void SetRevealImmediate()
    {
        Reveal = 1f;
        if (paperMat != null) paperMat.SetFloat("_Reveal", 1f);
    }
}

public struct PrologueLineInfo
{
    public bool visible;
    public string pageText;
    public string wrapped;
    public int pages;
    public bool nextVisible;
    public float reveal;
    public float waveOffset;
}

// 教学立绘：新 Idle / Board 按脸宽与眼睛中点对齐，统一被屏幕底边裁切
public class PrologueOnboardingRig
{
    public const float Scale = PrologueDockLayout.BaseScale;
    public const float EyeIdleX = 513f, EyeIdleY = 210f;
    public const float EyeBoardX = 516f, EyeBoardY = 566f;
    public const float EyeScreenY = 479f;
    public const float DockMargin = PrologueDockLayout.DockMargin, DockGap = PrologueDockLayout.DockGap;
    public const float DockDur = PrologueDockLayout.DockDur;

    private const float ImgW = PrologueDockLayout.ImgW, ImgH = PrologueDockLayout.ImgH;
    private const float BaseLineX = PrologueDockLayout.BaseLineX, BaseLineY = PrologueDockLayout.BaseLineY,
        BaseLineW = PrologueDockLayout.BaseLineW, BaseLineStep = PrologueDockLayout.BaseLineStep, BaseFont = PrologueDockLayout.BaseFont;
    private const float SignLeft = PrologueDockLayout.SignLeft, SignRight = PrologueDockLayout.SignRight,
        SignTop = PrologueDockLayout.SignTop, SignBottom = PrologueDockLayout.SignBottom;

    public RectTransform CanvasRoot { get; private set; }
    public RectTransform IdleRoot { get; private set; }
    public RectTransform BoardRoot { get; private set; }
    public TextMeshProUGUI BoardLine1 { get; private set; }
    public TextMeshProUGUI BoardLine2 { get; private set; }
    public bool Visible { get; private set; }
    public bool ShowingBoard { get; private set; }
    public bool Retracted => retractT > 0.5f;
    public float RetractT => retractT;
    public float CanvasWidth => cw;
    public float DockT => dockT;
    public bool DockActive => dockActive;
    public bool DockPlanned => dockPlanned;
    public Rect BoardRectTopDown
    {
        get
        {
            float k = dockT * dockT * (3f - 2f * dockT);
            return new Rect(Mathf.Lerp(bLeft, dLeft, k), Mathf.Lerp(bTop, dTop, k),
                Mathf.Lerp(bW, dW, k), Mathf.Lerp(bH, dH, k));
        }
    }

    private Canvas canvas;
    private CanvasGroup idleGroup, boardGroup;
    private float cw = 1920f, ch = 1080f;
    private float retractT;
    private float retractTarget;
    private float idleAlpha, idleTarget;
    private float boardAlpha, boardTarget;
    private bool dockActive;
    private bool overlayHidden;
    private bool dockPlanned;
    private bool dockObstaclesValid;
    private float dockT;
    private int dockKey = int.MinValue;
    private float dockMarginPx = DockMargin, dockGapPx = DockGap;
    private readonly List<Rect> dockObs = new List<Rect>();
    private float bLeft, bTop, bW, bH, bFont;
    private readonly Rect[] bText = new Rect[2];
    private float dLeft, dTop, dW, dH, dFont;
    private readonly Rect[] dText = new Rect[2];

    public static PrologueOnboardingRig Create()
    {
        var rig = new PrologueOnboardingRig();
        var go = new GameObject("PrologueOnboardingCanvas", typeof(RectTransform));
        Object.DontDestroyOnLoad(go);
        rig.canvas = go.AddComponent<Canvas>();
        rig.canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        rig.canvas.sortingOrder = 4900;
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 1f;
        rig.CanvasRoot = (RectTransform)go.transform;
        rig.CanvasRoot.anchorMin = Vector2.zero;
        rig.CanvasRoot.anchorMax = Vector2.one;
        rig.CanvasRoot.offsetMin = Vector2.zero;
        rig.CanvasRoot.offsetMax = Vector2.zero;

        rig.IdleRoot = PrologueR2Ui.Rect("KiraIdle", rig.CanvasRoot);
        rig.idleGroup = rig.IdleRoot.gameObject.AddComponent<CanvasGroup>();
        rig.idleGroup.blocksRaycasts = false;
        rig.idleGroup.interactable = false;
        rig.idleGroup.alpha = 0f;
        var idleRaw = PrologueR2Ui.Raw(rig.IdleRoot, "Art", PrologueR2Ui.Tex("Kira/Idle"), null);
        PrologueR2Ui.Stretch(idleRaw.rectTransform);

        rig.BoardRoot = PrologueR2Ui.Rect("KiraBoard", rig.CanvasRoot);
        rig.boardGroup = rig.BoardRoot.gameObject.AddComponent<CanvasGroup>();
        rig.boardGroup.blocksRaycasts = false;
        rig.boardGroup.interactable = false;
        rig.boardGroup.alpha = 0f;
        var boardRaw = PrologueR2Ui.Raw(rig.BoardRoot, "Art", PrologueR2Ui.Tex("Kira/Board"), null);
        PrologueR2Ui.Stretch(boardRaw.rectTransform);

        var bt = PrologueR2Ui.Text(rig.BoardRoot, "BoardText", "", 32f, PrologueR2Ui.Ink, TextAlignmentOptions.Center);
        bt.enableWordWrapping = false;
        bt.richText = false;
        var line1 = PrologueR2Ui.Text(rig.BoardRoot, "BoardLine1", "", 32f, PrologueR2Ui.Ink, TextAlignmentOptions.Center);
        var line2 = PrologueR2Ui.Text(rig.BoardRoot, "BoardLine2", "", 32f, PrologueR2Ui.Ink, TextAlignmentOptions.Center);
        Object.Destroy(bt.gameObject);
        rig.BoardLine1 = line1;
        rig.BoardLine2 = line2;
        foreach (var t in new[] { line1, line2 })
        {
            t.characterSpacing = 2f;
            t.fontStyle = FontStyles.Normal;
        }
        rig.IdleRoot.gameObject.SetActive(false);
        rig.BoardRoot.gameObject.SetActive(false);
        return rig;
    }

    public void Destroy()
    {
        if (CanvasRoot != null) Object.Destroy(CanvasRoot.gameObject);
    }

    public void Layout(float width, float height)
    {
        cw = width;
        ch = height;
        float s = Scale;
        float eyeX = Mathf.Max(cw - 495f, 1090f);
        float imgW = ImgW * s, imgH = ImgH * s;
        float idleLeft = eyeX - EyeIdleX * s;
        float idleTop = EyeScreenY - EyeIdleY * s;
        PrologueR2Ui.TopLeft(IdleRoot, idleLeft, idleTop, imgW, imgH);

        bLeft = eyeX - EyeBoardX * s;
        bTop = EyeScreenY - EyeBoardY * s;
        bW = imgW;
        bH = imgH;
        bFont = BaseFont * s;
        for (int i = 0; i < 2; i++)
            bText[i] = new Rect(BaseLineX * s, (BaseLineY + i * BaseLineStep) * s, BaseLineW * s, BaseLineStep * s);
        dockKey = int.MinValue;
        if (dockActive && dockObstaclesValid) ComputeDock();
        else ResetDockToBase();
        ApplyBoard(dockT * dockT * (3f - 2f * dockT));
    }

    private void ResetDockToBase()
    {
        dLeft = bLeft; dTop = bTop; dW = bW; dH = bH; dFont = bFont;
        dText[0] = bText[0];
        dText[1] = bText[1];
        dockPlanned = false;
        dockKey = int.MinValue;
    }

    private void ComputeDock()
    {
        Rect dock;
        if (!PrologueDockLayout.PlanDockRect(cw, ch, dockObs, dockMarginPx, dockGapPx, out dock))
        {
            ResetDockToBase();
            return;
        }
        dLeft = dock.x; dTop = dock.y; dW = dock.width; dH = dock.height;
        ComputeDockText();
        dockPlanned = true;
    }

    private void ComputeDockText()
    {
        float maxPerPx = 0f;
        for (int i = 0; i < 2; i++)
        {
            var t = i == 0 ? BoardLine1 : BoardLine2;
            if (t == null || string.IsNullOrEmpty(t.text)) continue;
            float oldSize = t.fontSize;
            t.fontSize = 100f;
            float wPerPx = t.GetPreferredValues(t.text, 0f, 0f).x / 100f;
            t.fontSize = oldSize;
            maxPerPx = Mathf.Max(maxPerPx, wPerPx);
        }
        PrologueDockLayout.PlanDockText(dW, dH, maxPerPx, out dFont, out dText[0], out dText[1]);
    }

    private void ApplyBoard(float dk)
    {
        float left = Mathf.Lerp(bLeft, dLeft, dk);
        float top = Mathf.Lerp(bTop, dTop, dk);
        float w = Mathf.Lerp(bW, dW, dk);
        float h = Mathf.Lerp(bH, dH, dk);
        float font = Mathf.Lerp(bFont, dFont, dk);
        PrologueR2Ui.TopLeft(BoardRoot, left, top, w, h);
        for (int i = 0; i < 2; i++)
        {
            var t = i == 0 ? BoardLine1 : BoardLine2;
            if (t == null) continue;
            Rect r = PrologueDockLayout.LerpRect(bText[i], dText[i], dk);
            PrologueR2Ui.TopLeft(t.rectTransform, r.x, r.y, r.width, r.height);
            t.fontSize = font;
        }
    }

    private bool ScreenToLocalTopDown(Vector2 screen, out Vector2 topDown)
    {
        topDown = Vector2.zero;
        if (CanvasRoot == null) return false;
        Vector2 local;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(CanvasRoot, screen, null, out local)) return false;
        Rect r = CanvasRoot.rect;
        topDown = new Vector2(local.x - r.xMin, r.yMax - local.y);
        return true;
    }

    // obstacles 为屏幕坐标（左下原点），margin/gap 为画布单位
    public bool SetDockObstaclesScreen(IList<Rect> obstaclesScreen, float margin, float gap)
    {
        dockActive = true;
        dockMarginPx = margin;
        dockGapPx = gap;
        var local = new List<Rect>();
        if (obstaclesScreen != null)
        {
            for (int i = 0; i < obstaclesScreen.Count; i++)
            {
                Rect sr = obstaclesScreen[i];
                Vector2 a, b;
                if (!ScreenToLocalTopDown(new Vector2(sr.xMin, sr.yMax), out a)) continue;
                if (!ScreenToLocalTopDown(new Vector2(sr.xMax, sr.yMin), out b)) continue;
                local.Add(Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y)));
            }
        }
        int key = local.Count;
        for (int i = 0; i < local.Count; i++)
        {
            Rect r = local[i];
            key = key * 31 + Mathf.RoundToInt(r.xMin) * 7 + Mathf.RoundToInt(r.yMin) * 13
                + Mathf.RoundToInt(r.xMax) * 17 + Mathf.RoundToInt(r.yMax) * 19;
        }
        if (key == dockKey && dockPlanned) return true;
        dockKey = key;
        dockObs.Clear();
        dockObs.AddRange(local);
        dockObstaclesValid = dockObs.Count > 0;
        if (dockObstaclesValid) ComputeDock();
        else ResetDockToBase();
        return dockPlanned;
    }

    public void ClearDock()
    {
        dockActive = false;
        dockObstaclesValid = false;
        dockObs.Clear();
        dockKey = int.MinValue;
    }

    // 牌面白纸区域的屏幕矩形
    public Rect SignCardScreenRect()
    {
        Vector3[] c = new Vector3[4];
        BoardRoot.GetWorldCorners(c);
        Vector2 mn = new Vector2(float.MaxValue, float.MaxValue), mx = new Vector2(float.MinValue, float.MinValue);
        for (int i = 0; i < 4; i++)
        {
            Vector2 sp = RectTransformUtility.WorldToScreenPoint(null, c[i]);
            mn = Vector2.Min(mn, sp); mx = Vector2.Max(mx, sp);
        }
        Rect s = Rect.MinMaxRect(mn.x, mn.y, mx.x, mx.y);
        return Rect.MinMaxRect(s.xMin + SignLeft / ImgW * s.width, s.yMin + (1f - SignBottom / ImgH) * s.height,
            s.xMin + SignRight / ImgW * s.width, s.yMin + (1f - SignTop / ImgH) * s.height);
    }

    // 文字在立绘内的归一化矩形（左上原点）
    public Vector4 BoardLineNormRect(int i)
    {
        var t = i == 0 ? BoardLine1 : BoardLine2;
        if (t == null) return Vector4.zero;
        RectTransform pr = t.rectTransform;
        float w = Mathf.Max(1f, BoardRoot.rect.width), h = Mathf.Max(1f, BoardRoot.rect.height);
        return new Vector4(pr.anchoredPosition.x / w, -pr.anchoredPosition.y / h, pr.sizeDelta.x / w, pr.sizeDelta.y / h);
    }

    public bool BoardLineFits(int i)
    {
        var t = i == 0 ? BoardLine1 : BoardLine2;
        if (t == null || string.IsNullOrEmpty(t.text)) return true;
        float need = t.GetPreferredValues(t.text, 0f, 0f).x;
        return need <= t.rectTransform.rect.width + 0.5f;
    }

    // 暂停/设置/0× 时隐藏立绘与举牌，显隐状态照常推进，恢复后按当前状态重显
    public void SetOverlayHidden(bool hidden)
    {
        overlayHidden = hidden;
        if (hidden)
        {
            if (IdleRoot.gameObject.activeSelf) IdleRoot.gameObject.SetActive(false);
            if (BoardRoot.gameObject.activeSelf) BoardRoot.gameObject.SetActive(false);
        }
        else
        {
            if ((ShowingBoard || boardTarget > 0f) && !BoardRoot.gameObject.activeSelf) BoardRoot.gameObject.SetActive(true);
            if ((Visible || idleTarget > 0f) && !IdleRoot.gameObject.activeSelf) IdleRoot.gameObject.SetActive(true);
        }
    }

    public void SetIdle(bool visible, bool instant = false)
    {
        Visible = visible;
        idleTarget = visible && !ShowingBoard ? 1f : 0f;
        if (visible) { if (!overlayHidden) IdleRoot.gameObject.SetActive(true); if (instant) { idleAlpha = idleTarget; idleGroup.alpha = idleAlpha; } }
        if (!visible) { idleTarget = 0f; }
    }

    public void SetBoard(bool visible, bool instant = false)
    {
        ShowingBoard = visible;
        Visible = Visible || visible;
        boardTarget = visible ? 1f : 0f;
        if (visible)
        {
            if (!overlayHidden) BoardRoot.gameObject.SetActive(true);
            if (instant) { boardAlpha = 1f; boardGroup.alpha = 1f; }
            idleTarget = 0f;
        }
        if (!visible) idleTarget = 0f;
    }

    public void HideAll(bool instant = true)
    {
        Visible = false;
        ShowingBoard = false;
        idleTarget = 0f;
        boardTarget = 0f;
        if (instant)
        {
            idleAlpha = 0f; boardAlpha = 0f;
            idleGroup.alpha = 0f; boardGroup.alpha = 0f;
            IdleRoot.gameObject.SetActive(false);
            BoardRoot.gameObject.SetActive(false);
            dockT = 0f;
            dockActive = false;
            dockPlanned = false;
            dockObstaclesValid = false;
            dockObs.Clear();
            dockKey = int.MinValue;
        }
    }

    public void SetBoardLines(string l1, string l2)
    {
        if (BoardLine1 != null) BoardLine1.text = l1 ?? "";
        if (BoardLine2 != null) BoardLine2.text = l2 ?? "";
        if (dockActive && dockObstaclesValid)
        {
            dockKey = int.MinValue;
            ComputeDock();
        }
    }

    public void SetRetract(bool retract)
    {
        retractTarget = retract ? 1f : 0f;
    }

    public void Tick(float dt, float time)
    {
        if (CanvasRoot == null) return;
        float w = canvas.pixelRect.width / Mathf.Max(0.001f, canvas.scaleFactor);
        float h = canvas.pixelRect.height / Mathf.Max(0.001f, canvas.scaleFactor);
        if (Mathf.Abs(w - cw) > 1f || Mathf.Abs(h - ch) > 1f) Layout(w, h);

        idleAlpha = Mathf.MoveTowards(idleAlpha, idleTarget, dt * 5f);
        boardAlpha = Mathf.MoveTowards(boardAlpha, boardTarget, dt * 5f);
        retractT = Mathf.MoveTowards(retractT, retractTarget, dt * 4f);
        float rt = retractT * retractT * (3f - 2f * retractT);
        if (ShowingBoard && boardTarget > 0f)
            dockT = Mathf.MoveTowards(dockT, dockActive && dockPlanned ? 1f : 0f, dt / DockDur);
        float dk = dockT * dockT * (3f - 2f * dockT);
        ApplyBoard(dk);
        if (idleGroup != null) idleGroup.alpha = idleAlpha;
        if (boardGroup != null) boardGroup.alpha = boardAlpha * (1f - 0.92f * rt);
        if (!ShowingBoard && boardTarget <= 0f && boardAlpha <= 0.001f && BoardRoot.gameObject.activeSelf)
            BoardRoot.gameObject.SetActive(false);
        if (!Visible && idleTarget <= 0f && idleAlpha <= 0.001f && IdleRoot.gameObject.activeSelf)
            IdleRoot.gameObject.SetActive(false);
        if (overlayHidden)
        {
            if (IdleRoot.gameObject.activeSelf) IdleRoot.gameObject.SetActive(false);
            if (BoardRoot.gameObject.activeSelf) BoardRoot.gameObject.SetActive(false);
        }
        BoardRoot.anchoredPosition += new Vector2(0f, -230f * rt);
    }
}
