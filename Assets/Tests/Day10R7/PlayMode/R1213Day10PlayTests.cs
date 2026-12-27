using System;
using System.Collections;
using System.Collections.Generic;
using Day10R7;
using EconomyR3;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using D10 = Day10;

// R12.1.3 runtime checks for R73 overlays/doors and the reworked pottery collapse sequence.
public class R1213Day10PlayTests
{
    string caseDir;
    R7BattleController ctl;
    R7Day10Flow flow;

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

    IEnumerator LoadFlow(string fixture)
    {
        ctl = null; flow = null;
        SceneManager.LoadScene("SampleScene");
        yield return null;
        float timeout = 20f;
        while (timeout > 0f && (GameManager.Instance == null || EconomyR3Runtime.Instance == null
            || EconomyR3Runtime.Instance.engine == null || BuildManager.Instance == null || BuildManager.Instance.GetGrid() == null))
        { timeout -= Time.unscaledDeltaTime; yield return null; }
        D10.Snapshot snap = R7TownSnapshotBuilder.LoadFixture(fixture);
        Assert.IsNotNull(snap, fixture + " missing");
        var go = new GameObject("[R1213FlowTest]");
        flow = go.AddComponent<R7Day10Flow>();
        flow.BeginWithSnapshot(snap, "fixture:" + fixture, new Dictionary<string, object>(), false);
        float ready = 30f;
        while (ready > 0f && (R7BattleController.Instance == null || !R7BattleController.Instance.initialized))
        { ready -= Time.unscaledDeltaTime; yield return null; }
        ctl = R7BattleController.Instance;
        Assert.IsNotNull(ctl);
        Assert.IsNotNull(ctl.world);
        ctl.autoPauseEnabled = false;
        ctl.SetPaused(true);
        yield return null;
    }

    void Cleanup()
    {
        if (flow != null) UnityEngine.Object.Destroy(flow.gameObject);
        if (ctl != null) UnityEngine.Object.Destroy(ctl.gameObject);
        flow = null; ctl = null;
    }

    [UnityTest]
    public IEnumerator R73LayersSixStatesWarp04AndDoorOrder()
    {
        yield return LoadFlow("test_r1213_houses");
        R7BattleWorld world = ctl.world;
        var houses = world.InspectHouses();
        Assert.AreEqual(11, houses.Count, "11 reworked houses with world overlays");
        var keys = new HashSet<string>();
        var art = new R72Art();
        try
        {
            Assert.IsTrue(art.Loaded, art.LoadError);
            string[] states = { "warn", "hit1", "leak1", "hit2", "leak2", "open" };
            foreach (var h in houses)
            {
                int bi = Convert.ToInt32(h["index"]);
                string key = h["key"] as string;
                string dir = h["dir"] as string;
                var dl = h["doors"] as List<object>;
                Assert.IsNotNull(dl);
                int doors = dl.Count;
                keys.Add(key);
                var anchorL = h["anchor"] as List<object>;
                Vector3 anchor = new Vector3(Convert.ToSingle(anchorL[0]), Convert.ToSingle(anchorL[1]), 0f);
                var layer = new R73HouseLayer(art, bi, key, dir, anchor, 10, null);
                try
                {
                    Assert.IsTrue(layer.IsR73, key + "#" + dir + " R73 layer");
                    Assert.IsTrue(layer.Valid);
                    Assert.AreEqual(doors, layer.DoorCount, key + "#" + dir + " door count");
                    foreach (string st in states)
                    {
                        layer.ShowStateDirect(st);
                        Assert.AreEqual(st, layer.CurrentState, key + "#" + dir + " state " + st);
                    }
                    layer.Reset();
                    Assert.AreEqual("", layer.CurrentState);
                    layer.Knock(1); Assert.AreEqual("hit1", layer.CurrentState); Assert.AreEqual("leak1", layer.PendingState);
                    layer.Tick(0.2f); Assert.AreEqual("leak1", layer.CurrentState);
                    layer.Break(0.4f, 0.02f, 1f); Assert.AreEqual("open", layer.CurrentState);
                    for (int i = 0; i < doors; i++)
                    {
                        Vector3 lw; Assert.IsTrue(layer.DoorWorld(i, out lw), key + " layer door " + i);
                        Vector3 ww, wa; Assert.IsTrue(world.GetHouseDoorWorld(bi, i, out ww, out wa), key + " world door " + i);
                        Assert.Less(Vector3.Distance(lw, ww), 0.001f, key + "#" + dir + " door " + i + " layer/world mismatch");
                    }
                    if (key == "base_r53_warp04")
                    {
                        Vector3 w4, wa4; Assert.IsTrue(world.GetHouseDoorWorld(bi, 0, out w4, out wa4));
                        Assert.Greater(w4.y - anchor.y, 0.25f, "warp04 door above anchor ground");
                        Assert.Less(Mathf.Abs(w4.y - anchor.y), 0.5f, "warp04 door not roof");
                    }
                }
                finally { layer.Dispose(); }
            }
            Assert.IsTrue(keys.Contains("base_r53_warp04"));
            Assert.IsTrue(keys.Contains("base_ta_resident_04"));
            Assert.IsTrue(keys.Contains("r59_color_terrace"));
            Assert.AreEqual(8, keys.Count, "8 reworked house keys represented");
        }
        finally { art.Dispose(); Cleanup(); }
        yield return null;
    }

