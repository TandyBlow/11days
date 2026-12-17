using System.Collections.Generic;
using D10 = Day10;

namespace Day10R7
{
    // Normalizes the A.4 destroy-battle summary to the existing UI/harness vocabulary.
    // Raw A.4 outcome/ending stay available for reports and tests.
    public class R7BattleSummary
    {
        public Dictionary<string, object> data;
        public string rawOutcome = "";
        public string rawEnding = "none";
        public string outcome = "none";   // victory | defeat | empty | blocked | timeout | stalled | none
        public string ending = "none";    // good | bad | true | none
        public string outcomeReason = "";
        public string endingScheme = "a4_destroy";
        public bool invalid;
        public bool conservationOk = true;
        public bool heartBuilt, heartDestroyed, heartAlive;
        public double durationSeconds, damageDealt, rescueRatio, dissipationRatio;
        public int residentsTotal, reachableResidents, strandedResidents, strandedDuringBattle;
        public int rescued, dissipated, attacksLanded, totalSpawned, stuck;
        public int buildingsTotal, buildingsDestroyed, buildingsSurvived, residencesTotal, residencesDestroyed, shopsTotal, shopsDestroyed;
        public int populationTotal, populationRequested, populationAllocated, populationUnassigned;
        public string populationBasis = "";
        public int waveCount, kiraCasts, kiraRescued, events, blockedHouses;
        public readonly List<string> invalidReasons = new List<string>();
        public readonly List<string> anomalies = new List<string>();

        public R7BattleSummary(Dictionary<string, object> d)
        {
            data = d ?? new Dictionary<string, object>();
            rawOutcome = D10.Json.Str(data, "outcome", "none");
            rawEnding = D10.Json.Str(data, "ending", "none");
            outcomeReason = D10.Json.Str(data, "outcomeReason", "");
            invalid = D10.Json.Bool(data, "invalid", false);
            conservationOk = D10.Json.Bool(data, "conservationOk", true);
            durationSeconds = D10.Json.Num(data, "durationSeconds", 0);
            damageDealt = D10.Json.Num(data, "damageDealt", 0);
            rescueRatio = D10.Json.Num(data, "rescueRatio", 0);
            dissipationRatio = D10.Json.Num(data, "dissipationRatio", 0);
            residentsTotal = D10.Json.Int(data, "residentsTotal", 0);
            reachableResidents = D10.Json.Int(data, "reachableResidents", 0);
            strandedResidents = D10.Json.Int(data, "strandedResidents", 0);
            strandedDuringBattle = D10.Json.Int(data, "strandedDuringBattle", 0);
            rescued = D10.Json.Int(data, "rescued", 0);
            dissipated = D10.Json.Int(data, "dissipated", 0);
            attacksLanded = D10.Json.Int(data, "attacksLanded", 0);
            totalSpawned = D10.Json.Int(data, "totalSpawned", 0);
            stuck = D10.Json.Int(data, "stuck", 0);
            buildingsTotal = D10.Json.Int(data, "buildingsTotal", 0);
            buildingsDestroyed = D10.Json.Int(data, "buildingsDestroyed", 0);
            buildingsSurvived = D10.Json.Int(data, "buildingsSurvived", 0);
            residencesTotal = D10.Json.Int(data, "residencesTotal", 0);
            residencesDestroyed = D10.Json.Int(data, "residencesDestroyed", 0);
            shopsTotal = D10.Json.Int(data, "shopsTotal", 0);
            shopsDestroyed = D10.Json.Int(data, "shopsDestroyed", 0);
            heartBuilt = D10.Json.Bool(data, "heartBuilt", false);
            heartDestroyed = D10.Json.Bool(data, "heartDestroyed", false);
            heartAlive = D10.Json.Bool(data, "heartAlive", false);
            populationRequested = D10.Json.Int(data, "populationRequested", 0);
            populationAllocated = D10.Json.Int(data, "populationAllocated", 0);
            populationUnassigned = D10.Json.Int(data, "populationUnassigned", 0);
            populationBasis = D10.Json.Str(data, "populationBasis", "");
            populationTotal = populationRequested;
            kiraCasts = D10.Json.Int(data, "kiraCasts", 0);
            kiraRescued = D10.Json.Int(data, "kiraRescued", 0);
            blockedHouses = D10.Json.Int(data, "blockedHouses", 0);
            ReadList(data, "invalidReasons", invalidReasons);
            ReadList(data, "anomalies", anomalies);
            var wl = data.ContainsKey("perWave") ? data["perWave"] as List<object> : null;
            waveCount = wl != null ? wl.Count : 0;
            Map();
        }

        void Map()
        {
            if (rawOutcome == "bad") { outcome = "defeat"; ending = "bad"; }
            else if (rawOutcome == "normal") { outcome = "victory"; ending = "good"; }
            else if (rawOutcome == "true") { outcome = "victory"; ending = "true"; }
            else if (rawOutcome == "invalid")
            {
                outcome = invalidReasons.Contains("no_residents") ? "empty" : "blocked";
                ending = "none";
            }
            else if (rawOutcome == "timeout" || rawOutcome == "stalled")
            {
                outcome = rawOutcome; ending = "none";
            }
            else { outcome = "none"; ending = "none"; }
        }

        static void ReadList(Dictionary<string, object> d, string key, List<string> dst)
        {
            dst.Clear();
            var l = d.ContainsKey(key) ? d[key] as List<object> : null;
            if (l == null) return;
            foreach (object o in l) if (o != null) dst.Add(o.ToString());
        }
    }
}
