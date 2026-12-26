using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Day10;

namespace R1201Battle
{
    static class Program
    {
        static string Arg(string[] a, string key, string def = null)
        {
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == key) return a[i + 1];
            return def;
        }

        static double Num(Dictionary<string, object> d, string k, double def)
        {
            if (d == null || !d.ContainsKey(k) || d[k] == null) return def;
            return Convert.ToDouble(d[k], CultureInfo.InvariantCulture);
        }

        static void ApplyExp(Dictionary<string, object> exp)
        {
            ExpHooks.Reset();
            if (exp == null) return;
            ExpHooks.bldDmgMult = Num(exp, "bldDmgMult", 1.0);
            ExpHooks.fountainDmgMult = Num(exp, "fountainDmgMult", 1.0);
            ExpHooks.fountainBudget = Num(exp, "fountainBudget", -1.0);
            object o;
            if (exp.TryGetValue("bldMult", out o) && o is Dictionary<string, object>)
            {
                foreach (var kv in (Dictionary<string, object>)o)
                {
                    int bi;
                    if (int.TryParse(kv.Key, out bi))
                        ExpHooks.bldDmgMultByIdx[bi] = Convert.ToDouble(kv.Value, CultureInfo.InvariantCulture);
                }
            }
            if (exp.TryGetValue("auras", out o) && o is List<object>)
            {
                foreach (var item in (List<object>)o)
                {
                    var ad = item as Dictionary<string, object>;
                    if (ad == null) continue;
                    var a = new ExpHooks.Aura();
                    a.cx = Num(ad, "cx", 0); a.cy = Num(ad, "cy", 0); a.radius = Num(ad, "radius", 0);
                    a.pauseSec = Num(ad, "pauseSec", 0); a.pauseEvery = Num(ad, "pauseEvery", 0);
                    a.dissipateDps = Num(ad, "dissipateDps", 0); a.slowMult = Num(ad, "slowMult", 1.0);
                    ExpHooks.auras.Add(a);
                }
            }
        }

        static int Main(string[] args)
        {
            string jobsPath = Arg(args, "--jobs");
            string outPath = Arg(args, "--out");
            string cfgPath = Arg(args, "--config");
            string cfgText = File.ReadAllText(cfgPath);
            int done = 0;
            using (var w = new StreamWriter(outPath, false))
            using (var r = new StreamReader(jobsPath))
            {
                string line;
                while ((line = r.ReadLine()) != null)
                {
                    if (line.Trim().Length == 0) continue;
                    var job = Json.Obj(Json.Parse(line));
                    string id = Json.Str(job, "id", "");
                    string snapPath = Json.Str(job, "snap", "");
                    int seed = (int)Num(job, "seed", 20261217);
                    string scheme = Json.Str(job, "scheme", "a4_destroy");
                    var rec = new Dictionary<string, object> { ["id"] = id, ["seed"] = seed, ["scheme"] = scheme };
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    try
                    {
                        string snapText = File.ReadAllText(snapPath);
                        var probe = Snapshot.Load(snapText);
                        int playthrough = 1;
                        object ptObj;
                        if (probe.raw.TryGetValue("playthrough", out ptObj) && ptObj != null)
                            playthrough = Convert.ToInt32(ptObj, CultureInfo.InvariantCulture);
                        var vcfg = Day10Config.Load(cfgText);
                        var errs = SnapshotValidator.Validate(probe, vcfg);
                        rec["validateErrors"] = errs;
                        rec["hasHeartOfSea"] = probe.hasHeartOfSea;
                        var cfg = Day10Config.Load(cfgText);
                        cfg.seed = seed;
                        cfg.endingScheme = scheme;
                        cfg.endingNgPlus = playthrough >= 2;
                        cfg.kiraHolyFireEnabled = cfg.endingNgPlus && probe.hasHeartOfSea;
                        cfg.kiraAutoCast = cfg.kiraHolyFireEnabled;
                        Dictionary<string, object> exp = null;
                        object eo;
                        if (job.TryGetValue("exp", out eo)) exp = eo as Dictionary<string, object>;
                        ApplyExp(exp);
                        var sim = new DestroySimulation(probe.Clone(), cfg);
                        sim.RunToEnd();
                        sim.FinalizeResult();
                        sw.Stop();
                        int alive = 0, total = 0;
                        foreach (int bi in sim.L.attackable) { total++; if (bi >= 0 && bi < sim.bAlive.Length && sim.bAlive[bi]) alive++; }
                        int mTotal = sim.monsters.Count, mResolved = 0, mAttacking = 0;
                        foreach (var m in sim.monsters) { if (m.resolved) mResolved++; if (m.state == "attacking") mAttacking++; }
                        rec["outcome"] = sim.outcome;
                        rec["outcomeReason"] = sim.outcomeReason ?? "";
                        rec["duration"] = Math.Round(sim.tick * sim.dt, 3);
                        rec["fountainHp"] = Math.Round(sim.fountainHp, 3);
                        rec["fountainMaxHp"] = Math.Round(sim.fountainMaxHp, 3);
                        rec["monstersTotal"] = mTotal;
                        rec["monstersResolved"] = mResolved;
                        rec["monstersAttacking"] = mAttacking;
                        rec["residentsTotal"] = sim.residentsTotal;
                        rec["strandedResidents"] = sim.strandedResidents;
                        rec["rescued"] = sim.rescuedCount;
                        rec["dissipated"] = sim.dissipatedCount;
                        rec["buildingsAlive"] = alive;
                        rec["buildingsTotal"] = total;
                        rec["buildingsDestroyed"] = sim.buildingsDestroyed;
                        rec["residencesDestroyed"] = sim.residencesDestroyed;
                        rec["runMs"] = Math.Round(sw.Elapsed.TotalMilliseconds, 1);
                    }
                    catch (Exception ex)
                    {
                        rec["error"] = ex.GetType().Name + ": " + ex.Message;
                    }
                    w.WriteLine(Json.Write(rec, false));
                    w.Flush();
                    done++;
                    if (done % 100 == 0) Console.WriteLine("jobs done " + done);
                }
            }
            Console.WriteLine("all done " + done);
            return 0;
        }
    }
}
