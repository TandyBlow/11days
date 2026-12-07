// R41: type-aware ground transitions around buildings (patch, entrance stones, edge scatter).
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class R41GroundContact : MonoBehaviour
{
    private const int PatchOrder = -3000;
    private const int ScatterOrder = -2990;

    private static Sprite dirtPatch, stonePatch, farmPatch, mossPatch, pathStone;
    private static Sprite[] pebbles, tufts;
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
        farmPatch = LoadSprite("contact_farm");
        mossPatch = LoadSprite("contact_moss");
        pathStone = LoadSprite("path_stone");
        pebbles = new Sprite[6];
        for (int i = 0; i < pebbles.Length; i++) pebbles[i] = LoadSprite("scatter_pebble_" + i);
        tufts = new Sprite[4];
        for (int i = 0; i < tufts.Length; i++) tufts[i] = LoadSprite("scatter_tuft_" + i);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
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
        if (container != null) Destroy(container.gameObject);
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
    }

    private void BuildOne(Transform root, Bounds bounds, BuildingType type, int order, List<Vector4> others, GridSystem grid, float footprintWidth)
    {
        if (type == BuildingType.Decoration) return;
        Vector3 basePoint = new Vector3(bounds.center.x, bounds.min.y, 0f);
        float w = footprintWidth > 0.01f ? footprintWidth : Mathf.Max(0.35f, bounds.size.x);
        AddPatch(root, basePoint, w, type);
        Scatter(root, basePoint, w, type, others, root.position);
        if (type == BuildingType.Residential || type == BuildingType.Commercial)
            AddEntrance(root, basePoint, w, grid);
        // the legacy uniform patch is replaced by the type-aware layers
        foreach (Transform child in root)
        {
            if (child.name == "GroundPatch" || child.name == "EntranceApron" || child.name == "GroundShadow")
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
            BuildOne(root, new Bounds(new Vector3(bounds.center.x, bounds.center.y, 0f), bounds.size), type, 0, others, null, bounds.size.x);
        }
    }

    private static void footprintsAdd(List<Vector4> list, Bounds b, BuildingType type)
    {
        list.Add(new Vector4(b.center.x, b.center.y, b.size.x, (int)type));
    }

    private void AddPatch(Transform root, Vector3 basePoint, float w, BuildingType type)
    {
        Sprite s = null;
        switch (type)
        {
            case BuildingType.Commercial: s = stonePatch; break;
            case BuildingType.Farmland: s = farmPatch; break;
            case BuildingType.Decoration: s = mossPatch; break;
            default: s = dirtPatch; break;
        }
        if (s == null) return;
        var go = new GameObject("R41ContactPatch");
        go.transform.SetParent(container, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = s;
        sr.color = type == BuildingType.Decoration ? new Color(1f, 1f, 1f, 0.26f)
            : type == BuildingType.Commercial ? new Color(1.0f, 0.97f, 0.90f, 0.52f)
            : new Color(1.0f, 0.95f, 0.86f, 0.44f);
        sr.sortingLayerName = "Building";
        sr.sortingOrder = PatchOrder;
        float targetW = w * (type == BuildingType.Commercial ? 1.50f : 1.36f);
        float targetH = targetW * 0.5f;
        float ps = Mathf.Max(0.001f, Mathf.Abs(root.lossyScale.x));
        go.transform.position = new Vector3(basePoint.x, basePoint.y + targetH * 0.5f, 0.005f);
        go.transform.localScale = new Vector3(targetW / (s.bounds.size.x * ps), targetH / (s.bounds.size.y * ps), 1f);
    }

    private void Scatter(Transform root, Vector3 basePoint, float w, BuildingType type, List<Vector4> others, Vector3 self)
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
            sr.sortingOrder = ScatterOrder + rng.Next(0, 4);
            float size = stone ? 0.07f + (float)rng.NextDouble() * 0.06f : 0.10f + (float)rng.NextDouble() * 0.08f;
            if (stone)
                sr.color = new Color(0.82f + (float)rng.NextDouble() * 0.12f, 0.78f, 0.70f, 0.55f + (float)rng.NextDouble() * 0.2f);
            else
                sr.color = new Color(0.85f + (float)rng.NextDouble() * 0.15f, 0.95f, 0.85f, 0.75f + (float)rng.NextDouble() * 0.25f);
            float ps = Mathf.Max(0.001f, Mathf.Abs(root.lossyScale.x));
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

    private void AddEntrance(Transform root, Vector3 basePoint, float w, GridSystem grid)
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
        Vector2 dir = new Vector2(target.x - basePoint.x, target.y - basePoint.y);
        if (dir.sqrMagnitude < 0.01f) dir = new Vector2(0f, -1f);
        dir.Normalize();
        if (pathStone == null) return;
        int steps = hasRoad ? 6 : 4;
        float length = hasRoad ? roadDistance : 0.42f;
        for (int i = 0; i < steps; i++)
        {
            float t = (i + 0.5f) / steps;
            Vector3 p = basePoint + new Vector3(dir.x, dir.y, 0f) * (0.10f + t * length) + new Vector3(0f, 0.01f, 0f);
            var go = new GameObject("R41Step");
            go.transform.SetParent(container, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = pathStone;
            sr.sortingLayerName = "Building";
            sr.sortingOrder = ScatterOrder + 4;
            sr.color = new Color(1f, 0.93f, 0.80f, (hasRoad ? 0.42f : 0.34f) - i * 0.03f);
            float ps = Mathf.Max(0.001f, Mathf.Abs(root.lossyScale.x));
            go.transform.position = new Vector3(p.x, p.y, 0.007f);
            go.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f);
            float sw = 0.14f / (pathStone.bounds.size.x * ps);
            float sh = 0.26f / (pathStone.bounds.size.y * ps);
            go.transform.localScale = new Vector3(sw, sh, 1f);
        }
    }
}
