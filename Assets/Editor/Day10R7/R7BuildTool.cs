using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Builds R7 standalone Windows players (release + debug) with day-10 launchers.
public static class R7BuildTool
{
    public const string ReleaseDir = "Builds/Windows_R7";
    public const string Unity6ReleaseDir = "Builds/Windows_Unity6";
    public const string DebugDir = "Builds/Windows_R7_Debug";
    public const string ExeName = "第十一日.exe";
    public const string DebugExeName = "第十一日_debug.exe";
    static readonly string[] Scenes =
    {
        "Assets/Scenes/SplashScene.unity",
        "Assets/Scenes/MainMenu_Waterline.unity",
        "Assets/Scenes/Prologue.unity",
        "Assets/Scenes/SampleScene.unity"
    };
    static readonly string[][] Fixtures =
    {
        new[] { "01_自然经营全流程", "formal_natural_full9" },
        new[] { "02_自然经营", "formal_natural_management" },
        new[] { "03_住宅密集", "formal_residential_dense" },
        new[] { "04_外围住宅", "formal_peripheral_residential" },
        new[] { "05_商业优先", "formal_commerce_first" },
        new[] { "06_装饰美化", "formal_decoration_beautify" },
        new[] { "07_Town60", "debug_Town60" },
        new[] { "08_Town100", "debug_Town100" },
        new[] { "09_倒塌街", "debug_CollapseStreet" },
        new[] { "10_倒塌性能", "debug_CollapsePerf" },
    };

    [MenuItem("Tools/R7/Build Windows Release")]
    public static void BuildRelease() { BuildWindows(false, true); }

    [MenuItem("Tools/R7/Build Windows Debug")]
    public static void BuildDebug() { BuildWindows(true, true); }

    public static void BuildReleaseBatch() { BuildWindows(false, false); }
    public static void BuildDebugBatch() { BuildWindows(true, false); }
    public static void BuildUnity6ReleaseBatch() { BuildWindows(false, false, Unity6ReleaseDir); }

    static void BuildWindows(bool debug, bool fromMenu, string dirOverride = null)
    {
        int code = 0;
        try
        {
            string dir = dirOverride ?? (debug ? DebugDir : ReleaseDir);
            Directory.CreateDirectory(dir);
            string exeName = debug ? DebugExeName : ExeName;
            var opts = new BuildPlayerOptions
            {
                scenes = Scenes,
                locationPathName = Path.GetFullPath(Path.Combine(dir, exeName)),
                target = BuildTarget.StandaloneWindows64,
                options = debug ? (BuildOptions.Development | BuildOptions.AllowDebugging) : BuildOptions.None
            };
            var report = BuildPipeline.BuildPlayer(opts);
            var s = report.summary;
            Debug.Log($"[R7Build] windows debug={debug} result={s.result} size={s.totalSize} errors={s.totalErrors} output={opts.locationPathName}");
            if (s.result != BuildResult.Succeeded) { code = 1; Debug.LogError("[R7Build] windows build failed"); }
            else WriteLaunchers(dir, exeName);
        }
        catch (Exception e)
        {
            code = 1;
            Debug.LogError("[R7Build] " + e);
        }
        if (!fromMenu && Application.isBatchMode) EditorApplication.Exit(code);
    }

    static void WriteBat(string dir, string name, string exe, string args)
    {
        string line = "@echo off\r\nchcp 65001 >nul\r\ncd /d \"%~dp0\"\r\nstart \"\" \"%~dp0" + exe + "\"" + (string.IsNullOrEmpty(args) ? "" : " " + args) + "\r\n";
        File.WriteAllText(Path.Combine(dir, name), line, new UTF8Encoding(false));
    }

    static void CopyQuickSeed(string dir)
    {
        string root = Path.GetDirectoryName(Application.dataPath);
        string src = Path.Combine(root, "_r7verify", "towns_r7", "B", "save_day9");
        if (!Directory.Exists(src)) return;
        string dst = Path.Combine(dir, "快速体验存档", "seed");
        Directory.CreateDirectory(dst);
        foreach (string n in new[] { "savegame.json", "savegame.json.bak" })
            if (File.Exists(Path.Combine(src, n))) File.Copy(Path.Combine(src, n), Path.Combine(dst, n), true);
    }

