using System;
using System.Collections.Generic;

namespace EconomyR3
{
    // R12.1 single source for status classification, side-effect-free previews and road/service inspection.
    public partial class ER3Engine
    {
        public const string StConstructing = "constructing";
        public const string StNoRoad = "no_road";
        public const string StNoShops = "no_shops";
        public const string StNoResidences = "no_residences";
        public const string StTooFar = "too_far";
        public const string StShopsFull = "shops_full";
        public const string StOutOfStock = "out_of_stock";
        public const string StNormal = "normal";

        public static string StatusLabel(string code)
        {
            switch (code)
            {
                case StConstructing: return "建筑施工中";
                case StNoRoad: return "未连接喷泉路网";
                case StNoShops: return "附近没有商店";
                case StNoResidences: return "附近没有住宅";
                case StTooFar: return "距离过远";
                case StShopsFull: return "商店客满";
                case StOutOfStock: return "库存不足";
                case StNormal: return "正常营业";
                default: return code;
            }
        }

        public static bool StatusIsProblem(string code) => code != StNormal;

        // Same denial vocabulary for BuildManager and previews.
        public string PlaceDenyReason(string bid, int x, int y, int rot, bool isTrue, int ignoreUid = -1)
        {
            var def = Def(bid);
            if (def == null) return "未知建筑";
            if (isTrue && !TrueAllowed(bid)) return "仅二周目可建真建筑";
            Footprint(def, rot, out int bw, out int bh);
            if (x < 0 || y < 0 || x + bw > w || y + bh > h) return "超出地图范围";
            if (bid != "fountain" && FountainZone.HitsPlaza(x, y, bw, bh)) return FountainZone.DenyReason;
            if (!isTrue && !Unlocked(bid) && !def.gift) return LockReason(def) ?? "未解锁";
            if (def.limit > 0)
            {
                int n = 0;
                foreach (var b in buildings) if (b.bid == bid && b.uid != ignoreUid) n++;
                if (n >= def.limit) return "已达到数量上限";
            }
            bool shallowBlocked = false, waterOnlyIssue = false;
            int waterN = 0, landN = 0, shallowN = 0;
            for (int yy = y; yy < y + bh; yy++)
                for (int xx = x; xx < x + bw; xx++)
                {
                    int i = yy * w + xx;
                    if (occ[i] >= 0 && occ[i] != ignoreUid) return "这里已经有建筑";
                    byte c = cells[i];
                    if (c == ER3Map.ROCK) return "岩石不可建造";
                    if (bid == "fishery")
                    {
                        if (c == ER3Map.SEA) waterN++;
                        else if (c == ER3Map.SHALLOW) { shallowN++; waterN++; }
                        else landN++;
                    }
                    else if (bid == "road") { if (c != ER3Map.LAND) return "道路只能建在草地"; }
                    else if (def.shallow_ok) { if (c == ER3Map.SEA) waterOnlyIssue = true; }
                    else if (c != ER3Map.LAND) { shallowBlocked = true; if (c == ER3Map.SHALLOW) waterOnlyIssue = true; }
                }
            if (bid == "fishery" && (waterN == 0 || (landN == 0 && shallowN == 0)))
                return waterN == 0 ? "渔场需要临水" : "渔场需要靠岸（不能全在水里）";
            if (waterOnlyIssue) return "深水区不可建造";
            if (shallowBlocked) return "需要平坦草地（浅滩仅高脚屋/渔场可用）";
            if (ignoreUid < 0 && !def.gift)
            {
                double cost = UnitCost(bid, isTrue) ?? 0.0;
                if (funds + EPS < cost) return "现金不足";
            }
            return null;
        }

