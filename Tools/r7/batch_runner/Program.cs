using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Day10;

namespace R7Batch
{
    static class Program
    {
        static string Arg(string[] a, string key, string def = null)
        {
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == key) return a[i + 1];
            return def;
        }

        static List<int> ParseSeeds(string[] a)
        {
            string list = Arg(a, "--seeds");
            if (!string.IsNullOrEmpty(list))
                return list.Split(',').Select(s => int.Parse(s.Trim(), CultureInfo.InvariantCulture)).ToList();
            int count = int.Parse(Arg(a, "--seed-count", "100"), CultureInfo.InvariantCulture);
            int baseSeed = int.Parse(Arg(a, "--seed-base", "1000"), CultureInfo.InvariantCulture);
            var seeds = new List<int>();
            for (int i = 0; i < count; i++) seeds.Add(baseSeed + i);
            return seeds;
        }

        static double Num(Dictionary<string, object> d, string k)
        {
            object v; if (d == null || !d.TryGetValue(k, out v) || v == null) return 0;
            return Convert.ToDouble(v, CultureInfo.InvariantCulture);
        }

        static string Str(Dictionary<string, object> d, string k)
        {
            object v; if (d == null || !d.TryGetValue(k, out v) || v == null) return "";
            return v.ToString();
        }

        static double Median(List<double> xs)
        {
            if (xs.Count == 0) return 0;
            var s = xs.OrderBy(x => x).ToList();
            int m = s.Count / 2;
            return s.Count % 2 == 1 ? s[m] : (s[m - 1] + s[m]) / 2.0;
        }

