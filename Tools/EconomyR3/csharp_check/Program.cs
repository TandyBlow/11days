using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using EconomyR3;

namespace CSharpCheck
{
    public static class Program
    {
        static readonly HashSet<string> ExactKeys = new HashSet<string>
        {
            "pop", "building_count", "true_building_count", "area", "actions", "failed_actions",
            "shortage_events", "saving_ticks", "idle_ticks", "cooldown_ticks", "observing_ticks",
            "available_types_count", "built_types_count", "day", "normal_purchases", "true_purchases",
            "normal_res_shop_bought", "true_res_shop_bought", "heart_build_day", "final_buildings",
            "final_true_buildings", "final_area", "softlock_day", "unlocked_types_final_count",
            "t", "state", "uid", "x", "y", "w", "h", "final_pop", "stockout_events", "restock_events",
            "waste_events", "true_building_count", "normal_res_shop_count", "defense_tower_count",
            "evac_residences_connected", "evac_residences_total", "farm_n", "ranch_farms",
        };
        static readonly HashSet<string> TwoDpKeys = new HashSet<string>
        {
            "final_funds", "final_stock", "total_income", "income_res", "income_shop", "total_spend",
            "total_spend_true", "total_spend_normal", "total_refund", "total_prod", "total_sold",
            "total_waste", "total_life_short", "total_unsold", "max_shortage_streak", "wait_can_buy",
            "wait_broke", "cap",
        };
        static readonly HashSet<string> ThreeDpKeys = new HashSet<string>
        {
            "shortage_seconds", "income_per_min", "income_by_type", "sold_by_type", "prod_by_type",
            "spend_by_type",
        };
        static readonly HashSet<string> FourDpKeys = new HashSet<string>
        {
            "funds", "gross_income", "gross_res", "gross_shop", "spend", "refund", "net_cash", "stock",
            "prod", "harbor_goods", "bakery_refund", "life", "sold", "waste", "life_short", "unsold",
            "evac_coverage", "defense_cover_pct",
        };
        static readonly HashSet<string> MapExactKeys = new HashSet<string> { "counts", "bought_normal", "bought_true" };

        class Ctx
        {
            public List<string> errors = new List<string>();
            public int compared;
            public double maxAbs;
        }

        static double TolForKey(string key, double exp, double got)
        {
            if (ExactKeys.Contains(key)) return 0.0;
            if (TwoDpKeys.Contains(key)) return 0.015;
            if (ThreeDpKeys.Contains(key)) return 0.0015;
            if (FourDpKeys.Contains(key)) return 0.00015;
            return Math.Max(1e-6, 1e-9 * Math.Max(Math.Abs(exp), Math.Abs(got)));
        }

        static object Normalize(object got)
        {
            if (got is Dictionary<string, double> dd)
            {
                var r = new Dictionary<string, object>();
                foreach (var kv in dd) r[kv.Key] = kv.Value;
                return r;
            }
            if (got is Dictionary<string, int> di)
            {
                var r = new Dictionary<string, object>();
                foreach (var kv in di) r[kv.Key] = kv.Value;
                return r;
            }
            if (got is List<string> ls)
            {
                var r = new List<object>();
                foreach (var s in ls) r.Add(s);
                return r;
            }
            if (got is List<int> li)
            {
                var r = new List<object>();
                foreach (var s in li) r.Add(s);
                return r;
            }
            if (got is List<double> ld)
            {
                var r = new List<object>();
                foreach (var s in ld) r.Add(s);
                return r;
            }
            return got;
        }

