using System;
using System.Collections.Generic;
using System.Globalization;

namespace Day10
{
    public partial class DestroySimulation
    {
        // ---------------- main tick ----------------
        void Tick()
        {
            double t = tick * dt;
            now = t;
            if (d.IsMarch && battleStarted && fountainFieldDirty) RecomputeFountainField();
            UpdateKira(t);
            UpdateWaves(t);
            UpdateHouseTransitions(t);
            SpawnQueued(t);
            UpdateMovement(t);
            UpdateDeadlockWatchdog(t);
            UpdateDefenses(t);
            UpdateAttacks(t);
            if (d.IsMarch) UpdateFountainAttacks(t);
            CleanupDissipations(t);
            UpdateControlStreaks(t);
            CheckEnd(t);
            if (t + EPS >= nextSampleAt)
            {
                EmitSample();
                while (nextSampleAt <= t + EPS) nextSampleAt += cfg.sampleInterval;
            }
        }

        // ---------------- waves ----------------
        void UpdateWaves(double t)
        {
            if (nextWaveIndex >= waves.Length) return;
            bool eligible;
            if (nextWaveIndex == 0) eligible = !d.IsMarch && t + EPS >= cfg.openingSeconds;
            else
            {
                var prev = waves[nextWaveIndex - 1];
                eligible = prev.started && t + EPS >= prev.startAt + cfg.waveGapSeconds && AllSpawned(prev);
            }
            if (eligible) StartWave(waves[nextWaveIndex], t);
        }

        bool AllSpawned(WavePlan p)
        {
            foreach (int mid in p.residentIds)
            {
                var m = monsters[mid - 1];
                if (!m.spawned && !m.resolved && m.state != "stranded") return false;
            }
            return true;
        }

        void StartWave(WavePlan p, double t)
        {
            p.started = true;
            p.startAt = t;
            nextWaveIndex++;
            if (houseScheduledCount == null) houseScheduledCount = new int[snap.buildings.Count];
            int[] waveHouseCount = cfg.exitResetPerWave ? new int[snap.buildings.Count] : houseScheduledCount;
            var e = Ev.Make("wave", t);
            e["wave"] = p.index + 1;
            e["total"] = waves.Length;
            e["count"] = p.count;
            e["houses"] = new List<object>(p.houses.ConvertAll(x => (object)x));
            EmitEvent(e);
            foreach (int bi in p.houses)
            {
                if (houseState[bi] == "normal")
                {
                    houseState[bi] = "infected";
                    houseInfectedAt[bi] = t;
                    var he = Ev.Make("house", t);
                    he["house"] = bi;
                    he["state"] = "infected";
                    he["remaining"] = housePopRemaining[bi];
                    he["pop"] = housePopInitial[bi];
                    he["tInfected"] = t;
                    EmitEvent(he);
                }
            }
            var rankOfHouse = new Dictionary<int, int>();
            for (int i = 0; i < p.houses.Count; i++) rankOfHouse[p.houses[i]] = i;
            foreach (int mid in p.residentIds)
            {
                Monster m = monsters[mid - 1];
                if (m.state == "stranded") continue;
                int bi = m.houseBuilding;
                int idx = (cfg.exitResetPerWave ? waveHouseCount[bi]++ : houseScheduledCount[bi]++);
                int rank = rankOfHouse.ContainsKey(bi) ? rankOfHouse[bi] : 0;
                double jitter = cfg.onsetJitter > 0 ? cfg.onsetJitter * Hash01((uint)(cfg.seed * 31 + bi * 7 + 3), (uint)m.id) : 0;
                int batch = Math.Max(1, cfg.exitBatchSize);
                m.tOnset = t + (idx / batch) * cfg.exitInterval + (idx % batch) * cfg.staggerSeconds + rank * cfg.staggerSeconds + jitter;
                m.tAsh = m.tOnset + cfg.onsetSeconds;
                m.tSpawn = m.tAsh + cfg.ashSeconds;
                m.state = "scheduled";
            }
            if (p.index == waves.Length - 1) ScheduleKiraLastWave(t);
        }

        void ScheduleKiraLastWave(double t)
        {
            if (!cfg.kiraHolyFireEnabled || !cfg.kiraAutoCast) return;
            kiraAutoCastScheduled = true;
            double kindleEnd = t + cfg.kiraWaveKindleSeconds;
            if (kiraState == "praying" || kiraState == "kindling") BeginKindle(t, cfg.kiraWaveKindleSeconds, "last_wave");
            kiraAutoCastAt = Math.Max(t + cfg.kiraAutoDelayAfterWave3, kindleEnd);
        }

        // ---------------- house transitions / spawn ----------------
        void UpdateHouseTransitions(double t)
        {
            for (int i = 0; i < monsters.Count; i++)
            {
                var m = monsters[i];
                if (m.resolved || m.state == "stranded") continue;
                if (m.state == "scheduled" && m.tOnset >= 0 && t + EPS >= m.tOnset)
                {
                    m.state = "onset";
                    var e = Ev.Make("onset", t);
                    e["id"] = m.id; e["house"] = m.houseBuilding; e["wave"] = m.wave + 1;
                    e["t0"] = Ev.Round(m.tOnset); e["t1"] = Ev.Round(m.tAsh);
                    EmitEvent(e);
                }
                if (m.state == "onset" && t + EPS >= m.tAsh)
                {
                    m.state = "ash";
                    var e = Ev.Make("ash", t);
                    e["id"] = m.id; e["house"] = m.houseBuilding; e["wave"] = m.wave + 1;
                    e["t0"] = Ev.Round(m.tAsh); e["t1"] = Ev.Round(m.tSpawn);
                    EmitEvent(e);
                }
                if (m.state == "ash" && t + EPS >= m.tSpawn)
                {
                    m.state = "door";
                    DoorArrival(m, t);
                }
            }
        }

        void DoorArrival(Monster m, double t)
        {
            int bi = m.houseBuilding;
            housePopRemaining[bi] = Math.Max(0, housePopRemaining[bi] - 1);
            if (houseState[bi] != "empty")
            {
                string ns = housePopRemaining[bi] <= 0 ? "empty" : "exiting";
                if (houseState[bi] != ns)
                {
                    houseState[bi] = ns;
                    if (ns == "empty") houseEmptyAt[bi] = t;
                    var he = Ev.Make("house", t);
                    he["house"] = bi;
                    he["state"] = ns;
                    he["remaining"] = housePopRemaining[bi];
                    he["pop"] = housePopInitial[bi];
                    EmitEvent(he);
                }
            }
            var e = Ev.Make("door", t);
            e["id"] = m.id; e["house"] = bi; e["wave"] = m.wave + 1; e["remaining"] = housePopRemaining[bi];
            var b = snap.buildings[bi];
            e["pos"] = new List<object> { Ev.Round(b.x + b.w * 0.5), Ev.Round(b.y + b.h * 0.5) };
            EmitEvent(e);
        }

        void SpawnQueued(double t)
        {
            for (int i = 0; i < monsters.Count; i++)
            {
                var m = monsters[i];
                if (m.state != "door") continue;
                if (m.houseSlot < 0 || m.houseSlot >= L.houses.Count) continue;
                var h = L.houses[m.houseSlot];
                int cell = h.entranceFlat;
                if (cell < 0) continue;
                if (occ[cell] + EPS >= cellCap) continue;
                occ[cell] += 1.0;
                occupant[cell] = m.id;
                m.countsInOcc = true;
                m.cell = cell;
                m.fromCell = -1; m.toCell = -1;
                m.moving = false;
                m.zone = "road";
                m.state = "moving";
                m.spawned = true;
                totalSpawned++;
                if (m.wave >= 0 && m.wave < waves.Length) waves[m.wave].spawned++;
                var e = Ev.Make("spawn", t);
                e["id"] = m.id;
                e["house"] = m.houseBuilding;
                e["wave"] = m.wave + 1;
                e["cell"] = new List<object> { L.X(cell), L.Y(cell) };
                e["pos"] = new List<object> { Ev.Round(CellX(cell)), Ev.Round(CellY(cell)) };
                e["hp"] = m.hp;
                e["variant"] = new Dictionary<string, object>
                {
                    ["profession"] = m.profession, ["hair"] = m.hair, ["apron"] = m.apron, ["hat"] = m.hat
                };
                EmitEvent(e);
                lastProgressAt = t;
                MonsterStep(m, t);
            }
        }

