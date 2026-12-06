// BuildingInstance.cs
using UnityEngine;
using System.Collections;
using System.Linq;

public class BuildingInstance : MonoBehaviour
{
    // 定义建筑状态
    public enum BuildingState { plantsRequired, goodsRequired, rewardsRequired, waiting }

    [Header("组件引用")]
    [SerializeField]
    private GameObject interactionBubble; // 在Prefab中将小泡泡对象拖到这里
    private SpriteRenderer buildingRenderer;
    private SpriteRenderer bubbleRenderer;

    [Header("泡泡图标")]
    [Tooltip("需要补货时显示的图标")]
    [SerializeField] private Sprite goodsBubbleSprite;
    [Tooltip("可以收获时显示的图标")]
    [SerializeField] private Sprite cashBubbleSprite;

    [Header("农田贴图")]
    [Tooltip("可种植状态的贴图")]
    [SerializeField] private Sprite plantableSprite;
    [Tooltip("生长中状态的贴图")]
    [SerializeField] private Sprite growingSprite;
    [Tooltip("可收获状态的贴图")]
    [SerializeField] private Sprite harvestableSprite;

    // 内部状态变量
    private BuildingData buildingData;
    private BuildingState currentState;
    private float timer;
    private int stockCounter; // 仅用于商业建筑

    // 道路连接状态
    private bool isConnectedToRoad = false;
    // 读档后首帧补连接时不能重走 ChangeState，否则会重置计时/库存
    private bool restoredFromSave;

    // 施工：-1 = 已完工；0..required-1 = 施工中。自动推进，点击可加速。
    private int constructionStage = -1;
    private int requiredStages;
    private float constructionTimer;
    private GameObject scaffoldObject;
    private static Sprite buildBubbleSpriteCache;
    private const float AutoBuildSeconds = 5f;

    // 作物：只对农田有意义，默认小麦
    private int cropIndex = 1;

    // 租金代收：第 3 天起，琪拉会在租金就绪 12 秒后替玩家收掉
    [Header("租金代收")]
    [SerializeField] private int autoCollectFromDay = 3;
    [SerializeField] private float autoCollectDelay = 12f;
    private float autoCollectTimer;
    private static float lastFoodWarnTime;

    /// <summary>实际收租周期；第 3 天起代收会额外等 12 秒。</summary>
    public float EffectiveRentCycleSeconds
    {
        get
        {
            bool auto = GameManager.Instance != null && GameManager.Instance.day >= autoCollectFromDay;
            return buildingData.rewardsTime + (auto ? autoCollectDelay : 0f);
        }
    }

    // 点击反馈用的协程与基准缩放
    private Coroutine punchCoroutine;
    private Vector3 baseLocalScale = Vector3.one;
    private static float lastAutoCoinSfxTime;

    // 道路 16 种邻接贴图，按需加载
    private static Sprite[] roadSprites;

