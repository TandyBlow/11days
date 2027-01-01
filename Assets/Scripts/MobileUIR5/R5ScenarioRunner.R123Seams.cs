using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using EconomyR3;
using UnityEngine;

namespace MobileUIR5
{
    // R12.3.4 道路/广场/建筑接缝固定机位矩阵。
    public partial class R5ScenarioRunner
    {
        private class R123SeamItem
        {
            public string caseName, bid, note = "";
            public int uid, x, y, w, h, rot, state = -1;
            public int dataW = -1, dataH = -1, defW = -1, defH = -1, uiFpW = -1, uiFpH = -1;
            public bool storeChecked, spriteOk, instOk, coordOk, maskGridOk, maskEngOk, spriteGridOk, spriteEngOk;
            public bool accessibleOk, visualConnectedOk;
            public bool expAccessible;
            public int engMask = -1, gridMask = -1, actualMask = -1;
            public string sprite = "", expectedSprite = "", mat = "", storePrefix = "";
            public int storeOrientation = -1, storeVariant = -1;
            public bool unlockedAtPlace, gridFreeAtPlace;
            public double fundsAtPlace;
            public int roadAdjMask = -1;
        }

        private readonly List<R123SeamItem> r123SeamItems = new List<R123SeamItem>();
        private readonly List<string> r123SeamShots = new List<string>();
        private readonly List<string> r123SeamBeforeShots = new List<string>();
        private readonly List<string> r123SeamSkips = new List<string>();
        private readonly List<Dictionary<string, object>> r123SeamPlaceFails = new List<Dictionary<string, object>>();
        private readonly List<string> r123SeamRejectCsv = new List<string>();
        private readonly Dictionary<string, float> r123SeamOrthos = new Dictionary<string, float>();
        private bool r123SeamsBeforePass;
        private int r123SeamsPlaceFail;

        private static int R123SeamsParseMask(Sprite sp)
        {
            if (sp == null || string.IsNullOrEmpty(sp.name)) return -1;
            string n = sp.name;
            int i = n.IndexOf("road_", StringComparison.Ordinal);
            if (i < 0) return -1;
            string rest = n.Substring(i + 5);
            int us = rest.IndexOf('_');
            string ms = us > 0 ? rest.Substring(0, us) : rest;
            int m;
            return int.TryParse(ms, out m) ? m : -1;
        }

        private static bool R123SeamsSpriteMatch(string actual, int mask, int variant)
        {
            if (string.IsNullOrEmpty(actual)) return false;
            string exp = "road_" + mask.ToString("00") + "_" + variant;
            return actual == exp || actual.StartsWith(exp + "_", StringComparison.Ordinal);
        }

        private int R123SeamsPlace(ER3Engine e, string caseName, string bid, int x, int y, int rot = 0, int storeState = -1)
        {
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            BuildingData data0 = r3.DataFor(bid, false);
            ER3BuildingDef def0 = e.Def(bid);
            int reqState0 = storeState >= 0 ? storeState : (rot & 1);
            Vector2Int fp0 = data0 != null ? R56Storefront.Footprint(data0, reqState0) : Vector2Int.zero;
            GridSystem g0 = BuildManager.Instance != null ? BuildManager.Instance.GetGrid() : null;
            bool unlocked0 = e.Unlocked(bid);
            bool gridFree0 = g0 == null || data0 == null || g0.CanBuildArea(x, y, fp0.x, fp0.y);
            double funds0 = e.funds;
            int uid = R61PlaceLive(e, bid, x, y, rot);
            ER3Building b = null;
            if (uid <= 0 || !e.by_uid.TryGetValue(uid, out b) || b == null)
            {
                r123SeamsPlaceFail++;
                string lockReason = def0 != null ? e.LockReason(def0) : "no def";
                bool canPlace0 = e.CanPlace(bid, x, y, -1, rot);
                string diag = "bid=" + bid + " x=" + x + " y=" + y + " rot=" + rot
                    + " fp=" + (def0 != null ? def0.w + "x" + def0.h : "-")
                    + " unlocked=" + unlocked0 + " gridFree=" + gridFree0 + " funds=" + funds0.ToString("0", CultureInfo.InvariantCulture)
                    + " canPlace=" + canPlace0 + " reason=" + (lockReason ?? "");
                Check("r123 seams place " + caseName + " " + bid + "@" + x + "," + y, false, diag);
                r123SeamPlaceFails.Add(new Dictionary<string, object>
                {
                    ["case"] = caseName, ["bid"] = bid, ["x"] = x, ["y"] = y, ["rot"] = rot,
                    ["w"] = def0 != null ? def0.w : -1, ["h"] = def0 != null ? def0.h : -1,
                    ["data_fp"] = data0 != null ? data0.width + "x" + data0.height : "-",
                    ["ui_fp"] = data0 != null ? fp0.x + "x" + fp0.y : "-",
                    ["unlocked"] = unlocked0, ["grid_free"] = gridFree0, ["funds"] = funds0,
                    ["can_place"] = canPlace0, ["lock_reason"] = lockReason ?? "",
                });
                return -1;
            }
            BuildingData data = data0;
            ER3BuildingDef def = def0;
            BuildingInstance inst = r3.InstanceForUid(uid);
            R56Storefront store = inst != null ? inst.GetComponent<R56Storefront>() : null;
            int reqState = storeState >= 0 ? storeState : (rot & 1);
            if (storeState >= 0 && store != null) store.SetState(storeState);
            var it = new R123SeamItem
            {
                caseName = caseName, bid = bid, uid = uid, x = b.x, y = b.y, w = b.w, h = b.h, rot = b.rot,
                state = storeState >= 0 ? storeState : -1,
                dataW = data != null ? data.width : -1, dataH = data != null ? data.height : -1,
                defW = def != null ? def.w : -1, defH = def != null ? def.h : -1,
                unlockedAtPlace = unlocked0, gridFreeAtPlace = gridFree0, fundsAtPlace = funds0,
            };
            if (data != null)
            {
                Vector2Int fp = R56Storefront.Footprint(data, reqState);
                it.uiFpW = fp.x; it.uiFpH = fp.y;
            }
            SpriteRenderer sr = inst != null ? inst.GetComponent<SpriteRenderer>() : null;
            it.sprite = sr != null && sr.sprite != null ? sr.sprite.name : "";
            if (storeState >= 0)
            {
                it.storeChecked = true;
                if (store == null) { it.spriteOk = false; it.note = "no R56Storefront"; }
                else
                {
                    it.storePrefix = store.spritePrefix;
                    it.storeOrientation = store.Orientation;
                    it.storeVariant = store.Variant;
                    string exp = store.spritePrefix + "_v" + (storeState >> 1) + "_o" + (storeState & 1);
                    it.expectedSprite = exp;
                    it.spriteOk = store.Orientation == (storeState & 1) && store.Variant == (storeState >> 1)
                        && (it.sprite == exp || it.sprite == exp + "_r114");
                }
            }
            r123SeamItems.Add(it);
            return uid;
        }

        private void R123SeamsDependentCheck(string name, bool prepOk, bool ok, string detail)
        {
            if (!prepOk)
            {
                string line = "SKIP(未执行) " + name + " | blocked: placement failed";
                checks.Add(line);
                r123SeamSkips.Add(line);
                Debug.Log("[R5Scenario] " + line);
                return;
            }
            Check(name, ok, detail);
        }

        private static string R123SeamsRejectRow(string cse, string bid, int x, int y, int rot, bool ok, string note)
        {
            return cse + "," + bid + ",-1," + x + "," + y + ",-1,-1," + rot + ",-1,-,-,-,0,0,0,-,-,-,-,-,0," + CsvField(note);
        }

        private int R123SeamsRoadMask(ER3Engine e, ER3Building b, bool plaza)
        {
            int m = 0;
            for (int s = 0; s < 4; s++)
            {
                int n = (s == 0 || s == 2) ? b.h : b.w;
                bool hit = false;
                for (int i = 0; i < n; i++)
                {
                    int cx, cy;
                    if (s == 0) { cx = b.x + b.w; cy = b.y + i; }
                    else if (s == 1) { cx = b.x + i; cy = b.y + b.h; }
                    else if (s == 2) { cx = b.x - 1; cy = b.y + i; }
                    else { cx = b.x + i; cy = b.y - 1; }
                    if (cx < 0 || cy < 0 || cx >= e.w || cy >= e.h) continue;
                    if (e.road_at != null && e.road_at[cy * e.w + cx] >= 0) { hit = true; break; }
                    if (plaza && FountainZone.IsPlazaCell(cx, cy)) { hit = true; break; }
                }
                if (hit) m |= 1 << s;
            }
            return m;
        }

