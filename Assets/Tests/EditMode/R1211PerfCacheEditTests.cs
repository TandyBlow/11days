using System;
using System.Collections.Generic;
using EconomyR3;
using NUnit.Framework;

// R12.1.1 preview cache: cached BFS/routes must match the legacy uncached reference step by step.
public class R1211PerfCacheEditTests
{
    static ER3Engine Flat(int w = 96, int h = 96)
    {
        var cells = new byte[w * h];
        var map = new ER3Map("flat_cache_test", 0, w, h, cells, 27, 52);
        var e = new ER3Engine(map, EconomyR3Mode.Config, playthrough: 1, init_fountain: true);
        e.day = 9;
        e.funds = 1e7;
        e.stock = 1e6;
        R124TestSupport.UnlockAll(e);
        return e;
    }

    static string Js(object o) => ER3Json.Write(o);

    static ER3Engine LegacyClone(ER3Engine e)
    {
        bool old = ER3Engine.PreviewCacheEnabled;
        ER3Engine.PreviewCacheEnabled = false;
        try
        {
            var st = (Dictionary<string, object>)ER3Json.Parse(ER3Json.Write(e.ExportState()));
            return ER3Engine.FromState(st, e.config, e.map);
        }
        finally { ER3Engine.PreviewCacheEnabled = old; }
    }

    static void AssertSameState(ER3Engine e, string label)
    {
        e.EnsureComputed();
        var r = LegacyClone(e);
        Assert.AreEqual(Js(r.ExportState()), Js(e.ExportState()), label + ": cached engine state differs from full recompute");
    }

    static void AssertSamePreview(ER3Engine e, string bid, int x, int y, string label)
    {
        var a = e.PreviewPlace(bid, x, y);
        var b = e.PreviewPlaceLegacy(bid, x, y);
        Assert.AreEqual(Js(b), Js(a), label + ": place preview differs from legacy");
    }

    static void AssertSameMovePreview(ER3Engine e, int uid, int x, int y, string label)
    {
        var a = e.PreviewMove(uid, x, y);
        var b = e.PreviewMoveLegacy(uid, x, y);
        Assert.AreEqual(Js(b), Js(a), label + ": move preview differs from legacy");
    }

    static ER3Engine RowTown(bool withBridge, out ER3Building stall, out List<ER3Building> huts, out ER3Building bridge)
    {
        var e = Flat();
        // every road cell is rooted so the test isolates route topology from the plaza
        e.config.rules.require_fountain_root = false;
        for (int x = 4; x <= 40; x += 2)
            if (withBridge || x != 20) e.Place("road", x, 10, quiet: true);
        stall = e.Place("stall", 6, 12, active: true);
        huts = new List<ER3Building>();
        foreach (int x in new[] { 10, 14, 18, 22, 26 })
            huts.Add(e.Place("harbor_hut", x, 12, active: true));
        bridge = null;
        foreach (var b in e.buildings) if (b.is_road && b.x == 20 && b.y == 10) bridge = b;
        e.EnsureComputed();
        return e;
    }

    [Test]
    public void R1211_Cache_BridgeCutAndReconnect_MatchesLegacy()
    {
        bool oldRoot = EconomyR3Mode.Config.rules.require_fountain_root;
        try
        {
        var e = RowTown(true, out var stall, out var huts, out var bridge);
        Assert.IsNotNull(stall); Assert.IsNotNull(bridge);
        foreach (var h in huts) Assert.IsTrue(e.routes.ContainsKey(h.uid), "hut routed before cut uid=" + h.uid + " x=" + h.x + " acc=" + h.accessible + " stallAcc=" + stall.accessible + " routes=" + e.routes.Count + " root=" + EconomyR3Mode.Config.rules.require_fountain_root);
        AssertSamePreview(e, "harbor_hut", 6, 16, "warm cache");

        // cut bridge: right-side huts lose routes
        var right = huts[huts.Count - 1];
        e.Demolish(bridge.uid, true);
        e.EnsureComputed();
        Assert.IsFalse(e.routes.ContainsKey(right.uid), "right side disconnected after bridge cut");
        Assert.IsTrue(e.routes.ContainsKey(huts[0].uid), "left side still served");
        AssertSameState(e, "after bridge cut");
        AssertSamePreview(e, "harbor_hut", 6, 16, "after cut");
        AssertSameMovePreview(e, huts[0].uid, 6, 16, "after cut move preview");

        // reconnect: place the bridge road back
        var again = e.Place("road", 20, 10, quiet: true);
        Assert.IsNotNull(again);
        e.EnsureComputed();
        Assert.IsTrue(e.routes.ContainsKey(right.uid), "route restored after reconnect");
        Assert.AreEqual(stall.uid, e.routes[right.uid][0][1]);
        AssertSameState(e, "after reconnect");
        AssertSamePreview(e, "harbor_hut", 6, 16, "after reconnect");
        }
        finally { EconomyR3Mode.Config.rules.require_fountain_root = oldRoot; }
    }