        // ---------------- deadlock watchdog ----------------
        void UpdateDeadlockWatchdog(double t)
        {
            if (t - lastProgressAt < d.deadlockSeconds) return;
            if (t - lastDeadlockCheckAt < d.deadlockSeconds) return;
            bool anyActive = false;
            foreach (var m in monsters)
            {
                if (m.resolved || m.state == "stranded" || m.state == "stuck" || m.state == "attacking" || !m.spawned) continue;
                anyActive = true; break;
            }
            lastDeadlockCheckAt = t;
            if (!anyActive) { lastProgressAt = t; return; }
            deadlockResets++;
            lastProgressAt = t;
            foreach (var m in monsters)
            {
                if (m.resolved || m.state == "stranded" || m.state == "stuck" || m.state == "attacking" || !m.spawned) continue;
                bool wasMoving = m.moving;
                if (wasMoving) continue; // let in-flight moves finish
                ReleaseTarget(m);
                m.state = "waiting";
                m.waitRetryAt = t;
                m.queuePatienceAt = t;
                m.blockedSince = -1;
            }
        }

        // ---------------- kira ----------------
        void EmitKira(string state, double t, double t1, string reason)
        {
            var e = Ev.Make("kira", t);
            e["state"] = state;
            e["t0"] = Ev.Round(t);
            e["t1"] = Ev.Round(t1);
            e["reason"] = reason ?? "";
            if (state == "casting")
            {
                e["applyAt"] = Ev.Round(kiraStateUntil);
                e["cooldownUntil"] = Ev.Round(kiraCooldownUntil);
                e["radius"] = cfg.kiraRadius;
                e["cx"] = FountainCX;
                e["cy"] = FountainCY;
                e["castIndex"] = kiraCasts;
            }
            EmitEvent(e);
        }

        void BeginKindle(double t, double dur, string reason)
        {
            kiraState = "kindling";
            kiraStateUntil = t + dur;
            EmitKira("kindling", t, kiraStateUntil, reason);
        }

        void StartKiraCast(double t, string reason)
        {
            if (!cfg.kiraHolyFireEnabled) return;
            if (kiraState == "casting" || kiraState == "exhausted") return;
            kiraCasts++;
            kiraState = "casting";
            kiraStateUntil = t + cfg.kiraCastSeconds;
            kiraCastApplied = false;
            kiraCooldownUntil = t + cfg.kiraCooldown;
            EmitKira("casting", t, kiraStateUntil, reason);
        }

        void UpdateKira(double t)
        {
            if (!cfg.kiraHolyFireEnabled) return;
            if (!kiraInitialKindleDone)
            {
                kiraInitialKindleDone = true;
                if (cfg.kiraKindleSeconds > 0) BeginKindle(t, cfg.kiraKindleSeconds, "opening");
                else EmitKira("praying", t, -1, "opening");
            }
            // A.4: manual casts are ignored (no player intervention on day 10).
            if (kiraState == "kindling" && t + EPS >= kiraStateUntil)
            {
                kiraState = "praying"; kiraStateUntil = -1;
                EmitKira("praying", t, -1, "kindle_done");
            }
            if (kiraState == "casting" && t + EPS >= kiraStateUntil)
            {
                if (!kiraCastApplied) { kiraCastApplied = true; ApplyHolyFire(t); }
                kiraState = "exhausted"; kiraStateUntil = t + cfg.kiraExhaustSeconds;
                EmitKira("exhausted", t, kiraStateUntil, "cast_done");
            }
            if (kiraState == "exhausted" && t + EPS >= kiraStateUntil)
            {
                kiraState = "praying"; kiraStateUntil = -1;
                EmitKira("praying", t, -1, "recovered");
            }
            if (kiraAutoCastScheduled && kiraAutoCastAt >= 0 && t + EPS >= kiraAutoCastAt)
            {
                if ((kiraState == "praying" || kiraState == "kindling") && t + EPS >= kiraCooldownUntil)
                {
                    kiraAutoCastAt = -1;
                    StartKiraCast(t, "last_wave_auto");
                }
                else if (kiraState == "praying" && t + EPS < kiraCooldownUntil)
                {
                    kiraAutoCastAt = kiraCooldownUntil;
                }
            }
        }

        void ApplyHolyFire(double t)
        {
            double cx = FountainCX, cy = FountainCY, R = cfg.kiraRadius;
            var hits = new List<KeyValuePair<double, Monster>>();
            foreach (var m in monsters)
            {
                if (m.resolved || m.cell < 0) continue;
                double x, y;
                PosOf(m, t, out x, out y);
                double dx = x - cx, dy = y - cy;
                double d2 = dx * dx + dy * dy;
                if (d2 <= R * R + 1e-9) hits.Add(new KeyValuePair<double, Monster>(d2, m));
            }
            hits.Sort((a, b) => { int c = a.Key.CompareTo(b.Key); return c != 0 ? c : a.Value.id.CompareTo(b.Value.id); });
            int rescued = 0;
            for (int i = 0; i < hits.Count && i < cfg.kiraMaxRescueTargets; i++)
            {
                if (hits[i].Value.resolved) continue;
                if (Rescue(hits[i].Value, "holy_fire", t)) rescued++;
            }
            int removedFoot = 0, removedAsh = 0, keptBlood = 0, keptRelics = 0;
            if (cfg.kiraCleanseDust && cfg.marksEnabled)
            {
                foreach (var mk in marks)
                {
                    if (mk.removed) continue;
                    double mx = CellX(mk.cell), my = CellY(mk.cell);
                    double dx = mx - cx, dy = my - cy;
                    if (dx * dx + dy * dy > R * R + 1e-9) continue;
                    if (mk.kind == "foot") { RemoveMark(mk, t, "cleanse"); removedFoot++; }
                    else if (mk.kind == "ash") { RemoveMark(mk, t, "cleanse"); removedAsh++; }
                    else if (mk.kind == "blood") keptBlood++;
                    else if (mk.kind == "relic") keptRelics++;
                }
            }
            var e = Ev.Make("cleanse", t);
            e["cx"] = cx; e["cy"] = cy; e["radius"] = R;
            e["rescued"] = rescued;
            e["removedFootprints"] = removedFoot;
            e["removedAsh"] = removedAsh;
            e["keptBlood"] = keptBlood;
            e["keptRelics"] = keptRelics;
            EmitEvent(e);
        }

        // ---------------- defense ----------------
        double HasteScale(DecoState ds, double t)
        {
            double scale = 1.0;
            for (int i = ds.hasteBuffs.Count - 1; i >= 0; i--)
                if (ds.hasteBuffs[i].until <= t + EPS) ds.hasteBuffs.RemoveAt(i);
            foreach (var b in ds.hasteBuffs) if (b.intervalScale < scale) scale = b.intervalScale;
            if (scale < cfg.capMinHasteIntervalScale) scale = cfg.capMinHasteIntervalScale;
            if (scale > 1.0) scale = 1.0;
            return scale;
        }

        List<Monster> MonstersInRange(double cx, double cy, double range, double t)
        {
            var list = new List<Monster>();
            double r2 = range * range + 1e-9;
            foreach (var m in monsters)
            {
                if (m.resolved || m.cell < 0) continue;
                double x, y;
                PosOf(m, t, out x, out y);
                double dx = x - cx, dy = y - cy;
                if (dx * dx + dy * dy <= r2) list.Add(m);
            }
            return list;
        }

