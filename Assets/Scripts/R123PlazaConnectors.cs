// R123PlazaConnectors.cs
using System.Collections.Generic;
using UnityEngine;

/// <summary>喷泉广场与相邻道路之间的石铺过渡片（仅视觉，不占格、不改连通）。</summary>
public static class R123PlazaConnectors
{
    public const int SortingOrder = -1010;
    public static bool Legacy;

    private const int LegacyRows = 6;
    private const float InnerTuck = 0.05f;
    private const float OuterTuck = 0.14f;
    private const float LegacyMaxGap = 0.24f;
    private const float RimScale = 0.94f;      // 实测蓝环外缘0.896，不透明边≥0.967
    private const float MinRimScale = 0.91f;
    private const float StepCells = 0.5f;

    private static GameObject root;
    private static Mesh mesh;
    private static Material mat;
    private static MeshRenderer mr;
    private static readonly HashSet<long> covered = new HashSet<long>();
    private static readonly List<Vector2> testVerts = new List<Vector2>();
    private static readonly List<int> testTris = new List<int>();

    public static int LastSides { get; private set; }
    public static int LastExpectedSides { get; private set; }
    public static int LastCoveredSides { get; private set; }

    public static bool CoversSide(int x, int y, int side)
    {
        return covered.Contains(Key(x, y, side));
    }

    public static bool ContainsWorld(Vector3 p)
    {
        const float eps = 1e-6f;
        var pt = new Vector2(p.x, p.y);
        for (int i = 0; i + 2 < testTris.Count; i += 3)
        {
            Vector2 a = testVerts[testTris[i]], b = testVerts[testTris[i + 1]], c = testVerts[testTris[i + 2]];
            float d1 = (pt.x - b.x) * (a.y - b.y) - (a.x - b.x) * (pt.y - b.y);
            float d2 = (pt.x - c.x) * (b.y - c.y) - (b.x - c.x) * (pt.y - c.y);
            float d3 = (pt.x - a.x) * (c.y - a.y) - (c.x - a.x) * (pt.y - a.y);
            bool neg = d1 < -eps || d2 < -eps || d3 < -eps;
            bool pos = d1 > eps || d2 > eps || d3 > eps;
            if (!(neg && pos)) return true;
        }
        return false;
    }

    private static long Key(int x, int y, int side)
    {
        return ((long)(x + 1024) << 24) | ((long)(y + 1024) << 12) | (long)side;
    }

