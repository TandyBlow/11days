using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using EconomyR3;
using NUnit.Framework;
using UnityEngine;

public class EconomyR3EditTests
{
    static string FixturePath(string name)
    {
        string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        return Path.Combine(root, "Tools", "EconomyR3", "fixtures", "realmap", name);
    }

    static void AssertTree(object exp, object act, string path, double tol)
    {
        if (exp == null || act == null)
        {
            Assert.IsTrue(exp == null && act == null, path + " null mismatch");
            return;
        }
        if (exp is bool || act is bool || exp is string || act is string)
        {
            Assert.AreEqual(exp, act, path);
            return;
        }
        if (exp is IDictionary || act is IDictionary)
        {
            Assert.IsInstanceOf<IDictionary>(exp, path);
            Assert.IsInstanceOf<IDictionary>(act, path);
            IDictionary ed = (IDictionary)exp;
            IDictionary ad = (IDictionary)act;
            var ek = ed.Keys.Cast<object>().Select(k => k.ToString()).OrderBy(k => k, StringComparer.Ordinal).ToList();
            var ak = ad.Keys.Cast<object>().Select(k => k.ToString()).OrderBy(k => k, StringComparer.Ordinal).ToList();
            CollectionAssert.AreEqual(ek, ak, path + " keys");
            foreach (string k in ek) AssertTree(ed[k], ad[k], path + "." + k, tol);
            return;
        }
        if (exp is IList || act is IList)
        {
            Assert.IsInstanceOf<IList>(exp, path);
            Assert.IsInstanceOf<IList>(act, path);
            IList el = (IList)exp;
            IList al = (IList)act;
            Assert.AreEqual(el.Count, al.Count, path + " count");
            for (int i = 0; i < el.Count; i++) AssertTree(el[i], al[i], path + "[" + i + "]", tol);
            return;
        }
        double de = Convert.ToDouble(exp, CultureInfo.InvariantCulture);
        double da = Convert.ToDouble(act, CultureInfo.InvariantCulture);
        // 3 位小数取整的 *_by_type 映射：两引擎浮点累加末位差可跨舍入边界，容差为 1 个末位
        double eff = path.IndexOf("_by_type.", StringComparison.Ordinal) >= 0 ? Math.Max(tol, 0.0011) : tol;
        Assert.LessOrEqual(Math.Abs(de - da), eff, path + " exp=" + de + " act=" + da);
    }

    static ER3Engine NewEngine(int playthrough, Dictionary<string, object> setup = null)
    {
        var e = new ER3Engine(EconomyR3Mode.RealMap, EconomyR3Mode.Config, playthrough: playthrough, init_fountain: true);
        e.tick_log_enabled = true;
        e.tick_log = new List<double[]>();
        e.snapshot_days = true;
        if (setup != null)
        {
            if (setup.ContainsKey("funds"))
            {
                e.funds = J.Num(setup, "funds");
                e.day_stats["start_funds"] = e.funds;
            }
            if (setup.ContainsKey("stock"))
            {
                e.stock = J.Num(setup, "stock");
                e.day_stats["start_stock"] = e.stock;
            }
            e.min_entry = e.MinEntryCost();
            e.EnsureComputed();
        }
        return e;
    }

    static ER3Engine ReplayFixture(string file, out Dictionary<string, object> fx)
    {
        string path = FixturePath(file);
        Assert.IsTrue(File.Exists(path), "fixture missing: " + path);
        fx = J.Obj(ER3Json.Parse(File.ReadAllText(path)));
        var map = ER3Map.FromJson(J.Obj(fx, "map"));
        var cfg = EconomyR3Mode.Config;
        var e = new ER3Engine(map, cfg, playthrough: J.Int(fx, "playthrough", 1), init_fountain: true);
        e.tick_log_enabled = true;
        e.tick_log = new List<double[]>();
        e.snapshot_days = true;
        var setup = J.Obj(fx, "setup");
        if (setup != null)
        {
            if (setup.ContainsKey("funds")) { e.funds = J.Num(setup, "funds"); e.day_stats["start_funds"] = e.funds; }
            if (setup.ContainsKey("stock")) { e.stock = J.Num(setup, "stock"); e.day_stats["start_stock"] = e.stock; }
            e.min_entry = e.MinEntryCost();
            e.EnsureComputed();
        }
        var acts = J.Arr(fx, "actions") ?? new List<object>();
        int ai = 0;
        int totalTicks = J.Int(fx, "ticks", 1080);
        for (int t = 0; t < totalTicks; t++)
        {
            while (ai < acts.Count && J.Int(J.Obj(acts[ai]), "t") == e.t)
            {
                Assert.IsTrue(e.ApplyAction(J.Obj(acts[ai])), "action failed idx=" + ai);
                ai++;
            }
            e.Tick();
        }
        Assert.AreEqual(acts.Count, ai, "not all actions applied");
        return e;
    }