        void ApplyShieldTick(DecoState ds, double t)
        {
            double R = ds.rule.range;
            double r2 = R * R + 1e-9;
            foreach (var m in monsters)
            {
                if (m.resolved || m.cell < 0) continue;
                double x, y;
                PosOf(m, t, out x, out y);
                double dx = x - ds.cx, dy = y - ds.cy;
                if (dx * dx + dy * dy > r2) continue;
                ApplySlow(m, ds.rule.slowMult, ds.shieldUntil, t);
                if (cfg.capShieldReapplySeconds > 0 && t + EPS < m.shieldNextAllowedAt) continue;
                if (m.attackPausedUntil < ds.shieldUntil)
                {
                    m.attackPausedUntil = ds.shieldUntil;
                    m.attackPausedBy = ds.buildingIndex;
                    if (cfg.capShieldReapplySeconds > 0) m.shieldNextAllowedAt = ds.shieldUntil + cfg.capShieldReapplySeconds;
                    if (m.windingUp)
                    {
                        CancelWindup(m, "shield", t, ds.buildingIndex);
                        if (m.nextWindupAt < ds.shieldUntil) m.nextWindupAt = ds.shieldUntil;
                    }
                }
            }
        }

        void UpdateDefenses(double t)
        {
            foreach (var ds in decos)
            {
                if (!ds.active || ds.rule == null) continue;
                if (ds.family == "angel" && ds.shieldUntil > 0 && t + EPS < ds.shieldUntil) ApplyShieldTick(ds, t);
                if (t + EPS < ds.nextFireAt) continue;
                if (ds.family == "lamp") FireLamp(ds, t);
                else if (ds.family == "tree") FireTree(ds, t);
                else if (ds.family == "flowerbed") FireFlowerbed(ds, t);
                else if (ds.family == "angel") FireAngel(ds, t);
                else if (ds.family == "barrier") FireBarrier(ds, t);
                else ds.nextFireAt = t + ds.rule.interval;
            }
            foreach (var s in shops)
            {
                if (!s.active || s.rule == null || s.destroyed) continue;
                if (t + EPS < s.nextFireAt) continue;
                if (s.family == "bakery") FireSupply(s, t);
                else if (s.family == "flower_shop") FirePurify(s, t);
                else if (s.family == "cafe") FireHaste(s, t);
                else if (s.family == "clock_shop") FireSlow(s, t);
                else s.nextFireAt = t + s.rule.interval;
            }
        }

        void FireLamp(DecoState ds, double t)
        {
            var rule = ds.rule;
            var inRange = MonstersInRange(ds.cx, ds.cy, rule.range, t);
            if (inRange.Count == 0) { ds.nextFireAt = t + Math.Min(0.25, rule.interval); return; }
            inRange.Sort((a, b) =>
            {
                double ax, ay, bx, by;
                PosOf(a, t, out ax, out ay); PosOf(b, t, out bx, out by);
                double da = (ax - ds.cx) * (ax - ds.cx) + (ay - ds.cy) * (ay - ds.cy);
                double db = (bx - ds.cx) * (bx - ds.cx) + (by - ds.cy) * (by - ds.cy);
                int c = da.CompareTo(db);
                return c != 0 ? c : a.id.CompareTo(b.id);
            });
            var targets = new List<Monster>();
            for (int i = 0; i < inRange.Count && i < Math.Max(1, rule.maxTargets); i++) targets.Add(inRange[i]);
            double scale = HasteScale(ds, t);
            double nextReady = t + rule.interval * scale;
            ds.nextFireAt = nextReady;
            ds.lastTriggerAt = t;
            ds.awakenAt = t - 0.3;
            AddStat(ds.buildingIndex, "triggers", 1);
            var e = Ev.Make("bolt", t);
            e["deco"] = ds.buildingIndex;
            e["family"] = "lamp";
            e["awakenAt"] = Ev.Round(Math.Max(0, t - 0.3));
            e["t0"] = Ev.Round(t);
            e["t1"] = Ev.Round(t + 0.25);
            e["nextReady"] = Ev.Round(nextReady);
            e["from"] = new List<object> { Ev.Round(ds.cx), Ev.Round(ds.cy) };
            var ids = new List<object>();
            var to = new List<object>();
            double dmg = rule.damage;
            if (rule.switchPenaltySeconds > 0 && ds.lastPrimaryTargetId >= 0 && ds.lastPrimaryTargetId != targets[0].id)
            {
                nextReady += rule.switchPenaltySeconds;
                ds.nextFireAt = nextReady;
                e["nextReady"] = Ev.Round(nextReady);
            }
            if (rule.switchPenaltySeconds > 0) ds.lastPrimaryTargetId = targets[0].id;
            e["dmg"] = dmg;
            for (int ti = 0; ti < targets.Count; ti++)
            {
                var m = targets[ti];
                double x, y;
                PosOf(m, t, out x, out y);
                ids.Add(m.id);
                to.Add(new List<object> { Ev.Round(x), Ev.Round(y) });
                double mult = ti == 0 ? 1.0 : Math.Pow(rule.falloff, ti);
                DamageMonster(m, dmg * mult, "lamp", ds.buildingIndex, t);
            }
            e["targets"] = ids;
            e["to"] = to;
            EmitEvent(e);
        }

        void FireTree(DecoState ds, double t)
        {
            var rule = ds.rule;
            var inRange = MonstersInRange(ds.cx, ds.cy, rule.range, t);
            if (inRange.Count == 0) { ds.nextFireAt = t + Math.Min(0.25, rule.interval); return; }
            inRange.Sort((a, b) =>
            {
                double ax, ay, bx, by;
                PosOf(a, t, out ax, out ay); PosOf(b, t, out bx, out by);
                double da = (ax - ds.cx) * (ax - ds.cx) + (ay - ds.cy) * (ay - ds.cy);
                double db = (bx - ds.cx) * (bx - ds.cx) + (by - ds.cy) * (by - ds.cy);
                int c = da.CompareTo(db);
                return c != 0 ? c : a.id.CompareTo(b.id);
            });
            int maxT = Math.Max(1, rule.maxTargets);
            double scale = HasteScale(ds, t);
            double nextReady = t + rule.interval * scale;
            ds.nextFireAt = nextReady;
            ds.lastTriggerAt = t;
            ds.awakenAt = t - 0.3;
            AddStat(ds.buildingIndex, "triggers", 1);
            var e = Ev.Make("roots", t);
            e["deco"] = ds.buildingIndex;
            e["family"] = "tree";
            e["awakenAt"] = Ev.Round(Math.Max(0, t - 0.3));
            e["t0"] = Ev.Round(t);
            e["t1"] = Ev.Round(t + Math.Max(0.5, rule.stunSeconds));
            e["nextReady"] = Ev.Round(nextReady);
            e["from"] = new List<object> { Ev.Round(ds.cx), Ev.Round(ds.cy) };
            e["dmg"] = rule.damage;
            e["stun"] = rule.stunSeconds;
            var ids = new List<object>();
            var to = new List<object>();
            var picked = new List<Monster>();
            for (int i = 0; i < inRange.Count && i < maxT; i++) picked.Add(inRange[i]);
            if (rule.switchPenaltySeconds > 0 && ds.lastPrimaryTargetId >= 0 && ds.lastPrimaryTargetId != picked[0].id)
            {
                nextReady += rule.switchPenaltySeconds;
                ds.nextFireAt = nextReady;
                e["nextReady"] = Ev.Round(nextReady);
            }
            if (rule.switchPenaltySeconds > 0) ds.lastPrimaryTargetId = picked[0].id;
            for (int pi = 0; pi < picked.Count; pi++)
            {
                var m = picked[pi];
                double x, y;
                PosOf(m, t, out x, out y);
                ids.Add(m.id);
                to.Add(new List<object> { Ev.Round(x), Ev.Round(y) });
                double mult = pi == 0 ? 1.0 : Math.Pow(rule.falloff, pi);
                if (rule.stunSeconds > 0 && !m.resolved && m.cell >= 0)
                {
                    double stun = rule.stunSeconds * mult;
                    if (cfg.stunImmunitySeconds > 0 && t + EPS < m.stunImmuneUntil) stun = 0;
                    if (stun > 0 && cfg.capStunDiminishFactor < 1.0)
                    {
                        m.stunChain = t + EPS < m.stunChainUntil ? m.stunChain + 1 : 1;
                        m.stunChainUntil = t + cfg.capStunDiminishWindow;
                        double dm = Math.Pow(cfg.capStunDiminishFactor, m.stunChain - 1);
                        if (dm < cfg.capStunDiminishMin) dm = cfg.capStunDiminishMin;
                        stun *= dm;
                    }
                    if (stun > 0)
                    {
                        if (m.moving) SetMoveEnd(m, m.tMoveEnd + stun, t, "stun");
                        double su = t + stun;
                        if (su > m.stunUntil) m.stunUntil = su;
                        if (m.windingUp) { CancelWindup(m, "stun", t); if (m.nextWindupAt < su) m.nextWindupAt = su; }
                        if (cfg.stunImmunitySeconds > 0) m.stunImmuneUntil = su + cfg.stunImmunitySeconds;
                    }
                }
                DamageMonster(m, rule.damage * mult, "tree", ds.buildingIndex, t);
            }
            e["targets"] = ids;
            e["to"] = to;
            EmitEvent(e);
        }

