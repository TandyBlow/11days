using System;
using System.Collections.Generic;

namespace EconomyR3
{
    // Stable queryable/subscribable UI data interface over the running engine (EconomyUIContract.md).
    public static class EconomyR3Api
    {
        public static event Action StateChanged;
        public static event Action Ticked;
        public static event Action<int> DaySettled;
        public static event Action<int> SelectionChanged;

        public static ER3Engine Engine => EconomyR3Runtime.Instance != null ? EconomyR3Runtime.Instance.engine : null;
        public static ER3Config Config => EconomyR3Runtime.Instance != null ? EconomyR3Runtime.Instance.config : (EconomyR3Mode.Enabled ? EconomyR3Mode.Config : null);
        public static bool Available => Engine != null;

        internal static void RaiseStateChanged() { try { StateChanged?.Invoke(); } catch (Exception e) { UnityEngine.Debug.LogException(e); } }
        internal static void RaiseTicked() { Ticked?.Invoke(); }
        internal static void RaiseDaySettled(int day) { DaySettled?.Invoke(day); }
        public static void RaiseSelection(int uid) { SelectionChanged?.Invoke(uid); }

        public static double DayElapsedSeconds(ER3Engine e)
        {
            int dayTicks = (int)e.rules.day_seconds;
            return Math.Max(0, e.t - (e.day - 1) * dayTicks);
        }

        public static Dictionary<string, object> Snapshot()
        {
            var e = Engine;
            var rt = EconomyR3Runtime.Instance;
            var snap = new Dictionary<string, object>();
            if (e == null) { snap["available"] = false; return snap; }
            e.EnsureComputed();
            int dayTicks = (int)e.rules.day_seconds;
            double local = DayElapsedSeconds(e);
            double elapsedMin = local / 60.0;
            var ds = e.day_stats;
            double grossRes = DsNum(ds, "gross_res"), grossShop = DsNum(ds, "gross_shop");
            double prodPs = 0, lifePs = 0, salesPs = 0, demandPs = 0, incomePs = 0, shopIncomePs = 0;
            var perBuilding = new List<object>();
            foreach (var b in e.active_prod)
            {
                if (b.b.cycle > 0) prodPs += b.b.yield / b.b.cycle;
            }
            foreach (var b in e.active_res)
            {
                incomePs += b.b.income_ps;
                lifePs += b.b.life_ps;
                demandPs += b.b.demand_ps;
                prodPs += b.b.goods_ps;
                perBuilding.Add(new Dictionary<string, object>
                {
                    ["uid"] = b.uid, ["bid"] = b.bid, ["is_true"] = b.is_true, ["cat"] = b.d.cat,
                    ["income_per_min"] = Math.Round(b.b.income_ps * 60.0, 3), ["day_income"] = Math.Round(b.day_income, 3),
                    ["shortage_active"] = b.shortage_active, ["accessible"] = b.accessible,
                });
            }
            foreach (var b in e.active_shop)
            {
                shopIncomePs += b.b.sales_ps * b.b.price;
                salesPs += b.b.sales_ps;
                perBuilding.Add(new Dictionary<string, object>
                {
                    ["uid"] = b.uid, ["bid"] = b.bid, ["is_true"] = b.is_true, ["cat"] = b.d.cat,
                    ["sales_per_min"] = Math.Round(b.b.sales_ps * 60.0, 3), ["price"] = Math.Round(b.b.price, 4),
                    ["income_per_min"] = Math.Round(b.b.sales_ps * b.b.price * 60.0, 3), ["day_income"] = Math.Round(b.day_income, 3),
                    ["stocked_out"] = b.stocked_out, ["accessible"] = b.accessible,
                });
            }
            double effLocal = Math.Max(local, 1e-9);
            snap["available"] = true;
            snap["day"] = e.day;
            snap["days"] = e.rules.days;
            snap["playthrough"] = e.ng ? 2 : 1;
            snap["is_new_game_plus"] = e.ng;
            snap["day_seconds"] = e.rules.day_seconds;
            snap["day_elapsed"] = local;
            snap["day_time_remaining"] = rt != null ? rt.DayTimeRemaining : Math.Max(0f, (float)(e.rules.day_seconds - local));
            snap["local_time"] = local;
            snap["is_night"] = e.rules.night_seconds > 0 && local >= dayTicks - e.rules.night_seconds;
            snap["funds"] = Math.Round(e.funds, 4);
            snap["stock"] = Math.Round(e.stock, 4);
            snap["cap"] = e.cap;
            snap["pop"] = e.TotalPop();
            snap["prod_per_min"] = Math.Round(prodPs * 60.0, 3);
            snap["consume_per_min"] = Math.Round(lifePs * 60.0, 3);
            snap["sales_per_min"] = Math.Round(salesPs * 60.0, 3);
            snap["demand_per_min"] = Math.Round(demandPs * 60.0, 3);
            snap["income_per_min"] = Math.Round(incomePs * 60.0, 3);
            snap["shop_income_per_min"] = Math.Round(shopIncomePs * 60.0, 3);
            snap["today_gross_res"] = Math.Round(grossRes, 3);
            snap["today_gross_shop"] = Math.Round(grossShop, 3);
            snap["today_income_per_min"] = Math.Round((grossRes + grossShop) / effLocal * 60.0, 3);
            snap["today_spend"] = Math.Round(DsNum(ds, "spend"), 3);
            snap["buildings"] = e.buildings.Count;
            snap["softlock"] = e.DiagnoseSoftlock();
            snap["per_building_income"] = perBuilding;
            snap["warnings"] = WarningsObjects();
            snap["unlocked"] = UnlockedIds(e);
            snap["tick"] = e.t;
            snap["xp"] = Math.Round(e.xp, 4);
            snap["level"] = e.Level;
            snap["max_level"] = e.MaxLevel;
            snap["xp_level_start"] = e.XpForLevel(e.Level);
            snap["xp_level_next"] = e.Level < e.MaxLevel ? e.XpForLevel(e.Level + 1) : e.XpForLevel(e.Level);
            snap["pending_drops"] = e.PendingDropCount;
            snap["pending_funds"] = Math.Round(e.PendingAmount("funds"), 4);
            snap["pending_goods"] = Math.Round(e.PendingAmount("goods"), 4);
            snap["pending_xp"] = Math.Round(e.PendingAmount("xp"), 4);
            snap["progression_version"] = e.progression_version;
            return snap;
        }

