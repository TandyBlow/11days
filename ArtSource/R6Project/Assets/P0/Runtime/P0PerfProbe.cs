// P0 performance probe: editor Play Mode baseline, no optimization.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Profiling;
#if UNITY_EDITOR
using UnityEditor;
#endif

public class P0PerfProbe : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-p0perf") < 0) return;
        var go = new GameObject("[P0PerfProbe]");
        UnityEngine.Object.DontDestroyOnLoad(go);
        go.AddComponent<P0PerfProbe>();
    }

    IEnumerator Start()
    {
        string outDir = Environment.GetEnvironmentVariable("P0_OUT");
        if (string.IsNullOrEmpty(outDir)) outDir = Path.GetFullPath("P0Captures/perf");
        Directory.CreateDirectory(outDir);
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = -1;

        yield return new WaitForSecondsRealtime(10f);

        var frames = new List<float>();
        var cpus = new List<float>();
        var gpus = new List<float>();
        var drawCalls = new List<int>();
        var triangles = new List<int>();
        long gfxMem = 0;
        var timings = new FrameTiming[1];
        float elapsed = 0f;
        while (elapsed < 60f)
        {
            frames.Add(Time.unscaledDeltaTime * 1000f);
            FrameTimingManager.CaptureFrameTimings();
            uint count = FrameTimingManager.GetLatestTimings(1, timings);
            if (count > 0)
            {
                cpus.Add((float)timings[0].cpuMainThreadFrameTime);
                gpus.Add((float)timings[0].gpuFrameTime);
            }
            gfxMem = Math.Max(gfxMem, Profiler.GetAllocatedMemoryForGraphicsDriver());
#if UNITY_EDITOR
            drawCalls.Add(UnityStats.drawCalls);
            triangles.Add(UnityStats.triangles);
#endif
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        frames.Sort();
        cpus.Sort();
        gpus.Sort();
        float avg = Average(frames);
        float p95 = Percentile(frames, 0.95f);
        var sb = new StringBuilder();
        sb.AppendLine("{");
        sb.AppendLine("  \"mode\": \"editor play mode\",");
        sb.AppendLine("  \"warmup_seconds\": 10,");
        sb.AppendLine("  \"sample_seconds\": 60,");
        sb.AppendLine("  \"vsync\": 0,");
        sb.AppendLine("  \"unity_version\": \"" + Application.unityVersion + "\",");
        sb.AppendLine("  \"screen\": \"" + Screen.width + "x" + Screen.height + "\",");
        sb.AppendLine("  \"quality\": \"" + QualitySettings.names[QualitySettings.GetQualityLevel()] + "\",");
        sb.AppendLine("  \"pipeline\": \"" + (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline != null
            ? UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline.name : "null") + "\",");
        sb.AppendLine("  \"frame_ms_avg\": " + F(avg) + ",");
        sb.AppendLine("  \"frame_ms_p95\": " + F(p95) + ",");
        sb.AppendLine("  \"fps_avg\": " + F(1000f / Mathf.Max(0.001f, avg)) + ",");
        sb.AppendLine("  \"cpu_ms_avg\": " + (cpus.Count > 0 ? F(Average(cpus)) : "null") + ",");
        sb.AppendLine("  \"gpu_ms_avg\": " + (gpus.Count > 0 && Average(gpus) > 0f ? F(Average(gpus)) : "null") + ",");
        sb.AppendLine("  \"gpu_available\": " + (gpus.Count > 0 && Average(gpus) > 0f ? "true" : "false") + ",");
        sb.AppendLine("  \"graphics_mem_mb\": " + F(gfxMem / (1024f * 1024f)) + ",");
        sb.AppendLine("  \"draw_calls_avg\": " + (drawCalls.Count > 0 ? F(Average(drawCalls)) : "null") + ",");
        sb.AppendLine("  \"triangles_avg\": " + (triangles.Count > 0 ? F(Average(triangles)) : "null") + ",");
        sb.AppendLine("  \"hardware\": {");
        sb.AppendLine("    \"os\": \"" + SystemInfo.operatingSystem + "\",");
        sb.AppendLine("    \"cpu\": \"" + SystemInfo.processorType + "\",");
        sb.AppendLine("    \"cpu_cores\": " + SystemInfo.processorCount + ",");
        sb.AppendLine("    \"ram_mb\": " + SystemInfo.systemMemorySize + ",");
        sb.AppendLine("    \"gpu\": \"" + SystemInfo.graphicsDeviceName + "\",");
        sb.AppendLine("    \"vram_total_mb\": " + SystemInfo.graphicsMemorySize + ",");
        sb.AppendLine("    \"driver\": \"" + SystemInfo.graphicsDeviceVersion + "\"");
        sb.AppendLine("  }");
        sb.AppendLine("}");
        File.WriteAllText(Path.Combine(outDir, "perf.json"), sb.ToString());
        Debug.Log("[P0PerfProbe] done -> " + Path.Combine(outDir, "perf.json"));

#if UNITY_EDITOR
        yield return null;
        UnityEditor.EditorApplication.isPlaying = false;
        yield return null;
        UnityEditor.EditorApplication.Exit(0);
#else
        Application.Quit();
#endif
    }

    static float Average(List<float> v)
    {
        if (v.Count == 0) return 0f;
        float s = 0f;
        for (int i = 0; i < v.Count; i++) s += v[i];
        return s / v.Count;
    }

    static float Average(List<int> v)
    {
        if (v.Count == 0) return 0f;
        float s = 0f;
        for (int i = 0; i < v.Count; i++) s += v[i];
        return s / v.Count;
    }

    static float Percentile(List<float> sorted, float p)
    {
        if (sorted.Count == 0) return 0f;
        int i = Mathf.Clamp(Mathf.RoundToInt((sorted.Count - 1) * p), 0, sorted.Count - 1);
        return sorted[i];
    }

    static string F(float v) => v.ToString("F2", CultureInfo.InvariantCulture);
}
