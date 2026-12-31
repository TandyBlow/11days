using System;
using System.Collections.Generic;

namespace EconomyR3
{
    public class ER3Rules
    {
        public double initial_funds = 600, initial_goods = 50, base_cap = 300, fountain_cap = 100, market_cap = 200;
        public double life_per_min = 0.2, shop_per_min = 0.5, shortage_seconds = 20, shortage_income_mult = 0.5;
        public double refund = 0.7, road_refund = 1.0, order_interval = 5, build_time = 5, stall_build_time = 1;
        public double move_downtime = 5, restock_wait = 2, day_seconds = 120, night_seconds = 40;
        public int days = 9, coast_range = 6, near_range = 8;
        public double ng_mult = 1.15, dt = 1.0, fountain_water_dmg = 25, fountain_water_rate = 2;
        public bool require_fountain_root = true, adjacent_shared_edge = true, ranch_require_road = true;
        public double[] scenery_curve = { 1.0, 0.6, 0.3, 0.0 };
        public double scenery_radius_mult = 1.0, scenery_diversity_bonus = 0.05, scenery_diversity_cap = 0.30, scenery_diversity_range = 10.0;
        public bool pottery_requires_accessible = true;

        public static ER3Rules FromJson(Dictionary<string, object> d)
        {
            var r = new ER3Rules();
            if (d == null) return r;
            r.initial_funds = J.Num(d, "initial_funds", r.initial_funds);
            r.initial_goods = J.Num(d, "initial_goods", r.initial_goods);
            r.base_cap = J.Num(d, "base_cap", r.base_cap);
            r.fountain_cap = J.Num(d, "fountain_cap", r.fountain_cap);
            r.market_cap = J.Num(d, "market_cap", r.market_cap);
            r.life_per_min = J.Num(d, "life_per_min", r.life_per_min);
            r.shop_per_min = J.Num(d, "shop_per_min", r.shop_per_min);
            r.shortage_seconds = J.Num(d, "shortage_seconds", r.shortage_seconds);
            r.shortage_income_mult = J.Num(d, "shortage_income_mult", r.shortage_income_mult);
            r.refund = J.Num(d, "refund", r.refund);
            r.road_refund = J.Num(d, "road_refund", r.road_refund);
            r.order_interval = J.Num(d, "order_interval", r.order_interval);
            r.build_time = J.Num(d, "build_time", r.build_time);
            r.stall_build_time = J.Num(d, "stall_build_time", r.stall_build_time);
            r.move_downtime = J.Num(d, "move_downtime", r.move_downtime);
            r.restock_wait = J.Num(d, "restock_wait", r.restock_wait);
            r.day_seconds = J.Num(d, "day_seconds", r.day_seconds);
            r.days = J.Int(d, "days", r.days);
            r.night_seconds = J.Num(d, "night_seconds", r.night_seconds);
            r.coast_range = J.Int(d, "coast_range", r.coast_range);
            r.near_range = J.Int(d, "near_range", r.near_range);
            r.ng_mult = J.Num(d, "ng_mult", r.ng_mult);
            r.dt = J.Num(d, "dt", r.dt);
            r.fountain_water_dmg = J.Num(d, "fountain_water_dmg", r.fountain_water_dmg);
            r.fountain_water_rate = J.Num(d, "fountain_water_rate", r.fountain_water_rate);
            r.require_fountain_root = J.Bool(d, "require_fountain_root", r.require_fountain_root);
            r.adjacent_shared_edge = J.Bool(d, "adjacent_shared_edge", r.adjacent_shared_edge);
            r.ranch_require_road = J.Bool(d, "ranch_require_road", r.ranch_require_road);
            r.scenery_radius_mult = J.Num(d, "scenery_radius_mult", r.scenery_radius_mult);
            r.scenery_diversity_bonus = J.Num(d, "scenery_diversity_bonus", r.scenery_diversity_bonus);
            r.scenery_diversity_cap = J.Num(d, "scenery_diversity_cap", r.scenery_diversity_cap);
            r.scenery_diversity_range = J.Num(d, "scenery_diversity_range", r.scenery_diversity_range);
            r.pottery_requires_accessible = J.Bool(d, "pottery_requires_accessible", r.pottery_requires_accessible);
            var curve = J.Arr(d, "scenery_curve");
            if (curve != null)
            {
                r.scenery_curve = new double[curve.Count];
                for (int i = 0; i < curve.Count; i++) r.scenery_curve[i] = J.Num(curve[i]);
            }
            return r;
        }
    }

    public class ER3CropDef
    {
        public string id, name;
        public double cycle, yield;
    }

