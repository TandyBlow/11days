using System;
using System.Collections.Generic;
using System.Globalization;

namespace Day10
{
    public partial class DestroySimulation
    {
        public Dictionary<string, object> summary;
        public Dictionary<string, object> diagnostics;
        public List<Dictionary<string, object>> decoInfo = new List<Dictionary<string, object>>();
        public List<Dictionary<string, object>> houseInfo = new List<Dictionary<string, object>>();
        public List<Dictionary<string, object>> buildingInfo = new List<Dictionary<string, object>>();
        public bool finalized = false;
        public int AttackableTotal { get { return buildingsTotalAttackable; } }

        public void FinalizeResult()
        {
            if (finalized) return;
            finalized = true;
            if (!ended) End("timeout", "max_duration");
            AnalyzeMovementSafety();
            AnalyzeReservationLeaks();
            AnalyzeProgressGaps();
            AnalyzeSimultaneousDestroy();
            AnalyzeCancels();
            BuildExportLists();
            diagnostics = BuildDiagnostics();
            summary = BuildSummary();
        }

        void AnalyzeMovementSafety()
        {
            wallClipViolations = 0;
            int n = L.W * L.H;
            foreach (var e in events)
            {
                string ty = e["type"] as string;
                if (ty == "move")
                {
                    var fc = e["fromCell"] as List<object>;
                    var tc = e["toCell"] as List<object>;
                    if (fc == null || tc == null || fc.Count < 2 || tc.Count < 2) { wallClipViolations++; continue; }
                    int fx = Convert.ToInt32(fc[0]), fy = Convert.ToInt32(fc[1]);
                    int tx = Convert.ToInt32(tc[0]), ty2 = Convert.ToInt32(tc[1]);
                    if (!L.In(fx, fy) || !L.In(tx, ty2)) { wallClipViolations++; continue; }
                    int ff = L.Flat(fx, fy), tf = L.Flat(tx, ty2);
                    if (!L.walkable[ff] || !L.walkable[tf]) { wallClipViolations++; continue; }
                    if (Math.Abs(fx - tx) + Math.Abs(fy - ty2) != 1) wallClipViolations++;
                }
                else if (ty == "windup")
                {
                    int bi = Convert.ToInt32(e["building"]);
                    var sc = e["slot"] as List<object>;
                    if (sc == null || sc.Count < 2 || bi < 0 || bi >= L.buildings.Count || !L.buildings[bi].attackable) { wallClipViolations++; continue; }
                    int sx = Convert.ToInt32(sc[0]), sy = Convert.ToInt32(sc[1]);
                    if (!L.In(sx, sy)) { wallClipViolations++; continue; }
                    int sf = L.Flat(sx, sy);
                    bool okSlot = false;
                    foreach (int s in L.buildings[bi].slots) if (s == sf) { okSlot = true; break; }
                    if (!okSlot || !L.isRoad[sf]) wallClipViolations++;
                }
                else if (ty == "spawn")
                {
                    int hidx = Convert.ToInt32(e["house"]);
                    var sc = e["cell"] as List<object>;
                    if (sc == null || sc.Count < 2 || hidx < 0 || hidx >= L.buildings.Count) { wallClipViolations++; continue; }
                    int sx = Convert.ToInt32(sc[0]), sy = Convert.ToInt32(sc[1]);
                    if (!L.In(sx, sy)) { wallClipViolations++; continue; }
                    int sf = L.Flat(sx, sy);
                    if (d.IsMarch)
                    {
                        if (!L.walkable[sf] || !(L.isRoad[sf] || L.plazaWalk[sf])) wallClipViolations++;
                    }
                    else
                    {
                        var h = L.houses[houseSlotOfBuilding[hidx]];
                        if (h.entranceFlat != sf || !L.isRoad[sf]) wallClipViolations++;
                    }
                }
            }
            foreach (var m in monsters)
                if (m.cell >= 0 && !L.walkable[m.cell]) wallClipViolations++;
        }

        void AnalyzeReservationLeaks()
        {
            reservationLeaks = 0;
            leakKinds.Clear();
            foreach (int bi in L.attackable)
            {
                var db = L.buildings[bi];
                int owned = 0;
                foreach (int s in db.slots)
                {
                    int oid = slotOwner[s];
                    if (oid < 0) continue;
                    if (oid <= 0 || oid > monsters.Count) { reservationLeaks++; Inc(leakKinds, "slotBadOwner"); continue; }
                    var m = monsters[oid - 1];
                    if (m.targetBuilding != bi) continue; // shared road cell owned by another building's attacker
                    owned++;
                    if (!bAlive[bi] || m.resolved || m.targetSlot != s) { reservationLeaks++; Inc(leakKinds, "slotOwnerMismatch"); }
                }
                int expect = 0;
                foreach (var m in monsters)
                    if (!m.resolved && m.state != "stranded" && m.targetBuilding == bi) expect++;
                if (owned != expect) { reservationLeaks += Math.Abs(owned - expect); Inc(leakKinds, "ownedVsExpect"); }
                if (bReserved[bi] != expect) { reservationLeaks++; Inc(leakKinds, "bReservedVsExpect"); }
                if ((!bAlive[bi] && bReserved[bi] != 0) || bReserved[bi] < 0) { reservationLeaks++; Inc(leakKinds, "deadOrNegativeReserved"); }
                if (bReserved[bi] > db.maxAttackers) { reservationLeaks++; Inc(leakKinds, "overMaxAttackers"); }
            }
            foreach (var m in monsters)
            {
                if (m.resolved || m.targetBuilding < 0) continue;
                if (m.targetBuilding >= L.buildings.Count || !bAlive[m.targetBuilding]) { reservationLeaks++; Inc(leakKinds, "monsterDeadTarget"); continue; }
                if (m.targetSlot < 0 || m.targetSlot >= L.W * L.H || slotOwner[m.targetSlot] != m.id) { reservationLeaks++; Inc(leakKinds, "monsterSlotMismatch"); }
            }
        }
        public Dictionary<string, int> leakKinds = new Dictionary<string, int>();

