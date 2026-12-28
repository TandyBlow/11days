using System.Collections.Generic;
using Day10;
using Day10R7;
using NUnit.Framework;
using UnityEngine;

public class R7Day10EditTests
{
    static readonly string[] AllFixtures =
    {
        "formal_natural_full9_r1162", "formal_natural_management", "formal_residential_dense",
        "formal_peripheral_residential", "formal_commerce_first", "formal_decoration_beautify",
        "debug_Town60", "debug_Town100",
    };
    static readonly string[] FormalFixtures =
    {
        "formal_natural_full9_r1162", "formal_natural_management", "formal_residential_dense",
        "formal_peripheral_residential", "formal_commerce_first", "formal_decoration_beautify",
    };

    static Snapshot Load(string name)
    {
        Snapshot s = R7TownSnapshotBuilder.LoadFixture(name);
        Assert.IsNotNull(s, "fixture missing: " + name);
        return s;
    }

    static Day10Config Cfg(int seed, bool ngPlus = false)
    {
        Day10Config c = R7Day10Mode.BuildConfig(ngPlus);
        c.seed = seed;
        return c;
    }

    static R7BattleSummary Run(string name, Day10Config cfg, out DestroySimulation sim)
    {
        sim = new DestroySimulation(Load(name), cfg);
        sim.Run();
        sim.FinalizeResult();
        return new R7BattleSummary(sim.summary);
    }

    static int CountEvents(DestroySimulation sim, params string[] types)
    {
        int n = 0;
        foreach (var e in sim.events)
        {
            string ty = Json.Str(e, "type", "");
            foreach (string t in types) if (ty == t) { n++; break; }
        }
        return n;
    }

    [Test]
    public void ConfigDefaultsToMarchAndPlaythroughFlag()
    {
        Day10Config c1 = R7Day10Mode.BuildConfig(false);
        Day10Config c2 = R7Day10Mode.BuildConfig(true);
        Assert.AreEqual("a4_destroy", c1.endingScheme);
        Assert.AreEqual("march", c1.battleMode);
        Assert.IsNotNull(c1.destruction);
        Assert.AreEqual("march", c1.destruction.battleMode);
        Assert.IsTrue(c1.destruction.IsMarch);
        Assert.AreEqual("B", c1.destruction.StrategyChar.ToString());
        Assert.AreEqual(300.0, c1.maxDurationSeconds, 1e-9);
        Assert.AreEqual(105.0, c1.destruction.dawnSeconds, 1e-9);
        Assert.AreEqual(200.0, c1.fountainMaxDurability, 1e-9);
        Assert.AreEqual(6, c1.destruction.maxFountainAttackers);
        Assert.AreEqual(2, c1.destruction.slotSpacing);
        Assert.AreEqual(0.25, c1.destruction.raidFraction, 1e-9);
        Assert.IsTrue(c1.destruction.provokeEnabled);
        Assert.IsTrue(c1.destruction.angerEnabled);
        Assert.AreEqual(0.65, c1.shelter.wardMult, 1e-9);
        Assert.AreEqual(0.7, c1.barrier.slowMult, 1e-9);
        Assert.IsFalse(c1.endingNgPlus);
        Assert.IsTrue(c2.endingNgPlus);
        Assert.AreEqual(20261217, c1.seed);
    }

    [Test]
    public void AllEightFixturesLoadWithExpectedShapes()
    {
        foreach (string name in AllFixtures)
        {
            Snapshot s = Load(name);
            Assert.AreEqual(name, s.id);
            Assert.Greater(s.buildings.Count, 0, name);
            Assert.AreEqual(100, s.width);
            Assert.AreEqual(130, s.height);
            Assert.IsNotNull(s.terrain);
            Assert.AreEqual(100 * 130, s.terrain.Length);
        }
        Snapshot full9 = Load("formal_natural_full9_r1162");
        int road = 0, roadCells = 0, res = 0, shop = 0, other = 0, deco = 0, r61 = 0;
        foreach (SnapshotBuilding b in full9.buildings)
        {
            if (b.kind == BuildingKind.Road) { road++; roadCells += b.w * b.h; }
            else if (b.kind == BuildingKind.Residence) res++;
            else if (b.kind == BuildingKind.Shop) shop++;
            else if (b.kind == BuildingKind.Other) other++;
            else if (b.kind == BuildingKind.Decoration) deco++;
            string id = b.baseId ?? b.defId ?? "";
            if (id.StartsWith("r61_") || (b.defId ?? "").StartsWith("r61_")) r61++;
        }
        Assert.AreEqual(297, full9.buildings.Count);
        Assert.AreEqual(203, road);
        Assert.AreEqual(812, roadCells);
        Assert.AreEqual(16, res);
        Assert.AreEqual(9, shop);
        Assert.AreEqual(15, other);
        Assert.AreEqual(54, deco);
        Assert.AreEqual(198, full9.populationTotal);
        Assert.AreEqual(26, r61);
        Assert.AreEqual(27, full9.fx);
        Assert.AreEqual(52, full9.fy);
        Assert.AreEqual(8, full9.fw);
        Assert.AreEqual(8, full9.fh);
        Assert.IsFalse(full9.hasHeartOfSea);

        Snapshot beauty = Load("formal_decoration_beautify");
        int r61Beauty = 0;
        foreach (SnapshotBuilding b in beauty.buildings)
            if ((b.baseId ?? "").StartsWith("r61_") || (b.defId ?? "").StartsWith("r61_")) r61Beauty++;
        Assert.AreEqual(32, r61Beauty);

        Assert.AreEqual(267, Load("debug_Town60").buildings.Count);
        Assert.AreEqual(466, Load("debug_Town100").buildings.Count);
        Assert.AreEqual(604, Load("debug_Town60").populationTotal);
        Assert.AreEqual(962, Load("debug_Town100").populationTotal);
    }

