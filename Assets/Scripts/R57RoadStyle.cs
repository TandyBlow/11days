// R57RoadStyle.cs
using System.Collections.Generic;
using UnityEngine;

/// <summary>R57 道路与街景：16 态水彩路面 + 世界连续贴图，按邻接建筑生成人行道/路沿叠加层与路端草边装饰。</summary>
public static class R57RoadStyle
{
    public static bool Enabled = true;
    public static string Scheme = "C";
    public static string EndStyle = "round";
    public static bool Decor = true;

    private const int VariantCount = 3;
    private static Shader roadShader;
    private static Texture2D roadSurface;
    private static Texture2D sideSurface;
    private static readonly Dictionary<int, Material> baseMats = new Dictionary<int, Material>();
    private static readonly Dictionary<int, Material> ovMats = new Dictionary<int, Material>();

    public static bool Sidewalks => Scheme != "B";
    public static float LastRefreshMs { get; private set; }
    public static int LastRefreshTiles { get; private set; }

    // 与路网对齐：+x=1 +y=2 -x=4 -y=8
    private static readonly int[] SideBit = { 1, 2, 4, 8 };
    private static readonly Vector2Int[] TileDir = { new Vector2Int(2, 0), new Vector2Int(0, 2), new Vector2Int(-2, 0), new Vector2Int(0, -2) };
    private static readonly int[] PrevSide = { 3, 2, 3, 2 };
    private static readonly int[] NextSide = { 1, 0, 1, 0 };
    private static readonly Vector2Int[][] FrontCells =
    {
        new[] { new Vector2Int(2, 0), new Vector2Int(2, 1) },
        new[] { new Vector2Int(0, 2), new Vector2Int(1, 2) },
        new[] { new Vector2Int(-1, 0), new Vector2Int(-1, 1) },
        new[] { new Vector2Int(0, -1), new Vector2Int(1, -1) },
    };
    private static readonly string[] OvNames = { "R57Ov0", "R57Ov1", "R57Ov2", "R57Ov3" };
    private const float PxLocal = 0.70710678f;   // PX_CELL / 200
    private const float PyLocal = 0.35355339f;   // HY_CELL / 200

    public static void SetConfig(string scheme, string endStyle, bool decor, bool enabled)
    {
        bool changed = Scheme != scheme || EndStyle != endStyle || Decor != decor || Enabled != enabled;
        Scheme = string.IsNullOrEmpty(scheme) ? "C" : scheme;
        EndStyle = string.IsNullOrEmpty(endStyle) ? "round" : endStyle;
        Decor = decor;
        Enabled = enabled;
        if (changed) RefreshAllRoads();
    }

    public static bool RuntimeActive => R57LabRuntime.IsEnabled || R6Integration.TownActive;

    public static void RefreshAllRoads()
    {
        if (!RuntimeActive) return;
        var sw = System.Diagnostics.Stopwatch.StartNew();
        int n = 0;
        BuildManager bm = BuildManager.Instance;
        if (bm != null && bm.buildingParent != null)
        {
            foreach (BuildingInstance bi in bm.buildingParent.GetComponentsInChildren<BuildingInstance>(true))
            {
                if (bi == null) continue;
                BuildingData d = bi.GetBuildingData();
                if (d != null && d.buildingType == BuildingType.Road && d.name != "r55_boardwalk_2x2")
                {
                    bi.RefreshRoadSprite();
                    n++;
                }
            }
        }
        R1236Seams.RefreshAll();
        sw.Stop();
        LastRefreshMs = (float)sw.Elapsed.TotalMilliseconds;
        LastRefreshTiles = n;
    }

    /// <summary>仅刷新改动足迹附近的路块（含 2 格邻接缓冲，覆盖拼接与路沿衔接）。</summary>
    public static void RefreshAroundRect(GridSystem grid, int x, int y, int w, int h)
    {
        if (!RuntimeActive || grid == null) return;
        var sw = System.Diagnostics.Stopwatch.StartNew();
        const int margin = 4;
        var seen = new HashSet<BuildingInstance>();
        for (int cx = x - margin; cx < x + w + margin; cx++)
        {
            for (int cy = y - margin; cy < y + h + margin; cy++)
            {
                if (cx < 0 || cy < 0) continue;
                PlacedObject po = grid.GetGridObject(cx, cy)?.GetPlacedObject();
                if (po == null) continue;
                BuildingData d = po.GetBuildingData();
                if (d == null || d.buildingType != BuildingType.Road) continue;
                BuildingInstance bi = po.GetInstance();
                if (bi != null) seen.Add(bi);
            }
        }
        foreach (BuildingInstance bi in seen)
        {
            BuildingData d = bi != null ? bi.GetBuildingData() : null;
            if (d != null && d.name != "r55_boardwalk_2x2") bi.RefreshRoadSprite();
        }
        R1236Seams.RefreshAll();
        sw.Stop();
        LastRefreshMs = (float)sw.Elapsed.TotalMilliseconds;
        LastRefreshTiles = seen.Count;
    }