        static int Main(string[] args)
        {
            string root = Arg(args, "--root", Directory.GetCurrentDirectory());
            string snapDir = Arg(args, "--snapshots", Path.Combine(root, "Assets/Resources/Day10R7/snapshots"));
            string cfgPath = Arg(args, "--config", Path.Combine(root, "Assets/Resources/Day10R7/day10_r7_config.json"));
            string outDir = Arg(args, "--out", Path.Combine(root, "_r7verify/batch"));
            string scheme = Arg(args, "--scheme", "r6");
            string only = Arg(args, "--only", null);
            string fullSeedsArg = Arg(args, "--full-seeds", "first");
            bool determinism = Arg(args, "--determinism", "1") != "0";
            var seeds = ParseSeeds(args);
            var cfgText = File.Exists(cfgPath) ? File.ReadAllText(cfgPath) : "";
            Directory.CreateDirectory(outDir);

            var files = Directory.GetFiles(snapDir, "*.json").Where(f => !f.EndsWith("manifest.json")).OrderBy(f => f).ToList();
            if (!string.IsNullOrEmpty(only)) files = files.Where(f => Path.GetFileNameWithoutExtension(f) == only).ToList();
            var allSummary = new Dictionary<string, object>();
            var allRuns = new List<Dictionary<string, object>>();
            var swAll = System.Diagnostics.Stopwatch.StartNew();

            foreach (var file in files)
            {
                string name = Path.GetFileNameWithoutExtension(file);
                string snapText = File.ReadAllText(file);
                Snapshot probe = Snapshot.Load(snapText);
                int playthrough = 1;
                object ptObj;
                if (probe.raw.TryGetValue("playthrough", out ptObj) && ptObj != null)
                    playthrough = Convert.ToInt32(ptObj, CultureInfo.InvariantCulture);
                string snapOut = Path.Combine(outDir, name);
                Directory.CreateDirectory(snapOut);
                var runLines = new List<string>();
                var runs = new List<Dictionary<string, object>>();
                HashSet<int> fullSeeds = FullSeedSet(fullSeedsArg, seeds);
                var sw = System.Diagnostics.Stopwatch.StartNew();
                int determinismChecked = 0, determinismFail = 0;

                foreach (int seed in seeds)
                {
                    var cfg = Day10Config.Load(cfgText);
                    cfg.seed = seed;
                    if (!string.IsNullOrEmpty(scheme) && scheme != "config") cfg.endingScheme = scheme;
                    cfg.endingNgPlus = playthrough >= 2;
                    Snapshot snap = probe.Clone();
                    var sim = new Simulation(snap, cfg);
                    long events0 = sim.events.Count;
                    sim.Run();
                    sim.FinalizeResult();
                    var s = sim.result.summary;
                    string resultJson = sim.ResultJsonString(false);
                    string hash = Sha256(resultJson);
                    if (determinism && determinismChecked < 2)
                    {
                        var cfg2 = Day10Config.Load(cfgText);
                        cfg2.seed = seed;
                        if (!string.IsNullOrEmpty(scheme) && scheme != "config") cfg2.endingScheme = scheme;
                        cfg2.endingNgPlus = playthrough >= 2;
                        var sim2 = new Simulation(probe.Clone(), cfg2);
                        sim2.Run();
                        string h2 = Sha256(sim2.ResultJsonString(false));
                        determinismChecked++;
                        if (h2 != hash) determinismFail++;
                    }
                    var run = RunRecord(name, seed, playthrough, s, sim, resultJson, hash);
                    runs.Add(run);
                    runLines.Add(Json.Write(run, false));
                    if (fullSeeds.Contains(seed))
                        File.WriteAllText(Path.Combine(snapOut, "seed_" + seed + "_result.json"), resultJson);
                }
                sw.Stop();
                File.WriteAllText(Path.Combine(snapOut, "runs.jsonl"), string.Join("\n", runLines) + "\n");
                var summary = Summarize(name, playthrough, seeds.Count, runs, determinismChecked, determinismFail, sw.Elapsed.TotalSeconds);
                File.WriteAllText(Path.Combine(snapOut, "summary.json"), Json.Write(summary, true));
                allSummary[name] = summary;
                allRuns.AddRange(runs);
                Console.WriteLine(name + ": n=" + seeds.Count + " win=" + summary["winRate"] + " outcomes=" +
                                  Json.Write(summary["outcomes"], false) + " r6=" + Json.Write(summary["r6Legacy"], false) +
                                  " ending=" + Json.Write(summary["endings"], false) + " medDur=" + summary["medianDuration"] +
                                  " det=" + determinismChecked + "/" + determinismFail + " t=" + sw.Elapsed.TotalSeconds.ToString("0.0") + "s");
            }
            swAll.Stop();
            var aggregate = new Dictionary<string, object>
            {
                ["schema"] = "r7-batch-summary-1", ["scheme"] = scheme, ["seedCount"] = seeds.Count,
                ["seeds"] = seeds.Count > 0 ? new Dictionary<string, object> { ["first"] = seeds[0], ["last"] = seeds[seeds.Count - 1] } : null,
                ["config"] = cfgPath, ["seconds"] = Math.Round(swAll.Elapsed.TotalSeconds, 2),
                ["snapshots"] = allSummary
            };
            File.WriteAllText(Path.Combine(outDir, "summary.json"), Json.Write(aggregate, true));
            File.WriteAllText(Path.Combine(outDir, "runs.jsonl"), string.Join("\n", allRuns.Select(r => Json.Write(r, false))) + "\n");
            return 0;
        }

        static HashSet<int> FullSeedSet(string spec, List<int> seeds)
        {
            var set = new HashSet<int>();
            if (string.IsNullOrEmpty(spec) || spec == "none") return set;
            if (spec == "first") { if (seeds.Count > 0) set.Add(seeds[0]); return set; }
            if (spec == "all") { foreach (int s in seeds) set.Add(s); return set; }
            foreach (var p in spec.Split(',')) { int v; if (int.TryParse(p.Trim(), out v)) set.Add(v); }
            return set;
        }

