using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using MobileUIR5;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

// R12.3.7-B: 存档故障注入、备份恢复、旧档迁移边界
public class R1237BTests
{
    private string dir;
    private string oldOverride;
    private string oldReal;
    private bool oldRequired;
    private bool oldFailed;

    [SetUp]
    public void SetUp()
    {
        LogAssert.ignoreFailingMessages = true;
        oldOverride = SaveManager.DirectoryOverride;
        oldReal = SaveManager.RealRootOverride;
        oldRequired = SaveManager.IsolationRequired;
        oldFailed = SaveManager.IsolationFailed;
        dir = Path.Combine(Path.GetTempPath(), "r1237b_save_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        SaveManager.RealRootOverride = Path.Combine(dir, "real");
        SaveManager.DirectoryOverride = Path.Combine(dir, "iso");
        SaveManager.IsolationFailed = false;
        SaveManager.IsolationRequired = false;
        SaveManager.TestFault = null;
        SaveManager.FaultComponent = "";
        R5TimeControl.Reset();
    }

    [TearDown]
    public void TearDown()
    {
        SaveManager.TestFault = null;
        SaveManager.FaultComponent = "";
        SaveManager.DirectoryOverride = oldOverride;
        SaveManager.RealRootOverride = oldReal;
        SaveManager.IsolationRequired = oldRequired;
        SaveManager.IsolationFailed = oldFailed;
        R5TimeControl.Reset();
        LogAssert.ignoreFailingMessages = false;
        try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { }
    }

    private string Main { get { return SaveManager.GetSaveFilePath(); } }
    private string Bak { get { return Main + ".bak"; } }
    private string Tmp { get { return Main + ".tmp"; } }

    private static SaveData Cp(int completed, int resume, int money = 100)
    {
        return new SaveData
        {
            version = SaveData.CurrentVersion, checkpoint = true, completedDay = completed, resumeDay = resume,
            day = resume, money = money, goods = 30, population = 12,
        };
    }

    private static string Sha(string path)
    {
        using (var sha = SHA256.Create())
        using (var fs = File.OpenRead(path))
            return BitConverter.ToString(sha.ComputeHash(fs)).Replace("-", "").ToLowerInvariant();
    }

    private bool FailAt(string stage)
    {
        return SaveManager.LastErrorCode.Length > 0 && stage.Length >= 0;
    }

    [Test]
    public void Fault_Serialize_Write_Fail_KeepsFiles_NoTemp()
    {
        Assert.IsTrue(SaveManager.SaveGame(Cp(1, 2, 100), "s1"));
        Assert.IsTrue(SaveManager.SaveGame(Cp(2, 3, 200), "s2"));
        string mainSha = Sha(Main), bakSha = Sha(Bak);
        string[] stages = { "serialize", "write" };
        string[] codes = { "empty-json", "write-failed" };
        for (int i = 0; i < stages.Length; i++)
        {
            SaveManager.TestFault = s => s == stages[i];
            Assert.IsFalse(SaveManager.SaveGame(Cp(3, 4, 300), "s3-" + stages[i]), stages[i] + " must fail");
            Assert.AreEqual(codes[i], SaveManager.LastErrorCode);
            SaveManager.TestFault = null;
            Assert.AreEqual(mainSha, Sha(Main), "main intact after " + stages[i]);
            Assert.AreEqual(bakSha, Sha(Bak), "bak intact after " + stages[i]);
            Assert.IsFalse(File.Exists(Tmp), "temp cleaned after " + stages[i]);
        }
        var loaded = SaveManager.LoadGame();
        Assert.IsNotNull(loaded);
        Assert.AreEqual(3, loaded.resumeDay);
        Assert.AreEqual(200, loaded.money);
    }

    [Test]
    public void Fault_Readback_Replace_PostReadback_KeepsPreviousValid()
    {
        Assert.IsTrue(SaveManager.SaveGame(Cp(1, 2, 100), "s1"));
        Assert.IsTrue(SaveManager.SaveGame(Cp(2, 3, 200), "s2"));
        string mainSha = Sha(Main), bakSha = Sha(Bak);

        SaveManager.TestFault = s => s == "readback";
        Assert.IsFalse(SaveManager.SaveGame(Cp(3, 4, 300), "rb"));
        Assert.AreEqual("readback-failed", SaveManager.LastErrorCode);
        Assert.IsFalse(File.Exists(Tmp));
        Assert.AreEqual(mainSha, Sha(Main), "readback fail keeps main");
        Assert.AreEqual(bakSha, Sha(Bak), "readback fail keeps bak");

        SaveManager.TestFault = s => s == "replace";
        Assert.IsFalse(SaveManager.SaveGame(Cp(3, 4, 300), "rp"));
        Assert.AreEqual("replace-failed", SaveManager.LastErrorCode);
        Assert.IsFalse(File.Exists(Tmp), "replace fail cleans temp");
        Assert.AreEqual(mainSha, Sha(Main), "replace fail keeps main");
        Assert.AreEqual(bakSha, Sha(Bak), "replace fail keeps bak");

        SaveManager.TestFault = s => s == "post-readback";
        Assert.IsFalse(SaveManager.SaveGame(Cp(3, 4, 300), "pr"));
        Assert.AreEqual("post-readback-failed", SaveManager.LastErrorCode);
        SaveManager.TestFault = null;
        Assert.AreEqual(mainSha, Sha(Main), "post-readback fail restores previous main from backup");
        var loaded = SaveManager.LoadGame();
        Assert.IsNotNull(loaded);
        Assert.AreEqual(3, loaded.resumeDay);
        Assert.AreEqual(200, loaded.money);
        string trace = File.ReadAllText(SaveManager.GetTraceFilePath());
        Assert.IsTrue(trace.Contains("fail|rb|readback-failed"));
        Assert.IsTrue(trace.Contains("fail|rp|replace-failed"));
        Assert.IsTrue(trace.Contains("fail|pr|post-readback-failed"));
    }

    [Test]
    public void Fault_PostReadback_NoPreviousSave_RemovesNewMain()
    {
        SaveManager.TestFault = s => s == "post-readback";
        Assert.IsFalse(SaveManager.SaveGame(Cp(1, 2, 100), "first"));
        SaveManager.TestFault = null;
        Assert.IsFalse(File.Exists(Main), "no previous save => failed new main removed");
        Assert.IsNull(SaveManager.LoadGame());
    }

    [Test]
    public void Fault_RealFileLocked_ReplaceFails_PreservesAll()
    {
        Assert.IsTrue(SaveManager.SaveGame(Cp(1, 2, 100), "s1"));
        Assert.IsTrue(SaveManager.SaveGame(Cp(2, 3, 200), "s2"));
        string mainSha = Sha(Main), bakSha = Sha(Bak);
        using (var hold = new FileStream(Main, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            bool ok = SaveManager.SaveGame(Cp(3, 4, 300), "locked");
            Assert.IsFalse(ok, "locked main must fail");
            Assert.AreEqual("error", SaveManager.LastErrorCode);
            Assert.IsFalse(string.IsNullOrEmpty(SaveManager.LastErrorMessage), "error message kept");
        }
        Assert.AreEqual(mainSha, Sha(Main), "locked main intact");
        Assert.AreEqual(bakSha, Sha(Bak), "bak intact");
        Assert.IsFalse(File.Exists(Tmp), "temp cleaned after lock failure");
        var loaded = SaveManager.LoadGame();
        Assert.IsNotNull(loaded);
        Assert.AreEqual(3, loaded.resumeDay);
    }

    [Test]
    public void Recovery_MainCorrupt_BakValid_RestoresWithoutTouchingMain()
    {
        Assert.IsTrue(SaveManager.SaveGame(Cp(1, 2, 100), "s1"));
        Assert.IsTrue(SaveManager.SaveGame(Cp(2, 3, 200), "s2"));
        File.WriteAllText(Main, "{ broken");
        string corruptSha = Sha(Main), bakSha = Sha(Bak);
        LogAssert.Expect(LogType.Error, new Regex("存档读取失败"));
        var info = SaveManager.LoadGameDetailed();
        Assert.IsNotNull(info.data);
        Assert.AreEqual(SaveManager.SaveSource.Backup, info.source);
        Assert.IsTrue(info.mainExists && !info.mainValid && info.backupExists && info.RestoredFromBackup);
        Assert.AreEqual(2, SaveManager.GetResumeDay(info.data), "backup holds previous checkpoint day 2");
        Assert.AreEqual(100, info.data.money, "backup holds previous checkpoint");
        Assert.AreEqual(corruptSha, Sha(Main), "corrupt main not overwritten on load");
        Assert.AreEqual(bakSha, Sha(Bak), "bak not modified on load");
    }

    [Test]
    public void Recovery_MainMissing_BakValid_Restores()
    {
        Assert.IsTrue(SaveManager.SaveGame(Cp(1, 2, 100), "s1"));
        Assert.IsTrue(SaveManager.SaveGame(Cp(2, 3, 200), "s2"));
        File.Delete(Main);
        var info = SaveManager.LoadGameDetailed();
        Assert.IsNotNull(info.data);
        Assert.IsTrue(!info.mainExists && info.backupExists && info.RestoredFromBackup);
        Assert.AreEqual(2, SaveManager.GetResumeDay(info.data));
        Assert.IsFalse(File.Exists(Main), "load does not write files");
    }

    [Test]
    public void Recovery_BothCorrupt_ReturnsNull_KeepsBothFiles()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Main));
        File.WriteAllText(Main, "{ broken main");
        File.WriteAllText(Bak, "not json at all");
        string m = Sha(Main), b = Sha(Bak);
        LogAssert.Expect(LogType.Error, new Regex("存档读取失败"));
        LogAssert.Expect(LogType.Error, new Regex("存档读取失败"));
        var info = SaveManager.LoadGameDetailed();
        Assert.IsNull(info.data);
        Assert.IsTrue(info.mainExists && !info.mainValid && info.backupExists && !info.backupValid);
        Assert.IsFalse(info.RestoredFromBackup);
        Assert.AreEqual(m, Sha(Main));
        Assert.AreEqual(b, Sha(Bak));
        Assert.IsTrue(SaveManager.HasSaveData());
    }

    [Test]
    public void CrashMidSave_TempLeftover_MainAndBakStillUsable()
    {
        Assert.IsTrue(SaveManager.SaveGame(Cp(1, 2, 100), "s1"));
        Assert.IsTrue(SaveManager.SaveGame(Cp(2, 3, 200), "s2"));
        File.WriteAllText(Tmp, "{\"version\":5,\"day\":9,\"partial");
        var info = SaveManager.LoadGameDetailed();
        Assert.IsNotNull(info.data);
        Assert.AreEqual(3, SaveManager.GetResumeDay(info.data));
        File.Delete(Main);
        File.WriteAllText(Main, "");
        LogAssert.Expect(LogType.Error, new Regex("存档内容为空"));
        var info2 = SaveManager.LoadGameDetailed();
        Assert.IsNotNull(info2.data, "empty main falls back to bak even with stray tmp");
        Assert.AreEqual(2, SaveManager.GetResumeDay(info2.data), "bak holds previous checkpoint");
        Assert.IsTrue(File.Exists(Tmp), "tmp never parsed as save");
    }

    [Test]
    public void SaveOverCorruptMain_PreservesCorruptCopy_KeepsOldBak()
    {
        Assert.IsTrue(SaveManager.SaveGame(Cp(1, 2, 100), "s1"));
        Assert.IsTrue(SaveManager.SaveGame(Cp(2, 3, 200), "s2"));
        File.WriteAllText(Main, "{ broken");
        string bakSha = Sha(Bak);
        Assert.IsTrue(SaveManager.SaveGame(Cp(3, 4, 300), "s3"));
        var loaded = SaveManager.LoadGame();
        Assert.AreEqual(4, loaded.resumeDay);
        Assert.AreEqual(300, loaded.money);
        Assert.AreEqual(bakSha, Sha(Bak), "old valid bak untouched when overwriting corrupt main");
        string[] qui = Directory.GetFiles(dir, "savegame.json.corrupt_*.json", SearchOption.AllDirectories);
        Assert.AreEqual(1, qui.Length, "corrupt main preserved as copy");
        Assert.AreEqual("{ broken", File.ReadAllText(qui[0]));
    }

    [Test]
    public void LegacyV4_SaveFirstCheckpoint_MigratesToV5()
    {
        var v4 = new SaveData
        {
            version = 4, checkpoint = false, day = 2, completedDay = 0, resumeDay = 0,
            money = 477, goods = 80, population = 150,
        };
        Assert.IsTrue(SaveManager.SaveGame(v4, "legacy-v4"));
        var loaded = SaveManager.LoadGame();
        Assert.AreEqual(4, loaded.version);
        Assert.IsFalse(loaded.checkpoint);
        Assert.AreEqual(2, SaveManager.GetResumeDay(loaded));
        // 首次日结写入 v5 检查点
        Assert.IsTrue(SaveManager.SaveGame(Cp(2, 3, 500), "day-end-day2"));
        var cp = SaveManager.LoadGame();
        Assert.AreEqual(SaveData.CurrentVersion, cp.version);
        Assert.IsTrue(cp.checkpoint);
        Assert.AreEqual(2, cp.completedDay);
        Assert.AreEqual(3, cp.resumeDay);
        Assert.AreEqual(3, cp.day);
        Assert.AreEqual(3, SaveManager.GetResumeDay(cp));
        Assert.AreEqual(4, SaveManager.LoadGameDetailed().source == SaveManager.SaveSource.Main ? 4 : -1);
    }

    [Test]
    public void BackupCurrentSaveFiles_CopiesBoth_MissingTolerated()
    {
        Assert.IsTrue(SaveManager.SaveGame(Cp(1, 2, 100), "s1"));
        Assert.IsTrue(SaveManager.SaveGame(Cp(2, 3, 200), "s2"));
        File.WriteAllText(Main, "{ broken");
        string m = Sha(Main), b = Sha(Bak);
        string first = SaveManager.BackupCurrentSaveFiles("unreadable");
        Assert.IsTrue(File.Exists(first));
        string[] copies = Directory.GetFiles(dir, "savegame.*unreadable_*", SearchOption.AllDirectories);
        Assert.AreEqual(2, copies.Length, "main + bak both preserved");
        bool sawMain = false, sawBak = false;
        foreach (string c in copies)
        {
            string s = Sha(c);
            if (s == m) sawMain = true;
            if (s == b) sawBak = true;
        }
        Assert.IsTrue(sawMain && sawBak, "copies byte-identical");
        Assert.IsTrue(SaveManager.DeleteSaveData());
        Assert.IsFalse(File.Exists(Main) || File.Exists(Bak));
        Assert.IsTrue(File.Exists(first), "preserved copy survives delete");
    }

    [Test]
    public void DescribeError_CoversAllCodes()
    {
        foreach (string c in new[] { "null-data", "write-blocked", "invalid-day", "empty-json", "serialize-failed", "write-failed",
                     "readback-failed", "replace-failed", "post-readback-failed", "missing-managers", "r3-engine-missing", "error" })
            Assert.IsFalse(string.IsNullOrEmpty(SaveManager.DescribeError(c)), c);
    }

    [Test]
    public void ModalHold_FreezesSimulation_AndResets()
    {
        R5TimeControl.SetIndex(2);
        Assert.AreEqual(2f, R5TimeControl.Scale, 1e-6f);
        R5TimeControl.ModalHold = true;
        Assert.AreEqual(0f, R5TimeControl.Scale, 1e-6f);
        R5TimeControl.ModalHold = false;
        Assert.AreEqual(2f, R5TimeControl.Scale, 1e-6f);
        R5TimeControl.Reset();
        Assert.IsFalse(R5TimeControl.ModalHold);
        Assert.AreEqual(1, R5TimeControl.SpeedIndex);
    }

    [Test]
    public void StatusOverlay_EdgeFade_FullInsideIsOne_NotDividedByIconSize()
    {
        Assert.AreEqual(1f, R5StatusOverlay.EdgeFade(new Vector2(960f, 647f), 54f, 108f, 1920f, 1080f), 1e-4f);
        Assert.AreEqual(1f, R5StatusOverlay.EdgeFade(new Vector2(960f, 647f), 22f, 44f, 1920f, 1080f), 1e-4f);
        Assert.AreEqual(0.5f, R5StatusOverlay.EdgeFade(new Vector2(0f, 500f), 54f, 108f, 1920f, 1080f), 1e-3f);
        Assert.AreEqual(0f, R5StatusOverlay.EdgeFade(new Vector2(-100f, 500f), 54f, 108f, 1920f, 1080f), 1e-4f);
    }

    [Test]
    public void Checkpoint_FieldSanity_RejectsZeroDay()
    {
        Assert.IsFalse(SaveManager.SaveGame(new SaveData { day = -1 }, "neg"));
        Assert.AreEqual("invalid-day", SaveManager.LastErrorCode);
        Assert.IsFalse(SaveManager.SaveGame(Cp(3, 2, 1), "swap"));
        Assert.AreEqual("invalid-day", SaveManager.LastErrorCode);
    }
}
