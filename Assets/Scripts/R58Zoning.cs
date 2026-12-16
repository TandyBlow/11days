// R58Zoning.cs
using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class R58Pt { public float x; public float y; }
[Serializable]
public class R58ZoneData { public string name; public string kind; public R58Pt[] points; }
[Serializable]
public class R58ExcData { public int x; public int y; public bool allow; }
[Serializable]
public class R58ZoningData { public R58ZoneData[] zones; public R58ExcData[] exceptions; }

/// <summary>R58 建造边界：可建 = 完整占地每个格子的菱形都在 flat_grass 多边形内；逐格例外优先。</summary>
public static class R58Zoning
{
    public static bool Loaded { get; private set; }
    public static int ExceptionCount { get; private set; }
    public static int VertexCount { get; private set; }
    public static Vector2[] Flat { get; private set; }
    private static bool loadTried;
    private static double[] fx = new double[0];
    private static double[] fy = new double[0];
    private static readonly Dictionary<long, bool> exceptions = new Dictionary<long, bool>();

    public static void EnsureLoaded()
    {
        if (Loaded || loadTried) return;
        loadTried = true;
        TextAsset ta = Resources.Load<TextAsset>("R58/r58_zoning");
        if (ta == null) { Debug.LogError("[R58] Resources/R58/r58_zoning.json 缺失，R58 模式无法建造"); return; }
        R58ZoningData data = JsonUtility.FromJson<R58ZoningData>(ta.text);
        if (data == null || data.zones == null) { Debug.LogError("[R58] r58_zoning.json 解析失败"); return; }
        foreach (R58ZoneData z in data.zones)
        {
            if (z == null || z.kind != "allow" || z.points == null) continue;
            int n = z.points.Length;
            fx = new double[n];
            fy = new double[n];
            Flat = new Vector2[n];
            for (int i = 0; i < n; i++) { fx[i] = z.points[i].x; fy[i] = z.points[i].y; Flat[i] = new Vector2(z.points[i].x, z.points[i].y); }
            VertexCount = n;
            break;
        }
        if (fx.Length < 3) { Debug.LogError("[R58] r58_zoning.json 缺少 flat_grass 多边形"); return; }
        if (data.exceptions != null)
        {
            foreach (R58ExcData e in data.exceptions)
            {
                if (e == null) continue;
                exceptions[Key(e.x, e.y)] = e.allow;
            }
        }
        ExceptionCount = exceptions.Count;
        Loaded = true;
        Debug.Log("[R58] zoning loaded verts=" + VertexCount + " exceptions=" + ExceptionCount);
    }

    private static long Key(int x, int y) { return (long)x * 1000L + y; }

    public static bool CellOk(GridSystem grid, int x, int y)
    {
        if (grid == null) return false;
        EnsureLoaded();
        if (!Loaded) return false;
        if (x < 0 || y < 0 || x >= grid.width || y >= grid.height) return false;
        bool ov;
        if (exceptions.TryGetValue(Key(x, y), out ov)) return ov;
        return CellInFlat(grid, x, y);
    }

    public static bool FootprintOk(GridSystem grid, int x, int y, int w, int h)
    {
        for (int dx = 0; dx < w; dx++)
            for (int dy = 0; dy < h; dy++)
                if (!CellOk(grid, x + dx, y + dy)) return false;
        return true;
    }

    /// <summary>整格菱形是否完整落在 flat_grass 内：四角都在内，且多边形边不穿过格子四条边。</summary>
    public static bool CellInFlat(GridSystem grid, int x, int y)
    {
        Vector3 p0 = grid.GetWorldPosition(x, y);
        Vector3 p1 = grid.GetWorldPosition(x + 1, y);
        Vector3 p2 = grid.GetWorldPosition(x + 1, y + 1);
        Vector3 p3 = grid.GetWorldPosition(x, y + 1);
        if (!PointInPoly(p0.x, p0.y) || !PointInPoly(p1.x, p1.y) ||
            !PointInPoly(p2.x, p2.y) || !PointInPoly(p3.x, p3.y)) return false;
        int n = fx.Length;
        for (int i = 0; i < n; i++)
        {
            int j = (i + 1) % n;
            double ax = fx[i], ay = fy[i], bx = fx[j], by = fy[j];
            if (SegIntersect(ax, ay, bx, by, p0.x, p0.y, p1.x, p1.y)) return false;
            if (SegIntersect(ax, ay, bx, by, p1.x, p1.y, p2.x, p2.y)) return false;
            if (SegIntersect(ax, ay, bx, by, p2.x, p2.y, p3.x, p3.y)) return false;
            if (SegIntersect(ax, ay, bx, by, p3.x, p3.y, p0.x, p0.y)) return false;
        }
        return true;
    }

    private static bool PointInPoly(float px, float py)
    {
        double x = px, y = py;
        bool inside = false;
        int n = fx.Length;
        int j = n - 1;
        for (int i = 0; i < n; i++)
        {
            double xi = fx[i], yi = fy[i], xj = fx[j], yj = fy[j];
            if ((yi > y) != (yj > y))
            {
                if (x < (xj - xi) * (y - yi) / (yj - yi) + xi) inside = !inside;
            }
            j = i;
        }
        return inside;
    }

    private static double Orient(double ax, double ay, double bx, double by, double cx, double cy)
    {
        return (bx - ax) * (cy - ay) - (by - ay) * (cx - ax);
    }

    private static bool SegIntersect(double ax, double ay, double bx, double by, double cx, double cy, double dx, double dy)
    {
        double o1 = Orient(ax, ay, bx, by, cx, cy);
        double o2 = Orient(ax, ay, bx, by, dx, dy);
        double o3 = Orient(cx, cy, dx, dy, ax, ay);
        double o4 = Orient(cx, cy, dx, dy, bx, by);
        return ((o1 > 0) != (o2 > 0)) && ((o3 > 0) != (o4 > 0));
    }
}
