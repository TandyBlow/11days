// KiraLineBank.cs
using System.Collections.Generic;
using UnityEngine;

public enum KiraLineEvent
{
    None = 0,
    DayFourHint,
    HousingBoom,
    HouseDemolished,
    TreeCut,
    DefenseBuilt,
    CashHoard,
    WarningIgnored,
    WarningHeeded,
    MisleadingTrusted,
    DayEightDoubt,
    FirstWave,
    HalfMonsters,
    HalfBuildings,
    HeartSeen,
    TrueEnd,
    BadEnd,
    GoodEnd
}

public class KiraLine
{
    public KiraLineEvent Evt;
    public KiraExpression.State Expression;
    public string Text;
    public int MinDay = 1;
    public int MaxDay = 10;
    public bool Once;
    public float Weight = 1f;
    public float Hold = 3.6f;
}

/// <summary>琪拉的行为台词与关键节拍；静态数据，不走 ScriptableObject 资产。</summary>
public static class KiraLineBank
{
    private static KiraLine L(KiraLineEvent evt, KiraExpression.State expression, string text,
        int minDay = 1, int maxDay = 10, bool once = false, float weight = 1f, float hold = 3.6f)
    {
        return new KiraLine
        {
            Evt = evt,
            Expression = expression,
            Text = text,
            MinDay = minDay,
            MaxDay = maxDay,
            Once = once,
            Weight = weight,
            Hold = hold
        };
    }

    public static readonly KiraLine[] Lines =
    {
        L(KiraLineEvent.DayFourHint, KiraExpression.State.Worried, "第四天了。岛外的消息，我劝你别听。", 4, 4, true, 2f),
        L(KiraLineEvent.DayFourHint, KiraExpression.State.Worried, "风里有别人说话的声音。你听见了吗？", 4, 4, true, 1f),

        L(KiraLineEvent.HousingBoom, KiraExpression.State.Warm, "又多了几盏灯。热闹一点，也很好。", once: true),
        L(KiraLineEvent.HousingBoom, KiraExpression.State.Warm, "住得舒服，人才会留下来。", once: true),

        L(KiraLineEvent.HouseDemolished, KiraExpression.State.Grieving, "你把家拆了。……她们会去哪儿？"),
        L(KiraLineEvent.HouseDemolished, KiraExpression.State.Grieving, "这里本来住着人的。"),

        L(KiraLineEvent.TreeCut, KiraExpression.State.Worried, "树倒了。你听见它叫了吗？"),
        L(KiraLineEvent.TreeCut, KiraExpression.State.Worried, "别去看那些树。现在也不用看了。"),

        L(KiraLineEvent.DefenseBuilt, KiraExpression.State.Worried, "这些东西，最后真的能保护我们吗？"),
        L(KiraLineEvent.DefenseBuilt, KiraExpression.State.Worried, "你开始准备武器了。我该安心吗？"),

        L(KiraLineEvent.CashHoard, KiraExpression.State.Cold, "钱堆着不会发芽。你在等什么？"),
        L(KiraLineEvent.CashHoard, KiraExpression.State.Cold, "你留着这么多钱，是想离开吗？"),

        L(KiraLineEvent.WarningIgnored, KiraExpression.State.Cold, "你没有听我的。……也好。"),
        L(KiraLineEvent.WarningIgnored, KiraExpression.State.Cold, "我说的方向，你从来不信。"),

        L(KiraLineEvent.WarningHeeded, KiraExpression.State.Relieved, "你听我的。谢谢你。"),
        L(KiraLineEvent.WarningHeeded, KiraExpression.State.Concealing, "按我说的做，就对了。对吧？"),

        L(KiraLineEvent.MisleadingTrusted, KiraExpression.State.Concealing, "你照我说的做了。真乖。"),
        L(KiraLineEvent.MisleadingTrusted, KiraExpression.State.Concealing, "相信我，总是没错的。……对吧？"),

        L(KiraLineEvent.DayEightDoubt, KiraExpression.State.Worried, "如果有一天我变了，你会认出来吗？", 8, 8, true, 2f),
        L(KiraLineEvent.DayEightDoubt, KiraExpression.State.Worried, "第八天了。你还记得我原来的样子吗？", 8, 8, true),

        L(KiraLineEvent.FirstWave, KiraExpression.State.Hollow, "看，它们从你盖的房子里出来。", 10, 10, true, 2f, 4f),
        L(KiraLineEvent.FirstWave, KiraExpression.State.Hollow, "第一波。都是从你家里走出来的。", 10, 10, true),

        L(KiraLineEvent.HalfMonsters, KiraExpression.State.Cold, "为什么……你还要相信我呢？", 10, 10, true, 1f, 3.2f),
        L(KiraLineEvent.HalfBuildings, KiraExpression.State.Grieving, "这次，也一样。", 10, 10, true, 1f, 3f),
        L(KiraLineEvent.HeartSeen, KiraExpression.State.Worried, "那个东西……你从哪里找来的？", 10, 10, true, 1f, 3.6f),

        L(KiraLineEvent.TrueEnd, KiraExpression.State.Tearful, "谢谢你，记得我。", 10, 10, true, 1f, 4f),
        L(KiraLineEvent.BadEnd, KiraExpression.State.TurnedAway, "下一次，别再相信我。", 10, 10, true, 1f, 4f),
        L(KiraLineEvent.GoodEnd, KiraExpression.State.Relieved, "这次，你活下来了。", 10, 10, true, 1f, 4f)
    };

    public static List<KiraLine> GetLines(KiraLineEvent evt)
    {
        var result = new List<KiraLine>();
        foreach (KiraLine line in Lines)
        {
            if (line.Evt == evt) result.Add(line);
        }
        return result;
    }

    public static KiraLine Pick(KiraLineEvent evt, int day, ICollection<KiraLineEvent> played = null)
    {
        var candidates = new List<KiraLine>();
        float totalWeight = 0f;
        foreach (KiraLine line in Lines)
        {
            if (line.Evt != evt) continue;
            if (day < line.MinDay || day > line.MaxDay) continue;
            if (line.Once && played != null && played.Contains(evt)) continue;
            candidates.Add(line);
            totalWeight += Mathf.Max(0.01f, line.Weight);
        }
        if (candidates.Count == 0) return null;

        float roll = Random.value * totalWeight;
        foreach (KiraLine line in candidates)
        {
            roll -= Mathf.Max(0.01f, line.Weight);
            if (roll <= 0f) return line;
        }
        return candidates[candidates.Count - 1];
    }

    /// <summary>F7 反转台词：怨恨 > 0.6，或被骗够 5 次，否则用第一波原句。</summary>
    public static string ReversalText(float resentment, int misleadingCount)
    {
        if (resentment > KiraMood.ExpressionThreshold) return "你防着我……";
        if (misleadingCount >= 5) return "你听了我这么多话……";
        List<KiraLine> firstWave = GetLines(KiraLineEvent.FirstWave);
        return firstWave.Count > 0 ? firstWave[0].Text : "看，它们从你盖的房子里出来。";
    }
}