    public static void RefreshAll()
    {
        if (!(R57LabRuntime.IsEnabled || R6Integration.TownActive)) { Debug.Log("[R123Plaza] skipped inactive"); return; }
        BuildManager bm = BuildManager.Instance;
        GridSystem grid = bm != null ? bm.GetGrid() : null;
        if (bm == null || grid == null || bm.buildingParent == null) return;
        if (!R55PlazaVisual.TryPlazaEllipse(grid, out Vector3 center, out float ea, out float eb))
        {
            Debug.Log("[R123Plaza] no ellipse active=" + R55PlazaVisual.ActiveCount + " hidden=" + R55PlazaVisual.Hidden);
            Clear();
            return;
        }
        if (!EnsureRoot()) return;

        Vector3 o = grid.GetWorldPosition(0, 0);
        Vector3 ax = grid.GetWorldPosition(1, 0) - o;
        Vector3 ay = grid.GetWorldPosition(0, 1) - o;
        ApplyGrid(mat, o, ax, ay, grid);
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var uvs2 = new List<Vector2>();
        var cols = new List<Color>();
        var tris = new List<int>();
        int layer = 0;
        bool hasLayer = false;
        int roadsN = 0, bldN = 0, addN = 0, expected = 0, coverFail = 0;
        covered.Clear();

        foreach (BuildingInstance bi in bm.buildingParent.GetComponentsInChildren<BuildingInstance>(true))
        {
            if (bi == null) continue;
            BuildingData d = bi.GetBuildingData();
            if (d == null) continue;
            bool isRoad = d.buildingType == BuildingType.Road;
            if (isRoad && d.name == "r55_boardwalk_2x2") continue;
            if (!isRoad && (Legacy || d == bm.FountainBuildingData || d.buildingType == BuildingType.Road)) continue;
            if (isRoad) roadsN++; else bldN++;
            grid.GetXY(bi.transform.position, out int x, out int y);
            SpriteRenderer sr = bi.GetComponent<SpriteRenderer>();
            bool[] sideOk = new bool[4];
            bool[] face = new bool[4];
            for (int s = 0; s < 4; s++)
            {
                if (SideHasRoad(grid, x, y, d.width, d.height, s)) continue;
                if (Legacy)
                {
                    if (!AddSideLegacy(grid, o, ax, ay, x, y, d.width, d.height, s, center, ea, eb, verts, uvs, uvs2, cols, tris)) continue;
                    sideOk[s] = true;
                    expected++; addN++;
                    covered.Add(Key(x, y, s));
                }
                else
                {
                    if (!SideFacesPlaza(grid, o, ax, ay, x, y, d.width, d.height, s, center, ea, eb, isRoad)) continue;
                    face[s] = true;
                    expected++;
                }
            }
            if (!Legacy)
            {
                for (int s = 0; s < 4; s++)
                {
                    if (!face[s]) continue;
                    if (AddSideNew(grid, o, ax, ay, x, y, d.width, d.height, s, face, center, ea, eb, verts, uvs, uvs2, cols, tris))
                    {
                        sideOk[s] = true;
                        addN++;
                        covered.Add(Key(x, y, s));
                    }
                    else coverFail++;
                }
            }
            if (!hasLayer && sr != null)
            {
                for (int s = 0; s < 4; s++)
                    if (sideOk[s]) { layer = sr.sortingLayerID; hasLayer = true; break; }
            }
        }
        LastSides = addN;
        LastExpectedSides = expected;
        LastCoveredSides = addN;
        Debug.Log("[R123Plaza] roads=" + roadsN + " blds=" + bldN + " expected=" + expected + " sides=" + addN + " fail=" + coverFail
            + " verts=" + verts.Count + " layer=" + hasLayer + " legacy=" + Legacy
            + " ellipse=" + center.x.ToString("0.00") + "," + center.y.ToString("0.00") + "/" + ea.ToString("0.00") + "," + eb.ToString("0.00"));
        if (verts.Count == 0) { Clear(); return; }
        if (!hasLayer) { Clear(); return; }

        mesh.Clear();
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetUVs(1, uvs2);
        mesh.SetColors(cols);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();
        mr.sortingLayerID = layer;
        mr.sortingOrder = SortingOrder;
        mr.enabled = true;
        testVerts.Clear();
        testTris.Clear();
        for (int i = 0; i < verts.Count; i++) testVerts.Add(new Vector2(verts[i].x, verts[i].y));
        testTris.AddRange(tris);
    }

    private static void Clear()
    {
        if (root != null) Object.Destroy(root);
        root = null;
        mr = null;
        LastSides = 0;
        LastExpectedSides = 0;
        LastCoveredSides = 0;
        covered.Clear();
        testVerts.Clear();
        testTris.Clear();
    }

    private static bool EnsureRoot()
    {
        if (mat == null)
        {
            Shader sh = Resources.Load<Shader>("Shaders/R123Paving");
            Texture2D surface = Resources.Load<Texture2D>("R57/Textures/road_ivory");
            if (sh == null || surface == null)
            {
                Debug.LogWarning("[R123Plaza] missing shader=" + (sh == null) + " surface=" + (surface == null));
                return false;
            }
            mat = new Material(sh)
            {
                name = "R123PlazaPaving",
                hideFlags = HideFlags.HideAndDontSave
            };
            mat.SetTexture("_SurfaceTex", surface);
            mat.SetFloat("_TileU", 8f);
            mat.SetFloat("_TileV", 8f);
        }
        if (root == null || mr == null)
        {
            root = new GameObject("R123PlazaConnectors");
            root.transform.position = Vector3.zero;
            root.transform.rotation = Quaternion.identity;
            MeshFilter mf = root.AddComponent<MeshFilter>();
            mr = root.AddComponent<MeshRenderer>();
            mesh = new Mesh { name = "R123PlazaPaving", hideFlags = HideFlags.HideAndDontSave };
            mf.sharedMesh = mesh;
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }
        return true;
    }