    static void AssertFixtureParity(string file)
    {
        // Python 参考局只覆盖旧按天解锁与自动经营，关闭 R12.4 成长规则做纯经营对账
        var cfg = EconomyR3Mode.Config;
        var oldProg = cfg.prog;
        cfg.prog = null;
        try { AssertFixtureParityInner(file); }
        finally { cfg.prog = oldProg; }
    }

    static void AssertFixtureParityInner(string file)
    {
        var e = ReplayFixture(file, out var fx);
        var exp = J.Obj(fx, "expected");
        var expTicks = J.Arr(exp, "ticks");
        Assert.AreEqual(expTicks.Count, e.tick_log.Count, "tick_log rows");
        double maxTickDiff = 0;
        for (int t = 0; t < expTicks.Count; t++)
        {
            var row = J.Arr(expTicks[t]);
            var act = e.tick_log[t];
            Assert.AreEqual(row.Count, act.Length, "tick row width t=" + t);
            Assert.AreEqual((int)J.Num(row[0]), t, "tick index");
            for (int i = 0; i < row.Count; i++)
            {
                double d = Math.Abs(J.Num(row[i]) - act[i]);
                if (d > maxTickDiff) maxTickDiff = d;
                Assert.LessOrEqual(d, 0.0011, "tick t=" + t + " field=" + i + " exp=" + J.Num(row[i]) + " act=" + act[i]);
            }
        }
        var dailyAct = e.daily.Cast<object>().ToList();
        AssertTree(J.Arr(exp, "daily"), dailyAct, "daily", 1e-6);
        var sumAct = e.FinalizeGame();
        // R12.1: summary aggregates rounded to 2dp can sit on a rounding boundary (float-rounding class).
        AssertTree(J.Obj(exp, "summary"), sumAct, "summary", 0.011);
        Debug.Log("[R3Edit] " + file + " ticks=" + e.tick_log.Count + " maxTickDiff=" + maxTickDiff.ToString("0.######", CultureInfo.InvariantCulture) + " finalFunds=" + e.funds);
    }

    [Test]
    public void Config_MatchesR2Rec()
    {
        var cfg = EconomyR3Mode.Config;
        CollectionAssert.IsEmpty(cfg.Validate(), "config validate errors");
        Assert.AreEqual(32, cfg.buildings.Count, "building defs");
        Assert.AreEqual(31, cfg.buildings.Count(b => !b.gift), "buildable defs");
        Assert.AreEqual(32, cfg.decorations.Count, "R61 decoration defs");
        Assert.AreEqual(4, cfg.crops.Count, "crops");
        Assert.AreEqual(16, cfg.buildings.Count(b => b.true_eligible), "true eligible");
        CollectionAssert.AreEquivalent(new[] { "wheat", "carrot", "tomato", "pumpkin" }, cfg.crops.Select(c => c.id).ToArray());
        Assert.IsTrue(cfg.byId["fountain"].gift);
        Assert.AreEqual(1, cfg.byId["fountain"].limit);
        Assert.IsTrue(cfg.byId["heart_of_sea"].ng_only);
        Assert.AreEqual(7, cfg.byId["heart_of_sea"].day);
        Assert.AreEqual(4830.0, cfg.byId["heart_of_sea"].cost, 1e-9);
        Assert.AreEqual(1, cfg.byId["heart_of_sea"].limit);
        Assert.AreEqual(2, cfg.byId["road"].w);
        Assert.AreEqual(2, cfg.byId["road"].h);
        Assert.AreEqual(5.0, cfg.byId["road"].cost, 1e-9);
        Assert.AreEqual(120.0, cfg.rules.day_seconds, 1e-9);
        Assert.AreEqual(9, cfg.rules.days);
        Assert.AreEqual(6, cfg.rules.coast_range);
        Assert.AreEqual(5.0, cfg.rules.build_time, 1e-9);
        Assert.AreEqual(1.0, cfg.rules.stall_build_time, 1e-9);
        Assert.AreEqual(1.15, cfg.rules.ng_mult, 1e-9);
    }

