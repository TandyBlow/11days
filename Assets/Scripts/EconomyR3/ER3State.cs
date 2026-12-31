using System;
using System.Collections.Generic;

namespace EconomyR3
{
    public partial class ER3Engine
    {
        public static object CloneObj(object o)
        {
            if (o is Dictionary<string, object> d)
            {
                var r = new Dictionary<string, object>();
                foreach (var kv in d) r[kv.Key] = CloneObj(kv.Value);
                return r;
            }
            if (o is Dictionary<string, double> dd)
            {
                var r = new Dictionary<string, double>();
                foreach (var kv in dd) r[kv.Key] = kv.Value;
                return r;
            }
            if (o is Dictionary<string, int> di)
            {
                var r = new Dictionary<string, int>();
                foreach (var kv in di) r[kv.Key] = kv.Value;
                return r;
            }
            if (o is List<Dictionary<string, object>> ldict)
            {
                var r = new List<object>();
                foreach (var it in ldict) r.Add(CloneObj(it));
                return r;
            }
            if (o is List<object> lo)
            {
                var r = new List<object>();
                foreach (var it in lo) r.Add(CloneObj(it));
                return r;
            }
            if (o is List<string> ls) return new List<string>(ls);
            if (o is List<int> li) return new List<int>(li);
            if (o is List<double> ld) return new List<double>(ld);
            return o;
        }

        public Dictionary<string, object> ExportState()
        {
            var blds = new List<object>();
            foreach (var b in buildings)
            {
                blds.Add(new Dictionary<string, object>
                {
                    ["uid"] = b.uid, ["bid"] = b.bid, ["x"] = b.x, ["y"] = b.y, ["rot"] = b.rot,
                    ["state"] = b.state, ["finish_at"] = b.finish_at, ["paid"] = b.paid,
                    ["down_until"] = b.down_until, ["crop"] = b.crop,
                    ["next_yield"] = b.next_yield.HasValue ? (object)b.next_yield.Value : null,
                    ["stocked_out"] = b.stocked_out, ["restock_at"] = b.restock_at,
                    ["shortage_t"] = b.shortage_t, ["shortage_active"] = b.shortage_active,
                    ["moved_at"] = b.moved_at, ["is_gift"] = b.is_gift, ["is_true"] = b.is_true,
                    ["income_total"] = b.income_total, ["day_income"] = b.day_income,
                    ["build_stage"] = b.build_stage, ["build_stages"] = b.build_stages, ["stage_until"] = b.stage_until,
                    ["crop_phase"] = b.crop_phase, ["ripe_at"] = b.ripe_at,
                    ["shop_phase"] = b.shop_phase, ["lot_goods"] = b.lot_goods, ["open_at"] = b.open_at,
                    ["pending_income"] = b.pending_income, ["next_income_at"] = b.next_income_at,
                    ["pending_cycles"] = b.pending_cycles, ["income_ready"] = b.income_ready,
                });
            }
            var bd = new List<string>(built_days); bd.Sort(StringComparer.Ordinal);
            var tbd = new List<string>(true_built_days); tbd.Sort(StringComparer.Ordinal);
            return new Dictionary<string, object>
            {
                ["schema"] = "econlab-state-2",
                ["map"] = new Dictionary<string, object> { ["kind"] = map.kind, ["seed"] = map.seed, ["terrain_hash"] = map.terrainHash },
                ["playthrough"] = ng ? 2 : 1,
                ["free_mode"] = free_mode,
                ["t"] = t, ["day"] = day, ["funds"] = funds, ["stock"] = stock,
                ["next_uid"] = next_uid, ["cap"] = cap,
                ["buildings"] = blds,
                ["actions"] = actions, ["failed_actions"] = failed_actions,
                ["_acted_at"] = acted_at, ["_last_status"] = last_status,
                ["wait_can_buy"] = wait_can_buy, ["wait_broke"] = wait_broke,
                ["saving_ticks"] = saving_ticks, ["idle_ticks"] = idle_ticks,
                ["cooldown_ticks"] = cooldown_ticks, ["observing_ticks"] = observing_ticks,
                ["flow"] = CloneObj(flow), ["day_stats"] = CloneObj(day_stats), ["daily"] = CloneObj(daily),
                ["built_days"] = bd, ["first_build_day"] = new Dictionary<string, int>(first_build_day),
                ["true_built_days"] = tbd, ["true_first_day"] = new Dictionary<string, int>(true_first_day),
                ["bought_normal"] = new Dictionary<string, int>(bought_normal),
                ["bought_true"] = new Dictionary<string, int>(bought_true),
                ["true_res_shop_bought"] = true_res_shop_bought,
                ["normal_res_shop_bought"] = normal_res_shop_bought,
                ["true_spend"] = true_spend, ["normal_spend"] = normal_spend,
                ["shortage_events"] = shortage_events, ["max_shortage_streak"] = max_shortage_streak,
                ["stockout_events"] = stockout_events, ["restock_events"] = restock_events,
                ["waste_events"] = waste_events,
                ["triggers"] = new Dictionary<string, object>
                {
                    ["effect_building_days"] = new Dictionary<string, int>(trigger_effect_days),
                    ["event_counts"] = new Dictionary<string, int>(trigger_events),
                },
                ["events"] = CloneObj(events),
                ["r12"] = ExportR12State(),
                ["progression"] = ExportProgressionState(),
                ["drops"] = ExportDrops(),
                ["next_drop_id"] = next_drop_id,
                ["stats_actions"] = new Dictionary<string, int>(stats_actions),
            };
        }