        void AnalyzeProgressGaps()
        {
            // Progress gaps are measured over wave-active intervals with visible action events.
            maxProgressGapSeconds = 0; progressGapsOver15 = 0;
            var progTypes = new HashSet<string> { "building_hit", "building_destroyed", "rescue", "dissipate", "spawn", "target", "slot", "wave", "shop", "ocean_heart_destroyed" };
            var pt = new List<double>();
            foreach (var e in events)
            {
                string ty = e["type"] as string;
                if (!progTypes.Contains(ty)) continue;
                double et = Convert.ToDouble(e["t"], CultureInfo.InvariantCulture);
                if (et > 0 && et < now - 1e-9) pt.Add(et);
            }
            pt.Sort();
            for (int wi = 0; wi < waves.Length; wi++)
            {
                if (!waves[wi].started) continue;
                double ws = waves[wi].startAt;
                double we = waves[wi].endAt >= 0 ? waves[wi].endAt : now;
                if (we > now) we = now;
                if (we <= ws) continue;
                double prev = ws;
                int bi = 0;
                while (bi < pt.Count && pt[bi] < ws - 1e-9) bi++;
                for (; bi < pt.Count && pt[bi] <= we + 1e-9; bi++)
                {
                    double gap = pt[bi] - prev;
                    if (gap > maxProgressGapSeconds) maxProgressGapSeconds = gap;
                    if (gap > 15.0 + 1e-9) progressGapsOver15++;
                    prev = pt[bi];
                }
                double tail = we - prev;
                if (tail > maxProgressGapSeconds) maxProgressGapSeconds = tail;
                if (tail > 15.0 + 1e-9) progressGapsOver15++;
            }
            maxProgressGapSeconds = Math.Round(maxProgressGapSeconds, 3);
            // endgame-only gaps (after the deterministic no-more-eliminations proof point)
            endgameMaxGapSeconds = 0; endgameGapsOver15 = 0;
            if (endgameStart >= 0)
            {
                var eg = new List<double>();
                eg.Add(endgameStart);
                var egTypes = new HashSet<string> { "building_hit", "building_destroyed", "ocean_heart_destroyed", "move", "target", "slot", "spawn", "rescue", "dissipate" };
                foreach (var e in events)
                {
                    string ty = e["type"] as string;
                    if (!egTypes.Contains(ty)) continue;
                    double et = Convert.ToDouble(e["t"], CultureInfo.InvariantCulture);
                    if (et >= endgameStart - 1e-9 && et < now - 1e-9) eg.Add(et);
                }
                eg.Add(now);
                eg.Sort();
                for (int i = 1; i < eg.Count; i++)
                {
                    double gap = eg[i] - eg[i - 1];
                    if (gap > endgameMaxGapSeconds) endgameMaxGapSeconds = gap;
                    if (gap > 15.0 + 1e-9) endgameGapsOver15++;
                }
                endgameMaxGapSeconds = Math.Round(endgameMaxGapSeconds, 3);
            }
        }

        void AnalyzeCancels()
        {
            cancelTargetDestroyed = 0;
            foreach (var e in events)
            {
                if ((e["type"] as string) != "cancel") continue;
                if ((e["reason"] as string) == "target_destroyed") cancelTargetDestroyed++;
            }
        }

        void AnalyzeSimultaneousDestroy()
        {
            simultaneousDestroyEvents = 0;
            var seen = new Dictionary<string, int>();
            foreach (var e in events)
            {
                if ((e["type"] as string) != "building_destroyed") continue;
                string key = Convert.ToString(e["t"], CultureInfo.InvariantCulture);
                int c; seen.TryGetValue(key, out c); seen[key] = c + 1;
            }
            foreach (var kv in seen) if (kv.Value > 1) simultaneousDestroyEvents += kv.Value - 1;
        }

        void BuildExportLists()
        {
            decoInfo.Clear(); houseInfo.Clear(); buildingInfo.Clear();
            foreach (var ds in decos)
            {
                var b = snap.buildings[ds.buildingIndex];
                var st = Stat(ds.buildingIndex);
                decoInfo.Add(new Dictionary<string, object>
                {
                    ["building"] = ds.buildingIndex, ["kind"] = "deco", ["id"] = ds.id, ["name"] = ds.name,
                    ["styleId"] = ds.styleId, ["defId"] = b.defId, ["family"] = ds.family, ["active"] = ds.active,
                    ["destroyed"] = false, ["state"] = ds.active ? (ds.lastTriggerAt >= 0 ? "triggered" : "idle") : "no_skill",
                    ["x"] = b.x, ["y"] = b.y, ["w"] = b.w, ["h"] = b.h, ["cx"] = Ev.Round(ds.cx), ["cy"] = Ev.Round(ds.cy),
                    ["triggers"] = RoundStat(st, "triggers"), ["damage"] = RoundStat(st, "damage"), ["kills"] = RoundStat(st, "kills"),
                    ["rescues"] = RoundStat(st, "rescues"), ["shieldCancels"] = RoundStat(st, "shieldCancels"),
                    ["slowed"] = RoundStat(st, "slowed"), ["wardSaved"] = RoundStat(st, "wardSaved"),
                    ["rule"] = ds.rule == null ? null : RuleJson(ds.rule)
                });
            }
            foreach (var s in shops)
            {
                var b = snap.buildings[s.buildingIndex];
                var st = Stat(s.buildingIndex);
                decoInfo.Add(new Dictionary<string, object>
                {
                    ["building"] = s.buildingIndex, ["kind"] = "shop", ["id"] = s.id, ["name"] = s.name,
                    ["styleId"] = s.styleId, ["defId"] = b.defId, ["family"] = s.family, ["active"] = s.active,
                    ["destroyed"] = s.destroyed,
                    ["state"] = s.destroyed ? "destroyed" : (s.active ? (s.lastTriggerAt >= 0 ? "triggered" : "idle") : "no_skill"),
                    ["x"] = b.x, ["y"] = b.y, ["w"] = b.w, ["h"] = b.h, ["cx"] = Ev.Round(s.cx), ["cy"] = Ev.Round(s.cy),
                    ["triggers"] = RoundStat(st, "triggers"), ["heals"] = RoundStat(st, "heals"), ["rescues"] = RoundStat(st, "rescues"),
                    ["hastedTargets"] = RoundStat(st, "hastedTargets"), ["slowed"] = RoundStat(st, "slowed"),
                    ["rule"] = s.rule == null ? null : RuleJson(s.rule)
                });
            }
            for (int hi = 0; hi < L.houses.Count; hi++)
            {
                var h = L.houses[hi];
                int bi = h.buildingIndex;
                var st = Stat(bi);
                houseInfo.Add(new Dictionary<string, object>
                {
                    ["house"] = bi, ["id"] = h.b.id, ["uid"] = h.b.uid, ["name"] = h.b.name, ["baseId"] = h.b.baseId,
                    ["capacity"] = h.b.capacity, ["pop"] = housePopInitial[bi], ["basis"] = h.b.popBasis ?? "",
                    ["entrance"] = h.entranceCell != null ? new List<object> { h.entranceCell[0], h.entranceCell[1] } : null,
                    ["entranceSource"] = h.entranceSource ?? "", ["blocked"] = h.blockedReason ?? "",
                    ["adjacentRoads"] = h.adjacentRoads.Count, ["routeDistance"] = Ev.Round(h.routeDistance, 3),
                    ["destroyedAt"] = bDestroyedAt[bi] >= 0 ? Ev.Round(bDestroyedAt[bi], 3) : null,
                    ["hp"] = Ev.Round(bHp[bi], 3), ["hpMax"] = Ev.Round(bMaxHp[bi], 3), ["damageStage"] = bStage[bi],
                    ["hitsTaken"] = bHitsTaken[bi], ["hitsDealt"] = bHitsDealt[bi],
                    ["rescued"] = RoundStat(st, "rescued", 0), ["dissipated"] = RoundStat(st, "dissipated", 0),
                    ["infectedAt"] = houseInfectedAt[bi] >= 0 ? Ev.Round(houseInfectedAt[bi], 3) : null,
                    ["emptyAt"] = houseEmptyAt[bi] >= 0 ? Ev.Round(houseEmptyAt[bi], 3) : null,
                    ["finalState"] = houseState[bi]
                });
            }
            foreach (int bi in L.attackable)
            {
                var b = snap.buildings[bi];
                var db = L.buildings[bi];
                buildingInfo.Add(new Dictionary<string, object>
                {
                    ["building"] = bi, ["uid"] = b.uid, ["id"] = b.id, ["name"] = b.name, ["kind"] = KindName(db.kind),
                    ["buildingTypeId"] = string.IsNullOrEmpty(b.baseId) ? b.defId : b.baseId,
                    ["styleId"] = string.IsNullOrEmpty(b.styleId) ? b.defId : b.styleId,
                    ["rotation"] = b.rot, ["x"] = b.x, ["y"] = b.y, ["w"] = b.w, ["h"] = b.h,
                    ["alive"] = bAlive[bi], ["hp"] = Ev.Round(bHp[bi], 3), ["hpMax"] = Ev.Round(bMaxHp[bi], 3),
                    ["damageStage"] = bStage[bi],
                    ["hitsTaken"] = bHitsTaken[bi], ["hitsDealt"] = bHitsDealt[bi],
                    ["destroyedAt"] = bDestroyedAt[bi] >= 0 ? Ev.Round(bDestroyedAt[bi], 3) : null,
                    ["destroyedBy"] = bDestroyedBy[bi],
                    ["maxAttackers"] = db.maxAttackers, ["slots"] = SlotsJson(db.slots),
                    ["reserved"] = bReserved[bi],
                    ["repairRemaining"] = Ev.Round(bRepairRemaining[bi], 3)
                });
            }
        }