    [Test]
    public void R10OpeningPreparedWithoutDamageAndBattleOriginZero()
    {
        Snapshot snap = Load("formal_natural_management");
        Day10Config cfg = Cfg(1000, false);
        cfg.kiraHolyFireEnabled = cfg.kiraAutoCast = false;
        var sim = new DestroySimulation(snap, cfg);
        Assert.IsTrue(sim.marchPrepared, "march opening must be prepared in constructor");
        Assert.IsFalse(sim.battleStarted, "battle must not start before handover");
        Assert.AreEqual(0.0, sim.now, 1e-9);
        Assert.AreEqual(200.0, sim.fountainHp, 1e-9);
        Assert.AreEqual(0, CountEvents(sim, "building_hit", "building_destroyed", "fountain_hit"));
        Assert.Greater(sim.waves.Length, 0);
        WavePlan w0 = sim.waves[0];
        Assert.Greater(w0.spawned, 0);
        Assert.AreEqual(w0.spawned, sim.monsters.FindAll(m => m.spawned && m.prebattle).Count);
        foreach (var m in sim.monsters)
        {
            if (!m.spawned) continue;
            Assert.IsTrue(m.prebattle && m.state == "idle" && !m.moving, "staged resident must wait idle on real street");
            Assert.GreaterOrEqual(m.cell, 0);
            Assert.IsTrue(sim.L.isRoad[m.cell], "staged resident must stand on road cell");
            Assert.GreaterOrEqual(m.reactAt, 0.0);
            Assert.LessOrEqual(m.reactAt, cfg.destruction.reactionMaxSeconds + 1e-9);
            Assert.IsTrue(m.role == "march" || m.role == "raider");
        }
        int before = sim.events.Count;
        sim.BeginBattle();
        Assert.IsTrue(sim.battleStarted);
        Assert.AreEqual(0.0, sim.now, 1e-9);
        Assert.AreEqual(0, CountEvents(sim, "building_hit", "building_destroyed", "fountain_hit"));
        int spawns = 0;
        for (int i = before; i < sim.events.Count; i++)
        {
            var e = sim.events[i];
            string ty = Json.Str(e, "type", "");
            if (ty == "start") Assert.AreEqual("march", Json.Str(e, "battleMode", ""));
            if (ty == "spawn") spawns++;
        }
        Assert.AreEqual(w0.spawned, spawns, "begin battle must emit one spawn per staged resident");
        int startCount = 0;
        for (int i = 0; i < sim.events.Count; i++) if (Json.Str(sim.events[i], "type", "") == "start") startCount++;
        Assert.AreEqual(1, startCount);
        for (int i = 0; i < 60 && !sim.ended; i++) sim.AdvanceOneTick();
        Assert.AreEqual(0, CountEvents(sim, "building_hit", "building_destroyed", "fountain_hit"), "no damage in first second after handover");
    }

    [Test]
    public void R10FormalFixturesRunValidMarchBattlesWithConservation()
    {
        foreach (string name in FormalFixtures)
        {
            Day10Config cfg = Cfg(1000, false);
            cfg.kiraHolyFireEnabled = cfg.kiraAutoCast = false;
            R7BattleSummary s = Run(name, cfg, out DestroySimulation sim);
            Assert.IsTrue(sim.ended, name);
            Assert.IsFalse(sim.invalidLayout, name + " invalid=" + string.Join(";", sim.invalidReasons.ToArray()));
            Assert.IsFalse(s.invalid, name);
            Assert.IsTrue(s.rawOutcome == "bad" || s.rawOutcome == "normal" || s.rawOutcome == "true" || s.rawOutcome == "stalled",
                name + " rawOutcome=" + s.rawOutcome + " reason=" + s.outcomeReason);
            Assert.IsTrue(s.conservationOk, name + " conservation failed");
            Assert.AreEqual(0, s.stuck, name + " stuck=" + s.stuck);
            Assert.AreEqual(0, Json.Int(sim.summary, "wallClipViolations", -1), name);
            Assert.AreEqual(0, Json.Int(sim.summary, "reservationLeaks", -1), name);
            Assert.LessOrEqual(s.durationSeconds, sim.cfg.maxDurationSeconds + 1e-6, name);
            Assert.IsTrue(s.rescued + s.dissipated + s.strandedResidents <= s.residentsTotal, name);
            Assert.AreEqual(200.0, Json.Num(sim.summary, "fountainHpMax", 0), 1e-9, name);
            Assert.Greater(s.residentsTotal, 0, name);
            if (s.rawOutcome == "normal" || s.rawOutcome == "true")
                Assert.AreEqual(105.0, s.durationSeconds, 1e-6, name + " dawn survival ends at dawn");
            if (s.rawOutcome == "bad")
            {
                Assert.AreEqual("defeat", s.outcome, name);
                Assert.AreEqual("bad", s.ending, name);
            }
        }
        Day10Config cfgF = Cfg(1000, false);
        cfgF.kiraHolyFireEnabled = cfgF.kiraAutoCast = false;
        R7BattleSummary full = Run("formal_natural_full9_r1162", cfgF, out DestroySimulation fullSim);
        Assert.AreEqual("normal", full.rawOutcome);
        Assert.AreEqual("victory", full.outcome);
        Assert.AreEqual("good", full.ending);
        Assert.GreaterOrEqual(CountEvents(fullSim, "fountain_slot", "fountain_windup", "building_hit"), 1);
    }