    private static void ApplyGrid(Material m, Vector3 o, Vector3 ax, Vector3 ay, GridSystem grid)
    {
        const float k = 0.70710678f, k2 = 1.41421356f;
        float lx0 = k * o.x + k2 * o.y;
        float ly0 = k2 * o.y - k * o.x;
        float stepX = Mathf.Abs(k * ax.x + k2 * ax.y);
        float stepY = Mathf.Abs(k2 * ay.y - k * ay.x);
        float cell = 0.5f * (stepX + stepY);
        if (cell < 1e-5f) cell = grid != null ? grid.cellSize : 0.2f;
        m.SetVector("_GridOrigin", new Vector4(lx0, ly0, 0f, 0f));
        m.SetFloat("_CellSize", cell);
    }

    private static bool IsPlazaCell(GridSystem grid, int cx, int cy)
    {
        if (FountainZone.IsPlazaCell(cx, cy)) return true;
        return grid.GetGridObject(cx, cy) != null && R55PlazaVisual.IsCellInPlaza(grid, cx, cy);
    }

    private static bool IsRoadCell(GridSystem grid, int cx, int cy)
    {
        GridObject go = grid.GetGridObject(cx, cy);
        PlacedObject po = go != null ? go.GetPlacedObject() : null;
        BuildingData d = po != null ? po.GetBuildingData() : null;
        return d != null && d.buildingType == BuildingType.Road;
    }

    /// <summary>该边是否贴着其他道路格（道路与道路之间不需要过渡片）。</summary>
    private static bool SideHasRoad(GridSystem grid, int x, int y, int w, int h, int side)
    {
        int n = side == 0 || side == 2 ? h : w;
        for (int i = 0; i < n; i++)
        {
            int cx, cy;
            if (side == 0) { cx = x + w; cy = y + i; }
            else if (side == 1) { cx = x + i; cy = y + h; }
            else if (side == 2) { cx = x - 1; cy = y + i; }
            else { cx = x + i; cy = y - 1; }
            if (IsRoadCell(grid, cx, cy)) return true;
        }
        return false;
    }

    private static void AcrossCell(int x, int y, int w, int h, int side, int i, out int cx, out int cy)
    {
        if (side == 0) { cx = x + w; cy = y + i; }
        else if (side == 1) { cx = x + i; cy = y + h; }
        else if (side == 2) { cx = x - 1; cy = y + i; }
        else { cx = x + i; cy = y - 1; }
    }

