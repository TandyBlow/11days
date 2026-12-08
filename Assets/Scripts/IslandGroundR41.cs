// R41 v2: replace the blurry island meadow with a high-resolution watercolor primary material.
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

public class IslandGroundR41 : MonoBehaviour
{
    public static float Strength = 1f;

    private Material mat;
    private float tick;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (!R41Route.Enabled) return;
        SceneManager.sceneLoaded += (scene, mode) =>
        {
            if (scene.name == "SampleScene") new GameObject("[IslandGroundR41]").AddComponent<IslandGroundR41>();
        };
        if (SceneManager.GetActiveScene().name == "SampleScene")
            new GameObject("[IslandGroundR41]").AddComponent<IslandGroundR41>();
    }

    private void Update()
    {
        if (mat == null) return;
        tick -= Time.unscaledDeltaTime;
        if (tick > 0f) return;
        tick = 0.1f;
        Camera cam = Camera.main;
        if (cam == null) return;
        float zoom = Mathf.InverseLerp(5.5f, 2.2f, cam.orthographicSize);
        mat.SetFloat("_MeadowStrength", Strength * Mathf.Lerp(0.96f, 1f, zoom));
    }

    private System.Collections.IEnumerator Start()
    {
        yield return new WaitForSecondsRealtime(0.5f);
#if UNITY_EDITOR
        if (File.Exists("_simshots/r41_ground_off.flag")) yield break;
#endif
        GameObject islandGo = GameObject.Find("island_draw_1");
        var sr = islandGo != null ? islandGo.GetComponent<SpriteRenderer>() : null;
        if (sr == null) yield break;

        Shader shader = Resources.Load<Shader>("Shaders/IslandGroundV2");
        Texture2D meadow = Resources.Load<Texture2D>("R41Ground/grass_fine");
        Texture2D meadow2 = Resources.Load<Texture2D>("R41Ground/meadow_primary");
        Texture2D sand = Resources.Load<Texture2D>("R41Ground/sand_primary");
        Texture2D rock = Resources.Load<Texture2D>("R41Ground/rock_primary_v3");
        Texture2D mask = Resources.Load<Texture2D>("R41Ground/island_regions_v8");
        Texture2D low = Resources.Load<Texture2D>("R41Ground/island_lowfreq");
        if (shader == null || meadow == null || sand == null || rock == null || mask == null || low == null)
        {
            Debug.LogWarning("[R41Ground] missing V2 shader or textures");
            yield break;
        }
        mat = new Material(shader) { name = "IslandGroundV2 (Runtime)" };
        mat.SetTexture("_MeadowTex", meadow);
        mat.SetTexture("_MeadowTex2", meadow2 != null ? meadow2 : meadow);
        mat.SetTexture("_SandTex", sand);
        mat.SetTexture("_RockTex", rock);
        mat.SetTexture("_RegionMask", mask);
        mat.SetTexture("_LowFreqTex", low);
        mat.SetFloat("_MeadowStrength", Strength);
        mat.SetFloat("_MeadowScale1", 0.60f);
        mat.SetFloat("_MeadowScale2", 0.37f);
        mat.SetFloat("_SandStrength", 0.85f);
        mat.SetFloat("_RockStrength", 0.95f);
        sr.sharedMaterial = mat;
    }

    /// <summary>测试/对比用：0 = 原岛面，1 = 全强度水彩地表。</summary>
    public static void SetStrength(float value)
    {
        Strength = Mathf.Clamp01(value);
        var sr = GameObject.Find("island_draw_1")?.GetComponent<SpriteRenderer>();
        if (sr != null && sr.sharedMaterial != null && sr.sharedMaterial.HasProperty("_MeadowStrength"))
            sr.sharedMaterial.SetFloat("_MeadowStrength", Strength);
    }
}
