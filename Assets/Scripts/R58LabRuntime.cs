// R58LabRuntime.cs
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

[Serializable]
public class R58Shot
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
    public string scheme = "C";
    public string endStyle = "round";
    public bool decorOff;
    public float delay = 0.55f;
    public float progress = 0.25f;
}

[Serializable]
public class R58ShotPlan
{
    public string outDir;
    public R58Shot[] shots;
    public bool stopPlayWhenDone = true;
}

/// <summary>R58 建造边界与八种树木评审运行时：-r58* 时注入 R53–R58 资产并执行镜头计划。</summary>
public static class R58LabRuntime
{
    public const string SessionKey = "R58.LabEnabled";
    public const string PlanKey = "R58.ShotPlan";
    public const string PineCompatId = "r55_tree_pine_2x2";
    public const string PineCompatReplacement = "r58_tree_round_2x2";
    private static bool enabled;
    private static bool started;
    private static int injectCount = -1;
    private static string fountainPrefabName = "";
    private static readonly List<string> injectedNames = new List<string>();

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
                if (a.StartsWith("-r58", StringComparison.OrdinalIgnoreCase) || a.StartsWith("-r59", StringComparison.OrdinalIgnoreCase)
                    || a.StartsWith("-r60", StringComparison.OrdinalIgnoreCase)) { enabled = true; return true; }
#if UNITY_EDITOR
            if (UnityEditor.SessionState.GetBool(SessionKey, false)) enabled = true;
#endif
            return enabled;
        }
    }

    public static int InjectedCount => injectCount;
    public static string FountainPrefabName => fountainPrefabName;
    public static IReadOnlyList<string> InjectedNames => injectedNames;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void InjectBuildings()
    {
        if (!IsEnabled || R60LabRuntime.IsEnabled || R59LabRuntime.IsEnabled) return;
        BuildingDatabase db = Resources.Load<BuildingDatabase>("BuildingDatabase");
        if (db == null) { Debug.LogWarning("[R58] BuildingDatabase missing"); return; }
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
            if (d == null || d.name == PineCompatId) continue;   // 旧迎客松退出 R58 图鉴
            if (Add(db, d)) added++;
        }
        foreach (BuildingData d in Resources.LoadAll<BuildingData>("R56/Buildings"))
            if (Add(db, d)) added++;
        foreach (BuildingData d in Resources.LoadAll<BuildingData>("R57/Buildings"))
            if (Add(db, d)) added++;
        foreach (BuildingData d in Resources.LoadAll<BuildingData>("R58/Buildings"))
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
        string sch = Arg("-r58scheme") ?? Arg("-r57scheme");
        if (!string.IsNullOrEmpty(sch)) R57RoadStyle.Scheme = sch.ToUpperInvariant();
        string end = Arg("-r58end") ?? Arg("-r57end");
        if (!string.IsNullOrEmpty(end)) R57RoadStyle.EndStyle = end.ToLowerInvariant();
        string dec = Arg("-r58decor") ?? Arg("-r57decor");
        if (dec == "0" || string.Equals(dec, "off", StringComparison.OrdinalIgnoreCase)) R57RoadStyle.Decor = false;
        Debug.Log("[R58] injected buildings=" + added + " total=" + db.allBuildings.Count + " fountain=" + fountainPrefabName + " | " + R57RoadStyle.DebugInfo());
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
        if (!IsEnabled || R60LabRuntime.IsEnabled || R59LabRuntime.IsEnabled || started) return;
        if (SceneManager.GetActiveScene().name != "SampleScene") return;
        started = true;
        var go = new GameObject("[R58LabRunner]");
        UnityEngine.Object.DontDestroyOnLoad(go);
        go.AddComponent<R58Runner>();
        R55TreeOcclusionDirector.EnsureExists();
        R55LabQuiet.Ensure();
    }
}

public class R58Runner : MonoBehaviour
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
        planPath = UnityEditor.SessionState.GetString(R58LabRuntime.PlanKey, "");