    private static bool IsRoadTile(GridSystem grid, int x, int y)
    {
        if (grid == null) return false;
        PlacedObject po = grid.GetGridObject(x, y)?.GetPlacedObject();
        BuildingData d = po != null ? po.GetBuildingData() : null;
        return d != null && d.buildingType == BuildingType.Road;
    }

    private static bool IsFrontageBuilding(BuildingData d)
    {
        if (d == null) return false;
        return d.buildingType == BuildingType.Residential || d.buildingType == BuildingType.Commercial;
    }

    private static bool[] ComputeFrontage(GridSystem grid, int x, int y)
    {
        bool[] f = new bool[4];
        if (grid == null) return f;
        for (int s = 0; s < 4; s++)
        {
            for (int i = 0; i < FrontCells[s].Length; i++)
            {
                Vector2Int o = FrontCells[s][i];
                PlacedObject po = grid.GetGridObject(x + o.x, y + o.y)?.GetPlacedObject();
                if (po != null && IsFrontageBuilding(po.GetBuildingData())) { f[s] = true; break; }
            }
        }
        return f;
    }

    private static bool FrontageSide(GridSystem grid, int x, int y, int side)
    {
        if (grid == null) return false;
        for (int i = 0; i < FrontCells[side].Length; i++)
        {
            Vector2Int o = FrontCells[side][i];
            PlacedObject po = grid.GetGridObject(x + o.x, y + o.y)?.GetPlacedObject();
            if (po != null && IsFrontageBuilding(po.GetBuildingData())) return true;
        }
        return false;
    }

    public static void ApplyTo(SpriteRenderer sr, int mask, int x, int y)
    {
        if (sr == null) return;
        Transform root = sr.transform;
        BuildingInstance bi = sr.GetComponent<BuildingInstance>();
        BuildingData data = bi != null ? bi.GetBuildingData() : null;
        if (data != null && data.name == "r55_boardwalk_2x2")
        {
            R57RoadDecor.Clear(root);
            return;
        }
        int variant = R54RoadStyle.VariantFor(x, y);
        if (!Enabled || Scheme == "A")
        {
            R57RoadDecor.Clear(root);
            Sprite sp = R54RoadStyle.LoadSprite(mask, variant);
            Material m = R56Paving.ActiveFor(x, y) ? R56Paving.GetMaterial(mask, variant) : R54RoadStyle.GetMaterial(mask, variant);
            if (sp != null) sr.sprite = sp;
            if (m != null) sr.sharedMaterial = m;
            return;
        }
        bool chamfer = EndStyle == "chamfer";
        Sprite baseSp = LoadBaseSprite(mask, variant, chamfer);
        Material baseMat = GetBaseMaterial(mask, variant, chamfer);
        if (baseSp != null) sr.sprite = baseSp;
        if (baseMat != null) sr.sharedMaterial = baseMat;

        GridSystem grid = BuildManager.Instance != null ? BuildManager.Instance.GetGrid() : null;
        bool[] front = ComputeFrontage(grid, x, y);
        UpdateOverlays(root, sr, grid, x, y, front, !R1236Seams.Enabled);
        R57RoadDecor.Update(root, sr, grid, x, y, mask, front, Decor);
    }