    [Test]
    public void R10SlotsFountainAndDeterminism()
    {
        Snapshot snap = Load("formal_natural_management");
        Day10Config cfg = Cfg(1000, false);
        DestroyLayout L = DestroyLayout.Build(snap, cfg);
        Assert.IsTrue(L.IsValid);
        Assert.Greater(L.fountainSlots.Length, 0);
        Assert.LessOrEqual(L.fountainSlots.Length, cfg.destruction.maxFountainAttackers);
        foreach (int bi in L.attackable)
        {
            var db = L.buildings[bi];
            Assert.LessOrEqual(db.slots.Length, db.maxAttackers);
            for (int i = 0; i < db.slots.Length; i++)
                for (int j = i + 1; j < db.slots.Length; j++)
                {
                    int ax = L.X(db.slots[i]), ay = L.Y(db.slots[i]), bx = L.X(db.slots[j]), by = L.Y(db.slots[j]);
                    Assert.GreaterOrEqual(Mathf.Abs(ax - bx) + Mathf.Abs(ay - by), cfg.destruction.slotSpacing,
                        "same building attack slots must keep spacing");
                }
        }
        foreach (int s in L.fountainSlots)
        {
            bool adjacent = false;
            int fx0 = L.X(s), fy0 = L.Y(s);
            for (int k = 0; k < 4; k++)
            {
                int nx = fx0 + L.dirX[k], ny = fy0 + L.dirY[k];
                if (L.In(nx, ny) && snap.fx <= nx && nx < snap.fx + snap.fw && snap.fy <= ny && ny < snap.fy + snap.fh) adjacent = true;
            }
            Assert.IsTrue(adjacent, "fountain slot must be on the fountain rim");
        }

        Day10Config c1 = Cfg(4242, false);
        c1.kiraHolyFireEnabled = c1.kiraAutoCast = false;
        var a1 = new DestroySimulation(snap, c1);
        a1.Run(); a1.FinalizeResult();
        Day10Config c2 = Cfg(4242, false);
        c2.kiraHolyFireEnabled = c2.kiraAutoCast = false;
        var a2 = new DestroySimulation(snap, c2);
        a2.Run(); a2.FinalizeResult();
        Assert.AreEqual(a1.ResultJsonString(false), a2.ResultJsonString(false));
        Assert.Greater(CountEvents(a1, "fountain_windup", "building_hit"), 0);
        int raiders = Json.Int(a1.summary, "raidStarts", 0);
        int provokes = Json.Int(a1.summary, "provokes", 0);
        Assert.Greater(raiders + provokes, 0, "hybrid scheme must exercise raid / provoke");
    }

