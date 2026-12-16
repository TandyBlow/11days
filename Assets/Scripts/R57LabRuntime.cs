// R57LabRuntime.cs
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;

[Serializable]
public class R57Shot
{
    public string name;
    public string layout;
    public float ortho = 4.4f;
    public float camX;
    public float camY;
    public int camCellX = -1;
    public int camCellY = -1;
    public float camFracX;
    public float camFracY;
    public float camOffX;
    public float camOffY;
    public bool grid;
    public bool ui;
    public bool dump;
    public bool perf;
    public string scheme = "C";
    public string endStyle = "round";
    public bool decorOff;
    public float delay = 0.55f;
    public float progress = 0.25f;
}

[Serializable]
public class R57ShotPlan
{
    public string outDir;
    public R57Shot[] shots;
    public bool stopPlayWhenDone = true;
}

/// <summary>R57 道路街景评审运行时：-r57* / SessionState 时注入 R53–R57 资产并执行镜头计划。</summary>
public static class R57LabRuntime
{
    public const string SessionKey = "R57.LabEnabled";
    public const string PlanKey = "R57.ShotPlan";
    private static bool enabled;
    private static bool started;
    private static int injectCount = -1;
    private static string fountainPrefabName = "";

    public static string Arg(string key)
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
            if (string.Equals(args[i], key, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
        return null;
    }

    public static bool HasArg(string key)
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length; i++)
            if (string.Equals(args[i], key, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    public static bool IsEnabled
    {
        get
        {
            if (enabled) return true;
            foreach (string a in Environment.GetCommandLineArgs())
                if (a.StartsWith("-r57", StringComparison.OrdinalIgnoreCase) || a.StartsWith("-r58", StringComparison.OrdinalIgnoreCase)
                    || a.StartsWith("-r59", StringComparison.OrdinalIgnoreCase)
                    || a.StartsWith("-r60", StringComparison.OrdinalIgnoreCase)) { enabled = true; return true; }
#if UNITY_EDITOR
            if (UnityEditor.SessionState.GetBool(SessionKey, false)) enabled = true;
#endif
            return enabled;
        }
    }

    public static int InjectedCount => injectCount;
    public static string FountainPrefabName => fountainPrefabName;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void InjectBuildings()
    {
        if (!IsEnabled || R58LabRuntime.IsEnabled || R60LabRuntime.IsEnabled || R59LabRuntime.IsEnabled) return;
        BuildingDatabase db = Resources.Load<BuildingDatabase>("BuildingDatabase");
        if (db == null) { Debug.LogWarning("[R57] BuildingDatabase missing"); return; }
        int added = 0;
        foreach (BuildingData d in Resources.LoadAll<BuildingData>("R54/Buildings"))
        {
            if (d == null || d.name.StartsWith("r54_tree")) continue;
            if (Add(db, d)) added++;
        }
        foreach (BuildingData d in Resources.LoadAll<BuildingData>("R53/Buildings"))
            if (Add(db, d)) added++;
        foreach (BuildingData d in Resources.LoadAll<BuildingData>("R55/Buildings"))
            if (Add(db, d)) added++;
        foreach (BuildingData d in Resources.LoadAll<BuildingData>("R56/Buildings"))
            if (Add(db, d)) added++;
        foreach (BuildingData d in Resources.LoadAll<BuildingData>("R57/Buildings"))
            if (Add(db, d)) added++;
        injectCount = added;

        GameObject fountainPrefab = Resources.Load<GameObject>("R55/Prefabs/r55_fountain_8x8");
        if (fountainPrefab != null)
        {
            foreach (BuildingData b in db.allBuildings)
            {
                if (b != null && b.name == "Decoration_02")
                {
                    b.prefab = fountainPrefab;
                    fountainPrefabName = fountainPrefab.name;
                    break;
                }
            }
        }
        R56Paving.Enabled = true;
        string sch = Arg("-r57scheme");
        if (!string.IsNullOrEmpty(sch)) R57RoadStyle.Scheme = sch.ToUpperInvariant();
        string end = Arg("-r57end");
        if (!string.IsNullOrEmpty(end)) R57RoadStyle.EndStyle = end.ToLowerInvariant();
        string dec = Arg("-r57decor");
        if (dec == "0" || string.Equals(dec, "off", StringComparison.OrdinalIgnoreCase)) R57RoadStyle.Decor = false;
        Debug.Log("[R57] injected buildings=" + added + " total=" + db.allBuildings.Count + " fountain=" + fountainPrefabName + " | " + R57RoadStyle.DebugInfo());
    }

    private static bool Add(BuildingDatabase db, BuildingData d)
    {
        if (d == null) return false;
        foreach (BuildingData b in db.allBuildings)
            if (b != null && b.name == d.name) return false;
        db.allBuildings.Add(d);
        return true;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void StartIfSampleScene()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
        TryStart();
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        TryStart();
    }

    private static void TryStart()
    {
        if (!IsEnabled || R58LabRuntime.IsEnabled || R60LabRuntime.IsEnabled || R59LabRuntime.IsEnabled || started) return;
        if (SceneManager.GetActiveScene().name != "SampleScene") return;
        started = true;
        var go = new GameObject("[R57LabRunner]");
        UnityEngine.Object.DontDestroyOnLoad(go);
        go.AddComponent<R57Runner>();
        R55TreeOcclusionDirector.EnsureExists();
        R55LabQuiet.Ensure();
    }
}

public class R57Runner : MonoBehaviour
{
    private IEnumerator Start()
    {
        float wait = 0f;
        while ((GameManager.Instance == null || BuildManager.Instance == null || BuildManager.Instance.GetGrid() == null) && wait < 12f)
        {
            wait += Time.unscaledDeltaTime;
            yield return null;
        }
        yield return null;
        yield return new WaitForSecondsRealtime(0.8f);

        string planPath = null;
#if UNITY_EDITOR
        planPath = UnityEditor.SessionState.GetString(R57LabRuntime.PlanKey, "");
#endif
        if (string.IsNullOrEmpty(planPath)) planPath = R57LabRuntime.Arg("-r57plan");
        if (string.IsNullOrEmpty(planPath))
        {
            string activeFile = Path.GetFullPath(Path.Combine(Application.dataPath, "../_simshots/r57/active_plan.txt"));
            if (File.Exists(activeFile))
            {
                string p = File.ReadAllText(activeFile).Trim();
                if (!string.IsNullOrEmpty(p) && File.Exists(p)) planPath = p;
            }
        }
        if (string.IsNullOrEmpty(planPath) || !File.Exists(planPath))
        {
            Debug.Log("[R57] interactive lab mode (no plan). FreeBuild=" + FreeBuildMode.Active);
            gameObject.AddComponent<R57DebugKeys>();
            SetupLiveMode();
            yield break;
        }

        R57ShotPlan plan = JsonUtility.FromJson<R57ShotPlan>(File.ReadAllText(planPath));
        if (plan == null || string.IsNullOrEmpty(plan.outDir))
        {
            Debug.LogError("[R57] invalid plan " + planPath);
            yield break;
        }
        Directory.CreateDirectory(plan.outDir);
        yield return RunPlan(plan);
        WriteDiagnostics(Path.Combine(plan.outDir, "_diag.txt"));
        File.WriteAllText(Path.Combine(plan.outDir, "_done.txt"), DateTime.Now.ToString("o"));
        Debug.Log("[R57] plan complete -> " + plan.outDir);
        if (Application.isEditor)
        {
            if (plan.stopPlayWhenDone)
            {
                yield return new WaitForSecondsRealtime(0.25f);
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#endif
            }
        }
        else
        {
            Application.Quit();
        }
    }

    private static void HideLife()
    {
        foreach (GameObject go in FindObjectsOfType<GameObject>())
        {
            if (go.transform.parent != null) continue;
            string n = go.name;
            if (n.StartsWith("Farmer") || n.StartsWith("Shopper") || n.StartsWith("Villager") ||
                n.StartsWith("Monster") || n.StartsWith("[HealthBar]") || n.StartsWith("EdgeFire"))
                go.SetActive(false);
        }
        string[] roots = { "[CloudShadows]", "[IslandAmbience]" };
        foreach (string n in roots)
        {
            GameObject go = GameObject.Find(n);
            if (go != null) go.SetActive(false);
        }
    }

    public static void SetClock(float progress)
    {
        float p = Mathf.Clamp01(progress);
        DayLighting.ProgressOverride = p;
        DayCycleVisual.ProgressOverride = p;
    }

    private static void SetupLiveMode()
    {
        string layout = R57LabRuntime.Arg("-r57layout");
        if (string.IsNullOrEmpty(layout) || !File.Exists(layout)) return;
        UIManager ui = UIManager.Instance;
        if (ui != null) ui.HideInGameUI();
        DawnFocusCard dawn = FindObjectOfType<DawnFocusCard>();
        if (dawn != null) dawn.gameObject.SetActive(false);
        HideLife();
        R55LabQuiet.Ensure();
        DisableComposition();
        BuildingTooltip.Suppressed = true;
        float clock = 0.25f;
        float.TryParse(R57LabRuntime.Arg("-r57clock"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out clock);
        SetClock(clock);
        Camera cam = Camera.main;
        if (cam != null)
        {
            CameraController cc = cam.GetComponent<CameraController>();
            if (cc != null) cc.enabled = false;
            float ortho = 4.4f;
            float.TryParse(R57LabRuntime.Arg("-r57ortho"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out ortho);
            float cx = 0f, cy = 0f;
            string camArg = R57LabRuntime.Arg("-r57cam");
            if (!string.IsNullOrEmpty(camArg))
            {
                string[] parts = camArg.Split(',');
                float.TryParse(parts[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out cx);
                if (parts.Length > 1) float.TryParse(parts[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out cy);
            }
            cam.orthographic = true;
            cam.orthographicSize = ortho > 0f ? ortho : 4.4f;
            cam.transform.position = new Vector3(cx, cy, -10f);
        }
        BuildManager bm = BuildManager.Instance;
        if (bm != null) Debug.Log("[R57] live layout ok=" + bm.LoadLayoutPreset(layout));
    }

    private static void DisableComposition()
    {
        foreach (Day1Composition dc in FindObjectsOfType<Day1Composition>()) dc.enabled = false;
    }

    private static void PrepareScene()
    {
        R55TreeOcclusionDirector.Suspended = true;
        R55LabQuiet.Ensure();
        DisableComposition();
        GameManager gm = GameManager.Instance;
        if (gm != null) gm.enabled = false;
        UIManager ui = UIManager.Instance;
        if (ui != null) ui.HideInGameUI();
        DawnFocusCard dawn = FindObjectOfType<DawnFocusCard>();
        if (dawn != null) dawn.gameObject.SetActive(false);
        HideLife();
        SetClock(0.25f);
        Camera cam = Camera.main;
        if (cam != null)
        {
            CameraController cc = cam.GetComponent<CameraController>();
            if (cc != null) cc.enabled = false;
        }
        BuildingTooltip.Suppressed = true;
    }

    private static Vector3 CellWorld(GridSystem grid, float gx, float gy)
    {
        int ix = Mathf.FloorToInt(gx);
        int iy = Mathf.FloorToInt(gy);
        float fx = gx - ix;
        float fy = gy - iy;
        Vector3 p = grid.GetWorldPosition(ix, iy);
        Vector3 ax = grid.GetWorldPosition(ix + 1, iy) - p;
        Vector3 ay = grid.GetWorldPosition(ix, iy + 1) - p;
        return p + ax * fx + ay * fy;
    }

    private IEnumerator RunPlan(R57ShotPlan plan)
    {
        PrepareScene();
        yield return new WaitForSecondsRealtime(0.3f);
        BuildManager bm = BuildManager.Instance;
        GridSystem grid = bm != null ? bm.GetGrid() : null;
        Camera cam = Camera.main;
        Debug.Log("[R57] plan start");

        if (plan.shots != null)
        {
            foreach (R57Shot shot in plan.shots)
            {
                if (shot == null || string.IsNullOrEmpty(shot.name)) continue;
                Debug.Log("[R57] begin " + shot.name);
                R57RoadStyle.SetConfig(shot.scheme, shot.endStyle, !shot.decorOff, true);
                yield return new WaitForSecondsRealtime(0.1f);
                if (!string.IsNullOrEmpty(shot.layout) && bm != null && File.Exists(shot.layout))
                {
                    bool ok = bm.LoadLayoutPreset(shot.layout);
                    Debug.Log("[R57] layout " + shot.name + " ok=" + ok);
                }
                SetClock(shot.progress);
                if (cam != null)
                {
                    cam.orthographic = true;
                    cam.orthographicSize = shot.ortho > 0f ? shot.ortho : 4.4f;
                    Vector3 pos = new Vector3(shot.camX, shot.camY, -10f);
                    if (shot.camCellX >= 0 && shot.camCellY >= 0 && grid != null)
                    {
                        Vector3 c = CellWorld(grid, shot.camCellX + shot.camFracX, shot.camCellY + shot.camFracY);
                        pos = new Vector3(c.x + shot.camOffX, c.y + shot.camOffY, -10f);
                    }
                    cam.transform.position = pos;
                }
                SetGridOverlay(false);
                bool wantUi = shot.ui && !Application.isEditor;
                if (wantUi)
                {
                    UIManager ui = UIManager.Instance;
                    if (ui != null) ui.ShowInGameUI();
                }
                yield return new WaitForSecondsRealtime(shot.delay);
                string path = Path.Combine(plan.outDir, shot.name + ".png");
                if (wantUi)
                {
                    yield return R55Capture.CaptureScreen(path);
                    UIManager ui = UIManager.Instance;
                    if (ui != null) ui.HideInGameUI();
                    yield return new WaitForSecondsRealtime(0.1f);
                }
                else
                {
                    yield return new WaitForEndOfFrame();
                    R55Capture.CaptureRaw(cam, path, 1920, 1080);
                }
                Debug.Log("[R57] shot " + shot.name + " -> " + path);
                if (shot.grid)
                {
                    SetGridOverlay(true);
                    yield return new WaitForSecondsRealtime(0.65f);
                    yield return new WaitForEndOfFrame();
                    R55Capture.CaptureRaw(cam, Path.Combine(plan.outDir, shot.name + "_grid.png"), 1920, 1080);
                    SetGridOverlay(false);
                    yield return new WaitForSecondsRealtime(0.15f);
                }
                if (shot.perf) yield return MeasurePerf(plan.outDir, shot.name, cam);
                if (shot.dump) WriteDiagnostics(Path.Combine(plan.outDir, "_diag_" + shot.name + ".txt"));
            }
        }
        R55TreeOcclusionDirector.Suspended = false;
    }

    private static long RecorderLast(ProfilerRecorder r)
    {
        if (r.Valid && r.Count > 0) return r.LastValue;
        return -1;
    }

    private IEnumerator MeasurePerf(string outDir, string name, Camera cam)
    {
        yield return new WaitForSecondsRealtime(0.4f);
        ProfilerRecorder drawCalls = default, setPass = default, tris = default, verts = default, batches = default, texMem = default;
        try
        {
            drawCalls = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            setPass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            tris = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            verts = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Vertices Count");
            batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
            texMem = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Texture Memory");
        }
        catch (Exception) { }
        for (int i = 0; i < 20; i++) yield return new WaitForEndOfFrame();
        const int frames = 120;
        double totalMs = 0;
        double minMs = double.MaxValue, maxMs = 0;
        long lastDraw = -1, lastSet = -1, lastTri = -1, lastVert = -1, lastBatch = -1, lastTex = -1;
        System.Diagnostics.Stopwatch sw = new System.Diagnostics.Stopwatch();
        for (int i = 0; i < frames; i++)
        {
            sw.Restart();
            yield return new WaitForEndOfFrame();
            sw.Stop();
            double ms = sw.Elapsed.TotalMilliseconds;
            totalMs += ms;
            if (ms < minMs) minMs = ms;
            if (ms > maxMs) maxMs = ms;
            lastDraw = RecorderLast(drawCalls); lastSet = RecorderLast(setPass);
            lastTri = RecorderLast(tris); lastVert = RecorderLast(verts);
            lastBatch = RecorderLast(batches); lastTex = RecorderLast(texMem);
        }
        int visibleBuilding = 0, visibleRoad = 0, visibleChild = 0, roadTiles = 0, overlayChildren = 0, decorChildren = 0;
        if (cam != null)
        {
            foreach (SpriteRenderer sr in FindObjectsOfType<SpriteRenderer>())
            {
                if (sr == null || !sr.enabled || !sr.isVisible) continue;
                string n = sr.name;
                if (n.StartsWith("R57Ov")) { overlayChildren++; visibleChild++; continue; }
                if (n.StartsWith("R57St") || n.StartsWith("R57Fl")) { decorChildren++; visibleChild++; continue; }
                BuildingInstance bi = sr.GetComponentInParent<BuildingInstance>();
                BuildingData d = bi != null ? bi.GetBuildingData() : null;
                if (d == null) continue;
                if (d.buildingType == BuildingType.Road) { roadTiles++; visibleRoad++; }
                else visibleBuilding++;
            }
        }
        drawCalls.Dispose(); setPass.Dispose(); tris.Dispose(); verts.Dispose(); batches.Dispose(); texMem.Dispose();
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("shot=" + name);
        sb.AppendLine($"scheme={R57RoadStyle.Scheme} end={R57RoadStyle.EndStyle} decor={R57RoadStyle.Decor}");
        sb.AppendLine($"frames={frames} avgMs={totalMs / frames:0.000} minMs={minMs:0.000} maxMs={maxMs:0.000} fps={1000.0 / Math.Max(0.001, totalMs / frames):0.0}");
        sb.AppendLine($"drawCalls={lastDraw} setPassCalls={lastSet} batches={lastBatch} triangles={lastTri} vertices={lastVert}");
        sb.AppendLine($"recorderTextureMemory={lastTex} textureCurrentTextureMemory={Texture.currentTextureMemory} totalAllocated={Profiler.GetTotalAllocatedMemoryLong()} totalReserved={Profiler.GetTotalReservedMemoryLong()} monoUsed={Profiler.GetMonoUsedSizeLong()}");
        sb.AppendLine($"visibleRoadTiles={visibleRoad} visibleBuildings={visibleBuilding} visibleOverlayChildren={overlayChildren} visibleDecorChildren={decorChildren}");
        BuildManager bm = BuildManager.Instance;
        if (bm != null && bm.buildingParent != null)
        {
            int totalOv = 0, totalDecor = 0;
            foreach (Transform t in bm.buildingParent)
            {
                for (int i = 0; i < t.childCount; i++)
                {
                    Transform c = t.GetChild(i);
                    if (c.name.StartsWith("R57Ov")) totalOv++;
                    else if (c.name.StartsWith("R57St") || c.name.StartsWith("R57Fl")) totalDecor++;
                }
            }
            sb.AppendLine($"totalOverlayChildren={totalOv} totalDecorChildren={totalDecor} roadTiles={CountRoads(bm)}");
        }
        sb.AppendLine($"lastRefreshMs={R57RoadStyle.LastRefreshMs:0.000} lastRefreshTiles={R57RoadStyle.LastRefreshTiles}");
        GridSystem grid = bm != null ? bm.GetGrid() : null;
        if (bm != null && grid != null)
        {
            Vector2Int roadCell = new Vector2Int(-1, -1);
            foreach (BuildingInstance bi in bm.buildingParent.GetComponentsInChildren<BuildingInstance>(true))
            {
                BuildingData d = bi.GetBuildingData();
                if (d == null || d.buildingType != BuildingType.Road) continue;
                grid.GetXY(bi.transform.position, out int rx, out int ry);
                if (rx >= 0 && ry >= 0) { roadCell = new Vector2Int(rx, ry); break; }
            }
            if (roadCell.x >= 0)
            {
                System.Diagnostics.Stopwatch sw2 = System.Diagnostics.Stopwatch.StartNew();
                R57RoadStyle.RefreshAroundRect(grid, roadCell.x, roadCell.y, 1, 1);
                sw2.Stop();
                float incMs = (float)sw2.Elapsed.TotalMilliseconds; int incTiles = R57RoadStyle.LastRefreshTiles;
                System.Diagnostics.Stopwatch sw3 = System.Diagnostics.Stopwatch.StartNew();
                R57RoadStyle.RefreshAllRoads();
                sw3.Stop();
                sb.AppendLine($"editRefresh1x1Ms={incMs:0.000} editRefresh1x1Tiles={incTiles} fullRefreshMs={(float)sw3.Elapsed.TotalMilliseconds:0.000} fullRefreshTiles={R57RoadStyle.LastRefreshTiles} roadCell={roadCell.x},{roadCell.y}");
            }
        }
        File.WriteAllText(Path.Combine(outDir, "_perf_" + name + ".txt"), sb.ToString());
        Debug.Log("[R57] perf " + name + " avg=" + (totalMs / frames).ToString("0.000") + "ms draw=" + lastDraw);
    }

    private static int CountRoads(BuildManager bm)
    {
        int n = 0;
        foreach (BuildingInstance bi in bm.buildingParent.GetComponentsInChildren<BuildingInstance>(true))
        {
            BuildingData d = bi.GetBuildingData();
            if (d != null && d.buildingType == BuildingType.Road) n++;
        }
        return n;
    }

    private static void SetGridOverlay(bool on)
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || TOWN_AUDIT_OVERLAY
        BuildAuditOverlay.ForceVisible(on);
#endif
    }

    public static void WriteDiagnostics(string path)
    {
        var sb = new System.Text.StringBuilder();
        BuildManager bm = BuildManager.Instance;
        GridSystem grid = bm != null ? bm.GetGrid() : null;
        sb.AppendLine("r57Enabled=" + R57LabRuntime.IsEnabled);
        sb.AppendLine("injected=" + R57LabRuntime.InjectedCount + " fountainPrefab=" + R57LabRuntime.FountainPrefabName);
        sb.AppendLine("freeBuild=" + FreeBuildMode.Active);
        if (bm != null)
        {
            sb.AppendLine("inBuild=" + bm.InBuildMode + " inMove=" + bm.IsInMoveMode + " inDemolish=" + bm.IsInDemolishMode + " hasPreview=" + bm.HasPreview);
            sb.AppendLine("placed=" + bm.GetPlacedBuildingsSaveData().Count);
        }
        sb.AppendLine("r57=" + R57RoadStyle.DebugInfo());
        sb.AppendLine("r56Paving=" + R56Paving.DebugInfo());
        sb.AppendLine("roadStyle=" + R54RoadStyle.DebugInfo());
        sb.AppendLine("treeOcclusionDirector=" + (FindObjectOfType<R55TreeOcclusionDirector>() != null) + " suspended=" + R55TreeOcclusionDirector.Suspended);
        sb.AppendLine("plazaActive=" + R55PlazaVisual.ActiveCount + " plazaHidden=" + R55PlazaVisual.Hidden);
        int roads = 0, overlaysOn = 0, overlayChildren = 0, decorChildren = 0, shops = 0, houses = 0, props = 0, fountains = 0, boardwalks = 0;
        var lines = new List<string>();
        foreach (BuildingInstance bi in FindObjectsOfType<BuildingInstance>())
        {
            BuildingData d = bi.GetBuildingData();
            if (d == null) continue;
            SpriteRenderer rsr = bi.GetComponent<SpriteRenderer>();
            if (d.buildingType == BuildingType.Road)
            {
                if (R55Boardwalk.IsBoardwalk(d)) { boardwalks++; continue; }
                roads++;
                int ovOn = 0, ovTot = 0, dec = 0;
                var ovNames = new List<string>();
                for (int i = 0; i < bi.transform.childCount; i++)
                {
                    Transform c = bi.transform.GetChild(i);
                    if (c.name.StartsWith("R57Ov"))
                    {
                        ovTot++;
                        SpriteRenderer osr = c.GetComponent<SpriteRenderer>();
                        if (osr != null && osr.enabled) { ovOn++; ovNames.Add(osr.sprite != null ? osr.sprite.name : "null"); }
                    }
                    else if (c.name.StartsWith("R57St") || c.name.StartsWith("R57Fl")) dec++;
                }
                overlaysOn += ovOn; overlayChildren += ovTot; decorChildren += dec;
                if (grid != null && lines.Count < 60 && roads <= 6)
                {
                    grid.GetXY(bi.transform.position, out int rx, out int ry);
                    lines.Add($"road {rx},{ry} sprite={(rsr != null && rsr.sprite != null ? rsr.sprite.name : "null")} mat={(rsr != null && rsr.sharedMaterial != null ? rsr.sharedMaterial.name : "null")} order={(rsr != null ? rsr.sortingOrder : 0)} ovOn={ovOn}/{ovTot} [{string.Join(",", ovNames)}] decor={dec}");
                }
            }
            else if (d.name.StartsWith("r56_")) shops++;
            else if (d.name.StartsWith("r54_") || d.name.StartsWith("r53_")) houses++;
            else if (d.name.StartsWith("r57_")) props++;
            if (d.name == "Decoration_02") fountains++;
        }
        sb.AppendLine($"roads={roads} boardwalks={boardwalks} shops={shops} houses={houses} r57Props={props} fountains={fountains}");
        sb.AppendLine($"overlayActive={overlaysOn} overlayChildren={overlayChildren} decorChildren={decorChildren}");
        foreach (string l in lines) sb.AppendLine(l);
        string dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        File.WriteAllText(path, sb.ToString());
    }
}

public class R57DebugKeys : MonoBehaviour
{
    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.F7))
        {
            string next = R57RoadStyle.Scheme == "C" ? "B" : R57RoadStyle.Scheme == "B" ? "A" : "C";
            R57RoadStyle.SetConfig(next, R57RoadStyle.EndStyle, R57RoadStyle.Decor, true);
            Debug.Log("[R57] scheme=" + R57RoadStyle.Scheme);
        }
        if (Input.GetKeyDown(KeyCode.F5))
        {
            string next = R57RoadStyle.EndStyle == "round" ? "chamfer" : "round";
            R57RoadStyle.SetConfig(R57RoadStyle.Scheme, next, R57RoadStyle.Decor, true);
            Debug.Log("[R57] endStyle=" + R57RoadStyle.EndStyle);
        }
        if (Input.GetKeyDown(KeyCode.F4))
        {
            R57RoadStyle.SetConfig(R57RoadStyle.Scheme, R57RoadStyle.EndStyle, !R57RoadStyle.Decor, true);
            Debug.Log("[R57] decor=" + R57RoadStyle.Decor);
        }
    }
}
