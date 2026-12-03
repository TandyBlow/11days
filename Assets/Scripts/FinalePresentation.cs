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
    private TextMeshProUGUI title;
    private TextMeshProUGUI subtitle;
    private TextMeshProUGUI waveTitle;
    private TextMeshProUGUI waveSub;
    private TextMeshProUGUI kiraTag;
    private Image subtitleBacking;
    private Image waveTitleBacking;
    private Image waveSubBacking;
    private Image kiraTagBacking;
    private float subtitleBackingOpacity;
    private float waveTitleBackingOpacity;
    private float waveSubBackingOpacity;
    private float kiraTagBackingOpacity;
    private Coroutine waveRoutine;
    private GameObject endingRoot;
    private Image endingBackground;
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
    private readonly List<Image> endingMotes = new List<Image>();
    private float endingMoteRise = 1f;
    private float endingGlowBaseAlpha;
    private bool returnClicked;
    private bool halfMonstersLine;
    private bool halfBuildingsLine;
    private float nextBattleLineTime;
    private float subtitleTimer;
    private Coroutine subtitleRoutine;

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
        BuildTitle();
        BuildWaveBanner();
        BuildEnding();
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

        subtitleBackingOpacity = 0.42f;
        subtitleBacking = BuildBacking("SubtitleBacking", new Vector2(0f, -420f),
            new Vector2(1200f, 110f), subtitleBackingOpacity);
        subtitle = UiKit.CreateText(transform, "Subtitle", "", 36f, new Vector2(0f, -420f),
            new Vector2(1180f, 100f), new Color(0.98f, 0.95f, 0.9f));
        subtitle.alpha = 0f;
        ApplyOutline(subtitle);

        kiraTagBackingOpacity = 0.5f;
        kiraTagBacking = BuildBacking("KiraTagBacking", new Vector2(0f, -350f),
            new Vector2(120f, 40f), kiraTagBackingOpacity);
        kiraTag = UiKit.CreateText(transform, "KiraTag", "琪拉", 24f, new Vector2(0f, -350f),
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
        StartCoroutine(FadeImage(vignette, 1f, 1.2f));
        StartCoroutine(IntroSequence());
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
        if (subtitleRoutine != null) StopCoroutine(subtitleRoutine);
        subtitleRoutine = StartCoroutine(SubtitleRoutine(text, hold));
    }

    private IEnumerator SubtitleRoutine(string text, float hold)
    {
        subtitle.text = text;
        yield return FadeText(subtitle, 1f, 0.35f);
        yield return new WaitForSecondsRealtime(hold);
        yield return FadeText(subtitle, 0f, 0.6f);
    }

    public void NotifyBattleState(int aliveMonsters, int totalMonsters, int aliveBuildings, int totalBuildings)
    {
        if (endingRoot != null && endingRoot.activeSelf) return;
        // 两句阈值台词可能在同一秒触发；加冷却，避免后一句把前一句顶掉
        if (Time.unscaledTime < nextBattleLineTime) return;

        if (!halfMonstersLine && totalMonsters > 0 && aliveMonsters <= totalMonsters * 0.5f)
        {
            halfMonstersLine = true;
            nextBattleLineTime = Time.unscaledTime + 4.5f;
            ShowSubtitle("琪拉：为什么……你还要相信我呢？", 3.2f);
            return;
        }
        if (!halfBuildingsLine && totalBuildings > 0 && aliveBuildings <= totalBuildings * 0.5f)
        {
            halfBuildingsLine = true;
            nextBattleLineTime = Time.unscaledTime + 4.5f;
            ShowSubtitle("琪拉：这次，也一样。", 3.0f);
        }
    }

    public void ShowHeartLine()
    {
        ShowSubtitle("琪拉：那个东西……你从哪里找来的？", 3.6f);
    }

    private void BuildEnding()
    {
        var root = UiKit.CreateRect("EndingRoot", transform);
        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        root.offsetMin = Vector2.zero;
        root.offsetMax = Vector2.zero;
        endingRoot = root.gameObject;

        var bg = UiKit.CreateRect("Backdrop", root);
        bg.anchorMin = Vector2.zero;
        bg.anchorMax = Vector2.one;
        bg.offsetMin = Vector2.zero;
        bg.offsetMax = Vector2.zero;
        endingBackground = UiKit.AddImage(bg, null, new Color(0.02f, 0.02f, 0.03f, 0.96f), true);

        var glowRT = UiKit.CreateRect("Glow", root);
        glowRT.anchoredPosition = new Vector2(0f, 220f);
        glowRT.sizeDelta = new Vector2(760f, 760f);
        endingGlow = UiKit.AddImage(glowRT, UiKit.DotSprite, new Color(1f, 1f, 1f, 0.14f));
        endingGlow.raycastTarget = false;

        BuildEndingMotes(root);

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
        endingRecap = UiKit.CreateText(root, "EndRecap", "", 25f, new Vector2(0f, -192f),
            new Vector2(1020f, 110f), new Color(0.68f, 0.62f, 0.54f));
        endingRecap.lineSpacing = 8f;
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

        if (endingRoot == null || !endingRoot.activeSelf) return;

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
        endingRoot.SetActive(true);
        endingRoot.transform.SetAsLastSibling();

        bool isTrue = kind == "true";
        bool isBad = kind == "bad";
        Color bg = isTrue
            ? new Color(0.93f, 0.88f, 0.78f, 0.99f)
            : isBad
                ? new Color(0.012f, 0.012f, 0.018f, 0.99f)
                : new Color(0.05f, 0.06f, 0.11f, 0.99f);
        endingBackground.color = bg;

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

        endingTitle.text = isTrue ? "真结局" : isBad ? "坏结局" : "好结局";
        endingBody.text = narrative;
        endingKiraLine.text = isTrue ? "琪拉：谢谢你，记得我。"
                          : isBad ? "琪拉：下一次，别再相信我。"
                          : "琪拉：这次，你活下来了。";

        string recap = SuggestionTracker.BuildEndingLine();
        endingRecap.text = string.IsNullOrEmpty(recap) ? "她什么都没说。" : recap;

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

    private static IEnumerator FadeImage(Image img, float target, float duration)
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
