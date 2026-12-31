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
            return R55PlazaVisual.IsCellInPlaza(grid, cx, cy);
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
                        if (R1241P1InTri(px, py, A, B, C, 1e-7f)) cnt++;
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
            float gx, gy;
            if (side == 0) { gx = x + w; gy = y + h * 0.5f; }
            else if (side == 1) { gx = x + w * 0.5f; gy = y + h; }
            else if (side == 2) { gx = x; gy = y + h * 0.5f; }
            else { gx = x + w * 0.5f; gy = y; }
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
                    + " covered=" + cov + " covA=" + covA + " covB=" + covB + " overlap=" + overlap + " " + ovDetail);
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
            if (ui == null || e == null || gm == null) { Check("r1241 labels runtime", false, ""); yield break; }
            R5TimeControl.SetIndex(0);
            if (ui.topBar != null) ui.topBar.RefreshSpeedBadge();
            yield return R1237SkipIntro(ui);
            ui.touch.InjectMode = true;
            if (cam == null) cam = Camera.main;
            Check("r1241 labels ready frozen", gm != null && r3 != null && e != null && e.manual && ui != null && ui.Active && ui.HudVisible
                && gm.CurrentState == GameState.Normal && R5TimeControl.Scale == 0f,
                "manual=" + (e != null && e.manual) + " state=" + (gm != null ? gm.CurrentState.ToString() : "null")
                + " scale=" + R5TimeControl.Scale + " hud=" + (ui != null && ui.HudVisible));
            if (gm == null || r3 == null || e == null || ui == null || !ui.Active) yield break;
            Check("r1241 labels camera controller", ui.CameraCtrl != null, "");
            if (ui.CameraCtrl == null) yield break;

            // 布置道路与建筑
            e.funds = 9999; e.stock = 200; r3.SyncHud();
            roadRects.Clear();
            BuildingData roadData = r3.DataFor("road", false);
            int rx = -1, ry = -1;
            if (roadData != null)
            {
                for (int y = 44; y <= 68 && rx < 0; y++)
                {
                    for (int x = 20; x <= 42; x++)
                    {
                        if (x + roadData.width > e.w || y + roadData.height > e.h) continue;
                        if (!F9RectTouchesPlaza(x, y, roadData.width, roadData.height)) continue;
                        if (!r3.CanPlaceBuilding(roadData, x, y)) continue;
                        rx = x; ry = y; break;
                    }
                }
            }
            int roadUid = rx >= 0 ? TrySpawn("road", rx, ry) : -1;
            e.EnsureComputed();
            ExtendRoads(3);
            e.EnsureComputed();
            List<RectInt> acc = BAccessibleRoads(e);
            Check("r1241 labels roads", roadData != null && roadUid > 0 && acc.Count > 0,
                "road=" + rx + "," + ry + " uid=" + roadUid + " accessible=" + acc.Count + " totalRoads=" + CountRoads());
            if (roadData == null || acc.Count == 0) yield break;
            int hutUid = BPlaceAdj(r3, e, acc, "harbor_hut", true);
            int farmUid = BPlaceAdj(r3, e, acc, "farm", true);
            int stallUid = BPlaceAdj(r3, e, acc, "stall", true);
            int siteUid = BPlaceAdj(r3, e, acc, "harbor_hut", false);
            if (siteUid < 0) siteUid = BPlaceAdj(r3, e, BAccessibleRoads(e), "garden_cabin", false);
            r3.SyncAllVisuals();
            e.EnsureComputed();
            yield return WaitReal(0.4f);
            yield return WaitFrames(2);
            ui = R5MobileUI.Instance;
            ui.touch.InjectMode = true;
            ER3Building hutB = hutUid > 0 && e.by_uid.ContainsKey(hutUid) ? e.by_uid[hutUid] : null;
            ER3Building farmB = farmUid > 0 && e.by_uid.ContainsKey(farmUid) ? e.by_uid[farmUid] : null;
            ER3Building stallB = stallUid > 0 && e.by_uid.ContainsKey(stallUid) ? e.by_uid[stallUid] : null;
            ER3Building siteB = siteUid > 0 && e.by_uid.ContainsKey(siteUid) ? e.by_uid[siteUid] : null;
            Check("r1241 labels spawned buildings", hutB != null && farmB != null && stallB != null && siteB != null
                && hutB.state == 1 && farmB.state == 1 && stallB.state == 1 && siteB.state == 0 && farmB.crop_phase == 0 && siteB.build_stages >= 1,
                "uids=" + hutUid + "," + farmUid + "," + stallUid + "," + siteUid
                + " states=" + (hutB != null ? hutB.state : -1) + "," + (farmB != null ? farmB.state : -1) + "," + (stallB != null ? stallB.state : -1) + "," + (siteB != null ? siteB.state : -1)
                + " farmCrop=" + (farmB != null ? farmB.crop + "/" + farmB.crop_phase : "?") + " siteStages=" + (siteB != null ? siteB.build_stages : -1));
            if (hutB == null || farmB == null || stallB == null || siteB == null) yield break;

            var rows = new List<Dictionary<string, object>>();
            var cols = new[] { "case", "uid", "bid", "title", "status", "info", "buff", "crops", "label_x", "label_y", "label_w", "label_h",
                "anchor_x", "anchor_y", "clamp_ok", "hit_blocked", "png" };
            bool buffAny = false, infoAny = false;
            string buffSample = "";

            // 1) 普通建筑：单点打开标注
            Dictionary<string, object> msHut = e.ManualStateOf(hutUid);
            Check("r1241 labels house has no direct action", hutB.state == 1 && J.Str(msHut, "action", "") == "none",
                "action=" + J.Str(msHut, "action", "") + " label=" + J.Str(msHut, "label", ""));
            if (ui.detail.IsOpen) { ui.detail.Close(); yield return WaitReal(0.15f); }
            yield return R1241P1TapUid(hutUid, 0.35f);
            bool houseOpen = ui.detail.IsOpen && ui.detail.Uid == hutUid;
            string houseTitle = R1241P1DetailField(ui.detail, "title");
            string houseStatus = R1241P1DetailField(ui.detail, "chipText");
            string houseInfo = R1241P1DetailField(ui.detail, "infoText");
            string houseBuff = R1241P1DetailField(ui.detail, "buffText");
            Check("r1241 labels tap normal building opens label", r1241P1TapOk && houseOpen && ui.detail.PanelAnim >= 0.999f,
                "tap=" + r1241P1TapOk + ":" + r1241P1TapWhy + " open=" + houseOpen + " uid=" + ui.detail.Uid + " anim=" + ui.detail.PanelAnim.ToString("0.00", R1241P1Inv));
            if (houseOpen)
            {
                Check("r1241 labels house title is building name", R1241P1TitleMatches(houseTitle, "harbor_hut", ui.detail.LastDetail),
                    "title=" + houseTitle + " unlock=" + R5Data.UnlockName("harbor_hut"));
                TextMeshProUGUI titleTmp = R1236Field(ui.detail, "title") as TextMeshProUGUI;
                Transform fill = ui.detail.Panel != null ? ui.detail.Panel.Find("Fill") : null;
                Image fillImg = fill != null ? fill.GetComponent<Image>() : null;
                bool titleRaycast = titleTmp != null && titleTmp.raycastTarget;
                bool fillRaycast = fillImg != null && fillImg.raycastTarget;
                string hit; bool blocked = R1241P1LabelHitBlocked(out hit);
                R5DragScroll oldScroll = ui.detail.Panel != null ? ui.detail.Panel.GetComponentInChildren<R5DragScroll>(true) : null;
                Transform oldRow = ui.detail.Panel != null ? ui.detail.Panel.Find("Row_decor_note") : null;
                Check("r1241 labels label does not block taps", !blocked && !fillRaycast && !titleRaycast && oldScroll == null && oldRow == null,
                    "hit=" + hit + " fillRaycast=" + fillRaycast + " titleRaycast=" + titleRaycast + " dragScroll=" + (oldScroll != null) + " oldRow=" + (oldRow != null));
                rows.Add(R1241P1OpenRow("house", hutUid, "harbor_hut", "label_house.png", blocked));
                if (houseBuff.Length > 0 && !buffAny) { buffAny = true; buffSample = "house:" + houseBuff.Replace("\n", " / "); }
                if (houseInfo.Length > 0) infoAny = true;
                yield return R124ShotPng("label_house.png", 1280, 720);

                // 2) 跟随镜头平移
                Rect r0;
                bool has0 = R1241P1LabelRect(out r0);
                Vector2 c0 = has0 ? r0.center : Vector2.zero;
                Vector2 a0; bool hasA0 = R1241P1AnchorSafe(hutUid, out a0);
                Vector2 cam0 = ui.CameraCtrl != null ? ui.CameraCtrl.ExternalPosition : Vector2.zero;
                bool followOk = false; float followErr = 999f;
                if (has0 && hasA0)
                {
                    ui.CameraCtrl.ExternalPanByWorld(new Vector3(0.35f, 0.18f, 0f));
                    yield return WaitFrames(3);
                    yield return WaitReal(0.1f);
                    Rect r1; bool has1 = R1241P1LabelRect(out r1);
                    Vector2 a1; bool hasA1 = R1241P1AnchorSafe(hutUid, out a1);
                    float u = ui.Meta.u, edge = 8f * u;
                    bool unclamped = has1 && hasA1 && a1.x > edge + r1.width * 0.5f + 2f && a1.x < ui.Meta.W - edge - r1.width * 0.5f - 2f
                        && a1.y > edge + 2f && a1.y < ui.Meta.H - edge - r1.height - 2f;
                    if (has1 && hasA1)
                    {
                        float dlx = r1.center.x - c0.x, dly = r1.center.y - c0.y;
                        float dax = a1.x - a0.x, day = a1.y - a0.y;
                        followErr = Mathf.Sqrt((dlx - dax) * (dlx - dax) + (dly - day) * (dly - day));
                        bool moved = Vector2.Distance(ui.CameraCtrl.ExternalPosition, cam0) > 0.01f;
                        followOk = moved && unclamped && followErr < 2.0f && ui.detail.IsOpen && ui.detail.Uid == hutUid;
                        Check("r1241 labels follows building on pan", followOk,
                            "camMoved=" + moved + " unclamped=" + unclamped + " labelΔ=" + R1241P1F(dlx) + "," + R1241P1F(dly)
                            + " anchorΔ=" + R1241P1F(dax) + "," + R1241P1F(day) + " err=" + R1241P1F(followErr, "0.00"));
                    }
                }
                if (!followOk) Check("r1241 labels follows building on pan", false, "no initial rect " + has0 + " anchor=" + hasA0);
                {
                    string hit2; bool blocked2 = R1241P1LabelHitBlocked(out hit2);
                    Rect rp; bool hp = R1241P1LabelRect(out rp);
                    float W = ui.Meta.W, H = ui.Meta.H;
                    bool inside = hp && rp.xMin >= -0.5f && rp.yMin >= -0.5f && rp.xMax <= W + 0.5f && rp.yMax <= H + 0.5f;
                    Check("r1241 labels label inside safe area after pan", inside, "rect=" + rp);
                    rows.Add(R1241P1OpenRow("shifted", hutUid, "harbor_hut", "label_shifted.png", blocked2));
                    yield return R124ShotPng("label_shifted.png", 1280, 720);
                }

                // 3) 屏幕边缘钳制
                {
                    Rect rr; bool hr = R1241P1LabelRect(out rr);
                    Vector2 aa; bool ha = R1241P1AnchorSafe(hutUid, out aa);
                    float u = ui.Meta.u, edge = 8f * u;
                    if (hr && ha)
                    {
                        float w = rr.width, h = rr.height;
                        float target = edge + w * 0.5f - 30f * u;
                        // 测一次平移换算
                        Vector2 s0, s1;
                        bool okS = R1241P1AnchorSafe(hutUid, out s0);
                        Vector2 camS0 = ui.CameraCtrl.ExternalPosition;
                        float ppm = 0f;
                        ui.CameraCtrl.ExternalPanByWorld(new Vector3(0.5f, 0f, 0f));
                        yield return WaitFrames(2);
                        if (okS && R1241P1AnchorSafe(hutUid, out s1)) ppm = (s1.x - s0.x) / 0.5f;
                        for (int k = 0; k < 5; k++)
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
                        bool leftClamp = hre && Mathf.Abs(re.xMin - edge) <= 1.5f;
                        bool insideE = hre && re.xMin >= -0.5f && re.yMin >= -0.5f && re.xMax <= ui.Meta.W + 0.5f && re.yMax <= ui.Meta.H + 0.5f;
                        Check("r1241 labels clamps at screen edge", clamped && leftClamp && insideE && ui.detail.IsOpen,
                            "anchorX=" + R1241P1F(ae.x) + " rectXMin=" + (hre ? R1241P1F(re.xMin) : "?") + " edge=" + R1241P1F(edge) + " w=" + R1241P1F(w)
                            + " clamped=" + clamped + " left=" + leftClamp + " inside=" + insideE + " camMoved=" + (Vector2.Distance(ui.CameraCtrl.ExternalPosition, camS0) > 0.01f));
                        string hitE; bool blockedE = R1241P1LabelHitBlocked(out hitE);
                        rows.Add(R1241P1OpenRow("edge", hutUid, "harbor_hut", "label_edge.png", blockedE));
                        yield return R124ShotPng("label_edge.png", 1280, 720);
                    }
                    else Check("r1241 labels clamps at screen edge", false, "no rect");
                }

                // 4) 点空地关闭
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
                        yield return WaitReal(0.15f);
                    }
                    bool closed = !ui.detail.IsOpen && (ui.detail.Panel == null || !ui.detail.Panel.gameObject.activeInHierarchy);
                    Check("r1241 labels ground tap closes label", gotBlank && closed, "blank=" + gotBlank + " open=" + ui.detail.IsOpen);
                    rows.Add(R1241P1ClosedRow("closed", "label_closed.png"));
                    yield return R124ShotPng("label_closed.png", 1280, 720);
                }
            }

            // 5) 农田：空闲点开作物条，点作物条播种，标题变作物名
            yield return R123PanToCell(farmB.x, farmB.y, farmB.w, farmB.h, null, 3f);
            yield return WaitFrames(2);
            yield return WaitReal(0.15f);
            {
                Dictionary<string, object> msBefore = e.ManualStateOf(farmUid);
                if (ui.detail.IsOpen) { ui.detail.Close(); yield return WaitReal(0.15f); }
                yield return R1241P1TapUid(farmUid, 0.35f);
                bool idleOpen = ui.detail.IsOpen && ui.detail.Uid == farmUid;
                string farmName = R1241P1DetailField(ui.detail, "title");
                string farmStatusIdle = R1241P1DetailField(ui.detail, "chipText");
                string farmInfoIdle = R1241P1DetailField(ui.detail, "infoText");
                string farmBuffIdle = R1241P1DetailField(ui.detail, "buffText");
                List<string> idleCrops = R1241P1CropIds();
                Check("r1241 labels farm idle tap opens crops row", r1241P1TapOk && idleOpen && J.Str(msBefore, "action", "") == "plant"
                    && idleCrops.Count >= 1 && R1241P1TitleMatches(farmName, "farm", ui.detail.LastDetail),
                    "tap=" + r1241P1TapOk + ":" + r1241P1TapWhy + " open=" + idleOpen + " action=" + J.Str(msBefore, "action", "")
                    + " crops=" + R1241P1Join(idleCrops, "|") + " title=" + farmName);
                if (farmBuffIdle.Length > 0 && !buffAny) { buffAny = true; buffSample = "farm:" + farmBuffIdle.Replace("\n", " / "); }
                if (idleOpen)
                {
                    string hitIdle; bool blockedIdle = R1241P1LabelHitBlocked(out hitIdle);
                    rows.Add(R1241P1OpenRow("farm_idle", farmUid, "farm", "label_farm_idle.png", blockedIdle));
                    yield return R124ShotPng("label_farm_idle.png", 1280, 720);

                    // 选一个与当前不同的作物（没有则选第 0 个）
                    int pickIdx = 0; string picked = idleCrops.Count > 0 ? idleCrops[0] : "";
                    string curCrop = farmB.crop ?? "";
                    if (idleCrops.Count > 1)
                    {
                        for (int i = 0; i < idleCrops.Count; i++)
                            if (idleCrops[i] != curCrop) { pickIdx = i; picked = idleCrops[i]; break; }
                    }
                    Vector2 chipC = Vector2.zero; string chipId = "";
                    bool gotChip = !string.IsNullOrEmpty(picked) && ui.detail.TryGetCropCenterSafe(pickIdx, out chipC, out chipId);
                    if (gotChip && !string.IsNullOrEmpty(chipId)) picked = chipId;
                    bool chipClicked = false;
                    if (gotChip)
                    {
                        chipClicked = ClickSafe("r1241-crop-" + chipId, chipC);
                        yield return WaitReal(0.4f);
                    }
                    ER3Building farmNow = e.by_uid.ContainsKey(farmUid) ? e.by_uid[farmUid] : null;
                    string expectCrop = R1241P1CropName(ui.detail.LastDetail, picked);
                    string growTitle = R1241P1DetailField(ui.detail, "title");
                    string growStatus = R1241P1DetailField(ui.detail, "chipText");
                    string growInfo = R1241P1DetailField(ui.detail, "infoText");
                    string growBuff = R1241P1DetailField(ui.detail, "buffText");
                    string toast = ui.LastToast ?? "";
                    bool planted = farmNow != null && farmNow.crop == picked && farmNow.crop_phase == 1;
                    Check("r1241 labels crop chip switches and plants", gotChip && chipClicked && planted && toast.Contains("播种") && ui.detail.IsOpen && ui.detail.Uid == farmUid,
                        "chip=" + gotChip + " clicked=" + chipClicked + " crop=" + (farmNow != null ? farmNow.crop + "/" + farmNow.crop_phase : "?")
                        + " picked=" + picked + " toast=" + toast);
                    Check("r1241 labels growing farm title is crop name", planted && growTitle == expectCrop && growStatus == "生长中" && growInfo.Contains("生长"),
                        "title=" + growTitle + " expect=" + expectCrop + " status=" + growStatus + " info=" + growInfo);
                    if (growBuff.Length > 0 && !buffAny) { buffAny = true; buffSample = "farmGrow:" + growBuff.Replace("\n", " / "); }
                    if (growInfo.Length > 0) infoAny = true;
                    string hitGrow; bool blockedGrow = R1241P1LabelHitBlocked(out hitGrow);
                    rows.Add(R1241P1OpenRow("farm_growing", farmUid, "farm", "label_farm.png", blockedGrow));
                    yield return R124ShotPng("label_farm.png", 1280, 720);

                    // 6) 切换目标：农田标注开着时点住宅
                    yield return R123PanToCell(hutB.x, hutB.y, hutB.w, hutB.h, null, 3f);
                    yield return WaitFrames(2);
                    yield return WaitReal(0.15f);
                    bool wasOpen = ui.detail.IsOpen && ui.detail.Uid == farmUid;
                    yield return R1241P1TapUid(hutUid, 0.4f);
                    string switchTitle = R1241P1DetailField(ui.detail, "title");
                    int roots = R1241P1ActiveLabelRoots();
                    List<string> afterCrops = R1241P1CropIds();
                    Check("r1241 labels switch target replaces label", wasOpen && r1241P1TapOk && ui.detail.IsOpen && ui.detail.Uid == hutUid
                        && R1241P1TitleMatches(switchTitle, "harbor_hut", ui.detail.LastDetail) && roots == 1 && afterCrops.Count == 0,
                        "wasOpen=" + wasOpen + " tap=" + r1241P1TapOk + ":" + r1241P1TapWhy + " uid=" + ui.detail.Uid + " title=" + switchTitle
                        + " roots=" + roots + " crops=" + afterCrops.Count);
                    string hitSw; bool blockedSw = R1241P1LabelHitBlocked(out hitSw);
                    rows.Add(R1241P1OpenRow("switch", hutUid, "harbor_hut", "label_switch.png", blockedSw));
                    yield return R124ShotPng("label_switch.png", 1280, 720);
                    if (ui.detail.IsOpen) { ui.detail.Close(); yield return WaitReal(0.15f); }
                }
            }

            // 7) 商店：直接点一次补货，再点打开标注（营业中/待收），不增加点击
            yield return R123PanToCell(stallB.x, stallB.y, stallB.w, stallB.h, null, 3f);
            yield return WaitFrames(2);
            yield return WaitReal(0.15f);
            {
                if (ui.detail.IsOpen) { ui.detail.Close(); yield return WaitReal(0.15f); }
                ER3Building stallNow = e.by_uid.ContainsKey(stallUid) ? e.by_uid[stallUid] : null;
                if (stallNow == null) { Check("r1241 labels stall present", false, ""); }
                else
                {
                    if (stallNow.shop_phase != 0)
                    {
                        // 若已离开需补货状态，用引擎回到 phase 0
                        stallNow.shop_phase = 0;
                        e.EnsureComputed();
                    }
                    int ph0 = stallNow.shop_phase;
                    double stock0 = e.stock;
                    yield return R1241P1TapUid(stallUid, 0.4f);
                    ER3Building stallAfter = e.by_uid[stallUid];
                    bool restockOk = r1241P1TapOk && ph0 == 0 && stallAfter.shop_phase == 1 && e.stock < stock0 - 1e-6 && !ui.detail.IsOpen;
                    Check("r1241 labels shop direct tap restocks without extra click", restockOk,
                        "tap=" + r1241P1TapOk + ":" + r1241P1TapWhy + " phase=" + ph0 + "->" + stallAfter.shop_phase + " stock=" + stock0.ToString("0.##", R1241P1Inv)
                        + "->" + e.stock.ToString("0.##", R1241P1Inv) + " detailOpen=" + ui.detail.IsOpen + " toast=" + ui.LastToast);
                    // 让营业推进几秒累计待收，再点开标注
                    for (int k = 0; k < 4 && e.by_uid[stallUid].shop_phase == 1; k++) { e.Run(1); e.EnsureComputed(); }
                    yield return WaitFrames(2);
                    ER3Building stallPre = e.by_uid[stallUid];
                    string how = "tap";
                    if (stallPre.shop_phase == 1 && J.Str(e.ManualStateOf(stallUid), "action", "") == "none")
                    {
                        yield return R1241P1TapUid(stallUid, 0.35f);
                    }
                    else
                    {
                        how = "longpress";
                        yield return R1241P1LongPressUid(stallUid, 0.75f);
                    }
                    bool shopOpen = ui.detail.IsOpen && ui.detail.Uid == stallUid;
                    string shopTitle = R1241P1DetailField(ui.detail, "title");
                    string shopStatus = R1241P1DetailField(ui.detail, "chipText");
                    string shopInfo = R1241P1DetailField(ui.detail, "infoText");
                    string shopBuff = R1241P1DetailField(ui.detail, "buffText");
                    Check("r1241 labels shop label shows status", shopOpen && R1241P1TitleMatches(shopTitle, "stall", ui.detail.LastDetail) && !string.IsNullOrEmpty(shopStatus),
                        "how=" + how + " open=" + shopOpen + " uid=" + ui.detail.Uid + " title=" + shopTitle + " status=" + shopStatus + " info=" + shopInfo
                        + " phase=" + (e.by_uid.ContainsKey(stallUid) ? e.by_uid[stallUid].shop_phase : -1));
                    if (shopBuff.Length > 0 && !buffAny) { buffAny = true; buffSample = "stall:" + shopBuff.Replace("\n", " / "); }
                    if (shopInfo.Length > 0) infoAny = true;
                    string hitShop; bool blockedShop = R1241P1LabelHitBlocked(out hitShop);
                    rows.Add(R1241P1OpenRow("shop", stallUid, "stall", "label_shop.png", blockedShop));
                    yield return R124ShotPng("label_shop.png", 1280, 720);
                    if (ui.detail.IsOpen) { ui.detail.Close(); yield return WaitReal(0.15f); }
                }
            }

            // 8) 工地：长按看标注（无阶段文字），单击推进一段且无顶部阶段/完成提示
            yield return R123PanToCell(siteB.x, siteB.y, siteB.w, siteB.h, null, 3f);
            yield return WaitFrames(2);
            yield return WaitReal(0.15f);
            {
                if (ui.detail.IsOpen) { ui.detail.Close(); yield return WaitReal(0.15f); }
                yield return R1241P1LongPressUid(siteUid, 0.75f);
                bool siteOpen = ui.detail.IsOpen && ui.detail.Uid == siteUid;
                string siteTitle = R1241P1DetailField(ui.detail, "title");
                string siteStatus = R1241P1DetailField(ui.detail, "chipText");
                string siteInfo = R1241P1DetailField(ui.detail, "infoText");
                string siteBuff = R1241P1DetailField(ui.detail, "buffText");
                bool noStageText = !siteTitle.Contains("施工") && !siteStatus.Contains("施工") && !siteInfo.Contains("施工")
                    && !siteTitle.Contains("阶段") && !siteStatus.Contains("阶段");
                Check("r1241 labels construction label hides stage text", siteOpen && R1241P1TitleMatches(siteTitle, siteB.bid, ui.detail.LastDetail)
                    && siteStatus == "" && siteInfo == "" && noStageText && !string.IsNullOrEmpty(siteBuff),
                    "open=" + siteOpen + " tap=" + r1241P1TapOk + ":" + r1241P1TapWhy + " title=" + siteTitle + " status=" + siteStatus + " info=" + siteInfo + " buff=" + siteBuff);
                if (siteBuff.Length > 0 && !buffAny) { buffAny = true; buffSample = "site:" + siteBuff.Replace("\n", " / "); }
                string hitSite; bool blockedSite = R1241P1LabelHitBlocked(out hitSite);
                rows.Add(R1241P1OpenRow("site", siteUid, siteB.bid, "label_site.png", blockedSite));
                yield return R124ShotPng("label_site.png", 1280, 720);

                // 标注保持打开时直接点工地：一次点击推进一段
                int sb = siteB.build_stage, stages = siteB.build_stages;
                int toastN = ui.ToastLog.Count;
                string toastBefore = ui.LastToast ?? "";
                string reasonBefore = ui.statusOverlay != null ? (ui.statusOverlay.LastReasonText ?? "") : "";
                bool openBefore = ui.detail.IsOpen && ui.detail.Uid == siteUid;
                yield return R1241P1TapUid(siteUid, 0.5f);
                ER3Building siteAfter = e.by_uid.ContainsKey(siteUid) ? e.by_uid[siteUid] : null;
                int expectStage = Mathf.Min(stages, sb + 1);
                bool advanced = r1241P1TapOk && siteAfter != null && siteAfter.build_stage == expectStage
                    && (expectStage < stages ? siteAfter.state == 0 : siteAfter.state == 1);
                bool stageToast = false;
                var newToasts = new List<string>();
                for (int i = toastN; i < ui.ToastLog.Count; i++)
                {
                    string tt = ui.ToastLog[i] ?? "";
                    newToasts.Add(tt);
                    if (tt.Contains("施工") || tt.Contains("阶段") || tt.Contains("完工") || tt.Contains("/")) stageToast = true;
                }
                string toastAfter = ui.LastToast ?? "";
                string reasonAfter = ui.statusOverlay != null ? (ui.statusOverlay.LastReasonText ?? "") : "";
                if (toastAfter != toastBefore && (toastAfter.Contains("施工") || toastAfter.Contains("阶段") || toastAfter.Contains("完工"))) stageToast = true;
                if (reasonAfter != reasonBefore && (reasonAfter.Contains("施工") || reasonAfter.Contains("阶段"))) stageToast = true;
                bool labelStillOpen = ui.detail.IsOpen && ui.detail.Uid == siteUid;
                Check("r1241 labels direct tap advances site once without stage toast", advanced && !stageToast && labelStillOpen && openBefore,
                    "tap=" + r1241P1TapOk + ":" + r1241P1TapWhy + " stage=" + sb + "->" + (siteAfter != null ? siteAfter.build_stage : -1) + "/" + stages
                    + " state=" + (siteAfter != null ? siteAfter.state : -1) + " newToasts=" + R1241P1Join(newToasts, "|")
                    + " reason=" + reasonBefore + "->" + reasonAfter + " labelOpen=" + labelStillOpen + " hit=" + (siteAfter != null ? "ok" : "null"));
                string hitTap; bool blockedTap = R1241P1LabelHitBlocked(out hitTap);
                Dictionary<string, object> drow = R1241P1OpenRow("direct_advance", siteUid, siteB.bid, "label_site_after_tap.png", blockedTap);
                drow["status"] = "stage " + sb + "->" + (siteAfter != null ? siteAfter.build_stage : -1) + "/" + stages;
                drow["info"] = newToasts.Count > 0 ? R1241P1Join(newToasts, "|") : "(no toast)";
                rows.Add(drow);
                yield return R124ShotPng("label_site_after_tap.png", 1280, 720);
                if (ui.detail.IsOpen) { ui.detail.Close(); yield return WaitReal(0.15f); }
                Check("r1241 labels close leaves no label root", !ui.detail.IsOpen && R1241P1ActiveLabelRoots() == 0,
                    "open=" + ui.detail.IsOpen + " roots=" + R1241P1ActiveLabelRoots());
            }

            Check("r1241 labels buff text present", buffAny, buffSample);
            Check("r1241 labels info text present", infoAny, "infoAny=" + infoAny);
            WriteR124Csv("label_cases.csv", cols, rows);
            Debug.Log("[R1241Labels] done rows=" + rows.Count + " buffAny=" + buffAny + " infoAny=" + infoAny);
        }
    }
}
