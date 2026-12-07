// R41: real directional-light shadows from the 3D building meshes onto the island.
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

public class R41RealShadows : MonoBehaviour
{
    // built-in shadow maps do not reach the transparent sprite receivers; kept for experiments
    public static bool Enabled = false;

    private SpriteRenderer catcher;
    private Material mat;
    private Sprite lastSprite;
    private float scanTimer;
    private readonly System.Collections.Generic.HashSet<int> roadCatchers = new System.Collections.Generic.HashSet<int>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        SceneManager.sceneLoaded += (scene, mode) =>
        {
            if (scene.name == "SampleScene") new GameObject("[R41RealShadows]").AddComponent<R41RealShadows>();
        };
        if (SceneManager.GetActiveScene().name == "SampleScene")
            new GameObject("[R41RealShadows]").AddComponent<R41RealShadows>();
    }

    private System.Collections.IEnumerator Start()
    {
        yield return new WaitForSecondsRealtime(0.8f);
#if UNITY_EDITOR
        if (File.Exists("_simshots/r41_realshadow_on.flag")) Enabled = true;
#endif
        if (!Enabled) yield break;
        var islandGo = GameObject.Find("island_draw_1");
        var island = islandGo != null ? islandGo.GetComponent<SpriteRenderer>() : null;
        if (island == null) yield break;

        Shader shader = Resources.Load<Shader>("Shaders/R41GroundShadowMap");
        if (shader == null) { Debug.LogWarning("[R41RealShadows] missing shader"); yield break; }
        mat = new Material(shader) { name = "R41GroundShadowMap (Runtime)" };
        mat.SetFloat("_Strength", 0.42f);
        // screen-space shadows need a camera depth texture, and the transparent ground
        // writes no depth, so an invisible depth proxy supplies the receiver depth
        Camera.main.depthTextureMode |= DepthTextureMode.Depth;
        Shader depthShader = Resources.Load<Shader>("Shaders/R41DepthProxy");
        if (depthShader != null)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "R41DepthProxy";
            var qmr = quad.GetComponent<MeshRenderer>();
            qmr.sharedMaterial = new Material(depthShader) { name = "R41DepthProxy (Runtime)" };
            qmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Bounds qb = island.bounds;
            quad.transform.position = new Vector3(qb.center.x, qb.center.y, 0.002f);
            quad.transform.localScale = new Vector3(qb.size.x, qb.size.y, 1f);
        }

        var go = new GameObject("R41GroundShadowCatcher");
        go.transform.SetParent(island.transform, false);
        go.transform.localPosition = Vector3.zero;
        go.transform.localScale = Vector3.one;
        catcher = go.AddComponent<SpriteRenderer>();
        catcher.sprite = island.sprite;
        lastSprite = island.sprite;
        catcher.sharedMaterial = mat;
        mat.mainTexture = island.sprite.texture;
        catcher.sortingLayerID = island.sortingLayerID;
        catcher.sortingOrder = island.sortingOrder + 1;
        catcher.color = Color.white;
    }

    private void Update()
    {
        if (catcher == null || mat == null) return;
        var island = catcher.transform.parent.GetComponent<SpriteRenderer>();
        if (island != null && island.sprite != lastSprite)
        {
            lastSprite = island.sprite;
            catcher.sprite = island.sprite;
        }
        mat.SetFloat("_SunStrength", DayLighting.SunStrength);

        scanTimer -= Time.unscaledDeltaTime;
        if (scanTimer > 0f) return;
        scanTimer = 1f;
        // roads are above the island catcher; give each a copy that receives the same shadow map
        foreach (BuildingInstance b in Object.FindObjectsOfType<BuildingInstance>())
        {
            if (b == null || !b.isActiveAndEnabled) continue;
            BuildingData data = b.GetBuildingData();
            if (data == null || data.buildingType != BuildingType.Road) continue;
            var rsr = b.GetComponent<SpriteRenderer>();
            if (rsr == null || rsr.sprite == null) continue;
            if (!roadCatchers.Add(rsr.GetInstanceID())) continue;
            var go = new GameObject("R41RoadShadowCatcher");
            go.transform.SetParent(rsr.transform, false);
            var cr = go.AddComponent<SpriteRenderer>();
            cr.sprite = rsr.sprite;
            cr.sharedMaterial = mat;
            cr.sortingLayerID = rsr.sortingLayerID;
            cr.sortingOrder = rsr.sortingOrder + 1;
            cr.color = Color.white;
        }
        foreach (MeshRenderer r in Object.FindObjectsOfType<MeshRenderer>())
        {
            if (r == null || r.sharedMaterial == null || r.sharedMaterial.shader == null) continue;
            string s = r.sharedMaterial.shader.name;
            if (s == "R41/NprBuilding")
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            else if (s == "R40/NprGlass" || s == "R40/NprFlag")
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        // the silhouette shadows of 3D roots are replaced by the real shadow map
        foreach (var t in Object.FindObjectsOfType<Transform>())
        {
            if (t.name != "R41Shadow") continue;
            if (t.parent != null && t.parent.name.StartsWith("R40_"))
                t.gameObject.SetActive(false);
        }
    }
}