        void FireFlowerbed(DecoState ds, double t)
        {
            var rule = ds.rule;
            var inRange = MonstersInRange(ds.cx, ds.cy, rule.range, t);
            if (inRange.Count == 0) { ds.nextFireAt = t + Math.Min(0.25, rule.interval); return; }
            inRange.Sort((a, b) =>
            {
                double ax, ay, bx, by;
                PosOf(a, t, out ax, out ay); PosOf(b, t, out bx, out by);
                double da = (ax - FountainCX) * (ax - FountainCX) + (ay - FountainCY) * (ay - FountainCY);
                double db = (bx - FountainCX) * (bx - FountainCX) + (by - FountainCY) * (by - FountainCY);
                int c = da.CompareTo(db);
                return c != 0 ? c : a.id.CompareTo(b.id);
            });
            double scale = HasteScale(ds, t);
            double nextReady = t + rule.interval * scale;
            ds.nextFireAt = nextReady;
            ds.lastTriggerAt = t;
            ds.awakenAt = t - 0.3;
            AddStat(ds.buildingIndex, "triggers", 1);
            var e = Ev.Make("lotus", t);
            e["deco"] = ds.buildingIndex;
            e["family"] = "flowerbed";
            e["awakenAt"] = Ev.Round(Math.Max(0, t - 0.3));
            e["t0"] = Ev.Round(t);
            e["t1"] = Ev.Round(t + 0.8);
            e["nextReady"] = Ev.Round(nextReady);
            e["from"] = new List<object> { Ev.Round(ds.cx), Ev.Round(ds.cy) };
            var ids = new List<object>();
            var to = new List<object>();
            int maxT = Math.Max(1, rule.rescueCount > 0 ? rule.rescueCount : 1);
            for (int i = 0; i < inRange.Count && i < maxT; i++)
            {
                var m = inRange[i];
                double x, y;
                PosOf(m, t, out x, out y);
                ids.Add(m.id);
                to.Add(new List<object> { Ev.Round(x), Ev.Round(y) });
                if (Rescue(m, "flowerbed", t)) AddStat(ds.buildingIndex, "rescues", 1);
            }
            e["targets"] = ids;
            e["to"] = to;
            EmitEvent(e);
        }

        void FireAngel(DecoState ds, double t)
        {
            var rule = ds.rule;
            double scale = HasteScale(ds, t);
            double nextReady = t + rule.interval * scale;
            ds.nextFireAt = nextReady;
            ds.lastTriggerAt = t;
            ds.awakenAt = t - 0.3;
            ds.shieldUntil = t + rule.shieldSeconds;
            AddStat(ds.buildingIndex, "triggers", 1);
            ApplyShieldTick(ds, t);
            var e = Ev.Make("shield", t);
            e["deco"] = ds.buildingIndex;
            e["family"] = "angel";
            e["awakenAt"] = Ev.Round(Math.Max(0, t - 0.3));
            e["t0"] = Ev.Round(t);
            e["t1"] = Ev.Round(ds.shieldUntil);
            e["nextReady"] = Ev.Round(nextReady);
            e["x"] = Ev.Round(ds.cx);
            e["y"] = Ev.Round(ds.cy);
            e["range"] = rule.range;
            e["slowMult"] = rule.slowMult;
            var ids = new List<object>();
            foreach (var m in MonstersInRange(ds.cx, ds.cy, rule.range, t)) ids.Add(m.id);
            e["targets"] = ids;
            EmitEvent(e);
        }

        double RectDistance(double cx, double cy, int x, int y, int w, int h)
        {
            double dx = cx < x ? x - cx : (cx > x + w ? cx - (x + w) : 0);
            double dy = cy < y ? y - cy : (cy > y + h ? cy - (y + h) : 0);
            return Math.Sqrt(dx * dx + dy * dy);
        }

        void FireSupply(ShopState s, double t)
        {
            var rule = s.rule;
            if (rule.requireFountainInRange && DistToFountainRect(s.cx, s.cy) > rule.range + EPS)
            {
                s.nextFireAt = t + 1.0;
                return;
            }
            int best = -1; double bestRatio = 2.0, bestDist = 1e18;
            foreach (int bi in L.attackable)
            {
                if (!bAlive[bi]) continue;
                if (bHp[bi] >= bMaxHp[bi] - 1e-9) continue;
                if (bRepairRemaining[bi] <= 1e-9) continue;
                var b = snap.buildings[bi];
                double dd = RectDistance(s.cx, s.cy, b.x, b.y, b.w, b.h);
                if (dd > rule.range + EPS) continue;
                double ratio = bHp[bi] / bMaxHp[bi];
                if (ratio < bestRatio - 1e-9 || (Math.Abs(ratio - bestRatio) <= 1e-9 && (dd < bestDist - 1e-9 || (Math.Abs(dd - bestDist) <= 1e-9 && (best < 0 || bi < best)))))
                {
                    best = bi; bestRatio = ratio; bestDist = dd;
                }
            }
            if (best < 0) { s.nextFireAt = t + Math.Min(0.5, rule.interval); return; }
            for (int hi = healRecentTimes.Count - 1; hi >= 0; hi--)
            {
                if (healRecentTimes[hi] <= t - 1.0 + EPS)
                {
                    healRecentTimes.RemoveAt(hi);
                    healRecentAmounts.RemoveAt(hi);
                }
            }
            double recentSum = 0;
            foreach (double hv in healRecentAmounts) recentSum += hv;
            double allowed = cfg.capMaxHealsPerSecond - recentSum;
            double missing = bMaxHp[best] - bHp[best];
            double amt = Math.Min(rule.heal, Math.Min(allowed, Math.Min(missing, bRepairRemaining[best])));
            if (amt <= EPS) { s.nextFireAt = t + Math.Min(1.0, rule.interval); return; }
            double hpBefore = bHp[best];
            bHp[best] += amt;
            bRepairRemaining[best] -= amt;
            repairTotal += amt;
            buildingRepairs++;
            healRecentTimes.Add(t);
            healRecentAmounts.Add(amt);
            double nextReady = t + rule.interval;
            s.nextFireAt = nextReady;
            s.lastTriggerAt = t;
            UpdateTierIfStageChanged(best, t, hpBefore, s.buildingIndex, "repair");
            AddStat(s.buildingIndex, "triggers", 1);
            AddStat(s.buildingIndex, "heals", amt);
            var e = Ev.Make("shop", t);
            e["shop"] = s.buildingIndex;
            e["family"] = "bakery";
            e["support"] = "supply";
            e["label"] = "补给";
            e["awakenAt"] = Ev.Round(Math.Max(0, t - 0.3));
            e["t0"] = Ev.Round(t);
            e["t1"] = Ev.Round(t + 0.8);
            e["nextReady"] = Ev.Round(nextReady);
            e["from"] = new List<object> { Ev.Round(s.cx), Ev.Round(s.cy) };
            e["target"] = best;
            e["buildingUid"] = snap.buildings[best].uid;
            e["heal"] = Ev.Round(amt, 3);
            e["hpBefore"] = Ev.Round(hpBefore, 3);
            e["hpAfter"] = Ev.Round(bHp[best], 3);
            e["hpMax"] = Ev.Round(bMaxHp[best], 3);
            EmitEvent(e);
            lastProgressAt = t;
        }

