using System.Collections.Generic;
using MobileUIR5;
using NUnit.Framework;
using TMPro;
using UnityEngine;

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
    public void LabelFormat_MatchesExamplesAndEdgeCases()
    {
        Assert.AreEqual("00:16", R5LabelFormat.FormatClock(16.0));
        Assert.AreEqual("00:16", R5LabelFormat.FormatClock(15.9999));
        Assert.AreEqual("00:17", R5LabelFormat.FormatClock(16.01));
        Assert.AreEqual("01:06", R5LabelFormat.FormatClock(65.4));
        Assert.AreEqual("00:01", R5LabelFormat.FormatClock(0.2));
        Assert.AreEqual("00:00", R5LabelFormat.FormatClock(0.0));
        Assert.AreEqual("00:00", R5LabelFormat.FormatClock(-3.0));
        Assert.AreEqual("距离成熟 00:16", R5LabelFormat.RipeStatus(16.0));
        Assert.AreEqual("可收取 12 金币", R5LabelFormat.CollectStatus(12.0));
        Assert.AreEqual("可收取 12.5 金币", R5LabelFormat.CollectStatus(12.5));
        Assert.AreEqual("营业中 剩余 6/8", R5LabelFormat.ShopOpenStatus(6.0, 8.0));
    }

    [Test]
    public void LabelFormat_TinyRemainingNeverShowsZeroSellout()
    {
        Assert.AreEqual("6.4/8", R5LabelFormat.FormatRemaining(6.399, 8));
        // 余货仍大于 0，不得四舍五入成 0 提前售罄
        Assert.AreEqual("0.01/8", R5LabelFormat.FormatRemaining(0.004, 8));
        Assert.AreNotEqual("0/8", R5LabelFormat.FormatRemaining(0.004, 8));
        Assert.AreEqual("0/8", R5LabelFormat.FormatRemaining(0.0, 8));
    }

    [Test]
    public void FitLine_ShrinksOrEllipsizesLongNameKeepingFullText()
    {
        GameObject go = new GameObject("LabelFitTest", typeof(RectTransform));
        try
        {
            TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
            t.font = R5Fonts.Round;
            Assert.IsNotNull(t.font, "缺少标注字体");
            float fs, w, h;
            R5Detail.FitLine(t, "海滨渔屋", 28f, 15f, 200f, out fs, out w, out h);
            Assert.AreEqual(28f, fs, 0.01f, "短名不应缩字号");
            Assert.AreEqual("海滨渔屋", t.text);
            Assert.LessOrEqual(w, 200.5f);

            string longName = "海滨超长名字渔屋";
            R5Detail.FitLine(t, longName, 28f, 15f, 140f, out fs, out w, out h);
            Assert.Less(fs, 28f, "超宽名称应缩窄字号");
            Assert.GreaterOrEqual(fs, 15f - 0.01f, "字号不得低于下限");
            Assert.LessOrEqual(w, 140.6f, "缩窄后不应超出宽度");
            Assert.AreNotEqual(TextOverflowModes.Ellipsis, t.overflowMode, "缩窄可放下时不必省略");
            Assert.AreEqual(longName, t.text, "完整名称应保留可访问");

            string huge = new string('滨', 80);
            R5Detail.FitLine(t, huge, 28f, 15f, 60f, out fs, out w, out h);
            Assert.AreEqual(TextOverflowModes.Ellipsis, t.overflowMode, "达到字号下限后应省略显示");
            Assert.AreEqual(huge, t.text, "省略显示时仍保留完整名称");
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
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
