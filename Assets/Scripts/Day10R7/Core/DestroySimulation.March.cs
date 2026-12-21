using System;
using System.Collections.Generic;

namespace Day10
{
    // R10 march mode: opening/battle separation, residents march to the fountain, raid along the way.
    public partial class DestroySimulation
    {
        public bool battleStarted = false;
        public bool marchPrepared = false;
        public double fountainHp = 0, fountainMaxHp = 0;
        public string fountainStage = "intact";
        public bool fountainDestroyed = false;
        public int[] fountainSlotOwner;
        public int[] bWardDeco;
        public double[] bWardMult;
        public int fountainAttackers = 0, maxFountainAttackersSeen = 0;
        public int provokes = 0, angerRaids = 0, raidStarts = 0;
        public double fountainDamageTaken = 0;
        public Dictionary<string, int> raidReasons = new Dictionary<string, int>();
        List<Monster> stagedWave1 = new List<Monster>();
        int[] fountainFieldDist;
        int[] fountainFieldStep;
        bool fountainFieldDirty = true;

        void RecomputeFountainField()
        {
            fountainFieldDirty = false;
            L.EnsureFountain();
            int n = L.W * L.H;
            if (fountainFieldDist == null) { fountainFieldDist = new int[n]; fountainFieldStep = new int[n]; }
            for (int i = 0; i < n; i++) { fountainFieldDist[i] = -1; fountainFieldStep[i] = -1; }
            var q = new Queue<int>();
            foreach (int s in L.fountainSlots)
            {
                if (fountainSlotOwner[s] >= 0) continue;
                fountainFieldDist[s] = 0; q.Enqueue(s);
            }
            while (q.Count > 0)
            {
                int cur = q.Dequeue();
                int x = L.X(cur), y = L.Y(cur);
                for (int k = 0; k < 4; k++)
                {
                    int nx = x + L.dirX[k], ny = y + L.dirY[k];
                    if (!L.In(nx, ny)) continue;
                    int j = L.Flat(nx, ny);
                    if (!L.walkable[j] || fountainSlotOwner[j] >= 0 || fountainFieldDist[j] >= 0 || L.fountainDist[j] < 0) continue;
                    fountainFieldDist[j] = fountainFieldDist[cur] + 1;
                    fountainFieldStep[j] = cur;
                    q.Enqueue(j);
                }
            }
        }

        // ---------------- opening / battle handover ----------------
        public void PrepareOpening()
        {
            if (!d.IsMarch || marchPrepared) return;
            marchPrepared = true;
            fountainMaxHp = Math.Max(1, cfg.fountainMaxDurability);
            fountainHp = fountainMaxHp;
            fountainStage = "intact";
            fountainDestroyed = false;
            fountainSlotOwner = new int[L.W * L.H];
            for (int i = 0; i < fountainSlotOwner.Length; i++) fountainSlotOwner[i] = -1;
            stagedWave1.Clear();
            if (waves.Length == 0) return;
            var p = waves[0];
            // round-robin per house: every house gets its nearest free cells before anyone spills
            var perHouse = new SortedDictionary<int, Queue<Monster>>();
            foreach (int mid in p.residentIds)
            {
                var mm = monsters[mid - 1];
                if (mm.state == "stranded") continue;
                Queue<Monster> qq;
                if (!perHouse.TryGetValue(mm.houseBuilding, out qq)) { qq = new Queue<Monster>(); perHouse[mm.houseBuilding] = qq; }
                qq.Enqueue(mm);
            }
            int remaining = p.residentIds.Count;
            bool progress = true;
            while (remaining > 0 && progress)
            {
                progress = false;
                foreach (var kv in perHouse)
                {
                    if (kv.Value.Count == 0) continue;
                    var m = kv.Value.Dequeue();
                    remaining--;
                    int cell = FindOpeningCell(m);
                    if (cell < 0) continue;
                    PlaceOpeningMonster(m, cell);
                    progress = true;
                }
            }
            p.spawned = stagedWave1.Count;
            totalSpawned = stagedWave1.Count;
            p.started = false;
        }