        public Dictionary<string, object> ExportR12State()
        {
            var claimed = new List<string>(combo_rebated_combos);
            claimed.Sort(StringComparer.Ordinal);
            var found = new List<string>(combo_discovered);
            found.Sort(StringComparer.Ordinal);
            return new Dictionary<string, object>
            {
                ["moves_today"] = moves_today, ["moves_total"] = moves_total,
                ["move_fee_total"] = move_fee_total, ["combo_rebate_total"] = combo_rebate_total,
                ["combo_rebated_combos"] = claimed,
                ["combo_discovered"] = found,
                ["r12_flow"] = CloneObj(r12_flow),
                ["last_move_fee"] = last_move_fee,
            };
        }

        public void RestoreR12State(object o)
        {
            var d = o as Dictionary<string, object>;
            if (d == null) return;
            moves_today = J.Int(d, "moves_today");
            moves_total = J.Int(d, "moves_total");
            move_fee_total = J.Num(d, "move_fee_total");
            combo_rebate_total = J.Num(d, "combo_rebate_total");
            last_move_fee = J.Num(d, "last_move_fee");
            combo_rebated_combos = new HashSet<string>(ToSortedList(d.ContainsKey("combo_rebated_combos") ? d["combo_rebated_combos"] : null));
            if (d.ContainsKey("combo_discovered"))
                combo_discovered = new HashSet<string>(ToSortedList(d["combo_discovered"]));
            else
                comboDiscoveredMissing = true;
            var flTyped = d.ContainsKey("r12_flow") ? d["r12_flow"] as Dictionary<string, double> : null;
            if (flTyped != null) foreach (var kv in flTyped) r12_flow[kv.Key] = kv.Value;
            else
            {
                var fl = J.Obj(d, "r12_flow");
                if (fl != null) foreach (var kv in fl) r12_flow[kv.Key] = J.Num(kv.Value);
            }
        }

        static Dictionary<string, double> ToDoubleMap(object o)
        {
            var r = new Dictionary<string, double>();
            var dd = o as Dictionary<string, double>;
            if (dd != null) { foreach (var kv in dd) r[kv.Key] = kv.Value; return r; }
            var d = o as Dictionary<string, object>;
            if (d != null) foreach (var kv in d) r[kv.Key] = J.Num(kv.Value);
            return r;
        }

        static Dictionary<string, int> ToIntMap(object o)
        {
            var r = new Dictionary<string, int>();
            var di = o as Dictionary<string, int>;
            if (di != null) { foreach (var kv in di) r[kv.Key] = kv.Value; return r; }
            var d = o as Dictionary<string, object>;
            if (d != null) foreach (var kv in d) r[kv.Key] = (int)J.Num(kv.Value);
            return r;
        }

        static List<string> ToSortedList(object o)
        {
            var r = new List<string>();
            var ls = o as List<string>;
            if (ls != null) { r.AddRange(ls); r.Sort(StringComparer.Ordinal); return r; }
            var a = o as List<object>;
            if (a != null) foreach (var x in a) r.Add(x as string);
            r.Sort(StringComparer.Ordinal);
            return r;
        }

