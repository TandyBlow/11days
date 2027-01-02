// R1236Seams.cs
using System.Collections.Generic;
using UnityEngine;

/// <summary>R12.3.6 接缝铺装：建筑前人行道、相邻建筑窄缝、路端圆弧收口（仅视觉）。</summary>
public static class R1236Seams
{
    public const int ApronOrder = -2512;
    public const int CapOrder = -2511;
    public static bool Enabled = true;
    public static int LastSidewalkStrips { get; private set; }
    public static int LastSidewalkCells { get; private set; }
    public static int LastGapAprons { get; private set; }
    public static int LastEndCaps { get; private set; }
    public static float LastRefreshMs { get; private set; }

    private const float SidewalkBand = 0.90f;
    private const float InnerTuck = 0.08f;
    private const float CapDepth = 0.60f;
    private const float ApronTuck = 0.10f;
    private const float MaxGapCells = 1.15f;
    private const int Rows = 6;
    private const int CapSegs = 8;

    private class Place
    {
        public int x, y, w, h, orient;
        public BuildingData data;
        public BuildingInstance inst;
        public bool frontage;
        public float u0, u1, v0, v1;   // 基础贴图实际接地面（局部格坐标）
        public float gx0, gx1, gy0, gy1; // 绝对格坐标
    }

    private static GameObject root;
    private static GameObject sideRoot;
    private static Mesh apronMesh, capMesh;
    private static Material sideMat, apronMat, capMat;
    private static MeshRenderer apronMr, capMr;
    private static readonly List<Vector2> sideVerts = new List<Vector2>();
    private static readonly List<int> sideTris = new List<int>();
    private static readonly List<Vector2> apronVerts = new List<Vector2>();
    private static readonly List<Vector2> apronUvs = new List<Vector2>();
    private static readonly List<int> apronTris = new List<int>();
    private static readonly List<Vector2> capVerts = new List<Vector2>();
    private static readonly List<Vector2> capUvs = new List<Vector2>();
    private static readonly List<int> capTris = new List<int>();
    private static readonly HashSet<long> endCaps = new HashSet<long>();

    private static readonly int[] Opposite = { 2, 3, 0, 1 };
    private static readonly Vector2Int[] TileDir = { new Vector2Int(2, 0), new Vector2Int(0, 2), new Vector2Int(-2, 0), new Vector2Int(0, -2) };

    public static void RefreshAll()
    {
        if (!R57RoadStyle.RuntimeActive) { Clear(); return; }
        var sw = System.Diagnostics.Stopwatch.StartNew();
        R123PlazaConnectors.RefreshAll();
        if (!Enabled) { Clear(); sw.Stop(); LastRefreshMs = (float)sw.Elapsed.TotalMilliseconds; return; }
        BuildManager bm = BuildManager.Instance;
        GridSystem grid = bm != null ? bm.GetGrid() : null;
        if (bm == null || grid == null || bm.buildingParent == null) { Clear(); return; }
        ResetGeometry();
        if (!EnsureRoot()) { Clear(); return; }

        Vector3 o = grid.GetWorldPosition(0, 0);
        Vector3 ax = grid.GetWorldPosition(1, 0) - o;
        Vector3 ay = grid.GetWorldPosition(0, 1) - o;
        int layer = SortingLayer.NameToID("Building");

        var roads = new List<Place>();
        var buildings = new List<Place>();
        foreach (PlacedObject po in grid.GetAllPlacedObjects())
        {
            if (po == null) continue;
            BuildingData data = po.GetBuildingData();
            if (data == null) continue;
            BuildingInstance inst = po.GetInstance();
            int bx = po.GetOriginX(), by = po.GetOriginY();
            Vector2Int fp = inst != null ? R56Storefront.FootprintOfInstance(inst, data)
                : new Vector2Int(data.width, data.height);
            if (fp.x <= 0 || fp.y <= 0) continue;
            SpriteRenderer sr = inst != null ? inst.GetComponent<SpriteRenderer>() : null;
            if (sr != null && layer == SortingLayer.NameToID("Building") && sr.sortingLayerID != 0) layer = sr.sortingLayerID;
            if (data.buildingType == BuildingType.Road)
            {
                if (!R55Boardwalk.IsBoardwalk(data) && inst != null)
                    roads.Add(new Place { x = bx, y = by, w = fp.x, h = fp.y, data = data, inst = inst });
                continue;
            }
            if (FountainZone.IsFountain(data) || WatercolorBuildingMap.IsFountain(data.name)) continue;
            int orient = 0;
            R56Storefront store = inst != null ? inst.GetComponent<R56Storefront>() : null;
            if (store != null) orient = store.State & 1;
            else
            {
                R55Orientable ori = inst != null ? inst.GetComponent<R55Orientable>() : null;
                if (ori != null) orient = ori.State & 1;
            }
            var p = new Place { x = bx, y = by, w = fp.x, h = fp.y, orient = orient, data = data, inst = inst };
            p.frontage = data.buildingType == BuildingType.Residential || data.buildingType == BuildingType.Commercial;
            BaseRect(data, inst, store, p.w, p.h, orient, out p.u0, out p.u1, out p.v0, out p.v1);
            p.gx0 = bx + p.u0; p.gx1 = bx + p.u1; p.gy0 = by + p.v0; p.gy1 = by + p.v1;
            buildings.Add(p);
        }

        BuildSidewalks(grid, o, ax, ay, buildings, layer);
        BuildAprons(grid, o, ax, ay, buildings);
        BuildEndCaps(grid, o, ax, ay, roads);
        CommitGlobalMeshes(layer);
        sw.Stop();
        LastRefreshMs = (float)sw.Elapsed.TotalMilliseconds;
    }