    [Test]
    public void R1211_Cache_ShopCompetition_MatchesLegacy()
    {
        bool oldRoot = EconomyR3Mode.Config.rules.require_fountain_root;
        try
        {
        var e = RowTown(true, out var stallA, out var huts, out var bridge);
        var stallB = e.Place("stall", 38, 12, active: true);
        Assert.IsNotNull(stallB, "second shop placed in free gap");
        e.funds = 1e7;
        e.EnsureComputed();
        var mid = huts[4];
        Assert.IsTrue(e.routes[mid.uid].Count >= 2, "middle hut sees both shops");
        AssertSamePreview(e, "harbor_hut", 6, 16, "warm competition cache");

        // move the right shop next to the left end: route weights/order must refresh and match legacy
        var mv = e.PreviewMove(stallB.uid, 8, 12);
        Assert.IsTrue(J.Bool(mv, "ok"), J.Str(mv, "deny_reason"));
        AssertSameMovePreview(e, stallB.uid, 8, 12, "shop competition move preview");
        Assert.IsTrue(e.Move(stallB.uid, 8, 12));
        e.EnsureComputed();
        AssertSameState(e, "after shop move");
        AssertSameMovePreview(e, stallB.uid, 38, 12, "second shop move preview");
        Assert.IsTrue(e.Move(stallB.uid, 38, 12));
        e.EnsureComputed();
        AssertSameState(e, "after second shop move");
        AssertSamePreview(e, "stall", 40, 12, "place preview after shop moves");
        }
        finally { EconomyR3Mode.Config.rules.require_fountain_root = oldRoot; }
    }

    [Test]
    public void R1211_Cache_StockChange_StatusAndPreview_MatchesLegacy()
    {
        bool oldRoot = EconomyR3Mode.Config.rules.require_fountain_root;
        try
        {
        var e = RowTown(true, out var stall, out var huts, out var bridge);
        var hut = huts[0];
        AssertSamePreview(e, "harbor_hut", 6, 16, "warm stock cache");
        Assert.AreEqual(ER3Engine.StNormal, e.StatusOf(hut.uid)["code"]);
        Assert.AreEqual(ER3Engine.StNormal, e.StatusOf(stall.uid)["code"]);

        e.stock = 0;
        e.EnsureComputed();
        Assert.AreEqual(ER3Engine.StOutOfStock, e.StatusOf(hut.uid)["code"], "residence out of stock");
        Assert.AreEqual(ER3Engine.StOutOfStock, e.StatusOf(stall.uid)["code"], "shop out of stock");
        AssertSamePreview(e, "harbor_hut", 6, 16, "preview with empty stock");
        AssertSameMovePreview(e, hut.uid, 6, 16, "move preview with empty stock");
        AssertSameState(e, "empty stock");

        var d = new ER3PlanDraft(e);
        d.AddMove(hut.uid, 6, 16, 0);
        var cachedPlan = d.Preview();
        bool old = ER3Engine.PreviewCacheEnabled;
        ER3Engine.PreviewCacheEnabled = false;
        Dictionary<string, object> legacyPlan;
        try { legacyPlan = d.Preview(); } finally { ER3Engine.PreviewCacheEnabled = old; }
        Assert.AreEqual(Js(legacyPlan), Js(cachedPlan), "plan preview with empty stock differs from legacy");

        e.stock = 1e6;
        e.EnsureComputed();
        Assert.AreEqual(ER3Engine.StNormal, e.StatusOf(hut.uid)["code"], "restock restores status");
        AssertSamePreview(e, "harbor_hut", 6, 16, "preview after restock");
        }
        finally { EconomyR3Mode.Config.rules.require_fountain_root = oldRoot; }
    }

