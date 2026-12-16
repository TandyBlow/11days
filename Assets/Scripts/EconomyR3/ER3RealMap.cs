using System;
using System.Collections.Generic;
using UnityEngine;

namespace EconomyR3
{
    // Builds ER3 terrain from the real SampleScene grid + BuildableArea polygon + island mask.
    // Mirrors Tools/EconomyR3/realmap_build.py; the resource map is validated against this at runtime.
    public static class ER3RealMap
    {
        public const float PlateCenterX = 2.92f, PlateCenterY = 0.69f;
        public const float PlateWidth = 5476f / 200f, PlateHeight = 4740f / 200f;
        public const float X0 = PlateCenterX - PlateWidth * 0.5f;
        public const float X1 = PlateCenterX + PlateWidth * 0.5f;
        public const float Y0 = PlateCenterY - PlateHeight * 0.5f;
        public const float Y1 = PlateCenterY + PlateHeight * 0.5f;
        public const byte AlphaLand = 128;
        public const int ShallowBand = 4;
        public const int FountainX = 27, FountainY = 52;

        public static byte[] AlphaGrid(Color32[] mask, int mw, int mh)
        {
            var grid = new byte[mw * mh];
            for (int i = 0; i < grid.Length; i++) grid[i] = mask[i].a;
            return grid;
        }

        public static byte AlphaAtWorld(byte[] alpha, int mw, int mh, float wx, float wy)
        {
            float u = (wx - X0) / (X1 - X0);
            float v = (wy - Y0) / (Y1 - Y0);
            if (u < 0f || u >= 1f || v < 0f || v >= 1f) return 0;
            int px = Mathf.Clamp((int)(u * (mw - 1)), 0, mw - 1);
            int py = Mathf.Clamp((int)(v * (mh - 1)), 0, mh - 1);
            return alpha[py * mw + px];
        }

        public static bool[] BuildableCells(BuildManager bm, BuildableArea area)
        {
            int w = bm.gridWidth, h = bm.gridHeight;
            var map = new bool[w * h];
            Transform t = bm.transform;
            Vector3 half = t.TransformVector(new Vector3(bm.cellSize, bm.cellSize, 0f)) * 0.5f;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    Vector3 p = t.TransformPoint(new Vector3(x * bm.cellSize + bm.gridOrigin.x, y * bm.cellSize + bm.gridOrigin.y, 0f)) + half;
                    map[y * w + x] = area.IsWorldPointInside(p);
                }
            return map;
        }

        public static byte[] Classify(bool[] buildable, byte[] alphaAtCell, int w, int h, int shallowBand)
        {
            var cells = new byte[w * h];
            for (int i = 0; i < cells.Length; i++)
                cells[i] = buildable[i] ? ER3Map.LAND : (alphaAtCell[i] > AlphaLand ? ER3Map.ROCK : ER3Map.SEA);
            var dist = new int[w * h];
            var q = new Queue<int>();
            for (int i = 0; i < cells.Length; i++)
            {
                dist[i] = cells[i] == ER3Map.SEA ? -1 : 0;
                if (dist[i] == 0) q.Enqueue(i);
            }
            while (q.Count > 0)
            {
                int i = q.Dequeue();
                if (dist[i] >= shallowBand) continue;
                int x = i % w, y = i / w;
                if (x > 0 && dist[i - 1] < 0) { dist[i - 1] = dist[i] + 1; q.Enqueue(i - 1); }
                if (x + 1 < w && dist[i + 1] < 0) { dist[i + 1] = dist[i] + 1; q.Enqueue(i + 1); }
                if (y > 0 && dist[i - w] < 0) { dist[i - w] = dist[i] + 1; q.Enqueue(i - w); }
                if (y + 1 < h && dist[i + w] < 0) { dist[i + w] = dist[i] + 1; q.Enqueue(i + w); }
            }
            for (int i = 0; i < cells.Length; i++)
                if (cells[i] == ER3Map.SEA && dist[i] >= 0 && dist[i] <= shallowBand) cells[i] = ER3Map.SHALLOW;
            return cells;
        }

        public static ER3Map BuildFromScene(BuildManager bm, BuildableArea area, byte[] alpha, int mw, int mh, int fountainX, int fountainY)
        {
            int w = bm.gridWidth, h = bm.gridHeight;
            var buildable = BuildableCells(bm, area);
            var alphaAt = new byte[w * h];
            Transform t = bm.transform;
            Vector3 half = t.TransformVector(new Vector3(bm.cellSize, bm.cellSize, 0f)) * 0.5f;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    Vector3 p = t.TransformPoint(new Vector3(x * bm.cellSize + bm.gridOrigin.x, y * bm.cellSize + bm.gridOrigin.y, 0f)) + half;
                    alphaAt[y * w + x] = AlphaAtWorld(alpha, mw, mh, p.x, p.y);
                }
            var cells = Classify(buildable, alphaAt, w, h, ShallowBand);
            return new ER3Map("unity_sample_scene", 0, w, h, cells, fountainX, fountainY);
        }

        /// <summary>Compare the resource map LAND bits with the live grid buildable flags.</summary>
        public static int CountMismatches(ER3Map map, GridSystem grid)
        {
            if (map == null || grid == null) return -1;
            if (map.w != grid.width || map.h != grid.height) return -2;
            int bad = 0;
            for (int y = 0; y < grid.height; y++)
                for (int x = 0; x < grid.width; x++)
                {
                    var go = grid.GetGridObject(x, y);
                    bool live = go != null && go.isBuildable;
                    bool mapped = map.cells[y * map.w + x] == ER3Map.LAND;
                    if (live != mapped) bad++;
                }
            return bad;
        }
    }
}
