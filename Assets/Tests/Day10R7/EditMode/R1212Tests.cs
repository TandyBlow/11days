using System.Collections.Generic;
using System.IO;
using Day10;
using Day10R7;
using NUnit.Framework;
using UnityEngine;

public class R1212Tests
{
    static string Streaming(string rel) { return Path.Combine(Application.streamingAssetsPath, rel); }

    [Test]
    public void ManifestInventoryAndBaseMappingsAreExplicit()
    {
        var lib = new R7BuildingArtLibrary();
        try
        {
            Assert.IsTrue(lib.ManifestLoaded, lib.Note);
            Assert.AreEqual(63, lib.Buildings.Count);
            Assert.AreEqual(75, lib.StateMap.Count);
            var expectBase = new Dictionary<string, string>
            {
                { "harbor_hut", "harbor_hut" }, { "garden_cabin", "garden_cabin" }, { "stone_house", "stone_house" },
                { "stilt_house", "stilt_house" }, { "row_house", "row_house" }, { "villa", "villa" },
                { "apartment", "apartment" }, { "pottery_shop", "pottery_shop" }, { "coastal_restaurant", "coastal_restaurant" },
                { "stall", "stall" }, { "bakery", "bakery" }, { "courtyard_house", "r53_courtyard_house" },
            };
            foreach (var kv in expectBase)
            {
                Assert.AreEqual(kv.Value, lib.ResolveRid(kv.Key, 0, kv.Key, 0), kv.Key);
                Assert.AreEqual(kv.Value, lib.ResolveRid(kv.Key, 12345, kv.Key, 0), kv.Key + " uid ignored");
                Assert.IsTrue(lib.Buildings.ContainsKey(kv.Value), kv.Value);
            }
            foreach (var def in R6SkinCatalog.Defs)
                Assert.AreEqual(def.id, lib.ResolveRid(def.id, 7, def.baseId, 0), def.id);
            Assert.AreEqual("r56_fish_shop_v0", lib.ResolveRid("fish_shop", 0, "fish_shop", 0));
            Assert.AreEqual("r56_fish_shop_v0", lib.ResolveRid("fish_shop", 0, "fish_shop", 1));
            Assert.AreEqual("r56_fish_shop_v1", lib.ResolveRid("fish_shop", 0, "fish_shop", 2));
            Assert.AreEqual("r56_fish_shop_v1", lib.ResolveRid("fish_shop", 1, "fish_shop", 3));
            Assert.AreEqual("r56_fish_shop_v2", lib.ResolveRid("fish_shop", 2, "fish_shop", 4));
            Assert.AreEqual("r56_cafe_v1", lib.ResolveRid("cafe", 3, "cafe", 2));
            Assert.AreEqual("r56_flower_shop_v2", lib.ResolveRid("flower_shop", 4, "flower_shop", 4));
            Assert.AreEqual("r56_grocery_v2", lib.ResolveRid("grocery", 5, "grocery", 4));
            Assert.IsNull(lib.ResolveRid("no_such_style", 0));
        }
        finally { lib.Dispose(); }
    }

