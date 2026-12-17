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

    static Day10Config Cfg(int seed, bool ngPlus = false, string scheme = null)
    {
        Day10Config c = R7Day10Mode.BuildConfig(ngPlus);
        c.seed = seed;
        if (!string.IsNullOrEmpty(scheme)) c.endingScheme = scheme;
        return c;
    }

    [Test]
    public void ConfigDefaultsToR6SchemeAndPlaythroughFlag()
    {
        Day10Config c1 = R7Day10Mode.BuildConfig(false);
        Day10Config c2 = R7Day10Mode.BuildConfig(true);
        Assert.AreEqual("r6", c1.endingScheme);
        Assert.IsFalse(c1.endingNgPlus);
        Assert.IsTrue(c2.endingNgPlus);
        Assert.AreEqual(20261217, c1.seed);
        Assert.Greater(c1.fountainMaxDurability, 0.0);
        Assert.Greater(c1.openingSeconds, 0.0);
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
    public void EdgeTestSnapshotsClassifyOutcomesAndEndings()
    {
        var empty = new Simulation(Load("test_empty_zero_pop"), Cfg(1000));
        empty.Run(); empty.FinalizeResult();
        Assert.AreEqual("empty", empty.result.summary.outcome);
        Assert.AreEqual("none", empty.result.summary.ending);

        var noRoad = new Simulation(Load("test_blocked_no_road"), Cfg(1000));
        noRoad.Run(); noRoad.FinalizeResult();
        Assert.AreEqual("blocked", noRoad.result.summary.outcome);
        Assert.AreEqual("none", noRoad.result.summary.ending);

        var entry = new Simulation(Load("test_entry_blocked"), Cfg(1000));
        entry.Run(); entry.FinalizeResult();
        Assert.AreEqual("blocked", entry.result.summary.outcome);
        Assert.AreEqual("none", entry.result.summary.ending);
        Assert.GreaterOrEqual(entry.blockedHousesInfo.Count, 1);

        var zero = new Simulation(Load("test_zero_defense"), Cfg(1000));
        zero.Run(); zero.FinalizeResult();
        Assert.AreEqual("defeat", zero.result.summary.outcome);
        Assert.AreEqual("bad", zero.result.summary.ending);
        Assert.AreEqual("bad", zero.result.summary.r6LegacyEnding);

        var heart = new Simulation(Load("test_ngplus_heart_management"), Cfg(1000, true, "r6"));
        heart.Run(); heart.FinalizeResult();
        Assert.AreEqual("victory", heart.result.summary.outcome);
        Assert.AreEqual("true", heart.result.summary.ending);
        Assert.AreEqual("true", heart.result.summary.r6LegacyEnding);

        Day10Config shortCfg = Cfg(1000);
        shortCfg.maxDurationSeconds = 5.0;
        var to = new Simulation(Load("formal_natural_full9"), shortCfg);
        to.Run(); to.FinalizeResult();
        Assert.AreEqual("timeout", to.result.summary.outcome);
        Assert.AreEqual("none", to.result.summary.ending);
        Assert.AreEqual(5.0, to.result.summary.durationSeconds, 1e-6);
    }

    [Test]
    public void R6SchemeEndingMatchesLegacyOnAllFormalFixtures()
    {
        foreach (string name in FormalFixtures)
        {
            foreach (bool ng in new[] { false, true })
            {
                var sim = new Simulation(Load(name), Cfg(1000, ng, "r6"));
                sim.Run();
                sim.FinalizeResult();
                SimSummary s = sim.result.summary;
                Assert.IsTrue(sim.ended, name);
                Assert.IsFalse(string.IsNullOrEmpty(s.outcome), name);
                Assert.AreEqual(s.ending, s.r6LegacyEnding, name + " ng=" + ng + " outcome=" + s.outcome + " ending=" + s.ending);
                Assert.AreEqual("r6", s.endingScheme);
            }
        }
    }

    [Test]
    public void ChunkedAdvanceMatchesSingleRunOnFull9()
    {
        const int seed = 1000;
        var a = new Simulation(Load("formal_natural_full9"), Cfg(seed, false, "r6"));
        a.Run();
        a.FinalizeResult();
        string ha = a.ResultJsonString(false);
        SimSummary sa = a.result.summary;
        Assert.AreEqual("victory", sa.outcome);
        Assert.AreEqual("good", sa.ending);
        Assert.Greater(sa.durationSeconds, 30.0);
        Assert.Greater(sa.rescued, 0);
        Assert.Greater(sa.attacksLanded, 0);
        Assert.AreEqual(16, sa.residentsTotal);

        var b = new Simulation(Load("formal_natural_full9"), Cfg(seed, false, "r6"));
        int[] chunks = { 1, 2, 7, 3, 50, 1, 777, 13 };
        int ci = 0;
        while (!b.ended && ci < 100000)
        {
            b.AdvanceToTick(b.tick + chunks[ci % chunks.Length]);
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
        var a1 = new Simulation(Load("formal_natural_full9"), Cfg(4242));
        a1.Run(); a1.FinalizeResult();
        var a2 = new Simulation(Load("formal_natural_full9"), Cfg(4242));
        a2.Run(); a2.FinalizeResult();
        var b = new Simulation(Load("formal_natural_full9"), Cfg(4243));
        b.Run(); b.FinalizeResult();
        Assert.AreEqual(a1.ResultJsonString(false), a2.ResultJsonString(false));
        Assert.AreEqual(a1.result.summary.outcome, b.result.summary.outcome);
        Assert.AreEqual(a1.result.summary.durationSeconds, b.result.summary.durationSeconds, 1e-9);
    }

    [Test]
    public void ExperimentalEndingSchemesAreSelectableWithoutChangingBattle()
    {
        var r6 = new Simulation(Load("formal_natural_full9"), Cfg(1000, false, "r6"));
        r6.Run(); r6.FinalizeResult();
        Assert.AreEqual("victory", r6.result.summary.outcome);
        Assert.AreEqual("good", r6.result.summary.ending);
        Assert.AreEqual("r6", r6.result.summary.endingScheme);

        string[] schemes = { "a", "b", "c", "d" };
        foreach (string scheme in schemes)
        {
            var sim = new Simulation(Load("formal_natural_full9"), Cfg(1000, true, scheme));
            sim.Run(); sim.FinalizeResult();
            SimSummary s = sim.result.summary;
            Assert.AreEqual(r6.result.summary.outcome, s.outcome, scheme);
            Assert.AreEqual(r6.result.summary.durationSeconds, s.durationSeconds, 1e-9, scheme);
            Assert.AreEqual(r6.result.summary.fountainDurability, s.fountainDurability, 1e-9, scheme);
            Assert.AreEqual(scheme, s.endingScheme);
            Assert.IsTrue(s.ending == "good" || s.ending == "true" || s.ending == "bad", scheme + " ending=" + s.ending);
        }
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
        Assert.IsTrue(lib.ManifestLoaded, lib.Note);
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

        var cov = lib.Coverage(Load("formal_natural_full9"));
        Assert.AreEqual(true, cov["manifestLoaded"]);
        Assert.AreEqual(7, cov["targets"]);
        Assert.AreEqual(6, cov["bound"]);
        Assert.AreEqual(1, cov["unbound"]);
        var cov60 = lib.Coverage(Load("debug_Town60"));
        Assert.AreEqual(60, cov60["targets"]);
        Assert.AreEqual(60, cov60["bound"]);
        var covBeauty = lib.Coverage(Load("formal_decoration_beautify"));
        Assert.AreEqual(17, covBeauty["targets"]);
        Assert.AreEqual(17, covBeauty["bound"]);
    }
}