        void PlaceOpeningMonster(Monster m, int cell)
        {
            m.cell = cell;
            m.spawned = true;
            m.prebattle = true;
            m.state = "idle";
            m.zone = L.isRoad[cell] ? "road" : "plaza";
            m.fromCell = -1; m.toCell = -1; m.moving = false;
            m.countsInOcc = true;
            occ[cell] += 1.0; occupant[cell] = m.id;
            m.reactAt = Hash01((uint)(cfg.seed * 131 + m.id * 17 + 5), 7) * d.reactionMaxSeconds;
            m.role = Hash01((uint)(cfg.seed * 57 + m.id * 31 + 11), 13) < d.raidFraction ? "raider" : "march";
            m.raidHitsLeft = d.raidHits;
            m.raidCooldownUntil = m.reactAt + 6.0 + 7.0 * Hash01((uint)(cfg.seed * 29 + m.id * 7 + 3), 19);
            m.fountainSlot = -1;
            m.nextFountainWindupAt = 0;
            stagedWave1.Add(m);
            int bi = m.houseBuilding;
            housePopRemaining[bi] = Math.Max(0, housePopRemaining[bi] - 1);
            if (houseState[bi] != "empty")
            {
                string ns = housePopRemaining[bi] <= 0 ? "empty" : "exiting";
                houseState[bi] = ns;
                if (houseInfectedAt[bi] < 0) houseInfectedAt[bi] = 0;
                if (ns == "empty" && houseEmptyAt[bi] < 0) houseEmptyAt[bi] = 0;
            }
        }

        public void BeginBattle()
        {
            if (!d.IsMarch || battleStarted) return;
            if (!marchPrepared) PrepareOpening();
            battleStarted = true;
            tick = 0; now = 0; endTick = -1;
            nextWaveIndex = 0;
            if (waves.Length > 0) { waves[0].started = true; waves[0].startAt = 0; nextWaveIndex = 1; }
            EmitEvent(MakeStartEvent());
            if (waves.Length > 0)
            {
                var p = waves[0];
                var we = Ev.Make("wave", 0);
                we["wave"] = 1; we["total"] = waves.Length; we["count"] = p.count;
                we["houses"] = new List<object>(p.houses.ConvertAll(x => (object)x));
                EmitEvent(we);
                for (int i = 0; i < stagedWave1.Count; i++) EmitStagedSpawn(stagedWave1[i], 0);
                if (waves.Length == 1 && cfg.kiraHolyFireEnabled && cfg.kiraAutoCast) ScheduleKiraLastWave(0);
            }
            EmitSample();
            nextSampleAt = cfg.sampleInterval;
        }

        void EmitStagedSpawn(Monster m, double t)
        {
            var e = Ev.Make("spawn", t);
            e["id"] = m.id; e["house"] = m.houseBuilding; e["wave"] = m.wave + 1;
            e["cell"] = new List<object> { L.X(m.cell), L.Y(m.cell) };
            e["pos"] = new List<object> { Ev.Round(CellX(m.cell)), Ev.Round(CellY(m.cell)) };
            e["hp"] = m.hp;
            e["prebattle"] = true;
            e["variant"] = new Dictionary<string, object>
            {
                ["profession"] = m.profession, ["hair"] = m.hair, ["apron"] = m.apron, ["hat"] = m.hat
            };
            EmitEvent(e);
        }

