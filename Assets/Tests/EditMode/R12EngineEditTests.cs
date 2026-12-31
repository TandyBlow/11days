using System;
using System.Collections.Generic;
using EconomyR3;
using NUnit.Framework;

// R12.1 formal rules: data overrides, M2-C road service distance, M1-C combos, M4-C move fee,
// status/preview/inspection single source, save compatibility and anti-exploit checks.
public class R12EngineEditTests
{
    static ER3Engine Flat(int playthrough = 1, int day = 9, int seaFromX = -1, bool unlock = true)
    {
        int w = 96, h = 96;
        var cells = new byte[w * h]; // LAND
        if (seaFromX > 0)
            for (int y = 0; y < h; y++)
                for (int x = seaFromX; x < w; x++) cells[y * w + x] = ER3Map.SEA;
        var map = new ER3Map("flat_test", 0, w, h, cells, 27, 52);
        var e = new ER3Engine(map, EconomyR3Mode.Config, playthrough: playthrough, init_fountain: true);
        e.day = day;
        e.funds = 500000;
        e.day_stats["start_funds"] = e.funds;
        if (unlock) R124TestSupport.UnlockAll(e);
        e.EnsureComputed();
        return e;
    }

    static void RoadRow(ER3Engine e, int x0 = 41, int x1 = 75, int y = 56)
    {
        for (int x = x0; x <= x1; x += 2)
        {
            ER3Building r = e.Place("road", x, y, quiet: true);
            Assert.IsNotNull(r, "road at " + x + "," + y);
        }
        e.EnsureComputed();
    }

    static string StateJson(ER3Engine e) => ER3Json.Write(e.ExportState(), false);

    // ---------------- data & rules ----------------

    [Test]
    public void R12_DataOverrides_AndRuleParams_MatchB1()
    {
        var cfg = EconomyR3Mode.Config;
        Assert.IsNotNull(cfg.r12, "r12 rules must be attached to runtime config");
        Assert.AreEqual(16, cfg.r12.combos.Count, "16 combos");
        var stilt = cfg.byId["stilt_house"];
        Assert.AreEqual(330.0, stilt.cost, 1e-9);
        Assert.AreEqual(Math.Floor(330.0 * cfg.rules.ng_mult + 0.5), stilt.cost_ng, 1e-9);
        Assert.AreEqual(5.0, stilt.coast_pop, 1e-9);
        Assert.AreEqual(300.0, cfg.byId["villa"].income, 1e-9);
        Assert.AreEqual(46.0, cfg.byId["pottery_shop"].price, 1e-9);
        Assert.AreEqual(24.0, cfg.byId["coastal_restaurant"].sales, 1e-9);
        Assert.AreEqual(20.0, cfg.r12.m2_range, 1e-9);
        Assert.AreEqual(10.0, cfg.r12.m2_halflife, 1e-9);
        Assert.AreEqual(12, cfg.r12.m1_cdist);
        Assert.AreEqual(1, cfg.r12.m4_free_per_day);
        Assert.AreEqual(0.05, cfg.r12.m4_fee, 1e-9);
        Assert.AreEqual(1.0, cfg.r12.Decay(1), 1e-9);
        Assert.AreEqual(0.5, cfg.r12.Decay(11), 1e-9, "10 steps past distance 1 = one halflife");
        var ids = new HashSet<string>();
        foreach (var c in cfg.r12.combos)
        {
            Assert.IsTrue(ids.Add(c.id), "duplicate combo " + c.id);
            Assert.IsFalse(string.IsNullOrEmpty(c.name) || string.IsNullOrEmpty(c.desc) || string.IsNullOrEmpty(c.effect), c.id);
            Assert.AreEqual(3, c.members.Length, c.id);
            foreach (var m in c.members) Assert.IsTrue(cfg.byId.ContainsKey(m), c.id + " member missing: " + m);
            foreach (char ch in c.name + c.desc + c.effect)
                Assert.IsFalse(ch < 128 && char.IsLetter(ch), c.id + " player text must not contain English: " + c.effect);
        }
    }

    // ---------------- M2-C: route range, decay, spill ----------------