    public void Initialize(BuildingData data)
    {
        this.buildingData = data;
        baseLocalScale = transform.localScale;
        
        buildingRenderer = GetComponent<SpriteRenderer>();
        if (interactionBubble != null)
        {
            bubbleRenderer = interactionBubble.GetComponent<SpriteRenderer>();
            if (buildingRenderer != null && bubbleRenderer != null)
            {
                // 确保它们在同一个Sorting Layer
                bubbleRenderer.sortingLayerID = buildingRenderer.sortingLayerID;
                // 将泡泡的Order设置得比建筑高一点
                bubbleRenderer.sortingOrder = buildingRenderer.sortingOrder + 1;
                // 气泡按当前贴图实际顶部定位，换画后不悬空
                float scaleY = Mathf.Max(0.0001f, transform.lossyScale.y);
                float topLocal = (buildingRenderer.bounds.max.y - transform.position.y) / scaleY;
                Vector3 lp = interactionBubble.transform.localPosition;
                interactionBubble.transform.localPosition = new Vector3(lp.x, topLocal + 0.05f / scaleY, lp.z);
            }

        }
        else
        {
             if(data.buildingType == BuildingType.Commercial || data.buildingType == BuildingType.Residential)
             {
                 Debug.LogError($"建筑 {data.buildingName} 没有分配交互气泡！");
             }
        }
        
        if (buildingRenderer == null)
        {
             Debug.LogError($"建筑 {data.buildingName} 的Prefab上没有找到SpriteRenderer！");
        }

        // 第 6 天起的燃烧征兆。挂在 Initialize 里，这样建造、读档、初始布局三条创建路径都覆盖。
        // 道路不参与（它既无血条也不进结局结算，闪起来只会误导玩家）。
        if (data.buildingType != BuildingType.Road && GetComponent<BuildingBurnFlicker>() == null)
        {
            gameObject.AddComponent<BuildingBurnFlicker>();
        }

        // 悬停/选中淡出；道路与农田是地面贴图，不参与
        if (data.buildingType != BuildingType.Road && data.buildingType != BuildingType.Farmland
            && GetComponent<BuildingFade>() == null)
        {
            gameObject.AddComponent<BuildingFade>();
        }

        // 落地阴影：按数据里的足迹格数放置，而不是按贴图宽度
        GroundShadow.Attach(this, data.buildingType, data.width, data.height);

        // 路砖下铺一条 4×4 土床，避免路缘直接切在草地上
        if (data.buildingType == BuildingType.Road) RoadShoulder.Attach(this);

        // 树会随风轻摆；喷泉/海洋之心不动
        if (data.buildingType == BuildingType.Decoration && data.towerRole == TowerRole.Single
            && !data.doesNotBecomeTower && !data.isSpecialReplacement
            && GetComponent<WindSway>() == null)
        {
            gameObject.AddComponent<WindSway>();
        }

        if (buildingData.buildingType == BuildingType.Residential || buildingData.buildingType == BuildingType.Commercial)
        {
            SetRoadConnection(false); 
        }
        else
        {
            SetRoadConnection(true);
        }

        if (buildingData.buildingType == BuildingType.Road) RefreshRoadSprite();

        switch (buildingData.buildingType)
        {
            case BuildingType.Residential:
                // 人口不在这里累加：加载布局/读档时 Initialize 会被重复调用，会导致人口翻倍。
                // 人口统一由 GameManager.RecalculatePopulation() 按网格上的住宅建筑推导。
                ChangeState(BuildingState.waiting);
                break;
            case BuildingType.Farmland:
                ChangeState(BuildingState.plantsRequired);
                break;
            case BuildingType.Commercial:
                ChangeState(BuildingState.goodsRequired);
                break;
            case BuildingType.Road:
            case BuildingType.Decoration:
                ChangeState(BuildingState.waiting);
                if (interactionBubble != null)
                {
                    interactionBubble.SetActive(false);
                }
                break;
        }

        Day1CelSprite.Apply(this, buildingData);
    }

    private void Update()
    {
        // 没被 Initialize 过的实例（例如只作为标记的喷泉对象）不执行任何逻辑
        if (buildingData == null) return;
        // 只有 Normal 且晨卡已结束才跑经济；换日/建造/终局期间停止售卖、生长与施工
        GameManager gm = GameManager.Instance;
        if (gm != null && (gm.CurrentState != GameState.Normal || gm.DawnChoicePending)) return;

        if (IsUnderConstruction)
        {
            constructionTimer -= Time.deltaTime;
            if (constructionTimer <= 0f) AdvanceConstruction(true);
            return;
        }

        // 农田的生长逻辑独立处理
        if (buildingData.buildingType == BuildingType.Farmland)
        {
            if (currentState == BuildingState.waiting) // "waiting" 状态对农田来说就是 "生长中"
            {
                // 农田焦点让生长快 20%
                float speed = GameManager.Instance != null ? GameManager.Instance.FarmSpeedMultiplier : 1f;
                timer -= Time.deltaTime * speed;
                if (timer <= 0)
                {
                    ChangeState(BuildingState.rewardsRequired); // 生长完成，进入可收获状态
                }
            }
            return; // 农田不执行后续的商业逻辑
        }

        // 租金代收：只处理住宅的可收取状态，玩家早点掉仍然照常
        if (buildingData.buildingType == BuildingType.Residential
            && currentState == BuildingState.rewardsRequired && isConnectedToRoad)
        {
            GameManager rentGm = GameManager.Instance;
            if (rentGm != null && rentGm.CurrentState == GameState.Normal)
            {
                // 第 3 天开始时，已经在等收租的房子也要补上代收计时
                if (autoCollectTimer <= 0f && rentGm.day >= autoCollectFromDay)
                {
                    autoCollectTimer = autoCollectDelay;
                }
                if (autoCollectTimer > 0f)
                {
                    autoCollectTimer -= Time.deltaTime;
                    if (autoCollectTimer <= 0f)
                    {
                        autoCollectTimer = 0f;
                        HandleInteractionInternal();
                    }
                }
            }
            return;
        }

        // 其他建筑（住宅、商业）的逻辑
        if (!isConnectedToRoad || currentState != BuildingState.waiting) return;

        // 商铺焦点让售卖快 20%
        float shopSpeed = buildingData.buildingType == BuildingType.Commercial && GameManager.Instance != null
            ? GameManager.Instance.ShopSpeedMultiplier
            : 1f;
        timer -= Time.deltaTime * shopSpeed;

        if (timer <= 0)
        {
            switch (buildingData.buildingType)
            {
                case BuildingType.Residential:
                    ChangeState(BuildingState.rewardsRequired);
                    break;
                case BuildingType.Commercial:
                    HandleCommercialSale();
                    break;
            }
        }
    }

