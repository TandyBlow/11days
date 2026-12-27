using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Day10R7;
using NUnit.Framework;
using UnityEngine;
using D10 = Day10;

// R12.1.3 Day10 reworked art integration, R73 houses, warp04 door and pottery sequence contract.
public class R1213Day10Tests
{
    static string AssetPath(string rel)
    {
        return Path.Combine(Application.dataPath, rel.Replace('/', Path.DirectorySeparatorChar));
    }

    static string Streaming(string rel)
    {
        return Path.Combine(Application.streamingAssetsPath, rel.Replace('/', Path.DirectorySeparatorChar));
    }

    static void PngSize(string path, out int w, out int h)
    {
        byte[] b = File.ReadAllBytes(path);
        w = (b[16] << 24) | (b[17] << 16) | (b[18] << 8) | b[19];
        h = (b[20] << 24) | (b[21] << 16) | (b[22] << 8) | b[23];
    }

    static readonly string[] R73Keys =
    {
        "base_r53_warp04", "base_ta_resident_03", "base_ta_resident_04", "r59_white_stone_cottage",
        "base_r54_green_house", "r59_flower_vine_cabin", "r59_color_terrace", "base_ta_resident_02",
    };

    static readonly string[] R73States = { "warn", "hit1", "leak1", "hit2", "leak2", "open" };

    [Test]
    public void StaticManifestCompleteAndMappedFilesMatch()
    {
        var lib = new R7BuildingArtLibrary();
        try
        {
            Assert.IsTrue(lib.ManifestLoaded, lib.Note);
            Assert.AreEqual(63, lib.Buildings.Count, "R12.1.3 manifest building count");
            int se = 0, sw = 0;
            foreach (var kv in lib.Buildings)
            {
                var art = kv.Value;
                if (art.rid == "heart_of_sea")
                {
                    foreach (string st in new[] { "cracked", "critical", "wreckage" })
                        Assert.IsTrue(lib.HasSprite(art.rid, st, "NA"), "heart state " + st);
                    continue;
                }
                string[] need = { "damaged", "critical", "ruin", "ruin_smolder" };
                Dictionary<string, object> dirStates;
                Assert.IsTrue(art.states.TryGetValue("SE", out dirStates), art.rid + " SE states");
                foreach (string st in need)
                {
                    string rel = lib.SpritePath(art.rid, st, "SE");
                    Assert.IsFalse(string.IsNullOrEmpty(rel), art.rid + " missing SE " + st);
                    Assert.IsTrue(lib.HasSprite(art.rid, st, "SE"), art.rid + " file missing SE " + st);
                }
                se++;
                if (art.states.TryGetValue("SW", out dirStates) && dirStates.Count > 0)
                {
                    foreach (string st in need)
                    {
                        string rel = lib.SpritePath(art.rid, st, "SW");
                        Assert.IsFalse(string.IsNullOrEmpty(rel), art.rid + " missing SW " + st);
                        Assert.IsTrue(lib.HasSprite(art.rid, st, "SW"), art.rid + " file missing SW " + st);
                    }
                    sw++;
                }
            }
            Assert.AreEqual(62, se, "complete SE damage/ruin coverage");
            Assert.AreEqual(51, sw, "complete SW damage/ruin coverage");

            string mapCsv = AssetPath("../_r1213/out/R1213_day10_asset_mapping.csv");
            Assert.IsTrue(File.Exists(mapCsv), "mapping csv missing: " + mapCsv);
            string[] lines = File.ReadAllLines(mapCsv);
            Assert.AreEqual(24, lines.Length, "23 mapping rows + header");
            int files = 0;
            for (int i = 1; i < lines.Length; i++)
            {
                string[] c = lines[i].Split(',');
                Assert.GreaterOrEqual(c.Length, 8, "csv row " + i);
                string rid = c[5], dir = c[6];
                string[] states = c[7].Split(';');
                string[] newFiles = c[2].Split(';');
                Assert.AreEqual(states.Length, newFiles.Length, "row " + i + " state/file count");
                for (int j = 0; j < states.Length; j++)
                {
                    string p = AssetPath("../" + newFiles[j]);
                    Assert.IsTrue(File.Exists(p), "mapped output missing " + newFiles[j]);
                    Assert.AreEqual(newFiles[j].Replace('\\', '/'), "Assets/StreamingAssets/Day10R7/Art01/" + c[8].Split(';')[j], "row " + i + " manifest rel");
                    Assert.AreEqual(c[7].Split(';')[j], states[j]);
                    string rel = lib.SpritePath(rid, states[j], dir);
                    Assert.AreEqual(c[8].Split(';')[j], rel, "manifest binding " + rid + "/" + dir + "/" + states[j]);
                    files++;
                }
            }
            Assert.AreEqual(46, files, "23 inputs expanded to 46 state files");
        }
        finally { lib.Dispose(); }
    }

