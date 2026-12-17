using System;
using System.Collections.Generic;
using System.Globalization;

namespace Day10
{
    public class WavePlan
    {
        public int index;
        public int count;
        public List<int> residentIds = new List<int>();
        public List<int> houses = new List<int>();
        public bool started;
        public double startAt = -1;
        public double endAt = -1;
        public int spawned, dissipated, rescued, attacks, startedHouses, stranded;
        public double damage, minDurability = double.MaxValue;
    }

    public partial class Simulation
    {
        public Snapshot snap;
        public Day10Config cfg;
        public LayoutInfo L;
        public SimResult result = new SimResult();

        public List<Resident> residents = new List<Resident>();
        public List<Dictionary<string, object>> events = new List<Dictionary<string, object>>();
        public List<Dictionary<string, object>> samples = new List<Dictionary<string, object>>();
        public WavePlan[] waves;
        public List<Mark> marks = new List<Mark>();
        public List<Resident> strandedList = new List<Resident>();

        public long tick = 0;
        public double now = 0;
        public double dt;
        public bool ended = false;
        public string outcome = null;
        public string outcomeReason = "";
        public long endTick = -1;

        // houses keyed by building index
        public int[] housePopInitial;
        public int[] housePopRemaining;
        public string[] houseState;        // normal | infected | exiting | empty
        public int[] houseWaveFirst;       // first wave index containing house
        public double[] houseInfectedAt;
        public double[] houseEmptyAt;
        public List<int> houseOrder = new List<int>();
        public List<int> houseBuildingOfSlot = new List<int>(); // houseSlot -> building index

        // occupancy & reservations
        double[] occ;
        int[] reservedSlotBy;   // slot flat -> resident id or -1
        int[] reservedWaitBy;   // wait cell flat -> resident id or -1
        double cellCap;
        byte[] cellCover;       // 1 when an active decoration covers the cell centre
        byte[] cellControl;     // 1 when a control-family decoration covers the cell centre

        // waves runtime
        int nextWaveIndex = 0;
        double[] waveNextEligibleAt;
        double[] openingTurnRed;
        bool kiraAutoCastScheduled = false;
        double kiraAutoCastAt = -1;

        // fountain
        public double fountain;
        public int tier = 0;
        int attacksLanded = 0;
        double damageToFountain = 0;
        double fountainHealed = 0;
        List<double> healRecentTimes = new List<double>();
        List<double> healRecentAmounts = new List<double>();
        List<double> rescueRecentTimes = new List<double>();

        // kira
        public string kiraState = "praying";
        double kiraStateUntil = -1;
        double kiraCooldownUntil = -1;
        bool kiraCastApplied = true;
        public int kiraCasts = 0;
        public int kiraRescued = 0;
        public List<double> manualCastRequests = new List<double>();
        bool kiraInitialKindleDone = false;

        // marks
        int nextMarkId = 1;
        Dictionary<int, List<int>> footByCell = new Dictionary<int, List<int>>();
        Dictionary<int, List<int>> bloodByCell = new Dictionary<int, List<int>>();
        Dictionary<int, List<int>> ashByCell = new Dictionary<int, List<int>>();
        List<int> relicIds = new List<int>();
        Dictionary<int, Mark> markById = new Dictionary<int, Mark>();
        int markEvictions = 0;
        int marksFootCount = 0, marksBloodCount = 0, marksAshCount = 0;

        // per building stats
        Dictionary<int, Dictionary<string, double>> statByBuilding = new Dictionary<int, Dictionary<string, double>>();
        List<DecoState> decos = new List<DecoState>();
        List<ShopState> shops = new List<ShopState>();
        Dictionary<int, int> decoStatByBuilding = new Dictionary<int, int>();
        Dictionary<int, int> shopStatByBuilding = new Dictionary<int, int>();

        double nextSampleAt = 0;

        // diagnostics
        public int populationRequested;
        public int populationAllocated;
        public int populationUnassigned;
        public string populationBasis = "";
        public bool populationClamped = false;
        public List<Dictionary<string, object>> houseAllocInfo = new List<Dictionary<string, object>>();
        public List<Dictionary<string, object>> blockedHousesInfo = new List<Dictionary<string, object>>();
        public List<string> warnings = new List<string>();
        public Dictionary<string, int> stallCounts = new Dictionary<string, int>();

