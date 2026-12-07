using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;

/// <summary>不跳日的自动试玩器；自适应经营 + 固定对照 + NG+ 三种建造模式。</summary>
public class AcceptanceAutoPlayer : MonoBehaviour
{
    public static string Strategy = "adaptive";
    public static string BuildMode = "normal";   // normal | true | heart
    public static string TowerPlan = "mixed";    // single | aoe | mixed | coverage
    public static string FixedPlan = "";         // day:name:count,day:name:count
    public static string RunTag = "";
    public static int Seed;
    public static int MaxBuildings = 60;
    public static bool CaptureFrames;
    public static bool IgnoreKira;

    private GameManager gm;
    private BuildManager bm;
    private float actionTimer;
    private float buildTimer;
    private float logTimer;
    private float nextTick;
    private bool done;
    private int lastDay = -1;
    private int placed;
    private string path;
    private StreamWriter writer;
    private int interactions;
    private int buildAttempts;
    private int buildFailures;
    private int captureDay = -1;
    private float captureDayDelay;
    private int finaleShot;
    private float endingDelay;
    private float statsDelay;
    private float quitDelay;
    private bool endingSeen;
    private int lastTradeDay = -1;
    private float lastBuildGameTime;
    private float frameAccum;
    private float frameMax;
    private int frameCount;
    private bool heartPlaced;
    private int planIndex;
    private List<PlanEntry> fixedPlan;

    private struct PlanEntry
    {
        public int Day;
        public string Name;
    }

    private void Awake()
    {
        gm = GameManager.Instance;
        bm = BuildManager.Instance;
        Application.runInBackground = true;
        if (Seed != 0) UnityEngine.Random.InitState(Seed);
        ParseFixedPlan();
        // 隔离存档，避免覆盖玩家真实进度；初始化失败直接终止自动试玩
        // 启动器已按 -savedir 隔离时不再覆盖，否则读档参数会被换到空目录
        string iso = Path.Combine(Application.temporaryCachePath,
            $"AcceptanceAutoPlayer_{Strategy}{RunTag}_{Seed}");
        if (!SaveManager.IsIsolated && !SaveManager.BeginIsolation(iso, true))
        {
            Debug.LogError("[AutoPlayer] 存档隔离失败，终止自动试玩。");
            enabled = false;
            return;
        }
        Debug.Log($"[AutoPlayer] 存档隔离：{SaveManager.GetSaveFilePath()}");
        path = Path.GetFullPath($"Acceptance_20261202/logs/strategy_{Strategy}{RunTag}_s{Seed}.csv");
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        writer = new StreamWriter(path, false);
        writer.WriteLine("real_seconds,day,state,money,goods,pop,houses,shops,farms,trees,roads,other,suggestions,misleading,placed,interactions,build_failures,note,day_duration,time_scale,game_seconds,action_type,seed,buildmode,recommended,honest,chosen,focus_misleading,coverage,tower_single,tower_aoe,tower_slow,tower_protect,tower_support,income_rent,income_shop,income_trade,spend_build,food_short,idle_build_seconds,avg_frame_ms,max_frame_ms");
        writer.Flush();
        lastBuildGameTime = Time.time;
        Debug.Log($"[AutoPlayer] start strategy={Strategy} mode={BuildMode} seed={Seed} path={path}");
    }

    private void OnEnable()
    {
        GameManager.OnDayEnd += HandleDayEnd;
    }

    private void OnDisable()
    {
        GameManager.OnDayEnd -= HandleDayEnd;
    }

    private void HandleDayEnd(int endedDay)
    {
        Log("day_end", "day_end");
    }

    private void Update()
    {
        if (gm == null) return;
        // 每帧采样真实帧时长，随 10s 日志写入 CSV（构建内性能取证）
        float frameDt = Time.unscaledDeltaTime;
        frameAccum += frameDt;
        frameCount++;
        if (frameDt > frameMax) frameMax = frameDt;
        CaptureEvidence();
        if (done) return;
        if (gm.CurrentState == GameState.Finale || gm.day >= 10)
        {
            CheckEnding();
            if (Time.time - nextTick > 10f) { nextTick = Time.time; Log("finale", "finale"); }
            return;
        }
        if (gm.CurrentState != GameState.Normal) return;

        // 听琪拉 = 选她的推荐；拒绝 = 选她没被误导时的诚实方案
        if (gm.DawnChoicePending)
        {
            gm.ChooseFocus(IgnoreKira ? gm.HonestFocus : gm.RecommendedFocus);
            return;
        }

        if (gm.day != lastDay)
        {
            lastDay = gm.day;
            Log("day_start", "day_start");
        }

        actionTimer -= Time.deltaTime;
        if (actionTimer <= 0f)
        {
            actionTimer = 1.6f;
            DoEconomy();
        }

        buildTimer -= Time.deltaTime;
        if (buildTimer <= 0f)
        {
            buildTimer = 4f;
            TryBuild();
        }

        logTimer -= Time.deltaTime;
        if (logTimer <= 0f)
        {
            logTimer = 10f;
            Log("tick", "tick");
        }
    }

