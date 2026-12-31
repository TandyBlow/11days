using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using EconomyR3;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class EconomyR3PlayTests
{
    const BindingFlags Priv = BindingFlags.Instance | BindingFlags.NonPublic;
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
        GameManager.DayDurationOverride = 0;
        EconomyR3Mode.ResetStatics();
        EconomyR3Mode.EditorForceOn = true;
        EconomyR3Runtime.ForceManualOverride = 0;
        EconomyR3Runtime.AfterTick = null;
    }

    [TearDown]
    public void TearDown()
    {
        Time.timeScale = 1f;
        GameManager.ShouldLoadGame = false;
        GameManager.IsNewGamePlusPending = false;
        GameManager.DayDurationOverride = 0;
        EconomyR3Mode.EditorForceOn = false;
        EconomyR3Mode.ResetStatics();
        EconomyR3Runtime.ForceManualOverride = -1;
        EconomyR3Runtime.AfterTick = null;
        TestSaveIsolation.EndCase(caseDir);
    }

    IEnumerator LoadR3(bool ngPlus = false)
    {
        EconomyR3Mode.ResetStatics();
        EconomyR3Mode.EditorForceOn = true;
        GameManager.IsNewGamePlusPending = ngPlus;
        GameManager.ShouldLoadGame = false;
        SceneManager.LoadScene("SampleScene");
        yield return null;
        float timeout = 15f;
        while (timeout > 0f && (GameManager.Instance == null || EconomyR3Runtime.Instance == null || EconomyR3Runtime.Instance.engine == null))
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

    static void WarmRoadMaterial()
    {
        var f = typeof(R54RoadStyle).GetField("defaultMatLoaded", BindingFlags.Static | BindingFlags.NonPublic);
        if (f != null && !(bool)f.GetValue(null))
        {
            LogAssert.Expect(LogType.Assert, "Failed to find Sprites-Default.mat");
            LogAssert.Expect(LogType.Error, "The resource Sprites-Default.mat could not be loaded from the resource file!");
            var _ = R54RoadStyle.DefaultSpriteMaterial;
        }
    }

    static BuildingData Data(string id)
    {
        return EconomyR3Mode.Database.allBuildings.FirstOrDefault(b => b != null && b.name == id);
    }

    static bool RealPlace(BuildingData data, int x, int y)
    {
        var gm = GameManager.Instance;
        var bm = BuildManager.Instance;
        var rt = EconomyR3Runtime.Instance;
        if (gm == null || bm == null || rt == null || rt.engine == null || data == null) return false;
        int before = rt.engine.buildings.Count;
        gm.RequestEnterBuildMode(data);
        if (gm.CurrentState != GameState.Building) return false;
        var mi = typeof(BuildManager).GetMethod("PlaceBuilding", Priv);
        if (mi == null) return false;
        mi.Invoke(bm, new object[] { x, y });
        if (gm.CurrentState == GameState.Building) gm.RequestEnterNormalMode();
        return rt.engine.buildings.Count == before + 1;
    }

    [UnityTest]
    public IEnumerator R3_Starts_WithPanelAndUiContract()
    {
        yield return LoadR3();
        var rt = EconomyR3Runtime.Instance;
        yield return null;
        Assert.AreEqual(0, rt.mapMismatches, "real map vs live grid");
        Assert.AreEqual("0ea767c63fd0", rt.map.terrainHash);
        Assert.AreEqual(32, rt.config.buildings.Count);
        Assert.AreEqual(32, rt.config.decorations.Count);
        Assert.AreEqual(64, EconomyR3Mode.Database.allBuildings.Count);
        Assert.IsNotNull(rt.panel);
        float wait = 5f;
        while (wait > 0f && !rt.panel.IsBuilt) { wait -= Time.unscaledDeltaTime; yield return null; }
        Assert.IsTrue(rt.panel.IsBuilt, "R3 panel not built");

        Time.timeScale = 0f;
        yield return null;
        var snap = EconomyR3Api.Snapshot();
        Assert.IsTrue(J.Bool(snap, "available"));
        Assert.AreEqual(1, J.Int(snap, "day"));
        Assert.AreEqual(9, J.Int(snap, "days"));
        Assert.AreEqual(800.0, J.Num(snap, "funds"), 1e-6);
        Assert.AreEqual(120.0, J.Num(snap, "stock"), 1e-6);
        Assert.AreEqual(400.0, J.Num(snap, "cap"), 1e-6);
        Assert.AreEqual(1, J.Int(snap, "buildings"));
        Assert.IsTrue(J.Has(snap, "per_building_income"));
        Assert.IsTrue(J.Has(snap, "warnings"));
        Assert.IsTrue(J.Has(snap, "unlocked"));

        var list = EconomyR3Api.BuildableList();
        Assert.AreEqual(63, list.Count, "buildable list excludes gift fountain (31 base + 32 R61 decorations)");
        Assert.IsTrue(list.Select(J.Obj).Any(r => J.Str(r, "id") == "r61_rose_arch" && J.Int(r, "unlock_day") == 2 && J.Num(r, "cost") == 55));
        Assert.IsFalse(list.Select(J.Obj).Any(r => J.Str(r, "id") == "r61_tower"));
        var ids = new HashSet<string>();
        foreach (var o in list)
        {
            var row = J.Obj(o);
            string id = J.Str(row, "id");
            Assert.IsTrue(ids.Add(id), "duplicate buildable id " + id);
            Assert.IsNotNull(J.Str(row, "name"));
            Assert.IsNotNull(J.Str(row, "effect_text"));
        }
        var heart = list.Select(J.Obj).First(r => J.Str(r, "id") == "heart_of_sea");
        Assert.IsTrue(J.Bool(heart, "ng_only"));
        Assert.IsFalse(J.Bool(heart, "unlocked"));
        Assert.IsFalse(string.IsNullOrEmpty(J.Str(heart, "lock_reason")));
        var harbor = list.Select(J.Obj).First(r => J.Str(r, "id") == "harbor_hut");
        Assert.IsTrue(J.Bool(harbor, "unlocked"));
        Assert.AreEqual(83.0, J.Num(harbor, "cost"), 1e-9);
        Assert.IsFalse(harbor.ContainsKey("cost_true") && harbor["cost_true"] != null, "true cost hidden in playthrough 1");

        bool ticked = false, changed = false;
        Action onTick = () => ticked = true;
        Action onState = () => changed = true;
        EconomyR3Api.Ticked += onTick;
        EconomyR3Api.StateChanged += onState;
        try
        {
            rt.AdvanceRealtime(1.0);
            rt.SyncHud();
        }
        finally
        {
            EconomyR3Api.Ticked -= onTick;
            EconomyR3Api.StateChanged -= onState;
        }
        Assert.IsTrue(ticked, "Ticked event not raised");
        Assert.IsTrue(changed, "StateChanged event not raised");
        Assert.IsFalse(string.IsNullOrEmpty(rt.panel.SummaryText));
        Assert.IsTrue(rt.panel.SummaryText.Contains("现金"), "panel summary text missing funds");
    }

    [UnityTest]
    public IEnumerator R3_RealFlow_PlaceMoveDemolishCrop()
    {
        yield return LoadR3();
        var rt = EconomyR3Runtime.Instance;
        var gm = GameManager.Instance;
        Time.timeScale = 0f;
        yield return null;
        WarmRoadMaterial();
        foreach (int ax in new[] { 9, 11, 13, 15, 17, 19 })
            Assert.IsTrue(RealPlace(Data("road"), ax, 54), "road place failed x=" + ax);
        Assert.IsTrue(RealPlace(Data("harbor_hut"), 15, 50), "harbor place failed");
        Assert.IsTrue(RealPlace(Data("stall"), 19, 56), "stall place failed");
        Assert.IsTrue(RealPlace(Data("farm"), 10, 60), "farm place failed");
        Assert.AreEqual(10, rt.engine.buildings.Count, "fountain + 6 roads + 3 buildings");
        var harbor = rt.engine.buildings.First(b => b.bid == "harbor_hut");
        var stall = rt.engine.buildings.First(b => b.bid == "stall");
        var farm = rt.engine.buildings.First(b => b.bid == "farm");
        Assert.AreEqual(800.0 - 30 - 83 - 69 - 69, rt.engine.funds, 1e-6);
        var harborInst = rt.InstanceForUid(harbor.uid);
        Assert.IsNotNull(harborInst, "harbor BuildingInstance missing");
        Assert.AreEqual(-1.0, rt.EngineDemolish(rt.InstanceForUid(rt.engine.fountain.uid)), 1e-9, "gift fountain must not be demolishable");

        rt.AdvanceRealtime(6.0);
        rt.SyncAllVisuals();
        Assert.AreEqual(1, harbor.state);
        Assert.AreEqual(1, stall.state);
        Assert.AreEqual(1, farm.state);
        Assert.IsTrue(harbor.accessible);
        Assert.IsTrue(stall.accessible);
        Assert.GreaterOrEqual(rt.engine.TotalPop(), 6);

        var ex = EconomyR3Api.BuildingDetail(harbor.uid);
        Assert.IsNotNull(ex);
        Assert.IsTrue(J.Has(ex, "terms"));
        var srcNames = J.Arr(ex, "source_names");
        Assert.IsNotNull(srcNames);
        Assert.IsTrue(srcNames.Any(t => J.Int(J.Obj(t), "uid") == rt.engine.fountain.uid), "fountain source name missing");

        Assert.IsTrue(rt.SetCrop(farm.uid, "pumpkin"));
        Assert.AreEqual("pumpkin", farm.crop);
        Assert.AreEqual(1, rt.engine.buildings.First(b => b.uid == farm.uid).state);

        Assert.IsTrue(rt.CanMoveTo(harborInst, 36, 40), "harbor move target should be valid");
        Assert.IsTrue(rt.EngineMove(harborInst, 36, 40));
        Assert.AreEqual(36, harbor.x);
        Assert.AreEqual(40, harbor.y);
        Assert.AreEqual(1, harbor.state, "move resets to construction");
        rt.AdvanceRealtime(6.0);
        Assert.AreEqual(1, harbor.state);

        var stallInst = rt.InstanceForUid(stall.uid);
        double beforeFunds = rt.engine.funds;
        double refund = rt.EngineDemolish(stallInst);
        Assert.AreEqual(48.3, refund, 1e-6, "70% stall refund");
        Assert.GreaterOrEqual(rt.engine.funds, beforeFunds + 48.3 - 1e-6);
        Assert.IsFalse(rt.engine.by_uid.ContainsKey(stall.uid));
        Assert.IsNull(rt.InstanceForUid(stall.uid));
        Assert.GreaterOrEqual(gm.day, 1);
    }

    [UnityTest]
    public IEnumerator R3_DaySettlement_And_Day10HandoffSnapshot()
    {
        yield return LoadR3();
        var rt = EconomyR3Runtime.Instance;
        var gm = GameManager.Instance;
        Time.timeScale = 0f;
        yield return null;
        Assert.IsTrue(RealPlace(Data("harbor_hut"), 40, 21), "harbor place failed");
        Time.timeScale = 20f;
        gm.SkipCurrentDay();
        float timeout = 20f;
        while (timeout > 0f && !(gm.day == 2 && gm.CurrentState == GameState.Normal && rt.engine.t == 120))
        {
            timeout -= Time.unscaledDeltaTime;
            yield return null;
        }
        Time.timeScale = 0f;
        Assert.AreEqual(2, gm.day, "day transition did not reach day 2");
        Assert.AreEqual(120, rt.engine.t, "engine ticks flushed to day end");
        Assert.AreEqual(2, rt.engine.day);
        Assert.AreEqual(1, rt.engine.daily.Count, "day 1 settlement row");
        var row = rt.engine.daily[0];
        Assert.AreEqual(1, J.Int(row, "day"));
        Assert.AreEqual(1, rt.lastSettledDay);
        Assert.AreEqual(J.Num(row, "funds"), rt.engine.funds, 0.01);
        Assert.IsTrue(rt.engine.daily[0].ContainsKey("softlock"));

        Time.timeScale = 20f;
        gm.JumpToFinale();
        timeout = 10f;
        while (timeout > 0f && gm.day == 9 && rt.engine.HasPendingDrops && !MobileUIR5.R5TimeControl.DayEndHold)
        {
            timeout -= Time.unscaledDeltaTime;
            yield return null;
        }
        if (gm.day == 9 && rt.engine.HasPendingDrops)
        {
            Assert.IsTrue(MobileUIR5.R5TimeControl.DayEndHold, "day-9 pending drops should hold before settlement");
            rt.engine.CreditAllPendingDrops();
            Assert.IsFalse(rt.engine.HasPendingDrops, "claim clears pending drops");
        }
        timeout = 40f;
        while (timeout > 0f && !(gm.CurrentState == GameState.Finale && rt.day10Snapshot != null))
        {
            timeout -= Time.unscaledDeltaTime;
            yield return null;
        }
        Time.timeScale = 0f;
        Assert.AreEqual(GameState.Finale, gm.CurrentState, "finale did not start");
        Assert.IsNotNull(rt.day10Snapshot, "day10 snapshot missing");
        var snap = rt.day10Snapshot;
        Assert.AreEqual("economy-r3-day10-snapshot-1", J.Str(snap, "schema"));
        Assert.AreEqual(10, J.Int(snap, "day"));
        Assert.AreEqual(1080, J.Int(snap, "t"));
        Assert.AreEqual(9, J.Arr(snap, "daily").Count, "9 settled days");
        Assert.IsTrue(J.Has(snap, "funds") && J.Has(snap, "stock") && J.Has(snap, "cap") && J.Has(snap, "pop"));
        Assert.AreEqual(rt.engine.buildings.Count, J.Arr(snap, "buildings").Count);
        var roads = J.Arr(snap, "roads");
        Assert.IsNotNull(roads);
        var fountain = J.Obj(snap, "fountain");
        Assert.IsNotNull(fountain);
        Assert.AreEqual(rt.engine.fountain.uid, J.Int(fountain, "uid"));
        Assert.IsNotNull(J.Obj(snap, "defense"));
        Assert.IsNotNull(J.Obj(snap, "summary"));
        Assert.IsNotNull(J.Obj(snap, "existing_combat_entry"));
        Assert.IsNotNull(J.Obj(snap, "story"));
        Assert.AreEqual(1, J.Int(snap, "playthrough"));
        var firstB = J.Obj(J.Arr(snap, "buildings")[0]);
        Assert.IsTrue(J.Has(firstB, "uid") && J.Has(firstB, "bid") && J.Has(firstB, "defense"));
    }

    [UnityTest]
    public IEnumerator R3_SaveRestore_And_UnsafeSaveFallbacks()
    {
        yield return LoadR3();
        var rt = EconomyR3Runtime.Instance;
        Time.timeScale = 0f;
        yield return null;
        WarmRoadMaterial();
        Assert.IsTrue(RealPlace(Data("road"), 19, 54));
        Assert.IsTrue(RealPlace(Data("harbor_hut"), 15, 50));
        rt.AdvanceRealtime(10.0);
        int t0 = rt.engine.t;
        double f0 = rt.engine.funds, s0 = rt.engine.stock;
        int n0 = rt.engine.buildings.Count;
        Assert.AreEqual(10, t0);

        var sd = new SaveData();
        rt.FillSaveData(sd);
        sd.day = GameManager.Instance.day;
        sd.money = GameManager.Instance.money;
        sd.goods = GameManager.Instance.goods;
        sd.population = GameManager.Instance.population;
        sd.isNewGamePlus = false;
        Assert.IsFalse(string.IsNullOrEmpty(sd.economyR3State));
        Assert.IsTrue(SaveManager.SaveGame(sd), "isolated save failed");
        Assert.IsTrue(File.Exists(Path.Combine(caseDir, "savegame.json")));
        var loaded = SaveManager.LoadGame();
        Assert.IsNotNull(loaded, "saved game reload failed");

        bool ok = rt.PreLoad(loaded, out SaveData restored);
        Assert.IsTrue(ok, "PreLoad rejected valid R3 save");
        Assert.IsNotNull(restored);
        Assert.AreEqual(t0, rt.engine.t);
        Assert.AreEqual(f0, rt.engine.funds, 1e-6);
        Assert.AreEqual(s0, rt.engine.stock, 1e-6);
        Assert.AreEqual(n0, rt.engine.buildings.Count);

        var legacy = new SaveData();
        legacy.version = 4;
        legacy.day = 3;
        legacy.money = 500;
        legacy.goods = 40;
        legacy.economyR3State = "";
        Assert.IsTrue(SaveManager.SaveGame(legacy));
        bool legacyOk = rt.PreLoad(legacy, out _);
        Assert.IsFalse(legacyOk, "legacy save must not load into R3");
        Assert.IsTrue(rt.LastPreLoadLegacy, "legacy flag missing: " + rt.LastPreLoadError);
        Assert.IsTrue(rt.LastPreLoadError.Contains("旧版经营存档"), "legacy notice missing: " + rt.LastPreLoadError);

        var corrupt = new SaveData();
        corrupt.economyR3State = "{\"r3_version\":1,\"map_hash\":\"deadbeef0000\",\"engine\":{}}";
        Assert.IsTrue(SaveManager.SaveGame(corrupt));
        LogAssert.Expect(LogType.Error, new Regex("R3 存档损坏或不兼容"));
        bool corruptOk = rt.PreLoad(corrupt, out _);
        Assert.IsFalse(corruptOk, "corrupt R3 save must not load");
        Assert.IsTrue(rt.LastPreLoadError.Contains("损坏") || rt.LastPreLoadError.Contains("不兼容"), "corrupt notice missing: " + rt.LastPreLoadError);
    }

    [UnityTest]
    public IEnumerator R3_NgPlus_TrueBuildingCostsAndPlacement()
    {
        yield return LoadR3(ngPlus: true);
        var rt = EconomyR3Runtime.Instance;
        Time.timeScale = 0f;
        yield return null;
        Assert.IsTrue(rt.engine.ng, "NG+ engine flag not set");
        var snap = EconomyR3Api.Snapshot();
        Assert.IsTrue(J.Bool(snap, "is_new_game_plus"));
        Assert.AreEqual(2, J.Int(snap, "playthrough"));

        var list = EconomyR3Api.BuildableList();
        var harbor = list.Select(J.Obj).First(r => J.Str(r, "id") == "harbor_hut");
        Assert.IsTrue(J.Bool(harbor, "true_eligible"));
        Assert.AreEqual(83.0, J.Num(harbor, "cost"), 1e-9);
        Assert.IsTrue(harbor.ContainsKey("cost_true") && harbor["cost_true"] != null, "NG+ must expose true cost");
        Assert.AreEqual(95.0, J.Num(harbor["cost_true"]), 1e-9);
        var farm = list.Select(J.Obj).First(r => J.Str(r, "id") == "farm");
        Assert.IsFalse(J.Bool(farm, "true_eligible"));
        var heart = list.Select(J.Obj).First(r => J.Str(r, "id") == "heart_of_sea");
        Assert.IsTrue(J.Bool(heart, "ng_only"));
        Assert.IsFalse(J.Bool(heart, "unlocked"));
        Assert.IsTrue(J.Str(heart, "lock_reason").Contains("Lv6"), "heart lock: " + J.Str(heart, "lock_reason"));
        Assert.IsTrue(J.Str(heart, "lock_reason").Contains("繁荣"), "heart lock: " + J.Str(heart, "lock_reason"));

        var trueData = UnlockManager.Instance.GetTrueVersionByName("harbor_hut" + UnlockManager.TrueVersionSuffix);
        Assert.IsNotNull(trueData, "true harbor data missing");
        Assert.IsTrue(trueData.isTrueVersion);
        Assert.AreEqual(95, trueData.cost, "true building BuildingData cost");
        Assert.IsTrue(RealPlace(trueData, 40, 21), "true harbor placement failed");
        var b = rt.engine.buildings.First(x => x.bid == "harbor_hut");
        Assert.IsTrue(b.is_true);
        Assert.AreEqual(95.0, b.paid, 1e-9);
        Assert.AreEqual(800.0 - 95.0, rt.engine.funds, 1e-6);
        Assert.AreEqual(1, rt.engine.bought_true.TryGetValue("harbor_hut", out int bt) ? bt : 0);
        Assert.AreEqual(0, rt.engine.bought_normal.TryGetValue("harbor_hut", out int bn) ? bn : 0);
    }
}
