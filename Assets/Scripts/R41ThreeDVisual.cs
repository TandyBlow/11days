// R41: swaps the four mapped 2D building sprites for the merged camera-projected 3D visuals.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class R41ThreeDVisual : MonoBehaviour
{
    public string typeName;
    public BuildingInstance building;
    public SpriteRenderer sprite;
    public Renderer[] renderers;
    public Material paintMaterial;

    public static float LightMix = 0.35f;
    private static readonly List<R41ThreeDVisual> all = new List<R41ThreeDVisual>();

    public static void SetLightMix(float value)
    {
        LightMix = Mathf.Clamp01(value);
        foreach (var v in all)
            if (v != null && v.paintMaterial != null) v.paintMaterial.SetFloat("_LightMix", LightMix);
    }

    private void OnEnable() { all.Add(this); }
    private void OnDisable() { all.Remove(this); }

    private void LateUpdate()
    {
        if (sprite == null || renderers == null) return;
        int order = sprite.sortingOrder;
        foreach (var r in renderers)
            if (r != null && r.sortingOrder != order) r.sortingOrder = order;

        // the 2D contact stack must stay off; some construction paths re-enable it
        cleanTimer -= Time.unscaledDeltaTime;
        if (cleanTimer > 0f) return;
        cleanTimer = 0.25f;
        foreach (Transform child in transform)
        {
            if (!child.gameObject.activeSelf) continue;
            if (child.name == "GroundPatch" || child.name == "EntranceApron" || child.name == "GroundShadow" || child.name == "ContactShadow")
                child.gameObject.SetActive(false);
        }
    }

    private float cleanTimer;
}

public class R41BuildingVisuals : MonoBehaviour
{
    private static readonly Dictionary<string, string> Map = new Dictionary<string, string>
    {
        { "平房", "bungalow" },
        { "高脚屋", "hut" },
        { "鱼店", "shop" },
        { "瞭望塔", "tower" },
    };