    public static bool SidewalkContainsWorld(Vector3 p) { return InTris(sideVerts, sideTris, new Vector2(p.x, p.y)); }
    public static bool ApronContainsWorld(Vector3 p) { return InTris(apronVerts, apronTris, new Vector2(p.x, p.y)); }
    public static bool CapContainsWorld(Vector3 p) { return InTris(capVerts, capTris, new Vector2(p.x, p.y)); }
    public static bool HasEndCap(int x, int y, int side) { return endCaps.Contains(Key(x, y, side)); }

    /// <summary>死端判定：与道路装饰同规则，且正对边无路/无建筑/无广场。</summary>
    public static bool IsDeadEndSide(GridSystem grid, int x, int y, int w, int h, int side)
    {
        if (grid == null) return false;
        if (R123PlazaConnectors.CoversSide(x, y, side)) return false;
        int opp = Opposite[side];
        if (!SideConnects(grid, x, y, w, h, opp)) return false;
        bool anyPerp = false, laneBeyond = false;
        for (int p = 0; p < 4; p++)
        {
            if (p == side || p == opp || !SideConnects(grid, x, y, w, h, p)) continue;
            anyPerp = true;
            Vector2Int dp = TileDir[p], dpo = TileDir[opp];
            if (IsRoadOrPlaza(grid, x + dp.x + dpo.x, y + dp.y + dpo.y)) laneBeyond = true;
        }
        if (anyPerp && !laneBeyond) return false;
        int n = (side == 0 || side == 2) ? h : w;
        for (int i = 0; i < n; i++)
        {
            int cx, cy;
            AcrossCell(x, y, w, h, side, i, out cx, out cy);
            if (grid.GetGridObject(cx, cy) == null) return false;
            if (IsPlazaCell(grid, cx, cy)) return false;
            PlacedObject po = grid.GetGridObject(cx, cy).GetPlacedObject();
            if (po != null && po.GetBuildingData() != null) return false;
        }
        return true;
    }

    private static long Key(int x, int y, int side)
    {
        return ((long)(x + 1024) << 24) | ((long)(y + 1024) << 12) | (long)side;
    }

    private static void ResetGeometry()
    {
        LastSidewalkStrips = LastSidewalkCells = LastGapAprons = LastEndCaps = 0;
        sideVerts.Clear(); sideTris.Clear();
        apronVerts.Clear(); apronUvs.Clear(); apronTris.Clear();
        capVerts.Clear(); capUvs.Clear(); capTris.Clear();
        endCaps.Clear();
        if (sideRoot != null)
        {
            foreach (MeshFilter mf in sideRoot.GetComponentsInChildren<MeshFilter>(true))
                if (mf != null && mf.sharedMesh != null) Object.DestroyImmediate(mf.sharedMesh);
            Object.DestroyImmediate(sideRoot);
        }
        sideRoot = null;
    }

