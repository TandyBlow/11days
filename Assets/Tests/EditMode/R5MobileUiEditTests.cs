using System.Collections.Generic;
using MobileUIR5;
using NUnit.Framework;

public class R5MobileUiEditTests
{
    [Test]
    public void Categories_HaveSixFixedTabs()
    {
        CollectionAssert.AreEqual(
            new[] { "residence", "commerce", "production", "public", "scenery", "road" },
            R5Data.Categories);
    }

    [Test]
    public void Fmt_MatchesCompactRules()
    {
        Assert.AreEqual("4", R5Fmt.Int(3.6));
        Assert.AreEqual("12", R5Fmt.Num(12.0));
        Assert.AreEqual("12.3", R5Fmt.Num(12.34));
        Assert.AreEqual("12.34", R5Fmt.Num2(12.34));
        Assert.AreEqual("12", R5Fmt.Num2(12.0));
    }

    [Test]
    public void ClockMap_DayNightBoundaries()
    {
        int h, m; bool night;
        R5Clock.Map(0f, 120f, 40f, out h, out m, out night);
        Assert.IsFalse(night);
        Assert.AreEqual(6, h);
        Assert.AreEqual(0, m);

        R5Clock.Map(40f, 120f, 40f, out h, out m, out night);
        Assert.IsFalse(night);
        Assert.AreEqual(12, h);
        Assert.AreEqual(0, m);

        R5Clock.Map(80f, 120f, 40f, out h, out m, out night);
        Assert.IsTrue(night);
        Assert.AreEqual(18, h);

        R5Clock.Map(120f, 120f, 40f, out h, out m, out night);
        Assert.AreEqual(6, h);
        Assert.AreEqual(0, m);
    }

    [Test]
    public void EndingStats_LegacyFallbackText()
    {
        string left, right;
        R5EndingStats.Fill(3, 12, 50, 8, 4, 2, 6, 10, 5, 8, out left, out right);
        StringAssert.Contains("第 3 日", left);
        StringAssert.Contains("建筑 6/8", left);
        StringAssert.Contains("居民 12", left);
        StringAssert.Contains("道路 4", left);
        StringAssert.Contains("农田 2", left);
        StringAssert.Contains("金币 50", left);
        StringAssert.Contains("累计收入 0", right);
        StringAssert.Contains("影子 5/10", right);
    }

    [Test]
    public void DayName_UsesEnglishDayLabel()
    {
        Assert.AreEqual("Day 1", R5Clock.DayName(1));
        Assert.AreEqual("Day 10", R5Clock.DayName(10));
        Assert.AreEqual("Day 11", R5Clock.DayName(11));
    }

    [Test]
    public void TimeControl_CyclesAndRestoresSpeedAroundSettings()
    {
        R5TimeControl.Reset();
        try
        {
            CollectionAssert.AreEqual(new[] { 0f, 1f, 2f }, R5MobileUI.SpeedValues);
            Assert.AreEqual(1, R5TimeControl.SpeedIndex);
            R5TimeControl.Cycle();
            Assert.AreEqual(2, R5TimeControl.SpeedIndex);
            R5TimeControl.Cycle();
            Assert.AreEqual(0, R5TimeControl.SpeedIndex);
            Assert.AreEqual(0f, R5TimeControl.Scale);
            R5TimeControl.OpenSettings();
            R5TimeControl.SetIndex(2);
            R5TimeControl.CloseSettings();
            Assert.AreEqual(0, R5TimeControl.SpeedIndex);
            Assert.AreEqual(0f, R5TimeControl.Scale);
            R5TimeControl.SetIndex(2);
            R5TimeControl.OpenSettings();
            R5TimeControl.SetIndex(0);
            R5TimeControl.CloseSettings();
            Assert.AreEqual(2, R5TimeControl.SpeedIndex);
            Assert.AreEqual(2f, R5TimeControl.Scale);
        }
        finally
        {
            R5TimeControl.Reset();
        }
    }
}
