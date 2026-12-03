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

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        string[] args = Environment.GetCommandLineArgs();
        // 验收时可把存档重定向到临时目录，避免碰玩家真实进度
        string saveDir = ArgStatic(args, "-savedir");
        if (!string.IsNullOrEmpty(saveDir)) SaveManager.DirectoryOverride = saveDir;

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

        if (Array.IndexOf(args, "-autoplay") < 0) return;
        var go = new GameObject("[BuildAutoPlay]");
        DontDestroyOnLoad(go);
        go.AddComponent<BuildAutoPlayLauncher>();
    }

    private void Start()
    {
        if (!string.IsNullOrEmpty(shotPath))
        {
            SceneManager.LoadScene("SampleScene");
            StartCoroutine(ShotRoutine());
            return;
        }
        SceneManager.sceneLoaded += OnSceneLoaded;
        if (SceneManager.GetActiveScene().name == "SampleScene") Spawn();
        else SceneManager.LoadScene("SampleScene");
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
        AcceptanceAutoPlayer.CaptureFrames = false;
        Time.timeScale = 1f;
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