    private static bool SideFacesPlaza(GridSystem grid, Vector3 o, Vector3 ax, Vector3 ay,
        int x, int y, int w, int h, int side, Vector3 center, float ea, float eb, bool allowCornerNear)
    {
        int n = side == 0 || side == 2 ? h : w;
        bool adjPlaza = false, hasBld = false;
        for (int i = 0; i < n; i++)
        {
            int cx, cy;
            AcrossCell(x, y, w, h, side, i, out cx, out cy);
            if (IsPlazaCell(grid, cx, cy)) { adjPlaza = true; continue; }
            GridObject go = grid.GetGridObject(cx, cy);
            PlacedObject po = go != null ? go.GetPlacedObject() : null;
            BuildingData d = po != null ? po.GetBuildingData() : null;
            if (d != null && d.buildingType != BuildingType.Road) hasBld = true;
        }
        if (hasBld) return false;
        if (adjPlaza) return true;
        if (!allowCornerNear) return false;
        Vector3 A, B;
        EdgeEndpoints(o, ax, ay, x, y, w, h, side, out A, out B);
        Vector2 c2 = new Vector2(center.x, center.y);
        Vector2 mid = (new Vector2(A.x, A.y) + new Vector2(B.x, B.y)) * 0.5f;
        Vector2 toC = c2 - mid;
        if (toC.sqrMagnitude < 1e-6f) return true;
        // 只接朝向广场的边，侧边/背边不生成衔片
        if (Vector2.Dot(toC.normalized, SideNormalWorld(side, ax, ay)) < 0.55f) return false;
        // 仅拐角贴边且紧贴描边时允许，避免非相邻道路跨草长出突刺
        if (EllipseDist(mid, c2, ea, eb) > 0.10f) return false;
        for (int k = 0; k < 2; k++)
        {
            int i = k == 0 ? 0 : n - 1;
            int cx, cy;
            AcrossCell(x, y, w, h, side, i, out cx, out cy);
            for (int da = -1; da <= 1; da++)
            {
                for (int dc = -1; dc <= 1; dc++)
                {
                    if (da == 0 && dc == 0) continue;
                    int nx, ny;
                    if (side == 0 || side == 2) { nx = cx + dc; ny = cy + da; }
                    else { nx = cx + da; ny = cy + dc; }
                    if (IsPlazaCell(grid, nx, ny)) return true;
                }
            }
        }
        return false;
    }

    private static float EllipseDist(Vector2 p, Vector2 c, float ea, float eb)
    {
        float dx = (p.x - c.x) / ea, dy = (p.y - c.y) / eb;
        float v = Mathf.Sqrt(dx * dx + dy * dy);
        return v <= 1f ? 0f : (v - 1f) * Mathf.Min(ea, eb);
    }

    private static void EdgeEndpoints(Vector3 o, Vector3 ax, Vector3 ay, int x, int y, int w, int h, int side,
        out Vector3 A, out Vector3 B)
    {
        if (side == 0) { A = W(o, ax, ay, x + w, y); B = W(o, ax, ay, x + w, y + h); }
        else if (side == 1) { A = W(o, ax, ay, x, y + h); B = W(o, ax, ay, x + w, y + h); }
        else if (side == 2) { A = W(o, ax, ay, x, y + h); B = W(o, ax, ay, x, y); }
        else { A = W(o, ax, ay, x + w, y); B = W(o, ax, ay, x, y); }
    }

    private static Vector3 W(Vector3 o, Vector3 ax, Vector3 ay, float gx, float gy)
    {
        return o + ax * gx + ay * gy;
    }

    private static Vector2 SideNormalWorld(int side, Vector3 ax, Vector3 ay)
    {
        Vector3 v;
        if (side == 0) v = ax;
        else if (side == 1) v = ay;
        else if (side == 2) v = -ax;
        else v = -ay;
        return new Vector2(v.x, v.y).normalized;
    }

    /// <summary>该边朝广场方向的单位外法线（世界空间）。</summary>
    private static Vector2 SideOutNormal(Vector3 o, Vector3 ax, Vector3 ay, int x, int y, int w, int h, int side, Vector3 center)
    {
        Vector3 A, B;
        EdgeEndpoints(o, ax, ay, x, y, w, h, side, out A, out B);
        Vector2 a = new Vector2(A.x, A.y), b = new Vector2(B.x, B.y);
        Vector2 e = b - a;
        if (e.sqrMagnitude < 1e-10f) return SideNormalWorld(side, ax, ay);
        e.Normalize();
        Vector2 mid = (a + b) * 0.5f;
        Vector2 toC = new Vector2(center.x, center.y) - mid;
        Vector2 perp = toC - e * Vector2.Dot(toC, e);
        if (perp.sqrMagnitude < 1e-8f) return SideNormalWorld(side, ax, ay);
        return perp.normalized;
    }