    // 快速体验：复制第九日存档到隔离目录后启动正式游戏
    static void WriteQuickEntry(string dir, string exe)
    {
        WriteQuickEntryFile(dir, exe, "seed", "profile", "快速体验_第九日到第十日.bat");
    }

    static void WriteQuickEntryFile(string dir, string exe, string seedName, string profName, string batName)
    {
        string line = "@echo off\r\nchcp 65001 >nul\r\ncd /d \"%~dp0\"\r\n"
            + "set \"SEED=%~dp0快速体验存档\\" + seedName + "\"\r\n"
            + "set \"PROF=%~dp0快速体验存档\\" + profName + "\"\r\n"
            + "if not exist \"%SEED%\\savegame.json\" (\r\n  echo 缺少第九日存档种子\r\n  pause\r\n  exit /b 1\r\n)\r\n"
            + "if exist \"%PROF%\" rmdir /s /q \"%PROF%\"\r\n"
            + "mkdir \"%PROF%\"\r\n"
            + "copy /y \"%SEED%\\savegame.json\" \"%PROF%\\savegame.json\" >nul\r\n"
            + "if exist \"%SEED%\\savegame.json.bak\" copy /y \"%SEED%\\savegame.json.bak\" \"%PROF%\\savegame.json.bak\" >nul\r\n"
            + "start \"\" \"%~dp0" + exe + "\" -savedir \"%PROF%\"\r\n";
        File.WriteAllText(Path.Combine(dir, batName), line, new UTF8Encoding(false));
    }

    static void WriteR11ProfileEntry(string dir, string exe, string batName, string profile, bool completed)
    {
        string line = "@echo off\r\nchcp 65001 >nul\r\ncd /d \"%~dp0\"\r\n"
            + "set \"PROF=%~dp0R11试玩存档\\" + profile + "\"\r\n"
            + "if exist \"%PROF%\" rmdir /s /q \"%PROF%\"\r\n"
            + "mkdir \"%PROF%\"\r\n"
            + (completed ? "type nul > \"%PROF%\\ngplus.unlocked\"\r\n" : "")
            + "start \"\" \"%~dp0" + exe + "\" -savedir \"%PROF%\"\r\n";
        File.WriteAllText(Path.Combine(dir, batName), line, new UTF8Encoding(false));
    }