    private void LateUpdate()
    {
        // 只要泡泡是激活的，就每帧强制更新它的 sortingOrder
        if (interactionBubble != null && interactionBubble.activeSelf && bubbleRenderer != null && buildingRenderer != null)
        {
            // 核心逻辑：直接读取建筑的sortingOrder，然后+1
            // 这就绕过了所有复杂的计算，直接拿结果
            // （用 Initialize 中缓存的 buildingRenderer，避免每帧 GetComponent）
            bubbleRenderer.sortingOrder = buildingRenderer.sortingOrder + 1;
        }

        if (scaffoldObject != null && buildingRenderer != null)
        {
            var scaffoldRenderer = scaffoldObject.GetComponent<SpriteRenderer>();
            if (scaffoldRenderer != null) scaffoldRenderer.sortingOrder = buildingRenderer.sortingOrder + 2;
        }
    }


    private void HandleCommercialSale()
    {
        timer = EconomyMath.CommercialSellIntervalSeconds;
        // 没有库存就回去等补货，不能凭空成交
        if (stockCounter <= 0)
        {
            ChangeState(BuildingState.goodsRequired);
            return;
        }
        // 只服务道路连通、距离内的住宅；不再按全城人口平均分
        float sellChance = EconomyMath.LocalSellChance(this);

        if (Random.value < sellChance)
        {
            stockCounter--;
            Debug.Log($"{buildingData.buildingName} 卖出了一件商品, 剩余 {stockCounter}");

            if (stockCounter <= 0)
            {
                BankCommercialSale();
                ChangeState(BuildingState.goodsRequired);
            }
        }
    }

    // 自动入账：旧存档/手动路径仍走 rewardsRequired
    private void BankCommercialSale()
    {
        GameManager gameManager = GameManager.Instance;
        gameManager.AddMoney(buildingData.rewards);
        gameManager.totalMoneyCollected += buildingData.rewards;
        gameManager.totalShopIncome += buildingData.rewards;
        if (IsOnScreen(transform.position + Vector3.up * 0.45f))
        {
            HudDirector.FlyResource(transform.position + Vector3.up * 0.45f, true, buildingData.rewards);
        }
        if (Time.unscaledTime - lastAutoCoinSfxTime >= 0.15f)
        {
            lastAutoCoinSfxTime = Time.unscaledTime;
            AudioManager.PlaySfx("coin", 0.6f, Random.Range(0.98f, 1.04f));
        }
        FeedbackFx.Coins(transform.position + Vector3.up * 0.35f, 3);
    }

    private static bool IsOnScreen(Vector3 worldPosition)
    {
        Camera cam = Camera.main;
        if (cam == null) return false;
        Vector3 screen = cam.WorldToScreenPoint(worldPosition);
        return screen.z > 0f && screen.x >= 0f && screen.y >= 0f
               && screen.x <= Screen.width && screen.y <= Screen.height;
    }

