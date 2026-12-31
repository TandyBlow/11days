using System;
using System.Collections.Generic;
using EconomyR3;
using NUnit.Framework;

// R12.4: 等级/任务解锁、三类掉落、装饰邻域加成、独立经营与售罄结算、迁移与日结守恒。
public class R124EngineEditTests
{
    static ER3Engine Flat(bool manual = true, int day = 1, bool unlock = false, int playthrough = 1)
    {
        int w = 96, h = 96;
        var cells = new byte[w * h];
        var map = new ER3Map("flat_test", 0, w, h, cells, 27, 52);
        var e = new ER3Engine(map, EconomyR3Mode.Config, playthrough: playthrough, init_fountain: true);
        e.manual = manual;
        e.day = day;
        e.funds = 500000;
        e.day_stats["start_funds"] = e.funds;
        if (unlock) R124TestSupport.UnlockAll(e);
        e.EnsureComputed();
        return e;
    }

    static void RoadRow(ER3Engine e, int x0 = 41, int x1 = 63, int y = 56)
    {
        for (int x = x0; x <= x1; x += 2) Assert.IsNotNull(e.Place("road", x, y, quiet: true), "road " + x);
        e.EnsureComputed();
    }

    static ER3Drop DropOf(ER3Engine e, string res, int srcUid = -1)
    {
        return e.pending_drops.Find(d => d.res == res && (srcUid < 0 || d.srcUid == srcUid));
    }

    static ER3Drop Credit(ER3Engine e, ER3Drop d)
    {
        Assert.IsNotNull(d);
        Assert.IsNotNull(e.ClaimDrop(d.id), "claim " + d.id);
        var c = e.CreditDrop(d.id);
        Assert.IsNotNull(c, "credit " + d.id);
        return c;
    }

    // ---------- #15 progression config & levels ----------

    [Test]
    public void Progression_Config_LevelsQuestsUnlocks_ValidAndAffordable()
    {
        var cfg = EconomyR3Mode.Config;
        Assert.IsNotNull(cfg.prog, "progression config attached");
        CollectionAssert.IsEmpty(cfg.Validate(), "validate");
        CollectionAssert.AreEqual(new double[] { 0, 10, 25, 45, 70, 100 }, cfg.prog.levels);
        Assert.AreEqual(5.0, cfg.prog.xp_build_complete);
        Assert.AreEqual(5.0, cfg.prog.xp_farm_harvest);
        Assert.AreEqual(6, cfg.prog.quests.Count);
        var e = Flat();
        foreach (var d in cfg.buildings) if (!d.gift) Assert.IsNotNull(cfg.prog.UnlockFor(d.id), "unlock missing " + d.id);
        foreach (var d in cfg.decorations) if (!d.gift) Assert.IsNotNull(cfg.prog.UnlockFor(d.id), "decor unlock missing " + d.id);
        Assert.AreEqual(1, cfg.prog.UnlockFor("road").level);
        Assert.AreEqual(0, cfg.prog.UnlockFor("road").quests.Count, "base loop needs no quest");
        Assert.AreEqual(0, cfg.prog.UnlockFor("farm").quests.Count);
        Assert.AreEqual(0, cfg.prog.UnlockFor("stall").quests.Count);
        Assert.AreEqual(0, cfg.prog.UnlockFor("harbor_hut").quests.Count);
        double baseCost = cfg.byId["road"].cost + cfg.byId["farm"].cost + cfg.byId["stall"].cost + cfg.byId["harbor_hut"].cost;
        Assert.LessOrEqual(baseCost, cfg.rules.initial_funds, "base loop affordable from start");
        // deps acyclic: every quest only reads monotonic counters; every unlock references known quests
        var qids = new HashSet<string>();
        foreach (var q in cfg.prog.quests) qids.Add(q.id);
        foreach (var kv in cfg.prog.unlocks) foreach (var q in kv.Value.quests) Assert.IsTrue(qids.Contains(q), kv.Key + " -> " + q);
        // level thresholds cumulative & max level keeps value
        Assert.AreEqual(1, e.LevelForXp(0)); Assert.AreEqual(1, e.LevelForXp(9.9));
        Assert.AreEqual(2, e.LevelForXp(10)); Assert.AreEqual(2, e.LevelForXp(24.9));
        Assert.AreEqual(3, e.LevelForXp(25)); Assert.AreEqual(4, e.LevelForXp(45));
        Assert.AreEqual(5, e.LevelForXp(70)); Assert.AreEqual(6, e.LevelForXp(100));
        Assert.AreEqual(6, e.LevelForXp(999), "max level keeps cumulative xp");
        e.xp = 130;
        Assert.AreEqual(6, e.Level);
        Assert.AreEqual(100, e.XpForLevel(6));
    }

    [Test]
    public void Unlock_DayDoesNotOpen_SameDayWhenBothMet_LockReasonShowsGap()
    {
        var e = Flat(day: 9);
        Assert.IsTrue(e.Unlocked("road") && e.Unlocked("farm") && e.Unlocked("stall") && e.Unlocked("harbor_hut"));
        Assert.IsFalse(e.Unlocked("orchard"), "day 9 alone must not unlock new content");
        Assert.IsFalse(e.Unlocked("bakery") && e.Unlocked("well") && e.Unlocked("ranch") && e.Unlocked("villa"));
        Assert.IsNull(e.Place("orchard", 10, 10, active: true), "place denied without unlock");
        var pv = e.PreviewPlace("bakery", 10, 10);
        Assert.IsFalse(J.Bool(pv, "ok"));
        StringAssert.StartsWith("未解锁", J.Str(pv, "deny_reason"));
        StringAssert.Contains("Lv2", J.Str(pv, "deny_reason"));
        StringAssert.Contains("开张", J.Str(pv, "deny_reason"));
        Assert.AreEqual("尚未解锁", e.LockReason(e.Def("heart_of_sea")), "hidden content does not leak name");
        Assert.IsFalse(e.LockReason(e.Def("orchard")).Contains("海洋之心"));

        RoadRow(e);
        // 任务达标但经验在地面：安家完成，经验未领
        var hut = e.Place("harbor_hut", 45, 58, active: true);
        Assert.IsNotNull(hut);
        e.EnsureComputed();
        Assert.IsTrue(e.QuestDone("settle"), "quest completes on connected residence");
        Assert.AreEqual(1, e.ConnectedResidences(), "one connected residence");
        Assert.AreEqual(0.0, e.xp, "quest itself gives no xp");
        Assert.IsTrue(e.Unlocked("garden_cabin"), "Lv1 + 安家 opens same day");
        var xpDrop = DropOf(e, "xp", hut.uid);
        Assert.IsNotNull(xpDrop, "build completion xp is a drop on the ground");
        Assert.IsFalse(e.Unlocked("orchard"), "reclaim quest not done yet");
        Credit(e, xpDrop);
        Assert.AreEqual(5.0, e.xp, "xp only after claim+credit");
        Assert.AreEqual(1, e.Level);
        // 等级够但任务未完成：再建一栋 → Lv2
        var hut2 = e.Place("harbor_hut", 51, 58, active: true);
        Credit(e, DropOf(e, "xp", hut2.uid));
        Assert.AreEqual(10.0, e.xp);
        Assert.AreEqual(2, e.Level);
        Assert.IsFalse(e.Unlocked("bakery"), "Lv2 but 开张 not done");
        StringAssert.Contains("开张", e.LockReason(e.Def("bakery")));
        StringAssert.Contains("售罄领款 0/1", e.LockReason(e.Def("bakery")));
        // 收获 → 开垦完成，当场开放果园
        var farm = e.Place("farm", 10, 60, active: true);
        Assert.IsNotNull(farm);
        Assert.IsTrue((bool)e.Plant(farm.uid, "carrot")["ok"]);
        e.Run(16);
        Assert.IsTrue((bool)e.Harvest(farm.uid)["ok"]);
        e.EnsureComputed();
        Assert.IsTrue(e.QuestDone("reclaim"));
        Assert.IsTrue(e.Unlocked("orchard"), "Lv2 + 开垦 opens same day without waiting for next day");
        Assert.IsFalse(e.Unlocked("well"), "well still needs Lv3 + 街坊");
        // 永久记账：拆除全部住宅后任务不撤销
        e.Demolish(hut.uid);
        e.Demolish(hut2.uid);
        e.EnsureComputed();
        Assert.AreEqual(0, e.ConnectedResidences());
        Assert.IsTrue(e.QuestDone("settle") && e.Unlocked("garden_cabin"), "quest progress is permanent");
        Assert.IsTrue(e.QuestDone("reclaim"));
    }