        int FindOpeningCell(Monster m)
        {
            if (m.houseSlot < 0 || m.houseSlot >= L.houses.Count) return -1;
            int start = L.houses[m.houseSlot].entranceFlat;
            if (start < 0) return -1;
            int n = L.W * L.H;
            int[] dist = new int[n];
            for (int i = 0; i < n; i++) dist[i] = -1;
            var q = new Queue<int>();
            dist[start] = 0; q.Enqueue(start);
            int spread = d.openingSpreadCells;
            while (q.Count > 0)
            {
                int cur = q.Dequeue();
                int dd = dist[cur];
                if (occ[cur] + EPS < cellCap && L.isRoad[cur] && (L.fountainSlots.Length == 0 || L.fountainDist[cur] != 0)) return cur;
                if (dd >= spread) continue;
                int x = L.X(cur), y = L.Y(cur);
                for (int k = 0; k < 4; k++)
                {
                    int nx = x + L.dirX[k], ny = y + L.dirY[k];
                    if (!L.In(nx, ny)) continue;
                    int j = L.Flat(nx, ny);
                    if (!L.walkable[j] || dist[j] >= 0) continue;
                    dist[j] = dd + 1; q.Enqueue(j);
                }
            }
            // dense house: continue beyond the preferred spread
            bool[] seen = new bool[n];
            seen[start] = true;
            q.Enqueue(start);
            while (q.Count > 0)
            {
                int cur = q.Dequeue();
                if (cur != start && occ[cur] + EPS < cellCap && L.isRoad[cur] && (L.fountainSlots.Length == 0 || L.fountainDist[cur] != 0)) return cur;
                int x = L.X(cur), y = L.Y(cur);
                for (int k = 0; k < 4; k++)
                {
                    int nx = x + L.dirX[k], ny = y + L.dirY[k];
                    if (!L.In(nx, ny)) continue;
                    int j = L.Flat(nx, ny);
                    if (!L.walkable[j] || seen[j]) continue;
                    seen[j] = true; q.Enqueue(j);
                }
            }
            return -1;
        }

        // Per-house wave split: every house sends residents in every wave proportionally.
        void AssignWavesPerHouse(Dictionary<int, List<Monster>> byHouse, List<WavePlan> plans)
        {
            var reachHouses = new List<DestroyHouse>();
            foreach (var h in L.houses)
            {
                int pop = housePopInitial[h.buildingIndex];
                if (pop <= 0 || h.blockedReason != null) continue;
                reachHouses.Add(h);
            }
            reachHouses.Sort((a, b) =>
            {
                int c = a.routeDistance.CompareTo(b.routeDistance);
                if (c != 0) return c;
                return a.buildingIndex.CompareTo(b.buildingIndex);
            });
            int total = 0;
            foreach (var h in reachHouses) total += housePopInitial[h.buildingIndex];
            if (total <= 0) return;
            int wc = total >= cfg.wave3Min ? 3 : (total >= cfg.wave2Min ? 2 : 1);
            double[] weights = wc == 3 ? cfg.weights3 : (wc == 2 ? cfg.weights2 : new[] { 1.0 });
            double wsum = 0;
            for (int i = 0; i < wc; i++) wsum += Math.Max(0, weights[i]);
            if (wsum <= 0) wsum = 1;
            for (int i = 0; i < wc; i++) plans.Add(new WavePlan { index = i });
            foreach (var h in reachHouses)
            {
                List<Monster> list;
                if (!byHouse.TryGetValue(h.buildingIndex, out list) || list.Count == 0) continue;
                int p = list.Count;
                var counts = new int[wc];
                var frac = new double[wc];
                int assigned = 0;
                for (int i = 0; i < wc; i++)
                {
                    double exact = p * Math.Max(0, weights[i]) / wsum;
                    counts[i] = (int)Math.Floor(exact + 1e-9);
                    frac[i] = exact - counts[i];
                    assigned += counts[i];
                }
                int rem = p - assigned;
                var order = new List<int>();
                for (int i = 0; i < wc; i++) order.Add(i);
                order.Sort((a, b) => { int c = frac[b].CompareTo(frac[a]); return c != 0 ? c : a.CompareTo(b); });
                int k = 0;
                while (rem > 0) { counts[order[k % wc]]++; rem--; k++; }
                int cursor = 0;
                for (int w = 0; w < wc; w++)
                {
                    var plan = plans[w];
                    for (int j = 0; j < counts[w] && cursor < list.Count; j++)
                    {
                        var m = list[cursor++];
                        m.wave = w;
                        plan.residentIds.Add(m.id); plan.count++;
                        if (!plan.houses.Contains(m.houseBuilding)) plan.houses.Add(m.houseBuilding);
                        if (houseWaveFirst[m.houseBuilding] < 0) houseWaveFirst[m.houseBuilding] = w;
                    }
                }
                while (cursor < list.Count)
                {
                    var m = list[cursor++];
                    var last = plans[wc - 1];
                    m.wave = wc - 1;
                    last.residentIds.Add(m.id); last.count++;
                    if (!last.houses.Contains(m.houseBuilding)) last.houses.Add(m.houseBuilding);
                    if (houseWaveFirst[m.houseBuilding] < 0) houseWaveFirst[m.houseBuilding] = wc - 1;
                }
            }
            foreach (var p in plans) p.residentIds.Sort();
        }