    private static readonly Dictionary<string, Material> PaintCache = new Dictionary<string, Material>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (!R41Route.Enabled) return;
        SceneManager.sceneLoaded += (scene, mode) =>
        {
            if (scene.name == "SampleScene") new GameObject("[R41BuildingVisuals]").AddComponent<R41BuildingVisuals>();
        };
        if (SceneManager.GetActiveScene().name == "SampleScene")
            new GameObject("[R41BuildingVisuals]").AddComponent<R41BuildingVisuals>();
    }

    private float scanTimer;

    private void Update()
    {
        scanTimer -= Time.unscaledDeltaTime;
        if (scanTimer > 0f) return;
        scanTimer = 1f;
        Scan();
    }

    private void Scan()
    {
        foreach (BuildingInstance b in Object.FindObjectsOfType<BuildingInstance>())
        {
            if (b == null || !b.isActiveAndEnabled) continue;
            BuildingData data = b.GetBuildingData();
            if (data == null) continue;
            var marker = b.GetComponent<R41ThreeDVisual>();
            bool mapped = Map.TryGetValue(data.buildingName, out string type)
                          && !data.isTrueVersion && !data.isSpecialReplacement;
            if (mapped && marker == null) Attach(b, data, type);
            else if (!mapped && marker != null) Detach(b, marker);
        }
    }

    private void Attach(BuildingInstance b, BuildingData data, string type)
    {
        GameObject prefab = Resources.Load<GameObject>("R40Npr/merged/" + type + "_merged");
        if (prefab == null) return;
        var sr = b.GetComponent<SpriteRenderer>();
        if (sr == null) return;

        var vis = Object.Instantiate(prefab, b.transform);
        vis.name = "R40_" + type;
        Vector3 ps = b.transform.lossyScale;
        vis.transform.localScale = new Vector3(1f / Mathf.Max(0.001f, ps.x), 1f / Mathf.Max(0.001f, ps.y), 1f / Mathf.Max(0.001f, ps.z));
        vis.transform.localRotation = Quaternion.identity;
        vis.transform.localPosition = new Vector3(0f, 0.2828427f / Mathf.Max(0.001f, ps.y), 0f);

        var oldCaster = b.GetComponent<R41ShadowCaster>();
        if (oldCaster != null) Object.Destroy(oldCaster);
        foreach (Transform child in b.transform)
        {
            if (child.name == "R41Shadow" || child.name == "R41LightPool" || child.name == "R41WallGlow")
                Object.Destroy(child.gameObject);
        }
        R41GroundContact.Invalidate();

        Material paint = PaintMaterial(type);
        Shader glassShader = Resources.Load<Shader>("Shaders/R40NprGlass");
        if (glassShader == null) glassShader = Shader.Find("R40/NprGlass");
        Shader flagShader = Resources.Load<Shader>("Shaders/R40NprFlag");
        if (flagShader == null) flagShader = Shader.Find("R40/NprFlag");
        Material glass = glassShader != null ? new Material(glassShader) : null;
        if (glass != null) glass.mainTexture = Resources.Load<Texture2D>("R40Npr/" + type + "_paint");
        Material flag = flagShader != null ? new Material(flagShader) : null;
        var renderers = new List<Renderer>();
        foreach (MeshRenderer r in vis.GetComponentsInChildren<MeshRenderer>(true))
        {
            string mn = r.sharedMaterial != null ? r.sharedMaterial.name.ToLowerInvariant() : "";
            if (mn.Contains("glass") && glass != null) r.sharedMaterial = glass;
            else if (mn.Contains("flag") && flag != null)
            {
                r.sharedMaterial = flag;
                Mesh mesh = r.GetComponent<MeshFilter>() != null ? r.GetComponent<MeshFilter>().sharedMesh : null;
                if (mesh != null)
                {
                    flag.SetFloat("_PoleX", mesh.bounds.min.x);
                    flag.SetFloat("_FlagWidth", Mathf.Max(0.01f, mesh.bounds.size.x));
                }
            }
            else r.sharedMaterial = paint;
            r.sortingLayerName = "Building";
            r.sortingOrder = sr.sortingOrder;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            renderers.Add(r);
        }

        var marker = b.gameObject.AddComponent<R41ThreeDVisual>();
        marker.typeName = type;
        marker.building = b;
        marker.sprite = sr;
        marker.renderers = renderers.ToArray();
        marker.paintMaterial = paint;
        sr.enabled = false;
        foreach (Transform child in b.transform)
        {
            if (child.name == "GroundPatch" || child.name == "EntranceApron" || child.name == "GroundShadow" || child.name == "ContactShadow")
                child.gameObject.SetActive(false);
        }
        if (glass != null)
        {
            var glow = vis.AddComponent<R40WindowGlow>();
            glow.Init(new List<Material> { glass });
        }
        Transform smokeAnchor = vis.transform.Find("Anchor_Smoke");
        if (smokeAnchor != null)
        {
            var smoke = vis.AddComponent<R40ChimneySmoke>();
            smoke.Init(smokeAnchor, sr.sortingOrder);
        }

        var gs = b.GetComponent<GroundShadow>();
        if (gs != null) gs.enabled = false;
    }

    private static void Detach(BuildingInstance b, R41ThreeDVisual marker)
    {
        Transform vis = b.transform.Find("R40_" + marker.typeName);
        if (vis != null) Object.Destroy(vis.gameObject);
        if (marker.sprite != null) marker.sprite.enabled = true;
        foreach (Transform child in b.transform)
        {
            if (child.name == "GroundPatch" || child.name == "EntranceApron" || child.name == "GroundShadow" || child.name == "ContactShadow")
                child.gameObject.SetActive(true);
        }
        var fade = b.GetComponent<BuildingFade>();
        if (fade != null) fade.enabled = true;
        var gs = b.GetComponent<GroundShadow>();
        if (gs != null) gs.enabled = true;
        R41GroundContact.Invalidate();
        Object.Destroy(marker);
    }

    private static Material PaintMaterial(string type)
    {
        if (PaintCache.TryGetValue(type, out Material cached) && cached != null) return cached;
        var shader = Resources.Load<Shader>("Shaders/R41NprBuilding");
        if (shader == null) shader = Shader.Find("R41/NprBuilding");
        if (shader == null) return null;
        var m = new Material(shader) { name = "R41_Paint_" + type };
        m.mainTexture = Resources.Load<Texture2D>("R40Npr/" + type + "_paint");
        Texture2D normal = Resources.Load<Texture2D>("R41Ground/" + type + "_normal");
        Texture2D ao = Resources.Load<Texture2D>("R41Ground/" + type + "_ao");
        if (normal != null) m.SetTexture("_NormalTex", normal);
        if (ao != null) m.SetTexture("_AOTex", ao);
        m.SetFloat("_LightMix", R41ThreeDVisual.LightMix);
        if (type == "shop") { m.SetFloat("_Saturation", 0.74f); m.SetFloat("_Exposure", 0.90f); m.SetColor("_Tint2", new Color(0.98f, 0.98f, 0.96f)); }
        else if (type == "bungalow") { m.SetFloat("_Saturation", 0.82f); m.SetFloat("_Exposure", 0.88f); m.SetColor("_Tint2", new Color(1.02f, 0.98f, 0.93f)); }
        else if (type == "hut") { m.SetFloat("_Saturation", 0.90f); m.SetFloat("_Exposure", 0.94f); m.SetColor("_Tint2", new Color(1.00f, 0.99f, 0.95f)); }
        else { m.SetFloat("_Saturation", 0.90f); m.SetFloat("_Exposure", 0.96f); m.SetColor("_Tint2", new Color(0.99f, 0.98f, 0.96f)); }
        PaintCache[type] = m;
        return m;
    }
}
