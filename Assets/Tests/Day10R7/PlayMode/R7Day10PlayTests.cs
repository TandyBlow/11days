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

public class R7Day10PlayTests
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

    IEnumerator LoadSampleWithR3()
    {
        SceneManager.LoadScene("SampleScene");
        yield return null;
        float timeout = 20f;
        while (timeout > 0f && (GameManager.Instance == null || EconomyR3Runtime.Instance == null
            || EconomyR3Runtime.Instance.engine == null || BuildManager.Instance == null
            || BuildManager.Instance.GetGrid() == null))
        {
            timeout -= Time.unscaledDeltaTime;
            yield return null;
        }
        Assert.IsNotNull(GameManager.Instance, "GameManager missing");
        Assert.IsNotNull(EconomyR3Runtime.Instance, "EconomyR3Runtime missing");
        Assert.IsNotNull(EconomyR3Runtime.Instance.engine, "engine missing");
        yield return null;
        yield return null;
    }

    [UnityTest]
    public IEnumerator LiveSnapshotReadsEngineStateWithoutMutatingTown()
    {
        yield return LoadSampleWithR3();
        ER3Engine e = EconomyR3Runtime.Instance.engine;
        int beforeCount = e.buildings.Count;
        double beforeFunds = e.funds;
        int beforePop = e.TotalPop();

        // place one road and one house through the real engine API when a legal spot exists
        ER3Building placedHouse = null;
        ER3Building placedRoad = null;
        int fx = e.fountain != null ? e.fountain.x : 27;
        int fy = e.fountain != null ? e.fountain.y : 52;
        for (int dy = -6; dy <= 6 && placedRoad == null; dy++)
        {
            for (int dx = -6; dx <= 6 && placedRoad == null; dx++)
            {
                int x = fx + dx, y = fy + dy;
                if (x < 0 || y < 0 || x + 2 > e.w || y + 2 > e.h) continue;
                if (!e.CanPlace("road", x, y)) continue;
                placedRoad = e.Place("road", x, y);
            }
        }
        if (placedRoad != null)
        {
            e.EnsureComputed();
            for (int dy = -8; dy <= 8 && placedHouse == null; dy++)
            {
                for (int dx = -8; dx <= 8 && placedHouse == null; dx++)
                {
                    int x = fx + dx, y = fy + dy;
                    if (x < 0 || y < 0 || x + 3 > e.w || y + 3 > e.h) continue;
                    if (!e.CanPlace("harbor_hut", x, y)) continue;
                    placedHouse = e.Place("harbor_hut", x, y);
                }
            }
            if (placedHouse != null) e.EnsureComputed();
        }
        int countBefore = e.buildings.Count;
        Assert.GreaterOrEqual(countBefore, beforeCount);
        int popAfter = e.TotalPop();

        string descriptor;
        Dictionary<string, object> stats;
        Snapshot snap = R7TownSnapshotBuilder.LoadLive(out descriptor, out stats);
        Assert.IsNotNull(snap, "live snapshot null");
        Assert.AreEqual("live_er3_engine", descriptor);
        Assert.AreEqual("live_day10", snap.id);
        Assert.AreEqual(100, snap.width);
        Assert.AreEqual(130, snap.height);
        if (e.fountain != null)
        {
            Assert.AreEqual(e.fountain.x, snap.fx);
            Assert.AreEqual(e.fountain.y, snap.fy);
            Assert.AreEqual(e.fountain.w, snap.fw);
            Assert.AreEqual(e.fountain.h, snap.fh);
        }
        Assert.AreEqual(countBefore - 1, snap.buildings.Count, "all engine buildings except fountain must be present");
        Assert.AreEqual(popAfter, (int)stats["population"]);
        int snapPop = 0;
        foreach (SnapshotBuilding b in snap.buildings)
        {
            Assert.AreNotEqual("fountain", b.baseId);
            if (b.kind == BuildingKind.Residence) snapPop += b.pop ?? 0;
        }
        Assert.LessOrEqual(Math.Abs(e.TotalPop() - snapPop), snap.buildings.Count, "house population sum must match engine TotalPop within rounding");
        bool foundRoad = false, foundHouse = false;
        if (placedRoad != null)
            foreach (SnapshotBuilding b in snap.buildings)
                if (b.uid == placedRoad.uid && b.kind == BuildingKind.Road) foundRoad = true;
        if (placedHouse != null)
            foreach (SnapshotBuilding b in snap.buildings)
                if (b.uid == placedHouse.uid && b.kind == BuildingKind.Residence && b.baseId == "harbor_hut")
                {
                    foundHouse = true;
                    ER3Building eb;
                    Assert.IsTrue(e.by_uid.TryGetValue(placedHouse.uid, out eb));
                    Assert.IsTrue(b.hasPopRecord, "live snapshot must carry per-house pop record");
                    Assert.AreEqual((int)Math.Round(eb.b.pop), b.pop ?? 0, "harbor_hut pop should come from engine");
                }
        if (placedRoad != null) Assert.IsTrue(foundRoad, "placed road uid missing in snapshot");
        if (placedHouse != null) Assert.IsTrue(foundHouse, "placed house uid missing in snapshot");
        Assert.AreEqual(popAfter, (int)stats["population"], "population stat equals engine total");
        Assert.AreEqual(countBefore, e.buildings.Count, "conversion must not mutate engine buildings");

        // snapshot parses and drives the fixed-step simulation deterministically
        Day10Config cfgA = R7Day10Mode.BuildConfig(false);
        cfgA.seed = 1000;
        var simA = new DestroySimulation(snap, cfgA);
        simA.Run(); simA.FinalizeResult();
        Day10Config cfgB = R7Day10Mode.BuildConfig(false);
        cfgB.seed = 1000;
        var simB = new DestroySimulation(snap.Clone(), cfgB);
        simB.Run(); simB.FinalizeResult();
        Assert.AreEqual(simA.ResultJsonString(false), simB.ResultJsonString(false));
        Assert.IsFalse(string.IsNullOrEmpty(Json.Str(simA.summary, "outcome", "")));
        Assert.IsTrue(Json.Bool(simA.summary, "conservationOk", false));
        var liveSummary = new R7BattleSummary(simA.summary);
        Assert.IsFalse(string.IsNullOrEmpty(liveSummary.rawOutcome));
    }

    [UnityTest]
    public IEnumerator ArtLibrariesLoadInPlayMode()
    {
        yield return null;
        var art02 = new R7Art02Library();
        try
        {
            Assert.IsTrue(art02.Loaded, art02.LoadError);
            string id = R7Art02Library.ResId(2, "walk", "SW");
            Assert.Greater(art02.FrameCount(id), 0);
            Assert.IsNotNull(art02.Sprite(id, 0));
        }
        finally { art02.Dispose(); }
        var art01 = new R7BuildingArtLibrary();
        try
        {
            Assert.IsTrue(art01.ManifestLoaded, art01.Note);
            Assert.IsTrue(art01.AssetsPresent, art01.Note);
            Assert.AreEqual(52, art01.Buildings.Count);
            Assert.IsNotNull(art01.Sprite("r56_cafe_v0", "critical", "SE"));
            var cov = art01.Coverage(R7TownSnapshotBuilder.LoadFixture("formal_natural_full9_r1162"));
            Assert.AreEqual(25, cov["targets"]);
            Assert.AreEqual(25, cov["bound"]);
        }
        finally { art01.Dispose(); }
        var art03 = new R7CollapseSequenceLibrary();
        try
        {
            Assert.IsTrue(art03.ManifestLoaded, art03.Note);
            Assert.AreEqual(8, art03.SequenceCount);
            var seq = art03.Find("r60_clock_shop", "SE");
            Assert.IsNotNull(seq);
            Assert.AreEqual(33, seq.frames.Length);
            Sprite sp = art03.GetFrame(seq, 0);
            Assert.IsNotNull(sp);
            Assert.AreEqual(648, sp.texture.width);
            Assert.AreEqual(648, sp.texture.height);
            Assert.AreEqual(seq.ppu, sp.pixelsPerUnit, 0.01f);
            Assert.AreSame(sp, art03.GetFrame(seq, 0));
        }
        finally { art03.Dispose(); }
    }

    [UnityTest]
    public IEnumerator StartLiveTwiceKeepsSingleControllerAndLegacyInactive()
    {
        yield return LoadSampleWithR3();
        R7Day10Flow.StartLive();
        // R11.7：首战改为黑幕内异步预热，等待控制器就绪后再断言。
        float ready = 15f;
        while (ready > 0f && (R7BattleController.Instance == null || !R7BattleController.Instance.initialized))
        {
            ready -= Time.unscaledDeltaTime;
            yield return null;
        }
        R7Day10Flow flow = R7Day10Flow.Instance;
        R7BattleController ctl = R7BattleController.Instance;
        Assert.IsNotNull(flow, "flow missing");
        Assert.IsNotNull(ctl, "controller missing");
        Assert.IsTrue(ctl.initialized, "controller not initialized");
        Assert.IsTrue(FinaleManager.Instance == null || !FinaleManager.Instance.gameObject.activeInHierarchy, "legacy finale still active");
        LogAssert.Expect(LogType.Warning, "[R7] StartLive ignored: flow already started");
        R7Day10Flow.StartLive();
        yield return null;
        Assert.AreSame(flow, R7Day10Flow.Instance);
        Assert.AreSame(ctl, R7BattleController.Instance);
        Assert.AreEqual(1, UnityEngine.Object.FindObjectsOfType<R7BattleController>().Length);
        UnityEngine.Object.Destroy(flow.gameObject);
        UnityEngine.Object.Destroy(ctl.gameObject);
        yield return null;
    }

    [UnityTest]
    public IEnumerator FocusLossAutoPausesWhenEnabled()
    {
        yield return LoadSampleWithR3();
        Snapshot snap = R7TownSnapshotBuilder.LoadFixture("formal_natural_full9_r1162");
        var flowGo = new GameObject("[R7Day10FlowTest]");
        R7Day10Flow flow = flowGo.AddComponent<R7Day10Flow>();
        flow.BeginWithSnapshot(snap, "fixture_test", new Dictionary<string, object>(), false);
        // R11.7：首战改为黑幕内异步预热，等待控制器就绪后再断言。
        float ready = 15f;
        while (ready > 0f && (R7BattleController.Instance == null || !R7BattleController.Instance.initialized))
        {
            ready -= Time.unscaledDeltaTime;
            yield return null;
        }
        R7BattleController ctl = R7BattleController.Instance;
        Assert.IsNotNull(flow, "flow missing");
        Assert.IsNotNull(ctl, "controller missing");
        Assert.IsFalse(ctl.finished || ctl.sim.ended, "battle must be active for focus pause");
        Assert.IsTrue(ctl.autoPauseEnabled, "normal entry must enable auto-pause");
        ctl.SetPaused(false);
        ctl.SendMessage("OnApplicationFocus", false);
        Assert.IsTrue(ctl.paused, "focus loss must pause");
        Assert.IsTrue(ctl.hud.PausedOverlayVisible, "pause overlay must show");
        ctl.SetPaused(false);
        UnityEngine.Object.Destroy(flowGo.gameObject);
        UnityEngine.Object.Destroy(ctl.gameObject);
        yield return null;
    }
}