    [Test]
    public void Unlock_QuestChains_OpenGroupsAtLevelAndQuest()
    {
        var e = Flat(unlock: false);
        e.xp = 25; // Lv3
        RoadRow(e);
        Assert.IsFalse(e.Unlocked("well"), "needs quest 街坊");
        e.quests_done.Add("neighbors");
        Assert.IsTrue(e.Unlocked("well") && e.Unlocked("clinic") && e.Unlocked("market") && e.Unlocked("stone_house") && e.Unlocked("stilt_house"));
        Assert.IsFalse(e.Unlocked("grocery"), "needs Lv4 + 集市");

        e.xp = 45; // Lv4
        e.quests_done.Add("market");
        Assert.IsTrue(e.Unlocked("grocery") && e.Unlocked("fish_shop") && e.Unlocked("flower_shop") && e.Unlocked("fishery") && e.Unlocked("ranch"));
        Assert.IsFalse(e.Unlocked("cafe"), "needs Lv5 + 繁荣");

        e.xp = 70; // Lv5
        e.quests_done.Add("prosperity");
        Assert.IsTrue(e.Unlocked("courtyard_house") && e.Unlocked("row_house") && e.Unlocked("cafe") && e.Unlocked("pottery_shop") && e.Unlocked("clock_tower"));
        Assert.IsFalse(e.Unlocked("villa"), "Lv6 group still locked at Lv5");
        e.xp = 100; // Lv6
        Assert.IsTrue(e.Unlocked("villa") && e.Unlocked("apartment") && e.Unlocked("coastal_restaurant") && e.Unlocked("lookout"));
        Assert.IsFalse(e.Unlocked("heart_of_sea"), "ng_only stays hidden in playthrough 1");

        var ng = Flat(playthrough: 2);
        ng.xp = 100;
        Assert.IsFalse(ng.Unlocked("heart_of_sea"), "ng still needs quest 繁荣");
        ng.quests_done.Add("prosperity");
        Assert.IsTrue(ng.Unlocked("heart_of_sea"));

        // 真实计数器：2 栋通路住宅 + 2 次收租 → 街坊
        var e2 = Flat(unlock: true);
        RoadRow(e2);
        var a = e2.Place("harbor_hut", 45, 58, active: true);
        var b = e2.Place("harbor_hut", 51, 58, active: true);
        e2.EnsureComputed();
        Assert.IsTrue(e2.QuestDone("settle"));
        Assert.IsFalse(e2.QuestDone("neighbors"), "needs 2 rent collects");
        e2.Run(15);
        Assert.IsTrue((bool)e2.Collect(a.uid)["ok"]);
        Assert.AreEqual(1, e2.rent_collects);
        e2.Run(15);
        Assert.IsFalse(e2.QuestDone("neighbors"), "one rent collect is not enough");
        Assert.IsTrue((bool)e2.Collect(a.uid)["ok"]);
        Assert.IsTrue(e2.QuestDone("neighbors"), "street quest follows real counters");
        Assert.AreEqual(2, e2.rent_collects);
    }

    // ---------- #16 drops ----------

    [Test]
    public void Drops_HarvestTwoResources_ClaimOrderAndOnceOnly()
    {
        var e = Flat();
        RoadRow(e);
        var farm = e.Place("farm", 10, 60, active: true);
        Assert.IsNotNull(farm);
        Credit(e, DropOf(e, "xp", farm.uid)); // 建成经验先领
        double xp0 = e.xp, stock0 = e.stock, funds0 = e.funds;
        Assert.IsTrue((bool)e.Plant(farm.uid, "carrot")["ok"]);
        e.Run(16);
        int before = e.pending_drops.Count;
        var res = e.Harvest(farm.uid);
        Assert.IsTrue((bool)res["ok"]);
        Assert.AreEqual(stock0, e.stock, 1e-9, "harvest does not add stock immediately");
        Assert.AreEqual(xp0, e.xp, 1e-9, "harvest does not add xp immediately");
        Assert.AreEqual(before + 2, e.pending_drops.Count, "goods + xp drops");
        var gd = DropOf(e, "goods", farm.uid);
        var xd = DropOf(e, "xp", farm.uid);
        Assert.IsNotNull(gd); Assert.IsNotNull(xd);
        Assert.AreNotEqual(gd.id, xd.id);
        Assert.AreEqual(2.0, gd.amount, 1e-9);
        Assert.AreEqual(5.0, xd.amount, 1e-9);
        Assert.AreEqual("harvest", gd.src); Assert.AreEqual("harvest", xd.src);
        Assert.AreEqual("reclaim", gd.quest);
        Assert.AreEqual(e.day, gd.day); Assert.AreEqual(e.t, gd.t);
        // 未点击不可入账
        Assert.IsNull(e.CreditDrop(gd.id), "credit before claim rejected");
        Assert.IsNull(e.CreditDrop(xd.id));
        // 先货物
        Assert.IsNotNull(e.ClaimDrop(gd.id));
        Assert.IsNull(e.ClaimDrop(gd.id), "repeat click ignored");
        Assert.IsNull(e.CreditDrop(xd.id), "other drop still unclaimed");
        Assert.AreEqual(stock0, e.stock, 1e-9, "flying does not add yet");
        Assert.IsNotNull(e.CreditDrop(gd.id));
        Assert.AreEqual(stock0 + 2.0, e.stock, 1e-9, "goods credited once");
        Assert.AreEqual(xp0, e.xp, 1e-9, "goods claim does not grant xp");
        Assert.IsNull(e.CreditDrop(gd.id), "second credit ignored");
        Assert.AreEqual(stock0 + 2.0, e.stock, 1e-9);
        // 再经验
        Assert.IsNotNull(e.ClaimDrop(xd.id));
        Assert.IsNotNull(e.CreditDrop(xd.id));
        Assert.AreEqual(xp0 + 5.0, e.xp, 1e-9, "xp credited once");
        Assert.AreEqual(stock0 + 2.0, e.stock, 1e-9, "xp claim does not add goods");
        Assert.AreEqual(funds0, e.funds, 1e-9, "drops never touch funds");
        Assert.IsNull(e.CreditDrop(xd.id), "repeat xp credit ignored");
    }

