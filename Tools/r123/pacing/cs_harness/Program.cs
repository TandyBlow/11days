using System;
using System.Collections.Generic;
using System.IO;
using EconomyR3;

namespace PacingHarness
{
    public static class Program
    {
        static Dictionary<string, object> StateOf(ER3Engine e)
        {
            var blds = new List<object>();
            foreach (var b in e.buildings)
            {
                var bb = new Dictionary<string, object>
                {
                    ["uid"] = b.uid, ["bid"] = b.bid, ["x"] = b.x, ["y"] = b.y, ["w"] = b.w, ["h"] = b.h,
                    ["state"] = b.state, ["finish_at"] = b.finish_at, ["paid"] = b.paid,
                    ["down_until"] = b.down_until, ["accessible"] = b.accessible,
                    ["next_yield"] = b.next_yield.HasValue ? (object)b.next_yield.Value : null,
                    ["shortage_t"] = b.shortage_t, ["shortage_active"] = b.shortage_active,
                    ["build_stage"] = b.build_stage, ["build_stages"] = b.build_stages, ["stage_until"] = b.stage_until,
                    ["crop"] = b.crop ?? "", ["crop_phase"] = b.crop_phase, ["ripe_at"] = b.ripe_at,
                    ["shop_phase"] = b.shop_phase, ["lot_goods"] = b.lot_goods, ["open_at"] = b.open_at,
                    ["pending_income"] = b.pending_income, ["next_income_at"] = b.next_income_at,
                    ["income_ready"] = b.income_ready,
                    ["income_total"] = b.income_total, ["day_income"] = b.day_income,
                    ["bpop"] = b.b.pop, ["income_ps"] = b.b.income_ps, ["life_ps"] = b.b.life_ps,
                    ["demand_ps"] = b.b.demand_ps, ["goods_ps"] = b.b.goods_ps,
                    ["price"] = b.b.price, ["sales_ps"] = b.b.sales_ps, ["dist"] = b.b.dist,
                    ["night_mult"] = b.b.night_mult, ["refund"] = b.b.refund,
                    ["yield"] = b.b.yield, ["cycle"] = b.b.cycle, ["first"] = b.b.first,
                    ["mult"] = b.b.mult,
                    ["effects"] = SortedList(b.effects),
                };
                blds.Add(bb);
            }
            var combos = new List<object>();
            foreach (var ci in e.combo_instances)
            {
                var uids = new List<object>();
                foreach (int u in (List<int>)ci["uids"]) uids.Add(u);
                combos.Add(new Dictionary<string, object> { ["combo"] = ci["combo"], ["uids"] = uids, ["metric"] = ci["metric"] });
            }
            var stats = new Dictionary<string, object>();
            foreach (var kv in e.stats_actions) stats[kv.Key] = kv.Value;
            var daily = new List<object>();
            foreach (var d in e.daily) daily.Add(Droid(d));
            return new Dictionary<string, object>
            {
                ["t"] = e.t, ["day"] = e.day, ["funds"] = e.funds, ["stock"] = e.stock, ["cap"] = e.cap,
                ["pop"] = e.TotalPop(), ["actions"] = e.actions, ["failed_actions"] = e.failed_actions,
                ["stats_actions"] = stats,
                ["buildings"] = blds,
                ["combos"] = combos,
                ["combo_cap_bonus"] = e.combo_cap_bonus,
                ["day_stats"] = Droid(e.day_stats),
                ["daily"] = daily,
                ["flow"] = FlowDict(e.flow),
            };
        }

        static List<object> SortedList(HashSet<string> s)
        {
            var l = new List<string>(s);
            l.Sort(StringComparer.Ordinal);
            var o = new List<object>();
            foreach (var x in l) o.Add(x);
            return o;
        }

        static Dictionary<string, object> Droid(Dictionary<string, object> src)
        {
            var d = new Dictionary<string, object>();
            if (src == null) return d;
            foreach (var kv in src)
            {
                if (kv.Value is Dictionary<string, double> dd)
                {
                    var m = new Dictionary<string, object>();
                    foreach (var x in dd) m[x.Key] = x.Value;
                    d[kv.Key] = m;
                }
                else if (kv.Value is Dictionary<string, int> di)
                {
                    var m = new Dictionary<string, object>();
                    foreach (var x in di) m[x.Key] = x.Value;
                    d[kv.Key] = m;
                }
                else d[kv.Key] = kv.Value;
            }
            return d;
        }