        void UpdateTierIfStageChanged(int bi, double t, double hpBefore, int byShop, string cause)
        {
            string oldStage = bStage[bi];
            string newStage = DamageStage(bHp[bi], bMaxHp[bi]);
            bStage[bi] = newStage;
            if (newStage == oldStage) return;
            var se = BuildingEvent("building_damage_stage", bi, null, 0, t, hpBefore, bHp[bi]);
            se["prevStage"] = oldStage;
            se["cause"] = cause;
            if (byShop >= 0) se["byShop"] = byShop;
            EmitEvent(se);
        }

        void FirePurify(ShopState s, double t)
        {
            var rule = s.rule;
            var inRange = MonstersInRange(s.cx, s.cy, rule.range, t);
            if (inRange.Count == 0) { s.nextFireAt = t + 0.5; return; }
            inRange.Sort((a, b) =>
            {
                double ax, ay, bx, by;
                PosOf(a, t, out ax, out ay); PosOf(b, t, out bx, out by);
                double da = (ax - FountainCX) * (ax - FountainCX) + (ay - FountainCY) * (ay - FountainCY);
                double db = (bx - FountainCX) * (bx - FountainCX) + (by - FountainCY) * (by - FountainCY);
                int c = da.CompareTo(db);
                return c != 0 ? c : a.id.CompareTo(b.id);
            });
            var m = inRange[0];
            double x, y;
            PosOf(m, t, out x, out y);
            double nextReady = t + rule.interval;
            if (!Rescue(m, "shop_purify", t)) { s.nextFireAt = t + 0.5; return; }
            s.nextFireAt = nextReady;
            s.lastTriggerAt = t;
            AddStat(s.buildingIndex, "triggers", 1);
            AddStat(s.buildingIndex, "rescues", 1);
            var e = Ev.Make("shop", t);
            e["shop"] = s.buildingIndex;
            e["family"] = "flower_shop";
            e["support"] = "purify";
            e["label"] = "净化";
            e["awakenAt"] = Ev.Round(Math.Max(0, t - 0.3));
            e["t0"] = Ev.Round(t);
            e["t1"] = Ev.Round(t + 0.4);
            e["nextReady"] = Ev.Round(nextReady);
            e["from"] = new List<object> { Ev.Round(s.cx), Ev.Round(s.cy) };
            e["targets"] = new List<object> { m.id };
            e["to"] = new List<object> { new List<object> { Ev.Round(x), Ev.Round(y) } };
            EmitEvent(e);
        }

        void FireHaste(ShopState s, double t)
        {
            var rule = s.rule;
            double nextReady = t + rule.interval;
            var targets = new List<int>();
            foreach (var ds in decos)
            {
                if (!ds.active) continue;
                double dx = ds.cx - s.cx, dy = ds.cy - s.cy;
                if (dx * dx + dy * dy > rule.range * rule.range + EPS) continue;
                ds.hasteBuffs.Add(new HasteBuff { shopBuilding = s.buildingIndex, until = t + rule.durationSeconds, intervalScale = rule.intervalScale });
                targets.Add(ds.buildingIndex);
            }
            if (targets.Count == 0) { s.nextFireAt = t + 1.0; return; }
            s.nextFireAt = nextReady;
            s.lastTriggerAt = t;
            AddStat(s.buildingIndex, "triggers", 1);
            AddStat(s.buildingIndex, "hastedTargets", targets.Count);
            var e = Ev.Make("shop", t);
            e["shop"] = s.buildingIndex;
            e["family"] = "cafe";
            e["support"] = "haste";
            e["label"] = "加速";
            e["awakenAt"] = Ev.Round(Math.Max(0, t - 0.3));
            e["t0"] = Ev.Round(t);
            e["t1"] = Ev.Round(t + rule.durationSeconds);
            e["nextReady"] = Ev.Round(nextReady);
            e["from"] = new List<object> { Ev.Round(s.cx), Ev.Round(s.cy) };
            e["targets"] = new List<object>(targets.ConvertAll(x => (object)x));
            e["intervalScale"] = rule.intervalScale;
            EmitEvent(e);
        }

        void FireSlow(ShopState s, double t)
        {
            var rule = s.rule;
            var inRange = MonstersInRange(s.cx, s.cy, rule.range, t);
            if (inRange.Count == 0) { s.nextFireAt = t + 0.5; return; }
            double nextReady = t + rule.interval;
            s.nextFireAt = nextReady;
            s.lastTriggerAt = t;
            AddStat(s.buildingIndex, "triggers", 1);
            var ids = new List<object>();
            var to = new List<object>();
            foreach (var m in inRange)
            {
                double x, y;
                PosOf(m, t, out x, out y);
                ids.Add(m.id);
                to.Add(new List<object> { Ev.Round(x), Ev.Round(y) });
                ApplySlow(m, rule.slowMult, t + rule.durationSeconds, t);
                AddStat(s.buildingIndex, "slowed", 1);
            }
            var e = Ev.Make("shop", t);
            e["shop"] = s.buildingIndex;
            e["family"] = "clock_shop";
            e["support"] = "slow";
            e["label"] = "减速";
            e["awakenAt"] = Ev.Round(Math.Max(0, t - 0.3));
            e["t0"] = Ev.Round(t);
            e["t1"] = Ev.Round(t + rule.durationSeconds);
            e["nextReady"] = Ev.Round(nextReady);
            e["from"] = new List<object> { Ev.Round(s.cx), Ev.Round(s.cy) };
            e["targets"] = ids;
            e["to"] = to;
            e["slowMult"] = rule.slowMult;
            EmitEvent(e);
        }

        // ---------------- building attacks ----------------
        Dictionary<string, object> BuildingEvent(string type, int bi, Monster attacker, int dirIdx, double t, double hpBefore, double hpAfter)
        {
            var b = snap.buildings[bi];
            var db = L.buildings[bi];
            var e = Ev.Make(type, t);
            e["schema"] = EventSchema;
            e["time"] = Ev.Round(t);
            e["building"] = bi;
            e["buildingUid"] = b.uid;
            e["buildingIndex"] = bi;
            e["buildingTypeId"] = string.IsNullOrEmpty(b.baseId) ? b.defId : b.baseId;
            e["buildingKind"] = KindName(db.kind);
            e["styleId"] = string.IsNullOrEmpty(b.styleId) ? b.defId : b.styleId;
            e["rotation"] = b.rot;
            e["gridX"] = b.x; e["gridY"] = b.y; e["gridW"] = b.w; e["gridH"] = b.h;
            e["hpBefore"] = Ev.Round(hpBefore, 3);
            e["hpAfter"] = Ev.Round(hpAfter, 3);
            e["hpMax"] = Ev.Round(bMaxHp[bi], 3);
            e["damageStage"] = DamageStage(hpAfter, bMaxHp[bi]);
            e["attackerUid"] = attacker != null ? attacker.id : 0;
            e["attackerHouse"] = attacker != null ? attacker.houseBuilding : -1;
            e["attackDir"] = L.dirName[dirIdx & 3];
            e["attackDirIndex"] = dirIdx & 3;
            e["attackCell"] = attacker != null && attacker.cell >= 0
                ? (object)new List<object> { L.X(attacker.cell), L.Y(attacker.cell) } : null;
            e["seed"] = cfg.seed;
            return e;
        }

