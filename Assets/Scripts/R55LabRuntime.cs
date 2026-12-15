// R55LabRuntime.cs
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;

[Serializable]
public class R55Shot
{
    public string name;
    public string layout;
    public float ortho = 4.4f;
    public float camX;
    public float camY;
    public bool grid;
    public bool ui;
    public bool noPlaza;
    public float delay = 0.55f;
    public float progress = 0.25f;
    public float flow = 1f;
    public string pearlColor = "";
    public float pearlLight = -1f;
    public int plazaCells;
    public bool dump;
}

[Serializable]
public class R55Video
{
    public string name;
    public string layout;
    public float ortho = 4.4f;
    public float camX;
    public float camY;
    public int width = 1280;
    public int height = 720;
    public int fps = 24;
    public float duration = 20f;
    public float progressStart = 0.25f;
    public float progressEnd = 0.25f;
    public float delay = 0.35f;
    public float flow = 1f;
}

[Serializable]
public class R55ShotPlan
{
    public string outDir;
    public R55Shot[] shots;
    public R55Video[] videos;
    public bool stopPlayWhenDone = true;
}

/// <summary>R55 广场与喷泉评审运行时：-r55* / SessionState 时注入 R55 资产并执行镜头/录像计划。</summary>
public static class R55LabRuntime
{
    public const string SessionKey = "R55.LabEnabled";
    public const string PlanKey = "R55.ShotPlan";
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
                if (a.StartsWith("-r55", StringComparison.OrdinalIgnoreCase)) { enabled = true; return true; }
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
        if (db == null) { Debug.LogWarning("[R55] BuildingDatabase missing"); return; }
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
        injectCount = added;

        // 喷泉保持原 BuildingData 身份（Decoration_02），仅运行时替换外观预制体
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
        Debug.Log("[R55] injected buildings=" + added + " total=" + db.allBuildings.Count + " fountain=" + fountainPrefabName);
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
        // 构建版先过 Splash/MainMenu，需监听后续场景加载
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
        var go = new GameObject("[R55LabRunner]");
        UnityEngine.Object.DontDestroyOnLoad(go);
        go.AddComponent<R55Runner>();
        R55TreeOcclusionDirector.EnsureExists();
        R55LabQuiet.Ensure();
    }
}

/// <summary>喷泉预留控制参数（后续剧情：停水、珍珠变色、光照变化）。</summary>
public static class R55FountainControl
{
    public static float Flow = 1f;
    public static Color PearlColor = new Color(0.50f, 0.86f, 1.0f, 1f);
    public static float PearlLightOverride = -1f;

    public static void Reset()
    {
        Flow = 1f;
        PearlColor = new Color(0.50f, 0.86f, 1.0f, 1f);
        PearlLightOverride = -1f;
    }
}

public static class R55DayNight
{
    public static float Progress => DayLighting.Progress;
    public static float Night => Mathf.Clamp01((Progress - 0.70f) / 0.30f);
    public static float Lamp => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.56f, 0.82f, Progress));

    public static Color GradeMul
    {
        get
        {
            DayCycleVisual dcv = UnityEngine.Object.FindObjectOfType<DayCycleVisual>();
            Color c = dcv != null ? dcv.GradeColor : new Color(1f, 1f, 1f, 0f);
            return new Color(Mathf.Lerp(1f, c.r, c.a), Mathf.Lerp(1f, c.g, c.a), Mathf.Lerp(1f, c.b, c.a), 1f);
        }
    }
}

public class R55Runner : MonoBehaviour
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
        planPath = UnityEditor.SessionState.GetString(R55LabRuntime.PlanKey, "");
