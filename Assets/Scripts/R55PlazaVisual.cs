// R55PlazaVisual.cs
using System.Collections.Generic;
using UnityEngine;

/// <summary>喷泉底盘铺装：独立地面视觉层（建筑层 -1004），不占网格。</summary>
public class R55PlazaVisual : MonoBehaviour
{
    public const int DefaultCells = 20;
    public static int CellsOverride = 0;
    public static int Cells => CellsOverride > 0 ? CellsOverride : DefaultCells;
    public const int PlazaOrder = -1004;
    public const int ShadowOrder = -1005;
    private const float EllipseScale = 0.94f;

    public static bool Hidden;
    private static readonly List<R55PlazaVisual> Active = new List<R55PlazaVisual>();

    private BuildingInstance owner;
    private SpriteRenderer sr;
    private SpriteRenderer shadowSr;
    private float centerLocalY;

    public static int ActiveCount
    {
        get
        {
            Active.RemoveAll(p => p == null);
            return Active.Count;
        }
    }

    public static void SetHidden(bool hidden)
    {
        Hidden = hidden;
        foreach (R55PlazaVisual p in Active)
            if (p != null) p.ApplyVisible();
    }

    public static R55PlazaVisual Create(BuildingInstance fountain, float centerLocalY)
    {
        if (fountain == null) return null;
        Transform old = fountain.transform.Find("R55Plaza");
        if (old != null) Destroy(old.gameObject);
        var go = new GameObject("R55Plaza");
        go.transform.SetParent(fountain.transform, false);
        go.transform.localPosition = new Vector3(0f, centerLocalY, 0f);
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;
        R55PlazaVisual p = go.AddComponent<R55PlazaVisual>();
        p.Init(fountain, centerLocalY);
        return p;
    }

    private void Init(BuildingInstance fountain, float localCenterY)
    {
        owner = fountain;
        centerLocalY = localCenterY;
        SpriteRenderer rootSr = fountain.GetComponent<SpriteRenderer>();
        sr = gameObject.AddComponent<SpriteRenderer>();
        sr.sprite = Resources.Load<Sprite>("R55/Plaza/r55_plaza_" + Cells);
        sr.sortingLayerID = rootSr != null ? rootSr.sortingLayerID : 0;
        sr.sortingOrder = PlazaOrder;
        // 广场外围整圈阴影已移除（R12.3 #09），只保留广场铺地本身

        if (sr.sprite != null)
        {
            // 贴图按 500 PPU 导入；节点再乘父级 0.2、自身 5 抵消
            Vector2 sz = sr.sprite.bounds.size;
            float targetW = Cells * 0.2f;
            float k = targetW / Mathf.Max(0.01f, sz.x * 0.2f);
            transform.localScale = Vector3.one * k;
        }
        Active.RemoveAll(p => p == null);
        Active.Add(this);
        ApplyVisible();
        R123PlazaConnectors.RefreshAll();
    }

    private void OnDestroy()
    {
        Active.Remove(this);
        if (gameObject != null && gameObject.scene.IsValid() && gameObject.scene.isLoaded)
            R123PlazaConnectors.RefreshAll();
    }

    private void ApplyVisible()
    {
        if (sr != null) sr.enabled = !Hidden;
        if (shadowSr != null) shadowSr.enabled = !Hidden;
    }

    private void LateUpdate()
    {
        if (sr != null && sr.sortingOrder != PlazaOrder) sr.sortingOrder = PlazaOrder;
        if (shadowSr != null && shadowSr.sortingOrder != ShadowOrder) shadowSr.sortingOrder = ShadowOrder;
    }

    public static bool IsCellInPlaza(GridSystem grid, int cx, int cy)
    {
        if (grid == null || Hidden) return false;
        Active.RemoveAll(p => p == null);
        if (Active.Count == 0) return false;
        if (FountainZone.IsPlazaCell(cx, cy)) return true; // 与引擎广场格一致
        Vector3 p00 = grid.GetWorldPosition(cx, cy);
        Vector3 p11 = grid.GetWorldPosition(cx + 1, cy + 1);
        Vector3 p10 = grid.GetWorldPosition(cx + 1, cy);
        Vector3 p01 = grid.GetWorldPosition(cx, cy + 1);
        Vector3 cell = (p00 + p11 + p10 + p01) * 0.25f;
        foreach (R55PlazaVisual p in Active)
        {
            if (!TryEllipseOf(grid, p, out Vector3 center, out float a, out float b)) continue;
            float dx = (cell.x - center.x) / a;
            float dy = (cell.y - center.y) / b;
            if (dx * dx + dy * dy <= EllipseScale) return true;
        }
        return false;
    }

    public static bool TryPlazaEllipse(GridSystem grid, out Vector3 center, out float a, out float b)
    {
        center = Vector3.zero; a = 0f; b = 0f;
        if (grid == null || Hidden) return false;
        Active.RemoveAll(p => p == null);
        for (int i = 0; i < Active.Count; i++)
            if (TryEllipseOf(grid, Active[i], out center, out a, out b)) return true;
        return false;
    }

    private static bool TryEllipseOf(GridSystem grid, R55PlazaVisual p, out Vector3 center, out float a, out float b)
    {
        center = Vector3.zero; a = 0f; b = 0f;
        if (p == null || p.owner == null) return false;
        BuildingData d = p.owner.GetBuildingData();
        if (d == null) return false;
        grid.GetXY(p.owner.transform.position, out int ox, out int oy);
        center = grid.GetWorldPosition(ox + d.width / 2, oy + d.height / 2);
        a = Cells * 0.1f;
        b = Cells * 0.05f;
        return true;
    }
}