    [Test]
    public void Drops_ResidenceCollect_NoInstantCash_RepeatedClickSafe()
    {
        var e = Flat();
        RoadRow(e);
        var hut = e.Place("harbor_hut", 47, 58, active: true);
        Credit(e, DropOf(e, "xp", hut.uid));
        Assert.IsFalse((bool)e.Collect(hut.uid)["ok"], "nothing ready at start");
        e.Run(15);
        Assert.IsTrue(hut.income_ready);
        double amt = hut.pending_income;
        double funds0 = e.funds;
        var res = e.Collect(hut.uid);
        Assert.IsTrue((bool)res["ok"]);
        Assert.AreEqual(funds0, e.funds, 1e-9, "collect creates drop, funds unchanged");
        var fd = DropOf(e, "funds", hut.uid);
        Assert.IsNotNull(fd);
        Assert.AreEqual(amt, fd.amount, 1e-9);
        Assert.AreEqual("funds", fd.res);
        Assert.AreEqual("residence", fd.src);
        Assert.AreEqual("neighbors", fd.quest);
        Assert.AreEqual(hut.x, fd.x); Assert.AreEqual(hut.y, fd.y);
        Assert.IsFalse((bool)e.Collect(hut.uid)["ok"], "second collect rejected");
        Assert.AreEqual(1, e.rent_collects, "rent counter increments once");
        Credit(e, fd);
        Assert.AreEqual(funds0 + amt, e.funds, 1e-9);
        Assert.AreEqual(0, e.PendingDropCount, "all drops credited");
    }

    [Test]
    public void Drops_DayEnd_StabilizeClicked_KeepUnclaimed_SaveReloadOnce()
    {
        var e = Flat();
        RoadRow(e);
        var farm = e.Place("farm", 10, 60, active: true);
        Credit(e, DropOf(e, "xp", farm.uid));
        Assert.IsTrue((bool)e.Plant(farm.uid, "wheat")["ok"]);
        e.Run(31);
        Assert.IsTrue((bool)e.Harvest(farm.uid)["ok"]);
        var gd = DropOf(e, "goods", farm.uid);
        var xd = DropOf(e, "xp", farm.uid);
        Assert.IsNotNull(gd); Assert.IsNotNull(xd);
        // 点击一半（飞行中）后日结：飞行中的先入账，未点保留
        int gid = gd.id, xid = xd.id;
        double stock0 = e.stock, xp0 = e.xp;
        Assert.IsNotNull(e.ClaimDrop(gid));
        e.StabilizeDropsBeforeDayEnd();
        Assert.AreEqual(stock0 + 6.0, e.stock, 1e-9, "clicked transaction settled at day end");
        Assert.IsNull(e.FindDrop(gid));
        var kept = e.FindDrop(xid);
        Assert.IsNotNull(kept, "unclaimed drop kept");
        Assert.AreEqual(xid, kept.id); Assert.AreEqual(5.0, kept.amount); Assert.AreEqual(0, kept.state);
        Assert.AreEqual(farm.x, kept.x); Assert.AreEqual(farm.y, kept.y);
        Assert.AreEqual("reclaim", kept.quest);
        // 运行到日结，守恒通过且未领跨日
        e.Run(89);
        Assert.AreEqual(2, e.day);
        Assert.IsNotNull(e.FindDrop(xid), "unclaimed survives day boundary");
        Assert.AreEqual(xp0, e.xp, 1e-9);
        Assert.AreEqual(0.0, J.Num(e.daily[0], "pending_funds"), 1e-9, "no pending cash");
        Assert.AreEqual(0.0, J.Num(e.daily[0], "pending_goods"), 1e-9, "goods was credited before settlement");
        Assert.AreEqual(1, J.Int(e.daily[0], "pending_drops"), "one unclaimed drop carried over");
        // 次日仍可领且只入账一次
        Assert.IsNotNull(e.ClaimDrop(xid));
        Assert.IsNotNull(e.CreditDrop(xid));
        Assert.AreEqual(xp0 + 5.0, e.xp, 1e-9);
        Assert.IsNull(e.CreditDrop(xid));
        // 拆除来源不丢掉落
        var farm2 = e.Place("farm", 14, 60, active: true);
        Assert.IsTrue((bool)e.Plant(farm2.uid, "carrot")["ok"]);
        e.Run(16);
        Assert.IsTrue((bool)e.Harvest(farm2.uid)["ok"]);
        var gd2 = DropOf(e, "goods", farm2.uid);
        e.Demolish(farm2.uid);
        var afterDemo = e.FindDrop(gd2.id);
        Assert.IsNotNull(afterDemo, "demolished source keeps drop");
        Credit(e, afterDemo);
        // 存档往返：已点击的飞行掉落读档后回到待领，不重复入账
        var farm3 = e.Place("farm", 18, 66, active: true);
        Assert.IsNotNull(farm3, "farm3 placed");
        Credit(e, DropOf(e, "xp", farm3.uid));
        Assert.IsTrue((bool)e.Plant(farm3.uid, "carrot")["ok"]);
        e.Run(16);
        Assert.IsTrue((bool)e.Harvest(farm3.uid)["ok"]);
        var gd3 = DropOf(e, "goods", farm3.uid);
        int gid3 = gd3.id;
        double stockBefore = e.stock;
        Assert.IsNotNull(e.ClaimDrop(gid3));
        var st = e.ExportState();
        var r = ER3Engine.FromState(st, EconomyR3Mode.Config, e.map);
        var rd = r.FindDrop(gid3);
        Assert.IsNotNull(rd);
        Assert.AreEqual(0, rd.state, "reloaded in-flight drop is claimable again");
        Assert.AreEqual(stockBefore, r.stock, 1e-9, "reload does not credit again");
        Assert.IsNotNull(r.ClaimDrop(gid3));
        Assert.IsNotNull(r.CreditDrop(gid3));
        Assert.AreEqual(stockBefore + 2.0, r.stock, 1e-9);
        Assert.IsNull(r.CreditDrop(gid3));
    }

