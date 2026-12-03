// EconomyMath.cs
using System.Collections.Generic;
using UnityEngine;

/// <summary>HUD、晨卡与建造列表共用的经济数字，避免三处各算一套。</summary>
public static class EconomyMath
{
    // 商业每秒判定一次；全城总需求随人口增长，由所有商铺分摊
    public const float CommercialSellIntervalSeconds = 1f;
    private const float SellChanceScale = 24f;
    public const float DaySeconds = 180f;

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
        public float MoneyPerMinute;
        public float ClicksPerMinute;
    }

    /// <summary>按场上建筑与当前人口汇总全镇流量；工地与断路建筑不计。</summary>
    public static TownFlow MeasureTown(int population, float farmSpeed = 1f, float shopSpeed = 1f)
    {
        TownFlow flow = new TownFlow();
        GridSystem grid = BuildManager.Instance != null ? BuildManager.Instance.GetGrid() : null;
        if (grid == null) return flow;

        var shops = new List<BuildingData>();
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
                    shops.Add(data);
                    break;
                case BuildingType.Residential:
                    if (instance != null && !instance.IsConnectedToRoad) break;
                    flow.Houses++;
                    flow.MoneyPerMinute += ResidentialMoneyPerMinute(data);
                    flow.ClicksPerMinute += ResidentialClicksPerMinute(data);
                    break;
            }
        }

        // 需求按当前商铺的吸引力（每货收入）分摊：高级店抢到更多顾客
        int shopCount = shops.Count;
        flow.Shops = shopCount;
        if (shopCount > 0)
        {
            float totalWeight = 0f;
            foreach (BuildingData data in shops) totalWeight += ShopWeight(data);
            foreach (BuildingData data in shops)
            {
                float weight = ShopWeight(data);
                float demand = ShopDemandPerMinuteWeighted(population, weight, totalWeight) * shopSpeed;
                flow.DemandPerMinute += demand;
                flow.MoneyPerMinute += demand * weight;
                flow.ClicksPerMinute += demand / Mathf.Max(1, data.goodsNeeded);
            }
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
                return $"赚{houseMoney:0}/分 点{ResidentialClicksPerMinute(data):0.#}/分\n"
                       + $"回本{PaybackText(buildCost, houseMoney)}";
            case BuildingType.Commercial:
                float shopMoney;
                float demand;
                float shopClicks;
                if (shops >= 1)
                {
                    shopMoney = ShopMoneyPerMinute(data, population, shops);
                    demand = ShopDemandPerMinute(population, shops);
                    shopClicks = ShopRestocksPerMinute(data, population, shops);
                }
                else
                {
                    float weight = ShopWeight(data);
                    demand = ShopDemandPerMinuteWeighted(population, weight, OpenShopWeight() + weight);
                    shopMoney = demand * weight;
                    shopClicks = demand / Mathf.Max(1, data.goodsNeeded);
                }
                return $"赚{shopMoney:0}/分 需求{demand:0}/分\n"
                       + $"点{shopClicks:0.#}/分 回本{PaybackText(buildCost, shopMoney)}";
            case BuildingType.Farmland:
                return $"货{FarmGoodsPerMinute(CropTable.Get(1)):0}/分 点{FarmClicksPerMinute(CropTable.Get(1)):0.#}/分\n回本—";
            case BuildingType.Road:
                return "连接道路";
            default:
                return "第十日炮塔";
        }
    }

    private static string PaybackText(int buildCost, float moneyPerMinute)
    {
        float minutes = PaybackMinutes(buildCost, moneyPerMinute);
        return float.IsInfinity(minutes) ? "—" : $"{minutes:0.#}分";
    }
}