    [Test]
    public void R73EightHousesSixStatesDimsDoorsAndSockets()
    {
        var world = new R7Art01World();
        try
        {
            Assert.IsTrue(world.Loaded, world.LoadError);
            foreach (string key in R73Keys)
            {
                R73Library.Def def;
                Assert.IsTrue(R73Library.Instance.TryGet(key, out def), key);
                Assert.AreEqual(6, def.states.Count, key + " states");
                Assert.GreaterOrEqual(def.doors.Count, 1, key + " doors");
                int idx = def.idx;
                foreach (string st in R73States)
                {
                    Rect r;
                    Assert.IsTrue(def.states.TryGetValue(st, out r), key + " state rect " + st);
                    string p = Streaming("Day10R7/R73/houses/" + idx.ToString("00") + "/" + st + ".png");
                    Assert.IsTrue(File.Exists(p), p);
                    int w, h; PngSize(p, out w, out h);
                    Assert.AreEqual((int)Math.Round(r.width), w, key + "/" + st + " width");
                    Assert.AreEqual((int)Math.Round(r.height), h, key + "/" + st + " height");
                    Assert.Greater(r.width, 0f); Assert.Greater(r.height, 0f);
                }
                foreach (var dv in def.doors)
                {
                    float xc = dv.x * 1200f, bottom = (1f - dv.y) * 1200f;
                    Assert.GreaterOrEqual(xc, def.body.x, key + " door left in body");
                    Assert.LessOrEqual(xc, def.body.z, key + " door right in body");
                    Assert.GreaterOrEqual(bottom, def.body.y, key + " door top in body");
                    Assert.LessOrEqual(bottom, def.body.w, key + " door bottom in body");
                }
                string[] dirs = key.StartsWith("r59_", StringComparison.Ordinal) ? new[] { "SE", "SW" } : new[] { "SE" };
                foreach (string dir in dirs)
                {
                    Vector2[] wd;
                    Assert.IsTrue(world.TryDoors(key, dir, out wd), key + "#" + dir + " sockets");
                    Assert.AreEqual(def.doors.Count, wd.Length, key + "#" + dir + " world socket count");
                    for (int i = 0; i < wd.Length; i++)
                    {
                        float wx = dir == "SW" ? 1f - def.doors[i].x : def.doors[i].x;
                        Assert.AreEqual(wx, wd[i].x, 1e-4f, key + "#" + dir + " socket x order " + i);
                        Assert.AreEqual(def.doors[i].y, wd[i].y, 1e-4f, key + "#" + dir + " socket y order " + i);
                    }
                }
            }
            R73Library.Def w4;
            Assert.IsTrue(R73Library.Instance.TryGet("base_r53_warp04", out w4));
            Assert.AreEqual(1, w4.doors.Count);
            Assert.AreEqual(0.725f, w4.doors[0].x, 1e-4f);
            Assert.AreEqual(0.178333f, w4.doors[0].y, 1e-4f);
            Assert.AreEqual(870f, w4.flow.x, 0.2f);
            Assert.AreEqual(986f, w4.flow.y, 0.2f);
        }
        finally { world.Dispose(); }
    }

    [Test]
    public void Warp04DoorIsCourtyardGateNotRoof()
    {
        var world = new R7Art01World();
        try
        {
            Assert.IsTrue(world.TryDoors("base_r53_warp04", "SE", out Vector2[] doors));
            Assert.AreEqual(1, doors.Length);
            Assert.AreEqual(0.725f, doors[0].x, 1e-4f);
            Assert.AreEqual(0.178333f, doors[0].y, 1e-4f);
            Assert.AreNotEqual(0.369167f, doors[0].x, "old roof door x");
            Assert.AreNotEqual(0.37f, doors[0].y, "old roof door y");
            R72Cal cal;
            Assert.IsTrue(R72Cal.TryGet("base_r53_warp04", out cal));
            Assert.AreEqual(870f, cal.doorClosed.x, 0.01f);
            Assert.AreEqual(986f, cal.doorClosed.y, 0.01f);
            Assert.Greater(cal.doorClosed.y, 900f, "door threshold sits at ground, not roof");
            Assert.AreEqual(cal.doorClosed.x, cal.flow.x, 0.01f);
            Assert.AreEqual(cal.doorClosed.y, cal.flow.y, 0.01f);
            Rect body;
            Assert.IsTrue(R73HouseLayer.BodyLocalRect("base_r53_warp04", false, out body));
            Vector3 local = R7Art01World.DoorLocalOffset(doors[0]);
            Assert.IsTrue(body.Contains(new Vector2(local.x, local.y)), "door local inside opaque body rect");
            Assert.Less(local.y, 0.6f, "door is near ground not roof");
        }
        finally { world.Dispose(); }
    }

