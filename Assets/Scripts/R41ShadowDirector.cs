// R41: attaches silhouette shadows to town buildings and the R40 showcase roots.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class R41ShadowDirector : MonoBehaviour
{
    public static Material ShadowMaterial;

    private float scanTimer;
    private readonly HashSet<int> attached = new HashSet<int>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (!R41Route.Enabled) return;
        SceneManager.sceneLoaded += (scene, mode) =>
        {
            if (scene.name == "SampleScene") new GameObject("[R41ShadowDirector]").AddComponent<R41ShadowDirector>();
        };
        if (SceneManager.GetActiveScene().name == "SampleScene")
            new GameObject("[R41ShadowDirector]").AddComponent<R41ShadowDirector>();
    }

    private void Awake()
    {
        EnsureMaterial();
    }

    private static void EnsureMaterial()
    {
        if (ShadowMaterial != null) return;
        Shader shader = Resources.Load<Shader>("Shaders/R41SoftShadow");
        if (shader == null) return;
        ShadowMaterial = new Material(shader) { name = "R41SoftShadow (Runtime)" };
    }

    private void Update()
    {
        scanTimer -= Time.unscaledDeltaTime;
        if (scanTimer > 0f) return;
        scanTimer = 1.5f;
        EnsureMaterial();
        ScanBuildings();
        ScanR40();
    }

    private void ScanBuildings()
    {
        foreach (BuildingInstance b in Object.FindObjectsOfType<BuildingInstance>())
        {
            if (b == null || !b.isActiveAndEnabled) continue;
            if (b.GetComponent<R41ThreeDVisual>() != null)
            {
                var old = b.GetComponent<R41ShadowCaster>();
                if (old != null) Destroy(old);
                Transform oldShadow = b.transform.Find("R41Shadow");
                if (oldShadow != null) Destroy(oldShadow.gameObject);
                continue;
            }
            int id = b.GetInstanceID();
            if (attached.Contains(id)) continue;
            BuildingData data = b.GetBuildingData();
            if (data == null || data.buildingType == BuildingType.Road || data.buildingType == BuildingType.Farmland
                || data.buildingType == BuildingType.Decoration) continue;
            var sr = b.GetComponent<SpriteRenderer>();
            if (sr == null || sr.sprite == null) continue;
            var caster = b.gameObject.AddComponent<R41ShadowCaster>();
            caster.Init(sr, sr.sprite, sr.bounds, sr.sortingOrder, 1f, 0.20f);
            attached.Add(id);
        }
    }

    private void ScanR40()
    {
        foreach (MeshRenderer r in Object.FindObjectsOfType<MeshRenderer>())
        {
            if (r == null || !r.enabled) continue;
            Material m = r.sharedMaterial;
            if (m == null || m.shader == null || !(m.shader.name == "R41/NprBuilding" || m.shader.name == "R40/NprBuilding")) continue;

            Transform root = r.transform;
            while (root.parent != null && !root.name.StartsWith("R40_")) root = root.parent;
            int id = root.GetInstanceID();
            if (attached.Contains(id)) continue;

            Bounds bounds = new Bounds(root.position, Vector3.zero);
            bool has = false;
            int order = 0;
            foreach (MeshRenderer mr in root.GetComponentsInChildren<MeshRenderer>())
            {
                if (mr.sharedMaterial == null || !(mr.sharedMaterial.shader.name == "R41/NprBuilding" || mr.sharedMaterial.shader.name == "R40/NprBuilding")) continue;
                if (has) bounds.Encapsulate(mr.bounds); else { bounds = mr.bounds; has = true; }
                order = mr.sortingOrder;
            }
            if (!has) continue;
            string nm = root.name.Replace("R40_", "").ToLowerInvariant();
            Sprite sprite = null;
            Texture2D shadowTex = Resources.Load<Texture2D>("R41Ground/" + nm + "_shadow");
            if (shadowTex != null)
                sprite = Sprite.Create(shadowTex, new Rect(0, 0, shadowTex.width, shadowTex.height), new Vector2(0.5f, 0.02f), 100f, 0, SpriteMeshType.FullRect);
            if (sprite == null)
            {
                Texture2D tex = m.mainTexture as Texture2D;
                if (tex == null) continue;
                sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.02f), 100f, 0, SpriteMeshType.FullRect);
            }
            if (R41CastShadow.Exists(r, nm))
            {
                var cast = root.gameObject.AddComponent<R41CastShadow>();
                cast.Init(r, bounds, order, nm);
            }
            else
            {
                var caster = root.gameObject.AddComponent<R41ShadowCaster>();
                caster.Init(r, sprite, bounds, order, 1f, 0.18f);
            }
            attached.Add(id);
        }
    }
}
