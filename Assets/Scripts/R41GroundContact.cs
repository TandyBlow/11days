// R41: type-aware ground transitions around buildings (patch, entrance stones, edge scatter).
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class R41GroundContact : MonoBehaviour
{
    private const int PatchOrder = -3000;
    private const int ScatterOrder = -2990;

    private static Sprite dirtPatch, stonePatch, farmPatch, mossPatch, pathStone, gravelPatch;
    private static Sprite[] pebbles, tufts, flowers;
    private static Transform container;

    private static Sprite LoadSprite(string name)
    {
        var tex = Resources.Load<Texture2D>("R41Ground/" + name);
        if (tex == null) return null;
        var s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        s.hideFlags = HideFlags.DontSave;
        return s;
    }

    private static void LoadAssets()
    {
        if (dirtPatch != null) return;
        dirtPatch = LoadSprite("contact_dirt");
        stonePatch = LoadSprite("contact_stone");
        farmPatch = LoadSprite("contact_farm_v3");
        mossPatch = LoadSprite("contact_moss");
        gravelPatch = LoadSprite("contact_gravel");
        pathStone = LoadSprite("path_stone");
        pebbles = new Sprite[6];
        for (int i = 0; i < pebbles.Length; i++) pebbles[i] = LoadSprite("scatter_pebble_" + i);
        tufts = new Sprite[6];
        for (int i = 0; i < tufts.Length; i++) tufts[i] = LoadSprite("scatter_tuft_" + i);
        flowers = new Sprite[3];
        for (int i = 0; i < flowers.Length; i++) flowers[i] = LoadSprite("flower_" + i);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (!R41Route.Enabled) return;
        SceneManager.sceneLoaded += (scene, mode) =>
        {
            if (scene.name == "SampleScene") new GameObject("[R41GroundContact]").AddComponent<R41GroundContact>();
        };
        if (SceneManager.GetActiveScene().name == "SampleScene")
            new GameObject("[R41GroundContact]").AddComponent<R41GroundContact>();
    }

    private float scanTimer;
    private int lastLayout = -1;
    private bool lastR40;
    private static R41GroundContact instance;

    private void Awake() { instance = this; }

    /// <summary>3D visual swapped in/out: force the contact layers to rebuild.</summary>
    public static void Invalidate()
    {
        if (instance != null) instance.lastLayout = -2;
    }

    private void Update()
    {
        scanTimer -= Time.unscaledDeltaTime;
        if (scanTimer > 0f) return;
        scanTimer = 1.5f;
        BuildManager bm = BuildManager.Instance;
        GridSystem grid = bm != null ? bm.GetGrid() : null;
        int layout = grid != null ? grid.GetAllPlacedObjects().Count : 0;
        bool r40 = Object.FindObjectOfType<R40Showcase>() != null;
        if (layout == lastLayout && r40 == lastR40) return;
        lastLayout = layout;
        lastR40 = r40;
        Rebuild(grid);
    }

    private void Rebuild(GridSystem grid)
    {
        LoadAssets();
        // stale containers from earlier rebuilds/duplicate instances
        foreach (var t in Object.FindObjectsOfType<Transform>())
            if (t.name == "[R41ContactRoots]") Destroy(t.gameObject);
        container = new GameObject("[R41ContactRoots]").transform;

        var footprints = new List<Vector4>();
        foreach (BuildingInstance b in Object.FindObjectsOfType<BuildingInstance>())
        {
            if (b == null || !b.isActiveAndEnabled) continue;
            if (b.GetComponent<R41ThreeDVisual>() != null) continue;
            BuildingData data = b.GetBuildingData();
            if (data == null || data.buildingType == BuildingType.Road) continue;
            var sr = b.GetComponent<SpriteRenderer>();
            if (sr == null || sr.sprite == null) continue;
            footprints.Add(new Vector4(b.transform.position.x, b.transform.position.y, sr.bounds.size.x, (int)data.buildingType));
            float fw = (data.width + data.height) * 0.70710678f * 0.2f;
            BuildOne(b.transform, sr.bounds, data.buildingType, sr.sortingOrder, footprints, grid, fw);
        }
        BuildR40(footprints);
        AddRoadEdges(footprints);
        ScatterMeadow(footprints);
    }

    // local grass-density patches: a few seeded clumps around homes, no uniform lawn
    private void ScatterMeadow(List<Vector4> buildings)
    {
        if (tufts == null) return;
        var roads = new List<Vector4>();
        var occupied = new List<Vector4>();
        foreach (BuildingInstance b in Object.FindObjectsOfType<BuildingInstance>())
        {
            if (b == null || !b.isActiveAndEnabled) continue;
            BuildingData data = b.GetBuildingData();
            if (data == null) continue;
            if (data.buildingType == BuildingType.Road)
            {
                roads.Add(new Vector4(b.transform.position.x, b.transform.position.y, 0f, 0f));
                continue;
            }
            occupied.Add(new Vector4(b.transform.position.x, b.transform.position.y, FootRadius(b), 0f));
        }
        var r40 = new List<Vector3>();
        foreach (Transform t in Object.FindObjectsOfType<Transform>())
            if (t.name.StartsWith("R40_")) r40.Add(t.position);
        float ps = Mathf.Max(0.001f, Mathf.Abs(transform.lossyScale.x));
        foreach (BuildingInstance b in Object.FindObjectsOfType<BuildingInstance>())
        {
            if (b == null || !b.isActiveAndEnabled) continue;
            BuildingData data = b.GetBuildingData();
            if (data == null || (data.buildingType != BuildingType.Residential && data.buildingType != BuildingType.Commercial)) continue;
            float r0 = FootRadius(b);
            int seed = Mathf.RoundToInt(b.transform.position.x * 733f) ^ Mathf.RoundToInt(b.transform.position.y * 511f);
            var rng = new System.Random(seed);
            int placed = 0;
            for (int attempt = 0; attempt < 12 && placed < 2; attempt++)
            {
                float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
                float dist = r0 + 0.30f + (float)rng.NextDouble() * 0.60f;
                Vector3 p = new Vector3(b.transform.position.x + Mathf.Cos(ang) * dist * 1.1f,
                    b.transform.position.y + Mathf.Sin(ang) * dist * 0.65f, 0f);
                if (NearRoad(p, roads, new Vector4(float.MaxValue, float.MaxValue, 0f, 0f))) continue;
                bool blocked = false;
                foreach (Vector4 o in occupied)
                {
                    float dx = p.x - o.x, dy = p.y - o.y;
                    float rr = o.z + 0.22f;
                    if (dx * dx + dy * dy < rr * rr) { blocked = true; break; }
                }
                if (blocked) continue;
                foreach (Vector3 q in r40) if ((q - p).sqrMagnitude < 0.56f) { blocked = true; break; }
                if (blocked) continue;
                placed++;
                PlaceClump(p, rng, ps);
            }
        }

        // broad density patches in the open meadow between the buildings
        var area = new Bounds();
        bool hasArea = false;
        foreach (Vector4 o in occupied)
        {
            var c = new Vector3(o.x, o.y, 0f);
            if (hasArea) area.Encapsulate(c); else { area = new Bounds(c, Vector3.zero); hasArea = true; }
        }
        if (!hasArea) return;
        area.Expand(new Vector3(4.0f, 2.6f, 0f));
        var arng = new System.Random(20261207);
        int scattered = 0;
        for (int i = 0; i < 64 && scattered < 16; i++)
        {
            Vector3 p = new Vector3(
                area.center.x + ((float)arng.NextDouble() - 0.5f) * area.size.x,
                area.center.y + ((float)arng.NextDouble() - 0.5f) * area.size.y, 0f);
            bool blocked = false;
            if (NearRoad(p, roads, new Vector4(float.MaxValue, float.MaxValue, 0f, 0f))) blocked = true;
            if (!blocked)
                foreach (Vector4 o in occupied)
                {
                    float dx = p.x - o.x, dy = p.y - o.y;
                    float rr = o.z + 0.25f;
                    if (dx * dx + dy * dy < rr * rr) { blocked = true; break; }
                }
            if (!blocked)
                foreach (Vector3 q in r40) if ((q - p).sqrMagnitude < 0.56f) { blocked = true; break; }
            if (blocked) continue;
            scattered++;
            PlaceClump(p, arng, ps);
        }
        // 独立的野花小丛：草甸要有花色，不能只靠草簇附带
        int patches = 0;
        for (int i = 0; i < 96 && patches < 14; i++)
        {
            Vector3 p = new Vector3(
                area.center.x + ((float)arng.NextDouble() - 0.5f) * area.size.x,
                area.center.y + ((float)arng.NextDouble() - 0.5f) * area.size.y, 0f);
            bool blocked = NearRoad(p, roads, new Vector4(float.MaxValue, float.MaxValue, 0f, 0f));
            if (!blocked)
                foreach (Vector4 o in occupied)
                {
                    float dx = p.x - o.x, dy = p.y - o.y;
                    float rr = o.z + 0.30f;
                    if (dx * dx + dy * dy < rr * rr) { blocked = true; break; }
                }
            if (blocked) continue;
            patches++;
            PlaceFlowerPatch(p, arng, ps);
        }

        // 全图稀疏野草：开岛远处也要有植被，不只围着建筑
        GridSystem g = BuildManager.Instance != null ? BuildManager.Instance.GetGrid() : null;
        if (g != null)
        {
            var irng = new System.Random(771);
            int placedFar = 0;
            for (int i = 0; i < 280 && placedFar < 48; i++)
            {
                int gx = irng.Next(0, g.width);
                int gy = irng.Next(0, g.height);
                if (!g.CanBuildArea(gx, gy, 1, 1)) continue;
                Vector3 p = g.GetWorldPosition(gx, gy);
                bool blocked = NearRoad(p, roads, new Vector4(float.MaxValue, float.MaxValue, 0f, 0f));
                if (!blocked)
                    foreach (Vector4 o in occupied)
                    {
                        float dx = p.x - o.x, dy = p.y - o.y;
                        float rr = o.z + 0.28f;
                        if (dx * dx + dy * dy < rr * rr) { blocked = true; break; }
                    }
                if (!blocked)
                    foreach (Vector3 q in r40) if ((q - p).sqrMagnitude < 0.56f) { blocked = true; break; }
                if (blocked) continue;
                placedFar++;
                double r = irng.NextDouble();
                if (r < 0.50) PlaceClump(p, irng, ps);
                else if (r < 0.86) PlaceFlowerPatch(p, irng, ps);
                else PlacePebble(p, irng, ps);
            }
        }
    }

    private void PlacePebble(Vector3 p, System.Random rng, float ps)
    {
        if (pebbles == null || pebbles.Length == 0) return;
        var go = new GameObject("R41MeadowPebble");
        go.transform.SetParent(container, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = pebbles[rng.Next(pebbles.Length)];
        sr.sortingLayerName = "Building";
        sr.sortingOrder = 1 + rng.Next(4);
        float size = 0.07f + (float)rng.NextDouble() * 0.09f;
        sr.color = new Color(0.90f + (float)rng.NextDouble() * 0.10f, 0.90f + (float)rng.NextDouble() * 0.10f,
            0.90f + (float)rng.NextDouble() * 0.10f, 0.85f + (float)rng.NextDouble() * 0.15f);
        go.transform.position = new Vector3(p.x, p.y, 0.006f);
        go.transform.rotation = Quaternion.Euler(0f, 0f, (float)rng.NextDouble() * 360f);
        go.transform.localScale = new Vector3(size / (0.64f * ps), size / (0.64f * ps), 1f);
    }

    private void PlaceFlowerPatch(Vector3 p, System.Random rng, float ps)
    {
        if (flowers == null || flowers.Length == 0) return;
        int n = 2 + rng.Next(3);
        for (int i = 0; i < n; i++)
        {
            var go = new GameObject("R41MeadowFlower");
            go.transform.SetParent(container, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = flowers[rng.Next(flowers.Length)];
            sr.sortingLayerName = "Building";
            sr.sortingOrder = 2 + rng.Next(5);
            float size = 0.09f + (float)rng.NextDouble() * 0.08f;
            sr.color = new Color(0.90f + (float)rng.NextDouble() * 0.10f, 0.90f + (float)rng.NextDouble() * 0.10f,
                0.86f + (float)rng.NextDouble() * 0.12f, 0.85f + (float)rng.NextDouble() * 0.15f);
            go.transform.position = new Vector3(
                p.x + ((float)rng.NextDouble() - 0.5f) * 0.42f,
                p.y + ((float)rng.NextDouble() - 0.5f) * 0.26f, 0.007f);
            go.transform.rotation = Quaternion.Euler(0f, 0f, ((float)rng.NextDouble() - 0.5f) * 24f);
            go.transform.localScale = new Vector3(size / (0.48f * ps), size / (0.48f * ps), 1f);
        }
    }

    private void PlaceClump(Vector3 p, System.Random rng, float ps)
    {
        int n = 3 + rng.Next(4);
        for (int i = 0; i < n; i++)
        {
            float ox = (float)(rng.NextDouble() - 0.5) * 0.42f;
            float oy = (float)(rng.NextDouble() - 0.5) * 0.28f;
            var go = new GameObject("R41MeadowTuft");
            go.transform.SetParent(container, false);
            var tsr = go.AddComponent<SpriteRenderer>();
            tsr.sprite = tufts[rng.Next(tufts.Length)];
            tsr.flipX = rng.NextDouble() < 0.5;
            tsr.sortingLayerName = "Building";
            tsr.sortingOrder = 1 + rng.Next(6);
            // long tail of small tufts, few taller ones; varied hue stops the mechanical rows
            float size = 0.08f + Mathf.Pow((float)rng.NextDouble(), 1.6f) * 0.20f;
            tsr.color = new Color(0.56f + (float)rng.NextDouble() * 0.22f, 0.78f + (float)rng.NextDouble() * 0.12f,
                0.50f + (float)rng.NextDouble() * 0.20f, 0.72f + (float)rng.NextDouble() * 0.28f);
            go.transform.position = new Vector3(p.x + ox, p.y + oy, 0.008f);
            go.transform.rotation = Quaternion.Euler(0f, 0f, ((float)rng.NextDouble() - 0.5f) * 16f);
            go.transform.localScale = new Vector3(size / (0.32f * ps), size / (0.32f * ps), 1f);
        }
        // 约三成草簇带一朵野花，稀疏地点亮草甸
        if (flowers != null && flowers.Length > 0 && rng.NextDouble() < 0.30)
        {
            int extra = rng.NextDouble() < 0.25 ? 2 : 1;
            for (int i = 0; i < extra; i++)
            {
                var go = new GameObject("R41MeadowFlower");
                go.transform.SetParent(container, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = flowers[rng.Next(flowers.Length)];
                sr.sortingLayerName = "Building";
                sr.sortingOrder = 2 + rng.Next(5);
                float size = 0.09f + (float)rng.NextDouble() * 0.08f;
                sr.color = new Color(0.90f + (float)rng.NextDouble() * 0.10f, 0.90f + (float)rng.NextDouble() * 0.10f,
                    0.86f + (float)rng.NextDouble() * 0.12f, 0.85f + (float)rng.NextDouble() * 0.15f);
                go.transform.position = new Vector3(
                    p.x + ((float)rng.NextDouble() - 0.5f) * 0.5f,
                    p.y + ((float)rng.NextDouble() - 0.5f) * 0.3f, 0.007f);
                go.transform.rotation = Quaternion.Euler(0f, 0f, ((float)rng.NextDouble() - 0.5f) * 24f);
                go.transform.localScale = new Vector3(size / (0.48f * ps), size / (0.48f * ps), 1f);
            }
        }
    }

    private static float FootRadius(BuildingInstance b)
    {
        var vis = b.GetComponent<R41ThreeDVisual>();
        if (vis != null && vis.renderers != null)
        {
            var bb = new Bounds(b.transform.position, Vector3.zero);
            bool any = false;
            foreach (var r in vis.renderers)
            {
                if (r == null) continue;
                if (any) bb.Encapsulate(r.bounds); else { bb = r.bounds; any = true; }
            }
            if (any) return Mathf.Max(bb.extents.x, bb.extents.y);
        }
        var sr = b.GetComponent<SpriteRenderer>();
        if (sr != null && sr.sprite != null) return Mathf.Max(sr.bounds.extents.x, sr.bounds.extents.y);
        return 0.35f;
    }

    // road-edge weeds and gravel: only on grass sides, one or two per road tile
    private void AddRoadEdges(List<Vector4> buildings)
    {
        if (pebbles == null || tufts == null) return;
        var roads = new List<Vector4>();
        foreach (BuildingInstance b in Object.FindObjectsOfType<BuildingInstance>())
        {
            if (b == null || !b.isActiveAndEnabled) continue;
            BuildingData data = b.GetBuildingData();
            if (data == null || data.buildingType != BuildingType.Road) continue;
            var sr = b.GetComponent<SpriteRenderer>();
            if (sr == null || sr.sprite == null) continue;
            roads.Add(new Vector4(b.transform.position.x, b.transform.position.y, sr.bounds.size.x, sr.sortingOrder));
        }
        foreach (Vector4 r in roads)
        {
            int seed = Mathf.RoundToInt(r.x * 619f) ^ Mathf.RoundToInt(r.y * 941f);
            var rng = new System.Random(seed);
            float hw = Mathf.Max(0.12f, r.z * 0.5f);
            float hh = hw * 0.5f;
            for (int k = 0; k < 4; k++)
            {
                bool side = k < 2;
                float sx = side ? (k == 0 ? -hw + 0.03f : hw - 0.03f) : (float)(rng.NextDouble() - 0.5) * hw;
                float sy = side ? (float)(rng.NextDouble() - 0.5) * hh * 0.5f : (k == 2 ? -hh + 0.02f : hh - 0.02f);
                Vector3 p = new Vector3(r.x + sx, r.y + sy, 0f);
                if (NearRoad(p, roads, r)) continue;
                if (NearAnyBuilding(p, buildings)) continue;
                Sprite s = rng.NextDouble() < 0.55 ? tufts[rng.Next(tufts.Length)] : pebbles[rng.Next(pebbles.Length)];
                var go = new GameObject(rng.NextDouble() < 0.55 ? "R41VergeTuft" : "R41VergeStone");
                go.transform.SetParent(container, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = s;
                sr.sortingLayerName = "Building";
                sr.sortingOrder = (int)r.w + 2 + rng.Next(0, 3);
                float size = 0.08f + (float)rng.NextDouble() * 0.06f;
                if (s == pebbles[0] || System.Array.IndexOf(pebbles, s) >= 0)
                    sr.color = new Color(0.95f, 0.90f, 0.82f, 0.40f + (float)rng.NextDouble() * 0.15f);
                else
                    sr.color = new Color(0.82f + (float)rng.NextDouble() * 0.12f, 0.94f, 0.82f, 0.7f + (float)rng.NextDouble() * 0.25f);
                go.transform.position = new Vector3(p.x, p.y, 0.009f);
                float ps = Mathf.Max(0.001f, Mathf.Abs(transform.lossyScale.x));
                go.transform.localScale = new Vector3(size / (0.32f * ps), size / (0.32f * ps), 1f);
            }
        }
    }

    private static bool NearRoad(Vector3 p, List<Vector4> roads, Vector4 self)
    {
        foreach (Vector4 o in roads)
        {
            if (Mathf.Abs(o.x - self.x) < 0.01f && Mathf.Abs(o.y - self.y) < 0.01f) continue;
            float dx = p.x - o.x, dy = p.y - o.y;
            if (dx * dx + dy * dy < 0.30f * 0.30f) return true;
        }
        return false;
    }

    private static bool NearAnyBuilding(Vector3 p, List<Vector4> buildings)
    {
        foreach (Vector4 o in buildings)
        {
            float dx = p.x - o.x, dy = p.y - o.y;
            if (dx * dx + dy * dy < 0.30f * 0.30f) return true;
        }
        return false;
    }

    private void BuildOne(Transform root, Bounds bounds, BuildingType type, int order, List<Vector4> others, GridSystem grid, float footprintWidth, string kind = null)
    {
        if (type == BuildingType.Decoration) return;
        Vector3 basePoint = new Vector3(bounds.center.x, bounds.min.y, 0f);
        float w = footprintWidth > 0.01f ? footprintWidth : Mathf.Max(0.35f, bounds.size.x);
        // dense rows leave no room; shrinking the contact layers stops the brown overlap
        float free = 9f;
        foreach (Vector4 o in others)
        {
            if (Mathf.Abs(o.x - root.position.x) < 0.01f && Mathf.Abs(o.y - root.position.y) < 0.01f) continue;
            float dx = o.x - root.position.x, dy = o.y - root.position.y;
            float d = Mathf.Sqrt(dx * dx + dy * dy) - (w * 0.5f + Mathf.Max(0.25f, o.z) * 0.5f);
            if (d < free) free = d;
        }
        if (free < 0.10f) return;
        float shrink = Mathf.Clamp01(0.55f + 0.45f * (free - 0.10f) / 0.35f);
        float cw = w * shrink;
        AddPatch(root, basePoint, cw, type, order, kind);
        Scatter(root, basePoint, cw, type, others, root.position, order);
        if (type == BuildingType.Residential || type == BuildingType.Commercial)
            AddEntrance(root, basePoint, cw, grid, order);
        // the legacy uniform patch is replaced by the type-aware layers
        foreach (Transform child in root)
        {
            if (child.name == "GroundPatch" || child.name == "EntranceApron" || child.name == "GroundShadow" || child.name == "ContactShadow")
                child.gameObject.SetActive(false);
        }
    }

    private void BuildR40(List<Vector4> others)
    {
        var seen = new HashSet<int>();
        foreach (MeshRenderer r in Object.FindObjectsOfType<MeshRenderer>())
        {
            if (r == null) continue;
            Material m = r.sharedMaterial;
            if (m == null || m.shader == null || !(m.shader.name == "R41/NprBuilding" || m.shader.name == "R40/NprBuilding")) continue;
            Transform root = r.transform;
            while (root.parent != null && !root.name.StartsWith("R40_")) root = root.parent;
            if (!seen.Add(root.GetInstanceID())) continue;

            Bounds bounds = new Bounds(root.position, Vector3.zero);
            bool has = false;
            foreach (MeshRenderer mr in root.GetComponentsInChildren<MeshRenderer>())
            {
                if (mr.sharedMaterial == null || !(mr.sharedMaterial.shader.name == "R41/NprBuilding" || mr.sharedMaterial.shader.name == "R40/NprBuilding")) continue;
                if (has) bounds.Encapsulate(mr.bounds); else { bounds = mr.bounds; has = true; }
            }
            if (!has) continue;
            string n = root.name.ToLowerInvariant();
            BuildingType type = n.Contains("shop") || n.Contains("tower") ? BuildingType.Commercial : BuildingType.Residential;
            footprintsAdd(others, bounds, type);
            string kindName = n.Contains("hut") ? "hut" : n.Contains("shop") ? "shop" : n.Contains("tower") ? "tower" : "bungalow";
            var cb = new Bounds(new Vector3(root.position.x, bounds.center.y, 0f), bounds.size);
            BuildOne(root, cb, type, r.sortingOrder, others, null, 1.13f, kindName);
        }
    }

    private static void footprintsAdd(List<Vector4> list, Bounds b, BuildingType type)
    {
        list.Add(new Vector4(b.center.x, b.center.y, b.size.x, (int)type));
    }

    private void AddPatch(Transform root, Vector3 basePoint, float w, BuildingType type, int order, string kind)
    {
        Sprite top = null, under = null;
        Color topColor = Color.white, underColor = Color.white;
        float topScale = 1.36f, underScale = 1f;
        if (kind == "hut")
        {
            top = dirtPatch; topColor = new Color(0.92f, 0.78f, 0.60f, 0.62f); topScale = 1.30f;
            under = gravelPatch; underColor = new Color(0.92f, 0.87f, 0.80f, 0.38f); underScale = 1.55f;
        }
        else if (kind == "bungalow")
        {
            top = stonePatch; topColor = new Color(1f, 0.96f, 0.88f, 0.60f); topScale = 1.32f;
            under = dirtPatch; underColor = new Color(1f, 0.92f, 0.78f, 0.28f); underScale = 1.55f;
        }
        else if (kind == "shop")
        {
            top = stonePatch; topColor = new Color(1f, 0.97f, 0.90f, 0.60f); topScale = 1.45f;
            under = dirtPatch; underColor = new Color(1f, 0.93f, 0.82f, 0.24f); underScale = 1.70f;
        }
        else if (kind == "tower")
        {
            top = stonePatch; topColor = new Color(1f, 0.96f, 0.88f, 0.60f); topScale = 1.38f;
            under = gravelPatch; underColor = new Color(0.96f, 0.93f, 0.86f, 0.28f); underScale = 1.60f;
        }
        else
        {
            switch (type)
            {
                case BuildingType.Commercial: top = stonePatch; topColor = new Color(1f, 0.97f, 0.90f, 0.58f); topScale = 1.50f; break;
                case BuildingType.Farmland: top = farmPatch; topColor = new Color(1f, 0.96f, 0.88f, 0.66f); topScale = 1.0f; break;
                case BuildingType.Decoration: top = mossPatch; topColor = new Color(1f, 1f, 1f, 0.26f); topScale = 1.2f; break;
                default: top = dirtPatch; topColor = new Color(1f, 0.94f, 0.82f, 0.55f); topScale = 1.24f; break;
            }
        }
        if (under != null) AddDecal(root, basePoint, w * underScale, under, underColor, order - 4, 0.004f);
        if (top != null) AddDecal(root, basePoint, w * topScale, top, topColor, order - 3, 0.005f);
        if (kind == "tower")
            AddDecal(root, basePoint + new Vector3(0f, -w * 0.42f, 0f), w * 0.50f, dirtPatch,
                new Color(1f, 0.90f, 0.78f, 0.40f), order - 3, 0.006f);
        if (kind == "hut")
            AddDecal(root, basePoint + new Vector3(0f, -w * 0.26f, 0f), w * 0.62f, dirtPatch,
                new Color(0.95f, 0.84f, 0.68f, 0.50f), order - 2, 0.006f);
    }

    private void AddDecal(Transform root, Vector3 basePoint, float targetW, Sprite s, Color color, int order, float z)
    {
        if (s == null) return;
        var go = new GameObject("R41ContactPatch");
        go.transform.SetParent(container, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = s;
        sr.color = color;
        sr.sortingLayerName = "Building";
        sr.sortingOrder = order;
        float targetH = targetW * 0.5f;
        float ps = 1f; // decals live under the global container, not the scaled building root
        go.transform.position = new Vector3(basePoint.x, basePoint.y + targetH * 0.5f, z);
        go.transform.localScale = new Vector3(targetW / (s.bounds.size.x * ps), targetH / (s.bounds.size.y * ps), 1f);
    }

    private void Scatter(Transform root, Vector3 basePoint, float w, BuildingType type, List<Vector4> others, Vector3 self, int order)
    {
        if (pebbles == null || tufts == null) return;
        int seed = Mathf.RoundToInt(basePoint.x * 131f) ^ Mathf.RoundToInt(basePoint.y * 977f);
        var rng = new System.Random(seed);
        int count = type == BuildingType.Commercial ? 14 : type == BuildingType.Decoration ? 6 : 11;
        for (int i = 0; i < count; i++)
        {
            float a = (float)rng.NextDouble() * Mathf.PI * 2f;
            float r = 0.72f + (float)rng.NextDouble() * 0.36f;
            Vector3 p = basePoint + new Vector3(Mathf.Cos(a) * w * 0.58f * r, Mathf.Sin(a) * w * 0.29f * r + w * 0.24f, 0f);
            if (NearOther(p, others, self)) continue;
            bool stone = type == BuildingType.Commercial ? rng.NextDouble() < 0.7 : rng.NextDouble() < 0.35;
            Sprite s = stone ? pebbles[rng.Next(pebbles.Length)] : tufts[rng.Next(tufts.Length)];
            var go = new GameObject(stone ? "R41Pebble" : "R41Tuft");
            go.transform.SetParent(container, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = s;
            sr.sortingLayerName = "Building";
            sr.sortingOrder = order - 2 + rng.Next(0, 2);
            float size = stone ? 0.07f + (float)rng.NextDouble() * 0.06f : 0.10f + (float)rng.NextDouble() * 0.08f;
            if (stone)
                sr.color = new Color(0.95f, 0.90f, 0.82f, 0.40f + (float)rng.NextDouble() * 0.15f);
            else
                sr.color = new Color(0.85f + (float)rng.NextDouble() * 0.15f, 0.95f, 0.85f, 0.75f + (float)rng.NextDouble() * 0.25f);
            float ps = 1f; // decals live under the global container, not the scaled building root
            go.transform.position = new Vector3(p.x, p.y, 0.006f);
            float flip = rng.NextDouble() < 0.5 ? -1f : 1f;
            go.transform.localScale = new Vector3(size * flip / (0.32f * ps), size / (0.32f * ps), 1f);
        }
    }

    private static bool NearOther(Vector3 p, List<Vector4> others, Vector3 self)
    {
        foreach (Vector4 o in others)
        {
            if (Mathf.Abs(o.x - self.x) < 0.01f && Mathf.Abs(o.y - self.y) < 0.01f) continue;
            float dx = p.x - o.x;
            float dy = p.y - o.y;
            if (dx * dx + dy * dy < 0.42f * 0.42f) return true;
        }
        return false;
    }

    private void AddEntrance(Transform root, Vector3 basePoint, float w, GridSystem grid, int order)
    {
        bool hasRoad = false;
        float roadDistance = 0.45f;
        Vector3 target = basePoint + new Vector3(0f, -roadDistance, 0f);
        if (grid != null)
        {
            float best = 2.6f;
            foreach (PlacedObject placed in grid.GetAllPlacedObjects())
            {
                BuildingData data = placed.GetBuildingData();
                if (data == null || data.buildingType != BuildingType.Road) continue;
                Vector3 road = grid.GetWorldPosition(placed.GetOriginX() + data.width / 2, placed.GetOriginY() + data.height / 2);
                Vector2 d = new Vector2(road.x - basePoint.x, road.y - basePoint.y);
                if (d.y > 0.25f) continue;
                if (d.magnitude < 0.3f || d.magnitude >= best) continue;
                best = d.magnitude;
                target = new Vector3(road.x, road.y, 0f);
                hasRoad = true;
                roadDistance = Mathf.Min(best, 1.25f);
            }
        }
        Vector2 toTarget = new Vector2(target.x - basePoint.x, target.y - basePoint.y);
        Vector2 rightDown = new Vector2(0.894f, -0.447f);
        Vector2 leftDown = new Vector2(-0.894f, -0.447f);
        Vector2 dir = Vector2.Dot(toTarget, rightDown) >= Vector2.Dot(toTarget, leftDown) ? rightDown : leftDown;
        float along = hasRoad ? Mathf.Clamp(Vector2.Dot(toTarget, dir), 0.34f, 1.10f) : 0.42f;
        if (pathStone == null) return;
        int steps = hasRoad ? 5 : 4;
        float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        Vector2 side = new Vector2(-dir.y, dir.x);
        var rng = new System.Random(Mathf.RoundToInt(basePoint.x * 733f) ^ Mathf.RoundToInt(basePoint.y * 997f));
        for (int i = 0; i < steps; i++)
        {
            float t = (i + 0.5f) / steps;
            float lateral = (i % 2 == 0 ? 1f : -1f) * 0.028f;
            Vector3 p = basePoint + new Vector3(dir.x, dir.y, 0f) * (0.10f + t * along)
                + new Vector3(side.x, side.y, 0f) * lateral + new Vector3(0f, 0.008f, 0f);
            var go = new GameObject("R41Step");
            go.transform.SetParent(container, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = pathStone;
            sr.sortingLayerName = "Building";
            sr.sortingOrder = order - 1;
            sr.color = new Color(1f, 0.93f, 0.80f, (hasRoad ? 0.38f : 0.30f) - i * 0.025f);
            float ps = 1f; // decals live under the global container, not the scaled building root
            go.transform.position = new Vector3(p.x, p.y, 0.007f);
            go.transform.rotation = Quaternion.Euler(0f, 0f, angle + (float)rng.NextDouble() * 14f - 7f);
            go.transform.localScale = new Vector3(0.13f / (pathStone.bounds.size.x * ps), 0.10f / (pathStone.bounds.size.y * ps), 1f);
        }
    }
}