    [Test]
    public void Database_HasAll32WithPrefabsAndLogicalFootprints()
    {
        var cfg = EconomyR3Mode.Config;
        var db = EconomyR3Mode.Database;
        Assert.IsNotNull(db);
        Assert.AreEqual(64, db.allBuildings.Count, "database entries (32 base + 32 R61 decorations)");
        foreach (var def in cfg.buildings.Concat(cfg.decorations))
        {
            var bd = db.allBuildings.FirstOrDefault(x => x != null && x.name == def.id);
            Assert.IsNotNull(bd, "missing BuildingData " + def.id);
            Assert.IsNotNull(bd.prefab, "missing prefab " + def.id);
            Assert.AreEqual(def.w, bd.width, def.id + " logical width");
            Assert.AreEqual(def.h, bd.height, def.id + " logical height");
        }
        var rawFence = Resources.Load<BuildingData>("R61/Buildings/r61_fence_white");
        Assert.IsNotNull(rawFence);
        Assert.AreEqual(0, rawFence.cost, "freebuild raw asset cost stays 0");
        Assert.AreEqual(1, rawFence.unlockDay, "freebuild raw asset day stays 1");
    }

    [Test]
    public void DecorationTempConfig_MatchesTableAndRotatesSaveRestore()
    {
        var cfg = EconomyR3Mode.Config;
        Assert.AreEqual(55, cfg.byId["r61_rose_arch"].cost);
        Assert.AreEqual(2, cfg.byId["r61_rose_arch"].day);
        Assert.AreEqual(110, cfg.byId["r61_wisteria_trellis"].cost);
        Assert.AreEqual(4, cfg.byId["r61_wisteria_trellis"].day);
        Assert.AreEqual(7, cfg.byId["r61_fence_white"].cost);
        Assert.AreEqual(1, cfg.byId["r61_fence_white"].day);
        Assert.AreEqual(14, cfg.byId["r61_stone_wall"].cost);
        Assert.AreEqual(2, cfg.byId["r61_stone_wall"].day);
        Assert.AreEqual(262, cfg.byId["r61_koi_pool"].cost);
        Assert.AreEqual(6, cfg.byId["r61_koi_pool"].day);
        Assert.IsTrue(cfg.byId["r61_koi_pool"].swap_footprint);
        Assert.IsTrue(cfg.byId["r61_koi_pool"].no_tower);
        foreach (var d in cfg.decorations)
        {
            Assert.IsFalse(d.true_eligible);
            Assert.IsFalse(cfg.byId.ContainsKey(d.id + "_True"));
            Assert.AreEqual(0, EconomyR3Text.DefenseIntegration(d).StartsWith("pending") ? 1 : 0, d.id);
            Assert.IsFalse(EconomyR3Text.ListEffect(d).Contains("景观 +0"));
        }
        var map = EconomyR3Mode.RealMap;
        var e = new ER3Engine(map, cfg, playthrough: 1, init_fountain: true);
        e.day = 6;
        e.funds = 100000;
        R124TestSupport.UnlockAll(e);
        int fx = -1, fy = -1;
        for (int y = 0; y < map.h && fx < 0; y++)
            for (int x = 0; x < map.w; x++)
                if (e.CanPlace("r61_koi_pool", x, y, -1, 0)) { fx = x; fy = y; break; }
        Assert.GreaterOrEqual(fx, 0, "no legal 3x2 placement");
        var placed = e.Place("r61_koi_pool", fx, fy, rot: 0);
        Assert.IsNotNull(placed);
        Assert.AreEqual(3, placed.w);
        Assert.AreEqual(2, placed.h);
        Assert.AreEqual(0, placed.rot);
        var st = e.ExportState();
        var restored = ER3Engine.FromState(st, cfg, map);
        var rb = restored.by_uid[placed.uid];
        Assert.AreEqual(3, rb.w);
        Assert.AreEqual(2, rb.h);
        Assert.AreEqual(0, rb.rot);
        int tx = -1, ty = -1;
        for (int y = 0; y < map.h && tx < 0; y++)
            for (int x = 0; x < map.w; x++)
                if (restored.CanPlace("r61_koi_pool", x, y, placed.uid, 1)) { tx = x; ty = y; break; }
        Assert.GreaterOrEqual(tx, 0, "no legal rotated placement");
        Assert.IsTrue(restored.Move(placed.uid, tx, ty, rot: 1), "rotate+move failed");
        rb = restored.by_uid[placed.uid];
        Assert.AreEqual(2, rb.w);
        Assert.AreEqual(3, rb.h);
        Assert.AreEqual(1, rb.rot);
        Assert.AreEqual(placed.uid, restored.occ[(ty + 2) * map.w + tx + 1], "rotated footprint must occupy swapped cells");
        var st2 = restored.ExportState();
        var restored2 = ER3Engine.FromState(st2, cfg, map);
        Assert.AreEqual(1, restored2.by_uid[placed.uid].rot);
        Assert.AreEqual(2, restored2.by_uid[placed.uid].w);
        Assert.AreEqual(3, restored2.by_uid[placed.uid].h);
    }