    private static void Clear()
    {
        ResetGeometry();
        if (root != null) Object.DestroyImmediate(root);
        root = null;
        apronMr = capMr = null;
        if (apronMesh != null) Object.DestroyImmediate(apronMesh);
        if (capMesh != null) Object.DestroyImmediate(capMesh);
        apronMesh = capMesh = null;
    }

    private static bool EnsureRoot()
    {
        if (sideMat == null) sideMat = MakeMaterial("R57/Textures/sidewalk_slab", 6f, Color.white);
        if (apronMat == null) apronMat = MakeMaterial("R57/Textures/road_ivory", 8f, new Color(0.82f, 0.80f, 0.74f, 0.86f));
        if (capMat == null) capMat = MakeMaterial("R57/Textures/road_ivory", 8f, Color.white);
        if (sideMat == null || apronMat == null || capMat == null)
        {
            Debug.LogWarning("[R1236Seams] missing shader/texture");
            return false;
        }
        if (root == null)
        {
            root = new GameObject("R1236Seams");
            root.transform.position = Vector3.zero;
            root.transform.rotation = Quaternion.identity;
            apronMesh = new Mesh { name = "R1236Aprons", hideFlags = HideFlags.HideAndDontSave };
            capMesh = new Mesh { name = "R1236Caps", hideFlags = HideFlags.HideAndDontSave };
            GameObject a = NewMeshObject("R1236Aprons", root.transform, apronMesh, apronMat, ApronOrder);
            GameObject c = NewMeshObject("R1236Caps", root.transform, capMesh, capMat, CapOrder);
            apronMr = a.GetComponent<MeshRenderer>();
            capMr = c.GetComponent<MeshRenderer>();
        }
        if (sideRoot == null)
        {
            sideRoot = new GameObject("R1236Sidewalks");
            sideRoot.transform.position = Vector3.zero;
            sideRoot.transform.rotation = Quaternion.identity;
        }
        return true;
    }

    private static GameObject NewMeshObject(string name, Transform parent, Mesh mesh, Material mat, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.sortingOrder = order;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        mr.enabled = false;
        return go;
    }

    private static Material MakeMaterial(string surfacePath, float tile, Color color)
    {
        Shader sh = Resources.Load<Shader>("Shaders/R123Paving");
        Texture2D tex = Resources.Load<Texture2D>(surfacePath);
        if (sh == null || tex == null) return null;
        Material m = new Material(sh)
        {
            name = "R1236Paving_" + surfacePath,
            hideFlags = HideFlags.HideAndDontSave
        };
        m.SetTexture("_SurfaceTex", tex);
        m.SetFloat("_TileU", tile);
        m.SetFloat("_TileV", tile);
        m.SetColor("_Color", color);
        return m;
    }

    private static void CommitGlobalMeshes(int layer)
    {
        if (apronMr != null)
        {
            if (apronVerts.Count == 0) apronMr.enabled = false;
            else
            {
                var verts = new List<Vector3>(apronVerts.Count);
                var cols = new List<Color>(apronVerts.Count);
                for (int i = 0; i < apronVerts.Count; i++)
                {
                    verts.Add(new Vector3(apronVerts[i].x, apronVerts[i].y, 0f));
                    cols.Add(Color.white);
                }
                apronMesh.Clear();
                apronMesh.SetVertices(verts);
                apronMesh.SetUVs(0, apronUvs);
                apronMesh.SetColors(cols);
                apronMesh.SetTriangles(apronTris, 0);
                apronMesh.RecalculateBounds();
                apronMr.sortingLayerID = layer;
                apronMr.sortingOrder = ApronOrder;
                apronMr.sharedMaterial = apronMat;
                apronMr.enabled = true;
            }
        }
        if (capMr != null)
        {
            if (capVerts.Count == 0) capMr.enabled = false;
            else
            {
                var verts = new List<Vector3>(capVerts.Count);
                var cols = new List<Color>(capVerts.Count);
                for (int i = 0; i < capVerts.Count; i++)
                {
                    verts.Add(new Vector3(capVerts[i].x, capVerts[i].y, 0f));
                    cols.Add(Color.white);
                }
                capMesh.Clear();
                capMesh.SetVertices(verts);
                capMesh.SetUVs(0, capUvs);
                capMesh.SetColors(cols);
                capMesh.SetTriangles(capTris, 0);
                capMesh.RecalculateBounds();
                capMr.sortingLayerID = layer;
                capMr.sortingOrder = CapOrder;
                capMr.sharedMaterial = capMat;
                capMr.enabled = true;
            }
        }
    }

