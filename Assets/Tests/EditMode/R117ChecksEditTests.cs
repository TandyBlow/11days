using EconomyR3;
using NUnit.Framework;
using UnityEngine;

public class R117ChecksEditTests
{
    [Test]
    public void EnginePacingStatusAndDeniedActionsAreRecorded()
    {
        var e = new ER3Engine(EconomyR3Mode.RealMap, EconomyR3Mode.Config, playthrough: 1, init_fountain: true);
        e.NoteFailed();
        Assert.AreEqual(1, e.failed_actions, "failed_actions");
        Assert.AreEqual(1.0, J.Num(e.day_stats, "failed_actions"), "day_stats failed_actions");

        e.SetStatus("observing");
        e.Tick();
        e.Tick();
        e.Tick();
        Assert.AreEqual(3, e.observing_ticks, "observing_ticks");

        e.SetStatus("saving");
        e.Tick();
        Assert.AreEqual(1, e.saving_ticks, "saving_ticks");

        e.SetStatus("broke");
        e.Tick();
        Assert.Greater(e.wait_broke, 0.0, "wait_broke");

        e.MarkActed();
        Assert.AreEqual((double)e.t, e.acted_at, "acted_at");
        Assert.Greater(e.acted_at, -1e8, "acted_at written");
    }

    [Test]
    public void MarketEffectTextUsesRuleCapacity()
    {
        ER3BuildingDef def = EconomyR3Mode.Config.byId["market"];
        string text = EconomyR3Text.PublicEffect(def);
        StringAssert.Contains("库存上限+" + EconomyR3Mode.Config.rules.market_cap.ToString("0.##"), text);
        StringAssert.DoesNotContain("容量+0", text);
    }
}
