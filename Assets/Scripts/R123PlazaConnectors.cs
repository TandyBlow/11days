// R123PlazaConnectors.cs
using System.Collections.Generic;
using UnityEngine;

// 喷泉广场与道路/建筑之间的直边梯形连接片（仅视觉，不占格、不改连通）
public static class R123PlazaConnectors
{
    public const int SortingOrder = -2510;
    public static bool Legacy;

    private const int LegacyRows = 6;
    private const float LegacyTuck = 0.05f;
    private const float LegacyMaxGap = 0.24f;
    private const float LegacyOuterTuck = 0.14f;
    private const float RimScale = 0.94f;

    public struct QuadInfo
    {
        public Vector2 A, B, C, D;
        public int x, y, w, h, side;
        public bool plaza, roadSource;
    }

    private static GameObject root;
    private static Mesh mesh;
    private static Material mat;
    private static MeshRenderer mr;
    private static readonly HashSet<long> covered = new HashSet<long>();
    private static readonly List<Vector2> testVerts = new List<Vector2>();
    private static readonly List<int> testTris = new List<int>();
    private static readonly List<QuadInfo> quads = new List<QuadInfo>();

    public static int LastSides { get; private set; }
    public static int LastExpectedSides { get; private set; }
    public static int LastCoveredSides { get; private set; }
    public static IList<QuadInfo> Quads { get { return quads; } }

    public static bool CoversSide(int x, int y, int side)
    {
        return covered.Contains(Key(x, y, side));
    }

