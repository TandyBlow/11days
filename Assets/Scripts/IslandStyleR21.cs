// IslandStyleR21.cs
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Round 22: the hand-painted island is the official look; animated ocean, foam and water shadow.</summary>
public class IslandStyleR21 : MonoBehaviour
{
    private SpriteRenderer island;
    private SpriteRenderer ocean;
    private SpriteRenderer foamA;
    private SpriteRenderer foamB;
    private SpriteRenderer waterShadow;
    private Material oceanMaterial;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (IslandStyleR52.Available) return;
        SceneManager.sceneLoaded += (scene, mode) =>
        {
            if (scene.name != "SampleScene") return;
            new GameObject("[IslandStyleR21]").AddComponent<IslandStyleR21>();
        };
        if (SceneManager.GetActiveScene().name == "SampleScene")
            new GameObject("[IslandStyleR21]").AddComponent<IslandStyleR21>();
    }

    private IEnumerator Start()
    {
        yield return new WaitForSecondsRealtime(0.45f);
        var go = GameObject.Find("island_draw_1");
        if (go == null) yield break;
        island = go.GetComponent<SpriteRenderer>();
        if (island == null) yield break;

        var hand = Resources.Load<Sprite>("IslandR21/island_hand");
        if (hand != null) island.sprite = hand;

        BuildOcean(go);
        BuildCoastLayers(go);
    }

    private void BuildOcean(GameObject islandGo)
    {
        var oceanGo = new GameObject("OceanBackdrop");
        ocean = oceanGo.AddComponent<SpriteRenderer>();
        ocean.sortingLayerID = island.sortingLayerID;
        ocean.sortingOrder = island.sortingOrder - 20;
        oceanGo.transform.position = islandGo.transform.position;
        oceanGo.transform.localScale = new Vector3(5f, 4f, 1f);

        var waterTile = Resources.Load<Sprite>("Ground/Water/ocean_hand_r22");
        if (waterTile != null) ocean.sprite = waterTile;

        Shader shader = Resources.Load<Shader>("Shaders/OceanR22");
        if (shader != null)
        {
            oceanMaterial = new Material(shader) { name = "OceanR22 (Runtime)" };
            oceanMaterial.SetVector("_IslandCenter", island.transform.position);
            if (waterTile != null) oceanMaterial.SetTexture("_DetailTex", waterTile.texture);
            ocean.sharedMaterial = oceanMaterial;
        }
        ocean.color = Color.white;
    }

    private void BuildCoastLayers(GameObject islandGo)
    {
        var foamSprite = Resources.Load<Sprite>("Ground/Water/island_foam_r22");
        var shadowSprite = Resources.Load<Sprite>("Ground/Water/island_water_shadow_r22");
        if (foamSprite == null || shadowSprite == null) return;

        waterShadow = CreateLayer(islandGo.transform, "IslandWaterShadow", shadowSprite,
            new Color(1f, 1f, 1f, 0.5f), -19);
        waterShadow.transform.localPosition = new Vector3(0.12f, -0.11f, 0f);

        foamA = CreateLayer(islandGo.transform, "ShoreFoamA", foamSprite,
            new Color(1f, 1f, 1f, 0.14f), -17);
        foamB = CreateLayer(islandGo.transform, "ShoreFoamB", foamSprite,
            new Color(1f, 1f, 1f, 0.09f), -16);
    }

    private SpriteRenderer CreateLayer(Transform parent, string layerName, Sprite sprite, Color color, int order)
    {
        var go = new GameObject(layerName);
        go.transform.SetParent(parent, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = color;
        sr.sortingLayerID = island.sortingLayerID;
        sr.sortingOrder = island.sortingOrder + order;
        return sr;
    }

    private void Update()
    {
        if (foamA == null) return;
        float t = Time.time;
        SetAlpha(foamA, 0.12f + 0.06f * Mathf.Sin(t * 0.21f));
        SetAlpha(foamB, 0.08f + 0.05f * Mathf.Sin(t * 0.21f + Mathf.PI));
        float tide = 0.0016f * Mathf.Sin(t * 0.13f);
        foamA.transform.localScale = Vector3.one * (1f + tide);
        foamB.transform.localScale = Vector3.one * (1f - tide * 1.3f);
    }

    private static void SetAlpha(SpriteRenderer sr, float alpha)
    {
        Color c = sr.color;
        c.a = Mathf.Clamp01(alpha);
        sr.color = c;
    }
}
