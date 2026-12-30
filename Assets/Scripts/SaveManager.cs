using UnityEngine;
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;

public static class SaveManager
{
    private static readonly string saveFileName = "savegame.json";
    private static readonly string traceFileName = "save_trace.jsonl";
    private static readonly string completionFlagFile = "ngplus.unlocked";
    public static readonly List<string> WriteLog = new List<string>();
    private static readonly string freeBuildFileName = "freebuild_layout.json";
    private static readonly string freeBuildSlotFileName = "freebuild_saved.json";

    /// <summary>测试用：把存档重定向到临时目录，避免覆盖玩家的真实进度。</summary>
    public static string DirectoryOverride;
    /// <summary>测试会话兜底目录；保留到 Play Mode 退出，覆盖生命周期回调。</summary>
    public static string TestSessionRoot;
    /// <summary>编辑器/测试/自动试玩必须为 true；此时禁止 Root 落到真实存档目录。</summary>
    public static bool IsolationRequired;
    /// <summary>隔离初始化失败；游戏/测试应终止。</summary>
    public static bool IsolationFailed;
    /// <summary>仅测试用：替换“真实存档目录”，避免测试碰到玩家真实文件。</summary>
    public static string RealRootOverride;

    public enum SaveSource { None, Main, Backup }

    public struct SaveLoadInfo
    {
        public SaveData data;
        public SaveSource source;
        public bool mainExists, mainValid, backupExists, backupValid;
        public bool RestoredFromBackup { get { return data != null && source == SaveSource.Backup; } }
    }

    public static SaveLoadInfo LastLoadInfo;
    public static string LastErrorCode = "";
    public static string LastErrorMessage = "";
    /// <summary>测试用：按阶段注入保存故障（write/readback/replace/post-readback/serialize）。</summary>
    public static Func<string, bool> TestFault;
    /// <summary>测试用：模拟运行组件缺失，由 GameManager 的检查读取。</summary>
    public static string FaultComponent = "";

    public static string RealRoot =>
        string.IsNullOrEmpty(RealRootOverride) ? Application.persistentDataPath : RealRootOverride;

    public static bool IsIsolated
    {
        get
        {
            if (string.IsNullOrEmpty(DirectoryOverride) && string.IsNullOrEmpty(TestSessionRoot)) return false;
            try { return Path.GetFullPath(Root) != Path.GetFullPath(RealRoot); }
            catch { return false; }
        }
    }

    private static string Root =>
        !string.IsNullOrEmpty(DirectoryOverride) ? DirectoryOverride :
        !string.IsNullOrEmpty(TestSessionRoot) ? TestSessionRoot :
        RealRoot;

    public static string GetSaveFilePath()
    {
        return Path.Combine(Root, saveFileName);
    }

    public static string GetTraceFilePath()
    {
        return Path.Combine(Root, traceFileName);
    }

    public static int GetResumeDay(SaveData data)
    {
        if (data == null) return 0;
        if (data.checkpoint && data.resumeDay > 0) return data.resumeDay;
        return data.day;
    }

    private static bool IsSane(SaveData data)
    {
        if (data == null) return false;
        if (data.day < 0 || data.day > 999) return false;
        if (data.checkpoint && (data.completedDay < 0 || data.resumeDay <= 0 || data.resumeDay > 999 || data.resumeDay <= data.completedDay)) return false;
        return true;
    }

    public static void RecordSkip(string source, string reason)
    {
        string line = "skip|" + (source ?? "") + "|" + (reason ?? "");
        WriteLog.Add(line);
        AppendTraceLine(line);
        Debug.Log("[SaveManager] " + line);
    }

    private static void AppendTraceLine(string line)
    {
        if (IsolationFailed || (IsolationRequired && !IsIsolated)) return;
        try
        {
            Directory.CreateDirectory(Root);
            File.AppendAllText(GetTraceFilePath(), line + "\n");
        }
        catch (Exception e)
        {
            Debug.LogWarning("[SaveManager] trace append failed: " + e.Message);
        }
    }

    private static string GetCompletionFlagPath()
    {
        return Path.Combine(Root, completionFlagFile);
    }

