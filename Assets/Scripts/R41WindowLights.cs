// R41: warm window spill drawn as additive pools on the ground and on the wall.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class R41WindowLights : MonoBehaviour
{
    private class Entry
    {
        public BuildingInstance building;
        public Transform root;
        public SpriteRenderer pool;
        public SpriteRenderer wall;
        public float alpha;
        public float phase;
        public float size;
    }

    /// <summary>窗光世界坐标，供 R41 真实点光池使用。</summary>
    public static readonly List<Vector3> LightPoints = new List<Vector3>();

    private static Material glowMaterial;
    private static Sprite dot;
    private readonly List<Entry> entries = new List<Entry>();
    private readonly Dictionary<int, int> builtFor = new Dictionary<int, int>();
    private float scanTimer;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (!R41Route.Enabled) return;
        SceneManager.sceneLoaded += (scene, mode) =>
        {
            if (scene.name == "SampleScene") new GameObject("[R41WindowLights]").AddComponent<R41WindowLights>();
        };
        if (SceneManager.GetActiveScene().name == "SampleScene")
            new GameObject("[R41WindowLights]").AddComponent<R41WindowLights>();
    }

    private void Start()
    {
        Shader shader = Resources.Load<Shader>("Shaders/R41AdditiveGlow");
        if (shader == null) { enabled = false; return; }
        glowMaterial = new Material(shader) { name = "R41AdditiveGlow (Runtime)" };
        dot = MenuSpriteFactory.CreateSoftDot(64);
    }

    private void Update()
    {
        scanTimer -= Time.unscaledDeltaTime;
        if (scanTimer <= 0f)
        {
            scanTimer = 2f;
            Scan();
        }

        float night = Mathf.Clamp01((WindowGlow.GlobalStrength - 0.18f) / 0.82f);
        float t = Time.unscaledTime;
        LightPoints.Clear();
        for (int i = 0; i < entries.Count; i++)
            if (entries[i].pool != null && entries[i].pool.enabled) LightPoints.Add(entries[i].pool.transform.position);
        for (int i = entries.Count - 1; i >= 0; i--)
        {
            Entry e = entries[i];
            if (e.root == null || (e.building != null && !e.building.isActiveAndEnabled))
            {
                if (e.pool != null) Destroy(e.pool.gameObject);
                if (e.wall != null) Destroy(e.wall.gameObject);
                entries.RemoveAt(i);
                continue;
            }
            float pulse = 0.78f + 0.22f * Mathf.Sin(t * 1.9f + e.phase);
            float a = e.alpha * night * pulse;
            SetAlpha(e.pool, a);
            // anchor glows are the window spill now that the legacy soft dot is gone
            SetAlpha(e.wall, a * 0.6f);
        }
    }

    private static void SetAlpha(SpriteRenderer sr, float a)
    {
        if (sr == null) return;
        bool on = a > 0.01f;
        if (sr.enabled != on) sr.enabled = on;
        if (!on) return;
        Color c = sr.color;
        c.a = a;
        sr.color = c;
    }

    private void Scan()
    {
        foreach (BuildingInstance b in Object.FindObjectsOfType<BuildingInstance>())
        {
            if (b == null || !b.isActiveAndEnabled) continue;
            if (b.GetComponent<R41ThreeDVisual>() != null) continue;
            BuildingData data = b.GetBuildingData();
            if (data == null || (data.buildingType != BuildingType.Residential && data.buildingType != BuildingType.Commercial)) continue;
            var sr = b.GetComponent<SpriteRenderer>();
            if (sr == null || sr.sprite == null) continue;
            int key = b.GetInstanceID() ^ 0x51ab;
            if (builtFor.ContainsKey(key)) continue;
            Vector2[] anchors = data.windowAnchors;
            if (anchors == null || anchors.Length == 0) anchors = new[] { new Vector2(0.5f, 0.38f) };
            Bounds bounds = sr.bounds;
            int order = sr.sortingOrder;
            for (int i = 0; i < anchors.Length && i < 5; i++)
            {
                Vector3 wall = new Vector3(bounds.min.x + anchors[i].x * bounds.size.x,
                    bounds.min.y + anchors[i].y * bounds.size.y, 0f);
                Vector3 pool = new Vector3(wall.x, bounds.min.y + bounds.size.y * 0.06f, 0f);
                AddEntry(b, b.transform, pool, wall, order, 0.34f + bounds.size.x * 0.06f, i * 1.7f);
            }
            builtFor[key] = anchors.Length;
        }
        ScanR40();
    }

    private void ScanR40()
    {
        var clusters = new List<Vector3>();
        var roots = new Dictionary<int, List<Renderer>>();
        foreach (MeshRenderer r in Object.FindObjectsOfType<MeshRenderer>())
        {
            Material m = r.sharedMaterial;
            if (m == null || m.shader == null || m.shader.name != "R40/NprGlass") continue;
            Transform root = r.transform;
            while (root.parent != null && !root.name.StartsWith("R40_")) root = root.parent;
            int key = root.GetInstanceID() ^ 0x77cd;
            if (builtFor.ContainsKey(key)) continue;
            if (!roots.TryGetValue(key, out var list)) roots[key] = list = new List<Renderer>();
            list.Add(r);
        }
        foreach (var pair in roots)
        {
            List<Renderer> glass = pair.Value;
            Transform root = glass[0].transform;
            while (root.parent != null) root = root.parent;
            Bounds all = new Bounds(root.position, Vector3.zero);
            bool has = false;
            int order = 0;
            foreach (Renderer r in glass) { if (has) all.Encapsulate(r.bounds); else { all = r.bounds; has = true; } }
            foreach (MeshRenderer mr in root.GetComponentsInChildren<MeshRenderer>())
            {
                if (mr.sharedMaterial != null && mr.sharedMaterial.shader.name == "R40/NprBuilding") { order = mr.sortingOrder; break; }
            }
            if (!has) continue;
            clusters.Clear();
            foreach (Renderer r in glass)
            {
                Vector3 c = r.bounds.center;
                bool merged = false;
                for (int i = 0; i < clusters.Count; i++)
                {
                    if (Mathf.Abs(clusters[i].x - c.x) < 0.18f && Mathf.Abs(clusters[i].y - c.y) < 0.18f)
                    {
                        clusters[i] = (clusters[i] + c) * 0.5f;
                        merged = true;
                        break;
                    }
                }
                if (!merged) clusters.Add(c);
                if (clusters.Count >= 4) break;
            }
            float baseY = all.min.y;
            for (int i = 0; i < clusters.Count; i++)
            {
                Vector3 wall = clusters[i];
                Vector3 pool = new Vector3(wall.x, baseY + 0.03f, 0f);
                AddEntry(null, root, pool, wall, order, 0.55f, i * 1.3f);
            }
            builtFor[pair.Key] = clusters.Count;
        }
    }

    private void AddEntry(BuildingInstance b, Transform root, Vector3 poolPos, Vector3 wallPos, int order, float size, float phase)
    {
        var poolGo = new GameObject("R41LightPool");
        poolGo.transform.SetParent(root, true);
        var pool = poolGo.AddComponent<SpriteRenderer>();
        pool.sprite = dot;
        pool.sharedMaterial = glowMaterial;
        pool.sortingLayerName = "Building";
        pool.sortingOrder = order - 1;
        pool.color = new Color(1f, 0.72f, 0.38f, 0f);
        float ps = Mathf.Max(0.001f, Mathf.Abs(root.lossyScale.x));
        float k = 1f / (0.64f * ps);
        poolGo.transform.position = new Vector3(poolPos.x, poolPos.y, 0.015f);
        poolGo.transform.localScale = new Vector3(size * k, size * 0.55f * k, 1f);

        var wallGo = new GameObject("R41WallGlow");
        wallGo.transform.SetParent(root, true);
        var wall = wallGo.AddComponent<SpriteRenderer>();
        wall.sprite = dot;
        wall.sharedMaterial = glowMaterial;
        wall.sortingLayerName = "Building";
        wall.sortingOrder = order + 1;
        wall.color = new Color(1f, 0.82f, 0.50f, 0f);
        wallGo.transform.position = new Vector3(wallPos.x, wallPos.y, -0.02f);
        wallGo.transform.localScale = new Vector3(size * 1.0f * k, size * 1.0f * k, 1f);

        entries.Add(new Entry { building = b, root = root, pool = pool, wall = wall, alpha = 0.30f, phase = phase, size = size });
    }
}
