using System;
using System.Collections.Generic;
using UnityEngine;
using D10 = Day10;

namespace Day10R7
{
    // R7.2 island-wide blood flood: grid Dijkstra arrival map sampled on real ground layer.
    public class R72Flood : IDisposable
    {
        public bool Valid { get; private set; }
        public Vector2 SourceCell { get; private set; }
        public string Stats { get; private set; } = "";
        GameObject go;
        Material mat;
        Texture2D tex;

        public R72Flood(R7BattleWorld world, D10.Snapshot snap, Vector2 sourceCell, int fx, int fy, int fw, int fh)
        {
            if (world == null || snap == null) return;
            GridSystem g = BuildManager.Instance != null ? BuildManager.Instance.GetGrid() : null;
            int W = g != null ? g.width : 100;
            int H = g != null ? g.height : 130;
            if (W <= 0 || H <= 0) return;
            SourceCell = sourceCell;

            bool[] block = new bool[W * H];
            byte[] cls = new byte[W * H];
            float[] cost = new float[W * H];
            for (int i = 0; i < W * H; i++) cost[i] = 1.05f;

            foreach (D10.SnapshotBuilding b in snap.buildings)
            {
                bool blocks = b.kind == D10.BuildingKind.Residence || b.kind == D10.BuildingKind.Shop || b.kind == D10.BuildingKind.OceanHeart;
                bool road = b.kind == D10.BuildingKind.Road;
                bool farm = (b.baseId ?? "").Contains("farm") || (b.defId ?? "").Contains("farm");
                bool deco = b.kind == D10.BuildingKind.Decoration;
                for (int y = b.y; y < b.y + b.h; y++)
                    for (int x = b.x; x < b.x + b.w; x++)
                    {
                        if (x < 0 || y < 0 || x >= W || y >= H) continue;
                        int i = y * W + x;
                        if (blocks) block[i] = true;
                        if (road) { cls[i] = 0; cost[i] = 0.24f; }
                        else if (farm) { cost[i] = 0.9f; }
                        else if (deco) { cost[i] = 0.95f; }
                    }
            }
            // Fountain footprint + pool ring stays clear.
            float fcx = fx + fw * 0.5f, fcy = fy + fh * 0.5f;
            float fr2 = (Mathf.Max(fw, fh) * 0.5f + 1.2f);
            fr2 *= fr2;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float dx = x + 0.5f - fcx, dy = y + 0.5f - fcy;
                    if (dx * dx + dy * dy <= fr2) block[y * W + x] = true;
                }
            // Plaza band around the fountain overflows after roads.
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int i = y * W + x;
                    if (block[i] || cls[i] == 0) continue;
                    float dx = (x + 0.5f - fcx) / (fw * 0.5f + 11f), dy = (y + 0.5f - fcy) / (fh * 0.5f + 8f);
                    if (dx * dx + dy * dy <= 1f) { cls[i] = 128; cost[i] = Mathf.Min(cost[i], 0.75f); }
                }

            bool[] land = new bool[W * H];
            string islandNote = "none";
            EconomyR3.ER3Map rmap = EconomyR3Mode.RealMap;
            if (rmap != null && rmap.w == W && rmap.h == H && rmap.cells != null && rmap.cells.Length == W * H)
            {
                for (int i = 0; i < W * H; i++)
                {
                    byte c = rmap.cells[i];
                    land[i] = c == EconomyR3.ER3Map.LAND || c == EconomyR3.ER3Map.ROCK;
                }
                islandNote = "er3map";
            }
            else land = SampleIsland(world, W, H, out islandNote);
            int landN = 0;
            for (int i = 0; i < W * H; i++) if (land[i]) landN++;
            if (landN < 60)
            {
                // Fallback: blob around the occupied town.
                land = FallbackIsland(W, H, snap, fx, fy, fw, fh);
                islandNote = "fallback " + islandNote;
            }
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                    if (!land[y * W + x] && block[y * W + x]) land[y * W + x] = true;