    [Test]
    public void DecorationFountainFootprint_All32BoundaryInteriorAndRotated()
    {
        var cfg = EconomyR3Mode.Config;
        var map = EconomyR3Mode.RealMap;
        Assert.AreEqual(0, FountainZone.BoundaryCells.Length, "boundary cells retired");
        Assert.Greater(FountainZone.InteriorCells.Length, 300, "plaza cells");
        var e = new ER3Engine(map, cfg, playthrough: 1, init_fountain: true);
        e.day = 6;
        e.funds = 1000000;
        foreach (var d in cfg.decorations)
        {
            for (int rot = 0; rot <= 1; rot++)
            {
                ER3Engine.Footprint(d, rot, out int w, out int h);
                Vector2Int inner = FountainZone.InteriorCells[0];
                Assert.IsTrue(FountainZone.HitsInterior(inner.x, inner.y, w, h), d.id + " rot" + rot + " must hit plaza");
                Assert.IsFalse(e.CanPlace(d.id, inner.x, inner.y, -1, rot), d.id + " rot" + rot + " plaza must be denied");
            }
        }
        var ones = cfg.decorations.Where(d => d.w == 1 && d.h == 1).ToList();
        Assert.Greater(ones.Count, 0, "1x1 decorations");
        foreach (var d in ones)
        {
            foreach (var cell in FountainZone.InteriorCells)
            {
                Assert.IsTrue(FountainZone.HitsInterior(cell.x, cell.y, 1, 1), d.id + " plaza must hit");
                Assert.IsFalse(e.CanPlace(d.id, cell.x, cell.y, -1, 0), d.id + " must not place on plaza " + cell.x + "," + cell.y);
            }
        }
        foreach (var d in cfg.decorations.Where(x => x.swap_footprint))
        {
            ER3Engine.Footprint(d, 0, out int w0, out int h0);
            ER3Engine.Footprint(d, 1, out int w1, out int h1);
            bool found = false;
            foreach (var inner in FountainZone.InteriorCells)
            {
                for (int oy = -h1; oy <= 1 && !found; oy++)
                    for (int ox = -w1; ox <= 1 && !found; ox++)
                    {
                        int x = inner.x + ox, y = inner.y + oy;
                        if (FountainZone.HitsInterior(x, y, w0, h0)) continue;
                        if (!FountainZone.HitsInterior(x, y, w1, h1)) continue;
                        if (e.CanPlace(d.id, x, y, -1, 0) && !e.CanPlace(d.id, x, y, -1, 1))
                        {
                            found = true;
                            break;
                        }
                    }
            }
            Assert.IsTrue(found, d.id + " rotated footprint must cross fountain boundary and be denied");
        }
    }

