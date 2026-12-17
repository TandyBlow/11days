// BuildTool.cs
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>一键构建 Windows 独立版，输出到 Builds/Windows/第十一日.exe。</summary>
public static class BuildTool
{
    private const string OutputDir = "Builds/Windows";
    private const string ExeName = "第十一日.exe";
    private const string ReportPath = "Library/BuildTool-last.txt";
    private static double pendingAt = -1;
    private static System.Action pendingBuild;

    /// 通过编辑器 update 延迟到脚本执行栈之外再构建，
    /// 避免在热重载/代码片段调用栈里直接 BuildPipeline 触发编译器状态异常。
    public static void ScheduleBuild() => Schedule(BuildWindows);

    public static void ScheduleBuildR31() => Schedule(BuildWindowsR31);

    public static void ScheduleBuildR32() => Schedule(BuildWindowsR32);

    public static void ScheduleBuildR34() => Schedule(BuildWindowsR34);

    public static void ScheduleBuildR39() => Schedule(BuildWindowsR39);

    public static void ScheduleBuildR41() => Schedule(BuildWindowsR41);

    public static void ScheduleBuildR42() => Schedule(BuildWindowsR42);

    public static void ScheduleBuildR43() => Schedule(BuildWindowsR43);

    public static void ScheduleBuildArtReview() => Schedule(BuildWindowsArtReview);

    private static void Schedule(System.Action build)
    {
        pendingBuild = build;
        pendingAt = UnityEditor.EditorApplication.timeSinceStartup + 1.5;
        UnityEditor.EditorApplication.update -= Tick;
        UnityEditor.EditorApplication.update += Tick;
        Debug.Log("[Build] 已排队，稍后开始");
    }

    private static void Tick()
    {
        if (pendingAt < 0 || UnityEditor.EditorApplication.timeSinceStartup < pendingAt) return;
        pendingAt = -1;
        UnityEditor.EditorApplication.update -= Tick;
        System.Action build = pendingBuild;
        pendingBuild = null;
        build?.Invoke();
    }

    [MenuItem("游戏工具 (Game Tools)/构建 Windows 版")]
    public static void BuildWindows() => BuildWindowsTo(OutputDir);

    // 阶段性评审用：独立目录，不覆盖 Round 30 对照构建
    public static void BuildWindowsR31() => BuildWindowsTo("Builds/Windows_R31");

    // Round 32 验收构建：验证乘法夜景 shader 打包与四栋重绘
    public static void BuildWindowsR32() => BuildWindowsTo("Builds/Windows_R32");

    // Round 34 验收构建：当前分支（路灯/商铺状态/地面降温/结局清理）
    public static void BuildWindowsR34() => BuildWindowsTo("Builds/Windows_R34");

    // Round 39 验收构建：候选素材安装后的独立目录，不覆盖历史构建
    public static void BuildWindowsR39() => BuildWindowsTo("Builds/Windows_R39");

    // Round 41 候选构建：四栋 3D 视觉 + 地面/光照/接地
    public static void BuildWindowsR41() => BuildWindowsTo("Builds/Windows_R41");

    // Round 42 交付构建：原画 2D + 原岛面 + 柔化烘焙阴影
    public static void BuildWindowsR42() => BuildWindowsTo("Builds/Windows_R42");

    // Round 43 候选构建：-r43c1 / -r43c3 预览四栋水彩候选，默认资产不变
    public static void BuildWindowsR43() => BuildWindowsTo("Builds/Windows_R43");

    // Round 44 美术评审：Development 构建才编译 F10 面板，场景额外带建筑陈列
    [MenuItem("游戏工具 (Game Tools)/构建美术评审 Windows 版")]
    public static void BuildWindowsArtReview() => BuildWindowsTo("Builds/Windows_ArtReview", true, true);

    // 发行校验：非 Development 构建应不含评审面板，用来核对类型确实被裁掉
    [MenuItem("游戏工具 (Game Tools)/构建发行校验版（不含评审面板）")]
    public static void BuildWindowsReleaseCheck() => BuildWindowsTo("Builds/Windows_R44_ReleaseCheck", false, false);

    public static void ScheduleBuildReleaseCheck() => Schedule(BuildWindowsReleaseCheck);

    // 自由建造独立构建：启动参数 -freebuild，附带一键 bat
    [MenuItem("游戏工具 (Game Tools)/构建自由建造 Windows 版")]
    public static void BuildWindowsFreeBuild() => BuildWindowsTo("Builds/Windows_FreeBuild", false, false, new[] { "TOWN_AUDIT_OVERLAY" });

    public static void ScheduleBuildFreeBuild() => Schedule(BuildWindowsFreeBuild);

    // Round 53 实验住宅构建：-freebuild -r53 启动，存档自动隔离
    public static void BuildWindowsR53() => BuildWindowsTo("Builds/Windows_R53", false, false);

    public static void ScheduleBuildR53() => Schedule(BuildWindowsR53);

