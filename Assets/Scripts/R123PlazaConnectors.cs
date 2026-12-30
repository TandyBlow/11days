// R123PlazaConnectors.cs
using System.Collections.Generic;
using UnityEngine;

/// <summary>喷泉广场与相邻道路之间的石铺过渡片（仅视觉，不占格、不改连通）。</summary>
public static class R123PlazaConnectors
{
    public const int SortingOrder = -1010;
    public static bool Legacy;

    private const int LegacyRows = 6;
    private const int NewCols = 5;
    private const int Rows = 6;
    private const int FanSegs = 4;
    private const float InnerTuck = 0.05f;
    private const float OuterTuck = 0.14f;
    private const float LegacyMaxGap = 0.24f;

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
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var cols = new List<Color>();
        var tris = new List<int>();
        int layer = 0;
        bool hasLayer = false;
        int roadsN = 0, addN = 0, expected = 0, coverFail = 0;
        covered.Clear();

        foreach (BuildingInstance bi in bm.buildingParent.GetComponentsInChildren<BuildingInstance>(true))
        {
            if (bi == null) continue;
            BuildingData d = bi.GetBuildingData();
            if (d == null || d.buildingType != BuildingType.Road || d.name == "r55_boardwalk_2x2") continue;
            roadsN++;
            grid.GetXY(bi.transform.position, out int x, out int y);
            SpriteRenderer sr = bi.GetComponent<SpriteRenderer>();
            bool[] sideOk = new bool[4];
            for (int s = 0; s < 4; s++)
            {
                if (SideHasRoad(grid, x, y, d.width, d.height, s)) continue;
                if (Legacy)
                {
                    if (!AddSideLegacy(grid, o, ax, ay, x, y, d.width, d.height, s, center, ea, eb, verts, uvs, cols, tris)) continue;
                    sideOk[s] = true;
                    expected++; addN++;
                    covered.Add(Key(x, y, s));
                }
                else
                {
                    if (!SideFacesPlaza(grid, o, ax, ay, x, y, d.width, d.height, s, center, ea, eb)) continue;
                    expected++;
                    bool joinLo = SideJoin(grid, x, y, d.width, d.height, s, false);
                    bool joinHi = SideJoin(grid, x, y, d.width, d.height, s, true);
                    if (AddSideNew(grid, o, ax, ay, x, y, d.width, d.height, s, joinLo, joinHi, center, ea, eb, verts, uvs, cols, tris))
                    {
                        sideOk[s] = true;
                        addN++;
                        covered.Add(Key(x, y, s));
                    }
                    else coverFail++;
                }
                if (sideOk[s] && !hasLayer && sr != null) { layer = sr.sortingLayerID; hasLayer = true; }
            }
            if (!Legacy)
            {
                for (int k = 0; k < 4; k++)
                {
                    int sA, sB;
                    if (k == 0) { sA = 2; sB = 3; }
                    else if (k == 1) { sA = 0; sB = 3; }
                    else if (k == 2) { sA = 0; sB = 1; }
                    else { sA = 2; sB = 1; }
                    if (!sideOk[sA] && !sideOk[sB]) continue;
                    AddCornerFan(grid, o, ax, ay, x, y, d.width, d.height, k, sA, sB, center, ea, eb, verts, uvs, cols, tris);
                }
            }
        }
        LastSides = addN;
        LastExpectedSides = expected;
        LastCoveredSides = addN;
        Debug.Log("[R123Plaza] roads=" + roadsN + " expected=" + expected + " sides=" + addN + " fail=" + coverFail
            + " verts=" + verts.Count + " layer=" + hasLayer + " legacy=" + Legacy
            + " ellipse=" + center.x.ToString("0.00") + "," + center.y.ToString("0.00") + "/" + ea.ToString("0.00") + "," + eb.ToString("0.00"));
        if (verts.Count == 0) { Clear(); return; }
        if (!hasLayer) { Clear(); return; }