        public Simulation(Snapshot snapshot, Day10Config config)
        {
            snap = snapshot;
            cfg = config ?? Day10Config.Default();
            dt = 1.0 / cfg.fixedRate;
            L = LayoutInfo.Build(snap, cfg);
            result.snap = snap;
            result.cfg = cfg;
            result.layout = L;
            warnings.AddRange(L.warnings);

            int W = L.W, H = L.H;
            occ = new double[W * H];
            reservedSlotBy = new int[W * H];
            reservedWaitBy = new int[W * H];
            for (int i = 0; i < W * H; i++) { reservedSlotBy[i] = -1; reservedWaitBy[i] = -1; }
            cellCap = Math.Max(0.0001, cfg.cellCapacity);

            AllocatePopulation();
            SetupHouses();
            SetupResidentsAndWaves();
            SetupDefenses();
            fountain = cfg.fountainMaxDurability;
            tier = TierOf(fountain);
            emitStart();
            EmitSample();
            nextSampleAt = cfg.sampleInterval;
        }

        // ---------------- population ----------------
        void AllocatePopulation()
        {
            var houses = L.houses;
            int n = houses.Count;
            var caps = new double[n];
            var explicitPop = new int?[n];
            bool anyExplicit = false;
            double capSum = 0;
            for (int i = 0; i < n; i++)
            {
                var b = houses[i].b;
                caps[i] = b.capacity > 0 ? b.capacity : DefCatalog.BasePop(b.baseId, b.defId);
                if (b.hasPopRecord) { explicitPop[i] = Math.Max(0, b.pop ?? 0); anyExplicit = true; }
                capSum += caps[i];
            }
            var alloc = new int[n];
            var basis = new string[n];
            int requested = 0;
            bool clampApplied = false;

            if (cfg.legacyPopulationClamp && snap.populationTotal.HasValue)
            {
                int raw = snap.populationTotal.Value;
                int c = raw <= 0 ? 0 : Math.Max(cfg.legacyMin, Math.Min(cfg.legacyMax, raw));
                requested = raw;
                clampApplied = c != raw;
                AllocateProportional(c, caps, houseIndices(n), alloc, capSum);
                for (int i = 0; i < n; i++) basis[i] = "legacy_clamped";
                populationBasis = "legacy_clamp";
            }
            else if (snap.populationTotal.HasValue)
            {
                int total = Math.Max(0, snap.populationTotal.Value);
                requested = total;
                int explicitSum = 0;
                int freeCount = 0;
                double freeCap = 0;
                for (int i = 0; i < n; i++)
                {
                    if (explicitPop[i].HasValue) { alloc[i] = explicitPop[i].Value; explicitSum += alloc[i]; basis[i] = "explicit"; }
                    else { freeCount++; freeCap += caps[i]; }
                }
                int remaining = Math.Max(0, total - explicitSum);
                if (freeCount > 0)
                {
                    var freeIdx = new List<int>();
                    var freeCaps = new double[freeCount];
                    int k = 0;
                    for (int i = 0; i < n; i++) if (!explicitPop[i].HasValue) { freeIdx.Add(i); freeCaps[k++] = caps[i]; }
                    if (freeCap <= 0)
                    {
                        for (int k2 = 0; k2 < freeCaps.Length; k2++) freeCaps[k2] = 1;
                        freeCap = freeCount;
                    }
                    var sub = new int[freeCount];
                    AllocateProportional(remaining, freeCaps, houseIndices(freeCount), sub, freeCap);
                    for (int k2 = 0; k2 < freeCount; k2++) { alloc[freeIdx[k2]] = sub[k2]; basis[freeIdx[k2]] = "allocated_proportional"; }
                }
                populationBasis = freeCount > 0 ? (anyExplicit ? "mixed_explicit_proportional" : "allocated_proportional") : "explicit";
                if (freeCount == 0 && explicitSum != total) warnings.Add("populationTotal(" + total + ") differs from explicit house sum(" + explicitSum + ")");
            }
            else if (anyExplicit)
            {
                for (int i = 0; i < n; i++)
                {
                    if (explicitPop[i].HasValue) { alloc[i] = explicitPop[i].Value; basis[i] = "explicit"; }
                    else { alloc[i] = Math.Max(0, (int)Math.Round(caps[i])); basis[i] = "capacity"; }
                }
                populationBasis = "explicit_and_capacity";
            }
            else
            {
                for (int i = 0; i < n; i++) { alloc[i] = Math.Max(0, (int)Math.Round(caps[i])); basis[i] = "capacity"; }
                populationBasis = "capacity";
            }

            int sum = 0;
            for (int i = 0; i < n; i++) sum += alloc[i];
            populationRequested = requested;
            populationAllocated = sum;
            populationUnassigned = requested > 0 ? Math.Max(0, requested - sum) : 0;
            populationClamped = clampApplied;
            houseAllocInfo.Clear();
            for (int i = 0; i < n; i++)
            {
                var b = houses[i].b;
                b.popAllocated = alloc[i];
                b.popBasis = basis[i];
                houseAllocInfo.Add(new Dictionary<string, object>
                {
                    ["house"] = houses[i].buildingIndex, ["id"] = b.id, ["uid"] = b.uid, ["baseId"] = b.baseId,
                    ["capacity"] = caps[i], ["pop"] = alloc[i], ["basis"] = basis[i],
                    ["entrance"] = houses[i].entranceCell != null ? new List<object> { houses[i].entranceCell[0], houses[i].entranceCell[1] } : null,
                    ["entranceSource"] = houses[i].entranceSource ?? "",
                    ["blocked"] = houses[i].blockedReason ?? "",
                    ["routeDistance"] = Math.Round(houses[i].routeDistance, 3)
                });
            }
            for (int i = 0; i < n; i++)
            {
                if (alloc[i] == 0) continue;
                var h = houses[i];
                if (h.blockedReason != null)
                {
                    blockedHousesInfo.Add(new Dictionary<string, object>
                    {
                        ["house"] = h.buildingIndex, ["id"] = h.b.id, ["name"] = h.b.name,
                        ["reason"] = h.blockedReason, ["pop"] = alloc[i],
                        ["adjacentRoads"] = h.adjacentRoads.Count
                    });
                    warnings.Add("blocked_house:" + h.b.id + ":" + h.blockedReason);
                }
            }
        }

