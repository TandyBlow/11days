using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using EconomyR3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MobileUIR5
{
    // R12.4.1 acceptance: plaza-road connectors (#5) and building label above building (#22).
    public partial class R5ScenarioRunner
    {
        private static readonly CultureInfo R1241P1Inv = CultureInfo.InvariantCulture;
        private bool r1241P1TapOk;
        private string r1241P1TapWhy = "";

        // ======================= shared helpers =======================

        private static string R1241P1F(float v, string fmt = "0.0")
        {
            return v.ToString(fmt, R1241P1Inv);
        }

        private static string R1241P1Join(IList<string> list, string sep)
        {
            if (list == null || list.Count == 0) return "";
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < list.Count; i++)
            {
                if (i > 0) sb.Append(sep);
                sb.Append(list[i]);
            }
            return sb.ToString();
        }

        // ======================= #5 广场接路 =======================

        private Vector3 R1241P1GridWorld(GridSystem g, float gx, float gy)
        {
            int ix = Mathf.FloorToInt(gx), iy = Mathf.FloorToInt(gy);
            Vector3 p = g.GetWorldPosition(ix, iy);
            Vector3 ex = g.GetWorldPosition(ix + 1, iy) - p;
            Vector3 ey = g.GetWorldPosition(ix, iy + 1) - p;
            return p + ex * (gx - ix) + ey * (gy - iy);
        }

        private static bool R1241P1PlazaAt(GridSystem grid, int cx, int cy)
        {
            if (FountainZone.IsPlazaCell(cx, cy)) return true;
            return grid.GetGridObject(cx, cy) != null && R55PlazaVisual.IsCellInPlaza(grid, cx, cy);
        }

        private bool R1241P1RoadContact(GridSystem grid, int x, int y, int w, int h, out int mask)
        {
            mask = 0;
            for (int s = 0; s < 4; s++)
            {
                int n = (s == 0 || s == 2) ? h : w;
                for (int i = 0; i < n; i++)
                {
                    int cx, cy;
                    if (s == 0) { cx = x + w; cy = y + i; }
                    else if (s == 1) { cx = x + i; cy = y + h; }
                    else if (s == 2) { cx = x - 1; cy = y + i; }
                    else { cx = x + i; cy = y - 1; }
                    if (R1241P1PlazaAt(grid, cx, cy)) { mask |= 1 << s; break; }
                }
            }
            return mask != 0;
        }

        private void R1241P1CollectCandidates(ER3Engine e, GridSystem grid, int w, int h, int cx0, int cy0, List<int[]> outList)
        {
            outList.Clear();
            int x0 = Mathf.Max(0, cx0 - 22), x1 = Mathf.Min(e.w - w, cx0 + 22);
            int y0 = Mathf.Max(0, cy0 - 22), y1 = Mathf.Min(e.h - h, cy0 + 22);
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    if (!e.CanPlace("road", x, y, -1, 0)) continue;
                    int mask;
                    if (!R1241P1RoadContact(grid, x, y, w, h, out mask)) continue;
                    outList.Add(new[] { x, y, mask });
                }
            }
        }

        private static float R1241P1CenterScore(int[] c, int rw, int rh, int cx0, int cy0)
        {
            return Mathf.Abs(c[0] + rw * 0.5f - cx0) + Mathf.Abs(c[1] + rh * 0.5f - cy0);
        }

        private static int[] R1241P1PickSingle(List<int[]> cands, int side, int cx0, int cy0, int rw, int rh)
        {
            int[] best = null;
            float bestScore = 1e9f;
            int bit = 1 << side;
            for (int i = 0; i < cands.Count; i++)
            {
                int[] c = cands[i];
                if (c[2] != bit) continue;
                float score = R1241P1CenterScore(c, rw, rh, cx0, cy0);
                if (score < bestScore) { bestScore = score; best = c; }
            }
            return best;
        }

        private static int[] R1241P1PickCorner(List<int[]> cands, int cx0, int cy0, int rw, int rh, out int sideA, out int sideB)
        {
            sideA = sideB = -1;
            int[] best = null;
            float bestScore = 1e9f;
            for (int i = 0; i < cands.Count; i++)
            {
                int[] c = cands[i];
                int m = c[2], count = 0;
                for (int s = 0; s < 4; s++) if ((m & (1 << s)) != 0) count++;
                if (count != 2) continue;
                int a = -1, b = -1;
                for (int s = 0; s < 4; s++)
                {
                    if ((m & (1 << s)) != 0 && (m & (1 << ((s + 1) % 4))) != 0) { a = s; b = (s + 1) % 4; break; }
                }
                if (a < 0) continue;
                float score = R1241P1CenterScore(c, rw, rh, cx0, cy0);
                if (score < bestScore) { bestScore = score; best = c; sideA = a; sideB = b; }
            }
            return best;
        }

        private static long R1241P1Key(int x, int y)
        {
            return ((long)x << 20) ^ ((long)y & 0xFFFFF);
        }

        private static bool R1241P1PickStraight(List<int[]> cands, int cx0, int cy0, int rw, int rh,
            out int[] a, out int[] b, out int side)
        {
            a = null; b = null; side = -1;
            var map = new Dictionary<long, int[]>();
            for (int i = 0; i < cands.Count; i++) map[R1241P1Key(cands[i][0], cands[i][1])] = cands[i];
            float bestScore = 1e9f;
            for (int i = 0; i < cands.Count; i++)
            {
                int[] c = cands[i];
                for (int s = 0; s < 4; s++)
                {
                    if (c[2] != (1 << s)) continue;
                    int dx = 0, dy = 0;
                    if (s == 0 || s == 2) dy = rh; else dx = rw;
                    for (int t = -1; t <= 1; t += 2)
                    {
                        int[] o;
                        if (!map.TryGetValue(R1241P1Key(c[0] + dx * t, c[1] + dy * t), out o)) continue;
                        if (o[2] != (1 << s)) continue;
                        float score = R1241P1CenterScore(c, rw, rh, cx0, cy0) + R1241P1CenterScore(o, rw, rh, cx0, cy0);
                        if (score < bestScore) { bestScore = score; a = c; b = o; side = s; }
                    }
                }
            }
            return a != null;
        }

        private static bool R1241P1InTri(float px, float py, Vector2 a, Vector2 b, Vector2 c, float eps)
        {
            float d1 = (px - b.x) * (a.y - b.y) - (a.x - b.x) * (py - b.y);
            float d2 = (px - c.x) * (b.y - c.y) - (b.x - c.x) * (py - c.y);
            float d3 = (px - a.x) * (c.y - a.y) - (c.x - a.x) * (py - a.y);
            bool neg = d1 < -eps || d2 < -eps || d3 < -eps;
            bool pos = d1 > eps || d2 > eps || d3 > eps;
            return !(neg && pos);
        }

        // 采样连接片网格：任何采样点落在两片以上即重叠
        private static int R1241P1ConnectorOverlap(out int insideSamples, out string detail)
        {
            insideSamples = 0; detail = "no mesh";
            FieldInfo fv = typeof(R123PlazaConnectors).GetField("testVerts", BindingFlags.Static | BindingFlags.NonPublic);
            FieldInfo ft = typeof(R123PlazaConnectors).GetField("testTris", BindingFlags.Static | BindingFlags.NonPublic);
            List<Vector2> verts = fv != null ? fv.GetValue(null) as List<Vector2> : null;
            List<int> tris = ft != null ? ft.GetValue(null) as List<int> : null;
            if (verts == null || tris == null || verts.Count < 3 || tris.Count < 3) return 0;
            float minx = verts[0].x, maxx = minx, miny = verts[0].y, maxy = miny;
            for (int i = 1; i < verts.Count; i++)
            {
                Vector2 p = verts[i];
                if (p.x < minx) minx = p.x;
                if (p.x > maxx) maxx = p.x;
                if (p.y < miny) miny = p.y;
                if (p.y > maxy) maxy = p.y;
            }
            if (maxx - minx < 1e-4f || maxy - miny < 1e-4f) { detail = "degenerate"; return 0; }
            int overlaps = 0, inside = 0, triCount = tris.Count / 3;
            const int n = 150;
            for (int gy = 0; gy < n; gy++)
            {
                float py = Mathf.Lerp(miny, maxy, (gy + 0.5f + 0.173f * (((gy * 5) % 3) - 1)) / n);
                for (int gx = 0; gx < n; gx++)
                {
                    float px = Mathf.Lerp(minx, maxx, (gx + 0.5f + 0.137f * (((gx * 3 + gy) % 3) - 1)) / n);
                    int cnt = 0;
                    for (int ti = 0; ti < triCount; ti++)
                    {
                        Vector2 A = verts[tris[ti * 3]], B = verts[tris[ti * 3 + 1]], C = verts[tris[ti * 3 + 2]];
                        if (R1241P1InTri(px, py, A, B, C, -1e-6f)) cnt++;
                    }
                    if (cnt > 0) inside++;
                    if (cnt >= 2) overlaps++;
                }
            }
            insideSamples = inside;
            detail = "inside=" + inside + " samples=" + (n * n) + " tris=" + triCount + " verts=" + verts.Count;
            return overlaps;
        }

        // 面向广场的一侧：路沿与广场间中点应被覆盖，蓝环内圈不应被覆盖
        private void R1241P1SideSamples(GridSystem grid, Vector3 ec, float ea, float eb,
            int x, int y, int w, int h, int side, out bool gapChecked, out bool gapOk, out bool ringOk)
        {
            gapChecked = false; gapOk = false; ringOk = true;
            int nCells = (side == 0 || side == 2) ? h : w;
            int cMin = -1, cMax = -1;
            for (int i = 0; i < nCells; i++)
            {
                int cx, cy;
                if (side == 0) { cx = x + w; cy = y + i; }
                else if (side == 1) { cx = x + i; cy = y + h; }
                else if (side == 2) { cx = x - 1; cy = y + i; }
                else { cx = x + i; cy = y - 1; }
                if (R1241P1PlazaAt(grid, cx, cy)) { if (cMin < 0) cMin = i; cMax = i; }
            }
            float tc = cMin >= 0 ? ((cMin + cMax + 1) * 0.5f) / nCells : 0.5f;
            float gx, gy;
            if (side == 0) { gx = x + w; gy = y + h * tc; }
            else if (side == 1) { gx = x + w * tc; gy = y + h; }
            else if (side == 2) { gx = x; gy = y + h * tc; }
            else { gx = x + w * tc; gy = y; }
            Vector3 E = R1241P1GridWorld(grid, gx, gy);
            float ux = (E.x - ec.x) / ea, uy = (E.y - ec.y) / eb;
            float r = Mathf.Sqrt(ux * ux + uy * uy);
            if (r < 1e-4f) return;
            float nx = ux / r, ny = uy / r;
            Vector3 ring = new Vector3(ec.x + nx * ea * 0.85f, ec.y + ny * eb * 0.85f, 0f);
            ringOk = !R123PlazaConnectors.ContainsWorld(ring);
            if (r > 1.02f)
            {
                gapChecked = true;
                float tm = (0.94f + r) * 0.5f;
                Vector3 mid = new Vector3(ec.x + nx * ea * tm, ec.y + ny * eb * tm, 0f);
                gapOk = R123PlazaConnectors.ContainsWorld(mid);
            }
        }

        private void R1241P1SideFrame(int x, int y, int w, int h, int side, out int fx0, out int fy0, out int fx1, out int fy1)
        {
            fx0 = x - 2; fy0 = y - 2; fx1 = x + w + 2; fy1 = y + h + 2;
            if (side == 0) fx1 = x + w + 6;
            else if (side == 1) fy1 = y + h + 6;
            else if (side == 2) fx0 = x - 6;
            else fy0 = y - 6;
        }

        private IEnumerator R1241P1PlazaShot(string file, GridSystem grid, int x0, int y0, int x1, int y1, float pad, int pw, int ph)
        {
            if (cam == null) cam = Camera.main;
            if (cam == null || grid == null) yield break;
            Vector3 p0 = grid.GetWorldPosition(x0, y0), p1 = grid.GetWorldPosition(x1, y0);
            Vector3 p2 = grid.GetWorldPosition(x1, y1), p3 = grid.GetWorldPosition(x0, y1);
            float xmin = Mathf.Min(Mathf.Min(p0.x, p1.x), Mathf.Min(p2.x, p3.x));
            float xmax = Mathf.Max(Mathf.Max(p0.x, p1.x), Mathf.Max(p2.x, p3.x));
            float ymin = Mathf.Min(Mathf.Min(p0.y, p1.y), Mathf.Min(p2.y, p3.y));
            float ymax = Mathf.Max(Mathf.Max(p0.y, p1.y), Mathf.Max(p2.y, p3.y));
            float cx = (xmin + xmax) * 0.5f, cy = (ymin + ymax) * 0.5f;
            float aspect = (float)pw / ph;
            float ortho = Mathf.Max((xmax - xmin) * 0.5f / aspect, (ymax - ymin) * 0.5f) * pad;
            cam.orthographic = true;
            cam.transform.position = new Vector3(cx, cy, -10f);
            cam.orthographicSize = ortho;
            yield return null;
            yield return R61CaptureRaw(file, pw, ph);
        }

        private IEnumerator R1241P1RemoveRoad(ER3Engine e, GridSystem grid, int uid)
        {
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            if (e == null || r3 == null || grid == null || uid <= 0) yield break;
            ER3Building b;
            if (!e.by_uid.TryGetValue(uid, out b)) yield break;
            BuildingInstance inst = r3.InstanceForUid(uid);
            if (inst != null)
            {
                r3.EngineDemolish(inst);
                grid.ClearObjectArea(b.x, b.y, b.w, b.h);
                Destroy(inst.gameObject);
            }
            else
            {
                e.Demolish(uid, true);
            }
            yield return null;
            e.EnsureComputed();
            R57RoadStyle.RefreshAllRoads();
            yield return null;
            yield return null;
        }

        private static Dictionary<string, object> R1241P1PlazaRow(string cse, ER3Engine e, string shot, int fail)
        {
            int roads = 0;
            if (e != null) foreach (ER3Building b in e.buildings) if (b.is_road) roads++;
            return new Dictionary<string, object>
            {
                ["case"] = cse, ["roads"] = roads,
                ["expected_sides"] = R123PlazaConnectors.LastExpectedSides,
                ["sides"] = R123PlazaConnectors.LastSides,
                ["covered_sides"] = R123PlazaConnectors.LastCoveredSides,
                ["fail"] = fail, ["shot"] = shot,
            };
        }

        private IEnumerator RunR1241Plaza()
        {
            Application.runInBackground = true;
            f9Report.Clear(); f9Shots.Clear();
            f9StepLog.Clear(); f9DayLog.Clear(); f9TransLog.Clear();
            yield return WaitActive(30f);
            if (cam == null) cam = Camera.main;
            GameManager gm = GameManager.Instance;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            ER3Engine e = r3 != null ? r3.engine : null;
            ui = R5MobileUI.Instance;
            Check("r1241 plaza runtime", gm != null && r3 != null && e != null && cam != null && ui != null, "");
            if (gm == null || r3 == null || e == null || cam == null || ui == null) yield break;
            yield return PrepareDay(9);
            yield return WaitReal(0.4f);
            r3 = EconomyR3Runtime.Instance; e = r3 != null ? r3.engine : null;
            gm = GameManager.Instance; ui = R5MobileUI.Instance;
            if (e == null || ui == null || cam == null) { Check("r1241 plaza after day9", false, ""); yield break; }
            R6SetFunds(e, 400000);
            r3.SyncHud();
            R5TimeControl.SetIndex(0);
            if (ui.topBar != null) ui.topBar.RefreshSpeedBadge();
            yield return R1237SkipIntro(ui);
            ui.touch.InjectMode = true;

            // 正常镜头下的实机取景（固定镜头前先拍）
            yield return R123PanToCell(FountainZone.OriginX, FountainZone.OriginY, FountainZone.Width, FountainZone.Height, null, 2.5f);
            yield return WaitReal(0.5f);
            yield return ShotWin("plaza_gameview.png");

            Time.timeScale = 0f;
            R61SetLighting(0.68f);
            CameraController cc = ui.CameraCtrl;
            if (cc != null) cc.enabled = false;
            if (cam == null) cam = Camera.main;
            GridSystem grid = BuildManager.Instance != null ? BuildManager.Instance.GetGrid() : null;
            BuildingData roadData = r3.DataFor("road", false);
            bool townOn = R6Integration.TownActive && R57RoadStyle.RuntimeActive && !R123PlazaConnectors.Legacy;
            Check("r1241 plaza town visuals active", townOn && R55PlazaVisual.ActiveCount > 0 && grid != null && roadData != null,
                "town=" + R6Integration.TownActive + " r57=" + R57RoadStyle.RuntimeActive + " plaza=" + R55PlazaVisual.ActiveCount
                + " grid=" + (grid != null) + " road=" + (roadData != null) + " legacy=" + R123PlazaConnectors.Legacy);
            if (grid == null || roadData == null) yield break;
            Vector3 ec; float ea = 0f, eb = 0f;
            bool ellOk = R55PlazaVisual.TryPlazaEllipse(grid, out ec, out ea, out eb);
            Check("r1241 plaza ellipse", ellOk && ea > 0.1f && eb > 0.1f,
                "c=" + ec.x.ToString("0.00", R1241P1Inv) + "," + ec.y.ToString("0.00", R1241P1Inv)
                + " a=" + ea.ToString("0.00", R1241P1Inv) + " b=" + eb.ToString("0.00", R1241P1Inv));
            if (!townOn || !ellOk) yield break;
            R57RoadStyle.RefreshAllRoads();
            yield return null;
            yield return null;

            int rw = roadData.width, rh = roadData.height;
            int cx0 = e.fountain != null ? e.fountain.x + e.fountain.w / 2 : FountainZone.CenterX;
            int cy0 = e.fountain != null ? e.fountain.y + e.fountain.h / 2 : FountainZone.CenterY;
            int buildingsBase = e.buildings.Count;

            // 广场内禁建不因子项变化
            int banX = -1, banY = -1;
            for (int i = 0; i < FountainZone.PlazaCells.Length; i++)
            {
                Vector2Int pc = FountainZone.PlazaCells[i];
                bool onFountain = e.fountain != null && pc.x >= e.fountain.x && pc.x < e.fountain.x + e.fountain.w
                    && pc.y >= e.fountain.y && pc.y < e.fountain.y + e.fountain.h;
                if (onFountain) continue;
                if (!r3.CanPlaceBuilding(roadData, pc.x, pc.y) && !e.CanPlace("road", pc.x, pc.y, -1, 0)) { banX = pc.x; banY = pc.y; break; }
            }
            Check("r1241 plaza interior denies road before", banX >= 0, "cell=" + banX + "," + banY);

            var candidates = new List<int[]>();
            R1241P1CollectCandidates(e, grid, rw, rh, cx0, cy0, candidates);
            Check("r1241 plaza candidates found", candidates.Count > 0, "n=" + candidates.Count + " center=" + cx0 + "," + cy0 + " road=" + rw + "x" + rh);
            if (candidates.Count == 0) yield break;
            var rows = new List<Dictionary<string, object>>();
            var cols = new[] { "case", "roads", "expected_sides", "sides", "covered_sides", "fail", "shot" };
            string[] tags = { "e", "n", "w", "s" };

            // 1) 四向单接：每次只放一条，逐向截图后拆除
            for (int s = 0; s < 4; s++)
            {
                int[] c = R1241P1PickSingle(candidates, s, cx0, cy0, rw, rh);
                if (c == null)
                {
                    rows.Add(R1241P1PlazaRow("single_" + tags[s], e, "", 1));
                    Check("r1241 plaza single " + tags[s] + " candidate", false, "no free road cell with only side " + s + " contact");
                    continue;
                }
                int uid = R61PlaceLive(e, "road", c[0], c[1], 0);
                e.EnsureComputed();
                R57RoadStyle.RefreshAllRoads();
                yield return null;
                yield return null;
                ER3Building rb;
                bool has = uid > 0 && e.by_uid.TryGetValue(uid, out rb) && rb != null;
                bool covered = has && R123PlazaConnectors.CoversSide(c[0], c[1], s);
                int exp = R123PlazaConnectors.LastExpectedSides, sides = R123PlazaConnectors.LastSides, cov = R123PlazaConnectors.LastCoveredSides;
                bool gapChecked, gapOk, ringOk;
                R1241P1SideSamples(grid, ec, ea, eb, c[0], c[1], rw, rh, s, out gapChecked, out gapOk, out ringOk);
                int insideSamples; string ovDetail;
                int overlap = R1241P1ConnectorOverlap(out insideSamples, out ovDetail);
                int fail = (exp < 1 || sides != exp || cov < exp || !covered ? 1 : 0) + (overlap > 1 ? 1 : 0)
                    + (gapChecked && !gapOk ? 1 : 0) + (!ringOk ? 1 : 0);
                string shot = "plaza_" + tags[s] + ".png";
                int fx0, fy0, fx1, fy1;
                R1241P1SideFrame(c[0], c[1], rw, rh, s, out fx0, out fy0, out fx1, out fy1);
                yield return R1241P1PlazaShot(shot, grid, fx0, fy0, fx1, fy1, 1.05f, 960, 540);
                rows.Add(R1241P1PlazaRow("single_" + tags[s], e, shot, fail));
                Check("r1241 plaza single " + tags[s] + " connector", fail == 0 && has,
                    "cell=" + c[0] + "," + c[1] + " side=" + s + " uid=" + uid + " exp=" + exp + " sides=" + sides + " covered=" + cov
                    + " covers=" + covered + " gap=" + (gapChecked ? gapOk.ToString() : "skip") + " ring=" + ringOk
                    + " overlap=" + overlap + " " + ovDetail);
                yield return R1241P1RemoveRoad(e, grid, uid);
                bool gone = !R123PlazaConnectors.CoversSide(c[0], c[1], s);
                Check("r1241 plaza single " + tags[s] + " removed clears side", gone && !e.by_uid.ContainsKey(uid),
                    "covered=" + R123PlazaConnectors.LastCoveredSides + " gone=" + gone + " exp=" + R123PlazaConnectors.LastExpectedSides);
            }
            Check("r1241 plaza no roads after singles means empty connectors", R123PlazaConnectors.LastSides == 0 && R123PlazaConnectors.LastExpectedSides == 0,
                "sides=" + R123PlazaConnectors.LastSides + " exp=" + R123PlazaConnectors.LastExpectedSides);

            // 2) 相邻并接：同一条路两侧同时朝广场，斜接共点无重叠
            int sideA, sideB;
            int[] corner = R1241P1PickCorner(candidates, cx0, cy0, rw, rh, out sideA, out sideB);
            bool cornerDone = false;
            if (corner == null) Check("r1241 plaza adjacent corner candidate", false, "none");
            else
            {
                int uid = R61PlaceLive(e, "road", corner[0], corner[1], 0);
                e.EnsureComputed();
                R57RoadStyle.RefreshAllRoads();
                yield return null;
                yield return null;
                bool covA = R123PlazaConnectors.CoversSide(corner[0], corner[1], sideA);
                bool covB = R123PlazaConnectors.CoversSide(corner[0], corner[1], sideB);
                int exp = R123PlazaConnectors.LastExpectedSides, sides = R123PlazaConnectors.LastSides, cov = R123PlazaConnectors.LastCoveredSides;
                bool gapCHK1, gapOK1, ringOK1, gapCHK2, gapOK2, ringOK2;
                R1241P1SideSamples(grid, ec, ea, eb, corner[0], corner[1], rw, rh, sideA, out gapCHK1, out gapOK1, out ringOK1);
                R1241P1SideSamples(grid, ec, ea, eb, corner[0], corner[1], rw, rh, sideB, out gapCHK2, out gapOK2, out ringOK2);
                int insideSamples; string ovDetail;
                int overlap = R1241P1ConnectorOverlap(out insideSamples, out ovDetail);
                int fail = (exp < 2 || sides != exp || cov < exp || !covA || !covB ? 1 : 0) + (overlap > 1 ? 1 : 0)
                    + ((gapCHK1 && !gapOK1) || (gapCHK2 && !gapOK2) ? 1 : 0) + ((!ringOK1 || !ringOK2) ? 1 : 0);
                yield return R1241P1PlazaShot("plaza_corner.png", grid, corner[0] - 4, corner[1] - 4, corner[0] + rw + 4, corner[1] + rh + 4, 1.0f, 960, 540);
                rows.Add(R1241P1PlazaRow("adjacent_corner", e, "plaza_corner.png", fail));
                Check("r1241 plaza adjacent sides share corner", fail == 0 && uid > 0,
                    "cell=" + corner[0] + "," + corner[1] + " sides=" + sideA + "," + sideB + " uid=" + uid + " exp=" + exp + " sidesN=" + sides
                    + " covered=" + cov + " covA=" + covA + " covB=" + covB + " overlap=" + overlap
                    + " gapA=" + gapCHK1 + "/" + gapOK1 + " ringA=" + ringOK1 + " gapB=" + gapCHK2 + "/" + gapOK2 + " ringB=" + ringOK2 + " " + ovDetail);
                yield return R1241P1RemoveRoad(e, grid, uid);
                cornerDone = true;
            }
            if (!cornerDone) { /* 继续其他用例 */ }

            // 3) 两格直线：并排两条路 + 拆一条再建
            int[] sa, sb; int ss;
            if (!R1241P1PickStraight(candidates, cx0, cy0, rw, rh, out sa, out sb, out ss))
            {
                Check("r1241 plaza straight candidate", false, "no adjacent single-side pair");
            }
            else
            {
                int ua = R61PlaceLive(e, "road", sa[0], sa[1], 0);
                int ub = R61PlaceLive(e, "road", sb[0], sb[1], 0);
                e.EnsureComputed();
                R57RoadStyle.RefreshAllRoads();
                yield return null;
                yield return null;
                bool ca = ua > 0 && R123PlazaConnectors.CoversSide(sa[0], sa[1], ss);
                bool cb = ub > 0 && R123PlazaConnectors.CoversSide(sb[0], sb[1], ss);
                int exp = R123PlazaConnectors.LastExpectedSides, sides = R123PlazaConnectors.LastSides, cov = R123PlazaConnectors.LastCoveredSides;
                bool gchkA, gokA, rokA, gchkB, gokB, rokB;
                R1241P1SideSamples(grid, ec, ea, eb, sa[0], sa[1], rw, rh, ss, out gchkA, out gokA, out rokA);
                R1241P1SideSamples(grid, ec, ea, eb, sb[0], sb[1], rw, rh, ss, out gchkB, out gokB, out rokB);
                int insideSamples; string ovDetail;
                int overlap = R1241P1ConnectorOverlap(out insideSamples, out ovDetail);
                int fail = (exp < 2 || sides != exp || cov < exp || !ca || !cb ? 1 : 0) + (overlap > 1 ? 1 : 0)
                    + ((gchkA && !gokA) || (gchkB && !gokB) ? 1 : 0) + ((!rokA || !rokB) ? 1 : 0);
                int x0 = Mathf.Min(sa[0], sb[0]) - 2, y0 = Mathf.Min(sa[1], sb[1]) - 2;
                int x1 = Mathf.Max(sa[0], sb[0]) + rw + 2, y1 = Mathf.Max(sa[1], sb[1]) + rh + 2;
                if (ss == 0) x1 += 4; else if (ss == 1) y1 += 4; else if (ss == 2) x0 -= 4; else y0 -= 4;
                yield return R1241P1PlazaShot("plaza_straight.png", grid, x0, y0, x1, y1, 1.03f, 960, 540);
                rows.Add(R1241P1PlazaRow("straight_2cell", e, "plaza_straight.png", fail));
                Check("r1241 plaza two-cell straight connectors", fail == 0 && ua > 0 && ub > 0,
                    "a=" + sa[0] + "," + sa[1] + " b=" + sb[0] + "," + sb[1] + " side=" + ss + " uids=" + ua + "," + ub
                    + " exp=" + exp + " sidesN=" + sides + " covered=" + cov + " covA=" + ca + " covB=" + cb
                    + " overlap=" + overlap + " " + ovDetail);

                // 连接片仅视觉：通路、禁建、建筑数不变，无碰撞体
                bool accA = e.by_uid.ContainsKey(ua) && e.by_uid[ua].accessible;
                bool accB = e.by_uid.ContainsKey(ub) && e.by_uid[ub].accessible;
                int countMid = e.buildings.Count;
                R57RoadStyle.RefreshAllRoads();
                yield return null;
                e.EnsureComputed();
                bool accSame = e.buildings.Count == countMid && accA && accB && e.by_uid[ua].accessible && e.by_uid[ub].accessible;
                bool banAfter = banX >= 0 && !r3.CanPlaceBuilding(roadData, banX, banY) && !e.CanPlace("road", banX, banY, -1, 0);
                GameObject connRoot = GameObject.Find("R123PlazaConnectors");
                int colliders = connRoot != null ? connRoot.GetComponentsInChildren<Collider>(true).Length : -1;
                Check("r1241 plaza connectors visual only", accSame && banAfter && colliders == 0 && e.buildings.Count == buildingsBase + 2,
                    "acc=" + accA + "," + accB + " accSame=" + accSame + " buildings=" + e.buildings.Count + " base=" + buildingsBase
                    + " banAfter=" + banAfter + " colliders=" + colliders + " connRoot=" + (connRoot != null));

                // 拆后重建
                yield return R1241P1RemoveRoad(e, grid, ub);
                bool bGone = !R123PlazaConnectors.CoversSide(sb[0], sb[1], ss);
                bool aStays = R123PlazaConnectors.CoversSide(sa[0], sa[1], ss);
                int expD = R123PlazaConnectors.LastExpectedSides, sidesD = R123PlazaConnectors.LastSides, covD = R123PlazaConnectors.LastCoveredSides;
                int failD = (bGone && aStays && sidesD == expD && covD >= expD && expD >= 1) ? 0 : 1;
                int sfix0, sfy0, sfix1, sfy1;
                R1241P1SideFrame(sa[0], sa[1], rw, rh, ss, out sfix0, out sfy0, out sfix1, out sfy1);
                yield return R1241P1PlazaShot("plaza_demolish.png", grid, sfix0, sfy0, sfix1, sfy1, 1.05f, 960, 540);
                rows.Add(R1241P1PlazaRow("demolish", e, "plaza_demolish.png", failD));
                Check("r1241 plaza demolish removes only that connector", failD == 0,
                    "bGone=" + bGone + " aStays=" + aStays + " exp=" + expD + " sides=" + sidesD + " covered=" + covD);

                int ub2 = R61PlaceLive(e, "road", sb[0], sb[1], 0);
                e.EnsureComputed();
                R57RoadStyle.RefreshAllRoads();
                yield return null;
                yield return null;
                bool bBack = ub2 > 0 && R123PlazaConnectors.CoversSide(sb[0], sb[1], ss);
                int expR = R123PlazaConnectors.LastExpectedSides, sidesR = R123PlazaConnectors.LastSides, covR = R123PlazaConnectors.LastCoveredSides;
                int insideR; string ovR;
                int overlapR = R1241P1ConnectorOverlap(out insideR, out ovR);
                int failR = (bBack && aStays && sidesR == expR && covR >= expR && overlapR <= 1) ? 0 : 1;
                yield return R1241P1PlazaShot("plaza_rebuild.png", grid, x0, y0, x1, y1, 1.03f, 960, 540);
                rows.Add(R1241P1PlazaRow("rebuild", e, "plaza_rebuild.png", failR));
                Check("r1241 plaza rebuild restores connectors", failR == 0 && ub2 > 0,
                    "bBack=" + bBack + " aStays=" + aStays + " exp=" + expR + " sides=" + sidesR + " covered=" + covR + " overlap=" + overlapR + " " + ovR);

                // 缩放对照
                yield return R1241P1PlazaShot("plaza_zoom_in.png", grid, x0, y0, x1, y1, 0.55f, 1280, 720);
                yield return R1241P1PlazaShot("plaza_zoom_out.png", grid, 16, 41, 46, 71, 1.04f, 1280, 720);
                bool zoomStays = R123PlazaConnectors.CoversSide(sa[0], sa[1], ss) && R123PlazaConnectors.CoversSide(sb[0], sb[1], ss);
                rows.Add(R1241P1PlazaRow("zoom", e, "plaza_zoom_in.png", zoomStays ? 0 : 1));
                Check("r1241 plaza zoom keeps connectors", zoomStays,
                    "ortho=" + cam.orthographicSize.ToString("0.000", R1241P1Inv) + " sides=" + R123PlazaConnectors.LastSides);
            }
            // 4) 建筑贴广场：非道路建筑侧也要有地砖填缝
            int bx = -1, by = -1, bside = -1;
            int bw = 2, bh = 2;
            int bestScore = int.MaxValue;
            for (int y = cy0 - 22; y <= cy0 + 22; y++)
            {
                for (int x = cx0 - 22; x <= cx0 + 22; x++)
                {
                    if (!e.CanPlace("stall", x, y, -1, 0)) continue;
                    int bmask;
                    if (!R1241P1RoadContact(grid, x, y, bw, bh, out bmask)) continue;
                    int cnt = 0, only = -1;
                    for (int s = 0; s < 4; s++) if ((bmask & (1 << s)) != 0) { cnt++; only = s; }
                    if (cnt != 1) continue;
                    int sc = Mathf.Abs(x + 1 - cx0) + Mathf.Abs(y + 1 - cy0);
                    if (sc < bestScore) { bestScore = sc; bx = x; by = y; bside = only; }
                }
            }
            Check("r1242 plaza building adjacent candidate", bx >= 0, "cell=" + bx + "," + by + " side=" + bside);
            if (bx >= 0)
            {
                int buid = R61PlaceLive(e, "stall", bx, by, 0);
                e.EnsureComputed();
                R57RoadStyle.RefreshAllRoads();
                R123PlazaConnectors.RefreshAll();
                yield return null;
                yield return null;
                bool bcov = buid > 0 && R123PlazaConnectors.CoversSide(bx, by, bside);
                int bexp = R123PlazaConnectors.LastExpectedSides, bsides = R123PlazaConnectors.LastSides, bcovN = R123PlazaConnectors.LastCoveredSides;
                int bGapHits = 0;
                bool bGap = false;
                float gx, gy;
                if (bside == 0) { gx = bx + bw; gy = by + bh * 0.5f; }
                else if (bside == 1) { gx = bx + bw * 0.5f; gy = by + bh; }
                else if (bside == 2) { gx = bx; gy = by + bh * 0.5f; }
                else { gx = bx + bw * 0.5f; gy = by; }
                Vector3 E = R1241P1GridWorld(grid, gx, gy);
                float ux = (E.x - ec.x) / ea, uy = (E.y - ec.y) / eb;
                float er = Mathf.Sqrt(ux * ux + uy * uy);
                if (er > 1.01f)
                {
                    for (int k = 1; k <= 3; k++)
                    {
                        float rr = Mathf.Lerp(er, 0.95f, k / 4f);
                        Vector3 sp2 = new Vector3(ec.x + (ux / er) * rr * ea, ec.y + (uy / er) * rr * eb, 0f);
                        if (R123PlazaConnectors.ContainsWorld(sp2)) bGapHits++;
                    }
                    bGap = bGapHits == 3;
                }
                else bGap = true;
                yield return R1241P1PlazaShot("plaza_building.png", grid, bx - 3, by - 3, bx + bw + 3, by + bh + 3, 1.0f, 960, 540);
                bool bOk = buid > 0 && bexp >= 1 && bsides == bexp && bcovN >= bexp && bcov && bGap;
                rows.Add(R1241P1PlazaRow("building_adjacent", e, "plaza_building.png", bOk ? 0 : 1));
                Check("r1242 plaza building adjacent connector fills gap", bOk,
                    "bid=stall cell=" + bx + "," + by + " side=" + bside + " uid=" + buid + " exp=" + bexp + " sides=" + bsides + " covered=" + bcovN + " covers=" + bcov + " gapHits=" + bGapHits);
                yield return R1241P1RemoveRoad(e, grid, buid);
                R123PlazaConnectors.RefreshAll();
                yield return null;
                bool bGone2 = !R123PlazaConnectors.CoversSide(bx, by, bside);
                Check("r1242 plaza building removed clears connector", bGone2, "covered=" + R123PlazaConnectors.LastCoveredSides + " exp=" + R123PlazaConnectors.LastExpectedSides);
            }

            // 5) 非相邻道路：跨草不生成衔接条/突刺
            var gapCands = new List<int[]>();
            for (int y = cy0 - 22; y <= cy0 + 22; y++)
            {
                for (int x = cx0 - 22; x <= cx0 + 22; x++)
                {
                    if (!e.CanPlace("road", x, y, -1, 0)) continue;
                    int m0;
                    if (R1241P1RoadContact(grid, x, y, rw, rh, out m0)) continue;
                    Vector3 cen = R1241P1GridWorld(grid, x + rw * 0.5f, y + rh * 0.5f);
                    float dx = (cen.x - ec.x) / ea, dy = (cen.y - ec.y) / eb;
                    float v = Mathf.Sqrt(dx * dx + dy * dy);
                    float ed = v <= 1f ? 0f : (v - 1f) * Mathf.Min(ea, eb);
                    int bucket = ed <= 0.30f ? 0 : (ed <= 1.0f ? 1 : (ed <= 2.5f ? 2 : -1));
                    if (bucket < 0) continue;
                    bool nearPlaza = false;
                    for (int s = 0; s < 4 && !nearPlaza; s++)
                    {
                        int nn = (s == 0 || s == 2) ? rh : rw;
                        for (int i = 0; i < nn && !nearPlaza; i++)
                        {
                            int cxx, cyy;
                            if (s == 0) { cxx = x + rw; cyy = y + i; }
                            else if (s == 1) { cxx = x + i; cyy = y + rh; }
                            else if (s == 2) { cxx = x - 1; cyy = y + i; }
                            else { cxx = x + i; cyy = y - 1; }
                            for (int da = -1; da <= 1 && !nearPlaza; da++)
                            {
                                for (int dc = -1; dc <= 1; dc++)
                                {
                                    if (da == 0 && dc == 0) continue;
                                    int nx = (s == 0 || s == 2) ? cxx + dc : cxx + da;
                                    int ny = (s == 0 || s == 2) ? cyy + da : cyy + dc;
                                    if (R1241P1PlazaAt(grid, nx, ny)) { nearPlaza = true; break; }
                                }
                            }
                        }
                    }
                    if (!nearPlaza && bucket != 0) continue;
                    bool dup = false;
                    for (int k = 0; k < gapCands.Count; k++) if (gapCands[k][2] == bucket) dup = true;
                    if (dup) continue;
                    gapCands.Add(new[] { x, y, bucket });
                    if (gapCands.Count >= 3) break;
                }
                if (gapCands.Count >= 3) break;
            }
            Check("r1242 plaza non-adjacent road candidates found", gapCands.Count >= 1, "n=" + gapCands.Count);
            for (int k = 0; k < gapCands.Count; k++)
            {
                int[] gc = gapCands[k];
                int gBaseExp = R123PlazaConnectors.LastExpectedSides, gBaseSides = R123PlazaConnectors.LastSides;
                int guid = R61PlaceLive(e, "road", gc[0], gc[1], 0);
                e.EnsureComputed();
                R57RoadStyle.RefreshAllRoads();
                R123PlazaConnectors.RefreshAll();
                yield return null;
                yield return null;
                int gexp = R123PlazaConnectors.LastExpectedSides, gsides = R123PlazaConnectors.LastSides;
                bool gcov = R123PlazaConnectors.CoversSide(gc[0], gc[1], 0) || R123PlazaConnectors.CoversSide(gc[0], gc[1], 1)
                    || R123PlazaConnectors.CoversSide(gc[0], gc[1], 2) || R123PlazaConnectors.CoversSide(gc[0], gc[1], 3);
                bool gNoNew = gexp == gBaseExp && gsides == gBaseSides && !gcov;
                rows.Add(R1241P1PlazaRow("nonadjacent_gap_" + gc[2], e, "", (guid > 0 && gNoNew) ? 0 : 1));
                Check("r1242 plaza non-adjacent road gap bucket " + gc[2] + " no connector", guid > 0 && gNoNew,
                    "cell=" + gc[0] + "," + gc[1] + " uid=" + guid + " exp=" + gexp + " baseExp=" + gBaseExp + " sides=" + gsides + " baseSides=" + gBaseSides + " covers=" + gcov);
                yield return R1241P1RemoveRoad(e, grid, guid);
            }
            WriteR124Csv("plaza_cases.csv", cols, rows);
            Debug.Log("[R1241Plaza] done rows=" + rows.Count + " candidates=" + candidates.Count);
        }

        // ======================= #22 建筑上方文字 =======================

        private static string R1241P1DetailField(object detail, string field)
        {
            object v = R1236Field(detail, field);
            TextMeshProUGUI t = v as TextMeshProUGUI;
            if (t == null) return "";
            if (!t.gameObject.activeInHierarchy) return "";
            return t.text ?? "";
        }

        private bool R1241P1LabelRect(out Rect r)
        {
            r = new Rect();
            if (ui == null || ui.detail == null || ui.detail.Panel == null) return false;
            if (!ui.detail.Panel.gameObject.activeInHierarchy) return false;
            return ui.RectSafe(ui.detail.Panel, out r);
        }

        private bool R1241P1AnchorSafe(int uid, out Vector2 safe)
        {
            safe = Vector2.zero;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            BuildingInstance inst = r3 != null ? r3.InstanceForUid(uid) : null;
            Camera c = Camera.main;
            if (inst == null || c == null || ui == null) return false;
            Bounds vb;
            Vector3 top = R123ConstructionVisual.VisibleTopWorld(inst, out vb) + Vector3.up * 0.08f;
            Vector3 sp = c.WorldToScreenPoint(top);
            if (sp.z <= 0.01f) return false;
            return ui.ScreenToSafe(sp, out safe);
        }

        private bool R1241P1LabelHitBlocked(out string hit)
        {
            hit = "";
            Rect r;
            if (!R1241P1LabelRect(out r)) return false;
            Vector2 sp = ui.SafeToScreen(r.center);
            hit = UiHitName(sp) ?? "";
            return hit.Contains("R5Detail") || hit.Contains("Label") || hit.Contains("Title") || hit.Contains("Chip");
        }

        private bool R1242LabelObstructed(out string note)
        {
            note = "";
            Rect r;
            if (!R1241P1LabelRect(out r)) { note = "no label"; return false; }
            if (ui == null) return false;
            var all = ui.CollectLayoutBounds();
            var hits = new List<string>();
            for (int i = 0; i < all.Count; i++)
            {
                string k = all[i].Key ?? "";
                if (k.StartsWith("detail.")) continue;
                Rect o = all[i].Value;
                Rect p = new Rect(o.xMin - 0.5f, o.yMin - 0.5f, o.width + 1f, o.height + 1f);
                if (r.Overlaps(p)) hits.Add(k);
            }
            note = hits.Count == 0 ? ("ok label=" + r.ToString("0")) : ("overlap=" + string.Join(",", hits.ToArray()));
            return hits.Count > 0;
        }

        private static bool R1242LabelAbove(Rect r, Vector2 a, float w, float edge, float u)
        {
            if (r.yMin < a.y - 2f * u) return false;
            if (Mathf.Abs(r.center.x - a.x) <= 40f * u) return true;
            bool leftClamp = r.xMin <= edge + 0.5f && a.x < r.xMin;
            bool rightClamp = r.xMax >= w - edge - 0.5f && a.x > r.xMax;
            return leftClamp || rightClamp;
        }

        private int R1241P1ActiveLabelRoots()
        {
            int n = 0;
            if (ui == null || ui.hudLayer == null) return 0;
            for (int i = 0; i < ui.hudLayer.childCount; i++)
            {
                Transform c = ui.hudLayer.GetChild(i);
                if (c.name == "R5Detail" && c.gameObject.activeInHierarchy) n++;
            }
            return n;
        }

        private List<string> R1241P1CropIds()
        {
            var ids = new List<string>();
            if (ui == null || ui.detail == null) return ids;
            for (int i = 0; i < 16; i++)
            {
                Vector2 c; string cid;
                if (!ui.detail.TryGetCropCenterSafe(i, out c, out cid) || string.IsNullOrEmpty(cid)) break;
                ids.Add(cid);
            }
            return ids;
        }

        private static string R1241P1CropName(Dictionary<string, object> d, string cid)
        {
            var crops = d != null ? J.Arr(d, "crops") : null;
            if (crops != null)
            {
                for (int i = 0; i < crops.Count; i++)
                {
                    var cd = crops[i] as Dictionary<string, object>;
                    if (cd != null && J.Str(cd, "id") == cid) return J.Str(cd, "name", cid);
                }
            }
            return cid;
        }

        private static bool R1241P1TitleMatches(string title, string bid, Dictionary<string, object> d)
        {
            if (string.IsNullOrEmpty(title)) return false;
            string nm = R5Data.UnlockName(bid) ?? "";
            string dn = d != null ? J.Str(d, "name", "") : "";
            if (!string.IsNullOrEmpty(nm) && title == nm) return true;
            if (!string.IsNullOrEmpty(dn) && title == dn) return true;
            return false;
        }

        private Dictionary<string, object> R1241P1OpenRow(string cse, int uid, string bid, string png, bool hitBlocked)
        {
            Rect r; bool hasRect = R1241P1LabelRect(out r);
            Vector2 a; bool hasA = R1241P1AnchorSafe(uid, out a);
            List<string> cropIds = R1241P1CropIds();
            float W = ui != null ? ui.Meta.W : 0f, H = ui != null ? ui.Meta.H : 0f;
            bool clampOk = hasRect && r.xMin >= -0.5f && r.yMin >= -0.5f && r.xMax <= W + 0.5f && r.yMax <= H + 0.5f;
            return new Dictionary<string, object>
            {
                ["case"] = cse, ["uid"] = uid, ["bid"] = bid,
                ["title"] = R1241P1DetailField(ui.detail, "title"),
                ["status"] = R1241P1DetailField(ui.detail, "chipText"),
                ["info"] = R1241P1DetailField(ui.detail, "infoText"),
                ["buff"] = R1241P1DetailField(ui.detail, "buffText").Replace("\n", " / "),
                ["crops"] = R1241P1Join(cropIds, "|"),
                ["label_x"] = hasRect ? R1241P1F(r.x) : "",
                ["label_y"] = hasRect ? R1241P1F(r.y) : "",
                ["label_w"] = hasRect ? R1241P1F(r.width) : "",
                ["label_h"] = hasRect ? R1241P1F(r.height) : "",
                ["anchor_x"] = hasA ? R1241P1F(a.x) : "",
                ["anchor_y"] = hasA ? R1241P1F(a.y) : "",
                ["clamp_ok"] = clampOk, ["hit_blocked"] = hitBlocked, ["png"] = png,
            };
        }

        private Dictionary<string, object> R1241P1ClosedRow(string cse, string png)
        {
            return new Dictionary<string, object>
            {
                ["case"] = cse, ["uid"] = -1, ["bid"] = "", ["title"] = "", ["status"] = "", ["info"] = "", ["buff"] = "",
                ["crops"] = "", ["label_x"] = "", ["label_y"] = "", ["label_w"] = "", ["label_h"] = "",
                ["anchor_x"] = "", ["anchor_y"] = "", ["clamp_ok"] = true, ["hit_blocked"] = false, ["png"] = png,
            };
        }

        private bool R1241P1BodyPoint(BuildingInstance inst, ER3Building b, out Vector2 p, out string why)
        {
            p = Vector2.zero; why = "";
            if (R123BodyPointFor(inst, b, out p)) return true;
            Bounds vb;
            R123ConstructionVisual.VisibleTopWorld(inst, out vb);
            Vector3 fc = R123FootprintWorldCenter(b.x, b.y, b.w, b.h);
            var pts = new List<Vector3> { fc };
            float[] fx = { 0.5f, 0.3f, 0.7f, 0.5f, 0.25f, 0.75f };
            float[] fy = { 0.5f, 0.5f, 0.5f, 0.25f, 0.35f, 0.35f };
            for (int i = 0; i < fx.Length; i++) pts.Add(new Vector3(Mathf.Lerp(vb.min.x, vb.max.x, fx[i]), Mathf.Lerp(vb.min.y, vb.max.y, fy[i]), fc.z));
            string diag = "vb=" + vb.center.ToString("0.00") + "/" + vb.size.ToString("0.00") + " fc=" + fc.ToString("0.00") + " pos=" + inst.transform.position.ToString("0.00") + " b=" + b.x + "," + b.y + " " + b.w + "x" + b.h;
            for (int i = 0; i < pts.Count; i++)
            {
                Vector3 s3 = cam.WorldToScreenPoint(pts[i]);
                if (s3.z <= 0f) continue;
                Vector2 q = new Vector2(s3.x, s3.y);
                bool over = ui.touch.IsOverUi(q);
                BuildingInstance pk = ui.bm.PickBuildingAtScreen(q);
                diag += " | p" + i + "=" + q.ToString("0") + (over ? " overUi" : "") + " pick=" + (pk != null ? pk.name : "null");
                if (over || pk != inst) continue;
                if (q.x < 4f || q.x > Screen.width - 4f || q.y < 4f || q.y > Screen.height - 4f) continue;
                p = q; return true;
            }
            why = diag;
            return false;
        }

        private IEnumerator R1241P1TapUid(int uid, float postWait = 0.32f)
        {
            r1241P1TapOk = false; r1241P1TapWhy = "";
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            ER3Engine e = r3 != null ? r3.engine : null;
            ER3Building b = null;
            if (e != null) e.by_uid.TryGetValue(uid, out b);
            BuildingInstance inst = r3 != null ? r3.InstanceForUid(uid) : null;
            if (b == null || inst == null) { r1241P1TapWhy = "no building"; yield break; }
            Vector2 p; string why;
            if (!R1241P1BodyPoint(inst, b, out p, out why))
            {
                yield return R123PanToCell(b.x, b.y, b.w, b.h, null, 3f);
                yield return WaitFrames(2);
                if (!R1241P1BodyPoint(inst, b, out p, out why)) { r1241P1TapWhy = "no body point " + why; yield break; }
            }
            ui = R5MobileUI.Instance;
            if (ui == null) { r1241P1TapWhy = "no ui"; yield break; }
            ui.touch.InjectMode = true;
            ui.touch.InjectDown(95, p);
            yield return null;
            ui.touch.InjectUp(95, p);
            yield return WaitReal(postWait);
            r1241P1TapOk = true; r1241P1TapWhy = "body";
        }

        private IEnumerator R1241P1LongPressUid(int uid, float hold = 0.75f)
        {
            r1241P1TapOk = false; r1241P1TapWhy = "";
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            ER3Engine e = r3 != null ? r3.engine : null;
            ER3Building b = null;
            if (e != null) e.by_uid.TryGetValue(uid, out b);
            BuildingInstance inst = r3 != null ? r3.InstanceForUid(uid) : null;
            if (b == null || inst == null) { r1241P1TapWhy = "no building"; yield break; }
            Vector2 p; string why;
            if (!R1241P1BodyPoint(inst, b, out p, out why))
            {
                yield return R123PanToCell(b.x, b.y, b.w, b.h, null, 3f);
                yield return WaitFrames(2);
                if (!R1241P1BodyPoint(inst, b, out p, out why)) { r1241P1TapWhy = "no body point " + why; yield break; }
            }
            ui = R5MobileUI.Instance;
            if (ui == null) { r1241P1TapWhy = "no ui"; yield break; }
            ui.touch.InjectMode = false;
            ui.touch.InjectDown(96, p);
            yield return WaitReal(hold);
            ui.touch.InjectUp(96, p);
            ui.touch.InjectMode = true;
            yield return WaitReal(0.35f);
            r1241P1TapOk = true; r1241P1TapWhy = "longpress";
        }

        private bool R1241P1GroundPoint(out Vector2 px)
        {
            if (FindBlankPoint(out px)) return true;
            float W = ui.Meta.W, H = ui.Meta.H;
            float[] fx = { 0.88f, 0.12f, 0.5f, 0.75f, 0.25f };
            float[] fy = { 0.38f, 0.55f, 0.76f, 0.22f, 0.3f };
            for (int i = 0; i < fx.Length; i++)
            {
                Vector2 sp = ui.SafeToScreen(new Vector2(fx[i] * W, fy[i] * H));
                if (ui.touch.IsOverUi(sp)) continue;
                if (ui.bm != null && ui.bm.PickBuildingAtScreen(sp) != null) continue;
                px = sp;
                return true;
            }
            px = Vector2.zero;
            return false;
        }

        // ======================= R12.4.1-B 两行标注验收 =======================

        private bool R1241BLabelStyle(out string note)
        {
            note = "";
            if (ui == null || ui.detail == null) return false;
            TextMeshProUGUI a = ui.detail.TitleLabel, b = ui.detail.StatusLabel;
            RectTransform lr = ui.detail.LabelRoot;
            if (a == null || b == null || lr == null) { note = "missing"; return false; }
            bool whiteA = a.color.r > 0.92f && a.color.g > 0.92f && a.color.b > 0.92f;
            bool whiteB = b.color.r > 0.92f && b.color.g > 0.92f && b.color.b > 0.92f;
            bool olA = a.outlineWidth > 0.05f && a.outlineColor.r < 100 && a.outlineColor.g < 100 && a.outlineColor.b < 120;
            bool olB = b.outlineWidth > 0.05f && b.outlineColor.r < 100 && b.outlineColor.g < 100 && b.outlineColor.b < 120;
            int imgs = lr.GetComponentsInChildren<Image>(true).Length;
            int tmps = lr.GetComponentsInChildren<TextMeshProUGUI>(false).Length;
            int btns = lr.GetComponentsInChildren<Button>(true).Length;
            bool ray = a.raycastTarget || b.raycastTarget;
            note = "white=" + whiteA + "," + whiteB + " outline=" + olA + "," + olB + " imgs=" + imgs + " tmps=" + tmps + " btns=" + btns + " raycast=" + ray;
            return whiteA && whiteB && olA && olB && imgs == 0 && tmps == 2 && btns == 0 && !ray;
        }

        private bool R1241BIconOverlap(int uid, out string note)
        {
            note = "none";
            Rect r;
            if (!R1241P1LabelRect(out r)) return false;
            if (ui == null || ui.statusOverlay == null) return false;
            RectTransform irt; Vector2 c; string code;
            if (!ui.statusOverlay.TryGetSlot(uid, out irt, out c, out code) || irt == null) return false;
            Rect ir;
            if (!ui.RectSafe(irt, out ir)) return false;
            bool ov = r.Overlaps(ir);
            note = "icon=" + ir.ToString("0") + " label=" + r.ToString("0") + " ov=" + ov;
            return ov;
        }

        private static bool R1241BForbidden(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            return s.Contains("售价") || s.Contains("服务") || s.Contains("范围") || s.Contains("噪声") || s.Contains("增益") || s.Contains("收入") || s.Contains("列表");
        }

        private Dictionary<string, object> R1241BRow(string cse, int uid, string bid, string png)
        {
            Rect r; bool has = R1241P1LabelRect(out r);
            Vector2 a = Vector2.zero; bool hasA = uid >= 0 && R1241P1AnchorSafe(uid, out a);
            string iconNote; bool iconOv = uid >= 0 && R1241BIconOverlap(uid, out iconNote);
            float W = ui != null ? ui.Meta.W : 0f, H = ui != null ? ui.Meta.H : 0f;
            bool clamp = has && r.xMin >= -0.5f && r.yMin >= -0.5f && r.xMax <= W + 0.5f && r.yMax <= H + 0.5f;
            string hit; bool blocked = R1241P1LabelHitBlocked(out hit);
            int lines = ui != null && ui.detail != null && ui.detail.LabelRoot != null
                ? ui.detail.LabelRoot.GetComponentsInChildren<TextMeshProUGUI>(false).Length : 0;
            return new Dictionary<string, object>
            {
                ["case"] = cse, ["uid"] = uid, ["bid"] = bid,
                ["title"] = R1241P1DetailField(ui.detail, "title"),
                ["status"] = R1241P1DetailField(ui.detail, "chipText"),
                ["full_title"] = ui.detail.FullTitle ?? "",
                ["label_x"] = has ? R1241P1F(r.x) : "", ["label_y"] = has ? R1241P1F(r.y) : "",
                ["label_w"] = has ? R1241P1F(r.width) : "", ["label_h"] = has ? R1241P1F(r.height) : "",
                ["anchor_x"] = hasA ? R1241P1F(a.x) : "", ["anchor_y"] = hasA ? R1241P1F(a.y) : "",
                ["clamp_ok"] = clamp, ["hit_blocked"] = blocked, ["icon_overlap"] = iconOv,
                ["lines"] = lines, ["png"] = png,
            };
        }

        private static int R1241BParseClock(string s)
        {
            int i = s.LastIndexOf(' ');
            if (i < 0 || i + 1 >= s.Length) return -1;
            string[] p = s.Substring(i + 1).Trim().Split(':');
            if (p.Length != 2) return -1;
            int m, sec;
            if (!int.TryParse(p[0], out m) || !int.TryParse(p[1], out sec)) return -1;
            return m * 60 + sec;
        }

        private IEnumerator R1241BClose()
        {
            if (ui != null && ui.detail != null && ui.detail.IsOpen) { ui.detail.Close(); yield return WaitReal(0.15f); }
        }

        private IEnumerator R1241BTap(int uid, float post = 0.35f)
        {
            yield return R1241P1TapUid(uid, post);
        }

        private IEnumerator RunR1241Labels()
        {
            Application.runInBackground = true;
            f9Report.Clear(); f9Shots.Clear();
            f9StepLog.Clear(); f9DayLog.Clear(); f9TransLog.Clear();
            yield return WaitActive(40f);
            ui = R5MobileUI.Instance;
            yield return PrepareDay(8);
            yield return WaitReal(0.4f);
            ui = R5MobileUI.Instance;
            GameManager gm = GameManager.Instance;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            ER3Engine e = r3 != null ? r3.engine : null;
            if (cam == null) cam = Camera.main;
            if (ui == null || e == null || gm == null) { Check("r1241b labels runtime", false, ""); yield break; }
            R5TimeControl.SetIndex(0);
            if (ui.topBar != null) ui.topBar.RefreshSpeedBadge();
            yield return R1237SkipIntro(ui);
            ui.touch.InjectMode = true;
            if (cam == null) cam = Camera.main;
            Check("r1241b labels ready frozen", gm != null && r3 != null && e != null && e.manual && ui != null && ui.Active && ui.HudVisible
                && gm.CurrentState == GameState.Normal && R5TimeControl.Scale == 0f,
                "manual=" + (e != null && e.manual) + " state=" + (gm != null ? gm.CurrentState.ToString() : "null")
                + " scale=" + R5TimeControl.Scale + " hud=" + (ui != null && ui.HudVisible));
            if (gm == null || r3 == null || e == null || ui == null || !ui.Active || !e.manual) yield break;
            Check("r1241b labels camera controller", ui.CameraCtrl != null, "");
            if (ui.CameraCtrl == null) yield break;

            e.funds = 9999;
            e.stock = Math.Min(60.0, Math.Max(12.0, e.cap - 12.0));
            r3.SyncHud();
            GridSystem grid = BuildManager.Instance != null ? BuildManager.Instance.GetGrid() : null;
            roadRects.Clear();
            BuildingData roadData = r3.DataFor("road", false);
            int rx = -1, ry = -1;
            if (roadData != null)
            {
                for (int y = 44; y <= 68 && rx < 0; y++)
                    for (int x = 20; x <= 42; x++)
                    {
                        if (grid == null) break;
                        if (x + roadData.width > e.w || y + roadData.height > e.h) continue;
                        if (!F9RectTouchesPlaza(x, y, roadData.width, roadData.height)) continue;
                        if (!r3.CanPlaceBuilding(roadData, x, y)) continue;
                        rx = x; ry = y; break;
                    }
            }
            int roadUid = rx >= 0 ? TrySpawn("road", rx, ry) : -1;
            e.EnsureComputed();
            ExtendRoads(3);
            e.EnsureComputed();
            List<RectInt> acc = BAccessibleRoads(e);
            Check("r1241b labels roads", roadData != null && roadUid > 0 && acc.Count > 0,
                "road=" + rx + "," + ry + " uid=" + roadUid + " accessible=" + acc.Count + " totalRoads=" + CountRoads());
            if (roadData == null || acc.Count == 0 || grid == null) yield break;
            int hutUid = BPlaceAdj(r3, e, acc, "harbor_hut", true);
            int farmUid = BPlaceAdj(r3, e, acc, "farm", true);
            int stallUid = BPlaceAdj(r3, e, acc, "stall", true);
            int siteUid = BPlaceAdj(r3, e, acc, "harbor_hut", false);
            if (siteUid < 0) siteUid = BPlaceAdj(r3, e, BAccessibleRoads(e), "garden_cabin", false);
            r3.SyncAllVisuals();
            e.Run(2);
            e.EnsureComputed();
            yield return WaitReal(0.4f);
            yield return WaitFrames(2);
            ui = R5MobileUI.Instance;
            ui.touch.InjectMode = true;
            ER3Building hutB = hutUid > 0 && e.by_uid.ContainsKey(hutUid) ? e.by_uid[hutUid] : null;
            ER3Building farmB = farmUid > 0 && e.by_uid.ContainsKey(farmUid) ? e.by_uid[farmUid] : null;
            ER3Building stallB = stallUid > 0 && e.by_uid.ContainsKey(stallUid) ? e.by_uid[stallUid] : null;
            ER3Building siteB = siteUid > 0 && e.by_uid.ContainsKey(siteUid) ? e.by_uid[siteUid] : null;
            Check("r1241b labels spawned buildings", hutB != null && farmB != null && stallB != null && siteB != null
                && hutB.state == 1 && farmB.state == 1 && stallB.state == 1 && siteB.state == 0 && farmB.crop_phase == 0 && siteB.build_stages >= 1,
                "uids=" + hutUid + "," + farmUid + "," + stallUid + "," + siteUid
                + " states=" + (hutB != null ? hutB.state : -1) + "," + (farmB != null ? farmB.state : -1) + "," + (stallB != null ? stallB.state : -1) + "," + (siteB != null ? siteB.state : -1)
                + " farmCrop=" + (farmB != null ? farmB.crop + "/" + farmB.crop_phase : "?") + " siteStages=" + (siteB != null ? siteB.build_stages : -1));
            if (hutB == null || farmB == null || stallB == null || siteB == null) yield break;

            var rows = new List<Dictionary<string, object>>();
            var cols = new[] { "case", "uid", "bid", "title", "status", "full_title", "label_x", "label_y", "label_w", "label_h",
                "anchor_x", "anchor_y", "clamp_ok", "hit_blocked", "icon_overlap", "lines", "png" };
            bool styleAny = false; string styleNote = "";
            bool buffAny = false, infoAny = false, forbiddenAny = false, iconOvAny = false, hitAny = false;
            var forbiddenList = new List<string>();

            // ---------- 1) 住宅：普通进度 → 可收取 → 单击收取 → 镜头/边缘/缩放 ----------
            float orthoStart = ui.CameraCtrl.ExternalOrthoSize;
            yield return R123PanToCell(hutB.x, hutB.y, hutB.w, hutB.h, null, 3f);
            yield return WaitFrames(2);
            yield return WaitReal(0.2f);
            yield return R1241BTap(hutUid, 0.38f);
            bool hutLabel = r1241P1TapOk && ui.detail.IsLabelMode && !ui.detail.IsDetailOpen && ui.detail.Uid == hutUid;
            string hutTitle = R1241P1DetailField(ui.detail, "title");
            string hutStatus = R1241P1DetailField(ui.detail, "chipText");
            double hutNext = J.Num(e.ManualStateOf(hutUid), "next_income_at", 0);
            string expectIncome = R5LabelFormat.IncomeStatus(hutNext > e.t ? hutNext - e.t : 0);
            Check("r1241b labels tap house shows two-line label", hutLabel && R1241P1TitleMatches(hutTitle, "harbor_hut", ui.detail.LastDetail)
                && hutStatus == expectIncome && !R1241BForbidden(hutTitle + hutStatus),
                "tap=" + r1241P1TapOk + ":" + r1241P1TapWhy + " label=" + (ui.detail.IsLabelMode) + " detail=" + (ui.detail.IsDetailOpen)
                + " title=" + hutTitle + " status=" + hutStatus + " expect=" + expectIncome);
            string stNote;
            bool styleOk = R1241BLabelStyle(out stNote);
            if (styleOk) { styleAny = true; styleNote = stNote; }
            Check("r1241b labels white text dark outline no panel two lines", styleOk, stNote);
            string hitText; bool hitBlocked = R1241P1LabelHitBlocked(out hitText);
            if (hitBlocked) hitAny = true;
            string iconNote; bool iconOv = R1241BIconOverlap(hutUid, out iconNote);
            if (iconOv) iconOvAny = true;
            Check("r1241b labels does not block taps or cover status icon", !hitBlocked && !iconOv, "hit=" + hitText + " " + iconNote);
            string ob0; bool ob0Any = R1242LabelObstructed(out ob0);
            Check("r1242 label not occluded by HUD at house", !ob0Any, ob0);
            rows.Add(R1241BRow("house_progress", hutUid, "harbor_hut", "label_house_progress.png"));
            yield return R124ShotPng("label_house_progress.png", 1280, 720);

            // 标注保持打开时模拟推进：状态随引擎更新为可收取
            e.Run(32);
            e.EnsureComputed();
            ui.detail.MarkDirty();
            yield return WaitReal(0.42f);
            string collectStatus = R1241P1DetailField(ui.detail, "chipText");
            string expectCollect = R5LabelFormat.CollectStatus(hutB.pending_income);
            Check("r1241b labels live status becomes collect with real amount", hutB.income_ready
                && collectStatus == expectCollect && R1241P1DetailField(ui.detail, "title") == hutTitle,
                "ready=" + hutB.income_ready + " pending=" + R5Fmt.Num2(hutB.pending_income) + " status=" + collectStatus + " expect=" + expectCollect);
            yield return R124ShotPng("label_house_collect.png", 1280, 720);
            rows.Add(R1241BRow("house_collect", hutUid, "harbor_hut", "label_house_collect.png"));
            yield return WaitReal(0.8f);
            Check("r1241b labels paused readout stable", R1241P1DetailField(ui.detail, "chipText") == collectStatus
                && Mathf.Abs(R5TimeControl.Scale) < 0.001f, "before=" + collectStatus + " after=" + R1241P1DetailField(ui.detail, "chipText") + " scale=" + R5TimeControl.Scale);

            // 单击一次直接收取，无需多点
            double fundsBefore = hutB.pending_income;
            yield return R1241BTap(hutUid, 0.4f);
            string afterCollect = R1241P1DetailField(ui.detail, "chipText");
            bool collectedOneTap = r1241P1TapOk && !hutB.income_ready && hutB.pending_income == 0
                && e.PendingAmount("funds") >= fundsBefore - 0.01 && afterCollect.StartsWith("距离收益 ") && ui.detail.IsLabelMode;
            Check("r1241b labels one tap collects then shows progress", collectedOneTap,
                "tap=" + r1241P1TapOk + ":" + r1241P1TapWhy + " ready=" + hutB.income_ready + " pending=" + R5Fmt.Num2(hutB.pending_income)
                + " dropFunds=" + R5Fmt.Num2(e.PendingAmount("funds")) + " status=" + afterCollect);
            yield return R124ClaimAllDrops(8f);
            yield return WaitReal(0.25f);

            // 跟随平移
            {
                Rect r0; bool has0 = R1241P1LabelRect(out r0);
                Vector2 c0 = has0 ? r0.center : Vector2.zero;
                Vector2 a0; bool hasA0 = R1241P1AnchorSafe(hutUid, out a0);
                Vector2 cam0 = ui.CameraCtrl.ExternalPosition;
                bool followOk = false; float followErr = 999f;
                if (has0 && hasA0)
                {
                    ui.CameraCtrl.ExternalPanByWorld(new Vector3(0.35f, 0.18f, 0f));
                    yield return WaitFrames(3);
                    yield return WaitReal(0.12f);
                    Rect r1; bool has1 = R1241P1LabelRect(out r1);
                    Vector2 a1; bool hasA1 = R1241P1AnchorSafe(hutUid, out a1);
                    if (has1 && hasA1)
                    {
                        float dlx = r1.center.x - c0.x, dly = r1.center.y - c0.y;
                        float dax = a1.x - a0.x, day = a1.y - a0.y;
                        followErr = Mathf.Sqrt((dlx - dax) * (dlx - dax) + (dly - day) * (dly - day));
                        bool moved = Vector2.Distance(ui.CameraCtrl.ExternalPosition, cam0) > 0.01f;
                        followOk = moved && followErr < 2.0f && ui.detail.IsOpen && ui.detail.Uid == hutUid;
                        Check("r1241b labels follows building on pan", followOk,
                            "camMoved=" + moved + " labelΔ=" + R1241P1F(dlx) + "," + R1241P1F(dly)
                            + " anchorΔ=" + R1241P1F(dax) + "," + R1241P1F(day) + " err=" + R1241P1F(followErr, "0.00"));
                    }
                }
                if (!followOk) Check("r1241b labels follows building on pan", false, "no rect=" + has0 + " anchor=" + hasA0);
                yield return R124ShotPng("label_shifted.png", 1280, 720);
                rows.Add(R1241BRow("shifted", hutUid, "harbor_hut", "label_shifted.png"));
            }

            // 屏幕边缘钳制
            {
                Rect rr; bool hr = R1241P1LabelRect(out rr);
                Vector2 aa; bool ha = R1241P1AnchorSafe(hutUid, out aa);
                float u = ui.Meta.u, edge = 8f * u;
                if (hr && ha)
                {
                    float w = rr.width, h = rr.height;
                    float target = edge + w * 0.5f - 30f * u;
                    Vector2 s0, s1;
                    bool okS = R1241P1AnchorSafe(hutUid, out s0);
                    float ppm = 0f;
                    ui.CameraCtrl.ExternalPanByWorld(new Vector3(0.5f, 0f, 0f));
                    yield return WaitFrames(2);
                    if (okS && R1241P1AnchorSafe(hutUid, out s1)) ppm = (s1.x - s0.x) / 0.5f;
                    for (int k = 0; k < 8; k++)
                    {
                        Vector2 ac;
                        if (!R1241P1AnchorSafe(hutUid, out ac)) break;
                        if (Mathf.Abs(ppm) < 1e-4f) break;
                        if (ac.x < edge + w * 0.5f - 2f * u) break;
                        float dw = (target - ac.x) / ppm;
                        ui.CameraCtrl.ExternalPanByWorld(new Vector3(dw, 0f, 0f));
                        yield return WaitFrames(2);
                    }
                    yield return WaitReal(0.15f);
                    Rect re; bool hre = R1241P1LabelRect(out re);
                    Vector2 ae; bool hae = R1241P1AnchorSafe(hutUid, out ae);
                    bool clamped = hre && hae && ae.x < edge + re.width * 0.5f - 1f;
                    bool insideE = hre && re.xMin >= -0.5f && re.yMin >= -0.5f && re.xMax <= ui.Meta.W + 0.5f && re.yMax <= ui.Meta.H + 0.5f;
                    string obE; bool obEAny = R1242LabelObstructed(out obE);
                    Check("r1241b labels clamps inside safe area at edge", clamped && insideE && !obEAny && ui.detail.IsOpen,
                        "anchorX=" + R1241P1F(ae.x) + " rect=" + (hre ? re.ToString("0") : "?") + " edge=" + R1241P1F(edge) + " w=" + R1241P1F(w)
                        + " clamped=" + clamped + " inside=" + insideE + " " + obE);
                    rows.Add(R1241BRow("edge", hutUid, "harbor_hut", "label_edge.png"));
                    yield return R124ShotPng("label_edge.png", 1280, 720);
                    ui.CameraCtrl.ExternalPanByWorld(new Vector3((ui.Meta.W * 0.5f - ae.x) / Mathf.Max(0.01f, ppm), 0f, 0f));
                    yield return WaitFrames(3);
                }
                else Check("r1241b labels clamps inside safe area at edge", false, "no rect");
            }

            // 近远镜头：先把目标平移回画面中心，再近/远变焦
            {
                CameraController cc = ui.CameraCtrl;
                // 居中目标
                Vector2 aC0; bool hasC0 = R1241P1AnchorSafe(hutUid, out aC0);
                if (hasC0)
                {
                    float W = ui.Meta.W, H = ui.Meta.H;
                    ui.CameraCtrl.ExternalPanByWorld(new Vector3(0.5f, 0f, 0f));
                    yield return WaitFrames(2);
                    Vector2 aCx; R1241P1AnchorSafe(hutUid, out aCx);
                    float ppmX = (aCx.x - aC0.x) / 0.5f;
                    ui.CameraCtrl.ExternalPanByWorld(new Vector3(0f, 0.5f, 0f));
                    yield return WaitFrames(2);
                    Vector2 aCy; R1241P1AnchorSafe(hutUid, out aCy);
                    float ppmY = (aCy.y - aCx.y) / 0.5f;
                    if (Mathf.Abs(ppmX) > 1e-4f && Mathf.Abs(ppmY) > 1e-4f)
                    {
                        ui.CameraCtrl.ExternalPanByWorld(new Vector3((W * 0.5f - aCy.x) / ppmX, (H * 0.42f - aCy.y) / ppmY, 0f));
                        yield return WaitFrames(3);
                    }
                }
                float uZ = ui.Meta.u, edgeZ = 8f * uZ;
                float orthoR = ui.CameraCtrl.ExternalOrthoSize;
                cc.ExternalZoom(Mathf.Max(cc.MinZoomSize, orthoR * 0.6f), null);
                yield return WaitFrames(4);
                Rect rz0; bool hz0 = R1241P1LabelRect(out rz0);
                Vector2 az0; bool haz0 = R1241P1AnchorSafe(hutUid, out az0);
                bool in0 = hz0 && rz0.xMin >= -0.5f && rz0.yMin >= -0.5f && rz0.xMax <= ui.Meta.W + 0.5f && rz0.yMax <= ui.Meta.H + 0.5f;
                string hitZ0; bool blockZ0 = R1241P1LabelHitBlocked(out hitZ0);
                string obZ0; bool obZ0Any = R1242LabelObstructed(out obZ0);
                bool aboveZ0 = hz0 && haz0 && R1242LabelAbove(rz0, az0, ui.Meta.W, edgeZ, uZ);
                Check("r1241b labels near zoom stays inside and clickable through", in0 && !blockZ0 && !obZ0Any && aboveZ0 && ui.detail.IsLabelMode,
                    "ortho=" + R1241P1F(cc.ExternalOrthoSize, "0.00") + " inside=" + in0 + " hit=" + hitZ0 + " above=" + aboveZ0
                    + " anchor=" + (haz0 ? az0.ToString("0") : "?") + " rect=" + (hz0 ? rz0.ToString("0") : "?") + " " + obZ0);
                yield return R124ShotPng("label_zoom_near.png", 1280, 720);
                cc.ExternalZoom(Mathf.Min(cc.MaxZoomSize, orthoR * 1.4f), null);
                yield return WaitFrames(4);
                Rect rz1; bool hz1 = R1241P1LabelRect(out rz1);
                Vector2 az1; bool haz1 = R1241P1AnchorSafe(hutUid, out az1);
                bool in1 = hz1 && rz1.xMin >= -0.5f && rz1.yMin >= -0.5f && rz1.xMax <= ui.Meta.W + 0.5f && rz1.yMax <= ui.Meta.H + 0.5f;
                string obZ1; bool obZ1Any = R1242LabelObstructed(out obZ1);
                bool aboveZ1 = hz1 && haz1 && R1242LabelAbove(rz1, az1, ui.Meta.W, edgeZ, uZ);
                Check("r1241b labels far zoom stays inside", in1 && !obZ1Any && aboveZ1 && ui.detail.IsLabelMode,
                    "ortho=" + R1241P1F(cc.ExternalOrthoSize, "0.00") + " inside=" + in1 + " above=" + aboveZ1 + " " + obZ1);
                yield return R124ShotPng("label_zoom_far.png", 1280, 720);
                cc.ExternalZoom(orthoR, null);
                yield return WaitFrames(4);
            }

            // 点击空地关闭、无残留
            {
                Vector2 blankPx;
                bool gotBlank = R1241P1GroundPoint(out blankPx);
                if (gotBlank)
                {
                    ui.touch.InjectMode = true;
                    ui.touch.InjectDown(97, blankPx);
                    yield return null;
                    ui.touch.InjectUp(97, blankPx);
                    yield return WaitFrames(2);
                    yield return WaitReal(0.18f);
                }
                RectTransform lr = ui.detail.LabelRoot;
                bool hidden = lr == null || !lr.gameObject.activeInHierarchy;
                bool closed = !ui.detail.IsOpen && R1241P1ActiveLabelRoots() == 0 && hidden;
            Check("r1241b labels ground tap closes with no residue", gotBlank && closed,
                    "blank=" + gotBlank + " open=" + ui.detail.IsOpen + " roots=" + R1241P1ActiveLabelRoots() + " hidden=" + hidden);
                yield return R124ShotPng("label_closed.png", 1280, 720);
            }

            // ---------- 2) 农田：空闲点开作物选择，播种后两行标注 ----------
            yield return R123PanToCell(farmB.x, farmB.y, farmB.w, farmB.h, null, 3f);
            yield return WaitFrames(2);
            yield return WaitReal(0.2f);
            {
                yield return R1241BClose();
                yield return R1241BTap(farmUid, 0.38f);
                bool cropDetail = r1241P1TapOk && ui.detail.IsDetailOpen && ui.detail.Uid == farmUid;
                List<string> idleCrops = R1241P1CropIds();
                string farmName = R1241P1DetailField(ui.detail, "title");
                string farmBuff = R1241P1DetailField(ui.detail, "buffText");
                Check("r1241b labels idle farm tap opens on-demand crops", cropDetail && idleCrops.Count == 4
                    && J.Str(e.ManualStateOf(farmUid), "action", "") == "plant" && R1241P1TitleMatches(farmName, "farm", ui.detail.LastDetail),
                    "tap=" + r1241P1TapOk + ":" + r1241P1TapWhy + " detail=" + cropDetail + " crops=" + R1241P1Join(idleCrops, "|") + " title=" + farmName);
                if (farmBuff.Length > 0) buffAny = true;
                yield return R124ShotPng("label_farm_crops.png", 1280, 720);

                int pickIdx = 0;
                string curCrop = farmB.crop ?? "";
                string picked = idleCrops.Count > 0 ? idleCrops[0] : "";
                for (int i = 0; i < idleCrops.Count; i++)
                    if (idleCrops[i] != curCrop) { pickIdx = i; picked = idleCrops[i]; break; }
                Vector2 chipC = Vector2.zero; string chipId = "";
                bool gotChip = !string.IsNullOrEmpty(picked) && ui.detail.TryGetCropCenterSafe(pickIdx, out chipC, out chipId);
                if (gotChip && !string.IsNullOrEmpty(chipId)) picked = chipId;
                bool chipClicked = gotChip && ClickSafe("r1241b-crop-" + chipId, chipC);
                yield return WaitReal(0.45f);
                ER3Building farmNow = e.by_uid.ContainsKey(farmUid) ? e.by_uid[farmUid] : null;
                string expectCrop = R1241P1CropName(ui.detail.LastDetail, picked);
                string growTitle = R1241P1DetailField(ui.detail, "title");
                string growStatus = R1241P1DetailField(ui.detail, "chipText");
                string toast = ui.LastToast ?? "";
                bool planted = farmNow != null && farmNow.crop == picked && farmNow.crop_phase == 1;
                string expectRipe = R5LabelFormat.RipeStatus(farmNow != null && farmNow.ripe_at > e.t ? farmNow.ripe_at - e.t : 0);
                Check("r1241b labels crop click plants and returns to two-line label", gotChip && chipClicked && planted && toast.Contains("播种")
                    && ui.detail.IsLabelMode && !ui.detail.IsDetailOpen && ui.detail.Uid == farmUid,
                    "chip=" + gotChip + " clicked=" + chipClicked + " crop=" + (farmNow != null ? farmNow.crop + "/" + farmNow.crop_phase : "?")
                    + " picked=" + picked + " toast=" + toast + " label=" + ui.detail.IsLabelMode + " detail=" + ui.detail.IsDetailOpen);
                Check("r1241b labels growing farm shows crop name and real countdown", planted && growTitle == expectCrop && growStatus == expectRipe,
                    "title=" + growTitle + " expect=" + expectCrop + " status=" + growStatus + " expect=" + expectRipe);
                string obF; bool obFAny = R1242LabelObstructed(out obF);
                Check("r1242 farm growing label not occluded by HUD", !obFAny, obF);
                rows.Add(R1241BRow("farm_growing", farmUid, "farm", "label_farm_growing.png"));
                yield return R124ShotPng("label_farm_growing.png", 1280, 720);
                yield return WaitReal(0.8f);
                Check("r1241b labels farm countdown stable paused", R1241P1DetailField(ui.detail, "chipText") == growStatus && Mathf.Abs(R5TimeControl.Scale) < 0.001f,
                    "before=" + growStatus + " after=" + R1241P1DetailField(ui.detail, "chipText"));

                // 1× 真实计时推进
                int fromSec = R1241BParseClock(growStatus);
                R5TimeControl.SetIndex(1);
                if (ui.topBar != null) ui.topBar.RefreshSpeedBadge();
                double t1 = e.t;
                yield return WaitReal(1.4f);
                yield return WaitReal(0.3f);
                double t2 = e.t;
                string runStatus = R1241P1DetailField(ui.detail, "chipText");
                int runSec = R1241BParseClock(runStatus);
                double leftNow = farmB.ripe_at > t2 ? farmB.ripe_at - t2 : 0;
                int wantSec = (int)Math.Ceiling(leftNow - 1e-6);
                bool ranOk = t2 > t1 + 0.4 && runStatus.StartsWith("距离成熟 ") && fromSec > runSec && runSec > 0
                    && Mathf.Abs(runSec - wantSec) <= 1;
                Check("r1241b labels countdown advances with real simulation at 1x", ranOk,
                    "t=" + R1241P1F((float)t1, "0.0") + "->" + R1241P1F((float)t2, "0.0") + " status=" + growStatus + "->" + runStatus + " wantSec≈" + wantSec);
                R5TimeControl.SetIndex(0);
                if (ui.topBar != null) ui.topBar.RefreshSpeedBadge();
                yield return WaitReal(0.35f);
                rows.Add(R1241BRow("farm_running", farmUid, "farm", ""));

                // 成熟 → 可收获
                e.Run(72);
                e.EnsureComputed();
                ui.detail.MarkDirty();
                yield return WaitReal(0.42f);
                string ripeStatus = R1241P1DetailField(ui.detail, "chipText");
                Check("r1241b labels farm ripens to actionable status", farmB.crop_phase == 2 && ripeStatus == "可收获",
                    "phase=" + farmB.crop_phase + " stock=" + R5Fmt.Num2(e.stock) + " cap=" + R5Fmt.Num2(e.cap) + " status=" + ripeStatus);
                rows.Add(R1241BRow("farm_ripe", farmUid, "farm", "label_farm_ripe.png"));
                yield return R124ShotPng("label_farm_ripe.png", 1280, 720);

                // 单击收获直接执行，不须多点；标注变为可种植
                yield return R1241BTap(farmUid, 0.4f);
                string idleStatus = R1241P1DetailField(ui.detail, "chipText");
                string idleTitle = R1241P1DetailField(ui.detail, "title");
                bool harvested = r1241P1TapOk && farmB.crop_phase == 0 && ui.detail.IsLabelMode
                    && idleStatus == "可种植" && idleTitle == R5Data.UnlockName("farm");
                Check("r1241b labels one tap harvests and label becomes plantable", harvested,
                    "tap=" + r1241P1TapOk + ":" + r1241P1TapWhy + " phase=" + farmB.crop_phase + " title=" + idleTitle + " status=" + idleStatus + " toast=" + ui.LastToast);
                rows.Add(R1241BRow("farm_idle_after_harvest", farmUid, "farm", "label_farm_idle_after_harvest.png"));
                yield return R124ShotPng("label_farm_idle_after_harvest.png", 1280, 720);
                yield return R124ClaimAllDrops(8f);
                yield return WaitReal(0.25f);
            }

            // ---------- 3) 路边摊：营业中余货比例、不提前售罄、无收款入口、切换与长按详情 ----------
            yield return R123PanToCell(stallB.x, stallB.y, stallB.w, stallB.h, null, 3f);
            yield return WaitFrames(2);
            yield return WaitReal(0.2f);
            {
                yield return R1241BClose();
                if (stallB.shop_phase == 0)
                {
                    r3.DoBuildingAction(stallUid, "restock");
                    yield return WaitReal(0.2f);
                }
                if (stallB.shop_phase == 1)
                {
                    e.Run(6);
                    e.EnsureComputed();
                    r3.SyncAllVisuals();
                }
                yield return R1241BTap(stallUid, 0.38f);
                double lot = stallB.lot_goods;
                double total = J.Num(e.ManualStateOf(stallUid), "restock", 8);
                string shopStatus = R1241P1DetailField(ui.detail, "chipText");
                string shopTitle = R1241P1DetailField(ui.detail, "title");
                string expectShop = R5LabelFormat.ShopOpenStatus(lot, total);
                bool shopLabel = r1241P1TapOk && stallB.shop_phase == 1 && ui.detail.IsLabelMode && !ui.detail.IsDetailOpen
                    && ui.detail.Uid == stallUid && R1241P1TitleMatches(shopTitle, "stall", ui.detail.LastDetail)
                    && shopStatus == expectShop && shopStatus.Contains("营业中 剩余 ");
                Check("r1241b labels shop shows open with real remaining batch", shopLabel && !R1241BForbidden(shopTitle + shopStatus),
                    "tap=" + r1241P1TapOk + ":" + r1241P1TapWhy + " phase=" + stallB.shop_phase + " lot=" + R5Fmt.Num2(lot) + " total=" + R5Fmt.Num2(total)
                    + " title=" + shopTitle + " status=" + shopStatus + " expect=" + expectShop);
                int btnCount = ui.detail.LabelRoot != null ? ui.detail.LabelRoot.GetComponentsInChildren<Button>(true).Length : -1;
                Check("r1241b labels no collect action or panel before sold out", btnCount == 0 && !ui.detail.ActionUsable && ui.detail.ActionCode == "" && ui.detail.IsLabelMode,
                    "buttons=" + btnCount + " actionUsable=" + ui.detail.ActionUsable + " code=" + ui.detail.ActionCode);
                rows.Add(R1241BRow("shop_open", stallUid, "stall", "label_stall_open.png"));
                yield return R124ShotPng("label_stall_open.png", 1280, 720);

                // 余货 0.004 仍为正数：不得四舍五入显示 0 提前售罄
                double savedLot = stallB.lot_goods;
                stallB.lot_goods = 0.004;
                e.EnsureComputed();
                ui.detail.MarkDirty();
                yield return WaitReal(0.36f);
                string tinyStatus = R1241P1DetailField(ui.detail, "chipText");
                string expectTiny = R5LabelFormat.ShopOpenStatus(0.004, total);
                bool tinyOk = tinyStatus == expectTiny && tinyStatus.Contains("0.01/") && !tinyStatus.Contains("剩余 0/");
                Check("r1241b labels tiny remaining never rounds to sellout", tinyOk, "status=" + tinyStatus + " expect=" + expectTiny);
                rows.Add(R1241BRow("shop_tiny_remaining", stallUid, "stall", ""));
                stallB.lot_goods = savedLot;
                e.EnsureComputed();
                ui.detail.MarkDirty();
                yield return WaitReal(0.36f);
                Check("r1241b labels shop status restored after fixture", R1241P1DetailField(ui.detail, "chipText") == shopStatus,
                    "status=" + R1241P1DetailField(ui.detail, "chipText"));

                // 长按按需详情：增益/库存详情入口
                yield return R1241P1LongPressUid(stallUid, 0.75f);
                bool detOpen = ui.detail.IsDetailOpen && ui.detail.Uid == stallUid;
                string dTitle = R1241P1DetailField(ui.detail, "title");
                string dStatus = R1241P1DetailField(ui.detail, "chipText");
                string dInfo = R1241P1DetailField(ui.detail, "infoText");
                string dBuff = R1241P1DetailField(ui.detail, "buffText");
                bool labelHidden = ui.detail.LabelRoot == null || !ui.detail.LabelRoot.gameObject.activeInHierarchy;
                if (dBuff.Length > 0) buffAny = true;
                if (dInfo.Length > 0) infoAny = true;
                Check("r1241b labels long press opens on-demand buff/stock detail", detOpen && labelHidden && !ui.detail.IsLabelMode
                    && R1241P1TitleMatches(dTitle, "stall", ui.detail.LastDetail) && dStatus.Length > 0 && dBuff.Length > 0,
                    "open=" + detOpen + " labelHidden=" + labelHidden + " title=" + dTitle + " status=" + dStatus + " info=" + dInfo.Replace("\n", " / ") + " buff=" + dBuff.Replace("\n", " / "));
                yield return R124ShotPng("label_stall_detail.png", 1280, 720);
                yield return R1241BClose();
            }

            // ---------- 4) 工地：施工状态优先 ----------
            yield return R123PanToCell(siteB.x, siteB.y, siteB.w, siteB.h, null, 3f);
            yield return WaitFrames(2);
            yield return WaitReal(0.2f);
            {
                yield return R1241BClose();
                int sb = siteB.build_stage, stages = siteB.build_stages;
                int toastN = ui.ToastLog.Count;
                yield return R1241BTap(siteUid, 0.45f);
                int expectStage = Mathf.Min(stages, sb + 1);
                string buildStatus = R1241P1DetailField(ui.detail, "chipText");
                string buildTitle = R1241P1DetailField(ui.detail, "title");
                string expectBuild = "施工中 " + expectStage + "/" + stages;
                bool buildStatusOk = siteB.state == 1
                    ? (buildStatus.StartsWith("距离收益 ") || buildStatus.StartsWith("可收取 "))
                    : buildStatus == expectBuild;
                var newToasts = new List<string>();
                for (int i = toastN; i < ui.ToastLog.Count; i++) newToasts.Add(ui.ToastLog[i] ?? "");
                bool stageToast = false;
                foreach (string tt in newToasts) if (tt.Contains("施工") || tt.Contains("阶段") || tt.Contains("完工")) stageToast = true;
                bool advanced = r1241P1TapOk && siteB.build_stage == expectStage;
                Check("r1241b labels construction shows build status first", advanced && ui.detail.IsLabelMode && !ui.detail.IsDetailOpen
                    && R1241P1TitleMatches(buildTitle, siteB.bid, ui.detail.LastDetail) && buildStatusOk && !stageToast,
                    "tap=" + r1241P1TapOk + ":" + r1241P1TapWhy + " stage=" + sb + "->" + siteB.build_stage + "/" + stages + " state=" + siteB.state
                    + " title=" + buildTitle + " status=" + buildStatus + " expect=" + expectBuild + " newToasts=" + R1241P1Join(newToasts, "|"));
                rows.Add(R1241BRow("construction", siteUid, siteB.bid, "label_site.png"));
                yield return R124ShotPng("label_site.png", 1280, 720);
            }

            // ---------- 5) 切换目标无残留（工地 → 住宅） ----------
            {
                yield return R123PanToCell(hutB.x, hutB.y, hutB.w, hutB.h, null, 3f);
                yield return WaitFrames(2);
                yield return WaitReal(0.15f);
                bool wasOpen = ui.detail.IsOpen;
                yield return R1241BTap(hutUid, 0.4f);
                string swTitle = R1241P1DetailField(ui.detail, "title");
                int roots = R1241P1ActiveLabelRoots();
                Check("r1241b labels switch target replaces single label", wasOpen && r1241P1TapOk && ui.detail.IsLabelMode
                    && ui.detail.Uid == hutUid && R1241P1TitleMatches(swTitle, "harbor_hut", ui.detail.LastDetail) && roots == 1,
                    "wasOpen=" + wasOpen + " tap=" + r1241P1TapOk + ":" + r1241P1TapWhy + " uid=" + ui.detail.Uid + " title=" + swTitle + " roots=" + roots);
                rows.Add(R1241BRow("switch_target", hutUid, "harbor_hut", "label_switch.png"));
                yield return R124ShotPng("label_switch.png", 1280, 720);
                yield return R1241BClose();
            }

            // ---------- 6) 拆除道路形成断路：断路优先于营业/计时 ----------
            {
                var roadUids = new List<int>();
                foreach (ER3Building rb in e.buildings) if (rb.is_road) roadUids.Add(rb.uid);
                Check("r1241b labels roads removed for disconnect fixture", roadUids.Count > 0, "roads=" + roadUids.Count);
                foreach (int ruid in roadUids) yield return R1241P1RemoveRoad(e, grid, ruid);
                e.EnsureComputed();
                r3.SyncAllVisuals();
                yield return WaitReal(0.45f);
                yield return R123PanToCell(hutB.x, hutB.y, hutB.w, hutB.h, null, 3f);
                yield return WaitFrames(2);
                yield return WaitReal(0.15f);
                yield return R1241BClose();
                yield return R1241BTap(hutUid, 0.4f);
                string dTitle = R1241P1DetailField(ui.detail, "title");
                string dStatus = R1241P1DetailField(ui.detail, "chipText");
                Check("r1241b labels disconnected residence shows road break first", !hutB.accessible && ui.detail.IsLabelMode
                    && ui.detail.Uid == hutUid && dStatus == "道路未连通" && R1241P1TitleMatches(dTitle, "harbor_hut", ui.detail.LastDetail),
                    "accessible=" + hutB.accessible + " title=" + dTitle + " status=" + dStatus + " tap=" + r1241P1TapOk + ":" + r1241P1TapWhy);
                rows.Add(R1241BRow("disconnected", hutUid, "harbor_hut", "label_disconnected.png"));
                yield return R124ShotPng("label_disconnected.png", 1280, 720);
                yield return R124ClaimAllDrops(6f);
                yield return R1241BClose();
                yield return R123PanToCell(stallB.x, stallB.y, stallB.w, stallB.h, null, 3f);
                yield return WaitFrames(2);
                yield return WaitReal(0.15f);
                yield return R1241BTap(stallUid, 0.4f);
                string sStatus = R1241P1DetailField(ui.detail, "chipText");
                Check("r1241b labels disconnected shop hides open status behind road break", !stallB.accessible && ui.detail.IsLabelMode
                    && ui.detail.Uid == stallUid && sStatus == "道路未连通",
                    "accessible=" + stallB.accessible + " phase=" + stallB.shop_phase + " status=" + sStatus);
                rows.Add(R1241BRow("shop_disconnected", stallUid, "stall", "label_stall_disconnected.png"));
            }

            bool rowForbidden = false, rowIconOv = false, rowHit = false, rowClamp = true;
            foreach (Dictionary<string, object> rr in rows)
            {
                if (R1241BForbidden((rr["title"] as string ?? "") + (rr["status"] as string ?? ""))) rowForbidden = true;
                if (rr["icon_overlap"] is bool io && io) rowIconOv = true;
                if (rr["hit_blocked"] is bool hb && hb) rowHit = true;
                if (rr["clamp_ok"] is bool ck && !ck) rowClamp = false;
            }
            Check("r1241b labels all captures two lines inside screen click-through", rows.Count > 0 && !rowForbidden && !rowIconOv && !rowHit && rowClamp,
                "rows=" + rows.Count + " forbidden=" + rowForbidden + " iconOverlap=" + rowIconOv + " hitBlocked=" + rowHit + " clamp=" + rowClamp);
            Check("r1241b labels on-demand buff detail accessible", buffAny && infoAny && styleAny, "buffAny=" + buffAny + " infoAny=" + infoAny + " style=" + styleNote);
            WriteR124Csv("label_cases.csv", cols, rows);
            Debug.Log("[R1241bLabels] done rows=" + rows.Count + " buffAny=" + buffAny + " infoAny=" + infoAny + " style=" + styleNote);
        }
    }
}
