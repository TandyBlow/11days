using System.Collections;
using System.Collections.Generic;
using System.IO;
using EconomyR3;
using MobileUIR5;
using NUnit.Framework;
using UnityEngine.TestTools;
using UnityEngine;

public class R1237Tests
{
    [SetUp]
    public void SetUp()
    {
        R5TimeControl.Reset();
    }

    [TearDown]
    public void TearDown()
    {
        R5TimeControl.Reset();
    }

    static ER3Engine Flat(int playthrough = 1, int day = 2)
    {
        int w = 96, h = 96;
        var cells = new byte[w * h];
        var map = new ER3Map("flat_test", 0, w, h, cells, 27, 52);
        var e = new ER3Engine(map, EconomyR3Mode.Config, playthrough: playthrough, init_fountain: true);
        e.day = day;
        e.funds = 500000;
        e.day_stats["start_funds"] = e.funds;
        e.EnsureComputed();
        return e;
    }

    static void RoadRow(ER3Engine e, int x0 = 41, int x1 = 63, int y = 56)
    {
        for (int x = x0; x <= x1; x += 2) Assert.IsNotNull(e.Place("road", x, y, quiet: true), "road " + x);
        e.EnsureComputed();
    }

    // ---------- #12 unified clock ----------

    [Test]
    public void TimeControl_Cycle_IsZeroOneTwo_DefaultOne()
    {
        Assert.AreEqual(1, R5TimeControl.SpeedIndex);
        Assert.AreEqual(1f, R5TimeControl.Scale, 1e-6f);
        R5TimeControl.Cycle();
        Assert.AreEqual(2, R5TimeControl.SpeedIndex);
        Assert.AreEqual(2f, R5TimeControl.Scale, 1e-6f);
        R5TimeControl.Cycle();
        Assert.AreEqual(0, R5TimeControl.SpeedIndex);
        Assert.AreEqual(0f, R5TimeControl.Scale, 1e-6f);
        R5TimeControl.Cycle();
        Assert.AreEqual(1, R5TimeControl.SpeedIndex);
    }

    [Test]
    public void TimeControl_SettingsOpen_RestoresPreviousMultiplier()
    {
        R5TimeControl.SetIndex(2);
        R5TimeControl.OpenSettings();
        Assert.AreEqual(0f, R5TimeControl.Scale, 1e-6f);
        Assert.AreEqual(2, R5TimeControl.CloseSettings());
        Assert.AreEqual(2, R5TimeControl.SpeedIndex);
        Assert.AreEqual(2f, R5TimeControl.Scale, 1e-6f);

        R5TimeControl.SetIndex(0);
        R5TimeControl.OpenSettings();
        Assert.AreEqual(0, R5TimeControl.CloseSettings());
        Assert.AreEqual(0f, R5TimeControl.Scale, 1e-6f);
        R5TimeControl.Hold = true;
        Assert.AreEqual(0f, R5TimeControl.Scale, 1e-6f);
        R5TimeControl.Hold = false;
        R5TimeControl.SetIndex(1);
        Assert.AreEqual(1f, R5TimeControl.Scale, 1e-6f);
    }

    // ---------- #14 residence income ----------