    private static void UpdateOverlays(Transform root, SpriteRenderer rootSr, GridSystem grid, int x, int y, bool[] front, bool legacy)
    {
        if (!legacy)
        {
            for (int s = 0; s < 4; s++)
            {
                Transform off = root.Find(OvNames[s]);
                if (off == null) continue;
                SpriteRenderer osr = off.GetComponent<SpriteRenderer>();
                if (osr != null) osr.enabled = false;
            }
            return;
        }
        bool show = Sidewalks;
        for (int s = 0; s < 4; s++)
        {
            bool on = show && front[s];
            if (!on)
            {
                Transform off = root.Find(OvNames[s]);
                if (off != null)
                {
                    SpriteRenderer osr = off.GetComponent<SpriteRenderer>();
                    if (osr != null) osr.enabled = false;
                }
                continue;
            }
            Vector2Int nlo = TileDir[PrevSide[s]];
            Vector2Int nhi = TileDir[NextSide[s]];
            int lo = IsRoadTile(grid, x + nlo.x, y + nlo.y) && FrontageSide(grid, x + nlo.x, y + nlo.y, s) ? 1 : 0;
            int hi = IsRoadTile(grid, x + nhi.x, y + nhi.y) && FrontageSide(grid, x + nhi.x, y + nhi.y, s) ? 1 : 0;
            Transform t = root.Find(OvNames[s]);
            SpriteRenderer osr2;
            R57RoadFollower fol;
            if (t == null)
            {
                GameObject go = new GameObject(OvNames[s]);
                go.transform.SetParent(root, false);
                go.transform.localPosition = Vector3.zero;
                go.transform.localRotation = Quaternion.identity;
                go.transform.localScale = Vector3.one;
                osr2 = go.AddComponent<SpriteRenderer>();
                fol = go.AddComponent<R57RoadFollower>();
            }
            else
            {
                osr2 = t.GetComponent<SpriteRenderer>();
                fol = t.GetComponent<R57RoadFollower>();
            }
            osr2.sprite = Resources.Load<Sprite>($"R57/Overlays/ov_{s}_{lo}{hi}");
            osr2.sharedMaterial = GetOverlayMaterial(s, lo, hi);
            osr2.sortingLayerID = rootSr.sortingLayerID;
            osr2.sortingOrder = rootSr.sortingOrder + 1 + s;
            osr2.color = rootSr.color;
            osr2.enabled = true;
            fol.root = rootSr;
            fol.offset = 1 + s;
            fol.enabled = true;
        }
    }

    private static Sprite LoadBaseSprite(int mask, int variant, bool chamfer)
    {
        string dir = chamfer ? "R57/RoadChamfer" : "R57/Road";
        return Resources.Load<Sprite>($"{dir}/road_{mask:00}_{variant}");
    }

    private static Material GetBaseMaterial(int mask, int variant, bool chamfer)
    {
        int key = ((chamfer ? 1 : 0) * 16 + mask) * VariantCount + variant;
        if (baseMats.TryGetValue(key, out Material cached) && cached != null) return cached;
        if (roadShader == null) roadShader = Resources.Load<Shader>("Shaders/R54Road");
        if (roadShader == null) return null;
        if (roadSurface == null) roadSurface = Resources.Load<Texture2D>("R57/Textures/road_ivory");
        if (roadSurface == null) return null;
        Material m = new Material(roadShader)
        {
            name = $"R57Road_{(chamfer ? "C" : "R")}_{mask:00}_{variant}",
            hideFlags = HideFlags.HideAndDontSave
        };
        string mdir = chamfer ? "R57/RoadMasksChamfer" : "R57/RoadMasks";
        m.SetTexture("_MaskTex", Resources.Load<Texture2D>($"{mdir}/road_{mask:00}_{variant}"));
        m.SetTexture("_SurfaceTex", roadSurface);
        m.SetFloat("_TileU", 8f);
        m.SetFloat("_TileV", 8f);
        baseMats[key] = m;
        return m;
    }

    private static Material GetOverlayMaterial(int side, int lo, int hi)
    {
        int key = side * 4 + lo * 2 + hi;
        if (ovMats.TryGetValue(key, out Material cached) && cached != null) return cached;
        if (roadShader == null) roadShader = Resources.Load<Shader>("Shaders/R54Road");
        if (roadShader == null) return null;
        if (sideSurface == null) sideSurface = Resources.Load<Texture2D>("R57/Textures/sidewalk_slab");
        if (sideSurface == null) return null;
        Material m = new Material(roadShader)
        {
            name = $"R57Sidewalk_{side}_{lo}{hi}",
            hideFlags = HideFlags.HideAndDontSave
        };
        m.SetTexture("_MaskTex", Resources.Load<Texture2D>($"R57/OverlayMasks/ov_{side}_{lo}{hi}"));
        m.SetTexture("_SurfaceTex", sideSurface);
        m.SetFloat("_TileU", 6f);
        m.SetFloat("_TileV", 6f);
        ovMats[key] = m;
        return m;
    }