        static Dictionary<string, object> RunRecord(string snap, int seed, int playthrough, SimSummary s, Simulation sim, string resultJson, string hash)
        {
            var r = new Dictionary<string, object>
            {
                ["snap"] = snap, ["seed"] = seed, ["playthrough"] = playthrough,
                ["outcome"] = s.outcome, ["ending"] = s.ending, ["r6LegacyEnding"] = s.r6LegacyEnding,
                ["endingControl"] = s.endingControl, ["endingScheme"] = s.endingScheme, ["outcomeReason"] = s.outcomeReason,
                ["durationSeconds"] = s.durationSeconds, ["fountainDurability"] = s.fountainDurability, ["fountainTier"] = s.fountainTier,
                ["residentsTotal"] = s.residentsTotal, ["reachableResidents"] = s.reachableResidents, ["strandedResidents"] = s.strandedResidents,
                ["rescued"] = s.rescued, ["dissipated"] = s.dissipated, ["rescueRatio"] = s.rescueRatio,
                ["attacksLanded"] = s.attacksLanded, ["damageToFountain"] = s.damageToFountain, ["fountainHealed"] = s.fountainHealed,
                ["kiraCasts"] = s.kiraCasts, ["kiraRescued"] = s.kiraRescued,
                ["waveCount"] = s.waveCount, ["wavesStarted"] = sim.waves != null ? sim.waves.Count(w => w.started) : 0,
                ["marksFootprints"] = s.marksFootprints, ["marksBlood"] = s.marksBlood, ["marksAsh"] = s.marksAsh, ["marksRelics"] = s.marksRelics,
                ["rescuedByCause"] = DictInt(s.rescuedByCause), ["dissipatedByCause"] = DictInt(s.dissipatedByCause),
                ["perCategory"] = s.perCategory.ConvertAll(x => (object)x),
                ["anomalies"] = new List<object>(s.anomalies.ConvertAll(x => (object)x)),
                ["endingEval"] = s.endingEval,
                ["eventCount"] = sim.events.Count, ["sampleCount"] = sim.samples.Count, ["resultHash"] = hash
            };
            return r;
        }

        static Dictionary<string, object> DictInt(Dictionary<string, int> d)
        {
            var o = new Dictionary<string, object>();
            foreach (var kv in d) o[kv.Key] = kv.Value;
            return o;
        }

