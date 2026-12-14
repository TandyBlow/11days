// BuildAutoPlayLauncher.cs
using System;
using UnityEngine;
using UnityEngine.SceneManagement;

/// 命令行带 -autoplay 时生效：跳过菜单直接开局，并挂上自动试玩器。
public class BuildAutoPlayLauncher : MonoBehaviour
{
    private bool spawned;
    private static string shotPath;
    private static float shotDelay = 3f;
    private static float timeScaleOverride = 1f;
    private static bool openBuildMenu;
    private static bool shotMenu;

    // 场景加载前解析实验参数：NG+ 必须在 GameManager.Awake 之前生效
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void ConfigureFromArgs()
    {
        string[] args = Environment.GetCommandLineArgs();
        if (int.TryParse(ArgStatic(args, "-daylen"), out int dayLength) && dayLength > 0)
            GameManager.DayDurationOverride = dayLength;
        if (int.TryParse(ArgStatic(args, "-seed"), out int seed) && seed != 0)
        {
            AcceptanceAutoPlayer.Seed = seed;
            GameManager.FocusSeed = seed;
        }
        if (int.TryParse(ArgStatic(args, "-maxbuild"), out int maxBuildings) && maxBuildings > 0)
            AcceptanceAutoPlayer.MaxBuildings = maxBuildings;
        if (float.TryParse(ArgStatic(args, "-timescale"), out float scale) && scale > 0f)
            timeScaleOverride = scale;
        if (Array.IndexOf(args, "-freebuild") >= 0) FreeBuildMode.Pending = true;
        string fbLayout = ArgStatic(args, "-fbLayout");
        if (!string.IsNullOrEmpty(fbLayout)) FreeBuildMode.LayoutPathOverride = fbLayout;
        if (Array.IndexOf(args, "-ngplus") >= 0) GameManager.IsNewGamePlusPending = true;
        // 带 -loadsave 时跳过菜单直接读 -savedir 里的存档，便于构建内 720p/1080p 复检
        if (Array.IndexOf(args, "-loadsave") >= 0) GameManager.ShouldLoadGame = true;
        // 带 -buildmenu 时截图前自动打开建造菜单，复检 720p 遮挡
        if (Array.IndexOf(args, "-buildmenu") >= 0) openBuildMenu = true;
        // 带 -shotmenu 时停在主菜单截图，不跳 SampleScene
        if (Array.IndexOf(args, "-shotmenu") >= 0) shotMenu = true;
        if (Array.IndexOf(args, "-ignorekira") >= 0) AcceptanceAutoPlayer.IgnoreKira = true;
        if (Array.IndexOf(args, "-capture") >= 0) AcceptanceAutoPlayer.CaptureFrames = true;
        string strategy = ArgStatic(args, "-autostrategy");
        if (!string.IsNullOrEmpty(strategy) && strategy.StartsWith("ngplus"))
        {
            GameManager.IsNewGamePlusPending = true;
            if (strategy == "ngplus_true") AcceptanceAutoPlayer.BuildMode = "true";
            else if (strategy == "ngplus_heart") AcceptanceAutoPlayer.BuildMode = "heart";
            else AcceptanceAutoPlayer.BuildMode = "normal";
        }
        string mode = ArgStatic(args, "-buildmode");
        if (!string.IsNullOrEmpty(mode)) AcceptanceAutoPlayer.BuildMode = mode;
        string towerPlan = ArgStatic(args, "-towerplan");
        if (!string.IsNullOrEmpty(towerPlan)) AcceptanceAutoPlayer.TowerPlan = towerPlan;
        string fixedPlan = ArgStatic(args, "-fixedplan");
        if (!string.IsNullOrEmpty(fixedPlan)) AcceptanceAutoPlayer.FixedPlan = fixedPlan;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        string[] args = Environment.GetCommandLineArgs();
        // 自动试玩/截图一律隔离；-savedir 可指定独立目录（判定与 SaveIsolationBootstrap 同源）
        bool testMode = SaveIsolationBootstrap.IsTestInvocation(args);
        string saveDir = ArgStatic(args, "-savedir");
        if (testMode)
        {
            SaveManager.RequireIsolation();
            if (!string.IsNullOrEmpty(saveDir))
            {
                if (!SaveManager.BeginIsolation(saveDir, true))
                {
                    Debug.LogError("[BuildAutoPlay] -savedir 隔离失败，终止。");
                    Application.Quit(1);
                    return;
                }
            }
            else if (!SaveManager.IsIsolated)
            {
                string root = System.IO.Path.Combine(Application.temporaryCachePath, "SaveIsolation",
                    "build_" + Guid.NewGuid().ToString("N").Substring(0, 8));
                if (!SaveManager.BeginIsolation(root, true))
                {
                    Debug.LogError("[BuildAutoPlay] 隔离失败，终止。");
                    Application.Quit(1);
                    return;
                }
            }
            Debug.Log($"[BuildAutoPlay] 存档隔离：{SaveManager.GetSaveFilePath()}");
        }

        // 自由建造直接进 SampleScene，不经主菜单/序章
        if (FreeBuildMode.Wanted && string.IsNullOrEmpty(ArgStatic(args, "-shot")) &&
            SceneManager.GetActiveScene().name != "SampleScene" && !shotMenu)
        {
            SceneManager.LoadScene("SampleScene");
            return;
        }

        // -shot <png> -shotdelay <s>：截图后自动退出，用于 720p/1080p 检查
        string shot = ArgStatic(args, "-shot");
        if (!string.IsNullOrEmpty(shot))
        {
            shotPath = shot;
            float.TryParse(ArgStatic(args, "-shotdelay") ?? "3", out shotDelay);
            var shotGo = new GameObject("[Shot]");
            DontDestroyOnLoad(shotGo);
            shotGo.AddComponent<BuildAutoPlayLauncher>();
            return;
        }

        // density harness needs SampleScene without the autoplayer
        if (Array.IndexOf(args, "-r41density") >= 0)
        {
            if (SceneManager.GetActiveScene().name != "SampleScene") SceneManager.LoadScene("SampleScene");
            return;
        }
        if (Array.IndexOf(args, "-autoplay") < 0) return;
        var go = new GameObject("[BuildAutoPlay]");
        DontDestroyOnLoad(go);
        go.AddComponent<BuildAutoPlayLauncher>();
    }

