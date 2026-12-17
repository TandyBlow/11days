using System;
using System.Collections.Generic;

namespace Day10
{
    public class DestroyBuilding
    {
        public int index;
        public SnapshotBuilding b;
        public BuildingKind kind;
        public bool attackable;
        public int maxAttackers = 1;
        public int[] slots = new int[0];
        public int[] dist;       // walk steps to nearest slot, -1 unreachable
        public int[] nearSlot;   // slot cell reached from this cell
        public int[] firstStep;  // next cell toward nearSlot
        public bool hasDist;
    }

    public class DestroyHouse
    {
        public int buildingIndex;
        public SnapshotBuilding b;
        public int entranceFlat = -1;
        public int[] entranceCell;
        public string entranceSource = "";
        public List<int> adjacentRoads = new List<int>();
        public string blockedReason;
        public double routeDistance = 1e9;
    }

    /// <summary>A.4 static road graph: road + plaza pavement, attack slots, building HP and shared-network checks.</summary>
    public class DestroyLayout
    {
        public Snapshot snap;
        public Day10Config cfg;
        public DestructionConfig d;
        public LayoutInfo baseL;
        public int W, H;
        public int[] dirX = { 1, 0, -1, 0 };
        public int[] dirY = { 0, 1, 0, -1 };
        public string[] dirName = { "+x", "+y", "-x", "-y" };

        public bool[] isRoad;
        public bool[] isFountain;
        public bool[] isBuildingBlocked;
        public bool[] plazaWalk;
        public bool[] plazaGround;
        public bool[] walkable;
        public int[] buildingAt;
        public int[] comp;          // walkable component id
        public int compCount;
        public List<DestroyBuilding> buildings = new List<DestroyBuilding>();
        public List<DestroyHouse> houses = new List<DestroyHouse>();
        public List<int> attackable = new List<int>();
        public int[] toTargetDist;
        public int sharedComp = -1;

        public List<string> invalidReasons = new List<string>();
        public List<string> warnings = new List<string>();
        public List<int> noRoadBuildings = new List<int>();

        public int Flat(int x, int y) { return y * W + x; }
        public int X(int flat) { return flat % W; }
        public int Y(int flat) { return flat / W; }
        public bool In(int x, int y) { return x >= 0 && y >= 0 && x < W && y < H; }
        public bool InFlat(int flat) { return flat >= 0 && flat < W * H; }

        public static DestroyLayout Build(Snapshot snap, Day10Config cfg)
        {
            var L = new DestroyLayout();
            L.snap = snap; L.cfg = cfg; L.d = cfg.destruction ?? new DestructionConfig();
            L.W = snap.width; L.H = snap.height;
            int n = L.W * L.H;
            L.baseL = LayoutInfo.Build(snap, cfg);
            L.isRoad = L.baseL.isRoad;
            L.isFountain = L.baseL.isFountain;
            L.isBuildingBlocked = L.baseL.isBuildingBlocked;
            L.buildingAt = L.baseL.buildingAt;
            L.plazaGround = L.baseL.plazaGround;
            L.plazaWalk = new bool[n];
            if (L.d.plazaWalkable)
            {
                for (int i = 0; i < n; i++) L.plazaWalk[i] = L.baseL.plazaWalk[i] && !L.baseL.isTempRoad[i];
            }
            L.walkable = new bool[n];
            for (int i = 0; i < n; i++)
                L.walkable[i] = !L.isFountain[i] && !L.isBuildingBlocked[i] && (L.isRoad[i] || L.plazaWalk[i]);
            L.ComputeComponents();
            L.BuildBuildings();
            L.BuildHouses();
            L.ComputeToTargetDist();
            L.ValidateStatic();
            return L;
        }

        void ComputeComponents()
        {
            int n = W * H;
            comp = new int[n];
            for (int i = 0; i < n; i++) comp[i] = -1;
            compCount = 0;
            var q = new Queue<int>();
            for (int i = 0; i < n; i++)
            {
                if (!walkable[i] || comp[i] >= 0) continue;
                int cid = compCount++;
                comp[i] = cid; q.Enqueue(i);
                while (q.Count > 0)
                {
                    int cur = q.Dequeue();
                    int x = X(cur), y = Y(cur);
                    for (int d = 0; d < 4; d++)
                    {
                        int nx = x + dirX[d], ny = y + dirY[d];
                        if (!In(nx, ny)) continue;
                        int j = Flat(nx, ny);
                        if (!walkable[j] || comp[j] >= 0) continue;
                        comp[j] = cid; q.Enqueue(j);
                    }
                }
            }
        }