    // Round 54 街区构建：-freebuild -r54 启动，存档自动隔离
    public static void BuildWindowsR54() => BuildWindowsTo("Builds/Windows_R54", false, false);

    public static void ScheduleBuildR54() => Schedule(BuildWindowsR54);

    // Round 55 广场与喷泉构建：-freebuild -r55 启动，存档自动隔离
    public static void BuildWindowsR55() => BuildWindowsTo("Builds/Windows_R55", false, false);

    public static void ScheduleBuildR55() => Schedule(BuildWindowsR55);

    // Round 56 商业街构建：-freebuild -r56 启动，存档自动隔离，带 F6 网格审计叠加
    public static void BuildWindowsR56() => BuildWindowsTo("Builds/Windows_R56", false, false, new[] { "TOWN_AUDIT_OVERLAY" });

    public static void ScheduleBuildR56() => Schedule(BuildWindowsR56);

    // Round 57 道路街景构建：-freebuild -r57 启动，存档自动隔离，带 F6 网格审计叠加
    public static void BuildWindowsR57() => BuildWindowsTo("Builds/Windows_R57", false, false, new[] { "TOWN_AUDIT_OVERLAY" });

    public static void ScheduleBuildR57() => Schedule(BuildWindowsR57);

    // Round 58 分区与树木构建：-freebuild -r58 启动，存档自动隔离，带 F6 网格审计叠加
    public static void BuildWindowsR58() => BuildWindowsTo("Builds/Windows_R58", false, false, new[] { "TOWN_AUDIT_OVERLAY" });

    public static void ScheduleBuildR58() => Schedule(BuildWindowsR58);

    // Round 60 商铺与露天集市构建：-freebuild -r60 启动，存档自动隔离，带 F6 网格审计叠加
    public static void BuildWindowsR60() => BuildWindowsTo("Builds/Windows_R60", false, false, new[] { "TOWN_AUDIT_OVERLAY" });

    public static void ScheduleBuildR60() => Schedule(BuildWindowsR60);

    // Round 59 住宅扩充构建：-freebuild -r59 启动，存档自动隔离，带 F6 网格审计叠加
    public static void BuildWindowsR59() => BuildWindowsTo("Builds/Windows_R59", false, false, new[] { "TOWN_AUDIT_OVERLAY" });

    public static void ScheduleBuildR59() => Schedule(BuildWindowsR59);

    // Round 61 装饰扩充构建：-freebuild -r61 启动，存档自动隔离，带 F6 网格审计叠加
    public static void BuildWindowsR61() => BuildWindowsTo("Builds/Windows_R61", false, false, new[] { "TOWN_AUDIT_OVERLAY" });

    public static void ScheduleBuildR61() => Schedule(BuildWindowsR61);

