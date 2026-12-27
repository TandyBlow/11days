using System;
using System.Collections;
using System.Collections.Generic;
using Day10;
using Day10R7;
using EconomyR3;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class R1212PlayTests
{
    string caseDir;

    [OneTimeSetUp]
    public void OneTimeSetUp() => TestSaveIsolation.Enter();

    [OneTimeTearDown]
    public void OneTimeTearDown() => TestSaveIsolation.Exit();

    [SetUp]
    public void SetUp()
    {
        caseDir = TestSaveIsolation.NewCaseDir();
        Time.timeScale = 1f;
        GameManager.ShouldLoadGame = false;
        GameManager.IsNewGamePlusPending = false;
        EconomyR3Mode.ResetStatics();
        EconomyR3Mode.EditorForceOn = true;
        R7Day10Flow.ResetStatics();
        R7Day10Mode.ResetStatics();
    }

    [TearDown]
    public void TearDown()
    {
        Time.timeScale = 1f;
        GameManager.ShouldLoadGame = false;
        GameManager.IsNewGamePlusPending = false;
        EconomyR3Mode.EditorForceOn = false;
        EconomyR3Mode.ResetStatics();
        R7Day10Flow.ResetStatics();
        R7Day10Mode.ResetStatics();
        TestSaveIsolation.EndCase(caseDir);
    }

    R7BattleController testCtl;
    R7Day10Flow testFlow;

    IEnumerator LoadFlow()
    {
        testCtl = null; testFlow = null;
        SceneManager.LoadScene("SampleScene");
        yield return null;
        float timeout = 20f;
        while (timeout > 0f && (GameManager.Instance == null || EconomyR3Runtime.Instance == null
            || EconomyR3Runtime.Instance.engine == null || BuildManager.Instance == null
            || BuildManager.Instance.GetGrid() == null))
        {
            timeout -= Time.unscaledDeltaTime; yield return null;
        }
        Snapshot snap = R7TownSnapshotBuilder.LoadFixture("test_r1212_inspect");
        Assert.IsNotNull(snap, "inspect fixture missing");
        var go = new GameObject("[R1212FlowTest]");
        testFlow = go.AddComponent<R7Day10Flow>();
        testFlow.BeginWithSnapshot(snap, "fixture:test_r1212_inspect", new Dictionary<string, object>(), false);
        float ready = 30f;
        while (ready > 0f && (R7BattleController.Instance == null || !R7BattleController.Instance.initialized))
        {
            ready -= Time.unscaledDeltaTime; yield return null;
        }
        testCtl = R7BattleController.Instance;
        Assert.IsNotNull(testCtl, "controller missing");
        Assert.IsNotNull(testCtl.world, "world missing");
        Assert.IsTrue(testCtl.initialized, "controller not initialized");
        testCtl.autoPauseEnabled = false;
        testCtl.SetPaused(true);
        yield return null;
    }

    void Cleanup(R7Day10Flow flow, R7BattleController ctl)
    {
        if (flow != null) UnityEngine.Object.Destroy(flow.gameObject);
        if (ctl != null) UnityEngine.Object.Destroy(ctl.gameObject);
    }

    int FindRid(R7BattleController ctl, string rid, string preferBase = null)
    {
        for (int i = 0; i < ctl.snap.buildings.Count; i++)
        {
            var info = ctl.world.InspectInfo(i, 0);
            if (info == null) continue;
            if ((info["rid"] as string) == rid)
            {
                if (string.IsNullOrEmpty(preferBase) || ctl.snap.buildings[i].baseId == preferBase) return i;
            }
        }
        return -1;
    }

    [UnityTest]
    public IEnumerator InspectStatesCollapseDoorsAndFallbackUseRealWorld()
    {
        yield return LoadFlow();
        R7BattleController ctl = testCtl; R7Day10Flow flow = testFlow;
        R7BattleWorld world = ctl.world;
        int clock = FindRid(ctl, "r60_clock_shop");
        int color = FindRid(ctl, "r59_color_terrace");
        int garden = FindRid(ctl, "garden_cabin");
        int court = FindRid(ctl, "r53_courtyard_house");
        Assert.GreaterOrEqual(clock, 0);
        Assert.GreaterOrEqual(color, 0);
        Assert.GreaterOrEqual(garden, 0);
        Assert.GreaterOrEqual(court, 0);

        // multi-door house layers
        Assert.AreEqual(3, world.HouseDoorCount(color));
        Vector3 a0, a1, a2, anchor;
        Assert.IsTrue(world.GetHouseDoorWorld(color, 0, out a0, out anchor));
        Assert.IsTrue(world.GetHouseDoorWorld(color, 1, out a1, out anchor));
        Assert.IsTrue(world.GetHouseDoorWorld(color, 2, out a2, out anchor));
        Assert.Greater(Vector3.Distance(a0, a1), 0.05f);
        Assert.Greater(Vector3.Distance(a1, a2), 0.05f);

        // normal / warn / open / empty states
        Assert.IsTrue(world.InspectApplyState(color, "warn"));
        world.Tick(0, 0, true, 1f, 0);
        yield return new WaitForSecondsRealtime(0.08f);
        world.Tick(0, 0, true, 1f, 0);
        Assert.AreEqual("warn", world.InspectInfo(color, 0)["houseState"]);
        Assert.IsTrue(world.InspectApplyState(color, "open"));
        yield return new WaitForSecondsRealtime(0.08f);
        world.Tick(0, 0, true, 1f, 0);
        Assert.AreEqual("open", world.InspectInfo(color, 0)["houseState"]);
        Assert.IsTrue(world.InspectApplyState(color, "empty"));
        yield return new WaitForSecondsRealtime(0.08f);
        world.Tick(0, 0, true, 1f, 0);
        Assert.AreEqual("empty", world.InspectInfo(color, 0)["houseState"]);
        Assert.IsTrue(world.InspectApplyState(color, "normal"));
        Assert.AreEqual("normal", world.InspectInfo(color, 0)["houseState"]);

        // damaged then full sequence collapse to ruin
        Assert.IsTrue(world.InspectApplyState(clock, "damaged"));
        var dmg = world.InspectInfo(clock, 0);
        Assert.AreEqual("damaged", dmg["state"]);
        Assert.IsTrue((dmg["resource"] as string ?? "").Contains("r60_clock_shop_damaged"));
        double t0 = 10.0;
        Assert.IsTrue(world.InspectCollapse(clock, false, t0));
        Assert.AreEqual(1, world.ActiveCollapseCount);
        for (int i = 0; i <= 70; i++)
        {
            world.Tick(t0 + i * 0.05, 0, true, 1f, 0);
            yield return null;
        }
        var end = world.InspectInfo(clock, t0 + 3.5);
        Assert.AreEqual(Convert.ToInt32(end["lastFrame"]), Convert.ToInt32(end["frame"]), "collapse must reach last frame");
        Assert.AreEqual(2, Convert.ToInt32(end["collapseState"]), "sequence collapse done");
        Assert.IsTrue((bool)end["overlayActive"]);
        Assert.IsTrue((bool)end["originalsHidden"]);
        Assert.AreEqual("ruin", end["state"]);
        world.InspectResetAll();
        Assert.AreEqual(0, world.SequenceCollapseCount);

        // multi-collapse reuses sequence views without duplicate overlay layers
        var seqIdx = new List<int>();
        for (int i = 0; i < ctl.snap.buildings.Count && seqIdx.Count < 4; i++)
            if (world.HasSequenceArt(i)) seqIdx.Add(i);
        Assert.AreEqual(4, seqIdx.Count);
        foreach (int bi in seqIdx) Assert.IsTrue(world.InspectCollapse(bi, false, 20.0));
        Assert.AreEqual(4, world.ActiveCollapseCount);
        for (int i = 0; i <= 70; i++)
        {
            world.Tick(20.0 + i * 0.05, 0, true, 1f, 0);
            yield return null;
        }
        foreach (int bi in seqIdx)
        {
            var info = world.InspectInfo(bi, 23.5);
            Assert.AreEqual(2, Convert.ToInt32(info["collapseState"]));
            Assert.IsTrue((bool)info["overlayActive"]);
            Assert.IsTrue((bool)info["originalsHidden"]);
        }
        Assert.AreEqual(4, world.SequenceCollapseCount, "no duplicate collapse views");
        world.InspectResetAll();

        // old-effect legacy collapse for compare
        Assert.IsTrue(world.InspectCollapse(clock, true, 30.0));
        for (int i = 0; i <= 40; i++) { world.Tick(30.0 + i * 0.05, 0, true, 1f, 0); yield return null; }
        Assert.AreEqual(4, Convert.ToInt32(world.InspectInfo(clock, 32.0)["collapseState"]), "legacy collapse done");
        world.InspectResetAll();

        // R12.1.3 integrated garden_cabin damage resolves to the real sprite, no fallback
        int missBefore = world.MissingDamageCount;
        Assert.IsTrue(world.InspectApplyState(garden, "damaged"));
        var gardenInfo = world.InspectInfo(garden, 0);
        Assert.AreEqual("damaged", gardenInfo["state"]);
        Assert.IsTrue((gardenInfo["resource"] as string ?? "").Contains("garden_cabin_damaged"));
        Assert.AreEqual(missBefore, world.MissingDamageCount);
        Assert.IsFalse((bool)gardenInfo["fallback"]);
        world.InspectResetAll();
        // unknown rid still rejects missing states explicitly
        var libCheck = new R7BuildingArtLibrary();
        try
        {
            Assert.IsNull(libCheck.Sprite("no_such_building", "damaged", "SE"));
            Assert.IsNull(libCheck.SpritePath("no_such_building", "ruin", "SE"));
        }
        finally { libCheck.Dispose(); }

        Cleanup(flow, ctl);
        yield return null;
    }

    [UnityTest]
    public IEnumerator SequenceCacheLoadsEvictsAndReloadsWithoutDuplicateTextures()
    {
        yield return null;
        var lib = new R7CollapseSequenceLibrary();
        try
        {
            Assert.IsTrue(lib.ManifestLoaded, lib.Note);
            var seq = lib.Find("r60_clock_shop", "SE");
            Assert.IsNotNull(seq);
            Assert.AreEqual(0, lib.LoadedTextures);
            int n = lib.EnsureWindow(seq, 0, 4);
            Assert.Greater(n, 0);
            Assert.Greater(lib.LoadedTextures, 0);
            int before = lib.LoadedTextures;
            var tex = new HashSet<Texture2D>();
            foreach (var kv in seq.textures) Assert.IsTrue(tex.Add(kv.Value), "duplicate texture object");
            lib.EvictNonFinal(seq);
            Assert.Less(lib.LoadedTextures, before);
            Assert.Greater(lib.Evictions, 0);
            Assert.IsTrue(lib.HasFrame(seq, seq.LastIndex), "last frame kept for static hold");
            int loadsBefore = lib.TotalLoads;
            lib.EnsureWindow(seq, 0, 2);
            Assert.Greater(lib.TotalLoads, loadsBefore, "evicted frame reloaded once");
            yield return null;
        }
        finally { lib.Dispose(); }
    }

    [UnityTest]
    public IEnumerator ExitAndReenterCreatesFreshWorldAndReleasesSequences()
    {
        yield return LoadFlow();
        R7BattleController ctl = testCtl; R7Day10Flow flow = testFlow;
        int clock = FindRid(ctl, "r60_clock_shop");
        Assert.GreaterOrEqual(clock, 0);
        ctl.world.InspectCollapse(clock, false, 0);
        Assert.AreEqual(1, ctl.world.ActiveCollapseCount);
        Cleanup(flow, ctl);
        yield return null;
        yield return null;
        yield return LoadFlow();
        R7BattleController ctl2 = testCtl; R7Day10Flow flow2 = testFlow;
        Assert.AreNotSame(ctl, ctl2);
        Assert.AreEqual(0, ctl2.world.ActiveCollapseCount);
        Assert.AreEqual(0, ctl2.world.SequenceCollapseCount);
        Cleanup(flow2, ctl2);
        yield return null;
    }
}
