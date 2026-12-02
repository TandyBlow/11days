// SaveManager.cs
using UnityEngine;
using System.IO;

public static class SaveManager
{
    private static readonly string saveFileName = "savegame.json";
    private static readonly string completionFlagFile = "ngplus.unlocked";

    /// <summary>测试用：把存档重定向到临时目录，避免覆盖玩家的真实进度。</summary>
    public static string DirectoryOverride;
    /// <summary>测试会话兜底目录；保留到 Play Mode 退出，覆盖生命周期回调。</summary>
    public static string TestSessionRoot;

    private static string Root =>
        !string.IsNullOrEmpty(DirectoryOverride) ? DirectoryOverride :
        !string.IsNullOrEmpty(TestSessionRoot) ? TestSessionRoot :
        Application.persistentDataPath;

    public static string GetSaveFilePath()
    {
        return Path.Combine(Root, saveFileName);
    }

    private static string GetCompletionFlagPath()
    {
        return Path.Combine(Root, completionFlagFile);
    }
    // --- NEW: Method to set the completion flag ---
    public static void SetCompletionFlag()
    {
        Directory.CreateDirectory(Root);
        File.Create(GetCompletionFlagPath()).Dispose();
        Debug.Log("Completion flag set. Next 'New Game' will be NG+.");
    }
    // --- NEW: Method to check for the completion flag ---
    public static bool HasCompletionFlag()
    {
        return File.Exists(GetCompletionFlagPath());
    }
    // --- NEW: Method to delete the completion flag (for True Ending) ---
    public static void DeleteCompletionFlag()
    {
        string path = GetCompletionFlagPath();
        if (File.Exists(path))
        {
            File.Delete(path);
            Debug.Log("Completion flag deleted. The cycle is broken.");
        }
    }


    public static void SaveGame(SaveData data)
    {
        try
        {
            string json = JsonUtility.ToJson(data, true); // true for pretty print
            Directory.CreateDirectory(Root);
            string path = GetSaveFilePath();
            string temp = path + ".tmp";
            string backup = path + ".bak";
            File.WriteAllText(temp, json);
            // 先写临时文件再替换，避免写入中断把唯一存档截断
            if (File.Exists(path))
            {
                File.Replace(temp, path, backup);
            }
            else
            {
                File.Move(temp, path);
            }
            Debug.Log("游戏已保存至: " + path);
        }
        catch (System.Exception e)
        {
            // 存档失败不应该把当天的过渡流程直接打断
            Debug.LogError($"存档写入失败: {e.Message}");
        }
    }



    public static SaveData LoadGame()
    {
        string path = GetSaveFilePath();
        SaveData data = TryLoad(path);
        // 主存档损坏就退回上一次的备份
        if (data == null && File.Exists(path + ".bak")) data = TryLoad(path + ".bak");
        return data;
    }

    private static SaveData TryLoad(string path)
    {
        if (!File.Exists(path)) return null;
        try
        {
            string json = File.ReadAllText(path);
            SaveData data = JsonUtility.FromJson<SaveData>(json);
            if (data == null)
            {
                Debug.LogError("存档内容无法解析。");
                return null;
            }
            if (data.version > SaveData.CurrentVersion)
            {
                Debug.LogWarning($"存档版本 {data.version} 高于当前游戏版本 {SaveData.CurrentVersion}，可能存在不兼容。");
            }
            Debug.Log("游戏存档已加载。");
            return data;
        }
        catch (System.Exception e)
        {
            // 存档被截断/损坏时以前会直接抛异常，把 GameManager.Start / MainMenuUI.Start 打断
            Debug.LogError($"存档读取失败（文件可能已损坏）: {e.Message}");
            return null;
        }
    }

    public static bool HasSaveData()
    {
        return File.Exists(GetSaveFilePath());
    }

    public static void DeleteSaveData()
    {
        string path = GetSaveFilePath();
        if (File.Exists(path))
        {
            File.Delete(path);
            Debug.Log("存档已删除。");
        }
    }
}
