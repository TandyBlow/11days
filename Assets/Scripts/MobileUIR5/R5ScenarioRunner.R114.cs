using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using EconomyR3;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MobileUIR5
{
    // R114 全目录视觉对齐证据：每栋建筑在真实 SampleScene 网格上单独摆放并截图（带/不带网格叠加）。
    public partial class R5ScenarioRunner
    {
        private int r114StageX = -1, r114StageY = -1;
        private GameObject r114LastGo;
        private int r114LastX, r114LastY, r114LastW, r114LastH;

        private IEnumerator R114Shot(string path)
        {
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            try { if (File.Exists(path)) File.Delete(path); } catch { }
            ScreenCapture.CaptureScreenshot(path);
            yield return null;
            yield return new WaitForEndOfFrame();
            float t = Time.unscaledTime;
            while (!File.Exists(path) && Time.unscaledTime - t < 3f) { yield return null; yield return new WaitForEndOfFrame(); }
            yield return null;
        }

        private void R114HideOtherCanvases(Canvas mine)
        {
            foreach (Canvas c in FindObjectsOfType<Canvas>(true))
                if (c != null && c != mine) c.enabled = false;
            if (R5MobileUI.Instance != null && R5MobileUI.Instance.gameObject != null)
            {
                // 只停渲染，保留场景运行时状态
                Canvas[] cs = R5MobileUI.Instance.GetComponentsInChildren<Canvas>(true);
                foreach (Canvas c in cs) if (c != null) c.enabled = false;
            }
        }

        private bool R114FindStage(GridSystem grid, ER3Engine e, out int x0, out int y0)
        {
            x0 = y0 = -1;
            if (grid == null || e == null || e.cells == null) return false;
            int best = int.MaxValue;
            for (int y = 4; y <= grid.height - 11; y++)
            {
                for (int x = 4; x <= grid.width - 11; x++)
                {
                    bool ok = true;
                    for (int yy = y; yy < y + 10 && ok; yy++)
                        for (int xx = x; xx < x + 10; xx++)
                        {
                            GridObject go = grid.GetGridObject(xx, yy);
                            if (go == null || !go.isBuildable || e.cells[yy * e.w + xx] != ER3Map.LAND) { ok = false; break; }
                        }
                    if (!ok) continue;
                    int d = Mathf.Abs(x - 30) + Mathf.Abs(y - 45);
                    if (d < best) { best = d; x0 = x; y0 = y; }
                }
            }
            return x0 >= 0;
        }

        private void R114ClearStage(GridSystem grid)
        {
            if (r114LastGo != null)
            {
                Destroy(r114LastGo);
                r114LastGo = null;
            }
            if (grid != null && r114LastW > 0 && r114LastH > 0)
                grid.ClearObjectArea(r114LastX, r114LastY, r114LastW, r114LastH);
            r114LastW = r114LastH = 0;
        }

        private string R114FitKey(R114VisualFit.Entry e, int orient)
        {
            if (e == null) return "-";
            return orient == 1
                ? string.Format("s={0:0.###} dx={1:0.####} dy={2:0.####} raw={3}x{4}", e.scale1, e.dx1, e.dy1, e.rawW1, e.rawH1)
                : string.Format("s={0:0.###} dx={1:0.####} dy={2:0.####} raw={3}x{4}", e.scale, e.dx, e.dy, e.rawW, e.rawH);
        }

        private IEnumerator RunR114Catalog()
        {
            yield return WaitActive(30f);
            if (cam == null) cam = Camera.main;
            yield return WaitReal(0.4f);
            if (ui != null && ui.dayIntro.Visible) { ui.dayIntro.Skip(); yield return WaitReal(0.4f); }
            R61SetLighting(0.30f);
            GameManager gm = GameManager.Instance;
            BuildManager bm = BuildManager.Instance;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            if (gm == null || bm == null || r3 == null || r3.engine == null)
            {
                Check("r114 runtime", false, "gm/bm/r3 missing");
                yield break;
            }
            Check("r114 formal", EconomyR3Mode.Enabled, "r3=" + EconomyR3Mode.Enabled);
            Time.timeScale = 0f;

            // 构建正式目录（配置枚举 96 个去重 ID + NG+ 真版本）
            BuildingDatabase db = R114Catalog.Database;
            List<R114Catalog.Item> items = R114Catalog.All();
            int normalN = 0, trueN = 0;
            foreach (R114Catalog.Item it in items) { if (it.isTrue) trueN++; else normalN++; }
            Check("r114 catalog 96+48", normalN == 96 && trueN == 48, "normal=" + normalN + " true=" + trueN + " all=" + items.Count);

            R114InspectOverlay overlay = R114InspectOverlay.Create();
            R114HideOtherCanvases(overlay.OverlayCanvas);

            // 清空初始布局，保留真实地形/网格/正式场景
            bm.LoadBuildingsFromSave(new List<BuildingSaveData>());
            yield return null;
            GridSystem grid = bm.GetGrid();
            ER3Engine eng = r3.engine;
            int sx, sy;
            if (!R114FindStage(grid, eng, out sx, out sy))
            {
                Check("r114 stage 10x10 land", false);
                yield break;
            }
            r114StageX = sx; r114StageY = sy;
            Check("r114 stage 10x10 land", true, "at " + sx + "," + sy);

            string gridDir = Path.Combine(outDir, "r114_grid");
            string cleanDir = Path.Combine(outDir, "r114_clean");
            Directory.CreateDirectory(gridDir);
            Directory.CreateDirectory(cleanDir);
            var rows = new List<object>();
            int shots = 0, failures = 0, fitOn = 0, overlayApplied = 0;

            foreach (R114Catalog.Item it in items)
            {
                BuildingData data = R114Catalog.DataFor(it);
                if (data == null || data.prefab == null)
                {
                    failures++;
                    Check("r114 data " + it.id, false, "missing data/prefab true=" + it.isTrue);
                    continue;
                }
                R56Storefront tmpl = data.prefab.GetComponent<R56Storefront>();
                R61Decoration decTmpl = data.prefab.GetComponent<R61Decoration>();
                R55Orientable orientTmpl = data.prefab.GetComponent<R55Orientable>();
                bool isR61 = it.kind == "r61";
                var states = new List<int>();
                if (it.isTrue)
                {
                    states.Add(0);
                }
                else if (tmpl != null && !isR61)
                {
                    int vc = Mathf.Max(1, tmpl.variantCount);
                    for (int v = 0; v < vc; v++)
                        for (int o = 0; o < 2; o++) states.Add(o + 2 * v);
                }
                else if (isR61)
                {
                    bool swap = tmpl != null && tmpl.r59SwapFootprint;
                    bool tile = decTmpl != null && decTmpl.autotile;
                    states.Add(0);
                    if (swap || tile) states.Add(1);
                }
                else
                {
                    states.Add(0);
                    if (orientTmpl != null) states.Add(1);
                }
                foreach (int state in states)
                {
                    int orient = state & 1;
                    int variant = state >> 1;
                    R114ClearStage(grid);
                    yield return null;
                    Vector2Int fp;
                    if (tmpl != null && !isR61) fp = R56Storefront.Footprint(data, state);
                    else if (isR61) fp = R56Storefront.Footprint(data, state);
                    else fp = new Vector2Int(data.width, data.height);
                    int ox = sx + (10 - fp.x) / 2;
                    int oy = sy + (10 - fp.y) / 2;
                    Vector3 pos = grid.GetWorldPosition(ox, oy);
                    GameObject go = Instantiate(data.prefab, pos, Quaternion.identity, bm.buildingParent);
                    BuildingInstance inst = go.GetComponent<BuildingInstance>();
                    if (inst == null) { failures++; Check("r114 inst " + it.id, false); Destroy(go); continue; }
                    inst.Er3Init(data, 0);
                    R56Storefront store = go.GetComponent<R56Storefront>();
                    if (store != null) store.SetState(state);
                    else if (orientTmpl != null && go.GetComponent<R55Orientable>() != null) go.GetComponent<R55Orientable>().SetState(orient);
                    grid.PlaceObjectOnArea(ox, oy, fp.x, fp.y, new PlacedObject(data, ox, oy, inst));
                    R61Decoration dec = go.GetComponent<R61Decoration>();
                    if (dec != null)
                    {
                        if (store == null) dec.ApplyState(orient);
                        else store.SetState(state);
                    }
                    if (orientTmpl != null && go.GetComponent<R55Orientable>() != null) go.GetComponent<R55Orientable>().SetState(orient);
                    R114VisualFit fit = go.GetComponent<R114VisualFit>();
                    if (fit == null) fit = R114VisualFit.Ensure(go, data);
                    fit.ApplyNow();
                    Transform bub = go.transform.Find("InteractionBubble");
                    if (bub != null) bub.gameObject.SetActive(false);
                    inst.enabled = false;
                    foreach (Behaviour b in go.GetComponentsInChildren<Behaviour>(true))
                    {
                        if (b == null || b == fit || b == store || b == dec) continue;
                        if (b is BuildingBurnFlicker || b is BuildingFade || b is WindSway || b is R61LayerAnimator) b.enabled = false;
                    }
                    SpriteRenderer sr = go.GetComponent<SpriteRenderer>();
                    BoxCollider box = go.GetComponent<BoxCollider>();
                    if (sr == null || sr.sprite == null) { failures++; Check("r114 sprite " + it.id, false); Destroy(go); continue; }
                    yield return null;

                    // 相机框住占地、参考圈与建筑贴图
                    Vector3 p0 = grid.GetWorldPosition(ox - 1, oy - 1);
                    Vector3 p1 = grid.GetWorldPosition(ox + fp.x + 1, oy - 1);
                    Vector3 p2 = grid.GetWorldPosition(ox + fp.x + 1, oy + fp.y + 1);
                    Vector3 p3 = grid.GetWorldPosition(ox - 1, oy + fp.y + 1);
                    Bounds sb = sr.bounds;
                    float minX = Mathf.Min(Mathf.Min(p0.x, p1.x), Mathf.Min(p2.x, p3.x));
                    float maxX = Mathf.Max(Mathf.Max(p0.x, p1.x), Mathf.Max(p2.x, p3.x));
                    float minY = Mathf.Min(Mathf.Min(p0.y, p1.y), Mathf.Min(p2.y, p3.y), sb.min.y);
                    float maxY = Mathf.Max(Mathf.Max(p0.y, p1.y), Mathf.Max(p2.y, p3.y), sb.max.y);
                    float cx = (minX + maxX) * 0.5f, cy = (minY + maxY) * 0.5f;
                    float aspect = Screen.width > 0 && Screen.height > 0 ? (float)Screen.width / Screen.height : 16f / 9f;
                    float ortho = Mathf.Max((maxX - minX) * 0.5f / aspect, (maxY - minY) * 0.5f) * 1.12f;
                    cam.orthographic = true;
                    cam.transform.position = new Vector3(cx, cy, -10f);
                    cam.transform.rotation = Quaternion.identity;
                    cam.orthographicSize = Mathf.Max(0.8f, ortho);

                    int stateNow = state;
                    string cap = string.Format("{0} {1}{2} {3}×{4} 朝{5} 变{6}",
                        it.id, it.isTrue ? "NG+" : "", it.isTrue ? "(真版本)" : "",
                        fp.x, fp.y, orient, variant);
                    string statusNote = R114VisualFit.FitDisabled ? "对照模式 -r114fitoff" :
                        string.Format("配置: {0} {1}", R114VisualFit.TryEntry(data.name) != null ? R114VisualFit.TryEntry(data.name).status : "-", R114FitKey(R114VisualFit.TryEntry(data.name), orient));
                    overlay.Show(inst, data, stateNow, ox, oy, fp.x, fp.y, cap, statusNote);
                    yield return null;
                    yield return null;
                    yield return WaitReal(0.08f);
                    string shortId = string.Format("{0}{1}_o{2}_v{3}", it.id, it.isTrue ? "_T" : "", orient, variant);
                    string gpath = Path.Combine(gridDir, shortId + "_grid.png");
                    yield return R114Shot(gpath);
                    overlay.Hide();
                    yield return null;
                    yield return null;
                    yield return WaitReal(0.05f);
                    string cpath = Path.Combine(cleanDir, shortId + "_clean.png");
                    yield return R114Shot(cpath);
                    if (!File.Exists(gpath) || !File.Exists(cpath))
                    {
                        failures++;
                        Check("r114 shot " + shortId, false, "missing png");
                    }
                    shots++;
                    if (!R114VisualFit.FitDisabled) fitOn++;
                    if (sr.sprite.name.EndsWith("_r114")) overlayApplied++;
                    var row = new Dictionary<string, object>
                    {
                        ["id"] = it.id, ["displayId"] = R114Catalog.DisplayId(it), ["name"] = data.buildingName,
                        ["category"] = it.category, ["categoryLabel"] = it.categoryLabel, ["kind"] = it.kind,
                        ["isTrue"] = it.isTrue, ["status"] = R114VisualFit.TryEntry(data.name) != null ? R114VisualFit.TryEntry(data.name).status : null,
                        ["state"] = state, ["orient"] = orient, ["variant"] = variant,
                        ["logicalW"] = data.width, ["logicalH"] = data.height, ["occW"] = fp.x, ["occH"] = fp.y,
                        ["fitKey"] = R114FitKey(R114VisualFit.TryEntry(data.name), orient),
                        ["fitDisabled"] = R114VisualFit.FitDisabled,
                        ["sprite"] = sr.sprite.name, ["spriteBounds"] = new[] { sb.size.x, sb.size.y },
                        ["colliderWorldW"] = box != null ? box.size.x * 0.2f : 0f,
                        ["colliderCenterY"] = box != null ? box.center.y * 0.2f : 0f,
                        ["expectedFootprintW"] = (fp.x + fp.y) * 0.2f * 1.41421356f * 0.5f,
                        ["gridPng"] = "r114_grid/" + shortId + "_grid.png",
                        ["cleanPng"] = "r114_clean/" + shortId + "_clean.png",
                        ["tile"] = dec != null && dec.autotile,
                    };
                    rows.Add(row);
                    r114LastGo = go;
                    r114LastX = ox; r114LastY = oy; r114LastW = fp.x; r114LastH = fp.y;
                }
            }
            R114ClearStage(grid);
            overlay.Hide();
            R61SetLighting(-1f);
            R114HideOtherCanvases(overlay.OverlayCanvas);
            string reportPath = Path.Combine(outDir, "r114_catalog_shots.json");
            var report = new Dictionary<string, object>
            {
                ["schema"] = "r114-catalog-shots-1",
                ["fitDisabled"] = R114VisualFit.FitDisabled,
                ["stage"] = new[] { sx, sy },
                ["normalItems"] = normalN, ["trueItems"] = trueN,
                ["shots"] = shots, ["failures"] = failures, ["fitOnShots"] = fitOn, ["fittedSprites"] = overlayApplied,
                ["rows"] = rows,
            };
            File.WriteAllText(reportPath, MiniJson(report), new UTF8Encoding(false));
            Check("r114 catalog shots written", File.Exists(reportPath) && shots >= 190 && failures == 0,
                "shots=" + shots + " failures=" + failures + " fitted=" + overlayApplied);
        }

        private void R114HideAllCanvases()
        {
            foreach (Canvas c in FindObjectsOfType<Canvas>(true))
                if (c != null) c.enabled = false;
        }

        private static Vector3 R114CellWorld(GridSystem grid, float gx, float gy)
        {
            Vector3 p0 = grid.GetWorldPosition(0, 0);
            Vector3 ax = grid.GetWorldPosition(1, 0) - p0;
            Vector3 ay = grid.GetWorldPosition(0, 1) - p0;
            return p0 + ax * gx + ay * gy;
        }

        private void R114SetCamera(GridSystem grid, float gx, float gy, float ortho)
        {
            if (cam == null) cam = Camera.main;
            if (cam == null || grid == null) return;
            CameraController cc = cam.GetComponent<CameraController>();
            if (cc != null) cc.enabled = false;
            Vector3 p = R114CellWorld(grid, gx, gy);
            cam.orthographic = true;
            cam.transform.position = new Vector3(p.x, p.y + 0.15f, -10f);
            cam.transform.rotation = Quaternion.identity;
            cam.orthographicSize = Mathf.Max(0.5f, ortho);
        }

        private void R114FrameBuildings(GridSystem grid, List<Vector2Int> cells, float margin)
        {
            if (grid == null || cells == null || cells.Count == 0) return;
            int minX = int.MaxValue, maxX = int.MinValue, minY = int.MaxValue, maxY = int.MinValue;
            foreach (Vector2Int c in cells) { minX = Mathf.Min(minX, c.x); maxX = Mathf.Max(maxX, c.x); minY = Mathf.Min(minY, c.y); maxY = Mathf.Max(maxY, c.y); }
            Vector3 a = R114CellWorld(grid, minX - margin, minY - margin);
            Vector3 b = R114CellWorld(grid, maxX + margin, minY - margin);
            Vector3 c2 = R114CellWorld(grid, maxX + margin, maxY + margin);
            Vector3 d = R114CellWorld(grid, minX - margin, maxY + margin);
            float x0 = Mathf.Min(Mathf.Min(a.x, b.x), Mathf.Min(c2.x, d.x));
            float x1 = Mathf.Max(Mathf.Max(a.x, b.x), Mathf.Max(c2.x, d.x));
            float y0 = Mathf.Min(Mathf.Min(a.y, b.y), Mathf.Min(c2.y, d.y));
            float y1 = Mathf.Max(Mathf.Max(a.y, b.y), Mathf.Max(c2.y, d.y));
            float aspect = Screen.width > 0 && Screen.height > 0 ? (float)Screen.width / Screen.height : 16f / 9f;
            float ortho = Mathf.Max((x1 - x0) * 0.5f / aspect, (y1 - y0) * 0.5f) * 1.08f + 0.35f;
            if (cam == null) cam = Camera.main;
            CameraController cc = cam != null ? cam.GetComponent<CameraController>() : null;
            if (cc != null) cc.enabled = false;
            if (cam == null) return;
            cam.orthographic = true;
            cam.transform.position = new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, -10f);
            cam.transform.rotation = Quaternion.identity;
            cam.orthographicSize = Mathf.Max(0.8f, ortho);
        }

        private GameObject R114FlowLineRoot;
        private void R114ClearFlowLines()
        {
            if (R114FlowLineRoot != null) Destroy(R114FlowLineRoot);
            R114FlowLineRoot = null;
        }

        private void R114ShowFlowLines(GridSystem grid, int gx, int gy, int fw, int fh, SpriteRenderer sr)
        {
            R114ClearFlowLines();
            if (grid == null) return;
            R114FlowLineRoot = new GameObject("R114FlowLines");
            Transform root = R114FlowLineRoot.transform;
            Color occ = new Color(1f, 0.86f, 0.25f, 0.5f), ring = new Color(0.35f, 0.9f, 1f, 0.45f), foot = new Color(0.25f, 1f, 0.45f, 1f);
            for (int dy = -1; dy <= fh; dy++)
                for (int dx = -1; dx <= fw; dx++)
                {
                    bool inner = dx >= 0 && dx < fw && dy >= 0 && dy < fh;
                    Vector3 p0 = grid.GetWorldPosition(gx + dx, gy + dy);
                    Vector3 p1 = grid.GetWorldPosition(gx + dx + 1, gy + dy);
                    Vector3 p2 = grid.GetWorldPosition(gx + dx + 1, gy + dy + 1);
                    Vector3 p3 = grid.GetWorldPosition(gx + dx, gy + dy + 1);
                    R114InspectOverlay.AddLoop(root, new[] { p0, p1, p2, p3 }, inner ? occ : ring, inner ? 0.006f : 0.0045f, inner ? 70001 : 70000);
                }
            Vector3 a = grid.GetWorldPosition(gx, gy);
            Vector3 b = grid.GetWorldPosition(gx + fw, gy);
            Vector3 c = grid.GetWorldPosition(gx + fw, gy + fh);
            Vector3 d = grid.GetWorldPosition(gx, gy + fh);
            R114InspectOverlay.AddLoop(root, new[] { a, b, c, d }, foot, 0.018f, 70004);
            if (sr != null && sr.sprite != null)
            {
                Bounds sb = sr.bounds;
                R114InspectOverlay.AddLoop(root, new[] {
                    new Vector3(sb.min.x, sb.min.y, 0f), new Vector3(sb.max.x, sb.min.y, 0f),
                    new Vector3(sb.max.x, sb.max.y, 0f), new Vector3(sb.min.x, sb.max.y, 0f) },
                    new Color(1f, 0.35f, 0.7f, 0.55f), 0.006f, 70002);
            }
            R114InspectOverlay.AddLine(root, a + Vector3.left * 0.06f, a + Vector3.right * 0.06f, Color.white, 0.01f, 70005);
            R114InspectOverlay.AddLine(root, a + Vector3.down * 0.06f, a + Vector3.up * 0.06f, Color.white, 0.01f, 70005);
        }

        private IEnumerator R114TownCapture(string tag, float orthoStreet)
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || cam == null) yield break;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            ER3Engine e = r3 != null ? r3.engine : null;
            BuildManager bm = BuildManager.Instance;
            GridSystem grid = bm != null ? bm.GetGrid() : null;
            if (e == null || grid == null) { Check("r114 town runtime " + tag, false); yield break; }
            if (ui != null && ui.dayIntro.Visible) { ui.dayIntro.Skip(); yield return WaitReal(0.4f); }
            Time.timeScale = 0f;
            R61SetLighting(0.30f);
            yield return null;
            var cells = new List<Vector2Int>();
            int fitted = 0, total = 0, missing = 0, nonRoad = 0, roads = 0, trueN = 0;
            foreach (ER3Building b in e.buildings)
            {
                total++;
                if (b.is_road) roads++; else nonRoad++;
                if (b.is_true) trueN++;
                cells.Add(new Vector2Int(b.x, b.y)); cells.Add(new Vector2Int(b.x + b.w - 1, b.y + b.h - 1));
                BuildingInstance inst = r3.InstanceForUid(b.uid);
                if (inst == null) { missing++; continue; }
                R114VisualFit fit = inst.GetComponent<R114VisualFit>();
                if (fit != null) fit.ApplyNow();
                SpriteRenderer sr = inst.GetComponent<SpriteRenderer>();
                if (sr != null && sr.sprite != null && sr.sprite.name.EndsWith("_r114")) fitted++;
            }
            R114HideAllCanvases();
            R114FrameBuildings(grid, cells, 2.5f);
            yield return null; yield return null; yield return WaitReal(0.25f);
            yield return ShotWin("town_" + tag + "_overview.png");
            Check("r114 town overview " + tag, File.Exists(Path.Combine(outDir, "town_" + tag + "_overview.png")));
            ER3Building f = e.fountain;
            if (f != null)
            {
                R114SetCamera(grid, f.x + 5f, f.y + 5f, orthoStreet);
                yield return null; yield return null; yield return WaitReal(0.2f);
                yield return ShotWin("town_" + tag + "_street.png");
                Check("r114 town street " + tag, File.Exists(Path.Combine(outDir, "town_" + tag + "_street.png")));
            }
            var rows = new List<object>();
            foreach (ER3Building b in e.buildings)
            {
                BuildingInstance inst = r3.InstanceForUid(b.uid);
                SpriteRenderer sr = inst != null ? inst.GetComponent<SpriteRenderer>() : null;
                rows.Add(new Dictionary<string, object>
                {
                    ["uid"] = b.uid, ["bid"] = b.bid, ["isTrue"] = b.is_true, ["road"] = b.is_road,
                    ["x"] = b.x, ["y"] = b.y, ["w"] = b.w, ["h"] = b.h,
                    ["visual"] = inst != null && inst.GetBuildingData() != null ? inst.GetBuildingData().name : null,
                    ["skin"] = r3.SkinIdForUid(b.uid),
                    ["sprite"] = sr != null && sr.sprite != null ? sr.sprite.name : null,
                });
            }
            var rep = new Dictionary<string, object>
            {
                ["schema"] = "r114-town-1", ["tag"] = tag, ["fitDisabled"] = R114VisualFit.FitDisabled,
                ["buildings"] = total, ["nonRoad"] = nonRoad, ["roads"] = roads, ["trueBuildings"] = trueN,
                ["fittedSprites"] = fitted, ["missingVisuals"] = missing,
                ["day"] = gm.day, ["engineDay"] = e.day, ["population"] = e.TotalPop(), ["funds"] = e.funds,
                ["rows"] = rows,
            };
            R6Write("town_" + tag + "_report.json", rep);
        }

        private IEnumerator R114ContinueFromMenu()
        {
            yield return F9Wait(() => SceneManager.GetActiveScene().name == "MainMenu_Waterline"
                && F9FindComp("WaterlineMenuController") != null, 45f);
            yield return WaitReal(1.5f);
            object mc = F9FindComp("WaterlineMenuController");
            bool hasSave = F9BoolProp(mc, "HasSaveState");
            bool contVisible = F9BoolProp(mc, "ContinueVisible");
            Check("r114 menu continue visible", mc != null && hasSave && contVisible,
                "has=" + hasSave + " vis=" + contVisible + " day=" + F9IntProp(mc, "SavedDay"));
            if (mc != null && contVisible) F9Call(mc, "ClickButton", 0);
            yield return F9Wait(() => SceneManager.GetActiveScene().name == "SampleScene" && GameManager.Instance != null
                && EconomyR3Runtime.Instance != null && EconomyR3Runtime.Instance.engine != null
                && GameManager.Instance.CurrentState == GameState.Normal, 45f);
            yield return WaitActive(20f);
            yield return WaitReal(0.6f);
        }

        private IEnumerator RunR114Town()
        {
            yield return WaitReal(0.5f);
            yield return R114ContinueFromMenu();
            if (cam == null) cam = Camera.main;
            if (ui != null && ui.dayIntro.Visible) { ui.dayIntro.Skip(); yield return WaitReal(0.5f); }
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            Check("r114 town loaded", r3 != null && r3.engine != null && r3.engine.buildings.Count > 1,
                r3 != null && r3.engine != null ? "buildings=" + r3.engine.buildings.Count + " day=" + r3.engine.day : "no engine");
            string tag = EconomyR3Mode.ArgValue("-r114tag") ?? "save";
            float street = 4.6f;
            string so = EconomyR3Mode.ArgValue("-r114street");
            if (!string.IsNullOrEmpty(so)) float.TryParse(so, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out street);
            yield return R114TownCapture(tag, street);
        }

        private GameObject R114SpawnVisual(ER3Building b, BuildingData data)
        {
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            BuildManager bm = BuildManager.Instance;
            GridSystem grid = bm != null ? bm.GetGrid() : null;
            if (r3 == null || bm == null || grid == null || b == null || data == null || data.prefab == null) return null;
            Vector3 pos = grid.GetWorldPosition(b.x, b.y);
            GameObject go = Instantiate(data.prefab, pos, Quaternion.identity, bm.buildingParent);
            BuildingInstance inst = go.GetComponent<BuildingInstance>();
            if (inst == null) { Destroy(go); return null; }
            r3.BindPlaced(inst, data, b.uid);
            if (b.d != null && b.d.swap_footprint)
            {
                R56Storefront st = inst.GetComponent<R56Storefront>();
                if (st != null) st.SetState(b.rot);
            }
            FountainZone.RegisterOnGrid(grid, data, b.x, b.y, b.w, b.h, inst);
            grid.PlaceObjectOnArea(b.x, b.y, b.w, b.h, new PlacedObject(data, b.x, b.y, inst));
            if (b.is_road) inst.RefreshRoadSprite();
            R114VisualFit fit = inst.GetComponent<R114VisualFit>();
            if (fit != null) fit.ApplyNow();
            return go;
        }

        private GameObject R114PlaceAny(ER3Engine e, string id, string skinId, bool isTrue, int x, int y, int rot = 0)
        {
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            if (e == null || r3 == null) return null;
            string baseId = id;
            if (!string.IsNullOrEmpty(skinId)) R6SkinCatalog.TryBaseId(skinId, out baseId);
            BuildingData data = !string.IsNullOrEmpty(skinId) ? r3.DataFor(skinId, isTrue) : r3.DataFor(baseId, isTrue);
            if (data == null) return null;
            ER3Building b = e.Place(baseId, x, y, is_true: isTrue, active: true, rot: rot, quiet: true);
            if (b == null) return null;
            e.EnsureComputed();
            GameObject go = R114SpawnVisual(b, data);
            if (go != null && rot != 0)
            {
                R56Storefront st = go.GetComponent<R56Storefront>();
                if (st != null) st.SetState(rot);
                R114VisualFit fit = go.GetComponent<R114VisualFit>();
                if (fit != null) fit.ApplyNow();
            }
            return go;
        }

        private bool R114FindLandRect(ER3Engine e, int rw, int rh, out int ox, out int oy)
        {
            ox = oy = -1;
            if (e == null) return false;
            int fx = e.fountain != null ? e.fountain.x : e.w / 2;
            int fy = e.fountain != null ? e.fountain.y : e.h / 2;
            int best = int.MaxValue;
            for (int y = 4; y <= e.h - rh - 4; y++)
                for (int x = 4; x <= e.w - rw - 4; x++)
                {
                    if (FountainZone.HitsPlaza(x, y, rw, rh)) continue;
                    bool ok = true;
                    for (int yy = y; yy < y + rh && ok; yy++)
                        for (int xx = x; xx < x + rw; xx++)
                        {
                            int i = yy * e.w + xx;
                            if (e.cells[i] != ER3Map.LAND || e.occ[i] >= 0) { ok = false; break; }
                        }
                    if (!ok) continue;
                    int d = Mathf.Abs(x + rw / 2 - fx) + Mathf.Abs(y + rh / 2 - fy);
                    if (d < best) { best = d; ox = x; oy = y; }
                }
            return ox >= 0;
        }

        private IEnumerator RunR114Layouts()
        {
            string lay = (EconomyR3Mode.ArgValue("-r114layout") ?? "A").Trim().ToUpperInvariant();
            yield return WaitActive(30f);
            if (cam == null) cam = Camera.main;
            yield return WaitReal(0.4f);
            if (ui != null && ui.dayIntro.Visible) { ui.dayIntro.Skip(); yield return WaitReal(0.4f); }
            yield return PrepareDay(9);
            yield return WaitActive(20f);
            if (cam == null) cam = Camera.main;
            if (ui != null && ui.dayIntro.Visible) { ui.dayIntro.Skip(); yield return WaitReal(0.4f); }
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            ER3Engine e = r3 != null ? r3.engine : null;
            BuildManager bm = BuildManager.Instance;
            GridSystem grid = bm != null ? bm.GetGrid() : null;
            if (e == null || grid == null) { Check("r114 layout runtime " + lay, false); yield break; }
            R6SetFunds(e, 500000);
            r3.SyncHud();
            var placed = new List<Vector2Int>();
            var placedRows = new List<object>();
            var failedRows = new List<string>();
            int targetCount = 0;
            int ox = -1, oy = -1;
            Action<string, string, bool, int, int, int> put = (id, skin, isTrue, x, y, rot) =>
            {
                targetCount++;
                GameObject go = R114PlaceAny(e, id, skin, isTrue, ox + x, oy + y, rot);
                if (go == null) { failedRows.Add((skin ?? id) + "@" + x + "," + y); return; }
                BuildingInstance inst = go.GetComponent<BuildingInstance>();
                BuildingData d0 = inst != null ? inst.GetBuildingData() : null;
                R56Storefront st = go.GetComponent<R56Storefront>();
                placed.Add(new Vector2Int(ox + x, oy + y));
                placed.Add(new Vector2Int(ox + x + (d0 != null ? d0.width : 1) - 1, oy + y + (d0 != null ? d0.height : 1) - 1));
                placedRows.Add(new Dictionary<string, object>
                {
                    ["id"] = skin ?? id, ["isTrue"] = isTrue, ["x"] = ox + x, ["y"] = oy + y,
                    ["w"] = d0 != null ? d0.width : 0, ["h"] = d0 != null ? d0.height : 0, ["rot"] = rot,
                    ["state"] = st != null ? st.State : rot,
                });
            };
            Action<int, int, int> road = (x, y, rot) =>
            {
                targetCount++;
                GameObject go = R114PlaceAny(e, "road", null, false, ox + x, oy + y, rot);
                if (go == null) { failedRows.Add("road@" + x + "," + y); return; }
                BuildingData d0 = R5Data.DataFor("road", false);
                placed.Add(new Vector2Int(ox + x, oy + y));
                placed.Add(new Vector2Int(ox + x + (d0 != null ? d0.width : 2) - 1, oy + y + (d0 != null ? d0.height : 2) - 1));
            };
            if (lay == "A")
            {
                Check("r114 layout A land", R114FindLandRect(e, 26, 16, out ox, out oy), "origin=" + ox + "," + oy);
                if (ox >= 0)
                {
                    for (int rx = 0; rx < 24; rx += 2) road(rx, 0, 0);
                    for (int row = 0; row < 3; row++)
                        for (int col = 0; col < 6; col++)
                            put("harbor_hut", null, false, col * 4, 2 + row * 4, 0);
                }
            }
            else if (lay == "B")
            {
                Check("r114 layout B land", R114FindLandRect(e, 30, 15, out ox, out oy), "origin=" + ox + "," + oy);
                if (ox >= 0)
                {
                    for (int rx = 0; rx < 26; rx += 2) road(rx, 0, 0);
                    put("harbor_hut", null, false, 0, 2, 0);
                    put("garden_cabin", null, false, 4, 2, 0);
                    put("stone_house", null, false, 10, 2, 0);
                    put("row_house", null, false, 14, 2, 0);
                    put("garden_cabin", "r59_fisher_cottage", false, 22, 2, 0);
                    put("garden_cabin", "r59_white_stone_cottage", false, 0, 8, 0);
                    put("harbor_hut", "r59_flower_vine_cabin", false, 6, 8, 0);
                    put("garden_cabin", "r59_hydrangea_house", false, 14, 8, 0);
                }
            }
            else if (lay == "C")
            {
                Check("r114 layout C land", R114FindLandRect(e, 32, 19, out ox, out oy), "origin=" + ox + "," + oy);
                if (ox >= 0)
                {
                    for (int rx = 0; rx < 28; rx += 2) road(rx, 8, 0);
                    put("cafe", "r60_ice_cream", false, 0, 10, 0);
                    put("cafe", "r60_dessert_house", false, 6, 10, 1);
                    put("grocery", null, false, 12, 10, 0);
                    put("shop", "r60_clock_shop", false, 16, 10, 1);
                    put("shop", "r60_instrument_shop", false, 22, 10, 0);
                    put("bakery", null, false, 0, 2, 1);
                    put("grocery", null, false, 6, 2, 0);
                    put("shop", "r60_barber", false, 12, 4, 0);
                    put("shop", "r60_herbalist", false, 16, 2, 1);
                    put("shop", "r60_seafood_restaurant", false, 22, 2, 0);
                }
            }
            else if (lay == "D")
            {
                Check("r114 layout D land", R114FindLandRect(e, 30, 16, out ox, out oy), "origin=" + ox + "," + oy);
                if (ox >= 0)
                {
                    put("orchard", null, false, 0, 0, 0);
                    put("ranch", null, false, 7, 0, 0);
                    put("farm", null, false, 16, 0, 0);
                    put("farm", null, false, 21, 0, 0);
                    put("well", null, false, 8, 7, 0);
                    put("farm", null, false, 2, 7, 0);
                    put("farm", null, false, 16, 7, 0);
                    int fx2, fy2;
                    if (R61FindFreeCellNear(e, "fishery", 0, ox + 7, oy + 12, out fx2, out fy2))
                    {
                        targetCount++;
                        GameObject fg = R114PlaceAny(e, "fishery", null, false, fx2, fy2, 0);
                        if (fg == null) failedRows.Add("fishery@near"); else { placed.Add(new Vector2Int(fx2, fy2)); placed.Add(new Vector2Int(fx2 + 5, fy2 + 3)); }
                    }
                }
            }
            else if (lay == "E")
            {
                Check("r114 layout E land", R114FindLandRect(e, 28, 16, out ox, out oy), "origin=" + ox + "," + oy);
                if (ox >= 0)
                {
                    put("row_house", null, false, 0, 2, 0);
                    put("stall", null, false, 8, 2, 0);
                    put("coastal_restaurant", null, false, 10, 0, 0);
                    put("flowerbed", null, false, 19, 0, 0);
                    put("bench", null, false, 19, 3, 0);
                    put("lamp", null, false, 23, 3, 0);
                    put("well", null, false, 23, 1, 0);
                    put("cafe", null, false, 0, 8, 0);
                    put("stall", "r60_flower_cart", false, 7, 8, 0);
                }
            }
            else if (lay == "F")
            {
                Check("r114 layout F land", R114FindLandRect(e, 30, 23, out ox, out oy), "origin=" + ox + "," + oy);
                if (ox >= 0)
                {
                    for (int rx = 0; rx <= 26; rx += 2) { if (rx == 12) continue; road(rx, 10, 0); }
                    for (int ry = 0; ry <= 20; ry += 2) road(12, ry, 0);
                    put("harbor_hut", null, false, 2, 12, 0);
                    put("garden_cabin", null, false, 6, 12, 0);
                    put("stall", null, false, 16, 12, 0);
                    put("harbor_hut", null, false, 2, 4, 0);
                    put("cafe", null, false, 6, 2, 0);
                    put("harbor_hut", null, false, 16, 4, 0);
                    put("garden_cabin", null, false, 20, 4, 1);
                    put("stone_house", null, false, 20, 12, 0);
                }
            }
            else if (lay == "G")
            {
                ER3Building f = e.fountain;
                if (f != null)
                {
                    string[] ring = { "harbor_hut", "garden_cabin", "cafe", "stall", "flowerbed", "bench", "lamp", "garden_cabin", "harbor_hut", "cafe" };
                    for (int i = 0; i < ring.Length; i++)
                    {
                        targetCount++;
                        int gx, gy;
                        string baseId = ring[i];
                        string skin = null;
                        if (baseId == "garden_cabin" && i == 1) skin = "r59_color_terrace";
                        if (baseId == "cafe" && i == 2) skin = "r60_ice_cream";
                        if (!R61FindFreeCellNear(e, baseId, 0, f.x + 6, f.y + 4, out gx, out gy)) { failedRows.Add(baseId + "@ring"); continue; }
                        GameObject go = R114PlaceAny(e, baseId, skin, false, gx, gy, 0);
                        if (go == null) { failedRows.Add(baseId + "@ringcell"); continue; }
                        BuildingData d0 = go.GetComponent<BuildingInstance>().GetBuildingData();
                        placed.Add(new Vector2Int(gx, gy)); placed.Add(new Vector2Int(gx + d0.width - 1, gy + d0.height - 1));
                        placedRows.Add(new Dictionary<string, object> { ["id"] = skin ?? baseId, ["x"] = gx, ["y"] = gy, ["w"] = d0.width, ["h"] = d0.height });
                    }
                    placed.Add(new Vector2Int(f.x - 2, f.y - 2));
                    placed.Add(new Vector2Int(f.x + f.w + 1, f.y + f.h + 1));
                }
            }
            else if (lay == "H")
            {
                Check("r114 layout H land", R114FindLandRect(e, 30, 18, out ox, out oy), "origin=" + ox + "," + oy);
                if (ox >= 0)
                {
                    put("harbor_hut", null, false, 1, 2, 0);
                    put("garden_cabin", null, false, 7, 2, 0);
                    put("r61_cafe_table", null, false, 14, 2, 0);
                    put("cafe", null, false, 18, 2, 0);
                    put("big_tree", null, false, 2, 10, 0);
                    put("big_tree", null, false, 6, 10, 0);
                    put("lamp", null, false, 10, 10, 0);
                    put("bench", null, false, 11, 11, 0);
                    put("flowerbed", null, false, 14, 10, 0);
                    for (int k = 0; k < 5; k++) put("r61_fence_white", null, false, 16 + k, 11, 0);
                    for (int k = 0; k < 4; k++) put("r61_stone_wall", null, false, 16 + k, 13, 0);
                    put("r61_rose_arch", null, false, 22, 10, 0);
                    put("r61_koi_pool", null, false, 22, 12, 0);
                }
            }
            else if (lay == "I")
            {
                Check("r114 layout I land", R114FindLandRect(e, 30, 17, out ox, out oy), "origin=" + ox + "," + oy);
                if (ox >= 0)
                {
                    e.ng = true;
                    e.EnsureComputed();
                    put("harbor_hut", null, true, 0, 1, 0);
                    put("garden_cabin", null, true, 4, 1, 0);
                    put("cafe", null, true, 10, 1, 0);
                    put("garden_cabin", "r59_color_terrace", true, 16, 1, 0);
                    put("harbor_hut", null, false, 22, 1, 0);
                    put("stone_house", null, false, 0, 8, 0);
                    put("row_house", null, false, 4, 8, 0);
                    put("garden_cabin", null, false, 12, 8, 0);
                    put("cafe", "r60_ice_cream", false, 18, 8, 0);
                    put("shop", "r60_seafood_restaurant", false, 24, 8, 0);
                }
            }
            liveEnsure(e, r3);
            yield return null; yield return null;
            foreach (R61Decoration dec in FindObjectsOfType<R61Decoration>(true))
                if (dec != null) dec.ApplyState((dec.GetComponent<R56Storefront>() != null ? dec.GetComponent<R56Storefront>().State : 0) & 1);
            yield return null;
            Time.timeScale = 0f;
            R61SetLighting(0.30f);
            R114HideAllCanvases();
            if (lay == "G" && e.fountain != null)
            {
                placed.Add(new Vector2Int(e.fountain.x, e.fountain.y));
                placed.Add(new Vector2Int(e.fountain.x + e.fountain.w - 1, e.fountain.y + e.fountain.h - 1));
            }
            R114FrameBuildings(grid, placed, 2.2f);
            R114ClearFlowLines();
            R114FlowLineRoot = new GameObject("R114LayoutLines");
            foreach (ER3Building b in e.buildings)
            {
                if (b == null) continue;
                if (lay == "G" && e.fountain != null && b != e.fountain)
                {
                    bool inRing = false;
                    foreach (var r in placedRows)
                    {
                        var rd = r as Dictionary<string, object>;
                        if (rd != null && rd.ContainsKey("x") && Convert.ToInt32(rd["x"]) == b.x && Convert.ToInt32(rd["y"]) == b.y) { inRing = true; break; }
                    }
                    if (!inRing) continue;
                }
                else if (lay != "G" && placedRows.Count >= 0 && b == e.fountain) continue;
                Vector3 a = grid.GetWorldPosition(b.x, b.y);
                Vector3 b1 = grid.GetWorldPosition(b.x + (b.is_road ? 2 : b.w), b.y);
                Vector3 c2 = grid.GetWorldPosition(b.x + (b.is_road ? 2 : b.w), b.y + (b.is_road ? 2 : b.h));
                Vector3 d = grid.GetWorldPosition(b.x, b.y + (b.is_road ? 2 : b.h));
                R114InspectOverlay.AddLoop(R114FlowLineRoot.transform, new[] { a, b1, c2, d },
                    b.is_road ? new Color(0.85f, 0.85f, 0.85f, 0.75f) : new Color(0.25f, 1f, 0.45f, 0.95f), 0.015f, 70004);
            }
            yield return null; yield return null; yield return WaitReal(0.25f);
            yield return ShotWin("layout_" + lay + "_grid.png");
            R114ClearFlowLines();
            yield return null; yield return null; yield return WaitReal(0.2f);
            yield return ShotWin("layout_" + lay + "_clean.png");
            Check("r114 layout " + lay + " shots", File.Exists(Path.Combine(outDir, "layout_" + lay + "_grid.png")) && File.Exists(Path.Combine(outDir, "layout_" + lay + "_clean.png")));
            Check("r114 layout " + lay + " placed", failedRows.Count == 0 && placedRows.Count > 0, "placed=" + placedRows.Count + "/" + targetCount + " failed=" + string.Join(",", failedRows.ToArray()));
            var rep = new Dictionary<string, object>
            {
                ["schema"] = "r114-layout-1", ["layout"] = lay, ["fitDisabled"] = R114VisualFit.FitDisabled,
                ["origin"] = new[] { ox, oy }, ["target"] = targetCount, ["placed"] = placedRows.Count,
                ["failed"] = failedRows, ["rows"] = placedRows,
            };
            R6Write("layout_" + lay + "_report.json", rep);
        }

        private void liveEnsure(ER3Engine e, EconomyR3Runtime r3)
        {
            if (e != null) e.EnsureComputed();
            if (r3 != null) { r3.SyncHud(); r3.SyncAllVisuals(); r3.RefreshRoadSprites(); }
        }

        private struct R114AnchorSnap
        {
            public Vector3 off;
            public Vector3 boxCenter, boxSize;
            public string sprite;
            public float ppu;
        }

        private R114AnchorSnap R114Snap(GameObject go)
        {
            R114AnchorSnap s = new R114AnchorSnap();
            if (go == null) return s;
            SpriteRenderer sr = go.GetComponent<SpriteRenderer>();
            BoxCollider box = go.GetComponent<BoxCollider>();
            if (sr != null && sr.sprite != null)
            {
                s.sprite = sr.sprite.name;
                s.ppu = sr.sprite.pixelsPerUnit;
                if (sr.bounds.size.sqrMagnitude > 0f)
                {
                    Vector3 c = sr.bounds.center - go.transform.position;
                    s.off = new Vector3(c.x, c.y, 0f);
                }
            }
            if (box != null) { s.boxCenter = box.center; s.boxSize = box.size; }
            return s;
        }

        private IEnumerator RunR114Flow()
        {
            yield return WaitActive(30f);
            if (cam == null) cam = Camera.main;
            yield return WaitReal(0.4f);
            if (ui != null && ui.dayIntro.Visible) { ui.dayIntro.Skip(); yield return WaitReal(0.4f); }
            yield return PrepareDay(9);
            yield return WaitActive(20f);
            if (cam == null) cam = Camera.main;
            if (ui != null && ui.dayIntro.Visible) { ui.dayIntro.Skip(); yield return WaitReal(0.5f); }
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            GameManager gm = GameManager.Instance;
            BuildManager bm = BuildManager.Instance;
            if (r3 == null || gm == null || bm == null || r3.engine == null) { Check("r114 flow runtime", false); yield break; }
            ER3Engine e = r3.engine;
            GridSystem grid = bm.GetGrid();
            R6SetFunds(e, 300000);
            r3.SyncHud();
            string bid = "r59_color_terrace";
            BuildingData data = R5Data.DataFor(bid, false);
            Check("r114 flow data", data != null);
            if (data == null) yield break;
            ER3Building f = e.fountain;
            int px, py;
            FindValidCell("garden_cabin", f.x, f.y, false, out px, out py);
            Check("r114 flow cell", px >= 0, px + "," + py);
            if (px < 0) yield break;
            BuildManager.ExternalInputActive = true;
            Vector2Int fp0 = R56Storefront.Footprint(data, 0);
            Vector2Int fp1 = R56Storefront.Footprint(data, 1);
            gm.RequestEnterBuildMode(data);
            yield return WaitReal(0.35f);
            bm.ExternalSetPreviewAt(CellPx(px, py));
            yield return WaitReal(0.35f);
            px = bm.PreviewCell.x; py = bm.PreviewCell.y;
            R114SetCamera(grid, px + fp0.x * 0.5f, py + fp0.y * 0.5f, 4.0f);
            yield return null; yield return null;
            // 相机移动后重算指针屏幕位置，避免旋转时按旧屏幕坐标重定位
            Vector3 pwc = R114CellWorld(grid, px + fp0.x * 0.5f, py + fp0.y * 0.5f);
            Vector3 psc = cam.WorldToScreenPoint(pwc);
            bm.ExternalSetPreviewAt(new Vector2(psc.x, psc.y));
            yield return null;
            Check("r114 flow cam", Vector3.Distance(cam.transform.position, new Vector3(pwc.x, pwc.y + 0.15f, -10f)) < 0.01f,
                "cam=" + cam.transform.position.ToString("0.###") + " target=" + pwc.ToString("0.###") + " main=" + (Camera.main != null ? Camera.main.transform.position.ToString("0.###") : "null") + " cell=" + bm.PreviewCell.x + "," + bm.PreviewCell.y + " psc=" + psc.ToString("0.#"));
            GameObject pv = typeof(BuildManager).GetField("previewObject", F9Inst).GetValue(bm) as GameObject;
            R114VisualFit pvFit = pv != null ? pv.GetComponent<R114VisualFit>() : null;
            if (pvFit != null) pvFit.ApplyNow();
            yield return null;
            R114AnchorSnap prev0 = R114Snap(pv);
            Check("r114 flow preview fitted", pv != null && prev0.sprite != null && prev0.sprite.EndsWith("_r114"),
                "sprite=" + prev0.sprite + " cell=" + bm.PreviewCell.x + "," + bm.PreviewCell.y + " fp=" + bm.PreviewFootprint);
            Check("r114 flow preview cell", bm.PreviewCell.x == px && bm.PreviewCell.y == py && bm.PreviewCanBuild, "can=" + bm.PreviewCanBuild + " " + bm.PreviewDenyReason);
            R114ShowFlowLines(grid, px, py, fp0.x, fp0.y, pv != null ? pv.GetComponent<SpriteRenderer>() : null);
            yield return null; yield return null; yield return WaitReal(0.15f);
            yield return ShotWin("flow_01_preview_o0_grid.png");
            R114ClearFlowLines();
            yield return null; yield return WaitReal(0.1f);
            yield return ShotWin("flow_02_preview_o0_clean.png");
            // rotate preview
            bm.ExternalRotatePreview();
            yield return WaitReal(0.35f);
            if (pvFit != null) pvFit.ApplyNow();
            yield return null;
            R114AnchorSnap prev1 = R114Snap(pv);
            Check("r114 flow preview o1 fitted", prev1.sprite != null && prev1.sprite.EndsWith("_r114") && bm.PreviewFootprint == fp1,
                "sprite=" + prev1.sprite + " fp=" + bm.PreviewFootprint + " want=" + fp1);
            Check("r114 flow rot cell", bm.PreviewCell == new Vector2Int(px, py) && bm.PreviewCanBuild,
                "cam=" + cam.transform.position.ToString("0.###") + " cell=" + bm.PreviewCell.x + "," + bm.PreviewCell.y
                + " can=" + bm.PreviewCanBuild + " deny=" + bm.PreviewDenyReason
                + " cc=" + (cam.GetComponent<CameraController>() != null ? cam.GetComponent<CameraController>().enabled.ToString() : "none")
                + " ortho=" + cam.orthographicSize.ToString("0.##"));
            R114ShowFlowLines(grid, bm.PreviewCell.x, bm.PreviewCell.y, bm.PreviewFootprint.x, bm.PreviewFootprint.y, pv != null ? pv.GetComponent<SpriteRenderer>() : null);
            yield return null; yield return null; yield return WaitReal(0.15f);
            yield return ShotWin("flow_03_preview_o1_grid.png");
            R114ClearFlowLines();
            Check("r114 flow cam after shot", Vector3.Distance(cam.transform.position, new Vector3(pwc.x, pwc.y + 0.15f, -10f)) < 0.01f,
                "cam=" + cam.transform.position.ToString("0.###") + " cell=" + bm.PreviewCell.x + "," + bm.PreviewCell.y + " can=" + bm.PreviewCanBuild);
            bm.ExternalRotatePreview();
            yield return WaitReal(0.3f);
            Check("r114 flow rot back cell", bm.PreviewCell == new Vector2Int(px, py) && bm.PreviewCanBuild,
                "cell=" + bm.PreviewCell.x + "," + bm.PreviewCell.y + " can=" + bm.PreviewCanBuild + " deny=" + bm.PreviewDenyReason);
            int beforeN = e.buildings.Count;
            bool confirmed = bm.ExternalConfirmPlacement(false);
            yield return WaitReal(0.45f);
            if (gm.CurrentState == GameState.Building) gm.RequestEnterNormalMode();
            yield return WaitReal(0.25f);
            ER3Building nb = null;
            if (e.buildings.Count == beforeN + 1) nb = e.buildings[e.buildings.Count - 1];
            Check("r114 flow placed", confirmed && nb != null && nb.x == px && nb.y == py, nb != null ? "uid=" + nb.uid + " at=" + nb.x + "," + nb.y : "not placed");
            if (nb == null) yield break;
            int uid = nb.uid;
            BuildingInstance inst = r3.InstanceForUid(uid);
            if (inst == null) { Check("r114 flow inst", false); yield break; }
            R114VisualFit fit = inst.GetComponent<R114VisualFit>();
            if (fit != null) fit.ApplyNow();
            yield return null;
            R114AnchorSnap placed0 = R114Snap(inst.gameObject);
            Check("r114 flow placed sprite fitted", placed0.sprite != null && placed0.sprite.EndsWith("_r114"), placed0.sprite);
            Check("r114 flow preview==placed", Mathf.Abs(prev0.off.x - placed0.off.x) < 0.02f && Mathf.Abs(prev0.off.y - placed0.off.y) < 0.02f
                && Mathf.Abs(prev0.boxSize.x - placed0.boxSize.x) < 0.002f && Mathf.Abs(prev0.boxSize.y - placed0.boxSize.y) < 0.002f
                && Mathf.Abs(prev0.boxCenter.x - placed0.boxCenter.x) < 0.002f && Mathf.Abs(prev0.boxCenter.y - placed0.boxCenter.y) < 0.002f,
                "prevOff=" + prev0.off + " placedOff=" + placed0.off + " prevCol=" + prev0.boxSize + " placedCol=" + placed0.boxSize);
            R114ShowFlowLines(grid, px, py, fp0.x, fp0.y, inst.GetComponent<SpriteRenderer>());
            yield return null; yield return null; yield return WaitReal(0.15f);
            yield return ShotWin("flow_04_placed_constructing.png");
            if (inst.Er3Constructing)
            {
                nb.state = 1;
                e.EnsureComputed();
                r3.SyncAllVisuals();
                yield return WaitReal(0.35f);
            }
            if (fit != null) fit.ApplyNow();
            yield return null;
            R114ShowFlowLines(grid, px, py, fp0.x, fp0.y, inst.GetComponent<SpriteRenderer>());
            yield return null; yield return null; yield return WaitReal(0.15f);
            yield return ShotWin("flow_05_placed_completed_grid.png");
            R114ClearFlowLines();
            yield return null; yield return WaitReal(0.1f);
            yield return ShotWin("flow_06_placed_completed_clean.png");
            // selection detail
            ui.OpenDetailFor(inst);
            yield return WaitReal(0.45f);
            Check("r114 flow detail open", ui.detail.IsOpen && ui.detail.Uid == uid);
            yield return ShotWin("flow_07_selected_detail.png");
            ui.detail.Close();
            yield return WaitReal(0.25f);
            // orientation live on placed
            R56Storefront store = inst.GetComponent<R56Storefront>();
            if (store != null)
            {
                store.SetState(1);
                if (fit != null) fit.ApplyNow();
                yield return null;
                R114AnchorSnap placed1 = R114Snap(inst.gameObject);
                Check("r114 flow live o1 fitted", placed1.sprite != null && placed1.sprite.EndsWith("_r114") && Mathf.Abs(placed1.off.x - placed0.off.x) > 0.02f,
                    "sprite=" + placed1.sprite + " off=" + placed1.off);
                R114ShowFlowLines(grid, px, py, fp1.x, fp1.y, inst.GetComponent<SpriteRenderer>());
                yield return null; yield return null; yield return WaitReal(0.15f);
                yield return ShotWin("flow_08_placed_o1_grid.png");
                R114ClearFlowLines();
                store.SetState(0);
                if (fit != null) fit.ApplyNow();
                yield return null;
            }
            // move mode
            int tx = -1, ty = -1;
            for (int r = 1; r <= 12 && tx < 0; r++)
                for (int dy = -r; dy <= r && tx < 0; dy++)
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) != r) continue;
                        int x = px + dx, y = py + dy;
                        if (x == px && y == py) continue;
                        if (r3.CanMoveTo(inst, x, y)) { tx = x; ty = y; break; }
                    }
            Check("r114 flow move target", tx >= 0, tx + "," + ty);
            if (tx >= 0)
            {
                bm.EnterMoveMode();
                if (bm.IsInMoveMode)
                {
                    R114SetCamera(grid, (px + tx) * 0.5f + fp0.x * 0.5f, (py + ty) * 0.5f + fp0.y * 0.5f, 5.2f);
                    yield return null;
                    Vector3 wf = R114CellWorld(grid, nb.x + 0.5f, nb.y + 0.5f);
                    Vector3 wt = R114CellWorld(grid, tx + 0.5f, ty + 0.5f);
                    Vector3 s3f = cam.WorldToScreenPoint(wf), s3t = cam.WorldToScreenPoint(wt);
                    Vector2 sf = new Vector2(s3f.x, s3f.y), st = new Vector2(s3t.x, s3t.y);
                    bool began = bm.ExternalBeginCarry(inst, sf);
                    yield return null;
                    bm.ExternalUpdateCarry(st);
                    yield return WaitReal(0.25f);
                    Check("r114 flow carrying", began && bm.IsCarrying && bm.CarriedTarget.x == tx && bm.CarriedTarget.y == ty && bm.PreviewCanBuild,
                        "began=" + began + " target=" + bm.CarriedTarget + " can=" + bm.PreviewCanBuild + " " + bm.PreviewDenyReason);
                    R114ShowFlowLines(grid, tx, ty, fp0.x, fp0.y, inst.GetComponent<SpriteRenderer>());
                    yield return null; yield return null; yield return WaitReal(0.15f);
                    yield return ShotWin("flow_09_move_carry_grid.png");
                    R114ClearFlowLines();
                    bool committed = bm.ExternalCommitCarry();
                    yield return WaitReal(0.35f);
                    ER3Building moved;
                    bool okMove = committed && e.by_uid.TryGetValue(uid, out moved) && moved.x == tx && moved.y == ty;
                    Check("r114 flow moved", okMove, okMove ? "x=" + tx + " y=" + ty : "failed");
                    if (okMove)
                    {
                        if (fit != null) fit.ApplyNow();
                        yield return null;
                        R114ShowFlowLines(grid, tx, ty, fp0.x, fp0.y, inst.GetComponent<SpriteRenderer>());
                        yield return null; yield return null; yield return WaitReal(0.15f);
                        yield return ShotWin("flow_10_moved_grid.png");
                        R114ClearFlowLines();
                        yield return null; yield return WaitReal(0.1f);
                        yield return ShotWin("flow_11_moved_clean.png");
                        px = tx; py = ty;
                    }
                    else if (bm.IsCarrying) bm.ExternalCancelCarry();
                    else bm.ExitMoveMode();
                }
            }
            // zoom
            R114ShowFlowLines(grid, px, py, fp0.x, fp0.y, inst.GetComponent<SpriteRenderer>());
            R114SetCamera(grid, px + fp0.x * 0.5f, py + fp0.y * 0.5f, 2.2f);
            yield return null; yield return null; yield return WaitReal(0.15f);
            yield return ShotWin("flow_12_zoom_in.png");
            R114SetCamera(grid, px + fp0.x * 0.5f, py + fp0.y * 0.5f, 6.5f);
            yield return null; yield return null; yield return WaitReal(0.15f);
            yield return ShotWin("flow_13_zoom_out.png");
            R114ClearFlowLines();
            gm.SaveGameState();
            yield return null;
            string savePath = SaveManager.GetSaveFilePath();
            Check("r114 flow saved", File.Exists(savePath), savePath);
            R114AnchorSnap finalSnap = R114Snap(inst.gameObject);
            var expect = new Dictionary<string, object>
            {
                ["uid"] = uid, ["bid"] = nb.bid, ["skin"] = bid, ["x"] = px, ["y"] = py,
                ["day"] = gm.day, ["sprite"] = finalSnap.sprite, ["ppu"] = finalSnap.ppu,
                ["boxSize"] = new[] { finalSnap.boxSize.x, finalSnap.boxSize.y },
                ["boxCenter"] = new[] { finalSnap.boxCenter.x, finalSnap.boxCenter.y },
                ["off"] = new[] { finalSnap.off.x, finalSnap.off.y },
            };
            string expectPath = Path.Combine(Path.GetDirectoryName(savePath), "r114_flow_expect.json");
            File.WriteAllText(expectPath, ER3Json.Write(expect, true), new UTF8Encoding(false));
            R6Write("flow_report.json", expect);
            R6Write("r114_flow_report.json", expect);
        }

        private IEnumerator RunR114Reload()
        {
            yield return WaitReal(0.5f);
            yield return R114ContinueFromMenu();
            if (cam == null) cam = Camera.main;
            if (ui != null && ui.dayIntro.Visible) { ui.dayIntro.Skip(); yield return WaitReal(0.5f); }
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            GameManager gm = GameManager.Instance;
            BuildManager bm = BuildManager.Instance;
            if (r3 == null || gm == null || bm == null || r3.engine == null) { Check("r114 reload runtime", false); yield break; }
            string savePath = SaveManager.GetSaveFilePath();
            string expectPath = Path.Combine(Path.GetDirectoryName(savePath), "r114_flow_expect.json");
            Dictionary<string, object> expect = null;
            if (File.Exists(expectPath)) { try { expect = J.Obj(ER3Json.Parse(File.ReadAllText(expectPath))); } catch { } }
            Check("r114 reload expect file", expect != null, expectPath);
            if (expect == null) yield break;
            int uid = J.Int(expect, "uid");
            ER3Building b;
            bool has = r3.engine.by_uid.TryGetValue(uid, out b);
            BuildingInstance inst = r3.InstanceForUid(uid);
            Check("r114 reload building present", has && inst != null, "uid=" + uid + " has=" + has + " inst=" + (inst != null));
            if (inst == null) yield break;
            R114VisualFit fit = inst.GetComponent<R114VisualFit>();
            if (fit != null) fit.ApplyNow();
            yield return null;
            R114AnchorSnap snap = R114Snap(inst.gameObject);
            string skinId = r3.SkinIdForUid(uid);
            Check("r114 reload skin kept", skinId == (J.Str(expect, "skin") ?? "") && inst.GetBuildingData() != null && inst.GetBuildingData().name == J.Str(expect, "skin"),
                "skin=" + skinId + " visual=" + (inst.GetBuildingData() != null ? inst.GetBuildingData().name : null));
            Check("r114 reload x/y kept", has && b.x == J.Int(expect, "x") && b.y == J.Int(expect, "y"), has ? "x=" + b.x + " y=" + b.y : "missing");
            Check("r114 reload fitted sprite", snap.sprite != null && snap.sprite.EndsWith("_r114"), snap.sprite);
            List<object> expBox = J.Arr(expect, "boxSize");
            float expBoxX = expBox != null && expBox.Count > 0 ? (float)J.Num(expBox[0], 0) : 0f;
            Check("r114 reload collider kept", Mathf.Abs(snap.boxSize.x - expBoxX) < 0.002f,
                "loaded=" + snap.boxSize + " expect=" + expBoxX);
            List<object> expBoxC = J.Arr(expect, "boxCenter");
            float expCx = expBoxC != null && expBoxC.Count > 1 ? (float)J.Num(expBoxC[0], 0) : 0f;
            float expCy = expBoxC != null && expBoxC.Count > 1 ? (float)J.Num(expBoxC[1], 0) : 0f;
            Check("r115 reload collider center kept", Mathf.Abs(snap.boxCenter.x - expCx) < 0.002f && Mathf.Abs(snap.boxCenter.y - expCy) < 0.002f,
                "loaded=" + snap.boxCenter + " expect=" + expCx + "," + expCy);
            float expPpu = (float)J.Num(expect, "ppu", 0);
            Check("r115 reload ppu kept", snap.ppu > 0f && Mathf.Abs(snap.ppu - expPpu) < 0.01f, "loaded=" + snap.ppu + " expect=" + expPpu);
            List<object> expOff = J.Arr(expect, "off");
            float expOffX = expOff != null && expOff.Count > 1 ? (float)J.Num(expOff[0], 0) : 0f;
            float expOffY = expOff != null && expOff.Count > 1 ? (float)J.Num(expOff[1], 0) : 0f;
            Check("r115 reload visual bounds center kept", Mathf.Abs(snap.off.x - expOffX) < 0.01f && Mathf.Abs(snap.off.y - expOffY) < 0.01f,
                "loaded=" + snap.off + " expect=" + expOffX + "," + expOffY);
            R114HideAllCanvases();
            Time.timeScale = 0f;
            R61SetLighting(0.30f);
            GridSystem grid = bm.GetGrid();
            Vector2Int fp = R56Storefront.Footprint(inst.GetBuildingData(), 0);
            R114SetCamera(grid, b.x + fp.x * 0.5f, b.y + fp.y * 0.5f, 3.4f);
            R114ShowFlowLines(grid, b.x, b.y, fp.x, fp.y, inst.GetComponent<SpriteRenderer>());
            yield return null; yield return null; yield return WaitReal(0.25f);
            yield return ShotWin("flow_14_reload_grid.png");
            R114ClearFlowLines();
            yield return null; yield return WaitReal(0.1f);
            yield return ShotWin("flow_15_reload_clean.png");
            R6Write("reload_report.json", new Dictionary<string, object>
            {
                ["schema"] = "r114-reload-1", ["uid"] = uid, ["skin"] = skinId, ["day"] = gm.day,
                ["x"] = b.x, ["y"] = b.y, ["sprite"] = snap.sprite, ["boxSize"] = new[] { snap.boxSize.x, snap.boxSize.y },
            });
        }

        private static string MiniJson(object o)
        {
            if (o == null) return "null";
            if (o is string) return "\"" + ((string)o).Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "") + "\"";
            if (o is bool) return (bool)o ? "true" : "false";
            if (o is int || o is long || o is float || o is double) return Convert.ToDouble(o, System.Globalization.CultureInfo.InvariantCulture).ToString("0.######", System.Globalization.CultureInfo.InvariantCulture);
            var d = o as Dictionary<string, object>;
            if (d != null)
            {
                var sb = new StringBuilder("{");
                bool first = true;
                foreach (var kv in d)
                {
                    if (!first) sb.Append(",");
                    first = false;
                    sb.Append(MiniJson(kv.Key)).Append(":").Append(MiniJson(kv.Value));
                }
                return sb.Append("}").ToString();
            }
            var l = o as System.Collections.IEnumerable;
            if (l != null)
            {
                var sb = new StringBuilder("[");
                bool first = true;
                foreach (object x in l)
                {
                    if (!first) sb.Append(",");
                    first = false;
                    sb.Append(MiniJson(x));
                }
                return sb.Append("]").ToString();
            }
            return "null";
        }
    }
}