#endif
        if (string.IsNullOrEmpty(planPath)) planPath = R58LabRuntime.Arg("-r58plan");
        if (string.IsNullOrEmpty(planPath) || !File.Exists(planPath))
        {
            Debug.Log("[R58] interactive mode (no plan). FreeBuild=" + FreeBuildMode.Active);
            gameObject.AddComponent<R58DebugKeys>();
            SetupLiveMode();
            yield break;
        }

        R58ShotPlan plan = JsonUtility.FromJson<R58ShotPlan>(File.ReadAllText(planPath));
        if (plan == null || string.IsNullOrEmpty(plan.outDir))
        {
            Debug.LogError("[R58] invalid plan " + planPath);
            yield break;
        }
        Directory.CreateDirectory(plan.outDir);
        yield return RunPlan(plan);
        WriteDiagnostics(Path.Combine(plan.outDir, "_diag.txt"));
        File.WriteAllText(Path.Combine(plan.outDir, "_done.txt"), DateTime.Now.ToString("o"));
        Debug.Log("[R58] plan complete -> " + plan.outDir);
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
        string layout = R58LabRuntime.Arg("-r58layout");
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
        float.TryParse(R58LabRuntime.Arg("-r58clock"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out clock);
        SetClock(clock);
        Camera cam = Camera.main;
        if (cam != null)
        {
            CameraController cc = cam.GetComponent<CameraController>();
            if (cc != null) cc.enabled = false;
            float ortho = 4.4f;
            float.TryParse(R58LabRuntime.Arg("-r58ortho"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out ortho);
            float cx = 0f, cy = 0f;
            string camArg = R58LabRuntime.Arg("-r58cam");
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
        if (bm != null) Debug.Log("[R58] live layout ok=" + bm.LoadLayoutPreset(layout));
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

    private IEnumerator RunPlan(R58ShotPlan plan)
    {
        PrepareScene();
        yield return new WaitForSecondsRealtime(0.3f);
        BuildManager bm = BuildManager.Instance;
        GridSystem grid = bm != null ? bm.GetGrid() : null;
        Camera cam = Camera.main;
        Debug.Log("[R58] plan start");
        if (plan.shots != null)
        {
            foreach (R58Shot shot in plan.shots)
            {
                if (shot == null || string.IsNullOrEmpty(shot.name)) continue;
                Debug.Log("[R58] begin " + shot.name);
                R57RoadStyle.SetConfig(shot.scheme, shot.endStyle, !shot.decorOff, true);
                yield return new WaitForSecondsRealtime(0.1f);
                if (!string.IsNullOrEmpty(shot.layout) && bm != null && File.Exists(shot.layout))
                {
                    bool ok = bm.LoadLayoutPreset(shot.layout);
                    Debug.Log("[R58] layout " + shot.name + " ok=" + ok);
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
                Debug.Log("[R58] shot " + shot.name + " -> " + path);
                if (shot.grid)
                {
                    SetGridOverlay(true);
                    yield return new WaitForSecondsRealtime(0.65f);
                    yield return new WaitForEndOfFrame();
                    R55Capture.CaptureRaw(cam, Path.Combine(plan.outDir, shot.name + "_grid.png"), 1920, 1080);
                    SetGridOverlay(false);
                    yield return new WaitForSecondsRealtime(0.15f);
                }
                if (shot.maskDump) WriteMask(Path.Combine(plan.outDir, "_mask_r58.txt"));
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
        sb.AppendLine("# R58 grid buildable mask; row index = y (0.." + (grid.height - 1) + "), char index = x (0.." + (grid.width - 1) + ")");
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
        sb.AppendLine("buildable=" + n);
        sb.AppendLine("zoningLoaded=" + R58Zoning.Loaded + " verts=" + R58Zoning.VertexCount + " exceptions=" + R58Zoning.ExceptionCount);
        File.WriteAllText(path, sb.ToString());
    }

    public static void WriteDiagnostics(string path)
    {
        var sb = new System.Text.StringBuilder();
        BuildManager bm = BuildManager.Instance;
        GridSystem grid = bm != null ? bm.GetGrid() : null;
        sb.AppendLine("r58Enabled=" + R58LabRuntime.IsEnabled + " r57Enabled=" + R57LabRuntime.IsEnabled);
        sb.AppendLine("injected=" + R58LabRuntime.InjectedCount + " fountainPrefab=" + R58LabRuntime.FountainPrefabName);
        sb.AppendLine("zoning loaded=" + R58Zoning.Loaded + " verts=" + R58Zoning.VertexCount + " exceptions=" + R58Zoning.ExceptionCount + " pineInjected=" + R58LabRuntime.InjectedNames.Contains(R58LabRuntime.PineCompatId));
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
        int roads = 0, shops = 0, houses = 0, props = 0, oldPine = 0, r58Trees = 0, r55Trees = 0;
        var species = new SortedDictionary<string, int>();
        var treeLines = new List<string>();
        foreach (BuildingInstance bi in FindObjectsOfType<BuildingInstance>())
        {
            BuildingData d = bi.GetBuildingData();
            if (d == null) continue;
            if (d.buildingType == BuildingType.Road) { if (!R55Boardwalk.IsBoardwalk(d)) roads++; }
            if (d.name.StartsWith("r56_")) shops++;
            else if (d.name.StartsWith("r54_") || d.name.StartsWith("r53_")) houses++;
            else if (d.name.StartsWith("r57_") || d.name.StartsWith("r55_")) props++;
            if (d.name.StartsWith("r58_tree") || d.name.StartsWith("r55_tree") || d.name.StartsWith("r54_tree"))
            {
                if (d.name.StartsWith("r58_tree")) r58Trees++;
                else if (d.name.StartsWith("r55_tree")) r55Trees++;
                if (d.name == R58LabRuntime.PineCompatId) oldPine++;
                species[d.name] = species.TryGetValue(d.name, out int c) ? c + 1 : 1;
                SpriteRenderer tsr = bi.GetComponent<SpriteRenderer>();
                if (grid != null)
                {
                    grid.GetXY(bi.transform.position, out int tx, out int ty);
                    string sname = tsr != null && tsr.sprite != null ? tsr.sprite.name : "null";
                    string b = tsr != null ? $"{tsr.bounds.min.x:0.00},{tsr.bounds.min.y:0.00},{tsr.bounds.max.x:0.00},{tsr.bounds.max.y:0.00}" : "null";
                    treeLines.Add($"T {d.name} ({tx},{ty}) {d.width}x{d.height} sprite={sname} order={(tsr != null ? tsr.sortingOrder : 0)} bounds={b} visual={(bi.GetComponent<R54TreeVisual>() != null)} shadow={(bi.GetComponentInChildren<R54SoftShadow>() != null)}");
                }
                else if (tsr != null && species.Count > 0 && treeLines.Count < 400)
                {
                    treeLines.Add($"T {d.name} pos={bi.transform.position.x:0.00},{bi.transform.position.y:0.00} sprite={(tsr.sprite != null ? tsr.sprite.name : "null")}");
                }
            }
        }
        sb.AppendLine($"roads={roads} shops={shops} houses={houses} props={props} r58Trees={r58Trees} r55Trees={r55Trees} oldPine={oldPine}");
        foreach (var kv in species) sb.AppendLine($"species {kv.Key}={kv.Value}");
        if (bm != null)
        {
            sb.AppendLine("# placed list");
            foreach (BuildingSaveData s in bm.GetPlacedBuildingsSaveData())
                sb.AppendLine($"B {s.buildingName} {s.gridX} {s.gridY} rot={s.rotation}");
        }
        sb.AppendLine("# trees");
        foreach (string l in treeLines) sb.AppendLine(l);
        string dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        File.WriteAllText(path, sb.ToString());
    }
}

public class R58DebugKeys : MonoBehaviour
{
    private void Start()
    {
        string camArg = R58LabRuntime.Arg("-r58cam");
        if (string.IsNullOrEmpty(camArg)) return;
        Camera cam = Camera.main;
        if (cam == null) return;
        CameraController cc = cam.GetComponent<CameraController>();
        if (cc != null) cc.enabled = false;
        float ortho = 4.4f;
        float.TryParse(R58LabRuntime.Arg("-r58ortho"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out ortho);
        string[] parts = camArg.Split(',');
        float cx = 0f, cy = 0f;
        float.TryParse(parts[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out cx);
        if (parts.Length > 1) float.TryParse(parts[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out cy);
        cam.orthographic = true;
        cam.orthographicSize = ortho > 0f ? ortho : 4.4f;
        cam.transform.position = new Vector3(cx, cy, -10f);
        Debug.Log("[R58] camera override " + cx + "," + cy + " ortho=" + cam.orthographicSize);
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.F7))
        {
            string next = R57RoadStyle.Scheme == "C" ? "B" : R57RoadStyle.Scheme == "B" ? "A" : "C";
            R57RoadStyle.SetConfig(next, R57RoadStyle.EndStyle, R57RoadStyle.Decor, true);
            Debug.Log("[R58] scheme=" + R57RoadStyle.Scheme);
        }
        if (Input.GetKeyDown(KeyCode.F5))
        {
            string next = R57RoadStyle.EndStyle == "round" ? "chamfer" : "round";
            R57RoadStyle.SetConfig(R57RoadStyle.Scheme, next, R57RoadStyle.Decor, true);
            Debug.Log("[R58] endStyle=" + R57RoadStyle.EndStyle);
        }
        if (Input.GetKeyDown(KeyCode.F4))
        {
            R57RoadStyle.SetConfig(R57RoadStyle.Scheme, R57RoadStyle.EndStyle, !R57RoadStyle.Decor, true);
            Debug.Log("[R58] decor=" + R57RoadStyle.Decor);
        }
    }
}