        private int R123SeamsGridMask(GridSystem grid, ER3Building b)
        {
            int m = 0;
            for (int s = 0; s < 4; s++)
            {
                int n = (s == 0 || s == 2) ? b.h : b.w;
                bool hit = false;
                for (int i = 0; i < n; i++)
                {
                    int cx, cy;
                    if (s == 0) { cx = b.x + b.w; cy = b.y + i; }
                    else if (s == 1) { cx = b.x + i; cy = b.y + b.h; }
                    else if (s == 2) { cx = b.x - 1; cy = b.y + i; }
                    else { cx = b.x + i; cy = b.y - 1; }
                    PlacedObject po = grid.GetGridObject(cx, cy) != null ? grid.GetGridObject(cx, cy).GetPlacedObject() : null;
                    BuildingData pd = po != null ? po.GetBuildingData() : null;
                    if (pd != null && pd.buildingType == BuildingType.Road) { hit = true; break; }
                    if (R55PlazaVisual.IsCellInPlaza(grid, cx, cy)) { hit = true; break; }
                }
                if (hit) m |= 1 << s;
            }
            return m;
        }

        private bool[] R123SeamsComputeRoot(ER3Engine e)
        {
            int n = e.w * e.h;
            var root = new bool[n];
            if (!e.rules.require_fountain_root)
            {
                for (int i = 0; i < n; i++) if (e.road_at[i] >= 0) root[i] = true;
                return root;
            }
            if (e.fountain == null) return root;
            var q = new Queue<int>();
            for (int i = 0; i < n; i++)
            {
                if (e.road_at[i] < 0) continue;
                int x = i % e.w, y = i / e.w;
                if (FountainZone.IsPlazaCell(x, y) || FountainZone.IsAdjacentToPlaza(x, y)) { root[i] = true; q.Enqueue(i); }
            }
            while (q.Count > 0)
            {
                int i = q.Dequeue();
                int x = i % e.w, y = i / e.w;
                if (x > 0 && e.road_at[i - 1] >= 0 && !root[i - 1]) { root[i - 1] = true; q.Enqueue(i - 1); }
                if (x + 1 < e.w && e.road_at[i + 1] >= 0 && !root[i + 1]) { root[i + 1] = true; q.Enqueue(i + 1); }
                if (y > 0 && e.road_at[i - e.w] >= 0 && !root[i - e.w]) { root[i - e.w] = true; q.Enqueue(i - e.w); }
                if (y + 1 < e.h && e.road_at[i + e.w] >= 0 && !root[i + e.w]) { root[i + e.w] = true; q.Enqueue(i + e.w); }
            }
            return root;
        }

        private bool R123SeamsExpectedAccessible(ER3Engine e, bool[] root, ER3Building b)
        {
            if (b.is_road)
            {
                for (int yy = b.y; yy < b.y + b.h; yy++)
                    for (int xx = b.x; xx < b.x + b.w; xx++)
                        if (xx >= 0 && yy >= 0 && xx < e.w && yy < e.h && e.road_at[yy * e.w + xx] == b.uid && root[yy * e.w + xx]) return true;
                return false;
            }
            if (b.d.cat == "residence" || b.d.cat == "commerce")
            {
                int x0 = b.x, y0 = b.y, x1 = b.x + b.w - 1, y1 = b.y + b.h - 1;
                for (int yy = y0; yy <= y1; yy++)
                {
                    if (x0 - 1 >= 0 && e.road_at[yy * e.w + x0 - 1] >= 0 && root[yy * e.w + x0 - 1]) return true;
                    if (x1 + 1 < e.w && e.road_at[yy * e.w + x1 + 1] >= 0 && root[yy * e.w + x1 + 1]) return true;
                }
                for (int xx = x0; xx <= x1; xx++)
                {
                    if (y0 - 1 >= 0 && e.road_at[(y0 - 1) * e.w + xx] >= 0 && root[(y0 - 1) * e.w + xx]) return true;
                    if (y1 + 1 < e.h && e.road_at[(y1 + 1) * e.w + xx] >= 0 && root[(y1 + 1) * e.w + xx]) return true;
                }
                return false;
            }
            return true;
        }

        private Vector3 R123SeamsCellWorld(GridSystem g, float gx, float gy)
        {
            int ix = Mathf.FloorToInt(gx), iy = Mathf.FloorToInt(gy);
            Vector3 p = g.GetWorldPosition(ix, iy);
            Vector3 ex = g.GetWorldPosition(ix + 1, iy) - p;
            Vector3 ey = g.GetWorldPosition(ix, iy + 1) - p;
            return p + ex * (gx - ix) + ey * (gy - iy);
        }

        private IEnumerator R123SeamsShot(string file, int x0, int y0, int x1, int y1, float pad = 1.08f,
            int pw = 960, int ph = 540, float zoomMul = 1f, bool centerCell = false, float ccx = 0f, float ccy = 0f)
        {
            GridSystem g = BuildManager.Instance != null ? BuildManager.Instance.GetGrid() : null;
            if (cam == null) cam = Camera.main;
            if (g == null || cam == null) yield break;
            Vector3 p0 = g.GetWorldPosition(x0, y0), p1 = g.GetWorldPosition(x1, y0);
            Vector3 p2 = g.GetWorldPosition(x1, y1), p3 = g.GetWorldPosition(x0, y1);
            float xmin = Mathf.Min(Mathf.Min(p0.x, p1.x), Mathf.Min(p2.x, p3.x));
            float xmax = Mathf.Max(Mathf.Max(p0.x, p1.x), Mathf.Max(p2.x, p3.x));
            float ymin = Mathf.Min(Mathf.Min(p0.y, p1.y), Mathf.Min(p2.y, p3.y));
            float ymax = Mathf.Max(Mathf.Max(p0.y, p1.y), Mathf.Max(p2.y, p3.y));
            float cx = (xmin + xmax) * 0.5f, cy = (ymin + ymax) * 0.5f;
            if (centerCell)
            {
                Vector3 c = R123SeamsCellWorld(g, ccx, ccy);
                cx = c.x; cy = c.y;
            }
            float aspect = (float)pw / ph;
            float ortho = Mathf.Max((xmax - xmin) * 0.5f / aspect, (ymax - ymin) * 0.5f) * pad * zoomMul;
            cam.orthographic = true;
            cam.transform.position = new Vector3(cx, cy, -10f);
            cam.orthographicSize = ortho;
            string outFile = r123SeamsBeforePass ? file.Replace(".png", "_before.png") : file;
            r123SeamOrthos[outFile] = ortho;
            yield return null;
            yield return R61CaptureRaw("seams/" + outFile, pw, ph);
            if (r123SeamsBeforePass) r123SeamBeforeShots.Add(outFile);
            else r123SeamShots.Add(outFile);
        }

        private IEnumerator R123SeamsCaptureShots()
        {
            yield return R123SeamsShot("road_horizontal.png", 5, 69, 13, 73, 1.20f);
            yield return R123SeamsShot("road_vertical.png", 5, 59, 9, 67, 1.20f);
            yield return R123SeamsShot("road_diagonal.png", 5, 41, 18, 46, 1.15f);
            yield return R123SeamsShot("road_corner.png", 19, 69, 24, 74, 1.25f);
            yield return R123SeamsShot("road_t.png", 27, 69, 34, 74, 1.25f);
            yield return R123SeamsShot("road_cross.png", 41, 67, 48, 74, 1.25f);
            yield return R123SeamsShot("road_plaza.png", 18, 43, 44, 69, 1.06f);
            yield return R123SeamsShot("road_plaza_rim.png", 18, 49, 24, 54, 1.25f);
            yield return R123SeamsShot("road_building.png", 14, 51, 21, 58, 1.15f);
            yield return R123SeamsShot("buildings_adjacent.png", 51, 59, 60, 64, 1.15f);
            yield return R123SeamsShot("shop_orientations.png", 41, 37, 68, 51, 1.15f, 1280, 720);
            yield return R123SeamsShot("sizes.png", 41, 27, 68, 37, 1.15f, 1280, 720);
            yield return R123SeamsShot("map_edge.png", 0, 61, 5, 66, 1.20f);
            yield return R123SeamsShot("map_edge_bottom.png", 0, 4, 3, 9, 1.25f);
            yield return R123SeamsShot("plaza_cluster_wide.png", 14, 43, 44, 69, 1.06f, 960, 540, 1.18f);
            yield return R123SeamsShot("plaza_cluster_mid.png", 14, 43, 44, 69, 1.06f);
            yield return R123SeamsShot("plaza_cluster_close.png", 14, 43, 44, 69, 1.06f, 960, 540, 0.30f, true, 18f, 55f);
            yield return R123SeamsShot("gap_apron.png", 51, 59, 60, 64, 1.15f);
            yield return R123SeamsShot("gap_1cell.png", 59, 59, 70, 64, 1.15f);
            yield return R123SeamsShot("sidewalk_matrix.png", 7, 17, 37, 37, 1.05f, 1280, 720);
            yield return R123SeamsShot("road_end_caps.png", 4, 68, 13, 74, 1.15f);
        }