    private static void BaseRect(BuildingData data, BuildingInstance inst, R56Storefront store, int w, int h, int orient,
        out float u0, out float u1, out float v0, out float v1)
    {
        u0 = 0f; u1 = w; v0 = 0f; v1 = h;
        if (data == null) return;
        R114VisualFit.Entry e = R114VisualFit.TryEntry(data.name, store != null ? store.Variant : -1);
        if (e == null) return;
        float[] poly = R114VisualFit.GroundPoly(e, orient);
        if (poly == null || poly.Length < 6) return;
        float s, du, dv;
        R114VisualFit.MapFit(e, orient, out s, out du, out dv);
        float minU = float.MaxValue, maxU = float.MinValue, minV = float.MaxValue, maxV = float.MinValue;
        for (int i = 0; i + 1 < poly.Length; i += 2)
        {
            float U = s * poly[i] + du;
            float V = s * poly[i + 1] + dv;
            if (U < minU) minU = U;
            if (U > maxU) maxU = U;
            if (V < minV) minV = V;
            if (V > maxV) maxV = V;
        }
        if (maxU - minU < 0.2f || maxV - minV < 0.2f) return;
        u0 = Mathf.Clamp(minU, -0.35f, w + 0.35f);
        u1 = Mathf.Clamp(maxU, -0.35f, w + 0.35f);
        v0 = Mathf.Clamp(minV, -0.35f, h + 0.35f);
        v1 = Mathf.Clamp(maxV, -0.35f, h + 0.35f);
        if (u1 - u0 < 0.2f) { u0 = 0f; u1 = w; }
        if (v1 - v0 < 0.2f) { v0 = 0f; v1 = h; }
    }

    public static bool TryBuildingBaseRect(BuildingInstance inst, BuildingData data, out float u0, out float u1, out float v0, out float v1)
    {
        u0 = 0f; u1 = data != null ? data.width : 0f; v0 = 0f; v1 = data != null ? data.height : 0f;
        if (data == null) return false;
        R56Storefront store = inst != null ? inst.GetComponent<R56Storefront>() : null;
        int orient = 0;
        if (store != null) orient = store.State & 1;
        else
        {
            R55Orientable ori = inst != null ? inst.GetComponent<R55Orientable>() : null;
            if (ori != null) orient = ori.State & 1;
        }
        Vector2Int fp = inst != null ? R56Storefront.FootprintOfInstance(inst, data) : new Vector2Int(data.width, data.height);
        if (fp.x <= 0 || fp.y <= 0) return false;
        BaseRect(data, inst, store, fp.x, fp.y, orient, out u0, out u1, out v0, out v1);
        return true;
    }

    private static void AcrossCell(int x, int y, int w, int h, int side, int idx, out int cx, out int cy)
    {
        if (side == 0) { cx = x + w; cy = y + idx; }
        else if (side == 1) { cx = x + idx; cy = y + h; }
        else if (side == 2) { cx = x - 1; cy = y + idx; }
        else { cx = x + idx; cy = y - 1; }
    }

    private static bool IsPlazaCell(GridSystem grid, int cx, int cy)
    {
        return FountainZone.IsPlazaCell(cx, cy) || R55PlazaVisual.IsCellInPlaza(grid, cx, cy);
    }

    private static bool IsRoadOrPlaza(GridSystem grid, int cx, int cy)
    {
        if (IsPlazaCell(grid, cx, cy)) return true;
        GridObject go = grid.GetGridObject(cx, cy);
        PlacedObject po = go != null ? go.GetPlacedObject() : null;
        BuildingData d = po != null ? po.GetBuildingData() : null;
        return d != null && d.buildingType == BuildingType.Road;
    }