    [Test]
    public void R12_M2C_RoutesDecay_Spill_AndRange20()
    {
        var e = Flat();
        RoadRow(e, 41, 93);
        var stalls = new List<ER3Building>();
        foreach (int x in new[] { 43, 55, 91 }) stalls.Add(e.Place("stall", x, 58, active: true));
        var huts = new List<ER3Building>();
        foreach (int x in new[] { 47, 51, 59, 63 }) huts.Add(e.Place("harbor_hut", x, 52, active: true));
        foreach (int x in new[] { 47, 51, 59, 63 }) huts.Add(e.Place("harbor_hut", x, 58, active: true));
        e.EnsureComputed();
        foreach (var b in stalls) Assert.IsNotNull(b, "stall placed");
        foreach (var b in huts) Assert.IsNotNull(b, "hut placed");

        var r0 = huts[0];
        Assert.IsTrue(e.routes.TryGetValue(r0.uid, out var rl), "route exists");
        Assert.AreEqual(2, rl.Count, "only shops within 20 road steps; far stall excluded");
        Assert.AreEqual(stalls[0].uid, rl[0][1], "nearest shop first");
        Assert.AreEqual(stalls[1].uid, rl[1][1]);
        Assert.Less(rl[0][0], rl[1][0], "road distance ordering");
        Assert.LessOrEqual(rl[1][0], 20, "second shop inside range");
        foreach (var h in huts)
            Assert.IsFalse(e.routes[h.uid].Exists(p => p[1] == stalls[2].uid), "out-of-range shop never routed");
        var wts = e.route_weights[r0.uid];
        Assert.AreEqual(e.config.r12.Decay(rl[0][0]), wts[0], 1e-12);
        Assert.AreEqual(e.config.r12.Decay(rl[1][0]), wts[1], 1e-12);
        Assert.AreEqual(Math.Max(1.0, wts[0] + wts[1]), e.route_norm[r0.uid], 1e-12);

        // deterministic decay allocation with capacity spill: A sells its capacity, spill goes to B
        double demand = 0;
        foreach (var h in huts) demand += h.b.demand_ps;
        double capA = stalls[0].b.sales_ps;
        double capB = stalls[1].b.sales_ps;
        double norm = Math.Max(1.0, wts[0] + wts[1]);
        double shareA = demand * wts[0] / norm;
        double sellA = Math.Min(capA, shareA);
        double spill = shareA - sellA;
        double shareB = demand * wts[1] / norm + spill;
        double sellB = Math.Min(capB, shareB);
        Assert.Greater(spill, 1e-6, "test layout must trigger spill");
        Assert.Greater(shareB, capB, "second shop capacity also saturated");
        e.Tick();
        Assert.AreEqual(sellA, stalls[0].day_income / stalls[0].b.price, 1e-6, "nearest shop sells its capacity");
        Assert.AreEqual(sellB, stalls[1].day_income / stalls[1].b.price, 1e-6, "spill reaches second shop");
        Assert.AreEqual(0.0, stalls[2].day_income, 1e-9, "out-of-range shop gets nothing");
        double expectedReach = 0;
        foreach (var h in huts)
        {
            double tw = 0; foreach (var w in e.route_weights[h.uid]) tw += w;
            expectedReach += h.b.demand_ps * Math.Min(1.0, tw / e.route_norm[h.uid]);
        }
        Assert.AreEqual(expectedReach - sellA - sellB, J.Num(e.day_stats, "unsold"), 1e-6, "unsold = unmet capacity spill");
        Assert.AreEqual(demand - expectedReach, e.r12_flow["decay_loss"], 1e-9, "decay loss = unreachable demand");
        Assert.Greater(e.stock, 10.0);
    }

    [Test]
    public void R12_M2C_RoadCutStopsService_ReconnectRestores_IsolatedNotRooted()
    {
        var e = Flat();
        RoadRow(e, 41, 51);
        var stall = e.Place("stall", 43, 54, active: true);
        var hut = e.Place("harbor_hut", 45, 58, active: true);
        e.EnsureComputed();
        Assert.IsNotNull(stall); Assert.IsNotNull(hut);
        Assert.IsTrue(stall.accessible && hut.accessible);
        Assert.IsTrue(e.routes.ContainsKey(hut.uid), "route before cut");
        var cut = e.buildings.Find(b => b.is_road && b.x == 45 && b.y == 56);
        Assert.IsNotNull(cut, "road block to cut");
        e.Demolish(cut.uid);
        e.EnsureComputed();
        Assert.IsFalse(hut.accessible, "cutting the only link removes fountain root access");
        Assert.IsFalse(e.routes.ContainsKey(hut.uid), "no route across cut");
        Assert.AreEqual(ER3Engine.StNoRoad, e.StatusOf(hut.uid)["code"]);
        e.Place("road", 45, 56, quiet: true);
        e.EnsureComputed();
        Assert.IsTrue(hut.accessible);
        Assert.IsTrue(e.routes.ContainsKey(hut.uid), "reconnected route restored");
        // isolated road network: road far from plaza is not root -> buildings next to it are not connected
        var iso = e.Place("road", 49, 70, quiet: true);
        var isoHut = e.Place("harbor_hut", 45, 68, active: true);
        e.EnsureComputed();
        Assert.IsFalse(iso.accessible, "isolated road is not connected to fountain");
        Assert.IsFalse(isoHut.accessible, "building on isolated road network is not connected");
        Assert.AreEqual(ER3Engine.StNoRoad, e.StatusOf(isoHut.uid)["code"]);
    }

    // ---------------- status single source ----------------

