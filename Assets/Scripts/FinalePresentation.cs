// FinalePresentation.cs
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>第十日的演出层：红色暗角、标题、字幕、结局画面。</summary>
public class FinalePresentation : MonoBehaviour
{
    private Canvas canvas;
    private Image vignette;
    private Image worldTint;
    private TextMeshProUGUI title;
    private TextMeshProUGUI subtitle;
    private TextMeshProUGUI waveTitle;
    private TextMeshProUGUI waveSub;
    private TextMeshProUGUI kiraTag;
    private RectTransform finaleKiraRoot;
    private CanvasGroup finaleKiraGroup;
    private Image finaleKiraSign;
    private bool reversalShown;
    private bool closeUpActive;
    private Coroutine closeUpRoutine;
    private GameObject reversalRoot;
    private Coroutine reversalRoutine;
    private CanvasGroup reversalGroup;
    private RawImage reversalBackdrop;
    private Image reversalKira;
    private CanvasGroup reversalKiraGroup;
    private Image reversalSignMarks;
    private CanvasGroup reversalSignGroup;
    private Image reversalShadow;
    private RawImage reversalFace;
    private Image reversalGlow;
    private readonly List<Image> reversalEmbers = new List<Image>();
    private KiraLineEvent lastKiraLine;
    private static readonly Vector2 FinaleKiraPosition = new Vector2(60f, -40f);
    private const float FinaleKiraScale = 0.55f;
    // 立绘 pivot 居中，锚点要补偿半宽
    private static Vector2 FinaleKiraPivotPosition =>
        new Vector2(FinaleKiraPosition.x + 649f * FinaleKiraScale * 0.5f, FinaleKiraPosition.y);
    private Image subtitleBacking;
    private Image waveTitleBacking;
    private Image waveSubBacking;
    private Image kiraTagBacking;
    private float subtitleBackingOpacity;
    private float waveTitleBackingOpacity;
    private float waveSubBackingOpacity;
    private float kiraTagBackingOpacity;
    private Coroutine waveRoutine;
    private Coroutine nextWaveHintRoutine;
    private RectTransform battleChipRoot;
    private TextMeshProUGUI battleChip;
    private int lastAliveBuildings = -1;
    private int lossPulses;
    private Coroutine chipPulseRoutine;
    private GameObject endingRoot;
    private RawImage endingBackground;
    private RawImage endingBefore;
    private Image endingBarTop;
    private Image endingBarBottom;
    private Image endingGradient;
    private RawImage endingHaze;
    private Image endingLanternA;
    private Image endingLanternB;
    private Image endingSunGlow;
    private bool endingFullScene;
    private bool endingAtmosphere;
    private float endingLanternBase;
    private float endingSunBase;
    private RenderTexture endingCapture;
    private Image endingKira;
    private Image endingKiraReflection;
    private CanvasGroup endingKiraGroup;
    private KiraExpression endingKiraExpression;
    private KiraMouth endingKiraMouth;
    private TextMeshProUGUI endingKiraName;
    private Image endingGlow;
    private Image endingGroundShadow;
    private Image endingStoryBacking;
    private Image endingTitleShade;
    private TextMeshProUGUI endingKicker;
    private TextMeshProUGUI endingTitle;
    private Image endingDivider;
    private TextMeshProUGUI endingBody;
    private TextMeshProUGUI endingKiraLine;
    private TextMeshProUGUI endingStatsTitle;
    private Image endingRecapBg;
    private TextMeshProUGUI endingRecapLabel;
    private TextMeshProUGUI endingRecap;
    private TextMeshProUGUI endingStats;
    private TextMeshProUGUI endingStats2;
    private TextMeshProUGUI endingMemoryLabel;
    private float endingZoom = 1f;
    private float endingKiraScale = 0.56f;
    private float endingReflectionAlpha;
    private Vector2 endingKiraPos = new Vector2(-780f, -20f);
    private Vector2 endingKiraNamePos = new Vector2(-780f, -352f);
    private readonly List<Image> endingMotes = new List<Image>();
    private readonly List<Image> embers = new List<Image>();
    private float endingMoteRise = 1f;
    private float endingGlowBaseAlpha;
    private bool returnClicked;
    private bool halfMonstersLine;
    private bool halfBuildingsLine;
    private float nextBattleLineTime;
    private float subtitleTimer;
    private Coroutine subtitleRoutine;
    private bool calmWorld;

    public static FinalePresentation Create()
    {
        var go = new GameObject("[FinalePresentation]");
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 60;
        go.AddComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        go.AddComponent<GraphicRaycaster>();
        return go.AddComponent<FinalePresentation>();
    }

    private void Awake()
    {
        canvas = GetComponent<Canvas>();
        BuildVignette();
        BuildWorldTint();
        BuildEmbers();
        BuildTitle();
        BuildWaveBanner();
        BuildBattleChip();
        BuildFinaleKira();
        BuildEnding();
        BuildReversalCutIn();
    }

    private void BuildWorldTint()
    {
        var rt = UiKit.CreateRect("WorldTint", transform);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        Sprite gradient = MenuSpriteFactory.CreateVerticalGradient(256, 0.95f, 0.14f);
        worldTint = UiKit.AddImage(rt, gradient, new Color(1f, 0.63f, 0.24f, 0f));
        worldTint.type = Image.Type.Simple;
        worldTint.raycastTarget = false;
    }

    public Color WorldTintColor => worldTint != null ? worldTint.color : Color.clear;

    // 漂浮余烬：让灾难空气有粒子，而不是只靠全屏红罩
    private void BuildEmbers()
    {
        for (int i = 0; i < 22; i++)
        {
            var rt = UiKit.CreateRect("Ember" + i, transform);
            rt.sizeDelta = Vector2.one * Random.Range(3f, 8f);
            rt.anchoredPosition = new Vector2(Random.Range(-940f, 940f), Random.Range(-520f, 520f));
            var img = UiKit.AddImage(rt, UiKit.DotSprite,
                new Color(1f, 0.55f, 0.2f, Random.Range(0.06f, 0.18f)));
            img.raycastTarget = false;
            embers.Add(img);
        }
    }

    private void BuildVignette()
    {
        var rt = UiKit.CreateRect("Vignette", transform);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        var tex = new Texture2D(256, 256, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[256 * 256];
        for (int y = 0; y < 256; y++)
        {
            for (int x = 0; x < 256; x++)
            {
                float dx = (x + 0.5f) / 256f * 2f - 1f;
                float dy = (y + 0.5f) / 256f * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx * 0.75f + dy * dy) / 1.35f;
                float a = Mathf.SmoothStep(0.30f, 1f, d) * 0.50f;
                px[y * 256 + x] = new Color(0.12f, 0.08f, 0.10f, a);
            }
        }
        tex.SetPixels32(px);
        tex.Apply(false, false);
        var sprite = Sprite.Create(tex, new Rect(0, 0, 256, 256), new Vector2(0.5f, 0.5f), 100f);
        vignette = UiKit.AddImage(rt, sprite, Color.white, false);
        vignette.type = Image.Type.Simple;
        vignette.color = new Color(1f, 1f, 1f, 0f);
    }

    private void BuildTitle()
    {
        title = UiKit.CreateText(transform, "DayTitle", "第 十 日", 88f, new Vector2(0f, 190f),
            new Vector2(800f, 120f), new Color(0.97f, 0.9f, 0.8f));
        title.enableWordWrapping = false;
        title.alpha = 0f;

        // 字幕右移并收窄，给左侧战场立绘让位
        subtitleBackingOpacity = 0.42f;
        subtitleBacking = BuildBacking("SubtitleBacking", new Vector2(140f, -420f),
            new Vector2(1040f, 110f), subtitleBackingOpacity);
        subtitle = UiKit.CreateText(transform, "Subtitle", "", 36f, new Vector2(140f, -420f),
            new Vector2(1000f, 100f), new Color(0.98f, 0.95f, 0.9f));
        subtitle.alpha = 0f;
        ApplyOutline(subtitle);

        kiraTagBackingOpacity = 0.5f;
        kiraTagBacking = BuildBacking("KiraTagBacking", new Vector2(140f, -350f),
            new Vector2(120f, 40f), kiraTagBackingOpacity);
        kiraTag = UiKit.CreateText(transform, "KiraTag", "琪拉", 24f, new Vector2(140f, -350f),
            new Vector2(110f, 32f), new Color(0.98f, 0.9f, 0.8f));
        kiraTag.alpha = 0f;
    }

    private void BuildWaveBanner()
    {
        waveTitleBackingOpacity = 0.4f;
        waveTitleBacking = BuildBacking("WaveTitleBacking", new Vector2(0f, 360f),
            new Vector2(460f, 100f), waveTitleBackingOpacity);
        waveTitle = UiKit.CreateText(transform, "WaveTitle", "", 70f, new Vector2(0f, 360f),
            new Vector2(900f, 96f), new Color(1f, 0.86f, 0.76f));
        waveTitle.enableWordWrapping = false;
        waveTitle.alpha = 0f;
        ApplyOutline(waveTitle);

        waveSubBackingOpacity = 0.45f;
        waveSubBacking = BuildBacking("WaveSubBacking", new Vector2(0f, 300f),
            new Vector2(360f, 52f), waveSubBackingOpacity);
        waveSub = UiKit.CreateText(transform, "WaveSub", "", 30f, new Vector2(0f, 300f),
            new Vector2(700f, 40f), new Color(0.97f, 0.82f, 0.72f));
        waveSub.alpha = 0f;
        ApplyOutline(waveSub);
    }

    private void BuildBattleChip()
    {
        battleChipRoot = UiKit.CreateRect("BattleChip", transform);
        battleChipRoot.anchoredPosition = new Vector2(0f, 452f);
        battleChipRoot.sizeDelta = new Vector2(680f, 46f);
        var backing = UiKit.AddImage(battleChipRoot, UiKit.PanelSprite, new Color(0.05f, 0.025f, 0.02f, 0.45f));
        backing.raycastTarget = false;

        battleChip = UiKit.CreateText(battleChipRoot, "BattleChipText", "", 24f, Vector2.zero,
            new Vector2(660f, 40f), new Color(0.98f, 0.92f, 0.84f));
        battleChip.enableWordWrapping = false;
        battleChip.alpha = 1f;
        battleChipRoot.gameObject.SetActive(false);
    }

    public TextMeshProUGUI BattleChipText => battleChip;
    public bool BattleChipVisible => battleChipRoot != null && battleChipRoot.gameObject.activeSelf;
    public int BattleChipPulseCount => lossPulses;