    [Test]
    public void R1211_Cache_RandomOps_StepByStep_MatchesFullRecompute()
    {
        bool oldRoot = EconomyR3Mode.Config.rules.require_fountain_root;
        EconomyR3Mode.Config.rules.require_fountain_root = false;
        bool oldCache = ER3Engine.PreviewCacheEnabled;
        ER3Engine.PreviewCacheEnabled = true;
        try
        {
            var e = Flat(100, 130);
            var rng = new Random(1211);
            var bids = new[] { "harbor_hut", "stall", "farm", "grocery", "harbor_hut", "stall", "farm", "grocery" };
            for (int row = 0; row < 8; row++)
            {
                int ry = 6 + row * 8;
                for (int x = 4; x <= 92; x += 2) e.Place("road", x, ry, quiet: true);
            }
            for (int row = 0; row < 8; row++)
            {
                int by = 8 + row * 8;
                for (int x = 4; x <= 88; x += 4)
                    e.Place(bids[(row * 7 + x / 4) % bids.Length], x, by, active: true, quiet: true);
            }
            e.EnsureComputed();
            Assert.Greater(e.buildings.Count, 150, "town seeded");

            var free = new[] { "harbor_hut", "stall", "farm", "grocery", "flower_shop" };
            for (int step = 0; step < 30; step++)
            {
                int op = rng.Next(6);
                if (op == 0 || op == 1)
                {
                    string bid = free[rng.Next(free.Length)];
                    int x = 4 + rng.Next(86), y = 2 + rng.Next(120);
                    AssertSamePreview(e, bid, x, y, "step " + step + " place");
                }
                else if (op == 2)
                {
                    var list = e.buildings.FindAll(b => !b.is_gift && !b.is_road && b.bid != "fountain");
                    var b = list[rng.Next(list.Count)];
                    int x = 4 + rng.Next(86), y = 2 + rng.Next(120);
                    AssertSameMovePreview(e, b.uid, x, y, "step " + step + " move");
                }
                else if (op == 3)
                {
                    var list = e.buildings.FindAll(b => !b.is_gift && b.bid != "fountain");
                    var b = list[rng.Next(list.Count)];
                    if (b.is_road) e.Demolish(b.uid, true);
                    else e.Demolish(b.uid, true);
                }
                else if (op == 4)
                {
                    string bid = step % 3 == 0 ? "road" : free[rng.Next(free.Length)];
                    int x = 4 + rng.Next(86), y = 2 + rng.Next(120);
                    e.funds = 1e7;
                    e.Place(bid, x, y, quiet: true, active: bid != "road");
                }
                else
                {
                    var list = e.buildings.FindAll(b => !b.is_gift && !b.is_road && b.bid != "fountain");
                    if (list.Count >= 2)
                    {
                        var a = list[rng.Next(list.Count)];
                        var c = list[rng.Next(list.Count)];
                        var d = new ER3PlanDraft(e);
                        if (step % 2 == 0) d.AddSwap(a.uid, c.uid);
                        else { d.AddMove(a.uid, 4 + rng.Next(86), 2 + rng.Next(120), 0); d.AddMove(c.uid, 4 + rng.Next(86), 2 + rng.Next(120), 0); }
                        var cached = d.Preview();
                        bool prev = ER3Engine.PreviewCacheEnabled;
                        ER3Engine.PreviewCacheEnabled = false;
                        Dictionary<string, object> legacy;
                        try { legacy = d.Preview(); } finally { ER3Engine.PreviewCacheEnabled = prev; }
                        Assert.AreEqual(Js(legacy), Js(cached), "step " + step + " plan preview");
                        if (J.Bool(cached, "ok"))
                        {
                            var cm = d.Commit();
                            Assert.IsTrue(J.Bool(cm, "committed"));
                        }
                    }
                }
                AssertSameState(e, "step " + step + " op " + op);
            }
        }
        finally
        {
            EconomyR3Mode.Config.rules.require_fountain_root = oldRoot;
            ER3Engine.PreviewCacheEnabled = oldCache;
        }
    }
}
