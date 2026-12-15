// R53LabRuntime.cs
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;

[Serializable]
public class R53Shot
{
    public string name;
    public string layout;
    public float ortho = 4.4f;
    public float camX;
    public float camY;
    public bool grid;
    public float delay = 0.55f;
    public float progress = 0.25f;
}

[Serializable]
public class R53ShotPlan
{
    public string outDir;
    public R53Shot[] shots;
    public bool stopPlayWhenDone = true;
    public string interactDir;
    public string interactLayout;
}

/// <summary>R53 lab bootstrap: injects experimental BuildingData only when -r53 / SessionState flag is set, and runs capture plans.</summary>
public static class R53LabRuntime
{
    public const string SessionKey = "R53.LabEnabled";
    public const string PlanKey = "R53.ShotPlan";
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
            if (HasArg("-r53") || HasArg("-r53lab") || HasArg("-r53plan")) enabled = true;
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
        if (db == null) { Debug.LogWarning("[R53] BuildingDatabase missing"); return; }
        int added = 0;
        foreach (BuildingData d in Resources.LoadAll<BuildingData>("R53/Buildings"))
        {
            if (d == null) continue;
            bool exists = false;
            foreach (BuildingData b in db.allBuildings)
                if (b != null && b.name == d.name) { exists = true; break; }
            if (exists) continue;
            db.allBuildings.Add(d);
            added++;
        }
        Debug.Log("[R53] injected buildings=" + added + " total=" + db.allBuildings.Count);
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
        var go = new GameObject("[R53LabRunner]");
        UnityEngine.Object.DontDestroyOnLoad(go);
        go.AddComponent<R53Runner>();
    }
}

public class R53Runner : MonoBehaviour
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
        planPath = UnityEditor.SessionState.GetString(R53LabRuntime.PlanKey, "");