    public class ER3BuildingDef
    {
        public string id, name, cat, crop, tower_text;
        public string[] adj_shop_types = new string[0];
        public int day, w, h, defense_range, limit;
        public int tower_dur, tower_dmg, tower_range;
        public double cost, cost_ng, tower_interval;
        public bool true_eligible;
        // placements needs
        public int pop;
        public double income, price, sales, dist, cycle, out_, first_cycle, scenery_value, scenery_radius, radius;
        public double coast_income, coast_goods, shortage_penalty, coast_pop;
        public double scenery_type_bonus, scenery_type_cap, scenery_type_range;
        public double row_adj_bonus, row_adj_cap, villa_scenery_bonus, villa_scenery_cap;
        public double apt_bonus_pop, apt_range, bakery_range, bakery_refund_per;
        public double fish_range, fish_price_bonus, flower_range, flower_income_bonus;
        public double cafe_scenery_bonus, cafe_scenery_cap, pottery_bonus, pottery_cap, pottery_range;
        public double rest_coast_price, rest_scenery_min, rest_sales_bonus;
        public double well_bonus, clinic_life_discount, market_demand_bonus, clock_bonus, lookout_dist_bonus;
        public double adj_res_income, adj_shop_price, bench_demand_bonus, lamp_night_sales;
        public double cap_bonus, island_income_bonus, ranch_bonus, ranch_cap, ranch_range;
        public bool ng_only, gift, no_life, shallow_ok, fast_build, move_no_downtime, restock_no_wait;
        public bool swap_footprint, no_tower;

        public static ER3BuildingDef FromJson(Dictionary<string, object> d)
        {
            var b = new ER3BuildingDef();
            b.id = J.Str(d, "id");
            b.name = J.Str(d, "name", b.id);
            b.cat = J.Str(d, "cat");
            b.day = J.Int(d, "day", 1);
            b.w = J.Int(d, "w", 1);
            b.h = J.Int(d, "h", 1);
            b.cost = J.Num(d, "cost");
            b.cost_ng = J.Num(d, "cost_ng", b.cost);
            b.true_eligible = J.Bool(d, "true_eligible");
            b.defense_range = J.Int(d, "defense_range");
            b.crop = J.Str(d, "crop", "");
            var ast = J.Arr(d, "adj_shop_types");
            if (ast != null)
            {
                b.adj_shop_types = new string[ast.Count];
                for (int i = 0; i < ast.Count; i++) b.adj_shop_types[i] = ast[i] as string;
            }
            b.pop = J.Int(d, "pop");
            b.income = J.Num(d, "income");
            b.price = J.Num(d, "price");
            b.sales = J.Num(d, "sales");
            b.dist = J.Num(d, "dist");
            b.cycle = J.Num(d, "cycle");
            b.out_ = J.Num(d, "out");
            b.first_cycle = J.Num(d, "first_cycle");
            b.scenery_value = J.Num(d, "scenery_value");
            b.scenery_radius = J.Num(d, "scenery_radius");
            b.radius = J.Num(d, "radius");
            b.coast_income = J.Num(d, "coast_income");
            b.coast_goods = J.Num(d, "coast_goods");
            b.shortage_penalty = J.Num(d, "shortage_penalty");
            b.coast_pop = J.Num(d, "coast_pop");
            b.scenery_type_bonus = J.Num(d, "scenery_type_bonus");
            b.scenery_type_cap = J.Num(d, "scenery_type_cap");
            b.scenery_type_range = J.Num(d, "scenery_type_range");
            b.row_adj_bonus = J.Num(d, "row_adj_bonus");
            b.row_adj_cap = J.Num(d, "row_adj_cap");
            b.villa_scenery_bonus = J.Num(d, "villa_scenery_bonus");
            b.villa_scenery_cap = J.Num(d, "villa_scenery_cap");
            b.apt_bonus_pop = J.Num(d, "apt_bonus_pop");
            b.apt_range = J.Num(d, "apt_range");
            b.bakery_range = J.Num(d, "bakery_range");
            b.bakery_refund_per = J.Num(d, "bakery_refund_per");
            b.fish_range = J.Num(d, "fish_range");
            b.fish_price_bonus = J.Num(d, "fish_price_bonus");
            b.flower_range = J.Num(d, "flower_range");
            b.flower_income_bonus = J.Num(d, "flower_income_bonus");
            b.cafe_scenery_bonus = J.Num(d, "cafe_scenery_bonus");
            b.cafe_scenery_cap = J.Num(d, "cafe_scenery_cap");
            b.pottery_bonus = J.Num(d, "pottery_bonus");
            b.pottery_cap = J.Num(d, "pottery_cap");
            b.pottery_range = J.Num(d, "pottery_range");
            b.rest_coast_price = J.Num(d, "rest_coast_price");
            b.rest_scenery_min = J.Num(d, "rest_scenery_min");
            b.rest_sales_bonus = J.Num(d, "rest_sales_bonus");
            b.well_bonus = J.Num(d, "well_bonus");
            b.clinic_life_discount = J.Num(d, "clinic_life_discount");
            b.market_demand_bonus = J.Num(d, "market_demand_bonus");
            b.clock_bonus = J.Num(d, "clock_bonus");
            b.lookout_dist_bonus = J.Num(d, "lookout_dist_bonus");
            b.adj_res_income = J.Num(d, "adj_res_income");
            b.adj_shop_price = J.Num(d, "adj_shop_price");
            b.bench_demand_bonus = J.Num(d, "bench_demand_bonus");
            b.lamp_night_sales = J.Num(d, "lamp_night_sales");
            b.cap_bonus = J.Num(d, "cap_bonus");
            b.island_income_bonus = J.Num(d, "island_income_bonus");
            b.ranch_bonus = J.Num(d, "ranch_bonus");
            b.ranch_cap = J.Num(d, "ranch_cap");
            b.ranch_range = J.Num(d, "ranch_range");
            b.limit = J.Int(d, "limit");
            b.ng_only = J.Bool(d, "ng_only");
            b.gift = J.Bool(d, "gift");
            b.no_life = J.Bool(d, "no_life");
            b.shallow_ok = J.Bool(d, "shallow_ok");
            b.fast_build = J.Bool(d, "fast_build");
            b.move_no_downtime = J.Bool(d, "move_no_downtime");
            b.restock_no_wait = J.Bool(d, "restock_no_wait");
            b.swap_footprint = J.Bool(d, "swap_footprint");
            b.no_tower = J.Bool(d, "no_tower");
            b.tower_dur = J.Int(d, "tower_dur");
            b.tower_dmg = J.Int(d, "tower_dmg");
            b.tower_interval = J.Num(d, "tower_interval");
            b.tower_range = J.Int(d, "tower_range");
            b.tower_text = J.Str(d, "tower_text", "");
            return b;
        }
    }