    [Test]
    public void R12_Status_Codes_CoverAllStates()
    {
        var e = Flat();
        RoadRow(e, 41, 51);
        var hut = e.Place("harbor_hut", 45, 58);
        e.EnsureComputed();
        Assert.AreEqual(ER3Engine.StConstructing, e.StatusOf(hut.uid)["code"]);
        e.Run(6);
        e.EnsureComputed();
        Assert.AreEqual(ER3Engine.StNoShops, e.StatusOf(hut.uid)["code"], "connected but no shops");
        var stall = e.Place("stall", 49, 58, active: true);
        e.EnsureComputed();
        Assert.IsNotNull(stall);
        Assert.AreEqual(ER3Engine.StNormal, e.StatusOf(hut.uid)["code"]);
        Assert.AreEqual(ER3Engine.StNormal, e.StatusOf(stall.uid)["code"]);
        Assert.AreEqual("正常营业", e.StatusOf(stall.uid)["label"]);
        // shop restocking: unavailable capacity for the residence
        stall.stocked_out = true;
        stall.restock_at = e.t + 2;
        Assert.AreEqual(ER3Engine.StOutOfStock, e.StatusOf(stall.uid)["code"]);
        Assert.AreEqual(ER3Engine.StShopsFull, e.StatusOf(hut.uid)["code"], "all in-range shops restocking");
        stall.stocked_out = false;
        stall.restock_at = -1;
        e.stock = 0;
        Assert.AreEqual(ER3Engine.StOutOfStock, e.StatusOf(hut.uid)["code"]);
        Assert.AreEqual(ER3Engine.StOutOfStock, e.StatusOf(stall.uid)["code"]);
        e.stock = 100;
        var farHut = e.Place("harbor_hut", 80, 80, active: true);
        Assert.IsNotNull(farHut);
        Assert.AreEqual(ER3Engine.StNoRoad, e.StatusOf(farHut.uid)["code"]);
        var isoRoad = e.Place("road", 49, 70, quiet: true);
        e.EnsureComputed();
        Assert.AreEqual(ER3Engine.StNoRoad, e.StatusOf(isoRoad.uid)["code"]);

        var e2 = Flat();
        RoadRow(e2, 41, 51);
        var loneStall = e2.Place("stall", 43, 54, active: true);
        e2.EnsureComputed();
        Assert.IsNotNull(loneStall);
        Assert.AreEqual(ER3Engine.StNoResidences, e2.StatusOf(loneStall.uid)["code"]);
        var lostHut = e2.Place("harbor_hut", 80, 80, active: true);
        Assert.IsNotNull(lostHut);
        Assert.AreEqual(ER3Engine.StNoResidences, e2.StatusOf(loneStall.uid)["code"], "unconnected residence does not count");
        var nearHut = e2.Place("harbor_hut", 49, 58, active: true);
        Assert.IsNotNull(nearHut);
        e2.EnsureComputed();
        Assert.AreEqual(ER3Engine.StNormal, e2.StatusOf(loneStall.uid)["code"]);
        // residence out of 20-step range when a shop exists
        var farRes = e2.Place("harbor_hut", 70, 58, active: true);
        e2.EnsureComputed();
        // (70,58) is not adjacent to the road ending at x=52 -> unconnected rather than too far
        Assert.AreEqual(ER3Engine.StNoRoad, e2.StatusOf(farRes.uid)["code"]);
    }

    // ---------------- M1-C combos ----------------

    [Test]
    public void R12_Combo_SweetCorner_Effects_Cap_Expiry_MoveOut()
    {
        var e = Flat();
        RoadRow(e);
        double baseCap = e.cap;
        var orchard = e.Place("orchard", 47, 58, active: true);
        var bakery = e.Place("bakery", 55, 58, active: true);
        e.EnsureComputed();
        Assert.IsNotNull(orchard); Assert.IsNotNull(bakery);
        Assert.AreEqual(0, e.combo_instances.Count, "no combo with only 2 of 3 members");
        bool foundOpt = false;
        foreach (object o in e.ComboOptionsFor(bakery.uid))
        {
            var od = J.Obj(o);
            if (J.Str(od, "id") == "sweet_corner")
            {
                foundOpt = true;
                Assert.IsFalse(J.Bool(od, "active"));
                Assert.AreEqual(1, J.Int(od, "missing_count"), "only stall missing");
            }
        }
        Assert.IsTrue(foundOpt, "joinable combos listed for member building");
        var stall = e.Place("stall", 63, 58, active: true);
        Assert.IsNotNull(stall);
        e.EnsureComputed();
        Assert.AreEqual(baseCap + 30.0, e.cap, 1e-9, "sweet_corner cap +30");
        Assert.IsTrue(e.combo_instances.Exists(i => (string)i["combo"] == "sweet_corner"));
        Assert.AreEqual(30.0 * 1.08, orchard.b.yield, 1e-9, "orchard yield +8%");
        Assert.AreEqual(15.4 * 1.08, bakery.b.price, 1e-6, "bakery price +8%");
        Assert.AreEqual(12.0 / 60.0 * 1.15, bakery.b.sales_ps, 1e-9, "bakery sales +15%");
        Assert.AreEqual(11.0 * 1.08, stall.b.price, 1e-6, "stall price +8%");
        Assert.AreEqual(6.0 / 60.0 * 1.15, stall.b.sales_ps, 1e-9, "stall sales +15%");
        Assert.IsTrue(orchard.effects.Contains("combo_bonus") && bakery.effects.Contains("combo_bonus") && stall.effects.Contains("combo_bonus"));
        var ex = e.ExplainBuilding(bakery.uid);
        Assert.AreEqual(1, J.Arr(ex, "combos").Count, "active combo shown on building detail");
        Assert.AreEqual("甜蜜街角", J.Str(J.Obj(J.Arr(ex, "combos")[0]), "name"));

        // move orchard out of 12-road-step range -> combo expires, bonuses revoked, cap restored
        Assert.IsTrue(e.Move(orchard.uid, 73, 50, rot: 0), "move orchard beyond combo range");
        e.EnsureComputed();
        Assert.IsFalse(e.combo_instances.Exists(i => (string)i["combo"] == "sweet_corner"), "combo expires when member too far");
        Assert.AreEqual(baseCap, e.cap, 1e-9, "cap bonus revoked");
        Assert.AreEqual(30.0, orchard.b.yield, 1e-9, "orchard yield bonus revoked");
        Assert.AreEqual(15.4, bakery.b.price, 1e-6, "bakery price bonus revoked");
        Assert.IsFalse(bakery.effects.Contains("combo_bonus"));
        // move back -> re-forms; this combo has no rebate
        Assert.AreEqual(0.0, e.r12_flow["combo_rebate"], 1e-9);
        Assert.IsTrue(e.Move(orchard.uid, 47, 58, rot: 0));
        e.EnsureComputed();
        Assert.IsTrue(e.combo_instances.Exists(i => (string)i["combo"] == "sweet_corner"), "combo re-forms after moving back");
        Assert.AreEqual(0.0, e.r12_flow["combo_rebate"], 1e-9, "sweet_corner has no rebate");
    }