    private static bool AddSideNew(GridSystem grid, Vector3 o, Vector3 ax, Vector3 ay, int x, int y, int w, int h, int side,
        bool[] face, Vector3 center, float ea, float eb,
        List<Vector3> verts, List<Vector2> uvs, List<Vector2> uvs2, List<Color> cols, List<int> tris)
    {
        Vector3 A3, B3;
        EdgeEndpoints(o, ax, ay, x, y, w, h, side, out A3, out B3);
        Vector2 cA = new Vector2(A3.x, A3.y), cB = new Vector2(B3.x, B3.y);
        int nCells = (side == 0 || side == 2) ? h : w;
        if (nCells < 1) return false;
        int iMin = -1, iMax = -1;
        for (int i = 0; i < nCells; i++)
        {
            int cx, cy;
            AcrossCell(x, y, w, h, side, i, out cx, out cy);
            if (IsPlazaCell(grid, cx, cy)) { if (iMin < 0) iMin = i; iMax = i; }
        }
        float t0 = iMin >= 0 ? iMin / (float)nCells : 0f;
        float t1 = iMin >= 0 ? (iMax + 1f) / nCells : 1f;
        Vector2 eA = Vector2.Lerp(cA, cB, t0);
        Vector2 eB = Vector2.Lerp(cA, cB, t1);
        if ((eA - eB).sqrMagnitude < 1e-8f) return false;
        Vector2 n = SideOutNormal(o, ax, ay, x, y, w, h, side, center);
        Vector2 inA = eA - n * InnerTuck;
        Vector2 inB = eB - n * InnerTuck;
        // 相邻并接的边共享同一斜接点，接缝合并无双三角
        if (face != null)
        {
            for (int t = 0; t < 4; t++)
            {
                if (t == side || !face[t]) continue;
                Vector3 tA3, tB3;
                EdgeEndpoints(o, ax, ay, x, y, w, h, t, out tA3, out tB3);
                Vector2 tA = new Vector2(tA3.x, tA3.y), tB = new Vector2(tB3.x, tB3.y);
                Vector2 nT = SideOutNormal(o, ax, ay, x, y, w, h, t, center);
                if (t0 <= 0f && ((tA - cA).sqrMagnitude < 1e-6f || (tB - cA).sqrMagnitude < 1e-6f))
                    inA = cA - (n + nT) * (InnerTuck * 2f);
                if (t1 >= 1f && ((tA - cB).sqrMagnitude < 1e-6f || (tB - cB).sqrMagnitude < 1e-6f))
                    inB = cB - (n + nT) * (InnerTuck * 2f);
            }
        }
        float lenCells = (t1 - t0) * nCells;
        if (lenCells < 0.01f) return false;
        int segs = Mathf.Max(4, Mathf.CeilToInt(lenCells / StepCells));
        Vector2 c2 = new Vector2(center.x, center.y);
        float marginN = 0.7f * InnerTuck / Mathf.Max(1e-3f, Mathf.Min(ea, eb));
        int baseIndex = verts.Count;
        for (int i = 0; i <= segs; i++)
        {
            float t = (float)i / segs;
            Vector2 p = Vector2.Lerp(inA, inB, t);
            Vector2 u = new Vector2((p.x - c2.x) / ea, (p.y - c2.y) / eb);
            float r = u.magnitude;
            Vector2 outer = p;
            if (r > 1e-4f)
            {
                float rOut = Mathf.Min(RimScale, r - marginN);
                if (rOut < MinRimScale) rOut = MinRimScale;
                if (rOut >= r - 1e-4f) rOut = Mathf.Max(0.01f, r - 0.02f);
                Vector2 uo = u * (rOut / r);
                outer = new Vector2(c2.x + uo.x * ea, c2.y + uo.y * eb);
            }
            float lat = t * lenCells;
            verts.Add(new Vector3(p.x, p.y, 0f));
            uvs.Add(new Vector2(lat, 0f));
            uvs2.Add(new Vector2(1f, 0f));
            cols.Add(Color.white);
            verts.Add(new Vector3(outer.x, outer.y, 0f));
            uvs.Add(new Vector2(lat, 1f));
            uvs2.Add(new Vector2(1f, 0f));
            cols.Add(Color.white);
        }
        for (int i = 0; i < segs; i++)
        {
            int i0 = baseIndex + i * 2;
            int i1 = i0 + 1;
            int i2 = i0 + 2;
            int i3 = i0 + 3;
            tris.Add(i0); tris.Add(i1); tris.Add(i2);
            tris.Add(i2); tris.Add(i1); tris.Add(i3);
        }
        return true;
    }