    static void WriteLaunchers(string dir, string exe)
    {
        WriteBat(dir, "启动R7正式游戏.bat", exe, "");
        WriteBat(dir, "启动R7旧战斗回退.bat", exe, "-legacyDay10");
        foreach (string[] f in Fixtures)
            WriteBat(dir, "快速进入第十日_" + f[0] + ".bat", exe, "-r7Town " + f[1]);
        WriteBat(dir, "启动R7调试审计.bat", exe, "-r7Town formal_natural_full9 -r7debug");
        WriteBat(dir, "R8_倒塌序列四朝向演示.bat", exe, "-r7Town debug_CollapseStreet -r5scenario r7_r8 -r8mode show -r5out \"%~dp0R8演示输出\"");
        WriteBat(dir, "R8_新老倒塌同机位对比.bat", exe, "-r7Town debug_CollapseStreet -r5scenario r7_r8 -r8mode compare -r5out \"%~dp0R8演示输出\"");
        WriteBat(dir, "R8_密集街同时倒塌.bat", exe, "-r7Town debug_CollapseStreet -r5scenario r7_r8 -r8mode dense -r5out \"%~dp0R8演示输出\"");
        WriteBat(dir, "R8_倒塌性能测试.bat", exe, "-r7Town debug_CollapsePerf -r5scenario r7_r8 -r8mode perf -r5out \"%~dp0R8演示输出\"");
        CopyQuickSeed(dir);
        WriteQuickEntry(dir, exe);
        string r8src = Path.Combine(Path.GetDirectoryName(Application.dataPath), "_r8verify", "towns_r8", "R8", "save_day9");
        if (Directory.Exists(r8src))
        {
            string r8seed = Path.Combine(dir, "快速体验存档", "seed_r8");
            Directory.CreateDirectory(r8seed);
            foreach (string n in new[] { "savegame.json", "savegame.json.bak" })
                if (File.Exists(Path.Combine(r8src, n))) File.Copy(Path.Combine(r8src, n), Path.Combine(r8seed, n), true);
            WriteQuickEntryFile(dir, exe, "seed_r8", "profile_r8", "快速体验_第九日到第十日_R8倒塌街.bat");
        }
        // R9: formal release entry + three Day-9 town entries + courtyard house collapse demo.
        WriteBat(dir, "启动R9正式游戏.bat", exe, "");
        string r9root = Path.Combine(Path.GetDirectoryName(Application.dataPath), "_r9verify", "saves");
        string[,] towns =
        {
            { "balanced", "体验R9均衡城镇.bat" },
            { "commercial", "体验R9商业城镇.bat" },
            { "garden", "体验R9花园城镇.bat" },
        };
        for (int i = 0; i < towns.GetLength(0); i++)
        {
            string town = towns[i, 0];
            string src = Path.Combine(r9root, town);
            if (!Directory.Exists(src)) continue;
            string seed = Path.Combine(dir, "快速体验存档", "seed_r9_" + town);
            Directory.CreateDirectory(seed);
            foreach (string n in new[] { "savegame.json", "savegame.json.bak" })
                if (File.Exists(Path.Combine(src, n))) File.Copy(Path.Combine(src, n), Path.Combine(seed, n), true);
            WriteQuickEntryFile(dir, exe, "seed_r9_" + town, "profile_r9_" + town, towns[i, 1]);
        }
        WriteBat(dir, "体验R9住宅倒塌.bat", exe, "-r7Town debug_R9Dense -r9light A -r5scenario r7_r9 -r9mode house -r5out \"%~dp0R9演示输出\"");
        // R10: formal entry + six town entries + defense-planned town.
        WriteBat(dir, "启动R10正式游戏.bat", exe, "");
        string r10root = Path.Combine(Path.GetDirectoryName(Application.dataPath), "_r10verify", "saves");
        string[,] towns10 =
        {
            { "balanced", "体验R10均衡城镇.bat" },
            { "commercial", "体验R10商业城镇.bat" },
            { "garden", "体验R10花园城镇.bat" },
            { "defense", "体验R10防御规划城镇.bat" },
            { "a", "体验R10验证镇A.bat" },
            { "b", "体验R10验证镇B.bat" },
            { "c", "体验R10验证镇C.bat" },
        };
        for (int i = 0; i < towns10.GetLength(0); i++)
        {
            string town = towns10[i, 0];
            string src = Path.Combine(r10root, town);
            if (!Directory.Exists(src)) continue;
            string seed = Path.Combine(dir, "快速体验存档", "seed_r10_" + town);
            Directory.CreateDirectory(seed);
            foreach (string n in new[] { "savegame.json", "savegame.json.bak" })
                if (File.Exists(Path.Combine(src, n))) File.Copy(Path.Combine(src, n), Path.Combine(seed, n), true);
            WriteQuickEntryFile(dir, exe, "seed_r10_" + town, "profile_r10_" + town, towns10[i, 1]);
        }
        // R11: formal entry + two isolated save entries (real progress untouched)
        WriteBat(dir, "启动R11正式游戏.bat", exe, "");
        WriteR11ProfileEntry(dir, exe, "试玩R11全新存档.bat", "R11试玩_全新存档", false);
        WriteR11ProfileEntry(dir, exe, "试玩R11通关后.bat", "R11试玩_通关后", true);
        WriteR114Launchers(dir, exe);
        WriteR115Launchers(dir, exe);
        WriteR116Launchers(dir, exe);
        WriteR117Launchers(dir, exe);
        Debug.Log("[R7Build] launchers written to " + dir);
    }