    // 1× 验收时自动留证：每天开场、第十日每 10 秒、结局各一张
    private void CaptureEvidence()
    {
        if (!CaptureFrames) return;
        string tag = $"r25_{Strategy}{RunTag}_s{Seed}";
        if (gm.CurrentState == GameState.Normal)
        {
            if (gm.day != captureDay)
            {
                captureDay = gm.day;
                captureDayDelay = 4.5f;
            }
            if (captureDayDelay > 0f)
            {
                captureDayDelay -= Time.unscaledDeltaTime;
                if (captureDayDelay <= 0f)
                    ScreenCapture.CaptureScreenshot($"_simshots/{tag}_day{gm.day}.png");
            }
            return;
        }

        if (gm.CurrentState != GameState.Finale) return;
        if (FinaleManager.Instance != null && finaleShot <= 5)
        {
            int shot = Mathf.FloorToInt(FinaleManager.Instance.FinaleElapsed / 10f);
            if (shot >= finaleShot)
            {
                ScreenCapture.CaptureScreenshot($"_simshots/{tag}_finale_{finaleShot * 10:00}.png");
                finaleShot = shot + 1;
            }
        }
        if (!endingSeen)
        {
            var fp = FindObjectOfType<FinalePresentation>();
            if (fp == null) return;
            var root = typeof(FinalePresentation)
                .GetField("endingRoot", BindingFlags.Instance | BindingFlags.NonPublic)
                ?.GetValue(fp) as GameObject;
            if (root == null || !root.activeSelf) return;
            endingSeen = true;
            endingDelay = 1.6f;
        }
        else if (endingDelay > 0f)
        {
            endingDelay -= Time.unscaledDeltaTime;
            if (endingDelay <= 0f)
            {
                ScreenCapture.CaptureScreenshot($"_simshots/{tag}_ending.png");
                statsDelay = 12f; // 结局 CG 之后补一张统计页
            }
        }
        else if (statsDelay > 0f)
        {
            statsDelay -= Time.unscaledDeltaTime;
            if (statsDelay <= 0f)
            {
                ScreenCapture.CaptureScreenshot($"_simshots/{tag}_stats.png");
                quitDelay = 2f;
            }
        }
        else if (quitDelay > 0f)
        {
            // 自动试玩的取证到此结束，别把播放器留在主菜单
            quitDelay -= Time.unscaledDeltaTime;
            if (quitDelay <= 0f) Application.Quit();
        }
    }

    private void DoEconomy()
    {
        if (bm == null || bm.GetGrid() == null) return;
        TryTrade();

        var all = bm.GetGrid().GetAllPlacedObjects();
        BuildingInstance construction = null;
        BuildingInstance residential = null;
        BuildingInstance commercialRestock = null;
        BuildingInstance commercialSale = null;
        BuildingInstance farmHarvest = null;
        BuildingInstance farmPlant = null;
        int harvestTargets = 0;
        int restockTargets = 0;

        foreach (var po in all)
        {
            var inst = po.GetInstance();
            var data = po.GetBuildingData();
            if (inst == null || data == null) continue;
            if (inst.IsUnderConstruction) { construction ??= inst; continue; }
            if (data.buildingType == BuildingType.Commercial)
            {
                if (inst.CurrentState == BuildingInstance.BuildingState.rewardsRequired) commercialSale = inst;
                else if (inst.CurrentState == BuildingInstance.BuildingState.goodsRequired
                         && gm.goods >= data.goodsNeeded && gm.day < 7)
                {
                    restockTargets++;
                    commercialRestock ??= inst;
                }
            }
            else if (data.buildingType == BuildingType.Residential
                     && inst.CurrentState == BuildingInstance.BuildingState.rewardsRequired
                     && gm.day < 3) residential = inst;
            else if (data.buildingType == BuildingType.Farmland)
            {
                if (inst.CurrentState == BuildingInstance.BuildingState.rewardsRequired && gm.day < 5)
                {
                    harvestTargets++;
                    farmHarvest ??= inst;
                }
                else if (inst.CurrentState == BuildingInstance.BuildingState.plantsRequired) farmPlant ??= inst;
            }
        }

        if (harvestTargets >= 2 && bm.HarvestAll() > 0)
        {
            interactions++;
            Log("action", "harvest_batch");
            return;
        }
        if (restockTargets >= 2 && bm.RestockAll() > 0)
        {
            interactions++;
            Log("action", "restock_batch");
            return;
        }

        BuildingInstance pick = commercialSale ?? commercialRestock ?? residential ?? farmHarvest ?? farmPlant ?? construction;
        if (pick == null) return;
        string actionType;
        if (pick == commercialSale) actionType = "collect";
        else if (pick == commercialRestock) actionType = "restock";
        else if (pick == residential) actionType = "rent";
        else if (pick == farmHarvest) actionType = "harvest";
        else if (pick == farmPlant) actionType = "plant";
        else actionType = "build_advance";

        if (pick.GetBuildingData().buildingType == BuildingType.Farmland
            && pick.CurrentState == BuildingInstance.BuildingState.plantsRequired)
            pick.PlantCrop(0);
        else
            pick.HandleInteraction();
        interactions++;
        Log("action", actionType);
    }

