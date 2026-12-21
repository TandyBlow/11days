using System;
using System.Collections.Generic;

namespace Day10
{
    public class DefenseRule
    {
        public bool enabled = true;
        public double range = 4.0;
        public double damage = 1.0;
        public double interval = 1.5;
        public double stunSeconds = 0;
        public int maxTargets = 1;
        public int rescueCount = 0;
        public double shieldSeconds = 0;
        public double slowMult = 1.0;
        public double heal = 0;
        public double durationSeconds = 0;
        public double intervalScale = 1.0;
        public bool requireFountainInRange = false;
        public string family = "";
        public double falloff = 1.0;              // per-target multiplier for AoE rules
        public double switchPenaltySeconds = 0.0; // extra delay when primary target changes
        public double wardMult = 1.0;             // shelter: incoming building damage multiplier
    }

    public class Day10Config
    {
        public const string Schema = "day10-config-1";

        // sim
        public int fixedRate = 60;
        public int seed = 20261217;
        public double maxDurationSeconds = 900;
        public double openingSeconds = 6.0;
        public double sampleInterval = 0.5;
        public double openingInfectSpread = 2.4;
        public double onsetJitter = 0.0;

        // waves
        public double waveGapSeconds = 12.0;
        public int wave3Min = 8;
        public int wave2Min = 3;
        public double[] weights3 = { 0.40, 0.32, 0.28 };
        public double[] weights2 = { 0.55, 0.45 };

        // population
        public bool legacyPopulationClamp = false;
        public int legacyMin = 20;
        public int legacyMax = 100;

        // resident
        public double walkSpeed = 2.4;
        public double plazaSpeed = 2.4;
        public double ashSeconds = 0.6;
        public double onsetSeconds = 0.5;
        public double exitInterval = 1.2;
        public double staggerSeconds = 0.12;
        public double windupSeconds = 0.6;
        public double attackInterval = 2.0;
        public double attackDamage = 1.0;
        public double baseHp = 3.0;
        public double stallRecomputeSeconds = 1.2;
        public double cellCapacity = 1.0;
        public double stunImmunitySeconds = 0.0;
        public int exitBatchSize = 1;             // residents leaving together per exit tick
        public bool exitResetPerWave = false;     // each wave restarts house exit index
        public int rimAttackCapacity = 0;         // max simultaneous fountain attackers (0 = unlimited)

        // fountain
        public double fountainMaxDurability = 100.0;
        public double tier75 = 75.0;
        public double tier50 = 50.0;
        public double tier25 = 25.0;

        // caps
        public double capMaxSlow = 0.55;            // lowest allowed move multiplier (i.e. at most 45% slow)
        public double capMinHasteIntervalScale = 0.55; // fastest allowed attack interval scale
        public double capMaxHealsPerSecond = 1.0;
        public int capMaxShieldStack = 1;
        public double capSameFamilyHitCooldown = 0.0;
        public double capMaxRescuesPerSecond = 0.0;
        public double capShieldReapplySeconds = 0.0;
        public int capMaxActivePerFamily = 0;
        public double capStunDiminishWindow = 0.0;
        public double capStunDiminishFactor = 1.0;
        public double capStunDiminishMin = 1.0;

        // decoration rules (balance experiment defaults, see reports/balance)
        public DefenseRule lamp = new DefenseRule { range = 6.0, damage = 2.0, interval = 0.9, maxTargets = 2 };
        public DefenseRule tree = new DefenseRule { range = 4.5, damage = 1.5, interval = 5.0, stunSeconds = 2.5, maxTargets = 5 };
        public DefenseRule flowerbed = new DefenseRule { range = 4.5, interval = 6.0, rescueCount = 1, maxTargets = 1 };
        public DefenseRule angel = new DefenseRule { range = 5.5, interval = 8.0, shieldSeconds = 4.0, slowMult = 0.5 };
        public DefenseRule shelter = new DefenseRule { range = 5.0, interval = 1.0, wardMult = 0.65 };
        public DefenseRule barrier = new DefenseRule { range = 3.0, interval = 1.0, slowMult = 0.7, durationSeconds = 1.0 };
        public DefenseRule passive = new DefenseRule { enabled = false };

