// BuildAutoPlayLauncher.cs
using System;
using UnityEngine;
using UnityEngine.SceneManagement;

/// 命令行带 -autoplay 时生效：跳过菜单直接开局，并挂上自动试玩器。
public class BuildAutoPlayLauncher : MonoBehaviour
{
    private bool spawned;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        string[] args = Environment.GetCommandLineArgs();
        // 验收时可把存档重定向到临时目录，避免碰玩家真实进度
        string saveDir = ArgStatic(args, "-savedir");
        if (!string.IsNullOrEmpty(saveDir)) SaveManager.DirectoryOverride = saveDir;
        if (Array.IndexOf(args, "-autoplay") < 0) return;
        var go = new GameObject("[BuildAutoPlay]");
        DontDestroyOnLoad(go);
        go.AddComponent<BuildAutoPlayLauncher>();
    }

    private void Start()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
        if (SceneManager.GetActiveScene().name == "SampleScene") Spawn();
        else SceneManager.LoadScene("SampleScene");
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