        public static List<Dictionary<string, object>> ProgressionSummary()
        {
            var e = Engine;
            return e != null ? e.ProgressionSummary() : new List<Dictionary<string, object>>();
        }

        public static string RequirementText(string bid)
        {
            var e = Engine;
            return e != null ? e.RequirementText(bid) : "";
        }

        static double DsNum(Dictionary<string, object> ds, string k)
        {
            if (ds == null || !ds.TryGetValue(k, out object v) || v == null) return 0;
            return J.Num(v);
        }

        public static List<string> UnlockedIds(ER3Engine e)
        {
            var l = new List<string>();
            foreach (var d in e.config.buildings)
                if (e.Unlocked(d.id) && !d.gift) l.Add(d.id);
            foreach (var d in e.config.decorations)
                if (e.Unlocked(d.id) && !d.gift) l.Add(d.id);
            return l;
        }

        public static string LockReason(ER3BuildingDef d, bool ng)
        {
            if (d.gift) return "赠送，不可建造";
            if (d.ng_only && !ng) return "尚未解锁";
            return "第 " + d.day + " 日解锁";
        }

        public static List<object> BuildableList()
        {
            var e = Engine;
            var l = new List<object>();
            if (e == null) return l;
            foreach (var d in e.config.buildings) AddBuildableRow(l, e, d);
            foreach (var d in e.config.decorations) AddBuildableRow(l, e, d);
            return l;
        }

        static void AddBuildableRow(List<object> l, ER3Engine e, ER3BuildingDef d)
        {
            if (d.gift) return;
            bool unlocked = e.Unlocked(d.id);
            double? trueCost = e.TrueAllowed(d.id) ? e.UnitCost(d.id, true) : null;
            string lockReason = unlocked ? null : (e.Prog != null ? e.LockReason(d) : LockReason(d, e.ng));
            var req = e.Prog != null ? e.Prog.UnlockFor(d.id) : null;
            l.Add(new Dictionary<string, object>
            {
                ["id"] = d.id, ["name"] = d.name, ["cat"] = d.cat, ["w"] = d.w, ["h"] = d.h,
                ["cost"] = d.cost, ["cost_true"] = trueCost,
                ["unlock_day"] = d.day, ["ng_only"] = d.ng_only,
                ["unlock_level"] = req != null ? req.level : (e.Prog != null ? 1 : 0),
                ["unlock_quests"] = req != null ? new List<string>(req.quests) : new List<string>(),
                ["unlock_rule"] = e.Prog != null ? e.RequirementText(d.id) : ("第 " + d.day + " 日解锁"),
                ["unlocked"] = unlocked,
                ["lock_reason"] = lockReason,
                ["affordable"] = unlocked && e.funds + ER3Engine.EPS >= d.cost,
                ["true_affordable"] = trueCost.HasValue && e.funds + ER3Engine.EPS >= trueCost.Value,
                ["true_eligible"] = d.true_eligible,
                ["effect_text"] = EconomyR3Text.ListEffect(d),
            });
        }

