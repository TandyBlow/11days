using System;
using System.Collections.Generic;

namespace Day10
{
    public partial class DestroySimulation
    {
        const double EPS = 1e-9;

        // R7.2 staging: move an already spawned monster to a walkable cell with clean targeting state.
        public void R72StageAtCell(Monster m, int flatCell, double t)
        {
            if (m == null || m.resolved || !m.spawned || flatCell < 0) return;
            if (m.targetBuilding >= 0 && m.targetSlot >= 0 && slotOwner != null && m.targetSlot < slotOwner.Length && slotOwner[m.targetSlot] == m.id)
            {
                slotOwner[m.targetSlot] = -1;
                if (bReserved != null && m.targetBuilding < bReserved.Length && bReserved[m.targetBuilding] > 0) bReserved[m.targetBuilding]--;
            }
            ReleaseTarget(m);
            m.windingUp = false; m.tWindupEnd = 0; m.nextWindupAt = 0;
            if (m.countsInOcc && m.cell >= 0 && m.cell < occ.Length)
            {
                if (occ[m.cell] >= 1.0) occ[m.cell] -= 1.0; else if (occ[m.cell] > 0) occ[m.cell] = 0;
                if (occupant[m.cell] == m.id) occupant[m.cell] = -1;
            }
            m.countsInOcc = false;
            m.moving = false; m.fromCell = -1; m.toCell = -1; m.tMoveStart = t; m.tMoveEnd = t;
            m.path = null; m.pathIdx = 0;
            m.waitingForTarget = -1; m.approachFor = -1; m.queuePatienceAt = -1; m.retargetAt = -1;
            m.waitRetryAt = -1; m.blockedSince = -1; m.tArriveSlot = -1;
            m.cell = flatCell;
            m.state = "moving";
            if (flatCell < occ.Length && occ[flatCell] + EPS < cellCap)
            {
                occ[flatCell] += 1.0; occupant[flatCell] = m.id; m.countsInOcc = true;
            }
            m.zone = (L != null && L.isRoad != null && flatCell < L.isRoad.Length && L.isRoad[flatCell]) ? "road" : "plaza";
        }

        // ---------------- movement & targeting ----------------
        void UpdateMovement(double t)
        {
            for (int i = 0; i < monsters.Count; i++)
            {
                var m = monsters[i];
                if (m.resolved || m.state == "stranded") continue;
                if (m.slowUntil > 0) ExpireSlow(m, t);
                if (m.moving && t + EPS >= m.tMoveEnd)
                {
                    ArriveMove(m, t);
                    continue;
                }
                if (m.moving) continue;
                if (m.cell < 0) continue;
                if (m.state == "attacking" || m.state == "stuck" || m.state == "fountain") continue;
                if (m.waitRetryAt > 0 && t + EPS < m.waitRetryAt) continue;
                MonsterStep(m, t);
            }
        }