        public Dictionary<string, object> StatusOf(int uid)
        {
            EnsureComputed();
            var res = new Dictionary<string, object>();
            if (!by_uid.TryGetValue(uid, out var b))
            {
                res["code"] = StNormal; res["label"] = StatusLabel(StNormal);
                return res;
            }
            string code = StNormal;
            string detail = "";
            if (manual)
            {
                if (b.state != 1)
                {
                    code = StConstructing;
                    if (b.d.cat == "residence" || b.d.cat == "commerce")
                    {
                        int stages = b.build_stages > 0 ? b.build_stages : ManualRules.StagesFor(b.bid, b.w * b.h);
                        detail = "施工阶段 " + b.build_stage + "/" + stages;
                    }
                    else detail = "施工中";
                }
                else if (b.is_road)
                {
                    if (!b.accessible) { code = StNoRoad; detail = "道路没有连到喷泉广场"; }
                }
                else if (b.d.cat == "residence")
                {
                    if (!b.accessible) { code = StNoRoad; detail = "周围没有通向喷泉的道路"; }
                    else
                    {
                        code = StNormal;
                        detail = b.income_ready ? "可收取收益 ¥" + b.pending_income.ToString("0.##") : "收益计时中";
                    }
                }
                else if (b.d.cat == "commerce")
                {
                    if (!b.accessible) { code = StNoRoad; detail = "周围没有通向喷泉的道路"; }
                    else if (b.shop_phase == 0) { code = StOutOfStock; detail = "需要补货"; }
                    else if (b.shop_phase == 1) { code = StNormal; detail = "营业中 · 余货 " + b.lot_goods.ToString("0.#"); }
                    else { code = StNormal; detail = "售罄可收款 ¥" + b.pending_income.ToString("0.##"); }
                }
                else if (b.bid == "farm")
                {
                    code = StNormal;
                    detail = b.crop_phase == 1 ? "生长中" : b.crop_phase == 2 ? "可收获" : "空闲可种植";
                }
                res["code"] = code;
                res["label"] = StatusLabel(code);
                res["detail"] = detail;
                res["problem"] = StatusIsProblem(code);
                res["shortage_active"] = b.shortage_active;
                res["stock_empty"] = stock <= EPS;
                return res;
            }
            if (b.state != 1)
            {
                code = StConstructing;
                detail = "还需 " + Math.Max(0.0, b.finish_at - t).ToString("0.0") + " 秒完工";
            }
            else if (b.is_road)
            {
                if (!b.accessible) { code = StNoRoad; detail = "道路没有连到喷泉广场"; }
            }
            else if (b.d.cat == "residence")
            {
                if (IsConnectedType(b) && !b.accessible)
                {
                    code = StNoRoad; detail = "周围没有通向喷泉的道路";
                }
                else if (b.d.cat == "residence" && b.accessible)
                {
                    routes.TryGetValue(uid, out var rl);
                    if (rl == null || rl.Count == 0)
                    {
                        if (CountAccessibleActive("commerce") == 0) { code = StNoShops; detail = "镇上还没有能营业的商店"; }
                        else { code = StTooFar; detail = "商店都在 " + r12.m2_range.ToString("0") + " 格服务范围以外"; }
                    }
                    else
                    {
                        bool anyAvail = false;
                        foreach (var it in rl)
                        {
                            if (!by_uid.TryGetValue(it[1], out var s)) continue;
                            if (s.accessible && t >= s.down_until && t >= s.restock_at && s.b.sales_ps > 0) { anyAvail = true; break; }
                        }
                        if (!anyAvail) { code = StShopsFull; detail = "范围内的商店都在歇业或忙不过来"; }
                        else if (stock <= EPS) { code = StOutOfStock; detail = "仓库里没有货"; }
                    }
                    if (code == StNormal && b.shortage_active) detail = "缺粮减收中";
                }
            }
            else if (b.d.cat == "commerce")
            {
                if (!b.accessible)
                {
                    code = StNoRoad; detail = "周围没有通向喷泉的道路";
                }
                else if (b.stocked_out)
                {
                    code = StOutOfStock; detail = "缺货等待补货";
                }
                else if (stock <= EPS)
                {
                    code = StOutOfStock; detail = "仓库里没有货";
                }
                else if (CustomersOf(uid) == 0)
                {
                    if (CountAccessibleActive("residence") == 0) { code = StNoResidences; detail = "镇上还没有能营业的住宅"; }
                    else { code = StTooFar; detail = "住宅都在 " + r12.m2_range.ToString("0") + " 格服务范围以外"; }
                }
            }
            res["code"] = code;
            res["label"] = StatusLabel(code);
            res["detail"] = detail;
            res["problem"] = StatusIsProblem(code);
            res["shortage_active"] = b.shortage_active;
            res["stock_empty"] = stock <= EPS;
            return res;
        }

        static bool IsConnectedType(ER3Building b) => b.d.cat == "residence" || b.d.cat == "commerce";

        int CountAccessibleActive(string cat)
        {
            int n = 0;
            foreach (var b in buildings)
                if (b.state == 1 && b.d.cat == cat && b.accessible) n++;
            return n;
        }

        public int CustomersOf(int shopUid)
        {
            int n = 0;
            foreach (var kv in routes)
            {
                if (!by_uid.TryGetValue(kv.Key, out var r) || r.state != 1 || !r.accessible) continue;
                foreach (var it in kv.Value) if (it[1] == shopUid) { n++; break; }
            }
            return n;
        }