    [Test]
    public void R12_Combo_CountryMarket_RebatePaidOnce_AntiFarm()
    {
        var e = Flat();
        RoadRow(e);
        var farm = e.Place("farm", 45, 58, active: true);
        var ranch = e.Place("ranch", 49, 58, active: true);
        Assert.IsNotNull(farm); Assert.IsNotNull(ranch);
        e.EnsureComputed();
        Assert.AreEqual(0, e.combo_instances.Count, "no combo before market");
        double farm0 = farm.b.yield, ranch0 = ranch.b.yield;
        double f0 = e.funds;
        var market = e.Place("market", 57, 58, active: true);
        Assert.IsNotNull(market);
        e.EnsureComputed();
        Assert.IsTrue(e.combo_instances.Exists(i => (string)i["combo"] == "country_market"));
        double expectedRebate = 0.10 * (69 + 690 + 759);
        Assert.AreEqual(expectedRebate, e.r12_flow["combo_rebate"], 1e-6, "10% rebate on members");
        Assert.AreEqual(f0 - 759 + expectedRebate, e.funds, 1e-6);
        Assert.AreEqual(farm0 * 1.12, farm.b.yield, 1e-6, "farm yield +12%");
        Assert.AreEqual(ranch0 * 1.12, ranch.b.yield, 1e-6, "ranch yield +12%");
        Assert.IsTrue(e.combo_rebated_combos.Contains("country_market"));

        // demolish + rebuild farm three times: no extra rebate (anti-farm rule; differs from R12.0.1 simulator)
        for (int k = 0; k < 3; k++)
        {
            e.Demolish(farm.uid);
            e.EnsureComputed();
            Assert.IsFalse(e.combo_instances.Exists(i => (string)i["combo"] == "country_market"));
            farm = e.Place("farm", 45, 58, active: true);
            Assert.IsNotNull(farm);
            e.EnsureComputed();
            Assert.IsTrue(e.combo_instances.Exists(i => (string)i["combo"] == "country_market"));
        }
        Assert.AreEqual(expectedRebate, e.r12_flow["combo_rebate"], 1e-6, "rebate never repeats for the same combo type");
        Assert.AreEqual(f0 - 759 + expectedRebate + 3 * (-69 + 0.7 * 69), e.funds, 1e-6, "no unearned funds from rebuild cycle");
        // build/demolish cycle itself is loss-making (70% refund)
        double before = e.funds;
        var extra = e.Place("stall", 43, 58, active: true);
        Assert.IsNotNull(extra);
        e.Demolish(extra.uid);
        e.EnsureComputed();
        Assert.AreEqual(before - 69 + 0.7 * 69, e.funds, 1e-6);
    }

    [Test]
    public void R12_Combo_AfternoonGarden_And_SeaBreezeVilla_WithDecoration()
    {
        var e = Flat();
        RoadRow(e);
        var cafe = e.Place("cafe", 45, 58, active: true);
        var flower = e.Place("flower_shop", 51, 58, active: true);
        e.EnsureComputed();
        Assert.IsNotNull(cafe); Assert.IsNotNull(flower);
        double cafeS0 = cafe.b.sales_ps, flowerS0 = flower.b.sales_ps;
        var bench = e.Place("bench", 55, 58, active: true);
        e.EnsureComputed();
        Assert.IsNotNull(bench);
        Assert.IsTrue(e.combo_instances.Exists(i => (string)i["combo"] == "afternoon_garden"));
        double cafePm = 0;
        foreach (string k in new[] { "fish_pct", "cafe_scenery_pct", "pottery_pct", "flowerbed_pct", "restaurant_coast_pct", "heart_pct", "diversity_pct" })
            cafePm += cafe.b.breakdown[k];
        Assert.AreEqual(26.4 * (1.0 + cafePm) * 1.12, cafe.b.price, 1e-6, "combo +12% price on cafe");
        Assert.AreEqual(cafeS0 * 1.08, cafe.b.sales_ps, 1e-9);
        Assert.AreEqual(0.12, cafe.b.breakdown["combo_price_pct"], 1e-9);
        Assert.AreEqual(0.08, cafe.b.breakdown["combo_sales_pct"], 1e-9);
        double flowerPm = 0;
        foreach (string k in new[] { "fish_pct", "cafe_scenery_pct", "pottery_pct", "flowerbed_pct", "restaurant_coast_pct", "heart_pct", "diversity_pct" })
            flowerPm += flower.b.breakdown[k];
        Assert.AreEqual(22.0 * (1.0 + flowerPm) * 1.12, flower.b.price, 1e-6);
        Assert.AreEqual(flowerS0 * 1.08, flower.b.sales_ps, 1e-9);

        // villa + stilt_house + r61_rose_arch (scenery decoration); sea patch makes stilt coast_pop=5 apply
        var e2 = Flat(seaFromX: 62);
        RoadRow(e2, 41, 59);
        var villa = e2.Place("villa", 43, 58, active: true);
        var arch = e2.Place("r61_rose_arch", 51, 58, active: true);
        var stilt = e2.Place("stilt_house", 53, 58, active: true);
        e2.EnsureComputed();
        Assert.IsNotNull(villa); Assert.IsNotNull(arch); Assert.IsNotNull(stilt);
        Assert.IsTrue(e2.combo_instances.Exists(i => (string)i["combo"] == "sea_breeze_villa"), "r61 decoration joins combo");
        Assert.AreEqual(0.10, villa.b.breakdown["combo_income_pct"], 1e-9);
        double preMult = villa.b.mult - 0.10;
        Assert.AreEqual(300.0 / 60.0 * preMult * 1.10, villa.b.income_ps, 1e-9, "villa income 300 override * pre-combo mult * combo +10%");
        Assert.IsTrue(stilt.b.coast, "stilt near sea is coastal");
        Assert.AreEqual(5.0, stilt.b.breakdown_pop["coast_pop"], 1e-9, "coast_pop override 5 applied");
        Assert.AreEqual(Math.Floor(stilt.d.pop + 5.0 + 1e-9), stilt.b.pop, 1e-9);
    }