        static void Compare(object exp, object got, string path, double tol, bool exactInt, Ctx ctx)
        {
            got = Normalize(got);
            if (ctx.errors.Count > 30) return;
            if (exp == null || got == null)
            {
                if (exp != null || got != null)
                {
                    if (exp == null && got is double gd && Math.Abs(gd) < 1e-12) { ctx.compared++; return; }
                    ctx.errors.Add(path + ": expected " + (exp ?? "null") + " got " + (got ?? "null"));
                }
                else ctx.compared++;
                return;
            }
            if (exp is string es)
            {
                ctx.compared++;
                if (!(got is string gs) || es != gs) ctx.errors.Add(path + ": expected \"" + es + "\" got \"" + (got ?? "null") + "\"");
                return;
            }
            if (exp is bool eb)
            {
                ctx.compared++;
                if (!(got is bool gb) || eb != gb) ctx.errors.Add(path + ": expected " + eb + " got " + (got ?? "null"));
                return;
            }
            if (exp is double ed)
            {
                ctx.compared++;
                double gd = got is double d ? d : (got is int i ? i : (got is long l ? l : double.NaN));
                double diff = Math.Abs(ed - gd);
                if (diff > ctx.maxAbs) ctx.maxAbs = diff;
                bool ok = exactInt ? Math.Abs(ed - Math.Round(ed)) < 1e-9 && Math.Abs(ed - gd) <= 1e-9 : diff <= tol + 1e-12;
                if (!ok) ctx.errors.Add(path + ": expected " + ed.ToString("R", CultureInfo.InvariantCulture) + " got " + gd.ToString("R", CultureInfo.InvariantCulture) + " diff " + diff.ToString("R", CultureInfo.InvariantCulture));
                return;
            }
            if (exp is Dictionary<string, object> edict)
            {
                if (!(got is Dictionary<string, object> gdict))
                {
                    ctx.errors.Add(path + ": expected object got " + got.GetType().Name);
                    return;
                }
                foreach (var kv in edict)
                {
                    if (!gdict.TryGetValue(kv.Key, out var gv))
                    {
                        if (kv.Value == null) { ctx.compared++; continue; }
                        ctx.errors.Add(path + "." + kv.Key + ": missing in got");
                        continue;
                    }
                    string k = kv.Key;
                    double childTol;
                    bool childExact = false;
                    if (MapExactKeys.Contains(k)) { childTol = 0; childExact = true; }
                    else if (ExactKeys.Contains(k)) { childTol = 0; childExact = true; }
                    else if (TwoDpKeys.Contains(k)) childTol = 0.015;
                    else if (ThreeDpKeys.Contains(k)) childTol = 0.0015;
                    else if (FourDpKeys.Contains(k)) childTol = 0.00015;
                    else childTol = Math.Max(1e-6, tol);
                    Compare(kv.Value, gv, path + "." + k, childTol, childExact, ctx);
                    if (ctx.errors.Count > 30) return;
                }
                foreach (var kv in gdict)
                {
                    if (!edict.ContainsKey(kv.Key) && kv.Value != null)
                        ctx.errors.Add(path + "." + kv.Key + ": unexpected extra key");
                }
                return;
            }
            if (exp is List<object> elist)
            {
                if (!(got is List<object> glist))
                {
                    if (got is List<double> gdl && elist.Count == gdl.Count)
                    {
                        for (int i = 0; i < gdl.Count; i++) CompareNum(elist[i], gdl[i], path + "[" + i + "]", tol, exactInt, ctx, i, false);
                        return;
                    }
                    ctx.errors.Add(path + ": expected array got " + got.GetType().Name);
                    return;
                }
                if (elist.Count != glist.Count)
                {
                    ctx.errors.Add(path + ": array length expected " + elist.Count + " got " + glist.Count);
                    return;
                }
                bool isTick = path.EndsWith(".ticks");
                if (isTick && elist.Count > 0 && elist[0] is List<object>)
                {
                    for (int i = 0; i < elist.Count; i++)
                    {
                        var rowE = elist[i] as List<object>;
                        var rowG = glist[i] as List<object>;
                        if (rowE == null || rowG == null || rowE.Count != rowG.Count)
                        {
                            ctx.errors.Add(path + "[" + i + "]: tick row shape mismatch");
                            continue;
                        }
                        for (int j = 0; j < rowE.Count; j++)
                            CompareNum(rowE[j], rowG[j], path + "[" + i + "][" + j + "]", 0.0015, false, ctx, j, true);
                        if (ctx.errors.Count > 30) return;
                    }
                    return;
                }
                for (int i = 0; i < elist.Count; i++)
                {
                    Compare(elist[i], glist[i], path + "[" + i + "]", tol, exactInt, ctx);
                    if (ctx.errors.Count > 30) return;
                }
                return;
            }
            ctx.errors.Add(path + ": unsupported expected type " + exp.GetType().Name);
        }