        void UpdateAttacks(double t)
        {
            int attackingNow = 0;
            Array.Clear(attackersPerBuilding, 0, attackersPerBuilding.Length);
            foreach (var m in monsters)
            {
                if (m.resolved || m.state != "attacking") continue;
                attackingNow++;
                if (m.targetBuilding >= 0 && m.targetBuilding < attackersPerBuilding.Length)
                {
                    int c = ++attackersPerBuilding[m.targetBuilding];
                    if (c > maxAttackersOnOneBuilding) maxAttackersOnOneBuilding = c;
                }
            }
            if (attackingNow > maxSimultaneousAttackers) maxSimultaneousAttackers = attackingNow;
            for (int i = 0; i < monsters.Count; i++)
            {
                var m = monsters[i];
                if (m.resolved || m.state != "attacking") continue;
                if (m.targetBuilding < 0 || m.targetSlot < 0 || !bAlive[m.targetBuilding])
                {
                    CancelWindup(m, "target_destroyed", t);
                    ReleaseTarget(m);
                    m.state = "waiting";
                    ClearTransit(m);
                    m.waitRetryAt = t;
                    continue;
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
                        int tbi = m.targetBuilding;
                        if (tbi < 0 || !bAlive[tbi]) continue;
                        double hpBefore = bHp[tbi];
                        ApplyBuildingHit(m, tbi, t);
                        double cooldown = Math.Max(0.05, cfg.attackInterval - cfg.windupSeconds);
                        m.nextWindupAt = t + cooldown;
                        if (d.IsMarch && m.raidHitsLeft > 0 && !m.resolved)
                        {
                            m.raidHitsLeft--;
                            if (m.raidHitsLeft <= 0 && bAlive[tbi] && m.state == "attacking")
                            {
                                ReleaseTarget(m);
                                m.state = "waiting";
                                m.blockedSince = -1;
                                if (m.role == "raider") { m.raidCooldownUntil = t + d.raidRetrySeconds; m.raidHitsLeft = d.raidHits; }
                                continue;
                            }
                        }
                        if (!bAlive[tbi] || m.state != "attacking") continue;
                    }
                }
                else if (t + EPS >= m.nextWindupAt)
                {
                    m.windingUp = true;
                    m.tWindupEnd = t + Math.Max(0.01, cfg.windupSeconds * (d.IsMarch ? m.prepScale : 1.0));
                    windups++;
                    var e = Ev.Make("windup", t);
                    e["id"] = m.id;
                    e["house"] = m.houseBuilding;
                    e["wave"] = m.wave + 1;
                    e["building"] = m.targetBuilding;
                    e["buildingUid"] = snap.buildings[m.targetBuilding].uid;
                    e["slot"] = new List<object> { L.X(m.cell), L.Y(m.cell) };
                    e["end"] = Ev.Round(m.tWindupEnd);
                    e["dmg"] = cfg.attackDamage;
                    EmitEvent(e);
                }
            }
        }

        void ApplyBuildingHit(Monster attacker, int bi, double t)
        {
            if (r72HoldDamage) return;
            if (!bAlive[bi]) return;
            int dirIdx = L.AttackDirIndex(attacker.cell, snap.buildings[bi]);
            double hpBefore = bHp[bi];
            double wardMult = d.IsMarch ? WardMult(bi) : 1.0;
            int wardDeco = d.IsMarch ? WardDeco(bi) : -1;
            double rawDmg = Math.Max(0, cfg.attackDamage);
            double dmg = Math.Min(rawDmg * wardMult, hpBefore);
            double hpAfter = Math.Max(0, hpBefore - dmg);
            if (wardDeco >= 0) AddStat(wardDeco, "wardSaved", rawDmg - dmg);
            bHp[bi] = hpAfter;
            string oldStage = bStage[bi];
            string newStage = DamageStage(hpAfter, bMaxHp[bi]);
            bStage[bi] = newStage;
            bHitsTaken[bi]++;
            if (attacker.houseBuilding >= 0) { bHitsDealt[attacker.houseBuilding]++; houseAttacks[attacker.houseBuilding]++; }
            attacker.attacksLanded++;
            attacksLanded++;
            damageDealt += (hpBefore - hpAfter);
            if (attacker.wave >= 0 && attacker.wave < waves.Length)
            {
                var wv = waves[attacker.wave];
                wv.attacks++;
                wv.damage += (hpBefore - hpAfter);
            }
            var e = BuildingEvent("building_hit", bi, attacker, dirIdx, t, hpBefore, hpAfter);
            e["prevStage"] = oldStage;
            if (d.IsMarch) { e["wardMult"] = Ev.Round(wardMult, 3); if (wardDeco >= 0) e["wardDeco"] = wardDeco; }
            EmitEvent(e);
            if (newStage != oldStage)
            {
                var se = BuildingEvent("building_damage_stage", bi, attacker, dirIdx, t, hpBefore, hpAfter);
                se["prevStage"] = oldStage;
                EmitEvent(se);
            }
            lastProgressAt = t;
            if (hpAfter <= 1e-9) DestroyBuilding(bi, attacker, dirIdx, t, hpBefore);
        }

        void DestroyBuilding(int bi, Monster attacker, int dirIdx, double t, double hpBefore)
        {
            if (!bAlive[bi]) return;
            bAlive[bi] = false;
            bDestroyedAt[bi] = t;
            bDestroyedBy[bi] = attacker != null ? attacker.id : -1;
            buildingsDestroyed++;
            var db = L.buildings[bi];
            if (db.kind == BuildingKind.Residence) residencesDestroyed++;
            else if (db.kind == BuildingKind.Shop)
            {
                shopsDestroyed++;
                int si;
                if (shopStatByBuilding.TryGetValue(bi, out si)) { shops[si].destroyed = true; shops[si].active = false; }
            }
            else if (db.kind == BuildingKind.OceanHeart) heartDestroyed = true;
            ReleaseTargetsForBuilding(bi, t);
            var e = BuildingEvent("building_destroyed", bi, attacker, dirIdx, t, hpBefore, 0);
            e["destroyedAt"] = Ev.Round(t);
            e["collapseSeconds"] = 0.6;
            EmitEvent(e);
            if (db.kind == BuildingKind.OceanHeart)
            {
                var he = BuildingEvent("ocean_heart_destroyed", bi, attacker, dirIdx, t, hpBefore, 0);
                EmitEvent(he);
            }
            lastProgressAt = t;
        }

        void CleanupDissipations(double t)
        {
            for (int i = 0; i < monsters.Count; i++)
            {
                var m = monsters[i];
                if (m.state == "dissipating" && t + EPS >= m.tDissipateEnd) m.state = "dissipated";
            }
        }

        void UpdateControlStreaks(double t)
        {
            foreach (var m in monsters)
            {
                if (m.resolved || m.state == "stranded" || !m.spawned || m.cell < 0) { m.curStunStreak = 0; m.curPauseStreak = 0; continue; }
                if (m.stunUntil > t + EPS) m.curStunStreak += dt; else m.curStunStreak = 0;
                if (m.attackPausedUntil > t + EPS) m.curPauseStreak += dt; else m.curPauseStreak = 0;
                int sm = (int)Math.Round(m.curStunStreak * 1000);
                int pm = (int)Math.Round(m.curPauseStreak * 1000);
                if (sm > maxStunStreakMs) maxStunStreakMs = sm;
                if (pm > maxPauseStreakMs) maxPauseStreakMs = pm;
            }
        }