        public static ER3Engine FromState(Dictionary<string, object> state, ER3Config config, ER3Map map, bool? manualOverride = null)
        {
            var ms = J.Obj(state, "map");
            string th = ms != null ? J.Str(ms, "terrain_hash") : null;
            if (!string.IsNullOrEmpty(th) && th != map.terrainHash)
                throw new ER3Exception("terrain hash mismatch: " + map.terrainHash + " vs " + th);
            var sim = new ER3Engine(map, config, playthrough: J.Int(state, "playthrough", 1), init_fountain: false);
            if (manualOverride.HasValue) sim.manual = manualOverride.Value;
            sim.free_mode = J.Bool(state, "free_mode");
            sim.t = J.Int(state, "t");
            sim.day = J.Int(state, "day", 1);
            sim.funds = J.Num(state, "funds");
            sim.stock = J.Num(state, "stock");
            sim.next_uid = J.Int(state, "next_uid", 1);
            sim.actions = J.Int(state, "actions");
            sim.failed_actions = J.Int(state, "failed_actions");
            sim.acted_at = J.Num(state, "_acted_at", -1e9);
            sim.last_status = J.Str(state, "_last_status");
            sim.wait_can_buy = J.Num(state, "wait_can_buy");
            sim.wait_broke = J.Num(state, "wait_broke");
            sim.saving_ticks = J.Int(state, "saving_ticks");
            sim.idle_ticks = J.Int(state, "idle_ticks");
            sim.cooldown_ticks = J.Int(state, "cooldown_ticks");
            sim.observing_ticks = J.Int(state, "observing_ticks");
            var flowTyped = state.ContainsKey("flow") ? state["flow"] as Dictionary<string, double> : null;
            if (flowTyped != null) foreach (var kv in flowTyped) sim.flow[kv.Key] = kv.Value;
            else
            {
                var flowIn = J.Obj(state, "flow");
                if (flowIn != null) foreach (var kv in flowIn) sim.flow[kv.Key] = J.Num(kv.Value);
            }
            sim.built_days = new HashSet<string>(ToSortedList(state.ContainsKey("built_days") ? state["built_days"] : null));
            sim.first_build_day = ToIntMap(state.ContainsKey("first_build_day") ? state["first_build_day"] : null);
            sim.true_built_days = new HashSet<string>(ToSortedList(state.ContainsKey("true_built_days") ? state["true_built_days"] : null));
            sim.true_first_day = ToIntMap(state.ContainsKey("true_first_day") ? state["true_first_day"] : null);
            sim.bought_normal = ToIntMap(state.ContainsKey("bought_normal") ? state["bought_normal"] : null);
            sim.bought_true = ToIntMap(state.ContainsKey("bought_true") ? state["bought_true"] : null);
            sim.true_res_shop_bought = J.Int(state, "true_res_shop_bought");
            sim.normal_res_shop_bought = J.Int(state, "normal_res_shop_bought");
            sim.true_spend = J.Num(state, "true_spend");
            sim.normal_spend = J.Num(state, "normal_spend");
            sim.shortage_events = J.Int(state, "shortage_events");
            sim.max_shortage_streak = J.Num(state, "max_shortage_streak");
            sim.stockout_events = J.Int(state, "stockout_events");
            sim.restock_events = J.Int(state, "restock_events");
            sim.waste_events = J.Int(state, "waste_events");
            var trig = J.Obj(state, "triggers");
            if (trig != null)
            {
                sim.trigger_effect_days = ToIntMap(trig.ContainsKey("effect_building_days") ? trig["effect_building_days"] : null);
                sim.trigger_events = ToIntMap(trig.ContainsKey("event_counts") ? trig["event_counts"] : null);
            }
            var evs = J.Arr(state, "events");
            if (evs != null)
                foreach (var e in evs)
                {
                    var ed = J.Obj(e);
                    if (ed != null && sim.events.Count < 5000) sim.events.Add(ed);
                }
            var dsIn = J.Obj(state, "day_stats");
            var ds = new Dictionary<string, object>
            {
                ["gross_res"] = 0.0, ["gross_shop"] = 0.0, ["spend"] = 0.0, ["refund"] = 0.0,
                ["prod"] = 0.0, ["harbor_goods"] = 0.0, ["bakery_refund"] = 0.0,
                ["life"] = 0.0, ["sold"] = 0.0, ["waste"] = 0.0, ["life_short"] = 0.0,
                ["unsold"] = 0.0, ["shortage_seconds"] = 0.0, ["shortage_events"] = 0,
                ["actions"] = 0, ["failed_actions"] = 0, ["wait_can_buy"] = 0.0, ["wait_broke"] = 0.0,
                ["saving_ticks"] = 0, ["idle_ticks"] = 0, ["cooldown_ticks"] = 0, ["observing_ticks"] = 0,
                ["start_funds"] = sim.funds, ["start_stock"] = sim.stock, ["start_pop"] = 0,
                ["start_buildings"] = 0, ["start_area"] = 0, ["wait_ticks"] = 0, ["active_ticks"] = 0,
                ["clicks_build"] = 0, ["plants"] = 0, ["harvests"] = 0, ["restocks"] = 0, ["collects"] = 0,
                ["pending_buildings"] = 0,
                ["prod_by_type"] = new Dictionary<string, double>(), ["sold_by_type"] = new Dictionary<string, double>(),
                ["income_by_type"] = new Dictionary<string, double>(), ["spend_by_type"] = new Dictionary<string, double>(),
                ["bought_normal"] = new Dictionary<string, int>(), ["bought_true"] = new Dictionary<string, int>(),
            };
            if (dsIn != null)
            {
                foreach (var kv in dsIn)
                {
                    if (kv.Key == "prod_by_type" || kv.Key == "sold_by_type" || kv.Key == "income_by_type" || kv.Key == "spend_by_type")
                        ds[kv.Key] = ToDoubleMap(kv.Value);
                    else if (kv.Key == "bought_normal" || kv.Key == "bought_true")
                        ds[kv.Key] = ToIntMap(kv.Value);
                    else if (kv.Value is double dv) ds[kv.Key] = dv;
                    else if (kv.Value is bool bv) ds[kv.Key] = bv;
                    else if (kv.Value is string sv) ds[kv.Key] = sv;
                    else if (kv.Value != null) ds[kv.Key] = CloneObj(kv.Value);
                }
            }
            sim.day_stats = ds;
            var dailyIn = J.Arr(state, "daily");
            sim.daily = new List<Dictionary<string, object>>();
            if (dailyIn != null)
                foreach (var row in dailyIn)
                {
                    var rd = J.Obj(row);
                    if (rd != null) sim.daily.Add(rd);
                }
            sim.occ = new int[sim.w * sim.h];
            sim.road_at = new int[sim.w * sim.h];
            for (int i = 0; i < sim.occ.Length; i++) { sim.occ[i] = -1; sim.road_at[i] = -1; }
            sim.inRoot = new bool[sim.w * sim.h];
            sim.buildings = new List<ER3Building>();
            sim.by_uid = new Dictionary<int, ER3Building>();
            sim.pending = new List<KeyValuePair<double, int>>();
            sim.fountain = null;
            var bIn = J.Arr(state, "buildings");
            if (bIn != null)
            {
                foreach (var o in bIn)
                {
                    var bd = J.Obj(o);
                    if (bd == null) continue;
                    string bid = J.Str(bd, "bid");
                    var def = sim.config.byId[bid];
                    int rot = J.Int(bd, "rot", 0) & 1;
                    Footprint(def, rot, out int fw, out int fh);
                    var b = new ER3Building
                    {
                        uid = J.Int(bd, "uid"), bid = bid, d = def, rot = rot,
                        x = J.Int(bd, "x"), y = J.Int(bd, "y"), w = fw, h = fh,
                        paid = J.Num(bd, "paid"), state = J.Int(bd, "state", 1),
                        finish_at = J.Num(bd, "finish_at", sim.t), crop = J.Str(bd, "crop"),
                        is_gift = J.Bool(bd, "is_gift"), is_true = J.Bool(bd, "is_true"),
                        is_road = def.cat == "road",
                    };
                    b.down_until = J.Num(bd, "down_until", -1.0);
                    b.next_yield = J.NumOrNull(bd, "next_yield");
                    b.stocked_out = J.Bool(bd, "stocked_out");
                    b.restock_at = J.Num(bd, "restock_at", -1.0);
                    b.shortage_t = J.Num(bd, "shortage_t");
                    b.shortage_active = J.Bool(bd, "shortage_active");
                    b.moved_at = J.Num(bd, "moved_at", -1.0);
                    b.income_total = J.Num(bd, "income_total");
                    b.day_income = J.Num(bd, "day_income");
                    var mr = sim.ManualRules;
                    bool hasStageFields = bd.ContainsKey("build_stage") || bd.ContainsKey("build_stages");
                    b.build_stages = bd.ContainsKey("build_stages") ? J.Int(bd, "build_stages", 0) : mr.StagesFor(bid, fw * fh);
                    if (b.build_stages <= 0 && !bd.ContainsKey("build_stages")) b.build_stages = mr.StagesFor(bid, fw * fh);
                    b.build_stage = bd.ContainsKey("build_stage") ? J.Int(bd, "build_stage", 0) : b.build_stages;
                    b.stage_until = J.Num(bd, "stage_until", 0.0);
                    b.crop_phase = J.Int(bd, "crop_phase", 0);
                    b.ripe_at = J.Num(bd, "ripe_at", 0.0);
                    b.shop_phase = J.Int(bd, "shop_phase", 0);
                    b.lot_goods = J.Num(bd, "lot_goods", 0.0);
                    b.open_at = J.Num(bd, "open_at", 0.0);
                    b.pending_income = J.Num(bd, "pending_income", 0.0);
                    b.next_income_at = bd.ContainsKey("next_income_at")
                        ? J.Num(bd, "next_income_at", 0.0) : sim.t + mr.residence_cycle_sec;
                    bool legacyReady = bd.ContainsKey("income_ready") && J.Bool(bd, "income_ready");
                    b.pending_cycles = bd.ContainsKey("pending_cycles") ? J.Int(bd, "pending_cycles", 0)
                        : (b.d.cat == "residence" && (legacyReady || b.pending_income > EPS) ? 1 : 0);
                    if (b.pending_cycles < 0) b.pending_cycles = 0;
                    b.income_ready = b.pending_cycles > 0;
                    sim.buildings.Add(b);
                    sim.by_uid[b.uid] = b;
                    sim.SetCells(b, b.uid);
                    if (b.is_road) sim.RegisterRoad(b, b.uid);
                    if (b.bid == "fountain") sim.fountain = b;
                    if (b.state == 0 && !b.is_road)
                    {
                        bool stagedCat = b.d.cat == "residence" || b.d.cat == "commerce";
                        if (sim.manual && stagedCat)
                        {
                            if (!hasStageFields)
                            {
                                // 旧自动存档的未完工建筑在手动模式下直接完工兼容
                                b.state = 1;
                                b.finish_at = sim.t;
                                b.build_stage = b.build_stages;
                                if (b.d.cat == "residence") b.next_income_at = sim.t + mr.residence_cycle_sec;
                            }
                            // 手动存档的施工中建筑保留阶段进度，不进入自动 pending
                        }
                        else
                        {
                            sim.pending.Add(new KeyValuePair<double, int>(b.finish_at, b.uid));
                        }
                    }
                }
            }
            sim.HeapifyPending();
            sim.dirty = true;
            sim.dirty_routes = true;
            sim.min_entry = sim.CalcMinEntry();
            if (state.ContainsKey("r12")) sim.RestoreR12State(state["r12"]);
            if (state.ContainsKey("progression"))
            {
                sim.RestoreProgressionState(J.Obj(state, "progression"));
                sim.RestoreDrops(state.ContainsKey("drops") ? state["drops"] : null, J.Int(state, "next_drop_id", 1));
            }
            else if (sim.Prog != null)
            {
                sim.MigrateLegacyProgression();
            }
            sim.stats_actions = ToIntMap(state.ContainsKey("stats_actions") ? state["stats_actions"] : null);
            sim.Recompute();
            if (sim.comboDiscoveredMissing)
            {
                // 旧存档将当前生效组合视为已发现，避免读档后重复首成演出
                foreach (var inst in sim.combo_instances) sim.combo_discovered.Add((string)inst["combo"]);
                sim.comboDiscoveredMissing = false;
            }
            if (sim.fountain != null) sim.min_entry = sim.CalcMinEntry();
            return sim;
        }
    }
}