        static void CompareNum(object exp, object got, string path, double tol, bool exactInt, Ctx ctx, int index, bool inTickRow)
        {
            double ed = J.Num(exp);
            double gd = J.Num(got);
            bool isInt = exactInt || (inTickRow && (index == 0 || index == 3 || index == 8));
            ctx.compared++;
            double diff = Math.Abs(ed - gd);
            if (diff > ctx.maxAbs) ctx.maxAbs = diff;
            bool ok = isInt ? diff <= 1e-9 && Math.Abs(ed - Math.Round(ed)) < 1e-9 : diff <= tol + 1e-12;
            if (!ok) ctx.errors.Add(path + ": expected " + ed.ToString("R", CultureInfo.InvariantCulture) + " got " + gd.ToString("R", CultureInfo.InvariantCulture) + " diff " + diff.ToString("R", CultureInfo.InvariantCulture));
        }

        static void ApplySetup(ER3Engine sim, Dictionary<string, object> c)
        {
            sim.free_mode = J.Bool(c, "free_mode");
            var setup = J.Obj(c, "setup");
            if (setup != null)
            {
                if (setup.ContainsKey("funds")) sim.funds = J.Num(setup, "funds");
                if (setup.ContainsKey("stock")) sim.stock = J.Num(setup, "stock");
                sim.day_stats["start_funds"] = sim.funds;
                sim.day_stats["start_stock"] = sim.stock;
            }
            sim.min_entry = sim.MinEntryCost();
        }

        static Dictionary<int, List<Dictionary<string, object>>> GroupActions(Dictionary<string, object> c)
        {
            var map = new Dictionary<int, List<Dictionary<string, object>>>();
            var acts = J.Arr(c, "actions");
            if (acts == null) return map;
            foreach (var o in acts)
            {
                var a = J.Obj(o);
                int at = J.Int(a, "t");
                if (!map.TryGetValue(at, out var l)) { l = new List<Dictionary<string, object>>(); map[at] = l; }
                l.Add(a);
            }
            return map;
        }

        static void StepWithActions(ER3Engine sim, Dictionary<int, List<Dictionary<string, object>>> actionsAt, List<string> actionErrors)
        {
            if (actionsAt.TryGetValue(sim.t, out var list))
            {
                foreach (var a in list)
                {
                    if (!sim.ApplyAction(a))
                        actionErrors.Add("t=" + sim.t + " action failed: " + J.Str(a, "op") + " " + J.Str(a, "bid", "") + " " + J.Str(a, "crop", ""));
                }
            }
            sim.Tick();
        }

        static ER3Map MapFromCase(Dictionary<string, object> c)
        {
            return ER3Map.FromJson(J.Obj(c, "map"));
        }

        static ER3Engine NewEngine(Dictionary<string, object> c, ER3Config config, ER3Map map)
        {
            var sim = new ER3Engine(map, config, playthrough: J.Int(c, "playthrough", 1), init_fountain: true);
            ApplySetup(sim, c);
            return sim;
        }

        static void CompareResult(Ctx ctx, Dictionary<string, object> c, ER3Engine sim, bool wantSummary)
        {
            var exp = J.Obj(c, "expected");
            if (exp == null) return;
            if (exp.TryGetValue("ticks", out var et) && et != null)
            {
                var gotTicks = new List<object>();
                if (sim.tick_log != null)
                    foreach (var row in sim.tick_log)
                    {
                        var l = new List<object>();
                        foreach (double d in row) l.Add(d);
                        gotTicks.Add(l);
                    }
                Compare(et, gotTicks, ".ticks", 0.0015, false, ctx);
            }
            if (exp.TryGetValue("daily", out var ed) && ed != null)
                Compare(ed, sim.daily.ConvertAll(x => (object)x), ".daily", 0.0001, false, ctx);
            if (wantSummary && exp.TryGetValue("summary", out var es) && es != null)
            {
                var summary = sim.FinalizeGame();
                Compare(es, summary, ".summary", 0.0001, false, ctx);
            }
        }

