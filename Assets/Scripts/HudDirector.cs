// HudDirector.cs
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>游戏内 HUD 补充：人口显示 + 第一天的新手目标。</summary>
public class HudDirector : MonoBehaviour
{
    private static HudDirector instance;
    private Canvas canvas;
    private Transform hudParent;
    private TextMeshProUGUI populationText;
    private GameObject populationChip;
    private GameObject toastRoot;
    private GameObject objectiveCard;
    private TextMeshProUGUI objectiveText;
    private int lastPopulation = -1;
    private int lastStage = -1;
    private float stagePulse;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        SceneManager.sceneLoaded += (scene, mode) =>
        {
            if (scene.name != "SampleScene") return;
            var go = new GameObject("[HudDirector]");
            go.AddComponent<HudDirector>();
        };
        if (SceneManager.GetActiveScene().name == "SampleScene")
        {
            var go = new GameObject("[HudDirector]");
            go.AddComponent<HudDirector>();
        }
    }

    private void Awake()
    {
        instance = this;
    }

    private void Start()
    {
        // 运行时会出现闪回/结局等额外 Canvas；HUD 必须挂到主画布的可隐藏父级下
        UIManager ui = UIManager.Instance;
        canvas = ui != null && ui.MainCanvas != null ? ui.MainCanvas : FindObjectOfType<Canvas>();
        if (canvas == null) return;
        hudParent = ui != null ? ui.InGameUIParent : canvas.transform;
        BuildPopulationChip();
        BuildObjectiveCard();
    }

    public static void Toast(string text)
    {
        instance?.ShowToast(text);
    }

    private void ShowToast(string text)
    {
        if (canvas == null) return;
        if (toastRoot != null) Destroy(toastRoot);
        var root = UiKit.CreateRect("Toast", hudParent != null ? hudParent : canvas.transform);
        root.anchorMin = new Vector2(0.5f, 1f);
        root.anchorMax = new Vector2(0.5f, 1f);
        root.pivot = new Vector2(0.5f, 1f);
        root.anchoredPosition = new Vector2(0f, -206f);
        float width = Mathf.Clamp(240f + text.Length * 26f, 400f, 960f);
        root.sizeDelta = new Vector2(width, 56f);
        UiKit.AddImage(root, UiKit.PanelSprite, new Color(1f, 0.98f, 0.9f, 0.95f), false);
        var label = UiKit.CreateText(root, "Text", text, 26f, Vector2.zero,
            new Vector2(width - 40f, 40f), new Color(0.3f, 0.42f, 0.32f));
        label.enableWordWrapping = false;
        var group = root.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        toastRoot = root.gameObject;
        StartCoroutine(ToastRoutine(group));
    }

    private System.Collections.IEnumerator ToastRoutine(CanvasGroup group)
    {
        float t = 0f;
        while (t < 0.25f) { t += Time.unscaledDeltaTime; group.alpha = Mathf.Clamp01(t / 0.25f); yield return null; }
        yield return new WaitForSecondsRealtime(2.4f);
        t = 0f;
        while (t < 0.5f) { t += Time.unscaledDeltaTime; group.alpha = 1f - Mathf.Clamp01(t / 0.5f); yield return null; }
    }

    private void BuildPopulationChip()
    {
        var root = UiKit.CreateRect("PopulationChip", hudParent != null ? hudParent : canvas.transform);
        root.anchorMin = new Vector2(0.5f, 1f);
        root.anchorMax = new Vector2(0.5f, 1f);
        root.pivot = new Vector2(0.5f, 1f);
        root.anchoredPosition = new Vector2(735f, -22f);
        root.sizeDelta = new Vector2(190f, 76f);

        // 草地很亮，加一层奶油底避免数字糊在背景里
        var bg = UiKit.CreateRect("Bg", root);
        bg.sizeDelta = new Vector2(190f, 66f);
        UiKit.AddImage(bg, UiKit.PanelSprite, new Color(1f, 0.98f, 0.9f, 0.72f)).raycastTarget = false;

        var iconRT = UiKit.CreateRect("Icon", root);
        iconRT.anchorMin = new Vector2(0f, 0.5f);
        iconRT.anchorMax = new Vector2(0f, 0.5f);
        iconRT.pivot = new Vector2(0.5f, 0.5f);
        iconRT.anchoredPosition = new Vector2(32f, 0f);
        iconRT.sizeDelta = new Vector2(58f, 58f);
        var sprite = Resources.Load<Sprite>("UI/ui_icon_pop");
        var img = UiKit.AddImage(iconRT, sprite, Color.white);
        img.preserveAspect = true;

        // 数字在图标右侧，标签在数字下方；原先两者都挤在图标下面，1080p 下读不出来
        populationText = UiKit.CreateText(root, "Count", "0", 32f, new Vector2(27f, 8f),
            new Vector2(104f, 40f), UiKit.Ink, TextAlignmentOptions.Left);
        populationText.enableWordWrapping = false;
        UiKit.CreateText(root, "Label", "人口", 18f, new Vector2(29f, -22f), new Vector2(104f, 24f),
            new Color(0.45f, 0.4f, 0.33f), TextAlignmentOptions.Left);
        populationChip = root.gameObject;
    }

    private void BuildObjectiveCard()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null || gm.day > 1) return;

        var card = UiKit.CreateRect("ObjectiveCard", hudParent != null ? hudParent : canvas.transform);
        card.anchorMin = new Vector2(0.5f, 1f);
        card.anchorMax = new Vector2(0.5f, 1f);
        card.pivot = new Vector2(0.5f, 1f);
        card.anchoredPosition = new Vector2(0f, -132f);
        card.sizeDelta = new Vector2(660f, 64f);
        UiKit.AddImage(card, UiKit.PanelSprite, new Color(1f, 0.98f, 0.92f, 0.88f), false);
        var dot = UiKit.CreateRect("Dot", card);
        dot.anchorMin = new Vector2(0f, 0.5f);
        dot.anchorMax = new Vector2(0f, 0.5f);
        dot.anchoredPosition = new Vector2(32f, 0f);
        dot.sizeDelta = new Vector2(28f, 28f);
        UiKit.AddImage(dot, UiKit.DotSprite, UiKit.Teal);
        var mark = UiKit.CreateText(dot, "Mark", "!", 22f, new Vector2(0f, 1f),
            new Vector2(24f, 24f), new Color(1f, 0.98f, 0.9f));
        mark.fontStyle = FontStyles.Bold;
        mark.enableWordWrapping = false;

        objectiveText = UiKit.CreateText(card, "Text", "", 28f, new Vector2(18f, 0f),
            new Vector2(600f, 56f), UiKit.Ink, TextAlignmentOptions.Left);
        objectiveText.enableWordWrapping = false;
        objectiveCard = card.gameObject;
        UpdateObjective(true);
    }

    private void Update()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null) return;

        // 第十日演出时让画面只留下岛和字幕
        if (gm.CurrentState == GameState.Finale)
        {
            if (populationChip != null && populationChip.activeSelf) populationChip.SetActive(false);
            if (objectiveCard != null && objectiveCard.activeSelf) objectiveCard.SetActive(false);
            if (toastRoot != null) toastRoot.SetActive(false);
            return;
        }

        if (gm.population != lastPopulation && populationText != null)
        {
            lastPopulation = gm.population;
            populationText.text = gm.population.ToString();
            populationText.transform.localScale = Vector3.one * 1.18f;
            stagePulse = 0.2f;
        }
        if (stagePulse > 0f && populationText != null)
        {
            stagePulse -= Time.unscaledDeltaTime;
            populationText.transform.localScale = Vector3.one * Mathf.Lerp(1f, 1.18f, Mathf.Clamp01(stagePulse / 0.2f));
        }

        UpdateObjective(false);
    }

    private void UpdateObjective(bool force)
    {
        if (objectiveCard == null) return;
        GameManager gm = GameManager.Instance;
        if (gm == null) return;

        if (gm.day > 1)
        {
            objectiveCard.SetActive(false);
            return;
        }

        int stage = 0;
        if (gm.totalMoneyCollected > 0) stage = 1;
        if (gm.totalGoodsHarvested > 0) stage = 2;
        if (gm.commercialBuiltCount > 0) stage = 3;
        if (!force && stage == lastStage) return;
        lastStage = stage;

        string hint;
        switch (stage)
        {
            case 0: hint = "先收一笔租金：点击冒泡泡的住宅"; break;
            case 1: hint = "再种一次地：点击棕色农田，成熟后点击收获"; break;
            case 2: hint = "在路边建一间商铺：右下角“建造”"; break;
            default: hint = "今天的基础操作都会了。剩下的时间，看你想把岛变成什么样。"; break;
        }
        objectiveText.text = hint;
        FitObjectiveCard();

        if (stage == 3)
        {
            CancelInvoke(nameof(HideObjective));
            Invoke(nameof(HideObjective), 5f);
            objectiveText.color = new Color(0.2f, 0.45f, 0.3f);
        }
    }

    // 宽度随 Canvas 宽度自适应；超过上限换行并加高
    private void FitObjectiveCard()
    {
        if (objectiveText == null || objectiveCard == null) return;

        var card = (RectTransform)objectiveCard.transform;
        RectTransform parent = card.parent as RectTransform;
        float canvasWidth = parent != null ? parent.rect.width : 1920f;
        float maxCardWidth = Mathf.Clamp(canvasWidth - 640f, 660f, 1400f);
        float maxTextWidth = Mathf.Max(200f, maxCardWidth - 84f);

        Vector2 unwrapped = objectiveText.GetPreferredValues();
        bool wraps = unwrapped.x > maxTextWidth;
        objectiveText.enableWordWrapping = wraps;

        float textWidth = Mathf.Clamp(unwrapped.x, 200f, maxTextWidth);
        float textHeight = wraps
            ? Mathf.Max(56f, objectiveText.GetPreferredValues(objectiveText.text, textWidth, 0f).y)
            : 56f;

        objectiveText.rectTransform.sizeDelta = new Vector2(textWidth, textHeight);
        card.sizeDelta = new Vector2(textWidth + 84f, Mathf.Max(62f, textHeight + 6f));
    }

    private void HideObjective()
    {
        if (objectiveCard != null) objectiveCard.SetActive(false);
    }
}