        static double RoundStat(Dictionary<string, double> st, string k, double fallback = 0)
        {
            double v; return st.TryGetValue(k, out v) ? Math.Round(v, 3) : fallback;
        }

        public Dictionary<string, object> BuildSummary()
        {
            int alive = CountBuildingsAlive();
            int unresolved = 0;
            foreach (var m in monsters) if (!m.resolved && m.state != "stranded" && m.state != "stuck") unresolved++;
            int stuck = 0; foreach (var m in monsters) if (!m.resolved && m.state == "stuck") stuck++;
            double rescueRatio = residentsTotal > 0 ? Math.Round((double)rescuedCount / residentsTotal, 6) : 0;
            double dissipationRatio = residentsTotal > 0 ? Math.Round((double)dissipatedCount / residentsTotal, 6) : 0;
            double lossRate = buildingsTotalAttackable > 0 ? Math.Round((double)buildingsDestroyed / buildingsTotalAttackable, 6) : 0;
            var perWave = new List<object>();
            foreach (var w in waves)
            {
                perWave.Add(new Dictionary<string, object>
                {
                    ["wave"] = w.index + 1, ["count"] = w.count, ["houses"] = new List<object>(w.houses.ConvertAll(x => (object)x)),
                    ["started"] = w.started, ["startAt"] = w.started ? Ev.Round(w.startAt, 3) : null,
                    ["endAt"] = w.endAt >= 0 ? Ev.Round(w.endAt, 3) : null,
                    ["duration"] = w.endAt >= 0 && w.started ? Ev.Round(w.endAt - w.startAt, 3) : null,
                    ["spawned"] = w.spawned, ["dissipated"] = w.dissipated, ["rescued"] = w.rescued, ["stranded"] = w.stranded,
                    ["attacks"] = w.attacks, ["damage"] = Ev.Round(w.damage, 3),
                    ["remaining"] = w.count - w.dissipated - w.rescued - w.stranded
                });
            }
            var perHouse = new List<object>();
            foreach (var hd in houseInfo) perHouse.Add(hd);
            int decLamp = 0, decTree = 0, decFlower = 0, decAngel = 0, decShelter = 0, decBarrier = 0, decPassive = 0;
            int shSupply = 0, shPurify = 0, shHaste = 0, shSlow = 0, shNone = 0;
            var catDeco = new Dictionary<string, double>();
            var catShop = new Dictionary<string, double>();
            foreach (var ds in decos)
            {
                if (ds.family == "lamp") decLamp++; else if (ds.family == "tree") decTree++;
                else if (ds.family == "flowerbed") decFlower++; else if (ds.family == "angel") decAngel++;
                else if (ds.family == "shelter") decShelter++; else if (ds.family == "barrier") decBarrier++;
                else decPassive++;
                AccumulateStats(Stat(ds.buildingIndex), catDeco);
            }
            foreach (var sh in shops)
            {
                if (sh.family == "bakery") shSupply++; else if (sh.family == "flower_shop") shPurify++;
                else if (sh.family == "cafe") shHaste++; else if (sh.family == "clock_shop") shSlow++;
                else shNone++;
                AccumulateStats(Stat(sh.buildingIndex), catShop);
            }
            var perCategory = new List<object>
            {
                new Dictionary<string, object>
                {
                    ["category"] = "住宅", ["total"] = residencesTotal, ["destroyed"] = residencesDestroyed,
                    ["alive"] = residencesTotal - residencesDestroyed,
                    ["residents"] = residentsTotal, ["spawned"] = totalSpawned,
                    ["dissipated"] = dissipatedCount, ["rescued"] = rescuedCount, ["stranded"] = strandedResidents
                },
                new Dictionary<string, object>
                {
                    ["category"] = "装饰", ["buildings"] = decos.Count, ["destroyed"] = 0,
                    ["lamp"] = decLamp, ["tree"] = decTree, ["flowerbed"] = decFlower, ["angel"] = decAngel,
                    ["shelter"] = decShelter, ["barrier"] = decBarrier, ["passive"] = decPassive,
                    ["damage"] = RoundDict(catDeco, "damage"), ["kills"] = RoundDict(catDeco, "kills"),
                    ["rescues"] = RoundDict(catDeco, "rescues"), ["triggers"] = RoundDict(catDeco, "triggers"),
                    ["shieldCancels"] = RoundDict(catDeco, "shieldCancels"), ["slowed"] = RoundDict(catDeco, "slowed"),
                    ["wardSaved"] = RoundDict(catDeco, "wardSaved")
                },
                new Dictionary<string, object>
                {
                    ["category"] = "商店", ["total"] = shopsTotal, ["buildings"] = shops.Count, ["destroyed"] = shopsDestroyed,
                    ["supply"] = shSupply, ["purify"] = shPurify, ["haste"] = shHaste, ["slow"] = shSlow, ["passive"] = shNone,
                    ["heals"] = RoundDict(catShop, "heals"), ["rescues"] = RoundDict(catShop, "rescues"),
                    ["triggers"] = RoundDict(catShop, "triggers"), ["slowed"] = RoundDict(catShop, "slowed"),
                    ["hastedTargets"] = RoundDict(catShop, "hastedTargets")
                },
                new Dictionary<string, object>
                {
                    ["category"] = "海洋之心", ["built"] = heartBuilt, ["alive"] = heartBuilt && !heartDestroyed,
                    ["destroyed"] = heartDestroyed,
                    ["hp"] = heartBuildingIndex >= 0 ? Ev.Round(bHp[heartBuildingIndex], 3) : null,
                    ["hpMax"] = heartBuildingIndex >= 0 ? Ev.Round(bMaxHp[heartBuildingIndex], 3) : null,
                    ["destroyedAt"] = heartBuildingIndex >= 0 && bDestroyedAt[heartBuildingIndex] >= 0 ? Ev.Round(bDestroyedAt[heartBuildingIndex], 3) : null
                },
                new Dictionary<string, object>
                {
                    ["category"] = "琪拉", ["casts"] = kiraCasts, ["rescued"] = kiraRescued,
                    ["state"] = kiraState, ["manualIgnored"] = manualCastRequestsIgnored
                }
            };
            var perDecoShop = new List<object>();
            foreach (var di in decoInfo)
            {
                perDecoShop.Add(new Dictionary<string, object>
                {
                    ["building"] = di["building"], ["id"] = di["id"], ["name"] = di["name"], ["styleId"] = di["styleId"],
                    ["family"] = di["family"], ["kind"] = di["kind"], ["active"] = di["active"], ["destroyed"] = di["destroyed"],
                    ["triggers"] = di["triggers"], ["damage"] = di.ContainsKey("damage") ? di["damage"] : 0,
                    ["kills"] = di.ContainsKey("kills") ? di["kills"] : 0, ["rescues"] = di.ContainsKey("rescues") ? di["rescues"] : 0,
                    ["heals"] = di.ContainsKey("heals") ? di["heals"] : 0,
                    ["hastedTargets"] = di.ContainsKey("hastedTargets") ? di["hastedTargets"] : 0,
                    ["slowed"] = di.ContainsKey("slowed") ? di["slowed"] : 0,
                    ["shieldCancels"] = di.ContainsKey("shieldCancels") ? di["shieldCancels"] : 0,
                    ["wardSaved"] = di.ContainsKey("wardSaved") ? di["wardSaved"] : 0,
                    ["ruleRange"] = RuleRangeOf(di["rule"])
                });
            }
            var anomalies = new List<string>();
            anomalies.AddRange(warnings);
            anomalies.AddRange(L.warnings);
            if (invalidLayout) anomalies.Add("invalid_layout:" + string.Join(";", invalidReasons));
            if (rawOutcome == "timeout") anomalies.Add("timeout_reached");
            if (rawOutcome == "stalled") anomalies.Add("stalled:" + outcomeReason);
            if (stuck > 0) anomalies.Add("stuck_monsters:" + stuck);
            if (deadlockResets > 0) anomalies.Add("deadlock_resets:" + deadlockResets);
            if (wallClipViolations > 0) anomalies.Add("wall_clip_violations:" + wallClipViolations);
            if (reservationLeaks > 0) anomalies.Add("reservation_leaks:" + reservationLeaks);
            if (populationUnassigned > 0) anomalies.Add("population_unassigned:" + populationUnassigned);
            if (manualCastRequestsIgnored > 0) anomalies.Add("manual_cast_requests_ignored:" + manualCastRequestsIgnored);
            foreach (var bi in L.noRoadBuildings) anomalies.Add("building_without_road:" + snap.buildings[bi].id);
            foreach (var kv in stallCounts) anomalies.Add("stall:" + kv.Key + ":" + kv.Value);
            int sumStates = resolvedCount() + unresolved + stuck + strandedResidents;
            bool conservationOk = sumStates == residentsTotal;
            if (!conservationOk) anomalies.Add("conservation_failed:" + sumStates + "/" + residentsTotal);

            var s = new Dictionary<string, object>
            {
                ["schema"] = "day10-summary-a4-1",
                ["battleMode"] = d.IsMarch ? "march" : "destroy",
                ["fountainHp"] = d.IsMarch ? (object)Ev.Round(Math.Max(0, fountainHp), 3) : null,
                ["fountainHpMax"] = d.IsMarch ? (object)Ev.Round(fountainMaxHp, 3) : null,
                ["fountainStage"] = d.IsMarch ? fountainStage : null,
                ["fountainDestroyed"] = d.IsMarch && fountainDestroyed,
                ["fountainDamageTaken"] = d.IsMarch ? (object)Ev.Round(fountainDamageTaken, 3) : null,
                ["dawnSeconds"] = d.IsMarch ? (object)d.dawnSeconds : null,
                ["fountainAttackersMax"] = maxFountainAttackersSeen,
                ["provokes"] = provokes, ["angerRaids"] = angerRaids, ["raidStarts"] = raidStarts,
                ["raidReasons"] = DictIntJson(raidReasons),
                ["wardedBuildings"] = CountWardedBuildingsAlive(),
                ["outcome"] = outcome ?? "none", ["ending"] = ending ?? "none",
                ["endingP1"] = endingP1 ?? "none", ["endingNg"] = endingNg ?? "none",
                ["rawOutcome"] = rawOutcome ?? "", ["rawEndingP1"] = MapRawEnding(rawOutcome ?? "", false),
                ["rawEndingNg"] = MapRawEnding(rawOutcome ?? "", true),
                ["invalid"] = invalidLayout, ["invalidReasons"] = new List<object>(invalidReasons.ConvertAll(x => (object)x)),
                ["outcomeReason"] = outcomeReason ?? "",
                ["strategy"] = d.StrategyChar.ToString(), ["skipOwnHouse"] = d.SkipHome, ["seed"] = cfg.seed, ["ngPlus"] = cfg.endingNgPlus,
                ["durationSeconds"] = Ev.Round(now, 3), ["rawDurationSeconds"] = Ev.Round(now, 3),
                ["endTick"] = endTick,
                ["endgameStart"] = endgameStart >= 0 ? Ev.Round(endgameStart, 3) : null,
                ["endgameVerified"] = endgameVerified,
                ["endgameRemainingMonsters"] = endgameRemainingMonsters,
                ["watchSecondsAuto"] = Ev.Round(watchSecondsAuto, 3),
                ["watchSecondsCompressed"] = Ev.Round(watchSecondsCompressed, 3),
                ["maxProgressGapSeconds"] = maxProgressGapSeconds, ["progressGapsOver15"] = progressGapsOver15,
                ["endgameMaxGapSeconds"] = endgameMaxGapSeconds, ["endgameGapsOver15"] = endgameGapsOver15,
                ["cancelTargetDestroyed"] = cancelTargetDestroyed,
                ["maxAttackersOnOneBuilding"] = maxAttackersOnOneBuilding,
                ["maxStunStreakMs"] = maxStunStreakMs, ["maxPauseStreakMs"] = maxPauseStreakMs,
                ["residentsTotal"] = residentsTotal, ["reachableResidents"] = reachableResidents, ["strandedResidents"] = strandedResidents,
                ["strandedDuringBattle"] = strandedDuringBattle,
                ["totalSpawned"] = totalSpawned, ["rescued"] = rescuedCount, ["dissipated"] = dissipatedCount,
                ["unresolved"] = unresolved, ["stuck"] = stuck,
                ["rescueRatio"] = rescueRatio, ["dissipationRatio"] = dissipationRatio,
                ["dissipatedByCause"] = DictIntJson(dissipatedByCause), ["rescuedByCause"] = DictIntJson(rescuedByCause),
                ["buildingsTotal"] = buildingsTotalAttackable, ["buildingsDestroyed"] = buildingsDestroyed,
                ["buildingsSurvived"] = alive, ["buildingLossRate"] = lossRate,
                ["residencesTotal"] = residencesTotal, ["residencesDestroyed"] = residencesDestroyed,
                ["shopsTotal"] = shopsTotal, ["shopsDestroyed"] = shopsDestroyed,
                ["heartBuilt"] = heartBuilt, ["heartDestroyed"] = heartDestroyed, ["heartAlive"] = heartBuilt && !heartDestroyed,
                ["heartBuildingIndex"] = heartBuildingIndex,
                ["heartHp"] = heartBuildingIndex >= 0 ? Ev.Round(bHp[heartBuildingIndex], 3) : null,
                ["heartHpMax"] = heartBuildingIndex >= 0 ? Ev.Round(bMaxHp[heartBuildingIndex], 3) : null,
                ["attacksLanded"] = attacksLanded, ["damageDealt"] = Ev.Round(damageDealt, 3), ["windups"] = windups,
                ["retargets"] = retargets, ["queueWaits"] = queueWaits, ["deadlockResets"] = deadlockResets,
                ["stuckCount"] = stuck, ["maxSimultaneousAttackers"] = maxSimultaneousAttackers,
                ["kiraCasts"] = kiraCasts, ["kiraRescued"] = kiraRescued,
                ["repairTotal"] = Ev.Round(repairTotal, 3), ["buildingRepairs"] = buildingRepairs,
                ["manualCastRequestsIgnored"] = manualCastRequestsIgnored,
                ["wallClipViolations"] = wallClipViolations, ["reservationLeaks"] = reservationLeaks,
                ["simultaneousDestroyEvents"] = simultaneousDestroyEvents, ["conservationOk"] = conservationOk,
                ["marksFootprints"] = ActiveMarks("foot"), ["marksBlood"] = ActiveMarks("blood"),
                ["marksAsh"] = ActiveMarks("ash"), ["marksRelics"] = ActiveMarks("relic"), ["markEvictions"] = markEvictions,
                ["populationRequested"] = populationRequested, ["populationAllocated"] = populationAllocated,
                ["populationUnassigned"] = populationUnassigned, ["populationBasis"] = populationBasis ?? "",
                ["blockedHouses"] = blockedHousesInfo.Count,
                ["anomalies"] = new List<object>(anomalies.ConvertAll(x => (object)x)),
                ["perWave"] = perWave, ["perHouse"] = perHouse, ["perCategory"] = perCategory, ["perDecoShop"] = perDecoShop
            };
            return s;
        }

