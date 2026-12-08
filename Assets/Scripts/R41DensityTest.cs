// R41: dense-town performance harness. Enable with -r41density <n> or _simshots/r41_density.txt.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Profiling;

public class R41DensityTest : MonoBehaviour
{
    private static readonly string[] AssetNames = { "Resident_01", "Resident_02", "Commercial_04", "Decoration_04" };
    private int count;
    private bool loaded;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void PrepareLoadedRun()
    {
        if (!File.Exists("_simshots/r41_density_load.txt")) return;
        GameManager.ShouldLoadGame = true;
        string real = Path.Combine(SaveManager.RealRoot, "savegame.json");
        if (!File.Exists(real)) { Debug.LogError("[R41Density] real save missing"); return; }
        string root = Path.GetFullPath("_simshots/r41_dense_save_run");
        if (Directory.Exists(root)) Directory.Delete(root, true);
        Directory.CreateDirectory(root);
        File.Copy(real, Path.Combine(root, "savegame.json"));
        string plus = Path.Combine(SaveManager.RealRoot, "ngplus.unlocked");
        if (File.Exists(plus)) File.Copy(plus, Path.Combine(root, "ngplus.unlocked"));
        SaveManager.BeginIsolation(root, true);
        Debug.Log("[R41Density] dense save copied to isolated root " + root);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += (scene, mode) => { if (scene.name == "SampleScene") StartIfRequested(); };
        StartIfRequested();
    }