    [Test]
    public void Residence_FirstIncomeReady_CapacityThree_AndLeftoverProgress()
    {
        var e = Flat();
        e.manual = true;
        RoadRow(e);
        var hut = e.Place("harbor_hut", 47, 58, active: true);
        Assert.IsNotNull(hut);
        e.EnsureComputed();
        Assert.AreEqual(3, EconomyR3Mode.Config.manual.residence_capacity, "temporary capacity = 3");
        Assert.IsFalse(hut.income_ready, "no income at start");
        Assert.IsFalse((bool)e.Collect(hut.uid)["ok"], "collect before any cycle must not pay");

        e.Run(15);
        Assert.IsTrue(hut.income_ready, "one full cycle => collectible");
        Assert.AreEqual(1, hut.pending_cycles);
        double one = hut.pending_income;
        Assert.Greater(one, 0.0);
        double nextAt = hut.next_income_at;

        e.Run(10);
        Assert.AreEqual(1, hut.pending_cycles, "not yet a second full cycle");
        double fundsBefore = e.funds;
        var res = e.Collect(hut.uid);
        Assert.IsTrue((bool)res["ok"]);
        Assert.AreEqual(fundsBefore, e.funds, 1e-6, "R12.4: collect creates a pending drop, not instant cash");
        var drop = e.pending_drops.Find(x => x.res == "funds");
        Assert.IsNotNull(drop);
        Assert.AreEqual(one, drop.amount, 1e-6);
        Assert.IsNotNull(e.ClaimDrop(drop.id));
        Assert.IsNull(e.ClaimDrop(drop.id), "double click ignored");
        Assert.AreEqual(fundsBefore, e.funds, 1e-6, "flying drop not credited yet");
        Assert.IsNotNull(e.CreditDrop(drop.id));
        Assert.AreEqual(fundsBefore + one, e.funds, 1e-6);
        Assert.IsFalse(hut.income_ready);
        Assert.AreEqual(0, hut.pending_cycles);
        Assert.AreEqual(nextAt, hut.next_income_at, 1e-9, "collect keeps unfinished cycle progress");

        e.Run(4);
        Assert.IsTrue(hut.income_ready, "next unit arrives after remaining cycle time");
        Assert.AreEqual(1, hut.pending_cycles);
        Assert.IsTrue((bool)e.Collect(hut.uid)["ok"]);
        Assert.IsFalse(hut.income_ready);
        var d2 = e.pending_drops.Find(x => x.res == "funds");
        e.ClaimDrop(d2.id); e.CreditDrop(d2.id);
        double afterCollect = e.funds;

        e.Run(84);
        Assert.AreEqual(3, hut.pending_cycles, "accumulation stops at capacity");
        double capPending = hut.pending_income;
        e.Run(56);
        Assert.AreEqual(3, hut.pending_cycles);
        Assert.AreEqual(capPending, hut.pending_income, 1e-9, "no income past capacity");
        Assert.IsTrue((bool)e.Collect(hut.uid)["ok"]);
        var d3 = e.pending_drops.Find(x => x.res == "funds");
        Assert.AreEqual(capPending, d3.amount, 1e-6);
        Assert.IsNull(e.CreditDrop(d3.id), "credit requires claim");
        e.ClaimDrop(d3.id); e.CreditDrop(d3.id);
        Assert.AreEqual(afterCollect + capPending, e.funds, 1e-6, "collect pays all pending units once");
        Assert.IsFalse((bool)e.Collect(hut.uid)["ok"], "repeated click pays nothing");
        Assert.AreEqual(afterCollect + capPending, e.funds, 1e-6);
    }

    [Test]
    public void Residence_StateRoundTrip_AndLegacyFallback()
    {
        var e = Flat();
        e.manual = true;
        RoadRow(e);
        var hut = e.Place("harbor_hut", 47, 58, active: true);
        e.EnsureComputed();
        e.Run(31);
        Assert.AreEqual(2, hut.pending_cycles);
        var st = e.ExportState();
        var e2 = ER3Engine.FromState(st, EconomyR3Mode.Config, e.map);
        var h2 = e2.by_uid[hut.uid];
        Assert.AreEqual(2, h2.pending_cycles);
        Assert.AreEqual(hut.pending_income, h2.pending_income, 1e-9);
        Assert.AreEqual(hut.next_income_at, h2.next_income_at, 1e-9);
        Assert.IsTrue(h2.income_ready);

        foreach (object o in (IEnumerable)st["buildings"])
        {
            var bd = o as Dictionary<string, object>;
            if (bd != null) bd.Remove("pending_cycles");
        }
        var e3 = ER3Engine.FromState(st, EconomyR3Mode.Config, e.map);
        var h3 = e3.by_uid[hut.uid];
        Assert.AreEqual(1, h3.pending_cycles, "legacy save infers one pending unit");
        Assert.IsTrue(h3.income_ready);

        R5TimeControl.Reset();
    }

    // ---------- #15 checkpoint save atomicity ----------

