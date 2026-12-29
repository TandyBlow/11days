using System;
using System.Collections.Generic;

namespace EconomyR3
{
    // R12.1 formal runtime: M1-C combos, M2-C road service range, M4-C move fee.
    public partial class ER3Engine
    {
        public ER3R12Rules r12;
        public bool R12 => r12 != null;

        public List<Dictionary<string, object>> combo_instances = new List<Dictionary<string, object>>();
        public Dictionary<int, Dictionary<string, double>> combo_per_uid = new Dictionary<int, Dictionary<string, double>>();
        public Dictionary<int, double> combo_range = new Dictionary<int, double>();
        public HashSet<string> combo_flags = new HashSet<string>();
        public double combo_cap_bonus = 0.0;
        public HashSet<string> combo_rebated_combos = new HashSet<string>();
        public HashSet<string> combo_discovered = new HashSet<string>();
        public Dictionary<string, double> combo_last_rebate = new Dictionary<string, double>();
        public bool comboDiscoveredMissing;
        public int moves_today = 0, moves_total = 0;
        public double move_fee_total = 0.0, combo_rebate_total = 0.0, last_move_fee = 0.0;
        public Dictionary<string, double> r12_flow = NewR12Flow();
        public Dictionary<int, double[]> route_weights = new Dictionary<int, double[]>();
        public Dictionary<int, double> route_norm = new Dictionary<int, double>();

        static readonly HashSet<string> ComboPctKeys = new HashSet<string>
        {
            "income_res", "demand_res", "price_shop", "sales_shop", "prod_prod", "pop_res", "night_shop", "shop_dist",
        };

        public static Dictionary<string, double> NewR12Flow()
        {
            return new Dictionary<string, double>
            {
                ["potential_demand"] = 0, ["reachable_demand"] = 0, ["decay_loss"] = 0, ["fulfilled"] = 0,
                ["unmet_capacity"] = 0, ["unmet_stock"] = 0, ["unmet_no_route"] = 0,
                ["combo_rebate"] = 0, ["move_fee"] = 0,
            };
        }

        public double MoveFeeFor(ER3Building b)
        {
            if (!R12 || b == null) return 0.0;
            if (moves_today < r12.m4_free_per_day) return 0.0;
            return r12.m4_fee * b.d.cost;
        }

        public double NextMoveFee(int uid)
        {
            if (!R12) return 0.0;
            return by_uid.TryGetValue(uid, out var b) ? MoveFeeFor(b) : 0.0;
        }

        public int FreeMovesLeft => R12 ? Math.Max(0, r12.m4_free_per_day - moves_today) : 0;

        void TryVisit(int j, int jx, int jy, int nd, int[] dist, List<int>[] buckets)
        {
            if ((inRoot[j] || FountainZone.IsPlazaCell(jx, jy)) && nd < dist[j])
            {
                dist[j] = nd;
                buckets[nd].Add(j);
            }
        }

        // Legacy uncached BFS; kept as the reference for cache tests.
        int[] RoadBfsFromAdjLegacy(List<int> adj, int limit)
        {
            int n = w * h;
            var dist = new int[n];
            for (int k = 0; k < n; k++) dist[k] = INF;
            var buckets = new List<int>[limit + 2];
            for (int k = 0; k < buckets.Length; k++) buckets[k] = new List<int>();
            if (adj != null && inRoot != null)
                foreach (int i in adj)
                    if (inRoot[i] && dist[i] == INF) { dist[i] = 0; buckets[0].Add(i); }
            int W = w, H = h;
            for (int di = 0; di <= limit; di++)
            {
                var bl = buckets[di];
                while (bl.Count > 0)
                {
                    int i = bl[bl.Count - 1];
                    bl.RemoveAt(bl.Count - 1);
                    if (dist[i] != di) continue;
                    int nd = di + 1;
                    if (nd > limit) continue;
                    int x = i % W, y = i / W;
                    if (x > 0) TryVisit(i - 1, x - 1, y, nd, dist, buckets);
                    if (x + 1 < W) TryVisit(i + 1, x + 1, y, nd, dist, buckets);
                    if (y > 0) TryVisit(i - W, x, y - 1, nd, dist, buckets);
                    if (y + 1 < H) TryVisit(i + W, x, y + 1, nd, dist, buckets);
                }
            }
            return dist;
        }

