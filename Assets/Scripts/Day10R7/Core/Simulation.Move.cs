using System;
using System.Collections.Generic;

namespace Day10
{
    public partial class Simulation
    {
        const double EPS = 1e-9;

        public Dictionary<string, double> Stat(int buildingIndex)
        {
            Dictionary<string, double> d;
            if (!statByBuilding.TryGetValue(buildingIndex, out d))
            {
                d = new Dictionary<string, double>();
                statByBuilding[buildingIndex] = d;
            }
            return d;
        }

        public void AddStat(int buildingIndex, string key, double v)
        {
            var d = Stat(buildingIndex);
            double cur;
            d.TryGetValue(key, out cur);
            d[key] = cur + v;
        }

        // ---------------- movement ----------------
        void UpdateMovement(double t)
        {
            for (int i = 0; i < residents.Count; i++)
            {
                var r = residents[i];
                if (r.resolved || r.state == "stranded") continue;
                if (r.slowUntil > 0) ExpireSlow(r, t);
                if (r.moving && t + EPS >= r.tMoveEnd)
                {
                    Arrive(r, t);
                }
                else if (!r.moving && r.cell >= 0 && r.waitRetryAt > 0 && t + EPS >= r.waitRetryAt)
                {
                    r.waitRetryAt = -1;
                    RetryStalled(r, t);
                }
            }
        }

        void StartMove(Resident r, int toCell, string zone, bool plaza, double t)
        {
            int from = r.cell;
            double speed = plaza ? cfg.plazaSpeed : cfg.walkSpeed;
            double mult = r.SpeedMultAt(t);
            double dur = (1.0 / Math.Max(0.05, speed)) / Math.Max(0.05, mult);
            occ[from] -= 1.0;
            if (occ[from] < 0) occ[from] = 0;
            occ[toCell] += 1.0;
            if (r.waitCell >= 0 && r.waitCell == from)
            {
                if (reservedWaitBy[from] == r.id) reservedWaitBy[from] = -1;
                r.waitCell = -1;
            }
            r.fromCell = from;
            r.toCell = toCell;
            r.cell = toCell;
            r.tMoveStart = t;
            r.tMoveEnd = t + dur;
            r.moving = true;
            r.moveCount++;
            int dir = DirFromTo(from, toCell);
            if (r.lastDir >= 0 && r.lastDir != dir) r.turns++;
            r.lastDir = dir;
            r.zone = zone;
            r.state = "moving";
            r.waitRetryAt = -1;
            AddFootprint(r, toCell, t);
            var e = Ev.Make("move", t);
            e["id"] = r.id;
            e["from"] = new List<object> { Ev.Round(CellX(from)), Ev.Round(CellY(from)) };
            e["to"] = new List<object> { Ev.Round(CellX(toCell)), Ev.Round(CellY(toCell)) };
            e["fromCell"] = new List<object> { L.X(from), L.Y(from) };
            e["toCell"] = new List<object> { L.X(toCell), L.Y(toCell) };
            e["t0"] = Ev.Round(t);
            e["t1"] = Ev.Round(r.tMoveEnd);
            e["zone"] = zone;
            e["speed"] = Ev.Round(speed * r.SpeedMultAt(t), 3);
            events.Add(e);
        }

        void Arrive(Resident r, double t)
        {
            r.moving = false;
            r.fromCell = -1;
            if (r.zone == "road")
            {
                if (L.roadDist[r.cell] <= 0) EnterPlaza(r, t);
                else ChooseRoadStep(r, t);
            }
            else
            {
                if (r.plazaPath != null && r.plazaPathIdx < r.plazaPath.Count) TryNextPlazaCell(r, t);
                else OnReachedPlazaTarget(r, t);
            }
        }

        int DirFromTo(int fromCell, int toCell)
        {
            int dx = L.X(toCell) - L.X(fromCell), dy = L.Y(toCell) - L.Y(fromCell);
            if (dx > 0) return 0;
            if (dy > 0) return 1;
            if (dx < 0) return 2;
            return 3;
        }

