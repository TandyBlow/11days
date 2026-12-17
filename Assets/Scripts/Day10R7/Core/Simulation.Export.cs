using System;
using System.Collections.Generic;

namespace Day10
{
    public partial class Simulation
    {
        public SimSummary BuildSummary()
        {
            var s = new SimSummary();
            s.outcome = outcome ?? "timeout";
            string legacy;
            s.ending = EndingFor(s.outcome, out legacy);
            s.r6LegacyEnding = legacy;
            s.endingControl = R6ControlEnding(s.outcome);
            s.endingScheme = cfg.endingScheme ?? "r6";
            s.rescueRatio = Math.Round(RescueRatio(), 6);
            s.endingEval = EndingEval(s.outcome);
            s.outcomeReason = outcomeReason ?? "";
            s.durationSeconds = Math.Round(now, 3);
            s.fountainDurability = Math.Round(fountain, 3);
            s.fountainTier = tier;
            var counts = ComputeCountsRaw(now);
            s.populationTotal = residents.Count;
            s.residentsTotal = residents.Count;
            s.reachableResidents = residents.Count - strandedList.Count;
            s.strandedResidents = strandedList.Count;
            s.dissipated = Convert.ToInt32(counts["dissipated"]);
            s.rescued = Convert.ToInt32(counts["rescued"]);
            s.attacksLanded = attacksLanded;
            s.damageToFountain = Math.Round(damageToFountain, 3);
            s.fountainHealed = fountainHealed;
            s.waveCount = waves.Length;
            s.kiraCasts = kiraCasts;
            s.kiraRescued = kiraRescued;
            s.marksFootprints = ActiveMarks("foot");
            s.marksBlood = ActiveMarks("blood");
            s.marksAsh = ActiveMarks("ash");
            s.marksRelics = ActiveMarks("relic");
            s.markEvictions = markEvictions;
            double exSum = 0, cexSum = 0; int exCount = 0;
            foreach (var r in residents)
            {
                exSum += r.exposure; cexSum += r.controlExposure;
                if (r.exposure > 0) exCount++;
                if (r.resolved)
                {
                    if (r.finalState == "rescued") { Inc(s.rescuedByCause, r.cause ?? ""); }
                    else if (r.finalState == "dissipated") { Inc(s.dissipatedByCause, r.cause ?? ""); }
                }
            }
            s.exposurePersonSeconds = Math.Round(exSum, 3);
            s.controlExposurePersonSeconds = Math.Round(cexSum, 3);
            s.exposedResidents = exCount;
            foreach (var e in events)
            {
                if ((e["type"] as string) != "cancel") continue;
                string rsn = e.ContainsKey("reason") ? (e["reason"] as string) : "";
                if (rsn == "shield") s.cancelShield++;
                else if (rsn == "stun") s.cancelStun++;
                else if (rsn == "death") s.cancelDeath++;
                else if (rsn == "rescue") s.cancelRescue++;
            }
            foreach (var w in waves)
            {
                s.perWave.Add(new Dictionary<string, object>
                {
                    ["wave"] = w.index + 1, ["count"] = w.count, ["houses"] = new List<object>(w.houses.ConvertAll(x => (object)x)),
                    ["started"] = w.started, ["startAt"] = w.started ? Ev.Round(w.startAt, 3) : null,
                    ["endAt"] = w.endAt >= 0 ? Ev.Round(w.endAt, 3) : null,
                    ["duration"] = w.endAt >= 0 && w.started ? Ev.Round(w.endAt - w.startAt, 3) : null,
                    ["spawned"] = w.spawned, ["dissipated"] = w.dissipated, ["rescued"] = w.rescued,
                    ["attacks"] = w.attacks, ["damage"] = Ev.Round(w.damage, 3),
                    ["minDurability"] = w.minDurability == double.MaxValue ? null : Ev.Round(w.minDurability, 3)
                });
            }
            for (int hi = 0; hi < L.houses.Count; hi++)
            {
                var h = L.houses[hi];
                int bi = h.buildingIndex;
                int spawned = 0, diss = 0, resc = 0, stranded = 0, attacks = 0;
                double dmg = 0;
                foreach (var r in residents)
                {
                    if (r.houseBuilding != bi) continue;
                    if (r.state == "stranded") { stranded++; continue; }
                    if (r.spawned) spawned++;
                    if (r.resolved && r.finalState == "dissipated") diss++;
                    if (r.resolved && r.finalState == "rescued") resc++;
                }
                var st = Stat(bi);
                double hAtt, hDmg, pcSum = 0, pcCnt = 0, tSum = 0, tCnt = 0, hEx = 0;
                st.TryGetValue("attacks", out hAtt); st.TryGetValue("damageToFountain", out hDmg);
                st.TryGetValue("pathCellsSum", out pcSum); st.TryGetValue("pathCellsCount", out pcCnt);
                st.TryGetValue("turnsSum", out tSum); st.TryGetValue("turnsCount", out tCnt);
                foreach (var r in residents) if (r.houseBuilding == bi) hEx += r.exposure;
                attacks = (int)Math.Round(hAtt); dmg = hDmg;
                double hcx = h.b.x + h.b.w * 0.5, hcy = h.b.y + h.b.h * 0.5;
                double fcx = snap.fx + snap.fw * 0.5, fcy = snap.fy + snap.fh * 0.5;
                double straight = Math.Sqrt((hcx - fcx) * (hcx - fcx) + (hcy - fcy) * (hcy - fcy));
                int roadSteps = h.entranceFlat >= 0 ? L.roadDist[h.entranceFlat] : -1;
                s.perHouse.Add(new Dictionary<string, object>
                {
                    ["house"] = bi, ["id"] = h.b.id, ["uid"] = h.b.uid, ["name"] = h.b.name, ["baseId"] = h.b.baseId,
                    ["pop"] = housePopInitial[bi], ["basis"] = h.b.popBasis ?? "", ["blocked"] = h.blockedReason ?? "",
                    ["entrance"] = h.entranceCell != null ? new List<object> { h.entranceCell[0], h.entranceCell[1] } : null,
                    ["entranceSource"] = h.entranceSource ?? "", ["routeDistance"] = Math.Round(h.routeDistance, 3),
                    ["straightDistance"] = Math.Round(straight, 3),
                    ["roadSteps"] = roadSteps,
                    ["avgPathCells"] = pcCnt > 0 ? Math.Round(pcSum / pcCnt, 3) : -1,
                    ["avgTurns"] = tCnt > 0 ? Math.Round(tSum / tCnt, 3) : -1,
                    ["exposureSeconds"] = Math.Round(hEx, 3),
                    ["spawned"] = spawned, ["dissipated"] = diss, ["rescued"] = resc, ["stranded"] = stranded,
                    ["attacks"] = attacks, ["damage"] = Ev.Round(dmg, 3),
                    ["infectedAt"] = houseInfectedAt[bi] >= 0 ? Ev.Round(houseInfectedAt[bi], 3) : null,
                    ["emptyAt"] = houseEmptyAt[bi] >= 0 ? Ev.Round(houseEmptyAt[bi], 3) : null,
                    ["finalState"] = houseState[bi]
                });
            }
            // categories
            int decLamp = 0, decTree = 0, decFlower = 0, decAngel = 0, decPassive = 0;
            int shSupply = 0, shPurify = 0, shHaste = 0, shSlow = 0, shNone = 0;
            var catDeco = new Dictionary<string, double>();
            var catShop = new Dictionary<string, double>();
            foreach (var d in decos)
            {
                if (d.family == "lamp") decLamp++; else if (d.family == "tree") decTree++;
                else if (d.family == "flowerbed") decFlower++; else if (d.family == "angel") decAngel++;
                else decPassive++;
                AccumulateStats(Stat(d.buildingIndex), catDeco);
            }
            foreach (var sh in shops)
            {
                if (sh.family == "bakery") shSupply++; else if (sh.family == "flower_shop") shPurify++;
                else if (sh.family == "cafe") shHaste++; else if (sh.family == "clock_shop") shSlow++;
                else shNone++;
                AccumulateStats(Stat(sh.buildingIndex), catShop);
            }
            s.perCategory.Add(new Dictionary<string, object>
            {
                ["category"] = "住宅", ["buildings"] = L.houses.Count, ["residents"] = residents.Count,
                ["spawned"] = CountSpawned(), ["dissipated"] = s.dissipated, ["rescued"] = s.rescued, ["stranded"] = s.strandedResidents
            });
            s.perCategory.Add(new Dictionary<string, object>
            {
                ["category"] = "装饰", ["buildings"] = decos.Count, ["lamp"] = decLamp, ["tree"] = decTree,
                ["flowerbed"] = decFlower, ["angel"] = decAngel, ["passive"] = decPassive,
                ["damage"] = RoundDict(catDeco, "damage"), ["kills"] = RoundDict(catDeco, "kills"),
                ["rescues"] = RoundDict(catDeco, "rescues"), ["triggers"] = RoundDict(catDeco, "triggers"),
                ["shieldCancels"] = RoundDict(catDeco, "shieldCancels")
            });
            s.perCategory.Add(new Dictionary<string, object>
            {
                ["category"] = "商店", ["buildings"] = shops.Count, ["supply"] = shSupply, ["purify"] = shPurify,
                ["haste"] = shHaste, ["slow"] = shSlow, ["passive"] = shNone,
                ["heals"] = RoundDict(catShop, "heals"), ["rescues"] = RoundDict(catShop, "rescues"),
                ["triggers"] = RoundDict(catShop, "triggers"), ["slowed"] = RoundDict(catShop, "slowed"),
                ["hastedTargets"] = RoundDict(catShop, "hastedTargets")
            });
            s.perCategory.Add(new Dictionary<string, object>
            {
                ["category"] = "喷泉", ["attacksLanded"] = attacksLanded, ["damage"] = Math.Round(damageToFountain, 3),
                ["healed"] = fountainHealed, ["finalDurability"] = Math.Round(fountain, 3), ["finalTier"] = tier
            });
            s.perCategory.Add(new Dictionary<string, object>
            {
                ["category"] = "琪拉", ["casts"] = kiraCasts, ["rescued"] = kiraRescued
            });
            // deco/shop list
            foreach (var d in decos)
            {
                var r = StatList(d.buildingIndex, d.id, d.name, d.styleId, d.family, "deco", d.active, d.rule);
                s.perDecoShop.Add(r);
            }
            foreach (var sh in shops)
            {
                var r = StatList(sh.buildingIndex, sh.id, sh.name, sh.styleId, sh.family, "shop", sh.active, sh.rule);
                s.perDecoShop.Add(r);
            }
            // anomalies
            s.anomalies.AddRange(warnings);
            foreach (var b in blockedHousesInfo) s.anomalies.Add("blocked_house:" + b["id"] + ":" + b["reason"] + ":pop=" + b["pop"]);
            if (populationUnassigned > 0) s.anomalies.Add("population_unassigned:" + populationUnassigned);
            if (s.outcome == "timeout") s.anomalies.Add("timeout_reached");
            if (s.outcome == "blocked") s.anomalies.Add("blocked_outcome:" + outcomeReason);
            if (L.isolatedRoadCells.Count > 0) s.anomalies.Add("isolated_road_cells:" + L.isolatedRoadCells.Count);
            foreach (var kv in stallCounts) s.anomalies.Add("stall:" + kv.Key + ":" + kv.Value);
            if (L.tempPathCells.Count > 0) s.anomalies.Add("temp_path_used_cells:" + L.tempPathCells.Count);
            int shopNoSkill = shops.Count - (shSupply + shPurify + shHaste + shSlow);
            if (shopNoSkill > 0) s.anomalies.Add("shops_without_skill:" + shopNoSkill);
            if (s.outcome == "victory" && s.attacksLanded == 0 && s.dissipated + s.rescued < residents.Count - strandedList.Count)
                s.anomalies.Add("victory_with_unresolved");
            // ending conflicts (from 059c719 FinaleManager vs R7 proposal)
            s.endingConflicts.Add("坏结局：旧版=战斗中可攻击建筑清空即触发；新提案=喷泉耐久归零触发（建筑被毁不计入战斗）。");
            s.endingConflicts.Add("空城：旧版=仅喷泉无建筑时在战斗中立即坏结局；新提案=outcome=empty 单列、不判好/坏结局。");
            s.endingConflicts.Add("真结局：旧版=胜利+海洋之心+海洋之心净化的居民>0+需NG+；新提案=胜利+海洋之心+获救>0（来源可配置），NG+ 仍由外部存档提供。");
            s.endingConflicts.Add("人口：旧版=总怪物数 clamp(人口,0,100) 且>0时至少20、随机住宅生成；新提案=逐户实际住户守恒、不设上下限、不复制居民。");
            s.endingConflicts.Add("好结局：旧版要求所有波次清空且不存在(海洋之心且存活居民)；新提案=全部可达居民消散或获救且喷泉耐久>0。");
            return s;
        }