        // shop rules
        public DefenseRule shopSupply = new DefenseRule { family = "supply", range = 12.0, interval = 5.0, heal = 1.0, requireFountainInRange = true };
        public DefenseRule shopPurify = new DefenseRule { family = "purify", range = 6.0, interval = 8.0, rescueCount = 1, maxTargets = 1 };
        public DefenseRule shopHaste = new DefenseRule { family = "haste", range = 6.5, interval = 8.0, durationSeconds = 5.0, intervalScale = 0.6 };
        public DefenseRule shopSlow = new DefenseRule { family = "slow", range = 6.5, interval = 7.0, durationSeconds = 4.0, slowMult = 0.5 };
        public Dictionary<string, string> shopStyleFamilies = new Dictionary<string, string>();
        public Dictionary<string, string> shopBaseFamilies = new Dictionary<string, string>();

        // kira
        public bool kiraHolyFireEnabled = true;
        public bool kiraAutoCast = true;
        public double kiraAutoDelayAfterWave3 = 3.0;
        public double kiraRadius = 9.5;
        public double kiraCooldown = 25.0;
        public double kiraCastSeconds = 1.2;
        public double kiraExhaustSeconds = 8.0;
        public int kiraMaxRescueTargets = 60;
        public bool kiraCleanseDust = true;
        public bool kiraActiveButtonEnabled = true;
        public double kiraKindleSeconds = 2.5;
        public double kiraWaveKindleSeconds = 2.0;

        // marks
        public bool marksEnabled = true;
        public int maxFootprintsPerCell = 5;
        public int maxBloodPerCell = 3;
        public int maxAshPerCell = 3;
        public int maxRelics = 8;
        public double relicChance = 0.12;
        public double relicMinSpacing = 4.0;
        public double bloodOnHitChance = 0.6;
        public bool bloodFadeEnabled = false;

        // broken road
        public bool tempPathEnabled = false;
        public double tempPathCostPerCell = 1.0;

        // ending mapping
        public bool endingRequireHeartForTrue = true;
        public string endingTrueRescueSource = "any"; // any | holy_fire
        public string endingScheme = "r6";             // r6 | A | B | C | D
        public double endingRescueRatio = 0.0;         // 0..1
        public int endingMinRescued = 0;
        public bool endingNgPlus = false;

        // A.4 destruction battle
        public string battleMode = "fountain";
        public DestructionConfig destruction = new DestructionConfig();

        public Dictionary<string, object> raw = new Dictionary<string, object>();

        public static Day10Config Default()
        {
            var c = new Day10Config();
            c.InitDefaultMaps();
            return c;
        }

        void InitDefaultMaps()
        {
            shopStyleFamilies.Clear();
            shopStyleFamilies["r60_clock_shop"] = "clock_shop";
            shopStyleFamilies["r60_dessert_house"] = "bakery";
            shopStyleFamilies["r60_ice_cream"] = "bakery";
            shopStyleFamilies["r60_herbalist"] = "flower_shop";
            shopStyleFamilies["r60_pottery"] = "cafe";
            shopStyleFamilies["r60_wine_bar"] = "cafe";
            shopStyleFamilies["r60_carpenter"] = "cafe";
            shopStyleFamilies["r60_seafood_restaurant"] = "bakery";
            shopStyleFamilies["r60_barber"] = "cafe";
            shopStyleFamilies["r60_shell_souvenir"] = "clock_shop";
            shopStyleFamilies["r60_tailor"] = "cafe";
            shopStyleFamilies["r60_instrument_shop"] = "clock_shop";
            shopStyleFamilies["r60_fish_stall"] = "bakery";
            shopStyleFamilies["r60_flower_cart"] = "flower_shop";
            shopStyleFamilies["r60_lemonade_cart"] = "cafe";
            shopStyleFamilies["r60_vegetable_stall"] = "bakery";
            shopStyleFamilies["r56_flower_shop"] = "flower_shop";
            shopStyleFamilies["r56_cafe"] = "cafe";
            shopStyleFamilies["r56_fish_shop"] = "bakery";
            shopStyleFamilies["r56_grocery"] = "bakery";
            shopStyleFamilies["r56_fruit_shop"] = "bakery";
            shopStyleFamilies["r56_bookstore"] = "cafe";
            shopStyleFamilies["r54_bakery_6x6"] = "bakery";

            shopBaseFamilies.Clear();
            shopBaseFamilies["bakery"] = "bakery";
            shopBaseFamilies["flower_shop"] = "flower_shop";
            shopBaseFamilies["cafe"] = "cafe";
            shopBaseFamilies["pottery_shop"] = "clock_shop";
            shopBaseFamilies["stall"] = "bakery";
            shopBaseFamilies["grocery"] = "bakery";
            shopBaseFamilies["fish_shop"] = "bakery";
            shopBaseFamilies["coastal_restaurant"] = "bakery";
        }