        // Actionable per-building status entries; icons revenue_up/down intentionally unused.
        public List<Dictionary<string, object>> StatusEntriesOf(int uid)
        {
            EnsureComputed();
            var l = new List<Dictionary<string, object>>();
            if (!by_uid.TryGetValue(uid, out var b)) return l;
            void Add(string code, string label, string reason, string solution, int severity, bool phase)
            {
                l.Add(new Dictionary<string, object>
                {
                    ["code"] = code, ["icon"] = code, ["label"] = label, ["reason"] = reason,
                    ["solution"] = solution, ["severity"] = severity, ["phase"] = phase,
                });
            }
            if (manual)
            {
                bool stagedCat = b.d.cat == "residence" || b.d.cat == "commerce";
                if (b.state == 0)
                {
                    if (stagedCat)
                    {
                        int stages = b.build_stages > 0 ? b.build_stages : ManualRules.StagesFor(b.bid, b.w * b.h);
                        if (b.build_stage < stages && t + EPS >= b.stage_until)
                            Add("build", "可施工", "还需 " + (stages - b.build_stage) + " 阶段完工。", "点击推进施工。", 84, true);
                    }
                    else Add("work", "施工中", "还在施工，完成后就能营业。", "稍等一会儿，完工后会自动开始经营。", 40, true);
                }
                if (b.is_road)
                {
                    if (!b.accessible)
                        Add("road_off", "道路断路", "这段路没有连到喷泉广场。", "把断开的路接回喷泉广场附近的路网。", 100, false);
                }
                else if (b.bid != "fountain")
                {
                    if (stagedCat && b.state == 1 && !b.accessible)
                    {
                        if (HasAnyAdjacentRoad(b))
                            Add("road_off", "道路未接喷泉", "门前有路，但这段路还没有连到喷泉广场。", "检查附近断开的道路，把路接回喷泉广场。", 86, false);
                        else
                            Add("road_off", "没有接路", "这栋建筑周围还没有接通道路。", "在建筑旁边接一段路，连到喷泉广场。", 86, false);
                    }
                    if (b.state == 1 && b.d.cat == "residence")
                    {
                        if (b.income_ready)
                            Add("collect", "可收取", "待收收益 ¥" + b.pending_income.ToString("0.##") + "。", "点击收取。", 96, false);
                    }
                    else if (b.state == 1 && b.d.cat == "commerce")
                    {
                        double need = ManualRules.RestockFor(b.bid);
                        if (b.shop_phase == 0)
                        {
                            bool enough = stock + EPS >= need;
                            Add("restock", "需补货", enough ? "货架空了，需要补货。" : "库存不足，无法补货。", "从仓库补货后开始营业。", 88, true);
                        }
                        else if (b.shop_phase == 2)
                            Add("collect", "可收取", "待收收入 ¥" + b.pending_income.ToString("0.##") + "。", "点击收取。", 96, false);
                        else if (b.shop_phase == 1 && b.lot_goods > EPS && CustomersOf(b.uid) == 0)
                            Add("low_visits", "暂时停销", "货还在架上，附近暂时没有顾客来买。", "把住宅接到喷泉路网或把商店挪近，需求恢复后继续销售。", 62, false);
                    }
                    else if (b.state == 1 && b.bid == "farm")
                    {
                        if (b.crop_phase == 0)
                            Add("sow", "可种植", "农田空闲，可以种植。", "点击种植作物。", 80, true);
                        else if (b.crop_phase == 2)
                            Add("harvest", "可收获", stock + b.b.yield <= cap + EPS ? "作物成熟，可以收获。" : "作物成熟，但仓库已满。", "点击收获入库。", 92, false);
                    }
                    else if (b.state == 1 && b.d.cat == "production")
                    {
                        if (stock >= cap - 1e-6 && t - last_waste_t <= 12)
                            Add("stock_full", "仓库已满", "仓库已经装满了，继续生产会有货物溢出。", "多开几家商店，或者少生产一些。", 60, false);
                    }
                }
            }
            else
            {
            if (b.state == 0)
                Add("work", "施工中", "还在施工，完成后就能营业。", "稍等一会儿，完工后会自动开始经营。", 40, true);
            if (b.is_road)
            {
                if (!b.accessible)
                    Add("road_off", "道路断路", "这段路没有连到喷泉广场。", "把断开的路接回喷泉广场附近的路网。", 100, false);
            }
            else if (b.bid != "fountain" && b.state == 1)
            {
                string cat = b.d.cat;
                if ((cat == "residence" || cat == "commerce") && !b.accessible)
                {
                    if (HasAnyAdjacentRoad(b))
                        Add("road_off", "道路未接喷泉", "门前有路，但这段路还没有连到喷泉广场。", "检查附近断开的道路，把路接回喷泉广场。", 100, false);
                    else
                        Add("road_off", "没有接路", "这栋建筑周围还没有接通道路。", "在建筑旁边接一段路，连到喷泉广场。", 100, false);
                }
                else if (cat == "residence")
                {
                    var st = StatusOf(uid);
                    string code = (string)st["code"];
                    if (b.shortage_active)
                        Add("stock_empty", "缺粮", "家里缺粮，收入正在下降。", "让仓库保有足够货物，或增建农田、果园、渔场。", 95, false);
                    else if (code == StOutOfStock)
                        Add("stock_empty", "仓库没货", "仓库里没有货，商店也没东西可卖。", "等补货，或增建生产建筑。", 90, false);
                    else if (code == StNoShops)
                        Add("low_visits", "附近没有商店", "住宅附近还没有能买东西的商店。", "在住宅附近的路口开一家商店。", 70, false);
                    else if (code == StTooFar)
                        Add("low_visits", "商店太远", "附近的商店都在服务范围之外。", "把商店挪近，或把住宅接到更近的道路。", 70, false);
                    else if (code == StShopsFull)
                        Add("low_visits", "商店忙不过来", "服务范围内的商店都在补货或歇业。", "等商店恢复，或再开一家商店。", 70, false);
                }
                else if (cat == "commerce")
                {
                    var st = StatusOf(uid);
                    string code = (string)st["code"];
                    if (b.stocked_out || stock <= EPS)
                        Add("stock_empty", "缺货", b.stocked_out ? "这家店缺货，正在等补货。" : "仓库里没货了，这家店暂时卖不了东西。", "多建生产建筑补货，或等补货恢复。", 90, false);
                    else if (code == StNoResidences)
                        Add("low_visits", "没有顾客", "这家店附近没有能来买东西的住宅。", "把住宅接到喷泉路网，或在住宅附近开商店。", 70, false);
                    else if (code == StTooFar)
                        Add("low_visits", "离住宅太远", "住宅都不在这家店的服务范围内。", "把商店挪到离住宅更近的路口，或延长道路。", 70, false);
                }
                else if (cat == "production")
                {
                    if (stock >= cap - 1e-6 && t - last_waste_t <= 12)
                        Add("stock_full", "仓库已满", "仓库已经装满了，继续生产会有货物溢出。", "多开几家商店，或者少生产一些。", 60, false);
                }
            }
            }
            l.Sort((x, y) =>
            {
                int c = ((int)y["severity"]).CompareTo((int)x["severity"]);
                return c != 0 ? c : string.CompareOrdinal((string)x["code"], (string)y["code"]);
            });
            return l;
        }