    private void ChangeState(BuildingState newState)
    {
        currentState = newState;
        autoCollectTimer = 0f;
        if (newState == BuildingState.rewardsRequired
            && buildingData.buildingType == BuildingType.Residential
            && GameManager.Instance != null
            && GameManager.Instance.day >= autoCollectFromDay)
        {
            autoCollectTimer = autoCollectDelay;
        }
        Debug.Log($"{buildingData.buildingName} 进入状态: {newState}");

        // --- 农田的特殊状态处理：更换贴图 ---
        if (buildingData.buildingType == BuildingType.Farmland)
        {
            if (interactionBubble != null) interactionBubble.SetActive(false); // 确保农田绝不显示泡泡

            switch (newState)
            {
                case BuildingState.plantsRequired: // 可种植
                    if(buildingRenderer != null) buildingRenderer.sprite = plantableSprite;
                    break;
                case BuildingState.waiting: // 生长中
                    if(buildingRenderer != null) buildingRenderer.sprite = growingSprite;
                    timer = CropTable.Get(cropIndex).Seconds; // 开始生长计时
                    break;
                case BuildingState.rewardsRequired: // 可收获
                    if(buildingRenderer != null) buildingRenderer.sprite = harvestableSprite;
                    break;
            }
            if (buildingRenderer != null)
            {
                buildingRenderer.color = newState == BuildingState.plantsRequired
                    ? Color.white
                    : CropTable.Get(cropIndex).Tint;
            }
            return; // 农田的状态视觉逻辑到此为止
        }

        // --- 其他建筑的泡泡逻辑 ---
        bool shouldShowBubble = (newState == BuildingState.goodsRequired || newState == BuildingState.rewardsRequired)
                                && isConnectedToRoad && !InFinale;
                                
        if(interactionBubble != null)
        {
            interactionBubble.SetActive(shouldShowBubble);

            if (shouldShowBubble && bubbleRenderer != null)
            {
                switch (newState)
                {
                    case BuildingState.goodsRequired:
                        bubbleRenderer.sprite = goodsBubbleSprite;
                        break;
                    case BuildingState.rewardsRequired:
                        bubbleRenderer.sprite = cashBubbleSprite; // 农田已排除，这里只会是现金
                        break;
                }
            }
        }

        // 进入新状态时的初始化操作 (农田的计时器已在上面处理)
        if (newState == BuildingState.waiting)
        {
            switch (buildingData.buildingType)
            {
                case BuildingType.Residential:
                    timer = buildingData.rewardsTime;
                    break;
                case BuildingType.Commercial:
                    // 库存只能由补货动作填充；等待状态本身不再白送一批货
                    timer = EconomyMath.CommercialSellIntervalSeconds;
                    break;
            }
        }
    }

    /// 点击建筑的统一入口：执行真正的逻辑，并在确实做成了一件事时给一个形变反馈。
    /// 没有音频资源，所以这一下缩放是当前唯一的即时手感来源。
    public void HandleInteraction()
    {
        if (buildingData == null) return;
        if (GameManager.Instance != null && GameManager.Instance.CurrentState != GameState.Normal) return;

        if (IsUnderConstruction)
        {
            AdvanceConstruction(false);
            PlayPunch();
            return;
        }

        GameManager gameManager = GameManager.Instance;
        int moneyBefore = gameManager != null ? gameManager.money : 0;
        int goodsBefore = gameManager != null ? gameManager.goods : 0;
        BuildingState stateBefore = currentState;

        HandleInteractionInternal();

        // 种植不改变资源，只改变状态；收租/收获/补货则由数值变化体现
        bool didSomething = stateBefore != currentState
                            || (gameManager != null && (gameManager.money != moneyBefore || gameManager.goods != goodsBefore));

        if (didSomething) PlayPunch();
    }

    private void HandleInteractionInternal()
    {
        if (GameManager.Instance != null && GameManager.Instance.CurrentState != GameState.Normal) return;
        if (!isConnectedToRoad)
        {
            AudioManager.PlaySfx("error", 0.7f);
            FeedbackFx.Popup(transform.position + Vector3.up * 0.3f, "未连接道路", new Color(1f, 0.55f, 0.45f));
            return;
        }

        switch (currentState)
        {
            case BuildingState.waiting:
                // 生长中的农田点击打开换作物
                if (buildingData.buildingType == BuildingType.Farmland) CropPicker.Show(this);
                return;

            case BuildingState.plantsRequired:
                // 先让玩家挑作物，选完才进入生长
                CropPicker.Show(this);
                break;

            case BuildingState.goodsRequired:
            {
                int spent = TryRestock();
                if (spent > 0)
                {
                    AudioManager.PlaySfx("restock", 0.9f);
                    FeedbackFx.Popup(transform.position + Vector3.up * 0.35f, $"-{spent} 货物", new Color(0.85f, 0.78f, 1f));
                }
                else
                {
                    AudioManager.PlaySfx("error", 0.8f);
                    FeedbackFx.Popup(transform.position + Vector3.up * 0.35f, "货物不足", new Color(1f, 0.55f, 0.45f));
                }
                break;
            }

            case BuildingState.rewardsRequired:
                if (buildingData.buildingType == BuildingType.Farmland)
                {
                    int harvested = TryHarvest();
                    if (harvested > 0)
                    {
                        HudDirector.FlyResource(transform.position + Vector3.up * 0.45f, false, harvested);
                        AudioManager.PlaySfx("harvest", 0.9f);
                        FeedbackFx.Popup(transform.position + Vector3.up * 0.35f, $"+{harvested} 货物", new Color(0.72f, 0.95f, 0.68f));
                        FeedbackFx.Crystal(transform.position + Vector3.up * 0.3f, new Color(1f, 0.88f, 0.55f, 0.9f), 6, 0.45f);
                    }
                }
                else if (buildingData.buildingType == BuildingType.Residential)
                {
                    CollectResidentialRent();
                }
                else
                {
                    CollectCommercialReward();
                }
                break;
        }
    }

