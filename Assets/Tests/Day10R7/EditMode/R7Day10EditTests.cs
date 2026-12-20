using System.Collections.Generic;
using Day10;
using Day10R7;
using NUnit.Framework;
using UnityEngine;

public class R7Day10EditTests
{
    static readonly string[] AllFixtures =
    {
        "formal_natural_full9", "formal_natural_management", "formal_residential_dense",
        "formal_peripheral_residential", "formal_commerce_first", "formal_decoration_beautify",
        "debug_Town60", "debug_Town100",
    };
    static readonly string[] FormalFixtures =
    {
        "formal_natural_full9", "formal_natural_management", "formal_residential_dense",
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

    [Test]
    public void ConfigDefaultsToA4DestroyAndPlaythroughFlag()
    {
        Day10Config c1 = R7Day10Mode.BuildConfig(false);
        Day10Config c2 = R7Day10Mode.BuildConfig(true);
        Assert.AreEqual("a4_destroy", c1.endingScheme);
        Assert.AreEqual("destroy", c1.battleMode);
        Assert.IsNotNull(c1.destruction);
        Assert.AreEqual("B", c1.destruction.StrategyChar.ToString());
        Assert.AreEqual(600.0, c1.maxDurationSeconds, 1e-9);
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
        Snapshot full9 = Load("formal_natural_full9");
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
        Assert.AreEqual(56, full9.buildings.Count);
        Assert.AreEqual(26, road);
        Assert.AreEqual(104, roadCells);
        Assert.AreEqual(2, res);
        Assert.AreEqual(5, shop);
        Assert.AreEqual(2, other);
        Assert.AreEqual(21, deco);
        Assert.AreEqual(16, full9.populationTotal);
        Assert.AreEqual(0, r61);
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
    public void FormalFull9SplitRoadLayoutIsAcceptedAndReachesOutcome()
    {
        Snapshot snap = Load("formal_natural_full9");
        Day10Config cfg = Cfg(1000, false);
        DestroyLayout L = DestroyLayout.Build(snap, cfg);
        Assert.AreEqual(2, L.compCount, "full9 must keep its two walkable road components");
        Assert.IsTrue(L.IsValid, "split road network must not invalidate a legal free-layout town");
        Assert.AreEqual(-1, L.sharedComp);
        Assert.IsTrue(L.warnings.Contains("split_road_network:stall,harbor_hut,garden_cabin,stall,bakery,grocery,fish_shop"));
        Assert.AreEqual(7, L.attackable.Count);
        int roadCells = 0;
        foreach (SnapshotBuilding b in snap.buildings) if (b.kind == BuildingKind.Road) roadCells += b.w * b.h;
        Assert.AreEqual(104, roadCells, "player town road cells must stay untouched");

        R7BattleSummary s = Run("formal_natural_full9", cfg, out DestroySimulation sim);
        Assert.IsFalse(sim.invalidLayout);
        Assert.IsFalse(s.invalid);
        Assert.AreEqual("normal", s.rawOutcome);
        Assert.AreEqual("good", s.ending);
        Assert.AreEqual("victory", s.outcome);
        Assert.AreEqual("all_residents_resolved", s.outcomeReason);
        Assert.AreEqual(7, s.buildingsTotal);
        Assert.AreEqual(3, s.buildingsDestroyed);
        Assert.AreEqual(4, s.buildingsSurvived);
        Assert.AreEqual(16, s.residentsTotal);
        Assert.AreEqual(0, s.rescued);
        Assert.IsTrue(s.conservationOk, "resolved + stranded must equal total residents");
        Assert.AreEqual(16, s.dissipated + s.strandedResidents);
        Assert.Greater(s.strandedResidents, 0);
        Assert.Greater(s.strandedDuringBattle, 0);
        Assert.AreEqual(0, s.stuck);
        Assert.AreEqual(0, Json.Int(sim.summary, "wallClipViolations", -1));
        Assert.AreEqual(0, Json.Int(sim.summary, "reservationLeaks", -1));
        Assert.Greater(s.attacksLanded, 0);
        Assert.Less(s.durationSeconds, cfg.maxDurationSeconds);
        int hits = 0, stages = 0, destroyed = 0, strandedEvents = 0;
        foreach (var e in sim.events)
        {
            string ty = Json.Str(e, "type", "");
            if (ty == "building_hit") hits++;
            else if (ty == "building_damage_stage") stages++;
            else if (ty == "building_destroyed") destroyed++;
            else if (ty == "stranded") strandedEvents++;
        }
        Assert.Greater(hits, 0);
        Assert.Greater(stages, 0);
        Assert.AreEqual(3, destroyed);
        Assert.Greater(strandedEvents, 0);
    }

    [Test]
    public void FormalFixturesRunValidDestroyBattlesWithConservation()
    {
        foreach (string name in FormalFixtures)
        {
            R7BattleSummary s = Run(name, Cfg(1000, false), out DestroySimulation sim);
            Assert.IsTrue(sim.ended, name);
            Assert.IsFalse(sim.invalidLayout, name + " invalid=" + string.Join(";", sim.invalidReasons.ToArray()));
            Assert.IsFalse(s.invalid, name);
            Assert.IsTrue(s.rawOutcome == "bad" || s.rawOutcome == "normal" || s.rawOutcome == "true",
                name + " rawOutcome=" + s.rawOutcome + " reason=" + s.outcomeReason);
            Assert.IsTrue(s.ending == "bad" || s.ending == "good" || s.ending == "true", name + " ending=" + s.ending);
            Assert.IsTrue(s.outcome == "defeat" || s.outcome == "victory", name + " outcome=" + s.outcome);
            Assert.IsTrue(s.conservationOk, name + " conservation failed");
            Assert.AreEqual(0, s.stuck, name + " stuck=" + s.stuck);
            Assert.AreEqual(0, Json.Int(sim.summary, "wallClipViolations", -1), name);
            Assert.AreEqual(0, Json.Int(sim.summary, "reservationLeaks", -1), name);
            Assert.LessOrEqual(s.durationSeconds, sim.cfg.maxDurationSeconds + 1e-6, name);
            Assert.IsTrue(s.rescued + s.dissipated + s.strandedResidents <= s.residentsTotal, name);
        }
        R7BattleSummary full = Run("formal_natural_full9", Cfg(1000, false), out _);
        Assert.AreEqual("normal", full.rawOutcome);
        Assert.AreEqual(3, full.buildingsDestroyed);
    }

    [Test]
    public void EdgeTestSnapshotsClassifyOutcomesAndEndings()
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
        Assert.AreEqual("normal", entry.rawOutcome);
        Assert.AreEqual("victory", entry.outcome);
        Assert.AreEqual("good", entry.ending);
        Assert.GreaterOrEqual(enSim.blockedHousesInfo.Count, 1, "blocked house residents must be stranded, not invalidate the town");
        Assert.Greater(entry.strandedResidents, 0);

        R7BattleSummary zero = Run("test_zero_defense", Cfg(1000), out _);
        Assert.AreEqual("bad", zero.rawOutcome);
        Assert.AreEqual("defeat", zero.outcome);
        Assert.AreEqual("bad", zero.ending);

        R7BattleSummary heartNg = Run("test_ngplus_heart_management", Cfg(1000, true), out DestroySimulation hSim);
        Assert.AreEqual("true", heartNg.rawOutcome);
        Assert.AreEqual("true", heartNg.rawEnding);
        Assert.AreEqual("victory", heartNg.outcome);
        Assert.AreEqual("true", heartNg.ending);
        Assert.IsTrue(hSim.heartBuilt && !hSim.heartDestroyed);
        R7BattleSummary heartP1 = Run("test_ngplus_heart_management", Cfg(1000, false), out DestroySimulation hSim1);
        Assert.AreEqual("normal", heartP1.rawOutcome);
        Assert.AreEqual("good", heartP1.ending);
        Assert.AreEqual(heartNg.buildingsDestroyed, heartP1.buildingsDestroyed);
        Assert.AreEqual(heartNg.durationSeconds, heartP1.durationSeconds, 1e-9);

        Day10Config shortCfg = Cfg(1000);
        shortCfg.maxDurationSeconds = 5.0;
        R7BattleSummary to = Run("formal_natural_full9", shortCfg, out DestroySimulation tSim);
        Assert.AreEqual("timeout", to.rawOutcome);
        Assert.AreEqual("timeout", to.outcome);
        Assert.AreEqual("none", to.ending);
        Assert.AreEqual(5.0, to.durationSeconds, 1e-6);
    }

    [Test]
    public void ChunkedAdvanceMatchesSingleRunOnFull9()
    {
        const int seed = 1000;
        DestroySimulation a = new DestroySimulation(Load("formal_natural_full9"), Cfg(seed, false));
        a.Run();
        a.FinalizeResult();
        string ha = a.ResultJsonString(false);
        R7BattleSummary sa = new R7BattleSummary(a.summary);
        Assert.AreEqual("normal", sa.rawOutcome);
        Assert.AreEqual(3, sa.buildingsDestroyed);
        Assert.AreEqual(4, sa.buildingsSurvived);
        Assert.AreEqual(16, sa.residentsTotal);
        Assert.Greater(sa.strandedResidents, 0);

        DestroySimulation b = new DestroySimulation(Load("formal_natural_full9"), Cfg(seed, false));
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
        DestroySimulation a1 = new DestroySimulation(Load("formal_natural_full9"), Cfg(4242));
        a1.Run(); a1.FinalizeResult();
        DestroySimulation a2 = new DestroySimulation(Load("formal_natural_full9"), Cfg(4242));
        a2.Run(); a2.FinalizeResult();
        DestroySimulation b = new DestroySimulation(Load("formal_natural_full9"), Cfg(4243));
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
            Assert.AreEqual(51, lib.Buildings.Count);
            Assert.AreEqual(57, lib.StateMap.Count);
            Assert.AreEqual("r56_cafe_v0", lib.ResolveRid("r56_cafe", 0));
            Assert.AreEqual("r56_cafe_v1", lib.ResolveRid("r56_cafe", 1));
            Assert.AreEqual("r56_cafe_v2", lib.ResolveRid("r56_cafe", 2));
            Assert.AreEqual("r56_cafe_v0", lib.ResolveRid("r56_cafe", 3));
            Assert.AreEqual("heart_of_sea", lib.ResolveRid("heart_of_sea", 7));
            Assert.IsNull(lib.ResolveRid("no_such_style", 0));
            Assert.IsTrue(R7BuildingArtLibrary.IsContractEvent("building_destroyed"));
            Assert.IsTrue(R7BuildingArtLibrary.IsContractEvent("building_collapse_end"));
            Assert.IsFalse(R7BuildingArtLibrary.IsContractEvent("attack"));
            var cafe = lib.Buildings["r56_cafe_v0"];
            Assert.AreEqual(0.92f, cafe.collapseDuration, 0.01f);
            Assert.AreEqual(0.041667f, cafe.pivotY, 0.0001f);
            Assert.AreEqual(4, cafe.sizeW);
            Assert.AreEqual(4, cafe.sizeH);
            string stableStall = R7BuildingArtLibrary.StableSkinForBase("stall", 0);
            Assert.IsTrue(stableStall == "r60_fish_stall" || stableStall == "r60_flower_cart" || stableStall == "r60_lemonade_cart" || stableStall == "r60_vegetable_stall", stableStall);
            Assert.IsNull(R7BuildingArtLibrary.StableSkinForBase("no_base", 0));
            Assert.IsNotNull(lib.ResolveRid("stall", 0, "stall"));
            Assert.IsNotNull(lib.ResolveRid(null, 3, "harbor_hut"));

            Assert.IsTrue(lib.HasSprite("r56_cafe_v0", "damaged", "SE"));
            Sprite sp = lib.Sprite("r56_cafe_v0", "damaged", "SE");
            Assert.IsNotNull(sp);
            Assert.AreSame(sp, lib.Sprite("r56_cafe_v0", "damaged", "SE"));
            Assert.IsNotNull(lib.Sprite("r56_cafe_v0", "ruin", "SE"));
            Assert.IsNotNull(lib.Sprite("heart_of_sea", "wreckage", "NA"));
            Assert.GreaterOrEqual(lib.LoadedSprites, 3);
            Assert.Greater(lib.LoadedTextureBytes, 0);
            Assert.IsNull(lib.Sprite("r56_cafe_v0", "no_such_state", "SE"));

            var cov = lib.Coverage(Load("formal_natural_full9"));
            Assert.AreEqual(true, cov["manifestLoaded"]);
            Assert.AreEqual(true, cov["assetsPresent"]);
            Assert.AreEqual(7, cov["targets"]);
            Assert.AreEqual(6, cov["bound"]);
            Assert.AreEqual(1, cov["unbound"]);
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
            Assert.AreEqual(8, lib.SequenceCount);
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
                    Assert.Greater(seq.ppu, 400f);
                    Assert.Less(seq.ppu, 460f);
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
                Assert.AreEqual(231.127f, hs.ppu, 0.5f);
                Assert.IsTrue(lib.HasFrame(hs, 0) && lib.HasFrame(hs, 32));
            }
            Assert.IsNull(lib.Find("r60_tailor", "NA"));
            Assert.IsNull(lib.Find("no_such_rid", "SE"));
            var clock = lib.Find("r60_clock_shop", "SE");
            Assert.AreEqual(0.506123, clock.pivotX, 0.001);
            Assert.AreEqual(0.087831, clock.pivotY, 0.001);
            Assert.AreEqual(407.445, clock.ppu, 0.05);
            Sprite sp = lib.GetFrame(clock, 0);
            Assert.IsNotNull(sp);
            Assert.AreEqual(648, sp.texture.width);
            Assert.AreEqual(648, sp.texture.height);
            Assert.AreEqual(clock.ppu, sp.pixelsPerUnit, 0.01f);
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
}