    private static void StartIfRequested()
    {
        if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "SampleScene") return;
        if (UnityEngine.Object.FindObjectOfType<R41DensityTest>() != null) return;
        int n = 0;
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
            if (args[i] == "-r41density" && int.TryParse(args[i + 1], out int v)) n = v;
        if (n <= 0 && File.Exists("_simshots/r41_density.txt"))
            int.TryParse(File.ReadAllText("_simshots/r41_density.txt").Trim(), out n);
        if (n <= 0) return;
        bool load = Array.IndexOf(args, "-loadsave") >= 0 || File.Exists("_simshots/r41_density_load.txt");
        Debug.Log("[R41Density] start n=" + n + " loaded=" + load + " args=" + args.Length);
        var go = new GameObject("[R41DensityTest]");
        DontDestroyOnLoad(go);
        var test = go.AddComponent<R41DensityTest>();
        test.count = n;
        test.loaded = load;
    }

    private IEnumerator Start()
    {
        while (BuildManager.Instance == null || BuildManager.Instance.GetGrid() == null) yield return null;
        yield return new WaitForSeconds(1.5f);
        Debug.Log("[R41Density] running n=" + count);

        var roots = new List<Transform>();
        if (!loaded)
        {
            foreach (BuildingInstance b in FindObjectsOfType<BuildingInstance>())
            {
                if (b == null) continue;
                BuildingData d = b.GetBuildingData();
                if (d != null && d.buildingType == BuildingType.Road) continue;
                b.gameObject.SetActive(false);
            }
            R41GroundContact.Invalidate();
            yield return new WaitForSeconds(1.2f);

            var bm = BuildManager.Instance;
            var parent = bm.buildingParent;
            int cols = Mathf.CeilToInt(Mathf.Sqrt(count));
            float sx = 1.10f;
            float sy = 0.62f;
            Vector3 origin = new Vector3(2.9f, 0.6f, 0f);
            for (int i = 0; i < count; i++)
            {
                int col = i % cols;
                int row = i / cols;
                float x = origin.x + (col - (cols - 1) * 0.5f) * sx + (row % 2 == 0 ? 0f : sx * 0.5f);
                float y = origin.y + (row - (Mathf.CeilToInt(count / (float)cols) - 1) * 0.5f) * sy;
                BuildingData data = bm.FindBuildingData(AssetNames[i % AssetNames.Length]);
                if (data == null) continue;
                var go = Instantiate(data.prefab, new Vector3(x, y, 0f), Quaternion.identity, parent);
                var bi = go.GetComponent<BuildingInstance>();
                if (bi != null) bi.Initialize(data);
                roots.Add(go.transform);
            }
            R41GroundContact.Invalidate();
            yield return new WaitForSeconds(3.0f);
        }
        else
        {
            int guard = 0;
            while (FindObjectsOfType<BuildingInstance>().Length < 2 && guard++ < 900) yield return null;
            yield return new WaitForSeconds(3.0f);
            foreach (BuildingInstance b in FindObjectsOfType<BuildingInstance>())
                if (b != null) roots.Add(b.transform);
            count = roots.Count;
            Debug.Log("[R41Density] loaded n=" + count + " route=" + (R41Route.Enabled ? "r41" : "2d"));
            if (roots.Count == 0)
            {
                Debug.LogError("[R41Density] loaded town empty");
                yield break;
            }
            R41GroundContact.Invalidate();
            yield return new WaitForSeconds(1.0f);
        }

        foreach (CameraController cc in FindObjectsOfType<CameraController>()) cc.enabled = false;
        var bounds = new Bounds(roots[0].position, new Vector3(0.8f, 0.8f, 0.2f));
        foreach (Transform t in roots) bounds.Encapsulate(new Bounds(t.position, new Vector3(0.8f, 0.8f, 0.2f)));
        Camera cam = Camera.main;
        float aspect = Mathf.Max(0.1f, cam.aspect);
        float size = Mathf.Max(bounds.extents.y + 0.5f, (bounds.extents.x + 0.5f) / aspect);
        cam.orthographicSize = size;
        cam.transform.position = new Vector3(bounds.center.x, bounds.center.y, -10f);
        UIManager.Instance?.HideInGameUI();
        var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32) { antiAliasing = 2 };
        rt.Create();
        cam.targetTexture = rt;
        yield return new WaitForSeconds(1.5f);

        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = -1;
        var samples = new List<float>();
        for (int i = 0; i < 320; i++)
        {
            // FrameTimingManager needs a capture every frame; a single capture at the end returns nothing
            FrameTimingManager.CaptureFrameTimings();
            yield return null;
            if (i > 40) samples.Add(Time.unscaledDeltaTime * 1000f);
        }
        samples.Sort();
        float avg = 0f;
        foreach (float s in samples) avg += s;
        avg /= Mathf.Max(1, samples.Count);
        float p95 = samples[Mathf.Clamp((int)(samples.Count * 0.95f), 0, samples.Count - 1)];
        float p99 = samples[Mathf.Clamp((int)(samples.Count * 0.99f), 0, samples.Count - 1)];

        yield return null;
        yield return null;
        FrameTimingManager.CaptureFrameTimings();
        var timings = new FrameTiming[1];
        uint got = FrameTimingManager.GetLatestTimings(1, timings);
        double gpuMs = got > 0 ? timings[0].gpuFrameTime : 0.0;
        double cpuMain = got > 0 ? timings[0].cpuMainThreadFrameTime : 0.0;
        double cpuRender = got > 0 ? timings[0].cpuRenderThreadFrameTime : 0.0;
        long vram = 0;
        var vramMethod = typeof(Profiler).GetMethod("GetAllocatedMemoryForGraphicsDriver",
            System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
        if (vramMethod != null) vram = (long)vramMethod.Invoke(null, null);

        long gfx = Profiler.GetTotalAllocatedMemoryLong();
        long total = Profiler.GetTotalAllocatedMemoryLong();
        long mono = Profiler.GetMonoUsedSizeLong();
        int drawCalls = -1, batches = -1, tris = -1, verts = -1;
        string line = $"n={count} avg={avg:F2} p95={p95:F2} p99={p99:F2} min={samples[0]:F2} max={samples[samples.Count - 1]:F2} gpuMs={gpuMs:F2} cpuMainMs={cpuMain:F2} cpuRenderMs={cpuRender:F2} drawCalls={drawCalls} batches={batches} tris={tris} verts={verts} gfxMB={gfx / 1048576} vramMB={vram / 1048576} texMB={Texture.currentTextureMemory / 1048576} totalMB={total / 1048576} monoMB={mono / 1048576} screen={Screen.width}x{Screen.height} frameTimings={got}";
        Debug.Log("[R41Density] " + line);
        Directory.CreateDirectory("_simshots/r41");
        bool sprites = Array.IndexOf(Environment.GetCommandLineArgs(), "-r42sprites") >= 0;
        string tag = (loaded ? "save" : "dense") + "_" + (sprites ? "sprites" : R41Route.Enabled ? "r41" : "2d");
        File.WriteAllText($"_simshots/r41/perf_{tag}_{count}.txt", line);
        RenderTexture.active = rt;
        var shot = new Texture2D(1920, 1080, TextureFormat.RGBA32, false);
        shot.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
        shot.Apply();
        File.WriteAllBytes($"_simshots/r41/perf_{tag}_{count}.png", shot.EncodeToPNG());
        RenderTexture.active = null;
        cam.targetTexture = null;
        rt.Release();
        yield return new WaitForSeconds(1f);
        Application.Quit();
    }
}
