// R56LabRuntime.cs
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

[Serializable]
public class R56Shot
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
    public int paving = 1;
    public float delay = 0.55f;
    public float progress = 0.25f;
}

[Serializable]
public class R56ShotPlan
{
    public string outDir;
    public R56Shot[] shots;
    public bool stopPlayWhenDone = true;
}

/// <summary>R56 商业街评审运行时：-r56* / SessionState 时注入 R54/R53/R55/R56 资产并执行镜头计划。</summary>
public static class R56LabRuntime
{
    public const string SessionKey = "R56.LabEnabled";
    public const string PlanKey = "R56.ShotPlan";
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
                if (a.StartsWith("-r56", StringComparison.OrdinalIgnoreCase)) { enabled = true; return true; }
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
        if (!IsEnabled) return;
        BuildingDatabase db = Resources.Load<BuildingDatabase>("BuildingDatabase");
        if (db == null) { Debug.LogWarning("[R56] BuildingDatabase missing"); return; }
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
        bool pavingArg = true;
        string pa = Arg("-r56paving");
        if (pa == "0" || string.Equals(pa, "off", StringComparison.OrdinalIgnoreCase)) pavingArg = false;
        R56Paving.Enabled = pavingArg;
        Debug.Log("[R56] injected buildings=" + added + " total=" + db.allBuildings.Count + " fountain=" + fountainPrefabName + " paving=" + pavingArg);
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
        if (!IsEnabled || started) return;
        if (SceneManager.GetActiveScene().name != "SampleScene") return;
        started = true;
        var go = new GameObject("[R56LabRunner]");
        UnityEngine.Object.DontDestroyOnLoad(go);
        go.AddComponent<R56Runner>();
        R55TreeOcclusionDirector.EnsureExists();
        R55LabQuiet.Ensure();
    }
}

public class R56Runner : MonoBehaviour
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
        planPath = UnityEditor.SessionState.GetString(R56LabRuntime.PlanKey, "");