        static List<int> houseIndices(int n)
        {
            var l = new List<int>();
            for (int i = 0; i < n; i++) l.Add(i);
            return l;
        }

        // Largest-remainder allocation. indices maps weight position -> target index in alloc.
        static void AllocateProportional(int total, double[] weights, List<int> indices, int[] allocOut, double weightSum)
        {
            int m = weights.Length;
            if (m == 0) return;
            if (weightSum <= 0) { weightSum = m; for (int i = 0; i < m; i++) weights[i] = 1; }
            var frac = new double[m];
            int assigned = 0;
            for (int i = 0; i < m; i++)
            {
                double exact = total * weights[i] / weightSum;
                int fl = (int)Math.Floor(exact + 1e-9);
                allocOut[indices[i]] = fl;
                frac[i] = exact - fl;
                assigned += fl;
            }
            int rem = total - assigned;
            var order = new List<int>();
            for (int i = 0; i < m; i++) order.Add(i);
            order.Sort((a, b) =>
            {
                int c = frac[b].CompareTo(frac[a]);
                if (c != 0) return c;
                return indices[a].CompareTo(indices[b]);
            });
            int k = 0;
            while (rem > 0 && m > 0)
            {
                allocOut[indices[order[k % m]]]++;
                rem--;
                k++;
            }
            while (rem < 0 && m > 0)
            {
                int idx = order[(k++) % m];
                if (allocOut[indices[idx]] > 0) { allocOut[indices[idx]]--; rem++; }
            }
        }

        // ---------------- houses ----------------
        void SetupHouses()
        {
            int nb = snap.buildings.Count;
            housePopInitial = new int[nb];
            housePopRemaining = new int[nb];
            houseState = new string[nb];
            houseWaveFirst = new int[nb];
            houseInfectedAt = new double[nb];
            houseEmptyAt = new double[nb];
            for (int i = 0; i < nb; i++) { houseWaveFirst[i] = -1; houseInfectedAt[i] = -1; houseEmptyAt[i] = -1; }
            for (int hi = 0; hi < L.houses.Count; hi++)
            {
                var h = L.houses[hi];
                int bi = h.buildingIndex;
                int pop = (int)Math.Round(h.b.popAllocated);
                housePopInitial[bi] = pop;
                housePopRemaining[bi] = pop;
                houseState[bi] = pop == 0 ? "empty" : "normal";
                houseBuildingOfSlot.Add(bi);
            }
        }