    // F7：战场立绘独立于被隐藏的 HUD；Kira 不参与居民/真结局判定
    public bool KiraVisible => finaleKiraRoot != null && finaleKiraRoot.gameObject.activeSelf;
    public bool ReversalShown => reversalShown;
    public KiraExpression.State CurrentExpression => KiraExpression.Current;
    public KiraLineEvent LastKiraLine => lastKiraLine;
    public string LastKiraLineId => lastKiraLine.ToString();

    // 独立 Canvas 立绘；HUD 父级会被终局隐藏
    private void BuildFinaleKira()
    {
        Sprite portrait = KiraController.Instance != null ? KiraController.Instance.PortraitSprite : null;
        Sprite sign = KiraController.Instance != null ? KiraController.Instance.SuggestionSprite : null;
        finaleKiraRoot = BuildFinaleKiraImage("FinaleKira", portrait);
        finaleKiraGroup = finaleKiraRoot.GetComponent<CanvasGroup>();
        if (finaleKiraGroup == null) finaleKiraGroup = finaleKiraRoot.gameObject.AddComponent<CanvasGroup>();
        RectTransform signRoot = BuildFinaleKiraImage("FinaleKiraSign", sign);
        finaleKiraSign = signRoot.GetComponent<Image>();
        finaleKiraRoot.gameObject.SetActive(false);
        signRoot.gameObject.SetActive(false);
    }

    private RectTransform BuildFinaleKiraImage(string name, Sprite sprite)
    {
        var rt = UiKit.CreateRect(name, transform);
        rt.anchorMin = rt.anchorMax = Vector2.zero;
        rt.pivot = new Vector2(0.5f, 0f);
        rt.anchoredPosition = FinaleKiraPivotPosition;
        rt.sizeDelta = new Vector2(649f, 1009f);
        rt.localScale = Vector3.one * FinaleKiraScale;
        var image = UiKit.AddImage(rt, sprite, Color.white);
        image.raycastTarget = false;
        if (sprite != null && rt.GetComponent<KiraExpression>() == null) rt.gameObject.AddComponent<KiraExpression>();
        return rt;
    }

    private Image BuildBacking(string name, Vector2 position, Vector2 size, float alpha)
    {
        var rt = UiKit.CreateRect(name, transform);
        rt.anchoredPosition = position;
        rt.sizeDelta = size;
        var image = UiKit.AddImage(rt, UiKit.PanelSprite, new Color(0.05f, 0.025f, 0.02f, 0f));
        image.raycastTarget = false;
        rt.gameObject.SetActive(false); // 文字出现前不能先亮一块底
        return image;
    }