#endif
        if (string.IsNullOrEmpty(planPath)) planPath = R56LabRuntime.Arg("-r56plan");
        if (string.IsNullOrEmpty(planPath))
        {
            string activeFile = Path.GetFullPath(Path.Combine(Application.dataPath, "../_simshots/r56/active_plan.txt"));
            if (File.Exists(activeFile))
            {
                string p = File.ReadAllText(activeFile).Trim();
                if (!string.IsNullOrEmpty(p) && File.Exists(p)) planPath = p;
            }
        }
        if (string.IsNullOrEmpty(planPath) || !File.Exists(planPath))
        {
            Debug.Log("[R56] interactive lab mode (no plan). FreeBuild=" + FreeBuildMode.Active);
            gameObject.AddComponent<R56DebugKeys>();
            SetupLiveMode();
            yield break;
        }

        R56ShotPlan plan = JsonUtility.FromJson<R56ShotPlan>(File.ReadAllText(planPath));
        if (plan == null || string.IsNullOrEmpty(plan.outDir))
        {
            Debug.LogError("[R56] invalid plan " + planPath);
            yield break;
        }
        Directory.CreateDirectory(plan.outDir);
        yield return RunPlan(plan);
        WriteDiagnostics(Path.Combine(plan.outDir, "_diag.txt"));
        File.WriteAllText(Path.Combine(plan.outDir, "_done.txt"), DateTime.Now.ToString("o"));
        Debug.Log("[R56] plan complete -> " + plan.outDir);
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
        string paving = R56LabRuntime.Arg("-r56paving");
        if (paving == "0" || string.Equals(paving, "off", StringComparison.OrdinalIgnoreCase))
        {
            R56Paving.SetEnabled(false);
            R54RoadStyle.RefreshAllRoads();
        }
        string layout = R56LabRuntime.Arg("-r56layout");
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
        float.TryParse(R56LabRuntime.Arg("-r56clock"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out clock);
        SetClock(clock);
        Camera cam = Camera.main;
        if (cam != null)
        {
            CameraController cc = cam.GetComponent<CameraController>();
            if (cc != null) cc.enabled = false;
            float ortho = 4.4f;
            float.TryParse(R56LabRuntime.Arg("-r56ortho"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out ortho);
            float cx = 0f, cy = 0f;
            string camArg = R56LabRuntime.Arg("-r56cam");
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
        if (bm != null) Debug.Log("[R56] live layout ok=" + bm.LoadLayoutPreset(layout));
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

    private IEnumerator RunPlan(R56ShotPlan plan)
    {
        PrepareScene();
        yield return new WaitForSecondsRealtime(0.3f);
        BuildManager bm = BuildManager.Instance;
        GridSystem grid = bm != null ? bm.GetGrid() : null;
        Camera cam = Camera.main;
        Debug.Log("[R56] plan start");

        if (plan.shots != null)
        {
            foreach (R56Shot shot in plan.shots)
            {
                if (shot == null || string.IsNullOrEmpty(shot.name)) continue;
                Debug.Log("[R56] begin " + shot.name);
                bool wantPaving = shot.paving != 0;
                if (R56Paving.Enabled != wantPaving)
                {
                    R56Paving.SetEnabled(wantPaving);
                    yield return new WaitForSecondsRealtime(0.15f);
                }
                if (!string.IsNullOrEmpty(shot.layout) && bm != null && File.Exists(shot.layout))
                {
                    bool ok = bm.LoadLayoutPreset(shot.layout);
                    Debug.Log("[R56] layout " + shot.name + " ok=" + ok);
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
                Debug.Log("[R56] shot " + shot.name + " -> " + path);
                if (shot.grid)
                {
                    SetGridOverlay(true);
                    yield return new WaitForSecondsRealtime(0.65f);
                    yield return new WaitForEndOfFrame();
                    R55Capture.CaptureRaw(cam, Path.Combine(plan.outDir, shot.name + "_grid.png"), 1920, 1080);
                    SetGridOverlay(false);
                    yield return new WaitForSecondsRealtime(0.15f);
                }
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

    public static void WriteDiagnostics(string path)
    {
        var sb = new System.Text.StringBuilder();
        BuildManager bm = BuildManager.Instance;
        GridSystem grid = bm != null ? bm.GetGrid() : null;
        sb.AppendLine("r56Enabled=" + R56LabRuntime.IsEnabled);
        sb.AppendLine("injected=" + R56LabRuntime.InjectedCount + " fountainPrefab=" + R56LabRuntime.FountainPrefabName);
        sb.AppendLine("freeBuild=" + FreeBuildMode.Active);
        if (bm != null)
        {
            sb.AppendLine("inBuild=" + bm.InBuildMode + " inMove=" + bm.IsInMoveMode + " inDemolish=" + bm.IsInDemolishMode + " hasPreview=" + bm.HasPreview);
            sb.AppendLine("placed=" + bm.GetPlacedBuildingsSaveData().Count);
        }
        int shops = 0, roads = 0, commercialRoads = 0, houses = 0, trees = 0, fountains = 0;
        var lines = new List<string>();
        foreach (BuildingInstance bi in FindObjectsOfType<BuildingInstance>())
        {
            BuildingData d = bi.GetBuildingData();
            if (d == null) continue;
            R56Storefront store = bi.GetComponent<R56Storefront>();
            if (store != null)
            {
                shops++;
                grid.GetXY(bi.transform.position, out int gx, out int gy);
                SpriteRenderer sr = bi.GetComponent<SpriteRenderer>();
                lines.Add($"shop {d.name} cell={gx},{gy} size={d.width}x{d.height} state={store.State} orient={store.Orientation} variant={store.Variant} variantName={R56Storefront.VariantLabel(store.spritePrefix, store.Variant)} sprite={(sr != null && sr.sprite != null ? sr.sprite.name : "null")} order={(sr != null ? sr.sortingOrder : 0)} pos={bi.transform.position.x:0.000},{bi.transform.position.y:0.000}");
            }
            else if (d.buildingType == BuildingType.Road)
            {
                roads++;
                SpriteRenderer rsr = bi.GetComponent<SpriteRenderer>();
                bool commercial = rsr != null && rsr.sharedMaterial != null && rsr.sharedMaterial.name.StartsWith("R56Paving");
                if (commercial) commercialRoads++;
                if (grid != null && lines.Count < 80 && roads <= 4)
                {
                    grid.GetXY(bi.transform.position, out int rx, out int ry);
                    lines.Add($"road {rx},{ry} mat={(rsr != null && rsr.sharedMaterial != null ? rsr.sharedMaterial.name : "null")} commercial={commercial}");
                }
            }
            else if (d.name.StartsWith("r54_") && d.buildingType == BuildingType.Residential) houses++;
            if (d.name.StartsWith("r54_tree") || d.name.StartsWith("r55_tree")) trees++;
            if (d.name == "Decoration_02") fountains++;
        }
        sb.AppendLine($"shops={shops} roads={roads} commercialRoads={commercialRoads} residentialRoads={roads - commercialRoads} houses={houses} trees={trees} fountains={fountains}");
        sb.AppendLine("r56Paving=" + R56Paving.DebugInfo());
        sb.AppendLine("roadStyle=" + R54RoadStyle.DebugInfo());
        sb.AppendLine("treeOcclusionDirector=" + (FindObjectOfType<R55TreeOcclusionDirector>() != null) + " suspended=" + R55TreeOcclusionDirector.Suspended);
        sb.AppendLine("plazaActive=" + R55PlazaVisual.ActiveCount + " plazaHidden=" + R55PlazaVisual.Hidden);
        foreach (string l in lines) sb.AppendLine(l);
        string dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        File.WriteAllText(path, sb.ToString());
    }
}

public class R56DebugKeys : MonoBehaviour
{
    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.F7))
        {
            R56Paving.SetEnabled(!R56Paving.Enabled);
            Debug.Log("[R56] paving=" + R56Paving.Enabled);
        }
    }
}
