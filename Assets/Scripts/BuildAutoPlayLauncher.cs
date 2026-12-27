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
    private static bool hideUi;
    private static float shotOrthoSize;
    private static string shotListPath;
    private static int rtWidth;
    private static int rtHeight;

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
        if (float.TryParse(ArgStatic(args, "-camortho"), out float ortho) && ortho > 0f)
            shotOrthoSize = ortho;
        shotListPath = ArgStatic(args, "-shotlist");
        int.TryParse(ArgStatic(args, "-rtwidth"), out rtWidth);
        int.TryParse(ArgStatic(args, "-rtheight"), out rtHeight);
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
        if (Array.IndexOf(args, "-hideui") >= 0) hideUi = true;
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
        if (FreeBuildMode.Wanted && string.IsNullOrEmpty(ArgStatic(args, "-shot")) && string.IsNullOrEmpty(shotListPath) &&
            SceneManager.GetActiveScene().name != "SampleScene" && !shotMenu)
        {
            SceneManager.LoadScene("SampleScene");
            return;
        }

        // R12.1.2 quick-fixture launchers (win/lose/opening demo) start directly in SampleScene.
        if (Day10R7.R7Day10Mode.UseR7 && !Day10R7.R7Day10Mode.HasArg("-r1212inspect")
            && string.IsNullOrEmpty(ArgStatic(args, "-r5scenario")) && !string.IsNullOrEmpty(Day10R7.R7Day10Mode.FixtureName)
            && !shotMenu && SceneManager.GetActiveScene().name != "SampleScene")
        {
            SceneManager.LoadScene("SampleScene");
            return;
        }

        // -shot <png> -shotdelay <s>：截图后自动退出，用于 720p/1080p 检查
        string shot = ArgStatic(args, "-shot");
        if (!string.IsNullOrEmpty(shot) || !string.IsNullOrEmpty(shotListPath))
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
        if (!string.IsNullOrEmpty(shotPath) || !string.IsNullOrEmpty(shotListPath))
        {
            if (!shotMenu) SceneManager.LoadScene("SampleScene");
            if (!string.IsNullOrEmpty(shotListPath)) StartCoroutine(BatchShotRoutine());
            else StartCoroutine(ShotRoutine());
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

    private static void ApplyHideUi()
    {
        if (!hideUi) return;
        foreach (Canvas c in FindObjectsOfType<Canvas>(true))
            if (c != null) c.gameObject.SetActive(false);
    }

    private System.Collections.IEnumerator ShotRoutine()
    {
        BuildingTooltip.Suppressed = true;
        if (shotOrthoSize > 0f)
        {
            yield return new WaitForSecondsRealtime(0.8f);
            if (Camera.main != null) Camera.main.orthographicSize = shotOrthoSize;
        }
        yield return new WaitForSecondsRealtime(shotDelay);
        ApplyHideUi();
        yield return null;
        if (rtWidth >= 640 && rtHeight >= 360) yield return CaptureHighRes(shotPath);
        else ScreenCapture.CaptureScreenshot(shotPath);
        yield return new WaitForSecondsRealtime(1.5f);
        Application.Quit();
    }

    private System.Collections.IEnumerator CaptureHighRes(string path)
    {
        Camera cam = Camera.main;
        UIManager ui = UIManager.Instance;
        Canvas canvas = ui != null ? ui.MainCanvas : null;
        if (cam == null || canvas == null) yield break;
        RenderTexture rt = new RenderTexture(rtWidth, rtHeight, 24, RenderTextureFormat.ARGB32);
        rt.antiAliasing = 1;
        RenderMode oldMode = canvas.renderMode;
        Camera oldCam = canvas.worldCamera;
        float oldPlane = canvas.planeDistance;
        RenderTexture oldTarget = cam.targetTexture;
        cam.targetTexture = rt;
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = cam;
        canvas.planeDistance = 1f;
        Canvas.ForceUpdateCanvases();
        yield return null;
        yield return new WaitForEndOfFrame();
        RenderTexture.active = rt;
        Texture2D tex = new Texture2D(rtWidth, rtHeight, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, rtWidth, rtHeight), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
        cam.targetTexture = oldTarget;
        canvas.renderMode = oldMode;
        canvas.worldCamera = oldCam;
        canvas.planeDistance = oldPlane;
        Canvas.ForceUpdateCanvases();
        Destroy(tex);
        rt.Release();
        Destroy(rt);
        yield return null;
    }

    private static void SetGridOverlay(bool on)
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || TOWN_AUDIT_OVERLAY
        BuildAuditOverlay.ForceVisible(on);
#endif
    }

    private System.Collections.IEnumerator BatchShotRoutine()
    {
        float wait = 0f;
        while ((GameManager.Existing == null || FindObjectOfType<BuildManager>() == null) && wait < 10f)
        {
            wait += Time.unscaledDeltaTime;
            yield return null;
        }
        yield return null;
        yield return new WaitForSecondsRealtime(0.8f);
        CameraController cc = FindObjectOfType<CameraController>();
        if (cc != null) cc.enabled = false;
        BuildingTooltip.Suppressed = true;
        ApplyHideUi();
        string[] lines = System.IO.File.ReadAllLines(shotListPath);
        foreach (string raw in lines)
        {
            string line = raw.Trim();
            if (line.Length == 0 || line.StartsWith("#")) continue;
            string[] parts = line.Split('|');
            if (parts.Length < 2) continue;
            if (parts[0] != "-" && BuildManager.Instance != null)
                BuildManager.Instance.LoadLayoutPreset(parts[0]);
            float ortho = parts.Length > 2 && float.TryParse(parts[2], out float o) ? o : 0f;
            float camX = parts.Length > 3 && float.TryParse(parts[3], out float cx) ? cx : 0.55f;
            float camY = parts.Length > 4 && float.TryParse(parts[4], out float cy) ? cy : 0.35f;
            Camera cam = Camera.main;
            if (cam != null)
            {
                cam.orthographicSize = ortho > 0f ? ortho : 4.4f;
                cam.transform.position = new Vector3(camX, camY, -10f);
            }
            SetGridOverlay(false);
            yield return new WaitForSecondsRealtime(0.45f);
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(parts[1] + ".png");
            yield return new WaitForSecondsRealtime(0.35f);
            SetGridOverlay(true);
            yield return new WaitForSecondsRealtime(0.35f);
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(parts[1] + "_grid.png");
            yield return new WaitForSecondsRealtime(0.35f);
        }
        SetGridOverlay(false);
        BuildingTooltip.Suppressed = false;
        yield return new WaitForSecondsRealtime(0.8f);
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
