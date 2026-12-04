using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;

/// <summary>不跳日的自动试玩器；用 -autoplay 命令行启动时可随构建运行，用于验收采集。</summary>
public class AcceptanceAutoPlayer : MonoBehaviour
{
    public static string Strategy = "commercial";
    public static string RunTag = "";
    public static int Seed;
    public static int MaxBuildings = 30;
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
    private bool endingSeen;

    private void Awake()
    {
        gm = GameManager.Instance;
        bm = BuildManager.Instance;
        Application.runInBackground = true;
        if (Seed != 0) UnityEngine.Random.InitState(Seed);
        // 隔离存档，避免覆盖玩家真实进度；初始化失败直接终止自动试玩
        string iso = Path.Combine(Application.temporaryCachePath,
            $"AcceptanceAutoPlayer_{Strategy}{RunTag}_{Seed}");
        if (!SaveManager.BeginIsolation(iso, true))
        {
            Debug.LogError("[AutoPlayer] 存档隔离失败，终止自动试玩。");
            enabled = false;
            return;
        }
        Debug.Log($"[AutoPlayer] 存档隔离：{SaveManager.GetSaveFilePath()}");
        path = Path.GetFullPath($"Acceptance_20261202/logs/strategy_{Strategy}{RunTag}.csv");
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        writer = new StreamWriter(path, false);
        writer.WriteLine("real_seconds,day,state,money,goods,pop,houses,shops,farms,trees,roads,other,suggestions,misleading,placed,interactions,build_failures,note,day_duration,time_scale,game_seconds,action_type");
        writer.Flush();
        Debug.Log($"[AutoPlayer] start strategy={Strategy} path={path}");
    }

