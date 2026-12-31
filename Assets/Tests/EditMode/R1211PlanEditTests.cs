using System;
using System.Collections.Generic;
using EconomyR3;
using NUnit.Framework;

// R12.1.1 multi-building plan draft: swap, rotation, batch, undo/cancel, atomic confirm, fees, reload.
public class R1211PlanEditTests
{
    static ER3Engine Flat(int playthrough = 1, int day = 9, int seaFromX = -1)
    {
        int w = 96, h = 96;
        var cells = new byte[w * h];
        if (seaFromX > 0)
            for (int y = 0; y < h; y++)
                for (int x = seaFromX; x < w; x++) cells[y * w + x] = ER3Map.SEA;
        var map = new ER3Map("flat_plan_test", 0, w, h, cells, 27, 52);
        var e = new ER3Engine(map, EconomyR3Mode.Config, playthrough: playthrough, init_fountain: true);
        e.day = day;
        e.funds = 500000;
        e.day_stats["start_funds"] = e.funds;
        R124TestSupport.UnlockAll(e);
        e.EnsureComputed();
        return e;
    }

    static void RoadRow(ER3Engine e, int x0 = 41, int x1 = 63, int y = 56)
    {
        for (int x = x0; x <= x1; x += 2)
        {
            ER3Building r = e.Place("road", x, y, quiet: true);
            Assert.IsNotNull(r, "road at " + x + "," + y);
        }
        e.EnsureComputed();
    }

    static string StateJson(ER3Engine e) => ER3Json.Write(e.ExportState(), false);

    static int FindUid(ER3Engine e, string bid, int x, int y)
    {
        foreach (var b in e.buildings) if (b.bid == bid && b.x == x && b.y == y) return b.uid;
        return -1;
    }

    [Test]
    public void R1211_Swap_TwoBuildings_FeeIdentityAndReload()
    {
        var e = Flat();
        RoadRow(e, 41, 63);
        var hut = e.Place("harbor_hut", 45, 58, active: true);
        var stall = e.Place("stall", 51, 58, active: true);
        Assert.IsNotNull(hut); Assert.IsNotNull(stall);
        e.EnsureComputed();
        string before = StateJson(e);
        double f0 = e.funds;

        var d = new ER3PlanDraft(e);
        Assert.IsTrue(d.AddSwap(hut.uid, stall.uid));
        Assert.AreEqual(1, d.ActionCount);
        Assert.AreEqual(2, d.ChangedMoves().Count);
        var pv = d.Preview();
        Assert.IsTrue(J.Bool(pv, "ok"), J.Str(pv, "deny_reason"));
        Assert.AreEqual(2, J.Int(pv, "moved_count"));
        // uid order: hut free, stall 5% of 69
        Assert.AreEqual(Math.Round(0.05 * 69.0, 4), J.Num(pv, "fee_total"), 1e-6);
        Assert.AreEqual(1, J.Int(pv, "free_moves_used"));
        Assert.AreEqual(0, J.Int(pv, "free_moves_left_after"));
        Assert.AreEqual(Math.Round(f0 - 0.05 * 69.0, 2), J.Num(pv, "funds_after"), 0.011);
        Assert.AreEqual(before, StateJson(e), "preview leaves the engine untouched");
        Assert.AreEqual(45, e.by_uid[hut.uid].x, "draft does not move base engine");

        var cm = d.Commit();
        Assert.IsTrue(J.Bool(cm, "ok") && J.Bool(cm, "committed"));
        Assert.AreEqual(0, d.ActionCount, "draft cleared after commit");
        Assert.AreEqual(51, e.by_uid[hut.uid].x);
        Assert.AreEqual(58, e.by_uid[hut.uid].y);
        Assert.AreEqual(45, e.by_uid[stall.uid].x);
        Assert.AreEqual(stall.uid, e.by_uid[stall.uid].uid, "identity preserved");
        Assert.AreEqual(hut.uid, e.by_uid[hut.uid].uid, "identity preserved");
        Assert.AreEqual(f0 - 0.05 * 69.0, e.funds, 1e-6);
        Assert.AreEqual(2, e.moves_today);
        Assert.AreEqual(2, e.moves_total);
        Assert.AreEqual(0.05 * 69.0, e.move_fee_total, 1e-6);
        Assert.IsTrue(e.by_uid[hut.uid].accessible && e.by_uid[stall.uid].accessible, "both stay on the road");

        var reloaded = ER3Engine.FromState(e.ExportState(), EconomyR3Mode.Config, e.map);
        Assert.AreEqual(51, reloaded.by_uid[hut.uid].x);
        Assert.AreEqual(45, reloaded.by_uid[stall.uid].x);
        Assert.AreEqual(f0 - 0.05 * 69.0, reloaded.funds, 1e-6);
        Assert.AreEqual(2, reloaded.moves_today, "quota persisted; reload cannot reset free move");
        Assert.AreEqual(0.05 * 69.0, reloaded.move_fee_total, 1e-6);
    }

