using System;
using System.Collections.Generic;

namespace Day10
{
    /// <summary>A.4 full-city destruction battle parameters.</summary>
    public class DestructionConfig
    {
        public string strategy = "B";              // A nearest | B slot-aware | C street sweep | D skip-home | E threat mix
        public bool skipOwnHouse = false;          // D behavior; can be enabled on top of B for A/B comparison
        public int slotCapacity = 1;               // monsters per adjacent-road attack slot
        public int maxAttackersResidence = 3;
        public int maxAttackersShop = 4;
        public int maxAttackersHeart = 6;
        public double queuePatienceSeconds = 1.5;  // A/C wait before spilling to next target
        public double retargetSeconds = 0.6;       // C/E re-evaluation cadence
        public double heartDiscoveryRadius = 12.0; // road distance at which ocean heart becomes known
        public double heartThreatWeight = 1.8;
        public double supportShopThreatWeight = 1.5;
        public double passiveShopThreatWeight = 1.1;
        public double homeThreatWeight = 0.9;
        public double maxRepairPerBuilding = 1.0;  // total hp one building can be repaired over the battle
        public double stageDamaged = 0.66;
        public double stageCritical = 0.33;
        public double hpResidenceSmall = 2;
        public double hpResidenceMedium = 3;
        public double hpResidenceLarge = 4;
        public double hpResidenceHuge = 5;
        public double hpShopSmall = 4;
        public double hpShopMedium = 5;
        public double hpShopLarge = 6;
        public double hpOceanHeart = 10;
        public Dictionary<string, double> hpByBaseId = new Dictionary<string, double>();
        public bool plazaWalkable = true;          // monsters may cross plaza pavement (not fountain)
        public double deadlockSeconds = 4.0;
        public double stallSeconds = 1.5;          // blocked longer than this -> retarget
        public bool endgameDetect = true;
        public double endgameAutoSpeed = 8.0;
        public double endgameCompressGap = 0.25;
        public bool emitPaths = true;              // target events include full route cells (preview)
        // R10 march mode
        public string battleMode = "destroy";     // destroy | march
        public double raidFraction = 0.0;
        public int raidHits = 5;
        public int provokeHits = 3;
        public double raidRadius = 5.0;
        public double raidRetrySeconds = 3.0;
        public bool provokeEnabled = false;
        public double provokeFraction = 0.5;
        public double provokeRadius = 6.0;
        public bool angerEnabled = false;
        public double angerSeconds = 2.5;
        public int slotSpacing = 1;
        public int maxFountainAttackers = 6;
        public double reactionMaxSeconds = 1.5;
        public double fountainDamage = 1.0;
        public int openingSpreadCells = 6;
        public double dawnSeconds = 0;            // march: survive until dawn -> survived (0 = off)

        public bool IsMarch
        {
            get { return string.Equals(battleMode, "march", StringComparison.OrdinalIgnoreCase); }
        }