    private static bool SideConnects(GridSystem grid, int x, int y, int w, int h, int side)
    {
        int n = (side == 0 || side == 2) ? h : w;
        for (int i = 0; i < n; i++)
        {
            int cx, cy;
            AcrossCell(x, y, w, h, side, i, out cx, out cy);
            if (IsPlazaCell(grid, cx, cy)) return true;
            GridObject go = grid.GetGridObject(cx, cy);
            PlacedObject po = go != null ? go.GetPlacedObject() : null;
            BuildingData d = po != null ? po.GetBuildingData() : null;
            if (d != null && d.buildingType == BuildingType.Road) return true;
        }
        return false;
    }

    private static bool RoadAcross(GridSystem grid, Place b, int side, int idx, out int order, out int layer)
    {
        int cx, cy;
        AcrossCell(b.x, b.y, b.w, b.h, side, idx, out cx, out cy);
        GridObject go = grid.GetGridObject(cx, cy);
        PlacedObject po = go != null ? go.GetPlacedObject() : null;
        BuildingData d = po != null ? po.GetBuildingData() : null;
        order = 0; layer = 0;
        if (d == null || d.buildingType != BuildingType.Road || R55Boardwalk.IsBoardwalk(d)) return false;
        BuildingInstance ri = po.GetInstance();
        SpriteRenderer sr = ri != null ? ri.GetComponent<SpriteRenderer>() : null;
        if (sr == null) return false;
        order = sr.sortingOrder;
        layer = sr.sortingLayerID;
        return true;
    }

    private static void BuildSidewalks(GridSystem grid, Vector3 o, Vector3 ax, Vector3 ay, List<Place> buildings, int defaultLayer)
    {
        foreach (Place b in buildings)
        {
            for (int s = 0; s < 4; s++)
            {
                int n = (s == 0 || s == 2) ? b.h : b.w;
                int i = 0;
                while (i < n)
                {
                    int order;
                    int layer;
                    if (!RoadAcross(grid, b, s, i, out order, out layer)) { i++; continue; }
                    int j = i;
                    int maxOrder = order;
                    int useLayer = layer;
                    while (j < n && RoadAcross(grid, b, s, j, out order, out layer))
                    {
                        if (order > maxOrder) maxOrder = order;
                        if (layer != 0) useLayer = layer;
                        j++;
                    }
                    bool joinLo = SidewalkNeighbor(grid, b, s, i - 1);
                    bool joinHi = SidewalkNeighbor(grid, b, s, j);
                    AddSidewalkStrip(o, ax, ay, b, s, i, j, joinLo, joinHi, maxOrder + 1, useLayer != 0 ? useLayer : defaultLayer);
                    LastSidewalkStrips++;
                    LastSidewalkCells += (j - i);
                    i = j;
                }
            }
        }
    }

    private static bool SidewalkNeighbor(GridSystem grid, Place b, int side, int idx)
    {
        int n = (side == 0 || side == 2) ? b.h : b.w;
        if (idx >= 0 && idx < n) return false;
        int nx, ny;
        if (side == 0) { nx = b.x + b.w - 1; ny = b.y + idx; }
        else if (side == 1) { nx = b.x + idx; ny = b.y + b.h - 1; }
        else if (side == 2) { nx = b.x; ny = b.y + idx; }
        else { nx = b.x + idx; ny = b.y; }
        int cx, cy;
        AcrossCell(b.x, b.y, b.w, b.h, side, idx, out cx, out cy);
        GridObject rgo = grid.GetGridObject(cx, cy);
        PlacedObject rpo = rgo != null ? rgo.GetPlacedObject() : null;
        BuildingData rd = rpo != null ? rpo.GetBuildingData() : null;
        if (rd == null || rd.buildingType != BuildingType.Road || R55Boardwalk.IsBoardwalk(rd)) return false;
        GridObject ngo = grid.GetGridObject(nx, ny);
        PlacedObject npo = ngo != null ? ngo.GetPlacedObject() : null;
        BuildingData nd = npo != null ? npo.GetBuildingData() : null;
        return nd != null && nd.buildingType != BuildingType.Road;
    }