    [Test]
    public void R12_Combo_CareCommunity_RangeBonus_ExtendsClinicRoadReach()
    {
        var e = Flat();
        RoadRow(e);
        var clinic = e.Place("clinic", 45, 58, active: true);
        var well = e.Place("well", 43, 58, active: true);
        var tree = e.Place("big_tree", 51, 58, active: true);
        var hut = e.Place("harbor_hut", 63, 58, active: true);
        Assert.IsNotNull(clinic); Assert.IsNotNull(well); Assert.IsNotNull(tree); Assert.IsNotNull(hut);
        e.EnsureComputed();
        Assert.IsTrue(e.combo_instances.Exists(i => (string)i["combo"] == "care_community"));
        e.Demolish(tree.uid);
        e.EnsureComputed();
        Assert.IsFalse(e.combo_instances.Exists(i => (string)i["combo"] == "care_community"));
        double lifeNoClinic = hut.b.life_ps;
        Assert.IsFalse(hut.effects.Contains("clinic_life"), "hut is 14 road steps from clinic: outside base radius 12");
        Assert.AreEqual(hut.b.pop / 60.0 * e.rules.life_per_min, lifeNoClinic, 1e-9);
        var tree2 = e.Place("big_tree", 51, 58, active: true);
        Assert.IsNotNull(tree2);
        e.EnsureComputed();
        Assert.IsTrue(e.combo_instances.Exists(i => (string)i["combo"] == "care_community"));
        Assert.IsTrue(hut.effects.Contains("clinic_life"), "range +3 extends clinic reach to 14 steps");
        Assert.Less(hut.b.life_ps, lifeNoClinic, "clinic discount applied through road reach");
        Assert.AreEqual(clinic.d.clinic_life_discount, 1.0 - hut.b.life_ps / (hut.b.pop / 60.0 * e.rules.life_per_min), 1e-9);
    }

    [Test]
    public void R12_Combo_DuplicateMember_IndependentCap_PicksNearestOnce()
    {
        var e = Flat();
        RoadRow(e);
        var orchardNear = e.Place("orchard", 47, 58, active: true);
        var bakery = e.Place("bakery", 55, 58, active: true);
        var stall = e.Place("stall", 63, 58, active: true);
        var orchardFar = e.Place("orchard", 67, 50, active: true);
        Assert.IsNotNull(orchardNear); Assert.IsNotNull(bakery); Assert.IsNotNull(stall); Assert.IsNotNull(orchardFar);
        e.EnsureComputed();
        int n = 0;
        Dictionary<string, object> inst0 = null;
        foreach (var inst in e.combo_instances)
            if ((string)inst["combo"] == "sweet_corner") { n++; inst0 = inst; }
        Assert.AreEqual(1, n, "independent_cap accepts one sweet_corner instance");
        var uids = (List<int>)inst0["uids"];
        Assert.IsTrue(uids.Contains(orchardNear.uid), "nearest orchard chosen");
        Assert.IsFalse(uids.Contains(orchardFar.uid), "far duplicate orchard not part of combo");
        Assert.AreEqual(32.4, orchardNear.b.yield, 1e-9);
        Assert.AreEqual(30.0, orchardFar.b.yield, 1e-9, "duplicate member gets no bonus");
    }

    // ---------------- M4-C move fee ----------------