        int CountSpawned()
        {
            int n = 0;
            foreach (var r in residents) if (r.spawned) n++;
            return n;
        }

        static void Inc(Dictionary<string, int> d, string k)
        {
            int c; d.TryGetValue(k, out c); d[k] = c + 1;
        }

        static void AccumulateStats(Dictionary<string, double> src, Dictionary<string, double> dst)
        {
            foreach (var kv in src) { double c; dst.TryGetValue(kv.Key, out c); dst[kv.Key] = c + kv.Value; }
        }

        static double RoundDict(Dictionary<string, double> d, string k)
        {
            double v; d.TryGetValue(k, out v); return Math.Round(v, 3);
        }

        Dictionary<string, object> StatList(int bi, string id, string name, string styleId, string family, string kind, bool active, DefenseRule rule)
        {
            var st = Stat(bi);
            var r = new Dictionary<string, object>
            {
                ["building"] = bi, ["id"] = id, ["name"] = name, ["styleId"] = styleId, ["family"] = family,
                ["kind"] = kind, ["active"] = active,
                ["triggers"] = RoundDict(st, "triggers"), ["damage"] = RoundDict(st, "damage"), ["kills"] = RoundDict(st, "kills"),
                ["rescues"] = RoundDict(st, "rescues"), ["heals"] = RoundDict(st, "heals"),
                ["hastedTargets"] = RoundDict(st, "hastedTargets"), ["slowed"] = RoundDict(st, "slowed"),
                ["shieldCancels"] = RoundDict(st, "shieldCancels")
            };
            if (rule != null) r["range"] = rule.range;
            return r;
        }

