// R41: swap the island sprite material for the watercolor detail layer.
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

public class IslandGroundR41 : MonoBehaviour
{
    public static float Strength = 0.48f;

    private Material mat;
    private float tick;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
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
        // keep the meadow calm at the wide island view and crisp when zoomed in
        float zoom = Mathf.InverseLerp(5.5f, 2.2f, cam.orthographicSize);
        mat.SetFloat("_DetailStrength", Strength * Mathf.Lerp(0.55f, 0.90f, zoom));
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

        Shader shader = Resources.Load<Shader>("Shaders/IslandGroundR41");
        Texture2D detail = Resources.Load<Texture2D>("R41Ground/grass_detail_r41");
        Texture2D detailB = Resources.Load<Texture2D>("R41Ground/grass_detail_b");
        Texture2D mask = Resources.Load<Texture2D>("R41Ground/grass_mask_half");
        Texture2D noise = Resources.Load<Texture2D>("R41Ground/ground_noise");
        if (shader == null || detail == null || mask == null || detailB == null || noise == null)
        {
            Debug.LogWarning("[R41Ground] missing shader or textures");
            yield break;
        }
        mat = new Material(shader) { name = "IslandGroundR41 (Runtime)" };
        mat.SetTexture("_GrassDetail", detail);
        mat.SetTexture("_GrassDetailB", detailB);
        mat.SetTexture("_GrassMask", mask);
        mat.SetTexture("_GroundNoise", noise);
        mat.SetFloat("_DetailStrength", Strength);
        sr.sharedMaterial = mat;
    }

    /// <summary>测试/对比用：0 = 原岛面，1 = 全强度细节。</summary>
    public static void SetStrength(float value)
    {
        Strength = Mathf.Clamp01(value);
        var sr = GameObject.Find("island_draw_1")?.GetComponent<SpriteRenderer>();
        if (sr != null && sr.sharedMaterial != null && sr.sharedMaterial.HasProperty("_DetailStrength"))
            sr.sharedMaterial.SetFloat("_DetailStrength", Strength);
    }
}