    [Test]
    public void R12_MoveFee_FreeOnce_Then5Pct_StatePersist_DayReset()
    {
        var e = Flat(day: 1);
        RoadRow(e, 41, 51);
        var hut = e.Place("harbor_hut", 45, 58);
        Assert.IsNotNull(hut);
        e.Run(6);
        e.EnsureComputed();
        double f0 = e.funds;
        Assert.AreEqual(0.0, e.NextMoveFee(hut.uid), 1e-9, "first move of day free");
        Assert.IsTrue(e.Move(hut.uid, 45, 64, rot: 0));
        Assert.AreEqual(0.0, e.last_move_fee, 1e-9);
        Assert.AreEqual(f0, e.funds, 1e-9);
        Assert.AreEqual(1, e.moves_today);
        Assert.AreEqual(0, e.FreeMovesLeft);
        Assert.AreEqual(0.05 * 83.0, e.NextMoveFee(hut.uid), 1e-9);
        string before = StateJson(e);
        var pv = e.PreviewMove(hut.uid, 45, 70, 0);
        Assert.IsTrue(J.Bool(pv, "ok"));
        Assert.AreEqual(0.05 * 83.0, J.Num(pv, "fee"), 1e-9);
        Assert.AreEqual(before, StateJson(e), "PreviewMove is side-effect free");
        Assert.IsTrue(e.Move(hut.uid, 45, 70, rot: 0));
        Assert.AreEqual(0.05 * 83.0, e.last_move_fee, 1e-9);
        Assert.AreEqual(f0 - 0.05 * 83.0, e.funds, 1e-6, "second move charged 5% of base cost");
        Assert.AreEqual(0.05 * 83.0, e.r12_flow["move_fee"], 1e-9);
        Assert.AreEqual(0.05 * 83.0, ((Dictionary<string, double>)e.day_stats["spend_by_type"])["move"], 1e-9);
        Assert.AreEqual(2, e.moves_today);
        var st = e.ExportState();
        var e2 = ER3Engine.FromState(st, EconomyR3Mode.Config, e.map);
        Assert.AreEqual(2, e2.moves_today);
        Assert.AreEqual(2, e2.moves_total);
        Assert.IsTrue(e2.Move(hut.uid, 45, 76, rot: 0));
        Assert.AreEqual(0.05 * 83.0, e2.last_move_fee, 1e-9, "quota persisted across save/load; reload cannot reset free move");
        // insufficient funds for the fee: rejected, preview explains (no state mutation)
        var e3 = ER3Engine.FromState(st, EconomyR3Mode.Config, e.map);
        e3.funds = 1.0;
        e3.day_stats["spend"] = 0.0; e3.day_stats["gross_res"] = 0.0; e3.day_stats["gross_shop"] = 0.0; e3.day_stats["refund"] = 0.0;
        e3.day_stats["start_funds"] = 1.0;
        Assert.IsFalse(e3.Move(hut.uid, 45, 76, rot: 0), "cannot pay move fee");
        var pvDeny = e3.PreviewMove(hut.uid, 45, 76, 0);
        Assert.IsFalse(J.Bool(pvDeny, "ok"));
        Assert.IsTrue(J.Str(pvDeny, "deny_reason").Contains("现金不足"), J.Str(pvDeny, "deny_reason"));
        // day rollover resets daily quota
        int endT = e.day * 120 - 1;
        while (e.t < endT) e.Tick();
        e.Tick();
        Assert.AreEqual(2, e.day, "day rolled over");
        Assert.AreEqual(0, e.moves_today, "daily free move refreshed");
    }

    // ---------------- preview & inspection purity ----------------

    [Test]
    public void R12_PreviewPlace_SideEffectFree_AndMatchesSettle_WithCombo()
    {
        var e = Flat();
        RoadRow(e);
        var orchard = e.Place("orchard", 47, 58, active: true);
        var bakery = e.Place("bakery", 55, 58, active: true);
        e.EnsureComputed();
        Assert.IsNotNull(orchard); Assert.IsNotNull(bakery);
        string before = StateJson(e);
        var pv = e.PreviewPlace("stall", 63, 58, 0, false);
        Assert.IsTrue(J.Bool(pv, "ok"), J.Str(pv, "deny_reason"));
        Assert.AreEqual(before, StateJson(e), "PreviewPlace is side-effect free");
        Assert.AreEqual(0, e.combo_instances.Count, "original engine unchanged");
        var newCombos = J.Arr(pv, "combos_new");
        Assert.AreEqual(1, newCombos.Count, "preview announces the combo that would form");
        Assert.AreEqual("甜蜜街角", J.Str(J.Obj(newCombos[0]), "name"));
        Assert.AreEqual("stall", J.Str(pv, "bid"));
        Assert.AreEqual("附近没有住宅", J.Str(pv, "status_text"));
        Assert.AreEqual(30.0, J.Num(pv, "cap_after") - J.Num(pv, "cap_before"), 1e-9);
        Assert.AreEqual(11.0 * 1.08, J.Num(pv, "price"), 1e-6, "preview price includes combo");
        var stall = e.Place("stall", 63, 58, active: true);
        Assert.IsNotNull(stall);
        e.EnsureComputed();
        Assert.AreEqual(e.funds, J.Num(pv, "funds_after"), 0.02, "preview funds match settle");
        Assert.AreEqual(e.TotalPop(), J.Int(pv, "pop_after"));
        Assert.AreEqual(e.cap, J.Num(pv, "cap_after"), 1e-9);
        var ex = e.ExplainBuilding(stall.uid);
        Assert.AreEqual(J.Str(ex, "status_text"), J.Str(pv, "status_text"), "preview status matches settled state");
        Assert.AreEqual(J.Num(ex, "income_per_min"), J.Num(pv, "income_per_min"), 0.011);
        Assert.AreEqual(J.Int(ex, "customer_residences"), J.Int(pv, "customer_residences"));
    }

