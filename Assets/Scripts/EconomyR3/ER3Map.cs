using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

namespace EconomyR3
{
    public class ER3Map
    {
        public const byte LAND = 0, SHALLOW = 1, SEA = 2, ROCK = 3;

        public string kind;
        public int seed;
        public int w, h;
        public byte[] cells;      // index y*w+x
        public byte[] waterDist;  // 4-neighbour BFS distance to SEA/SHALLOW
        public int fountainX, fountainY;
        public string terrainHash;

        public ER3Map(string kind, int seed, int w, int h, byte[] cells, int fountainX, int fountainY)
        {
            this.kind = kind;
            this.seed = seed;
            this.w = w;
            this.h = h;
            this.cells = cells;
            this.fountainX = fountainX;
            this.fountainY = fountainY;
            this.terrainHash = HashCells(cells);
            this.waterDist = CalcWaterDist(w, h, cells);
        }

        public static string HashCells(byte[] cells)
        {
            using (var sha = SHA1.Create())
            {
                var hash = sha.ComputeHash(cells);
                var sb = new StringBuilder(12);
                for (int i = 0; i < 6; i++) sb.Append(hash[i].ToString("x2"));
                return sb.ToString();
            }
        }

        static byte[] CalcWaterDist(int w, int h, byte[] cells)
        {
            const int INF = 255;
            var dist = new byte[w * h];
            for (int i = 0; i < dist.Length; i++) dist[i] = INF;
            var q = new Queue<int>();
            for (int i = 0; i < cells.Length; i++)
            {
                if (cells[i] == SEA || cells[i] == SHALLOW) { dist[i] = 0; q.Enqueue(i); }
            }
            while (q.Count > 0)
            {
                int i = q.Dequeue();
                int d = dist[i] + 1;
                if (d >= INF) continue;
                int x = i % w, y = i / w;
                if (x > 0 && dist[i - 1] > d) { dist[i - 1] = (byte)d; q.Enqueue(i - 1); }
                if (x + 1 < w && dist[i + 1] > d) { dist[i + 1] = (byte)d; q.Enqueue(i + 1); }
                if (y > 0 && dist[i - w] > d) { dist[i - w] = (byte)d; q.Enqueue(i - w); }
                if (y + 1 < h && dist[i + w] > d) { dist[i + w] = (byte)d; q.Enqueue(i + w); }
            }
            return dist;
        }

        public static ER3Map FromJson(Dictionary<string, object> m)
        {
            int w = J.Int(m, "w"), h = J.Int(m, "h");
            var cells = new byte[w * h];
            var rle = J.Arr(m, "rle");
            int p = 0;
            foreach (var item in rle)
            {
                var pair = J.Arr(item);
                byte code = (byte)J.Num(pair[0]);
                int n = (int)J.Num(pair[1]);
                for (int k = 0; k < n; k++) cells[p++] = code;
            }
            if (p != w * h) throw new FormatException("map rle length mismatch: " + p + " vs " + w * h);
            var f = J.Arr(m, "fountain");
            var map = new ER3Map(J.Str(m, "kind", "fixture"), J.Int(m, "seed", 0), w, h, cells, (int)J.Num(f[0]), (int)J.Num(f[1]));
            string th = J.Str(m, "terrain_hash");
            if (!string.IsNullOrEmpty(th) && th != map.terrainHash)
                throw new FormatException("terrain hash mismatch: " + map.terrainHash + " vs " + th);
            return map;
        }

        public List<object> ToRle()
        {
            var rle = new List<object>();
            int cur = -1, n = 0;
            foreach (byte c in cells)
            {
                if (c == cur) n++;
                else
                {
                    if (n > 0) rle.Add(new List<object> { (double)cur, (double)n });
                    cur = c; n = 1;
                }
            }
            if (n > 0) rle.Add(new List<object> { (double)cur, (double)n });
            return rle;
        }

        public Dictionary<string, object> ToJson()
        {
            return new Dictionary<string, object>
            {
                ["kind"] = kind, ["seed"] = seed, ["w"] = w, ["h"] = h,
                ["rle"] = ToRle(), ["fountain"] = new List<object> { (double)fountainX, (double)fountainY },
                ["terrain_hash"] = terrainHash,
            };
        }

        // Minimum water distance over a building rect.
        public int CoastDist(int x, int y, int bw, int bh)
        {
            int d = 255;
            for (int yy = y; yy < y + bh; yy++)
            {
                int b = yy * w;
                for (int xx = x; xx < x + bw; xx++)
                {
                    int v = waterDist[b + xx];
                    if (v < d) { d = v; if (d == 0) return 0; }
                }
            }
            return d;
        }
    }
}