    [Test]
    public void FixtureResidenceMatrixAndNegativeCounterexamples()
    {
        D10.Snapshot snap = R7TownSnapshotBuilder.LoadFixture("test_r1213_houses");
        Assert.IsNotNull(snap, "test_r1213_houses fixture missing");
        Assert.AreEqual(119, snap.buildings.Count);
        int res = 0, r73Res = 0, apt = 0;
        var keys = new HashSet<string>();
        var lib = new R7BuildingArtLibrary();
        var world = new R7Art01World();
        try
        {
            foreach (var b in snap.buildings)
            {
                if (b.kind != D10.BuildingKind.Residence) continue;
                res++;
                string hk = R7Art01World.ResolveHouseKey(b);
                if (Array.IndexOf(R73Keys, hk) < 0)
                {
                    apt++;
                    Assert.AreEqual("apartment", b.baseId, "only unworked residence kept for static matrix");
                    continue;
                }
                r73Res++;
                keys.Add(hk);
                R73Library.Def def;
                Assert.IsTrue(R73Library.Instance.TryGet(hk, out def), hk);
                string dir = R7Art01World.DirectionFor(b);
                Vector2[] doors;
                Assert.IsTrue(world.TryDoors(hk, dir, out doors), hk + "#" + dir);
                Assert.AreEqual(def.doors.Count, doors.Length, hk + "#" + dir);
                Vector2[] artDoors;
                Assert.IsTrue(world.TryDoors(hk, dir, out artDoors));
                for (int i = 0; i < doors.Length; i++)
                {
                    float wx = dir == "SW" ? 1f - def.doors[i].x : def.doors[i].x;
                    Assert.AreEqual(wx, doors[i].x, 1e-4f, hk + "#" + dir + " door order");
                }
                foreach (string st in new[] { "warn", "open", "empty" })
                    Assert.IsNotNull(world.HouseSprite(hk, st, dir), hk + "#" + dir + "#" + st);
            }
            Assert.AreEqual(12, res);
            Assert.AreEqual(11, r73Res);
            Assert.AreEqual(1, apt);
            Assert.AreEqual(8, keys.Count);
            var cov = lib.Coverage(snap);
            Assert.AreEqual(0, Convert.ToInt32(cov["missingSpriteRefs"]), "missing damage/ruin refs");
            Assert.AreEqual(0, Convert.ToInt32(cov["unbound"]), "unbound attackable buildings");
            Assert.AreEqual(Convert.ToInt32(cov["targets"]), Convert.ToInt32(cov["bound"]));
            Assert.AreEqual((Convert.ToInt32(cov["bound"]) - 1) * 4 + 3, Convert.ToInt32(cov["spritesFound"]), "4 states per building + 3 heart states");

            // negative: wrong skin/direction/alias and unknown ids never resolve
            Assert.IsNull(lib.Sprite("pottery_shop", "damaged", "SW"), "pottery has no SW damage art");
            Assert.IsNull(lib.Sprite("garden_cabin", "critical", "SW"), "garden cabin has no SW damage art");
            Assert.IsNull(lib.Sprite("no_such_building", "damaged", "SE"));
            Assert.AreNotEqual("r60_clock_shop", lib.ResolveRid("pottery_shop", 0, "pottery_shop", 0), "pottery must not alias clock shop");
            Assert.AreEqual(0, lib.MissingCount);
            Assert.IsFalse(lib.HasSprite("base_r53_warp04", "damaged", "SE"), "house overlay key is not a static building rid");
            R73Library.Def oldStyleDoor;
            Assert.IsTrue(R73Library.Instance.TryGet("base_r53_warp04", out oldStyleDoor));
            Assert.Greater(oldStyleDoor.doors[0].y, 0.15f, "warp04 door bottom normalized");
        }
        finally { lib.Dispose(); world.Dispose(); }
    }

