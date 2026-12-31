// IslandStyleR52.cs
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Round 52: watercolor island plate from the concept, with subtle living sea and mirrored backdrop.</summary>
public class IslandStyleR52 : MonoBehaviour
{
    private static int available = -1;
    private Material plateMaterial;
    private Material backdropMaterial;
    private SpriteRenderer backdrop;

    public static bool Available
    {
        get
        {
            if (available < 0)
            {
                bool oldLook = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-r52old") >= 0;
                available = !oldLook && Resources.Load<Sprite>("IslandR52/island_r52_plate") != null ? 1 : 0;
            }
            return available == 1;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (!Available) return;
        SceneManager.sceneLoaded += (scene, mode) =>
        {
            if (scene.name != "SampleScene") return;
            R1241Readiness.ResetForScene("SampleScene");
            new GameObject("[IslandStyleR52]").AddComponent<IslandStyleR52>();
        };
        if (SceneManager.GetActiveScene().name == "SampleScene")
        {
            R1241Readiness.ResetForScene("SampleScene");
            new GameObject("[IslandStyleR52]").AddComponent<IslandStyleR52>();
        }
    }

    // 首帧渲染前同步换岛：不再固定延时，避免露出场景里烘焙的旧岛与默认海面
    private void Awake()
    {
        ApplyNow();
    }

    private void ApplyNow()
    {
        var go = GameObject.Find("island_draw_1");
        if (go == null) return;
        var island = go.GetComponent<SpriteRenderer>();
        if (island == null) return;

        var plate = Resources.Load<Sprite>("IslandR52/island_r52_plate");
        if (plate == null) return;
        island.sprite = plate;

        Shader shader = Resources.Load<Shader>("Shaders/R52IslandSea");
        if (shader == null) return;

        Texture2D mask = LoadMask("IslandR52/island_r52_mask");
        if (mask == null) { R1241Readiness.IslandApplied = true; return; } // no mask: keep plain sprite, never animate land
        plateMaterial = new Material(shader) { name = "R52IslandSea (Plate)" };
        plateMaterial.SetTexture("_MaskTex", mask);
        plateMaterial.SetFloat("_UseMask", 1f);
        plateMaterial.SetFloat("_Feather", 0.035f);
        plateMaterial.SetFloat("_Aspect", (float)plate.rect.width / plate.rect.height);
        plateMaterial.SetFloat("_FlowSpeed", 1f);
        island.sharedMaterial = plateMaterial;

        BuildBackdrop(go, island, shader);
        R1241Readiness.IslandApplied = true;
    }

    // mask may be imported as Default texture or Sprite
    private static Texture2D LoadMask(string path)
    {
        Texture2D tex = Resources.Load<Texture2D>(path);
        if (tex != null) return tex;
        Sprite sprite = Resources.Load<Sprite>(path);
        return sprite != null ? sprite.texture : null;
    }

    private void BuildBackdrop(GameObject islandGo, SpriteRenderer island, Shader shader)
    {
        var sprite = Resources.Load<Sprite>("IslandR52/island_r52_backdrop");
        if (sprite == null) return;
        var bgo = new GameObject("OceanBackdropR52");
        backdrop = bgo.AddComponent<SpriteRenderer>();
        backdrop.sprite = sprite;
        backdrop.sortingLayerID = island.sortingLayerID;
        backdrop.sortingOrder = island.sortingOrder - 20;
        bgo.transform.position = islandGo.transform.position;
        backdropMaterial = new Material(shader) { name = "R52IslandSea (Backdrop)" };
        backdropMaterial.SetFloat("_UseMask", 0f);
        backdropMaterial.SetFloat("_Feather", 0.03f);
        backdropMaterial.SetFloat("_Aspect", (float)sprite.rect.width / sprite.rect.height);
        backdropMaterial.SetFloat("_RippleStrength", 0.06f);
        backdropMaterial.SetFloat("_Glint", 0.05f);
        backdropMaterial.SetFloat("_FoamShimmer", 0f);
        backdropMaterial.SetFloat("_ShoreShimmer", 0f);
        backdropMaterial.SetFloat("_FlowSpeed", 0.8f);
        backdrop.sharedMaterial = backdropMaterial;
    }

    private void OnDestroy()
    {
        if (plateMaterial != null) Destroy(plateMaterial);
        if (backdropMaterial != null) Destroy(backdropMaterial);
    }
}
