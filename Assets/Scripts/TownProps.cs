// TownProps.cs
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>沿道路撒小型街景道具；纯视觉、无碰撞、不占网格。</summary>
public class TownProps : MonoBehaviour
{
    private static readonly string[] Names =
    {
        "prop_sign", "prop_crate", "prop_barrel",
        "prop_flower_pot", "prop_fence",
    };

    private readonly List<Sprite> sprites = new List<Sprite>();
    private Transform root;
    private int lastDay = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (IslandStyleR52.Available) return;
        SceneManager.sceneLoaded += (scene, mode) =>
        {
            if (scene.name != "SampleScene") return;
            new GameObject("[TownProps]").AddComponent<TownProps>();
        };
        if (SceneManager.GetActiveScene().name == "SampleScene")
        {
            new GameObject("[TownProps]").AddComponent<TownProps>();
        }
    }

    private IEnumerator Start()
    {
        foreach (string name in Names)
        {
            Sprite sprite = Resources.Load<Sprite>("Props/" + name);
            if (sprite != null) sprites.Add(sprite);
        }
        root = new GameObject("[PropRoot]").transform;
        root.SetParent(transform, false);
        GameManager.OnDayStart += HandleDayStart;
        GameManager.OnGameStateChanged += HandleState;
        // 等 GameManager.Start 把初始布局装完
        yield return null;
        Rebuild();
    }

    private void OnDestroy()
    {
        GameManager.OnDayStart -= HandleDayStart;
        GameManager.OnGameStateChanged -= HandleState;
    }

    private void HandleDayStart(int day)
    {
        if (day == lastDay) return;
        lastDay = day;
        Rebuild();
    }

    private void HandleState(GameState state)
    {
        if (root != null) root.gameObject.SetActive(state != GameState.Finale);
    }

    private void Rebuild()
    {
        if (root == null) return;
        for (int i = root.childCount - 1; i >= 0; i--) Destroy(root.GetChild(i).gameObject);
        if (sprites.Count == 0) return;

        GridSystem grid = BuildManager.Instance != null ? BuildManager.Instance.GetGrid() : null;
        if (grid == null) return;

        var used = new HashSet<Vector2Int>();
        var rng = new System.Random((GameManager.Instance != null ? GameManager.Instance.day : 1) * 7919 + 17);
        int placed = 0;

        foreach (PlacedObject road in grid.GetAllPlacedObjects())
        {
            BuildingData data = road != null ? road.GetBuildingData() : null;
            if (data == null || data.buildingType != BuildingType.Road) continue;
            int ox = road.GetOriginX();
            int oy = road.GetOriginY();
            for (int dx = -1; dx <= data.width; dx++)
            {
                for (int dy = -1; dy <= data.height; dy++)
                {
                    bool edge = dx < 0 || dx >= data.width || dy < 0 || dy >= data.height;
                    if (!edge) continue;
                    int x = ox + dx;
                    int y = oy + dy;
                    if (x < 1 || y < 1 || x >= grid.width - 1 || y >= grid.height - 1) continue;
                    if (!used.Add(new Vector2Int(x, y))) continue;
                    if (!grid.CanBuildArea(x, y, 1, 1)) continue;
                    GridObject cell = grid.GetGridObject(x, y);
                    if (cell == null || cell.GetPlacedObject() != null) continue;
                    if (rng.NextDouble() > 0.2) continue;

                    Vector3 a = grid.GetWorldPosition(x, y);
                    Vector3 b = grid.GetWorldPosition(x + 1, y + 1);
                    var go = new GameObject("prop");
                    go.transform.SetParent(root, false);
                    go.transform.position = (a + b) * 0.5f;
                    var sr = go.AddComponent<SpriteRenderer>();
                    sr.sprite = sprites[rng.Next(sprites.Count)];
                    sr.flipX = rng.Next(2) == 0;
                    sr.sortingLayerID = SortingLayer.NameToID("Building");
                    float scale = 0.22f + (float)rng.NextDouble() * 0.12f;
                    go.transform.localScale = new Vector3(scale, scale, 1f);
                    var sorter = go.AddComponent<IsometricSorter>();
                    sorter.Initialize(false);
                    GroundShadow.AttachProp(sr);
                    placed++;
                    if (placed >= 36) return;
                }
            }
        }
    }
}