    private static void AddSidewalkStrip(Vector3 o, Vector3 ax, Vector3 ay, Place b, int side, int runStart, int runEnd,
        bool joinLo, bool joinHi, int order, int layer)
    {
        float inner, outer;
        if (side == 0) { inner = Mathf.Min(b.u1, b.w) - InnerTuck; outer = b.w + SidewalkBand; }
        else if (side == 1) { inner = Mathf.Min(b.v1, b.h) - InnerTuck; outer = b.h + SidewalkBand; }
        else if (side == 2) { inner = Mathf.Max(b.u0, 0f) + InnerTuck; outer = -SidewalkBand; }
        else { inner = Mathf.Max(b.v0, 0f) + InnerTuck; outer = -SidewalkBand; }

        float len = runEnd - runStart;
        float fm = Mathf.Min(0.22f, len * 0.22f);
        float[] ts = { runStart, runStart + fm, runEnd - fm, runEnd };
        float[] uxs = { joinLo ? -0.5f : -1f, -0.5f, 0.5f, joinHi ? 0.5f : 1f };
        var verts = new List<Vector3>(8);
        var uvs = new List<Vector2>(8);
        var cols = new List<Color>(8);
        var tris = new List<int>(18);
        for (int c = 0; c < 4; c++)
        {
            for (int r = 0; r < 2; r++)
            {
                float across = r == 0 ? inner : outer;
                float gx, gy;
                if (side == 0) { gx = b.x + across; gy = b.y + ts[c]; }
                else if (side == 1) { gx = b.x + ts[c]; gy = b.y + across; }
                else if (side == 2) { gx = b.x + across; gy = b.y + ts[c]; }
                else { gx = b.x + ts[c]; gy = b.y + across; }
                Vector3 wp = o + ax * gx + ay * gy;
                verts.Add(new Vector3(wp.x, wp.y, 0f));
                uvs.Add(new Vector2(uxs[c], r == 0 ? 0.12f : 1f));
                cols.Add(Color.white);
            }
        }
        for (int c = 0; c < 3; c++)
        {
            int i0 = c * 2, i1 = c * 2 + 1, i2 = (c + 1) * 2, i3 = (c + 1) * 2 + 1;
            tris.Add(i0); tris.Add(i1); tris.Add(i2);
            tris.Add(i2); tris.Add(i1); tris.Add(i3);
        }
        int baseIdx = sideVerts.Count;
        for (int k = 0; k < verts.Count; k++) sideVerts.Add(new Vector2(verts[k].x, verts[k].y));
        for (int k = 0; k < tris.Count; k++) sideTris.Add(baseIdx + tris[k]);

        if (sideRoot == null) return;
        var go = new GameObject("Sw");
        go.transform.SetParent(sideRoot.transform, false);
        Mesh m = new Mesh { name = "R1236Sidewalk", hideFlags = HideFlags.HideAndDontSave };
        m.SetVertices(verts);
        m.SetUVs(0, uvs);
        m.SetColors(cols);
        m.SetTriangles(tris, 0);
        m.RecalculateBounds();
        go.AddComponent<MeshFilter>().sharedMesh = m;
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = sideMat;
        mr.sortingLayerID = layer;
        mr.sortingOrder = order;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
    }