        static object RuleRangeOf(object ruleObj)
        {
            var rd = ruleObj as Dictionary<string, object>;
            if (rd == null) return null;
            object v; return rd.TryGetValue("range", out v) ? v : null;
        }

        int resolvedCount()
        {
            int n = 0;
            foreach (var m in monsters) if (m.resolved) n++;
            return n;
        }

        static void AccumulateStats(Dictionary<string, double> src, Dictionary<string, double> dst)
        {
            foreach (var kv in src) { double c; dst.TryGetValue(kv.Key, out c); dst[kv.Key] = c + kv.Value; }
        }

        static double RoundDict(Dictionary<string, double> d, string k)
        {
            double v; d.TryGetValue(k, out v); return Math.Round(v, 3);
        }

        static Dictionary<string, object> DictIntJson(Dictionary<string, int> src)
        {
            var d = new Dictionary<string, object>();
            foreach (var kv in src) d[kv.Key] = kv.Value;
            return d;
        }

        static Dictionary<string, object> StringIntDict(Dictionary<string, int> src)
        {
            var d = new Dictionary<string, object>();
            foreach (var kv in src) d[kv.Key] = kv.Value;
            return d;
        }

        public static Dictionary<string, object> RuleJson(DefenseRule r)
        {
            return new Dictionary<string, object>
            {
                ["enabled"] = r.enabled, ["range"] = r.range, ["damage"] = r.damage, ["interval"] = r.interval,
                ["stunSeconds"] = r.stunSeconds, ["maxTargets"] = r.maxTargets, ["rescueCount"] = r.rescueCount,
                ["shieldSeconds"] = r.shieldSeconds, ["slowMult"] = r.slowMult, ["heal"] = r.heal,
                ["durationSeconds"] = r.durationSeconds, ["intervalScale"] = r.intervalScale,
                ["requireFountainInRange"] = r.requireFountainInRange, ["family"] = r.family,
                ["wardMult"] = r.wardMult
            };
        }