        public static List<object> WarningsObjects()
        {
            var e = Engine;
            var l = new List<object>();
            if (e == null) return l;
            foreach (var b in e.buildings)
            {
                if (b.state != 1) continue;
                if (b.d.cat == "residence" && b.shortage_active)
                    l.Add(new Dictionary<string, object> { ["kind"] = "food_shortage", ["uid"] = b.uid, ["bid"] = b.bid, ["text"] = b.d.name + "：缺粮减收中" });
                if (b.d.cat == "commerce" && b.stocked_out)
                    l.Add(new Dictionary<string, object> { ["kind"] = "stockout", ["uid"] = b.uid, ["bid"] = b.bid, ["text"] = b.d.name + "：缺货等待补货" });
                if ((b.d.cat == "residence" || b.d.cat == "commerce") && !b.accessible)
                    l.Add(new Dictionary<string, object> { ["kind"] = "no_road", ["uid"] = b.uid, ["bid"] = b.bid, ["text"] = b.d.name + "：未接入喷泉路网" });
                if (b.is_road && !b.accessible)
                    l.Add(new Dictionary<string, object> { ["kind"] = "road_unconnected", ["uid"] = b.uid, ["bid"] = b.bid, ["text"] = "道路(" + b.x + "," + b.y + ")：未连通喷泉" });
            }
            if (e.stock >= e.cap - 1e-6)
                l.Add(new Dictionary<string, object> { ["kind"] = "overflow", ["uid"] = 0, ["bid"] = "", ["text"] = "库存已满：" + Math.Round(e.stock, 2) + "/" + e.cap });
            return l;
        }

        public static Dictionary<string, object> BuildingDetail(int uid)
        {
            return BuildingDetail(Engine, uid);
        }

        public static Dictionary<string, object> BuildingDetail(ER3Engine e, int uid)
        {
            if (e == null) return null;
            e.EnsureComputed();
            var res = e.ExplainBuilding(uid);
            if (res == null) return null;
            if (!e.by_uid.TryGetValue(uid, out var b)) return res;
            res["source_names"] = SourceNames(e, b);
            res["legacy_type"] = (int)EconomyR3Tools_TypeOf(b);
            res["cat_name"] = EconomyR3Text.CatName(b.d.cat);
            res["effect_text"] = EconomyR3Text.ListEffect(b.d);
            res["defense_integration"] = EconomyR3Text.DefenseIntegration(b.d);
            res["remaining_construct"] = b.state == 0 ? Math.Max(0.0, b.finish_at - e.t) : 0.0;
            res["is_placeholder"] = IsPlaceholder(e, b);
            res["crops"] = CropList(e);
            var st = e.StatusOf(uid);
            res["status_code"] = st["code"]; res["status_text"] = st["label"];
            res["status_detail"] = st["detail"]; res["status_problem"] = st["problem"];
            res["combos_active"] = e.ActiveCombosFor(uid);
            res["combo_options"] = e.ComboOptionsFor(uid);
            res["stock"] = Math.Round(e.stock, 2); res["cap_total"] = e.cap;
            res["stock_ok"] = e.stock > ER3Engine.EPS;
            res["move_fee_next"] = Math.Round(e.NextMoveFee(uid), 2);
            res["free_moves_left"] = e.FreeMovesLeft;
            res["service_list"] = ServiceList(e, b);
            if (b.d.cat == "commerce")
            {
                int cust = 0; double custPop = 0;
                // actual customer network: count residences whose routes include this shop
                foreach (var kv in e.routes)
                {
                    if (!e.by_uid.TryGetValue(kv.Key, out var r) || r.state != 1 || !r.accessible) continue;
                    foreach (var pair in kv.Value)
                    {
                        if (pair[1] == b.uid)
                        {
                            cust++;
                            custPop += r.b.pop;
                            break;
                        }
                    }
                }
                res["customer_residences"] = cust;
                res["customer_population"] = (int)Math.Floor(custPop + 1e-9);
                res["actual_sales_per_min"] = Math.Round(b.b.sales_ps * 60.0 * (b.stocked_out ? 0.0 : 1.0), 3);
                res["potential_sales_per_min"] = Math.Round(b.d.sales * Math.Max(1.0, b.b.night_mult) , 3);
            }
            if (b.d.cat == "residence")
            {
                res["pop_breakdown_named"] = PopBreakdown(e, b);
            }
            return res;
        }