    private static void BuildAprons(GridSystem grid, Vector3 o, Vector3 ax, Vector3 ay, List<Place> buildings)
    {
        var front = new List<Place>();
        foreach (Place b in buildings) if (b.frontage) front.Add(b);
        for (int i = 0; i < front.Count; i++)
        {
            for (int j = i + 1; j < front.Count; j++)
            {
                Place a = front[i], b = front[j];
                float overlapY = Mathf.Min(a.gy1, b.gy1) - Mathf.Max(a.gy0, b.gy0);
                float overlapX = Mathf.Min(a.gx1, b.gx1) - Mathf.Max(a.gx0, b.gx0);
                bool done = false;
                if (overlapY > 0.35f)
                {
                    bool aLeft = a.gx1 <= b.gx0;
                    bool bLeft = b.gx1 <= a.gx0;
                    if (aLeft || bLeft)
                    {
                        float xa = aLeft ? a.gx1 : b.gx1;
                        float xb = aLeft ? b.gx0 : a.gx0;
                        float gap = xb - xa;
                        if (gap >= -0.15f && gap <= MaxGapCells && GapFree(grid, aLeft ? a : b, aLeft ? b : a, true))
                        {
                            float x0 = xa - ApronTuck, x1 = xb + ApronTuck;
                            if (x1 - x0 < 0.12f) { float mid = (xa + xb) * 0.5f; x0 = mid - 0.08f; x1 = mid + 0.08f; }
                            AddApronQuad(o, ax, ay, true, x0, x1, Mathf.Max(a.gy0, b.gy0), Mathf.Min(a.gy1, b.gy1));
                            LastGapAprons++;
                            done = true;
                        }
                    }
                }
                if (done) continue;
                if (overlapX > 0.35f)
                {
                    bool aBelow = a.gy1 <= b.gy0;
                    bool bBelow = b.gy1 <= a.gy0;
                    if (aBelow || bBelow)
                    {
                        float ya = aBelow ? a.gy1 : b.gy1;
                        float yb = aBelow ? b.gy0 : a.gy0;
                        float gap = yb - ya;
                        if (gap >= -0.15f && gap <= MaxGapCells && GapFree(grid, aBelow ? a : b, aBelow ? b : a, false))
                        {
                            float y0 = ya - ApronTuck, y1 = yb + ApronTuck;
                            if (y1 - y0 < 0.12f) { float mid = (ya + yb) * 0.5f; y0 = mid - 0.08f; y1 = mid + 0.08f; }
                            AddApronQuad(o, ax, ay, false, Mathf.Max(a.gx0, b.gx0), Mathf.Min(a.gx1, b.gx1), y0, y1);
                            LastGapAprons++;
                        }
                    }
                }
            }
        }
    }