    static void WriteR115Launchers(string dir, string exe)
    {
        string root = Path.GetDirectoryName(Application.dataPath);
        string profileRoot = Path.Combine(dir, "R11.5试玩存档");
        Directory.CreateDirectory(profileRoot);
        string src = Path.Combine(root, "_r114", "seeds", "highdensity");
        string seed = Path.Combine(profileRoot, "seed_highdensity");
        if (Directory.Exists(src))
        {
            Directory.CreateDirectory(seed);
            foreach (string n in new[] { "savegame.json", "savegame.json.bak" })
                if (File.Exists(Path.Combine(src, n))) File.Copy(Path.Combine(src, n), Path.Combine(seed, n), true);
        }
        File.WriteAllText(Path.Combine(dir, "试玩R11.5全新存档.bat"),
            "@echo off\r\nchcp 65001 >nul\r\ncd /d \"%~dp0\"\r\n"
            + "set \"PROF=%~dp0R11.5试玩存档\\R11.5试玩_全新存档\"\r\n"
            + "if exist \"%PROF%\" rmdir /s /q \"%PROF%\"\r\n"
            + "mkdir \"%PROF%\"\r\n"
            + "start \"\" \"%~dp0" + exe + "\" -savedir \"%PROF%\"\r\n", new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(dir, "试玩R11.5保留进度.bat"),
            "@echo off\r\nchcp 65001 >nul\r\ncd /d \"%~dp0\"\r\n"
            + "set \"PROF=%~dp0R11.5试玩存档\\R11.5试玩_保留进度\"\r\n"
            + "if not exist \"%PROF%\" mkdir \"%PROF%\"\r\n"
            + "start \"\" \"%~dp0" + exe + "\" -savedir \"%PROF%\"\r\n", new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(dir, "试玩R11.5高密度城镇.bat"),
            "@echo off\r\nchcp 65001 >nul\r\ncd /d \"%~dp0\"\r\n"
            + "set \"SEED=%~dp0R11.5试玩存档\\seed_highdensity\"\r\n"
            + "set \"PROF=%~dp0R11.5试玩存档\\R11.5试玩_高密度城镇\"\r\n"
            + "if not exist \"%SEED%\\savegame.json\" (\r\n  echo 缺少高密度存档种子\r\n  pause\r\n  exit /b 1\r\n)\r\n"
            + "if exist \"%PROF%\" rmdir /s /q \"%PROF%\"\r\n"
            + "mkdir \"%PROF%\"\r\n"
            + "copy /y \"%SEED%\\savegame.json\" \"%PROF%\\savegame.json\" >nul\r\n"
            + "if exist \"%SEED%\\savegame.json.bak\" copy /y \"%SEED%\\savegame.json.bak\" \"%PROF%\\savegame.json.bak\" >nul\r\n"
            + "start \"\" \"%~dp0" + exe + "\" -savedir \"%PROF%\"\r\n", new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(dir, "建筑占地检查R11.5.bat"),
            "@echo off\r\nchcp 65001 >nul\r\ncd /d \"%~dp0\"\r\n"
            + "set \"PROF=%~dp0R11.5试玩存档\\R11.5试玩_建筑占地检查\"\r\n"
            + "if not exist \"%PROF%\" mkdir \"%PROF%\"\r\n"
            + "start \"\" \"%~dp0" + exe + "\" -r115inspect -savedir \"%PROF%\"\r\n", new UTF8Encoding(false));
    }

    static void WriteR116SeedEntry(string dir, string exe, string seedName, string profile, string batName)
    {
        File.WriteAllText(Path.Combine(dir, batName),
            "@echo off\r\nchcp 65001 >nul\r\ncd /d \"%~dp0\"\r\n"
            + "set \"SEED=%~dp0R11.6试玩存档\\" + seedName + "\"\r\n"
            + "set \"PROF=%~dp0R11.6试玩存档\\" + profile + "\"\r\n"
            + "if not exist \"%SEED%\\savegame.json\" (\r\n  echo 缺少存档种子\r\n  pause\r\n  exit /b 1\r\n)\r\n"
            + "if exist \"%PROF%\" rmdir /s /q \"%PROF%\"\r\n"
            + "mkdir \"%PROF%\"\r\n"
            + "copy /y \"%SEED%\\savegame.json\" \"%PROF%\\savegame.json\" >nul\r\n"
            + "if exist \"%SEED%\\savegame.json.bak\" copy /y \"%SEED%\\savegame.json.bak\" \"%PROF%\\savegame.json.bak\" >nul\r\n"
            + "if exist \"%SEED%\\ngplus.unlocked\" copy /y \"%SEED%\\ngplus.unlocked\" \"%PROF%\\ngplus.unlocked\" >nul\r\n"
            + "start \"\" \"%~dp0" + exe + "\" -savedir \"%PROF%\"\r\n", new UTF8Encoding(false));
    }