    [Test]
    public void R1211_ThreeWayRotation_PositionsAndFees()
    {
        var e = Flat();
        RoadRow(e, 41, 67);
        var a = e.Place("harbor_hut", 45, 58, active: true);
        var b = e.Place("harbor_hut", 49, 58, active: true);
        var c = e.Place("harbor_hut", 53, 58, active: true);
        e.EnsureComputed();
        Assert.IsNotNull(a); Assert.IsNotNull(b); Assert.IsNotNull(c);
        double f0 = e.funds;
        var d = new ER3PlanDraft(e);
        Assert.IsTrue(d.AddMove(a.uid, 49, 58, 0));
        Assert.IsTrue(d.AddMove(b.uid, 53, 58, 0));
        Assert.IsTrue(d.AddMove(c.uid, 45, 58, 0));
        Assert.AreEqual(3, d.ActionCount);
        var pv = d.Preview();
        Assert.IsTrue(J.Bool(pv, "ok"), J.Str(pv, "deny_reason"));
        Assert.AreEqual(3, J.Int(pv, "moved_count"));
        Assert.AreEqual(Math.Round(2 * 0.05 * 83.0, 4), J.Num(pv, "fee_total"), 1e-6, "first free + two 5% fees");
        var cm = d.Commit();
        Assert.IsTrue(J.Bool(cm, "committed"));
        Assert.AreEqual(49, e.by_uid[a.uid].x);
        Assert.AreEqual(53, e.by_uid[b.uid].x);
        Assert.AreEqual(45, e.by_uid[c.uid].x);
        Assert.AreNotEqual(ER3Engine.StNoRoad, e.StatusOf(a.uid)["code"]);
        Assert.AreEqual(f0 - 2 * 0.05 * 83.0, e.funds, 1e-6);
        Assert.AreEqual(3, e.moves_today);
        var reloaded = ER3Engine.FromState(e.ExportState(), EconomyR3Mode.Config, e.map);
        Assert.AreEqual(49, reloaded.by_uid[a.uid].x);
        Assert.AreEqual(53, reloaded.by_uid[b.uid].x);
        Assert.AreEqual(45, reloaded.by_uid[c.uid].x);
    }

    [Test]
    public void R1211_DifferentFootprints_SwapConflict_RetainsDraftNoChange()
    {
        var e = Flat();
        RoadRow(e, 41, 63);
        var hut = e.Place("harbor_hut", 45, 58, active: true); // 4x4
        var bakery = e.Place("bakery", 49, 58, active: true); // 6x6
        e.EnsureComputed();
        Assert.IsNotNull(hut); Assert.IsNotNull(bakery);
        string before = StateJson(e);
        double f0 = e.funds;
        var d = new ER3PlanDraft(e);
        Assert.IsTrue(d.AddSwap(hut.uid, bakery.uid));
        var pv = d.Preview();
        Assert.IsFalse(J.Bool(pv, "ok"));
        Assert.IsTrue(J.Str(pv, "deny_reason").Contains("位置冲突"), J.Str(pv, "deny_reason"));
        Assert.GreaterOrEqual(J.Int(pv, "conflict_count"), 1);
        var cm = d.Commit();
        Assert.IsFalse(J.Bool(cm, "ok"));
        Assert.IsFalse(J.Bool(cm, "committed"));
        Assert.AreEqual(before, StateJson(e), "failed confirm changes nothing");
        Assert.AreEqual(f0, e.funds, 1e-9);
        Assert.AreEqual(0, e.moves_today);
        Assert.AreEqual(1, d.ActionCount, "draft kept for editing");
        Assert.IsTrue(d.Undo());
        Assert.IsTrue(d.AddMove(hut.uid, 45, 64, 0), "move to free row instead");
        var pv2 = d.Preview();
        Assert.IsTrue(J.Bool(pv2, "ok"), J.Str(pv2, "deny_reason"));
        Assert.IsTrue(J.Bool(d.Commit(), "committed"));
        Assert.AreEqual(64, e.by_uid[hut.uid].y);
        Assert.AreEqual(0.0, e.last_move_fee, 1e-9, "first move of day free");
    }