        int RoadDistTo(ER3Building cand, int[] distArr)
        {
            int best = INF;
            if (adj_road.TryGetValue(cand.uid, out var ar) && ar != null)
                foreach (int i in ar) { int v = distArr[i]; if (v < best) best = v; }
            return best < INF ? best + 1 : INF;
        }

        static bool UidsBetter(List<int> cand, List<int> best)
        {
            int n = Math.Min(cand.Count, best.Count);
            for (int i = 0; i < n; i++) if (cand[i] != best[i]) return cand[i] < best[i];
            return cand.Count < best.Count;
        }

        public void R12Prepass()
        {
            combo_last_rebate.Clear();
            if (!R12)
            {
                combo_instances.Clear(); combo_per_uid.Clear(); combo_range.Clear(); combo_flags.Clear(); combo_cap_bonus = 0.0;
                return;
            }
            DetectCombosR12(out var inst, out var per, out var rb, out var flags, out var capb);
            combo_instances = inst; combo_per_uid = per; combo_range = rb; combo_flags = flags; combo_cap_bonus = capb;
            foreach (var i in inst)
            {
                string cid = (string)i["combo"];
                if (!r12.comboById.TryGetValue(cid, out var def)) continue;
                if (!def.rewards.TryGetValue("build_rebate", out double pct) || pct <= 0) continue;
                if (r12.rebate_once_per_combo && combo_rebated_combos.Contains(cid)) continue;
                double total = 0.0;
                foreach (int u in (List<int>)i["uids"])
                {
                    if (!by_uid.TryGetValue(u, out var b) || b.is_road || b.is_gift || b.paid <= 0 || b.state != 1) continue;
                    double amt = b.paid * Math.Min(0.5, pct);
                    if (amt <= 0) continue;
                    funds += amt;
                    flow["refund"] += amt;
                    if (day_stats != null) DsAdd("refund", amt);
                    LedgerAdd("combo_rebate", amt, 0, b.bid);
                    r12_flow["combo_rebate"] += amt;
                    combo_rebate_total += amt;
                    total += amt;
                }
                if (total > 0) { combo_rebated_combos.Add(cid); combo_last_rebate[cid] = total; }
            }
        }

        public List<Dictionary<string, object>> ClaimNewComboDiscoveries()
        {
            EnsureComputed();
            var list = new List<Dictionary<string, object>>();
            if (!R12) return list;
            var seen = new HashSet<string>();
            foreach (var inst in combo_instances)
            {
                string cid = (string)inst["combo"];
                if (!seen.Add(cid) || combo_discovered.Contains(cid)) continue;
                combo_discovered.Add(cid);
                var o = ComboBrief(this, inst);
                o["day"] = day;
                double reb = 0;
                combo_last_rebate.TryGetValue(cid, out reb);
                o["rebate"] = Math.Round(reb, 2);
                if (r12.comboById.TryGetValue(cid, out var def))
                {
                    if (def.rewards.TryGetValue("build_rebate", out double pct)) o["rebate_pct"] = pct;
                    o["reward"] = def.effect;
                }
                list.Add(o);
            }
            return list;
        }

        public bool ComboDiscovered(string id) => combo_discovered != null && combo_discovered.Contains(id);

        public List<Dictionary<string, object>> ComboCollection()
        {
            EnsureComputed();
            var l = new List<Dictionary<string, object>>();
            if (r12 == null) return l;
            var active = new Dictionary<string, List<int>>();
            foreach (var inst in combo_instances)
            {
                string cid = (string)inst["combo"];
                if (!active.ContainsKey(cid)) active[cid] = (List<int>)inst["uids"];
            }
            foreach (var c in r12.combos)
            {
                var row = new Dictionary<string, object>
                {
                    ["id"] = c.id, ["name"] = c.name, ["desc"] = c.desc, ["effect"] = c.effect,
                    ["discovered"] = combo_discovered.Contains(c.id), ["active"] = active.ContainsKey(c.id),
                    ["members"] = new List<object>(),
                };
                var mem = (List<object>)row["members"];
                foreach (string m in c.members)
                {
                    var d = Def(m);
                    mem.Add(new Dictionary<string, object> { ["bid"] = m, ["name"] = d != null ? d.name : m });
                }
                if (active.TryGetValue(c.id, out var uids)) row["uids"] = new List<int>(uids);
                l.Add(row);
            }
            return l;
        }