    static void WriteR116Launchers(string dir, string exe)
    {
        string root = Path.GetDirectoryName(Application.dataPath);
        string profileRoot = Path.Combine(dir, "R11.6试玩存档");
        Directory.CreateDirectory(profileRoot);
        string[,] seeds =
        {
            { "dense", "seed_dense" },
            { "showcase", "seed_showcase" },
        };
        for (int i = 0; i < seeds.GetLength(0); i++)
        {
            string src = Path.Combine(root, "Tools", "r116", "seeds", seeds[i, 0]);
            if (!Directory.Exists(src)) src = Path.Combine(root, "_r116", "seeds", seeds[i, 0]);
            string seed = Path.Combine(profileRoot, seeds[i, 1]);
            if (!Directory.Exists(src)) continue;
            Directory.CreateDirectory(seed);
            foreach (string n in new[] { "savegame.json", "savegame.json.bak", "ngplus.unlocked" })
                if (File.Exists(Path.Combine(src, n))) File.Copy(Path.Combine(src, n), Path.Combine(seed, n), true);
        }
        WriteBat(dir, "启动R11.6正式游戏.bat", exe, "");
        File.WriteAllText(Path.Combine(dir, "试玩R11.6全新存档.bat"),
            "@echo off\r\nchcp 65001 >nul\r\ncd /d \"%~dp0\"\r\n"
            + "set \"PROF=%~dp0R11.6试玩存档\\R11.6试玩_全新存档\"\r\n"
            + "if exist \"%PROF%\" rmdir /s /q \"%PROF%\"\r\n"
            + "mkdir \"%PROF%\"\r\n"
            + "start \"\" \"%~dp0" + exe + "\" -savedir \"%PROF%\"\r\n", new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(dir, "试玩R11.6保留进度.bat"),
            "@echo off\r\nchcp 65001 >nul\r\ncd /d \"%~dp0\"\r\n"
            + "set \"PROF=%~dp0R11.6试玩存档\\R11.6试玩_保留进度\"\r\n"
            + "if not exist \"%PROF%\" mkdir \"%PROF%\"\r\n"
            + "start \"\" \"%~dp0" + exe + "\" -savedir \"%PROF%\"\r\n", new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(dir, "试玩R11.6通关后.bat"),
            "@echo off\r\nchcp 65001 >nul\r\ncd /d \"%~dp0\"\r\n"
            + "set \"PROF=%~dp0R11.6试玩存档\\R11.6试玩_通关后\"\r\n"
            + "if exist \"%PROF%\" rmdir /s /q \"%PROF%\"\r\n"
            + "mkdir \"%PROF%\"\r\n"
            + "type nul > \"%PROF%\\ngplus.unlocked\"\r\n"
            + "start \"\" \"%~dp0" + exe + "\" -savedir \"%PROF%\"\r\n", new UTF8Encoding(false));
        WriteR116SeedEntry(dir, exe, "seed_dense", "R11.6试玩_高密度城镇", "试玩R11.6高密度城镇.bat");
        WriteR116SeedEntry(dir, exe, "seed_showcase", "R11.6试玩_新建筑展示", "试玩R11.6新建筑展示.bat");
        File.WriteAllText(Path.Combine(dir, "建筑占地检查R11.6.bat"),
            "@echo off\r\nchcp 65001 >nul\r\ncd /d \"%~dp0\"\r\n"
            + "set \"PROF=%~dp0R11.6试玩存档\\R11.6试玩_建筑占地检查\"\r\n"
            + "if not exist \"%PROF%\" mkdir \"%PROF%\"\r\n"
            + "start \"\" \"%~dp0" + exe + "\" -r115inspect -savedir \"%PROF%\"\r\n", new UTF8Encoding(false));
    }

    static void WriteR117SeedEntry(string dir, string exe, string seedName, string profile, string batName, string extraArgs = "")
    {
        File.WriteAllText(Path.Combine(dir, batName),
            "@echo off\r\nchcp 65001 >nul\r\ncd /d \"%~dp0\"\r\n"
            + "set \"SEED=%~dp0R11.7试玩存档\\" + seedName + "\"\r\n"
            + "set \"PROF=%~dp0R11.7试玩存档\\" + profile + "\"\r\n"
            + "if not exist \"%SEED%\\savegame.json\" (\r\n  echo 缺少存档种子\r\n  pause\r\n  exit /b 1\r\n)\r\n"
            + "if exist \"%PROF%\" rmdir /s /q \"%PROF%\"\r\n"
            + "mkdir \"%PROF%\"\r\n"
            + "copy /y \"%SEED%\\savegame.json\" \"%PROF%\\savegame.json\" >nul\r\n"
            + "if exist \"%SEED%\\savegame.json.bak\" copy /y \"%SEED%\\savegame.json.bak\" \"%PROF%\\savegame.json.bak\" >nul\r\n"
            + "start \"\" \"%~dp0" + exe + "\" -savedir \"%PROF%\"" + extraArgs + " %*\r\n", new UTF8Encoding(false));
    }