        public void Apply(Dictionary<string, object> d)
        {
            if (d == null) return;
            strategy = Json.Str(d, "strategy", strategy);
            skipOwnHouse = Json.Bool(d, "skipOwnHouse", skipOwnHouse);
            slotCapacity = Math.Max(1, Json.Int(d, "slotCapacity", slotCapacity));
            maxAttackersResidence = Math.Max(1, Json.Int(d, "maxAttackersResidence", maxAttackersResidence));
            maxAttackersShop = Math.Max(1, Json.Int(d, "maxAttackersShop", maxAttackersShop));
            maxAttackersHeart = Math.Max(1, Json.Int(d, "maxAttackersHeart", maxAttackersHeart));
            queuePatienceSeconds = Json.Num(d, "queuePatienceSeconds", queuePatienceSeconds);
            retargetSeconds = Math.Max(0.05, Json.Num(d, "retargetSeconds", retargetSeconds));
            heartDiscoveryRadius = Json.Num(d, "heartDiscoveryRadius", heartDiscoveryRadius);
            heartThreatWeight = Json.Num(d, "heartThreatWeight", heartThreatWeight);
            supportShopThreatWeight = Json.Num(d, "supportShopThreatWeight", supportShopThreatWeight);
            passiveShopThreatWeight = Json.Num(d, "passiveShopThreatWeight", passiveShopThreatWeight);
            homeThreatWeight = Json.Num(d, "homeThreatWeight", homeThreatWeight);
            maxRepairPerBuilding = Json.Num(d, "maxRepairPerBuilding", maxRepairPerBuilding);
            stageDamaged = Json.Num(d, "stageDamaged", stageDamaged);
            stageCritical = Json.Num(d, "stageCritical", stageCritical);
            hpResidenceSmall = Json.Num(d, "hpResidenceSmall", hpResidenceSmall);
            hpResidenceMedium = Json.Num(d, "hpResidenceMedium", hpResidenceMedium);
            hpResidenceLarge = Json.Num(d, "hpResidenceLarge", hpResidenceLarge);
            hpResidenceHuge = Json.Num(d, "hpResidenceHuge", hpResidenceHuge);
            hpShopSmall = Json.Num(d, "hpShopSmall", hpShopSmall);
            hpShopMedium = Json.Num(d, "hpShopMedium", hpShopMedium);
            hpShopLarge = Json.Num(d, "hpShopLarge", hpShopLarge);
            hpOceanHeart = Json.Num(d, "hpOceanHeart", hpOceanHeart);
            var hb = Json.Obj(d.ContainsKey("hpByBaseId") ? d["hpByBaseId"] : null);
            if (hb != null) foreach (var kv in hb) hpByBaseId[kv.Key] = Convert.ToDouble(kv.Value, System.Globalization.CultureInfo.InvariantCulture);
            plazaWalkable = Json.Bool(d, "plazaWalkable", plazaWalkable);
            deadlockSeconds = Math.Max(0.5, Json.Num(d, "deadlockSeconds", deadlockSeconds));
            stallSeconds = Math.Max(0.1, Json.Num(d, "stallSeconds", stallSeconds));
            endgameDetect = Json.Bool(d, "endgameDetect", endgameDetect);
            endgameAutoSpeed = Math.Max(1.0, Json.Num(d, "endgameAutoSpeed", endgameAutoSpeed));
            endgameCompressGap = Math.Max(0.02, Json.Num(d, "endgameCompressGap", endgameCompressGap));
            emitPaths = Json.Bool(d, "emitPaths", emitPaths);
            battleMode = Json.Str(d, "battleMode", battleMode);
            raidFraction = Json.Num(d, "raidFraction", raidFraction);
            raidHits = Math.Max(1, Json.Int(d, "raidHits", raidHits));
            provokeHits = Math.Max(1, Json.Int(d, "provokeHits", provokeHits));
            raidRadius = Json.Num(d, "raidRadius", raidRadius);
            raidRetrySeconds = Json.Num(d, "raidRetrySeconds", raidRetrySeconds);
            provokeEnabled = Json.Bool(d, "provokeEnabled", provokeEnabled);
            provokeFraction = Json.Num(d, "provokeFraction", provokeFraction);
            provokeRadius = Json.Num(d, "provokeRadius", provokeRadius);
            angerEnabled = Json.Bool(d, "angerEnabled", angerEnabled);
            angerSeconds = Math.Max(0.2, Json.Num(d, "angerSeconds", angerSeconds));
            slotSpacing = Math.Max(1, Json.Int(d, "slotSpacing", slotSpacing));
            maxFountainAttackers = Math.Max(1, Json.Int(d, "maxFountainAttackers", maxFountainAttackers));
            reactionMaxSeconds = Math.Max(0, Json.Num(d, "reactionMaxSeconds", reactionMaxSeconds));
            fountainDamage = Math.Max(0.01, Json.Num(d, "fountainDamage", fountainDamage));
            openingSpreadCells = Math.Max(1, Json.Int(d, "openingSpreadCells", openingSpreadCells));
            dawnSeconds = Json.Num(d, "dawnSeconds", dawnSeconds);
        }

        public bool IsStrategyD()
        {
            return string.Equals(strategy, "D", StringComparison.OrdinalIgnoreCase);
        }
        public bool SkipHome
        {
            get { return skipOwnHouse || IsStrategyD(); }
        }
        public char StrategyChar
        {
            get
            {
                string s = (strategy ?? "B").Trim().ToUpperInvariant();
                return s.Length > 0 ? s[0] : 'B';
            }
        }
    }
}