        public double HpFor(SnapshotBuilding b, BuildingKind kind)
        {
            string[] keys = { b.baseId, b.defId, b.styleId };
            foreach (string k in keys)
            {
                if (string.IsNullOrEmpty(k)) continue;
                double v;
                if (d.hpByBaseId.TryGetValue(k, out v)) return Math.Max(1, v);
            }
            if (kind == BuildingKind.OceanHeart) return Math.Max(1, d.hpOceanHeart);
            if (kind == BuildingKind.Residence)
            {
                double cap = b.capacity > 0 ? b.capacity : DefCatalog.BasePop(b.baseId, b.defId);
                if (cap <= 12) return Math.Max(1, d.hpResidenceSmall);
                if (cap <= 24) return Math.Max(1, d.hpResidenceMedium);
                if (cap <= 36) return Math.Max(1, d.hpResidenceLarge);
                return Math.Max(1, d.hpResidenceHuge);
            }
            if (kind == BuildingKind.Shop)
            {
                double area = b.w * b.h;
                if (area >= 30) return Math.Max(1, d.hpShopLarge);
                if (area >= 20) return Math.Max(1, d.hpShopMedium);
                return Math.Max(1, d.hpShopSmall);
            }
            return 1;
        }

        public int MaxAttackersFor(BuildingKind kind)
        {
            if (kind == BuildingKind.OceanHeart) return d.maxAttackersHeart;
            if (kind == BuildingKind.Shop) return d.maxAttackersShop;
            return d.maxAttackersResidence;
        }

        void BuildBuildings()
        {
            for (int i = 0; i < snap.buildings.Count; i++)
            {
                var b = snap.buildings[i];
                var db = new DestroyBuilding { index = i, b = b, kind = b.kind };
                db.attackable = b.kind == BuildingKind.Residence || b.kind == BuildingKind.Shop || b.kind == BuildingKind.OceanHeart;
                if (db.attackable)
                {
                    db.slots = AdjacentRoadSlots(b);
                    db.maxAttackers = MaxAttackersFor(b.kind);
                }
                buildings.Add(db);
                if (db.attackable) attackable.Add(i);
            }
        }

        int[] AdjacentRoadSlots(SnapshotBuilding b)
        {
            var list = new List<int>();
            var seen = new HashSet<int>();
            // south front, west front, north, east
            for (int x = b.x; x < b.x + b.w; x++) AddSlot(list, seen, x, b.y - 1);
            for (int y = b.y; y < b.y + b.h; y++) AddSlot(list, seen, b.x - 1, y);
            for (int x = b.x; x < b.x + b.w; x++) AddSlot(list, seen, x, b.y + b.h);
            for (int y = b.y; y < b.y + b.h; y++) AddSlot(list, seen, b.x + b.w, y);
            return list.ToArray();
        }

        void AddSlot(List<int> list, HashSet<int> seen, int x, int y)
        {
            if (!In(x, y)) return;
            int f = Flat(x, y);
            if (!isRoad[f] || seen.Contains(f)) return;
            seen.Add(f);
            list.Add(f);
        }

        void BuildHouses()
        {
            for (int i = 0; i < snap.buildings.Count; i++)
            {
                var b = snap.buildings[i];
                if (b.kind != BuildingKind.Residence) continue;
                var h = new DestroyHouse { buildingIndex = i, b = b };
                // adjacent road cells (all sides, deterministic)
                var adj = new List<int>();
                var seen = new HashSet<int>();
                for (int x = b.x; x < b.x + b.w; x++) AddSlotAdj(adj, seen, x, b.y - 1);
                for (int y = b.y; y < b.y + b.h; y++) AddSlotAdj(adj, seen, b.x - 1, y);
                for (int x = b.x; x < b.x + b.w; x++) AddSlotAdj(adj, seen, x, b.y + b.h);
                for (int y = b.y; y < b.y + b.h; y++) AddSlotAdj(adj, seen, b.x + b.w, y);
                h.adjacentRoads = adj;
                if (b.entranceCell != null)
                {
                    int ex = b.entranceCell[0], ey = b.entranceCell[1];
                    if (In(ex, ey))
                    {
                        int ef = Flat(ex, ey);
                        if (isRoad[ef] && adj.Contains(ef))
                        {
                            h.entranceFlat = ef;
                            h.entranceCell = new[] { ex, ey };
                            h.entranceSource = string.IsNullOrEmpty(b.entranceSource) ? "explicit" : b.entranceSource;
                        }
                    }
                }
                if (h.entranceFlat < 0 && adj.Count > 0)
                {
                    int best = adj[0];
                    double bestD = 1e18; int bestRank = 99;
                    foreach (int f in adj)
                    {
                        int rank;
                        int x = X(f), y = Y(f);
                        if (y == b.y - 1) rank = 0;
                        else if (x == b.x - 1) rank = 1;
                        else if (y == b.y + b.h) rank = 2;
                        else rank = 3;
                        double dx = (x + 0.5) - (b.x + b.w * 0.5), dy = (y + 0.5) - (b.y + b.h * 0.5);
                        double dd = dx * dx + dy * dy;
                        if (rank < bestRank || (rank == bestRank && (dd < bestD - 1e-9 || (Math.Abs(dd - bestD) <= 1e-9 && f < best))))
                        {
                            best = f; bestD = dd; bestRank = rank;
                        }
                    }
                    h.entranceFlat = best;
                    h.entranceCell = new[] { X(best), Y(best) };
                    h.entranceSource = "derived_front";
                }
                if (h.entranceFlat < 0) h.blockedReason = "no_adjacent_road";
                houses.Add(h);
            }
        }