        void ChooseRoadStep(Resident r, double t)
        {
            int cell = r.cell;
            var opts = L.RoadNextOptions(cell);
            if (opts.Count == 0) { Stall(r, "no_road_next", t); return; }
            int rot = r.id & 3;
            var sorted = new List<int>(opts);
            sorted.Sort((a, b) =>
            {
                int da = (DirFromTo(cell, a) + rot) & 3;
                int db = (DirFromTo(cell, b) + rot) & 3;
                if (da != db) return da.CompareTo(db);
                return a.CompareTo(b);
            });
            int pick = sorted[0];
            if (opts.Count > 1)
            {
                var e = Ev.Make("branch", t);
                e["id"] = r.id;
                e["cell"] = new List<object> { L.X(cell), L.Y(cell) };
                var oa = new List<object>();
                foreach (int o in sorted) oa.Add(new List<object> { L.X(o), L.Y(o) });
                e["options"] = oa;
                e["chosen"] = new List<object> { L.X(pick), L.Y(pick) };
                events.Add(e);
            }
            if (occ[pick] + EPS >= cellCap)
            {
                Stall(r, "cell_full", t);
                return;
            }
            if (r.waitRetryAt >= 0) { var u = Ev.Make("unstall", t); u["id"] = r.id; events.Add(u); }
            StartMove(r, pick, "road", false, t);
        }

        void EnterPlaza(Resident r, double t)
        {
            r.inPlaza = true;
            r.zone = "plaza";
            int start = r.cell;
            if (L.plazaWalk[start])
            {
                PlanPlazaFrom(r, start, t, false);
                return;
            }
            var adj = L.AdjacentPlazaWalk(start);
            int rot = r.id & 3;
            adj.Sort((a, b) =>
            {
                bool fa = occ[a] + EPS < cellCap, fb = occ[b] + EPS < cellCap;
                if (fa != fb) return fa ? -1 : 1;
                int da = (DirFromTo(start, a) + rot) & 3;
                int db = (DirFromTo(start, b) + rot) & 3;
                if (da != db) return da.CompareTo(db);
                return a.CompareTo(b);
            });
            int pick = -1;
            foreach (int a in adj)
            {
                if (occ[a] + EPS >= cellCap) continue;
                if (reservedWaitBy[a] >= 0 && reservedWaitBy[a] != r.id) continue;
                if (reservedSlotBy[a] >= 0 && reservedSlotBy[a] != r.id) continue;
                pick = a;
                break;
            }
            if (pick < 0) { Stall(r, "plaza_entry_full", t); return; }
            if (r.waitRetryAt >= 0) { var u = Ev.Make("unstall", t); u["id"] = r.id; events.Add(u); }
            StartMove(r, pick, "plaza", true, t);
        }

        bool IsReservedByOther(int cell, Resident r)
        {
            int a = reservedSlotBy[cell], b = reservedWaitBy[cell];
            return (a >= 0 && a != r.id) || (b >= 0 && b != r.id);
        }