    private static bool AddSideLegacy(GridSystem grid, Vector3 o, Vector3 ax, Vector3 ay, int x, int y, int w, int h, int side,
        Vector3 center, float ea, float eb, List<Vector3> verts, List<Vector2> uvs, List<Vector2> uvs2, List<Color> cols, List<int> tris)
    {
        Vector3 A, B;
        EdgeEndpoints(o, ax, ay, x, y, w, h, side, out A, out B);
        Vector2 a2 = new Vector2(A.x, A.y), b2 = new Vector2(B.x, B.y);
        Vector2 e = b2 - a2;
        float half = e.magnitude * 0.5f;
        if (half < 1e-4f) return false;
        e /= (half * 2f);
        Vector2 m = (a2 + b2) * 0.5f;
        Vector2 c2 = new Vector2(center.x, center.y);
        Vector2 d = c2 - m;
        Vector2 perp = d - e * Vector2.Dot(d, e);
        if (perp.magnitude < 1e-3f) return false;
        Vector2 n = perp.normalized;
        float gate;
        if (!RayHitEllipse(m - n * InnerTuck, n, c2, ea, eb, out gate) || (gate > 0f && gate > LegacyMaxGap)) return false;

        int baseIndex = verts.Count;
        for (int col = -1; col <= 1; col++)
        {
            Vector2 inner = m + e * (col * half) - n * InnerTuck;
            float tFar;
            if (!RayHitEllipse(inner, n, c2, ea, eb, out tFar)) return false;
            float ext = tFar > 0f ? tFar : 0f;
            Vector2 outer = inner + n * (ext + OuterTuck);
            for (int r = 0; r <= LegacyRows; r++)
            {
                float t = (float)r / LegacyRows;
                Vector2 p = Vector2.Lerp(inner, outer, t);
                p += e * (col * half * 0.07f * t);
                verts.Add(new Vector3(p.x, p.y, 0f));
                uvs.Add(new Vector2(col, t));
                uvs2.Add(Vector2.zero);
                cols.Add(Color.white);
            }
        }
        int stride = LegacyRows + 1;
        for (int c = 0; c < 2; c++)
        {
            for (int r = 0; r < LegacyRows; r++)
            {
                int i0 = baseIndex + c * stride + r;
                int i1 = baseIndex + (c + 1) * stride + r;
                int i2 = baseIndex + c * stride + r + 1;
                int i3 = baseIndex + (c + 1) * stride + r + 1;
                tris.Add(i0); tris.Add(i2); tris.Add(i1);
                tris.Add(i1); tris.Add(i2); tris.Add(i3);
            }
        }
        return true;
    }

    private static bool RayHitEllipse(Vector2 origin, Vector2 dir, Vector2 c, float ea, float eb, out float tFar)
    {
        tFar = 0f;
        float ux = (origin.x - c.x) / ea, uy = (origin.y - c.y) / eb;
        float vx = dir.x / ea, vy = dir.y / eb;
        float qa = vx * vx + vy * vy;
        float qb = 2f * (ux * vx + uy * vy);
        float qc = ux * ux + uy * uy - 1f;
        float disc = qb * qb - 4f * qa * qc;
        if (disc < 0f) return false;
        if (qc < 0f) { tFar = -1f; return true; }
        float sq = Mathf.Sqrt(disc);
        float r1 = (-qb - sq) / (2f * qa);
        if (r1 > 0f) { tFar = r1; return true; }
        float r2 = (-qb + sq) / (2f * qa);
        if (r2 > 0f) { tFar = 0f; return true; }
        return false;
    }
}