        bool HasAnyAdjacentRoad(ER3Building b)
        {
            if (b == null || road_at == null) return false;
            int x0 = b.x, y0 = b.y, x1 = b.x + b.w - 1, y1 = b.y + b.h - 1;
            for (int yy = y0; yy <= y1; yy++)
            {
                if (x0 - 1 >= 0 && road_at[yy * w + x0 - 1] >= 0) return true;
                if (x1 + 1 < w && road_at[yy * w + x1 + 1] >= 0) return true;
            }
            for (int xx = x0; xx <= x1; xx++)
            {
                if (y0 - 1 >= 0 && road_at[(y0 - 1) * w + xx] >= 0) return true;
                if (y1 + 1 < h && road_at[(y1 + 1) * w + xx] >= 0) return true;
            }
            return false;
        }

        // ---------- lightweight clone for previews ----------

        Dictionary<string, object> CloneDayStats()
        {
            var d = new Dictionary<string, object>();
            foreach (var kv in day_stats)
            {
                if (kv.Value is Dictionary<string, double> dd) d[kv.Key] = new Dictionary<string, double>(dd);
                else if (kv.Value is Dictionary<string, int> di) d[kv.Key] = new Dictionary<string, int>(di);
                else d[kv.Key] = kv.Value;
            }
            return d;
        }