        Dictionary<string, object> BuildDiagnostics()
        {
            var counts = ComputeCounts();
            int total = Convert.ToInt32(counts["total"]);
            int sumParts = Convert.ToInt32(counts["notDeparted"]) + Convert.ToInt32(counts["inTransit"]) + Convert.ToInt32(counts["attacking"])
                + Convert.ToInt32(counts["dissipated"]) + Convert.ToInt32(counts["rescued"]) + Convert.ToInt32(counts["stranded"]);
            var layout = new Dictionary<string, object>
            {
                ["width"] = L.W, ["height"] = L.H,
                ["plazaSource"] = L.baseL.plazaSource,
                ["sharedComponent"] = L.sharedComp, ["componentCount"] = L.compCount,
                ["invalidReasons"] = new List<object>(invalidReasons.ConvertAll(x => (object)x)),
                ["warnings"] = new List<object>(L.warnings.ConvertAll(x => (object)x)),
                ["noRoadBuildings"] = new List<object>(L.noRoadBuildings.ConvertAll(x => (object)x)),
                ["attackable"] = L.attackable.Count, ["houses"] = L.houses.Count,
                ["isolatedRoadCells"] = L.warnings.FindAll(w => w.StartsWith("isolated_road_cells")).Count
            };
            var unresolvedList = new List<object>();
            foreach (var m in monsters)
            {
                if (m.resolved || m.state == "stranded" || unresolvedList.Count >= 60) continue;
                unresolvedList.Add(new Dictionary<string, object>
                {
                    ["id"] = m.id, ["state"] = m.state, ["cell"] = m.cell >= 0 ? (object)new List<object> { L.X(m.cell), L.Y(m.cell) } : null,
                    ["moving"] = m.moving, ["countsInOcc"] = m.countsInOcc, ["target"] = m.targetBuilding,
                    ["slot"] = m.targetSlot >= 0 ? (object)new List<object> { L.X(m.targetSlot), L.Y(m.targetSlot) } : null,
                    ["waitingFor"] = m.waitingForTarget, ["waitRetryAt"] = Ev.Round(m.waitRetryAt), ["blockedSince"] = Ev.Round(m.blockedSince)
                });
            }
            return new Dictionary<string, object>
            {
                ["unresolvedMonsters"] = unresolvedList,
                ["warnings"] = new List<object>(warnings.ConvertAll(x => (object)x)),
                ["layout"] = layout,
                ["blockedHouses"] = blockedHousesInfo.ConvertAll(x => (object)x),
                ["houseAlloc"] = houseAllocInfo.ConvertAll(x => (object)x),
                ["population"] = new Dictionary<string, object>
                {
                    ["requested"] = populationRequested, ["allocated"] = populationAllocated,
                    ["unassigned"] = populationUnassigned, ["basis"] = populationBasis, ["clamped"] = populationClamped
                },
                ["stallCounts"] = StringIntDict(stallCounts),
                ["retargetReasons"] = StringIntDict(retargetReasons),
                ["leakKinds"] = StringIntDict(leakKinds),
                ["eventCounts"] = StringIntDict(eventCounts),
                ["conservation"] = new Dictionary<string, object>
                {
                    ["total"] = total, ["sumOfStates"] = sumParts, ["ok"] = total == sumParts,
                    ["notDeparted"] = counts["notDeparted"], ["queued"] = counts["queued"], ["inTransit"] = counts["inTransit"],
                    ["waiting"] = counts["waiting"], ["stuck"] = counts["stuck"], ["attacking"] = counts["attacking"],
                    ["dissipated"] = counts["dissipated"], ["rescued"] = counts["rescued"], ["stranded"] = counts["stranded"]
                },
                ["safety"] = new Dictionary<string, object>
                {
                    ["wallClipViolations"] = wallClipViolations, ["reservationLeaks"] = reservationLeaks,
                    ["stuck"] = stuckCount, ["deadlockResets"] = deadlockResets,
                    ["simultaneousDestroyEvents"] = simultaneousDestroyEvents,
                    ["manualCastRequestsIgnored"] = manualCastRequestsIgnored
                },
                ["progress"] = new Dictionary<string, object>
                {
                    ["maxGapSeconds"] = maxProgressGapSeconds, ["gapsOver15"] = progressGapsOver15,
                    ["endgameMaxGapSeconds"] = endgameMaxGapSeconds, ["endgameGapsOver15"] = endgameGapsOver15,
                    ["cancelTargetDestroyed"] = cancelTargetDestroyed,
                    ["maxStunStreakMs"] = maxStunStreakMs, ["maxPauseStreakMs"] = maxPauseStreakMs,
                    ["maxSimultaneousAttackers"] = maxSimultaneousAttackers
                },
                ["endgame"] = new Dictionary<string, object>
                {
                    ["start"] = endgameStart >= 0 ? Ev.Round(endgameStart, 3) : null,
                    ["verified"] = endgameVerified, ["remainingMonsters"] = endgameRemainingMonsters,
                    ["watchSecondsAuto"] = Ev.Round(watchSecondsAuto, 3),
                    ["watchSecondsCompressed"] = Ev.Round(watchSecondsCompressed, 3),
                    ["autoSpeed"] = d.endgameAutoSpeed, ["compressGap"] = d.endgameCompressGap
                },
                ["marks"] = new Dictionary<string, object>
                {
                    ["enabled"] = cfg.marksEnabled, ["footprints"] = ActiveMarks("foot"), ["blood"] = ActiveMarks("blood"),
                    ["ash"] = ActiveMarks("ash"), ["relics"] = ActiveMarks("relic"), ["evictions"] = markEvictions
                }
            };
        }