        void AddSlotAdj(List<int> list, HashSet<int> seen, int x, int y)
        {
            if (!In(x, y)) return;
            int f = Flat(x, y);
            if (!isRoad[f] || seen.Contains(f)) return;
            seen.Add(f); list.Add(f);
        }

        void ComputeToTargetDist()
        {
            int n = W * H;
            toTargetDist = new int[n];
            for (int i = 0; i < n; i++) toTargetDist[i] = -1;
            var q = new Queue<int>();
            foreach (int bi in attackable)
            {
                foreach (int s in buildings[bi].slots)
                {
                    if (toTargetDist[s] >= 0) continue;
                    toTargetDist[s] = 0; q.Enqueue(s);
                }
            }
            while (q.Count > 0)
            {
                int cur = q.Dequeue();
                int x = X(cur), y = Y(cur);
                for (int d = 0; d < 4; d++)
                {
                    int nx = x + dirX[d], ny = y + dirY[d];
                    if (!In(nx, ny)) continue;
                    int j = Flat(nx, ny);
                    if (!walkable[j] || toTargetDist[j] >= 0) continue;
                    toTargetDist[j] = toTargetDist[cur] + 1;
                    q.Enqueue(j);
                }
            }
            foreach (var h in houses)
            {
                if (h.entranceFlat >= 0 && toTargetDist[h.entranceFlat] >= 0)
                    h.routeDistance = toTargetDist[h.entranceFlat];
                else h.routeDistance = 1e9;
            }
        }

        void ValidateStatic()
        {
            invalidReasons.Clear(); warnings.Clear(); noRoadBuildings.Clear();
            if (attackable.Count == 0)
            {
                invalidReasons.Add("no_targets");
                return;
            }
            foreach (int bi in attackable)
            {
                var db = buildings[bi];
                if (db.slots.Length == 0)
                {
                    noRoadBuildings.Add(bi);
                }
            }
            if (noRoadBuildings.Count > 0)
            {
                var ids = new List<string>();
                foreach (int bi in noRoadBuildings) ids.Add(snap.buildings[bi].id);
                warnings.Add("building_without_road:" + string.Join(",", ids));
            }
            // R7 free-layout policy: split networks are valid; sharedComp stays diagnostic only.
            sharedComp = -1;
            for (int c = 0; c < compCount && sharedComp < 0; c++)
            {
                bool all = true;
                foreach (int bi in attackable)
                {
                    bool touches = false;
                    foreach (int s in buildings[bi].slots) if (comp[s] == c) { touches = true; break; }
                    if (!touches) { all = false; break; }
                }
                if (all) sharedComp = c;
            }
            if (sharedComp < 0)
            {
                var ids = new List<string>();
                foreach (int bi in attackable) ids.Add(snap.buildings[bi].id);
                warnings.Add("split_road_network:" + string.Join(",", ids));
            }
            int isolated = 0;
            for (int i = 0; i < W * H; i++) if (isRoad[i] && comp[i] < 0) isolated++;
            if (isolated > 0) warnings.Add("isolated_road_cells:" + isolated);
        }