        // ---------------- residents & waves ----------------
        void SetupResidentsAndWaves()
        {
            var reachHouses = new List<HouseLayout>();
            foreach (var h in L.houses)
            {
                int pop = housePopInitial[h.buildingIndex];
                if (pop <= 0) continue;
                if (h.blockedReason == null) reachHouses.Add(h);
            }
            reachHouses.Sort((a, b) =>
            {
                int c = a.routeDistance.CompareTo(b.routeDistance);
                if (c != 0) return c;
                return a.buildingIndex.CompareTo(b.buildingIndex);
            });
            var reachList = new List<Resident>();
            var byHouse = new Dictionary<int, List<Resident>>();
            int nextId = 1;
            foreach (var h in L.houses)
            {
                int pop = housePopInitial[h.buildingIndex];
                if (pop <= 0) continue;
                bool blocked = h.blockedReason != null;
                var list = new List<Resident>();
                byHouse[h.buildingIndex] = list;
                for (int s = 0; s < pop; s++)
                {
                    var r = MakeResident(nextId++, h, s);
                    if (blocked) { r.state = "stranded"; r.finalState = "stranded"; strandedList.Add(r); }
                    residents.Add(r);
                    list.Add(r);
                }
            }
            foreach (var h in reachHouses)
            {
                List<Resident> list;
                if (byHouse.TryGetValue(h.buildingIndex, out list)) reachList.AddRange(list);
            }
            // waves by total reachable residents
            int total = reachList.Count;
            int wc = total >= cfg.wave3Min ? 3 : (total >= cfg.wave2Min ? 2 : (total > 0 ? 1 : 0));
            var plans = new List<WavePlan>();
            if (wc > 0)
            {
                double[] weights = wc == 3 ? cfg.weights3 : (wc == 2 ? cfg.weights2 : new[] { 1.0 });
                double wsum = 0;
                for (int i = 0; i < weights.Length; i++) wsum += Math.Max(0, weights[i]);
                if (wsum <= 0) wsum = 1;
                var counts = new int[wc];
                var frac = new double[wc];
                int assigned = 0;
                for (int i = 0; i < wc; i++)
                {
                    double exact = total * Math.Max(0, weights[i]) / wsum;
                    counts[i] = (int)Math.Floor(exact + 1e-9);
                    frac[i] = exact - counts[i];
                    assigned += counts[i];
                }
                int rem = total - assigned;
                var order = new List<int>();
                for (int i = 0; i < wc; i++) order.Add(i);
                order.Sort((a, b) => { int c = frac[b].CompareTo(frac[a]); return c != 0 ? c : a.CompareTo(b); });
                int k = 0;
                while (rem > 0) { counts[order[k % wc]]++; rem--; k++; }
                // contiguous chunks in house-distance order; merge zero chunks away
                int cursor = 0;
                for (int i = 0; i < wc; i++)
                {
                    int cnt = counts[i];
                    if (cnt <= 0) continue;
                    var plan = new WavePlan { index = plans.Count, count = cnt };
                    for (int j = 0; j < cnt && cursor < reachList.Count; j++)
                    {
                        var r = reachList[cursor++];
                        r.wave = plan.index;
                        plan.residentIds.Add(r.id);
                        if (!plan.houses.Contains(r.houseBuilding)) plan.houses.Add(r.houseBuilding);
                        if (r.wave < 0) r.wave = plan.index;
                        if (houseWaveFirst[r.houseBuilding] < 0) houseWaveFirst[r.houseBuilding] = plan.index;
                    }
                    plans.Add(plan);
                }
                // leftover (fp rounding) append to last wave
                while (cursor < reachList.Count && plans.Count > 0)
                {
                    var r = reachList[cursor++];
                    var last = plans[plans.Count - 1];
                    r.wave = last.index;
                    last.residentIds.Add(r.id);
                    last.count++;
                    if (houseWaveFirst[r.houseBuilding] < 0) houseWaveFirst[r.houseBuilding] = last.index;
                }
            }
            waves = plans.ToArray();
            waveNextEligibleAt = new double[waves.Length];
            for (int i = 0; i < waves.Length; i++) waves[i].residentIds.Sort();
            houseOrder.Clear();
            for (int hi = 0; hi < L.houses.Count; hi++)
            {
                int bi = L.houses[hi].buildingIndex;
                if (housePopInitial[bi] > 0) houseOrder.Add(bi);
            }
            openingTurnRed = new double[snap.buildings.Count];
            int hn = houseOrder.Count;
            for (int i = 0; i < hn; i++)
            {
                double frac = hn <= 1 ? 0.5 : (double)i / (hn - 1);
                openingTurnRed[houseOrder[i]] = cfg.openingSeconds * (0.12 + 0.55 * frac);
            }
        }