#endif
        if (string.IsNullOrEmpty(planPath)) planPath = R55LabRuntime.Arg("-r55plan");
        if (string.IsNullOrEmpty(planPath))
        {
            string activeFile = Path.GetFullPath(Path.Combine(Application.dataPath, "../_simshots/r55/active_plan.txt"));
            if (File.Exists(activeFile))
            {
                string p = File.ReadAllText(activeFile).Trim();
                if (!string.IsNullOrEmpty(p) && File.Exists(p)) planPath = p;
            }
        }
        if (string.IsNullOrEmpty(planPath) || !File.Exists(planPath))
        {
            Debug.Log("[R55] interactive lab mode (no plan). FreeBuild=" + FreeBuildMode.Active);
            gameObject.AddComponent<R55DebugKeys>();
            SetupLiveMode();
            yield break;
        }

        R55ShotPlan plan = JsonUtility.FromJson<R55ShotPlan>(File.ReadAllText(planPath));
        if (plan == null || string.IsNullOrEmpty(plan.outDir))
        {
            Debug.LogError("[R55] invalid plan " + planPath);
            yield break;
        }
        Directory.CreateDirectory(plan.outDir);
        yield return RunPlan(plan);
        WriteDiagnostics(Path.Combine(plan.outDir, "_diag.txt"));
        File.WriteAllText(Path.Combine(plan.outDir, "_done.txt"), DateTime.Now.ToString("o"));
        Debug.Log("[R55] plan complete -> " + plan.outDir);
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
        string layout = R55LabRuntime.Arg("-r55layout");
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
        float.TryParse(R55LabRuntime.Arg("-r55clock"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out clock);
        SetClock(clock);
        Camera cam = Camera.main;
        if (cam != null)
        {
            CameraController cc = cam.GetComponent<CameraController>();
            if (cc != null) cc.enabled = false;
            float ortho = 4.4f;
            float.TryParse(R55LabRuntime.Arg("-r55ortho"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out ortho);
            float cx = 0f, cy = 0f;
            string camArg = R55LabRuntime.Arg("-r55cam");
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
        if (bm != null) Debug.Log("[R55] live layout ok=" + bm.LoadLayoutPreset(layout));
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

    private static void ApplyShotControls(R55Shot shot)
    {
        R55FountainControl.Flow = shot.flow < 0f ? 1f : Mathf.Clamp01(shot.flow);
        Color pc = new Color(0.50f, 0.86f, 1.0f, 1f);
        if (!string.IsNullOrEmpty(shot.pearlColor))
        {
            string hex = shot.pearlColor.StartsWith("#") ? shot.pearlColor : "#" + shot.pearlColor;
            Color parsed;
            if (ColorUtility.TryParseHtmlString(hex, out parsed)) pc = parsed;
        }
        R55FountainControl.PearlColor = pc;
        R55FountainControl.PearlLightOverride = shot.pearlLight;
    }

    private IEnumerator RunPlan(R55ShotPlan plan)
    {
        PrepareScene();
        yield return new WaitForSecondsRealtime(0.3f);
        BuildManager bm = BuildManager.Instance;
        Camera cam = Camera.main;
        Debug.Log("[R55] plan start");

        if (plan.shots != null)
        {
            foreach (R55Shot shot in plan.shots)
            {
                if (shot == null || string.IsNullOrEmpty(shot.name)) continue;
                Debug.Log("[R55] begin " + shot.name);
                ApplyShotControls(shot);
                R55PlazaVisual.CellsOverride = Mathf.Max(0, shot.plazaCells);
                bool hidePlaza = shot.noPlaza;
                if (R55PlazaVisual.Hidden != hidePlaza)
                {
                    R55PlazaVisual.SetHidden(hidePlaza);
                    R54RoadStyle.RefreshAllRoads();
                    yield return new WaitForSecondsRealtime(0.2f);
                }
                if (!string.IsNullOrEmpty(shot.layout) && bm != null && File.Exists(shot.layout))
                {
                    bool ok = bm.LoadLayoutPreset(shot.layout);
                    Debug.Log("[R55] layout " + shot.name + " ok=" + ok);
                }
                SetClock(shot.progress);
                if (cam != null)
                {
                    cam.orthographic = true;
                    cam.orthographicSize = shot.ortho > 0f ? shot.ortho : 4.4f;
                    cam.transform.position = new Vector3(shot.camX, shot.camY, -10f);
                }
                SetGridOverlay(false);
                yield return new WaitForSecondsRealtime(shot.delay);
                string path = Path.Combine(plan.outDir, shot.name + ".png");
                if (shot.ui)
                {
                    UIManager ui = UIManager.Instance;
                    if (ui != null) ui.ShowInGameUI();
                    yield return new WaitForSecondsRealtime(0.35f);
                    yield return R55Capture.CaptureScreen(path);
                    if (ui != null) ui.HideInGameUI();
                    yield return new WaitForSecondsRealtime(0.1f);
                }
                else
                {
                    yield return new WaitForEndOfFrame();
                    R55Capture.CaptureRaw(cam, path, 1920, 1080);
                }
                Debug.Log("[R55] shot " + shot.name + " -> " + path);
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

        if (plan.videos != null)
        {
            foreach (R55Video v in plan.videos)
            {
                if (v == null || string.IsNullOrEmpty(v.name)) continue;
                Debug.Log("[R55] video begin " + v.name);
                R55PlazaVisual.CellsOverride = 0;
                if (R55PlazaVisual.Hidden) { R55PlazaVisual.SetHidden(false); R54RoadStyle.RefreshAllRoads(); }
                R55FountainControl.Reset();
                if (!string.IsNullOrEmpty(v.layout) && bm != null && File.Exists(v.layout))
                {
                    bool ok = bm.LoadLayoutPreset(v.layout);
                    Debug.Log("[R55] video layout ok=" + ok);
                }
                if (cam != null)
                {
                    cam.orthographic = true;
                    cam.orthographicSize = v.ortho > 0f ? v.ortho : 4.4f;
                    cam.transform.position = new Vector3(v.camX, v.camY, -10f);
                }
                SetGridOverlay(false);
                SetClock(v.progressStart);
                yield return new WaitForSecondsRealtime(v.delay);
                string framesDir = Path.Combine(plan.outDir, "frames");
                Directory.CreateDirectory(framesDir);
                int fps = Mathf.Max(1, v.fps);
                int total = Mathf.Max(1, Mathf.RoundToInt(v.duration * fps));
                int w = Mathf.Max(64, v.width), h = Mathf.Max(64, v.height);
                Time.captureFramerate = fps;
                for (int i = 0; i < total; i++)
                {
                    float t = total > 1 ? i / (float)(total - 1) : 0f;
                    SetClock(Mathf.Lerp(v.progressStart, v.progressEnd, t));
                    yield return new WaitForEndOfFrame();
                    string fp = Path.Combine(framesDir, v.name + "_" + i.ToString("0000") + ".jpg");
                    R55Capture.CaptureRawJpg(cam, fp, w, h, 90);
                    if ((i & 63) == 0) yield return null;
                }
                Time.captureFramerate = 0;
                Debug.Log("[R55] video done " + v.name + " frames=" + total);
                yield return new WaitForSecondsRealtime(0.15f);
            }
        }
        R55PlazaVisual.CellsOverride = 0;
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
        sb.AppendLine("r55Enabled=" + R55LabRuntime.IsEnabled);
        sb.AppendLine("injected=" + R55LabRuntime.InjectedCount + " fountainPrefab=" + R55LabRuntime.FountainPrefabName);
        sb.AppendLine("freeBuild=" + FreeBuildMode.Active);
        if (bm != null)
        {
            sb.AppendLine("inBuild=" + bm.InBuildMode + " inMove=" + bm.IsInMoveMode + " inDemolish=" + bm.IsInDemolishMode + " hasPreview=" + bm.HasPreview);
            sb.AppendLine("placed=" + bm.GetPlacedBuildingsSaveData().Count);
            BuildingData fd = bm.FountainBuildingData;
            sb.AppendLine("fountainData=" + (fd != null ? fd.name + " " + fd.width + "x" + fd.height + " cost=" + fd.cost + " unlock=" + fd.unlockDay + " noTower=" + fd.doesNotBecomeTower + " prefab=" + (fd.prefab != null ? fd.prefab.name : "null") : "null"));
        }
        int fountains = 0, lamps = 0, benches = 0, trees = 0, plaza = 0;
        foreach (BuildingInstance bi in FindObjectsOfType<BuildingInstance>())
        {
            BuildingData d = bi.GetBuildingData();
            if (d == null) continue;
            if (d.name == "Decoration_02") { fountains++; if (bi.GetComponent<R55FountainVisual>() != null) plaza++; }
            else if (d.name.StartsWith("r55_lamp")) lamps++;
            else if (d.name.StartsWith("r55_bench")) benches++;
            else if (d.name.StartsWith("r55_tree") || d.name.StartsWith("r54_tree")) trees++;
        }
        sb.AppendLine("fountains=" + fountains + " fountainsWithVisual=" + plaza + " lamps=" + lamps + " benches=" + benches + " trees=" + trees);
        sb.AppendLine("plazaHidden=" + R55PlazaVisual.Hidden + " activePlazas=" + R55PlazaVisual.ActiveCount + " plazaCells=" + R55PlazaVisual.Cells);
        sb.AppendLine("roadStyle=" + R54RoadStyle.DebugInfo());
        if (bm != null)
        {
            BuildingInstance road = null, board = null;
            foreach (BuildingInstance bi in FindObjectsOfType<BuildingInstance>())
            {
                BuildingData d = bi.GetBuildingData();
                if (d == null || d.buildingType != BuildingType.Road) continue;
                if (road == null) road = bi;
                if (R55Boardwalk.IsBoardwalk(d) && board == null) board = bi;
            }
            if (road != null) sb.AppendLine("roadSample=" + DescribeBuilding(road));
            if (board != null) sb.AppendLine("boardwalkSample=" + DescribeBuilding(board));
        }
        R55FountainVisual fv = FindObjectOfType<R55FountainVisual>();
        if (fv != null) sb.AppendLine("fountainState=" + fv.DebugState());
        string dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        File.WriteAllText(path, sb.ToString());
    }

    private static string DescribeBuilding(BuildingInstance bi)
    {
        BuildingData d = bi.GetBuildingData();
        SpriteRenderer sr = bi.GetComponent<SpriteRenderer>();
        string s = "name=" + (d != null ? d.name : "null") + " active=" + bi.gameObject.activeInHierarchy + " pos=" + bi.transform.position.x.ToString("0.000") + "," + bi.transform.position.y.ToString("0.000") + " scale=" + bi.transform.localScale.x.ToString("0.000");
        if (sr == null) return s + " sr=null";
        s += " srEn=" + sr.enabled + " layer=" + sr.sortingLayerID + " order=" + sr.sortingOrder + " color=" + sr.color.ToString() + " sprite=" + (sr.sprite != null ? sr.sprite.name : "null");
        s += " mat=" + (sr.sharedMaterial != null ? (sr.sharedMaterial.shader != null ? sr.sharedMaterial.shader.name : sr.sharedMaterial.name) : "null");
        s += " bounds=" + sr.bounds.size.x.ToString("0.00") + "x" + sr.bounds.size.y.ToString("0.00") + " minY=" + sr.bounds.min.y.ToString("0.000") + " visible=" + sr.isVisible;
        return s;
    }
}

public class R55DebugKeys : MonoBehaviour
{
    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.F5))
        {
            R55PlazaVisual.SetHidden(!R55PlazaVisual.Hidden);
            R54RoadStyle.RefreshAllRoads();
            Debug.Log("[R55] plaza hidden=" + R55PlazaVisual.Hidden);
        }
        if (Input.GetKeyDown(KeyCode.F3))
        {
            R55FountainControl.Flow = R55FountainControl.Flow > 0.5f ? 0f : 1f;
            Debug.Log("[R55] flow=" + R55FountainControl.Flow);
        }
        if (Input.GetKeyDown(KeyCode.F4))
        {
            Color[] palette = { new Color(0.50f, 0.86f, 1.0f, 1f), new Color(1.0f, 0.80f, 0.45f, 1f), new Color(1.0f, 0.55f, 0.72f, 1f), new Color(0.55f, 1.0f, 0.72f, 1f) };
            int idx = 0;
            for (int i = 0; i < palette.Length; i++)
            {
                Color d = palette[i] - R55FountainControl.PearlColor;
                if (d.r * d.r + d.g * d.g + d.b * d.b < 0.01f) { idx = (i + 1) % palette.Length; break; }
            }
            R55FountainControl.PearlColor = palette[idx];
            Debug.Log("[R55] pearlColor=" + idx);
        }
    }
}

public class R55LabQuiet : MonoBehaviour
{
    public static void Ensure()
    {
        if (FindObjectOfType<R55LabQuiet>() == null)
            new GameObject("[R55LabQuiet]").AddComponent<R55LabQuiet>();
    }

    private void LateUpdate()
    {
        foreach (BuildingInstance b in FindObjectsOfType<BuildingInstance>())
        {
            Transform t = b.transform.Find("InteractionBubble");
            if (t != null && t.gameObject.activeSelf) t.gameObject.SetActive(false);
        }
    }
}

public static class R55Capture
{
    private static Texture2D Render(Camera cam, int w, int h)
    {
        RenderTexture rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
        RenderTexture prev = cam.targetTexture;
        cam.targetTexture = rt;
        cam.Render();
        cam.targetTexture = prev;
        RenderTexture.active = rt;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        Color c = R55DayNight.GradeMul;
        Color[] px = tex.GetPixels();
        for (int i = 0; i < px.Length; i++)
        {
            px[i].r *= c.r;
            px[i].g *= c.g;
            px[i].b *= c.b;
        }
        tex.SetPixels(px);
        tex.Apply();
        rt.Release();
        UnityEngine.Object.Destroy(rt);
        return tex;
    }

    public static void CaptureRaw(Camera cam, string path, int w, int h)
    {
        if (cam == null) return;
        Texture2D tex = Render(cam, w, h);
        File.WriteAllBytes(path, tex.EncodeToPNG());
        UnityEngine.Object.Destroy(tex);
    }

    public static void CaptureRawJpg(Camera cam, string path, int w, int h, int quality)
    {
        if (cam == null) return;
        Texture2D tex = Render(cam, w, h);
        File.WriteAllBytes(path, tex.EncodeToJPG(quality));
        UnityEngine.Object.Destroy(tex);
    }

    public static IEnumerator CaptureScreen(string path)
    {
        if (File.Exists(path)) File.Delete(path);
        yield return new WaitForEndOfFrame();
        ScreenCapture.CaptureScreenshot(path);
        float wait = 0f;
        while (!File.Exists(path) && wait < 5f)
        {
            wait += Time.unscaledDeltaTime;
            yield return null;
        }
        yield return null;
    }
}
