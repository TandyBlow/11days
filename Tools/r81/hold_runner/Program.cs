using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Day10;

namespace R81Hold
{
    // Replays day-10 snapshots with the live opening prewarm hold (r72HoldDamage for t < hold).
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
            string outDir = Arg(args, "--out", Path.Combine(root, "_r81verify/hold_out"));
            double hold = double.Parse(Arg(args, "--hold", "10.5"), CultureInfo.InvariantCulture);
            bool kiraOff = Arg(args, "--kira-off", "1") == "1";
            int seed = int.Parse(Arg(args, "--seed", "20261217"), CultureInfo.InvariantCulture);
            string cfgText = File.ReadAllText(cfgPath);
            Directory.CreateDirectory(outDir);
            foreach (var file in Directory.GetFiles(snapDir, "*.json").Where(f => !f.EndsWith("manifest.json")).OrderBy(f => f))
            {
                string name = Path.GetFileNameWithoutExtension(file);
                var cfg = Day10Config.Load(cfgText);
                cfg.seed = seed;
                cfg.endingScheme = "a4_destroy";
                if (kiraOff) { cfg.kiraHolyFireEnabled = false; cfg.kiraAutoCast = false; cfg.kiraActiveButtonEnabled = false; }
                var sim = new DestroySimulation(Snapshot.Load(File.ReadAllText(file)).Clone(), cfg);
                if (hold > 0)
                {
                    sim.r72HoldDamage = true;
                    while (!sim.ended && sim.now + 1e-9 < hold) sim.AdvanceOneTick();
                    sim.r72HoldDamage = false;
                }
                sim.RunToEnd();
                sim.FinalizeResult();
                var rec = new Dictionary<string, object> { ["snap"] = name, ["seed"] = seed, ["hold"] = hold, ["kiraOff"] = kiraOff, ["summary"] = sim.summary };
                File.WriteAllText(Path.Combine(outDir, name + "_hold" + hold.ToString("0.0", CultureInfo.InvariantCulture) + ".json"), Json.Write(rec, true));
                if (Arg(args, "--full", "0") == "1")
                    File.WriteAllText(Path.Combine(outDir, name + "_full.json"), sim.ResultJsonString(true));
                double dur = Convert.ToDouble(sim.summary["durationSeconds"], CultureInfo.InvariantCulture);
                Console.WriteLine(name + ": dur=" + dur.ToString("0.000", CultureInfo.InvariantCulture) + " rescued=" + sim.summary["rescued"] + " dissipated=" + sim.summary["dissipated"] + " hits=" + sim.summary["attacksLanded"]);
            }
            return 0;
        }
    }
}