    // 住户要吃饭：每次收租消耗 population 点货物，缺粮只交一半租金
    private void CollectResidentialRent()
    {
        int food = Mathf.Max(0, buildingData.population);
        int pay = buildingData.rewards;
        if (food > 0)
        {
            // 缺粮也要把剩下的粮吃掉，不能出现“饿着还囤粮”的漏洞
            int fed = Mathf.Min(GameManager.Instance.goods, food);
            if (fed > 0) GameManager.Instance.AddGoods(-fed);
            if (fed < food)
            {
                pay = Mathf.Max(1, buildingData.rewards / 2);
                GameManager.Instance.foodShortageCount++;
                FeedbackFx.Popup(transform.position + Vector3.up * 0.45f, "缺粮", new Color(1f, 0.55f, 0.45f));
                if (Time.unscaledTime - lastFoodWarnTime > 20f)
                {
                    lastFoodWarnTime = Time.unscaledTime;
                    HudDirector.Toast("口粮不足：住宅只交一半租金");
                }
            }
        }

        GameManager.Instance.AddMoney(pay);
        GameManager.Instance.totalMoneyCollected += pay;
        GameManager.Instance.totalRentIncome += pay;
        HudDirector.FlyResource(transform.position + Vector3.up * 0.45f, true, pay);
        ChangeState(BuildingState.waiting);
        AudioManager.PlaySfx("coin", 0.9f, Random.Range(0.98f, 1.04f));
        FeedbackFx.Coins(transform.position + Vector3.up * 0.35f, 4);
        FeedbackFx.Popup(transform.position + Vector3.up * 0.45f, $"+{pay}", new Color(1f, 0.86f, 0.42f));
    }

    private void CollectCommercialReward()
    {
        GameManager.Instance.AddMoney(buildingData.rewards);
        GameManager.Instance.totalMoneyCollected += buildingData.rewards;
        GameManager.Instance.totalShopIncome += buildingData.rewards;
        HudDirector.FlyResource(transform.position + Vector3.up * 0.45f, true, buildingData.rewards);
        ChangeState(BuildingState.goodsRequired);
        AudioManager.PlaySfx("coin", 0.9f, Random.Range(0.98f, 1.04f));
        FeedbackFx.Coins(transform.position + Vector3.up * 0.35f, 4);
        FeedbackFx.Popup(transform.position + Vector3.up * 0.45f, $"+{buildingData.rewards}", new Color(1f, 0.86f, 0.42f));
    }
    
    /// <summary>批量收获：只结算，不发反馈。返回货物数量。</summary>
    public int TryHarvest()
    {
        if (buildingData == null || buildingData.buildingType != BuildingType.Farmland) return 0;
        if (currentState != BuildingState.rewardsRequired) return 0;

        int harvested = CropTable.Get(cropIndex).Goods;
        GameManager.Instance.AddGoods(harvested);
        GameManager.Instance.totalGoodsHarvested += harvested;
        ChangeState(BuildingState.plantsRequired);
        // 自动补种沿用上一作物；换作物走 SwitchCrop
        PlantCrop(cropIndex, false);
        return harvested;
    }

    /// <summary>批量补货：只结算，不发反馈。返回消耗的货物数量。</summary>
    public int TryRestock()
    {
        if (buildingData == null || buildingData.buildingType != BuildingType.Commercial) return 0;
        if (currentState != BuildingState.goodsRequired || !isConnectedToRoad) return 0;

        int need = buildingData.goodsNeeded;
        if (GameManager.Instance.goods < need) return 0;
        GameManager.Instance.AddGoods(-need);
        ChangeState(BuildingState.waiting);
        stockCounter = need;
        return need;
    }

    private void PlayPunch()
    {
        if (!isActiveAndEnabled) return;
        if (punchCoroutine != null) StopCoroutine(punchCoroutine);
        punchCoroutine = StartCoroutine(PunchCoroutine());
    }