        private List<R123SeamItem> R123SeamsItemsOf(params string[] cases)
        {
            var list = new List<R123SeamItem>();
            foreach (R123SeamItem it in r123SeamItems)
                for (int i = 0; i < cases.Length; i++)
                    if (it.caseName == cases[i]) { list.Add(it); break; }
            return list;
        }

        private Dictionary<string, object> R123SeamsRow(string caseName, string category, string zoom, string shot,
            List<R123SeamItem> items, string notes, bool rootOk, bool gridRoadOk)
        {
            bool roadVis = true, roadGraph = rootOk && gridRoadOk, accOk = true;
            var cells = new List<object>();
            var bids = new List<string>();
            var details = new List<object>();
            var extra = "";
            foreach (R123SeamItem it in items)
            {
                if (!bids.Contains(it.bid)) bids.Add(it.bid);
                cells.Add(it.bid + "@" + it.x + "," + it.y + " " + it.w + "x" + it.h + " rot" + it.rot
                    + (it.state >= 0 ? " st" + it.state : "") + " uid=" + it.uid);
                if (it.bid == "road" || it.uid > 0)
                {
                    if (it.bid == "road")
                    {
                        bool rv = it.instOk && it.coordOk && it.maskEngOk && it.spriteEngOk;
                        if (!rv)
                        {
                            roadVis = false;
                            extra += " [road@" + it.x + "," + it.y + " eng=" + it.engMask + " grid=" + it.gridMask + " actual=" + it.actualMask + " sprite=" + it.sprite + "]";
                        }
                        if (!it.instOk || !it.coordOk || !it.accessibleOk) roadGraph = false;
                    }
                    if (!it.instOk || !it.accessibleOk || !it.visualConnectedOk)
                    {
                        accOk = false;
                        extra += " [acc@" + it.bid + "@" + it.x + "," + it.y + " got=" + it.expAccessible + "]";
                    }
                }
                var d = new Dictionary<string, object>
                {
                    ["uid"] = it.uid, ["bid"] = it.bid, ["x"] = it.x, ["y"] = it.y, ["w"] = it.w, ["h"] = it.h,
                    ["rot"] = it.rot, ["state"] = it.state, ["accessible"] = it.accessibleOk ? (object)it.expAccessible : "mismatch",
                    ["exp_accessible"] = it.expAccessible, ["accessible_ok"] = it.accessibleOk && it.visualConnectedOk,
                    ["sprite"] = it.sprite, ["data_fp"] = it.dataW + "x" + it.dataH, ["def_fp"] = it.defW + "x" + it.defH,
                    ["ui_fp"] = it.uiFpW + "x" + it.uiFpH,
                };
                if (it.bid == "road")
                {
                    d["eng_mask"] = it.engMask;
                    d["grid_mask"] = it.gridMask;
                    d["actual_mask"] = it.actualMask;
                    d["mask_eng_ok"] = it.maskEngOk;
                    d["mask_grid_ok"] = it.maskGridOk;
                    d["sprite_eng_ok"] = it.spriteEngOk;
                    d["sprite_grid_ok"] = it.spriteGridOk;
                    d["mat"] = it.mat;
                }
                if (it.storeChecked)
                {
                    d["store_expected"] = it.expectedSprite;
                    d["store_prefix"] = it.storePrefix;
                    d["store_orientation"] = it.storeOrientation;
                    d["store_variant"] = it.storeVariant;
                    d["store_sprite_ok"] = it.spriteOk;
                }
                details.Add(d);
            }
            string shotPath = "seams/" + shot;
            bool executed = items.Count > 0 && r123SeamsPlaceFail == 0;
            var row = new Dictionary<string, object>
            {
                ["case"] = caseName, ["category"] = category, ["cells"] = cells, ["bids"] = bids,
                ["zoom"] = zoom, ["shot"] = shotPath,
                ["road_visual_ok"] = roadVis, ["road_graph_ok"] = roadGraph, ["accessible_ok"] = accOk,
                ["executed"] = executed, ["skipped_reason"] = executed ? "" : "placement failed",
                ["notes"] = (notes ?? "") + extra, ["items"] = details,
            };
            float o;
            if (r123SeamOrthos.TryGetValue(shot, out o)) row["ortho"] = Math.Round((double)o, 3);
            return row;
        }

        private static void R123SeamsSideCell(int x, int y, int w, int h, int side, int i, out int cx, out int cy)
        {
            if (side == 0) { cx = x + w; cy = y + i; }
            else if (side == 1) { cx = x + i; cy = y + h; }
            else if (side == 2) { cx = x - 1; cy = y + i; }
            else { cx = x + i; cy = y - 1; }
        }

        private static bool R123SeamsGridRoad(GridSystem grid, int x, int y)
        {
            GridObject go = grid.GetGridObject(x, y);
            PlacedObject po = go != null ? go.GetPlacedObject() : null;
            BuildingData d = po != null ? po.GetBuildingData() : null;
            return d != null && d.buildingType == BuildingType.Road && !R55Boardwalk.IsBoardwalk(d);
        }

        private bool R123SeamsPlazaCoverage(EconomyR3Runtime r3, GridSystem grid, out int adjSides, out int fail, out string sample)
        {
            adjSides = 0; fail = 0; sample = "";
            foreach (ER3Building b in r3.engine.buildings)
            {
                if (b == null || !b.is_road) continue;
                BuildingInstance bi = r3.InstanceForUid(b.uid);
                BuildingData bd = bi != null ? bi.GetBuildingData() : null;
                if (bd != null && R55Boardwalk.IsBoardwalk(bd)) continue;
                for (int s = 0; s < 4; s++)
                {
                    int n = (s == 0 || s == 2) ? b.h : b.w;
                    bool sideRoad = false, sidePlaza = false;
                    for (int i = 0; i < n; i++)
                    {
                        R123SeamsSideCell(b.x, b.y, b.w, b.h, s, i, out int cx, out int cy);
                        if (R123SeamsGridRoad(grid, cx, cy)) sideRoad = true;
                        if (FountainZone.IsPlazaCell(cx, cy) || R55PlazaVisual.IsCellInPlaza(grid, cx, cy)) sidePlaza = true;
                    }
                    if (sideRoad || !sidePlaza) continue;
                    adjSides++;
                    if (!R123PlazaConnectors.CoversSide(b.x, b.y, s))
                    {
                        fail++;
                        if (sample.Length < 160) sample += "miss@" + b.x + "," + b.y + "s" + s + ";";
                        continue;
                    }
                    for (int k = 0; k < 3; k++)
                    {
                        float t = 0.2f + 0.3f * k;
                        float gx, gy;
                        if (s == 0) { gx = b.x + b.w - 0.15f; gy = b.y + b.h * t; }
                        else if (s == 1) { gx = b.x + b.w * t; gy = b.y + b.h - 0.15f; }
                        else if (s == 2) { gx = b.x + 0.15f; gy = b.y + b.h * t; }
                        else { gx = b.x + b.w * t; gy = b.y + 0.15f; }
                        if (R123PlazaConnectors.ContainsWorld(R123SeamsCellWorld(grid, gx, gy))) continue;
                        fail++;
                        if (sample.Length < 160) sample += "gap@" + b.x + "," + b.y + "s" + s + "t" + t + ";";
                        break;
                    }
                }
            }
            return fail == 0 && adjSides >= 4
                && R123PlazaConnectors.LastExpectedSides >= adjSides
                && R123PlazaConnectors.LastCoveredSides == R123PlazaConnectors.LastExpectedSides;
        }

