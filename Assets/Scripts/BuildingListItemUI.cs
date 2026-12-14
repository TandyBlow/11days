using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class BuildingListItemUI : MonoBehaviour
{
    [Header("UI组件")]
    [SerializeField] private Image iconImage; // 这个Image就是用来显示建筑图片的UI元素
    [SerializeField] private TextMeshProUGUI nameText;
    [SerializeField] private TextMeshProUGUI costText;
    [SerializeField] private Button button;

    private BuildingData buildingData;
    public BuildingData Data => buildingData;
    public RectTransform CardRect => (RectTransform)transform;
    private bool unlocked;
    private TextMeshProUGUI effectText;
    private DailyFocus shownFocus;
    private Color costBaseColor;

    private void Awake()
    {
        button = GetComponent<Button>();
        button.onClick.AddListener(OnItemClicked);
        if (costText != null) costBaseColor = costText.color;
    }

    // 由BuildMenuUI调用；locked = 尚未到解锁日，只展示剪影与解锁时间
    public void Setup(BuildingData data, bool isUnlocked = true)
    {
        this.buildingData = data;
        this.unlocked = isUnlocked;

        // 1. 从建筑Prefab上获取SpriteRenderer组件
        if (data.prefab != null && data.prefab.TryGetComponent<SpriteRenderer>(out var spriteRenderer))
        {
            // 2. 将获取到的Sprite直接赋值给UI的Image组件
            iconImage.sprite = spriteRenderer.sprite;
        }
        else
        {
            Debug.LogWarning($"建筑 '{data.buildingName}' 的Prefab上没有找到SpriteRenderer，无法显示图标。");
        }

        // 住宅的人口收益不占 ROI 两行，跟在名字后面
        nameText.text = data.buildingType == BuildingType.Residential
            ? $"{data.buildingName} 人口+{data.population}"
            : data.buildingName;
        // 卡片放大并加大文字，避免小字难读与相邻卡片重叠
        var cardRect = (RectTransform)transform;
        cardRect.sizeDelta = new Vector2(220f, 210f);
        if (iconImage != null)
        {
            iconImage.rectTransform.sizeDelta = new Vector2(170f, 100f);
            iconImage.rectTransform.anchoredPosition = new Vector2(0f, 48f);
        }
        nameText.fontSize = 30f;
        nameText.enableAutoSizing = false;
        nameText.enableWordWrapping = false;
        nameText.rectTransform.sizeDelta = new Vector2(200f, 34f);
        nameText.rectTransform.anchoredPosition = new Vector2(0f, -26f);
        costText.fontSize = 20f;
        costText.enableAutoSizing = false;
        costText.enableWordWrapping = false;
        costText.rectTransform.sizeDelta = new Vector2(200f, 24f);
        costText.rectTransform.anchoredPosition = new Vector2(0f, -56f);
        EnsureEffectText();
        ApplyTheme();

        if (!unlocked)
        {
            iconImage.color = new Color(0.22f, 0.24f, 0.22f, 0.42f);
            nameText.color = new Color(0.42f, 0.4f, 0.36f);
            costText.color = new Color(0.5f, 0.46f, 0.4f);
            costText.text = $"第 {data.unlockDay} 日解锁";
            if (effectText != null) effectText.gameObject.SetActive(false);
            button.interactable = false;
            return;
        }

        shownFocus = GameManager.Instance.CurrentFocus;
        int buildCost = GameManager.Instance.GetBuildCost(data);
        bool discounted = shownFocus == DailyFocus.Build;
        costText.text = EconomyMath.ListCostText(buildCost, discounted);
        if (effectText != null)
        {
            effectText.gameObject.SetActive(true);
            effectText.text = EconomyMath.ListEffectText(data, GameManager.Instance.population, buildCost);
        }
        bool affordable = GameManager.Instance.money >= buildCost;
        button.interactable = affordable;
        costText.color = affordable ? costBaseColor : new Color(0.72f, 0.24f, 0.2f);

        if (!data.isTrueVersion && GameManager.Instance.day > 1 && data.unlockDay == GameManager.Instance.day)
        {
            CreateNewBadge();
        }
        // 二周目真建筑与基础建筑同名，加「真」角标避免误买
        if (data.isTrueVersion) CreateTrueBadge();
        if (EconomyMath.IsRecommended(data)) CreateRecommendBadge();
    }

    public void RefreshTheme() => ApplyTheme();

    private void ApplyTheme()
    {
        UiTheme19.Theme19 theme = UiTheme19.Active;
        var rt = (RectTransform)transform;
        rt.sizeDelta = theme.CardSize;
        var bg = GetComponent<Image>();
        if (bg != null)
        {
            bg.sprite = theme.Card;
            bg.type = theme.Id == UiTheme19.ThemeId.Washi ? Image.Type.Simple : Image.Type.Sliced;
            bg.color = Color.white;
        }
        bool row = theme.Id != UiTheme19.ThemeId.PictureBook;
        if (iconImage != null)
        {
            iconImage.preserveAspect = true;
            iconImage.rectTransform.anchorMin = iconImage.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            iconImage.rectTransform.anchoredPosition = row
                ? new Vector2(-118f, 0f)
                : theme.Id == UiTheme19.ThemeId.PictureBook ? new Vector2(0f, 80f) : new Vector2(0f, 84f);
            iconImage.rectTransform.sizeDelta = row
                ? new Vector2(96f, 96f)
                : theme.Id == UiTheme19.ThemeId.PictureBook ? new Vector2(260f, 172f) : new Vector2(196f, 134f);
        }
        nameText.fontSize = theme.NameSize;
        // 名字锁定字号，不再靠 auto-size 缩到 22
        nameText.enableAutoSizing = false;
        nameText.color = theme.CardText;
        nameText.enableWordWrapping = false;
        nameText.alignment = row ? TextAlignmentOptions.Left : TextAlignmentOptions.Center;
        nameText.rectTransform.anchoredPosition = row
            ? new Vector2(52f, 46f)
            : theme.Id == UiTheme19.ThemeId.PictureBook ? new Vector2(0f, -54f) : new Vector2(0f, -38f);
        nameText.rectTransform.sizeDelta = row ? new Vector2(232f, 34f)
            : theme.Id == UiTheme19.ThemeId.PictureBook ? new Vector2(270f, 42f) : new Vector2(212f, 38f);
        costText.fontSize = theme.CostSize;
        costText.color = theme.CardText;
        costBaseColor = theme.CardText;
        costText.alignment = row ? TextAlignmentOptions.Left : TextAlignmentOptions.Center;
        costText.rectTransform.anchoredPosition = row
            ? new Vector2(52f, 10f)
            : theme.Id == UiTheme19.ThemeId.PictureBook ? new Vector2(0f, -102f) : new Vector2(0f, -100f);
        costText.rectTransform.sizeDelta = row ? new Vector2(232f, 28f)
            : theme.Id == UiTheme19.ThemeId.PictureBook ? new Vector2(270f, 32f) : new Vector2(212f, 30f);
        if (effectText != null)
        {
            effectText.fontSize = theme.EffectSize;
            effectText.color = theme.Id == UiTheme19.ThemeId.NightGlass
                ? new Color(0.66f, 0.78f, 0.78f)
                : new Color(0.42f, 0.36f, 0.28f);
            effectText.alignment = row ? TextAlignmentOptions.Left : TextAlignmentOptions.Center;
            effectText.rectTransform.anchoredPosition = row
                ? new Vector2(52f, -34f)
                : theme.Id == UiTheme19.ThemeId.PictureBook ? new Vector2(0f, -132f) : new Vector2(0f, -128f);
            effectText.rectTransform.sizeDelta = row ? new Vector2(232f, 52f)
                : theme.Id == UiTheme19.ThemeId.PictureBook ? new Vector2(272f, 52f) : new Vector2(214f, 46f);
            effectText.fontSize = theme.EffectSize;
            effectText.lineSpacing = 0f;
            effectText.enableWordWrapping = true;
        }
    }

    private void EnsureEffectText()
    {
        if (effectText != null) return;
        effectText = UiKit.CreateText(transform, "Effect", "", 18f, new Vector2(0f, -82f),
            new Vector2(206f, 44f), new Color(0.42f, 0.36f, 0.28f));
        effectText.enableWordWrapping = false;
        effectText.lineSpacing = 0f;
    }

    private void CreateNewBadge()
    {
        var badge = UiKit.CreateRect("NewBadge", transform);
        badge.anchorMin = badge.anchorMax = new Vector2(1f, 1f);
        badge.pivot = new Vector2(1f, 1f);
        badge.anchoredPosition = new Vector2(-6f, -4f);
        badge.sizeDelta = new Vector2(40f, 40f);
        UiKit.AddImage(badge, UiKit.DotSprite, new Color(0.95f, 0.55f, 0.33f, 1f));
        var label = UiKit.CreateText(badge, "Text", "新", 20f, new Vector2(0f, 1f),
            new Vector2(36f, 34f), new Color(1f, 0.98f, 0.9f));
        label.fontStyle = FontStyles.Bold;
        label.enableWordWrapping = false;
    }

    // 真建筑角标：朱红圆点，和「新」的橙色区分
    private void CreateTrueBadge()
    {
        var badge = UiKit.CreateRect("TrueBadge", transform);
        badge.anchorMin = badge.anchorMax = new Vector2(1f, 1f);
        badge.pivot = new Vector2(1f, 1f);
        badge.anchoredPosition = new Vector2(-6f, -4f);
        badge.sizeDelta = new Vector2(40f, 40f);
        UiKit.AddImage(badge, UiKit.DotSprite, new Color(0.78f, 0.24f, 0.2f, 1f));
        var label = UiKit.CreateText(badge, "Text", "真", 20f, new Vector2(0f, 1f),
            new Vector2(36f, 34f), new Color(1f, 0.98f, 0.9f));
        label.fontStyle = FontStyles.Bold;
        label.enableWordWrapping = false;
    }

    private void Update()
    {
        // 菜单常开着时钱会变； affordability 必须实时刷新，否则玩家收完租还看到灰按钮
        if (buildingData == null || button == null || !unlocked || GameManager.Instance == null) return;
        if (shownFocus != GameManager.Instance.CurrentFocus)
        {
            shownFocus = GameManager.Instance.CurrentFocus;
            int buildCost = GameManager.Instance.GetBuildCost(buildingData);
            costText.text = EconomyMath.ListCostText(buildCost, shownFocus == DailyFocus.Build);
            if (effectText != null)
                effectText.text = EconomyMath.ListEffectText(buildingData, GameManager.Instance.population, buildCost);
        }
        bool canAfford = GameManager.Instance.money >= GameManager.Instance.GetBuildCost(buildingData);
        if (button.interactable != canAfford) button.interactable = canAfford;
        costText.color = canAfford ? costBaseColor : new Color(0.72f, 0.24f, 0.2f);
    }

    private void CreateRecommendBadge()
    {
        var badge = UiKit.CreateRect("RecommendBadge", transform);
        badge.anchorMin = badge.anchorMax = new Vector2(0f, 1f);
        badge.pivot = new Vector2(0f, 1f);
        badge.anchoredPosition = new Vector2(6f, -4f);
        badge.sizeDelta = new Vector2(58f, 32f);
        UiKit.AddImage(badge, UiKit.DotSprite, new Color(0.95f, 0.66f, 0.3f, 1f));
        var label = UiKit.CreateText(badge, "Text", "推荐", 18f, Vector2.zero,
            new Vector2(52f, 28f), new Color(1f, 0.98f, 0.9f));
        label.enableWordWrapping = false;
    }

    private void OnItemClicked()
    {
        if (buildingData != null)
        {
            FindObjectOfType<BuildMenuUI>()?.CloseMenuIfOpen();
            GameManager.Instance.RequestEnterBuildMode(buildingData);
        }
    }
}