        public List<Dictionary<string, object>> BuildDecoInfo()
        {
            var list = new List<Dictionary<string, object>>();
            foreach (var d in decos)
            {
                var b = snap.buildings[d.buildingIndex];
                list.Add(new Dictionary<string, object>
                {
                    ["building"] = d.buildingIndex, ["kind"] = "deco", ["id"] = d.id, ["name"] = d.name, ["styleId"] = d.styleId,
                    ["defId"] = b.defId, ["family"] = d.family, ["active"] = d.active,
                    ["x"] = b.x, ["y"] = b.y, ["w"] = b.w, ["h"] = b.h, ["cx"] = d.cx, ["cy"] = d.cy,
                    ["rule"] = d.rule == null ? null : RuleJson(d.rule)
                });
            }
            foreach (var s in shops)
            {
                var b = snap.buildings[s.buildingIndex];
                list.Add(new Dictionary<string, object>
                {
                    ["building"] = s.buildingIndex, ["kind"] = "shop", ["id"] = s.id, ["name"] = s.name, ["styleId"] = s.styleId,
                    ["defId"] = b.defId, ["family"] = s.family, ["active"] = s.active,
                    ["x"] = b.x, ["y"] = b.y, ["w"] = b.w, ["h"] = b.h, ["cx"] = s.cx, ["cy"] = s.cy,
                    ["rule"] = s.rule == null ? null : RuleJson(s.rule)
                });
            }
            return list;
        }