        void DetectCombosR12(out List<Dictionary<string, object>> instances, out Dictionary<int, Dictionary<string, double>> perUid,
            out Dictionary<int, double> rangeBonus, out HashSet<string> flags, out double capBonus)
        {
            instances = new List<Dictionary<string, object>>();
            perUid = new Dictionary<int, Dictionary<string, double>>();
            rangeBonus = new Dictionary<int, double>();
            flags = new HashSet<string>();
            capBonus = 0.0;
            var active = new List<ER3Building>();
            foreach (var b in buildings)
            {
                if (b.state != 1 || b.bid == "fountain" || b.bid == "heart_of_sea" || b.is_road) continue;
                if ((b.d.cat == "residence" || b.d.cat == "commerce") && !b.accessible) continue;
                active.Add(b);
            }
            if (active.Count == 0) return;
            active.Sort((a, c) => a.uid.CompareTo(c.uid));
            var byId = new Dictionary<string, List<ER3Building>>();
            foreach (var b in active)
            {
                if (!byId.TryGetValue(b.bid, out var l)) { l = new List<ER3Building>(); byId[b.bid] = l; }
                l.Add(b);
            }
            int cdist = r12.m1_cdist;
            var accepted = new List<(ER3ComboDef def, List<int> uids, int metric)>();
            foreach (var combo in r12.combos)
            {
                string rare = null;
                int rareCount = int.MaxValue;
                foreach (var m in combo.members)
                {
                    int cnt = byId.TryGetValue(m, out var ml) ? ml.Count : 0;
                    if (cnt < rareCount || (cnt == rareCount && string.CompareOrdinal(m, rare) < 0)) { rareCount = cnt; rare = m; }
                }
                if (rareCount == 0) continue;
                var anchors = byId[rare];
                var seenSets = new HashSet<string>();
                List<int> buids = null;
                int bmetric = 0;
                foreach (var a in anchors)
                {
                    if (Array.IndexOf(combo.members, a.bid) < 0) continue;
                    var dm = RoadBfsFromAdj(adj_road.TryGetValue(a.uid, out var aadj) ? aadj : null, cdist + 1);
                    var uidSet = new HashSet<int> { a.uid };
                    bool ok = true;
                    int metric = 0;
                    foreach (var m in combo.members)
                    {
                        if (m == a.bid) continue;
                        if (!byId.TryGetValue(m, out var cands)) { ok = false; break; }
                        int bestD = INF;
                        ER3Building bestC = null;
                        foreach (var c in cands)
                        {
                            if (uidSet.Contains(c.uid)) continue;
                            int d = RoadDistTo(c, dm);
                            if (d > cdist) continue;
                            if (d < bestD || (d == bestD && (bestC == null || c.uid < bestC.uid))) { bestD = d; bestC = c; }
                        }
                        if (bestC == null) { ok = false; break; }
                        uidSet.Add(bestC.uid);
                        if (bestD > metric) metric = bestD;
                    }
                    if (!ok) continue;
                    var sorted = new List<int>(uidSet);
                    sorted.Sort();
                    string key = string.Join(",", sorted);
                    if (!seenSets.Add(key)) continue;
                    if (buids == null || UidsBetter(sorted, buids)) { buids = sorted; bmetric = metric; }
                }
                if (buids != null) accepted.Add((combo, buids, bmetric));
            }
            foreach (var inst in accepted)
            {
                var rew = inst.def.rewards;
                foreach (int u in inst.uids)
                {
                    if (!perUid.TryGetValue(u, out var pu)) { pu = new Dictionary<string, double>(); perUid[u] = pu; }
                    foreach (var kv in rew)
                        if (ComboPctKeys.Contains(kv.Key))
                        {
                            pu.TryGetValue(kv.Key, out double cur);
                            pu[kv.Key] = cur + kv.Value;
                        }
                    if (rew.TryGetValue("range_public", out double rp) && rp > 0)
                    {
                        rangeBonus.TryGetValue(u, out double cur);
                        rangeBonus[u] = Math.Min(6.0, cur + rp);
                    }
                }
                if (rew.TryGetValue("cap", out double cp) && cp > 0) capBonus += cp;
                if (rew.TryGetValue("well_all_prod", out double wp) && wp != 0) flags.Add("well_all_prod");
                if (rew.TryGetValue("flowerbed_all_shop", out double fp) && fp != 0) flags.Add("flowerbed_all_shop");
                instances.Add(new Dictionary<string, object>
                {
                    ["combo"] = inst.def.id, ["name"] = inst.def.name, ["uids"] = inst.uids,
                    ["weight"] = 1.0, ["metric"] = inst.metric, ["trigger"] = "C",
                });
            }
        }