    [Test]
    public void R1211_InsufficientFunds_NoChargeNoChange_DraftKept()
    {
        var e = Flat();
        RoadRow(e, 41, 55);
        var hut = e.Place("harbor_hut", 45, 58, active: true);
        e.EnsureComputed();
        Assert.IsNotNull(hut);
        e.moves_today = 1; // free move already used
        e.funds = 1.0;
        string before = StateJson(e);
        var d = new ER3PlanDraft(e);
        Assert.IsTrue(d.AddMove(hut.uid, 45, 64, 0));
        var pv = d.Preview();
        Assert.IsFalse(J.Bool(pv, "ok"));
        Assert.IsTrue(J.Str(pv, "deny_reason").Contains("现金不足"), J.Str(pv, "deny_reason"));
        Assert.AreEqual(0.05 * 83.0, J.Num(pv, "fee_total"), 1e-6);
        var cm = d.Commit();
        Assert.IsFalse(J.Bool(cm, "ok"));
        Assert.AreEqual(before, StateJson(e), "no deduction and no map change");
        Assert.AreEqual(1.0, e.funds, 1e-9);
        Assert.AreEqual(1, e.moves_today);
        Assert.AreEqual(1, d.ActionCount, "draft retained");
        // top up funds -> same draft now commits
        e.funds = 1000.0;
        var pv2 = d.Preview();
        Assert.IsTrue(J.Bool(pv2, "ok"), J.Str(pv2, "deny_reason"));
        var cm2 = d.Commit();
        Assert.IsTrue(J.Bool(cm2, "committed"));
        Assert.AreEqual(1000.0 - 0.05 * 83.0, e.funds, 1e-6);
    }

    [Test]
    public void R1211_CancelUndo_MoveBack_NoQuotaNoFee()
    {
        var e = Flat();
        RoadRow(e, 41, 55);
        var hut = e.Place("harbor_hut", 45, 58, active: true);
        var stall = e.Place("stall", 51, 58, active: true);
        e.EnsureComputed();
        Assert.IsNotNull(hut); Assert.IsNotNull(stall);
        double f0 = e.funds;
        string before = StateJson(e);

        var d = new ER3PlanDraft(e);
        Assert.IsTrue(d.AddMove(hut.uid, 45, 64, 0));
        Assert.IsTrue(d.AddMove(hut.uid, 45, 58, 0), "move back to original position");
        Assert.AreEqual(0, d.ChangedMoves().Count, "back at origin counts as unchanged");
        var pv0 = d.Preview();
        Assert.IsFalse(J.Bool(pv0, "ok"));
        Assert.AreEqual("没有可确认的调整", J.Str(pv0, "deny_reason"));
        Assert.IsFalse(J.Bool(d.Commit(), "ok"));
        Assert.AreEqual(before, StateJson(e));

        Assert.IsTrue(d.Undo());
        Assert.AreEqual(1, d.ActionCount);
        Assert.IsTrue(d.AddMove(stall.uid, 53, 58, 0));
        Assert.IsTrue(d.Undo());
        Assert.AreEqual(1, d.ActionCount);
        Assert.IsTrue(d.Undo());
        Assert.AreEqual(0, d.ActionCount);
        Assert.AreEqual(0, e.moves_today, "undo never consumes quota");
        Assert.AreEqual(f0, e.funds, 1e-9);

        Assert.IsTrue(d.AddMove(hut.uid, 45, 64, 0));
        Assert.IsTrue(d.AddMove(stall.uid, 53, 58, 0));
        d.Cancel();
        Assert.AreEqual(0, d.ActionCount);
        Assert.AreEqual(0, d.ChangedMoves().Count);
        Assert.AreEqual(before, StateJson(e), "cancel restores nothing and charges nothing");
        Assert.AreEqual(0, e.moves_today);
    }