        void MonsterStep(Monster m, double t)
        {
            if (m.resolved || m.state == "stranded" || m.cell < 0 || m.moving) return;
            if (d.IsMarch) { MarchStep(m, t); return; }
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
            if (m.state == "stuck") return;
            if (m.targetBuilding >= 0 && (!bAlive[m.targetBuilding] || m.targetSlot < 0 || slotOwner[m.targetSlot] != m.id))
            {
                ReleaseTarget(m);
                m.state = "waiting";
            }
            if (m.waitingForTarget >= 0)
            {
                int wb = m.waitingForTarget;
                if (!bAlive[wb] || L.buildings[wb].slots.Length == 0)
                {
                    m.waitingForTarget = -1; m.approachFor = -1; m.path = null; m.pathIdx = 0;
                }
                else
                {
                    L.EnsureDist(wb);
                    int wdist = L.buildings[wb].dist[m.cell];
                    if (HasFreeSlot(wb) && wdist >= 0 && wdist <= 2)
                    {
                        int slot = PickFreeSlot(m, wb);
                        if (slot >= 0 && Reserve(m, wb, slot, t, "queued"))
                        {
                            m.blockedSince = -1;
                            m.waitRetryAt = -1;
                            if (m.cell == m.targetSlot) { ArriveSlot(m, t); return; }
                        }
                    }
                    if (m.waitingForTarget >= 0 && t + EPS >= m.queuePatienceAt)
                    {
                        int oldWait = m.waitingForTarget;
                        m.waitingForTarget = -1; m.approachFor = -1; m.path = null; m.pathIdx = 0;
                        if (!TryAcquire(m, t, oldWait))
                        {
                            m.waitingForTarget = oldWait; m.queuePatienceAt = t + d.queuePatienceSeconds;
                            m.waitRetryAt = t + cfg.stallRecomputeSeconds;
                        }
                    }
                }
            }
            CheckHeartKnow(m, t);
            if (m.targetBuilding < 0 && m.waitingForTarget < 0)
            {
                if (!TryAcquire(m, t, -1))
                {
                    Strand(m, "no_reachable_target", t);
                    return;
                }
                if (m.targetBuilding < 0 && m.waitingForTarget < 0) return;
            }
            if (m.targetBuilding >= 0)
            {
                char st = d.StrategyChar;
                if ((st == 'C' || st == 'E') && m.retargetAt > 0 && t + EPS >= m.retargetAt)
                {
                    m.retargetAt = t + d.retargetSeconds;
                    ConsiderSwitch(m, t);
                    if (m.targetBuilding < 0) return;
                }
                if (m.cell == m.targetSlot) { ArriveSlot(m, t); return; }
            }
            if (m.targetBuilding < 0)
            {
                // queued on a saturated building: walk toward it and hold near its slots
                int wb2 = m.waitingForTarget;
                if (wb2 < 0 || !bAlive[wb2] || L.buildings[wb2].slots.Length == 0)
                {
                    m.approachFor = -1; m.path = null; m.pathIdx = 0;
                    m.state = "waiting";
                    ClearTransit(m);
                    m.waitRetryAt = t + cfg.stallRecomputeSeconds;
                    return;
                }
                if (m.approachFor != wb2 || m.path == null)
                {
                    L.EnsureDist(wb2);
                    int near = L.buildings[wb2].nearSlot[m.cell];
                    List<int> apath = near >= 0 ? L.FollowFirstStep(wb2, m.cell, near) : null;
                    if (apath == null || apath.Count == 0)
                    {
                        m.approachFor = -1; m.path = null; m.pathIdx = 0;
                        m.state = "waiting";
                        ClearTransit(m);
                        m.waitRetryAt = t + cfg.stallRecomputeSeconds;
                        return;
                    }
                    m.path = apath; m.pathIdx = 0; m.approachFor = wb2;
                }
                int anext = NextPathCell(m);
                if (anext < 0)
                {
                    m.approachFor = -1; m.path = null; m.pathIdx = 0;
                    m.state = "waiting";
                    ClearTransit(m);
                    m.waitRetryAt = t + cfg.stallRecomputeSeconds;
                    return;
                }
                if (!m.countsInOcc && occ[m.cell] + EPS < cellCap)
                {
                    occ[m.cell] += 1.0;
                    occupant[m.cell] = m.id;
                    m.countsInOcc = true;
                }
                if (occ[anext] + EPS < cellCap)
                {
                    m.blockedSince = -1;
                    m.waitRetryAt = -1;
                    StartMove(m, anext, t);
                    return;
                }
                int aoid = occupant[anext];
                if (aoid > 0 && aoid <= monsters.Count)
                {
                    var ao = monsters[aoid - 1];
                    if (!ao.resolved && !ao.moving && ao.cell == anext && ao.countsInOcc && ao.state != "attacking" && ao.state != "stuck")
                    {
                        int aonext = NextPathCell(ao);
                        if (aonext == m.cell)
                        {
                            m.blockedSince = -1; ao.blockedSince = -1;
                            m.waitRetryAt = -1; ao.waitRetryAt = -1;
                            int amFrom = m.cell;
                            StartMove(m, anext, t);
                            StartMove(ao, amFrom, t);
                            return;
                        }
                    }
                }
                if (m.blockedSince < 0) m.blockedSince = t;
                m.waitRetryAt = t + cfg.stallRecomputeSeconds;
                StallWait(m, "cell_full", t);
                if (t - m.blockedSince > d.stallSeconds)
                {
                    int oldWait = m.waitingForTarget;
                    m.waitingForTarget = -1; m.approachFor = -1; m.path = null; m.pathIdx = 0;
                    m.state = "waiting";
                    m.blockedSince = -1;
                    ClearTransit(m);
                    if (!TryAcquire(m, t, oldWait)) m.waitRetryAt = t + cfg.stallRecomputeSeconds;
                }
                return;
            }
            if (m.targetBuilding < 0) return;
            char st2 = d.StrategyChar;
            if ((st2 == 'C' || st2 == 'E') && m.retargetAt > 0 && t + EPS >= m.retargetAt && m.targetBuilding >= 0)
            {
                m.retargetAt = t + d.retargetSeconds;
                ConsiderSwitch(m, t);
                if (m.targetBuilding < 0 || m.state == "waiting") return;
            }
            if (m.targetBuilding < 0) return;
            if (m.cell == m.targetSlot) { ArriveSlot(m, t); return; }
            if (!m.countsInOcc && occ[m.cell] + EPS < cellCap)
            {
                occ[m.cell] += 1.0;
                occupant[m.cell] = m.id;
                m.countsInOcc = true;
            }
            int next = NextPathCell(m);
            if (next < 0)
            {
                if (!Repath(m, t))
                {
                    ReleaseTarget(m);
                    m.state = "waiting";
                    ClearTransit(m);
                    m.waitRetryAt = t + cfg.stallRecomputeSeconds;
                    return;
                }
                next = NextPathCell(m);
                if (next < 0) return;
            }
            if (occ[next] + EPS < cellCap)
            {
                m.blockedSince = -1;
                m.waitRetryAt = -1;
                if (m.state == "waiting") { var u = Ev.Make("unstall", t); u["id"] = m.id; EmitEvent(u); }
                StartMove(m, next, t);
                return;
            }
            // head-on corridor: swap with stationary monster whose next cell is ours
            int oid = occupant[next];
            if (oid > 0 && oid <= monsters.Count)
            {
                var o = monsters[oid - 1];
                if (!o.resolved && !o.moving && o.cell == next && o.countsInOcc && o.state != "attacking" && o.state != "stuck")
                {
                    int onext = NextPathCell(o);
                    if (onext == m.cell)
                    {
                        m.blockedSince = -1; o.blockedSince = -1;
                        m.waitRetryAt = -1; o.waitRetryAt = -1;
                        int mFrom = m.cell;
                        StartMove(m, next, t);
                        StartMove(o, mFrom, t);
                        return;
                    }
                }
            }
            if (m.blockedSince < 0) m.blockedSince = t;
            m.waitRetryAt = t + cfg.stallRecomputeSeconds;
            StallWait(m, "cell_full", t);
            if (t - m.blockedSince > d.stallSeconds)
            {
                int old = m.targetBuilding;
                ReleaseTarget(m);
                m.blockedSince = -1;
                ClearTransit(m);
                if (!TryAcquire(m, t, old))
                {
                    m.waitRetryAt = t + cfg.stallRecomputeSeconds;
                }
            }
        }