#endif
        if (string.IsNullOrEmpty(planPath)) planPath = R53LabRuntime.Arg("-r53plan");
        if (string.IsNullOrEmpty(planPath) || !File.Exists(planPath))
        {
            Debug.Log("[R53] interactive lab mode (no shot plan). FreeBuild=" + FreeBuildMode.Active);
            yield break;
        }

        R53ShotPlan plan = JsonUtility.FromJson<R53ShotPlan>(File.ReadAllText(planPath));
        if (plan == null || string.IsNullOrEmpty(plan.outDir))
        {
            Debug.LogError("[R53] invalid shot plan " + planPath);
            yield break;
        }
        Directory.CreateDirectory(plan.outDir);
        yield return RunPlan(plan);
        if (!string.IsNullOrEmpty(plan.interactDir))
            yield return RunInteract(plan.interactDir, plan.interactLayout);
        File.WriteAllText(Path.Combine(plan.outDir, "_done.txt"), DateTime.Now.ToString("o"));
        Debug.Log("[R53] shots complete -> " + plan.outDir);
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

    private IEnumerator RunPlan(R53ShotPlan plan)
    {
        PrepareScene();
        yield return new WaitForSecondsRealtime(0.3f);
        BuildManager bm = BuildManager.Instance;
        Camera cam = Camera.main;
        foreach (R53Shot shot in plan.shots)
        {
            if (shot == null || string.IsNullOrEmpty(shot.name)) continue;
            if (!string.IsNullOrEmpty(shot.layout) && bm != null && File.Exists(shot.layout))
            {
                bool ok = bm.LoadLayoutPreset(shot.layout);
                if (!ok) Debug.LogWarning("[R53] layout load failed: " + shot.layout);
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
            yield return new WaitForEndOfFrame();
            string path = Path.Combine(plan.outDir, shot.name + ".png");
            CaptureRaw(cam, path);
            Debug.Log("[R53] shot " + shot.name + " -> " + path);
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
    }

    private static readonly BindingFlags PrivFlags = BindingFlags.Instance | BindingFlags.NonPublic;

    private static object CallPrivate(object target, string method, params object[] args)
    {
        MethodInfo mi = target.GetType().GetMethod(method, PrivFlags);
        if (mi == null) throw new MissingMethodException(target.GetType().Name, method);
        return mi.Invoke(target, args);
    }

    private static Vector3 CellCenter(GridSystem g, int x, int y)
    {
        return (g.GetWorldPosition(x, y) + g.GetWorldPosition(x + 1, y) + g.GetWorldPosition(x, y + 1) + g.GetWorldPosition(x + 1, y + 1)) * 0.25f;
    }

    private static string R53Summary(BuildManager bm)
    {
        var sb = new System.Text.StringBuilder();
        foreach (BuildingSaveData b in bm.GetPlacedBuildingsSaveData())
        {
            if (b == null || b.buildingName == null || !b.buildingName.StartsWith("r53_")) continue;
            sb.Append(b.buildingName + "@" + b.gridX + "," + b.gridY + ";");
        }
        return sb.ToString();
    }

    private IEnumerator RunInteract(string dir, string startLayout)
    {
        Directory.CreateDirectory(dir);
        var log = new System.Text.StringBuilder();
        BuildManager bm = BuildManager.Instance;
        GameManager gm = GameManager.Instance;
        GridSystem grid = bm.GetGrid();
        Camera cam = Camera.main;
        PrepareScene();
        BuildManager.r53PointerOverride = null;
        if (!string.IsNullOrEmpty(startLayout) && File.Exists(startLayout)) bm.LoadLayoutPreset(startLayout);
        Vector3 c0 = CellCenter(grid, 46, 41);
        cam.orthographic = true;
        cam.orthographicSize = 2.9f;
        cam.transform.position = new Vector3(c0.x, c0.y + 0.6f, -10f);
        yield return new WaitForSecondsRealtime(0.7f);
        log.AppendLine("freebuild=" + FreeBuildMode.Active + " state=" + gm.CurrentState + " start=" + R53Summary(bm));
        CaptureRaw(cam, Path.Combine(dir, "00_start.png"));

        System.Func<int, int, Vector2> screenOf = (gx, gy) => (Vector2)cam.WorldToScreenPoint(CellCenter(grid, gx, gy));
        BuildManager.r53PointerOverride = screenOf(42, 38);
        yield return new WaitForSecondsRealtime(0.25f);
        gm.RequestEnterBuildMode(bm.FindBuildingData("r53_warp04_8x8"));
        yield return new WaitForSecondsRealtime(0.7f);
        log.AppendLine("preview: has=" + bm.HasPreview + " cell=" + bm.PreviewCell + " can=" + bm.PreviewCanBuild + " inBuild=" + bm.InBuildMode);
        CaptureRaw(cam, Path.Combine(dir, "01_preview_valid.png"));

        BuildManager.r53PointerOverride = screenOf(40, 40);
        yield return new WaitForSecondsRealtime(0.7f);
        log.AppendLine("preview blocked: cell=" + bm.PreviewCell + " can=" + bm.PreviewCanBuild + " reason=" + bm.PreviewDenyReason);
        CaptureRaw(cam, Path.Combine(dir, "02_preview_blocked.png"));

        BuildManager.r53PointerOverride = screenOf(42, 38);
        yield return new WaitForSecondsRealtime(0.5f);
        log.AppendLine("preview back: cell=" + bm.PreviewCell + " can=" + bm.PreviewCanBuild);
        CallPrivate(bm, "ConfirmPreviewPlacement", false);
        yield return new WaitForSecondsRealtime(0.4f);
        gm.RequestEnterNormalMode();
        yield return new WaitForSecondsRealtime(0.6f);
        log.AppendLine("placed: " + R53Summary(bm));
        CaptureRaw(cam, Path.Combine(dir, "03_placed.png"));

        bm.EnterMoveMode();
        yield return new WaitForSecondsRealtime(0.3f);
        Vector3 grabGround = CellCenter(grid, 46, 42);
        BuildManager.r53PointerOverride = (Vector2)cam.WorldToScreenPoint(grabGround);
        yield return new WaitForSecondsRealtime(0.4f);
        BuildingInstance inst = bm.PickBuildingAtScreen(BuildManager.r53PointerOverride.Value);
        log.AppendLine("move pick: " + (inst != null ? inst.name : "null") + " moveMode=" + bm.IsInMoveMode);
        if (inst != null)
        {
            CallPrivate(bm, "BeginCarry", inst);
            yield return new WaitForSecondsRealtime(0.5f);
            log.AppendLine("carry: carrying=" + bm.IsCarrying + " can=" + bm.PreviewCanBuild);
            CaptureRaw(cam, Path.Combine(dir, "04_carry_pickup.png"));
            BuildManager.r53PointerOverride = screenOf(47, 43);
            yield return new WaitForSecondsRealtime(0.7f);
            log.AppendLine("carry preview: can=" + bm.PreviewCanBuild + " reason=" + bm.PreviewDenyReason);
            CaptureRaw(cam, Path.Combine(dir, "05_carry_preview.png"));
            CallPrivate(bm, "CommitCarry");
            yield return new WaitForSecondsRealtime(0.6f);
        }
        log.AppendLine("moved: " + R53Summary(bm) + " moveMode=" + bm.IsInMoveMode);
        CaptureRaw(cam, Path.Combine(dir, "06_moved.png"));

        bm.EnterDemolishMode();
        yield return new WaitForSecondsRealtime(0.3f);
        Vector3 hp = CellCenter(grid, 47, 43);
        BuildManager.r53PointerOverride = (Vector2)cam.WorldToScreenPoint(hp);
        yield return new WaitForSecondsRealtime(0.35f);
        BuildingInstance inst2 = bm.PickBuildingAtScreen(BuildManager.r53PointerOverride.Value);
        log.AppendLine("demolish pick: " + (inst2 != null ? inst2.name : "null"));
        if (inst2 != null)
        {
            bm.HandleTapInDemolishMode(hp, inst2);
            yield return new WaitForSecondsRealtime(0.5f);
            log.AppendLine("demolish selected: mode=" + bm.IsInDemolishMode);
            CaptureRaw(cam, Path.Combine(dir, "07_demolish_select.png"));
            bm.HandleTapInDemolishMode(hp, inst2);
            yield return new WaitForSecondsRealtime(0.7f);
        }
        log.AppendLine("demolished: " + R53Summary(bm));
        CaptureRaw(cam, Path.Combine(dir, "08_demolished.png"));
        bm.ExitDemolishMode();

        bool undone = bm.Undo();
        yield return new WaitForSecondsRealtime(0.6f);
        log.AppendLine("undo=" + undone + " : " + R53Summary(bm));
        CaptureRaw(cam, Path.Combine(dir, "09_undo_restored.png"));
        bm.SaveLayoutNow();
        yield return new WaitForSecondsRealtime(0.4f);
        bm.ClearIsland();
        yield return new WaitForSecondsRealtime(0.6f);
        log.AppendLine("cleared: " + R53Summary(bm));
        CaptureRaw(cam, Path.Combine(dir, "10_cleared.png"));
        bm.LoadSavedLayout();
        yield return new WaitForSecondsRealtime(0.7f);
        log.AppendLine("loaded: " + R53Summary(bm));
        CaptureRaw(cam, Path.Combine(dir, "11_loaded.png"));
        if (bm.IsInMoveMode) bm.ExitMoveMode();
        if (bm.InBuildMode) gm.RequestEnterNormalMode();
        BuildManager.r53PointerOverride = null;
        File.WriteAllText(Path.Combine(dir, "interact_log.txt"), log.ToString());
        Debug.Log("[R53] interact done\n" + log);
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