    [Test]
    public void R1211_BatchLocalMove_DedupeFee_AndServicePreview()
    {
        var e = Flat();
        RoadRow(e, 41, 67);
        var orchard = e.Place("orchard", 45, 58, active: true);
        var bakery = e.Place("bakery", 53, 58, active: true);
        var stall = e.Place("stall", 61, 58, active: true);
        e.EnsureComputed();
        Assert.IsNotNull(orchard); Assert.IsNotNull(bakery); Assert.IsNotNull(stall);
        Assert.IsTrue(e.combo_instances.Exists(i => (string)i["combo"] == "sweet_corner"), "combo forms after placement");
        double f0 = e.funds; double cap0 = e.cap;
        var d = new ER3PlanDraft(e);
        int n = d.AddBatch(new[] { orchard.uid, bakery.uid, stall.uid, stall.uid }, 0, 6);
        Assert.AreEqual(3, n, "duplicate uid deduped");
        var pv = d.Preview();
        Assert.IsTrue(J.Bool(pv, "ok"), J.Str(pv, "deny_reason"));
        Assert.AreEqual(3, J.Int(pv, "moved_count"));
        double expect = 0.0 + 0.05 * 221.0 + 0.05 * 69.0;
        Assert.AreEqual(Math.Round(expect, 4), J.Num(pv, "fee_total"), 1e-6);
        Assert.IsTrue(((List<object>)pv["combos_lost"]).Count >= 1, "moving off the road drops the combo");
        Assert.GreaterOrEqual(((List<object>)pv["road_disconnected"]).Count, 2, "off-road buildings disconnect");
        Assert.IsTrue(((List<object>)pv["affected"]).Count >= 1, "service deltas listed");
        Assert.AreEqual(f0, e.funds, 1e-9, "preview is side-effect free");

        // orchard returns to origin -> only bakery + stall are charged, orchard not counted
        Assert.IsTrue(d.AddMove(orchard.uid, 45, 58, 0));
        var pv2 = d.Preview();
        Assert.IsTrue(J.Bool(pv2, "ok"), J.Str(pv2, "deny_reason"));
        Assert.AreEqual(2, J.Int(pv2, "moved_count"), "returned building excluded");
        double expect2 = 0.0 + 0.05 * 69.0; // bakery(uid lower than stall) free, stall 5%
        Assert.AreEqual(Math.Round(expect2, 4), J.Num(pv2, "fee_total"), 1e-6);
        var sa = (Dictionary<string, object>)pv2["summary_after"];
        Assert.Less(J.Num(sa, "income_per_min"), J.Num((Dictionary<string, object>)pv2["summary_before"], "income_per_min"));

        var cm = d.Commit();
        Assert.IsTrue(J.Bool(cm, "committed"), J.Str(cm, "deny_reason"));
        Assert.AreEqual(58, e.by_uid[orchard.uid].y, "returned orchard stays");
        Assert.AreEqual(64, e.by_uid[bakery.uid].y);
        Assert.AreEqual(64, e.by_uid[stall.uid].y);
        Assert.AreEqual(f0 - expect2, e.funds, 1e-6);
        Assert.AreEqual(2, e.moves_today);
        Assert.AreEqual(cap0 - 30.0, e.cap, 1e-9, "combo cap revoked after moving off-road");
    }