    [UnityTest]
    public IEnumerator PotteryRuntimeFirstSecondFinalAndRuinHold()
    {
        yield return LoadFlow("test_r1213_houses");
        R7BattleWorld world = ctl.world;
        int pottery = -1;
        for (int i = 0; i < ctl.snap.buildings.Count; i++)
        {
            var b = ctl.snap.buildings[i];
            if (b.kind != D10.BuildingKind.Shop) continue;
            if (world.buildingArt.ResolveRid(b.styleId, b.uid, b.baseId, b.rot) == "pottery_shop" && R7BuildingArtLibrary.DirectionFor(b) == "SE") { pottery = i; break; }
        }
        Assert.GreaterOrEqual(pottery, 0);
        world.InspectResetAll();
        double t0 = ctl.sim.now + 10.0;
        Assert.IsTrue(world.InspectCollapse(pottery, false, t0));
        string[] want = { "0001.png", "0011.png", "0174.png" };
        double[] when = { 0.0, 0.1667, 2.8834 };
        for (int i = 0; i < want.Length; i++)
        {
            double vt = t0 + when[i];
            float deadline = Time.realtimeSinceStartup + 4f;
            string res = "";
            while (Time.realtimeSinceStartup < deadline)
            {
                world.Tick(vt, vt, true, 1f, 0);
                var info = world.InspectInfo(pottery, vt);
                res = (info != null ? info["resource"] as string : "") ?? "";
                res = res.Replace('\\', '/');
                if (res.EndsWith(want[i]) && !(bool)info["fallback"]) break;
                yield return null;
            }
            Assert.IsTrue(res.EndsWith(want[i]), "pottery step " + i + " res=" + res);
        }
        world.Tick(t0 + 3.2, t0 + 3.2, true, 1f, 0);
        var end = world.InspectInfo(pottery, t0 + 3.2);
        Assert.AreEqual(32, Convert.ToInt32(end["frame"]));
        Assert.AreEqual(2, Convert.ToInt32(end["collapseState"]));
        Assert.IsTrue((bool)end["overlayActive"]);
        Assert.IsTrue((bool)end["originalsHidden"]);
        Assert.IsFalse((bool)end["fallback"]);
        Assert.AreEqual(0, world.MissingRuinCount);
        Assert.AreEqual(0, world.FallbackRuinCount);
        world.InspectResetAll();
        Assert.AreEqual(0, world.SequenceCollapseCount);
        Cleanup();
        yield return null;
    }
}