        // ---------------- march step ----------------
        void MarchStep(Monster m, double t)
        {
            if (m.resolved || m.state == "stranded" || m.cell < 0 || m.moving) return;
            if (m.state == "idle")
            {
                if (t + EPS < m.reactAt) return;
                m.prebattle = false;
                m.state = "waiting";
            }
            if (m.state == "attacking")
            {
                if (m.targetBuilding < 0 || !bAlive[m.targetBuilding])
                {
                    CancelWindup(m, "target_destroyed", t);
                    ReleaseTarget(m);
                    m.state = "waiting";
                    ClearTransit(m);
                    m.waitRetryAt = t;
                }
                return;
            }
            if (m.state == "fountain" || m.state == "stuck") return;
            if (m.targetBuilding >= 0 && (!bAlive[m.targetBuilding] || m.targetSlot < 0 || slotOwner[m.targetSlot] != m.id))
            {
                ReleaseTarget(m);
                m.state = "waiting";
            }
            if (m.pendingProvoke && m.targetBuilding < 0)
            {
                m.pendingProvoke = false;
                TryStartRaid(m, t, "provoke", m.provokeDeco);
            }
            if (m.targetBuilding < 0)
            {
                if (m.role == "raider" && m.raidHitsLeft > 0 && t + EPS >= m.raidCooldownUntil)
                {
                    TryStartRaid(m, t, "raid", -1);
                }
                else if (m.role == "raider" && m.raidHitsLeft <= 0)
                {
                    m.role = "march";
                    m.raidHitsLeft = d.raidHits;
                }
            }
            if (m.targetBuilding >= 0) { MarchMoveToTarget(m, t); return; }
            MarchMoveToFountain(m, t);
        }

        void MarchMoveToTarget(Monster m, double t)
        {
            if (m.cell == m.targetSlot) { ArriveSlot(m, t); return; }
            if (!m.countsInOcc && occ[m.cell] + EPS < cellCap)
            {
                occ[m.cell] += 1.0; occupant[m.cell] = m.id; m.countsInOcc = true;
            }
            int next = NextPathCell(m);
            if (next < 0)
            {
                if (!Repath(m, t))
                {
                    ReleaseTarget(m);
                    m.state = "waiting";
                    m.waitRetryAt = t + cfg.stallRecomputeSeconds;
                    return;
                }
                next = NextPathCell(m);
                if (next < 0) return;
            }
            if (occ[next] + EPS < cellCap)
            {
                m.blockedSince = -1; m.waitRetryAt = -1;
                if (m.state == "waiting") { var u = Ev.Make("unstall", t); u["id"] = m.id; EmitEvent(u); }
                StartMove(m, next, t);
                return;
            }
            if (m.blockedSince < 0) m.blockedSince = t;
            m.waitRetryAt = t + cfg.stallRecomputeSeconds;
            StallWait(m, "cell_full", t);
            if (t - m.blockedSince > d.stallSeconds)
            {
                ReleaseTarget(m);
                m.moving = false;
                m.blockedSince = -1;
                m.state = "waiting";
                if (m.role == "raider") { m.raidCooldownUntil = t + d.raidRetrySeconds; m.raidHitsLeft = d.raidHits; }
                else m.raidHitsLeft = 0;
            }
        }