        public static Day10Config Load(string json)
        {
            var cfg = new Day10Config();
            cfg.InitDefaultMaps();
            if (!string.IsNullOrEmpty(json))
            {
                var root = Json.Obj(Json.Parse(json));
                if (root != null) cfg.MergeRaw(root);
            }
            return cfg;
        }

        public void MergeRaw(Dictionary<string, object> overrides)
        {
            if (overrides == null) return;
            raw = MergeDict(raw, overrides);
            ApplyRaw();
        }

        static Dictionary<string, object> MergeDict(Dictionary<string, object> baseD, Dictionary<string, object> over)
        {
            var outD = new Dictionary<string, object>();
            if (baseD != null) foreach (var kv in baseD) outD[kv.Key] = CloneVal(kv.Value);
            if (over != null)
            {
                foreach (var kv in over)
                {
                    var bd = outD.ContainsKey(kv.Key) ? outD[kv.Key] as Dictionary<string, object> : null;
                    var od = kv.Value as Dictionary<string, object>;
                    if (bd != null && od != null) outD[kv.Key] = MergeDict(bd, od);
                    else outD[kv.Key] = CloneVal(kv.Value);
                }
            }
            return outD;
        }

        static object CloneVal(object o)
        {
            var d = o as Dictionary<string, object>;
            if (d != null) return MergeDict(d, null);
            var l = o as List<object>;
            if (l != null) return new List<object>(l);
            return o;
        }

        static Dictionary<string, object> Sub(Dictionary<string, object> raw, string key)
        {
            if (raw == null) return null;
            object v;
            if (raw.TryGetValue(key, out v)) return v as Dictionary<string, object>;
            return null;
        }

        static double[] Nums(Dictionary<string, object> d, string k, double[] fallback)
        {
            if (d == null) return fallback;
            var arr = Json.Arr(d.ContainsKey(k) ? d[k] : null);
            if (arr == null || arr.Count == 0) return fallback;
            var r = new double[arr.Count];
            for (int i = 0; i < arr.Count; i++) r[i] = Convert.ToDouble(arr[i], System.Globalization.CultureInfo.InvariantCulture);
            return r;
        }