        int NextPathCell(Monster m)
        {
            if (m.path == null || m.pathIdx + 1 >= m.path.Count) return -1;
            int next = m.path[m.pathIdx + 1];
            int cur = m.cell;
            if (!L.InFlat(next) || !L.walkable[next]) return -1;
            int dx = Math.Abs(L.X(next) - L.X(cur)), dy = Math.Abs(L.Y(next) - L.Y(cur));
            if (dx + dy != 1) return -1;
            return next;
        }

        bool Repath(Monster m, double t)
        {
            if (m.targetBuilding < 0 || m.targetSlot < 0 || !bAlive[m.targetBuilding]) return false;
            var path = L.PathToSlot(m.cell, m.targetSlot);
            if (path == null || path.Count == 0 || path[path.Count - 1] != m.targetSlot) return false;
            m.path = path; m.pathIdx = 0;
            return true;
        }

        void StartMove(Monster m, int toCell, double t)
        {
            int from = m.cell;
            double speed = cfg.walkSpeed;
            double mult = m.SpeedMultAt(t);
            double dur = (1.0 / Math.Max(0.05, speed * m.speedScale)) / Math.Max(0.05, mult);
            if (m.countsInOcc)
            {
                if (occ[from] >= 1.0) occ[from] -= 1.0; else if (occ[from] > 0) occ[from] = 0;
                if (occupant[from] == m.id) occupant[from] = -1;
            }
            occ[toCell] += 1.0;
            occupant[toCell] = m.id;
            m.countsInOcc = true;
            m.fromCell = from;
            m.toCell = toCell;
            m.cell = toCell;
            m.tMoveStart = t;
            m.tMoveEnd = t + dur;
            m.moving = true;
            m.moveCount++;
            m.state = "moving";
            m.zone = L.isRoad[toCell] ? "road" : "plaza";
            m.waitRetryAt = -1;
            if (m.path != null && m.pathIdx + 1 < m.path.Count && m.path[m.pathIdx + 1] == toCell) m.pathIdx++;
            AddFootprint(m, toCell, t);
            var e = Ev.Make("move", t);
            e["id"] = m.id;
            e["from"] = new List<object> { Ev.Round(CellX(from)), Ev.Round(CellY(from)) };
            e["to"] = new List<object> { Ev.Round(CellX(toCell)), Ev.Round(CellY(toCell)) };
            e["fromCell"] = new List<object> { L.X(from), L.Y(from) };
            e["toCell"] = new List<object> { L.X(toCell), L.Y(toCell) };
            e["t0"] = Ev.Round(t);
            e["t1"] = Ev.Round(m.tMoveEnd);
            e["zone"] = m.zone;
            e["speed"] = Ev.Round(speed * m.speedScale * mult, 3);
            EmitEvent(e);
            lastProgressAt = t;
        }

        void ArriveMove(Monster m, double t)
        {
            m.moving = false;
            m.fromCell = -1;
            if (m.resolved) return;
            if (m.state == "stranded") return;
            if (m.targetBuilding >= 0 && bAlive[m.targetBuilding] && m.cell == m.targetSlot)
            {
                ArriveSlot(m, t);
                return;
            }
            if (m.targetBuilding >= 0 && !bAlive[m.targetBuilding])
            {
                ReleaseTarget(m);
                m.state = "waiting";
            }
            MonsterStep(m, t);
        }

        void ArriveSlot(Monster m, double t)
        {
            if (m.countsInOcc && m.cell >= 0)
            {
                if (occ[m.cell] >= 1.0) occ[m.cell] -= 1.0; else if (occ[m.cell] > 0) occ[m.cell] = 0;
                if (occupant[m.cell] == m.id) occupant[m.cell] = -1;
                m.countsInOcc = false;
            }
            m.moving = false;
            m.fromCell = -1;
            m.toCell = -1;
            m.state = "attacking";
            m.tArriveSlot = t;
            m.cell = m.targetSlot;
            m.nextWindupAt = Math.Max(t, m.attackPausedUntil);
            m.waitRetryAt = -1;
            m.blockedSince = -1;
            m.path = null;
            m.pathIdx = 0;
            var e = Ev.Make("slot", t);
            e["id"] = m.id;
            e["building"] = m.targetBuilding;
            e["buildingUid"] = snap.buildings[m.targetBuilding].uid;
            e["slot"] = new List<object> { L.X(m.cell), L.Y(m.cell) };
            e["state"] = "arrived";
            EmitEvent(e);
            lastProgressAt = t;
        }