    [Test]
    public void R12_PreviewPlace_DeniedCases()
    {
        var e = Flat();
        RoadRow(e);
        var plaza = e.PreviewPlace("stall", 31, 56, 0, false);
        Assert.IsFalse(J.Bool(plaza, "ok"));
        Assert.AreEqual("喷泉广场内不可建造", J.Str(plaza, "deny_reason"));
        var lockedPlaza = Flat(day: 1).PreviewPlace("lamp", 31, 56, 0, false);
        Assert.IsFalse(J.Bool(lockedPlaza, "ok"));
        Assert.AreEqual("喷泉广场内不可建造", J.Str(lockedPlaza, "deny_reason"), "plaza denial keeps precedence over unlock");
        var lockedGrass = Flat(day: 1, unlock: false).PreviewPlace("lamp", 45, 58, 0, false);
        StringAssert.StartsWith("未解锁", J.Str(lockedGrass, "deny_reason"));
        StringAssert.Contains("Lv2", J.Str(lockedGrass, "deny_reason"));
        StringAssert.Contains("开张", J.Str(lockedGrass, "deny_reason"));
        double saved = e.funds;
        e.funds = 10;
        var broke = e.PreviewPlace("harbor_hut", 45, 58, 0, false);
        Assert.IsFalse(J.Bool(broke, "ok"));
        Assert.AreEqual("现金不足", J.Str(broke, "deny_reason"));
        e.funds = saved;
        Assert.AreEqual("仅二周目可建真建筑", J.Str(e.PreviewPlace("harbor_hut", 45, 58, 0, true), "deny_reason"));
        var pv = e.PreviewPlace("harbor_hut", 45, 58, 0, false);
        Assert.IsTrue(J.Bool(pv, "ok"));
        Assert.AreEqual("附近没有商店", J.Str(pv, "status_text"));
        Assert.AreEqual(0, J.Int(pv, "shops_count"));
    }

    [Test]
    public void R12_BuildingDetail_And_RoadInspection_ArePure()
    {
        var e = Flat();
        RoadRow(e, 41, 51);
        var hut = e.Place("harbor_hut", 45, 58, active: true);
        var stall = e.Place("stall", 43, 54, active: true);
        var lost = e.Place("harbor_hut", 80, 80, active: true);
        e.EnsureComputed();
        string before = StateJson(e);
        var d = e.ExplainBuilding(hut.uid);
        Assert.AreEqual(ER3Engine.StNormal, J.Str(d, "status_code"));
        Assert.AreEqual("正常营业", J.Str(d, "status_text"));
        Assert.AreEqual(0, J.Arr(d, "combos").Count, "no combos active");
        var insp = e.RoadInspection();
        Assert.GreaterOrEqual(J.Arr(insp, "unconnected").Count, 1, "unconnected residence listed");
        Assert.AreEqual(before, StateJson(e), "status/detail/inspection are side-effect free");
        var apiDetail = EconomyR3Api.BuildingDetail(e, hut.uid);
        Assert.IsNotNull(apiDetail);
        Assert.AreEqual("正常营业", J.Str(apiDetail, "status_text"));
        Assert.AreEqual(1, J.Arr(apiDetail, "service_list").Count);
        Assert.AreEqual(stall.uid, J.Int(J.Obj(J.Arr(apiDetail, "service_list")[0]), "uid"));
        Assert.IsFalse(lost.accessible);
        // shop detail shows customer residence and service list
        var shopDetail = EconomyR3Api.BuildingDetail(e, stall.uid);
        Assert.AreEqual(1, J.Int(shopDetail, "customer_residences"));
        Assert.AreEqual(6, J.Int(shopDetail, "customer_population"), "harbor_hut pop 6");
    }

    // ---------------- NG+ & save compatibility ----------------