        // ---------------- json ----------------
        public Dictionary<string, object> SnapshotJson()
        {
            var bList = new List<object>();
            foreach (var b in snap.buildings)
            {
                string kind = string.IsNullOrEmpty(b.kindRaw) ? KindName(b.kind) : b.kindRaw;
                var bd = new Dictionary<string, object>
                {
                    ["id"] = b.id, ["uid"] = b.uid, ["defId"] = b.defId, ["baseId"] = b.baseId, ["styleId"] = b.styleId,
                    ["kind"] = kind, ["name"] = b.name, ["x"] = b.x, ["y"] = b.y, ["w"] = b.w, ["h"] = b.h,
                    ["rot"] = b.rot, ["isTrue"] = b.isTrue, ["capacity"] = b.capacity,
                    ["pop"] = (int)Math.Round(b.popAllocated), ["popBasis"] = b.popBasis ?? ""
                };
                if (b.entranceCell != null) bd["entranceCell"] = new List<object> { b.entranceCell[0], b.entranceCell[1] };
                if (!string.IsNullOrEmpty(b.entranceSource)) bd["entranceSource"] = b.entranceSource;
                if (!string.IsNullOrEmpty(b.profession)) bd["profession"] = b.profession;
                if (!string.IsNullOrEmpty(b.family)) bd["family"] = b.family;
                if (!string.IsNullOrEmpty(b.sprite)) bd["sprite"] = b.sprite;
                bList.Add(bd);
            }
            var rle = new List<object>();
            if (snap.terrain != null)
            {
                int i = 0;
                while (i < snap.terrain.Length)
                {
                    byte c = snap.terrain[i];
                    int j = i + 1;
                    while (j < snap.terrain.Length && snap.terrain[j] == c) j++;
                    rle.Add(new List<object> { (int)c, j - i });
                    i = j;
                }
            }
            var d = new Dictionary<string, object>
            {
                ["schema"] = snap.schema, ["id"] = snap.id, ["title"] = snap.title, ["note"] = snap.note,
                ["source"] = snap.source, ["seed"] = snap.seed, ["width"] = snap.width, ["height"] = snap.height,
                ["grid"] = snap.grid.ToJson(),
                ["terrain"] = new Dictionary<string, object> { ["rle"] = rle },
                ["fountain"] = new Dictionary<string, object> { ["id"] = snap.fountainId, ["x"] = snap.fx, ["y"] = snap.fy, ["w"] = snap.fw, ["h"] = snap.fh },
                ["plaza"] = new Dictionary<string, object> { ["source"] = snap.plazaSource, ["cells"] = CellsJson(snap.plazaCellsFlat, snap.width) },
                ["plazaKeepOut"] = new Dictionary<string, object> { ["cells"] = CellsJson(snap.keepOutCellsFlat, snap.width) },
                ["hasHeartOfSea"] = snap.hasHeartOfSea,
                ["buildings"] = bList
            };
            if (snap.populationTotal.HasValue) d["populationTotal"] = snap.populationTotal.Value;
            return d;
        }

