using System;
using System.Collections.Generic;

namespace EconomyR3
{
    public class ER3ComboDef
    {
        public string id, name, desc, effect;
        public string[] members = new string[0];
        public Dictionary<string, double> rewards = new Dictionary<string, double>();
    }

    // R12.1 data-driven rules (M1-C combos, M2-C road service range, M3 data overrides, M4-C move fee).
    public class ER3R12Rules
    {
        public string version = "R12.1";
        public int m1_cdist = 12;
        public string m1_stack = "independent_cap";
        public double m2_range = 20.0, m2_halflife = 10.0;
        public int m4_free_per_day = 1;
        public double m4_fee = 0.05;
        public bool rebate_once_per_combo = true;
        public List<ER3ComboDef> combos = new List<ER3ComboDef>();
        public Dictionary<string, ER3ComboDef> comboById = new Dictionary<string, ER3ComboDef>();
        public Dictionary<string, Dictionary<string, double>> overrides = new Dictionary<string, Dictionary<string, double>>();

        public double Decay(int dist)
        {
            if (dist <= 1) return 1.0;
            if (m2_halflife <= 0) return 1.0;
            return Math.Pow(0.5, (dist - 1.0) / m2_halflife);
        }

        public static ER3R12Rules FromJson(string json)
        {
            var root = J.Obj(ER3Json.Parse(json));
            if (root == null) throw new FormatException("r12_rules: root is not an object");
            var r = new ER3R12Rules();
            r.version = J.Str(root, "version", r.version);
            var m1 = J.Obj(root, "m1");
            if (m1 != null)
            {
                r.m1_cdist = J.Int(m1, "c_dist", r.m1_cdist);
                r.m1_stack = J.Str(m1, "stack_mode", r.m1_stack);
            }
            var m2 = J.Obj(root, "m2");
            if (m2 != null)
            {
                r.m2_range = J.Num(m2, "range", r.m2_range);
                r.m2_halflife = J.Num(m2, "halflife", r.m2_halflife);
            }
            var m4 = J.Obj(root, "m4");
            if (m4 != null)
            {
                r.m4_free_per_day = J.Int(m4, "free_per_day", r.m4_free_per_day);
                r.m4_fee = J.Num(m4, "fee_after_quota", r.m4_fee);
            }
            r.rebate_once_per_combo = J.Bool(root, "rebate_once_per_combo", true);
            var ov = J.Obj(root, "overrides");
            if (ov != null)
            {
                foreach (var kv in ov)
                {
                    var fields = J.Obj(kv.Value);
                    if (fields == null) continue;
                    var m = new Dictionary<string, double>();
                    foreach (var f in fields) m[f.Key] = J.Num(f.Value);
                    r.overrides[kv.Key] = m;
                }
            }
            var arr = J.Arr(root, "combos");
            if (arr != null)
            {
                foreach (var o in arr)
                {
                    var d = J.Obj(o);
                    if (d == null) continue;
                    var c = new ER3ComboDef
                    {
                        id = J.Str(d, "id"), name = J.Str(d, "name"),
                        desc = J.Str(d, "desc", ""), effect = J.Str(d, "effect", ""),
                    };
                    var mem = J.Arr(d, "members");
                    if (mem != null)
                    {
                        c.members = new string[mem.Count];
                        for (int i = 0; i < mem.Count; i++) c.members[i] = mem[i] as string;
                    }
                    var rew = J.Obj(d, "rewards");
                    if (rew != null) foreach (var kv in rew) c.rewards[kv.Key] = J.Num(kv.Value);
                    r.combos.Add(c);
                    r.comboById[c.id] = c;
                }
            }
            if (r.combos.Count == 0) throw new FormatException("r12_rules: no combos");
            return r;
        }

        public void ApplyOverrides(ER3Config config)
        {
            if (config == null) return;
            foreach (var kv in overrides)
            {
                if (!config.byId.TryGetValue(kv.Key, out var d)) throw new FormatException("r12 override unknown building: " + kv.Key);
                foreach (var f in kv.Value)
                {
                    switch (f.Key)
                    {
                        case "cost":
                            d.cost = f.Value;
                            if (d.true_eligible) d.cost_ng = (int)Math.Floor(d.cost * config.rules.ng_mult + 0.5);
                            break;
                        case "coast_pop": d.coast_pop = f.Value; break;
                        case "income": d.income = f.Value; break;
                        case "price": d.price = f.Value; break;
                        case "sales": d.sales = f.Value; break;
                        default: throw new FormatException("r12 override unknown field: " + f.Key);
                    }
                }
            }
        }
    }
}
