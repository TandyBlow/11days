using System;
using System.Collections.Generic;
using System.Globalization;

namespace Day10
{
    /// <summary>A.4 full-city destruction battle: monsters attack residences, shops and the ocean heart.</summary>
    public partial class DestroySimulation
    {
        public const string EventSchema = "day10-destruction-v1";
        public Snapshot snap;
        public Day10Config cfg;
        public DestructionConfig d;
        public DestroyLayout L;

        public List<Monster> monsters = new List<Monster>();
        public List<Dictionary<string, object>> events = new List<Dictionary<string, object>>();
        public List<Dictionary<string, object>> samples = new List<Dictionary<string, object>>();
        public WavePlan[] waves = new WavePlan[0];
        public List<Mark> marks = new List<Mark>();
        public List<Monster> strandedList = new List<Monster>();

        public long tick = 0;
        public double now = 0;
        public double dt;
        public bool ended = false;
        public bool r72HoldDamage = false;
        public string rawOutcome = null;
        public string outcome = null;
        public string ending = "none";
        public string endingP1 = "none";
        public string endingNg = "none";
        public string outcomeReason = "";
        public long endTick = -1;

        // houses
        public int[] housePopInitial;
        public int[] housePopRemaining;
        public string[] houseState;
        public int[] houseWaveFirst;
        public double[] houseInfectedAt;
        public double[] houseEmptyAt;
        public List<int> houseOrder = new List<int>();
        public List<int> houseBuildingOfSlot = new List<int>();
        int[] houseSlotOfBuilding;
        int[] houseScheduledCount;

        // buildings
        public double[] bHp;
        public double[] bMaxHp;
        public double[] bRepairRemaining;
        public double[] bDestroyedAt;
        public bool[] bAlive;
        public int[] bDestroyedBy;
        public string[] bStage;
        public int[] bHitsTaken;
        public int[] bHitsDealt;
        public int[] bReserved;
        public int[] slotOwner;
        public bool[] attackableBuilding;
        int[] houseAttacks;

        // occupancy
        double[] occ;
        int[] occupant;
        double cellCap;
        byte[] cellCover;
        byte[] cellControl;

        // waves runtime
        int nextWaveIndex = 0;
        bool kiraAutoCastScheduled = false;
        double kiraAutoCastAt = -1;

        // kira
        public string kiraState = "praying";
        double kiraStateUntil = -1;
        double kiraCooldownUntil = -1;
        bool kiraCastApplied = true;
        public int kiraCasts = 0;
        public int kiraRescued = 0;
        bool kiraInitialKindleDone = false;

        // defenses
        public List<DecoState> decos = new List<DecoState>();
        public List<ShopState> shops = new List<ShopState>();
        Dictionary<int, int> decoStatByBuilding = new Dictionary<int, int>();
        Dictionary<int, int> shopStatByBuilding = new Dictionary<int, int>();
        Dictionary<int, Dictionary<string, double>> statByBuilding = new Dictionary<int, Dictionary<string, double>>();

        // marks
        int nextMarkId = 1;
        Dictionary<int, List<int>> footByCell = new Dictionary<int, List<int>>();
        Dictionary<int, List<int>> bloodByCell = new Dictionary<int, List<int>>();
        Dictionary<int, List<int>> ashByCell = new Dictionary<int, List<int>>();
        List<int> relicIds = new List<int>();
        Dictionary<int, Mark> markById = new Dictionary<int, Mark>();
        int markEvictions = 0;
        int marksFootCount = 0, marksBloodCount = 0, marksAshCount = 0;

        // stats
        int nextEventId = 1;
        int attacksLanded = 0;
        double damageDealt = 0;
        int windups = 0;
        int retargets = 0;
        int queueWaits = 0;
        int deadlockResets = 0;
        int maxSimultaneousAttackers = 0;
        int[] attackersPerBuilding;
        public int maxAttackersOnOneBuilding = 0;
        public int WavesStarted { get { return nextWaveIndex; } }
        double lastProgressAt = 0;
        double lastDeadlockCheckAt = 0;
        List<double> healRecentTimes = new List<double>();
        List<double> healRecentAmounts = new List<double>();
        List<double> rescueRecentTimes = new List<double>();
        public Dictionary<string, int> stallCounts = new Dictionary<string, int>();
        public Dictionary<string, int> retargetReasons = new Dictionary<string, int>();
        public Dictionary<string, int> eventCounts = new Dictionary<string, int>();

