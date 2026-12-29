using System.Collections.Generic;

// UnityEngine-free port of Assets/Scripts/FountainZone.cs for offline engine parity.
public static class FountainZone
{
    public const int OriginX = 27, OriginY = 52, Width = 8, Height = 8;
    public const int CenterX = 31, CenterY = 56, Radius = 10;
    public const string DenyReason = "喷泉广场内不可建造";

    static bool InDisc(int x, int y)
    {
        int dx = x > CenterX ? x - CenterX : (CenterX > x + 1 ? CenterX - (x + 1) : 0);
        int dy = y > CenterY ? y - CenterY : (CenterY > y + 1 ? CenterY - (y + 1) : 0);
        return dx * dx + dy * dy < Radius * Radius;
    }

    static readonly int[][] Cells = BuildCells();
    static readonly HashSet<int> Set = BuildSet();

    static int Key(int x, int y) { return x * 1000 + y; }

    static int[][] BuildCells()
    {
        var list = new List<int[]>();
        for (int x = CenterX - Radius - 1; x <= CenterX + Radius; x++)
            for (int y = CenterY - Radius - 1; y <= CenterY + Radius; y++)
                if (InDisc(x, y)) list.Add(new[] { x, y });
        return list.ToArray();
    }

    static HashSet<int> BuildSet()
    {
        var s = new HashSet<int>();
        foreach (var c in Cells) s.Add(Key(c[0], c[1]));
        return s;
    }

    public static bool IsPlazaCell(int x, int y) { return Set.Contains(Key(x, y)); }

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
        foreach (var c in Cells)
        {
            int ax = bx + c[0] - OriginX, ay = by + c[1] - OriginY;
            if (ax < 0 || ay < 0 || ax >= w || ay >= occ.Length / w) continue;
            int idx = ay * w + ax;
            if (occ[idx] < 0) occ[idx] = uid;
        }
    }

    public static void ClearEngineOcc(int[] occ, int w, int bx, int by, int bw, int bh, int uid)
    {
        foreach (var c in Cells)
        {
            int ax = bx + c[0] - OriginX, ay = by + c[1] - OriginY;
            if (ax < 0 || ay < 0 || ax >= w || ay >= occ.Length / w) continue;
            int idx = ay * w + ax;
            if (occ[idx] == uid) occ[idx] = -1;
        }
    }
}
