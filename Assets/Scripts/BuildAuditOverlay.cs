// BuildAuditOverlay.cs
#if UNITY_EDITOR || DEVELOPMENT_BUILD || TOWN_AUDIT_OVERLAY
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>F6：真实网格、建筑占地、锚点与鼠标命中的运行时调试叠加层。</summary>
public class BuildAuditOverlay : MonoBehaviour
{
    private const int OverlayOrder = 70000;
    private static BuildAuditOverlay instance;
    private GameObject staticRoot;
    private GameObject dynamicRoot;
    private Material lineMaterial;
    private int sortingLayerId;
    private bool visible;
    private float rebuildTimer;
    private int lastLayoutKey;
    private RectTransform infoRoot;
    private TextMeshProUGUI infoText;
    private int buildableCount = -1;
    private bool autoShow;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (instance != null) return;
        var go = new GameObject("[BuildAuditOverlay]");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<BuildAuditOverlay>();
        instance.autoShow = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-gridoverlay") >= 0;
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.F6)) Toggle();
        if (autoShow && BuildManager.Instance != null)
        {
            autoShow = false;
            if (!visible)
            {
                visible = true;
                EnsureInfo();
                BuildStatic();
                UpdateInfo(ComputeLayoutKey());
            }
        }
        if (!visible) return;
        if (BuildManager.Instance == null) return;

        int key = ComputeLayoutKey();
        rebuildTimer -= Time.unscaledDeltaTime;
        if (key != lastLayoutKey || rebuildTimer <= 0f)
        {
            lastLayoutKey = key;
            rebuildTimer = 0.4f;
            BuildStatic();
        }
        BuildDynamic();
        UpdateInfo(key);
    }

    private void Toggle()
    {
        visible = !visible;
        if (visible)
        {
            EnsureInfo();
            BuildStatic();
            UpdateInfo(ComputeLayoutKey());
            HudDirector.Toast("网格调试层：F6 关闭");
        }
        else
        {
            if (staticRoot != null) staticRoot.SetActive(false);
            if (dynamicRoot != null) dynamicRoot.SetActive(false);
            if (infoRoot != null) infoRoot.gameObject.SetActive(false);
        }
    }

    public static void ToggleVisible()
    {
        if (instance != null) instance.Toggle();
    }

    public static void ForceVisible(bool on)
    {
        if (instance == null) return;
        instance.autoShow = false;
        if (instance.visible == on) return;
        instance.visible = on;
        if (on)
        {
            instance.EnsureInfo();
            instance.BuildStatic();
            instance.UpdateInfo(instance.ComputeLayoutKey());
        }
        else
        {
            if (instance.staticRoot != null) instance.staticRoot.SetActive(false);
            if (instance.dynamicRoot != null) instance.dynamicRoot.SetActive(false);
            if (instance.infoRoot != null) instance.infoRoot.gameObject.SetActive(false);
        }
    }

    private int ComputeLayoutKey()
    {
        BuildManager bm = BuildManager.Instance;
        GridSystem grid = bm != null ? bm.GetGrid() : null;
        if (grid == null) return 0;
        int hash = 17;
        foreach (PlacedObject placed in grid.GetAllPlacedObjects())
        {
            if (placed == null) continue;
            hash = hash * 31 + placed.GetOriginX();
            hash = hash * 31 + placed.GetOriginY();
            hash = hash * 31 + (placed.GetBuildingData() != null ? (int)placed.GetBuildingData().buildingType : -1);
            BuildingInstance inst = placed.GetInstance();
            if (inst != null) hash = hash * 31 + (int)inst.CurrentState;
        }
        return hash;
    }

    private void BuildStatic()
    {
        if (staticRoot != null) Destroy(staticRoot);
        staticRoot = new GameObject("BuildAuditStatic");
        EnsureMaterial();
        BuildManager bm = BuildManager.Instance;
        GridSystem grid = bm != null ? bm.GetGrid() : null;
        if (grid == null) return;

        if (R58LabRuntime.IsEnabled && R58Zoning.Loaded && R58Zoning.Flat != null)
        {
            Vector2[] fp = R58Zoning.Flat;
            for (int i = 0; i < fp.Length; i++)
            {
                Vector3 a = new Vector3(fp[i].x, fp[i].y, 0f);
                Vector3 b = new Vector3(fp[(i + 1) % fp.Length].x, fp[(i + 1) % fp.Length].y, 0f);
                Line(a, b, new Color(0.15f, 1f, 0.45f, 0.95f), 0.016f, OverlayOrder);
            }
        }
        else
        {
            BuildableArea area = FindObjectOfType<BuildableArea>();
            if (area != null && area.points != null && area.points.Count > 1)
            {
                for (int i = 0; i < area.points.Count; i++)
                {
                    Vector3 a = area.transform.TransformPoint(area.points[i]);
                    Vector3 b = area.transform.TransformPoint(area.points[(i + 1) % area.points.Count]);
                    Line(a, b, new Color(1f, 0.92f, 0.35f, 0.95f), 0.012f, OverlayOrder);
                }
            }
        }

        // 稀疏参考网格（每 4 格一条），用来核对格距而不是铺满 5000 个格子
        int step = 4;
        Vector3 first = grid.GetWorldPosition(0, 0);
        Vector3 last = grid.GetWorldPosition(grid.width, grid.height);
        for (int x = 0; x <= grid.width; x += step)
            Line(grid.GetWorldPosition(x, 0), grid.GetWorldPosition(x, grid.height), new Color(1f, 1f, 1f, 0.13f), 0.004f, OverlayOrder - 2);
        for (int y = 0; y <= grid.height; y += step)
            Line(grid.GetWorldPosition(0, y), grid.GetWorldPosition(grid.width, y), new Color(1f, 1f, 1f, 0.13f), 0.004f, OverlayOrder - 2);

        HashSet<PlacedObject> seen = new HashSet<PlacedObject>();
        foreach (PlacedObject placed in grid.GetAllPlacedObjects())
        {
            if (placed == null || !seen.Add(placed)) continue;
            BuildingData data = placed.GetBuildingData();
            if (data == null) continue;
            int ox = placed.GetOriginX();
            int oy = placed.GetOriginY();
            Vector2Int fp = R56Storefront.FootprintOfInstance(placed.GetInstance(), data);
            int w = fp.x;
            int h = fp.y;
            Vector3 p0 = grid.GetWorldPosition(ox, oy);
            Vector3 p1 = grid.GetWorldPosition(ox + w, oy);
            Vector3 p2 = grid.GetWorldPosition(ox + w, oy + h);
            Vector3 p3 = grid.GetWorldPosition(ox, oy + h);
            Color color = TypeColor(data.buildingType);
            Diamond(p0, p1, p2, p3, color, 0.008f, OverlayOrder);
            Cross(p0, 0.035f, Color.white, OverlayOrder + 1);

            BuildingInstance inst = placed.GetInstance();
            SpriteRenderer sr = inst != null ? inst.GetComponent<SpriteRenderer>() : null;
            if (sr != null && sr.sprite != null)
                Rect(sr.bounds, new Color(1f, 0.22f, 0.16f, 0.85f), OverlayOrder - 1);
        }
        buildableCount = CountBuildable(grid);
    }

    private static int CountBuildable(GridSystem grid)
    {
        int count = 0;
        for (int x = 0; x < grid.width; x++)
            for (int y = 0; y < grid.height; y++)
                if (grid.GetGridObject(x, y) != null && grid.GetGridObject(x, y).isBuildable) count++;
        return count;
    }

    private void BuildDynamic()
    {
        if (dynamicRoot != null) Destroy(dynamicRoot);
        dynamicRoot = new GameObject("BuildAuditDynamic");
        BuildManager bm = BuildManager.Instance;
        GridSystem grid = bm != null ? bm.GetGrid() : null;
        if (grid == null || Camera.main == null) return;
        if (GroundPicker.IsPointerOverUi()) return;
        if (!GroundPicker.TryScreenToGround(Camera.main, Input.mousePosition, out Vector3 ground)) return;

        grid.GetXY(ground, out int cx, out int cy);
        if (cx >= 0 && cy >= 0 && cx < grid.width && cy < grid.height)
        {
            Vector3 p0 = grid.GetWorldPosition(cx, cy);
            Vector3 p1 = grid.GetWorldPosition(cx + 1, cy);
            Vector3 p2 = grid.GetWorldPosition(cx + 1, cy + 1);
            Vector3 p3 = grid.GetWorldPosition(cx, cy + 1);
            Diamond(p0, p1, p2, p3, Color.white, 0.012f, OverlayOrder + 5, dynamicRoot.transform);
        }
        Cross(ground, 0.045f, new Color(1f, 1f, 0.2f, 1f), OverlayOrder + 6, dynamicRoot.transform);

        Vector2Int previewCell;
        int pw = 0, ph = 0;
        if (bm.InBuildMode && bm.SelectedBuilding != null)
        {
            previewCell = bm.PreviewCell;
            pw = bm.SelectedBuilding.width;
            ph = bm.SelectedBuilding.height;
            Color pc = bm.PreviewCanBuild ? new Color(0.2f, 1f, 0.5f, 1f) : new Color(1f, 0.25f, 0.2f, 1f);
            Diamond(grid.GetWorldPosition(previewCell.x, previewCell.y),
                grid.GetWorldPosition(previewCell.x + pw, previewCell.y),
                grid.GetWorldPosition(previewCell.x + pw, previewCell.y + ph),
                grid.GetWorldPosition(previewCell.x, previewCell.y + ph),
                pc, 0.016f, OverlayOrder + 7, dynamicRoot.transform);
        }
    }

    private void UpdateInfo(int layoutKey)
    {
        if (infoText == null || infoRoot == null) return;
        if (!infoRoot.gameObject.activeSelf) infoRoot.gameObject.SetActive(true);
        BuildManager bm = BuildManager.Instance;
        GridSystem grid = bm != null ? bm.GetGrid() : null;
        if (grid == null) return;
        string mouse = "屏幕外";
        if (Camera.main != null && GroundPicker.TryScreenToGround(Camera.main, Input.mousePosition, out Vector3 ground))
        {
            grid.GetXY(ground, out int cx, out int cy);
            mouse = $"格({cx},{cy}) 世界({ground.x:0.00},{ground.y:0.00})";
        }
        string preview = bm != null && bm.InBuildMode && bm.SelectedBuilding != null
            ? $" · 预览({bm.PreviewCell.x},{bm.PreviewCell.y})[{bm.SelectedBuilding.width}x{bm.SelectedBuilding.height}] " +
              (bm.PreviewCanBuild ? "可建" : "不可建:" + bm.PreviewDenyReason)
            : bm != null && bm.IsInMoveMode ? " · 移动模式" + (bm.IsCarrying ? "(搬运中)" : "") : "";
        int placedCount = grid.GetAllPlacedObjects().Count;
        infoText.text = $"F6 网格调试 · {mouse}{preview}\n" +
                        $"建筑 {placedCount} 栋 · 可建造格 {buildableCount}/{grid.width * grid.height} · 布局 #{layoutKey}";
    }

    private void EnsureInfo()
    {
        if (infoRoot != null) { infoRoot.gameObject.SetActive(true); return; }
        Canvas canvas = UIManager.Instance != null && UIManager.Instance.MainCanvas != null
            ? UIManager.Instance.MainCanvas : FindObjectOfType<Canvas>();
        if (canvas == null) return;
        infoRoot = UiKit.CreateRect("BuildAuditInfo", canvas.transform);
        infoRoot.anchorMin = new Vector2(0f, 1f);
        infoRoot.anchorMax = new Vector2(0f, 1f);
        infoRoot.pivot = new Vector2(0f, 1f);
        infoRoot.anchoredPosition = new Vector2(18f, -118f);
        infoRoot.sizeDelta = new Vector2(760f, 78f);
        UnityEngine.UI.Image bg = UiKit.AddImage(infoRoot, TownSkin.Panel, Color.white, true);
        bg.type = UnityEngine.UI.Image.Type.Sliced;
        bg.raycastTarget = false;
        infoText = TownSkin.MakeText(infoRoot, "Text", "", 20f, Vector2.zero,
            new Vector2(736f, 68f), new Color(0.9f, 0.98f, 1f), TextAlignmentOptions.Left, false);
        infoText.enableWordWrapping = true;
        infoRoot.SetAsLastSibling();
    }

    private void EnsureMaterial()
    {
        if (lineMaterial == null) lineMaterial = new Material(Shader.Find("Sprites/Default"));
        sortingLayerId = SortingLayer.NameToID("Building");
    }

    private void Diamond(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color, float width, int order, Transform parent = null)
    {
        Line(a, b, color, width, order, parent);
        Line(b, c, color, width, order, parent);
        Line(c, d, color, width, order, parent);
        Line(d, a, color, width, order, parent);
    }

    private void Cross(Vector3 center, float size, Color color, int order, Transform parent = null)
    {
        Line(center + Vector3.left * size, center + Vector3.right * size, color, 0.012f, order, parent);
        Line(center + Vector3.down * size, center + Vector3.up * size, color, 0.012f, order, parent);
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

    private void Line(Vector3 from, Vector3 to, Color color, float width, int order, Transform parent = null)
    {
        if (lineMaterial == null) EnsureMaterial();
        var go = new GameObject("l");
        go.transform.SetParent(parent != null ? parent : staticRoot.transform, false);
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
            case BuildingType.Residential: return new Color(0.2f, 1f, 0.3f, 0.95f);
            case BuildingType.Commercial: return new Color(1f, 0.85f, 0.2f, 0.95f);
            case BuildingType.Farmland: return new Color(1f, 0.55f, 0.15f, 0.95f);
            case BuildingType.Road: return new Color(0.2f, 0.85f, 1f, 0.9f);
            default: return new Color(1f, 0.35f, 1f, 0.95f);
        }
    }
}
#endif