        void ApplyRaw()
        {
            var sim = Sub(raw, "sim");
            if (sim != null)
            {
                fixedRate = Math.Max(1, Json.Int(sim, "fixedRate", fixedRate));
                seed = Json.Int(sim, "seed", seed);
                maxDurationSeconds = Json.Num(sim, "maxDurationSeconds", maxDurationSeconds);
                openingSeconds = Json.Num(sim, "openingSeconds", openingSeconds);
                sampleInterval = Json.Num(sim, "sampleInterval", sampleInterval);
                openingInfectSpread = Json.Num(sim, "openingInfectSpread", openingInfectSpread);
                onsetJitter = Json.Num(sim, "onsetJitter", onsetJitter);
            }
            var waves = Sub(raw, "waves");
            if (waves != null)
            {
                waveGapSeconds = Json.Num(waves, "gapSeconds", waveGapSeconds);
                wave3Min = Json.Int(waves, "min3", wave3Min);
                wave2Min = Json.Int(waves, "min2", wave2Min);
                weights3 = Nums(waves, "weights3", weights3);
                weights2 = Nums(waves, "weights2", weights2);
            }
            var pop = Sub(raw, "population");
            if (pop != null)
            {
                legacyPopulationClamp = Json.Bool(pop, "legacyClamp", legacyPopulationClamp);
                legacyMin = Json.Int(pop, "legacyMin", legacyMin);
                legacyMax = Json.Int(pop, "legacyMax", legacyMax);
            }
            var res = Sub(raw, "resident");
            if (res != null)
            {
                walkSpeed = Json.Num(res, "walkSpeed", walkSpeed);
                plazaSpeed = Json.Num(res, "plazaSpeed", plazaSpeed);
                ashSeconds = Json.Num(res, "ashSeconds", ashSeconds);
                onsetSeconds = Json.Num(res, "onsetSeconds", onsetSeconds);
                exitInterval = Json.Num(res, "exitInterval", exitInterval);
                staggerSeconds = Json.Num(res, "staggerSeconds", staggerSeconds);
                windupSeconds = Json.Num(res, "windupSeconds", windupSeconds);
                attackInterval = Json.Num(res, "attackInterval", attackInterval);
                attackDamage = Json.Num(res, "attackDamage", attackDamage);
                baseHp = Json.Num(res, "baseHp", baseHp);
                stallRecomputeSeconds = Json.Num(res, "stallRecomputeSeconds", stallRecomputeSeconds);
                cellCapacity = Json.Num(res, "cellCapacity", cellCapacity);
                stunImmunitySeconds = Json.Num(res, "stunImmunitySeconds", stunImmunitySeconds);
                exitBatchSize = Math.Max(1, Json.Int(res, "exitBatchSize", exitBatchSize));
                exitResetPerWave = Json.Bool(res, "exitResetPerWave", exitResetPerWave);
                rimAttackCapacity = Json.Int(res, "rimAttackCapacity", rimAttackCapacity);
            }
            var f = Sub(raw, "fountain");
            if (f != null)
            {
                fountainMaxDurability = Json.Num(f, "maxDurability", fountainMaxDurability);
                tier75 = Json.Num(f, "tier75", tier75);
                tier50 = Json.Num(f, "tier50", tier50);
                tier25 = Json.Num(f, "tier25", tier25);
            }
            var def = Sub(raw, "defense");
            if (def != null)
            {
                ApplyRule(Sub(def, "lamp"), lamp);
                ApplyRule(Sub(def, "tree"), tree);
                ApplyRule(Sub(def, "flowerbed"), flowerbed);
                ApplyRule(Sub(def, "angel"), angel);
                if (Sub(def, "shelter") != null) { shelter.enabled = true; ApplyRule(Sub(def, "shelter"), shelter); }
                if (Sub(def, "barrier") != null) { barrier.enabled = true; ApplyRule(Sub(def, "barrier"), barrier); }
                var caps = Sub(def, "caps");
                if (caps != null)
                {
                    capMaxSlow = Json.Num(caps, "maxSlow", capMaxSlow);
                    capMinHasteIntervalScale = Json.Num(caps, "minHasteIntervalScale", capMinHasteIntervalScale);
                    capMaxHealsPerSecond = Json.Num(caps, "maxHealsPerSecond", capMaxHealsPerSecond);
                    capMaxShieldStack = Json.Int(caps, "maxShieldStack", capMaxShieldStack);
                    capSameFamilyHitCooldown = Json.Num(caps, "sameFamilyHitCooldown", capSameFamilyHitCooldown);
                    capMaxRescuesPerSecond = Json.Num(caps, "maxRescuesPerSecond", capMaxRescuesPerSecond);
                    capShieldReapplySeconds = Json.Num(caps, "shieldReapplySeconds", capShieldReapplySeconds);
                    capMaxActivePerFamily = Json.Int(caps, "maxActivePerFamily", capMaxActivePerFamily);
                    capStunDiminishWindow = Json.Num(caps, "stunDiminishWindow", capStunDiminishWindow);
                    capStunDiminishFactor = Json.Num(caps, "stunDiminishFactor", capStunDiminishFactor);
                    capStunDiminishMin = Json.Num(caps, "stunDiminishMin", capStunDiminishMin);
                }
            }
            var shops = Sub(raw, "shops");
            if (shops != null)
            {
                ApplyRule(Sub(shops, "bakery"), shopSupply);
                ApplyRule(Sub(shops, "flower_shop"), shopPurify);
                ApplyRule(Sub(shops, "cafe"), shopHaste);
                ApplyRule(Sub(shops, "clock_shop"), shopSlow);
                var sf = Sub(shops, "styleFamilies");
                if (sf != null) foreach (var kv in sf) if (kv.Value is string s) shopStyleFamilies[kv.Key] = s;
                var bf = Sub(shops, "baseFamilies");
                if (bf != null) foreach (var kv in bf) if (kv.Value is string s) shopBaseFamilies[kv.Key] = s;
            }
            var kira = Sub(raw, "kira");
            if (kira != null)
            {
                var hf = Sub(kira, "holyFire");
                if (hf != null)
                {
                    kiraHolyFireEnabled = Json.Bool(hf, "enabled", kiraHolyFireEnabled);
                    kiraAutoCast = Json.Bool(hf, "autoCast", kiraAutoCast);
                    kiraAutoDelayAfterWave3 = Json.Num(hf, "autoDelayAfterWave3", kiraAutoDelayAfterWave3);
                    kiraRadius = Json.Num(hf, "radius", kiraRadius);
                    kiraCooldown = Json.Num(hf, "cooldown", kiraCooldown);
                    kiraCastSeconds = Json.Num(hf, "castSeconds", kiraCastSeconds);
                    kiraExhaustSeconds = Json.Num(hf, "exhaustSeconds", kiraExhaustSeconds);
                    kiraMaxRescueTargets = Json.Int(hf, "maxRescueTargets", kiraMaxRescueTargets);
                    kiraCleanseDust = Json.Bool(hf, "cleanseDust", kiraCleanseDust);
                    kiraActiveButtonEnabled = Json.Bool(hf, "activeButtonEnabled", kiraActiveButtonEnabled);
                }
                kiraKindleSeconds = Json.Num(kira, "kindleSeconds", kiraKindleSeconds);
                kiraWaveKindleSeconds = Json.Num(kira, "waveKindleSeconds", kiraWaveKindleSeconds);
            }
            var marks = Sub(raw, "marks");
            if (marks != null)
            {
                marksEnabled = Json.Bool(marks, "enabled", marksEnabled);
                maxFootprintsPerCell = Json.Int(marks, "maxFootprintsPerCell", maxFootprintsPerCell);
                maxBloodPerCell = Json.Int(marks, "maxBloodPerCell", maxBloodPerCell);
                maxAshPerCell = Json.Int(marks, "maxAshPerCell", maxAshPerCell);
                maxRelics = Json.Int(marks, "maxRelics", maxRelics);
                relicChance = Json.Num(marks, "relicChance", relicChance);
                relicMinSpacing = Json.Num(marks, "relicMinSpacing", relicMinSpacing);
                bloodOnHitChance = Json.Num(marks, "bloodOnHitChance", bloodOnHitChance);
                bloodFadeEnabled = Json.Bool(marks, "bloodFade", bloodFadeEnabled);
            }
            var br = Sub(raw, "brokenRoad");
            if (br != null)
            {
                tempPathEnabled = Json.Bool(br, "tempPathEnabled", tempPathEnabled);
                tempPathCostPerCell = Json.Num(br, "tempPathCostPerCell", tempPathCostPerCell);
            }
            var ending = Sub(raw, "ending");
            if (ending != null)
            {
                endingRequireHeartForTrue = Json.Bool(ending, "requireHeartForTrue", endingRequireHeartForTrue);
                endingTrueRescueSource = Json.Str(ending, "trueRescueSource", endingTrueRescueSource);
                endingScheme = Json.Str(ending, "scheme", endingScheme);
                endingRescueRatio = Json.Num(ending, "rescueRatio", endingRescueRatio);
                endingMinRescued = Json.Int(ending, "minRescued", endingMinRescued);
                endingNgPlus = Json.Bool(ending, "ngPlus", endingNgPlus);
            }
            var battle = Sub(raw, "battle");
            if (battle != null) battleMode = Json.Str(battle, "mode", battleMode);
            if (raw.ContainsKey("mode") && raw["mode"] is string modeStr) battleMode = modeStr;
            var destroy = Sub(raw, "destruction");
            if (destroy != null) destruction.Apply(destroy);
        }