    private IEnumerator PunchCoroutine()
    {
        const float duration = 0.14f;
        const float strength = 0.12f;

        float timer = 0f;
        while (timer < duration)
        {
            timer += Time.deltaTime;
            float t = Mathf.Clamp01(timer / duration);
            transform.localScale = baseLocalScale * (1f + strength * Mathf.Sin(t * Mathf.PI));
            yield return null;
        }

        transform.localScale = baseLocalScale;
        punchCoroutine = null;
    }

    /// <summary>新落地时从 0.92 弹到 1.04 再落回 1，给放置一个短促的“咚”。</summary>
    public void PlayPlacementPop()
    {
        if (!isActiveAndEnabled) return;
        if (punchCoroutine != null) StopCoroutine(punchCoroutine);
        punchCoroutine = StartCoroutine(PlacementPopCoroutine());
    }

    private IEnumerator PlacementPopCoroutine()
    {
        const float duration = 0.24f;
        float timer = 0f;
        while (timer < duration)
        {
            timer += Time.deltaTime;
            float t = Mathf.Clamp01(timer / duration);
            float scale = t < 0.55f
                ? Mathf.Lerp(0.92f, 1.04f, EaseOut(t / 0.55f))
                : Mathf.Lerp(1.04f, 1f, Mathf.SmoothStep(0f, 1f, (t - 0.55f) / 0.45f));
            transform.localScale = baseLocalScale * scale;
            yield return null;
        }
        transform.localScale = baseLocalScale;
        punchCoroutine = null;
    }

    private static float EaseOut(float t)
    {
        return 1f - (1f - t) * (1f - t);
    }

    /// <summary>按四邻道路选取拼接贴图：1=+x 2=+y 4=-x 8=-y。</summary>
    public void RefreshRoadSprite()
    {
        if (buildingData == null || buildingData.buildingType != BuildingType.Road) return;
        GridSystem grid = BuildManager.Instance != null ? BuildManager.Instance.GetGrid() : null;
        if (grid == null) return;

        grid.GetXY(transform.position, out int x, out int y);
        int mask = 0;
        if (HasRoadAt(grid, x + buildingData.width, y + buildingData.height / 2)) mask |= 1;
        if (HasRoadAt(grid, x + buildingData.width / 2, y + buildingData.height)) mask |= 2;
        if (HasRoadAt(grid, x - 1, y + buildingData.height / 2)) mask |= 4;
        if (HasRoadAt(grid, x + buildingData.width / 2, y - 1)) mask |= 8;

        if (roadSprites == null)
        {
            roadSprites = new Sprite[16];
            for (int i = 0; i < roadSprites.Length; i++)
            {
                roadSprites[i] = Resources.Load<Sprite>($"Ground/Road/road_{i:00}");
            }
        }

        SpriteRenderer renderer = GetComponent<SpriteRenderer>();
        if (renderer != null && roadSprites[mask] != null) renderer.sprite = roadSprites[mask];
    }

    private static bool HasRoadAt(GridSystem grid, int x, int y)
    {
        PlacedObject placed = grid.GetGridObject(x, y)?.GetPlacedObject();
        BuildingData data = placed != null ? placed.GetBuildingData() : null;
        return data != null && data.buildingType == BuildingType.Road;
    }

    public void UpdateRoadConnectionStatus()
    {
        if (buildingData.buildingType != BuildingType.Residential && buildingData.buildingType != BuildingType.Commercial)
        {
            if (!isConnectedToRoad) SetRoadConnection(true);
            return;
        }
        
        var grid = BuildManager.Instance.GetGrid();
        if (grid == null) return;
        
        var gridObject = grid.GetGridObject(transform.position);
        if (gridObject == null) return;
        var placedObject = gridObject.GetPlacedObject();
        if (placedObject == null) return;

        var neighbors = grid.GetNeighborsOfArea(placedObject.GetOriginX(), placedObject.GetOriginY(), buildingData.width, buildingData.height);
        
        bool isNowConnected = neighbors.Any(neighbor => neighbor.GetBuildingData().buildingType == BuildingType.Road);
        
        if (isNowConnected != isConnectedToRoad)
        {
            SetRoadConnection(isNowConnected);
        }
    }

    private void SetRoadConnection(bool connected)
    {
        isConnectedToRoad = connected;
        
        if (connected)
        {
            Debug.Log($"{buildingData.buildingName} 已连接到道路，激活功能。");
            if (restoredFromSave)
            {
                // 读档路径：只刷新泡泡，保留存档里的 timer / stockCounter
                restoredFromSave = false;
                RefreshBubble();
            }
            else
            {
                ChangeState(currentState);
            }
        }
        else
        {
            Debug.Log($"{buildingData.buildingName} 未连接道路，功能已禁用。");
            if (interactionBubble != null)
            {
                interactionBubble.SetActive(false);
            }
        }
    }