        double ComboRangeEff(ER3Building f)
        {
            double rr = f.d.radius;
            if (combo_range.TryGetValue(f.uid, out double b)) rr += b;
            return rr;
        }

        int[] RoadReachDist(ER3Building facility, double rEff)
        {
            return RoadBfsFromAdj(adj_road.TryGetValue(facility.uid, out var ar) ? ar : null, (int)Math.Ceiling(rEff) + 1);
        }

        bool ReachOk(ER3Building consumer, ER3Building fac, double rEff, Dictionary<long, int[]> cache)
        {
            long key = (long)fac.uid * 100000L + (long)Math.Round(rEff * 100.0);
            if (!cache.TryGetValue(key, out var dist))
            {
                dist = RoadReachDist(fac, rEff);
                cache[key] = dist;
            }
            if (!adj_road.TryGetValue(consumer.uid, out var car) || car == null) return false;
            foreach (int i in car)
            {
                int v = dist[i];
                if (v < INF && v + 1 <= rEff + EPS) return true;
            }
            return false;
        }

        void RecomputePublicR12()
        {
            var active = new List<ER3Building>();
            foreach (var b in buildings) if (b.state == 1) active.Add(b);
            var res = new List<ER3Building>();
            var prod = new List<ER3Building>();
            var com = new List<ER3Building>();
            var clinics = new List<ER3Building>();
            var markets = new List<ER3Building>();
            var wells = new List<ER3Building>();
            var clocks = new List<ER3Building>();
            var lookouts = new List<ER3Building>();
            var lamps = new List<ER3Building>();
            var benches = new List<ER3Building>();
            foreach (var b in active)
            {
                if (b.d.cat == "residence" && b.accessible) res.Add(b);
                else if (b.d.cat == "production") prod.Add(b);
                else if (b.d.cat == "commerce") com.Add(b);
                if (b.bid == "clinic") clinics.Add(b);
                else if (b.bid == "market") markets.Add(b);
                else if (b.bid == "well") wells.Add(b);
                else if (b.bid == "clock_tower") clocks.Add(b);
                else if (b.bid == "lookout") lookouts.Add(b);
                else if (b.bid == "lamp") lamps.Add(b);
                else if (b.bid == "bench") benches.Add(b);
            }
            var cache = new Dictionary<long, int[]>();

            ER3Building AnyRoad(ER3Building consumer, List<ER3Building> facs)
            {
                foreach (var f in facs) if (ReachOk(consumer, f, ComboRangeEff(f), cache)) return f;
                return null;
            }
            ER3Building EuclidOk(ER3Building consumer, List<ER3Building> facs)
            {
                foreach (var f in facs)
                    if (RectDist(consumer.x, consumer.y, consumer.w, consumer.h, f.x, f.y, f.w, f.h) <= ComboRangeEff(f) + EPS) return f;
                return null;
            }

            foreach (var b in res)
            {
                var d = b.d;
                var bb = b.b;
                var eff = b.effects;
                bb.breakdown.TryGetValue("clock_pct", out double oldClock);
                if (d.no_life)
                {
                    bb.life_ps = 0.0;
                    eff.Remove("clinic_life");
                }
                else
                {
                    var cl = AnyRoad(b, clinics);
                    double lifeRed = cl != null ? cl.d.clinic_life_discount : 0.0;
                    bb.life_ps = bb.pop / 60.0 * rules.life_per_min * (1.0 - lifeRed);
                    if (cl != null) eff.Add("clinic_life"); else eff.Remove("clinic_life");
                }
                var mk = AnyRoad(b, markets);
                double demMult = 1.0;
                if (mk != null)
                {
                    demMult += mk.d.market_demand_bonus;
                    eff.Add("market_demand");
                }
                else eff.Remove("market_demand");
                var bn = EuclidOk(b, benches);
                if (bn != null)
                {
                    demMult += bn.d.bench_demand_bonus;
                    eff.Add("bench_demand");
                }
                else eff.Remove("bench_demand");
                bb.demand_ps = bb.pop / 60.0 * rules.shop_per_min * demMult;
                var ck = AnyRoad(b, clocks);
                double newClock = ck != null ? ck.d.clock_bonus : 0.0;
                double mult = bb.mult - oldClock + newClock;
                bb.mult = mult;
                bb.breakdown["clock_pct"] = newClock;
                bb.income_ps = d.income / 60.0 * mult;
                if (ck != null) eff.Add("clock_tower_res"); else eff.Remove("clock_tower_res");
            }

            foreach (var b in prod)
            {
                var d = b.d;
                var bb = b.b;
                var eff = b.effects;
                double baseCyc;
                if (b.bid == "farm")
                {
                    bool wellOk = AnyRoad(b, wells) != null;
                    config.cropById.TryGetValue(b.crop ?? "", out var crop);
                    bb.yield = (crop != null ? crop.yield : 0.0) * (wellOk ? 1.25 : 1.0);
                    baseCyc = crop != null ? crop.cycle : 0.0;
                    if (wellOk) eff.Add("well_bonus"); else eff.Remove("well_bonus");
                }
                else if (b.bid == "orchard")
                {
                    bool wellOk = AnyRoad(b, wells) != null;
                    bb.yield = d.out_ * (wellOk ? 1.25 : 1.0);
                    baseCyc = d.cycle;
                    if (wellOk) eff.Add("well_bonus"); else eff.Remove("well_bonus");
                }
                else
                {
                    baseCyc = d.cycle;
                }
                var ck = AnyRoad(b, clocks);
                double clockRate = 1.0 + (ck != null ? ck.d.clock_bonus : 0.0);
                bb.cycle = baseCyc / clockRate;
                if (b.bid == "orchard") bb.first = (d.first_cycle > 0 ? d.first_cycle : d.cycle) / clockRate;
                else bb.first = baseCyc / clockRate;
                if (ck != null) eff.Add("clock_tower_prod"); else eff.Remove("clock_tower_prod");
            }

            foreach (var b in com)
            {
                var d = b.d;
                var bb = b.b;
                var eff = b.effects;
                var lk = AnyRoad(b, lookouts);
                double bonus = lk != null ? lk.d.lookout_dist_bonus : 0.0;
                bb.dist = d.dist + bonus;
                bb.breakdown["lookout_dist_bonus"] = bonus;
                if (lk != null) eff.Add("lookout_dist"); else eff.Remove("lookout_dist");
                var lp = AnyRoad(b, lamps);
                double nm = 1.0 + (lp != null ? lp.d.lamp_night_sales : 0.0);
                bb.night_mult = nm;
                bb.breakdown["night_pct"] = lp != null ? lp.d.lamp_night_sales : 0.0;
                if (lp != null) eff.Add("lamp_night_aura"); else eff.Remove("lamp_night_aura");
            }
        }