    public static bool ConfigurePreview(SpriteRenderer sr)
    {
        if (!Enabled || Scheme == "A" || sr == null) return false;
        bool chamfer = EndStyle == "chamfer";
        Sprite sp = LoadBaseSprite(0, 0, chamfer);
        Material m = GetBaseMaterial(0, 0, chamfer);
        if (sp != null) sr.sprite = sp;
        if (m != null) sr.sharedMaterial = m;
        return sp != null;
    }

    public static string DebugInfo()
    {
        Shader sh = Resources.Load<Shader>("Shaders/R54Road");
        return $"r57Enabled={Enabled} scheme={Scheme} end={EndStyle} decor={Decor} sidewalk={Sidewalks} shader={(sh != null ? sh.name : "null")} baseMats={baseMats.Count} ovMats={ovMats.Count} baseSp={(LoadBaseSprite(1, 0, false) != null)} ovSp={(Resources.Load<Sprite>("R57/Overlays/ov_1_11") != null)} lastRefreshMs={LastRefreshMs:0.00} lastTiles={LastRefreshTiles}";
    }
}

/// <summary>叠加层/装饰随道路根节点同步排序。</summary>
public class R57RoadFollower : MonoBehaviour
{
    public SpriteRenderer root;
    public int offset;
    private SpriteRenderer sr;

    private void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
    }

    private void LateUpdate()
    {
        if (root == null || sr == null) return;
        int o = root.sortingOrder + offset;
        if (sr.sortingOrder != o) sr.sortingOrder = o;
        if (sr.sortingLayerID != root.sortingLayerID) sr.sortingLayerID = root.sortingLayerID;
        if (sr.color != root.color) sr.color = root.color;
    }
}

/// <summary>R57 路端踏石与草边野花：确定性坐标种子，不占格、无碰撞。</summary>
public static class R57RoadDecor
{
    private const float PxLocal = 0.70710678f;
    private const float PyLocal = 0.35355339f;
    private static readonly int[] Bits = { 1, 2, 4, 8 };
    private static readonly int[] Opposite = { 2, 3, 0, 1 };

    private static uint Hash(int x, int y, int side, int salt)
    {
        uint h = (uint)(x * 73856093) ^ (uint)(y * 19349663) ^ (uint)((side + 1) * 83492791) ^ (uint)(salt * 2654435761u);
        h ^= h >> 13;
        h *= 1274126177u;
        h ^= h >> 16;
        return h;
    }

    private static float Frac(uint h, int shift)
    {
        return ((h >> shift) & 0xFF) / 255f;
    }

    public static void Clear(Transform root)
    {
        if (root == null) return;
        for (int i = root.childCount - 1; i >= 0; i--)
        {
            Transform c = root.GetChild(i);
            if (c.name.StartsWith("R57Ov") || c.name.StartsWith("R57St") || c.name.StartsWith("R57Fl"))
                Object.DestroyImmediate(c.gameObject);
        }
    }

    public static void Update(Transform root, SpriteRenderer rootSr, GridSystem grid, int x, int y, int mask, bool[] front, bool decor)
    {
        for (int i = root.childCount - 1; i >= 0; i--)
        {
            Transform c = root.GetChild(i);
            if (c.name.StartsWith("R57St") || c.name.StartsWith("R57Fl"))
                Object.DestroyImmediate(c.gameObject);
        }
        if (!decor) return;
        for (int s = 0; s < 4; s++)
        {
            if ((mask & Bits[s]) != 0 || front[s]) continue;
            uint h = Hash(x, y, s, 1);
            bool stoneSide = DeadEndSide(grid, x, y, mask, s) && Frac(h, 0) < 0.90f;
            if (stoneSide)
            {
                // 死端外侧：三块踏石越过路端落在草地
                SpawnStone(root, rootSr, x, y, s, -0.02f, 0.13f + 0.05f * Frac(h, 8), 0.11f + 0.03f * Frac(h, 16), (int)(Frac(h, 24) * 6f) % 6);
                SpawnStone(root, rootSr, x, y, s, 0.26f + 0.12f * Frac(h, 4), 0.24f + 0.08f * Frac(h, 12), 0.10f + 0.03f * Frac(h, 20), (int)(Frac(h, 28) * 6f) % 6);
                SpawnStone(root, rootSr, x, y, s, -0.22f - 0.10f * Frac(h, 6), 0.30f + 0.08f * Frac(h, 14), 0.09f + 0.03f * Frac(h, 22), (int)(Frac(h, 30) * 6f) % 6);
                continue;
            }
            uint hf = Hash(x, y, s, 2);
            if (Frac(hf, 0) < 0.30f)
            {
                float t = 0.30f + 1.40f * Frac(hf, 8);
                float off = 0.14f + 0.26f * Frac(hf, 16);
                float scale = 0.10f + 0.045f * Frac(hf, 22);
                int idx = (int)(Frac(hf, 25) * 6f) % 6;
                SpawnFlower(root, rootSr, x, y, s, t, off, scale, idx);
            }
        }
    }