    [Test]
    public void LegacyWrongAliasesAreGone()
    {
        var lib = new R7BuildingArtLibrary();
        try
        {
            Assert.AreEqual("stilt_house", lib.ResolveRid("stilt_house", 0, "stilt_house", 0));
            Assert.AreNotEqual("r59_shell_cottage", lib.ResolveRid("stilt_house", 0, "stilt_house", 0));
            Assert.AreEqual("row_house", lib.ResolveRid("row_house", 0, "row_house", 0));
            Assert.AreNotEqual("r59_color_terrace", lib.ResolveRid("row_house", 0, "row_house", 0));
            Assert.AreEqual("r56_fish_shop_v2", lib.ResolveRid("fish_shop", 0, "fish_shop", 4));
            Assert.AreNotEqual("r56_fish_shop_v1", lib.ResolveRid("fish_shop", 0, "fish_shop", 4));
            Assert.AreEqual("pottery_shop", lib.ResolveRid("pottery_shop", 0, "pottery_shop", 0));
            Assert.AreNotEqual("r60_clock_shop", lib.ResolveRid("pottery_shop", 0, "pottery_shop", 0));
            Assert.AreEqual("r59_color_terrace", lib.ResolveRid("r59_color_terrace", 0, "garden_cabin", 0));
            Assert.AreEqual("r60_fish_stall", lib.ResolveRid("r60_fish_stall", 0, "stall", 0));
            Assert.AreEqual("garden_cabin", lib.ResolveRid("garden_cabin", 0, "garden_cabin", 0));
            Assert.IsTrue(lib.HasSprite("garden_cabin", "damaged", "SE"), "R12.1.3 garden_cabin damaged integrated");
            Assert.IsTrue(lib.HasSprite("stall", "ruin", "SE"), "R12.1.3 stall ruin integrated");
            Assert.IsTrue(lib.HasSprite("pottery_shop", "damaged", "SE"), "R12.1.3 pottery damaged integrated");
            Assert.IsTrue(lib.HasSprite("pottery_shop", "ruin", "SE"));
        }
        finally { lib.Dispose(); }
    }

    [Test]
    public void DirectionFollowsManagementOrientation()
    {
        var legacy = new SnapshotBuilding { baseId = "stone_house", defId = "stone_house", styleId = "stone_house", rot = 1 };
        Assert.AreEqual("SE", R7BuildingArtLibrary.DirectionFor(legacy));
        var court = new SnapshotBuilding { baseId = "courtyard_house", defId = "courtyard_house", styleId = "courtyard_house", rot = 1 };
        Assert.AreEqual("SE", R7BuildingArtLibrary.DirectionFor(court));
        var skin = new SnapshotBuilding { baseId = "stone_house", defId = "r59_white_stone_cottage", styleId = "r59_white_stone_cottage", rot = 1 };
        Assert.AreEqual("SW", R7BuildingArtLibrary.DirectionFor(skin));
        var fish = new SnapshotBuilding { baseId = "fish_shop", defId = "fish_shop", styleId = "fish_shop", rot = 5 };
        Assert.AreEqual("SW", R7BuildingArtLibrary.DirectionFor(fish));
        var heart = new SnapshotBuilding { baseId = "heart_of_sea", defId = "heart_of_sea", styleId = "heart_of_sea", rot = 0 };
        Assert.AreEqual("NA", R7BuildingArtLibrary.DirectionFor(heart));
    }

    [Test]
    public void StaticStatesMatchAcceptedInputsAndManifestFiles()
    {
        var lib = new R7BuildingArtLibrary();
        try
        {
            Assert.IsTrue(lib.HasSprite("r60_clock_shop", "damaged", "SW"));
            Assert.IsTrue(lib.HasSprite("r60_clock_shop", "ruin", "SW"));
            Assert.IsTrue(lib.HasSprite("r56_cafe_v2", "damaged", "SE"));
            Assert.IsTrue(lib.HasSprite("r56_cafe_v2", "ruin", "SW"));
            Assert.IsTrue(lib.HasSprite("r59_color_terrace", "ruin", "SE"));
            Assert.IsTrue(lib.HasSprite("r59_color_terrace", "ruin", "SW"));
            Assert.IsTrue(lib.HasSprite("harbor_hut", "damaged", "SE"));
            Assert.IsTrue(lib.HasSprite("harbor_hut", "ruin", "SE"));
            Assert.AreEqual(lib.Buildings["r60_clock_shop"].sizeW, 6);
            Assert.AreEqual(lib.Buildings["r60_clock_shop"].sizeH, 4);
            var cov = lib.Coverage(R7TownSnapshotBuilder.LoadFixture("formal_natural_full9_r1162"));
            Assert.AreEqual(cov["targets"], cov["bound"]);
            Assert.AreEqual(0, cov["unbound"]);
        }
        finally { lib.Dispose(); }
    }

