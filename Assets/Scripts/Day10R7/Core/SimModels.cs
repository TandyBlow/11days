using System;
using System.Collections.Generic;

namespace Day10
{
    public class Resident
    {
        public int id;
        public int houseBuilding;   // building index in snapshot
        public int houseSlot;       // index in layout.houses
        public int wave;            // 0-based
        public int seqInHouse;
        public string profession, hair, apron, hat;

        // scheduled (inside house) -> onset -> ash -> queued -> moving -> waiting -> toSlot -> attacking -> dissipating -> dead/rescued/stranded
        public string state = "scheduled";
        public double tOnset, tAsh, tSpawn;
        public bool onsetEmitted, ashEmitted, spawned;

        public int cell = -1;
        public int fromCell = -1, toCell = -1;
        public bool moving;
        public double tMoveStart, tMoveEnd;
        public string zone = "";        // road | plaza
        public int roadFrom, roadTo;

        public int reservedSlot = -1;
        public int waitCell = -1;
        public List<int> plazaPath;
        public int plazaPathIdx;
        public bool inPlaza;
        public bool slotAnnounced;

        public double tArriveSlot = -1;
        public double nextWindupAt = 0;
        public bool windingUp;
        public double tWindupEnd = 0;

        public double hp, maxHp;
        public double slowMult = 1.0, slowUntil = -1;
        public double stunUntil = -1;
        public double attackPausedUntil = -1;
        public double waitRetryAt = -1;
        public double lastWaitEventAt = -10;
        public string lastWaitReason = "";
        public int waitCount = 0;

        public int footSeq;
        public int hitSeq;
        public int moveCount;
        public int lastDir = -1;
        public int turns;
        public int pathCells = -1;
        public double exposure;
        public double controlExposure;
        public double stunImmuneUntil = -1;
        public int stunChain = 0;
        public double stunChainUntil = -1;
        public bool attackToken = false;
        public double shieldNextAllowedAt = -1;
        public double lampNextHitAt = -1;
        public double treeNextHitAt = -1;
        public int attackPausedBy = -1;

        public bool resolved;
        public string finalState; // dissipated | rescued
        public string cause;
        public double tResolved = -1;
        public double tDissipateEnd = -1;

        public double SpeedMultAt(double t)
        {
            return (t < slowUntil) ? slowMult : 1.0;
        }
    }

    public class DecoState
    {
        public int buildingIndex;
        public int uid;
        public string id;
        public string name;
        public string styleId;
        public string family;
        public DefenseRule rule;
        public bool active;
        public double cx, cy;
        public double nextFireAt = 0;
        public double awakenAt = -1;
        public double lastTriggerAt = -1;
        public double lastEndAt = -1;
        // active haste buffs from shops
        public List<HasteBuff> hasteBuffs = new List<HasteBuff>();
        // active shield window
        public double shieldUntil = -1;
        public int lastPrimaryTargetId = -1;
    }

    public class HasteBuff
    {
        public int shopBuilding;
        public double until;
        public double intervalScale;
    }

    public class ShopState
    {
        public int buildingIndex;
        public string id;
        public string name;
        public string styleId;
        public string family;
        public DefenseRule rule;
        public bool active;
        public double cx, cy;
        public double nextFireAt = -1;
        public double lastTriggerAt = -1;
        public double awakenAt = -1;
        public bool destroyed = false;
    }

    public class Mark
    {
        public int id;
        public string kind; // foot | blood | ash | relic
        public int cell;
        public double x, y; // local 0..1
        public string side;
        public string variant;
        public double t;
        public bool removed;
    }

    public static class Ev
    {
        public static Dictionary<string, object> Make(string type, double t)
        {
            return new Dictionary<string, object> { ["type"] = type, ["t"] = Math.Round(t, 4) };
        }
        public static Dictionary<string, object> Add(Dictionary<string, object> e, string k, object v)
        {
            e[k] = v;
            return e;
        }
        public static object Round(double d, int digits = 4)
        {
            return Math.Round(d, digits);
        }
    }

    public class SimCounts
    {
        public int total, reachable, stranded;
        public int notDeparted, inTransit, waiting, attacking, dissipated, rescued;
        public int notDepartedReachable;
    }

    public class SimSummary
    {
        public string outcome;       // victory | defeat | empty | blocked | timeout
        public string ending;        // good | bad | true | none (configured scheme)
        public string r6LegacyEnding; // computed by 059c719 rules for reference
        public string endingControl; // Phase A / R6 control ending (scheme r6)
        public string endingScheme = "r6";
        public double rescueRatio;
        public Dictionary<string, object> endingEval = new Dictionary<string, object>();
        public string outcomeReason = "";
        public double durationSeconds;
        public double fountainDurability;
        public int fountainTier;
        public int populationTotal;
        public int residentsTotal;
        public int reachableResidents;
        public int strandedResidents;
        public int dissipated;
        public int rescued;
        public Dictionary<string, int> dissipatedByCause = new Dictionary<string, int>();
        public Dictionary<string, int> rescuedByCause = new Dictionary<string, int>();
        public int attacksLanded;
        public double damageToFountain;
        public double fountainHealed;
        public int wavesSpawned;
        public int waveCount;
        public List<Dictionary<string, object>> perWave = new List<Dictionary<string, object>>();
        public List<Dictionary<string, object>> perHouse = new List<Dictionary<string, object>>();
        public List<Dictionary<string, object>> perCategory = new List<Dictionary<string, object>>();
        public List<Dictionary<string, object>> perDecoShop = new List<Dictionary<string, object>>();
        public List<string> endingConflicts = new List<string>();
        public List<string> anomalies = new List<string>();
        public int kiraCasts;
        public int kiraRescued;
        public int marksFootprints, marksBlood, marksAsh, marksRelics;
        public int markEvictions;
        public double exposurePersonSeconds;
        public double controlExposurePersonSeconds;
        public int exposedResidents;
        public int cancelShield, cancelStun, cancelDeath, cancelRescue;
    }

    public class SimResult
    {
        public Snapshot snap;
        public Day10Config cfg;
        public LayoutInfo layout;
        public List<Resident> residents = new List<Resident>();
        public List<Dictionary<string, object>> events = new List<Dictionary<string, object>>();
        public List<Dictionary<string, object>> samples = new List<Dictionary<string, object>>();
        public List<Mark> marks = new List<Mark>();
        public SimSummary summary = new SimSummary();
        public List<Dictionary<string, object>> decoInfo = new List<Dictionary<string, object>>();
        public List<Dictionary<string, object>> houseInfo = new List<Dictionary<string, object>>();
        public Dictionary<string, object> diagnostics = new Dictionary<string, object>();
        public long endTick = -1;
    }
}