        void StallWait(Monster m, string reason, double t)
        {
            m.waitCount++;
            int c; stallCounts.TryGetValue(reason, out c); stallCounts[reason] = c + 1;
            if (m.waitCount <= 12 && (t - m.lastWaitEventAt > 1.2 || m.lastWaitReason != reason))
            {
                var e = Ev.Make("wait", t);
                e["id"] = m.id;
                e["cell"] = new List<object> { L.X(m.cell), L.Y(m.cell) };
                e["reason"] = reason;
                e["retryAt"] = Ev.Round(m.waitRetryAt);
                e["count"] = m.waitCount;
                EmitEvent(e);
                m.lastWaitEventAt = t;
                m.lastWaitReason = reason;
            }
        }

        void EmitWaitSimple(Monster m, string reason, double t)
        {
            m.waitCount++;
            int c; stallCounts.TryGetValue(reason, out c); stallCounts[reason] = c + 1;
            if (m.waitCount <= 12 && (t - m.lastWaitEventAt > 1.2 || m.lastWaitReason != reason))
            {
                var e = Ev.Make("wait", t);
                e["id"] = m.id;
                e["cell"] = new List<object> { L.X(m.cell), L.Y(m.cell) };
                e["reason"] = reason;
                e["retryAt"] = Ev.Round(t + d.queuePatienceSeconds);
                e["count"] = m.waitCount;
                EmitEvent(e);
                m.lastWaitEventAt = t;
                m.lastWaitReason = reason;
            }
        }

        // ---------------- targeting ----------------
        void CheckHeartKnow(Monster m, double t)
        {
            if (m.heartKnown || heartBuildingIndex < 0 || !bAlive[heartBuildingIndex]) return;
            L.EnsureDist(heartBuildingIndex);
            int dist = L.buildings[heartBuildingIndex].dist[m.cell];
            if (dist >= 0 && dist <= d.heartDiscoveryRadius + 1e-9) m.heartKnown = true;
        }

        bool HasFreeSlot(int bi)
        {
            if (!bAlive[bi]) return false;
            var db = L.buildings[bi];
            if (db.slots.Length == 0) return false;
            if (bReserved[bi] >= db.maxAttackers) return false;
            foreach (int s in db.slots) if (slotOwner[s] < 0) return true;
            return false;
        }

        int FreeSlotCount(int bi)
        {
            if (!bAlive[bi] || bReserved[bi] >= L.buildings[bi].maxAttackers) return 0;
            int n = 0;
            foreach (int s in L.buildings[bi].slots) if (slotOwner[s] < 0) n++;
            return n;
        }

        List<KeyValuePair<int, double>> CollectCandidates(Monster m, int excludeBuilding, bool allowOwn, bool allowUnknownHeart, bool slotAware)
        {
            var list = new List<KeyValuePair<int, double>>();
            int own = m.houseBuilding;
            foreach (int bi in L.attackable)
            {
                if (!bAlive[bi]) continue;
                if (excludeBuilding >= 0 && bi == excludeBuilding) continue;
                if (!allowOwn && d.SkipHome && bi == own) continue;
                var db = L.buildings[bi];
                if (db.slots.Length == 0) continue;
                if (db.kind == BuildingKind.OceanHeart && !allowUnknownHeart && !m.heartKnown) continue;
                if (slotAware && !HasFreeSlot(bi)) continue;
                L.EnsureDist(bi);
                int dist = db.dist[m.cell];
                if (dist < 0) continue;
                double score = dist;
                if (d.StrategyChar == 'E')
                {
                    double w = ThreatWeight(m, bi);
                    if (w <= 1e-9) w = 1e-9;
                    score = dist / w;
                }
                list.Add(new KeyValuePair<int, double>(bi, score));
            }
            return list;
        }

        double ThreatWeight(Monster m, int bi)
        {
            var db = L.buildings[bi];
            if (db.kind == BuildingKind.OceanHeart) return d.heartThreatWeight;
            if (db.kind == BuildingKind.Shop)
            {
                string fam = DefCatalog.ShopFamily(db.b.styleId, db.b.baseId, db.b.defId, cfg, string.IsNullOrEmpty(db.b.family) ? null : db.b.family);
                if (fam == "passive") return d.passiveShopThreatWeight;
                return d.supportShopThreatWeight;
            }
            if (bi == m.houseBuilding) return d.homeThreatWeight;
            return 1.0;
        }

        int ChooseBest(Monster m, List<KeyValuePair<int, double>> cands)
        {
            int best = -1; double bestScore = double.MaxValue; uint bestTie = uint.MaxValue;
            foreach (var kv in cands)
            {
                uint tie = HashU((uint)(kv.Key + 1) * 2654435761u, (uint)(m.id * 131 + cfg.seed));
                if (kv.Value < bestScore - 1e-9 || (Math.Abs(kv.Value - bestScore) <= 1e-9 && tie < bestTie))
                {
                    best = kv.Key; bestScore = kv.Value; bestTie = tie;
                }
            }
            return best;
        }