            // Sea band: up to 8 cells from coastline.
            int[] seaDepth = new int[W * H];
            for (int i = 0; i < W * H; i++) seaDepth[i] = -1;
            var q = new Queue<int>();
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int i = y * W + x;
                    if (!land[i]) continue;
                    bool coast = x == 0 || y == 0 || x == W - 1 || y == H - 1;
                    if (!coast)
                    {
                        if (!land[i + 1] || !land[i - 1] || !land[i + W] || !land[i - W]) coast = true;
                    }
                    if (coast)
                    {
                        for (int k = 0; k < 4; k++)
                        {
                            int nx = x + (k == 0 ? 1 : k == 1 ? -1 : 0), ny = y + (k == 2 ? 1 : k == 3 ? -1 : 0);
                            if (nx < 0 || ny < 0 || nx >= W || ny >= H) continue;
                            int ni = ny * W + nx;
                            if (land[ni] || seaDepth[ni] >= 0) continue;
                            seaDepth[ni] = 1;
                            q.Enqueue(ni);
                        }
                    }
                }
            while (q.Count > 0)
            {
                int i = q.Dequeue();
                int d = seaDepth[i];
                if (d >= 8) continue;
                int x = i % W, y = i / W;
                for (int k = 0; k < 4; k++)
                {
                    int nx = x + (k == 0 ? 1 : k == 1 ? -1 : 0), ny = y + (k == 2 ? 1 : k == 3 ? -1 : 0);
                    if (nx < 0 || ny < 0 || nx >= W || ny >= H) continue;
                    int ni = ny * W + nx;
                    if (land[ni] || seaDepth[ni] >= 0) continue;
                    seaDepth[ni] = d + 1;
                    q.Enqueue(ni);
                }
            }

            // Nearest valid cell to the requested source.
            int src = -1;
            int scx = Mathf.Clamp(Mathf.FloorToInt(sourceCell.x), 0, W - 1), scy = Mathf.Clamp(Mathf.FloorToInt(sourceCell.y), 0, H - 1);
            float bestD = float.MaxValue;
            for (int r = 0; r <= 8 && src < 0; r++)
            {
                for (int dy = -r; dy <= r; dy++)
                    for (int dx = -r; dx <= r; dx++)
                    {
                        int x = scx + dx, y = scy + dy;
                        if (x < 0 || y < 0 || x >= W || y >= H) continue;
                        int i = y * W + x;
                        if (block[i] || (!land[i] && seaDepth[i] < 0)) continue;
                        float dd = dx * dx + dy * dy + (cls[i] == 0 ? -2f : 0f);
                        if (dd < bestD) { bestD = dd; src = i; }
                    }
                if (src >= 0 && r >= 2) break;
            }
            if (src < 0)
            {
                Stats = "no source cell " + sourceCell;
                return;
            }
            SourceCell = new Vector2(src % W + 0.5f, src / W + 0.5f);

            float[] dist = new float[W * H];
            for (int i = 0; i < W * H; i++) dist[i] = float.MaxValue;
            var heap = new MinHeap();
            dist[src] = 0f;
            heap.Push(0f, src);
            int reachable = 0;
            float maxDist = 0f;
            int[] dxs = { 1, -1, 0, 0, 1, 1, -1, -1 };
            int[] dys = { 0, 0, 1, -1, 1, -1, 1, -1 };
            while (heap.Count > 0)
            {
                float d;
                int i = heap.Pop(out d);
                if (d > dist[i] + 1e-5f) continue;
                reachable++;
                if (d > maxDist) maxDist = d;
                int x = i % W, y = i / W;
                for (int k = 0; k < 8; k++)
                {
                    int nx = x + dxs[k], ny = y + dys[k];
                    if (nx < 0 || ny < 0 || nx >= W || ny >= H) continue;
                    int ni = ny * W + nx;
                    if (block[ni]) continue;
                    bool isLand = land[ni];
                    if (!isLand && seaDepth[ni] < 0) continue;
                    float step = isLand ? cost[ni] : 1.9f;
                    if (k >= 4) step *= 1.4142f;
                    float nd = d + step;
                    if (nd < dist[ni])
                    {
                        dist[ni] = nd;
                        heap.Push(nd, ni);
                    }
                }
            }
            if (reachable == 0 || maxDist <= 0f)
            {
                Stats = "unreachable source " + SourceCell;
                return;
            }

            tex = new Texture2D(W, H, TextureFormat.RGBA32, false, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            var px = new Color32[W * H];
            int landReach = 0, seaReach = 0;
            for (int i = 0; i < W * H; i++)
            {
                if (dist[i] >= float.MaxValue * 0.5f) { px[i] = new Color32(0, 0, 0, 0); continue; }
                bool isLand = land[i];
                float arr = Mathf.Clamp01(dist[i] / maxDist);
                px[i] = new Color32((byte)(arr * 255f), isLand ? (byte)0 : (byte)255, cls[i], 255);
                if (isLand) landReach++; else seaReach++;
            }
            tex.SetPixels32(px);
            tex.Apply(false, false);

            Shader sh = Resources.Load<Shader>("Shaders/R72Flood");
            if (sh == null) { Stats = "flood shader missing"; return; }
            mat = new Material(sh);
            mat.SetTexture("_MainTex", tex);
            mat.SetVector("_Grid", new Vector4(W, H, 0, 0));
            mat.SetFloat("_Progress", 0f);
            mat.SetFloat("_Recede", 0f);
            mat.SetFloat("_Opacity", 1f);

            go = new GameObject("R72_Flood");
            var mf = go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.sortingLayerName = "Ground";
            mr.sortingOrder = 31000;
            var mesh = new Mesh();
            mesh.name = "R72FloodQuad";
            Vector3 p00 = world.CellToWorld(0, 0), p10 = world.CellToWorld(W, 0), p01 = world.CellToWorld(0, H), p11 = world.CellToWorld(W, H);
            mesh.vertices = new[] { p00, p10, p01, p11 };
            mesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
            mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            mesh.RecalculateBounds();
            mf.sharedMesh = mesh;
            mr.enabled = true;
            Valid = true;
            Stats = "grid=" + W + "x" + H + " land=" + landN + " reach=" + reachable + " landReach=" + landReach + " seaReach=" + seaReach
                + " maxDist=" + maxDist.ToString("0.0") + " source=" + SourceCell.x.ToString("0.0") + "," + SourceCell.y.ToString("0.0") + " island=" + islandNote;
        }

        static bool[] SampleIsland(R7BattleWorld world, int W, int H, out string note)
        {
            bool[] land = new bool[W * H];
            SpriteRenderer sr = DayLighting.IslandSr;
            if (sr == null)
            {
                GameObject g = GameObject.Find("island_draw_1");
                if (g != null) sr = g.GetComponent<SpriteRenderer>();
            }
            note = "none";
            if (sr == null || sr.sprite == null) return land;
            Sprite sp = sr.sprite;
            Texture2D src = sp.texture;
            if (src == null) return land;
            Texture2D readable = null;
            try
            {
                int tw = src.width, th = src.height;
                RenderTexture rt = RenderTexture.GetTemporary(tw, th, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
                Graphics.Blit(src, rt);
                RenderTexture prev = RenderTexture.active;
                RenderTexture.active = rt;
                readable = new Texture2D(tw, th, TextureFormat.RGBA32, false, true);
                readable.ReadPixels(new Rect(0, 0, tw, th), 0, 0, false);
                readable.Apply(false, false);
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rt);
                Bounds sb = sr.bounds;
                Rect tr = sp.textureRect;
                float uoff = tr.x / tw, voff = tr.y / th, us = tr.width / tw, vs = tr.height / th;
                int ok = 0;
                Vector3 pos = sr.transform.position;
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                    {
                        Vector3 w = world.CellToWorld(x + 0.5f, y + 0.5f);
                        float u = (w.x - (pos.x + sb.min.x - sr.transform.position.x)) / Mathf.Max(0.001f, sb.size.x);
                        float v = (w.y - (pos.y + sb.min.y - sr.transform.position.y)) / Mathf.Max(0.001f, sb.size.y);
                        if (u < 0f || u > 1f || v < 0f || v > 1f) continue;
                        int tx = Mathf.Clamp((int)((uoff + u * us) * tw), 0, tw - 1);
                        int ty = Mathf.Clamp((int)((voff + v * vs) * th), 0, th - 1);
                        if (readable.GetPixel(tx, ty).a > 0.25f) { land[y * W + x] = true; ok++; }
                    }
                note = "islandTex alpha=" + ok + " rect=" + sb.size.x.ToString("0.0") + "x" + sb.size.y.ToString("0.0");
            }
            catch (Exception e)
            {
                note = "islandErr " + e.Message;
            }
            finally
            {
                if (readable != null) UnityEngine.Object.Destroy(readable);
            }
            return land;
        }

        static bool[] FallbackIsland(int W, int H, D10.Snapshot snap, int fx, int fy, int fw, int fh)
        {
            bool[] land = new bool[W * H];
            float minX = fx, minY = fy, maxX = fx + fw, maxY = fy + fh;
            foreach (D10.SnapshotBuilding b in snap.buildings)
            {
                minX = Mathf.Min(minX, b.x); minY = Mathf.Min(minY, b.y);
                maxX = Mathf.Max(maxX, b.x + b.w); maxY = Mathf.Max(maxY, b.y + b.h);
            }
            float cx = (minX + maxX) * 0.5f, cy = (minY + maxY) * 0.5f;
            float rx = (maxX - minX) * 0.5f + 14f, ry = (maxY - minY) * 0.5f + 14f;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float dx = (x + 0.5f - cx) / rx, dy = (y + 0.5f - cy) / ry;
                    if (dx * dx + dy * dy <= 1f) land[y * W + x] = true;
                }
            return land;
        }

        public void SetProgress(float p)
        {
            if (mat != null) mat.SetFloat("_Progress", p);
        }

        public void SetRecede(float r)
        {
            if (mat != null) mat.SetFloat("_Recede", r);
        }

        public void SetVisible(bool v)
        {
            if (go != null) go.SetActive(v);
        }

        public void Dispose()
        {
            if (go != null) UnityEngine.Object.Destroy(go);
            if (mat != null) UnityEngine.Object.Destroy(mat);
            if (tex != null) UnityEngine.Object.Destroy(tex);
            go = null; mat = null; tex = null; Valid = false;
        }

        class MinHeap
        {
            readonly List<float> d = new List<float>();
            readonly List<int> n = new List<int>();
            public int Count => d.Count;
            public void Push(float dist, int node)
            {
                d.Add(dist); n.Add(node);
                int i = d.Count - 1;
                while (i > 0)
                {
                    int p = (i - 1) >> 1;
                    if (d[p] <= d[i]) break;
                    Swap(i, p); i = p;
                }
            }
            public int Pop(out float dist)
            {
                dist = d[0];
                int res = n[0];
                int last = d.Count - 1;
                d[0] = d[last]; n[0] = n[last];
                d.RemoveAt(last); n.RemoveAt(last);
                int i = 0;
                while (true)
                {
                    int l = i * 2 + 1, r = l + 1, m = i;
                    if (l < d.Count && d[l] < d[m]) m = l;
                    if (r < d.Count && d[r] < d[m]) m = r;
                    if (m == i) break;
                    Swap(i, m); i = m;
                }
                return res;
            }
            void Swap(int a, int b)
            {
                float td = d[a]; d[a] = d[b]; d[b] = td;
                int tn = n[a]; n[a] = n[b]; n[b] = tn;
            }
        }
    }
}