    /// <summary>测试/编辑器/自动试玩入口：创建并验证独立目录。失败时置 IsolationFailed。</summary>
    public static bool BeginIsolation(string root, bool required)
    {
        if (string.IsNullOrEmpty(root))
        {
            IsolationFailed = true;
            Debug.LogError("[SaveManager] 隔离目录为空，终止测试/自动试玩。");
            return false;
        }
        try
        {
            if (Path.GetFullPath(root) == Path.GetFullPath(RealRoot))
            {
                IsolationFailed = true;
                Debug.LogError("[SaveManager] 隔离目录不能是真实存档目录。");
                return false;
            }
            Directory.CreateDirectory(root);
            string probe = Path.Combine(root, ".write_probe");
            File.WriteAllText(probe, "ok");
            File.Delete(probe);
            TestSessionRoot = root;
            if (required) IsolationRequired = true;
            return true;
        }
        catch (System.Exception e)
        {
            IsolationFailed = true;
            Debug.LogError($"[SaveManager] 存档隔离初始化失败：{root}\n{e}");
            return false;
        }
    }

    public static void RequireIsolation()
    {
        IsolationRequired = true;
    }

    /// <summary>所有写盘/删除操作的前置检查；隔离模式下不得落到真实目录。</summary>
    private static bool CanWrite()
    {
        if (IsolationFailed) return false;
        if (IsolationRequired && !IsIsolated)
        {
            Debug.LogError("[SaveManager] 拒绝写入真实存档：当前是编辑器/测试/自动试玩会话。");
            return false;
        }
        return true;
    }

    // --- NEW: Method to set the completion flag ---
    public static void SetCompletionFlag()
    {
        if (!CanWrite()) return;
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
        if (!CanWrite()) return;
        string path = GetCompletionFlagPath();
        if (File.Exists(path))
        {
            File.Delete(path);
            Debug.Log("Completion flag deleted. The cycle is broken.");
        }
    }


    public static bool SaveGame(SaveData data)
    {
        return SaveGame(data, "direct");
    }

    private static bool Inject(string stage)
    {
        Func<string, bool> f = TestFault;
        if (f == null) return false;
        try { return f(stage); } catch { return false; }
    }