        bool TryAcquire(Monster m, double t, int excludeBuilding)
        {
            if (m.cell < 0 || !L.walkable[m.cell]) return false;
            char st = d.StrategyChar;
            bool slotAware = st != 'A';
            List<KeyValuePair<int, double>> cands;
            if (st == 'A' && excludeBuilding >= 0)
            {
                // A retry after congestion: prefer targets with a free slot before queueing again
                cands = CollectCandidates(m, excludeBuilding, !d.SkipHome, false, true);
                if (cands.Count == 0) cands = CollectCandidates(m, excludeBuilding, !d.SkipHome, true, true);
                if (cands.Count == 0) cands = CollectCandidates(m, excludeBuilding, !d.SkipHome, false, false);
                if (cands.Count == 0) cands = CollectCandidates(m, excludeBuilding, !d.SkipHome, true, false);
            }
            else
            {
                cands = CollectCandidates(m, excludeBuilding, !d.SkipHome, false, slotAware);
                if (cands.Count == 0) cands = CollectCandidates(m, excludeBuilding, !d.SkipHome, true, slotAware);
            }
            if (cands.Count == 0 && excludeBuilding >= 0)
            {
                cands = CollectCandidates(m, -1, !d.SkipHome, false, slotAware);
                if (cands.Count == 0) cands = CollectCandidates(m, -1, !d.SkipHome, true, slotAware);
            }
            if (cands.Count == 0)
            {
                // all candidates saturated: queue at nearest non-home building ignoring slots
                cands = CollectFallback(m, !d.SkipHome);
                slotAware = false;
                if (cands.Count == 0 && d.SkipHome) cands = CollectFallback(m, true);
            }
            if (cands.Count == 0) return false;
            int best = ChooseBest(m, cands);
            if (best < 0) return false;
            if (HasFreeSlot(best))
            {
                int slot = PickFreeSlot(m, best);
                if (slot >= 0 && Reserve(m, best, slot, t, "initial")) return true;
            }
            // no free slot: wait for one (A queue / saturated map)
            m.waitingForTarget = best;
            m.approachFor = -1; m.path = null; m.pathIdx = 0;
            m.queuePatienceAt = t + d.queuePatienceSeconds;
            m.queueWaits++;
            queueWaits++;
            m.state = "waiting";
            ClearTransit(m);
            m.waitRetryAt = t + cfg.stallRecomputeSeconds;
            EmitWaitSimple(m, "target_full", t);
            return true;
        }

        List<KeyValuePair<int, double>> CollectFallback(Monster m, bool allowOwn)
        {
            var list = new List<KeyValuePair<int, double>>();
            int own = m.houseBuilding;
            foreach (int bi in L.attackable)
            {
                if (!bAlive[bi] || L.buildings[bi].slots.Length == 0) continue;
                if (!allowOwn && d.SkipHome && bi == own) continue;
                L.EnsureDist(bi);
                int dist = L.buildings[bi].dist[m.cell];
                if (dist < 0) continue;
                list.Add(new KeyValuePair<int, double>(bi, dist));
            }
            return list;
        }

        void ConsiderSwitch(Monster m, double t)
        {
            char st = d.StrategyChar;
            if (m.targetBuilding < 0) return;
            var dbCur = L.buildings[m.targetBuilding];
            L.EnsureDist(m.targetBuilding);
            int curDist = dbCur.dist[m.cell];
            if (curDist < 0) return;
            double curScore = st == 'E' ? curDist / Math.Max(1e-9, ThreatWeight(m, m.targetBuilding)) : curDist;
            var cands = CollectCandidates(m, -1, !d.SkipHome, false, true);
            if (cands.Count == 0 && d.SkipHome) cands = CollectCandidates(m, -1, true, false, true);
            if (cands.Count == 0) return;
            // current target is reserved by this monster, HasFreeSlot may be false if at max attackers;
            // evaluate candidates excluding current building
            var filtered = new List<KeyValuePair<int, double>>();
            foreach (var kv in cands) if (kv.Key != m.targetBuilding) filtered.Add(kv);
            if (filtered.Count == 0) return;
            int best = ChooseBest(m, filtered);
            if (best < 0) return;
            double bestScore = 1e18;
            foreach (var kv in filtered) if (kv.Key == best) { bestScore = kv.Value; break; }
            bool better;
            if (st == 'E') better = bestScore < curScore * 0.85;
            else better = bestScore + 0.75 < curScore;
            if (!better) return;
            int slot = PickFreeSlot(m, best);
            if (slot < 0) return;
            Reserve(m, best, slot, t, "better");
        }

