using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class SaveIsolationPlayTests
{
    private string realRoot;
    private string caseDir;

    [OneTimeSetUp]
    public void OneTimeSetUp()
    {
        TestSaveIsolation.Enter();
        realRoot = SaveManager.RealRoot;
        Assert.AreNotEqual(Path.GetFullPath(realRoot), Path.GetFullPath(SaveManager.GetSaveFilePath()),
            "测试存档路径不能是真实路径");
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        TestSaveIsolation.EndCase(caseDir);
        TestSaveIsolation.Exit();
    }

    [UnityTest]
    public IEnumerator SaveAndSceneSwitch_KeepRealSaveUntouched()
    {
        List<string> before = Snapshot(realRoot);
        caseDir = TestSaveIsolation.NewCaseDir();

        Assert.IsTrue(SaveManager.SaveGame(new SaveData()), "隔离目录写盘失败");
        Assert.IsTrue(File.Exists(Path.Combine(caseDir, "savegame.json")));

        Scene probe = SceneManager.CreateScene("SaveIsolationProbe");
        yield return null;
        Assert.IsTrue(SaveManager.SaveGame(new SaveData()), "场景切换后隔离写盘失败");

        AsyncOperation unload = SceneManager.UnloadSceneAsync(probe);
        while (unload != null && !unload.isDone) yield return null;

        // 模拟退出路径：case override 清空后仍由 TestSessionRoot 兜底
        SaveManager.DirectoryOverride = null;
        Assert.IsTrue(SaveManager.SaveGame(new SaveData()), "退出路径隔离写盘失败");

        List<string> after = Snapshot(realRoot);
        CollectionAssert.AreEqual(before, after, "真实存档或其备份在测试中被修改");
    }

    [UnityTest]
    public IEnumerator Autosave_WritesOnlyInsideIsolatedRoot()
    {
        List<string> before = Snapshot(realRoot);
        caseDir = TestSaveIsolation.NewCaseDir();

        SceneManager.LoadScene("SampleScene");
        yield return null;
        float timeout = 10f;
        while (GameManager.Instance == null && timeout > 0f)
        {
            timeout -= Time.unscaledDeltaTime;
            yield return null;
        }
        Assert.IsNotNull(GameManager.Instance, "GameManager 未初始化");
        yield return null;
        yield return null;

        int logsBefore = SaveManager.WriteLog.Count;
        GameManager.Instance.SaveGameState();
        yield return null;

        // R12.3.7: 日内自动存档已停用，只允许日结检查点写盘
        Assert.IsFalse(File.Exists(Path.Combine(caseDir, "savegame.json")), "日内保存不应写盘");
        bool skipped = false;
        for (int i = logsBefore; i < SaveManager.WriteLog.Count; i++)
            if (SaveManager.WriteLog[i].StartsWith("skip|SaveGameState|")) skipped = true;
        Assert.IsTrue(skipped, "SaveGameState 应记录跳过原因");
        CollectionAssert.AreEqual(before, Snapshot(realRoot), "自动存档改动了真实存档");
    }

    private static List<string> Snapshot(string root)
    {
        var lines = new List<string>();
        if (!Directory.Exists(root)) return lines;
        foreach (string path in Directory.GetFiles(root))
        {
            string name = Path.GetFileName(path);
            if (!name.StartsWith("savegame", StringComparison.OrdinalIgnoreCase) &&
                name != "ngplus.unlocked") continue;
            using var sha = SHA256.Create();
            using var stream = File.OpenRead(path);
            string hash = BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
            lines.Add(name + "|" + hash);
        }
        lines.Sort(StringComparer.Ordinal);
        return lines;
    }
}