        public Dictionary<string, object> BuildDiagnostics()
        {
            var counts = ComputeCountsRaw(now);
            int total = Convert.ToInt32(counts["total"]);
            int sumParts = Convert.ToInt32(counts["notDeparted"]) + Convert.ToInt32(counts["inTransit"]) + Convert.ToInt32(counts["attacking"])
                + Convert.ToInt32(counts["dissipated"]) + Convert.ToInt32(counts["rescued"]) + Convert.ToInt32(counts["stranded"]);
            var d = new Dictionary<string, object>
            {
                ["warnings"] = new List<object>(warnings.ConvertAll(x => (object)x)),
                ["blockedHouses"] = blockedHousesInfo.ConvertAll(x => (object)x),
                ["isolatedRoadCells"] = L.isolatedRoadCells.Count,
                ["isolatedRoads"] = CellsJson(L.isolatedRoadCells),
                ["tempPathCells"] = CellsJson(L.tempPathCells),
                ["tempPathFixedHouses"] = new List<object>(new List<int>(L.tempPathFixedHouses).ConvertAll(x => (object)x)),
                ["population"] = new Dictionary<string, object>
                {
                    ["requested"] = populationRequested, ["allocated"] = populationAllocated,
                    ["unassigned"] = populationUnassigned, ["basis"] = populationBasis, ["clamped"] = populationClamped
                },
                ["houseAlloc"] = houseAllocInfo.ConvertAll(x => (object)x),
                ["stallCounts"] = StringIntDict(stallCounts),
                ["conservation"] = new Dictionary<string, object>
                {
                    ["total"] = total, ["sumOfStates"] = sumParts, ["ok"] = total == sumParts,
                    ["notDeparted"] = counts["notDeparted"], ["queued"] = counts["queued"], ["inTransit"] = counts["inTransit"],
                    ["waiting"] = counts["waiting"], ["attacking"] = counts["attacking"],
                    ["dissipated"] = counts["dissipated"], ["rescued"] = counts["rescued"], ["stranded"] = counts["stranded"]
                },
                ["marks"] = new Dictionary<string, object>
                {
                    ["enabled"] = cfg.marksEnabled, ["footprints"] = ActiveMarks("foot"), ["blood"] = ActiveMarks("blood"),
                    ["ash"] = ActiveMarks("ash"), ["relics"] = ActiveMarks("relic"), ["evictions"] = markEvictions
                },
                ["layout"] = new Dictionary<string, object>
                {
                    ["plazaSource"] = L.plazaSource, ["rimSlots"] = L.rimSlots.Count, ["waitCells"] = L.waitCells.Count,
                    ["houses"] = L.houses.Count, ["entrances"] = CountEntrances(), ["tempPathEnabled"] = cfg.tempPathEnabled
                }
            };
            return d;
        }

