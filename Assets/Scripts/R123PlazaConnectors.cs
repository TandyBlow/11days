// R123PlazaConnectors.cs
using System.Collections.Generic;
using UnityEngine;

/// <summary>喷泉广场与相邻道路之间的石铺过渡片（仅视觉，不占格、不改连通）。</summary>
public static class R123PlazaConnectors
{
    public const int SortingOrder = -1010;
    private const int Rows = 6;
    private const float InnerTuck = 0.05f;
    private const float OuterTuck = 0.14f;
    private const float MaxGap = 0.24f;

    private static GameObject root;
    private static Mesh mesh;
    private static Material mat;
    private static MeshRenderer mr;

    public static int LastSides { get; private set; }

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
        int roadsN = 0, addN = 0;

        foreach (BuildingInstance bi in bm.buildingParent.GetComponentsInChildren<BuildingInstance>(true))
        {
            if (bi == null) continue;
            BuildingData d = bi.GetBuildingData();
            if (d == null || d.buildingType != BuildingType.Road || d.name == "r55_boardwalk_2x2") continue;
            roadsN++;
            grid.GetXY(bi.transform.position, out int x, out int y);
            for (int s = 0; s < 4; s++)
            {
                if (SideHasRoad(grid, x, y, d.width, d.height, s)) continue;
                if (!AddSide(grid, o, ax, ay, x, y, d.width, d.height, s, center, ea, eb, verts, uvs, cols, tris)) continue;
                addN++;
                if (!hasLayer)
                {
                    SpriteRenderer sr = bi.GetComponent<SpriteRenderer>();
                    if (sr != null) { layer = sr.sortingLayerID; hasLayer = true; }
                }
            }
        }
        if (addN > 0 || roadsN > 0)
            Debug.Log("[R123Plaza] roads=" + roadsN + " sides=" + addN + " verts=" + verts.Count + " layer=" + hasLayer + " ellipse=" + center.x.ToString("0.00") + "," + center.y.ToString("0.00") + "/" + ea.ToString("0.00") + "," + eb.ToString("0.00"));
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
        LastSides = tris.Count / (Rows * 4);
    }

    private static void Clear()
    {
        if (root != null) Object.Destroy(root);
        root = null;
        mr = null;
        LastSides = 0;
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

    private static bool IsRoadCell(GridSystem grid, int cx, int cy)
    {
        PlacedObject po = grid.GetGridObject(cx, cy)?.GetPlacedObject();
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

    private static Vector3 W(Vector3 o, Vector3 ax, Vector3 ay, float gx, float gy)
    {
        return o + ax * gx + ay * gy;
    }

    private static bool AddSide(GridSystem grid, Vector3 o, Vector3 ax, Vector3 ay, int x, int y, int w, int h, int side,
        Vector3 center, float ea, float eb, List<Vector3> verts, List<Vector2> uvs, List<Color> cols, List<int> tris)
    {
        Vector3 A, B;
        if (side == 0) { A = W(o, ax, ay, x + w, y); B = W(o, ax, ay, x + w, y + h); }
        else if (side == 1) { A = W(o, ax, ay, x, y + h); B = W(o, ax, ay, x + w, y + h); }
        else if (side == 2) { A = W(o, ax, ay, x, y + h); B = W(o, ax, ay, x, y); }
        else { A = W(o, ax, ay, x + w, y); B = W(o, ax, ay, x, y); }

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
        // 边到广场椭圆的实际空隙超过阈值就不铺
        if (!RayHitEllipse(m - n * InnerTuck, n, c2, ea, eb, out float gate) || (gate > 0f && gate > MaxGap)) return false;

        int baseIndex = verts.Count;
        int row = 0;
        for (int col = -1; col <= 1; col++)
        {
            Vector2 inner = m + e * (col * half) - n * InnerTuck;
            if (!RayHitEllipse(inner, n, c2, ea, eb, out float tFar)) return false;
            float ext = tFar > 0f ? tFar : 0f;
            Vector2 outer = inner + n * (ext + OuterTuck);
            for (int r = 0; r <= Rows; r++)
            {
                float t = (float)r / Rows;
                Vector2 p = Vector2.Lerp(inner, outer, t);
                p += e * (col * half * 0.07f * t);
                verts.Add(new Vector3(p.x, p.y, 0f));
                uvs.Add(new Vector2(col, t));
                cols.Add(Color.white);
            }
            row++;
        }
        // 顶点按列存放：colIndex * (Rows+1) + r
        int stride = Rows + 1;
        for (int c = 0; c < 2; c++)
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