        void ApplyComboRewards()
        {
            if (!R12) return;
            var per = combo_per_uid;
            foreach (var b in active_res)
            {
                if (!per.TryGetValue(b.uid, out var pu)) continue;
                pu.TryGetValue("income_res", out double inc);
                pu.TryGetValue("demand_res", out double dem);
                pu.TryGetValue("pop_res", out double popb);
                if (inc != 0.0)
                {
                    b.b.income_ps *= (1.0 + inc);
                    b.b.mult += inc;
                    b.b.breakdown["combo_income_pct"] = inc;
                    b.effects.Add("combo_bonus");
                }
                if (dem != 0.0)
                {
                    b.b.demand_ps *= (1.0 + dem);
                    b.b.breakdown["combo_demand_pct"] = dem;
                    b.effects.Add("combo_bonus");
                }
                if (popb != 0.0)
                {
                    double oldPop = b.b.pop;
                    double newPop = Math.Floor(oldPop * (1.0 + popb) + 1e-9);
                    double ratio = oldPop > 0 ? newPop / oldPop : 1.0;
                    b.b.pop = newPop;
                    b.b.life_ps *= ratio;
                    b.b.demand_ps *= ratio;
                    b.b.breakdown_pop["combo_pop_pct"] = popb;
                    b.effects.Add("combo_bonus");
                }
            }
            List<ER3Building> fbs = null;
            if (combo_flags.Contains("flowerbed_all_shop"))
            {
                fbs = new List<ER3Building>();
                foreach (var x in active_scenery) if (x.bid == "flowerbed") fbs.Add(x);
            }
            foreach (var b in active_shop)
            {
                if (!per.TryGetValue(b.uid, out var pu)) continue;
                pu.TryGetValue("price_shop", out double price);
                pu.TryGetValue("sales_shop", out double sales);
                pu.TryGetValue("night_shop", out double night);
                pu.TryGetValue("shop_dist", out double sdist);
                if (price != 0.0) { b.b.price *= (1.0 + price); b.b.breakdown["combo_price_pct"] = price; b.effects.Add("combo_bonus"); }
                if (sales != 0.0) { b.b.sales_ps *= (1.0 + sales); b.b.breakdown["combo_sales_pct"] = sales; b.effects.Add("combo_bonus"); }
                if (night != 0.0) { b.b.night_mult *= (1.0 + night); b.b.breakdown["combo_night_pct"] = night; b.effects.Add("combo_bonus"); }
                if (sdist != 0.0) { b.b.dist += sdist; b.effects.Add("combo_bonus"); }
                if (fbs != null && fbs.Count > 0 && b.bid != "cafe" && b.bid != "flower_shop")
                {
                    foreach (var fb in fbs)
                    {
                        if (!IsAdj(b, fb)) continue;
                        double fbPct = fb.d.adj_shop_price;
                        b.b.price *= (1.0 + fbPct);
                        b.b.breakdown["flowerbed_pct"] = fbPct;
                        b.effects.Add("flowerbed_shop_bonus");
                        b.effects.Add("combo_capability");
                        break;
                    }
                }
            }
            List<ER3Building> wells = null;
            if (combo_flags.Contains("well_all_prod"))
            {
                wells = new List<ER3Building>();
                foreach (var x in active_public) if (x.bid == "well") wells.Add(x);
            }
            foreach (var b in active_prod)
            {
                if (!per.TryGetValue(b.uid, out var pu)) continue;
                pu.TryGetValue("prod_prod", out double prod);
                if (prod != 0.0) { b.b.yield *= (1.0 + prod); b.effects.Add("combo_bonus"); }
                if (wells != null && wells.Count > 0 && (b.bid == "fishery" || b.bid == "ranch"))
                {
                    foreach (var wl in wells)
                    {
                        if (RectDist(b.x, b.y, b.w, b.h, wl.x, wl.y, wl.w, wl.h) <= wl.d.radius + EPS)
                        {
                            b.b.yield *= 1.25;
                            b.effects.Add("well_bonus");
                            b.effects.Add("combo_capability");
                            break;
                        }
                    }
                }
            }
        }