        // population diagnostics
        public int populationRequested;
        public int populationAllocated;
        public int populationUnassigned;
        public string populationBasis = "";
        public bool populationClamped = false;
        public List<Dictionary<string, object>> houseAllocInfo = new List<Dictionary<string, object>>();
        public List<Dictionary<string, object>> blockedHousesInfo = new List<Dictionary<string, object>>();
        public List<string> warnings = new List<string>();

        // validation / ending
        public List<string> invalidReasons = new List<string>();
        public bool invalidLayout = false;
        bool immediateInvalid = false;
        int buildingsTotalAttackable = 0;
        public int buildingsDestroyed = 0;
        public int residencesTotal, residencesDestroyed, shopsTotal, shopsDestroyed;
        public bool heartBuilt = false, heartDestroyed = false;
        public int heartBuildingIndex = -1;
        public int residentsTotal, reachableResidents, strandedResidents, strandedDuringBattle;
        public int rescuedCount, dissipatedCount;
        public Dictionary<string, int> dissipatedByCause = new Dictionary<string, int>();
        public Dictionary<string, int> rescuedByCause = new Dictionary<string, int>();
        public int totalSpawned = 0;
        public int stuckCount = 0;
        public double repairTotal = 0;
        public int buildingRepairs = 0;

        // endgame compression
        public double endgameStart = -1;
        public bool endgameVerified = false;
        public double watchSecondsAuto = 0;
        public double watchSecondsCompressed = 0;
        public int endgameRemainingMonsters = 0;
        public int maxStunStreakMs = 0;
        public int maxPauseStreakMs = 0;
        public double maxProgressGapSeconds = 0;
        public int progressGapsOver15 = 0;
        public double endgameMaxGapSeconds = 0;
        public int endgameGapsOver15 = 0;
        public int cancelTargetDestroyed = 0;
        public int wallClipViolations = 0;
        public int reservationLeaks = 0;
        public int simultaneousDestroyEvents = 0;
        public int manualCastRequestsIgnored = 0;

        double nextSampleAt = 0;

        public DestroySimulation(Snapshot snapshot, Day10Config config)
        {
            snap = snapshot;
            cfg = config ?? Day10Config.Default();
            d = cfg.destruction ?? new DestructionConfig();
            dt = 1.0 / cfg.fixedRate;
            L = DestroyLayout.Build(snap, cfg);
            warnings.AddRange(L.baseL.warnings);
            int W = L.W, H = L.H;
            int nb = snap.buildings.Count;
            occ = new double[W * H];
            occupant = new int[W * H];
            slotOwner = new int[W * H];
            for (int i = 0; i < W * H; i++) { occupant[i] = -1; slotOwner[i] = -1; }
            cellCap = Math.Max(0.0001, cfg.cellCapacity);
            bHp = new double[nb]; bMaxHp = new double[nb]; bRepairRemaining = new double[nb]; bDestroyedAt = new double[nb];
            bAlive = new bool[nb]; bDestroyedBy = new int[nb]; bStage = new string[nb];
            bHitsTaken = new int[nb]; bHitsDealt = new int[nb]; bReserved = new int[nb]; attackableBuilding = new bool[nb];
            houseAttacks = new int[nb];
            attackersPerBuilding = new int[nb];
            for (int i = 0; i < nb; i++) { bDestroyedAt[i] = -1; bDestroyedBy[i] = -1; bStage[i] = "intact"; }
            SetupBuildings();
            AllocatePopulation();
            ValidateLayoutAfterPopulation();
            SetupHouses();
            SetupMonstersAndWaves();
            SetupDefenses();
            BuildCoverageGrid();
            if (immediateInvalid && d.IsMarch)
            {
                PrepareOpening();
                End("invalid", invalidReasons.Count > 0 ? invalidReasons[0] : L.PrimaryInvalidReason);
                return;
            }
            if (d.IsMarch)
            {
                PrepareOpening();
                return;
            }
            EmitEvent(MakeStartEvent());
            EmitSample();
            nextSampleAt = cfg.sampleInterval;
            if (immediateInvalid)
            {
                End("invalid", invalidReasons.Count > 0 ? invalidReasons[0] : L.PrimaryInvalidReason);
            }
        }