        public ER3Engine CloneLight(bool recompute = true)
        {
            CloneCount++;
            var c = new ER3Engine(map, config, ng ? 2 : 1, false, init_fountain: false);
            c.manual = manual;
            c.stats_actions = new Dictionary<string, int>(stats_actions);
            c.t = t; c.day = day; c.funds = funds; c.stock = stock; c.cap = cap;
            c.next_uid = next_uid; c.actions = actions; c.failed_actions = failed_actions;
            c.acted_at = acted_at; c.last_status = last_status;
            c.flow = new Dictionary<string, double>(flow);
            c.day_stats = CloneDayStats();
            c.daily = new List<Dictionary<string, object>>(daily);
            c.xp = xp; c.quests_done = new HashSet<string>(quests_done);
            c.quest_done_day = new Dictionary<string, int>(quest_done_day);
            c.rent_collects = rent_collects; c.shop_batches = shop_batches; c.harvests = harvests;
            c.xp_awarded_uids = new HashSet<int>(xp_awarded_uids);
            c.completed_plots = new HashSet<string>(completed_plots);
            c.legacy_unlocked = new HashSet<string>(legacy_unlocked);
            c.progression_legacy_migrated = progression_legacy_migrated;
            c.pending_drops = new List<ER3Drop>();
            foreach (var d in pending_drops) c.pending_drops.Add(d.Clone());
            c.next_drop_id = next_drop_id;
            c.progression_version = progression_version;
            c.last_quest_completed_version = last_quest_completed_version;
            c.last_quest_completed_id = last_quest_completed_id;
            c.moves_today = moves_today; c.moves_total = moves_total;
            c.combo_rebated_combos = new HashSet<string>(combo_rebated_combos);
            c.combo_discovered = new HashSet<string>(combo_discovered);
            c.r12_flow = new Dictionary<string, double>(r12_flow);
            c.combo_rebate_total = combo_rebate_total; c.move_fee_total = move_fee_total;
            c.last_move_fee = last_move_fee;
            c.built_days = new HashSet<string>(built_days);
            c.first_build_day = new Dictionary<string, int>(first_build_day);
            c.true_built_days = new HashSet<string>(true_built_days);
            c.true_first_day = new Dictionary<string, int>(true_first_day);
            c.bought_normal = new Dictionary<string, int>(bought_normal);
            c.bought_true = new Dictionary<string, int>(bought_true);
            c.free_mode = free_mode;
            int n = w * h;
            c.occ = new int[n]; c.road_at = new int[n]; c.inRoot = new bool[n];
            for (int i = 0; i < n; i++) { c.occ[i] = -1; c.road_at[i] = -1; }
            c.buildings = new List<ER3Building>();
            c.by_uid = new Dictionary<int, ER3Building>();
            c.fountain = null;
            foreach (var b in buildings)
            {
                var nb = new ER3Building
                {
                    uid = b.uid, bid = b.bid, d = b.d, x = b.x, y = b.y, w = b.w, h = b.h, rot = b.rot,
                    state = b.state, finish_at = b.finish_at, paid = b.paid,
                    down_until = b.down_until, restock_at = b.restock_at, moved_at = b.moved_at, shortage_t = b.shortage_t,
                    crop = b.crop, next_yield = b.next_yield, stocked_out = b.stocked_out,
                    shortage_active = b.shortage_active, is_road = b.is_road, is_gift = b.is_gift, is_true = b.is_true,
                    income_total = b.income_total, day_income = b.day_income, road_cells = b.road_cells,
                    build_stage = b.build_stage, build_stages = b.build_stages, stage_until = b.stage_until,
                    crop_phase = b.crop_phase, ripe_at = b.ripe_at,
                    shop_phase = b.shop_phase, lot_goods = b.lot_goods, open_at = b.open_at, pending_income = b.pending_income,
                    next_income_at = b.next_income_at, pending_cycles = b.pending_cycles, income_ready = b.income_ready,
                };
                c.buildings.Add(nb);
                c.by_uid[nb.uid] = nb;
                c.SetCells(nb, nb.uid);
                if (nb.is_road) c.RegisterRoad(nb, nb.uid);
                if (nb.bid == "fountain") c.fountain = nb;
            }
            c.min_entry = CalcMinEntry();
            c.road_version = road_version;
            c.last_waste_t = last_waste_t;
            c.stockout_events = stockout_events; c.restock_events = restock_events; c.waste_events = waste_events;
            if (PreviewCacheEnabled)
            {
                if (planBfsCache == null) planBfsCache = new ER3BfsCache();
                if (planRouteCache == null) planRouteCache = new ER3RouteCache();
                c.planBfsCache = planBfsCache;
                c.planRouteCache = planRouteCache;
            }
            c.dirty = true; c.dirty_routes = true;
            if (recompute) c.Recompute();
            return c;
        }

        static void AddDelta(List<object> list, ER3Engine orig, ER3Engine after, ER3Building b)
        {
            var d = new Dictionary<string, object>();
            orig.by_uid.TryGetValue(b.uid, out var ob);
            string kind; double before = 0, aft = 0;
            if (b.d.cat == "residence")
            {
                kind = "income_per_min";
                if (ob != null) before = ob.b.income_ps * 60.0;
                aft = b.b.income_ps * 60.0;
            }
            else if (b.d.cat == "commerce")
            {
                kind = "income_per_min";
                if (ob != null) before = ob.b.sales_ps * ob.b.price * 60.0;
                aft = b.b.sales_ps * b.b.price * 60.0;
            }
            else if (b.d.cat == "production")
            {
                kind = "output_per_min";
                if (ob != null && ob.b.cycle > 0) before = ob.b.yield / ob.b.cycle * 60.0;
                if (b.b.cycle > 0) aft = b.b.yield / b.b.cycle * 60.0;
            }
            else return;
            if (Math.Abs(aft - before) < 1e-6) return;
            d["uid"] = b.uid; d["bid"] = b.bid; d["name"] = b.d.name; d["kind"] = kind;
            d["before"] = Math.Round(before, 2); d["after"] = Math.Round(aft, 2); d["delta"] = Math.Round(aft - before, 2);
            list.Add(d);
        }