    [Test]
    public void CollapseSequencesIncrementalMergeAndDeterministicSelection()
    {
        var lib = new R7CollapseSequenceLibrary();
        try
        {
            Assert.IsTrue(lib.ManifestLoaded, lib.Note);
            Assert.AreEqual(20, lib.SequenceCount);
            foreach (string rid in new[] { "bakery", "garden_cabin", "stall", "apartment", "stone_house", "stilt_house", "row_house",
                "r56_fish_shop_v0", "r56_cafe_v0", "r56_flower_shop_v0", "coastal_restaurant" })
            {
                var ns = lib.Find(rid, "SE");
                Assert.IsNotNull(ns, "r1214 sequence " + rid);
                Assert.AreEqual(33, ns.frames.Length, rid);
                Assert.AreEqual(2.9, ns.duration, 1e-6, rid);
            }
            Assert.IsNull(lib.Find("r56_cafe_v1", "SE"));
            Assert.IsNull(lib.Find("r56_flower_shop_v2", "SE"));
            var pairs = new[]
            {
                new[] { "r60_clock_shop", "SE" }, new[] { "r60_clock_shop", "SW" }, new[] { "pottery_shop", "SE" },
                new[] { "r53_courtyard_house", "SE" }, new[] { "r53_courtyard_house", "SW" },
                new[] { "r53_courtyard_house", "SE_B" }, new[] { "r53_courtyard_house", "SW_B" },
            };
            foreach (var pair in pairs)
            {
                string rid = pair[0], dir = pair[1], k = rid + "_" + dir;
                var s = lib.Find(rid, dir);
                Assert.IsNotNull(s, k);
                Assert.AreEqual(33, s.frames.Length, k);
                Assert.AreEqual(2.9, s.duration, 1e-6, k);
                Assert.AreEqual(270f, s.ppu, 0.01f, k);
                Assert.AreEqual(0.5f, s.pivotX, 1e-4f, k);
                Assert.AreEqual(0.0416667f, s.pivotY, 1e-4f, k);
                double sum = 0;
                for (int i = 0; i < s.frames.Length; i++)
                {
                    Assert.IsTrue(lib.HasFrame(s, i), k + ":" + i);
                    Assert.AreEqual(i == 32 ? 2.8833333 : s.frames[i].t, s.frames[i].t, 1e-6, "ordered " + k);
                    sum += s.frames[i].duration;
                }
                Assert.AreEqual(2.9, sum, 1e-3, k);
            }
            Assert.IsNotNull(lib.Find("r60_tailor", "SE"));
            Assert.IsNotNull(lib.Find("r60_tailor", "SW"));
            Assert.IsNull(lib.Find("r60_instrument_shop", "SW"), "pottery sequence must not bind clock/instrument alias");
            var art = new R7BuildingArtLibrary();
            try { Assert.AreNotEqual("r60_clock_shop", art.ResolveRid("pottery_shop", 0, "pottery_shop", 0)); }
            finally { art.Dispose(); }
            var a = R7BattleWorld.CourtyardSeqKey(101, 0);
            Assert.AreEqual(a, R7BattleWorld.CourtyardSeqKey(101, 0), "stable across loads");
            var set = new HashSet<string>();
            for (int uid = 1; uid <= 40; uid++) set.Add(R7BattleWorld.CourtyardSeqKey(uid, uid & 1));
            Assert.IsTrue(set.Contains("SE") && set.Contains("SE_B") && set.Contains("SW") && set.Contains("SW_B"));
        }
        finally { lib.Dispose(); }
    }

