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
    private bool unlocked;

    private void Awake()
    {
        button = GetComponent<Button>();
        button.onClick.AddListener(OnItemClicked);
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

        nameText.text = data.buildingName;
        // 卡片放大并加大文字，避免小字难读与相邻卡片重叠
        var cardRect = (RectTransform)transform;
        cardRect.sizeDelta = new Vector2(190f, 210f);
        if (iconImage != null)
        {
            iconImage.rectTransform.sizeDelta = new Vector2(156f, 112f);
            iconImage.rectTransform.anchoredPosition = new Vector2(0f, 40f);
        }
        nameText.fontSize = 30f;
        nameText.enableAutoSizing = false;
        nameText.enableWordWrapping = false;
        nameText.rectTransform.sizeDelta = new Vector2(170f, 36f);
        nameText.rectTransform.anchoredPosition = new Vector2(0f, -42f);
        costText.fontSize = 19f;
        costText.enableAutoSizing = false;
        costText.enableWordWrapping = true;
        costText.rectTransform.sizeDelta = new Vector2(170f, 56f);
        costText.rectTransform.anchoredPosition = new Vector2(0f, -88f);

        if (!unlocked)
        {
            iconImage.color = new Color(0.22f, 0.24f, 0.22f, 0.42f);
            nameText.color = new Color(0.42f, 0.4f, 0.36f);
            costText.color = new Color(0.5f, 0.46f, 0.4f);
            costText.text = $"第 {data.unlockDay} 日解锁";
            button.interactable = false;
            return;
        }

        costText.text = $"{data.cost} · {EffectText(data)}";
        bool canAfford = GameManager.Instance.money >= data.cost;
        button.interactable = canAfford;

        if (!data.isTrueVersion && GameManager.Instance.day > 1 && data.unlockDay == GameManager.Instance.day)
        {
            CreateNewBadge();
        }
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

    private void Update()
    {
        // 菜单常开着时钱会变； affordability 必须实时刷新，否则玩家收完租还看到灰按钮
        if (buildingData == null || button == null || !unlocked) return;
        bool canAfford = GameManager.Instance != null && GameManager.Instance.money >= buildingData.cost;
        if (button.interactable != canAfford) button.interactable = canAfford;
    }

    private static string EffectText(BuildingData data)
    {
        switch (data.buildingType)
        {
            case BuildingType.Residential:
                return $"租{data.rewards}/{Mathf.RoundToInt(data.rewardsTime)}s\n人口+{data.population}";
            case BuildingType.Commercial:
                return $"货{data.goodsNeeded} 换 {data.rewards}";
            case BuildingType.Farmland:
                return "种作物换货物";
            case BuildingType.Road:
                return "连接道路";
            default:
                return "第十日炮塔";
        }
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