        int PickFreeSlot(Monster m, int bi)
        {
            if (!HasFreeSlot(bi)) return -1;
            var db = L.buildings[bi];
            L.EnsureDist(bi);
            int near = db.nearSlot[m.cell];
            if (near >= 0 && slotOwner[near] < 0) return near;
            // BFS from monster cell to find nearest free slot
            int n = L.W * L.H;
            int[] dist = new int[n];
            for (int i = 0; i < n; i++) dist[i] = -1;
            var q = new Queue<int>();
            dist[m.cell] = 0; q.Enqueue(m.cell);
            while (q.Count > 0)
            {
                int cur = q.Dequeue();
                int x = L.X(cur), y = L.Y(cur);
                for (int dd = 0; dd < 4; dd++)
                {
                    int nx = x + L.dirX[dd], ny = y + L.dirY[dd];
                    if (!L.In(nx, ny)) continue;
                    int j = L.Flat(nx, ny);
                    if (!L.walkable[j] || dist[j] >= 0) continue;
                    dist[j] = dist[cur] + 1; q.Enqueue(j);
                }
            }
            int best = -1; int bestD = int.MaxValue;
            foreach (int s in db.slots)
            {
                if (slotOwner[s] >= 0) continue;
                if (dist[s] < 0) continue;
                if (dist[s] < bestD) { bestD = dist[s]; best = s; }
            }
            return best;
        }

        bool Reserve(Monster m, int bi, int slot, double t, string reason)
        {
            if (!bAlive[bi] || slot < 0 || slotOwner[slot] >= 0) return false;
            if (bReserved[bi] >= L.buildings[bi].maxAttackers) return false;
            ReleaseTarget(m);
            var db = L.buildings[bi];
            L.EnsureDist(bi);
            List<int> path;
            if (db.nearSlot[m.cell] == slot)
                path = L.FollowFirstStep(bi, m.cell, slot);
            else
                path = null;
            if (path == null || path.Count == 0 || path[path.Count - 1] != slot)
                path = L.PathToSlot(m.cell, slot);
            if (path == null || path.Count == 0 || path[path.Count - 1] != slot) return false;
            slotOwner[slot] = m.id;
            bReserved[bi]++;
            m.targetBuilding = bi;
            m.targetSlot = slot;
            m.approachFor = -1;
            m.waitingForTarget = -1;
            m.queuePatienceAt = -1;
            m.path = path;
            m.pathIdx = 0;
            m.state = "moving";
            m.retargetAt = (d.StrategyChar == 'C' || d.StrategyChar == 'E') ? t + d.retargetSeconds : -1;
            m.blockedSince = -1;
            m.retargetCount++;
            int rc; retargetReasons.TryGetValue(reason, out rc); retargetReasons[reason] = rc + 1;
            if (reason != "initial") { retargets++; retargetReasons["retarget_total"] = GetCount(retargetReasons, "retarget_total") + 1; }
            var e = Ev.Make("target", t);
            e["id"] = m.id;
            e["house"] = m.houseBuilding;
            e["building"] = bi;
            e["buildingUid"] = snap.buildings[bi].uid;
            e["buildingKind"] = KindName(db.kind);
            e["slot"] = new List<object> { L.X(slot), L.Y(slot) };
            e["reason"] = reason;
            e["strategy"] = d.StrategyChar.ToString();
            if (d.emitPaths)
            {
                var pp = new List<object>();
                foreach (int c in path) pp.Add(new List<object> { L.X(c), L.Y(c) });
                e["path"] = pp;
            }
            EmitEvent(e);
            return true;
        }

        static int GetCount(Dictionary<string, int> dict, string key)
        {
            int c; dict.TryGetValue(key, out c); return c;
        }

        public string KindName(BuildingKind k)
        {
            switch (k)
            {
                case BuildingKind.Residence: return "residence";
                case BuildingKind.Shop: return "shop";
                case BuildingKind.OceanHeart: return "ocean_heart";
                default: return k.ToString().ToLowerInvariant();
            }
        }

        void ReleaseTarget(Monster m)
        {
            if (d.IsMarch) ReleaseFountain(m);
            if (m.targetBuilding >= 0)
            {
                if (m.targetSlot >= 0 && slotOwner[m.targetSlot] == m.id)
                {
                    slotOwner[m.targetSlot] = -1;
                    if (bReserved[m.targetBuilding] > 0) bReserved[m.targetBuilding]--;
                }
            }
            m.targetBuilding = -1;
            m.targetSlot = -1;
            m.waitingForTarget = -1;
            m.approachFor = -1;
            m.queuePatienceAt = -1;
            m.retargetAt = -1;
            m.path = null;
            m.pathIdx = 0;
        }

        void ReleaseTargetsForBuilding(int bi, double t)
        {
            foreach (var m in monsters)
            {
                if (m.targetBuilding != bi) continue;
                if (d.IsMarch && m.role == "raider") { m.raidCooldownUntil = t + d.raidRetrySeconds; m.raidHitsLeft = d.raidHits; }
                bool wasAttacking = m.state == "attacking";
                if (m.targetSlot >= 0 && slotOwner[m.targetSlot] == m.id) slotOwner[m.targetSlot] = -1;
                m.targetBuilding = -1; m.targetSlot = -1; m.waitingForTarget = -1; m.queuePatienceAt = -1; m.retargetAt = -1;
                m.path = null; m.pathIdx = 0;
                if (wasAttacking)
                {
                    CancelWindup(m, "target_destroyed", t);
                    m.state = "waiting";
                    m.waitRetryAt = t;
                    m.countsInOcc = false;
                }
                else if (m.state == "moving" || m.state == "waiting")
                {
                    m.state = "moving"; // keeps moving to its current step target, then retargets on arrival
                }
            }
            bReserved[bi] = 0;
        }

