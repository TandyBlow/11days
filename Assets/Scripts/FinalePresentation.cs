// FinalePresentation.cs
using System.Collections;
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
    private GameObject endingRoot;
    private Image endingBackground;
    private TextMeshProUGUI endingTitle;
    private TextMeshProUGUI endingBody;
    private TextMeshProUGUI endingRecap;
    private bool returnClicked;
    private bool halfMonstersLine;
    private bool halfBuildingsLine;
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

        subtitle = UiKit.CreateText(transform, "Subtitle", "", 34f, new Vector2(0f, -300f),
            new Vector2(1200f, 100f), new Color(0.96f, 0.94f, 0.9f));
        subtitle.alpha = 0f;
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
        if (!halfMonstersLine && totalMonsters > 0 && aliveMonsters <= totalMonsters * 0.5f)
        {
            halfMonstersLine = true;
            ShowSubtitle("琪拉：为什么……你还要相信我呢？", 3.2f);
        }
        if (!halfBuildingsLine && totalBuildings > 0 && aliveBuildings <= totalBuildings * 0.5f)
        {
            halfBuildingsLine = true;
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

        endingTitle = UiKit.CreateText(root, "EndTitle", "", 66f, new Vector2(0f, 210f), new Vector2(900f, 100f));
        endingTitle.enableWordWrapping = false;
        endingBody = UiKit.CreateText(root, "EndBody", "", 34f, new Vector2(0f, 30f), new Vector2(1100f, 220f),
            new Color(0.9f, 0.87f, 0.8f));
        endingBody.lineSpacing = 14f;
        endingRecap = UiKit.CreateText(root, "EndRecap", "", 26f, new Vector2(0f, -190f), new Vector2(1000f, 120f),
            new Color(0.68f, 0.62f, 0.54f));
        endingRecap.lineSpacing = 10f;

        var button = UiKit.CreateButton(root, "回到主菜单", new Vector2(320f, 88f), new Vector2(0f, -330f), () =>
        {
            returnClicked = true;
            AudioManager.PlaySfx("ui_click", 0.9f);
        }, 32f);
        var label = button.GetComponentInChildren<TextMeshProUGUI>();
        if (label != null) label.color = UiKit.Ink;

        root.gameObject.SetActive(false);
    }

    public IEnumerator ShowEnding(string kind, string narrative)
    {
        returnClicked = false;
        endingRoot.SetActive(true);
        endingRoot.transform.SetAsLastSibling();

        Color bg = kind == "true"
            ? new Color(0.93f, 0.88f, 0.78f, 0.98f)
            : kind == "bad"
                ? new Color(0.015f, 0.02f, 0.03f, 0.98f)
                : new Color(0.07f, 0.075f, 0.14f, 0.98f);
        endingBackground.color = bg;

        Color ink = kind == "true" ? new Color(0.3f, 0.26f, 0.2f) : new Color(0.92f, 0.9f, 0.84f);
        endingTitle.color = ink;
        endingBody.color = ink;
        endingRecap.color = kind == "true" ? new Color(0.42f, 0.36f, 0.3f) : new Color(0.7f, 0.64f, 0.55f);

        string endTitle = kind == "true" ? "真结局" : kind == "bad" ? "坏结局" : "好结局";
        endingTitle.text = endTitle;
        endingBody.text = narrative;
        string recap = SuggestionTracker.BuildEndingLine();
        endingRecap.text = string.IsNullOrEmpty(recap) ? "" : "—— " + recap.Replace("\n", "\n   ");

        endingTitle.alpha = 0f;
        endingBody.alpha = 0f;
        endingRecap.alpha = 0f;
        var buttonCanvasGroup = endingRoot.transform.Find("回到主菜单_Button");
        if (buttonCanvasGroup != null)
        {
            var cg = buttonCanvasGroup.GetComponent<CanvasGroup>();
            if (cg == null) cg = buttonCanvasGroup.gameObject.AddComponent<CanvasGroup>();
            cg.alpha = 0f;
            cg.interactable = false;
            cg.blocksRaycasts = false;
        }

        yield return FadeText(endingTitle, 1f, 1.4f);
        yield return new WaitForSecondsRealtime(0.8f);
        yield return FadeText(endingBody, 1f, 1.4f);
        yield return new WaitForSecondsRealtime(0.6f);
        if (!string.IsNullOrEmpty(endingRecap.text)) yield return FadeText(endingRecap, 1f, 1.0f);
        yield return new WaitForSecondsRealtime(0.4f);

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