        static string Sha256(string text)
        {
            using (var sha = SHA256.Create())
            {
                byte[] h = sha.ComputeHash(Encoding.UTF8.GetBytes(text));
                var sb = new StringBuilder();
                foreach (byte b in h) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }

        static Dictionary<string, object> Summarize(string name, int playthrough, int n, List<Dictionary<string, object>> runs,
            int detChecked, int detFail, double seconds)
        {
            var outcomes = new Dictionary<string, object>();
            var endings = new Dictionary<string, object>();
            var r6 = new Dictionary<string, object>();
            var reasons = new Dictionary<string, object>();
            var anomalyCounts = new Dictionary<string, int>();
            foreach (var run in runs)
            {
                Inc(outcomes, Convert.ToString(run["outcome"]));
                Inc(endings, Convert.ToString(run["ending"]));
                Inc(r6, Convert.ToString(run["r6LegacyEnding"]));
                Inc(reasons, Convert.ToString(run["outcomeReason"]));
                foreach (var a in (List<object>)run["anomalies"])
                {
                    string key = Convert.ToString(a);
                    int cut = key.IndexOf(':');
                    if (cut > 0) key = key.Substring(0, cut);
                    if (!anomalyCounts.ContainsKey(key)) anomalyCounts[key] = 0;
                    anomalyCounts[key]++;
                }
            }
            var durations = runs.Select(r => Num(r, "durationSeconds")).ToList();
            var winDur = runs.Where(r => Convert.ToString(r["outcome"]) == "victory").Select(r => Num(r, "durationSeconds")).ToList();
            var winFountain = runs.Where(r => Convert.ToString(r["outcome"]) == "victory").Select(r => Num(r, "fountainDurability")).ToList();
            var perFamily = new Dictionary<string, Dictionary<string, double>>();
            foreach (var run in runs)
            {
                foreach (var o in (List<object>)run["perCategory"])
                {
                    var c = (Dictionary<string, object>)o;
                    string cat = Str(c, "category");
                    if (cat != "装饰" && cat != "商店") continue;
                    foreach (var kv in c)
                    {
                        if (kv.Value is Dictionary<string, object>)
                        {
                            var src = (Dictionary<string, object>)kv.Value;
                            foreach (var e in src)
                            {
                                string k = cat + "." + kv.Key + "." + e.Key;
                                if (!perFamily.ContainsKey(k)) perFamily[k] = new Dictionary<string, double> { ["value"] = 0 };
                                perFamily[k]["value"] += Num(src, e.Key);
                            }
                        }
                        else if (kv.Value is double || kv.Value is int || kv.Value is long)
                        {
                            string k = cat + "." + kv.Key;
                            if (!perFamily.ContainsKey(k)) perFamily[k] = new Dictionary<string, double> { ["value"] = 0 };
                            perFamily[k]["value"] += Num(c, kv.Key);
                        }
                    }
                }
            }
            var pfOut = new Dictionary<string, object>();
            foreach (var kv in perFamily)
            {
                var d = new Dictionary<string, object>();
                foreach (var e in kv.Value) d[e.Key] = Math.Round(e.Value / Math.Max(1, n), 3);
                pfOut[kv.Key] = d;
            }
            var outD = new Dictionary<string, object>
            {
                ["name"] = name, ["seeds"] = n, ["playthrough"] = playthrough, ["seconds"] = Math.Round(seconds, 2),
                ["outcomes"] = outcomes, ["endings"] = endings, ["r6Legacy"] = r6, ["reasons"] = reasons,
                ["winRate"] = Math.Round(Count(outcomes, "victory") / (double)Math.Max(1, n), 4),
                ["victoryRate"] = Math.Round(Count(outcomes, "victory") / (double)Math.Max(1, n), 4),
                ["medianDuration"] = Math.Round(Median(durations), 3), ["medianWinDuration"] = Math.Round(Median(winDur), 3),
                ["minDuration"] = Math.Round(durations.Count > 0 ? durations.Min() : 0, 3),
                ["maxDuration"] = Math.Round(durations.Count > 0 ? durations.Max() : 0, 3),
                ["meanDuration"] = Math.Round(durations.Count > 0 ? durations.Average() : 0, 3),
                ["meanWinFountain"] = Math.Round(winFountain.Count > 0 ? winFountain.Average() : 0, 3),
                ["minWinFountain"] = Math.Round(winFountain.Count > 0 ? winFountain.Min() : 0, 3),
                ["meanRescued"] = Math.Round(runs.Average(r => Num(r, "rescued")), 3),
                ["meanDissipated"] = Math.Round(runs.Average(r => Num(r, "dissipated")), 3),
                ["meanAttacks"] = Math.Round(runs.Average(r => Num(r, "attacksLanded")), 3),
                ["meanKiraCasts"] = Math.Round(runs.Average(r => Num(r, "kiraCasts")), 3),
                ["meanEventCount"] = Math.Round(runs.Average(r => Num(r, "eventCount")), 1),
                ["zeroAttackVictory"] = runs.Count(r => Num(r, "attacksLanded") == 0 && Convert.ToString(r["outcome"]) == "victory"),
                ["anomalies"] = anomalyCounts.ToDictionary(kv => kv.Key, kv => (object)kv.Value),
                ["perCategoryAvg"] = pfOut,
                ["determinismChecked"] = detChecked, ["determinismFail"] = detFail
            };
            return outD;
        }

        static long Count(Dictionary<string, object> d, string k)
        {
            object v; if (!d.TryGetValue(k, out v)) return 0;
            return Convert.ToInt64(v);
        }

        static void Inc(Dictionary<string, object> d, string k)
        {
            if (k == null) k = "";
            d[k] = Count(d, k) + 1;
        }
    }
}