    [Test]
    public void SaveManager_AtomicWrite_BackupFallback_AndTrace()
    {
        string old = SaveManager.DirectoryOverride;
        string dir = Path.Combine(Path.GetTempPath(), "r1237_save_test_" + System.Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            SaveManager.DirectoryOverride = dir;
            var d1 = new SaveData { version = SaveData.CurrentVersion, checkpoint = true, completedDay = 1, resumeDay = 2, day = 2, money = 123 };
            Assert.IsTrue(SaveManager.SaveGame(d1, "day-end-day1"));
            Assert.IsTrue(File.Exists(Path.Combine(dir, "savegame.json")));
            var d2 = new SaveData { version = SaveData.CurrentVersion, checkpoint = true, completedDay = 2, resumeDay = 3, day = 3, money = 456 };
            Assert.IsTrue(SaveManager.SaveGame(d2, "day-end-day2"));
            Assert.IsTrue(File.Exists(Path.Combine(dir, "savegame.json.bak")), "previous valid save kept as backup");
            var loaded = SaveManager.LoadGame();
            Assert.AreEqual(3, loaded.resumeDay);
            Assert.AreEqual(456, loaded.money);
            Assert.IsFalse(SaveManager.SaveGame(new SaveData { day = -1 }, "bad"), "invalid day rejected");
            Assert.IsFalse(SaveManager.SaveGame(new SaveData { checkpoint = true, day = 2, completedDay = 2, resumeDay = 2 }, "bad"), "resume must be after completed");

            File.WriteAllText(Path.Combine(dir, "savegame.json"), "{ broken");
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("存档读取失败"));
            var bak = SaveManager.LoadGame();
            Assert.IsNotNull(bak, "corrupt main falls back to .bak");
            Assert.AreEqual(2, bak.resumeDay);

            bool hasTrace = false;
            foreach (string l in SaveManager.WriteLog) if (l.Contains("day-end-day1") || l.Contains("skip|")) hasTrace = true;
            Assert.IsTrue(hasTrace, "write log records writes/skips");
            Assert.IsTrue(File.Exists(Path.Combine(dir, "save_trace.jsonl")));
        }
        finally
        {
            SaveManager.DirectoryOverride = old;
            try { Directory.Delete(dir, true); } catch { }
        }
    }

    // ---------- #24/#25/#26 static checks ----------

    [Test]
    public void Clock_DayName_IsDayNumber()
    {
        Assert.AreEqual("Day 1", R5Clock.DayName(1));
        Assert.AreEqual("Day 2", R5Clock.DayName(2));
        Assert.AreEqual("Day 10", R5Clock.DayName(10));
        Assert.AreEqual("Day 11", R5Clock.DayName(11));
    }

    [Test]
    public void Spoilers_HiddenInFirstPlaythrough_DataAndHelp()
    {
        Assert.IsTrue(EconomyR3Mode.Config.byId.ContainsKey("heart_of_sea"));
        var heart = EconomyR3Mode.Config.byId["heart_of_sea"];
        Assert.IsTrue(heart.ng_only, "real NG+ unlock rule preserved");
        ER3BuildingDef def = heart;
        string reason = EconomyR3Api.LockReason(def, false);
        Assert.IsFalse(reason.Contains("二周目"), "lock reason must not hint NG+");
        Assert.AreEqual("尚未解锁", reason);
        foreach (var p in GameHelpContent.Pages)
        {
            Assert.IsFalse(p.text.Contains("二周目") || p.text.Contains("海洋之心") || p.text.Contains("再次通关"), "help page spoils: " + p.text);
            Assert.IsFalse(p.text.Contains("琪拉，看看她的建议"), "stale kira suggestion help removed");
        }
    }

    [Test]
    public void FarmingIcons_ArePlainRichIcons_WithValidTextures()
    {
        Assert.IsFalse(R5TownArt.IsBubbleStatus("sow"));
        Assert.IsFalse(R5TownArt.IsBubbleStatus("harvest"));
        foreach (string code in new[] { "sow", "harvest" })
        {
            Texture2D tex = Resources.Load<Texture2D>("R123/Status/" + code);
            Assert.IsNotNull(tex, code + " texture loads");
            Assert.AreEqual(128, tex.width);
            Assert.AreEqual(128, tex.height);
        }
    }

    [Test]
    public void Settings_FormalWatercolorSpritesAndWaterShader_Ready()
    {
        string[] names = { "settings_panel", "settings_track", "settings_knob", "settings_primary", "settings_secondary" };
        foreach (string n in names)
        {
            Sprite sp = Resources.Load<Sprite>("R1241/UI/" + n);
            Assert.IsNotNull(sp, n + " sprite loads");
            Assert.AreEqual(n, sp.name);
        }
        Sprite panel = Resources.Load<Sprite>("R1241/UI/settings_panel");
        Assert.AreEqual(new Vector4(140f, 130f, 140f, 80f), panel.border);
        Sprite track = Resources.Load<Sprite>("R1241/UI/settings_track");
        Assert.AreEqual(new Vector4(52f, 0f, 52f, 0f), track.border);
        Shader sh = Resources.Load<Shader>("Shaders/R1237WaterFill");
        Assert.IsNotNull(sh, "R1237WaterFill shader loads");
        Assert.AreEqual("R1237/WaterFill", sh.name);
        Material mat = R1237Art.NewWaterMaterial(R1237VolumeRow.TrackW, R1237VolumeRow.TrackH);
        Assert.IsNotNull(mat);
        Assert.IsTrue(mat.HasProperty("_Fill"));
        Assert.IsTrue(mat.HasProperty("_TimeU"));
        Assert.IsTrue(mat.HasProperty("_Size"));
        mat.SetFloat("_Fill", 0.5f);
        Assert.AreEqual(0.5f, mat.GetFloat("_Fill"), 1e-4f);
        UnityEngine.Object.DestroyImmediate(mat);
        Assert.AreEqual(1.3f, (float)R1237VolumeRow.KnobSize / R1237VolumeRow.TrackH, 0.05f);
    }
}