        private bool R123SeamsSidewalkCoverage(EconomyR3Runtime r3, GridSystem grid, out int edges, out int fail, out string sample)
        {
            edges = 0; fail = 0; sample = "";
            foreach (R123SeamItem it in r123SeamItems)
            {
                if (it.bid == "road" || it.uid <= 0) continue;
                BuildingInstance inst = r3.InstanceForUid(it.uid);
                BuildingData bd = inst != null ? inst.GetBuildingData() : null;
                if (bd != null && (bd.buildingType == BuildingType.Road || FountainZone.IsFountain(bd))) continue;
                for (int s = 0; s < 4; s++)
                {
                    int n = (s == 0 || s == 2) ? it.h : it.w;
                    for (int i = 0; i < n; i++)
                    {
                        R123SeamsSideCell(it.x, it.y, it.w, it.h, s, i, out int cx, out int cy);
                        if (!R123SeamsGridRoad(grid, cx, cy)) continue;
                        edges++;
                        float ex, ey, rx, ry;
                        if (s == 0) { ex = it.x + it.w; ey = it.y + i + 0.5f; rx = it.x + it.w + 0.25f; ry = ey; }
                        else if (s == 1) { ex = it.x + i + 0.5f; ey = it.y + it.h; rx = ex; ry = it.y + it.h + 0.25f; }
                        else if (s == 2) { ex = it.x; ey = it.y + i + 0.5f; rx = it.x - 0.25f; ry = ey; }
                        else { ex = it.x + i + 0.5f; ey = it.y; rx = ex; ry = it.y - 0.25f; }
                        bool okEdge = R1236Seams.SidewalkContainsWorld(R123SeamsCellWorld(grid, ex, ey));
                        bool okRoad = R1236Seams.SidewalkContainsWorld(R123SeamsCellWorld(grid, rx, ry));
                        if (okEdge && okRoad) continue;
                        fail++;
                        if (sample.Length < 180) sample += it.bid + "@" + it.x + "," + it.y + "s" + s + "c" + i + (okEdge ? "e" : "E") + (okRoad ? "" : "R") + ";";
                    }
                }
            }
            return fail == 0 && edges >= 20 && R1236Seams.LastSidewalkStrips > 0;
        }

        private bool R123SeamsGapCheck(GridSystem grid, out string detail)
        {
            bool okAdj = R1236Seams.ApronContainsWorld(R123SeamsCellWorld(grid, 56f, 61.5f))
                && R1236Seams.ApronContainsWorld(R123SeamsCellWorld(grid, 56f, 62.5f));
            bool okGap = R1236Seams.ApronContainsWorld(R123SeamsCellWorld(grid, 64.5f, 61.5f))
                && R1236Seams.ApronContainsWorld(R123SeamsCellWorld(grid, 64.5f, 62.5f));
            detail = "aprons=" + R1236Seams.LastGapAprons + " adj=" + okAdj + " gap1=" + okGap;
            return R1236Seams.LastGapAprons >= 2 && okAdj && okGap;
        }

        private bool R123SeamsCapCheck(GridSystem grid, out int expected, out int fail, out string sample)
        {
            expected = 0; fail = 0; sample = "";
            foreach (R123SeamItem it in r123SeamItems)
            {
                if (it.bid != "road") continue;
                for (int s = 0; s < 4; s++)
                {
                    if (!R1236Seams.IsDeadEndSide(grid, it.x, it.y, it.w, it.h, s)) continue;
                    expected++;
                    if (!R1236Seams.HasEndCap(it.x, it.y, s))
                    {
                        fail++;
                        if (sample.Length < 160) sample += "miss@" + it.x + "," + it.y + "s" + s + ";";
                        continue;
                    }
                    float mx, my, nx, ny;
                    if (s == 0) { mx = it.x + it.w; my = it.y + it.h * 0.5f; nx = 0.25f; ny = 0f; }
                    else if (s == 1) { mx = it.x + it.w * 0.5f; my = it.y + it.h; nx = 0f; ny = 0.25f; }
                    else if (s == 2) { mx = it.x; my = it.y + it.h * 0.5f; nx = -0.25f; ny = 0f; }
                    else { mx = it.x + it.w * 0.5f; my = it.y; nx = 0f; ny = -0.25f; }
                    if (R1236Seams.CapContainsWorld(R123SeamsCellWorld(grid, mx + nx, my + ny))) continue;
                    fail++;
                    if (sample.Length < 160) sample += "geom@" + it.x + "," + it.y + "s" + s + ";";
                }
            }
            return fail == 0 && expected > 0 && R1236Seams.LastEndCaps == expected;
        }