        void MarchMoveToFountain(Monster m, double t)
        {
            if (fountainDestroyed) return;
            L.EnsureFountain();
            if (L.fountainDist[m.cell] < 0 && L.fountainSlots.Length > 0)
            {
                Strand(m, "no_fountain_route", t);
                return;
            }
            int cur = m.cell;
            if (fountainFieldDist == null) RecomputeFountainField();
            int fd = fountainFieldDist[cur];
            if (fd == 0)
            {
                if (fountainSlotOwner[cur] < 0)
                {
                    fountainSlotOwner[cur] = m.id;
                    m.fountainSlot = cur;
                    fountainFieldDirty = true;
                    ArriveFountain(m, t);
                }
                else
                {
                    m.state = "waiting";
                    m.waitRetryAt = t + 0.25;
                }
                return;
            }
            // flow down the dynamic distance field (only free slots are sources)
            int next = -1, fallback = -1;
            int fx = L.X(cur), fy = L.Y(cur);
            if (fd > 0)
            {
                int preferred = fountainFieldStep[cur];
                if (preferred >= 0 && L.walkable[preferred] && fountainFieldDist[preferred] == fd - 1) fallback = preferred;
                for (int pass = 0; pass < 5 && next < 0; pass++)
                {
                    int cand = -1;
                    if (pass == 0) cand = fallback;
                    else
                    {
                        int k = pass - 1;
                        int nx = fx + L.dirX[k], ny = fy + L.dirY[k];
                        if (L.In(nx, ny))
                        {
                            int j = L.Flat(nx, ny);
                            if (L.walkable[j] && fountainFieldDist[j] == fd - 1) cand = j;
                        }
                    }
                    if (cand < 0) continue;
                    if (fallback < 0) fallback = cand;
                    if (occ[cand] + EPS < cellCap) next = cand;
                }
            }
            if (next < 0) next = fallback;
            if (next >= 0 && occ[next] + EPS < cellCap)
            {
                m.blockedSince = -1; m.waitRetryAt = -1;
                if (m.state == "waiting") { var u = Ev.Make("unstall", t); u["id"] = m.id; EmitEvent(u); }
                StartMove(m, next, t);
                return;
            }
            // next cell full: allow swap with a neighbour heading back toward us
            if (next >= 0)
            {
                int oid = occupant[next];
                if (oid > 0 && oid <= monsters.Count)
                {
                    var o = monsters[oid - 1];
                    if (!o.resolved && !o.moving && o.cell == next && o.countsInOcc && (o.state == "moving" || o.state == "waiting") && o.targetBuilding < 0
                        && o.state != "fountain" && fountainFieldDist[next] == fd + 1 && fountainFieldStep[next] == m.cell)
                    {
                        m.blockedSince = -1; o.blockedSince = -1; m.waitRetryAt = -1; o.waitRetryAt = -1;
                        int mFrom = m.cell;
                        StartMove(m, next, t);
                        StartMove(o, mFrom, t);
                        return;
                    }
                }
            }
            if (m.blockedSince < 0) m.blockedSince = t;
            m.state = "waiting";
            m.waitRetryAt = t + cfg.stallRecomputeSeconds;
            StallWait(m, fd < 0 ? "fountain_full" : "cell_full", t);
            if (d.angerEnabled && t - m.blockedSince >= d.angerSeconds)
            {
                if (TryStartRaid(m, t, "anger", -1)) return;
                m.blockedSince = t;
            }
        }