    // 外销是每天一次的经营决策：集市日或现金告急才下单
    private void TryTrade()
    {
        if (lastTradeDay == gm.day) return;
        int quote = TradeManager.Quote(gm.goods, gm.population, gm.day);
        if (quote <= 0) return;
        bool market = TradeManager.IsMarketDay(gm.day);
        // 以前只有破产才卖，农田会一直堆货；余货多时平日也卖
        int surplus = TradeManager.Surplus(gm.goods, gm.population);
        if (!market && surplus < 250 && gm.money >= 400) return;
        if (TradeManager.SellSurplus() <= 0) return;
        lastTradeDay = gm.day;
        lastBuildGameTime = Time.time;
        interactions++;
        Log("trade", "trade");
    }

    private bool SavingForHeart =>
        BuildMode == "heart" && !heartPlaced && gm != null && gm.day >= 5;

    private void TryBuild()
    {
        if (bm == null || gm == null || gm.CurrentState != GameState.Normal) return;
        if (!SavingForHeart && TryUpgradeBest()) return;
        if (CountNonRoad() >= MaxBuildings) return;

        BuildingData pick = PickBuilding(out string reason);
        if (pick == null) return;

        if (pick.isSpecialReplacement)
        {
            if (gm.money < gm.GetBuildCost(pick)) return;
            gm.RequestEnterBuildMode(pick);
            heartPlaced = true;
            lastBuildGameTime = Time.time;
            Log($"build:{pick.name}|{reason}", "build");
            return;
        }

        if (!UnlockManager.Instance.IsUnlocked(pick.name)) return;
        int cost = gm.GetBuildCost(pick);
        if (gm.money < cost) return;

        bool needRoad = pick.buildingType == BuildingType.Residential || pick.buildingType == BuildingType.Commercial;
        // 只有装饰类走无路塔位；真住宅/真商铺仍是需要道路的经济建筑
        bool tower = pick.buildingType == BuildingType.Decoration && !pick.isSpecialReplacement;
        bool placedNow = false;
        if (tower)
        {
            if (FindTowerSpot(pick, out int tx, out int ty)) placedNow = Place(pick, tx, ty, reason);
        }
        else if (FindSpot(pick, needRoad, out int x, out int y))
        {
            placedNow = Place(pick, x, y, reason);
        }
        else if (fixedPlan == null || fixedPlan.Count == 0)
        {
            var road = bm.buildingDatabase.allBuildings.FirstOrDefault(b => b != null && b.name == "Road_01");
            if (road != null && gm.money >= road.cost && FindSpot(road, false, out int rx, out int ry))
                Place(road, rx, ry, reason);
        }

        if (placedNow && reason == "fixedplan" && fixedPlan != null && planIndex < fixedPlan.Count)
            planIndex++;
    }

