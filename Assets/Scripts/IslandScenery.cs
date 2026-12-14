// IslandScenery.cs
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>不可建造区的静态自然物：岩石与灌木，补足城镇外围的空草地。</summary>
public class IslandScenery : MonoBehaviour
{
    public static readonly List<SpriteRenderer> All = new List<SpriteRenderer>();

    private static readonly Vector2[] Rocks =
    {
        new Vector2(-1.1f, 5.8f), new Vector2(6.7f, 8.2f), new Vector2(7.1f, 10.0f),
        new Vector2(4.5f, 6.8f), new Vector2(3.7f, 10.2f), new Vector2(-2.1f, 4.0f),
        new Vector2(6.7f, -4.9f), new Vector2(3.9f, -4.9f), new Vector2(11.9f, 2.3f),
        new Vector2(8.5f, -3.2f),
        // 西北崖坡补细节，终局远景不再是一整块平滑米色
        new Vector2(-1.55f, 4.55f), new Vector2(-2.85f, 3.10f), new Vector2(-3.62f, 2.25f),
        new Vector2(-4.05f, 1.15f), new Vector2(-4.85f, -0.60f), new Vector2(-5.45f, -1.35f),
        new Vector2(-6.05f, -2.10f),
    };

    private static readonly Vector2[] Bushes =
    {
        new Vector2(0.0f, 8.8f), new Vector2(2.0f, 8.4f), new Vector2(4.5f, 9.5f),
        new Vector2(7.0f, 8.9f), new Vector2(8.8f, 9.6f), new Vector2(10.0f, 7.0f),
        new Vector2(11.0f, 4.5f), new Vector2(11.5f, 1.0f), new Vector2(10.5f, -1.5f),
        new Vector2(9.0f, -2.8f), new Vector2(7.0f, -4.0f), new Vector2(4.5f, -5.0f),
        new Vector2(2.0f, -5.5f), new Vector2(-0.5f, -5.0f), new Vector2(-2.5f, -3.5f),
        new Vector2(-3.5f, -1.0f), new Vector2(-3.0f, 1.5f), new Vector2(-2.0f, 3.5f),
        new Vector2(-2.45f, 2.55f), new Vector2(-4.48f, 0.25f),
    };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (IslandStyleR52.Available) return;
        SceneManager.sceneLoaded += (scene, mode) =>
        {
            if (scene.name != "SampleScene") return;
            new GameObject("[IslandScenery]").AddComponent<IslandScenery>();
        };
        if (SceneManager.GetActiveScene().name == "SampleScene")
            new GameObject("[IslandScenery]").AddComponent<IslandScenery>();
    }

    private IEnumerator Start()
    {
        All.RemoveAll(sr => sr == null);
        yield return new WaitForSecondsRealtime(1.0f);

        Sprite bushA = Resources.Load<Sprite>("Props/bush_a");
        Sprite bushB = Resources.Load<Sprite>("Props/bush_b");
        Sprite rockA = Resources.Load<Sprite>("Props/rock_a");
        Sprite rockB = Resources.Load<Sprite>("Props/rock_b");
        if (bushA == null || rockA == null) yield break;

        for (int i = 0; i < Rocks.Length; i++)
        {
            Sprite sprite = i % 2 == 0 ? rockA : rockB;
            float height = 0.40f + (i % 3) * 0.07f;
            Spawn(sprite, Rocks[i], height, i % 2 == 1, "SceneryRock" + i);
        }
        for (int i = 0; i < Bushes.Length; i++)
        {
            Sprite sprite = i % 2 == 0 ? bushA : bushB;
            float height = 0.42f + (i % 4) * 0.05f;
            Spawn(sprite, Bushes[i], height, i % 2 == 1, "SceneryBush" + i);
        }
    }

    private static void Spawn(Sprite sprite, Vector2 position, float worldHeight, bool flip, string name)
    {
        var go = new GameObject(name);
        go.transform.position = new Vector3(position.x, position.y, 0f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.flipX = flip;
        sr.sortingLayerID = SortingLayer.NameToID("Building");
        var sorter = go.AddComponent<IsometricSorter>();
        sorter.Initialize(true, 100f);
        float h = Mathf.Max(0.001f, sprite.bounds.size.y);
        go.transform.localScale = Vector3.one * (worldHeight / h);
        GroundShadow.AttachProp(sr);
        All.Add(sr);
    }
}