    [Test]
    public void R10EdgeSnapshotsClassifyOutcomesAndEndings()
    {
        R7BattleSummary empty = Run("test_empty_zero_pop", Cfg(1000), out DestroySimulation eSim);
        Assert.AreEqual("invalid", eSim.outcome);
        Assert.IsTrue(eSim.invalidReasons.Contains("no_residents"));
        Assert.AreEqual("empty", empty.outcome);
        Assert.AreEqual("none", empty.ending);

        R7BattleSummary noRoad = Run("test_blocked_no_road", Cfg(1000), out DestroySimulation nSim);
        Assert.AreEqual("invalid", nSim.outcome);
        Assert.IsTrue(nSim.invalidReasons.Contains("no_reachable_residents"), string.Join(";", nSim.invalidReasons.ToArray()));
        Assert.AreEqual("no_reachable_residents", nSim.outcomeReason);
        Assert.AreEqual("blocked", noRoad.outcome);
        Assert.AreEqual("none", noRoad.ending);

        R7BattleSummary entry = Run("test_entry_blocked", Cfg(1000), out DestroySimulation enSim);
        Assert.IsFalse(enSim.invalidLayout);
        Assert.IsTrue(enSim.ended);
        Assert.Greater(entry.strandedResidents, 0);
        Assert.GreaterOrEqual(enSim.blockedHousesInfo.Count, 1, "blocked house residents must be stranded, not invalidate the town");
        Assert.IsTrue(entry.outcome == "stalled" || entry.outcome == "victory", "entry outcome=" + entry.outcome + " reason=" + entry.outcomeReason);
        Assert.IsTrue(entry.conservationOk);

        R7BattleSummary zero = Run("test_zero_defense", Cfg(1000), out DestroySimulation zSim);
        Assert.IsTrue(zSim.ended);
        Assert.AreEqual(zSim.fountainDestroyed ? "bad" : "normal", zero.rawOutcome);
        Assert.IsTrue(zero.conservationOk);

        Day10Config ngCfg = Cfg(1000, true);
        ngCfg.kiraHolyFireEnabled = ngCfg.kiraAutoCast = true;
        R7BattleSummary heartNg = Run("test_ngplus_heart_management", ngCfg, out DestroySimulation hSim);
        Assert.AreEqual("true", heartNg.rawOutcome);
        Assert.AreEqual("true", heartNg.rawEnding);
        Assert.AreEqual("victory", heartNg.outcome);
        Assert.AreEqual("true", heartNg.ending);
        Assert.IsTrue(hSim.heartBuilt && !hSim.heartDestroyed);
        Day10Config p1Cfg = Cfg(1000, false);
        p1Cfg.kiraHolyFireEnabled = p1Cfg.kiraAutoCast = false;
        R7BattleSummary heartP1 = Run("test_ngplus_heart_management", p1Cfg, out DestroySimulation hSim1);
        Assert.AreEqual("normal", heartP1.rawOutcome);
        Assert.AreEqual("good", heartP1.ending);
        Assert.AreEqual("victory", heartP1.outcome);

        Day10Config shortCfg = Cfg(1000, false);
        shortCfg.kiraHolyFireEnabled = shortCfg.kiraAutoCast = false;
        shortCfg.maxDurationSeconds = 5.0;
        R7BattleSummary to = Run("formal_natural_full9_r1162", shortCfg, out DestroySimulation tSim);
        Assert.AreEqual("timeout", to.rawOutcome);
        Assert.AreEqual("timeout", to.outcome);
        Assert.AreEqual("none", to.ending);
        Assert.AreEqual(5.0, to.durationSeconds, 1e-6);
    }

    [Test]
    public void ChunkedAdvanceMatchesSingleRunOnFull9()
    {
        const int seed = 1000;
        Day10Config cfgA = Cfg(seed, false);
        cfgA.kiraHolyFireEnabled = cfgA.kiraAutoCast = false;
        DestroySimulation a = new DestroySimulation(Load("formal_natural_full9_r1162"), cfgA);
        a.Run();
        a.FinalizeResult();
        string ha = a.ResultJsonString(false);
        R7BattleSummary sa = new R7BattleSummary(a.summary);
        Assert.AreEqual("normal", sa.rawOutcome);
        Assert.IsTrue(sa.conservationOk);

        Day10Config cfgB = Cfg(seed, false);
        cfgB.kiraHolyFireEnabled = cfgB.kiraAutoCast = false;
        DestroySimulation b = new DestroySimulation(Load("formal_natural_full9_r1162"), cfgB);
        b.BeginBattle();
        int[] chunks = { 1, 2, 7, 3, 50, 1, 777, 13 };
        int ci = 0;
        while (!b.ended && ci < 200000)
        {
            int n = chunks[ci % chunks.Length];
            for (int i = 0; i < n && !b.ended; i++) b.AdvanceOneTick();
            ci++;
        }
        b.FinalizeResult();
        string hb = b.ResultJsonString(false);
        Assert.IsTrue(b.ended);
        Assert.AreEqual(a.endTick, b.endTick);
        Assert.AreEqual(ha, hb, "chunked fixed-step advance must match single run");
    }

    [Test]
    public void SameSeedIsReproducible()
    {
        Day10Config c1 = Cfg(4242, false), c2 = Cfg(4242, false), c3 = Cfg(4243, false);
        c1.kiraHolyFireEnabled = c1.kiraAutoCast = false;
        c2.kiraHolyFireEnabled = c2.kiraAutoCast = false;
        c3.kiraHolyFireEnabled = c3.kiraAutoCast = false;
        DestroySimulation a1 = new DestroySimulation(Load("formal_natural_full9_r1162"), c1);
        a1.Run(); a1.FinalizeResult();
        DestroySimulation a2 = new DestroySimulation(Load("formal_natural_full9_r1162"), c2);
        a2.Run(); a2.FinalizeResult();
        DestroySimulation b = new DestroySimulation(Load("formal_natural_full9_r1162"), c3);
        b.Run(); b.FinalizeResult();
        Assert.AreEqual(a1.ResultJsonString(false), a2.ResultJsonString(false));
        Assert.AreEqual(Json.Str(a1.summary, "outcome", ""), Json.Str(b.summary, "outcome", ""));
        Assert.AreEqual(Json.Num(a1.summary, "durationSeconds", 0), Json.Num(b.summary, "durationSeconds", 0), 1e-9);
    }