    private BuildingData PickBuilding(out string reason)
    {
        reason = "hold";
        if (fixedPlan != null && planIndex < fixedPlan.Count)
        {
            PlanEntry entry = fixedPlan[planIndex];
            if (gm.day < entry.Day) return null;
            BuildingData planned = Find(entry.Name);
            if (planned == null) { planIndex++; return null; }
            reason = "fixedplan";
            return planned;
        }

        if (BuildMode == "heart" && !heartPlaced && gm.day >= 8)
        {
            BuildingData heart = bm.buildingDatabase.allBuildings.FirstOrDefault(b => b != null && b.isSpecialReplacement);
            if (heart != null) { reason = "heart"; return heart; }
        }
        // 第 5 天起为海洋之心存钱：不升级、不扩建，否则永远凑不到 12000
        if (SavingForHeart)
        {
            reason = "save_heart";
            return null;
        }

        if (Strategy == "legacy") return LegacyPick(out reason);

        EconomyMath.TownFlow flow = EconomyMath.MeasureTown(gm.population,
            gm.FarmSpeedMultiplier, gm.ShopSpeedMultiplier);
        int houses = CountType(BuildingType.Residential);
        int shops = CountType(BuildingType.Commercial);
        int farms = CountType(BuildingType.Farmland);
        int towers = CountTowers();
        // 真建筑的护盾/强化不算攻击塔，否则塔目标被占满、再也不会补树/瞭望塔
        int attackTowers = CountRole(TowerRole.Single) + CountRole(TowerRole.Aoe);
        int pop = gm.population;
        int targetPop = TargetPopulation();
        int targetShops = TargetShops();
        int targetFarms = TargetFarms();
        int targetTowers = TargetTowers();
        bool foodShort = flow.GoodsPerMinute < flow.FoodPerMinute + flow.DemandPerMinute * 0.95f;
        bool goodsLow = gm.goods < TradeManager.Reserve(pop) + RestockBuffer() + 20;
        bool defenseWindow = gm.day >= 5 || 10 - gm.day <= 5;
        float coverage = Coverage();

        // 1. 口粮/货物是硬约束：先补田
        if ((foodShort || goodsLow) && farms < targetFarms + 4)
        {
            BuildingData farm = Best(BuildingType.Farmland);
            if (farm != null) { reason = "food"; return farm; }
        }

        // 2. NG+ 真建筑：先各补一栋护盾/强化，兼顾经济
        if (BuildMode == "true")
        {
            if (CountTrueRole(TowerRole.Protect) < 2 && houses >= 4 && gm.day >= 5)
            {
                BuildingData protect = BestTrue(BuildingType.Residential);
                if (protect != null && gm.money >= gm.GetBuildCost(protect)) { reason = "true-protect"; return protect; }
            }
            if (CountTrueRole(TowerRole.Support) < 2 && shops >= 2 && gm.day >= 5)
            {
                BuildingData support = BestTrue(BuildingType.Commercial);
                if (support != null && gm.money >= gm.GetBuildCost(support)) { reason = "true-support"; return support; }
            }
        }

        // 3. 防御：覆盖不足或人口增长后补塔
        if (defenseWindow && (attackTowers < targetTowers || coverage < 0.7f))
        {
            BuildingData tower = PickTower(attackTowers, targetTowers, pop);
            if (tower != null && gm.money >= gm.GetBuildCost(tower)) { reason = "defense"; return tower; }
        }

        // 4. 商铺需要本地客流；饱和后不再开店
        bool shopShort = shops < 1 || (shops * 30f < flow.DemandPerMinute * 1.15f && shops < targetShops);
        if (shopShort && shops < targetShops)
        {
            // 真建筑实验从第一栋店就用真版本，否则 Best() 在 true 模式下永远为空
            BuildingData shop = BuildMode == "true"
                ? BestTrue(BuildingType.Commercial)
                : Best(BuildingType.Commercial);
            if (shop != null) { reason = "shop"; return shop; }
        }

        // 5. 住宅：先确认粮食能跟上
        bool canFeed = flow.GoodsPerMinute > flow.FoodPerMinute + flow.DemandPerMinute * 1.15f
                       || gm.goods > TradeManager.Reserve(pop) + RestockBuffer() + 100;
        if (pop < targetPop && houses < 12 && canFeed)
        {
            BuildingData house = BuildMode == "true"
                ? BestTrue(BuildingType.Residential)
                : Best(BuildingType.Residential);
            if (house != null) { reason = "house"; return house; }
        }

        // 6. 有余粮时补田，给下一轮扩张和防御留缓冲
        if (farms < targetFarms)
        {
            BuildingData farm = Best(BuildingType.Farmland);
            if (farm != null) { reason = "farm"; return farm; }
        }

        // 7. 商业策略最后继续加店，但不再超过人口能支撑的上限
        if (Strategy == "commercial" && shops < targetShops)
        {
            BuildingData shop = Best(BuildingType.Commercial);
            if (shop != null) { reason = "shop-extra"; return shop; }
        }

        reason = $"hold:pop{pop}/shops{shops}/farms{farms}/towers{towers}/cov{coverage:0.0}";
        return null;
    }