        static Dictionary<string, object> RunCase(Dictionary<string, object> c, ER3Config config)
        {
            string name = J.Str(c, "name", "case");
            var res = new Dictionary<string, object> { ["name"] = name };
            int ticks = J.Int(c, "ticks", config.rules.days * (int)config.rules.day_seconds);
            bool wantSummary = J.Bool(c, "summary", ticks == config.rules.days * (int)config.rules.day_seconds);
            var actionsAt = GroupActions(c);
            var actionErrors = new List<string>();
            var ctx = new Ctx();
            var subchecks = new List<object>();
            bool allPass = true;

            try
            {
                // path A: straight replay
                var mapA = MapFromCase(c);
                var simA = NewEngine(c, config, mapA);
                simA.tick_log_enabled = true;
                for (int t = 0; t < ticks; t++) StepWithActions(simA, actionsAt, actionErrors);
                CompareResult(ctx, c, simA, wantSummary);
                subchecks.Add(new Dictionary<string, object> { ["name"] = "replay", ["errors"] = new List<object>(ctx.errors), ["compared"] = ctx.compared, ["maxAbsDiff"] = ctx.maxAbs });
                allPass &= ctx.errors.Count == 0;

                // restore case
                int restoreAt = J.Int(c, "restore_at", -1);
                if (restoreAt > 0 && restoreAt < ticks)
                {
                    var mapR = MapFromCase(c);
                    var sim1 = NewEngine(c, config, mapR);
                    sim1.tick_log_enabled = true;
                    for (int t = 0; t < restoreAt; t++) StepWithActions(sim1, actionsAt, actionErrors);
                    string stateJson = ER3Json.Write(sim1.ExportState());
                    var stateBack = J.Obj(ER3Json.Parse(stateJson));
                    var sim2 = ER3Engine.FromState(stateBack, config, mapR);
                    sim2.tick_log_enabled = true;
                    sim2.tick_log = sim1.tick_log;
                    for (int t = restoreAt; t < ticks; t++) StepWithActions(sim2, actionsAt, actionErrors);
                    var ctxSelf = new Ctx();
                    CompareResult(ctxSelf, c, sim2, wantSummary);
                    subchecks.Add(new Dictionary<string, object> { ["name"] = "restore_self_roundtrip", ["errors"] = new List<object>(ctxSelf.errors), ["compared"] = ctxSelf.compared, ["maxAbsDiff"] = ctxSelf.maxAbs });
                    allPass &= ctxSelf.errors.Count == 0;

                    var restoreState = J.Obj(c, "restore_state");
                    var ctxPy = new Ctx();
                    if (restoreState != null)
                    {
                        var mapP = MapFromCase(c);
                        var sim3 = ER3Engine.FromState(restoreState, config, mapP);
                        sim3.tick_log_enabled = true;
                        for (int t = restoreAt; t < ticks; t++) StepWithActions(sim3, actionsAt, actionErrors);
                        var expFull = J.Obj(c, "expected");
                        var expSlice = new Dictionary<string, object>(expFull);
                        var et = J.Arr(expFull, "ticks");
                        if (et != null) expSlice["ticks"] = et.GetRange(restoreAt, Math.Min(ticks - restoreAt, et.Count - restoreAt));
                        var cSlice = new Dictionary<string, object>(c) { ["expected"] = expSlice };
                        CompareResult(ctxPy, cSlice, sim3, wantSummary);
                    }
                    else ctxPy.errors.Add("fixture has no restore_state");
                    subchecks.Add(new Dictionary<string, object> { ["name"] = "restore_python_state", ["errors"] = new List<object>(ctxPy.errors), ["compared"] = ctxPy.compared, ["maxAbsDiff"] = ctxPy.maxAbs });
                    allPass &= ctxPy.errors.Count == 0;
                }

                // fps / speed equivalence
                if (J.Bool(c, "fps_check"))
                {
                    int[][] combos = { new[] { 30, 1 }, new[] { 60, 1 }, new[] { 120, 2 }, new[] { 60, 2 }, new[] { 30, 4 } };
                    foreach (var combo in combos)
                    {
                        int fps = combo[0]; double speed = combo[1];
                        var mapF = MapFromCase(c);
                        var simF = NewEngine(c, config, mapF);
                        simF.tick_log_enabled = true;
                        var driver = new ER3FixedTime { speed = speed };
                        int frames = (int)Math.Ceiling((double)ticks / speed * fps);
                        double fd = 1.0 / fps;
                        var aerr = new List<string>();
                        for (int f = 0; f < frames && driver.ticksDone < ticks; f++)
                            driver.Advance(fd, () => { if (actionsAt.TryGetValue(simF.t, out var l)) foreach (var a in l) simF.ApplyAction(a); }, () => simF.Tick());
                        while (driver.ticksDone < ticks) simF.Tick();
                        var ctxF = new Ctx();
                        CompareResult(ctxF, c, simF, wantSummary);
                        string cname = "fps" + fps + "_speed" + speed.ToString(CultureInfo.InvariantCulture);
                        subchecks.Add(new Dictionary<string, object> { ["name"] = cname, ["errors"] = new List<object>(ctxF.errors), ["compared"] = ctxF.compared, ["maxAbsDiff"] = ctxF.maxAbs });
                        allPass &= ctxF.errors.Count == 0;
                    }
                }
            }
            catch (Exception ex)
            {
                allPass = false;
                actionErrors.Add("EXCEPTION: " + ex.GetType().Name + ": " + ex.Message + " | " + ex.StackTrace);
            }
            res["pass"] = allPass;
            res["subchecks"] = subchecks;
            res["actionErrors"] = actionErrors;
            return res;
        }