        // ---------------- slow / control ----------------
        public void ApplySlow(Monster m, double mult, double until, double t)
        {
            if (m.resolved) return;
            if (mult > 1.0) mult = 1.0;
            if (mult < cfg.capMaxSlow) mult = cfg.capMaxSlow;
            double oldActive = m.SpeedMultAt(t);
            if (t < m.slowUntil)
            {
                double nm = Math.Min(m.slowMult, mult);
                if (nm < cfg.capMaxSlow) nm = cfg.capMaxSlow;
                m.slowMult = nm;
                if (until > m.slowUntil) m.slowUntil = until;
            }
            else
            {
                m.slowMult = mult;
                m.slowUntil = until;
            }
            double newActive = m.SpeedMultAt(t);
            if (m.moving && oldActive > 0 && Math.Abs(newActive - oldActive) > 1e-9)
            {
                double remaining = Math.Max(0, m.tMoveEnd - t);
                SetMoveEnd(m, t + remaining * (oldActive / newActive), t, "slow");
            }
        }

        void SetMoveEnd(Monster m, double newEnd, double t, string reason)
        {
            if (!m.moving) { m.tMoveEnd = newEnd; return; }
            if (Math.Abs(newEnd - m.tMoveEnd) < 1e-9) return;
            m.tMoveEnd = newEnd;
            var e = Ev.Make("adjust", t);
            e["id"] = m.id;
            e["t1"] = Ev.Round(newEnd);
            e["reason"] = reason;
            EmitEvent(e);
        }

        void ExpireSlow(Monster m, double t)
        {
            if (m.slowUntil <= 0 || t + EPS < m.slowUntil) return;
            double oldActive = m.slowMult;
            m.slowUntil = -1;
            m.slowMult = 1.0;
            if (m.moving && oldActive > 0 && oldActive < 1.0 - 1e-9)
            {
                double remaining = Math.Max(0, m.tMoveEnd - t);
                SetMoveEnd(m, t + remaining * oldActive, t, "slow_end");
            }
        }

        void CancelWindup(Monster m, string reason, double t, int byDeco = -1)
        {
            if (!m.windingUp) return;
            m.windingUp = false;
            m.nextWindupAt = Math.Max(m.nextWindupAt, t + 0.3);
            if (reason == "shield" && byDeco >= 0) AddStat(byDeco, "shieldCancels", 1);
            var e = Ev.Make("cancel", t);
            e["id"] = m.id;
            e["reason"] = reason;
            if (byDeco >= 0) e["by"] = byDeco;
            if (m.cell >= 0) e["cell"] = new List<object> { L.X(m.cell), L.Y(m.cell) };
            EmitEvent(e);
        }

        // ---------------- resolve ----------------
        void ClearTransit(Monster m)
        {
            int cell = m.cell;
            if (m.countsInOcc && cell >= 0)
            {
                if (occ[cell] >= 1.0) occ[cell] -= 1.0; else if (occ[cell] > 0) occ[cell] = 0;
                if (occupant[cell] == m.id) occupant[cell] = -1;
            }
            m.countsInOcc = false;
        }

        void MarkResolved(Monster m, bool rescued, string cause, double t)
        {
            int wi = m.wave;
            if (wi >= 0 && wi < waves.Length)
            {
                var w = waves[wi];
                if (rescued) w.rescued++; else w.dissipated++;
                if (w.endAt < 0 && w.rescued + w.dissipated + w.stranded >= w.count) w.endAt = t;
            }
        }

        // R7 free-layout: a monster with no reachable surviving target in its road component stops instead of stalling.
        public void Strand(Monster m, string reason, double t)
        {
            if (m.resolved || m.state == "stranded") return;
            double x, y;
            PosOf(m, t, out x, out y);
            int oldCell = m.cell;
            CancelWindup(m, "stranded", t);
            ReleaseTarget(m);
            ClearTransit(m);
            m.state = "stranded";
            m.finalState = "stranded";
            m.moving = false; m.fromCell = -1; m.toCell = -1; m.cell = -1;
            m.approachFor = -1; m.waitingForTarget = -1; m.path = null; m.pathIdx = 0;
            strandedList.Add(m);
            strandedResidents = strandedList.Count;
            strandedDuringBattle++;
            if (m.wave >= 0 && m.wave < waves.Length)
            {
                var w = waves[m.wave];
                w.stranded++;
                if (w.endAt < 0 && w.rescued + w.dissipated + w.stranded >= w.count) w.endAt = t;
            }
            var e = Ev.Make("stranded", t);
            e["id"] = m.id;
            e["house"] = m.houseBuilding;
            e["wave"] = m.wave + 1;
            e["reason"] = reason ?? "";
            e["x"] = Ev.Round(x);
            e["y"] = Ev.Round(y);
            if (oldCell >= 0) e["cell"] = new List<object> { L.X(oldCell), L.Y(oldCell) };
            EmitEvent(e);
            lastProgressAt = t;
        }