    [Test]
    public void RealMap_MatchesR55HashCountsAndFountain()
    {
        var map = EconomyR3Mode.RealMap;
        Assert.AreEqual("0ea767c63fd0", map.terrainHash);
        Assert.AreEqual(100, map.w);
        Assert.AreEqual(130, map.h);
        int land = 0, shallow = 0, sea = 0, rock = 0;
        foreach (byte c in map.cells)
        {
            if (c == ER3Map.LAND) land++;
            else if (c == ER3Map.SHALLOW) shallow++;
            else if (c == ER3Map.SEA) sea++;
            else if (c == ER3Map.ROCK) rock++;
        }
        Assert.AreEqual(5073, land);
        Assert.AreEqual(1001, shallow);
        Assert.AreEqual(2790, sea);
        Assert.AreEqual(4136, rock);
        Assert.AreEqual(27, map.fountainX);
        Assert.AreEqual(52, map.fountainY);
        Assert.AreEqual(13000, land + shallow + sea + rock);
    }

    [Test]
    public void Engine_PlacementFountainRoadDisconnectExplainAndCrops()
    {
        var cfg = EconomyR3Mode.Config;
        var e = new ER3Engine(EconomyR3Mode.RealMap, cfg, playthrough: 1, init_fountain: true);
        Assert.AreEqual(800.0, e.funds, 1e-9);
        Assert.AreEqual(120.0, e.stock, 1e-9);
        Assert.AreEqual(1, e.buildings.Count);
        Assert.AreEqual("fountain", e.fountain.bid);
        Assert.AreEqual(1, e.fountain.uid);
        Assert.AreEqual(1, e.fountain.state);
        Assert.AreEqual(400.0, e.InventoryCap(), 1e-9);

        foreach (int ax in new[] { 15, 17, 19 })
        {
            var r = e.Place("road", ax, 54);
            Assert.IsNotNull(r, "road place failed x=" + ax);
            Assert.AreEqual(1, r.state);
        }
        Assert.IsNotNull(e.Place("road", 19, 56), "second plaza-edge road");
        var harbor = e.Place("harbor_hut", 15, 50);
        Assert.IsNotNull(harbor);
        Assert.AreEqual(0, harbor.state);
        Assert.AreEqual(5.0, harbor.finish_at, 1e-9);
        Assert.AreEqual(83.0, harbor.paid, 1e-9);

        var stall = e.Place("stall", 19, 58);
        Assert.IsNotNull(stall);
        Assert.AreEqual(0, stall.state);
        Assert.AreEqual(1.0, stall.finish_at, 1e-9);

        var farm = e.Place("farm", 10, 60);
        Assert.IsNotNull(farm);
        Assert.AreEqual("wheat", farm.crop);
        Assert.IsTrue(e.SetCrop(farm.uid, "carrot"));
        Assert.AreEqual("carrot", farm.crop);
        Assert.IsFalse(e.SetCrop(farm.uid, "banana"));

        Assert.AreEqual(800.0 - 4 * 5 - 83 - 69 - 69, e.funds, 1e-9);
        e.EnsureComputed();
        Assert.IsTrue(harbor.accessible, "harbor should touch root road");
        Assert.IsTrue(stall.accessible, "stall should touch root road");

        e.Run(6);
        Assert.AreEqual(1, harbor.state);
        Assert.AreEqual(1, stall.state);
        e.EnsureComputed();
        Assert.GreaterOrEqual(e.TotalPop(), 6);

        var exHarbor = e.ExplainBuilding(harbor.uid);
        Assert.IsNotNull(exHarbor);
        Assert.AreEqual("residence", J.Str(exHarbor, "cat"));
        var terms = J.Arr(exHarbor, "terms");
        Assert.AreEqual(10, terms.Count, "residence explain terms");
        var baseTerm = J.Obj(terms[0]);
        Assert.AreEqual("base", J.Str(baseTerm, "key"));
        Assert.AreEqual(24.0, J.Num(baseTerm, "per_min"), 1e-9);
        bool fountainSource = false;
        foreach (var to in terms)
        {
            var term = J.Obj(to);
            if (term.TryGetValue("source_uids", out object sv) && sv is IEnumerable src)
                foreach (object u in src)
                    if ((int)J.Num(u) == e.fountain.uid) fountainSource = true;
        }
        Assert.IsTrue(fountainSource, "fountain must appear in residence source_uids");

        var exStall = e.ExplainBuilding(stall.uid);
        Assert.IsNotNull(exStall);
        Assert.AreEqual("commerce", J.Str(exStall, "cat"));
        Assert.IsTrue(J.Bool(exStall, "accessible"));
        Assert.AreEqual(9, J.Arr(exStall, "terms").Count, "commerce explain terms");
        Assert.Greater(J.Num(exStall, "price"), 10.0 - 1e-9);
        Assert.Greater(J.Num(exStall, "sales_per_min"), 0.0);

        var bridge = e.buildings.First(b => b.is_road && b.x == 19 && b.y == 54);
        double before = e.funds;
        double refund = e.Demolish(bridge.uid);
        Assert.AreEqual(5.0, refund, 1e-9, "road full refund");
        Assert.AreEqual(before + 5.0, e.funds, 1e-9);
        e.EnsureComputed();
        Assert.IsFalse(harbor.accessible, "disconnected harbor must lose road access");
        Assert.IsTrue(stall.accessible, "stall still rooted via its own road");

        var rebuilt = e.Place("road", 19, 54);
        Assert.IsNotNull(rebuilt);
        e.EnsureComputed();
        Assert.IsTrue(harbor.accessible, "reconnected harbor must regain road access");
        Assert.IsTrue(stall.accessible, "reconnected stall must regain road access");
        Assert.IsTrue(e.buildings.Any(b => b.is_road && b.x == 19 && b.y == 54), "rebuilt road present");
    }

