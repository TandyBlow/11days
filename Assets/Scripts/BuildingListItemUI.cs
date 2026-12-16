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

        // 1. 优先用裁掉透明边的新图标，否则退回 Prefab 主贴图
        string mappedIcon = WatercolorBuildingMap.IconFor(data.name);
        string iconPath = !string.IsNullOrEmpty(mappedIcon) ? mappedIcon
            : R55LabRuntime.IsEnabled && data.name == "Decoration_02"
            ? "R55/TownIcons/Decoration_02"
            : R54LabRuntime.IsEnabled && data.name == "Road_01"
                ? "R54/TownIcons/Road_01"
                : "TownIcons/" + data.name;
        Sprite townIcon = Resources.Load<Sprite>(iconPath);
        if (townIcon != null)
        {
            iconImage.sprite = townIcon;
        }
        else if (data.prefab != null && data.prefab.TryGetComponent<SpriteRenderer>(out var spriteRenderer))
        {
            iconImage.sprite = spriteRenderer.sprite;
        }
        else
        {
            Debug.LogWarning($"建筑 '{data.buildingName}' 的Prefab上没有找到SpriteRenderer，无法显示图标。");
        }

        // 住宅的人口收益不占 ROI 两行，跟在名字后面
        nameText.text = data.buildingType == BuildingType.Residential && data.population > 0
            ? $"{data.buildingName} 人口+{data.population}"
            : data.buildingName;
        EnsureEffectText();
        ApplyTheme();

        if (!unlocked)
        {
            iconImage.color = new Color(0.35f, 0.45f, 0.5f, 0.42f);
            nameText.color = TownSkin.Muted;
            costText.color = TownSkin.Muted;
            costText.text = $"第 {data.unlockDay} 日解锁 · {data.width}×{data.height}";
            if (effectText != null) effectText.gameObject.SetActive(false);
            button.interactable = false;
            return;
        }

        shownFocus = GameManager.Instance.CurrentFocus;
        int buildCost = GameManager.Instance.GetBuildCost(data);
        bool discounted = shownFocus == DailyFocus.Build;
        costText.text = CostLine(data, buildCost, discounted);
        if (effectText != null)
        {
            effectText.gameObject.SetActive(true);
            effectText.text = R3EffectText(data) ?? EconomyMath.ListEffectText(data, GameManager.Instance.population, buildCost);
        }
        bool affordable = GameManager.Instance.money >= buildCost;
        button.interactable = affordable;
        costText.color = affordable ? costBaseColor : TownSkin.Bad;
        iconImage.color = Color.white;

        if (!data.isTrueVersion && GameManager.Instance.day > 1 && data.unlockDay == GameManager.Instance.day)
        {
            CreateNewBadge();
        }
        // 二周目真建筑与基础建筑同名，加「真」角标避免误买
        if (data.isTrueVersion) CreateTrueBadge();
        if (EconomyMath.IsRecommended(data)) CreateRecommendBadge();
    }

    public void RefreshTheme() => ApplyTheme();

    private static string CostLine(BuildingData data, int buildCost, bool discounted)
    {
        return EconomyMath.ListCostText(buildCost, discounted) + $" · {data.width}×{data.height}";
    }

    private void ApplyTheme()
    {
        var rt = (RectTransform)transform;
        rt.sizeDelta = new Vector2(204f, 206f);
        var bg = GetComponent<Image>();
        if (bg != null)
        {
            bg.sprite = TownSkin.Card;
            bg.type = Image.Type.Sliced;
            bg.color = Color.white;
        }
        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.15f, 1.2f, 1.25f, 1f);
        colors.pressedColor = new Color(0.86f, 0.94f, 1f, 1f);
        colors.disabledColor = new Color(0.62f, 0.62f, 0.62f, 0.6f);
        button.colors = colors;

        if (iconImage != null)
        {
            iconImage.preserveAspect = true;
            iconImage.raycastTarget = false;
            iconImage.rectTransform.anchorMin = iconImage.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            iconImage.rectTransform.anchoredPosition = new Vector2(0f, 46f);
            iconImage.rectTransform.sizeDelta = new Vector2(116f, 92f);
        }
        nameText.fontSize = 20f;
        nameText.font = TownSkin.HeadingFont;
        nameText.enableAutoSizing = true;
        nameText.fontSizeMin = 13f;
        nameText.fontSizeMax = 20f;
        nameText.enableWordWrapping = false;
        nameText.color = TownSkin.Text;
        nameText.alignment = TextAlignmentOptions.Center;
        nameText.rectTransform.anchorMin = nameText.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        nameText.rectTransform.anchoredPosition = new Vector2(0f, -16f);
        nameText.rectTransform.sizeDelta = new Vector2(192f, 28f);
        costText.fontSize = 18f;
        costText.font = TownSkin.HeadingFont;
        costBaseColor = TownSkin.Warm;
        costText.color = costBaseColor;
        costText.alignment = TextAlignmentOptions.Center;
        costText.rectTransform.anchorMin = costText.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        costText.rectTransform.anchoredPosition = new Vector2(0f, -40f);
        costText.rectTransform.sizeDelta = new Vector2(192f, 24f);
        if (effectText != null)
        {
            effectText.font = UiKit.Font;
            effectText.fontSize = 16f;
            effectText.color = TownSkin.Muted;
            effectText.alignment = TextAlignmentOptions.Center;
            effectText.rectTransform.anchorMin = effectText.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            effectText.rectTransform.anchoredPosition = new Vector2(0f, -74f);
            effectText.rectTransform.sizeDelta = new Vector2(192f, 52f);
            effectText.lineSpacing = -4f;
            effectText.enableWordWrapping = true;
        }
    }

    private void EnsureEffectText()
    {
        if (effectText != null) return;
        effectText = UiKit.CreateText(transform, "Effect", "", 14f, new Vector2(0f, -74f),
            new Vector2(192f, 50f), TownSkin.Muted);
        effectText.enableWordWrapping = true;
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
            costText.text = CostLine(buildingData, buildCost, shownFocus == DailyFocus.Build);
            if (effectText != null)
                effectText.text = R3EffectText(buildingData) ?? EconomyMath.ListEffectText(buildingData, GameManager.Instance.population, buildCost);
        }
        bool canAfford = GameManager.Instance.money >= GameManager.Instance.GetBuildCost(buildingData);
        if (button.interactable != canAfford) button.interactable = canAfford;
        costText.color = canAfford ? costBaseColor : TownSkin.Bad;
    }

    private static string R3EffectText(BuildingData data)
    {
        if (!EconomyR3Mode.Enabled || data == null) return null;
        string id = data.name.EndsWith("_True") ? data.name.Substring(0, data.name.Length - 5) : data.name;
        if (!EconomyR3Mode.Config.byId.TryGetValue(id, out var def)) return null;
        return (data.isTrueVersion ? "真·" : "") + EconomyR3Text.ListEffect(def);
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