        static List<object> ServiceList(ER3Engine e, ER3Building b)
        {
            var l = new List<object>();
            if (b.d.cat == "residence")
            {
                if (e.routes.TryGetValue(b.uid, out var rl) && rl != null)
                    foreach (var it in rl)
                        if (e.by_uid.TryGetValue(it[1], out var s))
                            l.Add(new Dictionary<string, object> { ["uid"] = s.uid, ["bid"] = s.bid, ["name"] = s.d.name, ["dist"] = it[0] });
            }
            else if (b.d.cat == "commerce")
            {
                foreach (var kv in e.routes)
                {
                    if (!e.by_uid.TryGetValue(kv.Key, out var r) || r.state != 1 || !r.accessible) continue;
                    foreach (var it in kv.Value)
                        if (it[1] == b.uid)
                        {
                            l.Add(new Dictionary<string, object> { ["uid"] = r.uid, ["bid"] = r.bid, ["name"] = r.d.name, ["dist"] = it[0], ["pop"] = (int)r.b.pop });
                            break;
                        }
                }
                l.Sort((x, y) => J.Int(J.Obj(x), "dist").CompareTo(J.Int(J.Obj(y), "dist")));
            }
            return l;
        }

        static List<object> PopBreakdown(ER3Engine e, ER3Building b)
        {
            var l = new List<object>();
            foreach (var kv in b.b.breakdown_pop)
                l.Add(new Dictionary<string, object> { ["key"] = kv.Key, ["value"] = Math.Round(kv.Value, 3) });
            l.Add(new Dictionary<string, object> { ["key"] = "total", ["value"] = (int)b.b.pop });
            return l;
        }

        static List<object> SourceNames(ER3Engine e, ER3Building b)
        {
            var l = new List<object>();
            foreach (var s in b.sources)
            {
                e.by_uid.TryGetValue(s.uid, out var src);
                l.Add(new Dictionary<string, object>
                {
                    ["key"] = s.key, ["uid"] = s.uid, ["bid"] = src != null ? src.bid : s.bid,
                    ["name"] = src != null ? src.d.name : s.bid, ["value"] = Math.Round(s.value, 5),
                    ["pos"] = src != null ? src.x + "," + src.y : "",
                });
            }
            return l;
        }

        static List<object> CropList(ER3Engine e)
        {
            var l = new List<object>();
            foreach (var c in e.config.crops)
                l.Add(new Dictionary<string, object> { ["id"] = c.id, ["name"] = c.name, ["cycle"] = c.cycle, ["yield"] = c.yield });
            return l;
        }

        static bool IsPlaceholder(ER3Engine e, ER3Building b)
        {
            if (EconomyR3Mode.Database == null) return false;
            foreach (var d in EconomyR3Mode.Database.allBuildings)
                if (d != null && d.name == b.bid && d.prefab != null)
                    return d.prefab.GetComponent<EconomyR3PlaceholderMarker>() != null;
            return false;
        }

        // Compat building type enum value without referencing UnityEnums here.
        static int EconomyR3Tools_TypeOf(ER3Building b)
        {
            switch (b.d.cat)
            {
                case "residence": return (int)BuildingType.Residential;
                case "commerce": return (int)BuildingType.Commercial;
                case "production": return (int)BuildingType.Farmland;
                case "road": return (int)BuildingType.Road;
                default: return (int)BuildingType.Decoration;
            }
        }

        public static Dictionary<string, object> RoadInspection()
        {
            var e = Engine;
            return e != null ? e.RoadInspection() : null;
        }

        public static Dictionary<string, object> PreviewPlace(string bid, int x, int y, int rot = 0, bool isTrue = false)
        {
            var e = Engine;
            return e != null ? e.PreviewPlace(bid, x, y, rot, isTrue) : null;
        }

        public static Dictionary<string, object> PreviewMove(int uid, int x, int y, int rot = -1)
        {
            var e = Engine;
            return e != null ? e.PreviewMove(uid, x, y, rot) : null;
        }

        public static Dictionary<string, object> Day10Snapshot()
        {
            var rt = EconomyR3Runtime.Instance;
            return rt != null ? rt.BuildDay10Snapshot() : new Dictionary<string, object>();
        }
    }
}