    static void WriteR117Launchers(string dir, string exe)
    {
        string root = Path.GetDirectoryName(Application.dataPath);
        string profileRoot = Path.Combine(dir, "R11.7试玩存档");
        Directory.CreateDirectory(profileRoot);
        string[,] seeds =
        {
            { "organic_day9", "seed_organic_day9" },
            { "residence_c", "seed_highdensity" },
            { "agriculture_c", "seed_agriculture_c" },
        };
        for (int i = 0; i < seeds.GetLength(0); i++)
        {
            string src = Path.Combine(root, "Tools", "r117", "seeds", seeds[i, 0]);
            if (!Directory.Exists(src)) src = Path.Combine(root, "_r117", "seeds", seeds[i, 0]);
            string seed = Path.Combine(profileRoot, seeds[i, 1]);
            if (!Directory.Exists(src)) continue;
            Directory.CreateDirectory(seed);
            foreach (string n in new[] { "savegame.json", "savegame.json.bak", "ngplus.unlocked" })
                if (File.Exists(Path.Combine(src, n))) File.Copy(Path.Combine(src, n), Path.Combine(seed, n), true);
        }
        Directory.CreateDirectory(Path.Combine(profileRoot, "R11.7_正式游戏"));
        File.WriteAllText(Path.Combine(dir, "启动R11.7正式游戏.bat"),
            "@echo off\r\nchcp 65001 >nul\r\ncd /d \"%~dp0\"\r\n"
            + "set \"PROF=%~dp0R11.7试玩存档\\R11.7_正式游戏\"\r\n"
            + "if not exist \"%PROF%\" mkdir \"%PROF%\"\r\n"
            + "start \"\" \"%~dp0" + exe + "\" -savedir \"%PROF%\" %*\r\n", new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(dir, "试玩R11.7全新存档.bat"),
            "@echo off\r\nchcp 65001 >nul\r\ncd /d \"%~dp0\"\r\n"
            + "set \"PROF=%~dp0R11.7试玩存档\\R11.7_全新存档\"\r\n"
            + "if exist \"%PROF%\" rmdir /s /q \"%PROF%\"\r\n"
            + "mkdir \"%PROF%\"\r\n"
            + "start \"\" \"%~dp0" + exe + "\" -savedir \"%PROF%\" %*\r\n", new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(dir, "试玩R11.7保留进度.bat"),
            "@echo off\r\nchcp 65001 >nul\r\ncd /d \"%~dp0\"\r\n"
            + "set \"PROF=%~dp0R11.7试玩存档\\R11.7_保留进度\"\r\n"
            + "set \"SEED=%~dp0R11.7试玩存档\\seed_organic_day9\"\r\n"
            + "if not exist \"%PROF%\" mkdir \"%PROF%\"\r\n"
            + "if not exist \"%PROF%\\savegame.json\" (\r\n"
            + "  if exist \"%SEED%\\savegame.json\" copy /y \"%SEED%\\savegame.json\" \"%PROF%\\savegame.json\" >nul\r\n"
            + ")\r\n"
            + "start \"\" \"%~dp0" + exe + "\" -savedir \"%PROF%\" %*\r\n", new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(dir, "试玩R11.7通关后体验.bat"),
            "@echo off\r\nchcp 65001 >nul\r\ncd /d \"%~dp0\"\r\n"
            + "set \"PROF=%~dp0R11.7试玩存档\\R11.7_通关后体验\"\r\n"
            + "if exist \"%PROF%\" rmdir /s /q \"%PROF%\"\r\n"
            + "mkdir \"%PROF%\"\r\n"
            + "type nul > \"%PROF%\\ngplus.unlocked\"\r\n"
            + "start \"\" \"%~dp0" + exe + "\" -savedir \"%PROF%\" %*\r\n", new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(dir, "建筑检查R11.7.bat"),
            "@echo off\r\nchcp 65001 >nul\r\ncd /d \"%~dp0\"\r\n"
            + "set \"PROF=%~dp0R11.7试玩存档\\R11.7_全建筑检查\"\r\n"
            + "if not exist \"%PROF%\" mkdir \"%PROF%\"\r\n"
            + "start \"\" \"%~dp0" + exe + "\" -r115inspect -savedir \"%PROF%\" %*\r\n", new UTF8Encoding(false));
        WriteR117SeedEntry(dir, exe, "seed_highdensity", "R11.7_高密度城镇操作检查", "试玩R11.7高密度城镇操作检查.bat");
        WriteR117SeedEntry(dir, exe, "seed_organic_day9", "R11.7_第十日性能检查", "试玩R11.7第十日性能检查.bat",
            " -r5scenario r7_battle -r7Town formal_natural_full9_r1162 -r5out \"%~dp0R11.7性能输出\"");
    }

