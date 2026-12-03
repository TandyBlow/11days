#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;

/// <summary>1× 不跳日的自动试玩器，仅用于验收采集，不进入构建。</summary>
public class AcceptanceAutoPlayer : MonoBehaviour
{
    public static string Strategy = "commercial";
    public static int MaxBuildings = 30;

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

    private void Awake()
    {
        gm = GameManager.Instance;
        bm = BuildManager.Instance;
        Application.runInBackground = true;
        // 隔离存档，避免覆盖玩家真实进度
        SaveManager.DirectoryOverride = Path.Combine(Application.temporaryCachePath, "AcceptanceAutoPlayer_" + Strategy);
        path = Path.GetFullPath($"Acceptance_20261202/logs/strategy_{Strategy}.csv");
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        writer = new StreamWriter(path, false);
        writer.WriteLine("real_seconds,day,state,money,goods,pop,houses,shops,farms,trees,roads,other,suggestions,misleading,placed,interactions,build_failures,note,day_duration,time_scale,game_seconds,action_type");
        writer.Flush();
        Debug.Log($"[AutoPlayer] start strategy={Strategy} path={path}");
    }

    private void Update()
    {
        if (done || gm == null) return;
        if (gm.CurrentState == GameState.Finale || gm.day >= 10)
        {
            CheckEnding();
            if (Time.time - nextTick > 10f) { nextTick = Time.time; Log("finale", "finale"); }
            return;
        }
        if (gm.CurrentState != GameState.Normal) return;

        // 自动试玩不等晨卡，直接跟琪拉的建议走
        if (gm.DawnChoicePending)
        {
            gm.ChooseFocus(gm.RecommendedFocus);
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
                         && gm.goods >= data.goodsNeeded) commercialRestock ??= inst;
            }
            else if (data.buildingType == BuildingType.Residential
                     && inst.CurrentState == BuildingInstance.BuildingState.rewardsRequired) residential = inst;
            else if (data.buildingType == BuildingType.Farmland)
            {
                if (inst.CurrentState == BuildingInstance.BuildingState.rewardsRequired) farmHarvest ??= inst;
                else if (inst.CurrentState == BuildingInstance.BuildingState.plantsRequired) farmPlant ??= inst;
            }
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
        if (CountNonRoad() >= MaxBuildings) return;

        BuildingData pick = PickBuilding();
        if (pick == null) return;
        if (!UnlockManager.Instance.IsUnlocked(pick.name) || gm.money < pick.cost)
        {
            pick = PickFallback();
            if (pick == null) return;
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

    private BuildingData PickBuilding()
    {
        var db = bm.buildingDatabase;
        BuildingData Get(string name) => db.allBuildings.FirstOrDefault(b => b != null && b.name == name);
        int day = gm.day;

        switch (Strategy)
        {
            case "farm":
                if (CountType(BuildingType.Commercial) < 2 && gm.money >= 260) return Get("Commercial_01");
                if (CountType(BuildingType.Commercial) < 3 && gm.money >= 700) return Get("Commercial_02");
                if (CountType(BuildingType.Farmland) < 12) return Get("FarmLand_01");
                return null;
            case "residential":
                if (day >= 3 && gm.money >= 1100) return Get("Resident_03");
                if (gm.money >= 480) return Get("Resident_02");
                return Get("Resident_01");
            case "defense":
                int trees = CountType(BuildingType.Decoration);
                if (day >= 4 && trees < 6 && gm.money >= 600
                    && UnlockManager.Instance.IsUnlocked("Decoration_01")) return Get("Decoration_01");
                if (CountType(BuildingType.Commercial) < 2 && gm.money >= 260) return Get("Commercial_01");
                if (CountType(BuildingType.Farmland) < 8) return Get("FarmLand_01");
                if (gm.money >= 700) return Get("Commercial_02");
                return null;
            default: // commercial
                int shops = CountType(BuildingType.Commercial);
                int farms = CountType(BuildingType.Farmland);
                if (shops == 0 && gm.money >= 260) return Get("Commercial_01");
                if (farms < 4 && gm.goods < 60) return Get("FarmLand_01");
                if (shops < 2 && gm.money >= 700) return Get("Commercial_02");
                if (farms < 8 && gm.goods < 120) return Get("FarmLand_01");
                if (day >= 4 && gm.money >= 2600) return Get("Commercial_04");
                if (day >= 2 && gm.money >= 1400) return Get("Commercial_03");
                if (gm.money >= 260) return Get("Commercial_01");
                return null;
        }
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
#endif