    [Test]
    public void Drops_DayEnd_UnclaimedFundsConservedAcrossDays()
    {
        var e = Flat();
        RoadRow(e);
        var hut = e.Place("harbor_hut", 47, 58, active: true);
        Credit(e, DropOf(e, "xp", hut.uid));
        e.Run(15);
        double amt = hut.pending_income;
        Assert.IsTrue((bool)e.Collect(hut.uid)["ok"]);
        double funds0 = e.funds;
        Assert.AreEqual(funds0, e.funds, 1e-9);
        e.Run(105); // 跨日，掉落未领
        Assert.AreEqual(2, e.day);
        Assert.AreEqual(funds0, e.funds, 1e-9, "no auto credit");
        Assert.AreEqual(amt, e.PendingAmount("funds"), 1e-9);
        Assert.AreEqual(amt, J.Num(e.daily[0], "pending_funds"), 1e-6);
        var fd = DropOf(e, "funds", hut.uid);
        Assert.IsNotNull(fd);
        Credit(e, fd);
        Assert.AreEqual(funds0 + amt, e.funds, 1e-9, "claimable next day");
    }

    [Test]
    public void Drops_Harvest_ReservesPendingRoomAndLeavesSourceOverflow()
    {
        var e = Flat();
        RoadRow(e);
        var farm = e.Place("farm", 10, 60, active: true);
        Assert.IsNotNull(farm);
        e.EnsureComputed();
        double cap = e.cap;
        e.stock = cap - 4.0; // wheat yield 6
        Assert.IsTrue((bool)e.Plant(farm.uid, "wheat")["ok"]);
        e.Run(31);
        Assert.IsFalse((bool)e.Harvest(farm.uid)["ok"], "no room for yield incl pending");
        // 预留待领：余量 6 时收货成功，待领未领期间不能再收
        e.stock = cap - 6.0;
        Assert.IsTrue((bool)e.Harvest(farm.uid)["ok"]);
        Assert.AreEqual(cap - 6.0, e.stock, 1e-9, "pending goods not in stock");
        Assert.AreEqual(6.0, e.PendingAmount("goods"), 1e-9);
        Assert.IsTrue((bool)e.Plant(farm.uid, "wheat")["ok"]);
        e.Run(31);
        Assert.IsFalse((bool)e.Harvest(farm.uid)["ok"], "pending goods reserve cap room");
        var gd = DropOf(e, "goods", farm.uid);
        Credit(e, gd);
        Assert.AreEqual(cap, e.stock, 1e-9);
        Assert.IsFalse((bool)e.Harvest(farm.uid)["ok"], "still at cap after credit");
        e.stock = cap - 20.0;
        Credit(e, DropOf(e, "xp", farm.uid));
        Assert.IsTrue((bool)e.Harvest(farm.uid)["ok"]);
    }

    // ---------- #17 decoration bonus ----------

    [Test]
    public void Decor_Residence_Distance1To2_Cap3_MultiCellOnce_Distance3No()
    {
        var e = Flat(unlock: true);
        RoadRow(e);
        var hut = e.Place("harbor_hut", 45, 58, active: true);
        Assert.IsNotNull(hut);
        e.EnsureComputed();
        double income0 = hut.b.income_ps;
        double baseMult = hut.b.mult;
        Assert.IsFalse(hut.b.breakdown.ContainsKey("decor_pct"), "no decor no term");
        // 距离 3 无效
        var far = e.Place("r61_fence_white", 51, 58, active: true);
        Assert.IsNotNull(far);
        e.EnsureComputed();
        Assert.AreEqual(baseMult, hut.b.mult, 1e-9, "distance 3 gives nothing");
        double noTermPct = -1;
        foreach (var o in J.Arr(e.ExplainBuilding(hut.uid), "terms"))
        {
            var t = J.Obj(o);
            if (J.Str(t, "key") == "decor") noTermPct = J.Num(t, "pct");
        }
        Assert.AreEqual(0.0, noTermPct, 1e-12, "decor term present with 0 pct");
        // 距离 1：+1%
        var d1 = e.Place("r61_fence_white", 45, 62, active: true);
        Assert.IsNotNull(d1);
        e.EnsureComputed();
        Assert.AreEqual(baseMult + 0.01, hut.b.mult, 1e-9, "one adjacent decor +1%");
        Assert.AreEqual(hut.d.income / 60.0 * (baseMult + 0.01), hut.b.income_ps, 1e-12, "fractional precision kept");
        Assert.AreEqual(0.01, hut.b.breakdown["decor_pct"], 1e-12);
        // 距离 2：+1%
        var d2 = e.Place("r61_fence_white", 49, 62, active: true); // dx=1 dy=1 → 2
        e.EnsureComputed();
        Assert.AreEqual(baseMult + 0.02, hut.b.mult, 1e-9, "two decor (dist 1 and 2) +2%");
        // 第三件（多格装饰）只计一次：3x2 koi pool 与住宅 x 重叠，dy=1 → 距离 1
        var koi = e.Place("r61_koi_pool", 46, 62, active: true);
        Assert.IsNotNull(koi);
        Assert.GreaterOrEqual(koi.w * koi.h, 6);
        e.EnsureComputed();
        Assert.AreEqual(baseMult + 0.03, hut.b.mult, 1e-9, "multi-cell decor counts once; 3 pieces reach +3%");
        Assert.AreEqual(0.03, hut.b.breakdown["decor_pct"], 1e-12);
        // 第四、五件不再增加
        e.Place("r61_fence_white", 50, 58, active: true); // dist 2
        e.Place("r61_fence_white", 45, 63, active: true);
        e.EnsureComputed();
        Assert.AreEqual(baseMult + 0.03, hut.b.mult, 1e-9, "cap +3%");
        // 详情提示与来源
        var ex = e.ExplainBuilding(hut.uid);
        bool decorTerm = false;
        foreach (var o in J.Arr(ex, "terms"))
        {
            var t = J.Obj(o);
            if (J.Str(t, "key") == "decor")
            {
                decorTerm = true;
                Assert.AreEqual(0.03, J.Num(t, "pct"), 1e-12);
                var su = t["source_uids"];
                int srcCount = su is List<int> li ? li.Count : J.Arr(su).Count;
                Assert.AreEqual(3, srcCount, "three counted decorations");
            }
        }
        Assert.IsTrue(decorTerm, "detail has decor term");
        Assert.IsTrue(J.Str(ex, "decor_note").Contains("+1%"), "light hint present");
        // 非 r61 装饰不计入邻域加成
        var bench = e.Place("bench", 45, 64, active: true);
        Assert.IsNotNull(bench);
        e.EnsureComputed();
        Assert.AreEqual(0.03, hut.b.breakdown["decor_pct"], 1e-12, "non-decor scenery adds no decor bonus");
        Assert.AreEqual(3, hut.sources.FindAll(s => s.key == "decor_bonus").Count, "only three r61 decor counted");
    }