        List<int> FindPlazaPath(Resident r, int start, List<int> candidates, double t)
        {
            if (candidates.Count == 0) return null;
            var cand = new HashSet<int>(candidates);
            if (cand.Contains(start)) return new List<int> { start };
            int n = L.W * L.H;
            int[] prev = new int[n];
            int[] dist = new int[n];
            for (int i = 0; i < n; i++) { prev[i] = -2; dist[i] = -1; }
            var q = new Queue<int>();
            dist[start] = 0; prev[start] = -1; q.Enqueue(start);
            int rot = r.id & 3;
            int best = -1, bestDist = int.MaxValue;
            while (q.Count > 0)
            {
                int cur = q.Dequeue();
                if (dist[cur] >= bestDist) break;
                int x = L.X(cur), y = L.Y(cur);
                for (int d0 = 0; d0 < 4; d0++)
                {
                    int d = (d0 + rot) & 3;
                    int nx = x + L.dirX[d], ny = y + L.dirY[d];
                    if (!L.In(nx, ny)) continue;
                    int j = L.Flat(nx, ny);
                    if (!L.plazaWalk[j] || dist[j] >= 0) continue;
                    bool isCand = cand.Contains(j);
                    if (!isCand)
                    {
                        if (occ[j] + EPS >= cellCap) continue;
                        if (IsReservedByOther(j, r)) continue;
                    }
                    else
                    {
                        if (occ[j] + EPS >= cellCap) continue;
                        if (IsReservedByOther(j, r)) continue;
                    }
                    dist[j] = dist[cur] + 1;
                    prev[j] = cur;
                    q.Enqueue(j);
                    if (isCand)
                    {
                        if (dist[j] < bestDist) { bestDist = dist[j]; best = j; }
                    }
                }
            }
            if (best < 0) return null;
            var path = new List<int>();
            int c = best;
            while (c >= 0) { path.Add(c); c = prev[c]; }
            path.Reverse();
            return path;
        }

        void PlanPlazaFrom(Resident r, int start, double t, bool fromWait)
        {
            // 1) try free rim slot
            var slots = new List<int>();
            foreach (int s in L.rimSlots)
            {
                if (occ[s] + EPS >= cellCap) continue;
                if (IsReservedByOther(s, r)) continue;
                slots.Add(s);
            }
            var path = FindPlazaPath(r, start, slots, t);
            if (path != null)
            {
                int target = path[path.Count - 1];
                if (r.reservedSlot != target)
                {
                    if (r.reservedSlot >= 0 && reservedSlotBy[r.reservedSlot] == r.id) reservedSlotBy[r.reservedSlot] = -1;
                    r.reservedSlot = target;
                    reservedSlotBy[target] = r.id;
                }
                if (r.waitCell >= 0 && reservedWaitBy[r.waitCell] == r.id) reservedWaitBy[r.waitCell] = -1;
                r.waitCell = -1;
                MoveAlongPlazaPath(r, path, t);
                return;
            }
            if (fromWait || r.waitCell == start)
            {
                if (t - r.lastWaitEventAt > 0.9)
                {
                    var e = Ev.Make("wait", t);
                    e["id"] = r.id;
                    e["cell"] = new List<object> { L.X(start), L.Y(start) };
                    e["reason"] = "no_free_slot";
                    e["retryAt"] = Ev.Round(t + cfg.stallRecomputeSeconds);
                    events.Add(e);
                    r.lastWaitEventAt = t;
                    r.lastWaitReason = "no_free_slot";
                    r.waitCount++;
                }
                r.waitRetryAt = t + cfg.stallRecomputeSeconds;
                return;
            }
            // 2) try wait cells
            var waits = new List<int>();
            foreach (int w in L.waitCells)
            {
                if (occ[w] + EPS >= cellCap) continue;
                if (reservedWaitBy[w] >= 0 && reservedWaitBy[w] != r.id) continue;
                if (IsReservedByOther(w, r)) continue;
                waits.Add(w);
            }
            path = FindPlazaPath(r, start, waits, t);
            if (path != null)
            {
                int target = path[path.Count - 1];
                r.waitCell = target;
                reservedWaitBy[target] = r.id;
                MoveAlongPlazaPath(r, path, t);
                return;
            }
            Stall(r, "no_plaza_space", t);
        }

        void MoveAlongPlazaPath(Resident r, List<int> path, double t)
        {
            if (path.Count <= 1)
            {
                r.plazaPath = null;
                r.plazaPathIdx = 0;
                OnReachedPlazaTarget(r, t);
                return;
            }
            r.plazaPath = path;
            r.plazaPathIdx = 1;
            TryNextPlazaCell(r, t);
        }

