using System;
using System.Collections.Generic;

namespace EconomyR3
{
    public partial class ER3Engine
    {
        void AddSrc(ER3Building b, string key, ER3Building src, double value = 0)
        {
            b.sources.Add(new ER3EffectSource(key, src.uid, src.bid, value));
        }

        // 建筑占地格间曼哈顿距离（相邻为 1）
        public static int FootprintManhattan(ER3Building a, ER3Building b)
        {
            int dx = Math.Max(0, Math.Max(a.x - (b.x + b.w - 1), b.x - (a.x + a.w - 1)));
            int dy = Math.Max(0, Math.Max(a.y - (b.y + b.h - 1), b.y - (a.y + a.h - 1)));
            return dx + dy;
        }

        public double DecorBonusFor(ER3Building b, List<ER3Building> srcs = null)
        {
            if (b == null) return 0.0;
            var list = new List<ER3Building>();
            foreach (var s in buildings)
                if (s.state == 1 && s.uid != b.uid && s.bid != null && s.bid.StartsWith("r61_", StringComparison.Ordinal)) list.Add(s);
            list.Sort((x, y) => x.uid.CompareTo(y.uid));
            return DecorPctFrom(b, list, srcs);
        }

        double DecorPctFrom(ER3Building b, List<ER3Building> decor, List<ER3Building> srcs)
        {
            var p = Prog;
            double per = p != null ? p.decor_per : 0.01;
            double cap = p != null ? p.decor_cap : 0.03;
            int dmin = p != null ? p.decor_dist_min : 1;
            int dmax = p != null ? p.decor_dist_max : 2;
            int maxN = per > 0 ? (int)Math.Round(cap / per) : 0;
            int n = 0;
            foreach (var s in decor)
            {
                if (s.uid == b.uid) continue;
                int dist = FootprintManhattan(b, s);
                if (dist < dmin || dist > dmax) continue;
                if (srcs != null) srcs.Add(s);
                n++;
                if (n >= maxN) break;
            }
            double pct = n * per;
            return pct > cap ? cap : pct;
        }

        // Returns scenery points and (optionally) contributing sources.
        double SceneryPoints(ER3Building b, List<(ER3Building s, double val, double rad)> sources, double[] curve, List<ER3EffectSource> contrib = null, string key = null)
        {
            var groups = new Dictionary<string, List<(double d, int uid, double val, ER3Building s)>>();
            foreach (var item in sources)
            {
                var s = item.s;
                if (s.uid == b.uid) continue;
                double d = RectDist(b.x, b.y, b.w, b.h, s.x, s.y, s.w, s.h);
                if (d <= item.rad + EPS)
                {
                    if (!groups.TryGetValue(s.bid, out var g)) { g = new List<(double, int, double, ER3Building)>(); groups[s.bid] = g; }
                    g.Add((d, s.uid, item.val, s));
                }
            }
            double pts = 0.0;
            foreach (var kv in groups)
            {
                var items = kv.Value;
                items.Sort((a, c) =>
                {
                    int cmp = a.d.CompareTo(c.d);
                    if (cmp != 0) return cmp;
                    cmp = a.uid.CompareTo(c.uid);
                    if (cmp != 0) return cmp;
                    return a.val.CompareTo(c.val);
                });
                int take = Math.Min(items.Count, curve.Length);
                for (int k = 0; k < take; k++)
                {
                    pts += items[k].val * curve[k];
                    if (contrib != null) contrib.Add(new ER3EffectSource(key, items[k].s.uid, items[k].s.bid, items[k].val * curve[k]));
                }
            }
            return pts;
        }

        Dictionary<string, ER3Building> DistinctSceneryTypes(ER3Building b, double rng, List<(ER3Building s, double val, double rad)> sources)
        {
            var types = new Dictionary<string, ER3Building>();
            foreach (var item in sources)
            {
                var s = item.s;
                if (s.uid != b.uid && RectDist(b.x, b.y, b.w, b.h, s.x, s.y, s.w, s.h) <= rng + EPS && !types.ContainsKey(s.bid))
                    types[s.bid] = s;
            }
            return types;
        }

