using System;
using System.Collections.Generic;

namespace Day10
{
    public class HouseLayout
    {
        public int buildingIndex;
        public SnapshotBuilding b;
        public int[] entranceCell;   // [x,y] or null
        public int entranceFlat = -1;
        public string entranceSource;
        public string blockedReason; // null when reachable
        public List<int> adjacentRoads = new List<int>();
        public bool tempPathFixed;
        public double routeDistance;
    }

    public class LayoutInfo
    {
        public Snapshot snap;
        public int W, H;
        public int[] dirX = { 1, 0, -1, 0 };
        public int[] dirY = { 0, 1, 0, -1 };
        public string[] dirName = { "+x", "+y", "-x", "-y" };

        public bool[] isRoad;
        public bool[] isTempRoad;
        public bool[] isFountain;
        public bool[] isBuildingBlocked; // any non-road building footprint
        public int[] buildingAt;
        public bool[] plazaGround;
        public bool[] plazaWalk;
        public bool[] inPlazaMask;
        public bool[] isRimSlot;
        public HashSet<int> tempPathFixedHouses = new HashSet<int>();
        public List<int> rimSlots = new List<int>();
        public List<int> waitCells = new List<int>();
        public bool[] isEntrance;
        public bool[] inRoot;
        public int[] roadDist;
        public List<int> isolatedRoadCells = new List<int>();
        public List<int> tempPathCells = new List<int>();
        public List<HouseLayout> houses = new List<HouseLayout>();
        public List<string> warnings = new List<string>();
        public List<int> fountainCells = new List<int>();
        public int cx, cy; // fountain center in cell units
        public string plazaSource;

        public int Flat(int x, int y) { return y * W + x; }
        public int X(int flat) { return flat % W; }
        public int Y(int flat) { return flat / W; }
        public bool In(int x, int y) { return x >= 0 && y >= 0 && x < W && y < H; }
        public bool InFlat(int flat) { return flat >= 0 && flat < W * H; }
        public bool RoadOrTemp(int flat) { return isRoad[flat] || isTempRoad[flat]; }

        public static LayoutInfo Build(Snapshot snap, Day10Config cfg)
        {
            var L = new LayoutInfo();
            L.snap = snap;
            L.W = snap.width;
            L.H = snap.height;
            int n = L.W * L.H;
            L.isRoad = new bool[n];
            L.isTempRoad = new bool[n];
            L.isFountain = new bool[n];
            L.isBuildingBlocked = new bool[n];
            L.buildingAt = new int[n];
            for (int i = 0; i < n; i++) L.buildingAt[i] = -1;
            L.plazaGround = new bool[n];
            L.plazaWalk = new bool[n];
            L.inPlazaMask = new bool[n];
            L.isRimSlot = new bool[n];
            L.isEntrance = new bool[n];
            L.inRoot = new bool[n];
            L.roadDist = new int[n];
            for (int i = 0; i < n; i++) L.roadDist[i] = -1;

            // fountain
            for (int y = snap.fy; y < snap.fy + snap.fh; y++)
                for (int x = snap.fx; x < snap.fx + snap.fw; x++)
                    if (L.In(x, y))
                    {
                        int f = L.Flat(x, y);
                        L.isFountain[f] = true;
                        L.fountainCells.Add(f);
                    }
            L.cx = snap.fx + snap.fw / 2;
            L.cy = snap.fy + snap.fh / 2;

            // buildings
            for (int i = 0; i < snap.buildings.Count; i++)
            {
                var b = snap.buildings[i];
                if (b.kind == BuildingKind.Road)
                {
                    for (int yy = b.y; yy < b.y + b.h; yy++)
                        for (int xx = b.x; xx < b.x + b.w; xx++)
                        {
                            if (!L.In(xx, yy)) { L.warnings.Add("road out of bounds: " + b.id); continue; }
                            int f = L.Flat(xx, yy);
                            L.isRoad[f] = true;
                            L.buildingAt[f] = i;
                        }
                    continue;
                }
                for (int yy = b.y; yy < b.y + b.h; yy++)
                    for (int xx = b.x; xx < b.x + b.w; xx++)
                    {
                        if (!L.In(xx, yy)) { L.warnings.Add("building out of bounds: " + b.id); continue; }
                        int f = L.Flat(xx, yy);
                        if (L.isFountain[f]) L.warnings.Add("building overlaps fountain: " + b.id + " at " + xx + "," + yy);
                        if (L.buildingAt[f] >= 0 && L.buildingAt[f] != i) L.warnings.Add("building overlap: " + b.id + " vs " + snap.buildings[L.buildingAt[f]].id);
                        L.isBuildingBlocked[f] = true;
                        L.buildingAt[f] = i;
                    }
            }

            L.ComputePlaza(cfg);
            L.ComputeRoadsAndEntrances(cfg);
            L.ResolveHouses(cfg);
            if (cfg.tempPathEnabled)
            {
                L.TryTempPaths(cfg);
                if (L.tempPathCells.Count > 0)
                {
                    L.ComputePlaza(cfg);
                    L.ComputeRoadsAndEntrances(cfg);
                    L.ResolveHouses(cfg);
                    foreach (var h in L.houses) if (L.tempPathFixedHouses.Contains(h.buildingIndex)) h.tempPathFixed = h.blockedReason == null;
                }
            }
            L.ComputeHouseRouteDistances();
            return L;
        }

