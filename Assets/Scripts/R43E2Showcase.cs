// R43 E2: B2 island mesh + R40 buildings with Standard material presets.
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class R43E2Showcase : MonoBehaviour
{
    private static readonly string[] Names = { "hut", "shop", "bungalow", "tower" };
    private static readonly Vector2Int[] Cells =
    {
        new Vector2Int(8, 44), new Vector2Int(13, 44), new Vector2Int(18, 44), new Vector2Int(23, 44)
    };
    private const float GroundOffsetY = 0.2828427f;
    public static readonly List<Transform> Roots = new List<Transform>();

    private struct Preset
    {
        public string name;
        public Color tint;
        public float smoothness;
        public Preset(string n, Color t, float s) { name = n; tint = t; smoothness = s; }
    }

    private static readonly Preset[] Presets =
    {
        new Preset("Grass", new Color(0.94f, 1.02f, 0.92f), 0.06f),
        new Preset("Rock", new Color(0.97f, 0.98f, 1.0f), 0.09f),
        new Preset("Sand", new Color(1.03f, 1.0f, 0.93f), 0.05f),
        new Preset("Roof", new Color(1.0f, 0.99f, 0.97f), 0.18f),
        new Preset("Wood", new Color(1.02f, 0.99f, 0.95f), 0.13f),
        new Preset("Stone", new Color(0.98f, 0.98f, 0.99f), 0.10f),
    };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (SceneManager.GetActiveScene().name != "SampleScene") return;
        bool on = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-r43e2") >= 0;
#if UNITY_EDITOR
        on |= System.IO.File.Exists("_simshots/r43_e2.flag");
#endif
        if (!on) return;
        var go = new GameObject("[R43E2]");
        DontDestroyOnLoad(go);
        go.AddComponent<R43E2Showcase>();
    }

    private void Start() { StartCoroutine(Build()); }

    private IEnumerator Build()
    {
        while (BuildManager.Instance == null || BuildManager.Instance.GetGrid() == null) yield return null;
        var grid = BuildManager.Instance.GetGrid();
        var sprite = GameObject.Find("island_draw_1");
        if (sprite != null) sprite.GetComponent<SpriteRenderer>().enabled = false;
        foreach (var sr in Object.FindObjectsOfType<SpriteRenderer>()) sr.enabled = false;

        var color = Resources.Load<Texture2D>("R43E2/island_color");
        var terrainPrefab = Resources.Load<GameObject>("R43E2/island_b2");
        if (terrainPrefab != null)
        {
            var terrain = Instantiate(terrainPrefab);
            terrain.name = "R43E2_Terrain";
            terrain.transform.rotation = Quaternion.identity;
            if (sprite != null) terrain.transform.position = sprite.transform.position;
            string[] slots = { "Grass", "Rock", "Sand" };
            var terrainMats = new Material[slots.Length];
            for (int i = 0; i < slots.Length; i++) terrainMats[i] = MakeMat(slots[i], color, null, null);
            foreach (var r in terrain.GetComponentsInChildren<MeshRenderer>())
            {
                r.sharedMaterials = terrainMats;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                r.receiveShadows = true;
            }
            Roots.Add(terrain.transform);
        }

        for (int i = 0; i < Names.Length; i++)
        {
            var prefab = Resources.Load<GameObject>("R40Npr/" + Names[i]);
            if (prefab == null) continue;
            var go = Instantiate(prefab);
            go.name = "R43E2_" + Names[i];
            Vector3 p = grid.GetWorldPosition(Cells[i].x, Cells[i].y);
            float islandY = sprite != null ? sprite.transform.position.y : 0.69f;
            // plateau surface depth in the baked iso space: z = ub.z*(y-islandY) - h
            float baseY = p.y + GroundOffsetY;
            float z = 1.7320508f * (baseY - islandY) - 1.76645f;
            go.transform.position = new Vector3(p.x, baseY, z);
            var paint = Resources.Load<Texture2D>("R40Npr/" + Names[i] + "_paint");
            var nrm = Resources.Load<Texture2D>("R41Ground/" + Names[i] + "_normal");
            var bldAo = Resources.Load<Texture2D>("R41Ground/" + Names[i] + "_ao");
            var cache = new Dictionary<string, Material>();
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
            {
                string preset = Classify(r.name);
                Material m;
                if (!cache.TryGetValue(preset, out m))
                {
                    m = MakeMat(preset, paint, nrm, bldAo);
                    cache[preset] = m;
                }
                r.sharedMaterial = m;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                r.receiveShadows = true;
            }
            Roots.Add(go.transform);
        }

        if (GameObject.Find("[R43E2Sun]") == null)
        {
            var sunGo = new GameObject("[R43E2Sun]");
            var light = sunGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.shadows = LightShadows.Soft;
            light.intensity = 0.35f;
            sunGo.AddComponent<R43E2SunDriver>();
        }
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.82f, 0.84f, 0.86f);
        yield break;
    }

    private static readonly string[] RoofWords =
        { "roof", "thatch", "tile", "ridge", "eave", "gable", "awning", "canvas", "valance", "lookout" };
    private static readonly string[] StoneWords =
        { "paving", "stone", "plinth", "quoin", "merlon", "parapet", "base band", "mid band", "tower base", "step", "sill band" };

    private static string Classify(string part)
    {
        string n = part.ToLowerInvariant();
        foreach (var w in RoofWords) if (n.Contains(w)) return "Roof";
        foreach (var w in StoneWords) if (n.Contains(w)) return "Stone";
        return "Wood";
    }

    private static Material MakeMat(string presetName, Texture2D tex, Texture2D nrm, Texture2D ao)
    {
        Preset p = Presets[0];
        foreach (var item in Presets) if (item.name == presetName) p = item;
        var mat = new Material(Shader.Find("Standard")) { name = "E2_" + presetName };
        if (tex != null) mat.mainTexture = tex;
        mat.color = p.tint;
        mat.SetFloat("_Glossiness", p.smoothness);
        mat.SetFloat("_Metallic", 0f);
        if (nrm != null)
        {
            mat.SetTexture("_BumpMap", nrm);
            mat.SetFloat("_BumpScale", 0.55f);
            mat.EnableKeyword("_NORMALMAP");
        }
        if (ao != null)
        {
            mat.SetTexture("_OcclusionMap", ao);
            mat.SetFloat("_OcclusionStrength", 0.8f);
            mat.EnableKeyword("_OCCLUSION");
        }
        return mat;
    }
}

public class R43E2SunDriver : MonoBehaviour
{
    private Light sun;

    private void Start() { sun = GetComponent<Light>(); }

    private void Update()
    {
        if (sun == null) return;
        Vector2 dir = DayLighting.LightDir;
        Vector3 forward = new Vector3(-dir.x, -dir.y, 0.85f);
        if (forward.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(forward.normalized);
        sun.color = DayLighting.SunColor;
        sun.intensity = 0.35f * DayLighting.SunStrength;
    }
}