        void TryNextPlazaCell(Resident r, double t)
        {
            int next = r.plazaPath[r.plazaPathIdx];
            if (occ[next] + EPS >= cellCap)
            {
                Stall(r, "cell_full_in_plaza", t);
                return;
            }
            r.plazaPathIdx++;
            StartMove(r, next, "plaza", true, t);
        }

        void OnReachedPlazaTarget(Resident r, double t)
        {
            if (r.reservedSlot >= 0 && r.cell == r.reservedSlot)
            {
                OnSlotArrival(r, t);
                return;
            }
            if (r.waitCell >= 0 && r.cell == r.waitCell)
            {
                r.state = "waiting";
                r.plazaPath = null;
                r.waitRetryAt = t + cfg.stallRecomputeSeconds;
                var e = Ev.Make("waiting", t);
                e["id"] = r.id;
                e["cell"] = new List<object> { L.X(r.cell), L.Y(r.cell) };
                events.Add(e);
                return;
            }
            PlanPlazaFrom(r, r.cell, t, false);
        }

        void OnSlotArrival(Resident r, double t)
        {
            r.state = "attacking";
            r.inPlaza = true;
            r.zone = "plaza";
            r.plazaPath = null;
            r.moving = false;
            r.tArriveSlot = t;
            r.nextWindupAt = Math.Max(t, r.attackPausedUntil);
            r.waitRetryAt = -1;
            if (r.pathCells < 0)
            {
                r.pathCells = r.moveCount;
                AddStat(r.houseBuilding, "pathCellsSum", r.moveCount);
                AddStat(r.houseBuilding, "pathCellsCount", 1);
                AddStat(r.houseBuilding, "turnsSum", r.turns);
                AddStat(r.houseBuilding, "turnsCount", 1);
            }
            var e = Ev.Make("slot", t);
            e["id"] = r.id;
            e["slot"] = new List<object> { L.X(r.cell), L.Y(r.cell) };
            e["slotIndex"] = L.rimSlots.IndexOf(r.cell);
            e["state"] = "arrived";
            events.Add(e);
        }

        void RetryStalled(Resident r, double t)
        {
            if (r.resolved || r.moving || r.cell < 0) return;
            if (r.state == "waiting") { PlanPlazaFrom(r, r.cell, t, true); return; }
            if (r.zone == "plaza")
            {
                if (r.reservedSlot >= 0 && r.cell == r.reservedSlot) { OnSlotArrival(r, t); return; }
                if (r.plazaPath != null && r.plazaPathIdx < r.plazaPath.Count) { TryNextPlazaCell(r, t); return; }
                PlanPlazaFrom(r, r.cell, t, r.waitCell == r.cell);
                return;
            }
            if (L.roadDist[r.cell] <= 0) EnterPlaza(r, t);
            else ChooseRoadStep(r, t);
        }

        void Stall(Resident r, string reason, double t)
        {
            r.waitRetryAt = t + cfg.stallRecomputeSeconds;
            r.waitCount++;
            int c;
            stallCounts.TryGetValue(reason, out c);
            stallCounts[reason] = c + 1;
            if (t - r.lastWaitEventAt > 0.5 || r.lastWaitReason != reason)
            {
                var e = Ev.Make("wait", t);
                e["id"] = r.id;
                e["cell"] = new List<object> { L.X(r.cell), L.Y(r.cell) };
                e["reason"] = reason;
                e["retryAt"] = Ev.Round(r.waitRetryAt);
                e["count"] = r.waitCount;
                events.Add(e);
                r.lastWaitEventAt = t;
                r.lastWaitReason = reason;
            }
        }

