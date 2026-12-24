// FountainZone.cs
using System.Collections.Generic;
using UnityEngine;

/// <summary>喷泉广场统一网格定义：椭圆石面覆盖格禁建，外缘共享边可接入路网。</summary>
public static class FountainZone
{
    public const int OriginX = 27;
    public const int OriginY = 52;
    public const int Width = 8;
    public const int Height = 8;
    public const int CenterX = 31;
    public const int CenterY = 56;
    public const int Radius = 10;
    public const string DenyReason = "喷泉广场内不可建造";

    public static readonly Vector2Int[] PlazaCells = BuildPlazaArray();
    public static readonly Vector2Int[] InteriorCells = PlazaCells;
    public static readonly Vector2Int[] BoundaryCells = new Vector2Int[0];

    private static readonly HashSet<int> plazaSet = BuildPlazaSet();

    private static int Key(int x, int y) { return x * 1000 + y; }

    private static bool InDisc(int x, int y)
    {
        int dx = x > CenterX ? x - CenterX : (CenterX > x + 1 ? CenterX - (x + 1) : 0);
        int dy = y > CenterY ? y - CenterY : (CenterY > y + 1 ? CenterY - (y + 1) : 0);
        return dx * dx + dy * dy < Radius * Radius;
    }

    private static Vector2Int[] BuildPlazaArray()
    {
        var list = new List<Vector2Int>();
        for (int x = CenterX - Radius - 1; x <= CenterX + Radius; x++)
            for (int y = CenterY - Radius - 1; y <= CenterY + Radius; y++)
                if (InDisc(x, y)) list.Add(new Vector2Int(x, y));
        return list.ToArray();
    }

    private static HashSet<int> BuildPlazaSet()
    {
        var set = new HashSet<int>();
        foreach (var c in PlazaCells) set.Add(Key(c.x, c.y));
        return set;
    }

    public static bool IsPlazaCell(int x, int y)
    {
        return plazaSet.Contains(Key(x, y));
    }

    public static bool IsInteriorCell(int x, int y)
    {
        return IsPlazaCell(x, y);
    }

    public static bool IsAdjacentToPlaza(int x, int y)
    {
        return IsPlazaCell(x - 1, y) || IsPlazaCell(x + 1, y) || IsPlazaCell(x, y - 1) || IsPlazaCell(x, y + 1);
    }

    /// <summary>完整占地逐格判定：任意一格落入广场石面即禁建。</summary>
    public static bool HitsPlaza(int x, int y, int w, int h)
    {
        for (int dx = 0; dx < w; dx++)
            for (int dy = 0; dy < h; dy++)
                if (IsPlazaCell(x + dx, y + dy)) return true;
        return false;
    }

    public static bool HitsInterior(int x, int y, int w, int h)
    {
        return HitsPlaza(x, y, w, h);
    }

    public static bool IsFountain(BuildingData data)
    {
        if (data == null) return false;
        if (WatercolorBuildingMap.IsFountain(data.name)) return true;
        BuildManager bm = BuildManager.Instance;
        return bm != null && data == bm.FountainBuildingData;
    }

    // 喷泉占用整个广场；旧存档已有建筑/道路的格子不覆盖
    public static void RegisterOnGrid(GridSystem grid, BuildingData data, int x, int y, int w, int h, BuildingInstance inst)
    {
        if (grid == null) return;
        var placed = new PlacedObject(data, x, y, inst);
        if (!IsFountain(data))
        {
            grid.PlaceObjectOnArea(x, y, w, h, placed);
            return;
        }
        for (int i = 0; i < PlazaCells.Length; i++)
        {
            GridObject cell = grid.GetGridObject(PlazaCells[i].x, PlazaCells[i].y);
            if (cell != null && cell.GetPlacedObject() == null) cell.SetPlacedObject(placed);
        }
    }

    public static void ClearFromGrid(GridSystem grid, BuildingData data, int x, int y, int w, int h, PlacedObject placed)
    {
        if (grid == null) return;
        if (!IsFountain(data))
        {
            grid.ClearObjectArea(x, y, w, h);
            return;
        }
        for (int i = 0; i < PlazaCells.Length; i++)
        {
            GridObject cell = grid.GetGridObject(PlazaCells[i].x, PlazaCells[i].y);
            if (cell != null && cell.GetPlacedObject() == placed) cell.ClearPlacedObject();
        }
    }

    // 旧存档内已有建筑/道路的 occ 不覆盖
    public static void SetEngineOcc(int[] occ, int w, int bx, int by, int bw, int bh, int uid)
    {
        for (int i = 0; i < PlazaCells.Length; i++)
        {
            int ax = bx + PlazaCells[i].x - OriginX;
            int ay = by + PlazaCells[i].y - OriginY;
            if (ax < 0 || ay < 0 || ax >= w || ay >= occ.Length / w) continue;
            int idx = ay * w + ax;
            if (occ[idx] < 0) occ[idx] = uid;
        }
    }

    public static void ClearEngineOcc(int[] occ, int w, int bx, int by, int bw, int bh, int uid)
    {
        for (int i = 0; i < PlazaCells.Length; i++)
        {
            int ax = bx + PlazaCells[i].x - OriginX;
            int ay = by + PlazaCells[i].y - OriginY;
            if (ax < 0 || ay < 0 || ax >= w || ay >= occ.Length / w) continue;
            int idx = ay * w + ax;
            if (occ[idx] == uid) occ[idx] = -1;
        }
    }
}