    [Test]
    public void PotteryCollapseTimingFirstSecondLastAndHold()
    {
        var lib = new R7CollapseSequenceLibrary();
        try
        {
            Assert.IsTrue(lib.ManifestLoaded, lib.Note);
            var seq = lib.Find("pottery_shop", "SE");
            Assert.IsNotNull(seq, "pottery_shop SE sequence");
            Assert.IsNull(lib.Find("pottery_shop", "SW"));
            Assert.AreEqual(33, seq.frames.Length);
            Assert.AreEqual(2.9, seq.duration, 1e-6);
            Assert.AreEqual(270f, seq.ppu, 1e-4f);
            Assert.AreEqual(0.5f, seq.pivotX, 1e-4f);
            Assert.AreEqual(0.041666668f, seq.pivotY, 1e-4f);
            double sum = 0;
            foreach (var f in seq.frames) { Assert.IsTrue(File.Exists(f.path), f.path); sum += f.duration; }
            Assert.AreEqual(2.9, sum, 1e-3);
            Assert.AreEqual(0.0, seq.frames[0].t, 1e-9);
            Assert.AreEqual(2.8833333, seq.frames[32].t, 1e-6);
            Assert.AreEqual(0, lib.IndexAt(seq, 0.0));
            Assert.AreEqual(0, lib.IndexAt(seq, 0.1666));
            Assert.AreEqual(1, lib.IndexAt(seq, 0.1667));
            Assert.AreEqual(32, lib.IndexAt(seq, 2.8833333));
            Assert.AreEqual(32, lib.IndexAt(seq, 10.0));

            TextAsset ta = Resources.Load<TextAsset>("Day10R7/collapse_manifest");
            Assert.IsNotNull(ta);
            var root = D10.Json.Parse(ta.text) as Dictionary<string, object>;
            var seqs = D10.Json.Obj(root["sequences"]);
            var pot = D10.Json.Obj(D10.Json.Obj(seqs["pottery_shop"])["SE"]);
            var frames = D10.Json.Arr(pot["frames"]);
            Assert.AreEqual(33, frames.Count);
            var f0 = D10.Json.Obj(frames[0]);
            var f1 = D10.Json.Obj(frames[1]);
            Assert.AreEqual("_r1213/ext_day10/animation/0001.png", D10.Json.Str(f0, "r1213_source", ""));
            Assert.AreEqual("_r1213/ext_day10/Optional/0011.png", D10.Json.Str(f1, "r1213_source", ""));
            Assert.AreEqual("22e4e219b22b6eee113e9d2085b4cc514d63ee5730b5dbe3897ea253b8aa3a65", D10.Json.Str(f0, "sha256", ""));
            Assert.AreEqual("2f4093b6b4eb3274e2be4aa6e04c6a3b1fe2f64df316b84e94c0ddd6cc37e419", D10.Json.Str(f1, "sha256", ""));
            var sync = D10.Json.Obj(pot["sync"]);
            Assert.AreEqual("16119044c1c1a50c197b5080fad299fd234709e2ac66ab1cd537f21b939e3e5a", D10.Json.Str(sync, "sequence_sha256_r1213", ""));
            var hold = D10.Json.Arr(sync["last_hold_indices"]);
            Assert.AreEqual(3, hold.Count);
            Assert.AreEqual(29, Convert.ToInt32(hold[0]));

            int w, h;
            byte[] px0 = R7CollapseSequenceLibrary.DecodePng(File.ReadAllBytes(seq.frames[0].path), out w, out h);
            Assert.IsNotNull(px0); Assert.AreEqual(648, w); Assert.AreEqual(648, h);
            int alpha0 = 0;
            for (int i = 3; i < px0.Length; i += 4) if (px0[i] >= 128) alpha0++;
            Assert.Greater(alpha0, 1000, "first frame has body alpha");
            byte[] pxL = R7CollapseSequenceLibrary.DecodePng(File.ReadAllBytes(seq.frames[32].path), out w, out h);
            Assert.IsNotNull(pxL); Assert.AreEqual(648, w); Assert.AreEqual(648, h);
            int alphaL = 0;
            for (int i = 3; i < pxL.Length; i += 4) if (pxL[i] >= 128) alphaL++;
            Assert.Greater(alphaL, 1000, "last frame has ruin alpha");
            string formalDamaged = AssetPath("StreamingAssets/Day10R7/Art01/assets_destruction/destroy/d10_destroy_pottery_shop_damaged_SE_000.png");
            string formalRuin = AssetPath("StreamingAssets/Day10R7/Art01/assets_destruction/destroy/d10_destroy_pottery_shop_ruin_SE_000.png");
            Assert.IsTrue(File.Exists(formalDamaged));
            Assert.IsTrue(File.Exists(formalRuin));
        }
        finally { lib.Dispose(); }
    }
}