        // ---------------- slowdown / buffs ----------------
        public void ApplySlow(Resident r, double mult, double until, double t)
        {
            if (r.resolved) return;
            if (mult > 1.0) mult = 1.0;
            if (mult < cfg.capMaxSlow) mult = cfg.capMaxSlow;
            double oldActive = r.SpeedMultAt(t);
            if (t < r.slowUntil)
            {
                double nm = Math.Min(r.slowMult, mult);
                if (nm < cfg.capMaxSlow) nm = cfg.capMaxSlow;
                r.slowMult = nm;
                if (until > r.slowUntil) r.slowUntil = until;
            }
            else
            {
                r.slowMult = mult;
                r.slowUntil = until;
            }
            double newActive = r.SpeedMultAt(t);
            if (r.moving && oldActive > 0 && Math.Abs(newActive - oldActive) > 1e-9)
            {
                double remaining = Math.Max(0, r.tMoveEnd - t);
                SetMoveEnd(r, t + remaining * (oldActive / newActive), t, "slow");
            }
        }

        void SetMoveEnd(Resident r, double newEnd, double t, string reason)
        {
            if (!r.moving) { r.tMoveEnd = newEnd; return; }
            if (Math.Abs(newEnd - r.tMoveEnd) < 1e-9) return;
            r.tMoveEnd = newEnd;
            var e = Ev.Make("adjust", t);
            e["id"] = r.id;
            e["t1"] = Ev.Round(newEnd);
            e["reason"] = reason;
            events.Add(e);
        }

        void ExpireSlow(Resident r, double t)
        {
            if (r.slowUntil <= 0 || t + EPS < r.slowUntil) return;
            double oldActive = r.slowMult;
            r.slowUntil = -1;
            r.slowMult = 1.0;
            if (r.moving && oldActive > 0 && oldActive < 1.0 - 1e-9)
            {
                double remaining = Math.Max(0, r.tMoveEnd - t);
                SetMoveEnd(r, t + remaining * oldActive, t, "slow_end");
            }
        }

        // ---------------- resolve ----------------
        int LeaveMap(Resident r)
        {
            int old = r.cell;
            if (old >= 0)
            {
                occ[old] -= 1.0;
                if (occ[old] < 0) occ[old] = 0;
            }
            if (r.reservedSlot >= 0 && r.reservedSlot < reservedSlotBy.Length && reservedSlotBy[r.reservedSlot] == r.id) reservedSlotBy[r.reservedSlot] = -1;
            if (r.waitCell >= 0 && r.waitCell < reservedWaitBy.Length && reservedWaitBy[r.waitCell] == r.id) reservedWaitBy[r.waitCell] = -1;
            r.reservedSlot = -1;
            r.waitCell = -1;
            r.attackToken = false;
            r.plazaPath = null;
            r.moving = false;
            r.fromCell = -1;
            r.toCell = -1;
            r.cell = -1;
            return old;
        }

        void CancelWindup(Resident r, string reason, double t, int byDeco = -1)
        {
            if (!r.windingUp) return;
            r.windingUp = false;
            r.nextWindupAt = Math.Max(r.nextWindupAt, t + 0.3);
            if (reason == "shield" && byDeco >= 0) AddStat(byDeco, "shieldCancels", 1);
            var e = Ev.Make("cancel", t);
            e["id"] = r.id;
            e["reason"] = reason;
            if (byDeco >= 0) e["by"] = byDeco;
            if (r.cell >= 0) e["cell"] = new List<object> { L.X(r.cell), L.Y(r.cell) };
            events.Add(e);
        }

        void MarkResolved(Resident r, bool rescued, string cause, double t)
        {
            if (r.wave >= 0 && r.wave < waves.Length)
            {
                var w = waves[r.wave];
                if (rescued) w.rescued++; else w.dissipated++;
                if (w.endAt < 0 && w.rescued + w.dissipated >= w.count) w.endAt = t;
            }
        }

