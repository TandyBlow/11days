// ShoreWaves.cs
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>沿岸浪花与水面微光：两层错相淡入淡出 + 极小的潮汐缩放。</summary>
public class ShoreWaves : MonoBehaviour
{
    private SpriteRenderer waveA;
    private SpriteRenderer waveB;
    private SpriteRenderer glints;
    private Transform waveATr;
    private Transform waveBTr;
    private Transform glintsTr;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        SceneManager.sceneLoaded += (scene, mode) =>
        {
            if (scene.name != "SampleScene") return;
            var go = new GameObject("[ShoreWaves]");
            go.AddComponent<ShoreWaves>();
        };
        if (SceneManager.GetActiveScene().name == "SampleScene")
        {
            var go = new GameObject("[ShoreWaves]");
            go.AddComponent<ShoreWaves>();
        }
    }

    private float nextCreateAttempt;

    private bool TryCreateLayers()
    {
        if (waveA != null) return true;

        GameObject island = GameObject.Find("island_draw_1");
        if (island == null) return false;

        var islandRenderer = island.GetComponent<SpriteRenderer>();
        Sprite waves = Resources.Load<Sprite>("Ground/Water/water_waves");
        Sprite sparkle = Resources.Load<Sprite>("Ground/Water/water_glints");
        if (islandRenderer == null || waves == null || sparkle == null) return false;

        waveA = CreateLayer(island.transform, "WaveA", waves, islandRenderer, 1, 0.28f);
        waveB = CreateLayer(island.transform, "WaveB", waves, islandRenderer, 2, 0.10f);
        glints = CreateLayer(island.transform, "Glints", sparkle, islandRenderer, 3, 0.45f);
        waveATr = waveA.transform;
        waveBTr = waveB.transform;
        glintsTr = glints.transform;
        return true;
    }

    private static SpriteRenderer CreateLayer(Transform parent, string layerName, Sprite sprite,
        SpriteRenderer islandRenderer, int orderOffset, float alpha)
    {
        var go = new GameObject(layerName);
        go.transform.SetParent(parent, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = new Color(1f, 1f, 1f, alpha);
        sr.sortingLayerID = islandRenderer.sortingLayerID;
        sr.sortingOrder = islandRenderer.sortingOrder + orderOffset;
        return sr;
    }

    private void Update()
    {
        if (waveA == null)
        {
            // 资源/岛屿尚未就绪时每半秒重试，避免 Start 抢跑后整局都没有水
            if (Time.time < nextCreateAttempt) return;
            if (!TryCreateLayers())
            {
                nextCreateAttempt = Time.time + 0.5f;
                return;
            }
        }

        float t = Time.time;

        // 两层同一张浪花错相呼吸，合成后像缓慢推进的浪带
        float a = 0.28f + 0.18f * Mathf.Sin(t * 0.35f);
        float b = 0.28f + 0.18f * Mathf.Sin(t * 0.35f + Mathf.PI);
        SetAlpha(waveA, a);
        SetAlpha(waveB, b);

        // 极小的潮汐缩放：不会让浪花离开岸线，但能感到水在动
        float tide = 0.003f * Mathf.Sin(t * 0.18f);
        waveATr.localScale = Vector3.one * (1f + tide);
        waveBTr.localScale = Vector3.one * (1f - tide * 1.4f);

        SetAlpha(glints, 0.40f + 0.18f * Mathf.Sin(t * 0.9f + 1.3f));
        glintsTr.localScale = Vector3.one * (1f + 0.0015f * Mathf.Sin(t * 0.7f));
    }

    private static void SetAlpha(SpriteRenderer sr, float alpha)
    {
        Color c = sr.color;
        c.a = Mathf.Clamp01(alpha);
        sr.color = c;
    }
}