        Resident MakeResident(int id, HouseLayout h, int seq)
        {
            string[] profs = { "渔夫", "面包师", "花匠", "钟表匠", "裁缝", "旅人" };
            string[] hairs = { "深棕", "栗色", "灰白", "墨蓝", "亚麻" };
            string[] aprons = { "米白", "赭红", "靛蓝", "橄榄绿", "麦黄" };
            string[] hats = { "草帽", "头巾", "贝雷帽", "无" };
            uint seed = (uint)(h.b.uid * 2654435761u + h.buildingIndex * 40503 + seq * 97 + cfg.seed);
            var r = new Resident();
            r.id = id;
            r.houseBuilding = h.buildingIndex;
            r.houseSlot = houseBuildingOfSlot.IndexOf(h.buildingIndex);
            r.seqInHouse = seq;
            string prof = h.b.profession;
            if (string.IsNullOrEmpty(prof)) prof = profs[(int)(HashU(seed, 1) % (uint)profs.Length)];
            r.profession = prof;
            r.hair = hairs[(int)(HashU(seed, 2) % (uint)hairs.Length)];
            r.apron = aprons[(int)(HashU(seed, 3) % (uint)aprons.Length)];
            r.hat = hats[(int)(HashU(seed, 4) % (uint)hats.Length)];
            r.maxHp = cfg.baseHp;
            r.hp = cfg.baseHp;
            r.wave = -1;
            r.tOnset = -1; r.tAsh = -1; r.tSpawn = -1;
            return r;
        }

        // ---------------- defense setup ----------------
        void SetupDefenses()
        {
            decos.Clear();
            shops.Clear();
            var famActive = new Dictionary<string, int>();
            for (int i = 0; i < snap.buildings.Count; i++)
            {
                var b = snap.buildings[i];
                if (b.kind == BuildingKind.Decoration)
                {
                    string fam = DefCatalog.DecorationFamily(string.IsNullOrEmpty(b.defId) ? b.baseId : b.defId, string.IsNullOrEmpty(b.family) ? null : b.family);
                    DefenseRule rule = RuleForDecoration(fam);
                    bool active = rule != null && rule.enabled;
                    if (active && cfg.capMaxActivePerFamily > 0)
                    {
                        int cnt; famActive.TryGetValue(fam, out cnt);
                        if (cnt >= cfg.capMaxActivePerFamily) active = false; else famActive[fam] = cnt + 1;
                    }
                    var d = new DecoState
                    {
                        buildingIndex = i, uid = b.uid, id = b.id, name = b.name,
                        styleId = string.IsNullOrEmpty(b.styleId) ? b.defId : b.styleId,
                        family = fam, rule = rule,
                        active = active,
                        cx = b.x + b.w * 0.5, cy = b.y + b.h * 0.5,
                        nextFireAt = cfg.openingSeconds
                    };
                    decos.Add(d);
                    decoStatByBuilding[i] = decos.Count - 1;
                }
                else if (b.kind == BuildingKind.Shop)
                {
                    string fam = DefCatalog.ShopFamily(b.styleId, b.baseId, b.defId, cfg, string.IsNullOrEmpty(b.family) ? null : b.family);
                    DefenseRule rule = RuleForShop(fam);
                    var s = new ShopState
                    {
                        buildingIndex = i, id = b.id, name = b.name,
                        styleId = string.IsNullOrEmpty(b.styleId) ? b.defId : b.styleId,
                        family = fam, rule = rule,
                        active = rule != null && rule.enabled,
                        cx = b.x + b.w * 0.5, cy = b.y + b.h * 0.5,
                        nextFireAt = cfg.openingSeconds
                    };
                    shops.Add(s);
                    shopStatByBuilding[i] = shops.Count - 1;
                }
            }
            BuildCoverageGrid();
        }