    private void Start()
    {
        if (!string.IsNullOrEmpty(shotPath))
        {
            if (!shotMenu) SceneManager.LoadScene("SampleScene");
            StartCoroutine(ShotRoutine());
            if (!shotMenu && openBuildMenu) StartCoroutine(OpenMenuRoutine());
            return;
        }
        SceneManager.sceneLoaded += OnSceneLoaded;
        if (SceneManager.GetActiveScene().name == "SampleScene") Spawn();
        else SceneManager.LoadScene("SampleScene");
    }

    private System.Collections.IEnumerator OpenMenuRoutine()
    {
        for (int i = 0; i < 600 && UIManager.Instance == null; i++) yield return null;
        yield return new WaitForSecondsRealtime(1.5f);
        if (UIManager.Instance != null) UIManager.Instance.onBuildButtonClicked();
    }

    private System.Collections.IEnumerator ShotRoutine()
    {
        yield return new WaitForSecondsRealtime(shotDelay);
        ScreenCapture.CaptureScreenshot(shotPath);
        yield return new WaitForSecondsRealtime(1.5f);
        Application.Quit();
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == "SampleScene") Spawn();
    }

    private void Spawn()
    {
        if (spawned || FindObjectOfType<AcceptanceAutoPlayer>() != null) return;
        spawned = true;
        AcceptanceAutoPlayer.Strategy = Arg("-autostrategy") ?? "defense";
        AcceptanceAutoPlayer.RunTag = Arg("-autorun") ?? "_build";
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-capture") < 0)
            AcceptanceAutoPlayer.CaptureFrames = false;
        Time.timeScale = timeScaleOverride;
        gameObject.AddComponent<AcceptanceAutoPlayer>();
        Debug.Log($"[BuildAutoPlay] strategy={AcceptanceAutoPlayer.Strategy} run={AcceptanceAutoPlayer.RunTag}");
    }

    private static string Arg(string key)
    {
        return ArgStatic(Environment.GetCommandLineArgs(), key);
    }

    private static string ArgStatic(string[] args, string key)
    {
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == key) return args[i + 1];
        return null;
    }
}