        void SetupBuildings()
        {
            for (int i = 0; i < snap.buildings.Count; i++)
            {
                var db = L.buildings[i];
                if (!db.attackable) continue;
                attackableBuilding[i] = true;
                bMaxHp[i] = L.HpFor(db.b, db.kind);
                bHp[i] = bMaxHp[i];
                bAlive[i] = true;
                bRepairRemaining[i] = Math.Max(0, d.maxRepairPerBuilding);
                buildingsTotalAttackable++;
                if (db.kind == BuildingKind.Residence) residencesTotal++;
                else if (db.kind == BuildingKind.Shop) shopsTotal++;
                else if (db.kind == BuildingKind.OceanHeart)
                {
                    if (!heartBuilt) { heartBuilt = true; heartBuildingIndex = i; }
                    else warnings.Add("multiple_ocean_hearts:" + snap.buildings[i].id);
                }
            }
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
            houseSlotOfBuilding = new int[snap.buildings.Count];
            for (int i = 0; i < houseSlotOfBuilding.Length; i++) houseSlotOfBuilding[i] = -1;
            for (int i = 0; i < n; i++)
            {
                var h = houses[i];
                var b = h.b;
                b.popAllocated = alloc[i];
                b.popBasis = basis[i];
                houseSlotOfBuilding[h.buildingIndex] = i;
                houseBuildingOfSlot.Add(h.buildingIndex);
                houseAllocInfo.Add(new Dictionary<string, object>
                {
                    ["house"] = h.buildingIndex, ["id"] = b.id, ["uid"] = b.uid, ["baseId"] = b.baseId,
                    ["capacity"] = caps[i], ["pop"] = alloc[i], ["basis"] = basis[i],
                    ["entrance"] = h.entranceCell != null ? new List<object> { h.entranceCell[0], h.entranceCell[1] } : null,
                    ["entranceSource"] = h.entranceSource ?? "",
                    ["blocked"] = h.blockedReason ?? "",
                    ["routeDistance"] = Math.Round(h.routeDistance, 3)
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
                        ["reason"] = h.blockedReason, ["pop"] = alloc[i], ["adjacentRoads"] = h.adjacentRoads.Count
                    });
                    warnings.Add("blocked_house:" + h.b.id + ":" + h.blockedReason);
                }
            }
            L.ValidatePopulation(alloc);
        }