        void BuildCoverageGrid()
        {
            int n = L.W * L.H;
            cellCover = new byte[n];
            cellControl = new byte[n];
            foreach (var d in decos)
            {
                if (!d.active || d.rule == null || !d.rule.enabled) continue;
                double r = d.rule.range;
                if (r <= 0) continue;
                bool control = d.family == "tree" || d.family == "angel";
                int x0 = Math.Max(0, (int)Math.Floor(d.cx - r - 1));
                int x1 = Math.Min(L.W - 1, (int)Math.Ceiling(d.cx + r + 1));
                int y0 = Math.Max(0, (int)Math.Floor(d.cy - r - 1));
                int y1 = Math.Min(L.H - 1, (int)Math.Ceiling(d.cy + r + 1));
                double r2 = r * r + 1e-9;
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        double dx = x + 0.5 - d.cx, dy = y + 0.5 - d.cy;
                        if (dx * dx + dy * dy > r2) continue;
                        int f = y * L.W + x;
                        cellCover[f] = 1;
                        if (control) cellControl[f] = 1;
                    }
            }
        }

        DefenseRule RuleForDecoration(string family)
        {
            switch (family)
            {
                case "lamp": return cfg.lamp;
                case "tree": return cfg.tree;
                case "flowerbed": return cfg.flowerbed;
                case "angel": return cfg.angel;
                default: return cfg.passive;
            }
        }

        DefenseRule RuleForShop(string family)
        {
            switch (family)
            {
                case "bakery": return cfg.shopSupply;
                case "flower_shop": return cfg.shopPurify;
                case "cafe": return cfg.shopHaste;
                case "clock_shop": return cfg.shopSlow;
                default: return cfg.passive;
            }
        }

        // ---------------- math helpers ----------------
        public static uint HashU(uint x, uint k)
        {
            uint h = x ^ (k * 0x9E3779B1u);
            h ^= h >> 16; h *= 0x7FEB352Du; h ^= h >> 15; h *= 0x846CA68Bu; h ^= h >> 16;
            return h;
        }
        public static double Hash01(uint x, uint k) { return (HashU(x, k) & 0xFFFFFF) / 16777216.0; }

        public double CellX(int flat) { return (flat % L.W) + 0.5; }
        public double CellY(int flat) { return (flat / L.W) + 0.5; }

        public void PosOf(Resident r, double t, out double x, out double y)
        {
            if (r.moving && r.fromCell >= 0 && r.toCell >= 0)
            {
                double span = r.tMoveEnd - r.tMoveStart;
                double u = span <= 1e-9 ? 1 : (t - r.tMoveStart) / span;
                if (u < 0) u = 0; if (u > 1) u = 1;
                double fx = CellX(r.fromCell), fy = CellY(r.fromCell);
                double tx = CellX(r.toCell), ty = CellY(r.toCell);
                x = fx + (tx - fx) * u; y = fy + (ty - fy) * u;
                return;
            }
            if (r.cell >= 0) { x = CellX(r.cell); y = CellY(r.cell); return; }
            var h = L.houses[Math.Max(0, r.houseSlot)];
            var b = h.b;
            x = b.x + b.w * 0.5; y = b.y + b.h * 0.5;
        }

        public int TierOf(double d)
        {
            if (d <= 1e-9) return 4;
            if (d <= cfg.tier25 + 1e-9) return 3;
            if (d <= cfg.tier50 + 1e-9) return 2;
            if (d <= cfg.tier75 + 1e-9) return 1;
            return 0;
        }

        double FountainCX { get { return snap.fx + snap.fw * 0.5; } }
        double FountainCY { get { return snap.fy + snap.fh * 0.5; } }

        double DistToFountainRect(double x, double y)
        {
            double x0 = snap.fx, x1 = snap.fx + snap.fw, y0 = snap.fy, y1 = snap.fy + snap.fh;
            double dx = x < x0 ? x0 - x : (x > x1 ? x - x1 : 0);
            double dy = y < y0 ? y0 - y : (y > y1 ? y - y1 : 0);
            return Math.Sqrt(dx * dx + dy * dy);
        }

        // ---------------- frame driver ----------------
        public void AdvanceToTick(long targetTick)
        {
            while (!ended && tick < targetTick)
            {
                Tick();
                tick++;
            }
        }