    private void RefreshBubble()
    {
        if (interactionBubble == null) return;
        bool shouldShow = (currentState == BuildingState.goodsRequired || currentState == BuildingState.rewardsRequired)
                          && isConnectedToRoad && !InFinale;
        interactionBubble.SetActive(shouldShow);
        if (!shouldShow || bubbleRenderer == null) return;
        bubbleRenderer.sprite = currentState == BuildingState.goodsRequired ? goodsBubbleSprite : cashBubbleSprite;
    }

    public void RestoreState(BuildingSaveData data)
    {
        // 顺序很重要：ChangeState 会把 timer / stockCounter 重置成该状态的初始值
        // （农田的生长计时、商业的库存），所以必须先用存档值完成状态切换，再用存档值覆盖，
        // 否则读档后农田会重新开始生长、商业库存会回满（等于把玩家付的货退回去）。
        cropIndex = Mathf.Clamp(data.cropType, 0, CropTable.All.Length - 1);
        ChangeState(data.currentState);
        this.timer = data.timer;
        this.stockCounter = data.stockCounter;
        ApplyConstructionStage(data.constructionStage);
        restoredFromSave = true;
    }

    public BuildingSaveData GetSaveData(int gridX, int gridY)
    {
        if (buildingData == null) return null;
        return new BuildingSaveData
        {
            buildingName = buildingData.name,
            gridX = gridX,
            gridY = gridY,
            currentState = this.currentState,
            timer = this.timer,
            stockCounter = this.stockCounter,
            cropType = this.cropIndex,
            constructionStage = this.constructionStage
        };
    }

    // ------------------------------------------------------------------ 施工
    public bool IsUnderConstruction => constructionStage >= 0;
    public int ConstructionStage => constructionStage;
    public int RequiredStages => requiredStages;
    public string CropName => CropTable.Get(cropIndex).Name;
    public int CropIndex => cropIndex;

    private static int RequiredStagesFor(int cost)
    {
        if (cost < 500) return 2;
        if (cost < 3000) return 3;
        return 4;
    }

    /// 新放置的住宅/商铺先进入工地状态；道路、农田、装饰直接完工。
    public void BeginConstruction()
    {
        if (buildingData == null) return;
        if (buildingData.buildingType != BuildingType.Residential && buildingData.buildingType != BuildingType.Commercial)
        {
            constructionStage = -1;
            return;
        }
        requiredStages = RequiredStagesFor(buildingData.cost);
        constructionStage = 0;
        constructionTimer = AutoBuildSeconds;
        ShowConstructionVisuals();
    }

    public void ApplyConstructionStage(int stage)
    {
        if (buildingData == null) return;
        bool canConstruct = buildingData.buildingType == BuildingType.Residential
                            || buildingData.buildingType == BuildingType.Commercial;
        bool wasConstructing = scaffoldObject != null;
        if (!canConstruct || stage < 0)
        {
            constructionStage = -1;
            HideConstructionVisuals();
            if (wasConstructing) ChangeState(currentState);
            return;
        }
        requiredStages = RequiredStagesFor(buildingData.cost);
        constructionStage = Mathf.Clamp(stage, 0, requiredStages);
        if (constructionStage >= requiredStages)
        {
            constructionStage = -1;
            HideConstructionVisuals();
            if (wasConstructing) ChangeState(currentState);
            return;
        }
        // 读档回来时计时器默认是 0，不重置会在下一帧直接推进一级
        constructionTimer = AutoBuildSeconds;
        ShowConstructionVisuals();
    }

    private void ShowConstructionVisuals()
    {
        if (buildingRenderer != null)
        {
            float t = requiredStages <= 1 ? 1f : constructionStage / (float)(requiredStages - 1);
            buildingRenderer.color = new Color(1f, 1f, 1f, Mathf.Lerp(0.55f, 0.85f, t));
        }

        if (scaffoldObject == null)
        {
            Sprite scaffold = Resources.Load<Sprite>("UI/Scaffold");
            if (scaffold != null)
            {
                scaffoldObject = new GameObject("Scaffold");
                scaffoldObject.transform.SetParent(transform, false);
                scaffoldObject.transform.localPosition = Vector3.zero;
                var sr = scaffoldObject.AddComponent<SpriteRenderer>();
                sr.sprite = scaffold;
                sr.sortingLayerID = buildingRenderer != null
                    ? buildingRenderer.sortingLayerID
                    : SortingLayer.NameToID("Building");
                sr.sortingOrder = buildingRenderer != null ? buildingRenderer.sortingOrder + 2 : 1000;
            }
        }

        if (interactionBubble != null && bubbleRenderer != null)
        {
            if (buildBubbleSpriteCache == null) buildBubbleSpriteCache = Resources.Load<Sprite>("UI/bubble_build");
            if (buildBubbleSpriteCache != null) bubbleRenderer.sprite = buildBubbleSpriteCache;
            interactionBubble.SetActive(true);
        }
    }

