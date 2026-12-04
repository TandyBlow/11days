// EconomyMath.cs
using System.Collections.Generic;
using UnityEngine;

/// <summary>HUD、晨卡与建造列表共用的经济数字，避免三处各算一套。</summary>
public static class EconomyMath
{
    // 商业每秒判定一次；商铺只服务道路连通、距离内的住宅
    public const float CommercialSellIntervalSeconds = 1f;
    // 商铺沿道路的服务范围（格），超过这个距离的居民不会来
    public const int ShopRoadRange = 18;
    private const float SellChanceScale = 24f;
    // 本地顾客基数比全城小，用更小的分母，单店在小镇也能卖动
    public const float LocalSellScale = 20f;
    public const float DaySeconds = 120f;

    private static readonly Dictionary<BuildingInstance, float> localCustomerCache = new Dictionary<BuildingInstance, float>();
    private static float localCustomerCacheAt = -10f;

    public static void InvalidateLocalDemand()
    {
        localCustomerCache.Clear();
        localCustomerCacheAt = -10f;
    }

    /// <summary>本店沿道路能触达的居民数；同一条街越近权重越高。</summary>
    public static float LocalCustomers(BuildingInstance shop)
    {
        if (shop == null) return 0f;
        if (Time.unscaledTime - localCustomerCacheAt > 0.5f) RebuildLocalCustomers();
        return localCustomerCache.TryGetValue(shop, out float value) ? value : 0f;
    }

    public static float LocalSellChance(BuildingInstance shop)
    {
        // 线性上限：全镇总成交速度 = 连通居民 / 20 每秒，多开店只会摊薄、不会凭空造顾客
        float chance = Mathf.Clamp01(LocalCustomers(shop) / LocalSellScale);
        // 存粮不够全镇吃一轮时，居民不买货；与缺粮半租叠加
        GameManager gm = GameManager.Existing;
        if (gm != null && gm.goods < gm.population) chance *= 0.6f;
        return chance;
    }


    public static float SellChance(int population, int shops = 1)
    {
        return SellChanceWeighted(population, 1f, Mathf.Max(1, shops));
    }

    // 顾客按每家店的每货收入加权分流：高级店更吸引人
    public static float SellChanceWeighted(int population, float weight, float totalWeight)
    {
        if (weight <= 0f || totalWeight <= 0f) return 0f;
        float share = Mathf.Max(0, population) * weight / (SellChanceScale * totalWeight);
        return 1f - Mathf.Exp(-share);
    }

    public static float ShopWeight(BuildingData shop)
    {
        if (shop == null) return 1f;
        return shop.rewards / (float)Mathf.Max(1, shop.goodsNeeded);
    }

    public static float ShopDemandPerMinute(int population, int shops = 1)
    {
        return 60f / CommercialSellIntervalSeconds * SellChance(population, shops);
    }

    public static float ShopDemandPerMinuteWeighted(int population, float weight, float totalWeight)
    {
        return 60f / CommercialSellIntervalSeconds * SellChanceWeighted(population, weight, totalWeight);
    }

    public static float ShopMoneyPerMinute(BuildingData shop, int population, int shops = 1)
    {
        if (shop == null) return 0f;
        return ShopDemandPerMinute(population, shops) * shop.rewards / Mathf.Max(1, shop.goodsNeeded);
    }

    public static float ShopRestocksPerMinute(BuildingData shop, int population, int shops = 1)
    {
        if (shop == null) return 0f;
        return ShopDemandPerMinute(population, shops) / Mathf.Max(1, shop.goodsNeeded);
    }

    public static float ResidentialMoneyPerMinute(BuildingData house)
    {
        if (house == null) return 0f;
        return house.rewards * 60f / Mathf.Max(0.01f, house.rewardsTime);
    }

    public static float ResidentialClicksPerMinute(BuildingData house)
    {
        if (house == null) return 0f;
        return 60f / Mathf.Max(0.01f, house.rewardsTime);
    }

    public static float FarmGoodsPerMinute(CropTable.Crop crop)
    {
        return crop.Goods * 60f / Mathf.Max(0.01f, crop.Seconds);
    }

    public static float FarmClicksPerMinute(CropTable.Crop crop)
    {
        return 60f / Mathf.Max(0.01f, crop.Seconds);
    }

