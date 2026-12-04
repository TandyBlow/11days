// BuildAuditOverlay.cs
#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections.Generic;
using UnityEngine;

/// <summary>F8：叠加显示每栋建筑的占地菱形、锚点和贴图矩形，排查网格错位。</summary>
public class BuildAuditOverlay : MonoBehaviour
{
    private const int OverlayOrder = 9000;
    private static BuildAuditOverlay instance;
    private GameObject root;
    private Material lineMaterial;
    private int sortingLayerId;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (instance != null) return;
        var go = new GameObject("[BuildAuditOverlay]");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<BuildAuditOverlay>();
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.F8)) Toggle();
    }

    private void Toggle()
    {
        if (root != null && root.activeSelf)
        {
            root.SetActive(false);
            return;
        }
        Build();
        root.SetActive(true);
        HudDirector.Toast("网格审计层：F8 关闭");
    }

    private void Build()
    {
        if (root != null) Destroy(root);
        root = new GameObject("BuildAuditLines");
        BuildManager bm = BuildManager.Instance;
        if (bm == null || bm.GetGrid() == null) return;

        if (lineMaterial == null) lineMaterial = new Material(Shader.Find("Sprites/Default"));
        sortingLayerId = SortingLayer.NameToID("Building");

        var seen = new HashSet<PlacedObject>();
        foreach (PlacedObject placed in bm.GetGrid().GetAllPlacedObjects())
        {
            if (placed == null || !seen.Add(placed)) continue;
            BuildingData data = placed.GetBuildingData();
            if (data == null) continue;

            int ox = placed.GetOriginX();
            int oy = placed.GetOriginY();
            int w = data.width;
            int h = data.height;
            Vector3 p0 = bm.GetGrid().GetWorldPosition(ox, oy);
            Vector3 p1 = bm.GetGrid().GetWorldPosition(ox + w, oy);
            Vector3 p2 = bm.GetGrid().GetWorldPosition(ox + w, oy + h);
            Vector3 p3 = bm.GetGrid().GetWorldPosition(ox, oy + h);

            Color color = TypeColor(data.buildingType);
            Diamond(p0, p1, p2, p3, color, 0.008f, OverlayOrder);
            Cross(p0, 0.035f, Color.white, OverlayOrder + 1);

            BuildingInstance instance = placed.GetInstance();
            SpriteRenderer sr = instance != null ? instance.GetComponent<SpriteRenderer>() : null;
            if (sr != null) Rect(sr.bounds, new Color(1f, 0.15f, 0.1f, 0.8f), OverlayOrder - 1);
        }
    }

    private void Diamond(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color, float width, int order)
    {
        Line(a, b, color, width, order);
        Line(b, c, color, width, order);
        Line(c, d, color, width, order);
        Line(d, a, color, width, order);
    }

    private void Cross(Vector3 center, float size, Color color, int order)
    {
        center.z = -0.05f;
        Line(center + Vector3.left * size, center + Vector3.right * size, color, 0.01f, order);
        Line(center + Vector3.down * size, center + Vector3.up * size, color, 0.01f, order);
    }

    private void Rect(Bounds bounds, Color color, int order)
    {
        Vector3 a = new Vector3(bounds.min.x, bounds.min.y, -0.04f);
        Vector3 b = new Vector3(bounds.max.x, bounds.min.y, -0.04f);
        Vector3 c = new Vector3(bounds.max.x, bounds.max.y, -0.04f);
        Vector3 d = new Vector3(bounds.min.x, bounds.max.y, -0.04f);
        Line(a, b, color, 0.004f, order);
        Line(b, c, color, 0.004f, order);
        Line(c, d, color, 0.004f, order);
        Line(d, a, color, 0.004f, order);
    }

    private void Line(Vector3 from, Vector3 to, Color color, float width, int order)
    {
        var go = new GameObject("l");
        go.transform.SetParent(root.transform, false);
        var line = go.AddComponent<LineRenderer>();
        line.material = lineMaterial;
        line.useWorldSpace = true;
        line.startWidth = width;
        line.endWidth = width;
        line.startColor = color;
        line.endColor = color;
        line.positionCount = 2;
        line.SetPosition(0, new Vector3(from.x, from.y, -0.05f));
        line.SetPosition(1, new Vector3(to.x, to.y, -0.05f));
        line.sortingLayerID = sortingLayerId;
        line.sortingOrder = order;
        line.numCapVertices = 2;
    }

    private static Color TypeColor(BuildingType type)
    {
        switch (type)
        {
            case BuildingType.Residential: return new Color(0.2f, 1f, 0.3f, 0.9f);
            case BuildingType.Commercial: return new Color(1f, 0.85f, 0.2f, 0.9f);
            case BuildingType.Farmland: return new Color(1f, 0.55f, 0.15f, 0.9f);
            case BuildingType.Road: return new Color(0.2f, 0.85f, 1f, 0.8f);
            default: return new Color(1f, 0.35f, 1f, 0.9f);
        }
    }
}
#endif