        void ComputeBuffs()
        {
            var active = new List<ER3Building>();
            foreach (var b in buildings) if (b.state == 1) active.Add(b);
            var res = new List<ER3Building>();
            var com = new List<ER3Building>();
            var prod = new List<ER3Building>();
            var pub = new List<ER3Building>();
            var scn_b = new List<ER3Building>();
            foreach (var b in active)
            {
                switch (b.d.cat)
                {
                    case "residence": res.Add(b); break;
                    case "commerce": com.Add(b); break;
                    case "production": prod.Add(b); break;
                    case "public": pub.Add(b); break;
                    case "scenery": scn_b.Add(b); break;
                }
            }
            active_res = res; active_shop = com; active_prod = prod; active_public = pub; active_scenery = scn_b;
            double near = rules.near_range;
            int crange = rules.coast_range;
            double rad_mult = rules.scenery_radius_mult;
            var curve = rules.scenery_curve;
            double diversity_bonus = rules.scenery_diversity_bonus;
            double diversity_cap = rules.scenery_diversity_cap;
            double diversity_range = rules.scenery_diversity_range;
            bool pottery_acc = rules.pottery_requires_accessible;

            coast = new Dictionary<int, bool>();
            foreach (var b in active) coast[b.uid] = map.CoastDist(b.x, b.y, b.w, b.h) <= crange;

            var scn_sources = new List<(ER3Building s, double val, double rad)>();
            ER3Building heartSrc = null;
            double heart_bonus = 0.0;
            foreach (var b in active)
            {
                if ((b.d.cat == "scenery" && b.bid != "fountain" && b.bid != "heart_of_sea")
                    || b.bid == "fountain" || b.bid == "heart_of_sea")
                {
                    // R61 decorations keep zero scenery values and must not alter base diversity/courtyard rules.
                    if (b.bid == "fountain" || b.bid == "heart_of_sea" || b.d.scenery_value > 0 || b.d.radius > 0)
                        scn_sources.Add((b, b.d.scenery_value, b.d.radius * rad_mult));
                }
                else if (b.bid == "orchard")
                {
                    double sv = b.d.scenery_value > 0 ? b.d.scenery_value : 2.0;
                    double sr = b.d.scenery_radius > 0 ? b.d.scenery_radius : near;
                    scn_sources.Add((b, sv, sr * rad_mult));
                }
                if (b.bid == "heart_of_sea")
                {
                    double hb = b.d.island_income_bonus > 0 ? b.d.island_income_bonus : 0.10;
                    if (hb > heart_bonus) { heart_bonus = hb; heartSrc = b; }
                }
            }
            var wells = pub.FindAll(x => x.bid == "well");
            var clinics = pub.FindAll(x => x.bid == "clinic");
            var markets = pub.FindAll(x => x.bid == "market");
            var clocks = pub.FindAll(x => x.bid == "clock_tower");
            var lookouts = pub.FindAll(x => x.bid == "lookout");
            var farms = prod.FindAll(x => x.bid == "farm");
            var fisheries = prod.FindAll(x => x.bid == "fishery");
            var flower_shops = com.FindAll(x => x.bid == "flower_shop" && x.accessible);
            var flowerbeds = active.FindAll(x => x.bid == "flowerbed");
            var trees = active.FindAll(x => x.bid == "big_tree");
            var benches = active.FindAll(x => x.bid == "bench");
            var lamps = active.FindAll(x => x.bid == "lamp");
            var row_houses = res.FindAll(x => x.bid == "row_house" && x.accessible);
            var decor_r61 = new List<ER3Building>();
            foreach (var b in active)
                if (b.bid != null && b.bid.StartsWith("r61_", StringComparison.Ordinal)) decor_r61.Add(b);
            decor_r61.Sort((x, y) => x.uid.CompareTo(y.uid));

            foreach (var b in buildings)
            {
                if (b.state != 1)
                {
                    b.b = new ER3Buffs();
                    b.effects.Clear();
                    b.sources.Clear();
                }
            }
            cap = InventoryCap();
            cap_sources = new List<KeyValuePair<int, int>>();
            foreach (var b in buildings)
            {
                if (b.bid == "fountain" && b.state == 1) cap_sources.Add(new KeyValuePair<int, int>(b.uid, 0));
                if (b.bid == "market" && b.state == 1) cap_sources.Add(new KeyValuePair<int, int>(b.uid, 1));
            }

            // ---------- residence ----------
            foreach (var b in res)
            {
                var d = b.d;
                bool cst = coast[b.uid];
                bool acc = b.accessible;
                b.effects.Clear();
                var contrib = new List<ER3EffectSource>();
                double sp = SceneryPoints(b, scn_sources, curve, contrib);
                var eff = b.effects;
                b.sources.Clear();
                b.sources.AddRange(contrib);
                if (!acc)
                {
                    b.b = new ER3Buffs
                    {
                        pop = 0, income_ps = 0, life_ps = 0, demand_ps = 0, goods_ps = 0,
                        coast = cst, scenery = sp, mult = 1.0, breakdown = new Dictionary<string, double>(),
                    };
                    continue;
                }
                double pop = d.pop;
                var bd_pop = new Dictionary<string, double> { ["base"] = d.pop, ["coast_pop"] = 0, ["row_pct"] = 0.0, ["apt_pop"] = 0 };
                if (d.coast_pop > 0 && cst)
                {
                    pop += d.coast_pop;
                    bd_pop["coast_pop"] = d.coast_pop;
                    eff.Add("stilt_coast_pop");
                }
                if (d.row_adj_bonus > 0)
                {
                    int n = 0;
                    foreach (var o in row_houses)
                    {
                        if (o == b) continue;
                        if (SharedEdge(b.x, b.y, b.w, b.h, o.x, o.y, o.w, o.h)) { n++; AddSrc(b, "row_adj", o); }
                    }
                    if (n > 0)
                    {
                        double pct = Math.Min(d.row_adj_cap, d.row_adj_bonus * n);
                        pop *= 1.0 + pct;
                        bd_pop["row_pct"] = pct;
                        eff.Add("row_adj");
                    }
                }
                if (d.apt_bonus_pop > 0)
                {
                    double r = d.apt_range;
                    ER3Building hc = null, hm = null;
                    foreach (var c in clinics) if (RectDist(b.x, b.y, b.w, b.h, c.x, c.y, c.w, c.h) <= r + EPS) { hc = c; break; }
                    foreach (var m in markets) if (RectDist(b.x, b.y, b.w, b.h, m.x, m.y, m.w, m.h) <= r + EPS) { hm = m; break; }
                    if (hc != null && hm != null)
                    {
                        pop += d.apt_bonus_pop;
                        bd_pop["apt_pop"] = d.apt_bonus_pop;
                        eff.Add("apt_pop");
                        AddSrc(b, "apt_pop", hc);
                        AddSrc(b, "apt_pop", hm);
                    }
                }
                pop = Math.Floor(pop + 1e-9);
                double mult = 1.0;
                var bd = new Dictionary<string, double>
                {
                    ["base_income_per_min"] = d.income, ["coast_pct"] = 0.0, ["villa_scenery_pct"] = 0.0,
                    ["courtyard_pct"] = 0.0, ["flower_pct"] = 0.0, ["tree_pct"] = 0.0,
                    ["heart_pct"] = 0.0, ["clock_pct"] = 0.0, ["diversity_pct"] = 0.0,
                };
                if (d.coast_income > 0 && cst)
                {
                    mult += d.coast_income;
                    bd["coast_pct"] = d.coast_income;
                    eff.Add("coast_income");
                }
                if (d.villa_scenery_bonus > 0 && sp > 0)
                {
                    double pct = Math.Min(d.villa_scenery_cap, d.villa_scenery_bonus * sp);
                    mult += pct;
                    bd["villa_scenery_pct"] = pct;
                    eff.Add("villa_scenery");
                }
                if (d.scenery_type_bonus > 0)
                {
                    var types = DistinctSceneryTypes(b, d.scenery_type_range, scn_sources);
                    if (types.Count > 0)
                    {
                        double pct = Math.Min(d.scenery_type_cap, d.scenery_type_bonus * types.Count);
                        mult += pct;
                        bd["courtyard_pct"] = pct;
                        eff.Add("courtyard_types");
                        foreach (var kv in types) AddSrc(b, "courtyard_types", kv.Value);
                    }
                }
                if (diversity_bonus > 0)
                {
                    var types = DistinctSceneryTypes(b, diversity_range, scn_sources);
                    if (types.Count > 0)
                    {
                        double pct = Math.Min(diversity_cap, diversity_bonus * types.Count);
                        mult += pct;
                        bd["diversity_pct"] = pct;
                        eff.Add("scenery_diversity");
                        foreach (var kv in types) AddSrc(b, "scenery_diversity", kv.Value);
                    }
                }
                foreach (var fs in flower_shops)
                {
                    if (RectDist(b.x, b.y, b.w, b.h, fs.x, fs.y, fs.w, fs.h) <= fs.d.flower_range + EPS)
                    {
                        mult += fs.d.flower_income_bonus;
                        bd["flower_pct"] = fs.d.flower_income_bonus;
                        eff.Add("flower_shop_bonus");
                        AddSrc(b, "flower_shop_bonus", fs, fs.d.flower_income_bonus);
                        break;
                    }
                }
                double tree_pct = 0.0;
                ER3Building treeSrc = null;
                foreach (var tr in trees)
                {
                    if (IsAdj(b, tr))
                    {
                        double v = tr.d.adj_res_income > 0 ? tr.d.adj_res_income : 0.03;
                        if (treeSrc == null || v > tree_pct) { tree_pct = v; treeSrc = tr; }
                    }
                }
                if (tree_pct > 0)
                {
                    mult += tree_pct;
                    bd["tree_pct"] = tree_pct;
                    eff.Add("tree_adj");
                    AddSrc(b, "tree_adj", treeSrc, tree_pct);
                }
                if (heart_bonus > 0)
                {
                    mult += heart_bonus;
                    bd["heart_pct"] = heart_bonus;
                    eff.Add("heart_income");
                    if (heartSrc != null) AddSrc(b, "heart_income", heartSrc, heart_bonus);
                }
                foreach (var ck in clocks)
                {
                    if (RectDist(b.x, b.y, b.w, b.h, ck.x, ck.y, ck.w, ck.h) <= ck.d.radius + EPS)
                    {
                        mult += ck.d.clock_bonus;
                        bd["clock_pct"] = ck.d.clock_bonus;
                        eff.Add("clock_tower_res");
                        AddSrc(b, "clock_tower_res", ck, ck.d.clock_bonus);
                        break;
                    }
                }
                var decorSrcs = new List<ER3Building>();
                double decor_pct = DecorPctFrom(b, decor_r61, decorSrcs);
                if (decor_pct > 0)
                {
                    mult += decor_pct;
                    bd["decor_pct"] = decor_pct;
                    eff.Add("decor_bonus");
                    foreach (var ds in decorSrcs) AddSrc(b, "decor_bonus", ds, decor_pct);
                }
                double income_ps = d.income / 60.0 * mult;
                double life_ps;
                if (d.no_life)
                {
                    life_ps = 0.0;
                    eff.Add("garden_no_life");
                }
                else
                {
                    double life_red = 0.0;
                    foreach (var cl in clinics)
                    {
                        if (RectDist(b.x, b.y, b.w, b.h, cl.x, cl.y, cl.w, cl.h) <= cl.d.radius + EPS)
                        {
                            life_red = cl.d.clinic_life_discount;
                            eff.Add("clinic_life");
                            AddSrc(b, "clinic_life", cl, life_red);
                            break;
                        }
                    }
                    life_ps = pop / 60.0 * rules.life_per_min * (1.0 - life_red);
                }
                double dem_mult = 1.0;
                foreach (var m in markets)
                {
                    if (RectDist(b.x, b.y, b.w, b.h, m.x, m.y, m.w, m.h) <= m.d.radius + EPS)
                    {
                        dem_mult += m.d.market_demand_bonus;
                        eff.Add("market_demand");
                        AddSrc(b, "market_demand", m, m.d.market_demand_bonus);
                        break;
                    }
                }
                foreach (var bn in benches)
                {
                    if (RectDist(b.x, b.y, b.w, b.h, bn.x, bn.y, bn.w, bn.h) <= bn.d.radius + EPS)
                    {
                        dem_mult += bn.d.bench_demand_bonus;
                        eff.Add("bench_demand");
                        AddSrc(b, "bench_demand", bn, bn.d.bench_demand_bonus);
                        break;
                    }
                }
                double demand_ps = pop / 60.0 * rules.shop_per_min * dem_mult;
                double goods_ps = 0.0;
                if (d.coast_goods > 0 && cst)
                {
                    goods_ps = d.coast_goods / 60.0;
                    eff.Add("harbor_goods");
                }
                b.b = new ER3Buffs
                {
                    pop = pop, income_ps = income_ps, life_ps = life_ps, demand_ps = demand_ps,
                    goods_ps = goods_ps, coast = cst, scenery = sp, mult = mult,
                    breakdown = bd, breakdown_pop = bd_pop,
                };
            }

            // ---------- commerce ----------
            foreach (var b in com)
            {
                var d = b.d;
                bool cst = coast[b.uid];
                b.effects.Clear();
                var contrib = new List<ER3EffectSource>();
                double sp = SceneryPoints(b, scn_sources, curve, contrib);
                var eff = b.effects;
                b.sources.Clear();
                b.sources.AddRange(contrib);
                double pm = 1.0;
                var bd = new Dictionary<string, double>
                {
                    ["base_price"] = d.price, ["fish_pct"] = 0.0, ["cafe_scenery_pct"] = 0.0,
                    ["pottery_pct"] = 0.0, ["flowerbed_pct"] = 0.0, ["restaurant_coast_pct"] = 0.0,
                    ["heart_pct"] = 0.0, ["diversity_pct"] = 0.0, ["base_sales_per_min"] = d.sales,
                    ["restaurant_scenery_sales_pct"] = 0.0, ["night_pct"] = 0.0, ["lookout_dist_bonus"] = 0.0,
                };
                if (b.bid == "fish_shop")
                {
                    foreach (var o in fisheries)
                    {
                        if (RectDist(b.x, b.y, b.w, b.h, o.x, o.y, o.w, o.h) <= d.fish_range + EPS)
                        {
                            pm += d.fish_price_bonus;
                            bd["fish_pct"] = d.fish_price_bonus;
                            eff.Add("fish_shop_bonus");
                            AddSrc(b, "fish_shop_bonus", o, d.fish_price_bonus);
                            break;
                        }
                    }
                }
                if (b.bid == "cafe" && sp > 0)
                {
                    double pct = Math.Min(d.cafe_scenery_cap, d.cafe_scenery_bonus * sp);
                    pm += pct;
                    bd["cafe_scenery_pct"] = pct;
                    eff.Add("cafe_scenery");
                }
                if (b.bid == "pottery_shop")
                {
                    var types = new Dictionary<string, ER3Building>();
                    foreach (var o in com)
                    {
                        if (o.uid == b.uid) continue;
                        if (pottery_acc && !o.accessible) continue;
                        if (RectDist(b.x, b.y, b.w, b.h, o.x, o.y, o.w, o.h) <= d.pottery_range + EPS && !types.ContainsKey(o.bid))
                            types[o.bid] = o;
                    }
                    if (types.Count > 0)
                    {
                        double pct = Math.Min(d.pottery_cap, d.pottery_bonus * types.Count);
                        pm += pct;
                        bd["pottery_pct"] = pct;
                        eff.Add("pottery_bonus");
                        foreach (var kv in types) AddSrc(b, "pottery_bonus", kv.Value);
                    }
                }
                double fb_pct = 0.0;
                ER3Building fbSrc = null;
                foreach (var fb in flowerbeds)
                {
                    if (IsAdj(b, fb))
                    {
                        double v = fb.d.adj_shop_price > 0 ? fb.d.adj_shop_price : 0.05;
                        if (fbSrc == null || v > fb_pct) { fb_pct = v; fbSrc = fb; }
                    }
                }
                if ((b.bid == "cafe" || b.bid == "flower_shop") && fb_pct > 0)
                {
                    pm += fb_pct;
                    bd["flowerbed_pct"] = fb_pct;
                    eff.Add("flowerbed_shop_bonus");
                    AddSrc(b, "flowerbed_shop_bonus", fbSrc, fb_pct);
                }
                if (b.bid == "coastal_restaurant" && cst)
                {
                    pm += d.rest_coast_price;
                    bd["restaurant_coast_pct"] = d.rest_coast_price;
                    eff.Add("restaurant_coast_bonus");
                }
                if (heart_bonus > 0)
                {
                    pm += heart_bonus;
                    bd["heart_pct"] = heart_bonus;
                    eff.Add("heart_income");
                    if (heartSrc != null) AddSrc(b, "heart_income", heartSrc, heart_bonus);
                }
                if (diversity_bonus > 0 && (d.villa_scenery_bonus > 0 || d.cafe_scenery_bonus > 0))
                {
                    var types = DistinctSceneryTypes(b, diversity_range, scn_sources);
                    if (types.Count > 0)
                    {
                        double pct = Math.Min(diversity_cap, diversity_bonus * types.Count);
                        pm += pct;
                        bd["diversity_pct"] = pct;
                        eff.Add("scenery_diversity");
                        foreach (var kv in types) AddSrc(b, "scenery_diversity", kv.Value);
                    }
                }
                var decorSrcs = new List<ER3Building>();
                double decor_pct = DecorPctFrom(b, decor_r61, decorSrcs);
                if (decor_pct > 0)
                {
                    pm += decor_pct;
                    bd["decor_pct"] = decor_pct;
                    eff.Add("decor_bonus");
                    foreach (var ds in decorSrcs) AddSrc(b, "decor_bonus", ds, decor_pct);
                }
                double price = d.price * pm;
                double sales_mult = 1.0;
                if (b.bid == "coastal_restaurant" && sp >= d.rest_scenery_min - EPS)
                {
                    sales_mult = 1.0 + d.rest_sales_bonus;
                    bd["restaurant_scenery_sales_pct"] = d.rest_sales_bonus;
                    eff.Add("restaurant_scenery_sales");
                }
                double sales_ps = d.sales / 60.0 * sales_mult;
                double night_mult = 1.0;
                foreach (var lp in lamps)
                {
                    if (RectDist(b.x, b.y, b.w, b.h, lp.x, lp.y, lp.w, lp.h) <= lp.d.radius + EPS)
                    {
                        night_mult = 1.0 + lp.d.lamp_night_sales;
                        bd["night_pct"] = lp.d.lamp_night_sales;
                        eff.Add("lamp_night_aura");
                        AddSrc(b, "lamp_night_aura", lp, lp.d.lamp_night_sales);
                        break;
                    }
                }
                double dist_eff = d.dist;
                foreach (var lk in lookouts)
                {
                    if (RectDist(b.x, b.y, b.w, b.h, lk.x, lk.y, lk.w, lk.h) <= lk.d.radius + EPS)
                    {
                        dist_eff += lk.d.lookout_dist_bonus;
                        bd["lookout_dist_bonus"] = lk.d.lookout_dist_bonus;
                        eff.Add("lookout_dist");
                        AddSrc(b, "lookout_dist", lk, lk.d.lookout_dist_bonus);
                        break;
                    }
                }
                bool refund = false;
                if (b.bid == "bakery")
                {
                    foreach (var f in farms)
                    {
                        if (RectDist(b.x, b.y, b.w, b.h, f.x, f.y, f.w, f.h) <= d.bakery_range + EPS)
                        {
                            refund = true;
                            AddSrc(b, "bakery_refund", f);
                            break;
                        }
                    }
                    if (refund) eff.Add("bakery_refund");
                }
                b.b = new ER3Buffs
                {
                    price = price, sales_ps = sales_ps, dist = dist_eff, night_mult = night_mult,
                    refund = refund, coast = cst, scenery = sp, accessible = b.accessible, breakdown = bd,
                };
            }

            // ---------- production ----------
            foreach (var b in prod)
            {
                var d = b.d;
                var eff = b.effects;
                b.effects.Clear();
                b.sources.Clear();
                double clock_rate = 1.0;
                foreach (var ck in clocks)
                {
                    if (RectDist(b.x, b.y, b.w, b.h, ck.x, ck.y, ck.w, ck.h) <= ck.d.radius + EPS)
                    {
                        clock_rate += ck.d.clock_bonus;
                        eff.Add("clock_tower_prod");
                        AddSrc(b, "clock_tower_prod", ck, ck.d.clock_bonus);
                        break;
                    }
                }
                bool well_ok = false;
                if (b.bid == "farm" || b.bid == "orchard")
                {
                    foreach (var wl in wells)
                    {
                        if (RectDist(b.x, b.y, b.w, b.h, wl.x, wl.y, wl.w, wl.h) <= wl.d.radius + EPS)
                        {
                            well_ok = true;
                            eff.Add("well_bonus");
                            AddSrc(b, "well_bonus", wl, wl.d.well_bonus);
                            break;
                        }
                    }
                }
                if (b.bid == "farm")
                {
                    var crop = config.cropById[b.crop];
                    double yld = crop.yield * (well_ok ? 1.25 : 1.0);
                    double cyc = crop.cycle / clock_rate;
                    b.b = new ER3Buffs { yield = yld, cycle = cyc, first = cyc, crop = b.crop };
                }
                else if (b.bid == "orchard")
                {
                    double yld = d.out_ * (well_ok ? 1.25 : 1.0);
                    b.b = new ER3Buffs { yield = yld, cycle = d.cycle / clock_rate, first = d.first_cycle / clock_rate };
                }
                else if (b.bid == "fishery")
                {
                    b.b = new ER3Buffs { yield = d.out_, cycle = d.cycle / clock_rate, first = d.cycle / clock_rate };
                }
                else if (b.bid == "ranch")
                {
                    double rr = d.ranch_range;
                    bool ranch_adj = rules.ranch_require_road ? RoadAdjLive(b) : true;
                    int n = 0;
                    foreach (var f in farms)
                    {
                        if (RectDist(b.x, b.y, b.w, b.h, f.x, f.y, f.w, f.h) <= rr + EPS)
                        {
                            if (rules.ranch_require_road && !RoadAdjLive(f)) continue;
                            n++;
                            AddSrc(b, "ranch_farms", f);
                        }
                    }
                    double bonus = ranch_adj ? Math.Min(d.ranch_cap, d.ranch_bonus * n) : 0.0;
                    b.b = new ER3Buffs { yield = d.out_ * (1.0 + bonus), cycle = d.cycle / clock_rate, first = d.cycle / clock_rate, farm_n = n };
                    if (bonus > 0) eff.Add("ranch_bonus");
                }
                if (b.next_yield == null) b.next_yield = b.finish_at + b.b.first;
            }

            // ---------- public / scenery source markers ----------
            foreach (var b in pub)
            {
                var eff = b.effects;
                eff.Clear();
                b.sources.Clear();
                if (b.bid == "fountain") eff.Add("fountain_active");
                else if (b.bid == "heart_of_sea") eff.Add("heart_active");
                else if (b.bid == "well")
                {
                    foreach (var f in farms)
                        if (RectDist(b.x, b.y, b.w, b.h, f.x, f.y, f.w, f.h) <= b.d.radius + EPS) { eff.Add("well_source"); break; }
                    if (!eff.Contains("well_source"))
                        foreach (var o in prod)
                            if (o.bid == "orchard" && RectDist(b.x, b.y, b.w, b.h, o.x, o.y, o.w, o.h) <= b.d.radius + EPS) { eff.Add("well_source"); break; }
                }
                else if (b.bid == "clinic")
                {
                    foreach (var r in res)
                    {
                        if (!r.d.no_life && RectDist(b.x, b.y, b.w, b.h, r.x, r.y, r.w, r.h) <= b.d.radius + EPS) { eff.Add("clinic_source"); break; }
                    }
                }
                else if (b.bid == "market")
                {
                    eff.Add("market_cap_active");
                    foreach (var r in res)
                        if (RectDist(b.x, b.y, b.w, b.h, r.x, r.y, r.w, r.h) <= b.d.radius + EPS) { eff.Add("market_source"); break; }
                }
                else if (b.bid == "clock_tower")
                {
                    foreach (var r in res)
                        if (RectDist(b.x, b.y, b.w, b.h, r.x, r.y, r.w, r.h) <= b.d.radius + EPS) { eff.Add("clock_source"); break; }
                    if (!eff.Contains("clock_source"))
                        foreach (var p in prod)
                            if (RectDist(b.x, b.y, b.w, b.h, p.x, p.y, p.w, p.h) <= b.d.radius + EPS) { eff.Add("clock_source"); break; }
                }
                else if (b.bid == "lookout")
                {
                    foreach (var s in com)
                        if (RectDist(b.x, b.y, b.w, b.h, s.x, s.y, s.w, s.h) <= b.d.radius + EPS) { eff.Add("lookout_source"); break; }
                }
            }
            foreach (var b in scn_b)
            {
                b.effects.Clear();
                b.sources.Clear();
                if (b.bid == "fountain") b.effects.Add("fountain_active");
                else if (b.bid == "heart_of_sea") b.effects.Add("heart_active");
            }
        }