        static void FillDelta(ER3Engine orig, ER3Engine after, Dictionary<string, object> res)
        {
            var affected = new List<object>();
            foreach (var b in after.buildings)
            {
                if (b.state != 1) continue;
                AddDelta(affected, orig, after, b);
            }
            res["affected"] = affected;
            var newCombos = new List<object>();
            var lostCombos = new List<object>();
            var beforeKeys = new HashSet<string>();
            foreach (var inst in orig.combo_instances) beforeKeys.Add(inst["combo"] + ":" + string.Join(",", (List<int>)inst["uids"]));
            var afterKeys = new HashSet<string>();
            foreach (var inst in after.combo_instances) afterKeys.Add(inst["combo"] + ":" + string.Join(",", (List<int>)inst["uids"]));
            foreach (var inst in after.combo_instances)
                if (!beforeKeys.Contains(inst["combo"] + ":" + string.Join(",", (List<int>)inst["uids"])))
                    newCombos.Add(ComboBrief(after, inst));
            foreach (var inst in orig.combo_instances)
                if (!afterKeys.Contains(inst["combo"] + ":" + string.Join(",", (List<int>)inst["uids"])))
                    lostCombos.Add(ComboBrief(orig, inst));
            res["combos_new"] = newCombos;
            res["combos_lost"] = lostCombos;
            res["stock_before"] = Math.Round(orig.stock, 2);
            res["pop_before"] = orig.TotalPop();
            res["pop_after"] = after.TotalPop();
            res["funds_before"] = Math.Round(orig.funds, 2);
            res["funds_after"] = Math.Round(after.funds, 2);
            res["cap_before"] = orig.cap;
            res["cap_after"] = after.cap;
            res["stock"] = Math.Round(after.stock, 2);
        }

        static Dictionary<string, object> ComboBrief(ER3Engine e, Dictionary<string, object> inst)
        {
            var o = new Dictionary<string, object>
            {
                ["id"] = inst["combo"], ["name"] = inst["name"], ["uids"] = inst["uids"],
            };
            if (e.r12 != null && e.r12.comboById.TryGetValue((string)inst["combo"], out var def))
            {
                o["effect"] = def.effect; o["desc"] = def.desc;
            }
            return o;
        }

        void FillCandidate(ER3Engine after, int uid, Dictionary<string, object> res, bool includeRoutes)
        {
            if (!after.by_uid.TryGetValue(uid, out var b)) return;
            res["uid"] = uid;
            res["bid"] = b.bid; res["name"] = b.d.name; res["cat"] = b.d.cat;
            var st = after.StatusOf(uid);
            res["status_code"] = st["code"]; res["status_text"] = st["label"]; res["status_detail"] = st["detail"];
            res["road_connected"] = b.accessible;
            if (b.d.cat == "residence")
            {
                res["pop"] = (int)b.b.pop;
                res["income_per_min"] = Math.Round(b.b.income_ps * 60.0, 2);
                res["demand_per_min"] = Math.Round(b.b.demand_ps * 60.0, 2);
                res["life_per_min"] = Math.Round(b.b.life_ps * 60.0, 2);
                var shops = new List<object>();
                int nearest = -1;
                if (after.routes.TryGetValue(uid, out var rl))
                {
                    foreach (var it in rl)
                    {
                        if (nearest < 0 || it[0] < nearest) nearest = it[0];
                        if (after.by_uid.TryGetValue(it[1], out var s))
                            shops.Add(new Dictionary<string, object> { ["uid"] = s.uid, ["bid"] = s.bid, ["name"] = s.d.name, ["dist"] = it[0] });
                    }
                }
                res["shops"] = shops;
                res["shops_count"] = shops.Count;
                res["nearest_shop_dist"] = nearest;
            }
            else if (b.d.cat == "commerce")
            {
                res["price"] = Math.Round(b.b.price, 2);
                res["sales_per_min"] = Math.Round(b.b.sales_ps * 60.0, 2);
                res["income_per_min"] = Math.Round(b.b.sales_ps * b.b.price * 60.0, 2);
                res["dist"] = b.b.dist;
                var cust = new List<object>();
                int pop = 0;
                if (after.routes != null)
                    foreach (var kv in after.routes)
                    {
                        if (!after.by_uid.TryGetValue(kv.Key, out var r) || r.state != 1 || !r.accessible) continue;
                        foreach (var it in kv.Value)
                            if (it[1] == uid)
                            {
                                cust.Add(new Dictionary<string, object> { ["uid"] = r.uid, ["bid"] = r.bid, ["name"] = r.d.name, ["pop"] = (int)r.b.pop, ["dist"] = it[0] });
                                pop += (int)r.b.pop;
                                break;
                            }
                    }
                res["customers"] = cust;
                res["customer_residences"] = cust.Count;
                res["customer_population"] = pop;
            }
            else if (b.d.cat == "production")
            {
                res["yield"] = b.b.yield; res["cycle"] = Math.Round(b.b.cycle, 3);
                res["output_per_min"] = b.b.cycle > 0 ? Math.Round(b.b.yield / b.b.cycle * 60.0, 2) : 0.0;
                res["crop"] = b.crop;
            }
            res["cap_after"] = after.cap;
            res["overflow_risk"] = after.stock >= after.cap - 1e-6;
        }