    public static float PaybackMinutes(int cost, float moneyPerMinute)
    {
        if (moneyPerMinute <= 0.0001f) return float.PositiveInfinity;
        return cost / moneyPerMinute;
    }

    public struct TownFlow
    {
        public int Farms;
        public int Shops;
        public int Houses;
        public float GoodsPerMinute;
        public float DemandPerMinute;
        public float FoodPerMinute;
        public float MoneyPerMinute;
        public float ClicksPerMinute;
    }

    private class ShopNode
    {
        public PlacedObject placed;
        public BuildingInstance instance;
        public BuildingData data;
        public Vector2Int[] access;
    }

    // 从所有商铺出发做一次道路 BFS，把居民按距离和吸引力分给能到达他们的店
    private static void RebuildLocalCustomers()
    {
        localCustomerCache.Clear();
        localCustomerCacheAt = Time.unscaledTime;
        GridSystem grid = BuildManager.Instance != null ? BuildManager.Instance.GetGrid() : null;
        if (grid == null) return;

        var roadCells = new HashSet<Vector2Int>();
        foreach (PlacedObject placed in grid.GetAllPlacedObjects())
        {
            BuildingData data = placed != null ? placed.GetBuildingData() : null;
            if (data == null || data.buildingType != BuildingType.Road) continue;
            for (int x = placed.GetOriginX(); x < placed.GetOriginX() + data.width; x++)
                for (int y = placed.GetOriginY(); y < placed.GetOriginY() + data.height; y++)
                    roadCells.Add(new Vector2Int(x, y));
        }
        if (roadCells.Count == 0) return;

        var shops = new List<ShopNode>();
        var houses = new List<ShopNode>();
        foreach (PlacedObject placed in grid.GetAllPlacedObjects())
        {
            if (placed == null) continue;
            BuildingData data = placed.GetBuildingData();
            BuildingInstance instance = placed.GetInstance();
            if (data == null || instance == null || instance.IsUnderConstruction) continue;
            if (data.buildingType != BuildingType.Commercial && data.buildingType != BuildingType.Residential) continue;
            if (!instance.IsConnectedToRoad) continue;

            Vector2Int[] access = AdjacentRoadCells(placed, data, roadCells);
            if (access.Length == 0) continue;
            var node = new ShopNode { placed = placed, instance = instance, data = data, access = access };
            if (data.buildingType == BuildingType.Commercial) shops.Add(node);
            else houses.Add(node);
        }
        if (shops.Count == 0 || houses.Count == 0) return;

        var houseByRoadCell = new Dictionary<Vector2Int, List<BuildingInstance>>();
        for (int i = 0; i < houses.Count; i++)
        {
            foreach (Vector2Int cell in houses[i].access)
            {
                if (!houseByRoadCell.TryGetValue(cell, out var list))
                {
                    list = new List<BuildingInstance>();
                    houseByRoadCell[cell] = list;
                }
                list.Add(houses[i].instance);
            }
        }

        var coverage = new List<Dictionary<BuildingInstance, int>>(shops.Count);
        for (int i = 0; i < shops.Count; i++)
            coverage.Add(ReachHouses(shops[i], houseByRoadCell, roadCells));

        for (int h = 0; h < houses.Count; h++)
        {
            ShopNode house = houses[h];
            float totalAttraction = 0f;
            for (int s = 0; s < shops.Count; s++)
            {
                if (!coverage[s].TryGetValue(house.instance, out int depth)) continue;
                totalAttraction += Attraction(shops[s].data, depth);
            }
            if (totalAttraction <= 0f) continue;
            for (int s = 0; s < shops.Count; s++)
            {
                if (!coverage[s].TryGetValue(house.instance, out int depth)) continue;
                float share = Attraction(shops[s].data, depth) / totalAttraction;
                localCustomerCache.TryGetValue(shops[s].instance, out float current);
                localCustomerCache[shops[s].instance] = current + house.data.population * share;
            }
        }
    }

    private static float Attraction(BuildingData shop, int roadDepth)
    {
        float distance = Mathf.Clamp01(1f - roadDepth / (float)ShopRoadRange);
        return ShopWeight(shop) * distance;
    }