    [Test]
    public void Decor_ShopPrice_UpdateOnBuildMoveDemolishLoad_NoFarmTimeEffect()
    {
        var e = Flat(unlock: true);
        RoadRow(e);
        var stall = e.Place("stall", 43, 54, active: true);
        Assert.IsNotNull(stall);
        var farm = e.Place("farm", 10, 60, active: true);
        Assert.IsNotNull(farm);
        Assert.IsTrue((bool)e.Plant(farm.uid, "wheat")["ok"]);
        e.EnsureComputed();
        double price0 = stall.b.price;
        double cyc0 = farm.b.cycle;
        double ripe0 = farm.ripe_at;
        // 施工中装饰不生效
        var fence = e.Place("r61_fence_white", 45, 54);
        Assert.IsNotNull(fence);
        Assert.AreEqual(0, fence.state);
        e.EnsureComputed();
        Assert.AreEqual(price0, stall.b.price, 1e-9, "unbuilt decor gives nothing");
        e.Run(6);
        Assert.AreEqual(1, fence.state, "decor built");
        e.EnsureComputed();
        Assert.AreEqual(price0 * 1.01, stall.b.price, 1e-9, "built decor +1% shop price");
        Assert.AreEqual(0.01, stall.b.breakdown["decor_pct"], 1e-12);
        Assert.AreEqual(cyc0, farm.b.cycle, 1e-12, "decor does not change farm cycle");
        Assert.AreEqual(ripe0, farm.ripe_at, 1e-12, "decor does not change time");
        // 移动装饰离开 → 失效；移回 → 恢复
        Assert.IsTrue(e.Move(fence.uid, 60, 60));
        e.EnsureComputed();
        Assert.AreEqual(price0, stall.b.price, 1e-9, "moved away removes bonus");
        Assert.IsTrue(e.Move(fence.uid, 45, 54));
        e.EnsureComputed();
        Assert.AreEqual(price0 * 1.01, stall.b.price, 1e-9, "moved back restores bonus");
        // 存档往返保持
        var st = e.ExportState();
        var r = ER3Engine.FromState(st, EconomyR3Mode.Config, e.map);
        var rs = r.by_uid[stall.uid];
        Assert.AreEqual(0.01, rs.b.breakdown["decor_pct"], 1e-12);
        Assert.AreEqual(price0 * 1.01, rs.b.price, 1e-9);
        // 拆除 → 失效
        e.Demolish(fence.uid);
        e.EnsureComputed();
        Assert.AreEqual(price0, stall.b.price, 1e-9, "demolish removes bonus");
        // 住宅租金同规则：已有测试覆盖距离；此处确认 3 件上限
        // 产出时计算：旧收益不追改
    }

    // ---------- #18 independent cycles & sold-out settlement ----------

    [Test]
    public void Shop_Manual_SoldOutCollect_NoWindowWaste_NoEarlyCollect_DoubleRestockDenied()
    {
        var e = Flat();
        RoadRow(e);
        var stall = e.Place("stall", 43, 54, active: true);
        var hutA = e.Place("harbor_hut", 47, 58, active: true);
        var hutB = e.Place("harbor_hut", 53, 58, active: true);
        var hutC = e.Place("harbor_hut", 57, 58, active: true);
        var hutD = e.Place("harbor_hut", 61, 58, active: true);
        Assert.IsNotNull(stall); Assert.IsNotNull(hutA); Assert.IsNotNull(hutB);
        Assert.IsNotNull(hutC); Assert.IsNotNull(hutD);
        e.EnsureComputed();
        Assert.IsTrue(stall.accessible);
        double stock0 = e.stock;
        double need = e.ManualRules.RestockFor("stall");
        Assert.AreEqual(8.0, need);
        var rs = e.Restock(stall.uid);
        Assert.IsTrue((bool)rs["ok"]);
        Assert.AreEqual(stock0 - need, e.stock, 1e-9, "restock consumes stock");
        Assert.AreEqual(need, stall.lot_goods, 1e-9);
        Assert.AreEqual(1, stall.shop_phase);
        Assert.IsFalse((bool)e.Restock(stall.uid)["ok"], "no double restock while selling");
        // 旧 30 秒窗口后余货不报废
        e.Run(35);
        Assert.Greater(e.t, 30);
        Assert.Greater(stall.lot_goods, 0.0, "lot remains after old 30s window");
        Assert.AreEqual(1, stall.shop_phase, "still selling, not collectable");
        Assert.AreEqual(0.0, J.Num(e.day_stats, "waste"), 1e-9, "no waste after old window");
        Assert.IsFalse((bool)e.Collect(stall.uid)["ok"], "no early collect while lot > 0");
        Assert.IsFalse((bool)e.Restock(stall.uid)["ok"], "no restock while lot > 0");
        var entries = e.StatusEntriesOf(stall.uid);
        Assert.IsFalse(entries.Exists(x => J.Str(x, "code") == "collect"), "no collect icon while lot > 0");
        double price = stall.b.price;
        double soldSoFar = need - stall.lot_goods;
        double soldValue = soldSoFar * price;
        Assert.LessOrEqual(Math.Abs(stall.pending_income - soldValue), 1e-6, "unsettled = sold*price");
        // 继续卖到售罄
        e.Run(60);
        Assert.LessOrEqual(stall.lot_goods, 1e-9, "sold out");
        Assert.AreEqual(0.0, J.Num(e.day_stats, "waste"), 1e-9, "zero waste whole batch");
        Assert.AreEqual(2, stall.shop_phase, "phase 2 after sold out");
        var entries2 = e.StatusEntriesOf(stall.uid);
        Assert.IsTrue(entries2.Exists(x => J.Str(x, "code") == "collect"), "collect icon after sold out");
        Assert.AreEqual(need, J.Num(e.day_stats, "sold"), 1e-6, "sold + lot = restocked");
        double batchRevenue = stall.pending_income;
        Assert.AreEqual(need * price, batchRevenue, 1e-6, "batch revenue = whole lot * price");
        double funds0 = e.funds;
        Assert.IsTrue((bool)e.Collect(stall.uid)["ok"]);
        Assert.AreEqual(funds0, e.funds, 1e-9, "collect creates coins drop, not instant cash");
        var fd = DropOf(e, "funds", stall.uid);
        Assert.IsNotNull(fd);
        Assert.AreEqual(batchRevenue, fd.amount, 1e-6, "whole batch coins");
        Assert.AreEqual(0, stall.shop_phase, "back to needing restock");
        Assert.AreEqual(0.0, stall.lot_goods);
        Assert.AreEqual(1, e.shop_batches);
        Assert.IsFalse((bool)e.Collect(stall.uid)["ok"], "cannot collect twice");
        // 已领 + 待领 + 未结 = 实际成交额
        double credited = 0.0;
        Assert.AreEqual(credited + e.PendingAmount("funds") + stall.pending_income, need * price, 1e-6);
        Credit(e, fd);
        credited += fd.amount;
        Assert.AreEqual(credited + e.PendingAmount("funds") + stall.pending_income, need * price, 1e-6);
        // 二次补货：再卖一批
        Assert.IsTrue((bool)e.Restock(stall.uid)["ok"]);
        Assert.AreEqual(need, stall.lot_goods);
        e.Run(90);
        Assert.LessOrEqual(stall.lot_goods, 1e-9);
        Assert.AreEqual(2, stall.shop_phase);
        Assert.IsTrue((bool)e.Collect(stall.uid)["ok"]);
        Assert.AreEqual(2, e.shop_batches);
        double fd2 = DropOf(e, "funds", stall.uid).amount;
        Assert.AreEqual(need * price, fd2, 1e-6);
        Assert.AreEqual(need * 2 * price, credited + fd2 + stall.pending_income, 1e-6);
    }