        void ReleaseFountain(Monster m)
        {
            if (m.fountainSlot >= 0 && m.fountainSlot < fountainSlotOwner.Length && fountainSlotOwner[m.fountainSlot] == m.id)
            {
                fountainSlotOwner[m.fountainSlot] = -1;
                fountainFieldDirty = true;
            }
            m.fountainSlot = -1;
            m.windingUp = false;
            if (m.targetBuilding < 0 && m.state != "attacking") { m.path = null; m.pathIdx = 0; }
        }

        void ArriveFountain(Monster m, double t)
        {
            m.moving = false; m.fromCell = -1; m.toCell = -1;
            m.path = null; m.pathIdx = 0;
            m.state = "fountain";
            m.tArriveSlot = t;
            m.nextFountainWindupAt = Math.Max(t, Math.Max(m.attackPausedUntil, m.stunUntil));
            m.blockedSince = -1; m.waitRetryAt = -1;
            var e = Ev.Make("fountain_slot", t);
            e["id"] = m.id; e["house"] = m.houseBuilding; e["wave"] = m.wave + 1;
            e["slot"] = new List<object> { L.X(m.cell), L.Y(m.cell) };
            EmitEvent(e);
            lastProgressAt = t;
        }

        bool TryStartRaid(Monster m, double t, string reason, int decoBuilding)
        {
            if (m.resolved || m.cell < 0 || fountainDestroyed || m.state == "attacking") return false;
            if (m.state == "fountain" && !m.windingUp) { /* provoked at the fountain: leaves the slot */ }
            if (m.state == "fountain") { CancelWindup(m, "provoke", t); ReleaseFountain(m); }
            if (heartBuildingIndex >= 0 && bAlive[heartBuildingIndex]) CheckHeartKnow(m, t);
            double dcx = 0, dcy = 0;
            if (decoBuilding >= 0 && decoBuilding < snap.buildings.Count)
            {
                var dbb = snap.buildings[decoBuilding];
                dcx = dbb.x + dbb.w * 0.5; dcy = dbb.y + dbb.h * 0.5;
            }
            var cands = new List<KeyValuePair<int, double>>();
            foreach (int bi in L.attackable)
            {
                if (!bAlive[bi]) continue;
                var db = L.buildings[bi];
                if (db.slots.Length == 0) continue;
                if (bi == m.houseBuilding) continue; // residents leave their own home standing
                if (db.kind == BuildingKind.OceanHeart && !m.heartKnown) continue;
                if (!HasFreeSlot(bi)) continue;
                L.EnsureDist(bi);
                int dist = db.dist[m.cell];
                if (dist < 0) continue;
                if (decoBuilding >= 0)
                {
                    if (RectDistance(dcx, dcy, db.b.x, db.b.y, db.b.w, db.b.h) > d.provokeRadius + EPS) continue;
                }
                else
                {
                    if (dist > d.raidRadius + EPS) continue;
                }
                double score = dist + (bWardMult != null && bWardMult[bi] < 1.0 - EPS ? 2.0 : 0.0);
                if (bi == heartBuildingIndex) score -= 1.0;
                cands.Add(new KeyValuePair<int, double>(bi, score));
            }
            if (cands.Count == 0) return false;
            int best = ChooseBest(m, cands);
            if (best < 0) return false;
            int slot = PickFreeSlot(m, best);
            if (slot < 0) return false;
            ReleaseFountain(m);
            if (!Reserve(m, best, slot, t, reason)) return false;
            m.state = "moving";
            if (reason == "provoke")
            {
                m.role = "march"; m.raidHitsLeft = d.provokeHits; m.pendingProvoke = false; provokes++;
            }
            else if (reason == "anger")
            {
                m.role = "march"; m.raidHitsLeft = d.raidHits; angerRaids++;
            }
            else
            {
                m.role = "raider";
                if (m.raidHitsLeft <= 0) m.raidHitsLeft = d.raidHits;
                raidStarts++;
            }
            int rc; raidReasons.TryGetValue(reason, out rc); raidReasons[reason] = rc + 1;
            return true;
        }

