// R114InspectOverlay.cs
using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>R114 单栋检查叠加：实占格、占地轮廓、外围一圈参考格与元数据标签。</summary>
public class R114InspectOverlay : MonoBehaviour
{
    private const int OverlayOrder = 70000;
    private static R114InspectOverlay instance;
    private static Material lineMat;

    private Canvas canvas;
    private RectTransform panel;
    private TextMeshProUGUI text;
    private GameObject lineRoot;
    private int sortingLayerId;
    private bool visible;
    private BuildingData data;
    private int state, gx, gy, fw, fh;
    private string caption = "";
    private string note = "";
    private int lastKey;

    public static R114InspectOverlay Create()
    {
        if (instance != null) return instance;
        var go = new GameObject("[R114InspectOverlay]");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<R114InspectOverlay>();
        instance.BuildUi();
        return instance;
    }

    public Canvas OverlayCanvas { get { return canvas; } }

    private void BuildUi()
    {
        if (lineMat == null) lineMat = new Material(Shader.Find("Sprites/Default"));
        sortingLayerId = SortingLayer.NameToID("Building");
        var cgo = new GameObject("R114InspectCanvas", typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler));
        cgo.transform.SetParent(transform, false);
        canvas = cgo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32000;
        var scaler = cgo.GetComponent<UnityEngine.UI.CanvasScaler>();
        scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600f, 900f);
        scaler.matchWidthOrHeight = 0.5f;

        panel = UiKit.CreateRect("R114Info", cgo.transform);
        panel.anchorMin = new Vector2(0f, 1f);
        panel.anchorMax = new Vector2(0f, 1f);
        panel.pivot = new Vector2(0f, 1f);
        panel.anchoredPosition = new Vector2(18f, -18f);
        panel.sizeDelta = new Vector2(760f, 178f);
        UnityEngine.UI.Image bg = UiKit.AddImage(panel, TownSkin.Panel, Color.white, true);
        bg.type = UnityEngine.UI.Image.Type.Sliced;
        bg.raycastTarget = false;
        text = TownSkin.MakeText(panel, "Text", "", 22f, Vector2.zero,
            new Vector2(732f, 160f), new Color(0.93f, 0.98f, 1f), TextAlignmentOptions.TopLeft, false);
        text.enableWordWrapping = true;
        panel.gameObject.SetActive(false);
        visible = false;
    }

    public void Show(BuildingInstance inst, BuildingData data, int state, int gx, int gy, int fw, int fh, string caption, string note)
    {
        if (inst == null || data == null) { Hide(); return; }
        this.data = data;
        this.state = state;
        this.gx = gx; this.gy = gy; this.fw = Mathf.Max(1, fw); this.fh = Mathf.Max(1, fh);
        this.caption = caption ?? "";
        this.note = note ?? "";
        visible = true;
        panel.gameObject.SetActive(true);
        Refresh(inst);
    }

    public void Hide()
    {
        visible = false;
        if (panel != null) panel.gameObject.SetActive(false);
        if (lineRoot != null) lineRoot.SetActive(false);
    }

    public void Refresh(BuildingInstance inst)
    {
        if (!visible || inst == null) return;
        BuildLines(inst);
        UpdateText(inst);
    }

    private void BuildLines(BuildingInstance inst)
    {
        if (lineRoot != null) Destroy(lineRoot);
        lineRoot = new GameObject("R114Lines");
        Transform root = lineRoot.transform;
        GridSystem grid = BuildManager.Instance != null ? BuildManager.Instance.GetGrid() : null;
        if (grid == null) return;
        Color occCol = new Color(1f, 0.86f, 0.25f, 0.45f);
        Color ringCol = new Color(0.35f, 0.9f, 1f, 0.42f);
        Color footCol = new Color(0.25f, 1f, 0.45f, 0.98f);
        for (int dy = -1; dy <= fh; dy++)
        {
            for (int dx = -1; dx <= fw; dx++)
            {
                int cx = gx + dx, cy = gy + dy;
                bool inner = dx >= 0 && dx < fw && dy >= 0 && dy < fh;
                bool ring = !inner;
                if (dx < 0 || dy < 0 || dx >= fw || dy >= fh)
                {
                    if (!ring) continue;
                    if (dx >= 0 && dx < fw && dy >= 0 && dy < fh) continue;
                }
                if (inner) CellLoop(root, grid, cx, cy, occCol, 0.006f, OverlayOrder + 1);
                else CellLoop(root, grid, cx, cy, ringCol, 0.0045f, OverlayOrder);
            }
        }
        Vector3 p0 = grid.GetWorldPosition(gx, gy);
        Vector3 p1 = grid.GetWorldPosition(gx + fw, gy);
        Vector3 p2 = grid.GetWorldPosition(gx + fw, gy + fh);
        Vector3 p3 = grid.GetWorldPosition(gx, gy + fh);
        AddLoop(root, new[] { p0, p1, p2, p3 }, footCol, 0.018f, OverlayOrder + 4);
        SpriteRenderer sr = inst.GetComponent<SpriteRenderer>();
        if (sr != null && sr.sprite != null)
        {
            Bounds b = sr.bounds;
            Vector3 a = new Vector3(b.min.x, b.min.y, 0f);
            Vector3 c = new Vector3(b.max.x, b.min.y, 0f);
            Vector3 d = new Vector3(b.max.x, b.max.y, 0f);
            Vector3 e = new Vector3(b.min.x, b.max.y, 0f);
            Color boxCol = new Color(1f, 0.35f, 0.7f, 0.55f);
            AddLoop(root, new[] { a, c, d, e }, boxCol, 0.006f, OverlayOrder + 2);
        }
        Vector3 anchor = grid.GetWorldPosition(gx, gy);
        Color anchorCol = Color.white;
        AddLine(root, anchor + Vector3.left * 0.06f, anchor + Vector3.right * 0.06f, anchorCol, 0.01f, OverlayOrder + 5);
        AddLine(root, anchor + Vector3.down * 0.06f, anchor + Vector3.up * 0.06f, anchorCol, 0.01f, OverlayOrder + 5);
    }

    private void CellLoop(Transform root, GridSystem grid, int x, int y, Color color, float width, int order)
    {
        Vector3 a = grid.GetWorldPosition(x, y);
        Vector3 b = grid.GetWorldPosition(x + 1, y);
        Vector3 c = grid.GetWorldPosition(x + 1, y + 1);
        Vector3 d = grid.GetWorldPosition(x, y + 1);
        AddLoop(root, new[] { a, b, c, d }, color, width, order);
    }

    public static LineRenderer AddLoop(Transform parent, Vector3[] pts, Color color, float width, int order, bool closed = true)
    {
        if (pts == null || pts.Length < 2) return null;
        if (lineMat == null) lineMat = new Material(Shader.Find("Sprites/Default"));
        var go = new GameObject("r114_loop");
        go.transform.SetParent(parent, false);
        var l = go.AddComponent<LineRenderer>();
        l.material = lineMat;
        l.useWorldSpace = true;
        l.loop = closed && pts.Length >= 3;
        l.startWidth = width;
        l.endWidth = width;
        l.startColor = color;
        l.endColor = color;
        l.positionCount = pts.Length;
        for (int i = 0; i < pts.Length; i++) l.SetPosition(i, new Vector3(pts[i].x, pts[i].y, -0.05f));
        l.sortingLayerID = SortingLayer.NameToID("Building");
        l.sortingOrder = order;
        l.numCornerVertices = 2;
        return l;
    }

    public static LineRenderer AddLine(Transform parent, Vector3 a, Vector3 b, Color color, float width, int order)
    {
        if (lineMat == null) lineMat = new Material(Shader.Find("Sprites/Default"));
        var go = new GameObject("r114_line");
        go.transform.SetParent(parent, false);
        var l = go.AddComponent<LineRenderer>();
        l.material = lineMat;
        l.useWorldSpace = true;
        l.startWidth = width;
        l.endWidth = width;
        l.startColor = color;
        l.endColor = color;
        l.positionCount = 2;
        l.SetPosition(0, new Vector3(a.x, a.y, -0.05f));
        l.SetPosition(1, new Vector3(b.x, b.y, -0.05f));
        l.sortingLayerID = SortingLayer.NameToID("Building");
        l.sortingOrder = order;
        return l;
    }

    private void UpdateText(BuildingInstance inst)
    {
        R114VisualFit.Entry e = data != null ? R114VisualFit.TryEntry(data.name) : null;
        string id = data != null ? data.name : "?";
        string name = data != null ? data.buildingName : "";
        string kind = e != null ? e.kind : "?";
        string status = e != null ? e.status : "?";
        float s = e != null ? (state & 1) == 1 ? e.scale1 : e.scale : 1f;
        float dx = e != null ? (state & 1) == 1 ? e.dx1 : e.dx : 0f;
        float dy = e != null ? (state & 1) == 1 ? e.dy1 : e.dy : 0f;
        float rawW = e != null ? (state & 1) == 1 ? e.rawW1 : e.rawW : 0f;
        float rawH = e != null ? (state & 1) == 1 ? e.rawH1 : e.rawH : 0f;
        float we = e != null ? (state & 1) == 1 ? e.werr1 : e.werr : 0f;
        float de = e != null ? (state & 1) == 1 ? e.derr1 : e.derr : 0f;
        float ce = e != null ? (state & 1) == 1 ? e.centerErr1 : e.centerErr : 0f;
        float ov = e != null ? (state & 1) == 1 ? e.overflow1 : e.overflow : 0f;
        float iou = e != null ? (state & 1) == 1 ? e.iou1 : e.iou : 0f;
        int orient = state & 1;
        int variant = state >> 1;
        string fit = R114VisualFit.FitDisabled ? "OFF(原画)" : "ON";
        text.text =
            string.Format("{0}{1}  |  {2}\n", string.IsNullOrEmpty(caption) ? "" : caption + " · ", id, name) +
            string.Format("分类: {0}/{1}  状态: {2} 类别: {3}  规则: {4}  朝向: {5}  变体: {6}  (state={7})\n", e != null ? e.category : "?", kind, status, e != null ? e.cls : "?", e != null ? e.rule : "?", orient, variant, state) +
            string.Format("逻辑占地: {0}×{1} 格  实测接地: {2:0.00}×{3:0.00} 格\n", fw, fh, rawW, rawH) +
            string.Format("误差 宽{0:0.0}% 深{1:0.0}% 中心{2:0.000}格 越界{3:0.000} IoU{4:0.000}\n", we * 100f, de * 100f, ce, ov, iou) +
            string.Format("缩放 {0:0.###}  dx={1:0.####} dy={2:0.####}  对齐: {3}\n", s, dx, dy, fit) +
            "绿=逻辑占地  青=接地轮廓  红=越界  黄=未覆盖" +
            (string.IsNullOrEmpty(note) ? "" : "\n" + note);
    }
}