    private static bool IsRoad(GridSystem grid, int x, int y)
    {
        if (grid == null) return false;
        PlacedObject po = grid.GetGridObject(x, y)?.GetPlacedObject();
        BuildingData d = po != null ? po.GetBuildingData() : null;
        return d != null && d.buildingType == BuildingType.Road;
    }

    private static readonly Vector2Int[] TileDir = { new Vector2Int(2, 0), new Vector2Int(0, 2), new Vector2Int(-2, 0), new Vector2Int(0, -2) };

    /// <summary>死端判定：正对边断开且后方连通；并排宽路需平行车道同样断开。</summary>
    private static bool DeadEndSide(GridSystem grid, int x, int y, int mask, int s)
    {
        int opp = Opposite[s];
        if ((mask & Bits[opp]) == 0) return false;
        Vector2Int dOpp = TileDir[opp];
        bool anyPerp = false;
        for (int p = 0; p < 4; p++)
        {
            if (p == s || p == opp) continue;
            if ((mask & Bits[p]) == 0) continue;
            anyPerp = true;
            Vector2Int d = TileDir[p];
            if (IsRoad(grid, x + d.x + dOpp.x, y + d.y + dOpp.y)) return true;
        }
        return !anyPerp;
    }

    private static Vector2 LocalPos(int side, float t, float off)
    {
        float gx, gy;
        if (side == 0) { gx = 2f + off; gy = t; }
        else if (side == 1) { gx = t; gy = 2f + off; }
        else if (side == 2) { gx = -off; gy = t; }
        else { gx = t; gy = -off; }
        return new Vector2((gx - gy) * PxLocal, (gx + gy) * PyLocal);
    }

    private static void SpawnStone(Transform root, SpriteRenderer rootSr, int x, int y, int side, float tOff, float off, float scale, int idx)
    {
        Sprite sp = Resources.Load<Sprite>($"R57/RoadDecor/stone_{idx}");
        if (sp == null) return;
        float t = 1.0f + tOff;
        var go = new GameObject("R57St" + side + "_" + idx);
        go.transform.SetParent(root, false);
        Vector2 p = LocalPos(side, t, off);
        go.transform.localPosition = new Vector3(p.x, p.y, 0f);
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = new Vector3(scale, scale, 1f);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sp;
        sr.sortingLayerID = rootSr.sortingLayerID;
        sr.sortingOrder = rootSr.sortingOrder + 2;
        R57RoadFollower f = go.AddComponent<R57RoadFollower>();
        f.root = rootSr;
        f.offset = 2;
    }

    private static void SpawnFlower(Transform root, SpriteRenderer rootSr, int x, int y, int side, float t, float off, float scale, int idx)
    {
        Sprite sp = Resources.Load<Sprite>($"R57/RoadDecor/flower_{idx}");
        if (sp == null) return;
        var go = new GameObject("R57Fl" + side + "_" + idx);
        go.transform.SetParent(root, false);
        Vector2 p = LocalPos(side, t, off);
        go.transform.localPosition = new Vector3(p.x, p.y, 0f);
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = new Vector3(scale, scale, 1f);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sp;
        sr.sortingLayerID = rootSr.sortingLayerID;
        sr.sortingOrder = rootSr.sortingOrder + 2;
        R57RoadFollower f = go.AddComponent<R57RoadFollower>();
        f.root = rootSr;
        f.offset = 2;
    }
}
