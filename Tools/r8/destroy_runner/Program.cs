using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Day10;

namespace R8Destroy
{
    // Renderless runner for the live "destroy" battle model (D10.DestroySimulation), same config/seed as R7Day10Mode.
    static class Program
    {
        static string Arg(string[] a, string key, string def = null)
        {
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == key) return a[i + 1];
            return def;
        }

        static int Main(string[] args)
        {
            string root = Arg(args, "--root", Directory.GetCurrentDirectory());
            string snapDir = Arg(args, "--snapshots", Path.Combine(root, "_r8verify/day10_sim/snapshots"));
            string cfgPath = Arg(args, "--config", Path.Combine(root, "Assets/Resources/Day10R7/day10_r7_config.json"));
            string outDir = Arg(args, "--out", Path.Combine(root, "_r8verify/day10_sim/destroy_out"));
            string scheme = Arg(args, "--scheme", "a4_destroy");
            int seed = int.Parse(Arg(args, "--seed", "20261217"), CultureInfo.InvariantCulture);
            string full = Arg(args, "--full", "0");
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
                var cfg = Day10Config.Load(cfgText);
                cfg.seed = seed;
                cfg.endingScheme = scheme;
                cfg.endingNgPlus = playthrough >= 2;
                // parity with R7Day10Flow.KiraAllowed
                cfg.kiraHolyFireEnabled = cfg.endingNgPlus && probe.hasHeartOfSea;
                cfg.kiraAutoCast = cfg.kiraHolyFireEnabled;
                var sim = new DestroySimulation(probe.Clone(), cfg);
                var sw = System.Diagnostics.Stopwatch.StartNew();
                sim.RunToEnd();
                sim.FinalizeResult();
                sw.Stop();
                var rec = new Dictionary<string, object>
                {
                    ["snap"] = name, ["seed"] = seed, ["scheme"] = scheme, ["runMs"] = Math.Round(sw.Elapsed.TotalMilliseconds, 1),
                    ["summary"] = sim.summary,
                };
                File.WriteAllText(Path.Combine(outDir, name + "_seed" + seed + ".json"), Json.Write(rec, true));
                if (full == "1")
                    File.WriteAllText(Path.Combine(outDir, name + "_seed" + seed + "_full.json"), sim.ResultJsonString(true));
                string outcome = "", ending = "";
                double dur = 0;
                if (sim.summary != null)
                {
                    object o;
                    if (sim.summary.TryGetValue("outcome", out o)) outcome = Convert.ToString(o);
                    if (sim.summary.TryGetValue("ending", out o)) ending = Convert.ToString(o);
                    if (sim.summary.TryGetValue("durationSeconds", out o)) dur = Convert.ToDouble(o, CultureInfo.InvariantCulture);
                }
                Console.WriteLine(name + ": outcome=" + outcome + " ending=" + ending + " dur=" + dur.ToString("0.00", CultureInfo.InvariantCulture) +
                                  " t=" + sw.Elapsed.TotalMilliseconds.ToString("0", CultureInfo.InvariantCulture) + "ms");
            }
            return 0;
        }
    }
}
