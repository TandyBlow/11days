// R6FountainLab.cs
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using EconomyR3;
using UnityEngine;
using UnityEngine.SceneManagement;

[Serializable]
public class R6FountainPlan
{
    public string outDir;
    public string tag = "run";
    public string layout;
    public bool loadSave;
    public bool reloadOnly;
    public float camX;
    public float camY;
    public float ortho = 1.8f;
    public float progress = 0.25f;
    public int width = 1920;
    public int height = 1080;
    public string probe = "";
    public string cross4 = "";
    public string rotated = "";
    public bool prepareDay3;
    public bool quit = true;
}

/// <summary>喷泉规则取证运行器：-r6fountainplan plan.json，驱动 External 接口并输出截图/逐格判定。</summary>
public class R6FountainLab : MonoBehaviour
{
    private const string PlanArg = "-r6fountainplan";
    private R6FountainPlan plan;
    private BuildManager bm;
    private GridSystem grid;
    private Camera cam;
    private readonly List<object> caseRows = new List<object>();
    private readonly List<object> cellRows = new List<object>();
    private int failures;

    private static string Arg(string key)
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
            if (string.Equals(args[i], key, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
        return null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        string path = Arg(PlanArg);
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;
        var go = new GameObject("[R6FountainLab]");
        DontDestroyOnLoad(go);
        var lab = go.AddComponent<R6FountainLab>();
        lab.plan = JsonUtility.FromJson<R6FountainPlan>(File.ReadAllText(path));
    }

    private IEnumerator Start()
    {
        Application.runInBackground = true;
        Directory.CreateDirectory(plan.outDir);
        if (SceneManager.GetActiveScene().name != "SampleScene")
        {
            if (plan.loadSave) GameManager.ShouldLoadGame = true;
            SceneManager.LoadScene("SampleScene");
            yield return null;
            yield return null;
        }
        float t = 0f;
        while ((GameManager.Instance == null || BuildManager.Instance == null || BuildManager.Instance.GetGrid() == null) && t < 20f)
        {
            t += Time.unscaledDeltaTime;
            yield return null;
        }
        yield return null;
        yield return new WaitForSecondsRealtime(0.8f);
        bm = BuildManager.Instance;
        grid = bm != null ? bm.GetGrid() : null;
        cam = Camera.main;
        if (bm == null || grid == null || cam == null) { Check("scene ready", false, "bm/grid/cam null"); Finish(); yield break; }
        BuildManager.ExternalInputActive = true;

        if (EconomyR3Mode.Enabled && EconomyR3Runtime.Instance != null)
        {
            t = 0f;
            while (EconomyR3Runtime.Instance.engine == null && t < 10f) { t += Time.unscaledDeltaTime; yield return null; }
        }
        if (plan.prepareDay3 && !FreeBuildMode.Active && !plan.reloadOnly)
        {
            EconomyR3Runtime r3rt = EconomyR3Runtime.Instance;
            GameManager gm0 = GameManager.Instance;
            if (r3rt != null && r3rt.engine != null && gm0 != null && r3rt.engine.day < 3)
            {
                gm0.day = 3;
                InvokePrivate(gm0, "StartNewDay");
                yield return null;
                yield return null;
            }
        }
        PrepareScene();
        yield return new WaitForSecondsRealtime(0.35f);
        if (cam != null)
        {
            cam.orthographic = true;
            cam.orthographicSize = plan.ortho;
            cam.transform.position = new Vector3(plan.camX, plan.camY, -10f);
        }
        yield return new WaitForSecondsRealtime(0.2f);
        bool r3 = EconomyR3Mode.Enabled && !FreeBuildMode.Active && EconomyR3Runtime.Instance != null && EconomyR3Runtime.Instance.engine != null;
        Check("mode ready", FreeBuildMode.Active || r3, "freebuild=" + FreeBuildMode.Active + " r3=" + r3 + " day3=" + plan.prepareDay3);

        if (FreeBuildMode.Active && !string.IsNullOrEmpty(plan.layout) && File.Exists(plan.layout))
        {
            bool ok = bm.LoadLayoutPreset(plan.layout);
            grid = bm.GetGrid();
            yield return new WaitForSecondsRealtime(0.45f);
            Check("layout loaded", ok && bm.R58LastRejected == 0, "ok=" + ok + " rejected=" + bm.R58LastRejected + " placed=" + PlacedCount());
        }
        Check("fountain displayed", FountainGridOk(), "placed=" + PlacedCount() + " fountainCells=" + CountFountainCells());

        yield return Shot("01_nogrid.png");
#if UNITY_EDITOR || DEVELOPMENT_BUILD || TOWN_AUDIT_OVERLAY
        BuildAuditOverlay.ForceVisible(true);
        yield return new WaitForSecondsRealtime(0.8f);
        yield return Shot("02_f6.png");
        BuildAuditOverlay.ForceVisible(false);
        yield return new WaitForSecondsRealtime(0.25f);
#else
        Check("f6 overlay compiled", false, "TOWN_AUDIT_OVERLAY missing");
#endif

        if (plan.reloadOnly)
        {
            yield return ReloadChecks(r3);
        }
        else
        {
            yield return RunCases(r3);
        }
        Finish();
        yield return null;
        if (plan.quit)
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit(failures > 0 ? 1 : 0);
#endif
        }
    }