        public Dictionary<string, object> PreviewPlace(string bid, int x, int y, int rot = 0, bool isTrue = false)
        {
            EnsureComputed();
            var res = new Dictionary<string, object>();
            string deny = PlaceDenyReason(bid, x, y, rot, isTrue);
            if (deny != null)
            {
                res["ok"] = false; res["deny_reason"] = deny;
                return res;
            }
            bool pt = PreviewTimingEnabled;
            long t0 = pt ? PtNow() : 0;
            var clone = CloneLight(false);
            long t1 = pt ? PtNow() : 0;
            if (pt) PtCloneMs += PtMs(t0, t1);
            var placed = clone.Place(bid, x, y, is_true: isTrue, rot: rot);
            if (placed == null)
            {
                res["ok"] = false; res["deny_reason"] = "无法建造";
                return res;
            }
            // 预览按完工后状态估算（施工中不参与组合/服务判定）
            placed.state = 1; placed.finish_at = clone.t;
            clone.dirty = true; clone.dirty_routes = true;
            long t2 = pt ? PtNow() : 0;
            if (pt) PtMutateMs += PtMs(t1, t2);
            PtPhasesOn = pt;
            clone.EnsureComputed();
            PtPhasesOn = false;
            long t3 = pt ? PtNow() : 0;
            if (pt) PtSamples++;
            res["ok"] = true;
            res["cost"] = UnitCost(bid, isTrue) ?? 0.0;
            FillDelta(this, clone, res);
            FillCandidate(clone, placed.uid, res, true);
            var hints = new List<object>();
            foreach (var o in clone.ComboOptionsFor(placed.uid))
            {
                var od = J.Obj(o);
                if (od != null && !J.Bool(od, "active") && J.Int(od, "missing_count", 99) <= 1) hints.Add(od);
            }
            res["combo_hints"] = hints;
            if (pt) { PtFillMs += PtMs(t3, PtNow()); PtTotalMs += PtMs(t0, PtNow()); }
            return res;
        }

        public Dictionary<string, object> PreviewMove(int uid, int x, int y, int rot = -1)
        {
            EnsureComputed();
            var res = new Dictionary<string, object>();
            if (!by_uid.TryGetValue(uid, out var b)) { res["ok"] = false; res["deny_reason"] = "建筑不存在"; return res; }
            if (b.is_gift) { res["ok"] = false; res["deny_reason"] = "不能移动这栋建筑"; return res; }
            int newRot = rot >= 0 ? (rot & 1) : b.rot;
            Footprint(b.d, newRot, out int nw, out int nh);
            bool same = b.x == x && b.y == y && b.rot == newRot && b.w == nw && b.h == nh;
            if (same) { res["ok"] = false; res["deny_reason"] = "位置没有变化"; return res; }
            double fee = MoveFeeFor(b);
            string deny = PlaceDenyReason(b.bid, x, y, newRot, b.is_true, uid);
            if (deny == null && fee > 0 && funds + EPS < fee) deny = "现金不足（搬迁费 " + fee.ToString("0.##") + "）";
            if (deny != null) { res["ok"] = false; res["deny_reason"] = deny; res["fee"] = Math.Round(fee, 2); return res; }
            bool pt = PreviewTimingEnabled;
            long p0 = pt ? PtNow() : 0;
            var clone = CloneLight(false);
            long p1 = pt ? PtNow() : 0;
            if (pt) PtCloneMs += PtMs(p0, p1);
            bool moved = clone.Move(uid, x, y, rot: newRot);
            long p2 = pt ? PtNow() : 0;
            if (pt) PtMutateMs += PtMs(p1, p2);
            if (!moved)
            {
                res["ok"] = false; res["deny_reason"] = "无法移动";
                return res;
            }
            PtPhasesOn = pt;
            clone.EnsureComputed();
            PtPhasesOn = false;
            long p3 = pt ? PtNow() : 0;
            if (pt) PtSamples++;
            res["ok"] = true;
            res["fee"] = Math.Round(fee, 2);
            res["free_moves_left_after"] = clone.FreeMovesLeft;
            res["moves_today_after"] = clone.moves_today;
            res["connections_after"] = new Dictionary<string, object>
            {
                ["from"] = (b.d.cat == "residence" || b.d.cat == "commerce") ? (object)b.accessible : null,
                ["to"] = clone.by_uid.TryGetValue(uid, out var nb) && (b.d.cat == "residence" || b.d.cat == "commerce") ? (object)nb.accessible : null,
            };
            FillDelta(this, clone, res);
            FillCandidate(clone, uid, res, true);
            if (pt) { PtFillMs += PtMs(p3, PtNow()); PtTotalMs += PtMs(p0, PtNow()); }
            return res;
        }

        // ---------- lightweight road / service inspection ----------