    private static Vector2Int[] AdjacentRoadCells(PlacedObject placed, BuildingData data, HashSet<Vector2Int> roadCells)
    {
        var cells = new List<Vector2Int>();
        int ox = placed.GetOriginX();
        int oy = placed.GetOriginY();
        // 只认边相邻；四角斜接不算连通
        for (int x = ox; x < ox + data.width; x++)
        {
            AddRoadCell(cells, roadCells, x, oy - 1);
            AddRoadCell(cells, roadCells, x, oy + data.height);
        }
        for (int y = oy; y < oy + data.height; y++)
        {
            AddRoadCell(cells, roadCells, ox - 1, y);
            AddRoadCell(cells, roadCells, ox + data.width, y);
        }
        return cells.ToArray();
    }

    private static void AddRoadCell(List<Vector2Int> cells, HashSet<Vector2Int> roadCells, int x, int y)
    {
        var cell = new Vector2Int(x, y);
        if (roadCells.Contains(cell)) cells.Add(cell);
    }

    private static Dictionary<BuildingInstance, int> ReachHouses(ShopNode shop,
        Dictionary<Vector2Int, List<BuildingInstance>> houseByRoadCell, HashSet<Vector2Int> roadCells)
    {
        var reached = new Dictionary<BuildingInstance, int>();
        var depth = new Dictionary<Vector2Int, int>();
        var queue = new Queue<Vector2Int>();
        foreach (Vector2Int cell in shop.access)
        {
            if (depth.ContainsKey(cell)) continue;
            depth[cell] = 0;
            queue.Enqueue(cell);
        }

        Vector2Int[] dirs =
        {
            new Vector2Int(1, 0), new Vector2Int(-1, 0),
            new Vector2Int(0, 1), new Vector2Int(0, -1),
        };
        while (queue.Count > 0)
        {
            Vector2Int cell = queue.Dequeue();
            int d = depth[cell];
            if (houseByRoadCell.TryGetValue(cell, out var houses))
            {
                foreach (BuildingInstance house in houses)
                    if (!reached.ContainsKey(house)) reached[house] = d;
            }
            if (d >= ShopRoadRange) continue;
            foreach (Vector2Int dir in dirs)
            {
                Vector2Int next = cell + dir;
                if (!roadCells.Contains(next) || depth.ContainsKey(next)) continue;
                depth[next] = d + 1;
                queue.Enqueue(next);
            }
        }
        return reached;
    }

    /// <summary>按场上建筑与当前人口汇总全镇流量；工地与断路建筑不计。</summary>
    public static TownFlow MeasureTown(int population, float farmSpeed = 1f, float shopSpeed = 1f)
    {
        TownFlow flow = new TownFlow();
        GridSystem grid = BuildManager.Instance != null ? BuildManager.Instance.GetGrid() : null;
        if (grid == null) return flow;

        var shops = new List<ShopNode>();
        foreach (PlacedObject placed in grid.GetAllPlacedObjects())
        {
            BuildingData data = placed != null ? placed.GetBuildingData() : null;
            if (data == null) continue;
            BuildingInstance instance = placed.GetInstance();
            if (instance != null && instance.IsUnderConstruction) continue;

            switch (data.buildingType)
            {
                case BuildingType.Farmland:
                    CropTable.Crop crop = CropTable.Get(instance != null ? instance.CropIndex : 1);
                    flow.Farms++;
                    flow.GoodsPerMinute += FarmGoodsPerMinute(crop) * farmSpeed;
                    flow.ClicksPerMinute += FarmClicksPerMinute(crop) * farmSpeed;
                    break;
                case BuildingType.Commercial:
                    if (instance != null && !instance.IsConnectedToRoad) break;
                    shops.Add(new ShopNode { placed = placed, instance = instance, data = data });
                    break;
                case BuildingType.Residential:
                    if (instance != null && !instance.IsConnectedToRoad) break;
                    flow.Houses++;
                    flow.MoneyPerMinute += ResidentialMoneyPerMinute(data);
                    flow.ClicksPerMinute += ResidentialClicksPerMinute(data);
                    // 居民每次收租要吃 population 点货物；第 3 天起代收延迟要计入周期
                    float cycle = instance != null ? instance.EffectiveRentCycleSeconds : data.rewardsTime;
                    flow.FoodPerMinute += data.population * 60f / Mathf.Max(0.01f, cycle);
                    break;
            }
        }

        flow.Shops = shops.Count;
        foreach (ShopNode shop in shops)
        {
            float demand = LocalSellChance(shop.instance) * shopSpeed;
            flow.DemandPerMinute += demand * 60f;
            flow.MoneyPerMinute += demand * 60f * shop.data.rewards / Mathf.Max(1, shop.data.goodsNeeded);
            flow.ClicksPerMinute += demand * 60f / Mathf.Max(1, shop.data.goodsNeeded);
        }
        return flow;
    }