        // ---------- evacuation / defense / softlock ----------
        public double EvacuationCoverage()
        {
            int total = 0, conn = 0;
            foreach (var b in buildings)
            {
                if (b.state == 1 && b.d.cat == "residence")
                {
                    total++;
                    if (b.accessible) conn++;
                }
            }
            evac_counts = (conn, total);
            return total > 0 ? Math.Round((double)conn / total, 4) : 0.0;
        }

        List<ER3Building> DefenseTowers()
        {
            var towers = new List<ER3Building>();
            foreach (var b in buildings)
            {
                if (b.state != 1 || b.d.cat == "road" || b.d.no_tower) continue;
                if (b.bid == "fountain") towers.Add(b);
                else if (ng)
                {
                    if (b.is_true) towers.Add(b);
                    else if (b.d.cat != "residence" && b.d.cat != "commerce") towers.Add(b);
                }
            }
            return towers;
        }

        public Dictionary<string, object> DefenseSummary()
        {
            int land = 0;
            var land_cells = new List<int>();
            for (int i = 0; i < cells.Length; i++)
                if (cells[i] == ER3Map.LAND) { land++; land_cells.Add(i); }
            var towers = DefenseTowers();
            var cov_mask = new bool[w * h];
            int W = w;
            foreach (var b in towers)
            {
                double rng = b.d.defense_range;
                if (rng <= 0) continue;
                int x0 = Math.Max(0, (int)(b.x - rng - 1));
                int x1 = Math.Min(w - 1, (int)(b.x + b.w + rng + 1));
                int y0 = Math.Max(0, (int)(b.y - rng - 1));
                int y1 = Math.Min(h - 1, (int)(b.y + b.h + rng + 1));
                for (int yy = y0; yy <= y1; yy++)
                {
                    int bas = yy * W;
                    for (int xx = x0; xx <= x1; xx++)
                    {
                        if (cov_mask[bas + xx]) continue;
                        if (RectDist(xx, yy, 1, 1, b.x, b.y, b.w, b.h) <= rng + EPS) cov_mask[bas + xx] = true;
                    }
                }
            }
            int covered = 0;
            foreach (int i in land_cells) if (cov_mask[i]) covered++;
            var facilities = new Dictionary<string, int>();
            foreach (var b in buildings)
            {
                if (b.state == 1 && b.d.cat != "road" && !b.d.no_tower)
                {
                    facilities.TryGetValue(b.bid, out int c);
                    facilities[b.bid] = c + 1;
                }
            }
            int true_count = 0, normal_rs = 0;
            foreach (var b in buildings)
            {
                if (b.state != 1) continue;
                if (b.is_true) true_count++;
                else if (b.d.cat == "residence" || b.d.cat == "commerce") normal_rs++;
            }
            double evac = EvacuationCoverage();
            return new Dictionary<string, object>
            {
                ["true_building_count"] = true_count,
                ["normal_res_shop_count"] = normal_rs,
                ["defense_tower_count"] = towers.Count,
                ["defense_cover_pct"] = land > 0 ? Math.Round((double)covered / land, 4) : 0.0,
                ["facilities"] = facilities,
                ["evac_coverage"] = evac,
                ["evac_residences_connected"] = evac_counts.conn,
                ["evac_residences_total"] = evac_counts.total,
                ["fountain_water_dps"] = rules.fountain_water_dmg * rules.fountain_water_rate,
                ["note"] = "仅统计射程覆盖与设施清单，不预测胜率或结局",
            };
        }