        public Dictionary<string, object> RoadInspection()
        {
            EnsureComputed();
            var unconnected = new List<object>();
            var road_cuts = new List<object>();
            var no_shop = new List<object>();
            var no_res = new List<object>();
            var too_far = new List<object>();
            var full = new List<object>();
            var low_traffic = new List<object>();
            var hints = new List<object>();
            foreach (var b in buildings)
            {
                if (b.is_road)
                {
                    if (!b.accessible)
                        road_cuts.Add(new Dictionary<string, object> { ["uid"] = b.uid, ["bid"] = b.bid, ["x"] = b.x, ["y"] = b.y, ["w"] = b.w, ["h"] = b.h, ["name"] = "道路" });
                    continue;
                }
                if (b.bid == "fountain" || b.state != 1) continue;
                if (b.d.cat != "residence" && b.d.cat != "commerce") continue;
                if (!b.accessible)
                {
                    unconnected.Add(new Dictionary<string, object> { ["uid"] = b.uid, ["bid"] = b.bid, ["name"] = b.d.name, ["cat"] = b.d.cat, ["x"] = b.x, ["y"] = b.y });
                    continue;
                }
                var st = StatusOf(b.uid);
                string code = (string)st["code"];
                var item = new Dictionary<string, object> { ["uid"] = b.uid, ["bid"] = b.bid, ["name"] = b.d.name, ["status"] = st["label"], ["detail"] = st["detail"] };
                if (b.d.cat == "residence")
                {
                    if (code == StNoShops) no_shop.Add(item);
                    else if (code == StTooFar) too_far.Add(item);
                    else if (code == StShopsFull) full.Add(item);
                }
                else
                {
                    if (code == StNoResidences) no_res.Add(item);
                    else if (code == StTooFar) too_far.Add(item);
                    else if (code == StNormal)
                    {
                        double capSales = b.b.sales_ps * 60.0;
                        if (capSales <= 0.01) low_traffic.Add(item);
                        else
                        {
                            var cust = CustomersOf(b.uid);
                            if (cust <= 0) low_traffic.Add(item);
                        }
                    }
                }
            }
            foreach (var b in buildings)
            {
                if (b.is_road || b.bid == "fountain" || b.state != 1) continue;
                if (b.d.cat == "public")
                {
                    string stt = (b.bid == "well") ? "水井服务范围按道路距离计算，只服务 " + (int)Math.Round(ComboRangeEff(b)) + " 格内的农田/果园" :
                                 (b.bid == "clinic") ? "诊所只覆盖 " + (int)Math.Round(ComboRangeEff(b)) + " 格道路距离内的住宅" :
                                 (b.bid == "market") ? "市场只覆盖 " + (int)Math.Round(ComboRangeEff(b)) + " 格道路距离内的住宅" :
                                 (b.bid == "clock_tower") ? "钟楼只覆盖 " + (int)Math.Round(ComboRangeEff(b)) + " 格道路距离内的住宅与生产" :
                                 (b.bid == "lookout") ? "瞭望塔只覆盖 " + (int)Math.Round(ComboRangeEff(b)) + " 格道路距离内的商铺" : "";
                    if (stt.Length > 0)
                        hints.Add(new Dictionary<string, object> { ["uid"] = b.uid, ["bid"] = b.bid, ["name"] = b.d.name, ["status"] = "服务范围提示", ["detail"] = stt });
                }
            }
            return new Dictionary<string, object>
            {
                ["unconnected"] = unconnected, ["road_cuts"] = road_cuts,
                ["no_shops"] = no_shop, ["no_residences"] = no_res, ["too_far"] = too_far,
                ["shops_full"] = full, ["low_traffic"] = low_traffic, ["service_hints"] = hints,
            };
        }

        // All combos where this building type participates: active now, or joinable with missing members.
        public List<object> ComboOptionsFor(int uid)
        {
            EnsureComputed();
            var l = new List<object>();
            if (!R12 || !by_uid.TryGetValue(uid, out var self)) return l;
            var activeByCombo = new Dictionary<string, List<int>>();
            foreach (var inst in combo_instances) activeByCombo[(string)inst["combo"]] = (List<int>)inst["uids"];
            var nameOf = new Dictionary<string, int>();
            foreach (var b in buildings)
            {
                if (b.state != 1 || b.bid == "fountain" || b.is_road) continue;
                nameOf.TryGetValue(b.bid, out int c);
                nameOf[b.bid] = c + 1;
            }
            foreach (var combo in r12.combos)
            {
                if (Array.IndexOf(combo.members, self.bid) < 0) continue;
                var o = new Dictionary<string, object>
                {
                    ["id"] = combo.id, ["name"] = combo.name, ["desc"] = combo.desc, ["effect"] = combo.effect,
                    ["active"] = false, ["in_this"] = false,
                };
                if (activeByCombo.TryGetValue(combo.id, out var uids))
                {
                    o["active"] = true;
                    o["in_this"] = uids.Contains(uid);
                    o["uids"] = uids;
                }
                var members = new List<object>();
                var missing = new List<string>();
                foreach (var m in combo.members)
                {
                    if (m == self.bid) continue;
                    nameOf.TryGetValue(m, out int cnt);
                    var def = Def(m);
                    string nm = def != null ? def.name : m;
                    members.Add(new Dictionary<string, object> { ["bid"] = m, ["name"] = nm, ["count"] = cnt });
                    if (cnt == 0) missing.Add(nm);
                }
                o["members"] = members;
                o["missing"] = missing;
                o["missing_count"] = missing.Count;
                l.Add(o);
            }
            return l;
        }
    }
}