        int CountEntrances()
        {
            int n = 0;
            for (int i = 0; i < L.W * L.H; i++) if (L.isEntrance[i]) n++;
            return n;
        }

        static Dictionary<string, object> StringIntDict(Dictionary<string, int> src)
        {
            var d = new Dictionary<string, object>();
            foreach (var kv in src) d[kv.Key] = kv.Value;
            return d;
        }

        static Dictionary<string, object> RuleJson(DefenseRule r)
        {
            return new Dictionary<string, object>
            {
                ["enabled"] = r.enabled, ["range"] = r.range, ["damage"] = r.damage, ["interval"] = r.interval,
                ["stunSeconds"] = r.stunSeconds, ["maxTargets"] = r.maxTargets, ["rescueCount"] = r.rescueCount,
                ["shieldSeconds"] = r.shieldSeconds, ["slowMult"] = r.slowMult, ["heal"] = r.heal,
                ["durationSeconds"] = r.durationSeconds, ["intervalScale"] = r.intervalScale,
                ["requireFountainInRange"] = r.requireFountainInRange, ["family"] = r.family
            };
        }

        public static List<object> CellsJson(List<int> cells, int W = 0)
        {
            var l = new List<object>();
            if (cells == null || W <= 0) return l;
            foreach (int f in cells) l.Add(new List<object> { f % W, f / W });
            return l;
        }