    [Test]
    public void DoorMasksWorldAndR73Coordinates()
    {
        var world = new R7Art01World();
        Assert.IsTrue(world.Loaded, world.LoadError);
        foreach (string key in new[] { "base_r54_green_house", "base_ta_resident_02", "base_ta_resident_03", "base_ta_resident_04",
            "r59_color_terrace", "r59_flower_vine_cabin", "r59_white_stone_cottage" })
        {
            string[] dirs = key == "r59_color_terrace" || key == "r59_flower_vine_cabin" || key == "r59_white_stone_cottage" ? new[] { "SE", "SW" } : new[] { "SE" };
            int expected = key == "base_ta_resident_04" || key == "r59_color_terrace" ? 3 : 1;
            foreach (string dir in dirs)
            {
                Vector2[] doors;
                Assert.IsTrue(world.TryDoors(key, dir, out doors), key + "#" + dir);
                Assert.AreEqual(expected, doors.Length, key + "#" + dir + " door count");
                foreach (string st in new[] { "warn", "open", "empty" })
                {
                    Assert.IsNotNull(world.HouseSprite(key, st, dir), key + "#" + dir + "#" + st);
                    string fn = Streaming("Day10R7/Art01/assets_world/house/d10_house_" + key + "_" + st + "_" + dir + "_000.png");
                    Assert.IsTrue(File.Exists(fn), fn);
                }
            }
        }
        Vector2[] ctSw;
        Assert.IsTrue(world.TryDoors("r59_color_terrace", "SW", out ctSw));
        Assert.AreEqual(0.54375f, ctSw[0].x, 1e-4f, "SW sockets follow mirrored R73 door order");
        Assert.AreEqual(0.32083f, ctSw[2].x, 1e-4f, "SW sockets follow mirrored R73 door order");
        Vector3 off = R7Art01World.DoorLocalOffset(ctSw[0]);
        Assert.AreEqual((ctSw[0].x - 0.5f) * 2.4f, off.x, 1e-5f, "no extra SW flip");

        R73Library.Def def;
        Assert.IsTrue(R73Library.Instance.TryGet("r59_color_terrace", out def));
        Assert.AreEqual(3, def.doors.Count);
        Assert.AreEqual(0.45625f, def.doors[0].x, 1e-4f);
        Assert.AreEqual(0.57375f, def.doors[1].x, 1e-4f);
        Assert.AreEqual(0.67917f, def.doors[2].x, 1e-4f);
        Assert.AreEqual(547.5f, def.flow.x, 0.2f);
        Assert.AreEqual(936f, def.flow.y, 0.2f);
        Assert.IsTrue(R73Library.Instance.TryGet("r59_flower_vine_cabin", out def));
        Assert.AreEqual(636.5f, def.flow.x, 0.2f);
        Assert.IsTrue(R73Library.Instance.TryGet("r59_white_stone_cottage", out def));
        Assert.AreEqual(745f, def.flow.x, 0.2f);
        Assert.IsTrue(R73Library.Instance.TryGet("base_ta_resident_03", out def), "R12.1.3 stone_house overlay integrated");
        Assert.AreEqual(1, def.doors.Count);
        Assert.AreEqual(0.3925f, def.doors[0].x, 1e-4f);
        Assert.AreEqual(471f, def.flow.x, 0.2f);
        Assert.AreEqual(989.004f, def.flow.y, 0.2f);
        Assert.IsTrue(R73Library.Instance.TryGet("base_ta_resident_04", out def), "R12.1.3 row_house overlay integrated");
        Assert.AreEqual(3, def.doors.Count);
        Assert.AreEqual(0.53333f, def.doors[0].x, 1e-4f);
        Assert.AreEqual(0.65208f, def.doors[1].x, 1e-4f);
        Assert.AreEqual(0.77917f, def.doors[2].x, 1e-4f);
        Assert.IsTrue(R73Library.Instance.TryGet("base_r53_warp04", out def), "R12.1.3 courtyard house overlay integrated");
        Assert.AreEqual(1, def.doors.Count);
        Assert.AreEqual(0.725f, def.doors[0].x, 1e-4f);
        Assert.AreEqual(0.178333f, def.doors[0].y, 1e-4f);
        Assert.AreEqual(870f, def.flow.x, 0.2f);
        Assert.AreEqual(986f, def.flow.y, 0.2f);
    }
}
