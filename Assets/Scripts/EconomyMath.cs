// EconomyMath.cs
using UnityEngine;

/// <summary>HUD、晨卡与建造列表共用的经济数字，避免三处各算一套。</summary>
public static class EconomyMath
{
    // 商业每秒判定一次，成功率只由人口决定
    public const float CommercialSellIntervalSeconds = 1f;
    private const float SellChanceScale = 24f;
    public const float DaySeconds = 180f;

    public static float SellChance(int population)
    {
        return 1f - Mathf.Exp(-Mathf.Max(0, population) / SellChanceScale);
    }

    public static float ShopDemandPerMinute(int population)
    {
        return 60f / CommercialSellIntervalSeconds * SellChance(population);
    }

    public static float ShopMoneyPerMinute(BuildingData shop, int population)
    {
        if (shop == null) return 0f;
        return ShopDemandPerMinute(population) * shop.rewards / Mathf.Max(1, shop.goodsNeeded);
    }

    public static float ShopRestocksPerMinute(BuildingData shop, int population)
    {
        if (shop == null) return 0f;
        return ShopDemandPerMinute(population) / Mathf.Max(1, shop.goodsNeeded);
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
                    flow.Shops++;
                    flow.DemandPerMinute += ShopDemandPerMinute(population) * shopSpeed;
                    flow.MoneyPerMinute += ShopMoneyPerMinute(data, population) * shopSpeed;
                    flow.ClicksPerMinute += ShopRestocksPerMinute(data, population) * shopSpeed;
                    break;
                case BuildingType.Residential:
                    if (instance != null && !instance.IsConnectedToRoad) break;
                    flow.Houses++;
                    flow.MoneyPerMinute += ResidentialMoneyPerMinute(data);
                    flow.ClicksPerMinute += ResidentialClicksPerMinute(data);
                    break;
            }
        }
        return flow;
    }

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

    /// <summary>建造列表两行效果，数值来自本文件。</summary>
    public static string ListEffectText(BuildingData data, int population, int buildCost)
    {
        if (data == null) return "";
        switch (data.buildingType)
        {
            case BuildingType.Residential:
                float houseMoney = ResidentialMoneyPerMinute(data);
                return $"赚{houseMoney:0}/分 点{ResidentialClicksPerMinute(data):0.#}/分\n"
                       + $"回本{PaybackText(buildCost, houseMoney)}";
            case BuildingType.Commercial:
                float shopMoney = ShopMoneyPerMinute(data, population);
                return $"赚{shopMoney:0}/分 需求{ShopDemandPerMinute(population):0}/分\n"
                       + $"点{ShopRestocksPerMinute(data, population):0.#}/分 回本{PaybackText(buildCost, shopMoney)}";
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
