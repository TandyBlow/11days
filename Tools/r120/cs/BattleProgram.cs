using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Day10;

namespace R120Battle
{
    static class Program
    {
        static string Arg(string[] a, string key, string def = null)
        {
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == key) return a[i + 1];
            return def;
        }

        static int Main(string[] args)
        {
            string snapDir = Arg(args, "--snapshots");
            string cfgPath = Arg(args, "--config");
            string outDir = Arg(args, "--out");
            string scheme = Arg(args, "--scheme", "a4_destroy");
            string seedsArg = Arg(args, "--seeds", "20261217");
            var seeds = seedsArg.Split(',').Select(s => int.Parse(s.Trim(), CultureInfo.InvariantCulture)).ToList();
            string cfgText = File.ReadAllText(cfgPath);
            Directory.CreateDirectory(outDir);
            var files = Directory.GetFiles(snapDir, "*.json").Where(f => !f.EndsWith("manifest.json")).OrderBy(f => f).ToList();
            foreach (var file in files)
            {
                string name = Path.GetFileNameWithoutExtension(file);
                string snapText = File.ReadAllText(file);
                var probe = Snapshot.Load(snapText);
                int playthrough = 1;
                object ptObj;
                if (probe.raw.TryGetValue("playthrough", out ptObj) && ptObj != null)
                    playthrough = Convert.ToInt32(ptObj, CultureInfo.InvariantCulture);
                var vcfg = Day10Config.Load(cfgText);
                var errs = SnapshotValidator.Validate(probe, vcfg);
                foreach (int seed in seeds)
                {
                    var cfg = Day10Config.Load(cfgText);
                    cfg.seed = seed;
                    cfg.endingScheme = scheme;
                    cfg.endingNgPlus = playthrough >= 2;
                    cfg.kiraHolyFireEnabled = cfg.endingNgPlus && probe.hasHeartOfSea;
                    cfg.kiraAutoCast = cfg.kiraHolyFireEnabled;
                    var rec = new Dictionary<string, object>
                    {
                        ["snap"] = name, ["seed"] = seed, ["scheme"] = scheme,
                        ["validateErrors"] = errs, ["hasHeartOfSea"] = probe.hasHeartOfSea,
                        ["playthrough"] = playthrough
                    };
                    try
                    {
                        var sim = new DestroySimulation(probe.Clone(), cfg);
                        var sw = System.Diagnostics.Stopwatch.StartNew();
                        sim.RunToEnd();
                        sim.FinalizeResult();
                        sw.Stop();
                        double firstHit = -1, firstFountainHit = -1;
                        foreach (var ev in sim.events)
                        {
                            object tyo, to;
                            if (!ev.TryGetValue("type", out tyo) || !ev.TryGetValue("t", out to)) continue;
                            string ty = Convert.ToString(tyo);
                            double et = Convert.ToDouble(to, CultureInfo.InvariantCulture);
                            if (ty == "building_hit" || ty == "fountain_hit")
                            {
                                if (firstHit < 0 || et < firstHit) firstHit = et;
                                if (ty == "fountain_hit" && (firstFountainHit < 0 || et < firstFountainHit)) firstFountainHit = et;
                            }
                        }
                        var sm = sim.summary as Dictionary<string, object>;
                        if (sm != null)
                        {
                            sm["firstHitSeconds"] = firstHit >= 0 ? (object)Math.Round(firstHit, 3) : null;
                            sm["firstFountainHitSeconds"] = firstFountainHit >= 0 ? (object)Math.Round(firstFountainHit, 3) : null;
                        }
                        rec["runMs"] = Math.Round(sw.Elapsed.TotalMilliseconds, 1);
                        rec["summary"] = sim.summary;
                    }
                    catch (Exception ex)
                    {
                        rec["error"] = ex.GetType().Name + ": " + ex.Message;
                    }
                    File.WriteAllText(Path.Combine(outDir, name + "_seed" + seed + ".json"), Json.Write(rec, true));
                    string outcome = "";
                    if (rec.ContainsKey("summary") && rec["summary"] != null)
                    {
                        var sm = rec["summary"] as Dictionary<string, object>;
                        object o;
                        if (sm != null && sm.TryGetValue("outcome", out o)) outcome = Convert.ToString(o);
                    }
                    Console.WriteLine(name + " seed=" + seed + " errs=" + errs.Count + " outcome=" + outcome);
                }
            }
            return 0;
        }
    }
}
