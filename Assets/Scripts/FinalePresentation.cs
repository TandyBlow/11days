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
    private Image finaleKiraSign;
    private bool reversalShown;
    private bool closeUpActive;
    private Coroutine closeUpRoutine;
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
    private RenderTexture endingCapture;
    private Image endingKira;
    private TextMeshProUGUI endingKiraName;
    private Image endingGlow;
    private TextMeshProUGUI endingKicker;
    private TextMeshProUGUI endingTitle;
    private Image endingDivider;
    private TextMeshProUGUI endingBody;
    private TextMeshProUGUI endingKiraLine;
    private Image endingRecapBg;
    private TextMeshProUGUI endingRecapLabel;
    private TextMeshProUGUI endingRecap;
    private TextMeshProUGUI endingStats;
    private TextMeshProUGUI endingMemoryLabel;
    private float endingZoom = 1f;
    private float endingKiraScale = 0.56f;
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
    }

    private void BuildWorldTint()
    {
        var rt = UiKit.CreateRect("WorldTint", transform);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        worldTint = UiKit.AddImage(rt, null, new Color(1f, 0.63f, 0.24f, 0f));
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
                float a = Mathf.SmoothStep(0.30f, 1f, d) * 0.72f;
                px[y * 256 + x] = new Color(0.22f, 0.015f, 0.02f, a);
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
            new Vector2(880f, 108f), waveTitleBackingOpacity);
        waveTitle = UiKit.CreateText(transform, "WaveTitle", "", 70f, new Vector2(0f, 360f),
            new Vector2(900f, 96f), new Color(1f, 0.86f, 0.76f));
        waveTitle.enableWordWrapping = false;
        waveTitle.alpha = 0f;
        ApplyOutline(waveTitle);

        waveSubBackingOpacity = 0.45f;
        waveSubBacking = BuildBacking("WaveSubBacking", new Vector2(0f, 300f),
            new Vector2(560f, 52f), waveSubBackingOpacity);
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
        if (waveRoutine != null) StopCoroutine(waveRoutine);
        waveTitle.alpha = 0f;
        waveSub.text = $"下一波 · 影子 {count} 只";
        waveSub.alpha = 0.9f;
    }

    /// <summary>波次标题：第 N 波 / 影子数量。</summary>
    public void ShowWaveBanner(int wave, int waves, int count)
    {
        if (waveTitle == null) return;
        if (waveRoutine != null) StopCoroutine(waveRoutine);
        waveRoutine = StartCoroutine(WaveBannerRoutine(wave, waves, count));
    }

    private IEnumerator WaveBannerRoutine(int wave, int waves, int count)
    {
        waveTitle.text = waves > 1 ? $"第 {wave} 波" : "最后的夜";
        waveSub.text = $"影子 {count} 只";
        waveTitle.alpha = 0f;
        waveSub.alpha = 0f;

        yield return FadeText(waveTitle, 1f, 0.28f);
        yield return FadeText(waveSub, 1f, 0.22f);
        yield return new WaitForSecondsRealtime(1.2f);
        yield return FadeText(waveSub, 0f, 0.35f);
        yield return FadeText(waveTitle, 0f, 0.45f);
    }

    public void Begin()
    {
        ShowFinaleKira();
        StartCoroutine(FadeImage(vignette, 1f, 1.2f));
        StartCoroutine(WorldTintRoutine());
        StartCoroutine(IntroSequence());
    }

    private void ShowFinaleKira()
    {
        if (finaleKiraRoot == null) return;
        finaleKiraRoot.localScale = Vector3.one * FinaleKiraScale;
        finaleKiraRoot.gameObject.SetActive(true);
        KiraExpression.SetExpression(KiraMood.Expression);
    }

    private void HideFinaleKira()
    {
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
            var portrait = finaleKiraRoot.GetComponent<Image>();
            if (portrait != null)
            {
                // 换成举牌姿势：她用来劝你的木牌，现在成了灾难的注脚
                if (finaleKiraSign != null && finaleKiraSign.sprite != null) portrait.sprite = finaleKiraSign.sprite;
                portrait.color = new Color(0.82f, 0.86f, 0.98f, 1f);
            }
        }
        if (finaleKiraRoot != null && closeUpRoutine == null)
        {
            closeUpRoutine = StartCoroutine(ReversalCloseUp());
        }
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
        Color amber = new Color(1f, 0.63f, 0.24f, 0.06f);
        Color ember = new Color(0.9f, 0.22f, 0.08f, 0.10f);
        Color dawn = new Color(1f, 0.86f, 0.62f, 0.08f);
        Color skyAmber = new Color(0.55f, 0.36f, 0.22f);
        Color skyEmber = new Color(0.26f, 0.1f, 0.07f);
        Color skyDawn = new Color(0.72f, 0.62f, 0.52f);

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

        timer = 0f;
        while (timer < 20f)
        {
            if (calmWorld) yield break;
            timer += Time.deltaTime;
            float k = Mathf.Clamp01(timer / 20f);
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

    public void HideBattleHud()
    {
        if (battleChipRoot != null) battleChipRoot.gameObject.SetActive(false);
        WorldHealthBar.HideAll();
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

        endingBarTop = MakeEndingBar(root, 500f);
        endingBarBottom = MakeEndingBar(root, -500f);

        endingMemoryLabel = UiKit.CreateText(root, "MemoryLabel", "第一日", 28f,
            new Vector2(0f, 398f), new Vector2(320f, 44f), new Color(0.95f, 0.88f, 0.76f, 1f));
        endingMemoryLabel.enableWordWrapping = false;
        endingMemoryLabel.alpha = 0f;

        BuildEndingMotes(root);
        BuildEndingKira(root);

        endingKicker = UiKit.CreateText(root, "Kicker", "第 十 一 日 · 结 局", 24f,
            new Vector2(0f, 330f), new Vector2(900f, 40f), new Color(0.72f, 0.67f, 0.6f));
        endingKicker.characterSpacing = 6f;
        endingKicker.enableWordWrapping = false;

        endingTitle = UiKit.CreateText(root, "EndTitle", "", 76f, new Vector2(0f, 258f), new Vector2(1000f, 110f));
        endingTitle.enableWordWrapping = false;

        var dividerRT = UiKit.CreateRect("Divider", root);
        dividerRT.anchoredPosition = new Vector2(0f, 186f);
        dividerRT.sizeDelta = new Vector2(260f, 2f);
        endingDivider = UiKit.AddImage(dividerRT, null, new Color(1f, 1f, 1f, 0.3f));
        endingDivider.raycastTarget = false;

        endingBody = UiKit.CreateText(root, "EndBody", "", 33f, new Vector2(0f, 96f), new Vector2(1100f, 180f),
            new Color(0.9f, 0.87f, 0.8f));
        endingBody.lineSpacing = 14f;

        endingKiraLine = UiKit.CreateText(root, "KiraLine", "", 27f, new Vector2(0f, -24f),
            new Vector2(1100f, 50f), new Color(0.72f, 0.66f, 0.58f));
        endingKiraLine.enableWordWrapping = false;

        var recapBgRT = UiKit.CreateRect("RecapPanel", root);
        recapBgRT.anchoredPosition = new Vector2(0f, -190f);
        recapBgRT.sizeDelta = new Vector2(1120f, 200f);
        endingRecapBg = UiKit.AddImage(recapBgRT, UiKit.PanelSprite, new Color(1f, 1f, 1f, 0.05f));
        endingRecapBg.raycastTarget = false;

        endingRecapLabel = UiKit.CreateText(root, "RecapLabel", "她说过的话", 22f, new Vector2(0f, -112f),
            new Vector2(1000f, 30f), new Color(0.64f, 0.58f, 0.5f));
        // 多了一行听劝计数，缩字号避免压到统计行
        endingRecap = UiKit.CreateText(root, "EndRecap", "", 23f, new Vector2(0f, -192f),
            new Vector2(1020f, 130f), new Color(0.68f, 0.62f, 0.54f));
        endingRecap.lineSpacing = 6f;
        endingStats = UiKit.CreateText(root, "Stats", "", 20f, new Vector2(0f, -272f),
            new Vector2(1000f, 28f), new Color(0.55f, 0.5f, 0.44f));

        var button = UiKit.CreateButton(root, "回到主菜单", new Vector2(320f, 84f), new Vector2(0f, -398f), () =>
        {
            returnClicked = true;
            AudioManager.PlaySfx("ui_click", 0.9f);
        }, 30f);
        var label = button.GetComponentInChildren<TextMeshProUGUI>();
        if (label != null) label.color = UiKit.Ink;

        root.gameObject.SetActive(false);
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
        glowRT.anchoredPosition = new Vector2(-780f, 40f);
        glowRT.sizeDelta = new Vector2(980f, 980f);
        var glow = UiKit.AddImage(glowRT, UiKit.DotSprite, new Color(1f, 0.9f, 0.74f, 0.07f));
        glow.raycastTarget = false;

        var rt = UiKit.CreateRect("EndingKira", root);
        rt.anchoredPosition = new Vector2(-780f, -20f);
        rt.sizeDelta = new Vector2(649f, 1009f);
        rt.localScale = Vector3.one * 0.56f;
        endingKira = UiKit.AddImage(rt, portrait, Color.white);
        endingKira.raycastTarget = false;
        KiraMouth.Attach(endingKira);
        if (portrait != null) rt.gameObject.AddComponent<KiraExpression>();

        endingKiraName = UiKit.CreateText(root, "EndingKiraName", "琪拉", 26f,
            new Vector2(-780f, -352f), new Vector2(200f, 36f), new Color(0.9f, 0.82f, 0.7f));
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

        if (endingGlow != null)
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
        // 好/真结局先把火熄掉再截岛景，否则幸存城镇看起来仍在燃烧
        if (kind != "bad")
        {
            CalmWorldForEnding();
            yield return null;
        }
        yield return new WaitForEndOfFrame();
        CaptureIsland();

        endingRoot.SetActive(true);
        endingRoot.transform.SetAsLastSibling();

        // 开局岛景 → 现在的岛：先看“第一日”，再淡入被毁的第十日
        bool hasMemory = TownMemory.Initial != null;
        if (endingBefore != null)
        {
            endingBefore.gameObject.SetActive(hasMemory);
            endingBefore.texture = hasMemory ? TownMemory.Initial : null;
            endingBefore.color = hasMemory ? Color.white : Color.clear;
        }
        StartCoroutine(FadeImage(endingBarTop, 0.82f, 1.2f));
        StartCoroutine(FadeImage(endingBarBottom, 0.82f, 1.2f));
        if (hasMemory) StartCoroutine(MemoryLabelRoutine());

        bool isTrue = kind == "true";
        bool isBad = kind == "bad";
        // 三种结局各用一套构图：坏结局退远、压暗；真结局靠近、放大
        endingKiraScale = isTrue ? 0.58f : isBad ? 0.50f : 0.56f;
        endingKiraPos = isTrue ? new Vector2(-770f, -16f)
                      : isBad ? new Vector2(-820f, -36f)
                      : new Vector2(-780f, -20f);
        endingKiraNamePos = new Vector2(endingKiraPos.x, endingKiraPos.y - 332f);
        endingZoom = isTrue ? 1.02f : isBad ? 0.95f : 1f;
        if (endingKira != null) endingKira.rectTransform.anchoredPosition = endingKiraPos;
        if (endingKiraName != null) endingKiraName.rectTransform.anchoredPosition = endingKiraNamePos;
        // 捕获失败时用纯色兜底，保证不是黑屏
        Color fallback = isTrue
            ? new Color(0.34f, 0.27f, 0.16f)
            : isBad
                ? new Color(0.14f, 0.13f, 0.12f)
                : new Color(0.1f, 0.14f, 0.22f);
        bool hasCapture = endingBackground.texture != null;
        Color tint = isTrue ? new Color(1f, 0.92f, 0.78f)
                   : isBad ? new Color(0.62f, 0.6f, 0.58f)
                   : new Color(0.72f, 0.82f, 1f);
        // 三种结局各用一张独立 CG；没有 CG 时退回玩家岛景截图
        Texture2D endingCg = hasCapture
            ? Resources.Load<Texture2D>("Ending/ending_" + kind + "_bg")
            : null;
        if (endingCg != null)
        {
            endingBackground.texture = endingCg;
            tint = Color.white;
        }
        Color bg = hasCapture ? tint : fallback;
        endingBackground.color = new Color(bg.r, bg.g, bg.b, 0f);
        // 真结局用暖色亮渐变托住深色字，其余用暗渐变
        endingGradient.color = isTrue
            ? new Color(0.98f, 0.9f, 0.74f, 1f)
            : isBad
                ? new Color(0f, 0f, 0f, 1f)
                : new Color(0.05f, 0.09f, 0.16f, 0.82f);
        StartCoroutine(FadeImage(endingBackground, 1f, 2.2f));

        Color ink = isTrue ? new Color(0.3f, 0.26f, 0.2f) : new Color(0.92f, 0.9f, 0.84f);
        Color muted = isTrue ? new Color(0.45f, 0.39f, 0.32f) : new Color(0.7f, 0.64f, 0.55f);
        endingTitle.color = ink;
        endingKicker.color = muted;
        endingDivider.color = new Color(ink.r, ink.g, ink.b, 0.32f);
        endingBody.color = ink;
        endingKiraLine.color = muted;
        endingRecapBg.color = isTrue ? new Color(0.55f, 0.45f, 0.35f, 0.10f) : new Color(1f, 1f, 1f, 0.05f);
        endingRecapLabel.color = muted;
        endingRecap.color = muted;
        endingStats.color = muted;
        endingGlow.color = isTrue ? new Color(1f, 0.84f, 0.55f, 0.30f)
                         : isBad ? new Color(0.85f, 0.18f, 0.12f, 0.24f)
                         : new Color(0.55f, 0.7f, 1f, 0.18f);
        endingGlowBaseAlpha = endingGlow.color.a;

        bool showKira = endingKira != null && endingKira.sprite != null;
        if (endingKira != null)
        {
            endingKira.gameObject.SetActive(showKira);
            endingKira.color = new Color(1f, 1f, 1f, isBad ? 0.82f : 0.94f);
        }
        if (endingKiraName != null)
        {
            endingKiraName.gameObject.SetActive(showKira);
            endingKiraName.color = muted;
            endingKiraName.alpha = 0f;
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
        }

        KiraLineEvent endEvent = isTrue ? KiraLineEvent.TrueEnd
                              : isBad ? KiraLineEvent.BadEnd
                              : KiraLineEvent.GoodEnd;
        KiraLine endLine = KiraLineBank.Pick(endEvent, 10);
        lastKiraLine = endEvent;
        endingTitle.text = isTrue ? "真结局" : isBad ? "坏结局" : "好结局";
        endingBody.text = narrative;
        endingKiraLine.text = "琪拉：" + (endLine != null ? endLine.Text : "");
        if (endLine != null) KiraVoice.PlayFor(endLine.Text);

        string recap = SuggestionTracker.BuildEndingLine();
        endingRecap.text = string.IsNullOrEmpty(recap) ? "她什么都没说。" : recap;
        // 卡片跟着文字收窄，短句不再撑出一大块空面板
        if (endingRecapBg != null)
        {
            Vector2 pref = endingRecap.GetPreferredValues(endingRecap.text, 1020f, 0f);
            ((RectTransform)endingRecapBg.transform).sizeDelta = new Vector2(
                Mathf.Clamp(pref.x + 90f, 380f, 1060f),
                Mathf.Clamp(pref.y + 56f, 96f, 170f));
        }

        int buildingCount = 0;
        if (BuildManager.Instance != null && BuildManager.Instance.GetGrid() != null)
        {
            buildingCount = BuildManager.Instance.GetGrid().GetAllPlacedObjects().Count(o =>
            {
                var data = o.GetBuildingData();
                return o.GetInstance() != null && data != null
                       && data.buildingType != BuildingType.Road
                       && data.buildingType != BuildingType.Farmland;
            });
        }
        int day = GameManager.Instance != null ? GameManager.Instance.day : 10;
        int population = GameManager.Instance != null ? GameManager.Instance.population : 0;
        endingStats.text = $"第 {day} 日 · 建筑 {buildingCount} · 居民 {population}";

        SetupEndingMotes(isBad, isTrue);

        endingKicker.alpha = 0f;
        endingTitle.alpha = 0f;
        endingBody.alpha = 0f;
        endingKiraLine.alpha = 0f;
        endingRecapLabel.alpha = 0f;
        endingRecap.alpha = 0f;
        endingStats.alpha = 0f;
        Color dividerColor = endingDivider.color;
        dividerColor.a = 0f;
        endingDivider.color = dividerColor;
        Color recapBgColor = endingRecapBg.color;
        recapBgColor.a = 0f;
        endingRecapBg.color = recapBgColor;

        var buttonCanvasGroup = endingRoot.transform.Find("回到主菜单_Button");
        if (buttonCanvasGroup != null)
        {
            var cg = buttonCanvasGroup.GetComponent<CanvasGroup>();
            if (cg == null) cg = buttonCanvasGroup.gameObject.AddComponent<CanvasGroup>();
            cg.alpha = 0f;
            cg.interactable = false;
            cg.blocksRaycasts = false;
        }

        StartCoroutine(FadeText(endingKicker, 1f, 1.0f));
        StartCoroutine(FadeImage(endingDivider, 0.32f, 1.0f));
        if (endingKiraName != null && endingKiraName.gameObject.activeSelf) StartCoroutine(FadeText(endingKiraName, 1f, 0.9f));
        yield return FadeText(endingTitle, 1f, 1.2f);

        yield return new WaitForSecondsRealtime(0.45f);
        yield return FadeText(endingBody, 1f, 1.1f);
        StartCoroutine(FadeText(endingKiraLine, 1f, 0.8f));

        yield return new WaitForSecondsRealtime(0.55f);
        StartCoroutine(FadeImage(endingRecapBg, isTrue ? 0.10f : 0.05f, 0.8f));
        StartCoroutine(FadeText(endingRecapLabel, 1f, 0.8f));
        yield return FadeText(endingRecap, 1f, 1.0f);
        StartCoroutine(FadeText(endingStats, 1f, 0.6f));

        yield return new WaitForSecondsRealtime(0.35f);
        if (buttonCanvasGroup != null)
        {
            var cg = buttonCanvasGroup.GetComponent<CanvasGroup>();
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

    private IEnumerator MemoryLabelRoutine()
    {
        endingMemoryLabel.alpha = 0f;
        yield return FadeText(endingMemoryLabel, 1f, 0.6f);
        yield return new WaitForSecondsRealtime(1.2f);
        yield return FadeText(endingMemoryLabel, 0f, 0.9f);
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
            // 结局用一张更宽的岛景，和战斗近景分开
            cam.transform.position = new Vector3(1.1f, 0.2f, -10f);
            cam.orthographicSize = 5.4f;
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
            var rt = new RenderTexture(1280, 720, 16, RenderTextureFormat.ARGB32)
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
        bool visible = text.alpha > 0.01f;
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