        void ComputePlaza(Day10Config cfg)
        {
            int n = W * H;
            for (int i = 0; i < n; i++) { plazaGround[i] = false; plazaWalk[i] = false; inPlazaMask[i] = false; isRimSlot[i] = false; }
            rimSlots.Clear();
            waitCells.Clear();
            plazaSource = snap.plazaSource;

            bool[] inPlaza = inPlazaMask;
            for (int i = 0; i < n; i++) inPlaza[i] = false;
            if (snap.plazaCellsFlat != null && snap.plazaCellsFlat.Count > 0)
            {
                foreach (int f in snap.plazaCellsFlat) if (InFlat(f)) inPlaza[f] = true;
                plazaSource = string.IsNullOrEmpty(snap.plazaSource) ? "explicit" : snap.plazaSource;
            }
            else
            {
                // R55 fallback: grid-space circle radius 9.4 cells around fountain center (matches r55_plaza_20 ellipse).
                double r = 9.4;
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                    {
                        double dx = (x + 0.5) - cx, dy = (y + 0.5) - cy;
                        if (dx * dx + dy * dy <= r * r) inPlaza[Flat(x, y)] = true;
                    }
                plazaSource = "fallback_r55_ellipse";
            }

            // rim ring around fountain footprint (4-neighbour), deterministic clockwise order
            var rimList = new List<int>();
            for (int x = snap.fx; x < snap.fx + snap.fw; x++) AddRimCandidate(rimList, x, snap.fy - 1);
            for (int y = snap.fy; y < snap.fy + snap.fh; y++) AddRimCandidate(rimList, snap.fx + snap.fw, y);
            for (int x = snap.fx + snap.fw - 1; x >= snap.fx; x--) AddRimCandidate(rimList, x, snap.fy + snap.fh);
            for (int y = snap.fy + snap.fh - 1; y >= snap.fy; y--) AddRimCandidate(rimList, snap.fx - 1, y);
            foreach (int f in rimList)
            {
                if (!isRimSlot[f]) { isRimSlot[f] = true; rimSlots.Add(f); }
            }

            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int f = Flat(x, y);
                    if (isFountain[f] || isBuildingBlocked[f]) continue;
                    if (snap.TerrainAt(x, y) != 0) continue;
                    if (inPlaza[f]) plazaGround[f] = true;
                }
            for (int i = 0; i < n; i++)
            {
                if (isFountain[i] || isBuildingBlocked[i]) continue;
                if (snap.TerrainAt(X(i), Y(i)) != 0) continue;
                plazaWalk[i] = plazaGround[i] || isRimSlot[i] || (RoadOrTemp(i) && inPlazaMask[i]);
            }

