// EconomyEditTests.cs
using System;
using NUnit.Framework;
using UnityEngine;

/// <summary>经济公式、作物取舍与建造列表文案的静态回归。</summary>
public class EconomyEditTests
{
    [TestCase(10, 20.4456)]
    [TestCase(30, 42.8097)]
    public void EconomyMath_MatchesHandValuesAtPop10And30(int population, double handDemand)
    {
        var database = Resources.Load<BuildingDatabase>("BuildingDatabase");
        Assert.IsNotNull(database, "BuildingDatabase 缺失");
        BuildingData shop = database.allBuildings.Find(b => b != null && b.name == "Commercial_01");
        Assert.IsNotNull(shop);

        double demand = EconomyMath.ShopDemandPerMinute(population);
        Assert.AreEqual(handDemand, demand, handDemand * 0.05, "商铺需求/分");

        double handMoney = handDemand * shop.rewards / shop.goodsNeeded;
        Assert.AreEqual(handMoney, EconomyMath.ShopMoneyPerMinute(shop, population), handMoney * 0.05, "赚金/分");

        double handClicks = handDemand / shop.goodsNeeded;
        Assert.AreEqual(handClicks, EconomyMath.ShopRestocksPerMinute(shop, population), handClicks * 0.05, "补货点击/分");

        double handPayback = shop.cost / handMoney;
        Assert.AreEqual(handPayback,
            EconomyMath.PaybackMinutes(shop.cost, EconomyMath.ShopMoneyPerMinute(shop, population)),
            handPayback * 0.05, "回本分钟");

        Assert.AreEqual(24.0, EconomyMath.FarmGoodsPerMinute(CropTable.Get(0)), 0.01);
        Assert.AreEqual(20.0, EconomyMath.FarmGoodsPerMinute(CropTable.Get(1)), 0.01);
        Assert.AreEqual(18.0, EconomyMath.FarmGoodsPerMinute(CropTable.Get(2)), 0.01);
        Assert.AreEqual(4.0, EconomyMath.FarmClicksPerMinute(CropTable.Get(0)), 0.01);
        Assert.AreEqual(1.333, EconomyMath.FarmClicksPerMinute(CropTable.Get(1)), 0.01);
        Assert.AreEqual(0.5, EconomyMath.FarmClicksPerMinute(CropTable.Get(2)), 0.01);
    }

    [Test]
    public void CropTable_FastVsSlowTradeoff()
    {
        // 旧值换算到 180 秒：萝卜 5/15s、小麦 10/35s、南瓜 25/80s
        double[] baselineDayGoods = { 60.0, 3600.0 / 70.0, 56.25 };

        float fast = EconomyMath.FarmGoodsPerMinute(CropTable.Get(0));
        float mid = EconomyMath.FarmGoodsPerMinute(CropTable.Get(1));
        float slow = EconomyMath.FarmGoodsPerMinute(CropTable.Get(2));
        Assert.Greater(fast, mid, "快作物货/分应最高");
        Assert.Greater(mid, slow, "慢作物货/分应最低");
        Assert.Greater(CropTable.Get(2).Goods, CropTable.Get(1).Goods, "慢作物单次货更多");
        Assert.Greater(CropTable.Get(1).Goods, CropTable.Get(0).Goods, "快作物单次货更少");

        for (int i = 0; i < CropTable.All.Length; i++)
        {
            double dayGoods = EconomyMath.FarmGoodsPerMinute(CropTable.Get(i)) * (EconomyMath.DaySeconds / 60f);
            double deviation = Math.Abs(dayGoods - baselineDayGoods[i]) / baselineDayGoods[i];
            Assert.LessOrEqual(deviation, 0.2 + 1e-6, CropTable.Get(i).Name + " 日产量偏离超过 20%");
        }
    }

    [Test]
    public void BuildingList_TextsMatchEconomyMath()
    {
        var database = Resources.Load<BuildingDatabase>("BuildingDatabase");
        Assert.IsNotNull(database);
        BuildingData shop = database.allBuildings.Find(b => b != null && b.name == "Commercial_01");
        Assert.IsNotNull(shop);

        string pop10 = EconomyMath.ListEffectText(shop, 10, shop.cost, 1);
        StringAssert.Contains("赚266/分", pop10);
        StringAssert.Contains("需求20/分", pop10);
        StringAssert.Contains("点2/分", pop10);
        StringAssert.Contains("回本1分", pop10);

        string pop30 = EconomyMath.ListEffectText(shop, 30, shop.cost, 1);
        StringAssert.Contains("赚557/分", pop30);
        StringAssert.Contains("需求43/分", pop30);
        StringAssert.Contains("点4.3/分", pop30);
        StringAssert.Contains("回本0.5分", pop30);

        StringAssert.Contains("221", EconomyMath.ListCostText(221, true));
        Assert.IsFalse(EconomyMath.ListCostText(shop.cost, false).Contains("↓"));
    }

    [Test]
    public void DemandCap_HigherTierShopCapturesMoreCustomers()
    {
        var database = Resources.Load<BuildingDatabase>("BuildingDatabase");
        BuildingData c1 = database.allBuildings.Find(b => b != null && b.name == "Commercial_01");
        BuildingData c6 = database.allBuildings.Find(b => b != null && b.name == "Commercial_06");
        Assert.IsNotNull(c1);
        Assert.IsNotNull(c6);

        float w1 = EconomyMath.ShopWeight(c1);
        float w6 = EconomyMath.ShopWeight(c6);
        float total = w1 * 5 + w6;
        double d1 = EconomyMath.ShopDemandPerMinuteWeighted(30, w1, total);
        double d6 = EconomyMath.ShopDemandPerMinuteWeighted(30, w6, total);

        Assert.Greater(d6, d1 * 3, "高级店应抢到更多顾客");
        Assert.Less(d1 * 5 + d6, 80.0, "总需求仍受人口上限约束");
    }

    [Test]
    public void DemandCap_MoreShopsSplitCustomersInsteadOfCreatingThem()
    {
        // 人口 30 的全城需求上限约 75 次/分；6 家店只能接近上限，不能按店数翻倍
        double sixShopTotal = EconomyMath.ShopDemandPerMinute(30, 6) * 6;
        double sixtyShopTotal = EconomyMath.ShopDemandPerMinute(30, 60) * 60;
        Assert.Less(sixShopTotal, 80.0, "6 家店的总需求不应超过人口上限");
        Assert.AreEqual(sixtyShopTotal, sixShopTotal, sixtyShopTotal * 0.15, "继续开店只应小幅接近上限");
        Assert.Less(EconomyMath.ShopDemandPerMinute(30, 6), EconomyMath.ShopDemandPerMinute(30, 1),
            "单店需求应随店数下降");
    }
}
