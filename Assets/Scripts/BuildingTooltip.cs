// BuildingTooltip.cs
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>鼠标悬停建筑时显示名称、状态和下一步操作，降低试错成本。</summary>
public class BuildingTooltip : MonoBehaviour
{
    private Canvas canvas;
    private Transform hudParent;
    private RectTransform panel;
    private TextMeshProUGUI title;
    private TextMeshProUGUI body;
    private TextMeshProUGUI hint;
    private BuildingInstance current;
    private SpriteRenderer hoverGlow;
    private BuildingData upgradeTarget;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        SceneManager.sceneLoaded += (scene, mode) =>
        {
            if (scene.name != "SampleScene") return;
            var go = new GameObject("[BuildingTooltip]");
            go.AddComponent<BuildingTooltip>();
        };
        if (SceneManager.GetActiveScene().name == "SampleScene")
        {
            var go = new GameObject("[BuildingTooltip]");
            go.AddComponent<BuildingTooltip>();
        }
    }

    private void Start()
    {
        UIManager ui = UIManager.Instance;
        canvas = ui != null && ui.MainCanvas != null ? ui.MainCanvas : FindObjectOfType<Canvas>();
        hudParent = ui != null ? ui.InGameUIParent : canvas != null ? canvas.transform : transform;
    }

    private void Update()
    {
        GameManager gm = GameManager.Instance;
        if (canvas == null || Time.timeScale <= 0f || gm == null
            || PrologueBridge.SessionActive
            || (hudParent != null && !hudParent.gameObject.activeInHierarchy)
            || (gm.CurrentState != GameState.Normal && gm.CurrentState != GameState.Building))
        {
            Hide();
            return;
        }

        // 悬停时按 U 原地升级，不用拆了重摆
        if (current != null && upgradeTarget != null && Input.GetKeyDown(KeyCode.U))
        {
            BuildManager.Instance?.TryUpgrade(current);
            return;
        }

        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
        {
            Hide();
            return;
        }

        Camera cam = Camera.main;
        if (cam == null) return;
        Ray ray = cam.ScreenPointToRay(Input.mousePosition);
        if (!Physics.Raycast(ray, out RaycastHit hit, 100f) ||
            !hit.collider.TryGetComponent(out BuildingInstance building) ||
            building.GetBuildingData() == null)
        {
            Hide();
            return;
        }

        // 建造模式只做悬停透明，不弹状态卡挡住落点
        if (gm.CurrentState == GameState.Building)
        {
            if (current != building || (panel != null && panel.gameObject.activeSelf))
                ShowHoverOnly(building);
            return;
        }

        if (current != building || panel == null || !panel.gameObject.activeSelf) Show(building);
        UpdateText(building);
        UpdateGlow(building);
        FollowPointer();
    }

    private void ShowHoverOnly(BuildingInstance building)
    {
        SetHoverFade(current, false);
        current = building;
        SetHoverFade(building, !InDemolishMode);
        if (panel != null) panel.gameObject.SetActive(false);
        if (hoverGlow != null) hoverGlow.enabled = false;
    }

    private void Show(BuildingInstance building)
    {
        SetHoverFade(current, false);
        current = building;
        if (!InDemolishMode) SetHoverFade(building, true);
        if (panel == null)
        {
            var root = UiKit.CreateRect("Tooltip", hudParent != null ? hudParent : canvas.transform);
            root.sizeDelta = new Vector2(420f, 200f);
            UiKit.AddImage(root, UiKit.PanelSprite, new Color(1f, 0.98f, 0.92f, 0.96f), false);
            panel = root;
            title = UiKit.CreateText(root, "Title", "", 30f, new Vector2(13f, 62f),
                new Vector2(380f, 38f), UiKit.Ink, TextAlignmentOptions.Left);
            body = UiKit.CreateText(root, "Body", "", 24f, new Vector2(13f, 4f),
                new Vector2(380f, 96f), new Color(0.36f, 0.3f, 0.24f), TextAlignmentOptions.Left);
            hint = UiKit.CreateText(root, "Hint", "", 23f, new Vector2(13f, -70f),
                new Vector2(380f, 34f), new Color(0.2f, 0.5f, 0.42f), TextAlignmentOptions.Left);
            title.enableWordWrapping = false;
            hint.enableWordWrapping = true;
        }
        panel.gameObject.SetActive(true);
    }

    private void Hide()
    {
        SetHoverFade(current, false);
        current = null;
        if (panel != null) panel.gameObject.SetActive(false);
        if (hoverGlow != null) hoverGlow.enabled = false;
    }

    private static bool InDemolishMode =>
        BuildManager.Instance != null && BuildManager.Instance.IsInDemolishMode;

    private static void SetHoverFade(BuildingInstance b, bool on)
    {
        if (b == null) return;
        if (b.TryGetComponent(out BuildingFade fade)) fade.SetHovered(on);
    }

    private void UpdateGlow(BuildingInstance building)
    {
        if (building == null) return;
        if (hoverGlow == null)
        {
            var go = new GameObject("HoverGlow");
            hoverGlow = go.AddComponent<SpriteRenderer>();
            hoverGlow.sprite = MenuSpriteFactory.CreateSoftDot(64);
            hoverGlow.color = new Color(0.5f, 1f, 0.86f, 0.20f);
            hoverGlow.sortingLayerID = SortingLayer.NameToID("Building");
        }

        var sr = building.GetComponent<SpriteRenderer>();
        if (sr == null) return;
        if (building.GetBuildingData() != null && building.GetBuildingData().buildingType == BuildingType.Road)
        {
            hoverGlow.enabled = false;
            return;
        }

        hoverGlow.enabled = true;
        hoverGlow.sortingLayerID = sr.sortingLayerID;
        hoverGlow.sortingOrder = sr.sortingOrder - 2;
        float width = sr.sprite != null ? sr.sprite.bounds.size.x * building.transform.lossyScale.x : 0.5f;
        hoverGlow.transform.position = building.transform.position + Vector3.up * 0.02f;
        hoverGlow.transform.localScale = new Vector3(width * 1.15f, width * 0.62f, 1f);
    }

    private void UpdateText(BuildingInstance building)
    {
        BuildingData data = building.GetBuildingData();
        title.text = data.buildingName;

        if (building.IsUnderConstruction)
        {
            body.text = $"施工中 {building.ConstructionStage}/{building.RequiredStages}";
            hint.text = "点击加快施工（也会自动推进）";
            return;
        }

        string status;
        string action;
        switch (data.buildingType)
        {
            case BuildingType.Residential:
                status = building.IsConnectedToRoad
                    ? (building.CurrentState == BuildingInstance.BuildingState.rewardsRequired
                        ? $"可以收租：+{data.rewards} 现金"
                        : $"租客住着。{data.rewardsTime:0} 秒后可收租")
                    : "没有连着道路，租不出去";
                action = building.IsConnectedToRoad && building.CurrentState == BuildingInstance.BuildingState.rewardsRequired
                    ? "点击收取" : "人口 +" + data.population;
                break;
            case BuildingType.Commercial:
                if (!building.IsConnectedToRoad)
                {
                    status = "没有连着道路，顾客来不了";
                    action = "用道路把它连起来";
                }
                else if (building.CurrentState == BuildingInstance.BuildingState.goodsRequired)
                {
                    status = $"待补货：需要 {data.goodsNeeded} 货物";
                    action = "点击补货（货物来自农田）";
                }
                else if (building.CurrentState == BuildingInstance.BuildingState.rewardsRequired)
                {
                    status = $"可以结账：+{data.rewards} 现金";
                    action = "点击结账";
                }
                else
                {
                    status = $"营业中：库存 {building.StockRemaining}/{data.goodsNeeded}";
                    action = "人口越多，卖得越快";
                }
                break;
            case BuildingType.Farmland:
                if (building.CurrentState == BuildingInstance.BuildingState.plantsRequired)
                {
                    status = "土地空着";
                    action = "点击选择作物（萝卜 / 小麦 / 南瓜）";
                }
                else if (building.CurrentState == BuildingInstance.BuildingState.rewardsRequired)
                {
                    status = $"可以收获：{building.CropName} +{CropTable.Get(building.CropIndex).Goods} 货物";
                    action = "点击收获";
                }
                else
                {
                    status = $"{building.CropName}正在生长（{building.StateTimer:0} 秒）";
                    action = "点击换作物";
                }
                break;
            case BuildingType.Road:
                status = "道路";
                action = "住宅和商铺要挨着它";
                break;
            default:
                status = "装饰";
                action = "让岛好看一点";
                break;
        }

        body.text = status;
        hint.text = action;

        upgradeTarget = null;
        BuildManager builder = BuildManager.Instance;
        if (builder != null)
        {
            upgradeTarget = builder.NextUpgrade(data);
            if (upgradeTarget != null)
            {
                int cost = builder.UpgradeCost(data, upgradeTarget);
                int missing = cost - GameManager.Instance.money;
                string up = missing > 0
                    ? $"U 升级 {upgradeTarget.buildingName} · 还差 {missing} 金"
                    : $"U 升级 {upgradeTarget.buildingName} · {cost} 金";
                body.text = status + "\n" + up;
            }
        }
    }

    private void FollowPointer()
    {
        if (panel == null) return;
        RectTransform parentRect = (RectTransform)panel.parent;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parentRect, Input.mousePosition, null, out Vector2 local))
            return;

        Vector2 size = panel.sizeDelta;
        Vector2 desired = local + new Vector2(26f, 20f);
        Vector2 half = parentRect.rect.size * 0.5f;
        desired.x = Mathf.Clamp(desired.x, -half.x + size.x * 0.5f + 10f, half.x - size.x * 0.5f - 10f);
        desired.y = Mathf.Clamp(desired.y, -half.y + size.y * 0.5f + 10f, half.y - size.y * 0.5f - 10f);
        panel.anchoredPosition = desired;
    }
}