        void ComputeRoutesR12()
        {
            if (PreviewCacheEnabled && planRouteCache != null && planBfsCache != null && inRoot != null)
                ComputeRoutesR12Cached();
            else
                ComputeRoutesR12Legacy();
        }

        // Legacy uncached route allocation for R12; kept as the reference for cache tests.
        public void ComputeRoutesR12Legacy()
        {
            var newRoutes = new Dictionary<int, List<int[]>>();
            route_weights = new Dictionary<int, double[]>();
            route_norm = new Dictionary<int, double>();
            var shops = new List<ER3Building>();
            foreach (var b in active_shop)
                if (b.accessible && adj_road.TryGetValue(b.uid, out var ar) && ar != null && ar.Count > 0) shops.Add(b);
            if (shops.Count == 0) { routes = newRoutes; return; }
            double R = r12.m2_range;
            var shopMaps = new List<(int uid, double sdist, int[] dist)>();
            foreach (var s in shops)
            {
                double sdist = R + (s.b.dist - s.d.dist);
                int limit = (int)Math.Ceiling(sdist) + 1;
                shopMaps.Add((s.uid, sdist, RoadBfsFromAdj(adj_road[s.uid], limit)));
            }
            foreach (var r in active_res)
            {
                if (!r.accessible) continue;
                if (!adj_road.TryGetValue(r.uid, out var radj) || radj == null || radj.Count == 0) continue;
                var lst = new List<int[]>();
                foreach (var sm in shopMaps)
                {
                    int best = -1;
                    foreach (int i in radj)
                    {
                        int v = sm.dist[i];
                        if (v < INF && v + 1 <= sm.sdist + EPS && (best < 0 || v < best)) best = v;
                    }
                    if (best >= 0) lst.Add(new[] { best + 1, sm.uid });
                }
                lst.Sort((a, c) => a[0] != c[0] ? a[0].CompareTo(c[0]) : a[1].CompareTo(c[1]));
                if (lst.Count > 0)
                {
                    newRoutes[r.uid] = lst;
                    var wts = new double[lst.Count];
                    double tw = 0.0;
                    for (int k = 0; k < lst.Count; k++) { wts[k] = r12.Decay(lst[k][0]); tw += wts[k]; }
                    route_weights[r.uid] = wts;
                    route_norm[r.uid] = Math.Max(1.0, tw);
                }
            }
            routes = newRoutes;
        }