    [Test]
    public void Engine_GeometryHelpers_RectEdgeDistance()
    {
        ER3Engine.RectGap(0, 0, 2, 2, 2, 0, 2, 2, out int gx, out int gy);
        Assert.AreEqual(0, gx);
        Assert.AreEqual(0, gy);
        Assert.IsTrue(ER3Engine.SharedEdge(0, 0, 2, 2, 2, 0, 2, 2));
        Assert.IsFalse(ER3Engine.SharedEdge(0, 0, 2, 2, 2, 2, 2, 2), "corner touch is not shared edge");
        Assert.IsFalse(ER3Engine.SharedEdge(0, 0, 2, 2, 3, 0, 2, 2));
        ER3Engine.RectGap(0, 0, 2, 2, 3, 5, 2, 2, out gx, out gy);
        Assert.AreEqual(1, gx);
        Assert.AreEqual(3, gy);
        Assert.AreEqual(Math.Sqrt(10.0), ER3Engine.RectDist(0, 0, 2, 2, 3, 5, 2, 2), 1e-9);
    }

    [Test]
    public void Engine_NgPlusTrueCostAndUnlockRules()
    {
        var cfg = EconomyR3Mode.Config;
        var p1 = new ER3Engine(EconomyR3Mode.RealMap, cfg, playthrough: 1, init_fountain: true);
        Assert.IsFalse(p1.ng);
        Assert.IsFalse(p1.TrueAllowed("harbor_hut"));
        Assert.IsNull(p1.UnitCost("harbor_hut", true));
        Assert.AreEqual(83.0, p1.UnitCost("harbor_hut", false).Value, 1e-9);
        Assert.IsFalse(p1.Unlocked("well"), "R12.4: well needs Lv3 + quest 街坊");
        p1.xp = 25; p1.quests_done.Add("neighbors"); p1.UpdateProgression();
        Assert.IsTrue(p1.Unlocked("well"), "well opens once level and quest are met");
        p1.xp = 100; p1.quests_done.Add("prosperity");
        Assert.IsFalse(p1.Unlocked("heart_of_sea"), "heart must stay locked in playthrough 1");

        var p2 = new ER3Engine(EconomyR3Mode.RealMap, cfg, playthrough: 2, init_fountain: true);
        Assert.IsTrue(p2.ng);
        foreach (var d in cfg.buildings)
        {
            bool eligible = d.true_eligible && (d.cat == "residence" || d.cat == "commerce") && !d.gift;
            Assert.AreEqual(eligible, p2.TrueAllowed(d.id), d.id + " TrueAllowed");
            if (eligible)
            {
                double expected = Math.Floor(d.cost * cfg.rules.ng_mult + 0.5);
                Assert.AreEqual(expected, p2.UnitCost(d.id, true).Value, 1e-9, d.id + " true cost");
                Assert.AreEqual((double)d.cost, p2.UnitCost(d.id, false).Value, 1e-9, d.id + " normal cost unchanged in NG+");
            }
            else
            {
                Assert.IsNull(p2.UnitCost(d.id, true), d.id + " true cost must be null");
            }
        }
        Assert.AreEqual(95.0, p2.UnitCost("harbor_hut", true).Value, 1e-9);
        Assert.AreEqual(83.0, p2.UnitCost("harbor_hut", false).Value, 1e-9);
        Assert.IsFalse(p2.Unlocked("heart_of_sea"), "heart locked before progress");
        p2.xp = 99; p2.quests_done.Add("prosperity");
        Assert.IsFalse(p2.Unlocked("heart_of_sea"), "needs Lv6 (100 xp)");
        p2.xp = 100;
        Assert.IsTrue(p2.Unlocked("heart_of_sea"));
    }