    public class ER3ManualRules
    {
        public bool enabled = false;
        public double stage_anim_sec = 0.45, residence_cycle_sec = 14, shop_open_max_sec = 30;
        public bool residence_accumulate = false;
        // 临时参数：住宅最多累积多少个周期的收益
        public int residence_capacity = 3;
        public double shop_default_restock = 12;
        public List<double[]> stage_area_rules = new List<double[]>
        {
            new[] { 16.0, 2.0 }, new[] { 24.0, 3.0 }, new[] { 36.0, 4.0 }, new[] { 1000000.0, 5.0 },
        };
        public Dictionary<string, int> stages_by_bid = new Dictionary<string, int>();
        public Dictionary<string, double> restock_by_bid = new Dictionary<string, double>
        {
            ["grocery"] = 16, ["bakery"] = 10, ["fish_shop"] = 10, ["flower_shop"] = 8,
            ["cafe"] = 12, ["pottery_shop"] = 10, ["coastal_restaurant"] = 18, ["stall"] = 8,
        };

        public int StagesFor(string bid, int area)
        {
            if (!string.IsNullOrEmpty(bid) && stages_by_bid.TryGetValue(bid, out int s) && s > 0) return s;
            foreach (var r in stage_area_rules)
                if (r != null && r.Length >= 2 && area <= r[0] + 1e-9) return Math.Max(1, (int)Math.Round(r[1]));
            return 5;
        }

        public double RestockFor(string bid)
        {
            if (!string.IsNullOrEmpty(bid) && restock_by_bid.TryGetValue(bid, out double n) && n > 0) return n;
            return shop_default_restock;
        }

        public static ER3ManualRules FromJson(Dictionary<string, object> d)
        {
            var m = new ER3ManualRules();
            if (d == null) return m;
            m.enabled = J.Bool(d, "enabled", m.enabled);
            m.stage_anim_sec = J.Num(d, "stage_anim_sec", m.stage_anim_sec);
            m.residence_cycle_sec = J.Num(d, "residence_cycle_sec", m.residence_cycle_sec);
            m.shop_open_max_sec = J.Num(d, "shop_open_max_sec", m.shop_open_max_sec);
            m.residence_accumulate = J.Bool(d, "residence_accumulate", m.residence_accumulate);
            m.residence_capacity = J.Int(d, "residence_capacity", m.residence_capacity);
            m.shop_default_restock = J.Num(d, "shop_default_restock", m.shop_default_restock);
            var rules = J.Arr(d, "stage_area_rules");
            if (rules != null)
            {
                m.stage_area_rules = new List<double[]>();
                foreach (var o in rules)
                {
                    var pair = J.Arr(o);
                    if (pair != null && pair.Count >= 2)
                        m.stage_area_rules.Add(new[] { J.Num(pair[0]), J.Num(pair[1]) });
                }
                m.stage_area_rules.Sort((a, b) => a[0].CompareTo(b[0]));
            }
            var sb = J.Obj(d, "stages_by_bid");
            if (sb != null) foreach (var kv in sb) m.stages_by_bid[kv.Key] = (int)Math.Round(J.Num(kv.Value));
            var rb = J.Obj(d, "restock_by_bid");
            if (rb != null) foreach (var kv in rb) m.restock_by_bid[kv.Key] = J.Num(kv.Value);
            return m;
        }
    }