        // ---------------- fountain attack ----------------
        string FountainStageFor(double hp)
        {
            double baseMax = Math.Max(1, cfg.fountainMaxDurability);
            double r = hp / Math.Max(1, fountainMaxHp);
            double t75 = cfg.tier75 / 100.0 * (fountainMaxHp / baseMax);
            double t50 = cfg.tier50 / 100.0 * (fountainMaxHp / baseMax);
            double t25 = cfg.tier25 / 100.0 * (fountainMaxHp / baseMax);
            if (hp <= 1e-9) return "ruined";
            if (r <= t25 + 1e-9) return "ruined";
            if (r <= t50 + 1e-9) return "critical";
            if (r <= t75 + 1e-9) return "damaged";
            return "intact";
        }

        int FountainDirIndex(int cell)
        {
            int sx = L.X(cell), sy = L.Y(cell);
            if (sx < snap.fx) return 0;
            if (sx >= snap.fx + snap.fw) return 2;
            if (sy < snap.fy) return 1;
            return 3;
        }

        void UpdateFountainAttacks(double t)
        {
            if (!d.IsMarch) return;
            int n = 0;
            foreach (var m in monsters) if (!m.resolved && m.state == "fountain") n++;
            fountainAttackers = n;
            if (n > maxFountainAttackersSeen) maxFountainAttackersSeen = n;
            if (fountainDestroyed) return;
            foreach (var m in monsters)
            {
                if (m.resolved || m.state != "fountain") continue;
                if (fountainDestroyed) break;
                if (m.pendingProvoke)
                {
                    m.pendingProvoke = false;
                    if (TryStartRaid(m, t, "provoke", m.provokeDeco)) continue;
                }
                if (t + EPS < m.attackPausedUntil)
                {
                    if (m.windingUp) CancelWindup(m, "shield", t, m.attackPausedBy);
                    continue;
                }
                if (m.stunUntil > 0 && t + EPS < m.stunUntil)
                {
                    if (m.windingUp) CancelWindup(m, "stun", t);
                    continue;
                }
                if (m.windingUp)
                {
                    if (t + EPS >= m.tWindupEnd)
                    {
                        m.windingUp = false;
                        ApplyFountainHit(m, t);
                        m.nextFountainWindupAt = t + Math.Max(0.05, cfg.attackInterval - cfg.windupSeconds);
                    }
                }
                else if (t + EPS >= m.nextFountainWindupAt)
                {
                    m.windingUp = true;
                    m.tWindupEnd = t + Math.Max(0.01, cfg.windupSeconds * m.prepScale);
                    windups++;
                    var e = Ev.Make("fountain_windup", t);
                    e["id"] = m.id; e["house"] = m.houseBuilding; e["wave"] = m.wave + 1;
                    e["slot"] = new List<object> { L.X(m.cell), L.Y(m.cell) };
                    e["end"] = Ev.Round(m.tWindupEnd);
                    e["dmg"] = Ev.Round(cfg.attackDamage * d.fountainDamage, 3);
                    EmitEvent(e);
                }
            }
        }

        void ApplyFountainHit(Monster m, double t)
        {
            if (fountainDestroyed || r72HoldDamage) return;
            double dmg = Math.Min(Math.Max(0, cfg.attackDamage * d.fountainDamage), fountainHp);
            double before = fountainHp;
            double after = Math.Max(0, before - dmg);
            fountainHp = after;
            fountainDamageTaken += before - after;
            m.attacksLanded++; attacksLanded++;
            if (m.wave >= 0 && m.wave < waves.Length) { var wv = waves[m.wave]; wv.attacks++; wv.damage += before - after; }
            var e = Ev.Make("fountain_hit", t);
            e["id"] = m.id; e["house"] = m.houseBuilding; e["wave"] = m.wave + 1;
            e["hpBefore"] = Ev.Round(before, 3); e["hpAfter"] = Ev.Round(after, 3); e["hpMax"] = Ev.Round(fountainMaxHp, 3);
            e["slot"] = new List<object> { L.X(m.cell), L.Y(m.cell) };
            e["dir"] = L.dirName[FountainDirIndex(m.cell) & 3];
            e["dirIndex"] = FountainDirIndex(m.cell) & 3;
            EmitEvent(e);
            string ns = FountainStageFor(after);
            if (ns != fountainStage)
            {
                fountainStage = ns;
                var se = Ev.Make("fountain_stage", t);
                se["stage"] = ns; se["hp"] = Ev.Round(after, 3); se["hpMax"] = Ev.Round(fountainMaxHp, 3);
                EmitEvent(se);
            }
            lastProgressAt = t;
            if (after <= 1e-9)
            {
                fountainDestroyed = true;
                var de = Ev.Make("fountain_destroyed", t);
                de["time"] = Ev.Round(t); de["by"] = m.id;
                EmitEvent(de);
                End("bad", "fountain_destroyed");
            }
        }