        // ---------------- end ----------------
        void CheckEnd(double t)
        {
            if (ended) return;
            if (d.IsMarch && fountainDestroyed)
            {
                End("bad", "fountain_destroyed");
                return;
            }
            if (buildingsTotalAttackable > 0 && CountBuildingsAlive() == 0)
            {
                End("bad", "all_attackable_buildings_destroyed");
                return;
            }
            if (d.IsMarch && d.dawnSeconds > 0 && t + EPS >= d.dawnSeconds)
            {
                if (strandedResidents > 0) { End("stalled", "residents_stranded"); return; }
                End("survived", "dawn");
                return;
            }
            if (nextWaveIndex >= waves.Length)
            {
                bool allSpawned = true;
                bool allDone = true;
                bool anyStuck = false;
                foreach (var m in monsters)
                {
                    if (m.state == "stranded") continue;
                    if (!m.resolved && m.state != "stuck" && !m.spawned) allSpawned = false;
                    if (!m.resolved && m.state != "stuck") allDone = false;
                    if (!m.resolved && m.state == "stuck") anyStuck = true;
                }
                if (allSpawned && allDone)
                {
                    if (anyStuck && CountBuildingsAlive() > 0)
                    {
                        End("stalled", "no_reachable_target");
                        return;
                    }
                    // R10 march: residents cut off from the fountain (no road) never count as a win.
                    if (d.IsMarch && strandedResidents > 0 && !fountainDestroyed)
                    {
                        End("stalled", "residents_stranded");
                        return;
                    }
                    // R7: let Kira's scheduled last-wave auto cast finish before closing a survived battle.
                    bool castPending = cfg.kiraHolyFireEnabled && (kiraState == "casting" || (kiraAutoCastScheduled && kiraAutoCastAt >= 0));
                    if (!castPending)
                    {
                        End("survived", "all_residents_resolved");
                        return;
                    }
                }
            }
            if (t + EPS >= cfg.maxDurationSeconds) End("timeout", "max_duration");
        }

        void ComputeEndgameInfo(string rawRes, double tEnd)
        {
            endgameStart = -1; endgameVerified = false; watchSecondsAuto = tEnd; watchSecondsCompressed = tEnd; endgameRemainingMonsters = 0;
            if (!d.endgameDetect) return;
            if (rawRes != "bad" || invalidLayout) return;
            double lastElim = -1;
            foreach (var e in events)
            {
                string ty = e["type"] as string;
                if (ty == "rescue" || ty == "dissipate")
                {
                    double et = Convert.ToDouble(e["t"], CultureInfo.InvariantCulture);
                    if (et > lastElim) lastElim = et;
                }
            }
            if (lastElim <= 1e-9 || lastElim >= tEnd - 1e-9) return;
            int remaining = 0;
            foreach (var m in monsters)
            {
                if (m.resolved || m.state == "stranded") continue;
                if (m.tResolved > 0 && m.tResolved <= lastElim + 1e-9) continue;
                // monster alive beyond lastElim (spawned or pending)
                remaining++;
            }
            if (remaining <= 0) return;
            double after = 0;
            foreach (var e in events)
            {
                string ty = e["type"] as string;
                if (ty != "rescue" && ty != "dissipate") continue;
                double et = Convert.ToDouble(e["t"], CultureInfo.InvariantCulture);
                if (et > lastElim + 1e-9) after++;
            }
            if (after > 0) return;
            endgameStart = lastElim;
            double firstHit = -1;
            foreach (var e in events)
            {
                string ty = e["type"] as string;
                if (ty != "building_hit" && ty != "building_destroyed") continue;
                double et = Convert.ToDouble(e["t"], CultureInfo.InvariantCulture);
                if (et >= lastElim - 1e-9) { if (firstHit < 0 || et < firstHit) firstHit = et; }
            }
            if (firstHit >= 0 && firstHit - lastElim > 15.0 + 1e-9) endgameStart = firstHit;
            endgameRemainingMonsters = remaining;
            endgameVerified = true;
            double span = Math.Max(0, tEnd - endgameStart);
            watchSecondsAuto = endgameStart + span / Math.Max(1.0, d.endgameAutoSpeed);
            // compressed playback: keep consequential (building hit/destroy) events with capped gaps
            var times = new List<double>();
            foreach (var e in events)
            {
                string ty = e["type"] as string;
                if (ty != "building_hit" && ty != "building_destroyed" && ty != "ocean_heart_destroyed") continue;
                double et = Convert.ToDouble(e["t"], CultureInfo.InvariantCulture);
                if (et >= endgameStart - 1e-9) times.Add(et);
            }
            double comp = endgameStart;
            double prev = endgameStart;
            foreach (double et in times)
            {
                double gap = Math.Max(0, et - prev);
                comp += Math.Min(gap, d.endgameCompressGap);
                prev = et;
            }
            comp += Math.Min(Math.Max(0, tEnd - prev), d.endgameCompressGap);
            watchSecondsCompressed = Math.Max(endgameStart, Math.Min(tEnd, comp));
        }

        string MapRawEnding(string res, bool ng)
        {
            if (res == "bad") return "bad";
            if (res == "survived")
            {
                bool heartAlive = heartBuilt && !heartDestroyed;
                if (ng && heartAlive) return "true";
                return "normal";
            }
            return "none";
        }

        public void End(string res, string reason)
        {
            if (ended) return;
            ended = true;
            endTick = tick;
            rawOutcome = res;
            outcomeReason = reason ?? "";
            string rawEndingP1 = MapRawEnding(res, false);
            string rawEndingNg = MapRawEnding(res, true);
            if (invalidLayout)
            {
                outcome = "invalid";
                ending = "none"; endingP1 = "none"; endingNg = "none";
            }
            else
            {
                if (res == "bad") outcome = "bad";
                else if (res == "survived") outcome = (cfg.endingNgPlus && heartBuilt && !heartDestroyed) ? "true" : "normal";
                else if (res == "timeout") outcome = "timeout";
                else if (res == "stalled") outcome = "stalled";
                else outcome = "invalid";
                endingP1 = rawEndingP1;
                endingNg = rawEndingNg;
                ending = (outcome == "bad" || outcome == "normal" || outcome == "true") ? outcome : "none";
            }
            ComputeEndgameInfo(res, now);
            var e = Ev.Make("battle_end", now);
            e["schema"] = EventSchema;
            e["time"] = Ev.Round(now);
            e["outcome"] = outcome;
            e["ending"] = ending;
            e["endingP1"] = endingP1;
            e["endingNg"] = endingNg;
            e["rawOutcome"] = res;
            e["rawEndingP1"] = rawEndingP1;
            e["rawEndingNg"] = rawEndingNg;
            e["invalid"] = invalidLayout;
            e["invalidReason"] = invalidLayout ? string.Join(";", invalidReasons) : "";
            e["reason"] = outcomeReason;
            e["durationSeconds"] = Ev.Round(now, 3);
            e["rawDurationSeconds"] = Ev.Round(now, 3);
            e["endgameStart"] = endgameStart >= 0 ? (object)Ev.Round(endgameStart, 3) : null;
            e["endgameVerified"] = endgameVerified;
            e["watchSecondsAuto"] = Ev.Round(watchSecondsAuto, 3);
            e["watchSecondsCompressed"] = Ev.Round(watchSecondsCompressed, 3);
            e["buildingsTotal"] = buildingsTotalAttackable;
            e["buildingsDestroyed"] = buildingsDestroyed;
            e["buildingsSurvived"] = CountBuildingsAlive();
            e["residencesTotal"] = residencesTotal; e["residencesDestroyed"] = residencesDestroyed;
            e["shopsTotal"] = shopsTotal; e["shopsDestroyed"] = shopsDestroyed;
            e["heartBuilt"] = heartBuilt; e["heartAlive"] = heartBuilt && !heartDestroyed;
            e["residentsTotal"] = residentsTotal;
            e["rescued"] = rescuedCount;
            e["dissipated"] = dissipatedCount;
            e["stranded"] = strandedResidents;
            e["seed"] = cfg.seed;
            e["ngPlus"] = cfg.endingNgPlus;
            EmitEvent(e);
            EmitSample();
        }