    private BuildingData LegacyPick(out string reason)
    {
        reason = "legacy";
        EconomyMath.TownFlow flow = EconomyMath.MeasureTown(gm.population,
            gm.FarmSpeedMultiplier, gm.ShopSpeedMultiplier);
        int shops = CountType(BuildingType.Commercial);
        int farms = CountType(BuildingType.Farmland);
        int houses = CountType(BuildingType.Residential);
        int trees = CountType(BuildingType.Decoration);
        bool shopShort = shops < 1 || shops * 30f < flow.DemandPerMinute * 1.15f;
        bool goodsShort = flow.GoodsPerMinute < flow.FoodPerMinute + flow.DemandPerMinute * 0.9f;

        switch (Strategy)
        {
            case "farm":
                if (farms < 12) return Best(BuildingType.Farmland);
                if (shops < 6 && shopShort) return Best(BuildingType.Commercial);
                if (houses < 8) return Best(BuildingType.Residential);
                return null;
            case "residential":
                if (houses < 8) return Best(BuildingType.Residential);
                if (shops < 6) return Best(BuildingType.Commercial);
                if (goodsShort && farms < 6) return Best(BuildingType.Farmland);
                return null;
            case "commercial":
                if (shops < 10) return Best(BuildingType.Commercial);
                if (goodsShort && farms < 10) return Best(BuildingType.Farmland);
                if (houses < 8) return Best(BuildingType.Residential);
                return null;
            case "defense":
                if (gm.day >= 8 && trees < 12 && gm.money >= 600) return BestTower(TowerRole.Single);
                if (gm.population < 30) return Best(BuildingType.Residential);
                if (shops < 3) return Best(BuildingType.Commercial);
                if (goodsShort) return Best(BuildingType.Farmland);
                if (shopShort) return Best(BuildingType.Commercial);
                return null;
            case "prosperity":
                if (shops < 2) return Best(BuildingType.Commercial);
                if (houses < 10) return Best(BuildingType.Residential);
                if (gm.day >= 8 && trees < 12) return BestTower(TowerRole.Single);
                if (goodsShort && farms < 4) return Best(BuildingType.Farmland);
                if (shopShort && shops < 4) return Best(BuildingType.Commercial);
                return null;
            default:
                if (shops < 1) return Best(BuildingType.Commercial);
                if (goodsShort && farms < 8) return Best(BuildingType.Farmland);
                if (shopShort && shops < 8) return Best(BuildingType.Commercial);
                if (houses < 10) return Best(BuildingType.Residential);
                return null;
        }
    }

    private BuildingData PickTower(int towers, int targetTowers, int pop)
    {
        int aoe = CountRole(TowerRole.Aoe);
        bool wantAoe = TowerPlan == "aoe"
                       || (TowerPlan == "mixed" && pop >= 30 && aoe < Mathf.CeilToInt(targetTowers * 0.45f));
        if (wantAoe)
        {
            BuildingData watch = BestTower(TowerRole.Aoe);
            if (watch != null) return watch;
        }
        return BestTower(TowerRole.Single) ?? BestTower(TowerRole.Aoe);
    }

    private BuildingData BestTower(TowerRole role)
    {
        return bm.buildingDatabase.allBuildings
            .Where(b => b != null && b.buildingType == BuildingType.Decoration
                        && !b.isSpecialReplacement && b.towerRole == role
                        && UnlockManager.Instance.IsUnlocked(b.name) && b.unlockDay <= 9)
            .OrderByDescending(b => b.cost)
            .FirstOrDefault();
    }

    private int TargetPopulation()
    {
        switch (Strategy)
        {
            case "farm": return 15;
            case "defense": return 30;
            case "prosperity": return 50;
            case "commercial": return 50;
            default: return 40;
        }
    }

    private int TargetShops()
    {
        switch (Strategy)
        {
            case "farm": return 3;
            case "defense": return 4;
            case "prosperity": return 4;
            case "commercial": return 8;
            default: return 6;
        }
    }

    private int TargetFarms()
    {
        switch (Strategy)
        {
            case "farm": return 12;
            case "defense": return 6;
            case "commercial": return 5;
            case "prosperity": return 4;
            default: return 6;
        }
    }

    private int TargetTowers()
    {
        return Mathf.Clamp(gm.population / 6 + 2, 4, 16);
    }