    [Test]
    public void Shop_CrossDayKeepsLot_NoWaste_AndZeroDemandStopsThenResumes()
    {
        var e = Flat();
        RoadRow(e);
        var stall = e.Place("stall", 43, 54, active: true);
        Assert.IsNotNull(stall);
        e.EnsureComputed();
        Assert.IsTrue((bool)e.Restock(stall.uid)["ok"]);
        // 无住宅：零需求，不虚构成交
        e.Run(40);
        Assert.AreEqual(8.0, stall.lot_goods, 1e-9, "no demand sells nothing");
        Assert.AreEqual(0.0, stall.pending_income, 1e-9, "zero demand no revenue");
        Assert.AreEqual(1, stall.shop_phase, "remains open waiting demand");
        var ent = e.StatusEntriesOf(stall.uid);
        Assert.IsTrue(ent.Exists(x => J.Str(x, "code") == "low_visits"), "stopped-sales reason hint");
        // 接入一栋住宅后恢复销售；需求 0.05/s 低于店容量，跨日保留余货
        var hut = e.Place("harbor_hut", 47, 58, active: true);
        Assert.IsNotNull(hut);
        e.EnsureComputed();
        e.Run(40); // ticks 40..79
        double lot1 = stall.lot_goods;
        Assert.Less(lot1, 8.0, "sales resume after demand returns");
        Assert.Greater(lot1, 0.0);
        Assert.AreEqual(8.0 - lot1, stall.pending_income / stall.b.price, 1e-6, "sold value matches lot");
        e.Run(40); // ticks 80..119 到日结
        Assert.AreEqual(2, e.day);
        double soldDay1 = J.Num(e.daily[0], "sold");
        Assert.Greater(soldDay1, 1.0);
        Assert.Less(soldDay1, 8.0, "lot still remaining at day end");
        Assert.AreEqual(8.0 - soldDay1, stall.lot_goods, 1e-3, "unexpired lot carries across day");
        Assert.AreEqual(1, stall.shop_phase, "still phase 1 next day");
        Assert.AreEqual(0.0, J.Num(e.daily[0], "waste"), 1e-9, "no waste across day boundary");
        Assert.AreEqual(soldDay1 * stall.b.price, stall.pending_income, 1e-3, "receivable spans days");
        e.Run(200);
        Assert.LessOrEqual(stall.lot_goods, 1e-9, "remaining lot sells out later");
        Assert.AreEqual(2, stall.shop_phase);
        double rev = 8.0 * stall.b.price;
        Assert.AreEqual(rev, stall.pending_income, 1e-6, "whole batch revenue across days");
        e.Run(60);
        Assert.AreEqual(2, stall.shop_phase, "stays sold-out until collect");
        Assert.IsTrue((bool)e.Collect(stall.uid)["ok"]);
        Assert.AreEqual(rev, DropOf(e, "funds", stall.uid).amount, 1e-6);
    }

    [Test]
    public void Shop_RoadCutStopsSales_ReconnectResumes_LotPreserved()
    {
        bool oldRoot = EconomyR3Mode.Config.rules.require_fountain_root;
        EconomyR3Mode.Config.rules.require_fountain_root = false;
        try
        {
            var e = Flat();
            for (int x = 41; x <= 63; x += 2) Assert.IsNotNull(e.Place("road", x, 56, quiet: true), "road " + x);
            var stall = e.Place("stall", 41, 54, active: true); // 左段 41..42
            var hut = e.Place("harbor_hut", 51, 58, active: true); // 右段 x≥51
            Assert.IsNotNull(stall); Assert.IsNotNull(hut);
            e.EnsureComputed();
            Assert.IsTrue(stall.accessible && hut.accessible);
            Assert.IsTrue((bool)e.Restock(stall.uid)["ok"]);
            e.Run(20);
            double lot1 = stall.lot_goods;
            Assert.Less(lot1, 8.0, "selling before cut");
            var bridge = e.buildings.Find(b => b.is_road && b.x == 47);
            Assert.IsNotNull(bridge);
            e.Demolish(bridge.uid, true);
            e.EnsureComputed();
            e.Run(30);
            Assert.AreEqual(lot1, stall.lot_goods, 1e-9, "road cut stops sales, lot preserved");
            Assert.AreEqual(1, stall.shop_phase);
            e.Place("road", 47, 56, quiet: true);
            e.EnsureComputed();
            e.Run(60);
            Assert.Less(stall.lot_goods, lot1 - 1e-6, "sales resume after reconnect");
        }
        finally { EconomyR3Mode.Config.rules.require_fountain_root = oldRoot; }
    }