    /// <summary>场上已连接道路、已完工商铺的吸引力总和，供售卖判定使用。</summary>
    public static float OpenShopWeight()
    {
        if (Time.unscaledTime - openShopCacheAt < 0.5f) return openShopWeightCache;
        openShopCacheAt = Time.unscaledTime;
        GridSystem grid = BuildManager.Instance != null ? BuildManager.Instance.GetGrid() : null;
        if (grid == null)
        {
            openShopWeightCache = 1f;
            return 1f;
        }
        float weight = 0f;
        foreach (PlacedObject placed in grid.GetAllPlacedObjects())
        {
            BuildingData data = placed != null ? placed.GetBuildingData() : null;
            if (data == null || data.buildingType != BuildingType.Commercial) continue;
            BuildingInstance instance = placed.GetInstance();
            if (instance != null && (instance.IsUnderConstruction || !instance.IsConnectedToRoad)) continue;
            weight += ShopWeight(data);
        }
        openShopWeightCache = Mathf.Max(1f, weight);
        return openShopWeightCache;
    }

    private static float openShopWeightCache = 1f;
    private static float openShopCacheAt = -10f;

    public static bool IsRecommended(BuildingData data)
    {
        if (data == null || GameManager.Instance == null) return false;
        TownFlow flow = MeasureTown(GameManager.Instance.population);
        if (flow.Shops == 0) return data.buildingType == BuildingType.Commercial;
        if (flow.GoodsPerMinute + 0.01f < flow.DemandPerMinute) return data.buildingType == BuildingType.Farmland;
        return false;
    }

    public static string ListCostText(int buildCost, bool discounted)
    {
        return discounted ? $"{buildCost}金 ↓15%" : $"{buildCost}金";
    }

    /// <summary>建造列表两行效果，数值来自本文件；shops 省略时按当前商铺吸引力估算。</summary>
    public static string ListEffectText(BuildingData data, int population, int buildCost, int shops = -1)
    {
        if (data == null) return "";
        switch (data.buildingType)
        {
            case BuildingType.Residential:
                float houseMoney = ResidentialMoneyPerMinute(data);
                if (data.isTrueVersion)
                    return $"赚{houseMoney:0}/分\n第十日：{TowerRoles.Describe(data.towerRole)}";
                return $"赚{houseMoney:0}/分 点{ResidentialClicksPerMinute(data):0.#}/分\n"
                       + $"回本{PaybackText(buildCost, houseMoney)}";
            case BuildingType.Commercial:
                float localDemand;
                if (shops < 0)
                {
                    // 列表没有指定店数：按场上真实店均需求显示，而不是人口/2 的猜测
                    TownFlow live = MeasureTown(population);
                    localDemand = live.Shops > 0
                        ? live.DemandPerMinute / live.Shops
                        : 60f * Mathf.Clamp01(Mathf.Max(1f, population / 2f) / LocalSellScale);
                }
                else
                {
                    float avgCustomers = Mathf.Max(1f, population / Mathf.Max(2f, shops + 1f));
                    localDemand = 60f * Mathf.Clamp01(avgCustomers / LocalSellScale);
                }
                float shopMoney = localDemand * data.rewards / Mathf.Max(1, data.goodsNeeded);
                if (data.isTrueVersion)
                    return $"赚{shopMoney:0}/分 回本{PaybackText(buildCost, shopMoney)}\n第十日：{TowerRoles.Describe(data.towerRole)}";
                return $"赚{shopMoney:0}/分 回本{PaybackText(buildCost, shopMoney)}\n需道路连通住宅";
            case BuildingType.Farmland:
                return $"货{FarmGoodsPerMinute(CropTable.Get(1)):0}/分 点{FarmClicksPerMinute(CropTable.Get(1)):0.#}/分\n回本—";
            case BuildingType.Road:
                return "连接道路";
            default:
                return $"第十日：{TowerRoles.Describe(data.towerRole)}";
        }
    }

    private static string PaybackText(int buildCost, float moneyPerMinute)
    {
        float minutes = PaybackMinutes(buildCost, moneyPerMinute);
        return float.IsInfinity(minutes) ? "—" : $"{minutes:0.#}分";
    }
}