    [Test]
    public void Art02LibraryLoadsClipsAndCachesSprites()
    {
        var lib = new R7Art02Library();
        try
        {
            Assert.IsTrue(lib.Loaded, lib.LoadError);
            Assert.IsTrue(lib.Has(R7Art02Library.ResId(1, "walk", "SE")));
            Assert.IsTrue(lib.Has(R7Art02Library.ResId(1, "walk_ash", "SW")));
            Assert.IsTrue(lib.Has(R7Art02Library.KiraId("pray")));
            Assert.IsTrue(lib.Has(R7Art02Library.FxId("firering_loop")));
            Assert.IsTrue(lib.Has(R7Art02Library.RelicId("handkerchief01")));
            string id = R7Art02Library.ResId(1, "walk", "SE");
            int frames = lib.FrameCount(id);
            Assert.Greater(frames, 0);
            Sprite a = lib.Sprite(id, 0);
            Sprite b = lib.Sprite(id, 0);
            Assert.IsNotNull(a);
            Assert.AreSame(a, b);
            Assert.IsNotNull(lib.Sprite(id, frames + 1));
            Assert.IsNull(lib.Sprite("no_such_clip", 0));
            Assert.GreaterOrEqual(lib.LoadedSprites, 1);
            Assert.GreaterOrEqual(lib.LoadedTextures, 1);
        }
        finally { lib.Dispose(); }
    }

    [Test]
    public void Art01ManifestBindingsAndCoverage()
    {
        var lib = new R7BuildingArtLibrary();
        try
        {
            Assert.IsTrue(lib.ManifestLoaded, lib.Note);
            Assert.IsTrue(lib.AssetsPresent, lib.Note);
            Assert.AreEqual(63, lib.Buildings.Count);
            Assert.AreEqual(75, lib.StateMap.Count);
            Assert.AreEqual("r56_cafe_v0", lib.ResolveRid("r56_cafe", 0, null, 0));
            Assert.AreEqual("r56_cafe_v1", lib.ResolveRid("r56_cafe", 0, null, 2));
            Assert.AreEqual("r56_cafe_v2", lib.ResolveRid("r56_cafe", 0, null, 4));
            Assert.AreEqual("r56_cafe_v0", lib.ResolveRid("r56_cafe", 0, null, 6));
            Assert.AreEqual("r56_cafe_v1", lib.ResolveRid("r56_cafe", 0, null, 3));
            Assert.AreEqual("heart_of_sea", lib.ResolveRid("heart_of_sea", 7));
            Assert.IsNull(lib.ResolveRid("no_such_style", 0));
            Assert.IsTrue(R7BuildingArtLibrary.IsContractEvent("building_destroyed"));
            Assert.IsTrue(R7BuildingArtLibrary.IsContractEvent("building_collapse_end"));
            Assert.IsFalse(R7BuildingArtLibrary.IsContractEvent("attack"));
            var cafe = lib.Buildings["r56_cafe_v0"];
            Assert.AreEqual(0.92f, cafe.collapseDuration, 0.01f);
            Assert.AreEqual(0.041667f, cafe.pivotY, 0.0001f);
            Assert.AreEqual(6, cafe.sizeW);
            Assert.AreEqual(6, cafe.sizeH);
            Assert.IsTrue(lib.HasSprite("r53_courtyard_house", "damaged", "SE"), "courtyard house damaged SE");
            Assert.IsTrue(lib.HasSprite("r53_courtyard_house", "damaged", "SW"), "courtyard house damaged SW");
            Assert.IsTrue(lib.HasSprite("r53_courtyard_house", "critical", "SE"), "courtyard house critical SE");
            Assert.IsTrue(lib.HasSprite("r53_courtyard_house", "critical", "SW"), "courtyard house critical SW");
            Assert.AreEqual("stilt_house", lib.ResolveRid("stilt_house", 0, "stilt_house", 0));
            Assert.AreEqual("row_house", lib.ResolveRid("row_house", 0, "row_house", 0));
            Assert.AreEqual("pottery_shop", lib.ResolveRid("pottery_shop", 0, "pottery_shop", 0));
            Assert.AreEqual("r53_courtyard_house", lib.ResolveRid("courtyard_house", 0, "courtyard_house", 0));
            Assert.AreEqual("r56_fish_shop_v0", lib.ResolveRid("fish_shop", 0, "fish_shop", 0));
            Assert.AreEqual("r56_fish_shop_v1", lib.ResolveRid("fish_shop", 0, "fish_shop", 2));
            Assert.AreEqual("r56_fish_shop_v2", lib.ResolveRid("fish_shop", 999, "fish_shop", 4));
            Assert.AreEqual("r56_flower_shop_v1", lib.ResolveRid("flower_shop", 0, "flower_shop", 2));
            Assert.AreEqual("r56_grocery_v1", lib.ResolveRid("grocery", 0, "grocery", 2));
            Assert.AreEqual("stall", lib.ResolveRid("stall", 0, "stall", 0));
            Assert.AreEqual("harbor_hut", lib.ResolveRid(null, 3, "harbor_hut", 0));
            Assert.IsTrue(lib.HasSprite("garden_cabin", "ruin", "SE"), "R12.1.3 garden_cabin ruin integrated");
            var bsStilt = new SnapshotBuilding { baseId = "stilt_house", defId = "stilt_house", styleId = "stilt_house", rot = 1 };
            Assert.AreEqual("SE", R7BuildingArtLibrary.DirectionFor(bsStilt));
            var bsWhite = new SnapshotBuilding { baseId = "stone_house", defId = "r59_white_stone_cottage", styleId = "r59_white_stone_cottage", rot = 1 };
            Assert.AreEqual("SW", R7BuildingArtLibrary.DirectionFor(bsWhite));
            var bsFish = new SnapshotBuilding { baseId = "fish_shop", defId = "fish_shop", styleId = "fish_shop", rot = 3 };
            Assert.AreEqual("SW", R7BuildingArtLibrary.DirectionFor(bsFish));
            var bsFishV1 = new SnapshotBuilding { baseId = "fish_shop", defId = "fish_shop", styleId = "fish_shop", rot = 2 };
            Assert.AreEqual("SE", R7BuildingArtLibrary.DirectionFor(bsFishV1));

            Assert.IsTrue(lib.HasSprite("r56_cafe_v0", "damaged", "SE"));
            Assert.IsTrue(lib.HasSprite("harbor_hut", "damaged", "SE"));
            Assert.IsTrue(lib.HasSprite("pottery_shop", "ruin", "SE"));
            Assert.IsTrue(lib.HasSprite("pottery_shop", "damaged", "SE"), "R12.1.3 pottery damage integrated");
            Sprite sp = lib.Sprite("r56_cafe_v0", "damaged", "SE");
            Assert.IsNotNull(sp);
            Assert.AreSame(sp, lib.Sprite("r56_cafe_v0", "damaged", "SE"));
            Assert.IsNotNull(lib.Sprite("r56_cafe_v0", "ruin", "SE"));
            Assert.IsNotNull(lib.Sprite("heart_of_sea", "wreckage", "NA"));
            Assert.GreaterOrEqual(lib.LoadedSprites, 3);
            Assert.Greater(lib.LoadedTextureBytes, 0);
            Assert.IsNull(lib.Sprite("r56_cafe_v0", "no_such_state", "SE"));

            var cov = lib.Coverage(Load("formal_natural_full9_r1162"));
            Assert.AreEqual(true, cov["manifestLoaded"]);
            Assert.AreEqual(true, cov["assetsPresent"]);
            Assert.AreEqual(25, cov["targets"]);
            Assert.AreEqual(25, cov["bound"]);
            Assert.AreEqual(0, cov["unbound"]);
            Assert.Greater((int)cov["spritesFound"], 0);
            var cov60 = lib.Coverage(Load("debug_Town60"));
            Assert.AreEqual(60, cov60["targets"]);
            Assert.AreEqual(60, cov60["bound"]);
            var covBeauty = lib.Coverage(Load("formal_decoration_beautify"));
            Assert.AreEqual(17, covBeauty["targets"]);
            Assert.AreEqual(17, covBeauty["bound"]);
        }
        finally { lib.Dispose(); }
    }

