using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Day10
{
    /// <summary>Leave-one-out contribution analysis: base run + one run per non-road building removed.</summary>
    public static class ContributionRunner
    {
        public static Dictionary<string, object> Run(Snapshot snap, Day10Config cfg, int workers = 4, string kinds = null)
        {
            var baseSim = new Simulation(snap.Clone(), cfg);
            baseSim.Run();
            var baseRow = Metrics(baseSim);
            var wanted = new HashSet<string>();
            if (!string.IsNullOrEmpty(kinds))
                foreach (var k in kinds.Split(',')) if (k.Trim().Length > 0) wanted.Add(k.Trim().ToLowerInvariant());

            var indices = new List<int>();
            for (int i = 0; i < snap.buildings.Count; i++)
            {
                var b = snap.buildings[i];
                if (b.kind == BuildingKind.Road) continue;
                if (wanted.Count > 0 && !wanted.Contains(b.kind.ToString().ToLowerInvariant())) continue;
                indices.Add(i);
            }
            var results = new Dictionary<string, object>[indices.Count];
            var opts = new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, workers) };
            Parallel.For(0, indices.Count, opts, k =>
            {
                int bi = indices[k];
                var clone = snap.Clone();
                var target = clone.buildings[bi];
                clone.buildings.RemoveAt(bi);
                var sim = new Simulation(clone, cfg);
                sim.Run();
                var m = Metrics(sim);
                var delta = new Dictionary<string, object>
                {
                    ["outcomeChanged"] = !Equals(m["outcome"], baseRow["outcome"]),
                    ["endingChanged"] = !Equals(m["ending"], baseRow["ending"]),
                    ["durationDelta"] = Math.Round(Convert.ToDouble(m["durationSeconds"]) - Convert.ToDouble(baseRow["durationSeconds"]), 3),
                    ["fountainDelta"] = Math.Round(Convert.ToDouble(m["fountainDurability"]) - Convert.ToDouble(baseRow["fountainDurability"]), 3),
                    ["rescuedDelta"] = Convert.ToInt32(m["rescued"]) - Convert.ToInt32(baseRow["rescued"]),
                    ["dissipatedDelta"] = Convert.ToInt32(m["dissipated"]) - Convert.ToInt32(baseRow["dissipated"]),
                    ["attacksDelta"] = Convert.ToInt32(m["attacksLanded"]) - Convert.ToInt32(baseRow["attacksLanded"])
                };
                results[k] = new Dictionary<string, object>
                {
                    ["building"] = bi, ["uid"] = target.uid, ["kind"] = target.kind.ToString().ToLowerInvariant(),
                    ["id"] = target.id, ["name"] = target.name, ["styleId"] = target.styleId,
                    ["removed"] = m, ["delta"] = delta
                };
            });
            var rows = new List<object>();
            for (int k = 0; k < indices.Count; k++)
            {
                int bi = indices[k];
                var b = snap.buildings[bi];
                var row = results[k];
                row["family"] = FamilyOf(baseSim, bi, b);
                row["baseContribution"] = BaseContribution(baseSim, bi, b);
                rows.Add(row);
            }
            var baseContribution = new Dictionary<string, object>();
            foreach (var r in baseSim.result.summary.perDecoShop)
                if (Convert.ToInt32(r["building"]) >= 0) baseContribution[Convert.ToInt32(r["building"]).ToString()] = r;
            return new Dictionary<string, object>
            {
                ["schema"] = "day10-contribution-1",
                ["base"] = baseRow,
                ["baseRow"] = baseRow,
                ["basePerDecoShop"] = new List<object>(baseSim.result.summary.perDecoShop.ConvertAll(x => (object)x)),
                ["rows"] = rows,
                ["counts"] = new Dictionary<string, object>
                {
                    ["buildings"] = snap.buildings.Count, ["analyzed"] = indices.Count, ["workers"] = workers
                }
            };
        }

        static Dictionary<string, object> Metrics(Simulation sim)
        {
            var s = sim.result.summary;
            return new Dictionary<string, object>
            {
                ["outcome"] = s.outcome, ["ending"] = s.ending, ["endingControl"] = s.endingControl,
                ["durationSeconds"] = s.durationSeconds, ["fountainDurability"] = s.fountainDurability,
                ["fountainTier"] = s.fountainTier, ["rescued"] = s.rescued, ["dissipated"] = s.dissipated,
                ["rescuedRatio"] = Math.Round(s.rescued / (double)Math.Max(1, s.reachableResidents), 4),
                ["attacksLanded"] = s.attacksLanded, ["damageToFountain"] = s.damageToFountain,
                ["fountainHealed"] = s.fountainHealed, ["kiraCasts"] = s.kiraCasts, ["kiraRescued"] = s.kiraRescued
            };
        }

        static string FamilyOf(Simulation sim, int bi, SnapshotBuilding b)
        {
            if (b.kind == BuildingKind.Residence) return "residence";
            if (b.kind == BuildingKind.Shop)
            {
                var s = sim.result.summary.perDecoShop.Find(x => Convert.ToInt32(x["building"]) == bi);
                return s != null ? Convert.ToString(s["family"]) : "shop";
            }
            if (b.kind == BuildingKind.Decoration)
            {
                var s = sim.result.summary.perDecoShop.Find(x => Convert.ToInt32(x["building"]) == bi);
                return s != null ? Convert.ToString(s["family"]) : "deco";
            }
            return b.kind.ToString().ToLowerInvariant();
        }

        static Dictionary<string, object> BaseContribution(Simulation sim, int bi, SnapshotBuilding b)
        {
            if (b.kind == BuildingKind.Residence)
            {
                foreach (var h in sim.result.summary.perHouse)
                    if (Convert.ToInt32(h["house"]) == bi)
                        return new Dictionary<string, object>
                        {
                            ["pop"] = h["pop"], ["spawned"] = h["spawned"], ["dissipated"] = h["dissipated"],
                            ["rescued"] = h["rescued"], ["attacks"] = h["attacks"], ["damage"] = h["damage"],
                            ["routeDistance"] = h["routeDistance"], ["avgPathCells"] = h["avgPathCells"],
                            ["exposureSeconds"] = h["exposureSeconds"]
                        };
                return new Dictionary<string, object>();
            }
            foreach (var d in sim.result.summary.perDecoShop)
                if (Convert.ToInt32(d["building"]) == bi)
                    return new Dictionary<string, object>
                    {
                        ["triggers"] = d["triggers"], ["damage"] = d["damage"], ["kills"] = d["kills"],
                        ["rescues"] = d["rescues"], ["heals"] = d["heals"], ["hastedTargets"] = d["hastedTargets"],
                        ["slowed"] = d["slowed"], ["shieldCancels"] = d["shieldCancels"]
                    };
            return new Dictionary<string, object>();
        }
    }
}