    private void Update()
    {
        if (gm == null) return;
        CaptureEvidence();
        if (done) return;
        if (gm.CurrentState == GameState.Finale || gm.day >= 10)
        {
            CheckEnding();
            if (Time.time - nextTick > 10f) { nextTick = Time.time; Log("finale", "finale"); }
            return;
        }
        if (gm.CurrentState != GameState.Normal) return;

        // 自动试玩不等晨卡，直接跟琪拉的建议走；IgnoreKira 用于对照“拒绝建议”
        if (gm.DawnChoicePending)
        {
            DailyFocus choice = gm.RecommendedFocus;
            if (IgnoreKira)
                choice = choice == DailyFocus.Shop ? DailyFocus.Farm : DailyFocus.Shop;
            gm.ChooseFocus(choice);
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
        if (gm.CurrentState == GameState.Normal)
        {
            if (gm.day != captureDay)
            {
                captureDay = gm.day;
                captureDayDelay = 4.5f; // 等换日标题淡出
            }
            if (captureDayDelay > 0f)
            {
                captureDayDelay -= Time.unscaledDeltaTime;
                if (captureDayDelay <= 0f)
                {
                    ScreenCapture.CaptureScreenshot($"_simshots/r15_1x_day{gm.day}_720.png");
                }
            }
            return;
        }

        if (gm.CurrentState != GameState.Finale) return;
        if (FinaleManager.Instance != null && finaleShot <= 5)
        {
            int shot = Mathf.FloorToInt(FinaleManager.Instance.FinaleElapsed / 10f);
            if (shot >= finaleShot)
            {
                ScreenCapture.CaptureScreenshot($"_simshots/r15_1x_finale_{finaleShot * 10:00}_720.png");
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
            if (endingDelay <= 0f) ScreenCapture.CaptureScreenshot("_simshots/r15_1x_ending_720.png");
        }
    }

    private void DoEconomy()
    {
        if (bm == null || bm.GetGrid() == null) return;
        var all = bm.GetGrid().GetAllPlacedObjects();
        BuildingInstance construction = null;
        BuildingInstance residential = null;
        BuildingInstance commercialRestock = null;
        BuildingInstance commercialSale = null;
        BuildingInstance farmHarvest = null;
        BuildingInstance farmPlant = null;
        int harvestTargets = 0;
        int restockTargets = 0;

        // 每 tick 只做一个操作，先商铺/租金，再农田，最后施工
        foreach (var po in all)
        {
            var inst = po.GetInstance();
            var data = po.GetBuildingData();
            if (inst == null || data == null) continue;
            if (inst.IsUnderConstruction)
            {
                construction ??= inst;
                continue;
            }
            if (data.buildingType == BuildingType.Commercial)
            {
                if (inst.CurrentState == BuildingInstance.BuildingState.rewardsRequired) commercialSale = inst;
                else if (inst.CurrentState == BuildingInstance.BuildingState.goodsRequired
                         && gm.goods >= data.goodsNeeded && gm.day < 7) // 第 7 天起镇务自动补货
                {
                    restockTargets++;
                    commercialRestock ??= inst;
                }
            }
            else if (data.buildingType == BuildingType.Residential
                     && inst.CurrentState == BuildingInstance.BuildingState.rewardsRequired
                     && gm.day < 3) residential = inst; // 第 3 天起租金由代收处理
            else if (data.buildingType == BuildingType.Farmland)
            {
                // 第 5 天起镇务自动收割，玩家不需要再点；只保留补种
                if (inst.CurrentState == BuildingInstance.BuildingState.rewardsRequired && gm.day < 5)
                {
                    harvestTargets++;
                    farmHarvest ??= inst;
                }
                else if (inst.CurrentState == BuildingInstance.BuildingState.plantsRequired) farmPlant ??= inst;
            }
        }

        // 两个以上同类目标时按一次批量操作计，贴近玩家用底部按钮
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
        {
            pick.PlantCrop(0);
        }
        else
        {
            pick.HandleInteraction();
        }
        interactions++;
        Log("action", actionType);
    }

    private void TryBuild()
    {
        if (bm == null || gm == null || gm.CurrentState != GameState.Normal) return;
        if (TryUpgradeShop()) return;
        if (CountNonRoad() >= MaxBuildings) return;

        BuildingData pick = PickBuilding();
        if (pick == null) return;
        if (!UnlockManager.Instance.IsUnlocked(pick.name))
        {
            pick = PickFallback();
            if (pick == null) return;
        }
        else if (gm.money < pick.cost)
        {
            return; // 等钱买目标类型，不要改买别的把现金花掉
        }

        bool needRoad = pick.buildingType == BuildingType.Residential || pick.buildingType == BuildingType.Commercial;
        if (FindSpot(pick, needRoad, out int x, out int y))
        {
            buildAttempts++;
            Place(pick, x, y);
            return;
        }

        // 没有可用地块时先铺一段路，再继续尝试
        var road = bm.buildingDatabase.allBuildings.FirstOrDefault(b => b != null && b.name == "Road_01");
        if (road != null && gm.money >= road.cost && FindSpot(road, false, out int rx, out int ry))
        {
            buildAttempts++;
            Place(road, rx, ry);
        }
    }

    // 现金充裕时拆掉低档商铺原地换高档，模拟玩家用拆除重建升级
    private bool TryUpgradeShop()
    {
        if (gm.day < 4 || Strategy == "farm" || Strategy == "residential" || Strategy == "defense") return false;
        if (CountType(BuildingType.Commercial) < 3) return false;
        BuildingData best = Best(BuildingType.Commercial);
        if (best == null || gm.money < best.cost * 2) return false;

        PlacedObject worst = null;
        int worstCost = int.MaxValue;
        foreach (var po in bm.GetGrid().GetAllPlacedObjects())
        {
            var data = po.GetBuildingData();
            var inst = po.GetInstance();
            if (data == null || data.buildingType != BuildingType.Commercial) continue;
            if (inst == null || inst.IsUnderConstruction || !inst.IsConnectedToRoad) continue;
            if (data.cost >= best.cost * 0.7f) continue;
            if (data.cost < worstCost) { worstCost = data.cost; worst = po; }
        }
        if (worst == null) return false;

        var method = typeof(BuildManager).GetMethod("Demolish", BindingFlags.Instance | BindingFlags.NonPublic);
        method.Invoke(bm, new object[] { worst });
        if (FindSpot(best, true, out int x, out int y)) Place(best, x, y);
        Log($"upgrade:{best.name}<-{worstCost}", "build");
        return true;
    }

    private BuildingData PickBuilding()
    {
        EconomyMath.TownFlow flow = EconomyMath.MeasureTown(gm.population,
            gm.FarmSpeedMultiplier, gm.ShopSpeedMultiplier);
        int shops = CountType(BuildingType.Commercial);
        int farms = CountType(BuildingType.Farmland);
        int houses = CountType(BuildingType.Residential);
        int trees = CountType(BuildingType.Decoration);
        // 商铺每秒最多卖 1 件；留 15% 余量，再多开店只会摊薄单店客流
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
                if (gm.day >= 8 && trees < 12 && gm.money >= 600
                    && UnlockManager.Instance.IsUnlocked("Decoration_01")) return Find("Decoration_01");
                if (gm.population < 30) return Best(BuildingType.Residential);
                if (shops < 3) return Best(BuildingType.Commercial);
                if (goodsShort) return Best(BuildingType.Farmland);
                if (shopShort) return Best(BuildingType.Commercial);
                return null; // 攒钱等第 8 天建塔

            // 高人口 + 满防御，验证繁荣城镇能否靠布局与塔活下来
            case "prosperity":
                if (shops < 2) return Best(BuildingType.Commercial);
                if (houses < 10) return Best(BuildingType.Residential);
                if (gm.day >= 8 && trees < 12
                    && UnlockManager.Instance.IsUnlocked("Decoration_01")) return Find("Decoration_01");
                if (goodsShort && farms < 4) return Best(BuildingType.Farmland);
                if (shopShort && shops < 4) return Best(BuildingType.Commercial);
                return null;

            default: // balanced / unprepared
                if (shops < 1) return Best(BuildingType.Commercial);
                if (goodsShort && farms < 8) return Best(BuildingType.Farmland);
                if (shopShort && shops < 8) return Best(BuildingType.Commercial);
                if (houses < 10) return Best(BuildingType.Residential);
                return null;
        }
    }

    private BuildingData Find(string name)
    {
        return bm.buildingDatabase.allBuildings.FirstOrDefault(b => b != null && b.name == name);
    }

    // 同类里买得起的最高档；都买不起时给最便宜的一档
    private BuildingData Best(BuildingType type)
    {
        var list = bm.buildingDatabase.allBuildings
            .Where(b => b != null && b.buildingType == type && UnlockManager.Instance.IsUnlocked(b.name))
            .OrderByDescending(b => b.cost)
            .ToList();
        if (list.Count == 0) return null;
        return list.FirstOrDefault(b => gm.money >= b.cost) ?? list[list.Count - 1];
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
        {
            candidates = candidates.Where(c => HasAnyAdjacent(grid, c.x, c.y, data.width, data.height)).ToList();
        }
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

    private BuildingData PickFallback()
    {
        string[] order = Strategy switch
        {
            "defense" => new[] { "Commercial_02", "Commercial_01", "FarmLand_01" },
            "farm" => new[] { "Commercial_02", "Commercial_01", "FarmLand_01" },
            "residential" => new[] { "Resident_02", "Resident_01" },
            _ => new[] { "Commercial_02", "Commercial_01", "FarmLand_01" },
        };
        foreach (string name in order)
        {
            BuildingData data = bm.buildingDatabase.allBuildings.FirstOrDefault(b => b != null && b.name == name);
            if (data != null && UnlockManager.Instance.IsUnlocked(data.name) && gm.money >= data.cost) return data;
        }
        return null;
    }

    private void Place(BuildingData data, int x, int y)
    {
        gm.RequestEnterBuildMode(data);
        if (gm.CurrentState != GameState.Building)
        {
            buildFailures++;
            Log($"enter_build_failed:{data.name}", "build_fail");
            return;
        }
        var method = typeof(BuildManager).GetMethod("PlaceBuilding", BindingFlags.Instance | BindingFlags.NonPublic);
        try
        {
            method.Invoke(bm, new object[] { x, y });
            placed++;
            Log($"build:{data.name}@{x}|{y}", "build");
        }
        catch (Exception e)
        {
            buildFailures++;
            Log($"build_exception:{data.name}:{e.GetType().Name}", "build_fail");
            if (gm.CurrentState == GameState.Building) gm.RequestEnterNormalMode();
        }
    }

    private int CountType(BuildingType type)
    {
        return bm.GetGrid().GetAllPlacedObjects().Count(p =>
        {
            var d = p.GetBuildingData();
            return d != null && d.buildingType == type && p.GetInstance() != null;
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

    private void Log(string note, string actionType = "tick")
    {
        if (writer == null) return;
        var all = bm.GetGrid().GetAllPlacedObjects();
        int houses = 0, shops = 0, farms = 0, trees = 0, roads = 0, other = 0;
        foreach (var p in all)
        {
            var d = p.GetBuildingData();
            if (d == null || p.GetInstance() == null) continue;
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
            gm.dayDuration.ToString("0.0"), Time.timeScale.ToString("0.0"), Time.time.ToString("0.0"), actionType
        }));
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
        Log($"ENDING:{title}", "ending");
        Debug.Log($"[AutoPlayer] ENDING {title} strategy={Strategy}");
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