    public class ER3Config
    {
        public string schema = "", version = "", versionLabel = "";
        public Dictionary<string, object> source;
        public ER3Rules rules = new ER3Rules();
        public ER3ManualRules manual = new ER3ManualRules();
        public ER3R12Rules r12;
        public ER3ProgressionConfig prog;
        public List<ER3CropDef> crops = new List<ER3CropDef>();
        public Dictionary<string, ER3CropDef> cropById = new Dictionary<string, ER3CropDef>();
        public List<ER3BuildingDef> buildings = new List<ER3BuildingDef>();
        public List<ER3BuildingDef> decorations = new List<ER3BuildingDef>();
        public Dictionary<string, ER3BuildingDef> byId = new Dictionary<string, ER3BuildingDef>();

        public static ER3Config FromJson(string json)
        {
            var root = J.Obj(ER3Json.Parse(json));
            if (root == null) throw new FormatException("config: root is not an object");
            var c = new ER3Config();
            c.schema = J.Str(root, "schema", "");
            c.version = J.Str(root, "version", "");
            c.versionLabel = J.Str(root, "versionLabel", "");
            c.source = J.Obj(root, "source");
            c.rules = ER3Rules.FromJson(J.Obj(root, "rules"));
            c.manual = ER3ManualRules.FromJson(J.Obj(root, "manual"));
            var cr = J.Arr(root, "crops");
            if (cr != null)
            {
                foreach (var o in cr)
                {
                    var d = J.Obj(o);
                    var crop = new ER3CropDef { id = J.Str(d, "id"), name = J.Str(d, "name"), cycle = J.Num(d, "cycle"), yield = J.Num(d, "yield") };
                    c.crops.Add(crop);
                    c.cropById[crop.id] = crop;
                }
            }
            var br = J.Arr(root, "buildings");
            if (br != null)
            {
                foreach (var o in br)
                {
                    var b = ER3BuildingDef.FromJson(J.Obj(o));
                    c.buildings.Add(b);
                    c.byId[b.id] = b;
                }
            }
            return c;
        }

        public List<string> Validate()
        {
            var errs = new List<string>();
            if (buildings.Count != 32) errs.Add("expected 32 buildings, got " + buildings.Count);
            if (cropById.Count != 4) errs.Add("expected 4 crops, got " + cropById.Count);
            if (byId.Count != buildings.Count + decorations.Count) errs.Add("duplicate building ids");
            if (decorations.Count != 0 && decorations.Count != 32) errs.Add("expected 32 decorations, got " + decorations.Count);
            if (crops.Count != cropById.Count) errs.Add("duplicate crop ids");
            foreach (var b in buildings)
            {
                if (b.w <= 0 || b.h <= 0) errs.Add(b.id + ": bad footprint");
                if (b.cat != "road" && b.cost_ng <= 0 && !b.gift) errs.Add(b.id + ": bad cost");
                if (b.true_eligible != (b.cat == "residence" || b.cat == "commerce")) errs.Add(b.id + ": true_eligible mismatch");
                if (!b.true_eligible && Math.Abs(b.cost_ng - b.cost) > 1e-9) errs.Add(b.id + ": non-eligible cost_ng changed");
                if (b.true_eligible && Math.Abs(b.cost_ng - (int)(b.cost * rules.ng_mult + 0.5)) > 1e-9) errs.Add(b.id + ": cost_ng formula mismatch");
            }
            foreach (var b in decorations)
            {
                if (string.IsNullOrEmpty(b.id) || !b.id.StartsWith("r61_", StringComparison.Ordinal)) errs.Add((b.id ?? "") + ": decoration id must start r61_");
                if (b.cat != "scenery") errs.Add(b.id + ": decoration cat must be scenery");
                if (b.w <= 0 || b.h <= 0) errs.Add(b.id + ": bad footprint");
                if (b.cost <= 0) errs.Add(b.id + ": bad cost");
                if (b.day < 1) errs.Add(b.id + ": bad unlock day");
                if (b.true_eligible) errs.Add(b.id + ": decoration true_eligible must be false");
                if (b.no_tower && b.defense_range != 0) errs.Add(b.id + ": decoration defense_range must be 0");
            }
            if (prog != null) errs.AddRange(prog.Validate(this));
            return errs;
        }
    }
}
