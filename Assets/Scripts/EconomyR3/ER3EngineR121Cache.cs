using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace EconomyR3
{
    // R12.1.1: cached road BFS + per-residence route allocation shared by preview clones.
    // Keys include road_version and the start-cell signature, so road cuts/reconnects and
    // moved shops/facilities miss automatically; the legacy uncached path stays available.
    public class ER3BfsCache
    {
        struct Key : IEquatable<Key>
        {
            public int version, limit, adjHash, adjCount;
            public bool Equals(Key o) => version == o.version && limit == o.limit && adjHash == o.adjHash && adjCount == o.adjCount;
            public override bool Equals(object o) => o is Key k && Equals(k);
            public override int GetHashCode()
            {
                unchecked { int h = version; h = h * 397 ^ limit; h = h * 397 ^ adjHash; h = h * 397 ^ adjCount; return h; }
            }
        }

        readonly Dictionary<Key, int[]> map = new Dictionary<Key, int[]>();
        public int hits, misses;
        public const int MaxEntries = 900;

        public bool TryGet(int version, int limit, int adjHash, int adjCount, out int[] dist)
        {
            var k = new Key { version = version, limit = limit, adjHash = adjHash, adjCount = adjCount };
            if (map.TryGetValue(k, out dist)) { hits++; return true; }
            misses++;
            return false;
        }

        public void Put(int version, int limit, int adjHash, int adjCount, int[] dist)
        {
            if (map.Count >= MaxEntries) map.Clear();
            map[new Key { version = version, limit = limit, adjHash = adjHash, adjCount = adjCount }] = dist;
        }

        public void Clear() { map.Clear(); }
    }

    public class ER3RouteCache
    {
        public class Entry
        {
            public List<int[]> list;
            public double[] weights;
            public double norm;
        }

        struct Key : IEquatable<Key>
        {
            public int version, shopSig, radjHash, radjCount, rootFlag;
            public long rangeBits, hlBits;
            public bool Equals(Key o) => version == o.version && shopSig == o.shopSig && radjHash == o.radjHash
                && radjCount == o.radjCount && rangeBits == o.rangeBits && hlBits == o.hlBits && rootFlag == o.rootFlag;
            public override bool Equals(object o) => o is Key k && Equals(k);
            public override int GetHashCode()
            {
                unchecked
                {
                    int h = version;
                    h = h * 397 ^ shopSig; h = h * 397 ^ radjHash; h = h * 397 ^ radjCount;
                    h = h * 397 ^ (int)rangeBits; h = h * 397 ^ (int)hlBits; h = h * 397 ^ rootFlag;
                    return h;
                }
            }
        }

        readonly Dictionary<Key, Entry> map = new Dictionary<Key, Entry>();
        public int hits, misses;
        public const int MaxEntries = 6000;

        public bool TryGet(int version, int shopSig, int radjHash, int radjCount, double range, double hl, int rootFlag, out Entry e)
        {
            var k = new Key
            {
                version = version, shopSig = shopSig, radjHash = radjHash, radjCount = radjCount,
                rangeBits = BitConverter.DoubleToInt64Bits(range), hlBits = BitConverter.DoubleToInt64Bits(hl), rootFlag = rootFlag,
            };
            if (map.TryGetValue(k, out e)) { hits++; return true; }
            misses++;
            return false;
        }

        public void Put(int version, int shopSig, int radjHash, int radjCount, double range, double hl, int rootFlag, Entry e)
        {
            if (map.Count >= MaxEntries) map.Clear();
            map[new Key
            {
                version = version, shopSig = shopSig, radjHash = radjHash, radjCount = radjCount,
                rangeBits = BitConverter.DoubleToInt64Bits(range), hlBits = BitConverter.DoubleToInt64Bits(hl), rootFlag = rootFlag,
            }] = e;
        }

        public void Clear() { map.Clear(); }
    }

    public partial class ER3Engine
    {
        // Legacy cache toggle for A/B tests and the reference path.
        public static bool PreviewCacheEnabled = true;

        // Split preview timing (ms), filled only when PreviewTimingEnabled is true.
        public static bool PreviewTimingEnabled = false;
        public static double PtCloneMs, PtMutateMs, PtRoadsMs, PtCombosMs, PtBuffsMs, PtPublicMs, PtRewardsMs, PtRoutesMs, PtFillMs, PtTotalMs;
        public static int PtSamples;
        public static bool PtPhasesOn = false;
        public static int BfsHits, BfsMisses, RouteHits, RouteMisses;

        public static void ResetPreviewTiming()
        {
            PtCloneMs = PtMutateMs = PtRoadsMs = PtCombosMs = PtBuffsMs = PtPublicMs = PtRewardsMs = PtRoutesMs = PtFillMs = PtTotalMs = 0;
            PtSamples = 0;
        }

        public static void ResetCacheCounters()
        {
            BfsHits = BfsMisses = RouteHits = RouteMisses = 0;
        }

        static long PtNow() { return Stopwatch.GetTimestamp(); }
        static double PtMs(long a, long b) { return (b - a) * 1000.0 / Stopwatch.Frequency; }

        public int road_version = 0;
        public ER3BfsCache planBfsCache;
        public ER3RouteCache planRouteCache;

        public void BumpRoadVersion()
        {
            road_version++;
            if (planBfsCache != null) planBfsCache.Clear();
            if (planRouteCache != null) planRouteCache.Clear();
        }

        public static int AdjSignature(List<int> adj)
        {
            if (adj == null || adj.Count == 0) return 17;
            var s = new List<int>(adj);
            s.Sort();
            unchecked
            {
                uint h = 2166136261u;
                for (int i = 0; i < s.Count; i++)
                {
                    h ^= (uint)s[i];
                    h *= 16777619u;
                }
                return (int)h;
            }
        }

        // Cached road distance map; falls back to the legacy BFS when caching is off.
        int[] RoadBfsFromAdj(List<int> adj, int limit)
        {
            if (adj == null || adj.Count == 0) return RoadBfsFromAdjLegacy(adj, limit);
            if (!PreviewCacheEnabled || planBfsCache == null || inRoot == null)
                return RoadBfsFromAdjLegacy(adj, limit);
            int sig = AdjSignature(adj);
            if (planBfsCache.TryGet(road_version, limit, sig, adj.Count, out var hit))
            {
                BfsHits++;
                return hit;
            }
            BfsMisses++;
            var dist = RoadBfsFromAdjLegacy(adj, limit);
            planBfsCache.Put(road_version, limit, sig, adj.Count, dist);
            return dist;
        }

        public Dictionary<string, object> PreviewPlaceLegacy(string bid, int x, int y, int rot = 0, bool isTrue = false)
        {
            bool old = PreviewCacheEnabled;
            PreviewCacheEnabled = false;
            try { return PreviewPlace(bid, x, y, rot, isTrue); } finally { PreviewCacheEnabled = old; }
        }

        public Dictionary<string, object> PreviewMoveLegacy(int uid, int x, int y, int rot = -1)
        {
            bool old = PreviewCacheEnabled;
            PreviewCacheEnabled = false;
            try { return PreviewMove(uid, x, y, rot); } finally { PreviewCacheEnabled = old; }
        }

        // Cached route computation for R12: unchanged residences reuse cached allocations;
        // shop distance maps come from the shared BFS cache.
        void ComputeRoutesR12Cached()
        {
            var newRoutes = new Dictionary<int, List<int[]>>();
            route_weights = new Dictionary<int, double[]>();
            route_norm = new Dictionary<int, double>();
            var shops = new List<ER3Building>();
            foreach (var b in active_shop)
                if (b.accessible && adj_road.TryGetValue(b.uid, out var ar) && ar != null && ar.Count > 0) shops.Add(b);
            if (shops.Count == 0) { routes = newRoutes; return; }
            double R = r12.m2_range;
            int rootFlag = rules.require_fountain_root ? 1 : 0;
            var shopMaps = new List<(int uid, double sdist, int[] dist)>();
            unchecked
            {
                uint sig = 2166136261u;
                foreach (var s in shops)
                {
                    double sdist = R + (s.b.dist - s.d.dist);
                    int limit = (int)Math.Ceiling(sdist) + 1;
                    int[] dist = RoadBfsFromAdj(adj_road[s.uid], limit);
                    shopMaps.Add((s.uid, sdist, dist));
                    sig ^= (uint)s.uid; sig *= 16777619u;
                    sig ^= (uint)AdjSignature(adj_road[s.uid]); sig *= 16777619u;
                    sig ^= (uint)BitConverter.DoubleToInt64Bits(sdist); sig *= 16777619u;
                }
                int shopSig = (int)sig;
                foreach (var r in active_res)
                {
                    if (!r.accessible) continue;
                    if (!adj_road.TryGetValue(r.uid, out var radj) || radj == null || radj.Count == 0) continue;
                    int radjHash = AdjSignature(radj);
                    if (planRouteCache != null && planRouteCache.TryGet(road_version, shopSig, radjHash, radj.Count, R, r12.m2_halflife, rootFlag, out var ent))
                    {
                        RouteHits++;
                        newRoutes[r.uid] = ent.list;
                        route_weights[r.uid] = ent.weights;
                        route_norm[r.uid] = ent.norm;
                        continue;
                    }
                    RouteMisses++;
                    var lst = new List<int[]>();
                    foreach (var sm in shopMaps)
                    {
                        int best = -1;
                        foreach (int i in radj)
                        {
                            int v = sm.dist[i];
                            if (v < INF && v + 1 <= sm.sdist + EPS && (best < 0 || v < best)) best = v;
                        }
                        if (best >= 0) lst.Add(new[] { best + 1, sm.uid });
                    }
                    lst.Sort((a, c) => a[0] != c[0] ? a[0].CompareTo(c[0]) : a[1].CompareTo(c[1]));
                    if (lst.Count > 0)
                    {
                        var wts = new double[lst.Count];
                        double tw = 0.0;
                        for (int k = 0; k < lst.Count; k++) { wts[k] = r12.Decay(lst[k][0]); tw += wts[k]; }
                        double norm = Math.Max(1.0, tw);
                        newRoutes[r.uid] = lst;
                        route_weights[r.uid] = wts;
                        route_norm[r.uid] = norm;
                        var e2 = new ER3RouteCache.Entry { list = lst, weights = wts, norm = norm };
                        if (planRouteCache != null)
                            planRouteCache.Put(road_version, shopSig, radjHash, radj.Count, R, r12.m2_halflife, rootFlag, e2);
                    }
                }
            }
            routes = newRoutes;
        }
    }
}