        // ---------------- barrier / shelter ----------------
        void FireBarrier(DecoState ds, double t)
        {
            var rule = ds.rule;
            var inRange = MonstersInRange(ds.cx, ds.cy, rule.range, t);
            if (inRange.Count == 0) { ds.nextFireAt = t + Math.Min(0.25, rule.interval); return; }
            double nextReady = t + rule.interval * HasteScale(ds, t);
            ds.nextFireAt = nextReady;
            ds.lastTriggerAt = t;
            ds.awakenAt = t - 0.3;
            AddStat(ds.buildingIndex, "triggers", 1);
            var ids = new List<object>();
            var to = new List<object>();
            double until = t + Math.Max(0.5, rule.durationSeconds);
            foreach (var m in inRange)
            {
                double x, y;
                PosOf(m, t, out x, out y);
                ids.Add(m.id);
                to.Add(new List<object> { Ev.Round(x), Ev.Round(y) });
                ApplySlow(m, rule.slowMult, until, t);
                AddStat(ds.buildingIndex, "slowed", 1);
            }
            var e = Ev.Make("barrier", t);
            e["deco"] = ds.buildingIndex;
            e["family"] = "barrier";
            e["awakenAt"] = Ev.Round(Math.Max(0, t - 0.3));
            e["t0"] = Ev.Round(t);
            e["t1"] = Ev.Round(until);
            e["nextReady"] = Ev.Round(nextReady);
            e["from"] = new List<object> { Ev.Round(ds.cx), Ev.Round(ds.cy) };
            e["targets"] = ids;
            e["to"] = to;
            e["slowMult"] = rule.slowMult;
            e["range"] = rule.range;
            EmitEvent(e);
        }

        void BuildWardGrid()
        {
            int nb = snap.buildings.Count;
            bWardDeco = new int[nb];
            bWardMult = new double[nb];
            for (int i = 0; i < nb; i++) { bWardDeco[i] = -1; bWardMult[i] = 1.0; }
            foreach (var ds in decos)
            {
                if (!ds.active || ds.rule == null || !ds.rule.enabled || ds.family != "shelter") continue;
                if (ds.rule.wardMult >= 1.0 - 1e-9) continue;
                double r = ds.rule.range;
                foreach (int bi in L.attackable)
                {
                    var b = snap.buildings[bi];
                    if (RectDistance(ds.cx, ds.cy, b.x, b.y, b.w, b.h) > r + EPS) continue;
                    if (ds.rule.wardMult < bWardMult[bi])
                    {
                        bWardMult[bi] = ds.rule.wardMult;
                        bWardDeco[bi] = ds.buildingIndex;
                    }
                }
            }
        }

        public double WardMult(int bi)
        {
            if (bWardMult == null || bi < 0 || bi >= bWardMult.Length) return 1.0;
            return bWardMult[bi];
        }

        public int WardDeco(int bi)
        {
            if (bWardDeco == null || bi < 0 || bi >= bWardDeco.Length) return -1;
            return bWardDeco[bi];
        }
    }
}