        static Dictionary<string, object> FlowDict(Dictionary<string, double> f)
        {
            var d = new Dictionary<string, object>();
            foreach (var kv in f) d[kv.Key] = kv.Value;
            return d;
        }

        static Dictionary<string, object> ResOf(Dictionary<string, object> r)
        {
            if (r == null) return null;
            var o = new Dictionary<string, object>();
            foreach (var kv in r)
            {
                if (kv.Value is Dictionary<string, double> dd)
                {
                    var m = new Dictionary<string, object>();
                    foreach (var x in dd) m[x.Key] = x.Value;
                    o[kv.Key] = m;
                }
                else if (kv.Value is Dictionary<string, int> di)
                {
                    var m = new Dictionary<string, object>();
                    foreach (var x in di) m[x.Key] = x.Value;
                    o[kv.Key] = m;
                }
                else o[kv.Key] = kv.Value;
            }
            return o;
        }

        static bool Exec(ER3Engine e, Dictionary<string, object> a, List<object> log)
        {
            string op = J.Str(a, "op");
            var entry = new Dictionary<string, object> { ["t"] = e.t, ["op"] = op };
            bool ok = true;
            switch (op)
            {
                case "place":
                {
                    string bid = J.Str(a, "bid");
                    bool free = J.Bool(a, "free");
                    bool active = J.Bool(a, "active");
                    bool quiet = J.Bool(a, "quiet");
                    bool isTrue = J.Bool(a, "is_true");
                    int rot = J.Int(a, "rot", 0);
                    var b = e.Place(bid, J.Int(a, "x"), J.Int(a, "y"), free, J.Str(a, "crop", null), quiet, active, isTrue, rot);
                    ok = b != null;
                    entry["uid"] = b != null ? (object)b.uid : null;
                    break;
                }
                case "road_path":
                {
                    var pts = J.Arr(a, "pts");
                    var lst = new List<int[]>();
                    foreach (var p in pts)
                    {
                        var pa = J.Arr(p);
                        lst.Add(new[] { (int)J.Num(pa[0]), (int)J.Num(pa[1]) });
                    }
                    entry["n"] = e.BuildRoadPath(lst, J.Bool(a, "quiet"));
                    break;
                }
                case "advance": entry["res"] = ResOf(e.AdvanceStage(J.Int(a, "uid"))); break;
                case "plant": entry["res"] = ResOf(e.Plant(J.Int(a, "uid"), J.Str(a, "crop", null))); break;
                case "harvest": entry["res"] = ResOf(e.Harvest(J.Int(a, "uid"))); break;
                case "restock": entry["res"] = ResOf(e.Restock(J.Int(a, "uid"))); break;
                case "collect": entry["res"] = ResOf(e.Collect(J.Int(a, "uid"))); break;
                case "do": entry["res"] = ResOf(e.DoAction(J.Int(a, "uid"), J.Str(a, "action", null))); break;
                case "manual_state": entry["res"] = ResOf(e.ManualStateOf(J.Int(a, "uid"))); break;
                case "move": entry["ok"] = e.Move(J.Int(a, "uid"), J.Int(a, "x"), J.Int(a, "y"), J.Bool(a, "quiet"), J.Int(a, "rot", -1)); break;
                case "demolish": entry["refund"] = e.Demolish(J.Int(a, "uid"), J.Bool(a, "quiet")); break;
                case "set_crop": entry["ok"] = e.SetCrop(J.Int(a, "uid"), J.Str(a, "crop"), J.Bool(a, "quiet")); break;
                case "capture": break;
                default: throw new Exception("unknown op " + op);
            }
            if (J.Bool(a, "capture"))
                entry["state"] = StateOf(e);
            log.Add(entry);
            return ok;
        }