        mesh.Clear();
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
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
        int x, int y, int w, int h, int side, Vector3 center, float ea, float eb)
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
        // 斜角/rim 外一格：检查边周围一圈格是否有广场格
        for (int i = 0; i < n; i++)
        {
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
        Vector3 A, B;
        EdgeEndpoints(o, ax, ay, x, y, w, h, side, out A, out B);
        Vector2 c2 = new Vector2(center.x, center.y);
        for (int k = 0; k < 3; k++)
        {
            Vector3 p = k == 0 ? A : (k == 2 ? B : (A + B) * 0.5f);
            if (EllipseDist(new Vector2(p.x, p.y), c2, ea, eb) <= 0.30f) return true;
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

    private static bool SideHasBuilding(GridSystem grid, int x, int y, int w, int h, int side)
    {
        int n = side == 0 || side == 2 ? h : w;
        for (int i = 0; i < n; i++)
        {
            AcrossCell(x, y, w, h, side, i, out int cx, out int cy);
            GridObject go = grid.GetGridObject(cx, cy);
            PlacedObject po = go != null ? go.GetPlacedObject() : null;
            BuildingData d = po != null ? po.GetBuildingData() : null;
            if (d != null && d.buildingType != BuildingType.Road) return true;
        }
        return false;
    }

    private static bool SideJoin(GridSystem grid, int x, int y, int w, int h, int side, bool high)
    {
        int cx, cy;
        if (side == 0) { cx = x + w - 1; cy = high ? y + h : y - 1; }
        else if (side == 2) { cx = x; cy = high ? y + h : y - 1; }
        else if (side == 1) { cx = high ? x + w : x - 1; cy = y + h - 1; }
        else { cx = high ? x + w : x - 1; cy = y; }
        return IsRoadCell(grid, cx, cy);
    }

    private static bool AddSideNew(GridSystem grid, Vector3 o, Vector3 ax, Vector3 ay, int x, int y, int w, int h, int side,
        bool joinLo, bool joinHi, Vector3 center, float ea, float eb,
        List<Vector3> verts, List<Vector2> uvs, List<Color> cols, List<int> tris)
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

        int baseIndex = verts.Count;
        for (int col = 0; col < NewCols; col++)
        {
            float u = -1f + 2f * col / (NewCols - 1);
            Vector2 p = m + e * (u * half) - n * InnerTuck;
            Vector2 dir = c2 - p;
            if (dir.sqrMagnitude < 1e-8f) dir = n; else dir.Normalize();
            float ex = (p.x - c2.x) / ea, ey = (p.y - c2.y) / eb;
            float val = ex * ex + ey * ey;
            Vector2 outer;
            float hit;
            if (val <= 1f) outer = p + n * 0.06f;
            else if (RayHitEllipse(p, dir, c2, ea, eb, out hit) && hit > 0f) outer = p + dir * (hit + OuterTuck);
            else outer = p + n * 0.05f;
            if ((outer - p).sqrMagnitude < 1e-6f) outer = p + n * 0.05f;
            for (int r = 0; r <= Rows; r++)
            {
                float t = (float)r / Rows;
                Vector2 q = Vector2.Lerp(p, outer, t);
                float uvx = (col == 0 && joinLo) ? -0.5f : ((col == NewCols - 1 && joinHi) ? 0.5f : u);
                verts.Add(new Vector3(q.x, q.y, 0f));
                uvs.Add(new Vector2(uvx, t));
                cols.Add(Color.white);
            }
        }
        int stride = Rows + 1;
        for (int c = 0; c < NewCols - 1; c++)
        {
            for (int r = 0; r < Rows; r++)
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

    private static void AddCornerFan(GridSystem grid, Vector3 o, Vector3 ax, Vector3 ay, int x, int y, int w, int h, int corner,
        int sA, int sB, Vector3 center, float ea, float eb, List<Vector3> verts, List<Vector2> uvs, List<Color> cols, List<int> tris)
    {
        float gx, gy;
        int diagX, diagY;
        if (corner == 0) { gx = x; gy = y; diagX = x - 1; diagY = y - 1; }
        else if (corner == 1) { gx = x + w; gy = y; diagX = x + w; diagY = y - 1; }
        else if (corner == 2) { gx = x + w; gy = y + h; diagX = x + w; diagY = y + h; }
        else { gx = x; gy = y + h; diagX = x - 1; diagY = y + h; }
        PlacedObject dpo = grid.GetGridObject(diagX, diagY) != null ? grid.GetGridObject(diagX, diagY).GetPlacedObject() : null;
        BuildingData dd = dpo != null ? dpo.GetBuildingData() : null;
        if (dd != null && dd.buildingType != BuildingType.Road && !IsPlazaCell(grid, diagX, diagY)) return;
        if (SideHasBuilding(grid, x, y, w, h, sA) || SideHasBuilding(grid, x, y, w, h, sB)) return;
        Vector3 P3 = W(o, ax, ay, gx, gy);
        Vector2 P = new Vector2(P3.x, P3.y);
        Vector2 c2 = new Vector2(center.x, center.y);
        if (EllipseDist(P, c2, ea, eb) > 0.50f) return;
        Vector2 dA = SideNormalWorld(sA, ax, ay);
        Vector2 dB = SideNormalWorld(sB, ax, ay);
        float ex = (P.x - c2.x) / ea, ey = (P.y - c2.y) / eb;
        bool inside = ex * ex + ey * ey <= 1f;
        int baseIndex = verts.Count;
        verts.Add(new Vector3(P.x, P.y, 0f));
        uvs.Add(new Vector2(0f, 0.12f));
        cols.Add(Color.white);
        for (int i = 0; i <= FanSegs; i++)
        {
            float t = (float)i / FanSegs;
            Vector2 dir = (dA * (1f - t) + dB * t).normalized;
            Vector2 outer;
            float hit;
            if (inside) outer = P + dir * 0.10f;
            else if (RayHitEllipse(P, dir, c2, ea, eb, out hit) && hit > 0f) outer = P + dir * (hit + OuterTuck);
            else outer = P + dir * 0.05f;
            verts.Add(new Vector3(outer.x, outer.y, 0f));
            uvs.Add(new Vector2(0f, 1f));
            cols.Add(Color.white);
        }
        for (int i = 0; i < FanSegs; i++)
        {
            tris.Add(baseIndex);
            tris.Add(baseIndex + 1 + i);
            tris.Add(baseIndex + 1 + i + 1);
        }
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

    private static bool AddSideLegacy(GridSystem grid, Vector3 o, Vector3 ax, Vector3 ay, int x, int y, int w, int h, int side,
        Vector3 center, float ea, float eb, List<Vector3> verts, List<Vector2> uvs, List<Color> cols, List<int> tris)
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