    private int RestockBuffer()
    {
        int need = 0;
        foreach (var po in bm.GetGrid().GetAllPlacedObjects())
        {
            var data = po.GetBuildingData();
            var inst = po.GetInstance();
            if (data == null || inst == null || data.buildingType != BuildingType.Commercial) continue;
            if (inst.CurrentState == BuildingInstance.BuildingState.goodsRequired) need += data.goodsNeeded;
        }
        return need;
    }

    private bool TryUpgradeBest()
    {
        if (fixedPlan != null && planIndex < fixedPlan.Count) return false;
        if (gm.day < 4 || gm.money < 1200) return false;
        foreach (var po in bm.GetGrid().GetAllPlacedObjects())
        {
            var inst = po.GetInstance();
            var data = po.GetBuildingData();
            if (data == null || inst == null || inst.IsUnderConstruction) continue;
            if (data.buildingType != BuildingType.Residential && data.buildingType != BuildingType.Commercial) continue;
            BuildingData next = bm.NextUpgrade(data);
            if (next == null) continue;
            if (next.isTrueVersion != (BuildMode == "true")) continue;
            int cost = bm.UpgradeCost(data, next);
            if (gm.money < cost * 2) continue;
            if (bm.TryUpgrade(inst))
            {
                lastBuildGameTime = Time.time;
                Log($"upgrade:{next.name}:{cost}", "build");
                return true;
            }
        }
        return false;
    }

    private BuildingData Find(string name)
    {
        BuildingData direct = bm.buildingDatabase.allBuildings.FirstOrDefault(b => b != null && b.name == name);
        return direct ?? UnlockManager.Instance.GetTrueVersionByName(name);
    }

    private BuildingData Best(BuildingType type)
    {
        // 真建筑实验只允许住宅/商铺买真版本，避免普通建筑混进来
        if (BuildMode == "true" && (type == BuildingType.Residential || type == BuildingType.Commercial))
            return null;
        var list = bm.buildingDatabase.allBuildings
            .Where(b => b != null && b.buildingType == type && !b.isSpecialReplacement
                        && !b.newGamePlusOnly && UnlockManager.Instance.IsUnlocked(b.name)
                        && b.unlockDay <= 9 && !b.isTrueVersion)
            .OrderByDescending(b => b.cost)
            .ToList();
        if (list.Count == 0) return null;
        return list.FirstOrDefault(b => gm.money >= gm.GetBuildCost(b)) ?? list[list.Count - 1];
    }

    private BuildingData BestTrue(BuildingType type)
    {
        if (!gm.isNewGamePlus) return null;
        return UnlockManager.Instance.GetUnlockedTrueBuildingsForCategory(type)
            .OrderByDescending(b => b.cost)
            .FirstOrDefault(b => gm.money >= gm.GetBuildCost(b));
    }

    private int CountType(BuildingType type)
    {
        return bm.GetGrid().GetAllPlacedObjects().Count(p =>
        {
            var d = p.GetBuildingData();
            return d != null && d.buildingType == type && p.GetInstance() != null;
        });
    }

    private int CountTowers()
    {
        return bm.GetGrid().GetAllPlacedObjects().Count(p =>
        {
            var d = p.GetBuildingData();
            return d != null && p.GetInstance() != null && IsTowerData(d);
        });
    }

    private static bool IsTowerData(BuildingData data)
    {
        if (data == null || data.isSpecialReplacement) return false;
        if (data.buildingType == BuildingType.Decoration) return true;
        return data.isTrueVersion;
    }

    private int CountRole(TowerRole role)
    {
        return bm.GetGrid().GetAllPlacedObjects().Count(p =>
        {
            var d = p.GetBuildingData();
            return d != null && p.GetInstance() != null && IsTowerData(d) && d.towerRole == role;
        });
    }

    private int CountTrueRole(TowerRole role)
    {
        return bm.GetGrid().GetAllPlacedObjects().Count(p =>
        {
            var d = p.GetBuildingData();
            return d != null && p.GetInstance() != null && d.isTrueVersion && d.towerRole == role;
        });
    }

    private int CountNonRoad()
    {
        return bm.GetGrid().GetAllPlacedObjects().Count(p =>
        {
            var d = p.GetBuildingData();
            return d != null && d.buildingType != BuildingType.Road && p.GetInstance() != null;
        });
    }

