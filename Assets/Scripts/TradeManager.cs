using UnityEngine;

/// <summary>港口外销：把高于口粮储备的货物换成现金，集市日价格更高。</summary>
public static class TradeManager
{
    public const float BasePricePerGood = 1.2f;
    public const float MarketDayPriceMultiplier = 1.5f;
    public const int ReservePerPopulation = 8;
    public const int MinimumReserve = 80;
    public const int DailyOrderCapAt180Seconds = 1200;

    // runtime-only：一天只能下一单；读档可再下一单（Round25 接受这个简化）
    public static int LastOrderDay { get; private set; } = -1;

    public static void ResetDailyOrder()
    {
        LastOrderDay = -1;
    }

    public static bool IsMarketDay(int day)
    {
        return day > 0 && day % 3 == 0;
    }

    public static float PricePerGood(int day)
    {
        return BasePricePerGood * (IsMarketDay(day) ? MarketDayPriceMultiplier : 1f);
    }

    public static int Reserve(int population)
    {
        return Mathf.Max(MinimumReserve, population * ReservePerPopulation);
    }

    public static int Surplus(int goods, int population)
    {
        return Mathf.Max(0, goods - Reserve(population));
    }

    /// <summary>每日船单上限；日长缩短时按比例缩小，避免 120 秒局外销过强。</summary>
    public static int OrderSize(int goods, int population)
    {
        float dayLength = GameManager.Existing != null ? GameManager.Existing.dayDuration : 180f;
        int cap = Mathf.RoundToInt(DailyOrderCapAt180Seconds * dayLength / 180f);
        return Mathf.Min(Surplus(goods, population), cap);
    }

    public static int Quote(int goods, int population, int day)
    {
        return Mathf.FloorToInt(OrderSize(goods, population) * PricePerGood(day));
    }

    /// <summary>每日一单，只卖储备以上的余货；返回实际入账金额。</summary>
    public static int SellSurplus()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null || gm.CurrentState != GameState.Normal) return 0;
        if (LastOrderDay == gm.day) return 0;

        int order = OrderSize(gm.goods, gm.population);
        int quote = Mathf.FloorToInt(order * PricePerGood(gm.day));
        if (quote <= 0) return 0;

        LastOrderDay = gm.day;
        gm.AddGoods(-order);
        gm.AddMoney(quote);
        gm.totalTradeIncome += quote;
        AudioManager.PlaySfx("coin", 0.75f, 1.05f);
        HudDirector.Toast($"外销 {order} 货物 · +{quote} 金");
        return quote;
    }
}