    [Test]
    public void R1211_Validate_PlazaBoundsTerrainOccupancy_NoMutation()
    {
        var e = Flat();
        RoadRow(e, 41, 55);
        var hut = e.Place("harbor_hut", 45, 58, active: true);
        var stall = e.Place("stall", 51, 58, active: true);
        e.EnsureComputed();
        Assert.IsNotNull(hut); Assert.IsNotNull(stall);
        string before = StateJson(e);
        var d = new ER3PlanDraft(e);
        d.AddMove(hut.uid, 31, 56, 0);
        var p1 = d.Preview();
        Assert.IsFalse(J.Bool(p1, "ok"));
        Assert.IsTrue(J.Str(p1, "deny_reason").Contains("喷泉广场"), J.Str(p1, "deny_reason"));
        Assert.IsFalse(J.Bool(d.Commit(), "ok"));
        Assert.AreEqual(before, StateJson(e));
        d.Cancel();

        d.AddMove(hut.uid, 95, 95, 0);
        Assert.AreEqual("超出地图范围", J.Str(d.Preview(), "deny_reason"));
        d.Cancel();

        d.AddMove(stall.uid, 45, 58, 0);
        var p3 = d.Preview();
        Assert.IsFalse(J.Bool(p3, "ok"));
        Assert.IsTrue(J.Str(p3, "deny_reason").Contains("位置冲突"), J.Str(p3, "deny_reason"));
        d.Cancel();

        var e2 = Flat(seaFromX: 70);
        RoadRow(e2, 41, 55);
        var hut2 = e2.Place("harbor_hut", 45, 58, active: true);
        var road2 = e2.Place("road", 49, 58, quiet: true);
        e2.EnsureComputed();
        var d2 = new ER3PlanDraft(e2);
        d2.AddMove(hut2.uid, 70, 58, 0);
        Assert.IsTrue(J.Str(d2.Preview(), "deny_reason").Length > 0);
        d2.Cancel();
        d2.AddMove(road2.uid, 70, 58, 0);
        Assert.AreEqual("道路只能建在草地", J.Str(d2.Preview(), "deny_reason"));
        Assert.IsFalse(J.Bool(d2.Commit(), "ok"));
        Assert.AreEqual(58, e2.by_uid[hut2.uid].y);
        Assert.AreEqual(0, e2.moves_today);
    }

    [Test]
    public void R1211_ConstructionIdentityOrientation_PreservedAcrossPlan()
    {
        var e = Flat(day: 9);
        RoadRow(e, 41, 63);
        var row = e.Place("stone_house", 45, 58); // constructing, 4x6, swap footprint
        Assert.IsNotNull(row);
        Assert.AreEqual(0, row.state);
        int uid = row.uid; double paid = row.paid; double finish = row.finish_at;
        var d = new ER3PlanDraft(e);
        Assert.IsTrue(d.AddMove(uid, 45, 64, 1));
        var pv = d.Preview();
        Assert.IsTrue(J.Bool(pv, "ok"), J.Str(pv, "deny_reason"));
        Assert.IsTrue(J.Bool(d.Commit(), "committed"), J.Str(d.Preview(), "deny_reason"));
        var b = e.by_uid[uid];
        Assert.AreEqual(uid, b.uid);
        Assert.AreEqual(0, b.state, "construction state preserved");
        Assert.AreEqual(finish, b.finish_at, 1e-9, "finish time preserved");
        Assert.AreEqual(paid, b.paid, 1e-9, "paid cost preserved");
        Assert.AreEqual(1, b.rot, "orientation applied");
        Assert.AreEqual(6, b.w); Assert.AreEqual(4, b.h, "rotated footprint applied");
        Assert.AreNotEqual(uid, e.occ[58 * e.w + 45], "old cells cleared");
        Assert.AreEqual(uid, e.occ[64 * e.w + 45], "new cells occupied by same uid");
        for (int ry = 58; ry <= 66; ry += 2)
            Assert.IsNotNull(e.Place("road", 43, ry, quiet: true), "access road at " + ry);
        e.EnsureComputed();
        Assert.IsTrue(e.by_uid[uid].accessible, "new cell touches root road");
        e.Run(6);
        Assert.AreEqual(1, b.state, "completes at original finish time");
        e.EnsureComputed();
        Assert.IsTrue(b.accessible, "serves from the new cell");
    }