        private IEnumerator RunR123Seams()
        {
            float t0 = Time.realtimeSinceStartup;
            Application.runInBackground = true;
            r123SeamItems.Clear(); r123SeamShots.Clear(); r123SeamBeforeShots.Clear(); r123SeamOrthos.Clear();
            r123SeamSkips.Clear(); r123SeamPlaceFails.Clear(); r123SeamRejectCsv.Clear();
            r123SeamsPlaceFail = 0;
            r123SeamsBeforePass = false;
            yield return WaitActive(30f);
            if (cam == null) cam = Camera.main;
            GameManager gm = GameManager.Instance;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            if (gm == null || r3 == null || r3.engine == null || cam == null)
            {
                Check("r123 seams runtime", false);
                yield break;
            }
            yield return PrepareDay(9);
            r3 = EconomyR3Runtime.Instance;
            ER3Engine e = r3 != null ? r3.engine : null;
            if (e == null || e.fountain == null)
            {
                Check("r123 seams engine day9", false);
                yield break;
            }
            R6SetFunds(e, 400000);
            // day9 按正式兼容规则授权 d.day<=9 建筑，构造合法场景
            e.MigrateLegacyProgression();
            r3.SyncHud();
            Time.timeScale = 0f;
            Check("r123 seams day9 legacy progress unlocks gated shops",
                e.Unlocked("lamp") && e.Unlocked("grocery") && e.Unlocked("fish_shop") && e.Unlocked("flower_shop")
                && e.Unlocked("cafe") && e.Unlocked("courtyard_house"),
                "legacy=" + e.legacy_unlocked.Count + " xp=" + e.xp.ToString("0", CultureInfo.InvariantCulture) + " level=" + e.Level);
            R61SetLighting(0.68f);
            CameraController cc = ui != null ? ui.CameraCtrl : null;
            bool ccWas = cc != null && cc.enabled;
            if (cc != null) cc.enabled = false;
            Directory.CreateDirectory(Path.Combine(outDir, "seams"));
            Check("r123 seams day9 engine", e.day == 9 && e.fountain != null, "day=" + e.day + " funds=" + e.funds.ToString("0"));
            Check("r123 seams town visuals active", R57RoadStyle.RuntimeActive && R6Integration.TownActive,
                "r57=" + R57RoadStyle.RuntimeActive + " town=" + R6Integration.TownActive + " scheme=" + R57RoadStyle.Scheme + " enabled=" + R57RoadStyle.Enabled);

            // 1) road directions / diagonal / shapes
            R123SeamsPlace(e, "road_horizontal", "road", 6, 70);
            R123SeamsPlace(e, "road_horizontal", "road", 8, 70);
            R123SeamsPlace(e, "road_horizontal", "road", 10, 70);
            R123SeamsPlace(e, "road_vertical", "road", 6, 60);
            R123SeamsPlace(e, "road_vertical", "road", 6, 62);
            R123SeamsPlace(e, "road_vertical", "road", 6, 64);
            R123SeamsPlace(e, "road_diagonal", "road", 6, 42);
            R123SeamsPlace(e, "road_diagonal", "road", 8, 42);
            R123SeamsPlace(e, "road_diagonal", "road", 8, 44);
            R123SeamsPlace(e, "road_diagonal", "road", 10, 44);
            R123SeamsPlace(e, "road_diagonal", "road", 14, 42);
            R123SeamsPlace(e, "road_diagonal", "road", 16, 44);
            R123SeamsPlace(e, "road_corner", "road", 20, 70);
            R123SeamsPlace(e, "road_corner", "road", 22, 70);
            R123SeamsPlace(e, "road_corner", "road", 20, 72);
            R123SeamsPlace(e, "road_t", "road", 28, 70);
            R123SeamsPlace(e, "road_t", "road", 30, 70);
            R123SeamsPlace(e, "road_t", "road", 32, 70);
            R123SeamsPlace(e, "road_t", "road", 30, 72);
            R123SeamsPlace(e, "road_cross", "road", 44, 70);
            R123SeamsPlace(e, "road_cross", "road", 42, 70);
            R123SeamsPlace(e, "road_cross", "road", 46, 70);
            R123SeamsPlace(e, "road_cross", "road", 44, 68);
            R123SeamsPlace(e, "road_cross", "road", 44, 72);
            // 2) plaza four sides + rim + connected building chain
            R123SeamsPlace(e, "road_plaza", "road", 19, 55);
            R123SeamsPlace(e, "road_plaza", "road", 41, 55);
            R123SeamsPlace(e, "road_plaza", "road", 30, 66);
            R123SeamsPlace(e, "road_plaza", "road", 30, 44);
            R123SeamsPlace(e, "road_plaza_rim", "road", 19, 51);
            R123SeamsPlace(e, "road_building", "road", 17, 55);
            R123SeamsPlace(e, "road_building", "road", 15, 55);
            R123SeamsPlace(e, "road_building", "stall", 15, 53);
            // 3) adjacent buildings
            R123SeamsPlace(e, "adjacent_buildings", "harbor_hut", 52, 60);
            R123SeamsPlace(e, "adjacent_buildings", "grocery", 56, 60, 0, 0);
            // 4) long shop variants / orientations
            R123SeamsPlace(e, "shop_orientations", "fish_shop", 42, 38, 0, 0);
            R123SeamsPlace(e, "shop_orientations", "fish_shop", 47, 38, 1, 1);
            R123SeamsPlace(e, "shop_orientations", "cafe", 53, 38, 0, 2);
            R123SeamsPlace(e, "shop_orientations", "cafe", 60, 38, 1, 5);
            R123SeamsPlace(e, "shop_orientations", "flower_shop", 42, 44, 0, 0);
            R123SeamsPlace(e, "shop_orientations", "flower_shop", 47, 44, 1, 5);
            R123SeamsPlace(e, "shop_orientations", "grocery", 52, 44, 1, 1);
            R123SeamsPlace(e, "shop_orientations", "grocery", 57, 44, 0, 4);
            R123SeamsPlace(e, "shop_orientations", "cafe", 62, 44, 0, 0);
            // 5) sizes 1x1 / 2x2 / 4x4 / 6x6 / 8x8
            R123SeamsPlace(e, "sizes", "lamp", 42, 28);
            R123SeamsPlace(e, "sizes", "stall", 44, 28);
            R123SeamsPlace(e, "sizes", "flower_shop", 47, 28, 0, 0);
            R123SeamsPlace(e, "sizes", "cafe", 52, 28, 0, 0);
            R123SeamsPlace(e, "sizes", "courtyard_house", 59, 28);
            // 6) map edge cases
            R123SeamsPlace(e, "map_edge", "road", 0, 62);
            R123SeamsPlace(e, "map_edge", "road", 2, 62);
            R123SeamsPlace(e, "map_edge", "stall", 0, 64);
            R123SeamsPlace(e, "map_edge_bottom", "road", 0, 5);
            R123SeamsPlace(e, "map_edge_bottom", "lamp", 0, 7);
            // 7) road_edges: full shared edges for sizes/orientations
            R123SeamsPlace(e, "road_edges", "road", 8, 20);
            R123SeamsPlace(e, "road_edges", "road", 10, 20);
            R123SeamsPlace(e, "road_edges", "road", 12, 20);
            R123SeamsPlace(e, "road_edges", "road", 14, 20);
            R123SeamsPlace(e, "road_edges", "flower_shop", 8, 22, 0, 0);
            R123SeamsPlace(e, "road_edges", "stall", 12, 22);
            R123SeamsPlace(e, "road_edges", "lamp", 14, 22);
            R123SeamsPlace(e, "road_edges", "cafe", 18, 18, 0, 0);
            R123SeamsPlace(e, "road_edges", "road", 24, 18);
            R123SeamsPlace(e, "road_edges", "road", 24, 20);
            R123SeamsPlace(e, "road_edges", "road", 24, 22);
            R123SeamsPlace(e, "road_edges", "courtyard_house", 26, 18);
            R123SeamsPlace(e, "road_edges", "road", 34, 18);
            R123SeamsPlace(e, "road_edges", "road", 34, 20);
            R123SeamsPlace(e, "road_edges", "road", 34, 22);
            R123SeamsPlace(e, "road_edges", "road", 34, 24);
            R123SeamsPlace(e, "road_edges", "fish_shop", 8, 30, 0, 0);
            R123SeamsPlace(e, "road_edges", "road", 12, 30);
            R123SeamsPlace(e, "road_edges", "road", 12, 32);
            R123SeamsPlace(e, "road_edges", "road", 12, 34);
            R123SeamsPlace(e, "road_edges", "fish_shop", 16, 30, 1, 1);
            R123SeamsPlace(e, "road_edges", "road", 20, 30);
            R123SeamsPlace(e, "road_edges", "road", 20, 32);
            R123SeamsPlace(e, "road_edges", "road", 20, 34);
            // 8) 1-cell gap pair
            R123SeamsPlace(e, "gap_1cell", "harbor_hut", 60, 60);
            R123SeamsPlace(e, "gap_1cell", "grocery", 65, 60, 0, 0);

            e = r3.engine;
            e.EnsureComputed();
            r3.SyncAllVisuals();
            if (R57RoadStyle.RuntimeActive) R57RoadStyle.RefreshAllRoads();
            else r3.RefreshRoadSprites();
            yield return null;
            yield return null;

            GridSystem grid = BuildManager.Instance.GetGrid();
            bool[] root = R123SeamsComputeRoot(e);
            int rootDiff = 0;
            bool rootLen = e.inRoot != null && root.Length == e.inRoot.Length;
            if (rootLen) for (int i = 0; i < root.Length; i++) if (root[i] != e.inRoot[i]) rootDiff++;
            bool rootOk = rootLen && rootDiff == 0;
            int gridRoadDiff = 0;
            string gridRoadSample = "";
            for (int y = 0; y < e.h; y++)
                for (int x = 0; x < e.w; x++)
                {
                    bool eng = e.road_at != null && e.road_at[y * e.w + x] >= 0;
                    PlacedObject po = grid.GetGridObject(x, y) != null ? grid.GetGridObject(x, y).GetPlacedObject() : null;
                    BuildingData pd = po != null ? po.GetBuildingData() : null;
                    bool gr = pd != null && pd.buildingType == BuildingType.Road;
                    if (eng != gr)
                    {
                        gridRoadDiff++;
                        if (gridRoadSample.Length < 160) gridRoadSample += "(" + x + "," + y + ")";
                    }
                }
            bool gridRoadOk = gridRoadDiff == 0;
            int plazaVisDiff = 0;
            string plazaSample = "";
            for (int y = 42; y <= 70; y++)
                for (int x = 18; x <= 45; x++)
                {
                    bool fz = FountainZone.IsPlazaCell(x, y);
                    bool pv = R55PlazaVisual.IsCellInPlaza(grid, x, y);
                    if (fz != pv)
                    {
                        plazaVisDiff++;
                        if (plazaSample.Length < 120) plazaSample += "(" + x + "," + y + ")";
                    }
                }
            int engineRoads = 0, visualRoads = 0;
            foreach (ER3Building b in e.buildings) if (b.is_road) engineRoads++;
            if (BuildManager.Instance != null && BuildManager.Instance.buildingParent != null)
                foreach (BuildingInstance bi in BuildManager.Instance.buildingParent.GetComponentsInChildren<BuildingInstance>(true))
                {
                    if (bi == null) continue;
                    BuildingData bd = bi.GetBuildingData();
                    if (bd != null && bd.buildingType == BuildingType.Road) visualRoads++;
                }
            int refreshTiles = R57RoadStyle.LastRefreshTiles;
            bool refreshCover = R57RoadStyle.RuntimeActive && refreshTiles == engineRoads && engineRoads == visualRoads && engineRoads > 0;

            int visFail = 0, gridMaskFail = 0, coordFail = 0, accFail = 0, storeFail = 0, fpFail = 0;
            string visSample = "", gridMaskSample = "", accSample = "", storeSample = "", fpSample = "";
            foreach (R123SeamItem it in r123SeamItems)
            {
                ER3Building b;
                bool has = e.by_uid.TryGetValue(it.uid, out b) && b != null;
                BuildingInstance inst = r3.InstanceForUid(it.uid);
                it.instOk = has && inst != null;
                if (!has)
                {
                    visFail++; accFail++;
                    if (visSample.Length < 220) visSample += "missing " + it.bid + "@" + it.x + "," + it.y + ";";
                    continue;
                }
                if (b.is_road)
                {
                    it.engMask = R123SeamsRoadMask(e, b, true);
                    it.gridMask = R123SeamsGridMask(grid, b);
                    it.actualMask = -1;
                    if (inst != null)
                    {
                        int gx, gy;
                        grid.GetXY(inst.transform.position, out gx, out gy);
                        it.coordOk = gx == b.x && gy == b.y;
                        if (!it.coordOk) coordFail++;
                        int variant = R54RoadStyle.VariantFor(gx, gy);
                        SpriteRenderer sr = inst.GetComponent<SpriteRenderer>();
                        Sprite sp = sr != null ? sr.sprite : null;
                        it.actualMask = R123SeamsParseMask(sp);
                        it.sprite = sp != null ? sp.name : "";
                        it.mat = sr != null && sr.sharedMaterial != null ? sr.sharedMaterial.name : "";
                        it.spriteGridOk = R123SeamsSpriteMatch(it.sprite, it.gridMask, variant);
                        it.spriteEngOk = R123SeamsSpriteMatch(it.sprite, it.engMask, variant);
                        it.maskGridOk = it.actualMask == it.gridMask;
                        it.maskEngOk = it.actualMask == it.engMask;
                        if (!it.maskGridOk || !it.spriteGridOk || !it.coordOk)
                        {
                            gridMaskFail++;
                            if (gridMaskSample.Length < 220) gridMaskSample += "road@" + b.x + "," + b.y + " grid=" + it.gridMask + " actual=" + it.actualMask + " sprite=" + it.sprite + ";";
                        }
                        if (!it.maskEngOk || !it.spriteEngOk)
                        {
                            visFail++;
                            if (visSample.Length < 220) visSample += "road@" + b.x + "," + b.y + " eng=" + it.engMask + " grid=" + it.gridMask + " actual=" + it.actualMask + ";";
                        }
                    }
                    else { visFail++; gridMaskFail++; }
                }
                if (it.bid != "road") it.roadAdjMask = R123SeamsRoadMask(e, b, true);
                it.expAccessible = R123SeamsExpectedAccessible(e, root, b);
                it.accessibleOk = b.accessible == it.expAccessible;
                bool wantConn = (b.d.cat == "residence" || b.d.cat == "commerce") ? b.accessible : true;
                it.visualConnectedOk = inst != null && inst.IsConnectedToRoad == wantConn;
                if (!it.accessibleOk || !it.visualConnectedOk)
                {
                    accFail++;
                    if (accSample.Length < 220) accSample += it.bid + "@" + b.x + "," + b.y + " engine=" + b.accessible + " exp=" + it.expAccessible + " visual=" + (inst != null && inst.IsConnectedToRoad) + ";";
                }
                if (it.storeChecked && !it.spriteOk)
                {
                    storeFail++;
                    if (storeSample.Length < 220) storeSample += it.bid + "@" + b.x + "," + b.y + " got=" + it.sprite + " want=" + it.expectedSprite + ";";
                }
                bool fpOk = it.defW == it.w && it.defH == it.h && it.dataW == it.defW && it.dataH == it.defH
                    && it.uiFpW == it.w && it.uiFpH == it.h;
                if (!fpOk)
                {
                    fpFail++;
                    if (fpSample.Length < 220) fpSample += it.bid + " engine=" + it.w + "x" + it.h + " def=" + it.defW + "x" + it.defH + " data=" + it.dataW + "x" + it.dataH + " ui=" + it.uiFpW + "x" + it.uiFpH + ";";
                }
            }

            // —— 非法输入拒绝用例（与合法场景分开保留）——
            int rejBuildings = e.buildings.Count;
            int rejUids = e.by_uid.Count;
            r123SeamRejectCsv.Clear();
            ER3Building occTry = e.Place("stall", 15, 53, active: true, rot: 0, quiet: true);
            bool occRej = occTry == null && e.buildings.Count == rejBuildings && e.by_uid.Count == rejUids;
            Check("r123 seams reject occupied cell", occRej,
                "cell=15,53 occupied=stall got=" + (occTry != null ? occTry.uid.ToString() : "null") + " delta=" + (e.buildings.Count - rejBuildings));
            r123SeamRejectCsv.Add(R123SeamsRejectRow("reject_occupied", "stall", 15, 53, 0, occRej, "cell occupied by placed stall"));

            int plx = -1, ply = -1;
            for (int y = 0; y < e.h - 1 && plx < 0; y++)
                for (int x = 0; x < e.w - 1; x++)
                {
                    if (!FountainZone.IsPlazaCell(x, y)) continue;
                    if (e.road_at != null && e.road_at[y * e.w + x] >= 0) continue;
                    bool covered = false;
                    foreach (ER3Building eb in e.buildings)
                    {
                        if (eb == null) continue;
                        if (x >= eb.x && x < eb.x + eb.w && y >= eb.y && y < eb.y + eb.h) { covered = true; break; }
                    }
                    if (covered) continue;
                    plx = x; ply = y; break;
                }
            ER3Building plzTry = plx >= 0 ? e.Place("stall", plx, ply, active: true, rot: 0, quiet: true) : null;
            bool plazaRej = plx >= 0 && plzTry == null && e.buildings.Count == rejBuildings && e.by_uid.Count == rejUids;
            Check("r123 seams reject plaza cell", plazaRej, "cell=" + plx + "," + ply + " got=" + (plzTry != null ? plzTry.uid.ToString() : "null"));
            r123SeamRejectCsv.Add(R123SeamsRejectRow("reject_plaza", "stall", plx, ply, 0, plazaRej, "inside fountain plaza"));

            int rfx = -1, rfy = -1;
            for (int y = 0; y < e.h && rfx < 0; y++)
                for (int x = 0; x < e.w; x++)
                {
                    if (!e.CanPlace("stall", x, y, -1, 0)) continue;
                    rfx = x; rfy = y; break;
                }
            double fundsKeep = e.funds;
            e.funds = 0;
            ER3Building moneyTry = rfx >= 0 ? e.Place("stall", rfx, rfy, active: true, rot: 0, quiet: true) : null;
            bool fundsRej = rfx >= 0 && moneyTry == null && e.buildings.Count == rejBuildings && e.by_uid.Count == rejUids;
            e.funds = fundsKeep;
            Check("r123 seams reject insufficient funds", fundsRej,
                "cell=" + rfx + "," + rfy + " got=" + (moneyTry != null ? moneyTry.uid.ToString() : "null") + " funds=0 cost=" + (e.Def("stall") != null ? e.Def("stall").cost.ToString("0") : "-"));
            r123SeamRejectCsv.Add(R123SeamsRejectRow("reject_funds", "stall", rfx, rfy, 0, fundsRej, "funds=0"));

            ER3Engine fresh = new ER3Engine(EconomyR3Mode.RealMap, EconomyR3Mode.Config, playthrough: 1, init_fountain: true);
            ER3BuildingDef freshCafe = fresh.Def("cafe");
            string freshWhy = freshCafe != null ? fresh.LockReason(freshCafe) : "no def";
            ER3Building lockTry = fresh.Place("cafe", 20, 20, active: true, rot: 0, quiet: true);
            bool lockRej = !fresh.Unlocked("cafe") && !string.IsNullOrEmpty(freshWhy) && lockTry == null;
            Check("r123 seams reject locked cafe on fresh day-1 engine", lockRej,
                "unlocked=" + fresh.Unlocked("cafe") + " reason=" + freshWhy + " got=" + (lockTry != null ? lockTry.uid.ToString() : "null"));
            r123SeamRejectCsv.Add(R123SeamsRejectRow("reject_locked", "cafe", 20, 20, 0, lockRej, "fresh day-1 engine: " + freshWhy));

            // 放置明细 CSV：坐标/朝向/占地/解锁/资金/占格/邻路/可达/精灵
            var pCsv = new StringBuilder();
            pCsv.AppendLine("case,bid,uid,x,y,w,h,rot,store_state,def_fp,data_fp,ui_fp,unlocked,funds,grid_free,road_sides,accessible,sprite,expected_sprite,store_sprite_ok,placed,note");
            var inv = CultureInfo.InvariantCulture;
            foreach (R123SeamItem it in r123SeamItems)
            {
                ER3Building pb;
                bool okUid = it.uid > 0 && e.by_uid.TryGetValue(it.uid, out pb) && pb != null;
                pCsv.AppendLine(string.Join(",", new[]
                {
                    CsvField(it.caseName), it.bid, it.uid.ToString(), it.x.ToString(), it.y.ToString(), it.w.ToString(), it.h.ToString(), it.rot.ToString(),
                    it.state.ToString(), it.defW + "x" + it.defH, it.dataW + "x" + it.dataH, it.uiFpW + "x" + it.uiFpH,
                    it.unlockedAtPlace ? "1" : "0", it.fundsAtPlace.ToString("0.##", inv), it.gridFreeAtPlace ? "1" : "0",
                    it.roadAdjMask.ToString(), it.accessibleOk ? (it.expAccessible ? "1" : "0") : "mismatch",
                    CsvField(it.sprite), CsvField(it.expectedSprite), it.storeChecked ? (it.spriteOk ? "1" : "0") : "-",
                    okUid ? "1" : "0", CsvField(it.storeChecked ? "" : "")
                }));
            }
            foreach (Dictionary<string, object> pf in r123SeamPlaceFails)
            {
                pCsv.AppendLine(string.Join(",", new[]
                {
                    CsvField(pf["case"].ToString()), pf["bid"].ToString(), "-1", pf["x"].ToString(), pf["y"].ToString(),
                    pf["w"].ToString(), pf["h"].ToString(), pf["rot"].ToString(), "-1", pf["w"] + "x" + pf["h"],
                    pf["data_fp"].ToString(), pf["ui_fp"].ToString(), ((bool)pf["unlocked"]) ? "1" : "0",
                    ((double)pf["funds"]).ToString("0.##", inv), ((bool)pf["grid_free"]) ? "1" : "0", "-", "-", "", "", "-", "0",
                    CsvField(pf["lock_reason"].ToString() + " canPlace=" + pf["can_place"])
                }));
            }
            foreach (string rr in r123SeamRejectCsv) pCsv.AppendLine(rr);
            File.WriteAllText(Path.Combine(outDir, "seams_placements.csv"), pCsv.ToString(), new UTF8Encoding(false));

            int plazaAdjSides, plazaFail, swEdges, swFail, capExpected, capFail;
            string plazaCovSample, swSample, capSample, gapDetail;
            bool connOk = R123SeamsPlazaCoverage(r3, grid, out plazaAdjSides, out plazaFail, out plazaCovSample);
            bool swOk = R123SeamsSidewalkCoverage(r3, grid, out swEdges, out swFail, out swSample);
            bool gapOk = R123SeamsGapCheck(grid, out gapDetail);
            bool capOk = R123SeamsCapCheck(grid, out capExpected, out capFail, out capSample);
            int seamStrips = R1236Seams.LastSidewalkStrips;
            int seamCells = R1236Seams.LastSidewalkCells;
            int seamAprons = R1236Seams.LastGapAprons;
            int seamCaps = R1236Seams.LastEndCaps;

            // after shots
            yield return R123SeamsCaptureShots();
            // before baseline: legacy overlays/connectors, no new seam layers
            r123SeamsBeforePass = true;
            R1236Seams.Enabled = false;
            R123PlazaConnectors.Legacy = true;
            R57RoadStyle.RefreshAllRoads();
            yield return null;
            yield return null;
            yield return R123SeamsCaptureShots();
            r123SeamsBeforePass = false;
            R1236Seams.Enabled = true;
            R123PlazaConnectors.Legacy = false;
            R57RoadStyle.RefreshAllRoads();
            yield return null;
            yield return null;

            bool overlayOk = !R57RoadStyle.Sidewalks || (swOk && seamStrips > 0);

            bool sizeOk = false;
            string sizeSummary = "";
            var sizeSet = new HashSet<string>();
            foreach (R123SeamItem it in r123SeamItems)
            {
                if (it.caseName != "sizes") continue;
                sizeSet.Add(it.w + "x" + it.h);
                if (sizeSummary.Length > 0) sizeSummary += ",";
                sizeSummary += it.bid + "=" + it.w + "x" + it.h;
            }
            sizeOk = sizeSet.Contains("1x1") && sizeSet.Contains("2x2") && sizeSet.Contains("4x4") && sizeSet.Contains("6x6") && sizeSet.Contains("8x8");

            int shotsExist = 0, beforeExist = 0;
            foreach (string s in r123SeamShots) if (File.Exists(Path.Combine(outDir, "seams", s))) shotsExist++;
            foreach (string s in r123SeamBeforeShots) if (File.Exists(Path.Combine(outDir, "seams", s))) beforeExist++;
            bool beforeOk = r123SeamBeforeShots.Count == r123SeamShots.Count && beforeExist == r123SeamBeforeShots.Count && r123SeamBeforeShots.Count >= 17;

            // matrix rows
            var rows = new List<object>();
            rows.Add(R123SeamsRow("road_horizontal", "road_direction", "mid", "road_horizontal.png", R123SeamsItemsOf("road_horizontal"), "3 tiles horizontal masks 1/5/4", rootOk, gridRoadOk));
            rows.Add(R123SeamsRow("road_vertical", "road_direction", "mid", "road_vertical.png", R123SeamsItemsOf("road_vertical"), "3 tiles vertical masks 2/10/8", rootOk, gridRoadOk));
            rows.Add(R123SeamsRow("road_diagonal", "road_diagonal", "mid", "road_diagonal.png", R123SeamsItemsOf("road_diagonal"), "stair 4-connected + corner-touch pair masks 0/0", rootOk, gridRoadOk));
            rows.Add(R123SeamsRow("road_corner", "road_shape", "mid", "road_corner.png", R123SeamsItemsOf("road_corner"), "corner center mask 3", rootOk, gridRoadOk));
            rows.Add(R123SeamsRow("road_t", "road_shape", "mid", "road_t.png", R123SeamsItemsOf("road_t"), "T center mask 7", rootOk, gridRoadOk));
            rows.Add(R123SeamsRow("road_cross", "road_shape", "mid", "road_cross.png", R123SeamsItemsOf("road_cross"), "cross center mask 15", rootOk, gridRoadOk));
            rows.Add(R123SeamsRow("road_plaza", "road_plaza", "mid", "road_plaza.png", R123SeamsItemsOf("road_plaza"),
                "4 plaza sides; connectors LastSides=" + R123PlazaConnectors.LastSides, rootOk, gridRoadOk));
            rows.Add(R123SeamsRow("road_plaza_rim", "plaza_rim", "mid", "road_plaza_rim.png", R123SeamsItemsOf("road_plaza_rim"),
                "rim cell (21,51)/(21,52) in FountainZone but not R55PlazaVisual; plazaCellMismatch=" + plazaVisDiff + " " + plazaSample, rootOk, gridRoadOk));
            rows.Add(R123SeamsRow("road_building", "road_building", "mid", "road_building.png", R123SeamsItemsOf("road_building"),
                "chain rooted via plaza road; stall accessible=true; sidewalk strips=" + seamStrips, rootOk, gridRoadOk));
            var clusterItems = R123SeamsItemsOf("road_plaza", "road_building");
            rows.Add(R123SeamsRow("road_plaza_building_wide", "zoom_levels", "wide", "plaza_cluster_wide.png", clusterItems, "ortho x1.18", rootOk, gridRoadOk));
            rows.Add(R123SeamsRow("road_plaza_building_mid", "zoom_levels", "mid", "plaza_cluster_mid.png", clusterItems, "ortho x1.0", rootOk, gridRoadOk));
            rows.Add(R123SeamsRow("road_plaza_building_close", "zoom_levels", "close", "plaza_cluster_close.png", clusterItems, "ortho x0.30 centered on chain seam", rootOk, gridRoadOk));
            rows.Add(R123SeamsRow("buildings_adjacent", "buildings_adjacent", "mid", "buildings_adjacent.png", R123SeamsItemsOf("adjacent_buildings"), "harbor_hut 4x4 + grocery 4x4 shared edge", rootOk, gridRoadOk));
            rows.Add(R123SeamsRow("shop_orientations", "shop_orientation", "mid", "shop_orientations.png", R123SeamsItemsOf("shop_orientations"), "fish_shop rot0/1 4x6; cafe/grocery/flower_shop variant+orientation", rootOk, gridRoadOk));
            rows.Add(R123SeamsRow("sizes", "building_size", "mid", "sizes.png", R123SeamsItemsOf("sizes"), sizeSummary, rootOk, gridRoadOk));
            rows.Add(R123SeamsRow("map_edge", "map_edge", "mid", "map_edge.png", R123SeamsItemsOf("map_edge"), "left map border x=0 road+stall", rootOk, gridRoadOk));
            rows.Add(R123SeamsRow("map_edge_bottom", "map_edge", "mid", "map_edge_bottom.png", R123SeamsItemsOf("map_edge_bottom"), "near bottom-left land border y=5 road+lamp", rootOk, gridRoadOk));
            rows.Add(R123SeamsRow("road_edges", "road_building", "mid", "sidewalk_matrix.png", R123SeamsItemsOf("road_edges"),
                "full shared edges for stall/lamp/4x4/6x6/8x8/4x6; strips=" + seamStrips + " cells=" + seamCells, rootOk, gridRoadOk));
            rows.Add(R123SeamsRow("gap_apron", "buildings_gap", "mid", "gap_apron.png", R123SeamsItemsOf("adjacent_buildings"),
                "adjacent pair apron; " + gapDetail, rootOk, gridRoadOk));
            rows.Add(R123SeamsRow("gap_1cell", "buildings_gap", "mid", "gap_1cell.png", R123SeamsItemsOf("gap_1cell"),
                "1-cell gap pair apron; " + gapDetail, rootOk, gridRoadOk));
            rows.Add(R123SeamsRow("road_end_caps", "road_end", "mid", "road_end_caps.png", R123SeamsItemsOf("road_horizontal"),
                "dead-end arc caps=" + seamCaps + " expected=" + capExpected, rootOk, gridRoadOk));

            var matrix = new Dictionary<string, object>
            {
                ["schema"] = "r123-seams-2",
                ["generated_at"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                ["day"] = e.day,
                ["resolution_default"] = "960x540",
                ["resolution_wide"] = "1280x720 (shop_orientations, sizes, sidewalk_matrix)",
                ["engine_road_count"] = engineRoads,
                ["visual_road_count"] = visualRoads,
                ["refresh_tiles"] = refreshTiles,
                ["plaza_connector_sides"] = R123PlazaConnectors.LastSides,
                ["plaza_connector_expected_sides"] = R123PlazaConnectors.LastExpectedSides,
                ["plaza_connector_covered_sides"] = R123PlazaConnectors.LastCoveredSides,
                ["plaza_adjacent_sides_checked"] = plazaAdjSides,
                ["plaza_connector_fail"] = plazaFail,
                ["sidewalk_strips"] = seamStrips,
                ["sidewalk_cells"] = seamCells,
                ["sidewalk_edges_checked"] = swEdges,
                ["sidewalk_fail"] = swFail,
                ["gap_aprons"] = seamAprons,
                ["end_caps"] = seamCaps,
                ["end_caps_expected"] = capExpected,
                ["before_shots"] = r123SeamBeforeShots.Count,
                ["plaza_visual_active"] = R55PlazaVisual.ActiveCount,
                ["plaza_cell_mismatch_count"] = plazaVisDiff,
                ["plaza_cell_mismatch_sample"] = plazaSample,
                ["root_bfs_ok"] = rootOk,
                ["grid_road_match_ok"] = gridRoadOk,
                ["place_fail"] = r123SeamsPlaceFail,
                ["place_failures"] = r123SeamPlaceFails,
                ["skipped_checks"] = r123SeamSkips,
                ["rows"] = rows,
            };
            R6Write("seams_matrix.json", matrix);

            bool prepOk = r123SeamsPlaceFail == 0;
            Check("r123 seams placements all ok", prepOk, "fail=" + r123SeamsPlaceFail + " items=" + r123SeamItems.Count);
            R123SeamsDependentCheck("r123 seams engine road graph matches bfs", prepOk, rootOk && gridRoadOk, "rootDiff=" + rootDiff + " gridRoadDiff=" + gridRoadDiff + " " + gridRoadSample);
            R123SeamsDependentCheck("r123 seams road refresh covers engine roads", prepOk, refreshCover, "refreshTiles=" + refreshTiles + " engineRoads=" + engineRoads + " visualRoads=" + visualRoads);
            R123SeamsDependentCheck("r123 seams road sprites match grid masks", prepOk, gridMaskFail == 0 && coordFail == 0, "fail=" + gridMaskFail + " coordFail=" + coordFail + " " + gridMaskSample);
            R123SeamsDependentCheck("r123 seams road visuals match engine graph", prepOk, visFail == 0 && plazaVisDiff == 0,
                "maskMismatch=" + visFail + " " + visSample + " | plazaCellMismatch=" + plazaVisDiff + " " + plazaSample);
            R123SeamsDependentCheck("r123 seams plaza connectors road-plaza sides", prepOk, connOk,
                "adjSides=" + plazaAdjSides + " fail=" + plazaFail + " expected=" + R123PlazaConnectors.LastExpectedSides
                + " covered=" + R123PlazaConnectors.LastCoveredSides + " " + plazaCovSample);
            R123SeamsDependentCheck("r123 seams accessible matches engine expectation", prepOk, accFail == 0, "fail=" + accFail + " " + accSample);
            R123SeamsDependentCheck("r123 seams store sprites orientation/variant", prepOk, storeFail == 0, "fail=" + storeFail + " " + storeSample);
            R123SeamsDependentCheck("r123 seams footprints data/def/ui", prepOk, fpFail == 0, "fail=" + fpFail + " " + fpSample);
            R123SeamsDependentCheck("r123 seams sizes 1/2/4/6/8", prepOk, sizeOk, sizeSummary);
            R123SeamsDependentCheck("r123 seams road_building sidewalk overlay", prepOk, overlayOk,
                "sidewalks=" + R57RoadStyle.Sidewalks + " strips=" + seamStrips + " swOk=" + swOk);
            R123SeamsDependentCheck("r123 seams sidewalk road-building coverage", prepOk, swOk,
                "edges=" + swEdges + " fail=" + swFail + " strips=" + seamStrips + " cells=" + seamCells + " " + swSample);
            R123SeamsDependentCheck("r123 seams adjacent building gap apron", prepOk, gapOk, gapDetail);
            R123SeamsDependentCheck("r123 seams road-end arc caps", prepOk, capOk,
                "caps=" + seamCaps + " expected=" + capExpected + " fail=" + capFail + " " + capSample);
            Check("r123 seams before/after pairs captured", beforeOk,
                "after=" + r123SeamShots.Count + "/" + shotsExist + " before=" + r123SeamBeforeShots.Count + "/" + beforeExist);
            Check("r123 seams shots captured", shotsExist == r123SeamShots.Count && r123SeamShots.Count >= 17,
                "exist=" + shotsExist + "/" + r123SeamShots.Count);
            float elapsed = Time.realtimeSinceStartup - t0;
            Check("r123 seams elapsed under 90s", elapsed < 90f, "elapsed=" + elapsed.ToString("0.0"));

            R61SetLighting(-1f);
            Time.timeScale = 1f;
            if (cc != null) cc.enabled = ccWas;

            var summary = new Dictionary<string, object>
            {
                ["schema"] = "r123-seams-summary-1",
                ["rows"] = rows.Count,
                ["shots"] = r123SeamShots.Count,
                ["plaza_connector_sides"] = R123PlazaConnectors.LastSides,
                ["plaza_cell_mismatch_count"] = plazaVisDiff,
                ["road_visual_fail"] = visFail,
                ["place_fail"] = r123SeamsPlaceFail,
                ["skipped_checks"] = r123SeamSkips.Count,
                ["elapsed_seconds"] = Math.Round((double)elapsed, 2),
                ["pass"] = pass, ["fail"] = fail,
            };
            R6Write("seams_summary.json", summary);
            Debug.Log("[R123Seams] done rows=" + rows.Count + " shots=" + r123SeamShots.Count + " maskMismatch=" + visFail + " plazaRim=" + plazaVisDiff + " pass=" + pass + " fail=" + fail + " elapsed=" + elapsed.ToString("0.0"));
        }
    }
}