    private void PrepareScene()
    {
        R55TreeOcclusionDirector.Suspended = true;
        R55LabQuiet.Ensure();
        foreach (Day1Composition dc in FindObjectsOfType<Day1Composition>()) dc.enabled = false;
        UIManager ui = UIManager.Instance;
        if (ui != null) ui.HideInGameUI();
        DawnFocusCard dawn = FindObjectOfType<DawnFocusCard>();
        if (dawn != null) dawn.gameObject.SetActive(false);
        HideLife();
        SetClock(plan.progress);
        Camera cam0 = Camera.main;
        if (cam0 != null)
        {
            CameraController cc = cam0.GetComponent<CameraController>();
            if (cc != null) cc.enabled = false;
        }
        BuildingTooltip.Suppressed = true;
        if (!FreeBuildMode.Active) Time.timeScale = 0f;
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
        float p = Mathf.Clamp01(progress);
        DayLighting.ProgressOverride = p;
        DayCycleVisual.ProgressOverride = p;
    }

    private static void InvokePrivate(object target, string method)
    {
        MethodInfo mi = target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic);
        if (mi != null) mi.Invoke(target, null);
    }

    // ───────────── helpers

    private bool IsR3 => EconomyR3Mode.Enabled && !FreeBuildMode.Active && EconomyR3Runtime.Instance != null && EconomyR3Runtime.Instance.engine != null;
    private double FundsNow() { return IsR3 ? EconomyR3Runtime.Instance.engine.funds : (GameManager.Instance != null ? GameManager.Instance.money : 0); }
    private int PlacedCount() { return bm != null ? bm.GetPlacedBuildingsSaveData().Count : -1; }
    private bool CellOccupied(int x, int y) { GridObject c = grid.GetGridObject(x, y); return c != null && c.GetPlacedObject() != null; }
    private BuildingInstance InstAt(int x, int y) { GridObject c = grid.GetGridObject(x, y); return c != null && c.GetPlacedObject() != null ? c.GetPlacedObject().GetInstance() : null; }
    private bool EngineHas(int x, int y) { return IsR3 && EconomyR3Runtime.Instance.engine.BuildingAt(x, y) != null; }
    private bool FountainGridOk()
    {
        int n = CountFountainCells();
        return n > 0 && grid.GetGridObject(31, 52).GetPlacedObject() != null
               && grid.GetGridObject(28, 52).GetPlacedObject() == null;
    }
    private int CountFountainCells()
    {
        int n = 0;
        foreach (PlacedObject po in grid.GetAllPlacedObjects())
        {
            BuildingData d = po != null ? po.GetBuildingData() : null;
            if (FountainZone.IsFountain(d)) n++;
        }
        return n;
    }

    private Vector2 ScreenOfCell(int x, int y)
    {
        Vector3 p0 = grid.GetWorldPosition(x, y);
        Vector3 ex = grid.GetWorldPosition(x + 1, y) - p0;
        Vector3 ey = grid.GetWorldPosition(x, y + 1) - p0;
        Vector3 s = cam.WorldToScreenPoint(p0 + (ex + ey) * 0.5f);
        return new Vector2(s.x, s.y);
    }

    private void PreviewAt(int x, int y)
    {
        bm.ExternalSetPreviewAt(ScreenOfCell(x, y));
    }

    private bool EnsureBuildMode(BuildingData data)
    {
        if (data == null) return false;
        GameManager gm = GameManager.Instance;
        gm.RequestEnterBuildMode(data);
        return bm.InBuildMode && bm.SelectedBuilding == data;
    }

    private string PreviewReason() { return bm.PreviewDenyReason ?? ""; }

    private IEnumerator Shot(string name)
    {
        yield return new WaitForEndOfFrame();
        R55Capture.CaptureRaw(cam, Path.Combine(plan.outDir, name), plan.width, plan.height);
        yield return new WaitForSecondsRealtime(0.06f);
    }

    private void Check(string name, bool ok, string detail)
    {
        if (!ok) failures++;
        caseRows.Add(new Dictionary<string, object> { ["name"] = name, ["ok"] = ok, ["detail"] = detail ?? "" });
    }

    private void AddCase(Dictionary<string, object> row, bool ok)
    {
        row["ok"] = ok;
        if (!ok) failures++;
        caseRows.Add(row);
    }

    // ───────────── traversal

    private IEnumerator Traverse(string probeName, bool reloadMode = false)
    {
        BuildingData probe = bm.FindBuildingData(probeName);
        if (probe == null) { Check("traverse data " + probeName, false, "missing"); yield break; }
        EnsureBuildMode(probe);
        yield return null;
        var cells = new List<Vector2Int>(FountainZone.BoundaryCells);
        cells.AddRange(FountainZone.InteriorCells);
        cells.Sort((a, b) => a.y != b.y ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x));
        int okB = 0, expB = 0, okI = 0, expI = 0, occB = 0;
        foreach (Vector2Int c in cells)
        {
            bool interior = FountainZone.IsInteriorCell(c.x, c.y);
            PreviewAt(c.x, c.y);
            yield return null;
            bool can = bm.PreviewCanBuild;
            string reason = PreviewReason();
            Vector2Int pc = bm.PreviewCell;
            bool cellOk = pc.x == c.x && pc.y == c.y;
            bool occupied = reloadMode && !interior && !can && reason == "这里已经有建筑";
            bool ok = cellOk && (interior ? (!can && reason == FountainZone.DenyReason) : (can || occupied));
            if (interior) { expI++; if (ok) okI++; } else { expB++; if (ok) okB++; if (occupied) occB++; }
            if (!ok) Check("traverse " + c.x + "," + c.y, false, "can=" + can + " reason=" + reason + " pc=" + pc.x + "," + pc.y);
            cellRows.Add(new Dictionary<string, object>
            {
                ["x"] = c.x, ["y"] = c.y, ["cls"] = interior ? "interior" : "boundary",
                ["previewX"] = pc.x, ["previewY"] = pc.y, ["canBuild"] = can, ["reason"] = reason, ["ok"] = ok,
                ["occupied"] = occupied, ["probe"] = probeName,
            });
        }
        AddCase(new Dictionary<string, object>
        {
            ["name"] = "traverse_all",
            ["data"] = probeName,
            ["boundaryOk"] = okB, ["boundaryTotal"] = expB,
            ["interiorOk"] = okI, ["interiorTotal"] = expI,
            ["detail"] = "probe=" + probeName + " boundary " + okB + "/" + expB + " (occupied " + occB + ") interior " + okI + "/" + expI,
            ["occupiedBoundary"] = occB,
        }, okB == expB && okI == expI);
        var sb = new StringBuilder("x,y,class,previewX,previewY,canBuild,reason,ok,probe\n");
        foreach (object o in cellRows)
        {
            var r = (Dictionary<string, object>)o;
            sb.Append(r["x"]).Append(',').Append(r["y"]).Append(',').Append(r["cls"]).Append(',')
              .Append(r["previewX"]).Append(',').Append(r["previewY"]).Append(',')
              .Append(r["canBuild"]).Append(',').Append(r["reason"]).Append(',')
              .Append(r["ok"]).Append(',').Append(r["probe"]).Append('\n');
        }
        File.WriteAllText(Path.Combine(plan.outDir, "fountain_cells_decision_" + plan.tag + ".csv"), sb.ToString(), new UTF8Encoding(false));
    }

    // ───────────── main test cases

    private IEnumerator RunCases(bool r3)
    {
        string probeName = !string.IsNullOrEmpty(plan.probe) ? plan.probe : (FreeBuildMode.Active ? "r58_tree_maple_1x1" : "lamp");
        string crossName = !string.IsNullOrEmpty(plan.cross4) ? plan.cross4 : (FreeBuildMode.Active ? "r59_flower_vine_cabin" : "harbor_hut");
        string rotName = !string.IsNullOrEmpty(plan.rotated) ? plan.rotated : (FreeBuildMode.Active ? "r59_color_terrace" : "");
        string roadName = FreeBuildMode.Active ? "Road_01" : "road";
        BuildingData probe = bm.FindBuildingData(probeName);
        BuildingData cross = bm.FindBuildingData(crossName);
        BuildingData rot = string.IsNullOrEmpty(rotName) ? null : bm.FindBuildingData(rotName);
        BuildingData road = bm.FindBuildingData(roadName);
        Check("data probe " + probeName, probe != null, "");
        Check("data cross " + crossName, cross != null, "");
        if (probe == null || cross == null) yield break;

        yield return Traverse(probeName);

        const int Ax = 28, Ay = 58;   // 边界格（放置/移动/拆除样本）
        const int Bx = 27, By = 58;   // 边界格（连续建造样本）
        const int Dx = 29, Dy = 58;   // 边界格（移动/拆除重建样本）
        const int Ix = 30, Iy = 53;   // 内圈格
        const int I2x = 30, I2y = 54; // 内圈格（一格向内）

        // 1) 边界合法：预览 + 确认
        EnsureBuildMode(probe);
        yield return null;
        PreviewAt(Ax, Ay);
        yield return null;
        {
            bool can = bm.PreviewCanBuild; string why = PreviewReason();
            Vector2Int pc = bm.PreviewCell;
            yield return Shot("03_preview_boundary_legal.png");
            int c0 = PlacedCount(); double f0 = FundsNow();
            bool placed = bm.ExternalConfirmPlacement(false);
            yield return null;
            int c1 = PlacedCount(); double f1 = FundsNow();
            bool occ = CellOccupied(Ax, Ay) && (!r3 || EngineHas(Ax, Ay));
            bool ok = can && pc.x == Ax && pc.y == Ay && placed && occ && c1 == c0 + 1;
            if (r3) ok = ok && f1 < f0 - 1e-6;
            AddCase(new Dictionary<string, object>
            {
                ["name"] = "boundary_legal_confirm", ["data"] = probeName, ["anchor"] = Ax + "," + Ay,
                ["footprint"] = probe.width + "x" + probe.height, ["previewX"] = pc.x, ["previewY"] = pc.y,
                ["canBuild"] = can, ["reason"] = why, ["placed"] = placed, ["occupied"] = occ,
                ["countBefore"] = c0, ["countAfter"] = c1, ["fundsBefore"] = Math.Round(f0, 4), ["fundsAfter"] = Math.Round(f1, 4),
            }, ok);
            yield return Shot("04_after_boundary_placed.png");
        }

        // 2) 连续建造：边界可建，向内一格拒绝且不扣费
        {
            EnsureBuildMode(probe);
            yield return null;
            PreviewAt(Bx, By);
            yield return null;
            bool canB = bm.PreviewCanBuild; string whyB = PreviewReason();
            int c0 = PlacedCount(); double f0 = FundsNow();
            bool placed = bm.ExternalConfirmPlacement(true);
            yield return null;
            int c1 = PlacedCount(); double f1 = FundsNow();
            EnsureBuildMode(probe);
            yield return null;
            PreviewAt(I2x, I2y);
            yield return null;
            bool canI = bm.PreviewCanBuild; string whyI = PreviewReason();
            Vector2Int pcI = bm.PreviewCell;
            yield return Shot("05_continuous_interior_fail.png");
            double f2 = FundsNow();
            bool placedI = bm.ExternalConfirmPlacement(true);
            yield return null;
            int c2 = PlacedCount(); double f3 = FundsNow();
            bool ok = canB && placed && CellOccupied(Bx, By) && !canI && whyI == FountainZone.DenyReason
                      && pcI.x == I2x && pcI.y == I2y && !placedI && c2 == c1 && Math.Abs(f3 - f2) < 1e-6 && Math.Abs(f1 - f2) < 1e-6;
            AddCase(new Dictionary<string, object>
            {
                ["name"] = "continuous_boundary_ok_interior_fail", ["data"] = probeName,
                ["anchorBoundary"] = Bx + "," + By, ["canBoundary"] = canB, ["placedBoundary"] = placed,
                ["anchorInterior"] = I2x + "," + I2y, ["canInterior"] = canI, ["reasonInterior"] = whyI,
                ["placedInterior"] = placedI, ["counts"] = c0 + "," + c1 + "," + c2,
                ["funds"] = Math.Round(f0, 4) + "," + Math.Round(f1, 4) + "," + Math.Round(f2, 4) + "," + Math.Round(f3, 4),
            }, ok);
        }

        // 3) 锚点在池外但占地跨入内圈
        {
            EnsureBuildMode(cross);
            yield return null;
            PreviewAt(26, 53);
            yield return null;
            bool can = bm.PreviewCanBuild; string why = PreviewReason();
            Vector2Int pc = bm.PreviewCell;
            yield return Shot("06_fail_anchor_outside_crossing.png");
            int c0 = PlacedCount(); double f0 = FundsNow();
            bool placed = bm.ExternalConfirmPlacement(false);
            yield return null;
            int c1 = PlacedCount(); double f1 = FundsNow();
            bool ok = pc.x == 26 && pc.y == 53 && !can && why == FountainZone.DenyReason && !placed && c1 == c0 && Math.Abs(f1 - f0) < 1e-6;
            AddCase(new Dictionary<string, object>
            {
                ["name"] = "anchor_outside_crossing_fail", ["data"] = crossName, ["anchor"] = "26,53",
                ["footprint"] = cross.width + "x" + cross.height, ["previewX"] = pc.x, ["previewY"] = pc.y,
                ["canBuild"] = can, ["reason"] = why, ["placed"] = placed,
                ["countBefore"] = c0, ["countAfter"] = c1, ["fundsBefore"] = Math.Round(f0, 4), ["fundsAfter"] = Math.Round(f1, 4),
            }, ok);
        }

        // 4) 旋转后跨入内圈（需要带占地交换的朝向建筑）
        if (rot != null)
        {
            EnsureBuildMode(rot);
            yield return null;
            PreviewAt(26, 48);
            yield return null;
            bool can0 = bm.PreviewCanBuild; string why0 = PreviewReason();
            Vector2Int fp0 = R56Storefront.Footprint(rot, 0);
            yield return Shot("07_rotated_legal_preview.png");
            bm.ExternalRotatePreview();
            yield return null;
            PreviewAt(26, 48);
            yield return null;
            bool can1 = bm.PreviewCanBuild; string why1 = PreviewReason();
            Vector2Int fp1 = R56Storefront.Footprint(rot, 1);
            yield return Shot("08_rotated_crossing_fail.png");
            int c0 = PlacedCount(); double f0 = FundsNow();
            bool placed = bm.ExternalConfirmPlacement(false);
            yield return null;
            int c1 = PlacedCount(); double f1 = FundsNow();
            bool ok = can0 && fp0 == new Vector2Int(6, 4) && !can1 && fp1 == new Vector2Int(4, 6)
                      && why1 == FountainZone.DenyReason && !placed && c1 == c0 && Math.Abs(f1 - f0) < 1e-6;
            AddCase(new Dictionary<string, object>
            {
                ["name"] = "rotated_crossing_fail", ["data"] = rotName, ["anchor"] = "26,48",
                ["fpUnrotated"] = fp0.x + "x" + fp0.y, ["fpRotated"] = fp1.x + "x" + fp1.y,
                ["canUnrotated"] = can0, ["reasonUnrotated"] = why0,
                ["canRotated"] = can1, ["reasonRotated"] = why1, ["placed"] = placed,
                ["countBefore"] = c0, ["countAfter"] = c1,
            }, ok);
            bm.ExternalRotatePreview();
            yield return null;
        }
        else
        {
            Check("rotated_crossing_fail", true, "skipped: mode has no footprint-swap building");
        }

        // 5) 其他限制与喷泉限制区分：已占用格 / 越界或地形
        {
            EnsureBuildMode(probe);
            yield return null;
            PreviewAt(Ax, Ay);
            yield return null;
            bool canOcc = bm.PreviewCanBuild; string whyOcc = PreviewReason();
            PreviewAt(0, 0);
            yield return null;
            bool canTerrain = bm.PreviewCanBuild; string whyTerrain = PreviewReason();
            Vector2Int pcT = bm.PreviewCell;
            AddCase(new Dictionary<string, object>
            {
                ["name"] = "other_limits_distinct", ["data"] = probeName,
                ["occupiedAnchor"] = Ax + "," + Ay, ["occupiedCanBuild"] = canOcc, ["occupiedReason"] = whyOcc,
                ["terrainAnchor"] = pcT.x + "," + pcT.y, ["terrainCanBuild"] = canTerrain, ["terrainReason"] = whyTerrain,
            }, !canOcc && whyOcc == "这里已经有建筑" && !canTerrain && whyTerrain != FountainZone.DenyReason && whyTerrain.Length > 0);
        }

        // 6) 移动进内圈失败 + 取消复原
        BuildingInstance inst = InstAt(Ax, Ay);
        Check("move instance at A", inst != null, inst != null ? inst.name : "null");
        if (inst != null)
        {
            gmNormal();
            bm.EnterMoveMode();
            yield return null;
            bool began = bm.ExternalBeginCarry(inst, ScreenOfCell(Ax, Ay));
            yield return null;
            bm.ExternalUpdateCarry(ScreenOfCell(Ix, Iy));
            yield return null;
            Vector2Int target = bm.CarriedTarget;
            bool can = bm.PreviewCanBuild; string why = PreviewReason();
            yield return Shot("09_move_into_interior_fail.png");
            bm.ExternalCancelCarry();
            yield return null;
            bool back = InstAt(Ax, Ay) == inst && CellOccupied(Ax, Ay);
            yield return Shot("10_move_cancel_restored.png");
            AddCase(new Dictionary<string, object>
            {
                ["name"] = "move_into_interior_fail_cancel", ["data"] = probeName,
                ["from"] = Ax + "," + Ay, ["target"] = target.x + "," + target.y,
                ["beganCarry"] = began, ["canBuild"] = can, ["reason"] = why,
                ["restored"] = back,
            }, began && target.x == Ix && target.y == Iy && !can && why == FountainZone.DenyReason && back);

            // 7) 移动到另一边界格成功
            gmNormal();
            bm.EnterMoveMode();
            yield return null;
            bool began2 = bm.ExternalBeginCarry(inst, ScreenOfCell(Ax, Ay));
            yield return null;
            bm.ExternalUpdateCarry(ScreenOfCell(Dx, Dy));
            yield return null;
            Vector2Int target2 = bm.CarriedTarget;
            bool can2 = bm.PreviewCanBuild; string why2 = PreviewReason();
            yield return Shot("11_move_to_boundary_preview.png");
            bool committed = can2 && bm.ExternalCommitCarry();
            yield return null;
            bool atD = InstAt(Dx, Dy) == inst && !CellOccupied(Ax, Ay);
            AddCase(new Dictionary<string, object>
            {
                ["name"] = "move_to_boundary_ok", ["data"] = probeName,
                ["from"] = Ax + "," + Ay, ["target"] = target2.x + "," + target2.y,
                ["beganCarry"] = began2, ["canBuild"] = can2, ["reason"] = why2,
                ["committed"] = committed, ["atTarget"] = atD,
            }, began2 && target2.x == Dx && target2.y == Dy && can2 && committed && atD);

            // 8) 拆除 + 原地重建
            int c0 = PlacedCount(); double f0 = FundsNow();
            bool demolished = bm.ExternalDemolishBuilding(inst);
            yield return null;
            int c1 = PlacedCount(); double f1 = FundsNow();
            bool cleared = !CellOccupied(Dx, Dy) && (!r3 || !EngineHas(Dx, Dy));
            yield return Shot("12_demolished.png");
            EnsureBuildMode(probe);
            yield return null;
            PreviewAt(Dx, Dy);
            yield return null;
            bool canR = bm.PreviewCanBuild; string whyR = PreviewReason();
            bool rebuilt = bm.ExternalConfirmPlacement(false);
            yield return null;
            int c2 = PlacedCount(); double f2 = FundsNow();
            bool occD = CellOccupied(Dx, Dy) && (!r3 || EngineHas(Dx, Dy));
            yield return Shot("13_rebuilt.png");
            bool ok = demolished && cleared && c1 == c0 - 1 && canR && rebuilt && occD && c2 == c1 + 1;
            if (r3) ok = ok && f1 > f0 && f2 < f1;
            AddCase(new Dictionary<string, object>
            {
                ["name"] = "demolish_rebuild", ["data"] = probeName, ["anchor"] = Dx + "," + Dy,
                ["demolished"] = demolished, ["cleared"] = cleared, ["canRebuild"] = canR, ["reasonRebuild"] = whyR,
                ["rebuilt"] = rebuilt, ["occupiedAfter"] = occD,
                ["counts"] = c0 + "," + c1 + "," + c2,
                ["funds"] = Math.Round(f0, 4) + "," + Math.Round(f1, 4) + "," + Math.Round(f2, 4),
            }, ok);
        }

        // 9) 道路整段提交：贴边 2x2 成功、跨内圈 2x2 拒绝并给出原因
        if (road != null)
        {
            gmNormal();
            EnsureBuildMode(road);
            yield return null;
            int c0 = PlacedCount(); double f0 = FundsNow();
            var cells = new List<Vector2Int> { new Vector2Int(29, 51), new Vector2Int(30, 51) };
            string deny; int failedIndex;
            int placed = bm.ExternalCommitRoadPath(cells, out deny, out failedIndex);
            yield return null;
            int c1 = PlacedCount(); double f1 = FundsNow();
            bool roadAt = CellOccupied(29, 51) && CellOccupied(30, 52);
            bool interiorSafe = grid.GetGridObject(31, 52).GetPlacedObject() != null
                                && FountainZone.IsFountain(grid.GetGridObject(31, 52).GetPlacedObject().GetBuildingData())
                                && !(grid.GetGridObject(31, 52).GetPlacedObject().GetBuildingData().buildingType == BuildingType.Road);
            yield return Shot("14_road_batch_partial.png");
            bool ok = placed == 1 && failedIndex == 1 && deny == FountainZone.DenyReason && roadAt && interiorSafe && c1 == c0 + 1;
            AddCase(new Dictionary<string, object>
            {
                ["name"] = "road_batch_partial_reject", ["data"] = roadName,
                ["cells"] = "(29,51)+(30,51)", ["placed"] = placed, ["failedIndex"] = failedIndex,
                ["denyReason"] = deny ?? "", ["roadAt29_51"] = roadAt, ["interiorSafe"] = interiorSafe,
                ["countBefore"] = c0, ["countAfter"] = c1, ["fundsBefore"] = Math.Round(f0, 4), ["fundsAfter"] = Math.Round(f1, 4),
            }, ok);
            bm.ExternalCancelBuild();
            yield return null;
        }
        else Check("data road " + roadName, false, "missing");

        // 收尾：回到 Normal 并存盘（隔离 -savedir）
        gmNormal();
        bm.ExternalCancelBuild();
        yield return null;
        GameManager gm = GameManager.Instance;
        if (gm != null)
        {
            if (r3) { gm.RequestEnterNormalMode(); yield return null; gm.SaveGameState(); }
            else bm.SaveLayoutNow();
        }
        yield return new WaitForSecondsRealtime(0.45f);
        Check("saved", PlacedCount() > 0, "placed=" + PlacedCount() + " freebuild=" + FreeBuildMode.Active + " r3=" + r3);
    }

    private void gmNormal()
    {
        GameManager gm = GameManager.Instance;
        if (gm != null && gm.CurrentState != GameState.Normal) gm.RequestEnterNormalMode();
    }

    // ───────────── reload / restart comparison

    private IEnumerator ReloadChecks(bool r3)
    {
        Check("reload fountain displayed", FountainGridOk(), "placed=" + PlacedCount() + " fountainCells=" + CountFountainCells());
        string probeName = !string.IsNullOrEmpty(plan.probe) ? plan.probe : (FreeBuildMode.Active ? "r58_tree_maple_1x1" : "lamp");
        // 重启后：边界样本保留、内圈零侵入
        var saved = bm.GetPlacedBuildingsSaveData();
        bool hasBoundary = false, hasRoad = false, interiorIntrusion = false;
        foreach (BuildingSaveData s in saved)
        {
            BuildingData d = bm.FindBuildingData(s.buildingName);
            if (d == null) continue;
            Vector2Int fp = R56Storefront.Footprint(d, s.rotation);
            if (!FountainZone.IsFountain(d) && FountainZone.HitsInterior(s.gridX, s.gridY, fp.x, fp.y)) interiorIntrusion = true;
            if (s.buildingName.StartsWith("r58_tree_maple") || s.buildingName == "lamp")
            {
                if (s.gridX == 29 && s.gridY == 58) hasBoundary = true;
            }
            if (d.buildingType == BuildingType.Road && s.gridX == 29 && s.gridY == 51) hasRoad = true;
        }
        Check("reload boundary sample kept", hasBoundary, "saved=" + saved.Count);
        Check("reload road kept", hasRoad, "saved=" + saved.Count);
        Check("reload no interior intrusion", !interiorIntrusion, "saved=" + saved.Count);

        // 再读一次存档（重复读档）：自由建造 LoadLayoutPreset；正式 R3 通过引擎状态重载已在启动完成
        if (FreeBuildMode.Active && !string.IsNullOrEmpty(plan.layout) && File.Exists(plan.layout))
        {
            bool ok2 = bm.LoadLayoutPreset(plan.layout);
            grid = bm.GetGrid();
            yield return new WaitForSecondsRealtime(0.35f);
            Check("reload repeated load", ok2 && bm.R58LastRejected == 0 && FountainGridOk(),
                "ok=" + ok2 + " rejected=" + bm.R58LastRejected + " placed=" + PlacedCount());
        }
        yield return Traverse(probeName, true);
        yield return Shot("reload_after_restart.png");
    }

    // ───────────── report

    private void Finish()
    {
        var placedRows = new List<object>();
        if (bm != null)
        {
            foreach (BuildingSaveData s in bm.GetPlacedBuildingsSaveData())
                placedRows.Add(new Dictionary<string, object> { ["name"] = s.buildingName, ["x"] = s.gridX, ["y"] = s.gridY, ["rotation"] = s.rotation });
        }
        var rep = new Dictionary<string, object>
        {
            ["schema"] = "r6-fountain-lab-1",
            ["tag"] = plan.tag,
            ["mode"] = FreeBuildMode.Active ? "freebuild_lab" : (EconomyR3Mode.Enabled ? "formal_r3" : "legacy"),
            ["formalR3"] = EconomyR3Mode.Enabled && !FreeBuildMode.Active,
            ["reloadOnly"] = plan.reloadOnly,
            ["camera"] = new Dictionary<string, object> { ["camX"] = plan.camX, ["camY"] = plan.camY, ["ortho"] = plan.ortho, ["width"] = plan.width, ["height"] = plan.height, ["progress"] = plan.progress },
            ["checksFailed"] = failures,
            ["cases"] = caseRows,
            ["cells"] = cellRows,
            ["placed"] = placedRows,
            ["args"] = string.Join(" ", Environment.GetCommandLineArgs()),
        };
        try
        {
            File.WriteAllText(Path.Combine(plan.outDir, "_fountain_report_" + plan.tag + ".json"), ER3Json.Write(rep, true), new UTF8Encoding(false));
            File.WriteAllText(Path.Combine(plan.outDir, "_done.txt"), DateTime.Now.ToString("o"));
        }
        catch (Exception e) { Debug.LogError("[R6FountainLab] write report failed: " + e); }
        Debug.Log("[R6FountainLab] done tag=" + plan.tag + " failures=" + failures + " cases=" + caseRows.Count + " cells=" + cellRows.Count);
    }
}