    static void WriteR114Launchers(string dir, string exe)
    {
        string root = Path.GetDirectoryName(Application.dataPath);
        string profileRoot = Path.Combine(dir, "R11.4试玩存档");
        Directory.CreateDirectory(profileRoot);
        string src = Path.Combine(root, "_r114", "seeds", "highdensity");
        string seed = Path.Combine(profileRoot, "seed_highdensity");
        if (Directory.Exists(src))
        {
            Directory.CreateDirectory(seed);
            foreach (string n in new[] { "savegame.json", "savegame.json.bak" })
                if (File.Exists(Path.Combine(src, n))) File.Copy(Path.Combine(src, n), Path.Combine(seed, n), true);
        }
        File.WriteAllText(Path.Combine(dir, "试玩R11.4全新存档.bat"),
            "@echo off\r\nchcp 65001 >nul\r\ncd /d \"%~dp0\"\r\n"
            + "set \"PROF=%~dp0R11.4试玩存档\\R11.4试玩_全新存档\"\r\n"
            + "if exist \"%PROF%\" rmdir /s /q \"%PROF%\"\r\n"
            + "mkdir \"%PROF%\"\r\n"
            + "start \"\" \"%~dp0" + exe + "\" -savedir \"%PROF%\"\r\n", new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(dir, "试玩R11.4保留进度.bat"),
            "@echo off\r\nchcp 65001 >nul\r\ncd /d \"%~dp0\"\r\n"
            + "set \"PROF=%~dp0R11.4试玩存档\\R11.4试玩_保留进度\"\r\n"
            + "if not exist \"%PROF%\" mkdir \"%PROF%\"\r\n"
            + "start \"\" \"%~dp0" + exe + "\" -savedir \"%PROF%\"\r\n", new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(dir, "试玩R11.4高密度城镇.bat"),
            "@echo off\r\nchcp 65001 >nul\r\ncd /d \"%~dp0\"\r\n"
            + "set \"SEED=%~dp0R11.4试玩存档\\seed_highdensity\"\r\n"
            + "set \"PROF=%~dp0R11.4试玩存档\\R11.4试玩_高密度城镇\"\r\n"
            + "if not exist \"%SEED%\\savegame.json\" (\r\n  echo 缺少高密度存档种子\r\n  pause\r\n  exit /b 1\r\n)\r\n"
            + "if exist \"%PROF%\" rmdir /s /q \"%PROF%\"\r\n"
            + "mkdir \"%PROF%\"\r\n"
            + "copy /y \"%SEED%\\savegame.json\" \"%PROF%\\savegame.json\" >nul\r\n"
            + "if exist \"%SEED%\\savegame.json.bak\" copy /y \"%SEED%\\savegame.json.bak\" \"%PROF%\\savegame.json.bak\" >nul\r\n"
            + "start \"\" \"%~dp0" + exe + "\" -savedir \"%PROF%\"\r\n", new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(dir, "建筑检查入口.bat"),
            "@echo off\r\nchcp 65001 >nul\r\ncd /d \"%~dp0\"\r\n"
            + "set \"PROF=%~dp0R11.4试玩存档\\R11.4试玩_建筑检查\"\r\n"
            + "if not exist \"%PROF%\" mkdir \"%PROF%\"\r\n"
            + "start \"\" \"%~dp0" + exe + "\" -r114inspect -savedir \"%PROF%\"\r\n", new UTF8Encoding(false));
    }
}