        public bool[] DefenseMask()
        {
            int W = w, H = h;
            var mask = new bool[W * H];
            foreach (var b in DefenseTowers())
            {
                double rng = b.d.defense_range;
                if (rng <= 0) continue;
                int x0 = Math.Max(0, (int)(b.x - rng - 1));
                int x1 = Math.Min(W - 1, (int)(b.x + b.w + rng + 1));
                int y0 = Math.Max(0, (int)(b.y - rng - 1));
                int y1 = Math.Min(H - 1, (int)(b.y + b.h + rng + 1));
                for (int yy = y0; yy <= y1; yy++)
                {
                    int bas = yy * W;
                    for (int xx = x0; xx <= x1; xx++)
                    {
                        if (!mask[bas + xx] && RectDist(xx, yy, 1, 1, b.x, b.y, b.w, b.h) <= rng + EPS) mask[bas + xx] = true;
                    }
                }
            }
            return mask;
        }

        public bool DiagnoseSoftlock()
        {
            var active = new List<ER3Building>();
            foreach (var b in buildings) if (b.state == 1) active.Add(b);
            bool res_ok = false, shop_ok = false, prod_ok = false;
            foreach (var b in active)
            {
                if (b.d.cat == "residence" && b.accessible && b.b.pop > 0) res_ok = true;
                if (b.d.cat == "commerce" && b.accessible) shop_ok = true;
                if (b.d.cat == "production") prod_ok = true;
            }
            bool goods_src = prod_ok || stock > 0.5;
            if (res_ok && shop_ok && goods_src) return false;
            double MinCost(string cat)
            {
                double best = INF;
                foreach (var d in config.buildings)
                {
                    if (d.cat == cat && Unlocked(d.id))
                    {
                        double c = UnitCost(d.id).Value;
                        if (c < best) best = c;
                    }
                }
                return best;
            }
            double c_res = MinCost("residence"), c_shop = MinCost("commerce"), c_prod = MinCost("production");
            bool has_root_road = false;
            foreach (var b in buildings) if (b.is_road && b.accessible) { has_root_road = true; break; }
            double road_cost = has_root_road ? 0.0 : UnitCost("road").Value;
            double need_keep = (res_ok ? 0.0 : c_res) + (shop_ok ? 0.0 : c_shop);
            if (!goods_src) need_keep += c_prod;
            if ((!res_ok || !shop_ok) && !has_root_road) need_keep += road_cost;
            if (funds + EPS >= need_keep) return false;
            double liq = 0.0;
            foreach (var b in buildings)
            {
                if (b.is_gift) continue;
                if (b.is_road) liq += b.paid * rules.road_refund;
                else liq += b.paid * rules.refund;
            }
            double need_full = c_res + c_shop + c_prod + road_cost;
            return funds + liq + EPS < need_full;
        }