    private void HideConstructionVisuals()
    {
        if (scaffoldObject != null)
        {
            Destroy(scaffoldObject);
            scaffoldObject = null;
        }
        if (buildingRenderer != null) buildingRenderer.color = Color.white;
    }

    private void AdvanceConstruction(bool automatic)
    {
        if (!IsUnderConstruction) return;
        constructionStage++;
        constructionTimer = AutoBuildSeconds;

        if (!automatic)
        {
            AudioManager.PlaySfx("build_advance", 0.75f, Random.Range(0.95f, 1.05f));
            FeedbackFx.Crystal(transform.position + Vector3.up * 0.25f,
                new Color(0.88f, 0.8f, 0.62f, 0.9f), 6, 0.55f);
        }

        if (constructionStage >= requiredStages) CompleteConstruction(false);
        else ShowConstructionVisuals();
    }

    private void CompleteConstruction(bool silent)
    {
        constructionStage = -1;
        HideConstructionVisuals();

        if (!silent)
        {
            AudioManager.PlaySfx("build", 0.85f);
            FeedbackFx.Crystal(transform.position + Vector3.up * 0.3f,
                new Color(0.9f, 0.82f, 0.6f, 0.95f), 10, 0.9f);
            FeedbackFx.Popup(transform.position + Vector3.up * 0.55f, "完工", new Color(0.7f, 0.95f, 0.72f));
        }
        // 商铺完工只是开门，第一批货仍要玩家补；住宅完工后人口才生效
        ChangeState(buildingData.buildingType == BuildingType.Commercial
            ? BuildingState.goodsRequired
            : BuildingState.waiting);
        GameManager.Instance.RecalculatePopulation();
    }

    // ------------------------------------------------------------------ 种植
    public void PlantCrop(int index)
    {
        PlantCrop(index, true);
    }

    /// <summary>生长中或空田都能换作物；重置计时，不动货物。</summary>
    public void SwitchCrop(int index)
    {
        if (buildingData == null || buildingData.buildingType != BuildingType.Farmland) return;
        if (currentState != BuildingState.waiting && currentState != BuildingState.plantsRequired) return;
        // 生长中点同一个作物不重置计时
        if (currentState == BuildingState.waiting && index == cropIndex) return;
        PlantCrop(index, true);
    }

    private void PlantCrop(int index, bool feedback)
    {
        if (buildingData == null || buildingData.buildingType != BuildingType.Farmland) return;
        if (currentState != BuildingState.plantsRequired && currentState != BuildingState.waiting) return;

        cropIndex = Mathf.Clamp(index, 0, CropTable.All.Length - 1);
        ChangeState(BuildingState.waiting);
        timer = CropTable.Get(cropIndex).Seconds;
        if (!feedback) return;
        AudioManager.PlaySfx("plant", 0.85f);
        FeedbackFx.Crystal(transform.position + Vector3.up * 0.15f,
            new Color(0.62f, 0.95f, 0.58f, 0.9f), 5, 0.35f);
        FeedbackFx.Popup(transform.position + Vector3.up * 0.35f,
            CropTable.Get(cropIndex).Name + " 种下了", new Color(0.75f, 0.95f, 0.7f));
    }
    
    public BuildingData GetBuildingData()
    {
        return this.buildingData;
    }

    public BuildingState CurrentState => currentState;
    public bool IsConnectedToRoad => isConnectedToRoad;
    public int StockRemaining => stockCounter;
    public float StateTimer => timer;
    public bool InteractionBubbleActive => interactionBubble != null && interactionBubble.activeSelf;

    private static bool InFinale => GameManager.Instance != null && GameManager.Instance.CurrentState == GameState.Finale;

    /// <summary>终局清场：世界空间的气泡与脚手架不属于演出。</summary>
    public void EnterFinalePresentation()
    {
        if (interactionBubble != null) interactionBubble.SetActive(false);
        if (scaffoldObject != null)
        {
            Destroy(scaffoldObject);
            scaffoldObject = null;
        }
    }
}