        public void RunToEnd()
        {
            long cap = (long)Math.Ceiling(cfg.maxDurationSeconds * cfg.fixedRate) + 5;
            while (!ended && tick < cap)
            {
                Tick();
                tick++;
            }
            if (!ended) End("timeout", "max_duration");
        }

        public SimResult Run()
        {
            RunToEnd();
            FinalizeResult();
            return result;
        }

        public void RequestKiraCast(double time)
        {
            manualCastRequests.Add(time);
        }

        // ---------------- ending ----------------
        public void End(string res, string reason)
        {
            if (ended) return;
            ended = true;
            endTick = tick;
            outcome = res;
            outcomeReason = reason ?? "";
            emitEnd();
            EmitSample();
        }

        public string EndingFor(string res, out string legacy)
        {
            legacy = "undetermined";
            if (res == "defeat") { legacy = "bad"; return "bad"; }
            if (res == "victory")
            {
                bool isTrue = R6TrueCondition();
                legacy = isTrue ? "true" : "good";
                return SchemeEnding(res);
            }
            if (res == "empty") { legacy = "bad"; return "none"; }
            if (res == "blocked") return "none";
            return "none";
        }

        bool R6TrueCondition()
        {
            bool rescued = cfg.endingTrueRescueSource == "holy_fire" ? KiraRescuedCount() > 0 : RescueCount() > 0;
            return cfg.endingRequireHeartForTrue ? (snap.hasHeartOfSea && rescued) : rescued;
        }

        public string R6ControlEnding(string res)
        {
            if (res == "defeat") return "bad";
            if (res == "victory") return R6TrueCondition() ? "true" : "good";
            return "none";
        }

        string SchemeEnding(string res)
        {
            if (res != "victory") return R6ControlEnding(res);
            double ratio = RescueRatio();
            switch ((cfg.endingScheme ?? "r6").ToLowerInvariant())
            {
                case "a": return "good";
                case "b": return ratio + 1e-12 >= cfg.endingRescueRatio ? "good" : "bad";
                case "c": return (RescueCount() >= cfg.endingMinRescued && ratio + 1e-12 >= cfg.endingRescueRatio) ? "good" : "bad";
                case "d":
                {
                    bool all = cfg.endingNgPlus && snap.hasHeartOfSea
                        && RescueCount() >= cfg.endingMinRescued && ratio + 1e-12 >= cfg.endingRescueRatio;
                    return all ? "true" : "good";
                }
                default: return R6ControlEnding(res);
            }
        }

        public double RescueRatio()
        {
            int reachable = residents.Count - strandedList.Count;
            if (reachable <= 0) return 0.0;
            return RescueCount() / (double)reachable;
        }

        public Dictionary<string, object> EndingEval(string res)
        {
            int reachable = residents.Count - strandedList.Count;
            int rescued = RescueCount();
            double ratio = RescueRatio();
            return new Dictionary<string, object>
            {
                ["scheme"] = cfg.endingScheme ?? "r6",
                ["victory"] = res == "victory",
                ["rescued"] = rescued,
                ["reachable"] = reachable,
                ["ratio"] = Math.Round(ratio, 6),
                ["rescueRatio"] = cfg.endingRescueRatio,
                ["ratioMet"] = ratio + 1e-12 >= cfg.endingRescueRatio,
                ["minRescued"] = cfg.endingMinRescued,
                ["minRescuedMet"] = rescued >= cfg.endingMinRescued,
                ["heart"] = snap.hasHeartOfSea,
                ["ngPlus"] = cfg.endingNgPlus
            };
        }

        public int RescueCount()
        {
            int n = 0;
            foreach (var r in residents) if (r.finalState == "rescued") n++;
            return n;
        }
        public int KiraRescuedCount()
        {
            int n = 0;
            foreach (var r in residents) if (r.finalState == "rescued" && r.cause == "holy_fire") n++;
            return n;
        }

        public void FinalizeResult()
        {
            if (result == null) return;
            result.residents = residents;
            result.events = events;
            result.samples = samples;
            result.marks = marks;
            result.summary = BuildSummary();
            result.decoInfo = BuildDecoInfo();
            result.houseInfo = houseAllocInfo;
            result.diagnostics = BuildDiagnostics();
            result.endTick = endTick;
        }
    }
}
