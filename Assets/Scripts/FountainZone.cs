// FountainZone.cs
using System.Collections.Generic;
using UnityEngine;

/// <summary>喷泉池沿校准格表：边界 29 格可建、内圈 21 格禁建；R61 等后续规则可复用这里的查询接口。</summary>
public static class FountainZone
{
    public const int OriginX = 27;
    public const int OriginY = 52;
    public const int Width = 8;
    public const int Height = 8;
    public const string DenyReason = "喷泉内圈不可建造";

    // 内圈 21 格，相对喷泉原点偏移；地面池沿 ∩ 格多边形：完整在环内且不碰边界
    private static readonly int[] InteriorOffsets =
    {
        4, 0, 2, 1, 3, 1, 4, 1, 5, 1, 1, 2, 2, 2, 3, 2, 4, 2, 5, 2,
        0, 3, 1, 3, 2, 3, 3, 3, 4, 3, 0, 4, 1, 4, 2, 4, 3, 4, 1, 5, 2, 5,
    };

    // 边界 29 格（含池沿任意一段或切点，可建；放置判定不拦截）
    public static readonly Vector2Int[] BoundaryCells = BuildBoundary();
    public static readonly Vector2Int[] InteriorCells = BuildInteriorArray();

    private static readonly HashSet<int> interiorSet = BuildInteriorSet();

    private static int Key(int x, int y) { return x * 1000 + y; }

    private static Vector2Int[] BuildBoundary()
    {
        int[] abs =
        {
            29, 51, 30, 51, 31, 51, 32, 51, 28, 52, 29, 52, 30, 52, 32, 52, 33, 52,
            27, 53, 28, 53, 33, 53, 26, 54, 27, 54, 33, 54, 26, 55, 32, 55, 33, 55,
            26, 56, 31, 56, 32, 56, 26, 57, 27, 57, 30, 57, 31, 57, 27, 58, 28, 58, 29, 58, 30, 58,
        };
        var a = new Vector2Int[abs.Length / 2];
        for (int i = 0; i < a.Length; i++) a[i] = new Vector2Int(abs[i * 2], abs[i * 2 + 1]);
        return a;
    }

    private static Vector2Int[] BuildInteriorArray()
    {
        var a = new Vector2Int[InteriorOffsets.Length / 2];
        for (int i = 0; i < a.Length; i++)
            a[i] = new Vector2Int(OriginX + InteriorOffsets[i * 2], OriginY + InteriorOffsets[i * 2 + 1]);
        return a;
    }

    private static HashSet<int> BuildInteriorSet()
    {
        var set = new HashSet<int>();
        for (int i = 0; i < InteriorOffsets.Length; i += 2)
            set.Add(Key(OriginX + InteriorOffsets[i], OriginY + InteriorOffsets[i + 1]));
        return set;
    }

    public static bool IsInteriorCell(int x, int y)
    {
        return interiorSet.Contains(Key(x, y));
    }

    /// <summary>完整占地逐格判定：任意一格落入内圈即禁建。</summary>
    public static bool HitsInterior(int x, int y, int w, int h)
    {
        for (int dx = 0; dx < w; dx++)
            for (int dy = 0; dy < h; dy++)
                if (IsInteriorCell(x + dx, y + dy)) return true;
        return false;
    }

    public static bool IsFountain(BuildingData data)
    {
        if (data == null) return false;
        if (WatercolorBuildingMap.IsFountain(data.name)) return true;
        BuildManager bm = BuildManager.Instance;
        return bm != null && data == bm.FountainBuildingData;
    }

    // 喷泉只占内圈 21 格，旧 8×8 矩形其余格释放给边界/外侧；旧存档内圈已有建筑时不覆盖
    public static void RegisterOnGrid(GridSystem grid, BuildingData data, int x, int y, int w, int h, BuildingInstance inst)
    {
        if (grid == null) return;
        var placed = new PlacedObject(data, x, y, inst);
        if (!IsFountain(data))
        {
            grid.PlaceObjectOnArea(x, y, w, h, placed);
            return;
        }
        for (int i = 0; i < InteriorOffsets.Length; i += 2)
        {
            GridObject cell = grid.GetGridObject(x + InteriorOffsets[i], y + InteriorOffsets[i + 1]);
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
        for (int i = 0; i < InteriorOffsets.Length; i += 2)
        {
            GridObject cell = grid.GetGridObject(x + InteriorOffsets[i], y + InteriorOffsets[i + 1]);
            if (cell != null && cell.GetPlacedObject() == placed) cell.ClearPlacedObject();
        }
    }

    // 旧存档内圈建筑先入 occ 时不覆盖（与 RegisterOnGrid 一致）
    public static void SetEngineOcc(int[] occ, int w, int bx, int by, int bw, int bh, int uid)
    {
        for (int i = 0; i < InteriorOffsets.Length; i += 2)
        {
            int dx = InteriorOffsets[i], dy = InteriorOffsets[i + 1];
            if (dx >= bw || dy >= bh) continue;
            int idx = (by + dy) * w + bx + dx;
            if (occ[idx] < 0) occ[idx] = uid;
        }
    }

    public static void ClearEngineOcc(int[] occ, int w, int bx, int by, int bw, int bh, int uid)
    {
        for (int i = 0; i < InteriorOffsets.Length; i += 2)
        {
            int dx = InteriorOffsets[i], dy = InteriorOffsets[i + 1];
            if (dx >= bw || dy >= bh) continue;
            int idx = (by + dy) * w + bx + dx;
            if (occ[idx] == uid) occ[idx] = -1;
        }
    }
}
