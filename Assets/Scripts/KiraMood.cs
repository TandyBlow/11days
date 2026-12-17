// KiraMood.cs
using UnityEngine;

public enum KiraSignal
{
    None = 0,
    HousingBuilt,
    HouseDemolished,
    TreeCut,
    DefenseBuilt,
    CashHoarded,
    WarningIgnored,
    WarningHeeded,
    MisleadingTrusted,
    DayPassed
}

/// <summary>琪拉对玩家行为的三轴记忆；不落盘，读档按世界状态重算。</summary>
public static class KiraMood
{
    public const float ExpressionThreshold = 0.6f;

    // 初始布局：两栋平房、四棵树。布局数据改了这里也要改。
    private const int InitialPopulation = 10;
    private const int InitialTrees = 4;

    public static float Warmth { get; private set; }
    public static float Dread { get; private set; }
    public static float Resentment { get; private set; }
    public static KiraSignal LastSignal { get; private set; }
    public static int HeededCount { get; private set; }
    public static int IgnoredCount { get; private set; }
    public static int HousingBuiltCount { get; private set; }
    public static int TodayBuilds { get; private set; }

    public static event System.Action Changed;

    /// <summary>高怨恨压过恐惧，高恐惧压过温暖；都不过线就保持柔和。</summary>
    public static KiraExpression.State Expression
    {
        get
        {
            if (Resentment > ExpressionThreshold) return KiraExpression.State.Cold;
            if (Dread > ExpressionThreshold) return KiraExpression.State.Worried;
            if (Warmth > ExpressionThreshold) return KiraExpression.State.Warm;
            return KiraExpression.State.Soft;
        }
    }

    public static void Reset()
    {
        Warmth = 0f;
        Dread = 0f;
        Resentment = 0f;
        LastSignal = KiraSignal.None;
        HeededCount = 0;
        IgnoredCount = 0;
        HousingBuiltCount = 0;
        TodayBuilds = 0;
        Changed?.Invoke();
    }

    public static void Notify(KiraSignal signal)
    {
        switch (signal)
        {
            case KiraSignal.HousingBuilt:
                Warmth += 0.05f;
                Dread += 0.02f;
                HousingBuiltCount++;
                break;
            case KiraSignal.HouseDemolished:
                Warmth -= 0.08f;
                Dread += 0.06f;
                break;
            case KiraSignal.TreeCut:
                Dread += 0.10f;
                Resentment += 0.06f;
                break;
            case KiraSignal.DefenseBuilt:
                Warmth += 0.04f;
                Dread -= 0.03f;
                break;
            case KiraSignal.CashHoarded:
                Resentment += 0.05f;
                break;
            case KiraSignal.WarningIgnored:
                Resentment += 0.06f;
                Dread += 0.03f;
                IgnoredCount++;
                break;
            case KiraSignal.WarningHeeded:
                Warmth += 0.05f;
                Resentment -= 0.04f;
                HeededCount++;
                break;
            case KiraSignal.MisleadingTrusted:
                Warmth += 0.03f;
                Dread += 0.02f;
                HeededCount++;
                break;
            case KiraSignal.DayPassed:
                Dread += 0.02f;
                break;
        }
        LastSignal = signal;
        ClampAxes();
        Changed?.Invoke();
    }

    /// <summary>建造/拆除的即时来源；同类信号只在这里记一次。</summary>
    public static bool NotifyPlaced(BuildingData data)
    {
        if (data == null) return false;
        TodayBuilds++;
        if (data.isTrueVersion)
        {
            Notify(KiraSignal.DefenseBuilt);
            return true;
        }
        if (data.buildingType == BuildingType.Residential)
        {
            Notify(KiraSignal.HousingBuilt);
            return true;
        }
        if (data.buildingType == BuildingType.Decoration && !R61DecorationEconomy.IsR61(data.name))
        {
            Notify(KiraSignal.DefenseBuilt);
            return true;
        }
        return false;
    }

    public static bool NotifyDemolished(BuildingData data)
    {
        if (data == null) return false;
        if (data.buildingType == BuildingType.Residential)
        {
            Notify(KiraSignal.HouseDemolished);
            return true;
        }
        if (data.buildingType == BuildingType.Decoration && (data.name == "Decoration_01" || WatercolorBuildingMap.IsTree(data.name)))
        {
            Notify(KiraSignal.TreeCut);
            return true;
        }
        return false;
    }

    /// <summary>日结：攒钱且当天没动土，记一次囤钱；返回是否触发。</summary>
    public static bool NotifyDayEnd(int money)
    {
        Notify(KiraSignal.DayPassed);
        bool hoarded = money >= 800 && TodayBuilds == 0;
        TodayBuilds = 0;
        if (hoarded) Notify(KiraSignal.CashHoarded);
        return hoarded;
    }

    /// <summary>
    /// 读档/新开局：丢掉上一局的情绪，只按当前世界重建。
    /// 听劝明细不落盘，shown/misleading 仅保留给后续启发式，不参与三轴。
    /// </summary>
    public static void RecalculateFromWorld(int day, int population, int treeCount, int money, int shown, int misleading)
    {
        Reset();
        for (int i = 1; i < day; i++) Notify(KiraSignal.DayPassed);

        int basePop = EconomyR3Mode.Enabled ? 0 : InitialPopulation;
        int baseTrees = EconomyR3Mode.Enabled ? 0 : InitialTrees;
        int housesBuilt = Mathf.Max(0, population - basePop) / 5;
        for (int i = 0; i < housesBuilt; i++) Notify(KiraSignal.HousingBuilt);

        int housesLost = Mathf.Max(0, basePop - population) / 5;
        for (int i = 0; i < housesLost; i++) Notify(KiraSignal.HouseDemolished);

        int treesCut = Mathf.Max(0, baseTrees - treeCount);
        for (int i = 0; i < treesCut; i++) Notify(KiraSignal.TreeCut);

        if (money >= 800) Notify(KiraSignal.CashHoarded);
        LastSignal = KiraSignal.None;
        Changed?.Invoke();
    }

    private static void ClampAxes()
    {
        Warmth = Mathf.Clamp01(Warmth);
        Dread = Mathf.Clamp01(Dread);
        Resentment = Mathf.Clamp01(Resentment);
    }
}