    [Test]
    public void Art03CollapseSequencesManifestTimingAndEviction()
    {
        var lib = new R7CollapseSequenceLibrary();
        try
        {
            Assert.IsTrue(lib.ManifestLoaded, lib.Note);
            Assert.AreEqual(20, lib.SequenceCount);
            Assert.IsNotNull(lib.Find("bakery", "SE"));
            Assert.IsNotNull(lib.Find("r56_cafe_v0", "SE"));
            Assert.IsNull(lib.Find("r56_cafe_v1", "SE"));
            foreach (string rid in new[] { "r60_clock_shop", "r60_tailor" })
            {
                foreach (string dir in new[] { "SE", "SW" })
                {
                    var seq = lib.Find(rid, dir);
                    Assert.IsNotNull(seq, rid + "#" + dir);
                    Assert.AreEqual(33, seq.frames.Length);
                    Assert.AreEqual(2.9, seq.duration, 1e-6);
                    Assert.AreEqual(0.0, seq.frames[0].t, 1e-9);
                    Assert.AreEqual(2.8833333, seq.frames[32].t, 1e-4);
                    if (rid == "r60_tailor") { Assert.Greater(seq.ppu, 400f); Assert.Less(seq.ppu, 460f); }
                    else { Assert.AreEqual(270f, seq.ppu, 0.01f); Assert.AreEqual(0.5f, seq.pivotX, 1e-4f); Assert.AreEqual(0.0416667f, seq.pivotY, 1e-4f); }
                    double sum = 0;
                    foreach (var f in seq.frames) { Assert.IsTrue(lib.HasFrame(seq, f.index), "missing " + f.path); sum += f.duration; }
                    Assert.AreEqual(2.9, sum, 1e-3);
                    Assert.AreEqual(0.016667, seq.frames[32].duration, 1e-4);
                    Assert.AreEqual(0, lib.IndexAt(seq, 0.0));
                    Assert.AreEqual(0, lib.IndexAt(seq, 0.1666));
                    Assert.AreEqual(1, lib.IndexAt(seq, 0.1667));
                    Assert.AreEqual(21, lib.IndexAt(seq, 1.22));
                    Assert.AreEqual(31, lib.IndexAt(seq, 2.8833));
                    Assert.AreEqual(32, lib.IndexAt(seq, 2.9));
                    Assert.AreEqual(32, lib.IndexAt(seq, 30.0));
                }
            }
            foreach (string dir in new[] { "SE", "SE_B", "SW", "SW_B" })
            {
                var hs = lib.Find("r53_courtyard_house", dir);
                Assert.IsNotNull(hs, "r53_courtyard_house#" + dir);
                Assert.AreEqual(33, hs.frames.Length);
                Assert.AreEqual(2.9, hs.duration, 1e-6);
                Assert.AreEqual(270f, hs.ppu, 0.5f);
                Assert.IsTrue(lib.HasFrame(hs, 0) && lib.HasFrame(hs, 32));
            }
            Assert.IsNull(lib.Find("r60_tailor", "NA"));
            Assert.IsNull(lib.Find("no_such_rid", "SE"));
            var clock = lib.Find("r60_clock_shop", "SE");
            Assert.AreEqual(0.5, clock.pivotX, 0.001);
            Assert.AreEqual(0.041667, clock.pivotY, 0.001);
            Assert.AreEqual(270.0, clock.ppu, 0.05);
            Sprite sp = lib.GetFrame(clock, 0);
            Assert.IsNotNull(sp);
            Assert.AreEqual(648, sp.texture.width);
            Assert.AreEqual(648, sp.texture.height);
            R114VisualFit.Entry clockFit = R114VisualFit.TryEntry("r60_clock_shop");
            Assert.IsNotNull(clockFit, "r60_clock_shop R114 fit entry");
            Assert.AreEqual(clock.ppu / clockFit.scale, sp.pixelsPerUnit, 0.01f, "R114 对齐后的倒塌帧 PPU");
            Assert.AreSame(sp, lib.GetFrame(clock, 0));
            Assert.AreEqual(1, lib.LoadedTextures);
            Assert.AreEqual(648L * 648L * 4L, lib.LoadedTextureBytes);
            Assert.IsNotNull(lib.GetFrame(clock, 32));
            Assert.AreEqual(2, lib.LoadedTextures);
            lib.AddUser(clock);
            lib.ReleaseUser(clock);
            Assert.AreEqual(1, lib.LoadedTextures, "only the final frame may stay resident");
            Assert.IsNotNull(lib.GetFrame(clock, 32));
            Assert.IsNotNull(lib.GetFrame(clock, 5));
            lib.TrimBehind(clock, 0.50, 0.05);
            Assert.AreEqual(1, lib.LoadedTextures, "frames behind the playback window are trimmed");
            Assert.IsNotNull(lib.GetFrame(clock, 5));
            lib.ReleaseUser(clock);
            Assert.AreEqual(1, lib.LoadedTextures);
            var houseA = lib.Find("r53_courtyard_house", "SE");
            var houseB = lib.Find("r53_courtyard_house", "SE_B");
            int loadedBefore = lib.LoadedTextures;
            Assert.IsNotNull(lib.GetFrame(houseA, 0));
            Assert.IsNotNull(lib.GetFrame(houseB, 0));
            Assert.AreNotSame(lib.GetFrame(houseA, 0).texture, lib.GetFrame(houseB, 0).texture);
            Assert.IsNotNull(lib.GetFrame(houseA, 32));
            Assert.AreEqual(loadedBefore + 3, lib.LoadedTextures);
            lib.AddUser(houseA);
            lib.ReleaseUser(houseA);
            Assert.AreEqual(loadedBefore + 2, lib.LoadedTextures, "house A keeps only its final frame; house B frame 0 stays until expiry");
            Assert.IsTrue(lib.Find("r53_courtyard_house", "SW_B") != null);
        }
        finally { lib.Dispose(); }
    }