        static List<int> houseIndices(int n)
        {
            var l = new List<int>();
            for (int i = 0; i < n; i++) l.Add(i);
            return l;
        }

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
                rem--; k++;
            }
            while (rem < 0 && m > 0)
            {
                int idx = order[(k++) % m];
                if (allocOut[indices[idx]] > 0) { allocOut[indices[idx]]--; rem++; }
            }
        }

        void ValidateLayoutAfterPopulation()
        {
            invalidReasons.Clear();
            invalidReasons.AddRange(L.invalidReasons);
            int reachable = 0;
            for (int hi = 0; hi < L.houses.Count; hi++)
            {
                var h = L.houses[hi];
                int pop = (int)Math.Round(h.b.popAllocated);
                if (pop > 0 && h.blockedReason == null) reachable += pop;
            }
            reachableResidents = reachable;
            if (populationAllocated > 0 && reachable == 0 && !invalidReasons.Contains("no_reachable_residents"))
                invalidReasons.Add("no_reachable_residents");
            invalidLayout = invalidReasons.Count > 0;
            immediateInvalid = invalidReasons.Contains("no_targets") || invalidReasons.Contains("no_residents")
                || invalidReasons.Contains("no_reachable_residents");
            if (invalidLayout)
            {
                // house_without_road may exist; keep invalid. Physical simulation still runs unless immediate.
            }
        }

        public static List<int> houseIndicesFor(int n) { return houseIndices(n); }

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
            }
        }

        // ---------------- monsters & waves ----------------
        void SetupMonstersAndWaves()
        {
            var reachHouses = new List<DestroyHouse>();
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
            var byHouse = new Dictionary<int, List<Monster>>();
            int nextId = 1;
            foreach (var h in L.houses)
            {
                int pop = housePopInitial[h.buildingIndex];
                if (pop <= 0) continue;
                bool blocked = h.blockedReason != null;
                var list = new List<Monster>();
                byHouse[h.buildingIndex] = list;
                for (int s = 0; s < pop; s++)
                {
                    var m = MakeMonster(nextId++, h, s);
                    if (blocked)
                    {
                        m.state = "stranded";
                        m.finalState = "stranded";
                        m.resolved = false;
                        strandedList.Add(m);
                    }
                    monsters.Add(m);
                    list.Add(m);
                }
            }
            residentsTotal = monsters.Count;
            strandedResidents = strandedList.Count;
            var reachList = new List<Monster>();
            foreach (var h in reachHouses)
            {
                List<Monster> list;
                if (byHouse.TryGetValue(h.buildingIndex, out list)) reachList.AddRange(list);
            }
            reachableResidents = reachList.Count;
            int total = reachList.Count;
            int wc = total >= cfg.wave3Min ? 3 : (total >= cfg.wave2Min ? 2 : (total > 0 ? 1 : 0));
            var plans = new List<WavePlan>();
            if (d.IsMarch)
            {
                AssignWavesPerHouse(byHouse, plans);
                waves = plans.ToArray();
                houseOrder.Clear();
                for (int hi = 0; hi < L.houses.Count; hi++)
                {
                    int bi = L.houses[hi].buildingIndex;
                    if (housePopInitial[bi] > 0) houseOrder.Add(bi);
                }
                return;
            }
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
                int cursor = 0;
                for (int i = 0; i < wc; i++)
                {
                    int cnt = counts[i];
                    if (cnt <= 0) continue;
                    var plan = new WavePlan { index = plans.Count, count = cnt };
                    for (int j = 0; j < cnt && cursor < reachList.Count; j++)
                    {
                        var m = reachList[cursor++];
                        m.wave = plan.index;
                        plan.residentIds.Add(m.id);
                        if (!plan.houses.Contains(m.houseBuilding)) plan.houses.Add(m.houseBuilding);
                        if (houseWaveFirst[m.houseBuilding] < 0) houseWaveFirst[m.houseBuilding] = plan.index;
                    }
                    plans.Add(plan);
                }
                while (cursor < reachList.Count && plans.Count > 0)
                {
                    var m = reachList[cursor++];
                    var last = plans[plans.Count - 1];
                    m.wave = last.index;
                    last.residentIds.Add(m.id);
                    last.count++;
                    if (houseWaveFirst[m.houseBuilding] < 0) houseWaveFirst[m.houseBuilding] = last.index;
                }
            }
            waves = plans.ToArray();
            for (int i = 0; i < waves.Length; i++) waves[i].residentIds.Sort();
            houseOrder.Clear();
            for (int hi = 0; hi < L.houses.Count; hi++)
            {
                int bi = L.houses[hi].buildingIndex;
                if (housePopInitial[bi] > 0) houseOrder.Add(bi);
            }
        }

        Monster MakeMonster(int id, DestroyHouse h, int seq)
        {
            string[] profs = { "渔夫", "面包师", "花匠", "钟表匠", "裁缝", "旅人" };
            string[] hairs = { "深棕", "栗色", "灰白", "墨蓝", "亚麻" };
            string[] aprons = { "米白", "赭红", "靛蓝", "橄榄绿", "麦黄" };
            string[] hats = { "草帽", "头巾", "贝雷帽", "无" };
            uint seed = (uint)(h.b.uid * 2654435761u + h.buildingIndex * 40503 + seq * 97 + cfg.seed);
            var m = new Monster();
            m.id = id;
            m.houseBuilding = h.buildingIndex;
            m.houseSlot = houseSlotOfBuilding[h.buildingIndex];
            m.seqInHouse = seq;
            string prof = h.b.profession;
            if (string.IsNullOrEmpty(prof)) prof = profs[(int)(HashU(seed, 1) % (uint)profs.Length)];
            m.profession = prof;
            m.hair = hairs[(int)(HashU(seed, 2) % (uint)hairs.Length)];
            m.apron = aprons[(int)(HashU(seed, 3) % (uint)aprons.Length)];
            m.hat = hats[(int)(HashU(seed, 4) % (uint)hats.Length)];
            m.maxHp = cfg.baseHp;
            m.hp = cfg.baseHp;
            m.speedScale = 0.85 + 0.30 * Hash01(seed, 5);
            m.prepScale = 0.8 + 0.4 * Hash01(seed, 6);
            return m;
        }

        // ---------------- defense setup ----------------
        void SetupDefenses()
        {
            decos.Clear(); shops.Clear();
            var famActive = new Dictionary<string, int>();
            for (int i = 0; i < snap.buildings.Count; i++)
            {
                var b = snap.buildings[i];
                if (b.kind == BuildingKind.Decoration)
                {
                    string famOverride = string.IsNullOrEmpty(b.family) || b.family == "passive" ? null : b.family;
                    string fam = DefCatalog.DecorationFamily(string.IsNullOrEmpty(b.defId) ? b.baseId : b.defId, famOverride);
                    DefenseRule rule = RuleForDecoration(fam);
                    bool active = rule != null && rule.enabled;
                    if (active && cfg.capMaxActivePerFamily > 0)
                    {
                        int cnt; famActive.TryGetValue(fam, out cnt);
                        if (cnt >= cfg.capMaxActivePerFamily) active = false; else famActive[fam] = cnt + 1;
                    }
                    var dstate = new DecoState
                    {
                        buildingIndex = i, uid = b.uid, id = b.id, name = b.name,
                        styleId = string.IsNullOrEmpty(b.styleId) ? b.defId : b.styleId,
                        family = fam, rule = rule, active = active,
                        cx = b.x + b.w * 0.5, cy = b.y + b.h * 0.5,
                        nextFireAt = d.IsMarch ? 3.0 : cfg.openingSeconds
                    };
                    decos.Add(dstate);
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
                        family = fam, rule = rule, active = rule != null && rule.enabled,
                        cx = b.x + b.w * 0.5, cy = b.y + b.h * 0.5,
                        nextFireAt = cfg.openingSeconds
                    };
                    shops.Add(s);
                    shopStatByBuilding[i] = shops.Count - 1;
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
                case "shelter": return cfg.shelter;
                case "barrier": return cfg.barrier;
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

        void BuildCoverageGrid()
        {
            int n = L.W * L.H;
            cellCover = new byte[n];
            cellControl = new byte[n];
            foreach (var ds in decos)
            {
                if (!ds.active || ds.rule == null || !ds.rule.enabled) continue;
                double r = ds.rule.range;
                if (r <= 0) continue;
                bool control = ds.family == "tree" || ds.family == "angel";
                int x0 = Math.Max(0, (int)Math.Floor(ds.cx - r - 1));
                int x1 = Math.Min(L.W - 1, (int)Math.Ceiling(ds.cx + r + 1));
                int y0 = Math.Max(0, (int)Math.Floor(ds.cy - r - 1));
                int y1 = Math.Min(L.H - 1, (int)Math.Ceiling(ds.cy + r + 1));
                double r2 = r * r + 1e-9;
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        double dx = x + 0.5 - ds.cx, dy = y + 0.5 - ds.cy;
                        if (dx * dx + dy * dy > r2) continue;
                        int f = y * L.W + x;
                        cellCover[f] = 1;
                        if (control) cellControl[f] = 1;
                    }
            }
            BuildWardGrid();
        }

        // ---------------- helpers ----------------
        public static uint HashU(uint x, uint k)
        {
            uint h = x ^ (k * 0x9E3779B1u);
            h ^= h >> 16; h *= 0x7FEB352Du; h ^= h >> 15; h *= 0x846CA68Bu; h ^= h >> 16;
            return h;
        }
        public static double Hash01(uint x, uint k) { return (HashU(x, k) & 0xFFFFFF) / 16777216.0; }
        public double CellX(int flat) { return (flat % L.W) + 0.5; }
        public double CellY(int flat) { return (flat / L.W) + 0.5; }
        double FountainCX { get { return snap.fx + snap.fw * 0.5; } }
        double FountainCY { get { return snap.fy + snap.fh * 0.5; } }

        double DistToFountainRect(double x, double y)
        {
            double x0 = snap.fx, x1 = snap.fx + snap.fw, y0 = snap.fy, y1 = snap.fy + snap.fh;
            double dx = x < x0 ? x0 - x : (x > x1 ? x - x1 : 0);
            double dy = y < y0 ? y0 - y : (y > y1 ? y - y1 : 0);
            return Math.Sqrt(dx * dx + dy * dy);
        }

        public void PosOf(Monster m, double t, out double x, out double y)
        {
            if (m.moving && m.fromCell >= 0 && m.toCell >= 0)
            {
                double span = m.tMoveEnd - m.tMoveStart;
                double u = span <= 1e-9 ? 1 : (t - m.tMoveStart) / span;
                if (u < 0) u = 0; if (u > 1) u = 1;
                double fx = CellX(m.fromCell), fy = CellY(m.fromCell);
                double tx = CellX(m.toCell), ty = CellY(m.toCell);
                x = fx + (tx - fx) * u; y = fy + (ty - fy) * u;
                return;
            }
            if (m.cell >= 0) { x = CellX(m.cell); y = CellY(m.cell); return; }
            var h = L.houses[Math.Max(0, m.houseSlot)];
            var b = h.b;
            x = b.x + b.w * 0.5; y = b.y + b.h * 0.5;
        }

        public Dictionary<string, double> Stat(int buildingIndex)
        {
            Dictionary<string, double> dd;
            if (!statByBuilding.TryGetValue(buildingIndex, out dd))
            {
                dd = new Dictionary<string, double>();
                statByBuilding[buildingIndex] = dd;
            }
            return dd;
        }

        public void AddStat(int buildingIndex, string key, double v)
        {
            var dd = Stat(buildingIndex);
            double cur; dd.TryGetValue(key, out cur);
            dd[key] = cur + v;
        }

        public string DamageStage(double hp, double max)
        {
            if (hp <= 1e-9) return "ruin";
            double r = max <= 0 ? 0 : hp / max;
            if (r > d.stageDamaged + 1e-9) return "intact";
            if (r > d.stageCritical + 1e-9) return "damaged";
            return "critical";
        }

        public void Run()
        {
            RunToEnd();
        }

        public void AdvanceOneTick()
        {
            if (ended) return;
            if (d.IsMarch && !battleStarted) return;
            Tick();
            tick++;
        }

        public void RunToEnd()
        {
            if (d.IsMarch && !battleStarted && !ended) BeginBattle();
            if (ended) { FinalizeResult(); return; }
            long cap = (long)Math.Ceiling(cfg.maxDurationSeconds * cfg.fixedRate) + 5;
            while (!ended && tick < cap) AdvanceOneTick();
            if (!ended) End("timeout", "max_duration");
            FinalizeResult();
        }

        public void RequestKiraCast(double time)
        {
            // Day 10 forbids manual intervention in A.4.
            manualCastRequestsIgnored++;
        }

        public void EmitEvent(Dictionary<string, object> e)
        {
            e["eventId"] = nextEventId++;
            string ty = e.ContainsKey("type") ? Convert.ToString(e["type"]) : "";
            int c; eventCounts.TryGetValue(ty, out c); eventCounts[ty] = c + 1;
            events.Add(e);
        }

        public void EmitSample()
        {
            var s = new Dictionary<string, object>();
            s["t"] = Ev.Round(now);
            s["wave"] = CurrentWaveNumber();
            s["waveCount"] = waves.Length;
            s["counts"] = ComputeCounts();
            s["buildingsAlive"] = CountBuildingsAlive();
            s["buildingsTotal"] = buildingsTotalAttackable;
            s["kira"] = kiraState;
            if (d.IsMarch)
            {
                int raiders = 0, marching = 0, raiding = 0, fountainWait = 0, zoneRoad = 0, zonePlaza = 0, nearFountain = 0;
                var perCell = new Dictionary<int, int>();
                int maxAtCell = 0;
                double fcx = FountainCX, fcy = FountainCY;
                foreach (var m in monsters)
                {
                    if (m.resolved || m.state == "stranded" || !m.spawned) continue;
                    if (m.role == "raider") raiders++;
                    if (m.state == "fountain") { }
                    else if (m.targetBuilding >= 0) raiding++;
                    else if (m.fountainSlot >= 0) marching++;
                    else fountainWait++;
                    double x, y;
                    PosOf(m, now, out x, out y);
                    int cellKey = (int)Math.Floor(y) * L.W + (int)Math.Floor(x);
                    int cc; perCell.TryGetValue(cellKey, out cc); cc++; perCell[cellKey] = cc;
                    if (cc > maxAtCell) maxAtCell = cc;
                    if (L.isRoad[cellKey]) zoneRoad++; else zonePlaza++;
                    double dx = x - fcx, dy = y - fcy;
                    if (dx * dx + dy * dy <= 36.0) nearFountain++;
                }
                s["fountainHp"] = Ev.Round(Math.Max(0, fountainHp), 3);
                s["fountainStage"] = fountainStage;
                s["fountainAttackers"] = fountainAttackers;
                s["raiders"] = raiders; s["raiding"] = raiding; s["marching"] = marching; s["fountainWait"] = fountainWait;
                s["zoneRoad"] = zoneRoad; s["zonePlaza"] = zonePlaza; s["nearFountain"] = nearFountain; s["maxAtCell"] = maxAtCell;
                s["warded"] = CountWardedBuildingsAlive();
            }
            s["ended"] = ended;
            if (ended) s["outcome"] = outcome;
            samples.Add(s);
        }

        int CurrentWaveNumber()
        {
            int n = 0;
            for (int i = 0; i < waves.Length; i++) if (waves[i].started) n = i + 1;
            return n;
        }

        public Dictionary<string, object> ComputeCounts()
        {
            int total = 0, stranded = 0, notDeparted = 0, queued = 0, inTransit = 0, waiting = 0, attacking = 0, stuck = 0, dissipated = 0, rescued = 0;
            foreach (var m in monsters)
            {
                total++;
                if (m.state == "stranded") { stranded++; continue; }
                if (m.resolved)
                {
                    if (m.finalState == "rescued") rescued++; else dissipated++;
                    continue;
                }
                if (m.cell < 0)
                {
                    notDeparted++;
                    if (m.state == "door") queued++;
                }
                else if (m.state == "attacking") attacking++;
                else if (m.state == "stuck") { inTransit++; stuck++; }
                else
                {
                    inTransit++;
                    if (m.state == "waiting") waiting++;
                }
            }
            return new Dictionary<string, object>
            {
                ["total"] = total, ["notDeparted"] = notDeparted, ["queued"] = queued,
                ["inTransit"] = inTransit, ["waiting"] = waiting, ["stuck"] = stuck, ["attacking"] = attacking,
                ["dissipated"] = dissipated, ["rescued"] = rescued, ["stranded"] = stranded
            };
        }

        int CountBuildingsAlive()
        {
            int n = 0;
            foreach (int bi in L.attackable) if (bAlive[bi]) n++;
            return n;
        }

        int CountWardedBuildingsAlive()
        {
            int n = 0;
            if (bWardMult == null) return 0;
            foreach (int bi in L.attackable) if (bAlive[bi] && bWardMult[bi] < 1.0 - EPS) n++;
            return n;
        }

        int CountAttackableAliveExcluding(int exclude)
        {
            int n = 0;
            foreach (int bi in L.attackable) if (bi != exclude && bAlive[bi]) n++;
            return n;
        }

        void Inc(Dictionary<string, int> dict, string key)
        {
            int c; dict.TryGetValue(key, out c); dict[key] = c + 1;
        }
    }
}
