// R54LabRuntime.cs
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;

[Serializable]
public class R54Shot
{
    public string name;
    public string layout;
    public float ortho = 4.4f;
    public float camX;
    public float camY;
    public bool grid;
    public bool oldRoad;
    public float delay = 0.55f;
    public float progress = 0.25f;
}

[Serializable]
public class R54ShotPlan
{
    public string outDir;
    public R54Shot[] shots;
    public bool stopPlayWhenDone = true;
}

/// <summary>R54 街区评审运行时：-r54* / SessionState 时注入新资产并执行镜头计划。</summary>
public static class R54LabRuntime
{
    public const string SessionKey = "R54.LabEnabled";
    public const string PlanKey = "R54.ShotPlan";
    private static bool enabled;
    private static bool started;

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
            if (HasArg("-r54") || HasArg("-r54lab") || HasArg("-r54plan")) enabled = true;
#if UNITY_EDITOR
            if (UnityEditor.SessionState.GetBool(SessionKey, false)) enabled = true;
#endif
            return enabled;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void InjectBuildings()
    {
        if (!IsEnabled) return;
        BuildingDatabase db = Resources.Load<BuildingDatabase>("BuildingDatabase");
        if (db == null) { Debug.LogWarning("[R54] BuildingDatabase missing"); return; }
        int added = 0;
        string[] dirs = { "R54/Buildings", "R54Baseline/Buildings" };
        foreach (string dir in dirs)
        {
            foreach (BuildingData d in Resources.LoadAll<BuildingData>(dir))
                if (Add(db, d)) added++;
        }
        foreach (string name in new[] { "r53_warp04_6x6", "r53_warp04_8x8" })
        {
            BuildingData d = FindAsset("R53/Buildings", name);
            if (Add(db, d)) added++;
        }
        Debug.Log("[R54] injected buildings=" + added + " total=" + db.allBuildings.Count);
    }

    private static BuildingData FindAsset(string dir, string name)
    {
        foreach (BuildingData d in Resources.LoadAll<BuildingData>(dir))
            if (d != null && d.name == name) return d;
        return null;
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
        TryStart();
    }

    private static void TryStart()
    {
        if (!IsEnabled || started) return;
        if (SceneManager.GetActiveScene().name != "SampleScene") return;
        started = true;
        var go = new GameObject("[R54LabRunner]");
        UnityEngine.Object.DontDestroyOnLoad(go);
        go.AddComponent<R54Runner>();
    }
}

public class R54Runner : MonoBehaviour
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
        planPath = UnityEditor.SessionState.GetString(R54LabRuntime.PlanKey, "");
#endif
        if (string.IsNullOrEmpty(planPath)) planPath = R54LabRuntime.Arg("-r54plan");
        if (string.IsNullOrEmpty(planPath))
        {
            string activeFile = Path.GetFullPath(Path.Combine(Application.dataPath, "../_simshots/r54/active_plan.txt"));
            if (File.Exists(activeFile))
            {
                string p = File.ReadAllText(activeFile).Trim();
                if (!string.IsNullOrEmpty(p) && File.Exists(p)) planPath = p;
            }
        }
        if (string.IsNullOrEmpty(planPath) || !File.Exists(planPath))
        {
            Debug.Log("[R54] interactive lab mode (no shot plan). FreeBuild=" + FreeBuildMode.Active);
            yield break;
        }

        R54ShotPlan plan = JsonUtility.FromJson<R54ShotPlan>(File.ReadAllText(planPath));
        if (plan == null || string.IsNullOrEmpty(plan.outDir))
        {
            Debug.LogError("[R54] invalid shot plan " + planPath);
            yield break;
        }
        Directory.CreateDirectory(plan.outDir);
        yield return RunPlan(plan);
        File.WriteAllText(Path.Combine(plan.outDir, "_done.txt"), DateTime.Now.ToString("o"));
        Debug.Log("[R54] shots complete -> " + plan.outDir);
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

    private static void SetClock(float progress)
    {
        GameManager gm = FindObjectOfType<GameManager>();
        if (gm == null) return;
        gm.dayDuration = 100000f;
        FieldInfo f = typeof(GameManager).GetField("dayTimer", BindingFlags.Instance | BindingFlags.NonPublic);
        if (f != null) f.SetValue(gm, 100000f * (1f - Mathf.Clamp01(progress)));
        DayLighting.ProgressOverride = -1f;
    }

    private static void PrepareScene()
    {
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

    private IEnumerator RunPlan(R54ShotPlan plan)
    {
        PrepareScene();
        yield return new WaitForSecondsRealtime(0.3f);
        BuildManager bm = BuildManager.Instance;
        Camera cam = Camera.main;
        Debug.Log("[R54] plan start shots=" + (plan.shots != null ? plan.shots.Length : -1));
        foreach (R54Shot shot in plan.shots)
        {
            if (shot == null || string.IsNullOrEmpty(shot.name)) continue;
            Debug.Log("[R54] begin " + shot.name);
            if (R54RoadStyle.UseOldRoads != shot.oldRoad)
            {
                R54RoadStyle.SetOldRoads(shot.oldRoad);
                R54RoadStyle.RefreshAllRoads();
                yield return new WaitForSecondsRealtime(0.25f);
            }
            if (!string.IsNullOrEmpty(shot.layout) && bm != null && File.Exists(shot.layout))
            {
                bool ok = bm.LoadLayoutPreset(shot.layout);
                Debug.Log("[R54] layout " + shot.name + " ok=" + ok);
                if (!ok) Debug.LogWarning("[R54] layout load failed: " + shot.layout);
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
            Debug.Log("[R54] pre-endframe " + shot.name);
            yield return new WaitForEndOfFrame();
            string path = Path.Combine(plan.outDir, shot.name + ".png");
            CaptureRaw(cam, path);
            Debug.Log("[R54] shot " + shot.name + " -> " + path);
            if (shot.grid)
            {
                SetGridOverlay(true);
                yield return new WaitForSecondsRealtime(0.65f);
                yield return new WaitForEndOfFrame();
                CaptureRaw(cam, Path.Combine(plan.outDir, shot.name + "_grid.png"));
                SetGridOverlay(false);
                yield return new WaitForSecondsRealtime(0.15f);
            }
        }
        Debug.Log("[R54] plan loop end");
    }

    private static void SetGridOverlay(bool on)
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || TOWN_AUDIT_OVERLAY
        BuildAuditOverlay.ForceVisible(on);
#endif
    }

    private static void CaptureRaw(Camera cam, string path)
    {
        if (cam == null) return;
        const int w = 1920, h = 1080;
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
        DayCycleVisual dcv = FindObjectOfType<DayCycleVisual>();
        if (dcv != null)
        {
            FieldInfo f = typeof(DayCycleVisual).GetField("gradeOverlay", BindingFlags.Instance | BindingFlags.NonPublic);
            UnityEngine.UI.Image img = f != null ? f.GetValue(dcv) as UnityEngine.UI.Image : null;
            if (img != null)
            {
                Color c = img.color;
                float rr = Mathf.Lerp(1f, c.r, c.a), gg = Mathf.Lerp(1f, c.g, c.a), bb = Mathf.Lerp(1f, c.b, c.a);
                Color[] px = tex.GetPixels();
                for (int i = 0; i < px.Length; i++)
                {
                    px[i].r *= rr;
                    px[i].g *= gg;
                    px[i].b *= bb;
                }
                tex.SetPixels(px);
                tex.Apply();
            }
        }
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Destroy(tex);
        rt.Release();
        Destroy(rt);
    }
}
