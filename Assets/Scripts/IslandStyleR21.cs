// IslandStyleR21.cs
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Round 21: continuous ocean + three island style candidates; F8 cycles.</summary>
public class IslandStyleR21 : MonoBehaviour
{
    private static readonly string[] Styles = { "hand", "cel", "book" };
    private static readonly string[] Names = { "手绘幻想", "三渲二", "绘本" };

    private int index;
    private SpriteRenderer island;
    private SpriteRenderer ocean;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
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

        var oceanGo = new GameObject("OceanBackdrop");
        ocean = oceanGo.AddComponent<SpriteRenderer>();
        ocean.sortingLayerID = island.sortingLayerID;
        ocean.sortingOrder = island.sortingOrder - 20;
        oceanGo.transform.position = go.transform.position;
        oceanGo.transform.localScale = new Vector3(4f, 3f, 1f);
        Apply(index);

        // the old overlays are rectangular half-res plates; the painted ring + backdrop replace them
        foreach (var name in new[] { "WaterFlowOverlay", "WaveA", "WaveB", "Glints" })
        {
            var child = go.transform.Find(name);
            if (child != null) child.gameObject.SetActive(false);
        }
    }

    private void Update()
    {
        if (island == null) return;
        if (Input.GetKeyDown(KeyCode.F8))
        {
            index = (index + 1) % Styles.Length;
            Apply(index);
            Debug.Log("[IslandStyleR21] " + Names[index]);
        }
    }

    private void Apply(int i)
    {
        if (island == null) return;
        string style = Styles[i];
        var sprite = Resources.Load<Sprite>("IslandR21/island_" + style);
        if (sprite != null) island.sprite = sprite;
        if (ocean != null)
        {
            ocean.sprite = Resources.Load<Sprite>("Ground/Water/ocean_" + style);
            ocean.color = Color.white;
        }
    }
}
