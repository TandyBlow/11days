using System.Collections.Generic;
using EconomyR3;
using MobileUIR5;
using NUnit.Framework;
using UnityEngine;

public class R1213UiAssetsEditTests
{
    static readonly string[] ComboIds =
    {
        "afternoon_garden", "seafood_street", "sweet_corner", "cozy_community", "music_plaza", "country_market",
        "care_community", "fishing_market", "farm_workshop", "floral_street", "night_alley", "garden_class",
        "sea_breeze_villa", "artisan_lane", "view_terrace", "waterside_farm",
    };

    static readonly string[] StatusIds =
    {
        "road_off", "stock_empty", "stock_full", "low_visits", "revenue_up", "revenue_down", "ready", "combo", "work",
    };

    static readonly string[] Poses = { "Joy", "Think", "Map", "Sleepy" };

    [Test]
    public void ComboRulesAndBadgesCoverSixteenSingleResolutionAssets()
    {
        string path = Application.dataPath + "/Resources/EconomyR3/r12_rules.json";
        var root = ER3Json.Parse(System.IO.File.ReadAllText(path, System.Text.Encoding.UTF8)) as Dictionary<string, object>;
        Assert.IsNotNull(root);
        var combos = J.Arr(root, "combos");
        Assert.AreEqual(16, combos.Count);
        var seen = new HashSet<string>();
        foreach (var o in combos)
        {
            var c = J.Obj(o);
            string id = J.Str(c, "id");
            Assert.IsTrue(seen.Add(id), "duplicate combo " + id);
            Assert.IsFalse(string.IsNullOrEmpty(J.Str(c, "name")), id + " name");
            Assert.IsFalse(string.IsNullOrEmpty(J.Str(c, "effect")), id + " effect");
            Assert.GreaterOrEqual(J.Arr(c, "members").Count, 2, id + " members");
            Sprite sp = R5TownArt.ComboBadge(id);
            Assert.IsNotNull(sp, "missing badge " + id);
            Assert.AreEqual(256, sp.texture.width, id + " width");
            Assert.AreEqual(256, sp.texture.height, id + " height");
        }
        CollectionAssert.AreEquivalent(ComboIds, seen);
        foreach (string id in ComboIds) Assert.IsNotNull(R5TownArt.ComboBadge(id), id);
        Assert.IsNull(R5TownArt.ComboBadge("__none__"));
    }

    [Test]
    public void StatusIconsCoverNineSupportedCodesAt128()
    {
        foreach (string id in StatusIds)
        {
            Sprite sp = R5TownArt.StatusIcon(id);
            Assert.IsNotNull(sp, "missing status icon " + id);
            // R12.3：断路改用 512 水彩气泡 warning 图标，其余沿用 128 旧图标
            int expect = id == "road_off" ? 512 : 128;
            Assert.AreEqual(expect, sp.texture.width, id);
            Assert.AreEqual(expect, sp.texture.height, id);
        }
        Assert.IsNull(R5TownArt.StatusIcon("__none__"));
    }

    [Test]
    public void KiraEyeRectMatchesUnityBottomLeft240x350And36PoseDayMappings()
    {
        Assert.AreEqual(640, R5TownArt.KiraSize);
        Assert.AreEqual(240, R5TownArt.EyeLeft);
        Assert.AreEqual(350, R5TownArt.KiraSize - R5TownArt.EyeTop - R5TownArt.EyeH);
        Assert.AreEqual(160, R5TownArt.EyeW);
        Assert.AreEqual(100, R5TownArt.EyeH);
        var mappings = new HashSet<string>();
        int patchAssets = 0;
        foreach (string pose in Poses)
        {
            Assert.IsNotNull(Resources.Load<Texture2D>("R1213/Kira/Base/" + pose), "missing base " + pose);
            for (int day = 1; day <= 9; day++)
            {
                mappings.Add(pose + "_D" + day.ToString("00"));
                Texture2D patch = pose == "Joy" || day <= 1 ? null : Resources.Load<Texture2D>("R1213/Kira/Patch/" + pose + "_D" + day.ToString("00"));
                if (pose != "Joy" && day >= 2)
                {
                    Assert.IsNotNull(patch, "missing patch " + pose + " day " + day);
                    patchAssets++;
                }
                if (pose == "Joy" || day <= 1) Assert.IsNull(patch);
            }
        }
        Assert.AreEqual(36, mappings.Count);
        Assert.AreEqual(24, patchAssets);
    }

    [Test]
    public void KiraCompositeReplacesOnlyNonZeroAlphaPatchPixelsInsideEyeRect()
    {
        const int N = R5TownArt.KiraSize;
        int left = R5TownArt.EyeLeft;
        int bottom = N - R5TownArt.EyeTop - R5TownArt.EyeH;
        foreach (string pose in Poses)
        {
            Texture2D baseTex = Resources.Load<Texture2D>("R1213/Kira/Base/" + pose);
            Color32[] bp = baseTex.GetPixels32();
            for (int day = 1; day <= 9; day++)
            {
                Texture2D comp = R5TownArt.BuildComposite(pose, day, false);
                Assert.IsNotNull(comp, pose + " day " + day);
                Assert.AreEqual(N, comp.width);
                Assert.AreEqual(N, comp.height);
                Color32[] cp = comp.GetPixels32();
                Texture2D patch = pose == "Joy" || day <= 1 ? null : Resources.Load<Texture2D>("R1213/Kira/Patch/" + pose + "_D" + day.ToString("00"));
                Color32[] pp = patch != null ? patch.GetPixels32() : null;
                int mismatches = 0;
                int replaced = 0;
                for (int y = 0; y < N; y++)
                {
                    for (int x = 0; x < N; x++)
                    {
                        int i = y * N + x;
                        Color32 exp = bp[i];
                        if (pp != null && x >= left && x < left + R5TownArt.EyeW && y >= bottom && y < bottom + R5TownArt.EyeH)
                        {
                            int pi = (y - bottom) * R5TownArt.EyeW + (x - left);
                            if (pp[pi].a > 0) { exp = pp[pi]; replaced++; }
                        }
                        Color32 got = cp[i];
                        if (got.r != exp.r || got.g != exp.g || got.b != exp.b || got.a != exp.a) mismatches++;
                    }
                }
                UnityEngine.Object.DestroyImmediate(comp);
                Assert.AreEqual(0, mismatches, pose + " day " + day + " mismatches");
                if (patch != null) Assert.Greater(replaced, 0, pose + " day " + day + " replaced");
            }
        }
    }
}
