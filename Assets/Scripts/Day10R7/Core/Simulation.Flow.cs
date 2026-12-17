using System;
using System.Collections.Generic;

namespace Day10
{
    public partial class Simulation
    {
        int[] houseScheduledCount;

        // ---------------- main tick ----------------
        void Tick()
        {
            double t = tick * dt;
            now = t;
            UpdateKira(t);
            UpdateWaves(t);
            UpdateHouseTransitions(t);
            SpawnQueued(t);
            UpdateMovement(t);
            AccumulateExposure();
            UpdateDefenses(t);
            UpdateAttacks(t);
            CleanupDissipations(t);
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
            if (nextWaveIndex == 0)
            {
                eligible = t + EPS >= cfg.openingSeconds;
            }
            else
            {
                var prev = waves[nextWaveIndex - 1];
                eligible = prev.started && t + EPS >= prev.startAt + cfg.waveGapSeconds && AllSpawned(prev);
            }
            if (eligible) StartWave(waves[nextWaveIndex], t);
        }

        bool AllSpawned(WavePlan p)
        {
            foreach (int rid in p.residentIds)
            {
                var r = residents[rid - 1];
                if (!r.spawned && !r.resolved) return false;
            }
            return true;
        }

        void StartWave(WavePlan p, double t)
        {
            p.started = true;
            p.startAt = t;
            p.minDurability = fountain;
            nextWaveIndex++;
            if (houseScheduledCount == null) houseScheduledCount = new int[snap.buildings.Count];
            int[] waveHouseCount = cfg.exitResetPerWave ? new int[snap.buildings.Count] : houseScheduledCount;
            var e = Ev.Make("wave", t);
            e["wave"] = p.index + 1;
            e["total"] = waves.Length;
            e["count"] = p.count;
            e["houses"] = new List<object>(p.houses.ConvertAll(x => (object)x));
            events.Add(e);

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
                    events.Add(he);
                }
            }
            var rankOfHouse = new Dictionary<int, int>();
            for (int i = 0; i < p.houses.Count; i++) rankOfHouse[p.houses[i]] = i;
            foreach (int rid in p.residentIds)
            {
                Resident r = residents[rid - 1];
                if (r.state == "stranded") continue;
                int bi = r.houseBuilding;
                int idx = (cfg.exitResetPerWave ? waveHouseCount[bi]++ : houseScheduledCount[bi]++);
                int rank = rankOfHouse.ContainsKey(bi) ? rankOfHouse[bi] : 0;
                double jitter = cfg.onsetJitter > 0 ? cfg.onsetJitter * Hash01((uint)(cfg.seed * 31 + bi * 7 + 3), (uint)r.id) : 0;
                int batch = Math.Max(1, cfg.exitBatchSize);
                r.tOnset = t + (idx / batch) * cfg.exitInterval + (idx % batch) * cfg.staggerSeconds + rank * cfg.staggerSeconds + jitter;
                r.tAsh = r.tOnset + cfg.onsetSeconds;
                r.tSpawn = r.tAsh + cfg.ashSeconds;
                r.state = "scheduled";
            }
            if (p.index == waves.Length - 1 && cfg.kiraHolyFireEnabled && cfg.kiraAutoCast)
            {
                kiraAutoCastScheduled = true;
                double kindleEnd = t + cfg.kiraWaveKindleSeconds;
                if (kiraState == "praying" || kiraState == "kindling") BeginKindle(t, cfg.kiraWaveKindleSeconds, "last_wave");
                kiraAutoCastAt = Math.Max(t + cfg.kiraAutoDelayAfterWave3, kindleEnd);
            }
        }

        // ---------------- house / resident schedule ----------------
        void UpdateHouseTransitions(double t)
        {
            for (int i = 0; i < residents.Count; i++)
            {
                var r = residents[i];
                if (r.resolved || r.state == "stranded") continue;
                if (r.state == "scheduled" && r.tOnset >= 0 && t + EPS >= r.tOnset)
                {
                    r.state = "onset";
                    var e = Ev.Make("onset", t);
                    e["id"] = r.id;
                    e["house"] = r.houseBuilding;
                    e["wave"] = r.wave + 1;
                    e["t0"] = Ev.Round(r.tOnset);
                    e["t1"] = Ev.Round(r.tAsh);
                    events.Add(e);
                }
                if (r.state == "onset" && t + EPS >= r.tAsh)
                {
                    r.state = "ash";
                    var e = Ev.Make("ash", t);
                    e["id"] = r.id;
                    e["house"] = r.houseBuilding;
                    e["wave"] = r.wave + 1;
                    e["t0"] = Ev.Round(r.tAsh);
                    e["t1"] = Ev.Round(r.tSpawn);
                    events.Add(e);
                }
                if (r.state == "ash" && t + EPS >= r.tSpawn)
                {
                    r.state = "door";
                    DoorArrival(r, t);
                }
            }
        }

        void DoorArrival(Resident r, double t)
        {
            int bi = r.houseBuilding;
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
                    events.Add(he);
                }
            }
            var e = Ev.Make("door", t);
            e["id"] = r.id;
            e["house"] = bi;
            e["wave"] = r.wave + 1;
            e["remaining"] = housePopRemaining[bi];
            var b = snap.buildings[bi];
            e["pos"] = new List<object> { Ev.Round(b.x + b.w * 0.5), Ev.Round(b.y + b.h * 0.5) };
            events.Add(e);
        }

        void SpawnQueued(double t)
        {
            for (int i = 0; i < residents.Count; i++)
            {
                var r = residents[i];
                if (r.state != "door") continue;
                var h = L.houses[r.houseSlot];
                int cell = h.entranceFlat;
                if (cell < 0) continue;
                if (occ[cell] + EPS >= cellCap) continue;
                occ[cell] += 1.0;
                r.cell = cell;
                r.fromCell = -1;
                r.toCell = -1;
                r.moving = false;
                r.zone = "road";
                r.state = "moving";
                r.spawned = true;
                if (r.wave >= 0 && r.wave < waves.Length) waves[r.wave].spawned++;
                var e = Ev.Make("spawn", t);
                e["id"] = r.id;
                e["house"] = r.houseBuilding;
                e["wave"] = r.wave + 1;
                e["cell"] = new List<object> { L.X(cell), L.Y(cell) };
                e["pos"] = new List<object> { Ev.Round(CellX(cell)), Ev.Round(CellY(cell)) };
                e["hp"] = r.hp;
                e["variant"] = new Dictionary<string, object>
                {
                    ["profession"] = r.profession, ["hair"] = r.hair, ["apron"] = r.apron, ["hat"] = r.hat
                };
                events.Add(e);
                if (L.roadDist[cell] <= 0) EnterPlaza(r, t);
                else ChooseRoadStep(r, t);
            }
        }

        // ---------------- kira ----------------
        void EmitKira(string state, double t, double t1, string reason, Dictionary<string, object> extra = null)
        {
            var e = Ev.Make("kira", t);
            e["state"] = state;
            e["t0"] = Ev.Round(t);
            e["t1"] = Ev.Round(t1);
            e["reason"] = reason ?? "";
            if (state == "casting" && extra == null)
            {
                e["applyAt"] = Ev.Round(kiraStateUntil);
                e["cooldownUntil"] = Ev.Round(kiraCooldownUntil);
                e["radius"] = cfg.kiraRadius;
                e["cx"] = FountainCX;
                e["cy"] = FountainCY;
                e["castIndex"] = kiraCasts;
            }
            if (extra != null) foreach (var kv in extra) e[kv.Key] = kv.Value;
            events.Add(e);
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
            if (cfg.kiraActiveButtonEnabled && manualCastRequests.Count > 0)
            {
                manualCastRequests.Sort();
                int i = 0;
                while (i < manualCastRequests.Count)
                {
                    double req = manualCastRequests[i];
                    if (req > t + EPS) break;
                    bool ready = (kiraState == "praying" || kiraState == "kindling") && t + EPS >= kiraCooldownUntil;
                    if (ready)
                    {
                        manualCastRequests.RemoveAt(i);
                        StartKiraCast(t, "manual");
                    }
                    else if (t > req + 0.25)
                    {
                        // request arrived while busy/cooling: dropped, not queued
                        manualCastRequests.RemoveAt(i);
                    }
                    else
                    {
                        i++;
                    }
                }
            }
            if (kiraState == "kindling" && t + EPS >= kiraStateUntil)
            {
                kiraState = "praying";
                kiraStateUntil = -1;
                EmitKira("praying", t, -1, "kindle_done");
            }
            if (kiraState == "casting" && t + EPS >= kiraStateUntil)
            {
                if (!kiraCastApplied)
                {
                    kiraCastApplied = true;
                    ApplyHolyFire(t);
                }
                kiraState = "exhausted";
                kiraStateUntil = t + cfg.kiraExhaustSeconds;
                EmitKira("exhausted", t, kiraStateUntil, "cast_done");
            }
            if (kiraState == "exhausted" && t + EPS >= kiraStateUntil)
            {
                kiraState = "praying";
                kiraStateUntil = -1;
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
            var hits = new List<KeyValuePair<double, Resident>>();
            foreach (var r in residents)
            {
                if (r.resolved || r.cell < 0) continue;
                double x, y;
                PosOf(r, t, out x, out y);
                double dx = x - cx, dy = y - cy;
                double d2 = dx * dx + dy * dy;
                if (d2 <= R * R + 1e-9) hits.Add(new KeyValuePair<double, Resident>(d2, r));
            }
            hits.Sort((a, b) =>
            {
                int c = a.Key.CompareTo(b.Key);
                return c != 0 ? c : a.Value.id.CompareTo(b.Value.id);
            });
            int rescued = 0;
            for (int i = 0; i < hits.Count && i < cfg.kiraMaxRescueTargets; i++)
            {
                if (hits[i].Value.resolved) continue;
                if (Rescue(hits[i].Value, "holy_fire", t)) rescued++;
            }
            int removedFoot = 0, removedAsh = 0, keptBlood = 0, keptRelics = 0;
            if (cfg.kiraCleanseDust && cfg.marksEnabled)
            {
                foreach (var m in marks)
                {
                    if (m.removed) continue;
                    double mx = CellX(m.cell), my = CellY(m.cell);
                    double dx = mx - cx, dy = my - cy;
                    if (dx * dx + dy * dy > R * R + 1e-9) continue;
                    if (m.kind == "foot") { RemoveMark(m, t, "cleanse"); removedFoot++; }
                    else if (m.kind == "ash") { RemoveMark(m, t, "cleanse"); removedAsh++; }
                    else if (m.kind == "blood") keptBlood++;
                    else if (m.kind == "relic") keptRelics++;
                }
            }
            var e = Ev.Make("cleanse", t);
            e["cx"] = cx; e["cy"] = cy; e["radius"] = R;
            e["rescued"] = rescued;
            e["removedFootprints"] = removedFoot;
            e["removedAsh"] = removedAsh;
            e["keptBlood"] = keptBlood;
            e["keptRelics"] = keptRelics;
            events.Add(e);
        }

        // ---------------- defense ----------------
        double HasteScale(DecoState d, double t)
        {
            double scale = 1.0;
            for (int i = d.hasteBuffs.Count - 1; i >= 0; i--)
            {
                if (d.hasteBuffs[i].until <= t + EPS) d.hasteBuffs.RemoveAt(i);
            }
            foreach (var b in d.hasteBuffs) if (b.intervalScale < scale) scale = b.intervalScale;
            if (scale < cfg.capMinHasteIntervalScale) scale = cfg.capMinHasteIntervalScale;
            if (scale > 1.0) scale = 1.0;
            return scale;
        }

        List<Resident> ResidentsInRange(double cx, double cy, double range, double t)
        {
            var list = new List<Resident>();
            double r2 = range * range + 1e-9;
            foreach (var r in residents)
            {
                if (r.resolved || r.cell < 0) continue;
                double x, y;
                PosOf(r, t, out x, out y);
                double dx = x - cx, dy = y - cy;
                if (dx * dx + dy * dy <= r2) list.Add(r);
            }
            return list;
        }

        void EmitDecoFire(DecoState d, double t, double t1, string kind, double nextReady)
        {
            var e = Ev.Make(kind, t);
            e["deco"] = d.buildingIndex;
            e["family"] = d.family;
            e["awakenAt"] = Ev.Round(Math.Max(0, t - 0.3));
            e["t0"] = Ev.Round(t);
            e["t1"] = Ev.Round(t1);
            e["nextReady"] = Ev.Round(nextReady);
            pendingFireEvent = e;
        }

        Dictionary<string, object> pendingFireEvent;
        List<int> pendingTargetIds = new List<int>();
        List<object> pendingTargetPos = new List<object>();

        void AccumulateExposure()
        {
            if (cellCover == null) return;
            for (int i = 0; i < residents.Count; i++)
            {
                var r = residents[i];
                if (r.resolved || r.state == "stranded" || r.cell < 0) continue;
                if (cellCover[r.cell] != 0) r.exposure += dt;
                if (cellControl[r.cell] != 0) r.controlExposure += dt;
            }
        }

        void ApplyShieldTick(DecoState d, double t)
        {
            double R = d.rule.range;
            double r2 = R * R + 1e-9;
            foreach (var r in residents)
            {
                if (r.resolved || r.cell < 0) continue;
                double x, y;
                PosOf(r, t, out x, out y);
                double dx = x - d.cx, dy = y - d.cy;
                if (dx * dx + dy * dy > r2) continue;
                ApplySlow(r, d.rule.slowMult, d.shieldUntil, t);
                if (cfg.capShieldReapplySeconds > 0 && t + EPS < r.shieldNextAllowedAt) continue;
                if (r.attackPausedUntil < d.shieldUntil)
                {
                    r.attackPausedUntil = d.shieldUntil;
                    r.attackPausedBy = d.buildingIndex;
                    if (cfg.capShieldReapplySeconds > 0) r.shieldNextAllowedAt = d.shieldUntil + cfg.capShieldReapplySeconds;
                    if (r.windingUp)
                    {
                        CancelWindup(r, "shield", t, d.buildingIndex);
                        if (r.nextWindupAt < d.shieldUntil) r.nextWindupAt = d.shieldUntil;
                    }
                }
            }
        }

        void UpdateDefenses(double t)
        {
            if (fountain <= EPS) return;
            foreach (var d in decos)
            {
                if (!d.active || d.rule == null) continue;
                if (d.family == "angel" && d.shieldUntil > 0 && t + EPS < d.shieldUntil) ApplyShieldTick(d, t);
                if (t + EPS < d.nextFireAt) continue;
                if (d.family == "lamp") FireLamp(d, t);
                else if (d.family == "tree") FireTree(d, t);
                else if (d.family == "flowerbed") FireFlowerbed(d, t);
                else if (d.family == "angel") FireAngel(d, t);
                else d.nextFireAt = t + d.rule.interval;
            }
            foreach (var s in shops)
            {
                if (!s.active || s.rule == null) continue;
                if (t + EPS < s.nextFireAt) continue;
                if (s.family == "bakery") FireSupply(s, t);
                else if (s.family == "flower_shop") FirePurify(s, t);
                else if (s.family == "cafe") FireHaste(s, t);
                else if (s.family == "clock_shop") FireSlow(s, t);
                else s.nextFireAt = t + s.rule.interval;
            }
        }

        void FireLamp(DecoState d, double t)
        {
            var rule = d.rule;
            var inRange = ResidentsInRange(d.cx, d.cy, rule.range, t);
            if (inRange.Count == 0) { d.nextFireAt = t + Math.Min(0.25, rule.interval); return; }
            inRange.Sort((a, b) =>
            {
                double ax, ay, bx, by;
                PosOf(a, t, out ax, out ay); PosOf(b, t, out bx, out by);
                double da = (ax - d.cx) * (ax - d.cx) + (ay - d.cy) * (ay - d.cy);
                double db = (bx - d.cx) * (bx - d.cx) + (by - d.cy) * (by - d.cy);
                int c = da.CompareTo(db);
                return c != 0 ? c : a.id.CompareTo(b.id);
            });
            var targets = new List<Resident>();
            for (int i = 0; i < inRange.Count && i < Math.Max(1, rule.maxTargets); i++) targets.Add(inRange[i]);
            double scale = HasteScale(d, t);
            double nextReady = t + rule.interval * scale;
            d.nextFireAt = nextReady;
            d.lastTriggerAt = t;
            d.awakenAt = t - 0.3;
            AddStat(d.buildingIndex, "triggers", 1);
            var e = Ev.Make("bolt", t);
            e["deco"] = d.buildingIndex;
            e["family"] = "lamp";
            e["awakenAt"] = Ev.Round(Math.Max(0, t - 0.3));
            e["t0"] = Ev.Round(t);
            e["t1"] = Ev.Round(t + 0.25);
            e["nextReady"] = Ev.Round(nextReady);
            e["from"] = new List<object> { Ev.Round(d.cx), Ev.Round(d.cy) };
            var ids = new List<object>();
            var to = new List<object>();
            double dmg = rule.damage;
            if (rule.switchPenaltySeconds > 0 && d.lastPrimaryTargetId >= 0 && d.lastPrimaryTargetId != targets[0].id)
            {
                nextReady += rule.switchPenaltySeconds;
                d.nextFireAt = nextReady;
            }
            if (rule.switchPenaltySeconds > 0) d.lastPrimaryTargetId = targets[0].id;
            e["dmg"] = dmg;
            for (int ti = 0; ti < targets.Count; ti++)
            {
                var r = targets[ti];
                double x, y;
                PosOf(r, t, out x, out y);
                ids.Add(r.id);
                to.Add(new List<object> { Ev.Round(x), Ev.Round(y) });
                double m = ti == 0 ? 1.0 : Math.Pow(rule.falloff, ti);
                DamageResident(r, dmg * m, "lamp", d.buildingIndex, t);
            }
            e["targets"] = ids;
            e["to"] = to;
            events.Add(e);
        }

        void FireTree(DecoState d, double t)
        {
            var rule = d.rule;
            var inRange = ResidentsInRange(d.cx, d.cy, rule.range, t);
            if (inRange.Count == 0) { d.nextFireAt = t + Math.Min(0.25, rule.interval); return; }
            inRange.Sort((a, b) =>
            {
                double ax, ay, bx, by;
                PosOf(a, t, out ax, out ay); PosOf(b, t, out bx, out by);
                double da = (ax - d.cx) * (ax - d.cx) + (ay - d.cy) * (ay - d.cy);
                double db = (bx - d.cx) * (bx - d.cx) + (by - d.cy) * (by - d.cy);
                int c = da.CompareTo(db);
                return c != 0 ? c : a.id.CompareTo(b.id);
            });
            int maxT = Math.Max(1, rule.maxTargets);
            double scale = HasteScale(d, t);
            double nextReady = t + rule.interval * scale;
            d.nextFireAt = nextReady;
            d.lastTriggerAt = t;
            d.awakenAt = t - 0.3;
            AddStat(d.buildingIndex, "triggers", 1);
            var e = Ev.Make("roots", t);
            e["deco"] = d.buildingIndex;
            e["family"] = "tree";
            e["awakenAt"] = Ev.Round(Math.Max(0, t - 0.3));
            e["t0"] = Ev.Round(t);
            e["t1"] = Ev.Round(t + Math.Max(0.5, rule.stunSeconds));
            e["nextReady"] = Ev.Round(nextReady);
            e["from"] = new List<object> { Ev.Round(d.cx), Ev.Round(d.cy) };
            e["dmg"] = rule.damage;
            e["stun"] = rule.stunSeconds;
            var ids = new List<object>();
            var to = new List<object>();
            var picked = new List<Resident>();
            for (int i = 0; i < inRange.Count && i < maxT; i++) picked.Add(inRange[i]);
            if (rule.switchPenaltySeconds > 0 && d.lastPrimaryTargetId >= 0 && d.lastPrimaryTargetId != picked[0].id)
            {
                nextReady += rule.switchPenaltySeconds;
                d.nextFireAt = nextReady;
            }
            if (rule.switchPenaltySeconds > 0) d.lastPrimaryTargetId = picked[0].id;
            for (int pi = 0; pi < picked.Count; pi++)
            {
                var r = picked[pi];
                double x, y;
                PosOf(r, t, out x, out y);
                ids.Add(r.id);
                to.Add(new List<object> { Ev.Round(x), Ev.Round(y) });
                double m = pi == 0 ? 1.0 : Math.Pow(rule.falloff, pi);
                if (rule.stunSeconds > 0 && !r.resolved && r.cell >= 0)
                {
                    double stun = rule.stunSeconds * m;
                    if (cfg.stunImmunitySeconds > 0 && t + EPS < r.stunImmuneUntil) stun = 0;
                    if (stun > 0 && cfg.capStunDiminishFactor < 1.0)
                    {
                        r.stunChain = t + EPS < r.stunChainUntil ? r.stunChain + 1 : 1;
                        r.stunChainUntil = t + cfg.capStunDiminishWindow;
                        double dm = Math.Pow(cfg.capStunDiminishFactor, r.stunChain - 1);
                        if (dm < cfg.capStunDiminishMin) dm = cfg.capStunDiminishMin;
                        stun *= dm;
                    }
                    if (stun > 0)
                    {
                        if (r.moving) SetMoveEnd(r, r.tMoveEnd + stun, t, "stun");
                        double su = t + stun;
                        if (su > r.stunUntil) r.stunUntil = su;
                        if (r.windingUp) { CancelWindup(r, "stun", t); if (r.nextWindupAt < su) r.nextWindupAt = su; }
                        if (cfg.stunImmunitySeconds > 0) r.stunImmuneUntil = su + cfg.stunImmunitySeconds;
                    }
                }
                DamageResident(r, rule.damage * m, "tree", d.buildingIndex, t);
            }
            e["targets"] = ids;
            e["to"] = to;
            events.Add(e);
        }

        void FireFlowerbed(DecoState d, double t)
        {
            var rule = d.rule;
            var inRange = ResidentsInRange(d.cx, d.cy, rule.range, t);
            if (inRange.Count == 0) { d.nextFireAt = t + Math.Min(0.25, rule.interval); return; }
            inRange.Sort((a, b) =>
            {
                double ax, ay, bx, by;
                PosOf(a, t, out ax, out ay); PosOf(b, t, out bx, out by);
                double da = (ax - FountainCX) * (ax - FountainCX) + (ay - FountainCY) * (ay - FountainCY);
                double db = (bx - FountainCX) * (bx - FountainCX) + (by - FountainCY) * (by - FountainCY);
                int c = da.CompareTo(db);
                return c != 0 ? c : a.id.CompareTo(b.id);
            });
            double scale = HasteScale(d, t);
            double nextReady = t + rule.interval * scale;
            d.nextFireAt = nextReady;
            d.lastTriggerAt = t;
            d.awakenAt = t - 0.3;
            AddStat(d.buildingIndex, "triggers", 1);
            var e = Ev.Make("lotus", t);
            e["deco"] = d.buildingIndex;
            e["family"] = "flowerbed";
            e["awakenAt"] = Ev.Round(Math.Max(0, t - 0.3));
            e["t0"] = Ev.Round(t);
            e["t1"] = Ev.Round(t + 0.8);
            e["nextReady"] = Ev.Round(nextReady);
            e["from"] = new List<object> { Ev.Round(d.cx), Ev.Round(d.cy) };
            var ids = new List<object>();
            var to = new List<object>();
            int maxT = Math.Max(1, rule.rescueCount > 0 ? rule.rescueCount : 1);
            for (int i = 0; i < inRange.Count && i < maxT; i++)
            {
                var r = inRange[i];
                double x, y;
                PosOf(r, t, out x, out y);
                ids.Add(r.id);
                to.Add(new List<object> { Ev.Round(x), Ev.Round(y) });
                if (Rescue(r, "flowerbed", t)) AddStat(d.buildingIndex, "rescues", 1);
            }
            e["targets"] = ids;
            e["to"] = to;
            events.Add(e);
        }

        void FireAngel(DecoState d, double t)
        {
            var rule = d.rule;
            double scale = HasteScale(d, t);
            double nextReady = t + rule.interval * scale;
            d.nextFireAt = nextReady;
            d.lastTriggerAt = t;
            d.awakenAt = t - 0.3;
            d.shieldUntil = t + rule.shieldSeconds;
            AddStat(d.buildingIndex, "triggers", 1);
            ApplyShieldTick(d, t);
            var e = Ev.Make("shield", t);
            e["deco"] = d.buildingIndex;
            e["family"] = "angel";
            e["awakenAt"] = Ev.Round(Math.Max(0, t - 0.3));
            e["t0"] = Ev.Round(t);
            e["t1"] = Ev.Round(d.shieldUntil);
            e["nextReady"] = Ev.Round(nextReady);
            e["x"] = Ev.Round(d.cx);
            e["y"] = Ev.Round(d.cy);
            e["range"] = rule.range;
            e["slowMult"] = rule.slowMult;
            var ids = new List<object>();
            var inRange = ResidentsInRange(d.cx, d.cy, rule.range, t);
            foreach (var r in inRange) ids.Add(r.id);
            e["targets"] = ids;
            events.Add(e);
        }

        void FireSupply(ShopState s, double t)
        {
            var rule = s.rule;
            double dist = DistToFountainRect(s.cx, s.cy);
            if (rule.requireFountainInRange && dist > rule.range + EPS)
            {
                s.nextFireAt = t + 1.0;
                return;
            }
            // rolling 1s window cap across all supply shops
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
            double amt = Math.Min(rule.heal, Math.Min(allowed, cfg.fountainMaxDurability - fountain));
            double nextReady = t + rule.interval;
            s.nextFireAt = nextReady;
            if (amt <= EPS) return;
            fountain += amt;
            healRecentTimes.Add(t);
            healRecentAmounts.Add(amt);
            fountainHealed += amt;
            s.lastTriggerAt = t;
            UpdateTier(t);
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
            e["target"] = "fountain";
            e["heal"] = amt;
            e["fountain"] = Ev.Round(fountain, 3);
            events.Add(e);
        }

        void FirePurify(ShopState s, double t)
        {
            var rule = s.rule;
            var inRange = ResidentsInRange(s.cx, s.cy, rule.range, t);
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
            var r = inRange[0];
            double x, y;
            PosOf(r, t, out x, out y);
            double nextReady = t + rule.interval;
            if (!Rescue(r, "shop_purify", t)) { s.nextFireAt = t + 0.5; return; }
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
            e["t1"] = Ev.Round(t + 0.8);
            e["nextReady"] = Ev.Round(nextReady);
            e["from"] = new List<object> { Ev.Round(s.cx), Ev.Round(s.cy) };
            e["targets"] = new List<object> { r.id };
            e["to"] = new List<object> { new List<object> { Ev.Round(x), Ev.Round(y) } };
            events.Add(e);
        }

        void FireHaste(ShopState s, double t)
        {
            var rule = s.rule;
            double nextReady = t + rule.interval;
            var targets = new List<int>();
            foreach (var d in decos)
            {
                if (!d.active) continue;
                double dx = d.cx - s.cx, dy = d.cy - s.cy;
                if (dx * dx + dy * dy > rule.range * rule.range + EPS) continue;
                d.hasteBuffs.Add(new HasteBuff { shopBuilding = s.buildingIndex, until = t + rule.durationSeconds, intervalScale = rule.intervalScale });
                targets.Add(d.buildingIndex);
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
            events.Add(e);
        }

        void FireSlow(ShopState s, double t)
        {
            var rule = s.rule;
            var inRange = ResidentsInRange(s.cx, s.cy, rule.range, t);
            if (inRange.Count == 0) { s.nextFireAt = t + 0.5; return; }
            double nextReady = t + rule.interval;
            s.nextFireAt = nextReady;
            s.lastTriggerAt = t;
            AddStat(s.buildingIndex, "triggers", 1);
            var ids = new List<object>();
            var to = new List<object>();
            foreach (var r in inRange)
            {
                double x, y;
                PosOf(r, t, out x, out y);
                ids.Add(r.id);
                to.Add(new List<object> { Ev.Round(x), Ev.Round(y) });
                ApplySlow(r, rule.slowMult, t + rule.durationSeconds, t);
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
            events.Add(e);
        }

        // ---------------- attacks ----------------
        void UpdateAttacks(double t)
        {
            if (cfg.rimAttackCapacity > 0)
            {
                int held = 0;
                foreach (var r in residents) if (!r.resolved && r.state == "attacking" && r.attackToken) held++;
                foreach (var r in residents)
                {
                    if (held >= cfg.rimAttackCapacity) break;
                    if (!r.resolved && r.state == "attacking" && !r.attackToken) { r.attackToken = true; held++; }
                }
            }
            for (int i = 0; i < residents.Count; i++)
            {
                var r = residents[i];
                if (r.resolved || r.state != "attacking") continue;
                if (cfg.rimAttackCapacity > 0 && !r.attackToken) continue;
                if (t + EPS < r.attackPausedUntil)
                {
                    if (r.windingUp) CancelWindup(r, "shield", t, r.attackPausedBy);
                    continue;
                }
                if (r.stunUntil > 0 && t + EPS < r.stunUntil)
                {
                    if (r.windingUp) CancelWindup(r, "stun", t);
                    continue;
                }
                if (r.windingUp)
                {
                    if (t + EPS >= r.tWindupEnd)
                    {
                        r.windingUp = false;
                        if (fountain <= EPS) break;
                        double before = fountain;
                        fountain = Math.Max(0, fountain - cfg.attackDamage);
                        double applied = before - fountain;
                        attacksLanded++;
                        damageToFountain += applied;
                        AddStat(r.houseBuilding, "attacks", 1);
                        AddStat(r.houseBuilding, "damageToFountain", applied);
                        if (r.wave >= 0 && r.wave < waves.Length)
                        {
                            var wv = waves[r.wave];
                            wv.attacks++;
                            wv.damage += applied;
                            if (fountain < wv.minDurability) wv.minDurability = fountain;
                        }
                        UpdateTier(t);
                        var e = Ev.Make("attack", t);
                        e["id"] = r.id;
                        e["house"] = r.houseBuilding;
                        e["wave"] = r.wave + 1;
                        e["slot"] = new List<object> { L.X(r.cell), L.Y(r.cell) };
                        e["dmg"] = applied;
                        e["fountain"] = Ev.Round(fountain, 3);
                        e["tier"] = tier;
                        events.Add(e);
                        BloodOnHit(r, t);
                        double cooldown = Math.Max(0.05, cfg.attackInterval - cfg.windupSeconds);
                        r.nextWindupAt = t + cooldown;
                        if (fountain <= EPS) break;
                    }
                }
                else if (t + EPS >= r.nextWindupAt)
                {
                    r.windingUp = true;
                    r.tWindupEnd = t + cfg.windupSeconds;
                    var e = Ev.Make("windup", t);
                    e["id"] = r.id;
                    e["house"] = r.houseBuilding;
                    e["slot"] = new List<object> { L.X(r.cell), L.Y(r.cell) };
                    e["end"] = Ev.Round(r.tWindupEnd);
                    e["dmg"] = cfg.attackDamage;
                    events.Add(e);
                }
            }
        }

        void UpdateTier(double t)
        {
            int nt = TierOf(fountain);
            if (nt == tier) return;
            int old = tier;
            tier = nt;
            var e = Ev.Make("tier", t);
            e["tier"] = nt;
            e["prevTier"] = old;
            e["durability"] = Ev.Round(fountain, 3);
            e["directJump"] = Math.Abs(nt - old) > 1;
            events.Add(e);
        }

        void CleanupDissipations(double t)
        {
            for (int i = 0; i < residents.Count; i++)
            {
                var r = residents[i];
                if (r.state == "dissipating" && t + EPS >= r.tDissipateEnd) r.state = "dissipated";
            }
        }

        // ---------------- end / counts ----------------
        void CheckEnd(double t)
        {
            if (ended) return;
            if (fountain <= EPS) { End("defeat", "fountain_destroyed"); return; }
            int stranded = strandedList.Count;
            int reachable = residents.Count - stranded;
            if (reachable == 0)
            {
                if (t + EPS >= cfg.openingSeconds)
                {
                    if (stranded > 0) End("blocked", "no_reachable_residents");
                    else End("empty", "no_residents");
                }
                return;
            }
            if (nextWaveIndex >= waves.Length)
            {
                bool anyUnresolved = false;
                foreach (var r in residents)
                {
                    if (r.state == "stranded") continue;
                    if (!r.resolved) { anyUnresolved = true; break; }
                }
                if (!anyUnresolved)
                {
                    if (stranded > 0) End("blocked", "stranded_residents_unreachable_houses");
                    else End("victory", "all_residents_resolved");
                    return;
                }
            }
            if (t + EPS >= cfg.maxDurationSeconds) End("timeout", "max_duration");
        }

        public Dictionary<string, object> ComputeCountsRaw(double t)
        {
            int total = 0, stranded = 0, notDeparted = 0, queued = 0, inTransit = 0, waiting = 0, attacking = 0, dissipated = 0, rescued = 0, notDepartedReachable = 0;
            foreach (var r in residents)
            {
                total++;
                if (r.state == "stranded") { stranded++; continue; }
                if (r.resolved)
                {
                    if (r.finalState == "rescued") rescued++; else dissipated++;
                    continue;
                }
                if (r.cell < 0)
                {
                    notDeparted++;
                    notDepartedReachable++;
                    if (r.state == "door") queued++;
                }
                else if (r.state == "attacking") attacking++;
                else
                {
                    inTransit++;
                    if (r.state == "waiting") waiting++;
                }
            }
            return new Dictionary<string, object>
            {
                ["total"] = total, ["notDeparted"] = notDeparted, ["queued"] = queued,
                ["inTransit"] = inTransit, ["waiting"] = waiting, ["attacking"] = attacking,
                ["dissipated"] = dissipated, ["rescued"] = rescued, ["stranded"] = stranded
            };
        }

        int CurrentWaveNumber()
        {
            int n = 0;
            for (int i = 0; i < waves.Length; i++) if (waves[i].started) n = i + 1;
            return n;
        }

        void EmitSample()
        {
            var s = new Dictionary<string, object>();
            s["t"] = Ev.Round(now);
            s["wave"] = CurrentWaveNumber();
            s["waveCount"] = waves.Length;
            s["fountain"] = Ev.Round(fountain, 3);
            s["tier"] = tier;
            s["counts"] = ComputeCountsRaw(now);
            s["kira"] = kiraState;
            s["ended"] = ended;
            if (ended) s["outcome"] = outcome;
            samples.Add(s);
        }

        void EmitHouse(int bi, string state, double t, Dictionary<string, object> extra = null)
        {
            var he = Ev.Make("house", t);
            he["house"] = bi;
            he["state"] = state;
            he["remaining"] = housePopRemaining[bi];
            he["pop"] = housePopInitial[bi];
            if (extra != null) foreach (var kv in extra) he[kv.Key] = kv.Value;
            events.Add(he);
        }

        void emitStart()
        {
            var e = Ev.Make("start", 0);
            e["scenario"] = snap.id;
            e["title"] = snap.title;
            e["seed"] = cfg.seed;
            e["source"] = snap.source;
            e["width"] = snap.width; e["height"] = snap.height;
            int stranded = strandedList.Count;
            e["residentTotal"] = residents.Count;
            e["reachableResidents"] = residents.Count - stranded;
            e["strandedResidents"] = stranded;
            e["waveCount"] = waves.Length;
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
            var tr = new Dictionary<string, object>();
            foreach (int bi in houseOrder) tr[bi.ToString()] = Ev.Round(openingTurnRed[bi], 3);
            e["openingTurnRed"] = tr;
            e["fountain"] = new Dictionary<string, object>
            {
                ["x"] = snap.fx, ["y"] = snap.fy, ["w"] = snap.fw, ["h"] = snap.fh,
                ["durability"] = fountain, ["max"] = cfg.fountainMaxDurability, ["tier"] = tier
            };
            e["config"] = ConfigSummary();
            events.Add(e);

            foreach (var h in L.houses)
            {
                int bi = h.buildingIndex;
                EmitHouse(bi, houseState[bi], 0);
            }
            foreach (var d in decos)
            {
                var b = snap.buildings[d.buildingIndex];
                var de = Ev.Make("deco_init", 0);
                de["deco"] = d.buildingIndex;
                de["id"] = d.id;
                de["uid"] = d.uid;
                de["name"] = d.name;
                de["styleId"] = d.styleId;
                de["defId"] = b.defId;
                de["family"] = d.family;
                de["active"] = d.active;
                de["x"] = b.x; de["y"] = b.y; de["w"] = b.w; de["h"] = b.h;
                de["cx"] = Ev.Round(d.cx); de["cy"] = Ev.Round(d.cy);
                de["state"] = d.active ? "idle" : "no_skill";
                if (d.rule != null)
                {
                    de["range"] = d.rule.range; de["interval"] = d.rule.interval; de["damage"] = d.rule.damage;
                    de["stunSeconds"] = d.rule.stunSeconds; de["maxTargets"] = d.rule.maxTargets;
                    de["rescueCount"] = d.rule.rescueCount; de["shieldSeconds"] = d.rule.shieldSeconds; de["slowMult"] = d.rule.slowMult;
                }
                events.Add(de);
            }
            foreach (var s in shops)
            {
                var b = snap.buildings[s.buildingIndex];
                var se = Ev.Make("shop_init", 0);
                se["shop"] = s.buildingIndex;
                se["id"] = s.id;
                se["uid"] = b.uid;
                se["name"] = s.name;
                se["styleId"] = s.styleId;
                se["defId"] = b.defId;
                se["family"] = s.family;
                se["active"] = s.active;
                se["x"] = b.x; se["y"] = b.y; se["w"] = b.w; se["h"] = b.h;
                se["cx"] = Ev.Round(s.cx); se["cy"] = Ev.Round(s.cy);
                se["state"] = s.active ? "idle" : "no_skill";
                if (s.rule != null)
                {
                    se["range"] = s.rule.range; se["interval"] = s.rule.interval; se["heal"] = s.rule.heal;
                    se["durationSeconds"] = s.rule.durationSeconds; se["intervalScale"] = s.rule.intervalScale; se["slowMult"] = s.rule.slowMult;
                }
                events.Add(se);
            }
        }

        Dictionary<string, object> ConfigSummary()
        {
            return new Dictionary<string, object>
            {
                ["fixedRate"] = cfg.fixedRate, ["seed"] = cfg.seed, ["openingSeconds"] = cfg.openingSeconds,
                ["waveGapSeconds"] = cfg.waveGapSeconds, ["walkSpeed"] = cfg.walkSpeed, ["plazaSpeed"] = cfg.plazaSpeed,
                ["windupSeconds"] = cfg.windupSeconds, ["attackInterval"] = cfg.attackInterval, ["attackDamage"] = cfg.attackDamage,
                ["baseHp"] = cfg.baseHp, ["fountainMaxDurability"] = cfg.fountainMaxDurability,
                ["tier75"] = cfg.tier75, ["tier50"] = cfg.tier50, ["tier25"] = cfg.tier25,
                ["cellCapacity"] = cfg.cellCapacity, ["exitInterval"] = cfg.exitInterval, ["onsetSeconds"] = cfg.onsetSeconds,
                ["ashSeconds"] = cfg.ashSeconds, ["staggerSeconds"] = cfg.staggerSeconds, ["stallRecomputeSeconds"] = cfg.stallRecomputeSeconds,
                ["openingInfectSpread"] = cfg.openingInfectSpread, ["tempPathEnabled"] = cfg.tempPathEnabled, ["onsetJitter"] = cfg.onsetJitter
            };
        }

        void emitEnd()
        {
            string legacy;
            string ending = EndingFor(outcome, out legacy);
            var e = Ev.Make("end", now);
            e["outcome"] = outcome;
            e["ending"] = ending;
            e["r6LegacyEnding"] = legacy;
            e["reason"] = outcomeReason;
            e["durationSeconds"] = Ev.Round(now, 3);
            e["fountain"] = Ev.Round(fountain, 3);
            e["tier"] = tier;
            e["waveCount"] = waves.Length;
            e["wavesStarted"] = nextWaveIndex;
            e["kiraCasts"] = kiraCasts;
            e["counts"] = ComputeCountsRaw(now);
            events.Add(e);
        }
    }
}