    [Test]
    public void IndependentCycles_TwoFarmsTwoResidencesTwoShops_DoNotResetEachOther()
    {
        var e = Flat();
        RoadRow(e);
        var f1 = e.Place("farm", 8, 60, active: true);
        var f2 = e.Place("farm", 14, 60, active: true);
        Assert.IsNotNull(f1); Assert.IsNotNull(f2);
        Assert.IsTrue((bool)e.Plant(f1.uid, "carrot")["ok"]); // ripe at 15
        e.Run(5); // t=5
        Assert.IsTrue((bool)e.Plant(f2.uid, "carrot")["ok"]); // ripe at 20
        e.Run(11); // ticks 5..15 → t=16
        Assert.AreEqual(2, f1.crop_phase, "farm1 ripe on its own clock");
        Assert.AreEqual(1, f2.crop_phase, "farm2 still growing independently");
        Assert.IsTrue((bool)e.Harvest(f1.uid)["ok"], "harvest farm1");
        Assert.AreEqual(1, f2.crop_phase, "harvesting farm1 does not touch farm2");
        Assert.IsTrue((bool)e.Plant(f1.uid, "carrot")["ok"]); // ripe at 31
        e.Run(5); // ticks 16..20 → t=21
        Assert.AreEqual(2, f2.crop_phase, "farm2 ripens at its own time");
        Assert.AreEqual(1, f1.crop_phase, "replanted farm1 still growing");
        Assert.IsTrue((bool)e.Harvest(f2.uid)["ok"]);

        var h1 = e.Place("harbor_hut", 45, 58, active: true);
        Assert.IsNotNull(h1);
        e.Run(6); // ticks 21..26 → t=27 ; h1 next=35
        var h2 = e.Place("harbor_hut", 51, 58, active: true);
        Assert.IsNotNull(h2);
        e.Run(3); // ticks 27..29 → t=30 ; h2 next=41
        Assert.IsFalse(h1.income_ready, "h1 not ready before 14s");
        e.Run(6); // ticks 30..35 → t=36 ; h1 ready at 35
        Assert.IsTrue(h1.income_ready, "h1 ready on its own timer");
        Assert.IsFalse(h2.income_ready, "h2 has not reached its first cycle yet");
        double h1Pending = h1.pending_income;
        double h2Next = h2.next_income_at;
        Assert.IsTrue((bool)e.Collect(h1.uid)["ok"]);
        Assert.AreEqual(h2Next, h2.next_income_at, 1e-9, "collect one residence keeps other's timer");
        Assert.IsFalse(h2.income_ready);
        e.Run(6); // ticks 36..41 → t=42 ; h2 ready at 41
        Assert.IsTrue(h2.income_ready, "h2 reaches ready on its own timer");
        Assert.Greater(h2.pending_income, 0.0);
        Assert.Greater(h1Pending, 0.0);

        var s1 = e.Place("stall", 41, 54, active: true);
        Assert.IsNotNull(s1);
        e.Run(1); // t=43
        var s2 = e.Place("stall", 57, 54, active: true);
        Assert.IsNotNull(s2);
        Assert.IsTrue((bool)e.Restock(s1.uid)["ok"]);
        e.Run(2); // ticks 43,44 → t=45
        Assert.IsTrue((bool)e.Restock(s2.uid)["ok"]);
        Assert.Less(s1.lot_goods, 8.0, "s1 only decreased by its own sales");
        Assert.Greater(s1.lot_goods, 7.0, "s2 restock does not reset s1 batch");
        Assert.AreEqual(8.0, s2.lot_goods, 1e-9);
        e.Run(10); // ticks 45..54
        Assert.Less(s1.lot_goods, 8.0, "s1 selling");
        Assert.Less(s2.lot_goods, 8.0, "s2 selling");
        Assert.AreEqual(1, s1.shop_phase);
        Assert.AreEqual(1, s2.shop_phase);
        Assert.IsFalse((bool)e.Restock(s1.uid)["ok"], "s1 cannot restock mid-batch");
        Assert.IsFalse((bool)e.Restock(s2.uid)["ok"], "s2 cannot restock mid-batch");
        Assert.IsTrue(s1.lot_goods > 0.0 && s2.lot_goods > 0.0);
        Assert.AreEqual(2, f1.crop_phase, "farm1 second crop ripened at t=31 independently");
    }

    [Test]
    public void Farm_Manual_SetCropSameDefaultIdle_AllowsPlant_RejectsGrowing()
    {
        var e = Flat();
        RoadRow(e);
        var f = e.Place("farm", 8, 60, active: true);
        Assert.IsNotNull(f);
        e.EnsureComputed();
        Assert.AreEqual(1, f.state);
        Assert.AreEqual(0, f.crop_phase);
        Assert.IsNotNull(f.next_yield, "recompute sets legacy next_yield");
        string c0 = f.crop, c1 = c0 == "carrot" ? "wheat" : "carrot";
        Assert.IsTrue(e.SetCrop(f.uid, c0), "idle farm accepts same default crop");
        Assert.IsTrue((bool)e.Plant(f.uid)["ok"], "plant after same-crop selection");
        Assert.AreEqual(1, f.crop_phase);
        Assert.IsFalse(e.SetCrop(f.uid, c1), "growing crop cannot switch");
        Assert.AreEqual(c0, f.crop);
        e.Run(40);
        Assert.AreEqual(2, f.crop_phase);
        Assert.IsFalse(e.SetCrop(f.uid, c1), "ripe crop cannot switch before harvest");
        Assert.IsTrue((bool)e.Harvest(f.uid)["ok"]);
        Assert.AreEqual(0, f.crop_phase);
        Assert.IsTrue(e.SetCrop(f.uid, c1), "idle after harvest accepts another crop");
        Assert.IsTrue((bool)e.Plant(f.uid)["ok"]);
        Assert.AreEqual(c1, f.crop);
    }

    // ---------- migration & save ----------

