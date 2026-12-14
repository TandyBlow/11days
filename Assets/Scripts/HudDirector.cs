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
    private TextMeshProUGUI moneyText;
    private TextMeshProUGUI goodsText;
    private Sprite moneySprite;
    private Sprite goodsSprite;
    private int lastPopulation = -1;
    private int lastStage = -1;
    private int lastMoney = -1;
    private int lastGoods = -1;
    private float stagePulse;
    private float moneyPulse;
    private float goodsPulse;
    private Button harvestAllChip;
    private Button restockAllChip;
    private Button tradeChip;
    private TextMeshProUGUI tradeLabel;
    private RectTransform supplyRoot;
    private TextMeshProUGUI supplyText;
    private RectTransform focusRoot;
    private TextMeshProUGUI focusText;
    private float nextBatchRefresh;
    private float nextSupplyRefresh;
    private float nextObjectiveRefresh;
    private bool prologueHidden;
    private bool objectiveHidden;
    public static bool ObjectiveCardVisible => instance != null && instance.objectiveCard != null && instance.objectiveCard.activeSelf;
    private static string hintOverride;
    private string lastOverrideText;

    // 序章尾段/教学：隐藏或替换第一天目标卡
    public static void SetHintOverride(string text)
    {
        hintOverride = text;
        if (instance != null) instance.lastOverrideText = null;
    }

    public static void SetObjectiveHidden(bool hidden)
    {
        if (instance == null) return;
        instance.objectiveHidden = hidden;
        if (hidden && instance.objectiveCard != null && instance.objectiveCard.activeSelf)
            instance.objectiveCard.SetActive(false);
    }

    public static void SetPrologueHidden(bool hidden)
    {
        if (instance == null) return;
        instance.prologueHidden = hidden;
        if (hidden)
        {
            instance.HideAllPieces();
            return;
        }
        if (instance.populationChip != null) instance.populationChip.SetActive(true);
        if (instance.objectiveCard != null) instance.objectiveCard.SetActive(!instance.objectiveHidden);
        if (instance.supplyRoot != null) instance.supplyRoot.gameObject.SetActive(true);
        if (instance.focusRoot != null) instance.focusRoot.gameObject.SetActive(true);
        if (instance.harvestAllChip != null) instance.harvestAllChip.gameObject.SetActive(true);
        if (instance.restockAllChip != null) instance.restockAllChip.gameObject.SetActive(true);
        if (instance.tradeChip != null) instance.tradeChip.gameObject.SetActive(true);
        instance.lastStage = -1;
        instance.lastOverrideText = null;
    }

    private void HideAllPieces()
    {
        if (populationChip != null && populationChip.activeSelf) populationChip.SetActive(false);
        if (objectiveCard != null && objectiveCard.activeSelf) objectiveCard.SetActive(false);
        if (toastRoot != null && toastRoot.activeSelf) toastRoot.SetActive(false);
        if (harvestAllChip != null && harvestAllChip.gameObject.activeSelf) harvestAllChip.gameObject.SetActive(false);
        if (restockAllChip != null && restockAllChip.gameObject.activeSelf) restockAllChip.gameObject.SetActive(false);
        if (tradeChip != null && tradeChip.gameObject.activeSelf) tradeChip.gameObject.SetActive(false);
        if (supplyRoot != null && supplyRoot.gameObject.activeSelf) supplyRoot.gameObject.SetActive(false);
        if (focusRoot != null && focusRoot.gameObject.activeSelf) focusRoot.gameObject.SetActive(false);
    }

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
        BuildBatchChips();
        BuildSupplyStrip();

        moneyText = FindText(hudParent, "Money_text");
        goodsText = FindText(hudParent, "Goods_text");
        moneySprite = FindImage(hudParent, "Money_icon")?.sprite;
        goodsSprite = FindImage(hudParent, "Goods_icon")?.sprite;
        lastMoney = GameManager.Instance != null ? GameManager.Instance.money : -1;
        lastGoods = GameManager.Instance != null ? GameManager.Instance.goods : -1;
    }

    public static void FlyResource(Vector3 worldPosition, bool money, int amount)
    {
        instance?.StartResourceFlight(worldPosition, money, amount);
    }

    public static void ClearFlights()
    {
        instance?.ClearFlightsInternal();
    }

    private void ClearFlightsInternal()
    {
        if (hudParent == null) return;
        for (int i = hudParent.childCount - 1; i >= 0; i--)
        {
            Transform child = hudParent.GetChild(i);
            if (child.name == "FlyMoney" || child.name == "FlyGoods") Destroy(child.gameObject);
        }
    }

    private void StartResourceFlight(Vector3 worldPosition, bool money, int amount)
    {
        if (canvas == null || hudParent == null) return;
        Camera cam = Camera.main;
        if (cam == null) return;
        Transform target = money ? moneyText?.transform : goodsText?.transform;
        if (target == null) return;

        Vector3 screen3 = cam.WorldToScreenPoint(worldPosition);
        if (screen3.z < 0f) return;
        RectTransform hudRect = hudParent as RectTransform;
        if (hudRect == null) return;
        Camera uiCam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(hudRect, new Vector2(screen3.x, screen3.y), uiCam, out Vector2 startLocal)) return;
        Vector2 targetScreen = RectTransformUtility.WorldToScreenPoint(uiCam, target.position);
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(hudRect, targetScreen, uiCam, out Vector2 endLocal)) return;

        int count = Mathf.Clamp(amount / 5 + 2, 3, 6);
        Sprite sprite = money ? moneySprite : goodsSprite;
        Color dotColor = money ? new Color(1f, 0.86f, 0.4f, 1f) : new Color(0.92f, 0.82f, 0.62f, 1f);
        for (int i = 0; i < count; i++)
        {
            var go = new GameObject(money ? "FlyMoney" : "FlyGoods", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(hudParent, false);
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(30f, 30f);
            rt.SetAsLastSibling();
            var img = go.GetComponent<Image>();
            img.sprite = sprite != null ? sprite : UiKit.DotSprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
            img.color = sprite != null ? Color.white : dotColor;
            var runner = go.AddComponent<ResourceFlightRunner>();
            Vector2 offset = new Vector2(Random.Range(-14f, 14f), Random.Range(-8f, 16f));
            runner.Init(rt, startLocal + offset, endLocal, i * 0.035f, 0.45f + Random.Range(-0.04f, 0.04f));
        }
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
        while (t < 0.25f) { if (group == null) yield break; t += Time.unscaledDeltaTime; group.alpha = Mathf.Clamp01(t / 0.25f); yield return null; }
        yield return new WaitForSecondsRealtime(2.4f);
        t = 0f;
        while (t < 0.5f) { if (group == null) yield break; t += Time.unscaledDeltaTime; group.alpha = 1f - Mathf.Clamp01(t / 0.5f); yield return null; }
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

    private void BuildBatchChips()
    {
        Transform parent = hudParent != null ? hudParent : canvas.transform;
        harvestAllChip = UiKit.CreateButton(parent, "收获全部", new Vector2(200f, 58f),
            Vector2.zero, () => BuildManager.Instance?.HarvestAll(), 26f);
        restockAllChip = UiKit.CreateButton(parent, "补货全部", new Vector2(200f, 58f),
            Vector2.zero, () => BuildManager.Instance?.RestockAll(), 26f);
        tradeChip = UiKit.CreateButton(parent, "外销余货", new Vector2(200f, 58f),
            Vector2.zero, () => TradeManager.SellSurplus(), 26f);
        tradeLabel = tradeChip.GetComponentInChildren<TextMeshProUGUI>();
        SetBottomCenter((RectTransform)harvestAllChip.transform, new Vector2(-110f, 40f));
        SetBottomCenter((RectTransform)restockAllChip.transform, new Vector2(100f, 40f));
        SetBottomCenter((RectTransform)tradeChip.transform, new Vector2(310f, 40f));
    }

    private void BuildSupplyStrip()
    {
        Transform parent = hudParent != null ? hudParent : canvas.transform;

        supplyRoot = UiKit.CreateRect("SupplyStrip", parent);
        supplyRoot.sizeDelta = new Vector2(620f, 40f);
        UiKit.AddImage(supplyRoot, UiKit.PanelSprite, new Color(1f, 0.98f, 0.9f, 0.72f));
        supplyText = UiKit.CreateText(supplyRoot, "Text", "", 21f, Vector2.zero,
            new Vector2(596f, 34f), new Color(0.33f, 0.28f, 0.22f));
        supplyText.enableWordWrapping = false;
        SetBottomCenter(supplyRoot, new Vector2(40f, 112f));

        focusRoot = UiKit.CreateRect("FocusChip", parent);
        focusRoot.sizeDelta = new Vector2(170f, 40f);
        UiKit.AddImage(focusRoot, UiKit.PanelSprite, new Color(0.9f, 0.96f, 0.92f, 0.82f));
        focusText = UiKit.CreateText(focusRoot, "Text", "", 20f, Vector2.zero,
            new Vector2(160f, 34f), new Color(0.18f, 0.45f, 0.4f));
        focusText.enableWordWrapping = false;
        SetBottomCenter(focusRoot, new Vector2(400f, 112f));
    }

    private static void SetBottomCenter(RectTransform rect, Vector2 position)
    {
        rect.anchorMin = new Vector2(0.5f, 0f);
        rect.anchorMax = new Vector2(0.5f, 0f);
        rect.anchoredPosition = position;
    }

    private void Update()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null) return;
        if (prologueHidden)
        {
            HideAllPieces();
            return;
        }

        // 第十日演出时让画面只留下岛和字幕
        if (gm.CurrentState == GameState.Finale)
        {
            if (populationChip != null && populationChip.activeSelf) populationChip.SetActive(false);
            if (objectiveCard != null && objectiveCard.activeSelf) objectiveCard.SetActive(false);
            if (toastRoot != null) toastRoot.SetActive(false);
            if (harvestAllChip != null) harvestAllChip.gameObject.SetActive(false);
            if (restockAllChip != null) restockAllChip.gameObject.SetActive(false);
            if (tradeChip != null) tradeChip.gameObject.SetActive(false);
            if (supplyRoot != null) supplyRoot.gameObject.SetActive(false);
            if (focusRoot != null) focusRoot.gameObject.SetActive(false);
            return;
        }

        if (lastMoney >= 0 && gm.money != lastMoney) moneyPulse = 0.18f;
        lastMoney = gm.money;
        if (lastGoods >= 0 && gm.goods != lastGoods) goodsPulse = 0.18f;
        lastGoods = gm.goods;
        if (moneyPulse > 0f && moneyText != null)
        {
            moneyPulse -= Time.unscaledDeltaTime;
            moneyText.transform.localScale = Vector3.one * Mathf.Lerp(1f, 1.12f, Mathf.Clamp01(moneyPulse / 0.18f));
        }
        else if (moneyText != null) moneyText.transform.localScale = Vector3.one;
        if (goodsPulse > 0f && goodsText != null)
        {
            goodsPulse -= Time.unscaledDeltaTime;
            goodsText.transform.localScale = Vector3.one * Mathf.Lerp(1f, 1.12f, Mathf.Clamp01(goodsPulse / 0.18f));
        }
        else if (goodsText != null) goodsText.transform.localScale = Vector3.one;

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

        UpdateBatchChips();
        UpdateSupplyStrip();
        UpdateObjective(false);
    }

    private void UpdateBatchChips()
    {
        GameManager gm = GameManager.Instance;
        BuildManager bm = BuildManager.Instance;
        bool visible = gm != null && gm.CurrentState == GameState.Normal
                       && !BuildMenuUI.IsAnyMenuOpen && !CropPicker.IsOpen
                       && (bm == null || !bm.IsInDemolishMode);
        if (harvestAllChip != null) harvestAllChip.gameObject.SetActive(visible);
        if (restockAllChip != null) restockAllChip.gameObject.SetActive(visible);
        if (tradeChip != null) tradeChip.gameObject.SetActive(visible);
        if (!visible || bm == null || harvestAllChip == null || restockAllChip == null) return;
        if (Time.unscaledTime < nextBatchRefresh) return;

        nextBatchRefresh = Time.unscaledTime + 0.25f;
        harvestAllChip.interactable = bm.HasHarvestTargets();
        restockAllChip.interactable = bm.HasRestockTargets();
        if (tradeChip != null && gm != null)
        {
            bool ordered = TradeManager.LastOrderDay == gm.day;
            int quote = ordered ? 0 : TradeManager.Quote(gm.goods, gm.population, gm.day);
            tradeChip.interactable = quote > 0;
            if (tradeLabel != null)
                tradeLabel.text = ordered ? "今日已外销" : quote > 0 ? $"外销 +{quote}金" : "外销余货";
        }
    }

    private void UpdateSupplyStrip()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null || supplyText == null) return;

        bool visible = (gm.CurrentState == GameState.Normal || gm.CurrentState == GameState.Building)
                       && !BuildMenuUI.IsAnyMenuOpen && !CropPicker.IsOpen;
        if (supplyRoot != null) supplyRoot.gameObject.SetActive(visible);
        // 第一天还没有焦点可选，别放一个“焦点：无”的噪音
        if (focusRoot != null) focusRoot.gameObject.SetActive(visible && gm.day > 1);
        if (!visible || Time.unscaledTime < nextSupplyRefresh) return;

        nextSupplyRefresh = Time.unscaledTime + 0.5f;
        EconomyMath.TownFlow flow = EconomyMath.MeasureTown(gm.population,
            gm.FarmSpeedMultiplier, gm.ShopSpeedMultiplier);
        bool hungry = gm.goods < gm.population;
        supplyText.text = hungry
            ? $"货物 +{flow.GoodsPerMinute:0}/分 · 商铺 {Signed(flow.DemandPerMinute)} · 口粮 {Signed(flow.FoodPerMinute)} · 缺粮 {gm.goods}/{gm.population}"
            : $"货物 +{flow.GoodsPerMinute:0}/分 · 商铺 {Signed(flow.DemandPerMinute)} · 口粮 {Signed(flow.FoodPerMinute)}";
        supplyText.color = hungry ? new Color(0.72f, 0.22f, 0.16f) : new Color(0.33f, 0.28f, 0.22f);
        if (focusText != null)
        {
            focusText.text = gm.DawnChoicePending
                ? "焦点：待选"
                : "焦点：" + GameManager.FocusName(gm.CurrentFocus);
        }
    }

    // 零需求显示 0，不显示 -0
    private static string Signed(float value)
    {
        int rounded = Mathf.RoundToInt(value);
        return rounded > 0 ? "-" + rounded : "0";
    }

    private void UpdateObjective(bool force)
    {
        if (objectiveCard == null) return;
        GameManager gm = GameManager.Instance;
        if (gm == null) return;
        if (prologueHidden) return;
        if (objectiveHidden)
        {
            if (objectiveCard.activeSelf) objectiveCard.SetActive(false);
            return;
        }
        if (!string.IsNullOrEmpty(hintOverride))
        {
            if (!force && hintOverride == lastOverrideText && objectiveCard.activeSelf) return;
            lastOverrideText = hintOverride;
            objectiveCard.SetActive(true);
            objectiveText.text = hintOverride;
            objectiveText.color = new Color(0.32f, 0.28f, 0.22f);
            FitObjectiveCard();
            return;
        }
        lastOverrideText = null;

        if (gm.day > 1)
        {
            // 每天都有目标：从当前最大瓶颈生成，不规定唯一解法
            if (Time.unscaledTime < nextObjectiveRefresh) return;
            nextObjectiveRefresh = Time.unscaledTime + 2f;
            EconomyMath.TownFlow flow = EconomyMath.MeasureTown(gm.population,
                gm.FarmSpeedMultiplier, gm.ShopSpeedMultiplier);
            string dailyHint;
            if (flow.Shops == 0)
                dailyHint = "没有商铺：在住宅附近建一间，把货物变成现金";
            else if (flow.GoodsPerMinute + 0.01f < flow.FoodPerMinute + flow.DemandPerMinute)
                dailyHint = "口粮/货物偏紧：建一块田，或先把成熟作物收掉";
            else if (flow.DemandPerMinute < 1f)
                dailyHint = "商铺缺客：把路连到住宅，或在附近建新住宅";
            else if (TradeManager.Surplus(gm.goods, gm.population) >= 400 && gm.day < 8)
                dailyHint = $"货物余 {TradeManager.Surplus(gm.goods, gm.population)}：外销换现金，集市日更贵";
            else if (gm.day >= 8)
                dailyHint = gm.isNewGamePlus
                    ? "第十日将近：树/瞭望塔/喷泉 + 真建筑护盾或强化"
                    : "第十日将近：树、瞭望塔、喷泉各有用处，别只堆树";
            else
                dailyHint = "今天有余量：升级住宅/商铺，或存货物等市场日";
            objectiveCard.SetActive(true);
            objectiveText.text = dailyHint;
            objectiveText.color = new Color(0.32f, 0.28f, 0.22f);
            FitObjectiveCard();
            return;
        }

        // 按“建造→收租→收获”的顺序提示第一个没做的动作
        int stage = 0;
        if (gm.totalBuildingsPlaced > 0) stage = 1;
        if (stage == 1 && gm.totalMoneyCollected > 0) stage = 2;
        if (stage == 2 && gm.totalGoodsHarvested > 0) stage = 3;
        if (!force && stage == lastStage) return;
        lastStage = stage;

        string hint;
        switch (stage)
        {
            case 0: hint = "先建第一栋建筑：右下角“建造”"; break;
            case 1: hint = "点击冒泡泡的住宅，收第一笔租金"; break;
            case 2: hint = "点击成熟农田，收获第一批货物"; break;
            default: hint = "基础操作都会了。剩下的时间，看你想把岛变成什么样。"; break;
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
        if (HudSkin19.Instance != null) HudSkin19.Instance.ApplyObjectiveLayout();
    }

    private void HideObjective()
    {
        if (objectiveCard != null) objectiveCard.SetActive(false);
    }

    private static TextMeshProUGUI FindText(Transform root, string name)
    {
        foreach (var text in root.GetComponentsInChildren<TextMeshProUGUI>(true))
            if (text.name == name) return text;
        return null;
    }

    private static Image FindImage(Transform root, string name)
    {
        foreach (var image in root.GetComponentsInChildren<Image>(true))
            if (image.name == name) return image;
        return null;
    }

    private class ResourceFlightRunner : MonoBehaviour
    {
        private RectTransform rt;
        private Vector2 start;
        private Vector2 control;
        private Vector2 end;
        private float delay;
        private float duration;
        private float age;
        private Image img;
        private Color baseColor;

        public void Init(RectTransform rect, Vector2 startPos, Vector2 endPos, float delayTime, float life)
        {
            rt = rect;
            start = startPos;
            end = endPos;
            delay = delayTime;
            duration = life;
            control = (start + end) * 0.5f + new Vector2(Random.Range(-60f, 60f), 90f);
            img = GetComponent<Image>();
            baseColor = img.color;
            rt.anchoredPosition = start;
        }

        private void Update()
        {
            age += Time.unscaledDeltaTime;
            if (age < delay) return;
            float t = Mathf.Clamp01((age - delay) / duration);
            float e = t * t * (3f - 2f * t);
            Vector2 a = Vector2.Lerp(start, control, e);
            Vector2 b = Vector2.Lerp(control, end, e);
            rt.anchoredPosition = Vector2.Lerp(a, b, e);
            rt.localScale = Vector3.one * Mathf.Lerp(0.8f, 0.35f, e);
            if (img != null)
            {
                float alpha = t < 0.75f ? 1f : 1f - (t - 0.75f) / 0.25f;
                img.color = new Color(baseColor.r, baseColor.g, baseColor.b, alpha);
            }
            if (t >= 1f) Destroy(gameObject);
        }
    }
}
