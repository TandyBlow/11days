// R59LabRuntime.cs
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;

[Serializable]
public class R59Shot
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
    public bool maskDump;
    public bool perf;
    public string scheme = "C";
    public string endStyle = "round";
    public bool decorOff;
    public string stallPad = "";
    public bool pickTest;
    public bool saveRoundtrip;
    public float delay = 0.55f;
    public float progress = 0.25f;
    public int width;
    public int height;
}

[Serializable]
public class R59ShotPlan
{
    public string outDir;
    public R59Shot[] shots;
    public bool stopPlayWhenDone = true;
}

/// <summary>R59 住宅扩充评审运行时：-r59* 时注入 R53–R60 与 R59 资产并执行镜头计划/实时输入模式。</summary>
public static class R59LabRuntime
{
    public const string SessionKey = "R59.LabEnabled";
    public const string PlanKey = "R59.ShotPlan";
    public const string PineCompatId = "r55_tree_pine_2x2";
    private static bool enabled;
    private static bool started;
    private static int injectCount = -1;
    private static string fountainPrefabName = "";
    private static readonly List<string> injectedNames = new List<string>();
    public static bool StallNoPad;
    public static bool DefaultStallNoPad = true;

    public static string Arg(string key)
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
            if (string.Equals(args[i], key, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
        return null;
    }

    public static bool IsEnabled
    {
        get
        {
            if (enabled) return true;
            foreach (string a in Environment.GetCommandLineArgs())
                if (a.StartsWith("-r59", StringComparison.OrdinalIgnoreCase)) { enabled = true; return true; }
#if UNITY_EDITOR
            if (UnityEditor.SessionState.GetBool(SessionKey, false)) enabled = true;
#endif
            return enabled;
        }
    }

    public static int InjectedCount => injectCount;
    public static string FountainPrefabName => fountainPrefabName;
    public static IReadOnlyList<string> InjectedNames => injectedNames;

    public static bool ParseNoPad(string v)
    {
        if (string.IsNullOrEmpty(v)) return false;
        v = v.Trim().ToLowerInvariant();
        return v == "np" || v == "nopad" || v == "0" || v == "off" || v == "b";
    }

    public static void SetStallNoPad(bool on)
    {
        StallNoPad = on;
        foreach (R56Storefront s in UnityEngine.Object.FindObjectsOfType<R56Storefront>(true))
            if (s != null && s.R60Mode && s.R60Stall) s.RefreshSprite();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void AutoInjectBuildings()
    {
        if (IsEnabled) InjectBuildings();
    }

    public static void InjectBuildings()
    {
        BuildingDatabase db = Resources.Load<BuildingDatabase>("BuildingDatabase");
        if (db == null) { Debug.LogWarning("[R59] BuildingDatabase missing"); return; }
        int added = 0;
        foreach (BuildingData d in Resources.LoadAll<BuildingData>("R54/Buildings"))
        {
            if (d == null || d.name.StartsWith("r54_tree")) continue;
            if (Add(db, d)) added++;
        }
        foreach (BuildingData d in Resources.LoadAll<BuildingData>("R53/Buildings"))
            if (Add(db, d)) added++;
        foreach (BuildingData d in Resources.LoadAll<BuildingData>("R55/Buildings"))
        {
            if (d == null || d.name == PineCompatId) continue;
            if (Add(db, d)) added++;
        }
        foreach (BuildingData d in Resources.LoadAll<BuildingData>("R56/Buildings"))
            if (Add(db, d)) added++;
        foreach (BuildingData d in Resources.LoadAll<BuildingData>("R57/Buildings"))
            if (Add(db, d)) added++;
        foreach (BuildingData d in Resources.LoadAll<BuildingData>("R58/Buildings"))
            if (Add(db, d)) added++;
        foreach (BuildingData d in Resources.LoadAll<BuildingData>("R60/Buildings"))
            if (Add(db, d)) added++;
        foreach (BuildingData d in Resources.LoadAll<BuildingData>("R59/Buildings"))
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
        string sch = Arg("-r59scheme") ?? Arg("-r60scheme") ?? Arg("-r57scheme");
        if (!string.IsNullOrEmpty(sch)) R57RoadStyle.Scheme = sch.ToUpperInvariant();
        string end = Arg("-r59end") ?? Arg("-r60end") ?? Arg("-r57end");
        if (!string.IsNullOrEmpty(end)) R57RoadStyle.EndStyle = end.ToLowerInvariant();
        string dec = Arg("-r59decor") ?? Arg("-r60decor") ?? Arg("-r57decor");
        if (dec == "0" || string.Equals(dec, "off", StringComparison.OrdinalIgnoreCase)) R57RoadStyle.Decor = false;
        string sp = Arg("-r59stallpad");
        DefaultStallNoPad = string.IsNullOrEmpty(sp) ? true : ParseNoPad(sp);
        StallNoPad = DefaultStallNoPad;
        Debug.Log("[R59] injected buildings=" + added + " total=" + db.allBuildings.Count + " fountain=" + fountainPrefabName
                  + " stallNoPad=" + StallNoPad + " | " + R57RoadStyle.DebugInfo());
    }

    private static bool Add(BuildingDatabase db, BuildingData d)
    {
        if (d == null) return false;
        foreach (BuildingData b in db.allBuildings)
            if (b != null && b.name == d.name) return false;
        db.allBuildings.Add(d);
        injectedNames.Add(d.name);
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
        if (!IsEnabled || started) return;
        if (SceneManager.GetActiveScene().name != "SampleScene") return;
        started = true;
        var go = new GameObject("[R59LabRunner]");
        UnityEngine.Object.DontDestroyOnLoad(go);
        go.AddComponent<R59Runner>();
        R55TreeOcclusionDirector.EnsureExists();
        R55LabQuiet.Ensure();
    }
}

public class R59Runner : MonoBehaviour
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
        planPath = UnityEditor.SessionState.GetString(R59LabRuntime.PlanKey, "");
#endif
        if (string.IsNullOrEmpty(planPath)) planPath = R59LabRuntime.Arg("-r59plan");
        if (string.IsNullOrEmpty(planPath) || !File.Exists(planPath))
        {
            Debug.Log("[R59] interactive mode (no plan). FreeBuild=" + FreeBuildMode.Active);
            gameObject.AddComponent<R59DebugKeys>();
            SetupLiveMode();
            yield break;
        }

        R59ShotPlan plan = JsonUtility.FromJson<R59ShotPlan>(File.ReadAllText(planPath));
        if (plan == null || string.IsNullOrEmpty(plan.outDir))
        {
            Debug.LogError("[R59] invalid plan " + planPath);
            yield break;
        }
        Directory.CreateDirectory(plan.outDir);
        yield return RunPlan(plan);
        WriteDiagnostics(Path.Combine(plan.outDir, "_diag.txt"));
        File.WriteAllText(Path.Combine(plan.outDir, "_done.txt"), DateTime.Now.ToString("o"));
        Debug.Log("[R59] plan complete -> " + plan.outDir);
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

    private static void DisableComposition()
    {
        foreach (Day1Composition dc in FindObjectsOfType<Day1Composition>()) dc.enabled = false;
    }

    private static void SetupLiveMode()
    {
        string layout = R59LabRuntime.Arg("-r59layout");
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
        float.TryParse(R59LabRuntime.Arg("-r59clock"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out clock);
        SetClock(clock);
        Camera cam = Camera.main;
        if (cam != null)
        {
            CameraController cc = cam.GetComponent<CameraController>();
            if (cc != null) cc.enabled = false;
            float ortho = 4.4f;
            float.TryParse(R59LabRuntime.Arg("-r59ortho"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out ortho);
            float cx = 0f, cy = 0f;
            string camArg = R59LabRuntime.Arg("-r59cam");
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
        if (bm != null) Debug.Log("[R59] live layout ok=" + bm.LoadLayoutPreset(layout));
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

    private IEnumerator RunPlan(R59ShotPlan plan)
    {
        PrepareScene();
        yield return new WaitForSecondsRealtime(0.3f);
        BuildManager bm = BuildManager.Instance;
        GridSystem grid = bm != null ? bm.GetGrid() : null;
        Camera cam = Camera.main;
        Debug.Log("[R59] plan start");
        if (plan.shots != null)
        {
            foreach (R59Shot shot in plan.shots)
            {
                if (shot == null || string.IsNullOrEmpty(shot.name)) continue;
                Debug.Log("[R59] begin " + shot.name);
                R57RoadStyle.SetConfig(shot.scheme, shot.endStyle, !shot.decorOff, true);
                R59LabRuntime.SetStallNoPad(string.IsNullOrEmpty(shot.stallPad)
                    ? R59LabRuntime.DefaultStallNoPad : R59LabRuntime.ParseNoPad(shot.stallPad));
                yield return new WaitForSecondsRealtime(0.1f);
                if (!string.IsNullOrEmpty(shot.layout) && bm != null && File.Exists(shot.layout))
                {
                    bool ok = bm.LoadLayoutPreset(shot.layout);
                    Debug.Log("[R59] layout " + shot.name + " ok=" + ok);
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
                    R55Capture.CaptureRaw(cam, path, shot.width > 0 ? shot.width : 1920, shot.height > 0 ? shot.height : 1080);
                }
                Debug.Log("[R59] shot " + shot.name + " -> " + path);
                if (shot.grid)
                {
                    SetGridOverlay(true);
                    yield return new WaitForSecondsRealtime(0.65f);
                    yield return new WaitForEndOfFrame();
                    R55Capture.CaptureRaw(cam, Path.Combine(plan.outDir, shot.name + "_grid.png"), shot.width > 0 ? shot.width : 1920, shot.height > 0 ? shot.height : 1080);
                    SetGridOverlay(false);
                    yield return new WaitForSecondsRealtime(0.15f);
                }
                if (shot.perf) yield return MeasurePerf(plan.outDir, shot.name, cam);
                if (shot.saveRoundtrip && bm != null)
                {
                    List<BuildingSaveData> before = bm.GetPlacedBuildingsSaveData();
                    bm.SaveLayoutNow();
                    yield return new WaitForSecondsRealtime(0.25f);
                    bm.LoadSavedLayout();
                    yield return new WaitForSecondsRealtime(0.5f);
                    List<BuildingSaveData> after = bm.GetPlacedBuildingsSaveData();
                    WriteRoundtrip(plan.outDir, shot.name, before, after);
                }
                if (shot.maskDump) WriteMask(Path.Combine(plan.outDir, "_mask_r59.txt"));
                if (shot.pickTest) WritePickReport(plan.outDir, shot.name, cam);
                if (shot.dump) WriteDiagnostics(Path.Combine(plan.outDir, "_diag_" + shot.name + ".txt"));
            }
        }
        R55TreeOcclusionDirector.Suspended = false;
    }

    private static void SetGridOverlay(bool on)
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || TOWN_AUDIT_OVERLAY
        BuildAuditOverlay.ForceVisible(on);
#endif
    }

    public static void WriteMask(string path)
    {
        BuildManager bm = BuildManager.Instance;
        GridSystem grid = bm != null ? bm.GetGrid() : null;
        if (grid == null) return;
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("# R59 grid buildable mask; row = y, char = x");
        int n = 0;
        for (int y = 0; y < grid.height; y++)
        {
            for (int x = 0; x < grid.width; x++)
            {
                bool ok = grid.GetGridObject(x, y) != null && grid.GetGridObject(x, y).isBuildable;
                sb.Append(ok ? '1' : '0');
                if (ok) n++;
            }
            sb.AppendLine();
        }
        sb.AppendLine("buildable=" + n + " zoningLoaded=" + R58Zoning.Loaded + " verts=" + R58Zoning.VertexCount + " exceptions=" + R58Zoning.ExceptionCount);
        File.WriteAllText(path, sb.ToString());
    }

    private static string Row(BuildingSaveData d)
    {
        return $"{d.buildingName},{d.gridX},{d.gridY},{d.rotation},{d.currentState},{d.timer},{d.stockCounter},{d.cropType},{d.constructionStage}";
    }

    private static void WriteRoundtrip(string outDir, string shotName, List<BuildingSaveData> before, List<BuildingSaveData> after)
    {
        var lines = new List<string>();
        int n = Mathf.Max(before.Count, after.Count);
        int diff = 0;
        for (int i = 0; i < n; i++)
        {
            string a = i < before.Count ? Row(before[i]) : "<missing>";
            string b = i < after.Count ? Row(after[i]) : "<missing>";
            if (a != b) { diff++; if (lines.Count < 40) lines.Add($"DIFF[{i}] before={a} after={b}"); }
        }
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"shot={shotName} before={before.Count} after={after.Count} diffs={diff} equal={diff == 0 && before.Count == after.Count}");
        int r59 = 0, r60 = 0, r56 = 0;
        foreach (BuildingSaveData d in after)
        {
            if (d.buildingName.StartsWith("r59_")) r59++;
            else if (d.buildingName.StartsWith("r60_")) r60++;
            else if (d.buildingName.StartsWith("r56_")) r56++;
        }
        sb.AppendLine($"after r59={r59} r60={r60} r56={r56}");
        foreach (string l in lines) sb.AppendLine(l);
        File.WriteAllText(Path.Combine(outDir, "_roundtrip_" + shotName + ".txt"), sb.ToString());
    }

    private static void WritePickReport(string outDir, string shotName, Camera cam)
    {
        BuildManager bm = BuildManager.Instance;
        GridSystem grid = bm != null ? bm.GetGrid() : null;
        if (bm == null || cam == null) return;
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"shot={shotName} screen={Screen.width}x{Screen.height} stallNoPad={R59LabRuntime.StallNoPad}");
        int totOpaque = 0, totTopSelf = 0, totPickSelf = 0, totOpaqueCovered = 0, totTransCovered = 0, totTransFalseHit = 0;
        int totBottomOpaque = 0, totBottomTopSelf = 0;
        const int N = 13;
        foreach (BuildingInstance bi in FindObjectsOfType<BuildingInstance>())
        {
            BuildingData d = bi.GetBuildingData();
            if (d == null || !(d.name.StartsWith("r59_") || d.name.StartsWith("r60_"))) continue;
            SpriteRenderer sr = bi.GetComponent<SpriteRenderer>();
            BoxCollider box = bi.GetComponent<BoxCollider>();
            if (sr == null || sr.sprite == null || box == null) continue;
            Bounds sprB = sr.bounds;
            Bounds bb = box.bounds;
            int opaque = 0, topSelf = 0, pickSelf = 0, solidSelf = 0, occluded = 0;
            int opaqueCovered = 0, transCovered = 0, transFalseHit = 0;
            int bottomOpaque = 0, bottomTopSelf = 0, bottomHitOther = 0;
            float bottomCut = sprB.min.y + sprB.size.y * 0.30f;
            for (int iy = 0; iy < N; iy++)
            {
                float wy = Mathf.Lerp(sprB.min.y, sprB.max.y, (iy + 0.5f) / N);
                for (int ix = 0; ix < N; ix++)
                {
                    float wx = Mathf.Lerp(sprB.min.x, sprB.max.x, (ix + 0.5f) / N);
                    Vector3 wp = new Vector3(wx, wy, 0f);
                    Vector3 sp3 = cam.WorldToScreenPoint(wp);
                    if (sp3.x < 0f || sp3.y < 1f || sp3.x >= Screen.width || sp3.y >= Screen.height) continue;
                    Vector2 screen = new Vector2(Mathf.Round(sp3.x), Mathf.Round(sp3.y));
                    if (!GroundPicker.TryScreenToGround(cam, screen, out Vector3 gp)) continue;
                    bool inBox = bb.Contains(gp);
                    bool alphaHit = BuildManager.SpriteAlphaHit(sr, gp);
                    bm.PickPointerTargets(screen, out BuildingInstance top, out BuildingInstance solid);
                    if (alphaHit)
                    {
                        opaque++;
                        if (inBox) opaqueCovered++;
                        if (top == bi) { topSelf++; if (solid != bi) solidSelf++; }
                        else if (top != null) occluded++;
                        if (bm.PickBuildingAtScreen(screen) == bi) pickSelf++;
                        if (gp.y <= bottomCut && inBox)
                        {
                            bottomOpaque++;
                            if (top == bi) bottomTopSelf++;
                            else if (top != null) bottomHitOther++;
                        }
                    }
                    else if (inBox)
                    {
                        transCovered++;
                        if (top == bi || solid == bi) transFalseHit++;
                    }
                }
            }
            int gx = -1, gy = -1;
            if (grid != null) grid.GetXY(bi.transform.position, out gx, out gy);
            totOpaque += opaque; totTopSelf += topSelf; totPickSelf += pickSelf; totOpaqueCovered += opaqueCovered;
            totTransCovered += transCovered; totTransFalseHit += transFalseHit;
            totBottomOpaque += bottomOpaque; totBottomTopSelf += bottomTopSelf;
            sb.AppendLine($"P {d.name} ({gx},{gy}) rot={(bi.GetComponent<R56Storefront>() != null ? bi.GetComponent<R56Storefront>().State : -1)} sprite={sr.sprite.name} opaque={opaque} topSelf={topSelf} pickSelf={pickSelf} solidSelf={solidSelf} occludedByOther={occluded} opaqueOutsideCollider={opaque - opaqueCovered} transparentInsideCollider={transCovered} transparentFalseHit={transFalseHit} bottomOpaque={bottomOpaque} bottomTopSelf={bottomTopSelf} bottomOther={bottomHitOther}");
        }
        sb.AppendLine($"TOTAL opaque={totOpaque} topSelf={totTopSelf} pickSelf={totPickSelf} opaqueOutsideCollider={totOpaque - totOpaqueCovered} transparentInsideCollider={totTransCovered} transparentFalseHit={totTransFalseHit} bottomOpaque={totBottomOpaque} bottomTopSelf={totBottomTopSelf}");
        File.WriteAllText(Path.Combine(outDir, "_pick_" + shotName + ".txt"), sb.ToString());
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
        int visibleBuilding = 0, visibleRoad = 0, visibleR60 = 0, visibleR59 = 0, visibleStall = 0, totalR60 = 0, totalR59 = 0, visibleR56 = 0;
        if (cam != null)
        {
            foreach (SpriteRenderer sr in FindObjectsOfType<SpriteRenderer>())
            {
                if (sr == null || !sr.enabled || !sr.isVisible) continue;
                BuildingInstance bi = sr.GetComponentInParent<BuildingInstance>();
                BuildingData d = bi != null ? bi.GetBuildingData() : null;
                if (d == null) continue;
                if (d.buildingType == BuildingType.Road) { visibleRoad++; continue; }
                visibleBuilding++;
                if (d.name.StartsWith("r60_"))
                {
                    visibleR60++;
                    if (d.buildingType == BuildingType.Decoration) visibleStall++;
                }
                else if (d.name.StartsWith("r59_")) visibleR59++;
                else if (d.name.StartsWith("r56_")) visibleR56++;
            }
        }
        BuildManager bm = BuildManager.Instance;
        if (bm != null)
        {
            foreach (BuildingInstance bi in FindObjectsOfType<BuildingInstance>())
            {
                BuildingData d = bi != null ? bi.GetBuildingData() : null;
                if (d == null) continue;
                if (d.name.StartsWith("r60_")) totalR60++;
                else if (d.name.StartsWith("r59_")) totalR59++;
            }
        }
        long r59SpritesBytes = 0;
        foreach (Sprite sp in Resources.LoadAll<Sprite>("R59/Sprites"))
            if (sp != null && sp.texture != null) r59SpritesBytes += (long)sp.texture.width * sp.texture.height * 4L;
        drawCalls.Dispose(); setPass.Dispose(); tris.Dispose(); verts.Dispose(); batches.Dispose(); texMem.Dispose();
        float viewH = cam != null ? cam.orthographicSize * 2f : 0f;
        float aspect = Screen.height > 0 ? Screen.width / (float)Screen.height : 0f;
        float viewW = viewH * aspect;
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("shot=" + name);
        sb.AppendLine($"device=Windows PC player (not a real mobile device) input=real OS mouse via SetCursorPos/PostMessage");
        sb.AppendLine($"screen={Screen.width}x{Screen.height} aspect={aspect:0.000} ortho={cam?.orthographicSize ?? 0f} viewWorldW={viewW:0.00} viewWorldH={viewH:0.00} viewCellsW={viewW / 0.2828f:0.0} viewCellsH={viewH / 0.1414f:0.0}");
        sb.AppendLine($"scheme={R57RoadStyle.Scheme} end={R57RoadStyle.EndStyle} decor={R57RoadStyle.Decor} stallNoPad={R59LabRuntime.StallNoPad}");
        sb.AppendLine($"frames={frames} avgMs={totalMs / frames:0.000} minMs={minMs:0.000} maxMs={maxMs:0.000} fps={1000.0 / Math.Max(0.001, totalMs / frames):0.0}");
        sb.AppendLine($"drawCalls={lastDraw} setPassCalls={lastSet} batches={lastBatch} triangles={lastTri} vertices={lastVert}");
        sb.AppendLine($"recorderTextureMemory={lastTex} textureCurrentTextureMemory={Texture.currentTextureMemory} totalAllocated={Profiler.GetTotalAllocatedMemoryLong()} totalReserved={Profiler.GetTotalReservedMemoryLong()} monoUsed={Profiler.GetMonoUsedSizeLong()}");
        sb.AppendLine($"visibleRoadTiles={visibleRoad} visibleBuildings={visibleBuilding} visibleR60={visibleR60} visibleR59={visibleR59} visibleR56={visibleR56} visibleStalls={visibleStall} totalR60={totalR60} totalR59={totalR59}");
        sb.AppendLine($"r59SpriteTextureBytes={r59SpritesBytes} r59SpriteCount={Resources.LoadAll<Sprite>("R59/Sprites").Length}");
        sb.AppendLine($"lastRefreshMs={R57RoadStyle.LastRefreshMs:0.000} lastRefreshTiles={R57RoadStyle.LastRefreshTiles}");
        File.WriteAllText(Path.Combine(outDir, "_perf_" + name + ".txt"), sb.ToString());
        Debug.Log("[R59] perf " + name + " avg=" + (totalMs / frames).ToString("0.000") + "ms draw=" + lastDraw);
    }

    public static void WriteDiagnostics(string path)
    {
        var sb = new System.Text.StringBuilder();
        BuildManager bm = BuildManager.Instance;
        GridSystem grid = bm != null ? bm.GetGrid() : null;
        sb.AppendLine("r59Enabled=" + R59LabRuntime.IsEnabled + " r60Enabled=" + R60LabRuntime.IsEnabled + " r57Enabled=" + R57LabRuntime.IsEnabled + " r58Enabled=" + R58LabRuntime.IsEnabled + " r56Enabled=" + R56LabRuntime.IsEnabled);
        sb.AppendLine("injected=" + R59LabRuntime.InjectedCount + " fountainPrefab=" + R59LabRuntime.FountainPrefabName + " stallNoPad=" + R59LabRuntime.StallNoPad);
        sb.AppendLine("zoning loaded=" + R58Zoning.Loaded + " verts=" + R58Zoning.VertexCount + " exceptions=" + R58Zoning.ExceptionCount + " pineCompatInjected=" + ListContains(R58LabRuntime.PineCompatId));
        sb.AppendLine("freeBuild=" + FreeBuildMode.Active);
        if (bm != null)
        {
            sb.AppendLine("inBuild=" + bm.InBuildMode + " inMove=" + bm.IsInMoveMode + " inDemolish=" + bm.IsInDemolishMode + " hasPreview=" + bm.HasPreview);
            sb.AppendLine("placed=" + bm.GetPlacedBuildingsSaveData().Count + " r58LastRejected=" + bm.R58LastRejected);
        }
        if (grid != null)
        {
            int buildable = 0;
            for (int x = 0; x < grid.width; x++)
                for (int y = 0; y < grid.height; y++)
                    if (grid.GetGridObject(x, y) != null && grid.GetGridObject(x, y).isBuildable) buildable++;
            sb.AppendLine("buildableCells=" + buildable + "/" + (grid.width * grid.height));
        }
        sb.AppendLine("r57=" + R57RoadStyle.DebugInfo());
        int roads = 0, r60Shops = 0, r60Stalls = 0, r56Shops = 0, r59Houses = 0, houses = 0, props = 0, fountains = 0, r58Trees = 0;
        var placedLines = new List<string>();
        var r60Lines = new List<string>();
        var r59Lines = new List<string>();
        foreach (BuildingInstance bi in FindObjectsOfType<BuildingInstance>())
        {
            BuildingData d = bi.GetBuildingData();
            if (d == null) continue;
            if (d.buildingType == BuildingType.Road) { if (!R55Boardwalk.IsBoardwalk(d)) roads++; }
            else if (d.name.StartsWith("r60_"))
            {
                if (d.buildingType == BuildingType.Decoration) r60Stalls++; else r60Shops++;
            }
            else if (d.name.StartsWith("r59_")) r59Houses++;
            else if (d.name.StartsWith("r56_")) r56Shops++;
            else if (d.name.StartsWith("r54_") || d.name.StartsWith("r53_")) houses++;
            else if (d.name.StartsWith("r57_") || d.name.StartsWith("r55_")) props++;
            else if (d.name.StartsWith("r58_tree")) r58Trees++;
            if (d.name == "Decoration_02") fountains++;
            if (d.name.StartsWith("r59_") && grid != null)
            {
                grid.GetXY(bi.transform.position, out int gx, out int gy);
                SpriteRenderer sr = bi.GetComponent<SpriteRenderer>();
                BoxCollider box = bi.GetComponent<BoxCollider>();
                R56Storefront st = bi.GetComponent<R56Storefront>();
                Transform bubble = bi.transform.Find("InteractionBubble");
                Vector2Int fp = R56Storefront.FootprintOfInstance(bi, d);
                r59Lines.Add($"R59 {d.name} ({gx},{gy}) base={d.width}x{d.height} fp={fp.x}x{fp.y} type={d.buildingType} state={(st != null ? st.State : -1)} sprite={(sr != null && sr.sprite != null ? sr.sprite.name : "null")} order={(sr != null ? sr.sortingOrder : 0)} col={(box != null ? $"{box.center.x:0.00},{box.center.y:0.00},{box.size.x:0.00}x{box.size.y:0.00}" : "null")} bubbleY={(bubble != null ? bubble.localPosition.y.ToString("0.00") : "null")} bubbleOn={(bubble != null && bubble.gameObject.activeSelf)}");
            }
            if (d.name.StartsWith("r60_") && grid != null)
            {
                grid.GetXY(bi.transform.position, out int gx, out int gy);
                SpriteRenderer sr = bi.GetComponent<SpriteRenderer>();
                BoxCollider box = bi.GetComponent<BoxCollider>();
                R56Storefront st = bi.GetComponent<R56Storefront>();
                Transform bubble = bi.transform.Find("InteractionBubble");
                r60Lines.Add($"R60 {d.name} ({gx},{gy}) {d.width}x{d.height} type={d.buildingType} rot={(st != null ? st.State : -1)} sprite={(sr != null && sr.sprite != null ? sr.sprite.name : "null")} order={(sr != null ? sr.sortingOrder : 0)} col={(box != null ? $"{box.center.x:0.00},{box.center.y:0.00},{box.size.x:0.00}x{box.size.y:0.00}" : "null")} bubbleY={(bubble != null ? bubble.localPosition.y.ToString("0.00") : "null")} bubbleOn={(bubble != null && bubble.gameObject.activeSelf)}");
            }
        }
        sb.AppendLine($"roads={roads} r60Shops={r60Shops} r60Stalls={r60Stalls} r56Shops={r56Shops} r59Houses={r59Houses} houses={houses} props={props} r58Trees={r58Trees} fountains={fountains}");
        sb.AppendLine("# placed list");
        if (bm != null)
            foreach (BuildingSaveData s in bm.GetPlacedBuildingsSaveData())
                sb.AppendLine($"B {s.buildingName} {s.gridX} {s.gridY} rot={s.rotation}");
        sb.AppendLine("# r59 detail");
        foreach (string l in r59Lines) sb.AppendLine(l);
        sb.AppendLine("# r60 detail");
        foreach (string l in r60Lines) sb.AppendLine(l);
        string dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        File.WriteAllText(path, sb.ToString());
    }

    private static bool ListContains(string name)
    {
        foreach (string s in R59LabRuntime.InjectedNames) if (s == name) return true;
        return false;
    }
}

public class R59DebugKeys : MonoBehaviour
{
    private void Start()
    {
        string camArg = R59LabRuntime.Arg("-r59cam");
        if (string.IsNullOrEmpty(camArg)) return;
        Camera cam = Camera.main;
        if (cam == null) return;
        CameraController cc = cam.GetComponent<CameraController>();
        if (cc != null) cc.enabled = false;
        float ortho = 4.4f;
        float.TryParse(R59LabRuntime.Arg("-r59ortho"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out ortho);
        string[] parts = camArg.Split(',');
        float cx = 0f, cy = 0f;
        float.TryParse(parts[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out cx);
        if (parts.Length > 1) float.TryParse(parts[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out cy);
        cam.orthographic = true;
        cam.orthographicSize = ortho > 0f ? ortho : 4.4f;
        cam.transform.position = new Vector3(cx, cy, -10f);
        Debug.Log("[R59] camera override " + cx + "," + cy + " ortho=" + cam.orthographicSize);
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.F3))
        {
            R59LabRuntime.SetStallNoPad(!R59LabRuntime.StallNoPad);
            Debug.Log("[R59] stallNoPad=" + R59LabRuntime.StallNoPad);
        }
        if (Input.GetKeyDown(KeyCode.F7))
        {
            string next = R57RoadStyle.Scheme == "C" ? "B" : R57RoadStyle.Scheme == "B" ? "A" : "C";
            R57RoadStyle.SetConfig(next, R57RoadStyle.EndStyle, R57RoadStyle.Decor, true);
            Debug.Log("[R59] scheme=" + R57RoadStyle.Scheme);
        }
        if (Input.GetKeyDown(KeyCode.F5))
        {
            string next = R57RoadStyle.EndStyle == "round" ? "chamfer" : "round";
            R57RoadStyle.SetConfig(R57RoadStyle.Scheme, next, R57RoadStyle.Decor, true);
            Debug.Log("[R59] endStyle=" + R57RoadStyle.EndStyle);
        }
        if (Input.GetKeyDown(KeyCode.F4))
        {
            R57RoadStyle.SetConfig(R57RoadStyle.Scheme, R57RoadStyle.EndStyle, !R57RoadStyle.Decor, true);
            Debug.Log("[R59] decor=" + R57RoadStyle.Decor);
        }
    }
}
