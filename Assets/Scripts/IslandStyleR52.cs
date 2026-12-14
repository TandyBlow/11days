// IslandStyleR52.cs
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Round 52: watercolor island plate from the concept, with subtle living sea and mirrored backdrop.</summary>
public class IslandStyleR52 : MonoBehaviour
{
    private static int available = -1;
    private Material plateMaterial;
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
            new GameObject("[IslandStyleR52]").AddComponent<IslandStyleR52>();
        };
        if (SceneManager.GetActiveScene().name == "SampleScene")
            new GameObject("[IslandStyleR52]").AddComponent<IslandStyleR52>();
    }

    private IEnumerator Start()
    {
        yield return new WaitForSecondsRealtime(0.45f);
        var go = GameObject.Find("island_draw_1");
        if (go == null) yield break;
        var island = go.GetComponent<SpriteRenderer>();
        if (island == null) yield break;

        var plate = Resources.Load<Sprite>("IslandR52/island_r52_plate");
        if (plate == null) yield break;
        island.sprite = plate;

        Shader shader = Resources.Load<Shader>("Shaders/R52IslandSea");
        if (shader == null) yield break;

        Texture2D mask = Resources.Load<Texture2D>("IslandR52/island_r52_mask");
        plateMaterial = new Material(shader) { name = "R52IslandSea (Plate)" };
        if (mask != null) plateMaterial.SetTexture("_MaskTex", mask);
        plateMaterial.SetFloat("_UseMask", 1f);
        plateMaterial.SetFloat("_Feather", 0.035f);
        plateMaterial.SetFloat("_Aspect", (float)plate.rect.width / plate.rect.height);
        island.sharedMaterial = plateMaterial;

        BuildBackdrop(go, island, shader);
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
        var mat = new Material(shader) { name = "R52IslandSea (Backdrop)" };
        mat.SetFloat("_UseMask", 0f);
        mat.SetFloat("_Feather", 0f);
        mat.SetFloat("_RippleStrength", 0.06f);
        mat.SetFloat("_Glint", 0.05f);
        mat.SetFloat("_FoamShimmer", 0f);
        mat.SetFloat("_ShoreShimmer", 0f);
        mat.SetFloat("_FlowSpeed", 0.8f);
        backdrop.sharedMaterial = mat;
    }
}
