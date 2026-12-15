// PrologueRealCapture.cs
#if !UNITY_EDITOR
using System;
using System.IO;
using UnityEngine;

// 实机验收：监听外部 flag 文件，把最终混音录成 WAV
public static class PrologueRealCaptureBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Boot()
    {
        var args = Environment.GetCommandLineArgs();
        string saveDir = Arg(args, "-wlSaveDir", null);
        if (!string.IsNullOrEmpty(saveDir)) SaveManager.BeginIsolation(saveDir, true);
        string outDir = Arg(args, "-plRealOut", null);
        if (outDir == null || UnityEngine.Object.FindObjectOfType<PrologueRealCapture>() != null) return;
        var go = new GameObject("[PrologueRealCapture]");
        UnityEngine.Object.DontDestroyOnLoad(go);
        go.AddComponent<PrologueRealCapture>().Init(outDir, Arg(args, "-plRealAudioDur", "90"));
    }

    private static string Arg(string[] args, string key, string fallback)
    {
        for (int i = 0; i < args.Length - 1; i++)
            if (string.Equals(args[i], key, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
        return fallback;
    }
}

public class PrologueRealCapture : MonoBehaviour
{
    private string outDir;
    private float duration;
    private bool started;
    private float startAt;

    public void Init(string dir, string dur)
    {
        outDir = dir;
        float.TryParse(dur, out duration);
        if (duration <= 0f) duration = 90f;
    }

    private void Update()
    {
        AudioListener l = FindObjectOfType<AudioListener>();
        if (l != null && l.GetComponent<WaterlineAudioTap>() == null)
            l.gameObject.AddComponent<WaterlineAudioTap>();
        if (!started)
        {
            if (File.Exists(Path.Combine(outDir, "start_audio.flag")))
            {
                started = true;
                startAt = Time.unscaledTime;
                WaterlineAudioTap.Begin();
            }
            return;
        }
        if (Time.unscaledTime - startAt < duration) return;
        WaterlineAudioTap.WriteWav(Path.Combine(outDir, "capture_audio.wav"));
        File.WriteAllText(Path.Combine(outDir, "audio_meta.txt"), WaterlineAudioTap.Summary() + " startAt=" + startAt.ToString("F2"));
        File.WriteAllText(Path.Combine(outDir, "audio_done.flag"), "1");
        enabled = false;
    }
}
#endif
