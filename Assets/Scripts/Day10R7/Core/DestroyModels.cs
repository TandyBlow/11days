using System;
using System.Collections.Generic;

namespace Day10
{
    /// <summary>A.4 monster: every monster is one resident turned to ash; id matches resident id.</summary>
    public class Monster
    {
        public int id;
        public int houseBuilding;
        public int houseSlot;
        public int wave = -1;
        public int seqInHouse;
        public string profession, hair, apron, hat;

        // scheduled | onset | ash | door | moving | waiting | attacking | stuck | dissipating | dissipated | rescued | stranded
        public string state = "scheduled";
        public double tOnset = -1, tAsh = -1, tSpawn = -1;
        public bool spawned;

        public int cell = -1;
        public int fromCell = -1, toCell = -1;
        public bool moving;
        public double tMoveStart, tMoveEnd;
        public string zone = "road";
        public bool countsInOcc;

        public List<int> path;
        public int pathIdx;

        public int targetBuilding = -1;
        public int targetSlot = -1;
        public int waitingForTarget = -1;
        public int approachFor = -1;
        public double queuePatienceAt = -1;
        public double retargetAt = -1;
        public bool heartKnown;
        public double blockedSince = -1;
        public double waitRetryAt = -1;
        public double lastWaitEventAt = -10;
        public string lastWaitReason = "";
        public int waitCount = 0;

        public double tArriveSlot = -1;
        public double nextWindupAt = 0;
        public bool windingUp;
        public double tWindupEnd = 0;

        public double hp, maxHp;
        public double slowMult = 1.0, slowUntil = -1;
        public double stunUntil = -1;
        public double attackPausedUntil = -1;
        public double stunImmuneUntil = -1;
        public int stunChain = 0;
        public double stunChainUntil = -1;
        public double shieldNextAllowedAt = -1;
        public double lampNextHitAt = -1;
        public double treeNextHitAt = -1;
        public int attackPausedBy = -1;

        public bool resolved;
        public string finalState = "";
        public string cause = "";
        public double tResolved = -1;
        public double tDissipateEnd = -1;

        // R10 march mode
        public bool prebattle, pendingProvoke;
        public double reactAt = -1, raidCooldownUntil = -1;
        public double speedScale = 1.0, prepScale = 1.0;
        public string role = "march";
        public int raidHitsLeft = 0, fountainSlot = -1, provokeDeco = -1;
        public double nextFountainWindupAt = 0;

        public int attacksLanded, hitsTaken, moveCount, footSeq, hitSeq, retargetCount, queueWaits;
        public int lastDir = -1;
        public double curStunStreak = 0, curPauseStreak = 0;

        public double SpeedMultAt(double t)
        {
            return (t < slowUntil) ? slowMult : 1.0;
        }
    }
}