        static List<object> CellsJson(List<int> cells, int W)
        {
            var l = new List<object>();
            if (cells == null || W <= 0) return l;
            foreach (int f in cells) l.Add(new List<object> { f % W, f / W });
            return l;
        }

        List<object> CellsJson(List<int> cells) { return CellsJson(cells, L.W); }

        public Dictionary<string, object> ConfigJson()
        {
            var baseCfg = new Dictionary<string, object>
            {
                ["schema"] = Day10Config.Schema,
                ["mode"] = d.IsMarch ? "march" : "destroy",
                ["battle"] = new Dictionary<string, object> { ["mode"] = d.IsMarch ? "march" : "destroy" },
                ["destruction"] = DestructionJson(),
                ["sim"] = new Dictionary<string, object>
                {
                    ["fixedRate"] = cfg.fixedRate, ["seed"] = cfg.seed, ["maxDurationSeconds"] = cfg.maxDurationSeconds,
                    ["openingSeconds"] = cfg.openingSeconds, ["sampleInterval"] = cfg.sampleInterval, ["onsetJitter"] = cfg.onsetJitter
                },
                ["waves"] = new Dictionary<string, object>
                {
                    ["gapSeconds"] = cfg.waveGapSeconds, ["min3"] = cfg.wave3Min, ["min2"] = cfg.wave2Min,
                    ["weights3"] = new List<object> { cfg.weights3[0], cfg.weights3[1], cfg.weights3[2] },
                    ["weights2"] = new List<object> { cfg.weights2[0], cfg.weights2[1] }
                },
                ["population"] = new Dictionary<string, object>
                {
                    ["legacyClamp"] = cfg.legacyPopulationClamp, ["legacyMin"] = cfg.legacyMin, ["legacyMax"] = cfg.legacyMax
                },
                ["resident"] = new Dictionary<string, object>
                {
                    ["walkSpeed"] = cfg.walkSpeed, ["ashSeconds"] = cfg.ashSeconds, ["onsetSeconds"] = cfg.onsetSeconds,
                    ["exitInterval"] = cfg.exitInterval, ["exitBatchSize"] = cfg.exitBatchSize, ["staggerSeconds"] = cfg.staggerSeconds,
                    ["windupSeconds"] = cfg.windupSeconds, ["attackInterval"] = cfg.attackInterval, ["attackDamage"] = cfg.attackDamage,
                    ["baseHp"] = cfg.baseHp, ["stallRecomputeSeconds"] = cfg.stallRecomputeSeconds, ["cellCapacity"] = cfg.cellCapacity,
                    ["stunImmunitySeconds"] = cfg.stunImmunitySeconds
                },
                ["defense"] = new Dictionary<string, object>
                {
                    ["lamp"] = RuleJson(cfg.lamp), ["tree"] = RuleJson(cfg.tree), ["flowerbed"] = RuleJson(cfg.flowerbed), ["angel"] = RuleJson(cfg.angel),
                    ["shelter"] = RuleJson(cfg.shelter), ["barrier"] = RuleJson(cfg.barrier),
                    ["caps"] = new Dictionary<string, object>
                    {
                        ["maxSlow"] = cfg.capMaxSlow, ["minHasteIntervalScale"] = cfg.capMinHasteIntervalScale,
                        ["maxHealsPerSecond"] = cfg.capMaxHealsPerSecond, ["maxShieldStack"] = cfg.capMaxShieldStack,
                        ["sameFamilyHitCooldown"] = cfg.capSameFamilyHitCooldown,
                        ["maxRescuesPerSecond"] = cfg.capMaxRescuesPerSecond,
                        ["shieldReapplySeconds"] = cfg.capShieldReapplySeconds,
                        ["maxActivePerFamily"] = cfg.capMaxActivePerFamily
                    }
                },
                ["shops"] = new Dictionary<string, object>
                {
                    ["bakery"] = RuleJson(cfg.shopSupply), ["flower_shop"] = RuleJson(cfg.shopPurify),
                    ["cafe"] = RuleJson(cfg.shopHaste), ["clock_shop"] = RuleJson(cfg.shopSlow)
                },
                ["kira"] = new Dictionary<string, object>
                {
                    ["enabled"] = cfg.kiraHolyFireEnabled, ["autoCast"] = cfg.kiraAutoCast,
                    ["maxRescueTargets"] = cfg.kiraMaxRescueTargets, ["cleanseDust"] = cfg.kiraCleanseDust,
                    ["activeButtonEnabled"] = false, ["kindleSeconds"] = cfg.kiraKindleSeconds,
                    ["waveKindleSeconds"] = cfg.kiraWaveKindleSeconds, ["radius"] = cfg.kiraRadius,
                    ["cooldown"] = cfg.kiraCooldown, ["castSeconds"] = cfg.kiraCastSeconds, ["exhaustSeconds"] = cfg.kiraExhaustSeconds
                },
                ["marks"] = new Dictionary<string, object>
                {
                    ["enabled"] = cfg.marksEnabled, ["maxFootprintsPerCell"] = cfg.maxFootprintsPerCell,
                    ["maxBloodPerCell"] = cfg.maxBloodPerCell, ["maxAshPerCell"] = cfg.maxAshPerCell,
                    ["maxRelics"] = cfg.maxRelics, ["relicChance"] = cfg.relicChance, ["relicMinSpacing"] = cfg.relicMinSpacing
                },
                ["ending"] = new Dictionary<string, object>
                {
                    ["ngPlus"] = cfg.endingNgPlus, ["scheme"] = "a4_destroy"
                }
            };
            return baseCfg;
        }