        public static int Main(string[] args)
        {
            string specPath = null, outPath = null;
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--spec") specPath = args[++i];
                else if (args[i] == "--out") outPath = args[++i];
            }
            if (specPath == null || outPath == null) { Console.WriteLine("usage: --spec spec.json --out out.json"); return 2; }
            var spec = J.Obj(ER3Json.Parse(File.ReadAllText(specPath)));
            string cfgPath = J.Str(spec, "config");
            var config = ER3Config.FromJson(File.ReadAllText(cfgPath));
            string r12Path = J.Str(spec, "r12", null);
            if (!string.IsNullOrEmpty(r12Path))
            {
                var r12 = ER3R12Rules.FromJson(File.ReadAllText(r12Path));
                r12.ApplyOverrides(config);
                config.r12 = r12;
            }
            var mapObj = J.Obj(spec, "map");
            if (mapObj == null)
            {
                string mf = J.Str(spec, "map_file");
                mapObj = J.Obj(ER3Json.Parse(File.ReadAllText(mf)));
            }
            var map = ER3Map.FromJson(mapObj);
            var engine = new ER3Engine(map, config, playthrough: J.Int(spec, "playthrough", 1), ledger: J.Bool(spec, "ledger"), init_fountain: true);
            engine.manual = J.Bool(spec, "manual", false);
            engine.free_mode = J.Bool(spec, "free_mode", false);
            var setup = J.Obj(spec, "setup");
            if (setup != null)
            {
                if (setup.ContainsKey("funds")) engine.funds = J.Num(setup, "funds");
                if (setup.ContainsKey("stock")) engine.stock = J.Num(setup, "stock");
                engine.day_stats["start_funds"] = engine.funds;
                engine.day_stats["start_stock"] = engine.stock;
            }
            int ticks = J.Int(spec, "ticks", 0);
            var actions = J.Arr(spec, "actions") ?? new List<object>();
            var byT = new Dictionary<int, List<Dictionary<string, object>>>();
            int maxT = 0;
            foreach (var o in actions)
            {
                var a = J.Obj(o);
                int at = J.Int(a, "t", 0);
                if (!byT.TryGetValue(at, out var l)) { l = new List<Dictionary<string, object>>(); byT[at] = l; }
                l.Add(a);
                if (at + 1 > maxT) maxT = at + 1;
            }
            if (ticks < maxT) ticks = maxT;
            var log = new List<object>();
            var capSet = new HashSet<int>();
            var capArr = J.Arr(spec, "capture_after_ticks");
            if (capArr != null) foreach (var c in capArr) capSet.Add((int)J.Num(c));
            var captures = new List<object>();
            bool capEvery = J.Bool(spec, "capture_every_tick");
            while (engine.t < ticks)
            {
                int t = engine.t;
                if (byT.TryGetValue(t, out var list))
                {
                    foreach (var a in list)
                    {
                        if (J.Str(a, "op") == "tick")
                        {
                            int n = J.Int(a, "n", 1);
                            for (int k = 0; k < n && engine.t < ticks; k++) { engine.Tick(); if (capEvery || capSet.Contains(engine.t - 1)) captures.Add(new Dictionary<string, object> { ["after_tick"] = engine.t - 1, ["state"] = StateOf(engine) }); }
                            continue;
                        }
                        if (J.Str(a, "op") == "save_load")
                        {
                            var entry = new Dictionary<string, object> { ["t"] = engine.t, ["op"] = "save_load" };
                            string before = ER3Json.Write(StateOf(engine), false);
                            var state = engine.ExportState();
                            string json = ER3Json.Write(state, false);
                            var parsed = J.Obj(ER3Json.Parse(json));
                            engine = ER3Engine.FromState(parsed, config, map, engine.manual);
                            string after = ER3Json.Write(StateOf(engine), false);
                            entry["ok"] = before == after;
                            entry["fields"] = ((Dictionary<string, object>)state).Count;
                            if (J.Bool(a, "capture")) entry["state"] = StateOf(engine);
                            log.Add(entry);
                            continue;
                        }
                        Exec(engine, a, log);
                    }
                }
                engine.Tick();
                if (capEvery || capSet.Contains(t)) captures.Add(new Dictionary<string, object> { ["after_tick"] = t, ["state"] = StateOf(engine) });
            }
            var result = new Dictionary<string, object>
            {
                ["schema"] = "r123-pacing-csharp-harness-1",
                ["action_log"] = log,
                ["captures"] = captures,
                ["final"] = StateOf(engine),
                ["ledger"] = engine.ledger != null ? (object)engine.ledger.ConvertAll(x => (object)x) : null,
            };
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outPath)));
            File.WriteAllText(outPath, ER3Json.Write(result, false));
            Console.WriteLine("OK ticks=" + engine.t + " day=" + engine.day + " funds=" + engine.funds.ToString("F2") + " stock=" + engine.stock.ToString("F2") + " buildings=" + engine.buildings.Count + " actions=" + engine.actions);
            return 0;
        }
    }
}