    // 进攻塔对居民/商铺的覆盖比例
    private float Coverage()
    {
        var targets = new List<Vector3>();
        var towers = new List<(Vector3 pos, float range)>();
        foreach (var po in bm.GetGrid().GetAllPlacedObjects())
        {
            var d = po.GetBuildingData();
            var inst = po.GetInstance();
            if (d == null || inst == null || inst.IsUnderConstruction) continue;
            if (d.buildingType == BuildingType.Residential || d.buildingType == BuildingType.Commercial)
                targets.Add(inst.transform.position);
            if (IsTowerData(d) && (d.towerRole == TowerRole.Single || d.towerRole == TowerRole.Aoe))
                towers.Add((inst.transform.position, TowerRoles.Range(d.towerRole)));
        }
        if (targets.Count == 0) return 1f;
        int covered = 0;
        foreach (Vector3 target in targets)
        {
            foreach (var tower in towers)
            {
                if ((tower.pos - target).sqrMagnitude <= tower.range * tower.range) { covered++; break; }
            }
        }
        return covered / (float)targets.Count;
    }

    private bool FindTowerSpot(BuildingData data, out int x, out int y)
    {
        x = y = -1;
        var grid = bm.GetGrid();
        float range = TowerRoles.Range(data.towerRole);
        float bestScore = -1f;
        int bestDistance = int.MaxValue;
        var targets = new List<(Vector3 pos, float weight)>();
        foreach (var po in grid.GetAllPlacedObjects())
        {
            var d = po.GetBuildingData();
            var inst = po.GetInstance();
            if (d == null || inst == null || inst.IsUnderConstruction) continue;
            if (d.buildingType == BuildingType.Residential)
                targets.Add((inst.transform.position, 1f + d.population * 0.05f));
            else if (d.buildingType == BuildingType.Commercial)
                targets.Add((inst.transform.position, 0.6f));
        }

        for (int gx = 2; gx <= grid.width - data.width - 2; gx += 2)
        for (int gy = 2; gy <= grid.height - data.height - 2; gy += 2)
        {
            if (!grid.CanBuildArea(gx, gy, data.width, data.height)) continue;
            Vector3 pos = grid.GetWorldPosition(gx, gy);
            float score = 0f;
            foreach (var target in targets)
                if ((target.pos - pos).sqrMagnitude <= range * range) score += target.weight;
            int distance = (gx - 50) * (gx - 50) + (gy - 65) * (gy - 65);
            if (score > bestScore || (Mathf.Approximately(score, bestScore) && distance < bestDistance))
            {
                bestScore = score;
                bestDistance = distance;
                x = gx;
                y = gy;
            }
        }
        return x >= 0;
    }

    private bool FindSpot(BuildingData data, bool needRoad, out int x, out int y)
    {
        x = y = -1;
        var grid = bm.GetGrid();
        int cx = 20, cy = 52;
        var candidates = new List<Vector2Int>();
        for (int gx = 2; gx <= grid.width - data.width; gx++)
        for (int gy = 2; gy <= grid.height - data.height; gy++)
        {
            if (!grid.CanBuildArea(gx, gy, data.width, data.height)) continue;
            if (needRoad && !HasRoadAdjacent(grid, gx, gy, data.width, data.height)) continue;
            candidates.Add(new Vector2Int(gx, gy));
        }
        if (data.buildingType == BuildingType.Road)
            candidates = candidates.Where(c => HasAnyAdjacent(grid, c.x, c.y, data.width, data.height)).ToList();
        if (candidates.Count == 0) return false;
        var best = candidates.OrderBy(c => (c.x - cx) * (c.x - cx) + (c.y - cy) * (c.y - cy)).First();
        x = best.x; y = best.y;
        return true;
    }

    private static bool HasRoadAdjacent(GridSystem grid, int x, int y, int w, int h)
    {
        return grid.GetNeighborsOfArea(x, y, w, h).Any(p =>
        {
            var d = p.GetBuildingData();
            return d != null && d.buildingType == BuildingType.Road;
        });
    }

    private static bool HasAnyAdjacent(GridSystem grid, int x, int y, int w, int h)
    {
        return grid.GetNeighborsOfArea(x, y, w, h).Any(p => p.GetBuildingData() != null);
    }

    private bool Place(BuildingData data, int x, int y, string reason)
    {
        gm.RequestEnterBuildMode(data);
        if (gm.CurrentState != GameState.Building)
        {
            buildFailures++;
            Log($"enter_build_failed:{data.name}|{reason}", "build_fail");
            return false;
        }
        var method = typeof(BuildManager).GetMethod("PlaceBuilding", BindingFlags.Instance | BindingFlags.NonPublic);
        try
        {
            method.Invoke(bm, new object[] { x, y });
            // 连续铺路会留在 Building；自动试玩必须回到 Normal 才继续经营
            if (gm.CurrentState == GameState.Building) gm.RequestEnterNormalMode();
            placed++;
            lastBuildGameTime = Time.time;
            Log($"build:{data.name}@{x}|{y}|{reason}", "build");
            return true;
        }
        catch (Exception e)
        {
            buildFailures++;
            Log($"build_exception:{data.name}:{e.GetType().Name}|{reason}", "build_fail");
            if (gm.CurrentState == GameState.Building) gm.RequestEnterNormalMode();
            return false;
        }
    }