            // waiting cells: free plaza cells at Chebyshev ring 2-3 from fountain footprint, deterministic order
            var waits = new List<int>();
            for (int y = snap.fy - 3; y < snap.fy + snap.fh + 3; y++)
                for (int x = snap.fx - 3; x < snap.fx + snap.fw + 3; x++)
                {
                    if (!In(x, y)) continue;
                    int f = Flat(x, y);
                    if (!plazaGround[f] || isRimSlot[f] || isRoad[f] || isFountain[f] || isBuildingBlocked[f]) continue;
                    int dist = RingDistanceToFountain(x, y);
                    if (dist == 2 || dist == 3) waits.Add(f);
                }
            // sort by ring distance then angle around center then flat index
            waits.Sort((a, b) =>
            {
                int da = RingDistanceToFountain(X(a), Y(a)), db = RingDistanceToFountain(X(b), Y(b));
                if (da != db) return da.CompareTo(db);
                double aa = Math.Atan2(Y(a) + 0.5 - cy, X(a) + 0.5 - cx);
                double ab = Math.Atan2(Y(b) + 0.5 - cy, X(b) + 0.5 - cx);
                int ca = aa.CompareTo(ab);
                if (ca != 0) return ca;
                return a.CompareTo(b);
            });
            waitCells.AddRange(waits);
        }

        void AddRimCandidate(List<int> list, int x, int y)
        {
            if (!In(x, y)) return;
            int f = Flat(x, y);
            if (isFountain[f] || isBuildingBlocked[f]) return;
            if (snap.TerrainAt(x, y) != 0) return;
            list.Add(f);
        }

        public int RingDistanceToFountain(int x, int y)
        {
            int dx = 0, dy = 0;
            if (x < snap.fx) dx = snap.fx - x;
            else if (x >= snap.fx + snap.fw) dx = x - (snap.fx + snap.fw - 1);
            if (y < snap.fy) dy = snap.fy - y;
            else if (y >= snap.fy + snap.fh) dy = y - (snap.fy + snap.fh - 1);
            return Math.Max(dx, dy);
        }

        void ComputeRoadsAndEntrances(Day10Config cfg)
        {
            int n = W * H;
            for (int i = 0; i < n; i++) { isEntrance[i] = false; inRoot[i] = false; roadDist[i] = -1; }
            var q = new Queue<int>();
            // entrances: road cells inside plaza walk, or adjacent to a plaza walk cell
            for (int i = 0; i < n; i++)
            {
                if (!RoadOrTemp(i)) continue;
                bool ent = plazaWalk[i];
                if (!ent)
                {
                    int x = X(i), y = Y(i);
                    for (int d = 0; d < 4 && !ent; d++)
                    {
                        int nx = x + dirX[d], ny = y + dirY[d];
                        if (In(nx, ny) && plazaWalk[Flat(nx, ny)]) ent = true;
                    }
                }
                if (ent)
                {
                    isEntrance[i] = true;
                    inRoot[i] = true;
                    roadDist[i] = 0;
                    q.Enqueue(i);
                }
            }
            while (q.Count > 0)
            {
                int i = q.Dequeue();
                int x = X(i), y = Y(i), nd = roadDist[i] + 1;
                for (int d = 0; d < 4; d++)
                {
                    int nx = x + dirX[d], ny = y + dirY[d];
                    if (!In(nx, ny)) continue;
                    int j = Flat(nx, ny);
                    if (!RoadOrTemp(j) || roadDist[j] >= 0) continue;
                    roadDist[j] = nd;
                    inRoot[j] = true;
                    q.Enqueue(j);
                }
            }
            isolatedRoadCells.Clear();
            for (int i = 0; i < n; i++) if (RoadOrTemp(i) && !inRoot[i]) isolatedRoadCells.Add(i);
        }

        public List<int> AdjacentRoadCells(SnapshotBuilding b)
        {
            var list = new List<int>();
            var seen = new HashSet<int>();
            for (int x = b.x; x < b.x + b.w; x++)
            {
                AddAdj(list, seen, x, b.y - 1, 3); // south edge (front)
                AddAdj(list, seen, x, b.y + b.h, 1); // north
            }
            for (int y = b.y; y < b.y + b.h; y++)
            {
                AddAdj(list, seen, b.x - 1, y, 2); // west edge (front)
                AddAdj(list, seen, b.x + b.w, y, 0); // east
            }
            return list;
        }