        // ---------- summary ----------
        public Dictionary<string, object> FinalizeGame()
        {
            var last = daily.Count > 0 ? daily[daily.Count - 1] : new Dictionary<string, object>();
            var built_types = new List<string>(first_build_day.Keys);
            if (!built_types.Contains("fountain")) built_types.Add("fountain");
            built_types.Sort(StringComparer.Ordinal);
            var built_types_player = new List<string>(first_build_day.Keys);
            built_types_player.Sort(StringComparer.Ordinal);
            var built_nonroad = new List<string>();
            foreach (var kv in first_build_day) if (config.byId[kv.Key].cat != "road") built_nonroad.Add(kv.Key);
            built_nonroad.Sort(StringComparer.Ordinal);
            var unlocked_final = UnlockedTypes();
            bool soft = DiagnoseSoftlock();
            softlock = soft;
            int total_norm = 0, total_true = 0;
            foreach (var kv in bought_normal) total_norm += kv.Value;
            foreach (var kv in bought_true) total_true += kv.Value;
            int softlock_day = 0;
            foreach (var r in daily)
            {
                if (J.Bool(r, "softlock"))
                {
                    softlock_day = J.Int(r, "day");
                    break;
                }
            }
            var avail_by_day = new List<object>();
            var built_by_day = new List<object>();
            foreach (var r in daily)
            {
                avail_by_day.Add(new Dictionary<string, object> { ["day"] = J.Int(r, "day"), ["count"] = J.Int(r, "available_types_count") });
                built_by_day.Add(new Dictionary<string, object> { ["day"] = J.Int(r, "day"), ["count"] = J.Int(r, "built_types_count") });
            }
            int final_true = 0;
            foreach (var b in buildings) if (b.is_true) final_true++;
            bool heart_built = first_build_day.ContainsKey("heart_of_sea");
            int heart_day = heart_built ? first_build_day["heart_of_sea"] : 0;
            var fbd = new Dictionary<string, int>(first_build_day);
            var tfd = new Dictionary<string, int>(true_first_day);
            var bt = new List<string>(true_built_days);
            bt.Sort(StringComparer.Ordinal);
            var sum = new Dictionary<string, object>
            {
                ["final_funds"] = Math.Round(funds, 2),
                ["final_stock"] = Math.Round(stock, 2),
                ["final_pop"] = TotalPop(),
                ["total_income"] = Math.Round(flow["income_res"] + flow["income_shop"], 2),
                ["income_res"] = Math.Round(flow["income_res"], 2),
                ["income_shop"] = Math.Round(flow["income_shop"], 2),
                ["total_spend"] = Math.Round(flow["spend"], 2),
                ["total_spend_true"] = Math.Round(flow["spend_true"], 2),
                ["total_spend_normal"] = Math.Round(flow["spend_normal"], 2),
                ["total_refund"] = Math.Round(flow["refund"], 2),
                ["total_prod"] = Math.Round(flow["goods_in"], 2),
                ["total_sold"] = Math.Round(flow["goods_sold"], 2),
                ["total_waste"] = Math.Round(flow["goods_waste"], 2),
                ["total_life_short"] = Math.Round(flow["life_short"], 2),
                ["total_unsold"] = Math.Round(flow["demand_unsold"], 2),
                ["shortage_events"] = shortage_events,
                ["max_shortage_streak"] = Math.Round(max_shortage_streak, 2),
                ["stockout_events"] = stockout_events,
                ["restock_events"] = restock_events,
                ["waste_events"] = waste_events,
                ["actions"] = actions,
                ["failed_actions"] = failed_actions,
                ["wait_can_buy"] = Math.Round(wait_can_buy, 2),
                ["wait_broke"] = Math.Round(wait_broke, 2),
                ["saving_ticks"] = saving_ticks,
                ["idle_ticks"] = idle_ticks,
                ["observing_ticks"] = observing_ticks,
                ["cooldown_ticks"] = cooldown_ticks,
                ["softlock"] = soft,
                ["softlock_day"] = softlock_day,
                ["built_types"] = built_types,
                ["built_types_player"] = built_types_player,
                ["built_nonroad_types"] = built_nonroad,
                ["built_types_incl_gift"] = new List<string>(built_types),
                ["unlocked_types_final"] = unlocked_final,
                ["unlocked_types_final_count"] = unlocked_final.Count,
                ["available_types_by_day"] = avail_by_day,
                ["built_types_count_by_day"] = built_by_day,
                ["first_build_day"] = fbd,
                ["true_first_day"] = tfd,
                ["built_true_types"] = bt,
                ["bought_normal"] = new Dictionary<string, int>(bought_normal),
                ["bought_true"] = new Dictionary<string, int>(bought_true),
                ["normal_purchases"] = total_norm,
                ["true_purchases"] = total_true,
                ["normal_res_shop_bought"] = normal_res_shop_bought,
                ["true_res_shop_bought"] = true_res_shop_bought,
                ["heart_built"] = heart_built,
                ["heart_build_day"] = heart_day,
                ["final_counts"] = last.ContainsKey("counts") ? CloneDict(last["counts"]) : new Dictionary<string, object>(),
                ["final_buildings"] = buildings.Count,
                ["final_true_buildings"] = final_true,
                ["final_area"] = TotalArea(),
                ["evac_coverage"] = EvacuationCoverage(),
                ["defense"] = DefenseSummary(),
                ["triggers"] = new Dictionary<string, object>
                {
                    ["effect_building_days"] = new Dictionary<string, int>(trigger_effect_days),
                    ["event_counts"] = new Dictionary<string, int>(trigger_events),
                },
            };
            summary_data = sum;
            return sum;
        }