        public bool Rescue(Resident r, string cause, double t)
        {
            if (r.resolved || r.state == "stranded") return false;
            if (cfg.capMaxRescuesPerSecond > 0 && cause != "holy_fire")
            {
                for (int i = rescueRecentTimes.Count - 1; i >= 0; i--)
                    if (rescueRecentTimes[i] <= t - 1.0 + EPS) rescueRecentTimes.RemoveAt(i);
                if (rescueRecentTimes.Count >= cfg.capMaxRescuesPerSecond) return false;
            }
            double x, y;
            PosOf(r, t, out x, out y);
            int oldCell = r.cell;
            CancelWindup(r, "rescue", t);
            LeaveMap(r);
            r.resolved = true;
            r.finalState = "rescued";
            r.cause = cause;
            r.tResolved = t;
            r.state = "rescued";
            if (cause == "holy_fire") kiraRescued++;
            AddStat(r.houseBuilding, "rescued", 1);
            var e = Ev.Make("rescue", t);
            e["id"] = r.id;
            e["cause"] = cause;
            e["house"] = r.houseBuilding;
            e["wave"] = r.wave + 1;
            e["x"] = Ev.Round(x);
            e["y"] = Ev.Round(y);
            if (oldCell >= 0) e["cell"] = new List<object> { L.X(oldCell), L.Y(oldCell) };
            events.Add(e);
            MarkResolved(r, true, cause, t);
            if (cfg.capMaxRescuesPerSecond > 0 && cause != "holy_fire") rescueRecentTimes.Add(t);
            return true;
        }

        public void Dissipate(Resident r, string cause, double t)
        {
            if (r.resolved || r.state == "stranded") return;
            double x, y;
            PosOf(r, t, out x, out y);
            int oldCell = r.cell;
            CancelWindup(r, "death", t);
            AddBloodMark(oldCell, r, t, "death");
            LeaveMap(r);
            r.resolved = true;
            r.finalState = "dissipated";
            r.cause = cause;
            r.tResolved = t;
            r.state = "dissipating";
            r.tDissipateEnd = t + 0.5;
            AddAshMark(oldCell, r, t);
            MaybeRelic(oldCell, r, t);
            AddStat(r.houseBuilding, "dissipated", 1);
            var e = Ev.Make("dissipate", t);
            e["id"] = r.id;
            e["cause"] = cause;
            e["house"] = r.houseBuilding;
            e["wave"] = r.wave + 1;
            e["x"] = Ev.Round(x);
            e["y"] = Ev.Round(y);
            e["tEnd"] = Ev.Round(r.tDissipateEnd);
            if (oldCell >= 0) e["cell"] = new List<object> { L.X(oldCell), L.Y(oldCell) };
            events.Add(e);
            MarkResolved(r, false, cause, t);
        }

        double DamageResident(Resident r, double dmg, string cause, int byDeco, double t)
        {
            if (r.resolved || r.state == "stranded") return 0;
            if (cfg.capSameFamilyHitCooldown > 0)
            {
                if (cause == "lamp" && t + EPS < r.lampNextHitAt) return 0;
                if (cause == "tree" && t + EPS < r.treeNextHitAt) return 0;
            }
            double before = r.hp;
            r.hp -= dmg;
            double applied = Math.Min(before, dmg);
            if (cfg.capSameFamilyHitCooldown > 0)
            {
                if (cause == "lamp") r.lampNextHitAt = t + cfg.capSameFamilyHitCooldown;
                else if (cause == "tree") r.treeNextHitAt = t + cfg.capSameFamilyHitCooldown;
            }
            AddStat(r.houseBuilding, "damageTaken", applied);
            if (byDeco >= 0) { AddStat(byDeco, "damage", applied); AddStat(byDeco, "hits", 1); }
            var e = Ev.Make("impact", t);
            e["id"] = r.id;
            e["by"] = byDeco;
            e["hp"] = Ev.Round(Math.Max(0, r.hp), 3);
            e["dmg"] = applied;
            events.Add(e);
            AddBloodMark(r.cell, r, t, "hit");
            r.hitSeq++;
            if (r.hp <= 1e-9)
            {
                if (byDeco >= 0) AddStat(byDeco, "kills", 1);
                Dissipate(r, cause, t);
            }
            return applied;
        }
    }
}
