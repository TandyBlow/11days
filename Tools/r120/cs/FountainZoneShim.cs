// Console-safe copy of the deterministic plaza math in Assets/Scripts/FountainZone.cs
// (the original also carries Unity-only grid helpers). Only the members used by ER3Engine are kept.
using System.Collections.Generic;

public static class FountainZone
{
    public const int OriginX = 27;
    public const int OriginY = 52;
    public const int Width = 8;
    public const int Height = 8;
    public const int CenterX = 31;
    public const int CenterY = 56;
    public const int Radius = 10;

    private struct Cell { public int x, y; }

    private static readonly Cell[] plazaCells = BuildPlazaArray();
    private static readonly HashSet<int> plazaSet = BuildPlazaSet();

    private static int Key(int x, int y) { return x * 1000 + y; }

    private static bool InDisc(int x, int y)
    {
        int dx = x > CenterX ? x - CenterX : (CenterX > x + 1 ? CenterX - (x + 1) : 0);
        int dy = y > CenterY ? y - CenterY : (CenterY > y + 1 ? CenterY - (y + 1) : 0);
        return dx * dx + dy * dy < Radius * Radius;
    }

    private static Cell[] BuildPlazaArray()
    {
        var list = new List<Cell>();
        for (int x = CenterX - Radius - 1; x <= CenterX + Radius; x++)
            for (int y = CenterY - Radius - 1; y <= CenterY + Radius; y++)
                if (InDisc(x, y)) list.Add(new Cell { x = x, y = y });
        return list.ToArray();
    }

    private static HashSet<int> BuildPlazaSet()
    {
        var set = new HashSet<int>();
        for (int i = 0; i < plazaCells.Length; i++) set.Add(Key(plazaCells[i].x, plazaCells[i].y));
        return set;
    }

    public static bool IsPlazaCell(int x, int y) { return plazaSet.Contains(Key(x, y)); }

    public static bool IsAdjacentToPlaza(int x, int y)
    {
        return IsPlazaCell(x - 1, y) || IsPlazaCell(x + 1, y) || IsPlazaCell(x, y - 1) || IsPlazaCell(x, y + 1);
    }

    public static bool HitsPlaza(int x, int y, int w, int h)
    {
        for (int dx = 0; dx < w; dx++)
            for (int dy = 0; dy < h; dy++)
                if (IsPlazaCell(x + dx, y + dy)) return true;
        return false;
    }

    public static void SetEngineOcc(int[] occ, int w, int bx, int by, int bw, int bh, int uid)
    {
        for (int i = 0; i < plazaCells.Length; i++)
        {
            int ax = bx + plazaCells[i].x - OriginX;
            int ay = by + plazaCells[i].y - OriginY;
            if (ax < 0 || ay < 0 || ax >= w || ay >= occ.Length / w) continue;
            int idx = ay * w + ax;
            if (occ[idx] < 0) occ[idx] = uid;
        }
    }

    public static void ClearEngineOcc(int[] occ, int w, int bx, int by, int bw, int bh, int uid)
    {
        for (int i = 0; i < plazaCells.Length; i++)
        {
            int ax = bx + plazaCells[i].x - OriginX;
            int ay = by + plazaCells[i].y - OriginY;
            if (ax < 0 || ay < 0 || ax >= w || ay >= occ.Length / w) continue;
            int idx = ay * w + ax;
            if (occ[idx] == uid) occ[idx] = -1;
        }
    }
}