        List<object> CellsJson(List<int> cells)
        {
            return CellsJson(cells, L.W);
        }

        // ---------------- json exports ----------------
        public Dictionary<string, object> SnapshotJson()
        {
            var bList = new List<object>();
            foreach (var b in snap.buildings)
            {
                var bd = new Dictionary<string, object>
                {
                    ["id"] = b.id, ["uid"] = b.uid, ["defId"] = b.defId, ["baseId"] = b.baseId, ["styleId"] = b.styleId,
                    ["kind"] = b.kindRaw, ["name"] = b.name, ["x"] = b.x, ["y"] = b.y, ["w"] = b.w, ["h"] = b.h,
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

        public Dictionary<string, object> ConfigJson()
        {
            var sf = new Dictionary<string, object>();
            foreach (var kv in cfg.shopStyleFamilies) sf[kv.Key] = kv.Value;
            var bf = new Dictionary<string, object>();
            foreach (var kv in cfg.shopBaseFamilies) bf[kv.Key] = kv.Value;
            return new Dictionary<string, object>
            {
                ["schema"] = Day10Config.Schema,
                ["sim"] = new Dictionary<string, object>
                {
                    ["fixedRate"] = cfg.fixedRate, ["seed"] = cfg.seed, ["maxDurationSeconds"] = cfg.maxDurationSeconds,
                    ["openingSeconds"] = cfg.openingSeconds, ["sampleInterval"] = cfg.sampleInterval, ["openingInfectSpread"] = cfg.openingInfectSpread,
                    ["onsetJitter"] = cfg.onsetJitter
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
                    ["walkSpeed"] = cfg.walkSpeed, ["plazaSpeed"] = cfg.plazaSpeed, ["ashSeconds"] = cfg.ashSeconds,
                    ["onsetSeconds"] = cfg.onsetSeconds, ["exitInterval"] = cfg.exitInterval, ["staggerSeconds"] = cfg.staggerSeconds,
                    ["windupSeconds"] = cfg.windupSeconds, ["attackInterval"] = cfg.attackInterval, ["attackDamage"] = cfg.attackDamage,
                    ["baseHp"] = cfg.baseHp, ["stallRecomputeSeconds"] = cfg.stallRecomputeSeconds, ["cellCapacity"] = cfg.cellCapacity,
                    ["stunImmunitySeconds"] = cfg.stunImmunitySeconds
                },
                ["fountain"] = new Dictionary<string, object>
                {
                    ["maxDurability"] = cfg.fountainMaxDurability, ["tier75"] = cfg.tier75, ["tier50"] = cfg.tier50, ["tier25"] = cfg.tier25
                },
                ["defense"] = new Dictionary<string, object>
                {
                    ["lamp"] = RuleJson(cfg.lamp), ["tree"] = RuleJson(cfg.tree), ["flowerbed"] = RuleJson(cfg.flowerbed), ["angel"] = RuleJson(cfg.angel),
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
                    ["cafe"] = RuleJson(cfg.shopHaste), ["clock_shop"] = RuleJson(cfg.shopSlow),
                    ["styleFamilies"] = sf, ["baseFamilies"] = bf
                },
                ["kira"] = new Dictionary<string, object>
                {
                    ["enabled"] = cfg.kiraHolyFireEnabled, ["autoCast"] = cfg.kiraAutoCast,
                    ["maxRescueTargets"] = cfg.kiraMaxRescueTargets, ["cleanseDust"] = cfg.kiraCleanseDust,
                    ["activeButtonEnabled"] = cfg.kiraActiveButtonEnabled, ["kindleSeconds"] = cfg.kiraKindleSeconds,
                    ["waveKindleSeconds"] = cfg.kiraWaveKindleSeconds,
                    ["holyFire"] = new Dictionary<string, object>
                    {
                        ["enabled"] = cfg.kiraHolyFireEnabled, ["autoCast"] = cfg.kiraAutoCast,
                        ["autoDelayAfterWave3"] = cfg.kiraAutoDelayAfterWave3, ["radius"] = cfg.kiraRadius,
                        ["cooldown"] = cfg.kiraCooldown, ["castSeconds"] = cfg.kiraCastSeconds,
                        ["exhaustSeconds"] = cfg.kiraExhaustSeconds, ["maxRescueTargets"] = cfg.kiraMaxRescueTargets,
                        ["cleanseDust"] = cfg.kiraCleanseDust, ["activeButtonEnabled"] = cfg.kiraActiveButtonEnabled
                    }
                },
                ["marks"] = new Dictionary<string, object>
                {
                    ["enabled"] = cfg.marksEnabled, ["maxFootprintsPerCell"] = cfg.maxFootprintsPerCell,
                    ["maxBloodPerCell"] = cfg.maxBloodPerCell, ["maxAshPerCell"] = cfg.maxAshPerCell,
                    ["maxRelics"] = cfg.maxRelics, ["relicChance"] = cfg.relicChance, ["relicMinSpacing"] = cfg.relicMinSpacing,
                    ["bloodOnHitChance"] = cfg.bloodOnHitChance, ["bloodFade"] = cfg.bloodFadeEnabled
                },
                ["brokenRoad"] = new Dictionary<string, object>
                {
                    ["tempPathEnabled"] = cfg.tempPathEnabled, ["tempPathCostPerCell"] = cfg.tempPathCostPerCell
                },
                ["ending"] = new Dictionary<string, object>
                {
                    ["requireHeartForTrue"] = cfg.endingRequireHeartForTrue, ["trueRescueSource"] = cfg.endingTrueRescueSource,
                    ["scheme"] = cfg.endingScheme, ["rescueRatio"] = cfg.endingRescueRatio,
                    ["minRescued"] = cfg.endingMinRescued, ["ngPlus"] = cfg.endingNgPlus
                }
            };
        }

        public Dictionary<string, object> LayoutJson()
        {
            var roads = new List<int>();
            var tempRoads = new List<int>();
            var plazaWalk = new List<int>();
            var plazaGround = new List<int>();
            var roadDist = new List<object>();
            for (int f = 0; f < L.W * L.H; f++)
            {
                if (L.isRoad[f]) roads.Add(f);
                if (L.isTempRoad[f]) tempRoads.Add(f);
                if (L.plazaWalk[f]) plazaWalk.Add(f);
                if (L.plazaGround[f]) plazaGround.Add(f);
                if (L.RoadOrTemp(f) && L.roadDist[f] >= 0) roadDist.Add(new List<object> { L.X(f), L.Y(f), L.roadDist[f] });
            }
            var houses = new List<object>();
            foreach (var h in L.houses)
            {
                houses.Add(new Dictionary<string, object>
                {
                    ["house"] = h.buildingIndex, ["id"] = h.b.id,
                    ["entrance"] = h.entranceCell != null ? new List<object> { h.entranceCell[0], h.entranceCell[1] } : null,
                    ["entranceSource"] = h.entranceSource ?? "", ["blocked"] = h.blockedReason ?? "",
                    ["adjacentRoads"] = h.adjacentRoads.Count, ["tempPathFixed"] = h.tempPathFixed,
                    ["routeDistance"] = Math.Round(h.routeDistance, 3)
                });
            }
            return new Dictionary<string, object>
            {
                ["width"] = L.W, ["height"] = L.H,
                ["plazaSource"] = L.plazaSource,
                ["roads"] = CellsJson(roads), ["tempRoads"] = CellsJson(tempRoads),
                ["plazaWalk"] = CellsJson(plazaWalk), ["plazaGround"] = CellsJson(plazaGround),
                ["rimSlots"] = CellsJson(L.rimSlots), ["waitCells"] = CellsJson(L.waitCells),
                ["fountainCells"] = CellsJson(L.fountainCells),
                ["roadDist"] = roadDist,
                ["isolatedRoadCells"] = CellsJson(L.isolatedRoadCells),
                ["tempPathCells"] = CellsJson(L.tempPathCells),
                ["houses"] = houses,
                ["warnings"] = new List<object>(L.warnings.ConvertAll(x => (object)x))
            };
        }

        public Dictionary<string, object> ResultJson()
        {
            return new Dictionary<string, object>
            {
                ["schema"] = "day10-result-1",
                ["scenario"] = SnapshotJson(),
                ["config"] = ConfigJson(),
                ["layout"] = LayoutJson(),
                ["events"] = new List<object>(events.ConvertAll(x => (object)x)),
                ["samples"] = new List<object>(samples.ConvertAll(x => (object)x)),
                ["summary"] = SummaryJson(result.summary ?? BuildSummary()),
                ["diagnostics"] = result.diagnostics ?? BuildDiagnostics(),
                ["decoInfo"] = new List<object>((result.decoInfo ?? BuildDecoInfo()).ConvertAll(x => (object)x))
            };
        }

        public static Dictionary<string, object> SummaryJson(SimSummary s)
        {
            var d = new Dictionary<string, object>
            {
                ["outcome"] = s.outcome, ["ending"] = s.ending, ["r6LegacyEnding"] = s.r6LegacyEnding,
                ["endingControl"] = s.endingControl, ["endingScheme"] = s.endingScheme,
                ["rescueRatio"] = s.rescueRatio, ["endingEval"] = s.endingEval,
                ["outcomeReason"] = s.outcomeReason, ["durationSeconds"] = s.durationSeconds,
                ["fountainDurability"] = s.fountainDurability, ["fountainTier"] = s.fountainTier,
                ["populationTotal"] = s.populationTotal, ["residentsTotal"] = s.residentsTotal,
                ["reachableResidents"] = s.reachableResidents, ["strandedResidents"] = s.strandedResidents,
                ["dissipated"] = s.dissipated, ["rescued"] = s.rescued,
                ["dissipatedByCause"] = DictIntJson(s.dissipatedByCause), ["rescuedByCause"] = DictIntJson(s.rescuedByCause),
                ["attacksLanded"] = s.attacksLanded, ["damageToFountain"] = s.damageToFountain,
                ["fountainHealed"] = s.fountainHealed, ["waveCount"] = s.waveCount,
                ["perWave"] = new List<object>(s.perWave.ConvertAll(x => (object)x)),
                ["perHouse"] = new List<object>(s.perHouse.ConvertAll(x => (object)x)),
                ["perCategory"] = new List<object>(s.perCategory.ConvertAll(x => (object)x)),
                ["perDecoShop"] = new List<object>(s.perDecoShop.ConvertAll(x => (object)x)),
                ["endingConflicts"] = new List<object>(s.endingConflicts.ConvertAll(x => (object)x)),
                ["anomalies"] = new List<object>(s.anomalies.ConvertAll(x => (object)x)),
                ["kiraCasts"] = s.kiraCasts, ["kiraRescued"] = s.kiraRescued,
                ["marksFootprints"] = s.marksFootprints, ["marksBlood"] = s.marksBlood,
                ["marksAsh"] = s.marksAsh, ["marksRelics"] = s.marksRelics, ["markEvictions"] = s.markEvictions,
                ["exposurePersonSeconds"] = s.exposurePersonSeconds,
                ["controlExposurePersonSeconds"] = s.controlExposurePersonSeconds,
                ["exposedResidents"] = s.exposedResidents,
                ["cancelShield"] = s.cancelShield, ["cancelStun"] = s.cancelStun,
                ["cancelDeath"] = s.cancelDeath, ["cancelRescue"] = s.cancelRescue
            };
            return d;
        }

        static Dictionary<string, object> DictIntJson(Dictionary<string, int> src)
        {
            var d = new Dictionary<string, object>();
            foreach (var kv in src) d[kv.Key] = kv.Value;
            return d;
        }

        public string ResultJsonString(bool pretty = false)
        {
            if (result.summary == null) FinalizeResult();
            return Json.Write(ResultJson(), pretty);
        }
    }
}