    private static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch { }
    }

    private static bool FailSave(string source, string code, string message)
    {
        LastErrorCode = code;
        LastErrorMessage = message ?? "";
        string line = "fail|" + (source ?? "") + "|" + code;
        WriteLog.Add(line);
        AppendTraceLine(line);
        Debug.Log("[SaveManager] " + line + " " + (message ?? ""));
        return false;
    }

    public static void RecordFail(string source, string code)
    {
        FailSave(source, code, DescribeError(code));
    }

    public static string DescribeError(string code)
    {
        switch (code)
        {
            case "null-data": return "存档数据为空";
            case "write-blocked": return "存档写入被隔离策略拦截";
            case "invalid-day": return "存档字段无效";
            case "empty-json": return "存档序列化结果为空";
            case "serialize-failed": return "存档序列化失败";
            case "write-failed": return "无法写入存档文件（磁盘或权限）";
            case "readback-failed": return "写入后回读校验失败";
            case "replace-failed": return "临时文件替换存档失败（文件可能被占用）";
            case "post-readback-failed": return "替换后回读校验失败";
            case "missing-managers": return "运行组件缺失（BuildManager/UnlockManager）";
            case "r3-engine-missing": return "经营引擎尚未就绪";
            default: return string.IsNullOrEmpty(LastErrorMessage) ? (code ?? "未知错误") : LastErrorMessage;
        }
    }

    public static bool SaveGame(SaveData data, string source)
    {
        source = string.IsNullOrEmpty(source) ? "direct" : source;
        LastErrorCode = "";
        LastErrorMessage = "";
        if (data == null) return FailSave(source, "null-data", "存档数据为空");
        if (!CanWrite()) return FailSave(source, "write-blocked", "存档隔离未初始化");
        if (!IsSane(data)) return FailSave(source, "invalid-day", "day=" + data.day + " resume=" + data.resumeDay);
        string path = GetSaveFilePath();
        string temp = path + ".tmp";
        string backup = path + ".bak";
        try
        {
            string json = JsonUtility.ToJson(data, true);
            if (string.IsNullOrEmpty(json) || Inject("serialize")) return FailSave(source, "empty-json", "序列化失败");
            byte[] bytes = Encoding.UTF8.GetBytes(json);
            Directory.CreateDirectory(Root);
            if (Inject("write")) return FailSave(source, "write-failed", "injected:write");
            using (FileStream fs = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                fs.Write(bytes, 0, bytes.Length);
                fs.Flush(true);
            }
            // 写后回读校验，坏档不替换主存档
            bool tempOk = true;
            if (Inject("readback")) tempOk = false;
            else
            {
                try
                {
                    string rb = File.ReadAllText(temp, Encoding.UTF8);
                    tempOk = rb == json && TryReadFile(temp) != null;
                }
                catch { tempOk = false; }
            }
            if (!tempOk)
            {
                TryDelete(temp);
                return FailSave(source, "readback-failed", "temp readback mismatch");
            }
            if (Inject("replace")) { TryDelete(temp); return FailSave(source, "replace-failed", "injected:replace"); }
            bool existed = File.Exists(path);
            if (existed)
            {
                if (TryReadFile(path) != null)
                {
                    // 主档有效：原子替换并把旧主档保留为 .bak
                    File.Replace(temp, path, backup);
                }
                else
                {
                    // 主档损坏：保留损坏文件副本，不覆盖仍可能有效的 .bak
                    string corrupt = path + ".corrupt_" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff") + ".json";
                    try { File.Replace(temp, path, corrupt); }
                    catch (Exception) { if (!File.Exists(temp)) throw; TryDelete(corrupt); File.Move(temp, path); }
                }
            }
            else
            {
                File.Move(temp, path);
            }
            // 替换后再回读一次；失败时尽力从备份恢复主档
            bool postOk = true;
            if (Inject("post-readback")) postOk = false;
            else
            {
                try { postOk = File.ReadAllText(path, Encoding.UTF8) == json; }
                catch { postOk = false; }
            }
            if (!postOk)
            {
                bool restored = false;
                try
                {
                    if (existed && File.Exists(backup) && TryReadFile(backup) != null)
                    {
                        File.Copy(backup, path, true);
                        restored = true;
                    }
                    else if (!existed) TryDelete(path);
                }
                catch { }
                return FailSave(source, "post-readback-failed", "restored=" + restored);
            }
            string mode = data.checkpoint ? "checkpoint" : "legacy";
            string line = DateTime.UtcNow.ToString("o") + "|" + source + "|" + path + "|" +
                          Sha256(bytes) + "|" + bytes.Length + "|" + data.completedDay + "|" +
                          data.resumeDay + "|" + mode;
            WriteLog.Add(line);
            AppendTraceLine(line);
            Debug.Log("游戏已保存至: " + path + " (" + source + ")");
            return true;
        }
        catch (Exception e)
        {
            TryDelete(temp);
            return FailSave(source, "error", e.Message);
        }
    }

    private static string Sha256(byte[] bytes)
    {
        using (SHA256 sha = SHA256.Create())
        {
            byte[] hash = sha.ComputeHash(bytes);
            StringBuilder sb = new StringBuilder(hash.Length * 2);
            foreach (byte b in hash) sb.Append(b.ToString("x2"));
            return sb.ToString();
        }
    }



    public static SaveLoadInfo LoadGameDetailed()
    {
        var info = new SaveLoadInfo();
        string path = GetSaveFilePath();
        info.mainExists = File.Exists(path);
        info.backupExists = File.Exists(path + ".bak");
        if (info.mainExists)
        {
            info.data = TryLoad(path);
            info.mainValid = info.data != null;
        }
        if (info.data != null)
        {
            info.source = SaveSource.Main;
        }
        else if (info.backupExists)
        {
            SaveData bak = TryLoad(path + ".bak");
            if (bak != null)
            {
                info.data = bak;
                info.source = SaveSource.Backup;
                info.backupValid = true;
            }
        }
        LastLoadInfo = info;
        return info;
    }

    public static SaveData LoadGame()
    {
        return LoadGameDetailed().data;
    }

    public static bool TryLoadBackup(out SaveData data)
    {
        data = TryLoad(GetSaveFilePath() + ".bak");
        return data != null;
    }

    // 显式备份不可读/不兼容的原始存档（主档与备份），返回第一个备份路径
    public static string BackupCurrentSaveFiles(string tag)
    {
        if (!CanWrite()) return "";
        string path = GetSaveFilePath();
        string stamp = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff");
        string first = "";
        foreach (string src in new[] { path, path + ".bak" })
        {
            if (!File.Exists(src)) continue;
            string name = Path.GetFileNameWithoutExtension(path) + "." + tag + "_" + stamp +
                          (src.EndsWith(".bak") ? ".bak.json" : ".json");
            string dst = Path.Combine(Root, name);
            try
            {
                File.Copy(src, dst, false);
                if (first.Length == 0) first = dst;
                Debug.Log("[SaveManager] preserved original save: " + dst);
            }
            catch (Exception e) { Debug.LogError("[SaveManager] preserve save failed: " + e.Message); }
        }
        return first;
    }

    private static SaveData TryReadFile(string path)
    {
        if (!File.Exists(path)) return null;
        try
        {
            string json = File.ReadAllText(path);
            if (string.IsNullOrWhiteSpace(json)) return null;
            SaveData data = JsonUtility.FromJson<SaveData>(json);
            return IsSane(data) ? data : null;
        }
        catch { return null; }
    }

    private static SaveData TryLoad(string path)
    {
        if (!File.Exists(path)) return null;
        try
        {
            string json = File.ReadAllText(path);
            if (string.IsNullOrWhiteSpace(json))
            {
                Debug.LogError("存档内容为空。");
                return null;
            }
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
            if (!IsSane(data))
            {
                Debug.LogError("存档字段异常，day=" + data.day + " resumeDay=" + data.resumeDay);
                return null;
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
        string path = GetSaveFilePath();
        return File.Exists(path) || File.Exists(path + ".bak");
    }

    // ------------------------------------------------------------------ 自由建造布局（独立文件，不碰正式存档）

    public static string GetFreeBuildFilePath()
    {
        return Path.Combine(Root, freeBuildFileName);
    }

    public static bool SaveFreeBuildLayout(FreeBuildLayout layout)
    {
        return WriteFreeBuildFile(GetFreeBuildFilePath(), layout, true);
    }

    // 手动保存槽：清空岛屿等自动存档不会覆盖它
    public static bool SaveFreeBuildSlot(FreeBuildLayout layout)
    {
        return WriteFreeBuildFile(Path.Combine(Root, freeBuildSlotFileName), layout, false);
    }

    public static FreeBuildLayout LoadFreeBuildSlot()
    {
        return TryLoadFreeBuild(Path.Combine(Root, freeBuildSlotFileName));
    }

    private static bool WriteFreeBuildFile(string path, FreeBuildLayout layout, bool keepBackup)
    {
        if (!CanWrite() || layout == null) return false;
        try
        {
            string json = JsonUtility.ToJson(layout, true);
            Directory.CreateDirectory(Root);
            string temp = path + ".tmp";
            File.WriteAllText(temp, json);
            if (File.Exists(path))
            {
                if (keepBackup) File.Replace(temp, path, path + ".bak");
                else { File.Delete(path); File.Move(temp, path); }
            }
            else File.Move(temp, path);
            Debug.Log("[FreeBuild] 布局已保存: " + path);
            return true;
        }
        catch (System.Exception e)
        {
            Debug.LogError("[FreeBuild] 布局保存失败: " + e.Message);
            return false;
        }
    }

    public static FreeBuildLayout LoadFreeBuildLayout()
    {
        return TryLoadFreeBuild(GetFreeBuildFilePath()) ?? TryLoadFreeBuild(GetFreeBuildFilePath() + ".bak");
    }

    public static FreeBuildLayout LoadFreeBuildLayoutFromFile(string path)
    {
        return TryLoadFreeBuild(path);
    }

    private static FreeBuildLayout TryLoadFreeBuild(string path)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
        try
        {
            FreeBuildLayout layout = JsonUtility.FromJson<FreeBuildLayout>(File.ReadAllText(path));
            if (layout != null && layout.buildings == null) layout.buildings = new System.Collections.Generic.List<BuildingSaveData>();
            return layout;
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[FreeBuild] 布局读取失败: " + path + " " + e.Message);
            return null;
        }
    }

    public static bool DeleteSaveData()
    {
        if (!CanWrite()) return false;
        string path = GetSaveFilePath();
        bool deleted = false;
        if (File.Exists(path))
        {
            File.Delete(path);
            deleted = true;
        }
        if (File.Exists(path + ".bak"))
        {
            File.Delete(path + ".bak");
            deleted = true;
        }
        if (File.Exists(path + ".tmp"))
        {
            try { File.Delete(path + ".tmp"); } catch { }
        }
        if (deleted)
        {
            Debug.Log("存档已删除。");
            return true;
        }
        return false;
    }
}
