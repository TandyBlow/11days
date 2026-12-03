// TownWalker.cs
using System.Collections.Generic;
using UnityEngine;

/// 街上的居民：沿道路随机走动，纯表现，不参与点击。
public class TownWalker : MonoBehaviour
{
    private const float Speed = 0.42f;
    private SpriteRenderer sr;
    private Vector3 target;
    private float wait;

    public void Init(Sprite sprite)
    {
        sr = gameObject.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingLayerID = SortingLayer.NameToID("Building");
        float h = sprite != null ? sprite.bounds.size.y : 1f;
        transform.localScale = Vector3.one * (0.52f / Mathf.Max(0.01f, h));
        var sorter = gameObject.AddComponent<IsometricSorter>();
        sorter.Initialize(false);
        PickTarget();
        transform.position = target;
    }

    private void Update()
    {
        if (sr == null) return;
        if (GameManager.Instance == null || GameManager.Instance.CurrentState == GameState.Finale)
        {
            sr.enabled = false;
            return;
        }
        if (!sr.enabled) sr.enabled = true;
        if (wait > 0f)
        {
            wait -= Time.deltaTime;
            return;
        }
        Vector3 pos = transform.position;
        Vector3 delta = target - pos;
        delta.z = 0f;
        if (delta.magnitude < 0.04f)
        {
            wait = Random.Range(0.8f, 2.4f);
            PickTarget();
            return;
        }
        Vector3 step = delta.normalized * (Speed * Time.deltaTime);
        transform.position = pos + step;
        sr.flipX = step.x < 0f;
    }

    private void PickTarget()
    {
        GridSystem grid = BuildManager.Instance != null ? BuildManager.Instance.GetGrid() : null;
        if (grid == null) return;
        var roads = new List<PlacedObject>();
        foreach (PlacedObject po in grid.GetAllPlacedObjects())
        {
            BuildingData data = po.GetBuildingData();
            if (data != null && data.buildingType == BuildingType.Road && po.GetInstance() != null)
                roads.Add(po);
        }
        if (roads.Count == 0) return;
        BuildingInstance road = roads[Random.Range(0, roads.Count)].GetInstance();
        if (road != null) target = road.transform.position;
    }
}