    private static void BuildWindowsTo(string outputDir, bool development = false, bool includeGallery = false, string[] extraDefines = null)
    {
        System.IO.File.WriteAllText(ReportPath, "started " + System.DateTime.Now + "\n");
        // 清掉试玩注入残留，避免把 R54 资产烘进正式资源
        BuildingDatabase db = AssetDatabase.LoadAssetAtPath<BuildingDatabase>("Assets/Resources/BuildingDatabase.asset");
        if (db != null && db.allBuildings.Exists(b => b != null && (b.name.StartsWith("r54") || b.name.StartsWith("r53") || b.name.StartsWith("r55") || b.name.StartsWith("r56") || b.name.StartsWith("r57") || b.name.StartsWith("r58") || b.name.StartsWith("r59") || b.name.StartsWith("r60") || b.name.StartsWith("r61"))))
        {
            Resources.UnloadAsset(db);
            AssetDatabase.ImportAsset("Assets/Resources/BuildingDatabase.asset", ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
        }
        var scenes = new System.Collections.Generic.List<string>();
        foreach (var scene in EditorBuildSettings.scenes)
        {
            if (scene.enabled) scenes.Add(scene.path);
        }
        if (scenes.Count == 0)
        {
            Debug.LogError("[Build] Build Settings 里没有启用的场景");
            return;
        }
        if (includeGallery && File.Exists(ArtReviewSetup.GalleryScenePath) &&
            !scenes.Contains(ArtReviewSetup.GalleryScenePath))
            scenes.Add(ArtReviewSetup.GalleryScenePath);

        Directory.CreateDirectory(outputDir);
        var options = new BuildPlayerOptions
        {
            scenes = scenes.ToArray(),
            locationPathName = Path.Combine(outputDir, ExeName),
            target = BuildTarget.StandaloneWindows64,
            options = development ? BuildOptions.Development : BuildOptions.None,
            extraScriptingDefines = extraDefines,
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        BuildSummary summary = report.summary;
        string line = $"结果：{summary.result}，大小 {summary.totalSize / (1024 * 1024)} MB，耗时 {summary.totalTime}";
        Debug.Log("[Build] " + line);
        System.IO.File.AppendAllText(ReportPath, line + "\n");
        if (summary.result != BuildResult.Succeeded)
        {
            Debug.LogError("[Build] 构建失败：" + summary.result);
        }
        if (includeGallery && summary.result == BuildResult.Succeeded)
        {
            File.WriteAllText(Path.Combine(outputDir, "启动美术评审.bat"),
                "@echo off\r\nchcp 65001 >nul\r\nstart \"\" \"%~dp0" + ExeName + "\" -r44review\r\n");
        }
        if (outputDir.Replace('\\', '/').EndsWith("Windows_FreeBuild") && summary.result == BuildResult.Succeeded)
        {
            File.WriteAllText(Path.Combine(outputDir, "启动自由建造.bat"),
                "@echo off\r\nchcp 65001 >nul\r\nstart \"\" \"%~dp0" + ExeName + "\" -freebuild\r\n");
        }
        if (outputDir.Replace('\\', '/').EndsWith("Windows_R53") && summary.result == BuildResult.Succeeded)
        {
            File.WriteAllText(Path.Combine(outputDir, "启动R53实验住宅.bat"),
                "@echo off\r\nchcp 65001 >nul\r\nstart \"\" \"%~dp0" + ExeName + "\" -freebuild -r53\r\n");
        }
        if (outputDir.Replace('\\', '/').EndsWith("Windows_R54") && summary.result == BuildResult.Succeeded)
        {
            File.WriteAllText(Path.Combine(outputDir, "启动R54街区.bat"),
                "@echo off\r\nchcp 65001 >nul\r\nstart \"\" \"%~dp0" + ExeName + "\" -freebuild -r54\r\n");
        }
        if (outputDir.Replace('\\', '/').EndsWith("Windows_R55") && summary.result == BuildResult.Succeeded)
        {
            File.WriteAllText(Path.Combine(outputDir, "启动R55广场.bat"),
                "@echo off\r\nchcp 65001 >nul\r\nstart \"\" \"%~dp0" + ExeName + "\" -freebuild -r55\r\n");
        }
        if (outputDir.Replace('\\', '/').EndsWith("Windows_R56") && summary.result == BuildResult.Succeeded)
        {
            File.WriteAllText(Path.Combine(outputDir, "启动R56商业街.bat"),
                "@echo off\r\nchcp 65001 >nul\r\nstart \"\" \"%~dp0" + ExeName + "\" -freebuild -r56\r\n");
        }
        if (outputDir.Replace('\\', '/').EndsWith("Windows_R57") && summary.result == BuildResult.Succeeded)
        {
            File.WriteAllText(Path.Combine(outputDir, "启动R57道路街景.bat"),
                "@echo off\r\nchcp 65001 >nul\r\nstart \"\" \"%~dp0" + ExeName + "\" -freebuild -r57\r\n");
        }
        if (outputDir.Replace('\\', '/').EndsWith("Windows_R58") && summary.result == BuildResult.Succeeded)
        {
            File.WriteAllText(Path.Combine(outputDir, "启动R58岛屿与树木.bat"),
                "@echo off\r\nchcp 65001 >nul\r\nstart \"\" \"%~dp0" + ExeName + "\" -freebuild -r58\r\n");
        }
        if (outputDir.Replace('\\', '/').EndsWith("Windows_R60") && summary.result == BuildResult.Succeeded)
        {
            File.WriteAllText(Path.Combine(outputDir, "启动R60商铺与集市.bat"),
                "@echo off\r\nchcp 65001 >nul\r\nstart \"\" \"%~dp0" + ExeName + "\" -freebuild -r60\r\n");
        }
        if (outputDir.Replace('\\', '/').EndsWith("Windows_R59") && summary.result == BuildResult.Succeeded)
        {
            File.WriteAllText(Path.Combine(outputDir, "启动R59住宅扩充.bat"),
                "@echo off\r\nchcp 65001 >nul\r\nstart \"\" \"%~dp0" + ExeName + "\" -freebuild -r59\r\n");
        }
        WritePackedAssets(report);
    }

    private static void WritePackedAssets(BuildReport report)
    {
        var totals = new System.Collections.Generic.Dictionary<string, ulong>();
        foreach (var bundle in report.packedAssets)
        {
            foreach (var content in bundle.contents)
            {
                string path = content.sourceAssetPath;
                if (string.IsNullOrEmpty(path)) path = content.type.ToString();
                totals.TryGetValue(path, out ulong sum);
                totals[path] = sum + content.packedSize;
            }
        }
        var ordered = new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<string, ulong>>(totals);
        ordered.Sort((a, b) => b.Value.CompareTo(a.Value));
        var lines = new System.Text.StringBuilder();
        lines.AppendLine("packed assets, largest first (bytes)");
        for (int i = 0; i < ordered.Count && i < 80; i++)
        {
            lines.AppendLine($"{ordered[i].Value}\t{ordered[i].Key}");
        }
        System.IO.File.WriteAllText("Library/BuildTool-assets.txt", lines.ToString());
    }
}