    [Test]
    public void R12_NgPlus_Costs_TrueCombo_And_OldSaveCompat()
    {
        var e = Flat(playthrough: 2);
        RoadRow(e);
        Assert.AreEqual(330.0, e.UnitCost("stilt_house", false).Value, 1e-9);
        Assert.AreEqual(379.0, e.UnitCost("stilt_house", true).Value, 1e-9);
        var orchard = e.Place("orchard", 47, 58, active: true);
        var bakery = e.Place("bakery", 55, 58, is_true: true, active: true);
        var stall = e.Place("stall", 63, 58, is_true: true, active: true);
        e.EnsureComputed();
        Assert.IsNotNull(orchard); Assert.IsNotNull(bakery); Assert.IsNotNull(stall);
        Assert.IsTrue(bakery.is_true && stall.is_true && !orchard.is_true);
        Assert.IsTrue(e.combo_instances.Exists(i => (string)i["combo"] == "sweet_corner"), "true versions count as same bid for combos");
        Assert.AreEqual(15.4 * 1.08, bakery.b.price, 1e-6);
        Assert.IsTrue(e.Move(bakery.uid, 55, 64, rot: 0));
        Assert.IsTrue(bakery.is_true, "true flag preserved on move");
        var st = e.ExportState();
        var e2 = ER3Engine.FromState(st, EconomyR3Mode.Config, e.map);
        Assert.IsTrue(e2.by_uid[bakery.uid].is_true, "true flag preserved on save/load");
        var oldState = e2.ExportState();
        oldState.Remove("r12");
        var e3 = ER3Engine.FromState(oldState, EconomyR3Mode.Config, e.map);
        Assert.AreEqual(0, e3.moves_today);
        Assert.AreEqual(0, e3.combo_rebated_combos.Count);
        Assert.AreEqual(e2.funds, e3.funds, 1e-6);
        Assert.AreEqual(e2.buildings.Count, e3.buildings.Count);
        var stilt = e3.Place("stilt_house", 43, 58, active: true);
        Assert.IsNotNull(stilt);
        e3.EnsureComputed();
        Assert.AreEqual(330.0, stilt.paid, 1e-9, "stilt cost 330 charged");
        // saved state with claimed combo rebate keeps the claim across reload
        var e4 = Flat();
        RoadRow(e4);
        e4.Place("farm", 45, 58, active: true);
        e4.Place("ranch", 49, 58, active: true);
        e4.Place("market", 57, 58, active: true);
        e4.EnsureComputed();
        Assert.IsTrue(e4.combo_rebated_combos.Contains("country_market"));
        double rebate = e4.r12_flow["combo_rebate"];
        var e5 = ER3Engine.FromState(e4.ExportState(), EconomyR3Mode.Config, e4.map);
        Assert.IsTrue(e5.combo_rebated_combos.Contains("country_market"));
        Assert.AreEqual(rebate, e5.r12_flow["combo_rebate"], 1e-9, "reload must not re-pay rebate");
        var oldFarm = e5.buildings.Find(b => b.bid == "farm");
        e5.Demolish(oldFarm.uid);
        e5.EnsureComputed();
        e5.Place("farm", 45, 58, active: true);
        e5.EnsureComputed();
        Assert.AreEqual(rebate, e5.r12_flow["combo_rebate"], 1e-9, "claimed combo stays claimed after reload");
    }

    [Test]
    public void R12_RoadPurchaseCycles_NoUnearnedFunds()
    {
        var e = Flat();
        RoadRow(e, 41, 43);
        double f0 = e.funds;
        for (int k = 0; k < 5; k++)
        {
            var r = e.Place("road", 45, 56, quiet: true);
            Assert.IsNotNull(r);
            e.EnsureComputed();
            double refund = e.Demolish(r.uid);
            Assert.AreEqual(5.0, refund, 1e-9);
            e.EnsureComputed();
        }
        Assert.AreEqual(f0, e.funds, 1e-9, "road buy/demolish is cash neutral, no hidden bonus");
        Assert.AreEqual(0.0, e.r12_flow["combo_rebate"], 1e-9);
    }

    [Test]
    public void R12_Move_ConstructionIdentityOrientation_AndDemolishRefunds()
    {
        var e = Flat(day: 9);
        RoadRow(e, 41, 63);
        var row = e.Place("stone_house", 45, 58);
        Assert.IsNotNull(row);
        Assert.AreEqual(0, row.state, "new building is under construction");
        int uid = row.uid; double paid = row.paid; double finish = row.finish_at;
        Assert.AreEqual(4, row.w); Assert.AreEqual(6, row.h);
        Assert.IsTrue(e.Move(uid, 45, 64, rot: 1), "move constructing building with rotation");
        Assert.AreEqual(uid, row.uid, "uid preserved");
        Assert.AreEqual(uid, e.by_uid[uid].uid, "registry preserved");
        Assert.AreEqual(0, row.state, "construction state preserved");
        Assert.AreEqual(finish, row.finish_at, 1e-9, "finish time preserved");
        Assert.AreEqual(paid, row.paid, 1e-9, "paid cost preserved");
        Assert.AreEqual(1, row.rot, "orientation preserved");
        Assert.AreEqual(6, row.w); Assert.AreEqual(4, row.h, "rotated footprint applied");
        Assert.AreEqual(-1, e.occ[58 * e.w + 45], "old cells cleared");
        Assert.AreEqual(uid, e.occ[64 * e.w + 45], "new cells occupied by same uid");
        RoadRow(e, 41, 51, 62);
        Assert.IsNotNull(e.Place("road", 41, 58, quiet: true));
        Assert.IsNotNull(e.Place("road", 41, 60, quiet: true));
        e.EnsureComputed();
        e.Run(6);
        Assert.AreEqual(1, row.state, "construction completes at original finish time");
        e.EnsureComputed();
        Assert.IsTrue(row.accessible, "moved building serves from new cell");
        var tmp = e.Place("harbor_hut", 55, 64);
        Assert.IsNotNull(tmp);
        double p2 = tmp.paid; double f = e.funds;
        double refund = e.Demolish(tmp.uid);
        Assert.AreEqual(0.7 * p2, refund, 1e-9, "building demolition refunds 70%");
        Assert.AreEqual(f + refund, e.funds, 1e-6);
        var road = e.Place("road", 41, 64, quiet: true);
        Assert.IsNotNull(road);
        double f2 = e.funds;
        double rr = e.Demolish(road.uid);
        Assert.AreEqual(5.0, rr, 1e-9, "road demolition refunds 100%");
        Assert.AreEqual(f2 + rr, e.funds, 1e-6);
    }
}
