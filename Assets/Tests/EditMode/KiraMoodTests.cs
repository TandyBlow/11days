// KiraMoodTests.cs
using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

/// <summary>K2/K3 的数据层：三轴情绪、表情优先级、台词库覆盖与结局回收。</summary>
public class KiraMoodTests
{
    [SetUp]
    public void SetUp()
    {
        KiraMood.Reset();
        SuggestionTracker.Reset();
    }

    [Test]
    public void KiraMood_TreeCutRaisesDreadMoreThanHousing()
    {
        KiraMood.Reset();
        KiraMood.Notify(KiraSignal.HousingBuilt);
        float housingDread = KiraMood.Dread;
        float housingWarmth = KiraMood.Warmth;

        KiraMood.Reset();
        KiraMood.Notify(KiraSignal.TreeCut);
        Assert.Greater(KiraMood.Dread, housingDread, "砍树的恐惧应高于建房");
        Assert.Greater(KiraMood.Resentment, 0f, "砍树应留下怨恨");
        Assert.Greater(housingWarmth, 0f, "建房应留下温暖");
        Assert.AreEqual(KiraSignal.TreeCut, KiraMood.LastSignal);
    }

    [Test]
    public void WarningIgnoredRaisesResentment_HeededRaisesWarmth()
    {
        KiraMood.Reset();
        KiraMood.Notify(KiraSignal.WarningIgnored);
        Assert.Greater(KiraMood.Resentment, 0f, "没听劝应增加怨恨");
        Assert.AreEqual(1, KiraMood.IgnoredCount);

        KiraMood.Reset();
        KiraMood.Notify(KiraSignal.WarningHeeded);
        Assert.Greater(KiraMood.Warmth, 0f, "听劝应增加温暖");
        Assert.AreEqual(0f, KiraMood.Resentment, 0.0001f, "听劝不应增加怨恨");
        Assert.AreEqual(1, KiraMood.HeededCount);
    }

    [Test]
    public void ClampsAndExpressionPriority()
    {
        KiraMood.Reset();
        for (int i = 0; i < 40; i++) KiraMood.Notify(KiraSignal.WarningIgnored);
        Assert.That(KiraMood.Warmth, Is.InRange(0f, 1f));
        Assert.That(KiraMood.Dread, Is.InRange(0f, 1f));
        Assert.That(KiraMood.Resentment, Is.InRange(0f, 1f));
        Assert.AreEqual(KiraExpression.State.Cold, KiraMood.Expression, "高怨恨应压过其他轴");

        KiraMood.Reset();
        for (int i = 0; i < 7; i++) KiraMood.Notify(KiraSignal.TreeCut);
        Assert.AreEqual(KiraExpression.State.Worried, KiraMood.Expression, "高恐惧应为担忧");

        KiraMood.Reset();
        for (int i = 0; i < 13; i++) KiraMood.Notify(KiraSignal.WarningHeeded);
        Assert.AreEqual(KiraExpression.State.Warm, KiraMood.Expression, "高温暖应为温和");

        KiraMood.Reset();
        KiraMood.Notify(KiraSignal.HousingBuilt);
        Assert.AreEqual(KiraExpression.State.Soft, KiraMood.Expression, "低三轴应保持柔和");
    }

    [Test]
    public void RecalculateFromWorld_ResetsToNeutralWorld()
    {
        for (int i = 0; i < 20; i++) KiraMood.Notify(KiraSignal.TreeCut);
        Assert.Greater(KiraMood.Resentment, 0.5f);

        KiraMood.RecalculateFromWorld(1, 10, 4, 0, 0, 0);
        Assert.AreEqual(0f, KiraMood.Warmth, 0.0001f);
        Assert.AreEqual(0f, KiraMood.Dread, 0.0001f);
        Assert.AreEqual(0f, KiraMood.Resentment, 0.0001f);
        Assert.AreEqual(KiraSignal.None, KiraMood.LastSignal);
        Assert.AreEqual(KiraExpression.State.Soft, KiraMood.Expression);
    }

    [Test]
    public void KiraLineBank_CoversEveryEvent_WithValidText()
    {
        const string missingGlyphs = "「」→×±÷★✓";
        foreach (KiraLineEvent evt in Enum.GetValues(typeof(KiraLineEvent)))
        {
            if (evt == KiraLineEvent.None) continue;
            List<KiraLine> lines = KiraLineBank.GetLines(evt);
            Assert.GreaterOrEqual(lines.Count, 1, evt + " 没有台词");
            foreach (KiraLine line in lines)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(line.Text), evt + " 有空文本");
                Assert.LessOrEqual(line.Text.Length, 40, evt + " 文本超过 40 字");
                foreach (char c in missingGlyphs)
                    Assert.IsFalse(line.Text.Contains(c), evt + " 含缺字: " + c);
                Assert.Greater(line.Hold, 0f, evt + " 停留时间为 0");
                Assert.Greater(line.Weight, 0f, evt + " 权重为 0");
            }
        }
    }

    [Test]
    public void KiraLineBank_KeyBeatsAreOneShot()
    {
        KiraLineEvent[] keyBeats =
        {
            KiraLineEvent.DayFourHint, KiraLineEvent.DayEightDoubt, KiraLineEvent.FirstWave,
            KiraLineEvent.HalfMonsters, KiraLineEvent.HalfBuildings, KiraLineEvent.HeartSeen,
            KiraLineEvent.TrueEnd, KiraLineEvent.BadEnd, KiraLineEvent.GoodEnd
        };
        foreach (KiraLineEvent evt in keyBeats)
        {
            Assert.IsTrue(KiraLineBank.GetLines(evt).All(l => l.Once), evt + " 应全部是一次性");
        }
    }

    [Test]
    public void EndingRecap_ShowsHeededAndIgnoredCounts()
    {
        KiraMood.Notify(KiraSignal.WarningHeeded);
        KiraMood.Notify(KiraSignal.WarningHeeded);
        KiraMood.Notify(KiraSignal.WarningIgnored);

        var suggestion = ScriptableObject.CreateInstance<SuggestionData>();
        suggestion.suggestionText = "测试建议";
        SuggestionTracker.Record(suggestion);

        string line = SuggestionTracker.BuildEndingLine();
        StringAssert.Contains("顺着她的安排做了 2 次", line);
        StringAssert.Contains("没听 1 次", line);
        UnityEngine.Object.DestroyImmediate(suggestion);
    }

    [Test]
    public void SuggestionDatabase_RemovesDoubtAndFixesLowMoneyLine()
    {
        var database = Resources.Load<SuggestionDatabase>("SuggestionDatabase");
        Assert.IsNotNull(database);

        Assert.IsFalse(database.allSuggestions.Any(s => s != null && s.name == "Suggestion_Doubt_01"),
            "Suggestion_Doubt_01 仍在随机池里");
        Assert.IsFalse(database.allSuggestions.Any(s => s != null && s.name == "Suggestion_01"),
            "Suggestion_01 应改为 DayFourHint 一次性台词");

        SuggestionData lowMoney = database.allSuggestions.FirstOrDefault(s => s != null && s.name == "Suggestion_02 5");
        Assert.IsNotNull(lowMoney, "Suggestion_02 5 缺失");
        Assert.IsFalse(lowMoney.suggestionText.Contains("住宅"), "低现金仍在推荐建住宅");
        StringAssert.Contains("租", lowMoney.suggestionText);
    }
}