    [Test]
    public void R8CollapseFixturesLoadWithSequenceShops()
    {
        Snapshot street = Load("debug_CollapseStreet");
        Assert.AreEqual(267, street.buildings.Count);
        int clock = 0, tailor = 0, dirSE = 0, dirSW = 0;
        var seqDirs = new Dictionary<string, int>();
        foreach (SnapshotBuilding b in street.buildings)
        {
            string st = b.styleId ?? "";
            if (st != "r60_clock_shop" && st != "r60_tailor") continue;
            if (st == "r60_clock_shop") clock++; else tailor++;
            string d = R7BuildingArtLibrary.DirectionFor(b);
            if (d == "SE") dirSE++; else dirSW++;
            string key = st + "#" + d;
            seqDirs[key] = seqDirs.ContainsKey(key) ? seqDirs[key] + 1 : 1;
        }
        Assert.AreEqual(4, clock);
        Assert.AreEqual(4, tailor);
        Assert.AreEqual(4, dirSE);
        Assert.AreEqual(4, dirSW);
        Assert.AreEqual(2, seqDirs["r60_clock_shop#SE"]);
        Assert.AreEqual(2, seqDirs["r60_clock_shop#SW"]);
        Assert.AreEqual(2, seqDirs["r60_tailor#SE"]);
        Assert.AreEqual(2, seqDirs["r60_tailor#SW"]);
        DestroyLayout ls = DestroyLayout.Build(street, Cfg(1000));
        Assert.IsTrue(ls.IsValid, string.Join(";", ls.invalidReasons.ToArray()));
        Assert.AreEqual(60, ls.attackable.Count);

        Snapshot perf = Load("debug_CollapsePerf");
        Assert.AreEqual(353, perf.buildings.Count);
        int appended = 0, noSlots = 0;
        foreach (SnapshotBuilding b in perf.buildings)
        {
            if (b.uid < 5000) continue;
            appended++;
            Assert.AreEqual(BuildingKind.Shop, b.kind);
            Assert.IsTrue(b.styleId == "r60_clock_shop" || b.styleId == "r60_tailor", b.styleId);
        }
        Assert.AreEqual(86, appended);
        DestroyLayout lp = DestroyLayout.Build(perf, Cfg(1000));
        Assert.IsTrue(lp.IsValid, string.Join(";", lp.invalidReasons.ToArray()));
        foreach (int bi in lp.attackable)
            if (perf.buildings[bi].uid >= 5000 && lp.buildings[bi].slots.Length == 0) noSlots++;
        Assert.AreEqual(86, noSlots, "appended perf shops must never be reachable by natural attacks");
        Assert.AreEqual(146, lp.attackable.Count);
    }