    [Test]
    public void Migration_LegacySave_GrantsOldOpenCatalogAndStandingBuildings_Once()
    {
        var e = Flat(unlock: true, day: 7, manual: false);
        RoadRow(e);
        var hut = e.Place("harbor_hut", 45, 58, active: true);
        var orchard = e.Place("orchard", 51, 58, active: true);
        Assert.IsNotNull(hut); Assert.IsNotNull(orchard);
        e.EnsureComputed();
        var st = e.ExportState();
        st.Remove("progression");
        st.Remove("drops");
        st.Remove("next_drop_id");
        // 旧日档：按旧开放目录（day<=7）与现有建筑授权
        var old = ER3Engine.FromState(st, EconomyR3Mode.Config, e.map);
        Assert.IsTrue(old.progression_legacy_migrated, "migration ran once");
        Assert.AreEqual(0, old.PendingDropCount, "loading old save creates no drops");
        Assert.AreEqual(2 * 5.0, old.xp, 1e-9, "standing completed buildings grant 5 xp each once");
        Assert.IsTrue(old.Unlocked("orchard") && old.Unlocked("clinic") && old.Unlocked("ranch") && old.Unlocked("villa"), "old day<=7 catalog stays open");
        Assert.IsFalse(old.Unlocked("heart_of_sea"), "ng_only stays hidden in p1");
        Assert.IsTrue(old.legacy_unlocked.Contains("orchard"));
        // 再存再读不重复发 XP，不重复生成掉落
        var st2 = old.ExportState();
        var again = ER3Engine.FromState(st2, EconomyR3Mode.Config, e.map);
        Assert.AreEqual(10.0, again.xp, 1e-9, "no double grant on reload");
        Assert.AreEqual(0, again.PendingDropCount);
        // 新档按新规则：day 不再开放
        var fresh = Flat(unlock: false, day: 1, manual: false);
        var fst = fresh.ExportState();
        fst.Remove("progression");
        fst.Remove("drops");
        fst.Remove("next_drop_id");
        var oldDay1 = ER3Engine.FromState(fst, EconomyR3Mode.Config, fresh.map);
        Assert.IsTrue(oldDay1.progression_legacy_migrated);
        Assert.IsFalse(oldDay1.Unlocked("orchard"), "old day1 save did not have orchard open");
        oldDay1.day = 9;
        Assert.IsFalse(oldDay1.Unlocked("orchard"), "advancing day no longer unlocks");
        Assert.IsTrue(oldDay1.Unlocked("bakery") && oldDay1.Unlocked("garden_cabin"), "old day1 open catalog stays granted");
        Assert.IsTrue(oldDay1.Unlocked("road") && oldDay1.Unlocked("farm") && oldDay1.Unlocked("stall") && oldDay1.Unlocked("harbor_hut"));
    }

    [Test]
    public void Migration_OldShopBatch_KeepsLotReceivableTimer_NoRegrant()
    {
        var e = Flat(unlock: true, day: 3);
        RoadRow(e);
        var stall = e.Place("stall", 43, 54, active: true);
        var hut = e.Place("harbor_hut", 47, 58, active: true);
        var hut2 = e.Place("harbor_hut", 53, 58, active: true);
        Assert.IsNotNull(hut2);
        e.EnsureComputed();
        Assert.IsTrue((bool)e.Restock(stall.uid)["ok"]);
        e.Run(20);
        double lot = stall.lot_goods, pend = stall.pending_income, openAt = stall.open_at;
        Assert.Greater(lot, 0.0); Assert.Greater(pend, 0.0);
        var st = e.ExportState();
        st.Remove("progression");
        st.Remove("drops");
        st.Remove("next_drop_id");
        var old = ER3Engine.FromState(st, EconomyR3Mode.Config, e.map, manualOverride: true);
        var os = old.by_uid[stall.uid];
        Assert.AreEqual(1, os.shop_phase, "batch phase kept");
        Assert.AreEqual(lot, os.lot_goods, 1e-9, "lot kept");
        Assert.AreEqual(pend, os.pending_income, 1e-9, "receivable kept");
        Assert.AreEqual(openAt, os.open_at, 1e-9, "batch timer kept");
        Assert.AreEqual(0, old.PendingDropCount, "no duplicate payout or drops on migration");
        Assert.AreEqual(0, old.shop_batches);
        old.Run(140); // 卖完
        Assert.LessOrEqual(os.lot_goods, 1e-9);
        Assert.AreEqual(2, os.shop_phase);
        Assert.IsTrue((bool)old.Collect(stall.uid)["ok"]);
        var fd = DropOf(old, "funds", stall.uid);
        Assert.IsNotNull(fd);
        Assert.AreEqual(8.0 * os.b.price, fd.amount, 1e-6, "whole batch paid exactly once");
        Credit(old, fd);
        Assert.IsNull(old.CreditDrop(fd.id));
    }

    [Test]
    public void SaveRoundTrip_ProgressionAndDrops_Preserved()
    {
        var e = Flat(unlock: false);
        RoadRow(e);
        var hut = e.Place("harbor_hut", 45, 58, active: true);
        e.EnsureComputed();
        Credit(e, DropOf(e, "xp", hut.uid));
        var farm = e.Place("farm", 10, 60, active: true);
        Credit(e, DropOf(e, "xp", farm.uid));
        Assert.IsTrue((bool)e.Plant(farm.uid, "carrot")["ok"]);
        e.Run(16);
        Assert.IsTrue((bool)e.Harvest(farm.uid)["ok"]);
        var st = e.ExportState();
        var r = ER3Engine.FromState(st, EconomyR3Mode.Config, e.map);
        Assert.AreEqual(e.xp, r.xp, 1e-9);
        Assert.AreEqual(e.Level, r.Level);
        Assert.AreEqual(e.quests_done.Count, r.quests_done.Count);
        Assert.IsTrue(r.QuestDone("settle") && r.QuestDone("reclaim"));
        Assert.IsTrue(r.completed_plots.SetEquals(e.completed_plots));
        Assert.IsTrue(r.xp_awarded_uids.SetEquals(e.xp_awarded_uids));
        Assert.AreEqual(e.rent_collects, r.rent_collects);
        Assert.AreEqual(e.harvests, r.harvests);
        Assert.AreEqual(e.PendingDropCount, r.PendingDropCount);
        Assert.AreEqual(e.next_drop_id, r.next_drop_id);
        string ja = ER3Json.Write(e.ExportState()), jb = ER3Json.Write(r.ExportState());
        if (ja != jb)
        {
            int di = 0;
            while (di < ja.Length && di < jb.Length && ja[di] == jb[di]) di++;
            int s0 = Math.Max(0, di - 120);
            Assert.Fail("round trip diff@" + di + " a=" + ja.Substring(s0, Math.Min(260, ja.Length - s0)) + " b=" + jb.Substring(s0, Math.Min(260, jb.Length - s0)));
        }
        // 重放不刷经验：拆掉已给 XP 的地块重建同类型同位置
        int uidBefore = hut.uid;
        e.Demolish(hut.uid);
        var rebuilt = e.Place("harbor_hut", 45, 58, active: true);
        Assert.IsNotNull(rebuilt);
        Assert.AreNotEqual(uidBefore, rebuilt.uid);
        Assert.IsNull(DropOf(e, "xp", rebuilt.uid), "same plot does not grant xp twice");
        e.EnsureComputed();
        Assert.AreEqual(10.0, e.xp, 1e-9);
    }
}