        public static int Main(string[] args)
        {
            string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", ".."));
            string configPath = Path.Combine(root, "Assets", "Resources", "EconomyR3", "r2_rec_config.json");
            string fixturesDir = Path.Combine(root, "Tools", "EconomyR3", "fixtures", "cases");
            string outPath = Path.Combine(root, "Tools", "EconomyR3", "out", "csharp_results.json");
            string only = null;
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--config") configPath = args[++i];
                else if (args[i] == "--fixtures") fixturesDir = args[++i];
                else if (args[i] == "--out") outPath = args[++i];
                else if (args[i] == "--case") only = args[++i];
            }
            if (!File.Exists(configPath)) { Console.WriteLine("config not found: " + configPath); return 2; }
            var config = ER3Config.FromJson(File.ReadAllText(configPath));
            var verrs = config.Validate();
            Console.WriteLine("config " + config.version + " buildings=" + config.buildings.Count + " crops=" + config.crops.Count + " validateErrors=" + verrs.Count);
            foreach (var e in verrs) Console.WriteLine("  CONFIG ERROR: " + e);
            var files = new List<string>(Directory.GetFiles(fixturesDir, "*.json"));
            files.Sort(StringComparer.Ordinal);
            var results = new List<object>();
            int pass = 0, fail = 0;
            foreach (var f in files)
            {
                var c = J.Obj(ER3Json.Parse(File.ReadAllText(f)));
                string name = J.Str(c, "name", Path.GetFileNameWithoutExtension(f));
                if (only != null && name != only) continue;
                var r = RunCase(c, config);
                bool ok = J.Bool(r, "pass");
                if (ok) pass++; else fail++;
                results.Add(r);
                Console.WriteLine((ok ? "PASS " : "FAIL ") + name);
                if (!ok)
                {
                    foreach (var sc in J.Arr(r, "subchecks"))
                    {
                        var sd = J.Obj(sc);
                        var errs = J.Arr(sd, "errors");
                        if (errs != null && errs.Count > 0)
                        {
                            Console.WriteLine("  [" + J.Str(sd, "name") + "] " + errs.Count + " mismatches");
                            for (int k = 0; k < Math.Min(6, errs.Count); k++) Console.WriteLine("    " + errs[k]);
                        }
                    }
                    var ae = J.Arr(r, "actionErrors");
                    if (ae != null) foreach (var a in ae) Console.WriteLine("  action: " + a);
                }
            }
            Directory.CreateDirectory(Path.GetDirectoryName(outPath));
            var report = new Dictionary<string, object>
            {
                ["schema"] = "economy-r3-csharp-report-1",
                ["configVersion"] = config.version,
                ["total"] = pass + fail, ["passed"] = pass, ["failed"] = fail,
                ["validateErrors"] = verrs, ["cases"] = results,
            };
            File.WriteAllText(outPath, ER3Json.Write(report, true));
            Console.WriteLine("TOTAL " + (pass + fail) + " passed " + pass + " failed " + fail);
            return fail == 0 && verrs.Count == 0 ? 0 : 1;
        }
    }
}