        Dictionary<string, object> MakeStartEvent()
        {
            var e = Ev.Make("start", 0);
            e["schema"] = EventSchema;
            e["time"] = 0;
            e["scenario"] = snap.id;
            e["title"] = snap.title;
            e["seed"] = cfg.seed;
            e["source"] = snap.source;
            e["width"] = snap.width; e["height"] = snap.height;
            e["battleMode"] = d.IsMarch ? "march" : "destroy";
            e["strategy"] = d.StrategyChar.ToString();
            e["residentTotal"] = monsters.Count;
            e["reachableResidents"] = residentsTotal - strandedList.Count;
            e["strandedResidents"] = strandedList.Count;
            e["waveCount"] = waves.Length;
            e["invalid"] = invalidLayout;
            e["invalidReason"] = invalidLayout ? string.Join(";", invalidReasons) : "";
            var wl = new List<object>();
            foreach (var w in waves)
            {
                wl.Add(new Dictionary<string, object>
                {
                    ["wave"] = w.index + 1, ["count"] = w.count, ["houses"] = new List<object>(w.houses.ConvertAll(x => (object)x))
                });
            }
            e["waves"] = wl;
            e["population"] = new Dictionary<string, object>
            {
                ["requested"] = populationRequested, ["allocated"] = populationAllocated,
                ["unassigned"] = populationUnassigned, ["basis"] = populationBasis, ["clamped"] = populationClamped
            };
            e["fountain"] = new Dictionary<string, object>
            {
                ["x"] = snap.fx, ["y"] = snap.fy, ["w"] = snap.fw, ["h"] = snap.fh
            };
            e["buildings"] = BuildBuildingInitList();
            e["config"] = ConfigSummary();
            foreach (var h in L.houses)
            {
                int bi = h.buildingIndex;
                var he = Ev.Make("house", 0);
                he["house"] = bi; he["state"] = houseState[bi];
                he["remaining"] = housePopRemaining[bi]; he["pop"] = housePopInitial[bi];
                EmitEvent(he);
            }
            foreach (var ds in decos)
            {
                var b = snap.buildings[ds.buildingIndex];
                var de = Ev.Make("deco_init", 0);
                de["deco"] = ds.buildingIndex;
                de["id"] = ds.id; de["uid"] = ds.uid; de["name"] = ds.name;
                de["styleId"] = ds.styleId; de["defId"] = b.defId;
                de["family"] = ds.family; de["active"] = ds.active;
                de["x"] = b.x; de["y"] = b.y; de["w"] = b.w; de["h"] = b.h;
                de["cx"] = Ev.Round(ds.cx); de["cy"] = Ev.Round(ds.cy);
                de["state"] = ds.active ? "idle" : "no_skill";
                if (ds.rule != null)
                {
                    de["range"] = ds.rule.range; de["interval"] = ds.rule.interval; de["damage"] = ds.rule.damage;
                    de["stunSeconds"] = ds.rule.stunSeconds; de["maxTargets"] = ds.rule.maxTargets;
                    de["rescueCount"] = ds.rule.rescueCount; de["shieldSeconds"] = ds.rule.shieldSeconds; de["slowMult"] = ds.rule.slowMult;
                }
                EmitEvent(de);
            }
            foreach (var s in shops)
            {
                var b = snap.buildings[s.buildingIndex];
                var se = Ev.Make("shop_init", 0);
                se["shop"] = s.buildingIndex;
                se["id"] = s.id; se["uid"] = b.uid; se["name"] = s.name;
                se["styleId"] = s.styleId; se["defId"] = b.defId;
                se["family"] = s.family; se["active"] = s.active;
                se["x"] = b.x; se["y"] = b.y; se["w"] = b.w; se["h"] = b.h;
                se["cx"] = Ev.Round(s.cx); se["cy"] = Ev.Round(s.cy);
                se["state"] = s.active ? "idle" : "no_skill";
                if (s.rule != null)
                {
                    se["range"] = s.rule.range; se["interval"] = s.rule.interval; se["heal"] = s.rule.heal;
                    se["durationSeconds"] = s.rule.durationSeconds; se["intervalScale"] = s.rule.intervalScale; se["slowMult"] = s.rule.slowMult;
                }
                EmitEvent(se);
            }
            return e;
        }

        List<object> BuildBuildingInitList()
        {
            var list = new List<object>();
            foreach (int bi in L.attackable)
            {
                var b = snap.buildings[bi];
                var db = L.buildings[bi];
                list.Add(new Dictionary<string, object>
                {
                    ["building"] = bi, ["uid"] = b.uid, ["id"] = b.id, ["kind"] = KindName(db.kind),
                    ["buildingTypeId"] = string.IsNullOrEmpty(b.baseId) ? b.defId : b.baseId,
                    ["styleId"] = string.IsNullOrEmpty(b.styleId) ? b.defId : b.styleId,
                    ["name"] = b.name, ["rotation"] = b.rot,
                    ["x"] = b.x, ["y"] = b.y, ["w"] = b.w, ["h"] = b.h,
                    ["hpMax"] = bMaxHp[bi], ["damageStage"] = "intact", ["maxAttackers"] = db.maxAttackers,
                    ["slots"] = SlotsJson(db.slots)
                });
            }
            return list;
        }

        List<object> SlotsJson(int[] slots)
        {
            var l = new List<object>();
            foreach (int s in slots) l.Add(new List<object> { L.X(s), L.Y(s) });
            return l;
        }

        Dictionary<string, object> ConfigSummary()
        {
            return new Dictionary<string, object>
            {
                ["battleMode"] = d.IsMarch ? "march" : "destroy", ["fixedRate"] = cfg.fixedRate, ["seed"] = cfg.seed,
                ["raidFraction"] = d.raidFraction, ["raidHits"] = d.raidHits, ["raidRadius"] = d.raidRadius,
                ["provokeEnabled"] = d.provokeEnabled, ["angerEnabled"] = d.angerEnabled, ["angerSeconds"] = d.angerSeconds,
                ["slotSpacing"] = d.slotSpacing, ["maxFountainAttackers"] = d.maxFountainAttackers,
                ["fountainMaxHp"] = fountainMaxHp > 0 ? fountainMaxHp : cfg.fountainMaxDurability,
                ["dawnSeconds"] = d.dawnSeconds,
                ["openingSeconds"] = cfg.openingSeconds, ["waveGapSeconds"] = cfg.waveGapSeconds,
                ["walkSpeed"] = cfg.walkSpeed, ["windupSeconds"] = cfg.windupSeconds,
                ["attackInterval"] = cfg.attackInterval, ["attackDamage"] = cfg.attackDamage, ["baseHp"] = cfg.baseHp,
                ["exitInterval"] = cfg.exitInterval, ["exitBatchSize"] = cfg.exitBatchSize,
                ["onsetSeconds"] = cfg.onsetSeconds, ["ashSeconds"] = cfg.ashSeconds,
                ["staggerSeconds"] = cfg.staggerSeconds, ["cellCapacity"] = cfg.cellCapacity,
                ["strategy"] = d.StrategyChar.ToString(), ["skipOwnHouse"] = d.SkipHome,
                ["queuePatienceSeconds"] = d.queuePatienceSeconds, ["retargetSeconds"] = d.retargetSeconds,
                ["heartDiscoveryRadius"] = d.heartDiscoveryRadius, ["heartThreatWeight"] = d.heartThreatWeight,
                ["supportShopThreatWeight"] = d.supportShopThreatWeight, ["passiveShopThreatWeight"] = d.passiveShopThreatWeight,
                ["homeThreatWeight"] = d.homeThreatWeight, ["maxRepairPerBuilding"] = d.maxRepairPerBuilding,
                ["stageDamaged"] = d.stageDamaged, ["stageCritical"] = d.stageCritical,
                ["plazaWalkable"] = d.plazaWalkable, ["ngPlus"] = cfg.endingNgPlus,
                ["heartHp"] = d.hpOceanHeart,
                ["residenceHp"] = new List<object> { d.hpResidenceSmall, d.hpResidenceMedium, d.hpResidenceLarge, d.hpResidenceHuge },
                ["shopHp"] = new List<object> { d.hpShopSmall, d.hpShopMedium, d.hpShopLarge }
            };
        }

        // sample / summary finalize placeholders implemented in Export partial
    }
}