        public bool Rescue(Monster m, string cause, double t)
        {
            if (m.resolved || m.state == "stranded") return false;
            if (cfg.capMaxRescuesPerSecond > 0 && cause != "holy_fire")
            {
                for (int i = rescueRecentTimes.Count - 1; i >= 0; i--)
                    if (rescueRecentTimes[i] <= t - 1.0 + EPS) rescueRecentTimes.RemoveAt(i);
                if (rescueRecentTimes.Count >= cfg.capMaxRescuesPerSecond) return false;
            }
            double x, y;
            PosOf(m, t, out x, out y);
            int oldCell = m.cell;
            CancelWindup(m, "rescue", t);
            ReleaseTarget(m);
            ClearTransit(m);
            m.resolved = true;
            m.finalState = "rescued";
            m.cause = cause;
            m.tResolved = t;
            m.state = "rescued";
            m.cell = -1;
            m.moving = false; m.fromCell = -1; m.toCell = -1;
            if (cause == "holy_fire") kiraRescued++;
            rescuedCount++;
            Inc(rescuedByCause, cause ?? "");
            AddStat(m.houseBuilding, "rescued", 1);
            var e = Ev.Make("rescue", t);
            e["id"] = m.id;
            e["cause"] = cause;
            e["house"] = m.houseBuilding;
            e["wave"] = m.wave + 1;
            e["x"] = Ev.Round(x);
            e["y"] = Ev.Round(y);
            if (oldCell >= 0) e["cell"] = new List<object> { L.X(oldCell), L.Y(oldCell) };
            EmitEvent(e);
            MarkResolved(m, true, cause, t);
            if (cfg.capMaxRescuesPerSecond > 0 && cause != "holy_fire") rescueRecentTimes.Add(t);
            lastProgressAt = t;
            return true;
        }

        public void Dissipate(Monster m, string cause, double t)
        {
            if (m.resolved || m.state == "stranded") return;
            double x, y;
            PosOf(m, t, out x, out y);
            int oldCell = m.cell;
            CancelWindup(m, "death", t);
            AddBloodMark(oldCell, m, t, "death");
            ReleaseTarget(m);
            ClearTransit(m);
            m.resolved = true;
            m.finalState = "dissipated";
            m.cause = cause;
            m.tResolved = t;
            m.state = "dissipating";
            m.tDissipateEnd = t + 0.5;
            m.cell = -1;
            m.moving = false; m.fromCell = -1; m.toCell = -1;
            AddAshMark(oldCell, m, t);
            MaybeRelic(oldCell, m, t);
            AddStat(m.houseBuilding, "dissipated", 1);
            dissipatedCount++;
            Inc(dissipatedByCause, cause ?? "");
            var e = Ev.Make("dissipate", t);
            e["id"] = m.id;
            e["cause"] = cause;
            e["house"] = m.houseBuilding;
            e["wave"] = m.wave + 1;
            e["x"] = Ev.Round(x);
            e["y"] = Ev.Round(y);
            e["tEnd"] = Ev.Round(m.tDissipateEnd);
            if (oldCell >= 0) e["cell"] = new List<object> { L.X(oldCell), L.Y(oldCell) };
            EmitEvent(e);
            MarkResolved(m, false, cause, t);
            lastProgressAt = t;
        }

        double DamageMonster(Monster m, double dmg, string cause, int byDeco, double t)
        {
            if (r72HoldDamage) return 0;
            if (m.resolved || m.state == "stranded") return 0;
            if (cfg.capSameFamilyHitCooldown > 0)
            {
                if (cause == "lamp" && t + EPS < m.lampNextHitAt) return 0;
                if (cause == "tree" && t + EPS < m.treeNextHitAt) return 0;
            }
            double before = m.hp;
            m.hp -= dmg;
            double applied = Math.Min(before, dmg);
            if (cfg.capSameFamilyHitCooldown > 0)
            {
                if (cause == "lamp") m.lampNextHitAt = t + cfg.capSameFamilyHitCooldown;
                else if (cause == "tree") m.treeNextHitAt = t + cfg.capSameFamilyHitCooldown;
            }
            AddStat(m.houseBuilding, "damageTaken", applied);
            if (byDeco >= 0) { AddStat(byDeco, "damage", applied); AddStat(byDeco, "hits", 1); }
            if (d.IsMarch && d.provokeEnabled && byDeco >= 0 && m.hp > 1e-9 && m.state != "attacking" && !m.pendingProvoke)
            {
                if (Hash01((uint)(m.id * 97 + 3), (uint)(cfg.seed + 91)) < d.provokeFraction)
                {
                    m.pendingProvoke = true; m.provokeDeco = byDeco; m.waitRetryAt = -1;
                }
            }
            var e = Ev.Make("impact", t);
            e["id"] = m.id;
            e["by"] = byDeco;
            e["hp"] = Ev.Round(Math.Max(0, m.hp), 3);
            e["dmg"] = applied;
            EmitEvent(e);
            AddBloodMark(m.cell, m, t, "hit");
            m.hitSeq++;
            m.hitsTaken++;
            if (m.hp <= 1e-9)
            {
                if (byDeco >= 0) AddStat(byDeco, "kills", 1);
                Dissipate(m, cause, t);
            }
            return applied;
        }
    }
}