        /// <summary>Called after population allocation: blocked houses strand residents, never invalidate the town.</summary>
        public void ValidatePopulation(int[] housePop)
        {
            var houseIds = new List<string>();
            for (int hi = 0; hi < houses.Count; hi++)
            {
                var h = houses[hi];
                if (housePop != null && hi < housePop.Length && housePop[hi] > 0 && h.entranceFlat < 0)
                    houseIds.Add(h.b.id);
            }
            if (houseIds.Count > 0)
                warnings.Add("house_without_road:" + string.Join(",", houseIds));
            int totalPop = 0;
            if (housePop != null) foreach (int p in housePop) totalPop += p;
            if (totalPop == 0 && !invalidReasons.Contains("no_residents"))
                invalidReasons.Add("no_residents");
        }

        public bool IsValid { get { return invalidReasons.Count == 0; } }
        public string PrimaryInvalidReason { get { return invalidReasons.Count > 0 ? invalidReasons[0] : ""; } }

        public void EnsureDist(int bi)
        {
            var db = buildings[bi];
            if (db.hasDist) return;
            int n = W * H;
            db.dist = new int[n];
            db.nearSlot = new int[n];
            db.firstStep = new int[n];
            for (int i = 0; i < n; i++) { db.dist[i] = -1; db.nearSlot[i] = -1; db.firstStep[i] = -1; }
            var q = new Queue<int>();
            foreach (int s in db.slots)
            {
                if (db.dist[s] >= 0) continue;
                db.dist[s] = 0; db.nearSlot[s] = s; q.Enqueue(s);
            }
            while (q.Count > 0)
            {
                int cur = q.Dequeue();
                int x = X(cur), y = Y(cur);
                for (int d = 0; d < 4; d++)
                {
                    int nx = x + dirX[d], ny = y + dirY[d];
                    if (!In(nx, ny)) continue;
                    int j = Flat(nx, ny);
                    if (!walkable[j] || db.dist[j] >= 0) continue;
                    db.dist[j] = db.dist[cur] + 1;
                    db.nearSlot[j] = db.nearSlot[cur];
                    db.firstStep[j] = cur;
                    q.Enqueue(j);
                }
            }
            db.hasDist = true;
        }

        /// <summary>Path from -> slotCell over walkable cells (inclusive), deterministic BFS from slot.</summary>
        public List<int> PathToSlot(int from, int slotCell)
        {
            if (!InFlat(from) || !InFlat(slotCell) || !walkable[from] || !walkable[slotCell]) return null;
            if (from == slotCell) return new List<int> { from };
            int n = W * H;
            int[] prev = new int[n];
            int[] dist = new int[n];
            for (int i = 0; i < n; i++) { prev[i] = -2; dist[i] = -1; }
            var q = new Queue<int>();
            dist[slotCell] = 0; prev[slotCell] = -1; q.Enqueue(slotCell);
            while (q.Count > 0)
            {
                int cur = q.Dequeue();
                if (cur == from) break;
                int x = X(cur), y = Y(cur);
                for (int d = 0; d < 4; d++)
                {
                    int nx = x + dirX[d], ny = y + dirY[d];
                    if (!In(nx, ny)) continue;
                    int j = Flat(nx, ny);
                    if (!walkable[j] || dist[j] >= 0) continue;
                    dist[j] = dist[cur] + 1; prev[j] = cur; q.Enqueue(j);
                }
            }
            if (dist[from] < 0) return null;
            var path = new List<int>();
            int c = from;
            while (c >= 0) { path.Add(c); c = prev[c]; }
            return path;
        }

        public List<int> FollowFirstStep(int bi, int from, int slotCell, int maxSteps = 2048)
        {
            var db = buildings[bi];
            if (!db.hasDist) EnsureDist(bi);
            var path = new List<int>();
            int cur = from;
            if (!InFlat(cur) || !walkable[cur]) return null;
            path.Add(cur);
            int guard = 0;
            while (cur != slotCell && guard++ < maxSteps)
            {
                int next = db.firstStep[cur];
                if (next < 0) return null;
                if (db.dist[next] != db.dist[cur] - 1 && !(db.dist[cur] == 0)) { /* allow only descending */ }
                path.Add(next); cur = next;
            }
            if (cur != slotCell) return null;
            return path;
        }

        public int AttackDirIndex(int slotCell, SnapshotBuilding b)
        {
            int sx = X(slotCell), sy = Y(slotCell);
            if (sx < b.x) return 0;              // +x
            if (sx >= b.x + b.w) return 2;       // -x
            if (sy < b.y) return 1;              // +y
            return 3;                            // -y
        }
    }
}