        void AddAdj(List<int> list, HashSet<int> seen, int x, int y, int side)
        {
            if (!In(x, y)) return;
            int f = Flat(x, y);
            if (!RoadOrTemp(f) || seen.Contains(f)) return;
            seen.Add(f);
            list.Add(f);
        }

        int SideRank(int cell, SnapshotBuilding b)
        {
            int x = X(cell), y = Y(cell);
            if (y == b.y - 1) return 0; // south/front
            if (x == b.x - 1) return 1; // west/front
            if (y == b.y + b.h) return 2;
            return 3;
        }

        double CellToFootprintCenterDist(int cell, SnapshotBuilding b)
        {
            double bx = b.x + b.w * 0.5, by = b.y + b.h * 0.5;
            double dx = (X(cell) + 0.5) - bx, dy = (Y(cell) + 0.5) - by;
            return dx * dx + dy * dy;
        }

        void ResolveHouses(Day10Config cfg)
        {
            houses.Clear();
            for (int i = 0; i < snap.buildings.Count; i++)
            {
                var b = snap.buildings[i];
                if (b.kind != BuildingKind.Residence) continue;
                var h = new HouseLayout { buildingIndex = i, b = b };
                h.adjacentRoads = AdjacentRoadCells(b);
                var connected = new List<int>();
                foreach (int f in h.adjacentRoads) if (inRoot[f]) connected.Add(f);
                // explicit entrance cell
                if (b.entranceCell != null)
                {
                    int ex = b.entranceCell[0], ey = b.entranceCell[1];
                    if (In(ex, ey))
                    {
                        int ef = Flat(ex, ey);
                        if (RoadOrTemp(ef) && h.adjacentRoads.Contains(ef) && inRoot[ef])
                        {
                            h.entranceFlat = ef;
                            h.entranceCell = new[] { ex, ey };
                            h.entranceSource = string.IsNullOrEmpty(b.entranceSource) ? "explicit" : b.entranceSource;
                        }
                    }
                }
                if (h.entranceFlat < 0 && connected.Count > 0)
                {
                    connected.Sort((a, c) =>
                    {
                        int ra = SideRank(a, b), rc = SideRank(c, b);
                        if (ra != rc) return ra.CompareTo(rc);
                        double da = CellToFootprintCenterDist(a, b), dc = CellToFootprintCenterDist(c, b);
                        if (Math.Abs(da - dc) > 1e-9) return da.CompareTo(dc);
                        return a.CompareTo(c);
                    });
                    h.entranceFlat = connected[0];
                    h.entranceCell = new[] { X(h.entranceFlat), Y(h.entranceFlat) };
                    h.entranceSource = "derived_front";
                }
                if (h.entranceFlat >= 0)
                {
                    if (rimSlots.Count == 0) h.blockedReason = "no_reachable_rim";
                    else h.blockedReason = null;
                }
                else if (h.adjacentRoads.Count > 0)
                {
                    h.blockedReason = "road_not_connected_to_fountain";
                }
                else
                {
                    h.blockedReason = "no_adjacent_road";
                }
                if (h.blockedReason != null) { h.entranceCell = null; h.entranceFlat = -1; }
                houses.Add(h);
            }
        }

        void TryTempPaths(Day10Config cfg)
        {
            tempPathCells.Clear();
            var blockedHouses = new List<HouseLayout>();
            foreach (var h in houses) if (h.blockedReason != null && h.blockedReason != "no_reachable_rim") blockedHouses.Add(h);
            if (blockedHouses.Count == 0 || rimSlots.Count == 0) return;
            int n = W * H;
            // allowed cells: existing roads or free land (not building, not fountain, not keep-out, not plaza interior)
            bool[] allowed = new bool[n];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int f = Flat(x, y);
                    if (RoadOrTemp(f)) { allowed[f] = true; continue; }
                    if (isFountain[f] || isBuildingBlocked[f]) continue;
                    if (snap.TerrainAt(x, y) != 0) continue;
                    if (inPlazaMask[f]) continue;
                    if (snap.keepOutCellsFlat != null && snap.keepOutCellsFlat.Contains(f)) continue;
                    allowed[f] = true;
                }
            var rootTargets = new HashSet<int>();
            for (int i = 0; i < n; i++) if (RoadOrTemp(i) && inRoot[i]) rootTargets.Add(i);
            for (int i = 0; i < n; i++) if (plazaWalk[i]) rootTargets.Add(i);