    [Test]
    public void R1211_RoadNetwork_CutAndReconnect_CheckedInPlan()
    {
        var e = Flat();
        RoadRow(e, 41, 51);
        var stall = e.Place("stall", 43, 54, active: true);
        var hut = e.Place("harbor_hut", 45, 58, active: true);
        e.EnsureComputed();
        Assert.IsNotNull(stall); Assert.IsNotNull(hut);
        Assert.IsTrue(stall.accessible && hut.accessible);
        int roadUid = FindUid(e, "road", 45, 56);
        Assert.Greater(roadUid, 0, "bridge road found");
        int routes0 = e.routes.Count;
        var d = new ER3PlanDraft(e);
        Assert.IsTrue(d.AddMove(roadUid, 45, 70, 0));
        var pv = d.Preview();
        Assert.IsTrue(J.Bool(pv, "ok"), J.Str(pv, "deny_reason"));
        var disc = (List<object>)pv["road_disconnected"];
        Assert.IsTrue(disc.Exists(o => J.Int(J.Obj(o), "uid") == hut.uid), "bridge removal disconnects hut in preview");
        var sa = (Dictionary<string, object>)pv["summary_after"];
        Assert.Less(J.Int(sa, "routes_count"), routes0, "route count drops in preview");
        Assert.IsTrue(J.Bool(d.Commit(), "committed"), J.Str(pv, "deny_reason"));
        Assert.IsFalse(e.by_uid[hut.uid].accessible, "cut applied");
        Assert.IsFalse(e.routes.ContainsKey(hut.uid));
        Assert.AreEqual(ER3Engine.StNoRoad, e.StatusOf(hut.uid)["code"]);

        var d2 = new ER3PlanDraft(e);
        Assert.IsTrue(d2.AddMove(roadUid, 45, 56, 0), "move bridge back");
        var pv2 = d2.Preview();
        Assert.IsTrue(J.Bool(pv2, "ok"), J.Str(pv2, "deny_reason"));
        var newly = (List<object>)pv2["road_newly_connected"];
        Assert.IsTrue(newly.Exists(o => J.Int(J.Obj(o), "uid") == hut.uid), "reconnect previewed");
        Assert.IsTrue(J.Bool(d2.Commit(), "committed"));
        Assert.IsTrue(e.by_uid[hut.uid].accessible);
        Assert.IsTrue(e.routes.ContainsKey(hut.uid), "service restored");
        Assert.AreEqual(ER3Engine.StNormal, e.StatusOf(hut.uid)["code"]);
    }

    [Test]
    public void R1211_DayRollover_ResetsQuota_NgPlusTruePreserved()
    {
        var e = Flat(day: 9);
        RoadRow(e, 41, 55);
        var hut = e.Place("harbor_hut", 45, 58, active: true);
        e.EnsureComputed();
        e.moves_today = 1;
        var d = new ER3PlanDraft(e);
        Assert.IsTrue(d.AddMove(hut.uid, 45, 64, 0));
        var cm = d.Commit();
        Assert.IsTrue(J.Bool(cm, "committed"));
        Assert.AreEqual(0.05 * 83.0, e.last_move_fee, 1e-6);
        Assert.AreEqual(2, e.moves_today);
        int endT = e.day * 120 - 1;
        while (e.t < endT) e.Tick();
        e.Tick();
        Assert.AreEqual(10, e.day);
        Assert.AreEqual(0, e.moves_today, "next day refreshes the free move");
        var d2 = new ER3PlanDraft(e);
        Assert.IsTrue(d2.AddMove(hut.uid, 45, 70, 0));
        var pv = d2.Preview();
        Assert.IsTrue(J.Bool(pv, "ok"));
        Assert.AreEqual(0.0, J.Num(pv, "fee_total"), 1e-9, "new day first move free");
        Assert.IsTrue(J.Bool(d2.Commit(), "committed"));

        var ng = Flat(playthrough: 2);
        RoadRow(ng, 41, 55);
        var th = ng.Place("harbor_hut", 45, 58, is_true: true, active: true);
        var ts = ng.Place("stall", 51, 58, is_true: true, active: true);
        ng.EnsureComputed();
        Assert.IsNotNull(th); Assert.IsNotNull(ts);
        double f0 = ng.funds;
        var dn = new ER3PlanDraft(ng);
        Assert.IsTrue(dn.AddSwap(th.uid, ts.uid));
        var pvn = dn.Preview();
        Assert.IsTrue(J.Bool(pvn, "ok"), J.Str(pvn, "deny_reason"));
        Assert.AreEqual(0.05 * 69.0, J.Num(pvn, "fee_total"), 1e-6, "fee uses base cost of the moved true building");
        Assert.IsTrue(J.Bool(dn.Commit(), "committed"));
        Assert.IsTrue(ng.by_uid[th.uid].is_true && ng.by_uid[ts.uid].is_true, "true flags preserved");
        Assert.AreEqual(f0 - 0.05 * 69.0, ng.funds, 1e-6);
        var reload = ER3Engine.FromState(ng.ExportState(), EconomyR3Mode.Config, ng.map);
        Assert.IsTrue(reload.by_uid[th.uid].is_true && reload.by_uid[ts.uid].is_true);
        Assert.AreEqual(51, reload.by_uid[th.uid].x);
    }