    private static void LeftAnchor(RectTransform rt, float x, float y, float width, float height)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
        rt.pivot = new Vector2(0f, 0.5f);
        rt.anchoredPosition = new Vector2(x, y);
        rt.sizeDelta = new Vector2(width, height);
    }

    private static void ApplyOutline(TMP_Text text)
    {
        text.outlineWidth = 0.15f;
        text.outlineColor = new Color(0.06f, 0.03f, 0.02f, 0.85f);
    }

    public TextMeshProUGUI WaveTitleText => waveTitle;
    public TextMeshProUGUI WaveSubText => waveSub;
    public TextMeshProUGUI SubtitleText => subtitle;
    public TextMeshProUGUI KiraNameTag => kiraTag;
    public Image WaveTitleBacking => waveTitleBacking;
    public Image WaveSubBacking => waveSubBacking;
    public Image SubtitleBacking => subtitleBacking;
    public Image KiraTagBacking => kiraTagBacking;

    /// <summary>两波之间的小提示，避免玩家对着空岛等下一波。</summary>
    public void ShowNextWaveHint(int wave, int count)
    {
        if (waveSub == null) return;
        if (waveRoutine != null) { StopCoroutine(waveRoutine); waveRoutine = null; }
        if (nextWaveHintRoutine != null) StopCoroutine(nextWaveHintRoutine);
        waveTitle.gameObject.SetActive(true);
        waveSub.gameObject.SetActive(true);
        waveTitle.alpha = 0f;
        waveSub.text = $"下一波 · 影子 {count} 只";
        waveSub.alpha = 0.9f;
        nextWaveHintRoutine = StartCoroutine(NextWaveHintRoutine());
    }

    private IEnumerator NextWaveHintRoutine()
    {
        yield return new WaitForSecondsRealtime(2.8f);
        if (waveSub != null) yield return FadeText(waveSub, 0f, 0.45f);
        nextWaveHintRoutine = null;
    }

    /// <summary>波次标题：第 N 波 / 影子数量。</summary>
    public void ShowWaveBanner(int wave, int waves, int count)
    {
        if (waveTitle == null) return;
        if (waveRoutine != null) StopCoroutine(waveRoutine);
        if (nextWaveHintRoutine != null) { StopCoroutine(nextWaveHintRoutine); nextWaveHintRoutine = null; }
        waveRoutine = StartCoroutine(WaveBannerRoutine(wave, waves, count));
    }

    private IEnumerator WaveBannerRoutine(int wave, int waves, int count)
    {
        waveTitle.gameObject.SetActive(true);
        waveSub.gameObject.SetActive(true);
        waveTitle.text = waves > 1 ? $"第 {wave} 波" : "最后的夜";
        waveSub.text = $"影子 {count} 只";
        waveTitle.alpha = 0f;
        waveSub.alpha = 0f;

        yield return FadeText(waveTitle, 1f, 0.28f);
        yield return FadeText(waveSub, 1f, 0.22f);
        yield return new WaitForSecondsRealtime(1.2f);
        yield return FadeText(waveSub, 0f, 0.35f);
        yield return FadeText(waveTitle, 0f, 0.45f);
        waveTitle.gameObject.SetActive(false);
        waveSub.gameObject.SetActive(false);
        waveRoutine = null;
    }

    public void Begin()
    {
        ShowFinaleKira();
        if (Camera.main != null)
        {
            var grade = Camera.main.GetComponent<Day1ColorGrade>();
            if (grade != null) grade.SetProfile(2);
        }
        StartCoroutine(FadeImage(vignette, 1f, 1.2f));
        StartCoroutine(WorldTintRoutine());
        StartCoroutine(IntroSequence());
    }

    private void ShowFinaleKira()
    {
        if (finaleKiraRoot == null) return;
        finaleKiraRoot.localScale = Vector3.one * FinaleKiraScale;
        finaleKiraRoot.gameObject.SetActive(true);
        Color tint = KiraController.Instance != null ? KiraController.Instance.CurrentTint : Color.white;
        UseFinaleFullPortrait("worried", tint);
        KiraExpression.SetExpression(KiraMood.Expression);
    }

    /// <summary>用已有的整张表情立绘替换战场立绘，隐藏程序化表情层。</summary>
    private void UseFinaleFullPortrait(string expressionName, Color tint)
    {
        if (finaleKiraRoot == null) return;
        var image = finaleKiraRoot.GetComponent<Image>();
        Sprite portrait = Resources.Load<Sprite>("Kira/ExprFull_" + expressionName);
        if (image != null && portrait != null) image.sprite = portrait;
        if (image != null) image.color = tint;
        var expression = finaleKiraRoot.GetComponent<KiraExpression>();
        if (expression != null) expression.enabled = false;
        foreach (Transform child in finaleKiraRoot)
            if (child.name.StartsWith("Kira") || child.name == "MouthPatch")
                child.gameObject.SetActive(false);
    }

    private void HideFinaleKira()
    {
        if (reversalRoutine != null)
        {
            StopCoroutine(reversalRoutine);
            reversalRoutine = null;
        }
        if (reversalRoot != null) reversalRoot.SetActive(false);
        if (finaleKiraRoot != null) finaleKiraRoot.gameObject.SetActive(false);
        if (finaleKiraSign != null)
        {
            finaleKiraSign.gameObject.SetActive(false);
            finaleKiraSign.rectTransform.localEulerAngles = Vector3.zero;
            finaleKiraSign.rectTransform.anchoredPosition = FinaleKiraPivotPosition;
        }
    }

    /// <summary>第一波从住宅涌出时反转；只触发一次。</summary>
    public void NotifyFirstWave()
    {
        TriggerReversal();
    }

    private void TriggerReversal()
    {
        if (reversalShown || !KiraVisible) return;
        reversalShown = true;
        lastKiraLine = KiraLineEvent.FirstWave;

        string line = KiraLineBank.ReversalText(KiraMood.Resentment, SuggestionTracker.MisleadingCount);
        ShowSubtitle("琪拉：" + line, 4f);
        nextBattleLineTime = Mathf.Max(nextBattleLineTime, Time.unscaledTime + 4.5f);
        KiraExpression.SetExpression(KiraExpression.State.Hollow);
        if (finaleKiraRoot != null)
        {
            Vector3 scale = finaleKiraRoot.localScale;
            finaleKiraRoot.localScale = new Vector3(-Mathf.Abs(scale.x), scale.y, scale.z);
            finaleKiraRoot.localEulerAngles = new Vector3(0f, 0f, -4f);
            UseFinaleFullPortrait("cold", new Color(0.82f, 0.86f, 0.98f, 1f));
        }
        if (reversalRoutine == null) reversalRoutine = StartCoroutine(ReversalCutInSequence());
    }

    private IEnumerator ReversalCutInSequence()
    {
        if (reversalRoot == null) yield break;
        if (finaleKiraGroup != null) finaleKiraGroup.alpha = 0f;
        if (title != null) { title.alpha = 0f; title.gameObject.SetActive(false); }
        if (waveTitle != null) { waveTitle.alpha = 0f; waveTitle.gameObject.SetActive(false); }
        if (waveSub != null) { waveSub.alpha = 0f; waveSub.gameObject.SetActive(false); }
        reversalRoot.SetActive(true);
        reversalRoot.transform.SetAsLastSibling();

        Texture2D bg = Resources.Load<Texture2D>("Ending/reversal_env");
        reversalBackdrop.texture = bg;
        reversalBackdrop.color = bg != null
            ? new Color(1f, 1f, 1f, 0f)
            : new Color(0.11f, 0.05f, 0.04f, 0f);
        Texture2D face = Resources.Load<Texture2D>("Ending/reversal_face_plate");
        reversalFace.texture = face;
        reversalFace.color = new Color(1f, 1f, 1f, 0f);

        Sprite sign = KiraController.Instance != null ? KiraController.Instance.SuggestionSprite : null;
        if (reversalKira != null && sign != null) reversalKira.sprite = sign;
        reversalKira.color = new Color(1f, 0.94f, 0.9f, 1f);
        reversalKiraGroup.alpha = 1f;
        reversalKira.rectTransform.localScale = Vector3.one * 0.94f;
        if (reversalSignGroup != null) reversalSignGroup.alpha = 1f;
        if (reversalShadow != null) reversalShadow.color = new Color(0.02f, 0.01f, 0.01f, 0.42f);
        for (int i = 0; i < reversalEmbers.Count; i++)
        {
            var rt = reversalEmbers[i].rectTransform;
            rt.anchoredPosition = new Vector2(Random.Range(-620f, 520f), Random.Range(-460f, 300f));
            reversalEmbers[i].color = new Color(1f, Random.Range(0.45f, 0.7f), 0.2f,
                Random.Range(0.35f, 0.8f));
        }
        reversalGroup.alpha = 0f;

        float t = 0f;
        while (t < 0.45f)
        {
            t += Time.unscaledDeltaTime;
            reversalGroup.alpha = Mathf.Clamp01(t / 0.45f);
            yield return null;
        }
        StartCoroutine(FadeImage(reversalBackdrop, 1f, 0.12f));

        float signGoneAt = 0.8f;
        float faceInAt = 1.8f;
        float faceOutAt = 4.4f;
        float endAt = 5.2f;
        float elapsed = 0f;
        while (elapsed < endAt)
        {
            elapsed += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(elapsed / endAt);
            if (reversalBackdrop != null)
                reversalBackdrop.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.02f, 1.10f, k);
            if (reversalKira != null)
                reversalKira.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.94f, 1.0f, k);
            if (reversalKiraGroup != null && elapsed > signGoneAt)
                reversalKiraGroup.alpha = Mathf.Clamp01(1f - (elapsed - signGoneAt) / 0.6f);
            if (reversalSignGroup != null && elapsed > signGoneAt)
                reversalSignGroup.alpha = Mathf.Clamp01(1f - (elapsed - signGoneAt) / 0.6f);
            if (reversalShadow != null && elapsed > signGoneAt)
                reversalShadow.color = new Color(0.02f, 0.01f, 0.01f,
                    0.42f * Mathf.Clamp01(1f - (elapsed - signGoneAt) / 0.6f));
            if (reversalFace != null && face != null)
            {
                if (elapsed > faceInAt && elapsed < faceOutAt)
                    reversalFace.color = new Color(1f, 1f, 1f,
                        Mathf.Clamp01((elapsed - faceInAt) / 0.4f));
                else if (elapsed >= faceOutAt)
                    reversalFace.color = new Color(1f, 1f, 1f,
                        1f - Mathf.Clamp01((elapsed - faceOutAt) / 0.6f));
                float fk = Mathf.Clamp01((elapsed - faceInAt) / (faceOutAt - faceInAt));
                reversalFace.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.0f, 1.06f, fk);
            }
            for (int i = 0; i < reversalEmbers.Count; i++)
            {
                var rt = reversalEmbers[i].rectTransform;
                Vector2 p = rt.anchoredPosition;
                p.y += (40f + (i % 5) * 10f) * Time.unscaledDeltaTime;
                p.x += Mathf.Sin(Time.unscaledTime * 1.7f + i) * 22f * Time.unscaledDeltaTime;
                if (p.y > 520f) p.y = -460f;
                rt.anchoredPosition = p;
                Color c = reversalEmbers[i].color;
                c.a = Mathf.Lerp(c.a, 0.0f, Time.unscaledDeltaTime * 0.15f);
                reversalEmbers[i].color = c;
            }
            if (reversalGlow != null)
            {
                Color g = reversalGlow.color;
                g.a = 0.18f + Mathf.Sin(Time.unscaledTime * 5.5f) * 0.05f;
                reversalGlow.color = g;
            }
            yield return null;
        }

        t = 0f;
        while (t < 0.6f)
        {
            t += Time.unscaledDeltaTime;
            reversalGroup.alpha = 1f - Mathf.Clamp01(t / 0.6f);
            yield return null;
        }
        reversalRoot.SetActive(false);
        reversalRoutine = null;
        if (finaleKiraGroup != null) finaleKiraGroup.alpha = 1f;
        if (finaleKiraRoot != null && (endingRoot == null || !endingRoot.activeSelf))
            finaleKiraRoot.gameObject.SetActive(true);
    }

    // 反转近景：推近到脸，停 3.6s 再退回原站位
    private IEnumerator ReversalCloseUp()
    {
        closeUpActive = true;
        Vector2 from = finaleKiraRoot.anchoredPosition;
        float fromScale = Mathf.Abs(finaleKiraRoot.localScale.x);
        Vector2 to = new Vector2(300f, -585f);
        float t = 0f;
        while (t < 0.55f && KiraVisible)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.55f));
            finaleKiraRoot.anchoredPosition = Vector2.Lerp(from, to, k);
            float s = Mathf.Lerp(fromScale, 1.05f, k);
            finaleKiraRoot.localScale = new Vector3(-s, s, 1f);
            yield return null;
        }
        yield return new WaitForSecondsRealtime(3.6f);
        Vector2 back = FinaleKiraPivotPosition + new Vector2(0f, -16f);
        t = 0f;
        while (t < 0.65f && KiraVisible)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.65f));
            finaleKiraRoot.anchoredPosition = Vector2.Lerp(to, back, k);
            float s = Mathf.Lerp(1.05f, FinaleKiraScale, k);
            finaleKiraRoot.localScale = new Vector3(-s, s, 1f);
            yield return null;
        }
        closeUpActive = false;
        closeUpRoutine = null;
    }

    // 举牌只在反转瞬间出现：-8°、下坠 30px、0.5s 淡出
    private void ShowKiraLine(KiraLineEvent evt, float fallbackHold)
    {
        KiraLine line = KiraLineBank.Pick(evt, 10);
        ShowSubtitle("琪拉：" + (line != null ? line.Text : ""), line != null ? line.Hold : fallbackHold);
    }

    // 世界色罩：琥珀 → 余烬红 → 黎明；相机背景同步，避免天空穿帮
    private IEnumerator WorldTintRoutine()
    {
        Color amber = new Color(1f, 0.63f, 0.24f, 0.14f);
        Color ember = new Color(0.9f, 0.22f, 0.08f, 0.24f);
        Color dawn = new Color(1f, 0.86f, 0.62f, 0.12f);
        Color skyAmber = new Color(0.32f, 0.26f, 0.30f);
        Color skyEmber = new Color(0.20f, 0.14f, 0.16f);
        Color skyDawn = new Color(0.62f, 0.56f, 0.55f);

        Camera cam = Camera.main;
        float timer = 0f;
        while (timer < 20f)
        {
            if (calmWorld) yield break;
            timer += Time.deltaTime;
            float k = Mathf.Clamp01(timer / 20f);
            if (worldTint != null) worldTint.color = Color.Lerp(amber, ember, k);
            if (cam != null) cam.backgroundColor = Color.Lerp(skyAmber, skyEmber, k);
            yield return null;
        }

        // 余烬一直保持到战斗结束；胜利后才转黎明，不再在第三波时自己变亮
        while (!calmWorld)
        {
            if (worldTint != null) worldTint.color = ember;
            if (cam != null) cam.backgroundColor = skyEmber;
            yield return null;
        }

        timer = 0f;
        while (timer < 2f)
        {
            timer += Time.deltaTime;
            float k = Mathf.Clamp01(timer / 2f);
            if (worldTint != null) worldTint.color = Color.Lerp(ember, dawn, k);
            if (cam != null) cam.backgroundColor = Color.Lerp(skyEmber, skyDawn, k);
            yield return null;
        }
    }

    private IEnumerator IntroSequence()
    {
        yield return new WaitForSeconds(0.6f);
        yield return FadeText(title, 1f, 0.9f);
        yield return new WaitForSeconds(1.6f);
        yield return FadeText(title, 0f, 1.0f);
        ShowSubtitle("琪拉：看，你把这里建得多好。", 3.6f);
        yield return new WaitForSeconds(4.2f);
        ShowSubtitle("琪拉：第十天，什么都不会发生。", 3.4f);
    }

    public void ShowSubtitle(string text, float hold = 3f)
    {
        // 说话人改由名字牌承担，字幕只放正文，避免"琪拉：琪拉"
        const string speaker = "琪拉：";
        if (!string.IsNullOrEmpty(text) && text.StartsWith(speaker)) text = text.Substring(speaker.Length);
        if (!string.IsNullOrEmpty(text)) KiraVoice.PlayFor(text);
        if (subtitleRoutine != null) StopCoroutine(subtitleRoutine);
        subtitleRoutine = StartCoroutine(SubtitleRoutine(text, hold));
    }

    private IEnumerator SubtitleRoutine(string text, float hold)
    {
        AudioClip voice = KiraVoice.GetClip(text);
        if (voice != null) hold = Mathf.Max(hold, voice.length + 0.3f);
        // 琪拉说话时压低音乐，保证台词清楚
        if (AudioManager.Instance != null) AudioManager.DuckMusic(0.3f, hold + 1.6f);
        subtitle.text = text;
        yield return FadeText(subtitle, 1f, 0.35f);
        float elapsed = 0f;
        while (elapsed < hold)
        {
            if (Input.GetKeyDown(KeyCode.Space))
            {
                KiraVoice.Stop();
                break;
            }
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }
        yield return FadeText(subtitle, 0f, 0.6f);
    }

    public void NotifyBattleState(int wave, int totalWaves, int aliveMonsters, int totalMonsters,
        int aliveBuildings, int totalBuildings)
    {
        if (endingRoot != null && endingRoot.activeSelf) return;

        // 状态条每秒覆盖一次；建筑损失时脉冲
        if (battleChipRoot != null && battleChip != null)
        {
            int shownWave = Mathf.Max(1, wave);
            int shownWaves = Mathf.Max(shownWave, totalWaves);
            battleChip.text = $"第 {shownWave}/{shownWaves} 波 · 影子 {aliveMonsters}/{totalMonsters} · 建筑 {aliveBuildings}/{totalBuildings}";
            float width = Mathf.Max(680f, battleChip.preferredWidth + 40f);
            battleChipRoot.sizeDelta = new Vector2(width, 46f);
            battleChip.rectTransform.sizeDelta = new Vector2(width - 20f, 40f);
            battleChipRoot.gameObject.SetActive(true);
            if (lastAliveBuildings >= 0 && aliveBuildings < lastAliveBuildings)
            {
                PulseBattleChip();
                TriggerReversal();
            }
            lastAliveBuildings = aliveBuildings;
        }

        // 两句阈值台词可能在同一秒触发；加冷却，避免后一句把前一句顶掉
        if (Time.unscaledTime < nextBattleLineTime) return;

        // 第一波只占 40%，怪物过半会立刻误触发；留到最后一波再报
        if (!halfMonstersLine && wave >= totalWaves
            && totalMonsters > 0 && aliveMonsters <= totalMonsters * 0.5f)
        {
            halfMonstersLine = true;
            nextBattleLineTime = Time.unscaledTime + 4.5f;
            TriggerReversal();
            ShowKiraLine(KiraLineEvent.HalfMonsters, 3.2f);
            return;
        }
        if (!halfBuildingsLine && totalBuildings > 0 && aliveBuildings <= totalBuildings * 0.5f)
        {
            halfBuildingsLine = true;
            nextBattleLineTime = Time.unscaledTime + 4.5f;
            TriggerReversal();
            ShowKiraLine(KiraLineEvent.HalfBuildings, 3f);
        }
    }

    private void PulseBattleChip()
    {
        lossPulses++;
        if (chipPulseRoutine != null) StopCoroutine(chipPulseRoutine);
        chipPulseRoutine = StartCoroutine(PulseBattleChipRoutine());
    }

    private IEnumerator PulseBattleChipRoutine()
    {
        if (battleChipRoot == null) yield break;
        float timer = 0f;
        while (timer < 0.35f)
        {
            timer += Time.unscaledDeltaTime;
            float scale = 1f + 0.12f * Mathf.Sin(Mathf.Clamp01(timer / 0.35f) * Mathf.PI);
            battleChipRoot.localScale = Vector3.one * scale;
            yield return null;
        }
        battleChipRoot.localScale = Vector3.one;
    }

    /// <summary>结局运镜前：灭火、收起战斗 HUD 与终局立绘；ShowEnding 里会再执行一次，幂等。</summary>
    public void PrepareForEndingTour()
    {
        HideBattleHud();
        HideFinaleKira();
        HideManagementPrompts();
        CalmWorldForEnding();
        PetrifyResidents();
    }

    // 结局运镜前把净化居民石化：缩小、换石像贴图、停用闲逛
    private void PetrifyResidents()
    {
        if (FinaleManager.Instance == null) return;
        Sprite stone = Resources.Load<Sprite>("Town/human_statue");
        foreach (ResidentAI resident in FinaleManager.Instance.activeResidents)
        {
            if (resident == null) continue;
            resident.transform.localScale *= 0.7f;
            var sr = resident.GetComponent<SpriteRenderer>();
            if (sr != null)
            {
                if (stone != null) sr.sprite = stone;
                else sr.color = new Color(0.68f, 0.70f, 0.74f, 1f);
            }
            resident.enabled = false;
        }
    }

    // 运镜只留岛景：建筑气泡、飘字与经营 HUD 全部收起
    private void HideManagementPrompts()
    {
        foreach (BuildingInstance instance in Object.FindObjectsOfType<BuildingInstance>())
            if (instance != null) instance.EnterFinalePresentation();
        // 角色光环是战斗读数，结局镜头里必须收掉
        foreach (TowerRoleAura aura in Object.FindObjectsOfType<TowerRoleAura>())
            if (aura != null) aura.SetVisible(false);
        FeedbackFx.ClearAll();
        HudDirector.ClearFlights();
        if (UIManager.Instance != null) UIManager.Instance.HideInGameUI();
    }

    public void HideBattleHud()
    {
        if (battleChipRoot != null) battleChipRoot.gameObject.SetActive(false);
        WorldHealthBar.HideAll();
        if (waveTitle != null) waveTitle.alpha = 0f;
        if (waveSub != null) waveSub.alpha = 0f;
        if (subtitle != null) subtitle.alpha = 0f;
        if (subtitleBacking != null) subtitleBacking.color = Color.clear;
        if (kiraTag != null) kiraTag.alpha = 0f;
        if (kiraTagBacking != null) kiraTagBacking.color = Color.clear;
    }

    public void ShowHeartLine()
    {
        ShowKiraLine(KiraLineEvent.HeartSeen, 3.6f);
    }

    private void BuildEnding()
    {
        var root = UiKit.CreateRect("EndingRoot", transform);
        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        root.offsetMin = Vector2.zero;
        root.offsetMax = Vector2.zero;
        endingRoot = root.gameObject;

        var before = UiKit.CreateRect("BeforeBackdrop", root);
        before.anchorMin = Vector2.zero;
        before.anchorMax = Vector2.one;
        before.offsetMin = Vector2.zero;
        before.offsetMax = Vector2.zero;
        endingBefore = before.gameObject.AddComponent<RawImage>();
        endingBefore.texture = null;
        endingBefore.color = Color.clear;
        endingBefore.raycastTarget = false;
        endingBefore.gameObject.SetActive(false);

        var bg = UiKit.CreateRect("Backdrop", root);
        bg.anchorMin = Vector2.zero;
        bg.anchorMax = Vector2.one;
        bg.offsetMin = Vector2.zero;
        bg.offsetMax = Vector2.zero;
        endingBackground = bg.gameObject.AddComponent<RawImage>();
        endingBackground.texture = null;
        endingBackground.color = new Color(0.02f, 0.02f, 0.03f, 0.96f);
        endingBackground.raycastTarget = true;

        var gradientRT = UiKit.CreateRect("EndingGradient", root);
        gradientRT.anchorMin = Vector2.zero;
        gradientRT.anchorMax = Vector2.one;
        gradientRT.offsetMin = Vector2.zero;
        gradientRT.offsetMax = Vector2.zero;
        endingGradient = UiKit.AddImage(gradientRT,
            MenuSpriteFactory.CreateVerticalGradient(256, 0.55f, 0.75f), Color.black);
        endingGradient.raycastTarget = false;

        var glowRT = UiKit.CreateRect("Glow", root);
        glowRT.anchoredPosition = new Vector2(0f, 220f);
        glowRT.sizeDelta = new Vector2(760f, 760f);
        endingGlow = UiKit.AddImage(glowRT, UiKit.DotSprite, new Color(1f, 1f, 1f, 0.14f));
        endingGlow.raycastTarget = false;

        var hazeRT = UiKit.CreateRect("EndingHaze", root);
        hazeRT.anchorMin = Vector2.zero;
        hazeRT.anchorMax = Vector2.one;
        hazeRT.offsetMin = Vector2.zero;
        hazeRT.offsetMax = Vector2.zero;
        endingHaze = hazeRT.gameObject.AddComponent<RawImage>();
        endingHaze.texture = Resources.Load<Texture2D>("Ground/Clouds/cloud_shadow_r22");
        endingHaze.color = Color.clear;
        endingHaze.uvRect = new Rect(0f, 0f, 1.8f, 1.3f);
        endingHaze.raycastTarget = false;

        var lanternART = UiKit.CreateRect("LanternGlowA", root);
        lanternART.anchoredPosition = new Vector2(700f, 230f);
        lanternART.sizeDelta = new Vector2(560f, 560f);
        endingLanternA = UiKit.AddImage(lanternART, UiKit.DotSprite, Color.clear);
        endingLanternA.raycastTarget = false;

        var lanternBRT = UiKit.CreateRect("LanternGlowB", root);
        lanternBRT.anchoredPosition = new Vector2(-880f, 330f);
        lanternBRT.sizeDelta = new Vector2(420f, 420f);
        endingLanternB = UiKit.AddImage(lanternBRT, UiKit.DotSprite, Color.clear);
        endingLanternB.raycastTarget = false;

        var sunRT = UiKit.CreateRect("SunGlow", root);
        sunRT.anchoredPosition = new Vector2(0f, 390f);
        sunRT.sizeDelta = new Vector2(900f, 900f);
        endingSunGlow = UiKit.AddImage(sunRT, UiKit.DotSprite, Color.clear);
        endingSunGlow.raycastTarget = false;

        endingBarTop = MakeEndingBar(root, 500f);
        endingBarBottom = MakeEndingBar(root, -500f);
        endingBarBottom.rectTransform.anchoredPosition = new Vector2(0f, -460f);
        endingBarBottom.rectTransform.sizeDelta = new Vector2(2100f, 190f);

        endingMemoryLabel = UiKit.CreateText(root, "MemoryLabel", "第一日", 28f,
            new Vector2(0f, 398f), new Vector2(320f, 44f), new Color(0.95f, 0.88f, 0.76f, 1f));
        endingMemoryLabel.enableWordWrapping = false;
        endingMemoryLabel.alpha = 0f;

        BuildEndingMotes(root);
        BuildEndingKira(root);

        var storyBackingRT = UiKit.CreateRect("StoryBacking", root);
        storyBackingRT.anchoredPosition = new Vector2(260f, -250f);
        storyBackingRT.sizeDelta = new Vector2(1560f, 560f);
        endingStoryBacking = UiKit.AddImage(storyBackingRT, UiKit.DotSprite,
            new Color(0.02f, 0.02f, 0.03f, 0f));
        endingStoryBacking.raycastTarget = false;

        var titleShadeRT = UiKit.CreateRect("TitleShade", root);
        titleShadeRT.anchoredPosition = new Vector2(-560f, 300f);
        titleShadeRT.sizeDelta = new Vector2(760f, 460f);
        endingTitleShade = UiKit.AddImage(titleShadeRT, UiKit.DotSprite,
            new Color(0.02f, 0.02f, 0.03f, 0f));
        endingTitleShade.raycastTarget = false;

        endingKicker = UiKit.CreateText(root, "Kicker", "第 十 一 日 · 结 局", 24f,
            new Vector2(-900f, 372f), new Vector2(760f, 40f), new Color(0.72f, 0.67f, 0.6f),
            TextAlignmentOptions.Left);
        endingKicker.characterSpacing = 6f;
        endingKicker.enableWordWrapping = false;
        LeftAnchor(endingKicker.rectTransform, 84f, 372f, 760f, 40f);

        endingTitle = UiKit.CreateText(root, "EndTitle", "", 74f, new Vector2(-900f, 300f),
            new Vector2(860f, 110f), new Color(0.95f, 0.93f, 0.87f), TextAlignmentOptions.Left);
        endingTitle.enableWordWrapping = false;
        LeftAnchor(endingTitle.rectTransform, 80f, 296f, 860f, 110f);

        var dividerRT = UiKit.CreateRect("Divider", root);
        LeftAnchor(dividerRT, 84f, 224f, 260f, 2f);
        endingDivider = UiKit.AddImage(dividerRT, null, new Color(1f, 1f, 1f, 0.3f));
        endingDivider.raycastTarget = false;

        endingBody = UiKit.CreateText(root, "EndBody", "", 30f, new Vector2(0f, -470f),
            new Vector2(1640f, 150f), new Color(0.93f, 0.91f, 0.85f), TextAlignmentOptions.Center);
        endingBody.lineSpacing = 6f;

        endingKiraLine = UiKit.CreateText(root, "KiraLine", "", 26f, new Vector2(0f, -378f),
            new Vector2(1640f, 32f), new Color(0.78f, 0.72f, 0.63f), TextAlignmentOptions.Center);
        endingKiraLine.enableWordWrapping = false;

        var recapBgRT = UiKit.CreateRect("RecapPanel", root);
        recapBgRT.anchoredPosition = new Vector2(300f, -175f);
        recapBgRT.sizeDelta = new Vector2(1040f, 410f);
        endingRecapBg = UiKit.AddImage(recapBgRT, UiKit.PanelSprite, new Color(1f, 1f, 1f, 0.05f));
        endingRecapBg.raycastTarget = false;

        endingStatsTitle = UiKit.CreateText(root, "StatsTitle", "本 局 统 计", 30f,
            new Vector2(300f, 0f), new Vector2(960f, 40f), new Color(0.86f, 0.8f, 0.7f),
            TextAlignmentOptions.Left);
        endingStatsTitle.characterSpacing = 4f;
        endingStatsTitle.enableWordWrapping = false;

        endingRecapLabel = UiKit.CreateText(root, "RecapLabel", "她说过的话", 22f,
            new Vector2(300f, -56f), new Vector2(960f, 30f), new Color(0.64f, 0.58f, 0.5f),
            TextAlignmentOptions.Left);
        // 多了一行听劝计数，缩字号避免压到统计行
        endingRecap = UiKit.CreateText(root, "EndRecap", "", 23f, new Vector2(300f, -130f),
            new Vector2(960f, 120f), new Color(0.68f, 0.62f, 0.54f), TextAlignmentOptions.Left);
        endingRecap.lineSpacing = 6f;
        endingStats = UiKit.CreateText(root, "Stats", "", 21f, new Vector2(60f, -270f),
            new Vector2(470f, 204f), new Color(0.55f, 0.5f, 0.44f), TextAlignmentOptions.TopLeft);
        endingStats.lineSpacing = 3f;
        endingStats2 = UiKit.CreateText(root, "Stats2", "", 21f, new Vector2(540f, -270f),
            new Vector2(470f, 204f), new Color(0.55f, 0.5f, 0.44f), TextAlignmentOptions.TopLeft);
        endingStats2.lineSpacing = 3f;

        var button = UiKit.CreateButton(root, "回到主菜单", new Vector2(300f, 76f), new Vector2(300f, -430f), () =>
        {
            returnClicked = true;
            AudioManager.PlaySfx("ui_click", 0.9f);
        }, 30f);
        var label = button.GetComponentInChildren<TextMeshProUGUI>();
        if (label != null) label.color = UiKit.Ink;

        root.gameObject.SetActive(false);
    }

    private void BuildReversalCutIn()
    {
        var root = UiKit.CreateRect("ReversalCutIn", transform);
        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        root.offsetMin = Vector2.zero;
        root.offsetMax = Vector2.zero;
        reversalGroup = root.gameObject.AddComponent<CanvasGroup>();
        reversalGroup.alpha = 0f;
        reversalGroup.blocksRaycasts = false;
        reversalGroup.interactable = false;

        var bgRT = UiKit.CreateRect("ReversalBackdrop", root);
        bgRT.anchorMin = Vector2.zero;
        bgRT.anchorMax = Vector2.one;
        bgRT.offsetMin = Vector2.zero;
        bgRT.offsetMax = Vector2.zero;
        reversalBackdrop = bgRT.gameObject.AddComponent<RawImage>();
        reversalBackdrop.color = new Color(0.11f, 0.05f, 0.04f, 0f);
        reversalBackdrop.raycastTarget = false;

        var glowRT = UiKit.CreateRect("ReversalGlow", root);
        glowRT.anchoredPosition = new Vector2(-420f, 60f);
        glowRT.sizeDelta = new Vector2(1000f, 1000f);
        reversalGlow = UiKit.AddImage(glowRT, UiKit.DotSprite, new Color(1f, 0.5f, 0.22f, 0.22f));
        reversalGlow.raycastTarget = false;

        var shadowRT = UiKit.CreateRect("ReversalShadow", root);
        shadowRT.anchoredPosition = new Vector2(-360f, -486f);
        shadowRT.sizeDelta = new Vector2(540f, 92f);
        reversalShadow = UiKit.AddImage(shadowRT, UiKit.DotSprite, new Color(0.02f, 0.01f, 0.01f, 0f));
        reversalShadow.raycastTarget = false;

        Sprite sign = KiraController.Instance != null ? KiraController.Instance.SuggestionSprite : null;
        var kiraRT = UiKit.CreateRect("ReversalKira", root);
        kiraRT.anchoredPosition = new Vector2(-360f, -10f);
        kiraRT.sizeDelta = new Vector2(649f, 1009f);
        kiraRT.localScale = Vector3.one * 0.94f;
        reversalKira = UiKit.AddImage(kiraRT, sign, Color.white);
        reversalKira.raycastTarget = false;
        reversalKiraGroup = kiraRT.gameObject.AddComponent<CanvasGroup>();
        reversalKiraGroup.alpha = 1f;
        if (sign != null) kiraRT.gameObject.AddComponent<KiraExpression>();

        var marksRT = UiKit.CreateRect("ReversalSignMarks", root);
        marksRT.anchoredPosition = new Vector2(-390f, 135f);
        marksRT.sizeDelta = new Vector2(450f, 220f);
        marksRT.localEulerAngles = new Vector3(0f, 0f, -4.5f);
        reversalSignMarks = UiKit.AddImage(marksRT, Resources.Load<Sprite>("UI19/sign_scribbles"),
            new Color(1f, 1f, 1f, 0.95f));
        reversalSignMarks.raycastTarget = false;
        reversalSignGroup = marksRT.gameObject.AddComponent<CanvasGroup>();
        reversalSignGroup.alpha = 1f;

        var faceRT = UiKit.CreateRect("ReversalFace", root);
        faceRT.anchorMin = Vector2.zero;
        faceRT.anchorMax = Vector2.one;
        faceRT.offsetMin = Vector2.zero;
        faceRT.offsetMax = Vector2.zero;
        reversalFace = faceRT.gameObject.AddComponent<RawImage>();
        reversalFace.color = new Color(1f, 1f, 1f, 0f);
        reversalFace.raycastTarget = false;

        Color emberColor = new Color(1f, 0.55f, 0.2f, 0f);
        for (int i = 0; i < 26; i++)
        {
            var rt = UiKit.CreateRect("ReversalEmber" + i, root);
            rt.sizeDelta = Vector2.one * Random.Range(4f, 10f);
            rt.anchoredPosition = new Vector2(Random.Range(-620f, 520f), Random.Range(-420f, 420f));
            var img = UiKit.AddImage(rt, UiKit.DotSprite, emberColor);
            img.raycastTarget = false;
            reversalEmbers.Add(img);
        }

        reversalRoot = root.gameObject;
        reversalRoot.SetActive(false);
    }

    private static Image MakeEndingBar(RectTransform root, float y)
    {
        var rt = UiKit.CreateRect("EndingBar", root);
        rt.anchoredPosition = new Vector2(0f, y);
        rt.sizeDelta = new Vector2(2100f, 96f);
        var img = UiKit.AddImage(rt, null, new Color(0f, 0f, 0f, 0f));
        img.raycastTarget = false;
        return img;
    }

    private void BuildEndingMotes(RectTransform root)
    {
        for (int i = 0; i < 18; i++)
        {
            var rt = UiKit.CreateRect("Mote" + i, root);
            rt.sizeDelta = Vector2.one * Random.Range(5f, 14f);
            rt.anchoredPosition = new Vector2(Random.Range(-900f, 900f), Random.Range(-520f, 520f));
            var img = UiKit.AddImage(rt, UiKit.DotSprite, new Color(1f, 1f, 1f, 0f));
            img.raycastTarget = false;
            endingMotes.Add(img);
        }
    }

    // 结局左侧立绘；复用立绘 Sprite 与表情层，不依赖被隐藏的场内对象
    private void BuildEndingKira(RectTransform root)
    {
        Sprite portrait = KiraController.Instance != null ? KiraController.Instance.PortraitSprite : null;
        var glowRT = UiKit.CreateRect("EndingKiraGlow", root);
        glowRT.anchoredPosition = new Vector2(-660f, 90f);
        glowRT.sizeDelta = new Vector2(860f, 860f);
        endingGlow = UiKit.AddImage(glowRT, UiKit.DotSprite, new Color(1f, 0.9f, 0.74f, 0.07f));
        endingGlow.raycastTarget = false;

        var shadowRT = UiKit.CreateRect("EndingKiraShadow", root);
        shadowRT.anchoredPosition = new Vector2(-660f, -350f);
        shadowRT.sizeDelta = new Vector2(520f, 92f);
        endingGroundShadow = UiKit.AddImage(shadowRT, UiKit.DotSprite, new Color(0.06f, 0.04f, 0.03f, 0f));
        endingGroundShadow.raycastTarget = false;

        var reflRT = UiKit.CreateRect("EndingKiraReflection", root);
        reflRT.anchoredPosition = new Vector2(-660f, -644f);
        reflRT.sizeDelta = new Vector2(649f, 1009f);
        reflRT.localScale = new Vector3(0.60f, -0.60f, 1f);
        endingKiraReflection = UiKit.AddImage(reflRT, portrait, new Color(0.7f, 0.8f, 0.9f, 0f));
        endingKiraReflection.raycastTarget = false;

        var rt = UiKit.CreateRect("EndingKira", root);
        rt.anchoredPosition = new Vector2(-660f, -18f);
        rt.sizeDelta = new Vector2(649f, 1009f);
        rt.localScale = Vector3.one * 0.60f;
        endingKira = UiKit.AddImage(rt, portrait, Color.white);
        endingKira.raycastTarget = false;
        endingKiraGroup = rt.gameObject.AddComponent<CanvasGroup>();
        endingKiraGroup.alpha = 0f;
        KiraMouth.Attach(endingKira);
        endingKiraMouth = endingKira.GetComponent<KiraMouth>();
        if (portrait != null) endingKiraExpression = rt.gameObject.AddComponent<KiraExpression>();

        endingKiraName = UiKit.CreateText(root, "EndingKiraName", "琪拉", 26f,
            new Vector2(-660f, -392f), new Vector2(200f, 36f), new Color(0.9f, 0.82f, 0.7f));
        endingKiraName.enableWordWrapping = false;
        endingKiraName.alpha = 0f;
    }

    public Texture EndingBackdropTexture => endingBackground != null ? endingBackground.texture : null;
    public Texture EndingMemoryTexture => endingBefore != null ? endingBefore.texture : null;
    public bool EndingMemoryVisible => endingBefore != null && endingBefore.gameObject.activeSelf;
    public RawImage EndingBackdrop => endingBackground;
    public RectTransform EndingKiraRect => endingKira != null ? endingKira.rectTransform : null;
    public RectTransform EndingBodyRect => endingBody != null ? endingBody.rectTransform : null;

    private void SetupEndingMotes(bool isBad, bool isTrue)
    {
        Color color = isTrue ? new Color(1f, 0.84f, 0.58f)
                    : isBad ? new Color(1f, 0.38f, 0.22f)
                    : new Color(0.66f, 0.86f, 1f);
        endingMoteRise = isTrue ? -1f : 1f;
        for (int i = 0; i < endingMotes.Count; i++)
        {
            var img = endingMotes[i];
            img.color = new Color(color.r, color.g, color.b, Random.Range(0.08f, isTrue ? 0.32f : 0.24f));
            img.rectTransform.sizeDelta = Vector2.one * Random.Range(5f, 14f);
            img.rectTransform.anchoredPosition = new Vector2(Random.Range(-900f, 900f), Random.Range(-520f, 520f));
        }
    }

    private void Update()
    {
        SyncBacking(subtitleBacking, subtitle, subtitleBackingOpacity);
        SyncBacking(waveTitleBacking, waveTitle, waveTitleBackingOpacity);
        SyncBacking(waveSubBacking, waveSub, waveSubBackingOpacity);
        if (kiraTag != null) kiraTag.alpha = subtitle != null ? subtitle.alpha : 0f;
        SyncBacking(kiraTagBacking, kiraTag, kiraTagBackingOpacity);

        // 反转后保持镜像，并缓慢低头、下沉，别被后续表情重置翻回来
        if (reversalShown && KiraVisible)
        {
            Vector3 scale = finaleKiraRoot.localScale;
            finaleKiraRoot.localScale = new Vector3(-Mathf.Abs(scale.x), scale.y, scale.z);
            float z = Mathf.LerpAngle(finaleKiraRoot.localEulerAngles.z, -4f, Time.unscaledDeltaTime * 3f);
            finaleKiraRoot.localEulerAngles = new Vector3(0f, 0f, z);
            if (!closeUpActive)
            {
                finaleKiraRoot.anchoredPosition = Vector2.Lerp(finaleKiraRoot.anchoredPosition,
                    FinaleKiraPivotPosition + new Vector2(0f, -16f), Time.unscaledDeltaTime * 2f);
            }
        }

        if (endingRoot == null || !endingRoot.activeSelf)
        {
            float emberDt = Time.unscaledDeltaTime;
            for (int i = 0; i < embers.Count; i++)
            {
                RectTransform rt = embers[i].rectTransform;
                Vector2 p = rt.anchoredPosition;
                p.y += (14f + (i % 5) * 5f) * emberDt;
                p.x += Mathf.Sin(Time.unscaledTime * 0.5f + i) * 8f * emberDt;
                if (p.y > 560f)
                {
                    p.y = -560f;
                    p.x = Random.Range(-940f, 940f);
                }
                rt.anchoredPosition = p;
            }
        }

        if (endingRoot == null || !endingRoot.activeSelf) return;

        endingZoom = Mathf.Min(1.06f, endingZoom + Time.unscaledDeltaTime * 0.0025f);
        if (endingBackground != null) endingBackground.rectTransform.localScale = Vector3.one * endingZoom;
        if (endingFullScene && endingAtmosphere && endingBackground != null)
        {
            float t = Time.unscaledTime;
            endingBackground.rectTransform.anchoredPosition =
                new Vector2(Mathf.Sin(t * 0.055f) * 8f, Mathf.Cos(t * 0.041f) * 5f);
        }
        if (endingHaze != null)
        {
            Rect uv = endingHaze.uvRect;
            uv.x += Time.unscaledDeltaTime * 0.0012f;
            uv.y += Time.unscaledDeltaTime * 0.0006f;
            endingHaze.uvRect = uv;
        }
        if (endingLanternA != null)
        {
            float target = endingLanternBase * (0.82f + 0.18f * Mathf.Sin(Time.unscaledTime * 1.3f));
            Color c = endingLanternA.color;
            c.a = Mathf.MoveTowards(c.a, target, Time.unscaledDeltaTime * 0.18f);
            endingLanternA.color = c;
            if (endingLanternB != null)
            {
                Color b = endingLanternB.color;
                b.a = c.a * 0.8f;
                endingLanternB.color = b;
            }
        }
        if (endingSunGlow != null)
        {
            float target = endingSunBase * (0.85f + 0.15f * Mathf.Sin(Time.unscaledTime * 0.45f));
            Color c = endingSunGlow.color;
            c.a = Mathf.MoveTowards(c.a, target, Time.unscaledDeltaTime * 0.10f);
            endingSunGlow.color = c;
        }
        if (endingBefore != null && endingBefore.gameObject.activeSelf)
            endingBefore.rectTransform.localScale = Vector3.one * endingZoom;
        if (endingKira != null && endingKira.gameObject.activeSelf)
        {
            float breathe = 1f + 0.008f * Mathf.Sin(Time.unscaledTime * 1.1f);
            endingKira.rectTransform.localScale = Vector3.one * endingKiraScale * breathe;
            endingKira.rectTransform.localEulerAngles =
                new Vector3(0f, 0f, Mathf.Sin(Time.unscaledTime * 0.4f) * 0.4f);
        }

        float dt = Time.unscaledDeltaTime;
        for (int i = 0; i < endingMotes.Count; i++)
        {
            RectTransform rt = endingMotes[i].rectTransform;
            Vector2 p = rt.anchoredPosition;
            p.y += endingMoteRise * (12f + (i % 5) * 4f) * dt;
            p.x += Mathf.Sin(Time.unscaledTime * 0.3f + i) * 6f * dt;
            if (p.y > 560f) { p.y = -560f; p.x = Random.Range(-900f, 900f); }
            if (p.y < -560f) { p.y = 560f; p.x = Random.Range(-900f, 900f); }
            rt.anchoredPosition = p;
        }

        if (endingGlow != null && (endingKiraGroup == null || endingKiraGroup.alpha > 0.95f))
        {
            Color c = endingGlow.color;
            c.a = endingGlowBaseAlpha + Mathf.Sin(Time.unscaledTime * 0.7f) * 0.03f;
            endingGlow.color = c;
        }
    }

    public IEnumerator ShowEnding(string kind, string narrative)
    {
        returnClicked = false;
        HideBattleHud();
        HideFinaleKira();
        if (Camera.main != null)
        {
            var grade = Camera.main.GetComponent<Day1ColorGrade>();
            if (grade != null) grade.SetProfile(0);
        }
        // 三个结局都先熄火再截岛景；坏结局留下废墟，好/真留下幸存城镇
        CalmWorldForEnding();
        yield return null;
        // batchmode 下 WaitForEndOfFrame 可能永不恢复；CaptureIsland 自带 cam.Render
        yield return null;
        CaptureIsland();

        endingRoot.SetActive(true);
        endingRoot.transform.SetAsLastSibling();

        bool hasCapture = endingCapture != null;
        bool hasMemory = TownMemory.Initial != null;
        if (endingBefore != null)
        {
            endingBefore.gameObject.SetActive(hasMemory);
            endingBefore.texture = hasMemory ? TownMemory.Initial : null;
            endingBefore.color = hasMemory ? Color.white : Color.clear;
        }
        if (hasMemory) StartCoroutine(MemoryLabelRoutine());
        StartCoroutine(FadeImage(endingBarTop, 0.82f, 1.2f));
        StartCoroutine(FadeImage(endingBarBottom, 0.82f, 1.2f));

        bool isTrue = kind == "true";
        bool isBad = kind == "bad";
        bool hasCg = false;
        bool fullScene = false;
        if (hasCapture)
        {
            Texture2D cg = Resources.Load<Texture2D>("Ending/ending_" + kind + "_full");
            fullScene = cg != null;
            if (cg == null) cg = Resources.Load<Texture2D>("Ending/ending_" + kind + "_cg");
            if (cg == null) cg = Resources.Load<Texture2D>("Ending/ending_" + kind + "_bg");
            if (cg != null)
            {
                endingBackground.texture = cg;
                endingBackground.color = new Color(1f, 1f, 1f, 0f);
                hasCg = true;
            }
        }
        if (!hasCg)
        {
            if (hasCapture)
            {
                Color sceneTint = isTrue ? new Color(1f, 0.92f, 0.78f)
                                : isBad ? new Color(0.62f, 0.6f, 0.58f)
                                : new Color(0.72f, 0.82f, 1f);
                endingBackground.texture = endingCapture;
                endingBackground.color = new Color(sceneTint.r, sceneTint.g, sceneTint.b, 0f);
            }
            else
            {
                Color fallback = isTrue ? new Color(0.34f, 0.27f, 0.16f)
                               : isBad ? new Color(0.14f, 0.13f, 0.12f)
                               : new Color(0.1f, 0.14f, 0.22f);
                endingBackground.texture = null;
                endingBackground.color = new Color(fallback.r, fallback.g, fallback.b, 0f);
            }
        }
        if (hasMemory && hasCg)
        {
            // 独立一幕：先单独停留“第一日”岛景，再淡入结局 CG
            StartCoroutine(RevealCgAfterMemory(2.2f, 1.4f));
            StartCoroutine(FadeMemoryOut(1.2f, 2.2f));
        }
        else
        {
            StartCoroutine(FadeImage(endingBackground, 1f, hasCg ? 2.0f : 1.2f));
            if (hasMemory) StartCoroutine(FadeMemoryOut(1.6f));
        }

        // 故事期只用下方渐变托字幕，不再压整屏色罩
        endingGradient.color = new Color(0.02f, 0.02f, 0.03f, 0f);
        StartCoroutine(FadeImage(endingGradient, fullScene ? 0.22f : 0.56f, 1.8f));

        endingKiraScale = 0.60f;
        endingReflectionAlpha = isBad ? 0f : 0.17f;
        endingKiraPos = new Vector2(-660f, -40f);
        endingKiraNamePos = new Vector2(-660f, -392f);
        endingZoom = fullScene ? 1f : isTrue ? 1.02f : isBad ? 1.04f : 1f;
        // 结局优先用整张重绘立绘；场景 Kira 可能在终局被隐藏，先取图再判断可见
        string fullName = isTrue ? "relieved" : isBad ? "cold" : "happy";
        bool kiraOk = Day10R7.R7Day10Flow.KiraAllowed;
        Sprite fullPortrait = kiraOk ? Resources.Load<Sprite>("Kira/ExprFull_" + fullName) : null;
        if (fullPortrait != null && endingKira != null)
        {
            endingKira.sprite = fullPortrait;
            if (endingKiraReflection != null) endingKiraReflection.sprite = fullPortrait;
        }
        bool showKira = kiraOk && endingKira != null && endingKira.sprite != null;
        if (!kiraOk && endingKira != null) endingKira.gameObject.SetActive(false);
        if (endingKira != null)
        {
            endingKira.gameObject.SetActive(showKira);
            endingKira.color = isBad ? new Color(0.82f, 0.84f, 0.88f, 0.94f) : Color.white;
            endingKira.rectTransform.anchoredPosition = endingKiraPos + new Vector2(0f, -26f);
            if (endingKiraGroup != null) endingKiraGroup.alpha = 0f;
        }
        if (endingGroundShadow != null)
            endingGroundShadow.color = new Color(0.06f, 0.04f, 0.03f, 0f);
        if (endingKiraReflection != null)
            endingKiraReflection.color = new Color(0.7f, 0.8f, 0.9f, 0f);
        if (endingGlow != null)
        {
            endingGlow.color = isTrue ? new Color(1f, 0.84f, 0.55f, 0.28f)
                             : isBad ? new Color(0.85f, 0.24f, 0.14f, 0.18f)
                             : new Color(1f, 0.88f, 0.68f, 0.18f);
            endingGlowBaseAlpha = endingGlow.color.a;
            Color gc = endingGlow.color;
            gc.a = 0f;
            endingGlow.color = gc;
        }

        endingFullScene = fullScene;
        endingAtmosphere = fullScene && !isBad;
        endingLanternBase = fullScene && !isTrue && !isBad ? 0.16f : 0f;
        endingSunBase = fullScene && isTrue ? 0.20f : 0f;
        if (endingLanternA != null)
            endingLanternA.color = new Color(1f, 0.74f, 0.42f, 0f);
        if (endingLanternB != null)
            endingLanternB.color = new Color(1f, 0.62f, 0.32f, 0f);
        if (endingSunGlow != null)
            endingSunGlow.color = new Color(1f, 0.86f, 0.58f, 0f);
        if (endingHaze != null)
        {
            endingHaze.color = !endingAtmosphere ? Color.clear
                            : isTrue ? new Color(0.72f, 0.86f, 1f, 0.10f)
                            : new Color(1f, 0.83f, 0.58f, 0.07f);
        }
        if (showKira)
        {
            if (isTrue)
            {
                KiraExpression.SetExpression(KiraExpression.State.TurnedAway);
                StartCoroutine(TrueEndingExpression());
            }
            else
            {
                KiraExpression.SetExpression(isBad ? KiraExpression.State.TurnedAway : KiraExpression.State.Relieved);
            }
            if (fullPortrait != null)
            {
                if (endingKiraExpression != null) endingKiraExpression.enabled = false;
                if (endingKiraMouth != null) endingKiraMouth.enabled = false;
                foreach (Transform child in endingKira.transform)
                    if (child.name.StartsWith("Kira") || child.name == "MouthPatch")
                        child.gameObject.SetActive(false);
            }
            if (!fullScene) StartCoroutine(FadeEndingKira(1.1f));
        }
        if (endingKiraName != null)
        {
            endingKiraName.gameObject.SetActive(showKira && !fullScene);
            endingKiraName.color = new Color(0.86f, 0.8f, 0.7f);
            endingKiraName.alpha = 0f;
        }
        if (!kiraOk) endingKiraLine.alpha = 0f;

        Color storyInk = new Color(0.96f, 0.94f, 0.88f);
        Color storyMuted = new Color(0.78f, 0.73f, 0.64f);
        endingKicker.color = storyMuted;
        endingTitle.color = storyInk;
        endingBody.color = storyInk;
        endingKiraLine.color = storyMuted;
        endingDivider.color = new Color(1f, 0.95f, 0.85f, 0.32f);
        ApplyOutline(endingTitle);
        ApplyOutline(endingBody);
        ApplyOutline(endingKiraLine);
        ApplyOutline(endingKicker);
        endingKicker.alpha = 0f;
        endingTitle.alpha = 0f;
        endingBody.alpha = 0f;
        endingKiraLine.alpha = 0f;
        Color dividerColor = endingDivider.color;
        dividerColor.a = 0f;
        endingDivider.color = dividerColor;
        if (endingStoryBacking != null)
        {
            endingStoryBacking.color = new Color(0.02f, 0.02f, 0.03f, 0f);
            StartCoroutine(FadeImage(endingStoryBacking, fullScene ? 0f : 0.55f, 1.0f));
        }
        if (endingTitleShade != null)
        {
            endingTitleShade.color = new Color(0.02f, 0.02f, 0.03f, 0f);
            StartCoroutine(FadeImage(endingTitleShade, fullScene ? 0.30f : 0.34f, 1.0f));
        }

        Color statsInk = new Color(0.28f, 0.22f, 0.17f);
        Color statsMuted = new Color(0.45f, 0.38f, 0.3f);
        endingStatsTitle.color = statsInk;
        endingStatsTitle.alpha = 0f;
        endingRecapLabel.color = statsMuted;
        endingRecapLabel.alpha = 0f;
        endingRecap.color = statsMuted;
        endingRecap.alpha = 0f;
        endingStats.color = new Color(0.36f, 0.31f, 0.25f);
        endingStats.alpha = 0f;
        endingStats2.color = new Color(0.36f, 0.31f, 0.25f);
        endingStats2.alpha = 0f;
        endingRecapBg.sprite = UiTheme19.Active.Panel;
        endingRecapBg.type = Image.Type.Sliced;
        endingRecapBg.color = new Color(1f, 1f, 1f, 0f);

        KiraLineEvent endEvent = isTrue ? KiraLineEvent.TrueEnd
                              : isBad ? KiraLineEvent.BadEnd
                              : KiraLineEvent.GoodEnd;
        KiraLine endLine = kiraOk ? KiraLineBank.Pick(endEvent, 10) : null;
        lastKiraLine = endEvent;
        endingTitle.text = isTrue ? "真结局" : isBad ? "坏结局" : "好结局";
        endingBody.text = narrative;
        endingKiraLine.text = kiraOk ? ("琪拉：" + (endLine != null ? endLine.Text : "")) : "";

        string recap = SuggestionTracker.BuildEndingLine();
        endingRecap.text = string.IsNullOrEmpty(recap) ? "她什么都没说。" : recap;

        int buildingCount = 0;
        int roads = 0;
        int farms = 0;
        if (BuildManager.Instance != null && BuildManager.Instance.GetGrid() != null)
        {
            foreach (PlacedObject o in BuildManager.Instance.GetGrid().GetAllPlacedObjects())
            {
                var data = o.GetBuildingData();
                if (o.GetInstance() == null || data == null) continue;
                if (data.buildingType == BuildingType.Road) roads++;
                else if (data.buildingType == BuildingType.Farmland) farms++;
                else buildingCount++;
            }
        }
        GameManager gm = GameManager.Instance;
        int day = gm != null ? gm.day : 10;
        int population = gm != null ? gm.population : 0;
        int money = gm != null ? gm.money : 0;
        int alive = FinaleManager.Instance != null ? FinaleManager.Instance.activeBuildings.Count : buildingCount;
        int spawned = FinaleManager.Instance != null ? FinaleManager.Instance.TotalSpawned : 0;
        int killed = FinaleManager.Instance != null
            ? Mathf.Max(0, spawned - FinaleManager.Instance.activeMonsters.Count) : 0;
        // 结束时建筑已被销毁，基数要用开战时的总数
        int battleBuildings = FinaleManager.Instance != null
            ? Mathf.Max(FinaleManager.Instance.TotalBuildings, buildingCount) : buildingCount;
        string statsLeft, statsRight;
        if (!Day10R7.R7FinaleStats.TryFill(day, population, money, buildingCount, roads, farms, out statsLeft, out statsRight))
            MobileUIR5.R5EndingStats.Fill(day, population, money, buildingCount, roads, farms,
                alive, spawned, killed, battleBuildings, out statsLeft, out statsRight);
        endingStats.text = statsLeft;
        endingStats2.text = statsRight;

        SetupEndingMotes(isBad, isTrue);

        var buttonGroup = endingRoot.transform.Find("回到主菜单_Button");
        if (buttonGroup != null)
        {
            var cg = buttonGroup.GetComponent<CanvasGroup>();
            if (cg == null) cg = buttonGroup.gameObject.AddComponent<CanvasGroup>();
            cg.alpha = 0f;
            cg.interactable = false;
            cg.blocksRaycasts = false;
            var buttonImage = buttonGroup.GetComponent<Image>();
            Color plate = Color.white;
            Color plateHover = new Color(1f, 0.96f, 0.86f);
            if (buttonImage != null)
            {
                buttonImage.sprite = UiTheme19.Active.Button;
                buttonImage.type = Image.Type.Sliced;
                buttonImage.color = plate;
            }
            var feedback = buttonGroup.GetComponent<MenuButtonFeedback>();
            if (feedback != null) feedback.Initialize(1.04f, 0.97f, plate, plateHover);
            var buttonLabel = buttonGroup.GetComponentInChildren<TMP_Text>(true);
            if (buttonLabel != null) buttonLabel.color = UiTheme19.Active.Ink;
        }

        StartCoroutine(FadeText(endingKicker, 1f, 0.9f));
        StartCoroutine(FadeImage(endingDivider, 0.32f, 0.9f));
        if (endingKiraName != null && endingKiraName.gameObject.activeSelf)
            StartCoroutine(FadeText(endingKiraName, 1f, 0.9f));
        yield return FadeText(endingTitle, 1f, 1.1f);

        yield return new WaitForSecondsRealtime(0.3f);
        yield return FadeText(endingBody, 1f, 0.9f);
        StartCoroutine(FadeText(endingKiraLine, 1f, 0.7f));

        float lineHold = 3.4f;
        if (kiraOk && endLine != null)
        {
            KiraVoice.PlayFor(endLine.Text);
            AudioClip clip = KiraVoice.GetClip(endLine.Text);
            if (clip != null) lineHold = Mathf.Max(lineHold, clip.length + 0.8f);
        }
        float readHold = Mathf.Clamp(narrative.Length * 0.09f, 3.4f, 9f);
        yield return new WaitForSecondsRealtime(Mathf.Max(lineHold, readHold));

        // 剧情与结算分开：先收故事文字，再升起统计纸
        StartCoroutine(FadeText(endingTitle, 0f, 0.5f));
        StartCoroutine(FadeText(endingKicker, 0f, 0.5f));
        StartCoroutine(FadeText(endingBody, 0f, 0.6f));
        StartCoroutine(FadeText(endingKiraLine, 0f, 0.5f));
        StartCoroutine(FadeImage(endingDivider, 0f, 0.5f));
        StartCoroutine(FadeImage(endingStoryBacking, 0f, 0.6f));
        if (endingTitleShade != null) StartCoroutine(FadeImage(endingTitleShade, 0f, 0.6f));
        yield return new WaitForSecondsRealtime(0.7f);

        if (hasCapture)
        {
            // 结局第三段：让玩家先看见自己建/失去的岛，再进统计
            endingBackground.texture = endingCapture;
            endingBackground.color = new Color(1f, 1f, 1f, 0f);
            StartCoroutine(FadeImage(endingBackground, 1f, 1f));
            endingKicker.fontSize = 30f;
            endingKicker.text = isTrue ? "重 生 的 岛" : isBad ? "你 失 去 的 岛" : "你 守 住 的 岛";
            endingKicker.alpha = 0f;
            yield return FadeText(endingKicker, 1f, 0.8f);
            yield return new WaitForSecondsRealtime(4f);
            StartCoroutine(FadeText(endingKicker, 0f, 0.6f));
            StartCoroutine(FadeImage(endingBackground, 0.35f, 0.8f));
            StartCoroutine(FadeImage(endingGradient, 0.78f, 0.8f));
            yield return new WaitForSecondsRealtime(0.9f);
        }
        else
        {
            StartCoroutine(FadeImage(endingBackground, 0f, 0.7f));
            StartCoroutine(FadeImage(endingGradient, 0.92f, 0.7f));
        }
        StartCoroutine(FadeImage(endingRecapBg, 1f, 0.8f));
        StartCoroutine(FadeText(endingStatsTitle, 1f, 0.8f));
        StartCoroutine(FadeText(endingRecapLabel, 1f, 0.8f));
        yield return FadeText(endingRecap, 1f, 0.8f);
        StartCoroutine(FadeText(endingStats, 1f, 0.6f));
        StartCoroutine(FadeText(endingStats2, 1f, 0.6f));

        yield return new WaitForSecondsRealtime(0.35f);
        if (buttonGroup != null)
        {
            var cg = buttonGroup.GetComponent<CanvasGroup>();
            cg.interactable = true;
            cg.blocksRaycasts = true;
            float t = 0f;
            while (t < 0.6f)
            {
                t += Time.unscaledDeltaTime;
                cg.alpha = Mathf.Clamp01(t / 0.6f);
                yield return null;
            }
        }

        while (!returnClicked) yield return new WaitForSecondsRealtime(0.1f);

        ReleaseCapture();
        ReleaseMemory();
        endingRoot.SetActive(false);
    }

    private IEnumerator FadeMemoryOut(float duration, float delay = 0.6f)
    {
        yield return new WaitForSecondsRealtime(delay);
        float start = endingBefore != null ? endingBefore.color.a : 0f;
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            if (endingBefore == null) yield break;
            Color c = endingBefore.color;
            c.a = Mathf.Lerp(start, 0f, Mathf.Clamp01(t / duration));
            endingBefore.color = c;
            yield return null;
        }
        if (endingBefore != null)
        {
            endingBefore.gameObject.SetActive(false);
            endingBefore.texture = null;
        }
    }

    private IEnumerator FadeEndingKira(float duration)
    {
        if (endingKira == null) yield break;
        Vector2 from = endingKira.rectTransform.anchoredPosition;
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / duration));
            if (endingKiraGroup != null) endingKiraGroup.alpha = k;
            endingKira.rectTransform.anchoredPosition = Vector2.Lerp(from, endingKiraPos, k);
            if (endingGroundShadow != null)
                endingGroundShadow.color = new Color(0.06f, 0.04f, 0.03f, 0.28f * k);
            if (endingKiraReflection != null)
                endingKiraReflection.color = new Color(0.7f, 0.8f, 0.9f, endingReflectionAlpha * k);
            if (endingGlow != null)
            {
                Color c = endingGlow.color;
                c.a = endingGlowBaseAlpha * k;
                endingGlow.color = c;
            }
            yield return null;
        }
        if (endingKiraGroup != null) endingKiraGroup.alpha = 1f;
    }

    private IEnumerator MemoryLabelRoutine()
    {
        endingMemoryLabel.alpha = 0f;
        yield return FadeText(endingMemoryLabel, 1f, 0.6f);
        yield return new WaitForSecondsRealtime(0.9f);
        yield return FadeText(endingMemoryLabel, 0f, 0.6f);
    }

    private IEnumerator RevealCgAfterMemory(float hold, float fade)
    {
        yield return new WaitForSecondsRealtime(hold);
        yield return FadeImage(endingBackground, 1f, fade);
    }

    private IEnumerator TrueEndingExpression()
    {
        yield return new WaitForSecondsRealtime(0.6f);
        KiraExpression.SetExpression(KiraExpression.State.Tearful);
    }

    private void CalmWorldForEnding()
    {
        calmWorld = true;
        if (worldTint != null) worldTint.color = new Color(1f, 0.92f, 0.82f, 0.03f);
        Camera cam = Camera.main;
        if (cam != null)
        {
            var grade = cam.GetComponent<Day1ColorGrade>();
            if (grade != null) grade.SetProfile(0);
            // 结局岛景按实际建筑范围取景，避免固定裁切只拍到半个城镇
            Bounds b = default;
            bool hasBounds = false;
            foreach (BuildingInstance instance in FindObjectsOfType<BuildingInstance>())
            {
                var renderer = instance != null ? instance.GetComponent<Renderer>() : null;
                if (renderer == null) continue;
                if (!hasBounds) { b = renderer.bounds; hasBounds = true; }
                else b.Encapsulate(renderer.bounds);
            }
            if (hasBounds)
            {
                float aspect = Mathf.Max(0.1f, cam.aspect);
                float size = Mathf.Clamp(Mathf.Max(b.extents.y, b.extents.x / aspect) * 1.12f, 3.2f, 7f);
                cam.transform.position = new Vector3(b.center.x, b.center.y, -10f);
                cam.orthographicSize = size;
            }
            else
            {
                cam.transform.position = new Vector3(1.1f, 0.2f, -10f);
                cam.orthographicSize = 5.4f;
            }
            cam.backgroundColor = new Color(0.74f, 0.66f, 0.58f, 1f);
        }
        foreach (BuildingBurnFlicker burn in FindObjectsOfType<BuildingBurnFlicker>())
        {
            if (burn != null) burn.SetBurning(false);
        }
    }

    private void CaptureIsland()
    {
        ReleaseCapture();
        Camera cam = Camera.main;
        if (cam == null) return;

        RenderTexture previousTarget = cam.targetTexture;
        Color previousBackground = cam.backgroundColor;
        try
        {
            var rt = new RenderTexture(1920, 1080, 16, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
            {
                name = "FinaleIslandCapture"
            };
            if (!rt.Create())
            {
                Destroy(rt);
                return;
            }

            // 场景天空 alpha 为 0，截图里要补成不透明，否则 RawImage 会透出实时画面
            cam.backgroundColor = new Color(previousBackground.r, previousBackground.g, previousBackground.b, 1f);
            cam.targetTexture = rt;
            cam.Render();

            endingCapture = rt;
            if (endingBackground != null) endingBackground.texture = rt;
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("终局截图失败，回退纯色: " + e.Message);
            ReleaseCapture();
        }
        finally
        {
            cam.targetTexture = previousTarget;
            cam.backgroundColor = previousBackground;
        }
    }

    public void ReleaseCapture()
    {
        if (endingBackground != null) endingBackground.texture = null;
        if (endingCapture != null)
        {
            endingCapture.Release();
            Destroy(endingCapture);
            endingCapture = null;
        }
    }

    private void ReleaseMemory()
    {
        if (endingBefore != null)
        {
            endingBefore.texture = null;
            endingBefore.gameObject.SetActive(false);
        }
        TownMemory.Release();
    }

    private void OnDestroy()
    {
        ReleaseCapture();
        ReleaseMemory();
    }

    private static void SyncBacking(Image backing, TMP_Text text, float baseAlpha)
    {
        if (backing == null || text == null) return;
        bool visible = text.alpha > 0.01f && text.gameObject.activeSelf;
        if (backing.gameObject.activeSelf != visible) backing.gameObject.SetActive(visible);
        if (!visible) return;
        Color color = backing.color;
        color.a = baseAlpha * text.alpha;
        backing.color = color;
    }

    private static IEnumerator FadeImage(Graphic img, float target, float duration)
    {
        float start = img.color.a;
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            Color c = img.color;
            c.a = Mathf.Lerp(start, target, Mathf.Clamp01(t / duration));
            img.color = c;
            yield return null;
        }
    }

    private static IEnumerator FadeText(TMP_Text text, float target, float duration)
    {
        float start = text.alpha;
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            text.alpha = Mathf.Lerp(start, target, Mathf.Clamp01(t / duration));
            yield return null;
        }
        text.alpha = target;
    }
}