        public Dictionary<string, object> summary_data;

        static Dictionary<string, object> CloneDict(object o)
        {
            var d = new Dictionary<string, object>();
            if (o is Dictionary<string, object> src) foreach (var kv in src) d[kv.Key] = kv.Value;
            else if (o is Dictionary<string, int> si) foreach (var kv in si) d[kv.Key] = kv.Value;
            else if (o is Dictionary<string, double> sd) foreach (var kv in sd) d[kv.Key] = kv.Value;
            return d;
        }

        // ---------- explain ----------
        public Dictionary<string, object> ExplainBuilding(int uid)
        {
            if (!by_uid.TryGetValue(uid, out var b)) return null;
            var d = b.d;
            var res = new Dictionary<string, object>
            {
                ["uid"] = b.uid, ["bid"] = b.bid, ["name"] = d.name, ["cat"] = d.cat,
                ["x"] = b.x, ["y"] = b.y, ["w"] = b.w, ["h"] = b.h, ["state"] = b.state,
                ["is_true"] = b.is_true, ["is_gift"] = b.is_gift, ["paid"] = b.paid,
                ["area"] = b.w * b.h, ["accessible"] = b.accessible,
                ["day_income"] = Math.Round(b.day_income, 3), ["income_total"] = Math.Round(b.income_total, 3),
            };
            if (b.state != 1)
            {
                res["note"] = "施工中";
                res["finish_at"] = b.finish_at;
                return res;
            }
            var bb = b.b;
            List<int> Uids(string key)
            {
                var l = new List<int>();
                foreach (var s in b.sources) if (s.key == key && !l.Contains(s.uid)) l.Add(s.uid);
                return l;
            }
            if (d.cat == "residence")
            {
                var bd = new Dictionary<string, double>(bb.breakdown);
                res["pop"] = (int)bb.pop;
                res["income_per_min"] = Math.Round(bb.income_ps * 60.0, 3);
                res["base_income_per_min"] = d.income;
                res["mult"] = Math.Round(bb.mult, 6);
                res["breakdown"] = bd;
                string[] keys = { "base", "coast", "villa_scenery", "courtyard", "diversity", "flower", "tree", "heart", "clock", "decor" };
                string[] labels = { "基础收入", "靠海加成", "景观加成（别墅）", "庭院景观种类加成", "景观多样性奖励", "花店加成", "相邻大树加成", "海洋之心加成", "钟楼加成", "邻近装饰加成" };
                string[] pcts = { "", "coast_pct", "villa_scenery_pct", "courtyard_pct", "diversity_pct", "flower_pct", "tree_pct", "heart_pct", "clock_pct", "decor_pct" };
                string[] srcKeys = { "", "coast_income", "villa_scenery", "courtyard_types", "scenery_diversity", "flower_shop_bonus", "tree_adj", "heart_income", "clock_tower_res", "decor_bonus" };
                res["decor_note"] = "邻近装饰（1–2 格）每件 +1%，最多 +3%";
                var terms = new List<object>();
                for (int i = 0; i < keys.Length; i++)
                {
                    var term = new Dictionary<string, object> { ["key"] = keys[i], ["label"] = labels[i] };
                    if (i == 0) term["per_min"] = d.income;
                    else
                    {
                        double pct = bd.TryGetValue(pcts[i], out double pv) ? pv : 0.0;
                        term["pct"] = pct;
                        term["per_min"] = d.income * pct;
                        term["source_uids"] = Uids(srcKeys[i]);
                    }
                    terms.Add(term);
                }
                res["breakdown"] = bd;
                res["terms"] = terms;
                res["pop_breakdown"] = new Dictionary<string, double>(bb.breakdown_pop);
                res["life_per_min"] = Math.Round(bb.life_ps * 60.0, 4);
                res["demand_per_min"] = Math.Round(bb.demand_ps * 60.0, 4);
                res["coast"] = bb.coast;
                res["scenery"] = Math.Round(bb.scenery, 3);
                res["shortage_active"] = b.shortage_active;
            }
            else if (d.cat == "commerce")
            {
                var bd = new Dictionary<string, double>(bb.breakdown);
                res["price"] = Math.Round(bb.price, 4);
                res["base_price"] = d.price;
                res["sales_per_min"] = Math.Round(bb.sales_ps * 60.0, 3);
                res["dist"] = bb.dist;
                res["night_mult"] = bb.night_mult;
                res["coast"] = bb.coast;
                res["scenery"] = Math.Round(bb.scenery, 3);
                res["accessible"] = bb.accessible;
                res["refund"] = bb.refund;
                res["breakdown"] = bd;
                string[] keys = { "base_price", "fish", "cafe_scenery", "pottery", "flowerbed", "restaurant_coast", "heart", "diversity", "decor" };
                string[] labels = { "基础售价", "渔场加成", "景观加成（咖啡）", "邻近商铺加成", "相邻花坛加成", "靠海加价", "海洋之心加成", "景观多样性奖励", "邻近装饰加成" };
                string[] pcts = { "", "fish_pct", "cafe_scenery_pct", "pottery_pct", "flowerbed_pct", "restaurant_coast_pct", "heart_pct", "diversity_pct", "decor_pct" };
                string[] srcKeys = { "", "fish_shop_bonus", "cafe_scenery", "pottery_bonus", "flowerbed_shop_bonus", "restaurant_coast_bonus", "heart_income", "scenery_diversity", "decor_bonus" };
                res["decor_note"] = "邻近装饰（1–2 格）每件 +1%，最多 +3%";
                var terms = new List<object>();
                for (int i = 0; i < keys.Length; i++)
                {
                    var term = new Dictionary<string, object> { ["key"] = keys[i], ["label"] = labels[i] };
                    if (i == 0) term["price"] = d.price;
                    else
                    {
                        term["pct"] = bd.TryGetValue(pcts[i], out double pv) ? pv : 0.0;
                        term["source_uids"] = Uids(srcKeys[i]);
                    }
                    terms.Add(term);
                }
                res["terms"] = terms;
                var st = new List<object>();
                st.Add(new Dictionary<string, object> { ["key"] = "base_sales", ["label"] = "基础销量", ["per_min"] = d.sales });
                st.Add(new Dictionary<string, object>
                {
                    ["key"] = "restaurant_scenery", ["label"] = "景观销量加成",
                    ["pct"] = bd.TryGetValue("restaurant_scenery_sales_pct", out double rs) ? rs : 0,
                    ["source_uids"] = Uids("restaurant_scenery_sales"),
                });
                st.Add(new Dictionary<string, object>
                {
                    ["key"] = "lamp_night", ["label"] = "夜间销量加成（路灯）",
                    ["pct"] = bd.TryGetValue("night_pct", out double np) ? np : 0,
                    ["source_uids"] = Uids("lamp_night_aura"),
                });
                st.Add(new Dictionary<string, object>
                {
                    ["key"] = "lookout", ["label"] = "瞭望塔服务距离加成",
                    ["bonus"] = bd.TryGetValue("lookout_dist_bonus", out double ld) ? ld : 0,
                    ["source_uids"] = Uids("lookout_dist"),
                });
                res["sales_terms"] = st;
            }
            else if (d.cat == "production")
            {
                double cyc = bb.cycle;
                res["yield"] = bb.yield;
                res["cycle"] = cyc;
                res["output_per_min"] = cyc != 0 ? Math.Round(bb.yield / cyc * 60.0, 3) : 0.0;
                res["first_cycle"] = bb.first;
                res["crop"] = b.crop;
                res["next_yield"] = b.next_yield.HasValue ? (object)b.next_yield.Value : null;
                res["ranch_farms"] = (int)bb.farm_n;
            }
            else
            {
                res["note"] = d.name;
            }
            var effs = new List<string>(b.effects);
            effs.Sort(StringComparer.Ordinal);
            res["effects"] = effs;
            var srcList = new List<object>();
            foreach (var s in b.sources)
                srcList.Add(new Dictionary<string, object> { ["key"] = s.key, ["uid"] = s.uid, ["bid"] = s.bid, ["value"] = s.value });
            res["sources"] = srcList;
            if (R12) AddR12Explain(uid, res);
            return res;
        }
    }
}