    [Test]
    public void R1211_DraftNotPersisted_ReloadAfterConfirmMatches()
    {
        var e = Flat();
        RoadRow(e, 41, 55);
        var hut = e.Place("harbor_hut", 45, 58, active: true);
        e.EnsureComputed();
        string baseJson = StateJson(e);
        var d = new ER3PlanDraft(e);
        d.AddMove(hut.uid, 45, 64, 0);
        Assert.AreEqual(baseJson, StateJson(e), "draft never touches engine state");
        var reload0 = ER3Engine.FromState(e.ExportState(), EconomyR3Mode.Config, e.map);
        Assert.AreEqual(58, reload0.by_uid[hut.uid].y, "quit/reload mid-draft keeps original layout");
        Assert.AreEqual(0, reload0.moves_today);
        Assert.IsTrue(J.Bool(d.Commit(), "committed"));
        var reload1 = ER3Engine.FromState(e.ExportState(), EconomyR3Mode.Config, e.map);
        Assert.AreEqual(64, reload1.by_uid[hut.uid].y);
        Assert.AreEqual(e.funds, reload1.funds, 1e-6);
        Assert.AreEqual(e.moves_today, reload1.moves_today);
        Assert.AreEqual(e.move_fee_total, reload1.move_fee_total, 1e-6);
        Assert.AreEqual(e.FreeMovesLeft, reload1.FreeMovesLeft);
    }