    public static bool TryGetQuad(int x, int y, int side, out QuadInfo q)
    {
        for (int i = 0; i < quads.Count; i++)
            if (quads[i].x == x && quads[i].y == y && quads[i].side == side) { q = quads[i]; return true; }
        q = default(QuadInfo);
        return false;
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
        // 覆盖查询允许路沿内侧0.06接缝容差
        const float Tuck = 0.06f;
        for (int i = 0; i < quads.Count; i++)
        {
            QuadInfo q = quads[i];
            Vector2 e = q.B - q.A;
            float len2 = e.sqrMagnitude;
            if (len2 < 1e-8f) continue;
            float t = Vector2.Dot(pt - q.A, e) / len2;
            if (t < 0f || t > 1f) continue;
            Vector2 far = (q.C + q.D) * 0.5f - (q.A + q.B) * 0.5f;
            float nl = far.magnitude;
            if (nl < 1e-6f) continue;
            float dist = Vector2.Dot(pt - (q.A + e * t), far / nl);
            if (dist <= 1e-4f && dist >= -Tuck) return true;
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
        quads.Clear();

        foreach (BuildingInstance bi in bm.buildingParent.GetComponentsInChildren<BuildingInstance>(true))
        {
            if (bi == null) continue;
            BuildingData d = bi.GetBuildingData();
            if (d == null) continue;
            bool isRoad = d.buildingType == BuildingType.Road;
            if (isRoad && d.name == "r55_boardwalk_2x2") continue;
            if (!isRoad && (Legacy || d == bm.FountainBuildingData || d.buildingType == BuildingType.Road)) continue;
            grid.GetXY(bi.transform.position, out int x, out int y);
            if (!isRoad && InsidePlazaFootprint(grid, x, y, d.width, d.height)) continue;
            if (isRoad) roadsN++; else bldN++;
            SpriteRenderer sr = bi.GetComponent<SpriteRenderer>();
            bool[] sideOk = new bool[4];
            bool[] hasRoad = new bool[4];
            bool[] face = new bool[4];
            int[] cMin = new int[4];
            int[] cMax = new int[4];
            for (int s = 0; s < 4; s++)
            {
                hasRoad[s] = SideHasRoad(grid, x, y, d.width, d.height, s);
                if (hasRoad[s]) continue;
                if (Legacy)
                {
                    if (!SideFacesPlazaOld(grid, x, y, d.width, d.height, s)) continue;
                    face[s] = true;
                }
                else
                {
                    int a, b;
                    if (!PlazaSpan(grid, x, y, d.width, d.height, s, out a, out b)) continue;
                    face[s] = true; cMin[s] = a; cMax[s] = b;
                }
                expected++;
            }
            for (int s = 0; s < 4; s++)
            {
                if (!face[s]) continue;
                if (Legacy)
                {
                    if (AddSideLegacy(grid, o, ax, ay, x, y, d.width, d.height, s, center, ea, eb, verts, uvs, uvs2, cols, tris))
                    {
                        sideOk[s] = true; addN++; covered.Add(Key(x, y, s));
                    }
                }
                else if (AddPlazaQuad(o, ax, ay, x, y, d.width, d.height, s, cMin[s], cMax[s], center, ea, eb, isRoad, verts, uvs, uvs2, cols, tris))
                {
                    sideOk[s] = true; addN++; covered.Add(Key(x, y, s));
                }
                else coverFail++;
            }
            if (!Legacy && isRoad)
            {
                for (int s = 0; s < 4; s++)
                {
                    if (hasRoad[s] || face[s]) continue;
                    if (AddBuildingQuad(grid, o, ax, ay, x, y, d.width, d.height, s, verts, uvs, uvs2, cols, tris))
                    {
                        sideOk[s] = true; addN++; covered.Add(Key(x, y, s));
                        expected++;
                    }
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
        LastCoveredSides = covered.Count;
        Debug.Log("[R123Plaza] roads=" + roadsN + " blds=" + bldN + " expected=" + expected + " sides=" + addN + " fail=" + coverFail
            + " verts=" + verts.Count + " layer=" + hasLayer + " legacy=" + Legacy
            + " ellipse=" + center.x.ToString("0.00") + "," + center.y.ToString("0.00") + "/" + ea.ToString("0.00") + "," + eb.ToString("0.00"));
        if (verts.Count == 0) { ClearMeshOnly(); return; }
        if (!hasLayer) { ClearMeshOnly(); return; }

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

    private static void ClearMeshOnly()
    {
        if (mr != null) mr.enabled = false;
        if (mesh != null) mesh.Clear();
        testVerts.Clear();
        testTris.Clear();
        covered.Clear();
        quads.Clear();
        LastSides = 0; LastCoveredSides = 0;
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
        quads.Clear();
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

    private static bool InsidePlazaFootprint(GridSystem grid, int x, int y, int w, int h)
    {
        for (int i = 0; i < w; i++)
            for (int j = 0; j < h; j++)
                if (IsPlazaCell(grid, x + i, y + j)) return true;
        return false;
    }

    private static bool IsRoadCell(GridSystem grid, int cx, int cy)
    {
        GridObject go = grid.GetGridObject(cx, cy);
        PlacedObject po = go != null ? go.GetPlacedObject() : null;
        BuildingData d = po != null ? po.GetBuildingData() : null;
        return d != null && d.buildingType == BuildingType.Road;
    }

    private static bool SideHasRoad(GridSystem grid, int x, int y, int w, int h, int side)
    {
        int n = side == 0 || side == 2 ? h : w;
        for (int i = 0; i < n; i++)
        {
            int cx, cy;
            AcrossCell(x, y, w, h, side, i, out cx, out cy);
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

    private static bool SideFacesPlazaOld(GridSystem grid, int x, int y, int w, int h, int side)
    {
        int n = side == 0 || side == 2 ? h : w;
        bool adjPlaza = false;
        for (int i = 0; i < n; i++)
        {
            int cx, cy;
            AcrossCell(x, y, w, h, side, i, out cx, out cy);
            if (IsPlazaCell(grid, cx, cy)) { adjPlaza = true; continue; }
            GridObject go = grid.GetGridObject(cx, cy);
            PlacedObject po = go != null ? go.GetPlacedObject() : null;
            BuildingData d = po != null ? po.GetBuildingData() : null;
            if (d != null && d.buildingType != BuildingType.Road) return false;
        }
        return adjPlaza;
    }

    private static bool PlazaSpan(GridSystem grid, int x, int y, int w, int h, int side, out int cMin, out int cMax)
    {
        cMin = -1; cMax = -1;
        int n = side == 0 || side == 2 ? h : w;
        for (int i = 0; i < n; i++)
        {
            int cx, cy;
            AcrossCell(x, y, w, h, side, i, out cx, out cy);
            if (IsPlazaCell(grid, cx, cy))
            {
                if (cMin < 0) cMin = i;
                cMax = i;
                continue;
            }
            GridObject go = grid.GetGridObject(cx, cy);
            PlacedObject po = go != null ? go.GetPlacedObject() : null;
            BuildingData d = po != null ? po.GetBuildingData() : null;
            if (d != null && d.buildingType != BuildingType.Road) return false;
        }
        return cMin >= 0;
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

    private static void AddQuad(Vector2 p0, Vector2 p1, Vector2 q1, Vector2 q0, float len,
        List<Vector3> verts, List<Vector2> uvs, List<Vector2> uvs2, List<Color> cols, List<int> tris)
    {
        int b = verts.Count;
        verts.Add(new Vector3(p0.x, p0.y, 0f)); uvs.Add(new Vector2(0f, 0f)); uvs2.Add(new Vector2(1f, 0f)); cols.Add(Color.white);
        verts.Add(new Vector3(p1.x, p1.y, 0f)); uvs.Add(new Vector2(0f, len)); uvs2.Add(new Vector2(1f, 0f)); cols.Add(Color.white);
        verts.Add(new Vector3(q1.x, q1.y, 0f)); uvs.Add(new Vector2(1f, len)); uvs2.Add(new Vector2(1f, 0f)); cols.Add(Color.white);
        verts.Add(new Vector3(q0.x, q0.y, 0f)); uvs.Add(new Vector2(1f, 0f)); uvs2.Add(new Vector2(1f, 0f)); cols.Add(Color.white);
        tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
        tris.Add(b); tris.Add(b + 2); tris.Add(b + 3);
    }

    private static bool AddPlazaQuad(Vector3 o, Vector3 ax, Vector3 ay, int x, int y, int w, int h, int side,
        int cMin, int cMax, Vector3 center, float ea, float eb, bool roadSource,
        List<Vector3> verts, List<Vector2> uvs, List<Vector2> uvs2, List<Color> cols, List<int> tris)
    {
        Vector3 A3, B3;
        EdgeEndpoints(o, ax, ay, x, y, w, h, side, out A3, out B3);
        int n = (side == 0 || side == 2) ? h : w;
        if (n < 1 || cMin < 0 || cMax < cMin) return false;
        float t0 = (float)cMin / n, t1 = (float)(cMax + 1) / n;
        Vector2 a = Vector2.Lerp(new Vector2(A3.x, A3.y), new Vector2(B3.x, B3.y), t0);
        Vector2 b = Vector2.Lerp(new Vector2(A3.x, A3.y), new Vector2(B3.x, B3.y), t1);
        Vector2 c2 = new Vector2(center.x, center.y);
        Vector2 dir = SideNormalWorld(side, ax, ay);
        Vector2 dA = c2 - a, dB = c2 - b;
        if (dA.sqrMagnitude < 1e-8f) dA = dir;
        if (dB.sqrMagnitude < 1e-8f) dB = dir;
        dA.Normalize(); dB.Normalize();
        float ra, rb;
        if (!RayHitEllipse(a, dA, c2, ea * RimScale, eb * RimScale, out ra)) ra = -2f;
        if (!RayHitEllipse(b, dB, c2, ea * RimScale, eb * RimScale, out rb)) rb = -2f;
        if (ra < 0f) { dA = dir; RayHitEllipse(a, dA, c2, ea * RimScale, eb * RimScale, out ra); }
        if (rb < 0f) { dB = dir; RayHitEllipse(b, dB, c2, ea * RimScale, eb * RimScale, out rb); }
        float tA = ra < 0f ? 0.02f : ra;
        float tB = rb < 0f ? 0.02f : rb;
        Vector2 qa = a + dA * tA;
        Vector2 qb = b + dB * tB;
        AddQuad(a, b, qb, qa, (cMax + 1 - cMin), verts, uvs, uvs2, cols, tris);
        QuadInfo qi = new QuadInfo { A = a, B = b, C = qb, D = qa, x = x, y = y, w = w, h = h, side = side, plaza = true, roadSource = roadSource };
        quads.Add(qi);
        return true;
    }

    private static bool AddBuildingQuad(GridSystem grid, Vector3 o, Vector3 ax, Vector3 ay, int x, int y, int w, int h, int side,
        List<Vector3> verts, List<Vector2> uvs, List<Vector2> uvs2, List<Color> cols, List<int> tris)
    {
        int n = (side == 0 || side == 2) ? h : w;
        if (n < 1) return false;
        float latMin = float.MaxValue, latMax = float.MinValue;
        float farPlane = side == 0 || side == 1 ? float.MaxValue : float.MinValue;
        bool found = false;
        for (int i = 0; i < n; i++)
        {
            int cx, cy;
            AcrossCell(x, y, w, h, side, i, out cx, out cy);
            GridObject go = grid.GetGridObject(cx, cy);
            PlacedObject po = go != null ? go.GetPlacedObject() : null;
            BuildingData d = po != null ? po.GetBuildingData() : null;
            if (d == null || d.buildingType == BuildingType.Road || R55Boardwalk.IsBoardwalk(d)) continue;
            BuildingInstance inst = po.GetInstance();
            if (inst == null) continue;
            int bx = po.GetOriginX(), by = po.GetOriginY();
            float u0, u1, v0, v1;
            if (!R1236Seams.TryBuildingBaseRect(inst, d, out u0, out u1, out v0, out v1)) continue;
            float gx0 = bx + u0, gx1 = bx + u1, gy0 = by + v0, gy1 = by + v1;
            found = true;
            if (side == 0)
            {
                latMin = Mathf.Min(latMin, gy0); latMax = Mathf.Max(latMax, gy1);
                farPlane = Mathf.Min(farPlane, gx0);
            }
            else if (side == 1)
            {
                latMin = Mathf.Min(latMin, gx0); latMax = Mathf.Max(latMax, gx1);
                farPlane = Mathf.Min(farPlane, gy0);
            }
            else if (side == 2)
            {
                latMin = Mathf.Min(latMin, gy0); latMax = Mathf.Max(latMax, gy1);
                farPlane = Mathf.Max(farPlane, gx1);
            }
            else
            {
                latMin = Mathf.Min(latMin, gx0); latMax = Mathf.Max(latMax, gx1);
                farPlane = Mathf.Max(farPlane, gy1);
            }
        }
        if (!found) return false;
        float srcMin, srcMax, srcPlane;
        if (side == 0) { srcMin = y; srcMax = y + h; srcPlane = x + w; }
        else if (side == 1) { srcMin = x; srcMax = x + w; srcPlane = y + h; }
        else if (side == 2) { srcMin = y; srcMax = y + h; srcPlane = x; }
        else { srcMin = x; srcMax = x + w; srcPlane = y; }
        float lo = Mathf.Max(srcMin, latMin), hi = Mathf.Min(srcMax, latMax);
        if (hi - lo < 0.05f) return false;
        float dist = side == 0 || side == 1 ? farPlane - srcPlane : srcPlane - farPlane;
        if (dist < 0.02f) return false;
        float t0 = (lo - srcMin) / (srcMax - srcMin), t1 = (hi - srcMin) / (srcMax - srcMin);
        Vector3 A3, B3;
        EdgeEndpoints(o, ax, ay, x, y, w, h, side, out A3, out B3);
        Vector2 a = Vector2.Lerp(new Vector2(A3.x, A3.y), new Vector2(B3.x, B3.y), t0);
        Vector2 b = Vector2.Lerp(new Vector2(A3.x, A3.y), new Vector2(B3.x, B3.y), t1);
        Vector3 axis = side == 0 ? ax : side == 1 ? ay : side == 2 ? -ax : -ay;
        Vector2 shift = new Vector2(axis.x, axis.y) * dist;
        Vector2 qa = a + shift, qb = b + shift;
        AddQuad(a, b, qb, qa, hi - lo, verts, uvs, uvs2, cols, tris);
        QuadInfo qi = new QuadInfo { A = a, B = b, C = qb, D = qa, x = x, y = y, w = w, h = h, side = side, plaza = false, roadSource = true };
        quads.Add(qi);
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
        if (!RayHitEllipse(m - n * LegacyTuck, n, c2, ea, eb, out gate) || (gate > 0f && gate > LegacyMaxGap)) return false;

        int baseIndex = verts.Count;
        for (int col = -1; col <= 1; col++)
        {
            Vector2 inner = m + e * (col * half) - n * LegacyTuck;
            float tFar;
            if (!RayHitEllipse(inner, n, c2, ea, eb, out tFar)) return false;
            float ext = tFar > 0f ? tFar : 0f;
            Vector2 outer = inner + n * (ext + LegacyOuterTuck);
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