        Dictionary<string, object> DestructionJson()
        {
            var hp = new Dictionary<string, object>();
            foreach (var kv in d.hpByBaseId) hp[kv.Key] = kv.Value;
            return new Dictionary<string, object>
            {
                ["strategy"] = d.StrategyChar.ToString(), ["skipOwnHouse"] = d.SkipHome,
                ["slotCapacity"] = d.slotCapacity,
                ["maxAttackersResidence"] = d.maxAttackersResidence, ["maxAttackersShop"] = d.maxAttackersShop, ["maxAttackersHeart"] = d.maxAttackersHeart,
                ["queuePatienceSeconds"] = d.queuePatienceSeconds, ["retargetSeconds"] = d.retargetSeconds,
                ["heartDiscoveryRadius"] = d.heartDiscoveryRadius, ["heartThreatWeight"] = d.heartThreatWeight,
                ["supportShopThreatWeight"] = d.supportShopThreatWeight, ["passiveShopThreatWeight"] = d.passiveShopThreatWeight,
                ["homeThreatWeight"] = d.homeThreatWeight, ["maxRepairPerBuilding"] = d.maxRepairPerBuilding,
                ["stageDamaged"] = d.stageDamaged, ["stageCritical"] = d.stageCritical,
                ["hpResidenceSmall"] = d.hpResidenceSmall, ["hpResidenceMedium"] = d.hpResidenceMedium,
                ["hpResidenceLarge"] = d.hpResidenceLarge, ["hpResidenceHuge"] = d.hpResidenceHuge,
                ["hpShopSmall"] = d.hpShopSmall, ["hpShopMedium"] = d.hpShopMedium, ["hpShopLarge"] = d.hpShopLarge,
                ["hpOceanHeart"] = d.hpOceanHeart, ["hpByBaseId"] = hp,
                ["plazaWalkable"] = d.plazaWalkable, ["deadlockSeconds"] = d.deadlockSeconds,
                ["stallSeconds"] = d.stallSeconds, ["endgameDetect"] = d.endgameDetect,
                ["endgameAutoSpeed"] = d.endgameAutoSpeed, ["endgameCompressGap"] = d.endgameCompressGap,
                ["emitPaths"] = d.emitPaths, ["ngPlus"] = cfg.endingNgPlus,
                ["battleMode"] = d.battleMode, ["raidFraction"] = d.raidFraction, ["raidHits"] = d.raidHits,
                ["provokeHits"] = d.provokeHits, ["raidRadius"] = d.raidRadius, ["raidRetrySeconds"] = d.raidRetrySeconds,
                ["provokeEnabled"] = d.provokeEnabled, ["provokeFraction"] = d.provokeFraction, ["provokeRadius"] = d.provokeRadius,
                ["angerEnabled"] = d.angerEnabled, ["angerSeconds"] = d.angerSeconds, ["slotSpacing"] = d.slotSpacing,
                ["maxFountainAttackers"] = d.maxFountainAttackers, ["reactionMaxSeconds"] = d.reactionMaxSeconds,
                ["fountainDamage"] = d.fountainDamage, ["openingSpreadCells"] = d.openingSpreadCells,
                ["dawnSeconds"] = d.dawnSeconds
            };
        }

        public Dictionary<string, object> LayoutJson()
        {
            var roads = new List<int>();
            var plazaWalk = new List<int>();
            var plazaGround = new List<int>();
            var fountain = new List<int>();
            for (int f = 0; f < L.W * L.H; f++)
            {
                if (L.isRoad[f]) roads.Add(f);
                if (L.plazaWalk[f]) plazaWalk.Add(f);
                if (L.plazaGround[f]) plazaGround.Add(f);
                if (L.isFountain[f]) fountain.Add(f);
            }
            var bList = new List<object>();
            foreach (int bi in L.attackable)
            {
                var b = snap.buildings[bi];
                var db = L.buildings[bi];
                bList.Add(new Dictionary<string, object>
                {
                    ["building"] = bi, ["uid"] = b.uid, ["id"] = b.id, ["kind"] = KindName(db.kind),
                    ["x"] = b.x, ["y"] = b.y, ["w"] = b.w, ["h"] = b.h,
                    ["hpMax"] = bMaxHp[bi], ["maxAttackers"] = db.maxAttackers, ["slots"] = SlotsJson(db.slots)
                });
            }
            var hList = new List<object>();
            foreach (var h in L.houses)
            {
                hList.Add(new Dictionary<string, object>
                {
                    ["house"] = h.buildingIndex, ["id"] = h.b.id,
                    ["entrance"] = h.entranceCell != null ? new List<object> { h.entranceCell[0], h.entranceCell[1] } : null,
                    ["entranceSource"] = h.entranceSource ?? "", ["blocked"] = h.blockedReason ?? "",
                    ["adjacentRoads"] = h.adjacentRoads.Count, ["routeDistance"] = Ev.Round(h.routeDistance, 3)
                });
            }
            return new Dictionary<string, object>
            {
                ["width"] = L.W, ["height"] = L.H,
                ["plazaSource"] = L.baseL.plazaSource,
                ["roads"] = CellsJson(roads), ["plazaWalk"] = CellsJson(plazaWalk), ["plazaGround"] = CellsJson(plazaGround),
                ["fountainCells"] = CellsJson(fountain),
                ["fountainSlots"] = CellsJson(new List<int>(L.fountainSlots)),
                ["sharedComponent"] = L.sharedComp, ["componentCount"] = L.compCount,
                ["invalidReasons"] = new List<object>(invalidReasons.ConvertAll(x => (object)x)),
                ["warnings"] = new List<object>(L.warnings.ConvertAll(x => (object)x)),
                ["attackable"] = bList, ["houses"] = hList
            };
        }

        public Dictionary<string, object> ResultJson()
        {
            if (!finalized) FinalizeResult();
            return new Dictionary<string, object>
            {
                ["schema"] = "day10-result-a4-1",
                ["eventSchema"] = EventSchema,
                ["battleMode"] = d.IsMarch ? "march" : "destroy",
                ["scenario"] = SnapshotJson(),
                ["config"] = ConfigJson(),
                ["layout"] = LayoutJson(),
                ["events"] = new List<object>(events.ConvertAll(x => (object)x)),
                ["samples"] = new List<object>(samples.ConvertAll(x => (object)x)),
                ["summary"] = summary,
                ["diagnostics"] = diagnostics,
                ["decoInfo"] = new List<object>(decoInfo.ConvertAll(x => (object)x)),
                ["buildingInfo"] = new List<object>(buildingInfo.ConvertAll(x => (object)x)),
                ["houseInfo"] = new List<object>(houseInfo.ConvertAll(x => (object)x))
            };
        }

        public string ResultJsonString(bool pretty = false)
        {
            if (!finalized) FinalizeResult();
            return Json.Write(ResultJson(), pretty);
        }
    }
}