    [Test]
    public void R1211_ComboAndRebate_OnConfirm_NotOnFailedPlan()
    {
        var e = Flat();
        RoadRow(e, 41, 67);
        var orchard = e.Place("orchard", 47, 58, active: true);
        var bakery = e.Place("bakery", 55, 58, active: true);
        var stallFar = e.Place("stall", 61, 70, active: true);
        e.EnsureComputed();
        Assert.IsNotNull(orchard); Assert.IsNotNull(bakery); Assert.IsNotNull(stallFar);
        Assert.AreEqual(0, e.combo_instances.Count);
        double cap0 = e.cap;
        var d = new ER3PlanDraft(e);
        // conflict first: would overlap orchard -> must not form combo nor pay anything
        Assert.IsTrue(d.AddMove(stallFar.uid, 47, 58, 0));
        Assert.IsFalse(J.Bool(d.Commit(), "ok"));
        Assert.AreEqual(0, e.combo_instances.Count, "failed plan grants no combo");
        Assert.AreEqual(0.0, e.r12_flow["combo_rebate"], 1e-9);
        Assert.AreEqual(cap0, e.cap, 1e-9);
        Assert.AreEqual(0, e.moves_today);
        Assert.IsTrue(d.Undo());
        Assert.IsTrue(d.AddMove(stallFar.uid, 63, 58, 0));
        var pv = d.Preview();
        Assert.IsTrue(J.Bool(pv, "ok"), J.Str(pv, "deny_reason"));
        var nc = (List<object>)pv["combos_new"];
        Assert.IsTrue(nc.Exists(o => J.Str(J.Obj(o), "id") == "sweet_corner"), "preview announces new combo");
        Assert.IsTrue(J.Bool(d.Commit(), "committed"));
        Assert.IsTrue(e.combo_instances.Exists(i => (string)i["combo"] == "sweet_corner"));
        Assert.AreEqual(cap0 + 30, e.cap, 1e-9);

        var e2 = Flat();
        RoadRow(e2, 41, 67);
        var farm = e2.Place("farm", 45, 58, active: true);
        var ranch = e2.Place("ranch", 49, 58, active: true);
        var marketFar = e2.Place("market", 61, 70, active: true);
        e2.EnsureComputed();
        double f0 = e2.funds;
        var d2 = new ER3PlanDraft(e2);
        Assert.IsTrue(d2.AddMove(marketFar.uid, 57, 58, 0));
        Assert.IsTrue(J.Bool(d2.Commit(), "committed"), "market moves into range");
        Assert.IsTrue(e2.combo_instances.Exists(i => (string)i["combo"] == "country_market"));
        double rebate = 0.10 * (69 + 690 + 759);
        Assert.AreEqual(rebate, e2.r12_flow["combo_rebate"], 1e-6, "rebate paid once on successful confirm");
        Assert.AreEqual(f0 - 0.10 * 0.0 - 0.0 + rebate, e2.funds, 1e-2, "first move free; rebate added");
    }

    [Test]
    public void R1211_PreviewMatchesCommit_And_StatusChanges()
    {
        var e = Flat();
        RoadRow(e, 41, 63);
        var hut = e.Place("harbor_hut", 45, 58, active: true);
        var stall = e.Place("stall", 51, 58, active: true);
        var hut2 = e.Place("harbor_hut", 55, 58, active: true);
        e.EnsureComputed();
        var d = new ER3PlanDraft(e);
        Assert.IsTrue(d.AddMove(hut.uid, 45, 70, 0)); // disconnects
        Assert.IsTrue(d.AddSwap(stall.uid, hut2.uid));
        var pv = d.Preview();
        Assert.IsTrue(J.Bool(pv, "ok"), J.Str(pv, "deny_reason"));
        var sc = (List<object>)pv["status_changes"];
        Assert.IsTrue(sc.Exists(o => J.Int(J.Obj(o), "uid") == hut.uid), "status change listed for disconnected hut");
        double fundsAfter = J.Num(pv, "funds_after");
        int moved = J.Int(pv, "moved_count");
        var sb = (Dictionary<string, object>)pv["summary_before"];
        var sa = (Dictionary<string, object>)pv["summary_after"];
        var cm = d.Commit();
        Assert.IsTrue(J.Bool(cm, "committed"), J.Str(cm, "deny_reason"));
        Assert.AreEqual(Math.Round(e.funds, 2), fundsAfter, 0.011, "preview funds match commit");
        Assert.AreEqual(moved, 3);
        Assert.AreEqual(ER3Engine.StNoRoad, e.StatusOf(hut.uid)["code"]);
        Assert.AreEqual(J.Int(sb, "pop"), e.TotalPop() - (J.Int(sa, "pop") - J.Int(sb, "pop")), "pop delta consistent");
        Assert.AreEqual(J.Int(sa, "routes_count"), e.routes.Count, "route count matches preview");
        double inc = 0, output = 0;
        foreach (var b in e.active_res) inc += b.b.income_ps * 60.0;
        foreach (var b in e.active_shop) inc += b.b.sales_ps * b.b.price * 60.0;
        foreach (var b in e.active_prod) if (b.b.cycle > 0) output += b.b.yield / b.b.cycle * 60.0;
        Assert.AreEqual(J.Num(sa, "income_per_min"), inc, 0.02, "income total matches preview");
        Assert.AreEqual(J.Num(sa, "output_per_min"), output, 0.02, "output total matches preview");
    }
}