    private void ParseFixedPlan()
    {
        fixedPlan = new List<PlanEntry>();
        if (string.IsNullOrEmpty(FixedPlan)) return;
        foreach (string part in FixedPlan.Split(','))
        {
            string[] bits = part.Split(':');
            if (bits.Length < 2) continue;
            if (!int.TryParse(bits[0], out int day)) continue;
            fixedPlan.Add(new PlanEntry { Day = day, Name = bits[1] });
        }
        fixedPlan.Sort((a, b) => a.Day.CompareTo(b.Day));
    }

    private void Log(string note, string actionType = "tick")
    {
        if (writer == null) return;
        var all = bm.GetGrid().GetAllPlacedObjects();
        int houses = 0, shops = 0, farms = 0, trees = 0, roads = 0, other = 0;
        int single = 0, aoe = 0, slow = 0, protect = 0, support = 0;
        foreach (var p in all)
        {
            var d = p.GetBuildingData();
            if (d == null || p.GetInstance() == null) continue;
            if (IsTowerData(d))
            {
                switch (d.towerRole)
                {
                    case TowerRole.Aoe: aoe++; break;
                    case TowerRole.Slow: slow++; break;
                    case TowerRole.Protect: protect++; break;
                    case TowerRole.Support: support++; break;
                    default: single++; break;
                }
            }
            switch (d.buildingType)
            {
                case BuildingType.Residential: houses++; break;
                case BuildingType.Commercial: shops++; break;
                case BuildingType.Farmland: farms++; break;
                case BuildingType.Road: roads++; break;
                case BuildingType.Decoration: trees++; break;
                default: other++; break;
            }
        }
        writer.WriteLine(string.Join(",", new object[] {
            Time.realtimeSinceStartup.ToString("0.0"), gm.day, gm.CurrentState, gm.money, gm.goods, gm.population,
            houses, shops, farms, trees, roads, other,
            SuggestionTracker.ShownCount, SuggestionTracker.MisleadingCount,
            placed, interactions, buildFailures, note.Replace(",", "|"),
            gm.dayDuration.ToString("0.0"), Time.timeScale.ToString("0.0"), Time.time.ToString("0.0"), actionType,
            Seed, BuildMode,
            gm.RecommendedFocus.ToString(), gm.HonestFocus.ToString(), gm.CurrentFocus.ToString(), gm.RecommendedFocusMisleading ? 1 : 0,
            Coverage().ToString("0.00"), single, aoe, slow, protect, support,
            gm.totalRentIncome, gm.totalShopIncome, gm.totalTradeIncome, gm.totalBuildSpend, gm.foodShortageCount,
            (Time.time - lastBuildGameTime).ToString("0.0"),
            frameCount > 0 ? (frameAccum / frameCount * 1000f).ToString("0.0") : "0",
            (frameMax * 1000f).ToString("0.0")
        }));
        frameAccum = 0f;
        frameMax = 0f;
        frameCount = 0;
        writer.Flush();
    }

    private void CheckEnding()
    {
        var fp = FindObjectOfType<FinalePresentation>();
        if (fp == null) return;
        var t = typeof(FinalePresentation);
        var root = t.GetField("endingRoot", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(fp) as GameObject;
        if (root == null || !root.activeSelf) return;
        var titleObj = t.GetField("endingTitle", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(fp);
        string title = titleObj?.GetType().GetProperty("text")?.GetValue(titleObj)?.ToString() ?? "?";
        Log($"summary:coverage={Coverage():0.00};towers={CountTowers()};pop={gm.population};"
            + $"rent={gm.totalRentIncome};shop={gm.totalShopIncome};trade={gm.totalTradeIncome};"
            + $"spend={gm.totalBuildSpend};foodShort={gm.foodShortageCount}", "summary");
        Log($"ENDING:{title}", "ending");
        Debug.Log($"[AutoPlayer] ENDING {title} strategy={Strategy} mode={BuildMode} seed={Seed}");
        done = true;
        writer.Close();
        writer = null;
    }

    private void OnDestroy()
    {
        writer?.Close();
        writer = null;
    }
}