        static void ApplyRule(Dictionary<string, object> d, DefenseRule r)
        {
            if (d == null) return;
            r.enabled = Json.Bool(d, "enabled", r.enabled);
            r.range = Json.Num(d, "range", r.range);
            r.damage = Json.Num(d, "damage", r.damage);
            r.interval = Json.Num(d, "interval", r.interval);
            r.stunSeconds = Json.Num(d, "stunSeconds", r.stunSeconds);
            r.maxTargets = Json.Int(d, "maxTargets", r.maxTargets);
            r.rescueCount = Json.Int(d, "rescueCount", r.rescueCount);
            r.shieldSeconds = Json.Num(d, "shieldSeconds", r.shieldSeconds);
            r.slowMult = Json.Num(d, "slowMult", r.slowMult);
            r.heal = Json.Num(d, "heal", r.heal);
            r.durationSeconds = Json.Num(d, "durationSeconds", r.durationSeconds);
            r.intervalScale = Json.Num(d, "intervalScale", r.intervalScale);
            r.requireFountainInRange = Json.Bool(d, "requireFountainInRange", r.requireFountainInRange);
            r.family = Json.Str(d, "family", r.family);
            r.falloff = Json.Num(d, "falloff", r.falloff);
            r.switchPenaltySeconds = Json.Num(d, "switchPenaltySeconds", r.switchPenaltySeconds);
            r.wardMult = Json.Num(d, "wardMult", r.wardMult);
        }

        public Dictionary<string, object> ToRaw()
        {
            // return the merged raw plus resolved defaults for hashing/export
            return MergeDict(raw, null);
        }
    }
}