    [Test]
    public void Art03CollapseCache_OnDemandPrefetchInUseIdleRecycleAndReload()
    {
        var lib = new R7CollapseSequenceLibrary();
        try
        {
            var clockA = lib.Find("r60_clock_shop", "SE");
            var clockB = lib.Find("r60_clock_shop", "SW");
            var tailorA = lib.Find("r60_tailor", "SE");
            var houseA = lib.Find("r53_courtyard_house", "SE");
            var houseB = lib.Find("r53_courtyard_house", "SE_B");
            Assert.IsNotNull(clockA);
            Assert.IsNotNull(clockB);
            Assert.IsNotNull(tailorA);
            Assert.IsNotNull(houseA);
            Assert.IsNotNull(houseB);

            // 1) on-demand load works before any collapse
            Assert.IsNotNull(lib.GetFrame(clockA, 0));
            Assert.AreEqual(1, lib.LoadedTextures);
            Assert.IsFalse(lib.AnyUsed, "prefetch alone must not mark the cache as in use");

            // 2) speculative prefetch survives short idle
            lib.Touch(clockA, 0.0);
            lib.ExpireIdle(0.5);
            Assert.AreEqual(1, lib.LoadedTextures, "prefetch frame stays during short idle");

            // 3) first collapse ends prefetch for unused sequences
            lib.AddUser(tailorA);
            Assert.IsTrue(lib.AnyUsed);
            Assert.IsNotNull(lib.GetFrame(tailorA, 0));
            lib.ExpireIdle(0.6);
            Assert.AreEqual(1, lib.LoadedTextures, "unused prefetched sequences evicted once any collapse started");
            Assert.IsTrue(lib.LoadedTextures == 1 && tailorA.textures.ContainsKey(0), "in-use collapse keeps its frames");
            Assert.IsFalse(clockA.textures.ContainsKey(0), "prefetched frame of unused sequence released");

            // 4) in-use frames are never evicted, even past idle
            lib.Touch(tailorA, 0.0);
            lib.ExpireIdle(60.0);
            Assert.IsTrue(tailorA.textures.ContainsKey(0), "frames of a sequence with an active user stay resident");
            Assert.IsNotNull(lib.GetFrame(tailorA, 32));
            lib.ReleaseUser(tailorA);
            Assert.AreEqual(1, lib.LoadedTextures, "released sequence keeps only the final frame resident");
            Assert.IsTrue(tailorA.textures.ContainsKey(32));

            // 5) final frame stays, non-final reloads on demand and is recycled again
            Assert.IsNotNull(lib.GetFrame(tailorA, 10));
            Assert.AreEqual(2, lib.LoadedTextures);
            lib.ExpireIdle(8.1);
            Assert.AreEqual(1, lib.LoadedTextures, "unused sequence frames recycled after idle");

            // 6) reload after release
            lib.AddUser(clockA);
            Assert.IsNotNull(lib.GetFrame(clockA, 0));
            Assert.IsNotNull(lib.GetFrame(clockA, 32));
            Assert.AreEqual(3, lib.LoadedTextures);
            lib.ReleaseUser(clockA);
            Assert.AreEqual(2, lib.LoadedTextures, "each used sequence retains only its own final frame");

            // 7) simultaneous collapses on two sequences keep both in use until each releases
            lib.AddUser(houseA);
            lib.AddUser(houseB);
            Assert.IsNotNull(lib.GetFrame(houseA, 0));
            Assert.IsNotNull(lib.GetFrame(houseB, 0));
            int both = lib.LoadedTextures;
            Assert.AreEqual(4, both);
            lib.ReleaseUser(houseA);
            Assert.IsTrue(lib.LoadedTextures <= both - 1, "releasing one simultaneous collapse recycles its non-final frames");
            lib.ReleaseUser(houseB);

            // 8) long-run cycles: resident frames never exceed distinct final frames
            foreach (var s in new[] { clockB, tailorA, clockA, houseA, houseB })
            {
                lib.AddUser(s);
                for (int i = 0; i < 8; i++) Assert.IsNotNull(lib.GetFrame(s, i * 3));
                Assert.IsNotNull(lib.GetFrame(s, 32));
                lib.ReleaseUser(s);
                lib.ExpireIdle(0.1);
            }
            Assert.AreEqual(5, lib.LoadedTextures, "after 5 recycled collapses only 5 distinct final frames stay resident");
            Assert.LessOrEqual(lib.LoadedTextures, 5);
        }
        finally { lib.Dispose(); }
    }
}