        // R12 shopping tick (M2-C): exponential decay weights over all in-range shops, spill to next nearest.
        double TickShoppingR12(List<ER3Building> resList, List<ER3Building> shopList, bool night, double dt,
            ref double f_stock, ref double f_funds, ref double refund_goods, HashSet<int> stockoutSet,
            Dictionary<string, object> ds, Dictionary<string, double> fl)
        {
            var rem = new double[shopList.Count];
            var shopIndex = new Dictionary<int, int>();
            for (int i = 0; i < shopList.Count; i++)
            {
                var b = shopList[i];
                bool ok = b.accessible && t >= b.down_until && t >= b.restock_at && (!manual || b.shop_phase == 1);
                if (ok)
                {
                    double sps = b.b.sales_ps;
                    if (night) sps *= b.b.night_mult;
                    rem[i] = sps * dt;
                }
                else rem[i] = 0.0;
                shopIndex[b.uid] = i;
            }
            double soldTick = 0.0;
            foreach (var r in resList)
            {
                double baseDem = r.b.demand_ps * dt;
                if (baseDem <= 0.0) continue;
                r12_flow["potential_demand"] += baseDem;
                if (!routes.TryGetValue(r.uid, out var rl) || rl == null || rl.Count == 0)
                {
                    r12_flow["unmet_no_route"] += baseDem;
                    fl["demand_unsold"] += baseDem;
                    DsAdd("unsold", baseDem);
                    continue;
                }
                route_weights.TryGetValue(r.uid, out var wts);
                route_norm.TryGetValue(r.uid, out double norm);
                if (wts == null) { wts = new double[rl.Count]; double tw = 0; for (int k = 0; k < rl.Count; k++) { wts[k] = r12.Decay(rl[k][0]); tw += wts[k]; } norm = Math.Max(1.0, tw); }
                double twSum = 0;
                for (int k = 0; k < wts.Length; k++) twSum += wts[k];
                double reach = baseDem * twSum / norm;
                r12_flow["reachable_demand"] += reach;
                r12_flow["decay_loss"] += baseDem - reach;
                double spill = 0.0;
                string spillReason = "cap";
                for (int k = 0; k < rl.Count; k++)
                {
                    double share = baseDem * wts[k] / norm + spill;
                    spill = 0.0;
                    if (share <= 1e-12) continue;
                    int suid = rl[k][1];
                    if (!shopIndex.TryGetValue(suid, out int idx))
                    {
                        spill = share; spillReason = "cap";
                        continue;
                    }
                    double c = rem[idx];
                    if (manual && shopList[idx].shop_phase != 1) { spill = share; spillReason = "stock"; continue; }
                    if (c <= 1e-12) { spill = share; spillReason = "cap"; continue; }
                    if (manual)
                    {
                        var mshop = shopList[idx];
                        if (mshop.lot_goods <= EPS) { spill = share; spillReason = "stock"; continue; }
                        double mamt = share;
                        if (c < mamt) mamt = c;
                        if (mshop.lot_goods < mamt) mamt = mshop.lot_goods;
                        if (mamt <= 1e-12) { spill = share; spillReason = "stock"; continue; }
                        mshop.lot_goods -= mamt;
                        rem[idx] = c - mamt;
                        double mrev = mamt * mshop.b.price;
                        mshop.pending_income += mrev;
                        fl["goods_sold"] += mamt;
                        DsAdd("sold", mamt);
                        DsMapAdd("sold_by_type", mshop.bid, mamt);
                        soldTick += mamt;
                        r12_flow["fulfilled"] += mamt;
                        double mleft = share - mamt;
                        if (mleft > 1e-12) { spill = mleft; spillReason = c < share ? "cap" : "stock"; }
                        if (mshop.b.refund)
                        {
                            double per = mshop.d.bakery_refund_per > 0 ? mshop.d.bakery_refund_per : 5.0;
                            refund_goods += mamt / per;
                            EventCount("bakery_refund_tick");
                        }
                        continue;
                    }
                    if (f_stock <= EPS) { stockoutSet.Add(suid); spill = share; spillReason = "stock"; continue; }
                    var shop = shopList[idx];
                    double amt = share;
                    if (c < amt) amt = c;
                    if (f_stock < amt) amt = f_stock;
                    if (amt <= 1e-12) { spill = share; spillReason = "stock"; continue; }
                    f_stock -= amt;
                    rem[idx] = c - amt;
                    double rev = amt * shop.b.price;
                    f_funds += rev;
                    shop.income_total += rev;
                    shop.day_income += rev;
                    fl["income_shop"] += rev;
                    fl["goods_sold"] += amt;
                    DsAdd("gross_shop", rev);
                    DsAdd("sold", amt);
                    DsMapAdd("sold_by_type", shop.bid, amt);
                    DsMapAdd("income_by_type", shop.bid, rev);
                    soldTick += amt;
                    r12_flow["fulfilled"] += amt;
                    double leftover = share - amt;
                    if (leftover > 1e-12) { spill = leftover; spillReason = c < share ? "cap" : "stock"; }
                    if (shop.b.refund)
                    {
                        double per = shop.d.bakery_refund_per > 0 ? shop.d.bakery_refund_per : 5.0;
                        refund_goods += amt / per;
                        EventCount("bakery_refund_tick");
                    }
                }
                if (spill > 1e-12)
                {
                    fl["demand_unsold"] += spill;
                    DsAdd("unsold", spill);
                    if (spillReason == "stock") r12_flow["unmet_stock"] += spill;
                    else r12_flow["unmet_capacity"] += spill;
                }
            }
            return soldTick;
        }