    [Test]
    public void Engine_StateRoundTrip_ContinuesIdentically()
    {
        var cfg = EconomyR3Mode.Config;
        var map = EconomyR3Mode.RealMap;
        var e = new ER3Engine(map, cfg, playthrough: 1, init_fountain: true);
        for (int ax = 15; ax <= 19; ax += 2) Assert.IsNotNull(e.Place("road", ax, 54));
        Assert.IsNotNull(e.Place("road", 19, 56));
        Assert.IsNotNull(e.Place("harbor_hut", 15, 50));
        Assert.IsNotNull(e.Place("stall", 19, 58));
        Assert.IsNotNull(e.Place("farm", 10, 60));
        e.Run(125);
        Assert.AreEqual(1, e.daily.Count, "one settled day before snapshot");
        var st = e.ExportState();
        var e2 = ER3Engine.FromState(st, cfg, map);
        Assert.AreEqual(e.t, e2.t);
        Assert.AreEqual(e.day, e2.day);
        Assert.AreEqual(e.funds, e2.funds, 1e-9);
        Assert.AreEqual(e.stock, e2.stock, 1e-9);
        Assert.AreEqual(e.buildings.Count, e2.buildings.Count);
        Assert.AreEqual(1, e2.daily.Count, "daily restored in memory");
        Assert.AreEqual(J.Num(e.daily[0], "funds"), J.Num(e2.daily[0], "funds"), 1e-9);
        e.Run(130);
        e2.Run(130);
        Assert.AreEqual(e.funds, e2.funds, 1e-9);
        Assert.AreEqual(e.stock, e2.stock, 1e-9);
        Assert.AreEqual(e.TotalPop(), e2.TotalPop());
        Assert.AreEqual(e.buildings.Count, e2.buildings.Count);
        Assert.AreEqual(e.daily.Count, e2.daily.Count);
        Assert.AreEqual(J.Num(e.daily[1], "funds"), J.Num(e2.daily[1], "funds"), 1e-9);
    }

    [Test]
    public void FixtureReplay_RealP1_MatchesPython()
    {
        AssertFixtureParity("real_p1_9day.json");
        var fx = J.Obj(ER3Json.Parse(File.ReadAllText(FixturePath("real_p1_9day.json"))));
        var s = J.Obj(J.Obj(fx, "expected"), "summary");
        // R12.1 规则改动脚本局结果：R11.7.1 为 17994.84 / 595.34 / 358；修正 dirty_routes 后为下方数值
        Assert.AreEqual(9978.33, J.Num(s, "final_funds"), 1e-9);
        Assert.AreEqual(587.07, J.Num(s, "final_stock"), 1e-9);
        Assert.AreEqual(317, J.Int(s, "final_pop"));
    }

    [Test]
    public void FixtureReplay_RealAll32_MatchesPython()
    {
        AssertFixtureParity("real_all32.json");
        var fx = J.Obj(ER3Json.Parse(File.ReadAllText(FixturePath("real_all32.json"))));
        var s = J.Obj(J.Obj(fx, "expected"), "summary");
        Assert.IsTrue(J.Bool(s, "heart_built"), "all32 must build heart_of_sea");
        Assert.AreEqual(32, J.Arr(s, "built_types_incl_gift").Count, "all 32 types built");
    }
}
