using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public class SaveIsolationEditTests
{
    private string fakeReal;
    private string originalReal;
    private string originalOverride;
    private string originalTestRoot;
    private bool originalRequired;
    private bool originalFailed;

    [SetUp]
    public void SetUp()
    {
        originalReal = SaveManager.RealRootOverride;
        originalOverride = SaveManager.DirectoryOverride;
        originalTestRoot = SaveManager.TestSessionRoot;
        originalRequired = SaveManager.IsolationRequired;
        originalFailed = SaveManager.IsolationFailed;
        fakeReal = Path.Combine(Path.GetTempPath(), "r23_fake_real_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(fakeReal);
        SaveManager.RealRootOverride = fakeReal;
        SaveManager.DirectoryOverride = null;
        SaveManager.TestSessionRoot = null;
        SaveManager.IsolationRequired = false;
        SaveManager.IsolationFailed = false;
    }

    [TearDown]
    public void TearDown()
    {
        SaveManager.RealRootOverride = originalReal;
        SaveManager.DirectoryOverride = originalOverride;
        SaveManager.TestSessionRoot = originalTestRoot;
        SaveManager.IsolationRequired = originalRequired;
        SaveManager.IsolationFailed = originalFailed;
        try { if (Directory.Exists(fakeReal)) Directory.Delete(fakeReal, true); } catch { }
    }

    [Test]
    public void SaveGame_RefusesRealPathWhenIsolationRequired()
    {
        SaveManager.IsolationRequired = true;
        LogAssert.Expect(LogType.Error, new Regex("拒绝写入真实存档"));
        bool ok = SaveManager.SaveGame(new SaveData());
        Assert.IsFalse(ok, "隔离模式下 SaveGame 必须拒绝真实路径");
        Assert.IsFalse(File.Exists(Path.Combine(fakeReal, "savegame.json")));
    }

    [Test]
    public void BeginIsolation_WritesOnlyInsideIsolatedDirectory()
    {
        string iso = Path.Combine(Path.GetTempPath(), "r23_iso_" + Guid.NewGuid().ToString("N"));
        try
        {
            Assert.IsTrue(SaveManager.BeginIsolation(iso, true));
            Assert.IsTrue(SaveManager.SaveGame(new SaveData()));
            Assert.IsTrue(File.Exists(Path.Combine(iso, "savegame.json")));
            Assert.IsFalse(File.Exists(Path.Combine(fakeReal, "savegame.json")));
        }
        finally
        {
            try { if (Directory.Exists(iso)) Directory.Delete(iso, true); } catch { }
        }
    }

    [Test]
    public void BeginIsolation_RejectsRealRoot()
    {
        LogAssert.Expect(LogType.Error, new Regex("隔离目录不能是真实存档目录"));
        Assert.IsFalse(SaveManager.BeginIsolation(fakeReal, true));
        Assert.IsTrue(SaveManager.IsolationFailed);
    }

    [Test]
    public void AllWritePaths_LeaveRealSaveShaUnchanged()
    {
        string realFile = Path.Combine(fakeReal, "savegame.json");
        File.WriteAllText(realFile, "{\"day\":2,\"money\":300,\"goods\":50,\"population\":35}");
        string before = Sha(realFile);
        SaveManager.IsolationRequired = true;
        LogAssert.Expect(LogType.Error, new Regex("拒绝写入真实存档"));
        LogAssert.Expect(LogType.Error, new Regex("拒绝写入真实存档"));
        LogAssert.Expect(LogType.Error, new Regex("拒绝写入真实存档"));
        SaveManager.SaveGame(new SaveData());
        SaveManager.DeleteSaveData();
        SaveManager.SetCompletionFlag();
        Assert.AreEqual(before, Sha(realFile), "真实存档被修改");
    }

    private static string Sha(string path)
    {
        using var sha = SHA256.Create();
        using var stream = File.OpenRead(path);
        return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
    }
}