    private static bool GapFree(GridSystem grid, Place left, Place right, bool horizontal)
    {
        if (horizontal)
        {
            float gap = right.gx0 - left.gx1;
            if (gap <= 0.35f) return true;
            int x0 = left.x + left.w, x1 = right.x - 1;
            int y0 = Mathf.Max(left.y, right.y), y1 = Mathf.Min(left.y + left.h, right.y + right.h) - 1;
            for (int x = x0; x <= x1; x++)
                for (int y = y0; y <= y1; y++)
                {
                    GridObject go = grid.GetGridObject(x, y);
                    if (go != null && go.GetPlacedObject() != null) return false;
                }
            return true;
        }
        else
        {
            float gap = right.gy0 - left.gy1;
            if (gap <= 0.35f) return true;
            int y0 = left.y + left.h, y1 = right.y - 1;
            int x0 = Mathf.Max(left.x, right.x), x1 = Mathf.Min(left.x + left.w, right.x + right.w) - 1;
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    GridObject go = grid.GetGridObject(x, y);
                    if (go != null && go.GetPlacedObject() != null) return false;
                }
            return true;
        }
    }

    private static void AddApronQuad(Vector3 o, Vector3 ax, Vector3 ay, bool horizontal, float x0, float x1, float y0, float y1)
    {
        float len = horizontal ? (y1 - y0) : (x1 - x0);
        if (len < 0.15f || (horizontal ? (x1 - x0) : (y1 - y0)) < 0.1f) return;
        float fm = Mathf.Min(0.25f, len * 0.22f);
        float[] ts = { 0f, fm, len - fm, len };
        float[] uxs = { -1f, -0.5f, 0.5f, 1f };
        var verts = new List<Vector2>(8);
        var uvs = new List<Vector2>(8);
        for (int c = 0; c < 4; c++)
        {
            for (int r = 0; r < 2; r++)
            {
                float across = r == 0 ? 0f : 1f;
                float gx, gy;
                if (horizontal) { gx = Mathf.Lerp(x0, x1, across); gy = y0 + ts[c]; }
                else { gx = x0 + ts[c]; gy = Mathf.Lerp(y0, y1, across); }
                Vector3 wp = o + ax * gx + ay * gy;
                verts.Add(new Vector2(wp.x, wp.y));
                uvs.Add(new Vector2(uxs[c], across));
            }
        }
        int baseIdx = apronVerts.Count;
        apronVerts.AddRange(verts);
        apronUvs.AddRange(uvs);
        for (int c = 0; c < 3; c++)
        {
            int i0 = baseIdx + c * 2, i1 = baseIdx + c * 2 + 1, i2 = baseIdx + (c + 1) * 2, i3 = baseIdx + (c + 1) * 2 + 1;
            apronTris.Add(i0); apronTris.Add(i1); apronTris.Add(i2);
            apronTris.Add(i2); apronTris.Add(i1); apronTris.Add(i3);
        }
    }

    private static void BuildEndCaps(GridSystem grid, Vector3 o, Vector3 ax, Vector3 ay, List<Place> roads)
    {
        foreach (Place r in roads)
        {
            for (int s = 0; s < 4; s++)
            {
                if (!IsDeadEndSide(grid, r.x, r.y, r.w, r.h, s)) continue;
                if (!AddEndCap(o, ax, ay, r, s)) continue;
                endCaps.Add(Key(r.x, r.y, s));
                LastEndCaps++;
            }
        }
    }

    private static bool AddEndCap(Vector3 o, Vector3 ax, Vector3 ay, Place r, int side)
    {
        float mx, my, tx, ty, nx, ny, halfLen;
        if (side == 0) { mx = r.x + r.w; my = r.y + r.h * 0.5f; tx = 0f; ty = 1f; nx = 1f; ny = 0f; halfLen = r.h * 0.5f; }
        else if (side == 1) { mx = r.x + r.w * 0.5f; my = r.y + r.h; tx = 1f; ty = 0f; nx = 0f; ny = 1f; halfLen = r.w * 0.5f; }
        else if (side == 2) { mx = r.x; my = r.y + r.h * 0.5f; tx = 0f; ty = 1f; nx = -1f; ny = 0f; halfLen = r.h * 0.5f; }
        else { mx = r.x + r.w * 0.5f; my = r.y; tx = 1f; ty = 0f; nx = 0f; ny = -1f; halfLen = r.w * 0.5f; }
        if (halfLen < 0.1f) return false;
        int baseIdx = capVerts.Count;
        for (int k = 0; k <= CapSegs; k++)
        {
            float e = -1f + 2f * k / CapSegs;
            float along = e * halfLen;
            float bulge = CapDepth * Mathf.Sqrt(Mathf.Max(0f, 1f - e * e));
            float gxi = mx + tx * along - nx * 0.12f, gyi = my + ty * along - ny * 0.12f;
            float gxo = mx + tx * along + nx * bulge, gyo = my + ty * along + ny * bulge;
            Vector3 wi = o + ax * gxi + ay * gyi;
            Vector3 wo = o + ax * gxo + ay * gyo;
            capVerts.Add(new Vector2(wi.x, wi.y));
            capVerts.Add(new Vector2(wo.x, wo.y));
            capUvs.Add(new Vector2(0f, 0.12f));
            capUvs.Add(new Vector2(0f, 1f));
        }
        for (int k = 0; k < CapSegs; k++)
        {
            int i0 = baseIdx + k * 2, i1 = baseIdx + k * 2 + 1, i2 = baseIdx + (k + 1) * 2, i3 = baseIdx + (k + 1) * 2 + 1;
            capTris.Add(i0); capTris.Add(i1); capTris.Add(i2);
            capTris.Add(i2); capTris.Add(i1); capTris.Add(i3);
        }
        return true;
    }

    private static bool InTris(List<Vector2> v, List<int> t, Vector2 p)
    {
        const float eps = 1e-6f;
        for (int i = 0; i + 2 < t.Count; i += 3)
        {
            Vector2 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]];
            float d1 = (p.x - b.x) * (a.y - b.y) - (a.x - b.x) * (p.y - b.y);
            float d2 = (p.x - c.x) * (b.y - c.y) - (b.x - c.x) * (p.y - c.y);
            float d3 = (p.x - a.x) * (c.y - a.y) - (c.x - a.x) * (p.y - a.y);
            bool neg = d1 < -eps || d2 < -eps || d3 < -eps;
            bool pos = d1 > eps || d2 > eps || d3 > eps;
            if (!(neg && pos)) return true;
        }
        return false;
    }
}