            foreach (var h in blockedHouses)
            {
                var sources = new List<int>();
                var b = h.b;
                // door-front cells + any adjacent existing road cells
                foreach (int f in h.adjacentRoads) if (allowed[f]) sources.Add(f);
                for (int x = b.x; x < b.x + b.w; x++)
                {
                    AddIfAllowed(sources, allowed, x, b.y - 1);
                    AddIfAllowed(sources, allowed, x, b.y + b.h);
                }
                for (int y = b.y; y < b.y + b.h; y++)
                {
                    AddIfAllowed(sources, allowed, b.x - 1, y);
                    AddIfAllowed(sources, allowed, b.x + b.w, y);
                }
                if (sources.Count == 0) continue;
                // BFS from sources to nearest root target; only new cells count cost
                int[] prev = new int[n];
                int[] dist = new int[n];
                for (int i = 0; i < n; i++) { prev[i] = -2; dist[i] = -1; }
                var q = new Queue<int>();
                foreach (int s in sources) if (dist[s] < 0) { dist[s] = 0; prev[s] = -1; q.Enqueue(s); }
                int found = -1;
                while (q.Count > 0)
                {
                    int cur = q.Dequeue();
                    if (rootTargets.Contains(cur)) { found = cur; break; }
                    int x = X(cur), y = Y(cur);
                    for (int d = 0; d < 4; d++)
                    {
                        int nx = x + dirX[d], ny = y + dirY[d];
                        if (!In(nx, ny)) continue;
                        int j = Flat(nx, ny);
                        if (dist[j] >= 0) continue;
                        bool terminal = rootTargets.Contains(j) && plazaWalk[j];
                        if (!allowed[j] && !terminal) continue;
                        dist[j] = dist[cur] + 1;
                        prev[j] = cur;
                        q.Enqueue(j);
                    }
                }
                if (found < 0) continue;
                int cur2 = found;
                bool anyNew = false;
                while (cur2 >= 0)
                {
                    if (!RoadOrTemp(cur2) && !plazaWalk[cur2])
                    {
                        isTempRoad[cur2] = true;
                        tempPathCells.Add(cur2);
                        anyNew = true;
                    }
                    cur2 = prev[cur2];
                }
                if (anyNew) { h.tempPathFixed = true; tempPathFixedHouses.Add(h.buildingIndex); }
            }
        }

        void AddIfAllowed(List<int> list, bool[] allowed, int x, int y)
        {
            if (!In(x, y)) return;
            int f = Flat(x, y);
            if (allowed[f] && !list.Contains(f)) list.Add(f);
        }

        void ComputeHouseRouteDistances()
        {
            foreach (var h in houses)
            {
                if (h.blockedReason != null || h.entranceFlat < 0) { h.routeDistance = 1e9; continue; }
                double best = double.MaxValue;
                foreach (int slot in rimSlots)
                {
                    double dx = X(slot) + 0.5 - (X(h.entranceFlat) + 0.5);
                    double dy = Y(slot) + 0.5 - (Y(h.entranceFlat) + 0.5);
                    double d = Math.Sqrt(dx * dx + dy * dy);
                    if (d < best) best = d;
                }
                h.routeDistance = roadDist[h.entranceFlat] + best;
            }
        }

        public List<int> RoadNextOptions(int cell)
        {
            var opts = new List<int>();
            if (roadDist[cell] <= 0) return opts;
            int x = X(cell), y = Y(cell);
            for (int d = 0; d < 4; d++)
            {
                int nx = x + dirX[d], ny = y + dirY[d];
                if (!In(nx, ny)) continue;
                int j = Flat(nx, ny);
                if (RoadOrTemp(j) && roadDist[j] == roadDist[cell] - 1) opts.Add(j);
            }
            return opts;
        }

        public List<int> AdjacentPlazaWalk(int cell)
        {
            var opts = new List<int>();
            int x = X(cell), y = Y(cell);
            for (int d = 0; d < 4; d++)
            {
                int nx = x + dirX[d], ny = y + dirY[d];
                if (!In(nx, ny)) continue;
                int j = Flat(nx, ny);
                if (plazaWalk[j]) opts.Add(j);
            }
            return opts;
        }

        /// <summary>BFS over plazaWalk cells. Returns path from start (inclusive) to target (inclusive), or null.</summary>
        public List<int> PlazaPath(int start, int target, HashSet<int> occupiedOrReserved = null, int tieSeed = 0)
        {
            if (start == target) return new List<int> { start };
            if (!plazaWalk[start] || !plazaWalk[target]) return null;
            int n = W * H;
            int[] prev = new int[n];
            int[] dist = new int[n];
            for (int i = 0; i < n; i++) { prev[i] = -2; dist[i] = -1; }
            var q = new Queue<int>();
            dist[start] = 0; prev[start] = -1; q.Enqueue(start);
            while (q.Count > 0)
            {
                int cur = q.Dequeue();
                if (cur == target) break;
                int x = X(cur), y = Y(cur);
                // collect neighbors sorted by direction order, rotated by tieSeed for determinism
                for (int d0 = 0; d0 < 4; d0++)
                {
                    int d = (d0 + tieSeed) & 3;
                    int nx = x + dirX[d], ny = y + dirY[d];
                    if (!In(nx, ny)) continue;
                    int j = Flat(nx, ny);
                    if (!plazaWalk[j] || dist[j] >= 0) continue;
                    if (j != target && occupiedOrReserved != null && occupiedOrReserved.Contains(j)) continue;
                    dist[j] = dist[cur] + 1;
                    prev[j] = cur;
                    q.Enqueue(j);
                }
            }
            if (dist[target] < 0) return null;
            var path = new List<int>();
            int c = target;
            while (c >= 0) { path.Add(c); c = prev[c]; }
            path.Reverse();
            return path;
        }

        /// <summary>Find nearest free cell among candidates via BFS from start; deterministic tie-break by seed.</summary>
        public List<int> PlazaPathToAny(int start, List<int> candidates, HashSet<int> blocked, int tieSeed)
        {
            if (!plazaWalk[start] || candidates == null || candidates.Count == 0) return null;
            int n = W * H;
            int[] prev = new int[n];
            int[] dist = new int[n];
            for (int i = 0; i < n; i++) { prev[i] = -2; dist[i] = -1; }
            var candSet = new HashSet<int>();
            foreach (int c in candidates) if (!blocked.Contains(c)) candSet.Add(c);
            if (candSet.Count == 0) return null;
            if (candSet.Contains(start)) return new List<int> { start };
            var q = new Queue<int>();
            dist[start] = 0; prev[start] = -1; q.Enqueue(start);
            while (q.Count > 0)
            {
                int cur = q.Dequeue();
                int x = X(cur), y = Y(cur);
                var layer = new List<int>();
                for (int d0 = 0; d0 < 4; d0++)
                {
                    int d = (d0 + tieSeed) & 3;
                    int nx = x + dirX[d], ny = y + dirY[d];
                    if (!In(nx, ny)) continue;
                    int j = Flat(nx, ny);
                    if (!plazaWalk[j] || dist[j] >= 0) continue;
                    if (!candSet.Contains(j) && blocked.Contains(j)) continue;
                    dist[j] = dist[cur] + 1;
                    prev[j] = cur;
                    q.Enqueue(j);
                }
            }
            int best = -1, bestDist = int.MaxValue;
            var opts = new List<int>();
            foreach (int c in candSet)
            {
                if (dist[c] < 0) continue;
                if (dist[c] < bestDist) { bestDist = dist[c]; opts.Clear(); opts.Add(c); }
                else if (dist[c] == bestDist) opts.Add(c);
            }
            if (opts.Count == 0) return null;
            opts.Sort((a, b) =>
            {
                int ha = ((a * 2654435761u) ^ (uint)tieSeed).GetHashCode();
                int hb = ((b * 2654435761u) ^ (uint)tieSeed).GetHashCode();
                return ha.CompareTo(hb);
            });
            best = opts[0];
            var path = new List<int>();
            int c2 = best;
            while (c2 >= 0) { path.Add(c2); c2 = prev[c2]; }
            path.Reverse();
            return path;
        }
    }
}