        public List<object> ActiveCombosFor(int uid)
        {
            var outp = new List<object>();
            if (!R12) return outp;
            foreach (var inst in combo_instances)
            {
                var uids = (List<int>)inst["uids"];
                if (!uids.Contains(uid)) continue;
                r12.comboById.TryGetValue((string)inst["combo"], out var def);
                var o = new Dictionary<string, object>
                {
                    ["id"] = inst["combo"], ["name"] = inst["name"],
                    ["uids"] = uids, ["metric"] = inst["metric"],
                };
                if (def != null) { o["desc"] = def.desc; o["effect"] = def.effect; }
                if (combo_per_uid.TryGetValue(uid, out var pu))
                {
                    var eff = new Dictionary<string, double>();
                    foreach (var kv in pu) eff[kv.Key] = kv.Value;
                    o["bonus"] = eff;
                }
                outp.Add(o);
            }
            return outp;
        }

        void AddR12Explain(int uid, Dictionary<string, object> res)
        {
            var st = StatusOf(uid);
            res["status_code"] = st["code"]; res["status_text"] = st["label"];
            res["status_detail"] = st["detail"]; res["status_problem"] = st["problem"];
            res["combos"] = ActiveCombosFor(uid);
            res["combo_cap_bonus"] = combo_cap_bonus;
            res["moves_today"] = moves_today;
            res["moves_total"] = moves_total;
            res["free_moves_left"] = FreeMovesLeft;
            res["move_fee_next"] = NextMoveFee(uid);
            if (by_uid.TryGetValue(uid, out var b))
            {
                if (b.d.cat == "commerce")
                    res["income_per_min"] = Math.Round(b.b.sales_ps * b.b.price * 60.0, 3);
                if (routes.TryGetValue(uid, out var rl) && rl != null)
                {
                    var rr = new List<object>();
                    foreach (var it in rl)
                        rr.Add(new Dictionary<string, object> { ["dist"] = it[0], ["uid"] = it[1], ["bid"] = by_uid.TryGetValue(it[1], out var sb) ? sb.bid : "" });
                    res["routes"] = rr;
                }
                if (b.d.cat == "residence" || b.d.cat == "commerce")
                {
                    res["road_connected"] = b.accessible;
                    res["served_by"] = ServedByUids(uid);
                }
            }
        }

        public List<int> ServedByUids(int uid)
        {
            var seen = new List<int>();
            if (!by_uid.TryGetValue(uid, out var r)) return seen;
            if (r.d.cat == "residence")
            {
                if (routes.TryGetValue(uid, out var rl) && rl != null)
                    foreach (var it in rl) seen.Add(it[1]);
            }
            else if (r.d.cat == "commerce")
            {
                foreach (var kv in routes)
                {
                    bool hit = false;
                    foreach (var it in kv.Value) if (it[1] == uid) { hit = true; break; }
                    if (hit) seen.Add(kv.Key);
                }
                seen.Sort();
            }
            return seen;
        }
    }
}
