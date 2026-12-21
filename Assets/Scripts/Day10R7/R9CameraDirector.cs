using System;
using System.Collections.Generic;
using UnityEngine;
using D10 = Day10;

namespace Day10R7
{
    // R9 automatic battle camera: orthographic pan/zoom only, event-driven overview/street/close shots.
    // Reads live simulation state only (HP, stage, attackers, collapse state); never changes the battle.
    public class R9CameraDirector : MonoBehaviour
    {
        R7BattleController ctrl;
        R7BattleWorld world;
        Camera cam;
        CameraController cc;

        public bool Started { get; private set; }
        public bool ManualPaused { get; private set; }
        public bool ShakeEnabled = true;
        public string ShotType { get; private set; } = "none";

        float townMinX, townMinY, townMaxX, townMaxY;
        Vector3 townCenter;
        float townSize = 5f;
        float aspect = 16f / 9f;

        Vector3 curCenter, moveFromCenter, targetCenter;
        float curOrtho = 4f, moveFromOrtho, targetOrtho;
        Vector3 appliedPos;
        float appliedOrtho;
        float moveT = 1f, moveDur = 0.8f;
        float holdUntil;
        float shotStart;
        int focusBi = -1;
        float focusCollapseStart = -1f;
        bool focusCollapseDone;
        float lastOverviewAt = -10f;
        float lastFountainAt = -99f;
        int lastCloseBi = -1, closeStreak;
        float nextDecideAt;
        float startedAt;

        // shake
        float shakeT = -1f;
        float shakeDur = 0.42f, shakeAmp = 0.006f;

        // per-building tracking
        int nBuildings;
        float[] lastHitAt;
        int[] prevHits;
        float[] attackers, tti;
        float[] score;
        float[] collapseStartSeen;
        bool[] collapseCaptured;
        float[] clusterScore;
        float[] avoidUntil;

        // stats
        int shotsOverview, shotsStreet, shotsClose, shotsFountain, cuts, travels, manualPauses;
        int collapsesInFrame, collapsesTotal, collapsesSeenWhileFocused;
        int collapsesIdentifiable, collapsesFullHitToCollapse, collapsesArrivedLate, collapsesOffscreen;
        int collapsesInFrameArrived, collapsesSwitchedDuringCollapse;
        int collapsesFocusedArrived, collapsesFromFirstHit;
        int focusHitsAtBegin;
        float holdSum; int holdN;
        float lastHold, holdMin = 999f, holdMax;
        float maxOverviewHold, overviewHoldFrom; int longOverviewHolds;
        readonly List<object> shotLog = new List<object>();
        float lastShotLogAt;
        bool marchMode;
        bool ignoreManualInput;
        float[] firstHitAt;
        bool[] fullHitCandidate;
        int[] committedHits;
        float[] atSlot, collapseEta, firstHitDelay;
        string lastFountainStage = "";
        bool fountainStagePending;

        public void Initialize(R7BattleController c)
        {
            ctrl = c;
            world = c.world;
            marchMode = c != null && c.sim != null && c.sim.d != null && c.sim.d.IsMarch;
            ignoreManualInput = R7Day10Mode.HasArg("-r10ignoreinput");
            cam = Camera.main;
            if (cam == null) cam = FindObjectOfType<Camera>();
            cc = cam != null ? cam.GetComponent<CameraController>() : null;
            aspect = cam != null && cam.aspect > 0.1f ? cam.aspect : 16f / 9f;
            ComputeTownBounds();
            nBuildings = ctrl.snap != null ? ctrl.snap.buildings.Count : 0;
            lastHitAt = new float[nBuildings];
            prevHits = new int[nBuildings];
            attackers = new float[nBuildings];
            tti = new float[nBuildings];
            score = new float[nBuildings];
            collapseStartSeen = new float[nBuildings];
            collapseCaptured = new bool[nBuildings];
            clusterScore = new float[nBuildings];
            avoidUntil = new float[nBuildings];
            firstHitAt = new float[nBuildings];
            fullHitCandidate = new bool[nBuildings];
            committedHits = new int[nBuildings];
            atSlot = new float[nBuildings];
            collapseEta = new float[nBuildings];
            firstHitDelay = new float[nBuildings];
            lastFountainStage = c.sim != null ? c.sim.fountainStage ?? "" : "";
            for (int i = 0; i < nBuildings; i++) { lastHitAt[i] = -99f; collapseStartSeen[i] = -1f; collapseCaptured[i] = false; firstHitAt[i] = -1f; }
        }

        void ComputeTownBounds()
        {
            townMinX = float.MaxValue; townMinY = float.MaxValue; townMaxX = float.MinValue; townMaxY = float.MinValue;
            if (ctrl.snap == null || world == null) return;
            foreach (D10.SnapshotBuilding b in ctrl.snap.buildings)
            {
                Vector3[] pts =
                {
                    world.CellToWorld(b.x, b.y), world.CellToWorld(b.x + b.w, b.y),
                    world.CellToWorld(b.x, b.y + b.h), world.CellToWorld(b.x + b.w, b.y + b.h),
                };
                foreach (Vector3 p in pts)
                {
                    if (p.x < townMinX) townMinX = p.x; if (p.x > townMaxX) townMaxX = p.x;
                    if (p.y < townMinY) townMinY = p.y; if (p.y > townMaxY) townMaxY = p.y;
                }
            }
            if (townMinX > townMaxX) { townCenter = Vector3.zero; townSize = 4f; return; }
            townCenter = new Vector3((townMinX + townMaxX) * 0.5f, (townMinY + townMaxY) * 0.5f, 0f);
            float ex = (townMaxX - townMinX) * 0.5f, ey = (townMaxY - townMinY) * 0.5f;
            townSize = Mathf.Clamp(Mathf.Max(ey, ex / aspect) * 1.15f, 3.2f, 6.8f);
        }

        public void ResumeAuto()
        {
            if (!Started) return;
            ManualPaused = false;
            if (cam != null)
            {
                curCenter = new Vector3(cam.transform.position.x, cam.transform.position.y, 0f);
                curOrtho = cam.orthographicSize;
                appliedPos = cam.transform.position;
            }
            appliedOrtho = curOrtho;
            holdUntil = 0f;
            nextDecideAt = 0f;
            moveFromCenter = curCenter; moveFromOrtho = curOrtho; moveT = 1f;
            BeginShot("overview", -1, townCenter, townSize, 1.0f, false, false);
            holdUntil = Time.unscaledTime + (marchMode ? 3.0f : 6.2f);
        }

        public void ToggleShake()
        {
            ShakeEnabled = !ShakeEnabled;
            if (!ShakeEnabled) shakeT = -1f;
        }

        void LateUpdate()
        {
            if (!Started || ManualPaused || ctrl == null || world == null) return;
            if (cam == null) { cam = Camera.main; if (cam == null) return; cc = cam.GetComponent<CameraController>(); aspect = cam.aspect; }
            float udt = Time.unscaledDeltaTime;
            if (moveT < 1f)
            {
                moveT = Mathf.Min(1f, moveT + udt / Mathf.Max(0.05f, moveDur));
                float e = moveT * moveT * (3f - 2f * moveT);
                curCenter = Vector3.Lerp(moveFromCenter, targetCenter, e);
                curOrtho = Mathf.Lerp(moveFromOrtho, targetOrtho, e);
            }
            else
            {
                curCenter = targetCenter;
                curOrtho = targetOrtho;
            }
            Vector3 pos = curCenter;
            if (ShakeEnabled && shakeT >= 0f)
            {
                shakeT += udt;
                float k = 1f - Mathf.Clamp01(shakeT / shakeDur);
                if (k <= 0f) shakeT = -1f;
                else
                {
                    float a = shakeAmp * k * k;
                    pos.x += Mathf.Sin(shakeT * 47f) * a;
                    pos.y += Mathf.Cos(shakeT * 53f) * a * 0.7f;
                }
            }
            Vector3 cp = cam.transform.position;
            cam.transform.position = new Vector3(pos.x, pos.y, cp.z);
            cam.orthographicSize = Mathf.Max(0.2f, curOrtho);
            appliedPos = cam.transform.position;
            appliedOrtho = cam.orthographicSize;
        }

        public void Tick()
        {
            if (ctrl == null || world == null) return;
            if (!Started)
            {
                if (ctrl.opening != null && ctrl.opening.Active) return;
                if (ctrl.opening == null && !R7Day10Mode.HasArg("-r9cam") && !R7Day10Mode.HasArg("-r9light")) { enabled = false; return; }
                StartDirector();
            }
            if (ctrl.hud != null) ctrl.hud.SetCameraState(ManualPaused && Started, ShakeEnabled, Started);
            if (ManualPaused) return;
            if (ctrl.paused || ctrl.finished) return;
            float now = Time.unscaledTime;
            if (cam == null) return;

            // Manual camera input immediately pauses auto framing until the player resumes.
            bool moved = (cam.transform.position - appliedPos).sqrMagnitude > 1e-5f || Mathf.Abs(cam.orthographicSize - appliedOrtho) > 0.004f;
            if ((!ignoreManualInput && cc != null && cc.ManualInputWanted()) || moved)
            {
                ManualPaused = true;
                manualPauses++;
                if (ctrl.hud != null) ctrl.hud.SetCameraState(true, ShakeEnabled, true);
                return;
            }

            float simNow = (float)ctrl.sim.now;
            // collapse shake trigger on focused building
            if (focusBi >= 0 && focusBi < nBuildings)
            {
                int st = world.CollapseState(focusBi);
                bool cActive = st == 1 || st == 3;
                if (cActive && focusCollapseStart < 0f) { focusCollapseStart = simNow; if (ShakeEnabled) { shakeT = 0f; } }
                if ((st == 2 || st == 4) && !focusCollapseDone && focusCollapseStart >= 0f)
                {
                    focusCollapseDone = true;
                    holdUntil = Mathf.Max(now + 2.0f, shotStart + 4.4f); // ruin dwell
                }
            }
            if (now < nextDecideAt) return;
            nextDecideAt = now + 0.20f;
            Evaluate(now, simNow);
        }

        void StartDirector()
        {
            Started = true;
            startedAt = Time.unscaledTime;
            if (cam == null) return;
            curCenter = new Vector3(cam.transform.position.x, cam.transform.position.y, 0f);
            curOrtho = cam.orthographicSize;
            appliedPos = cam.transform.position;
            appliedOrtho = curOrtho;
            holdUntil = 0f;
            BeginShot("overview", -1, townCenter, townSize, 1.0f, false, true);
            holdUntil = Time.unscaledTime + (marchMode ? 3.0f : 6.2f);
        }

        void Evaluate(float now, float simNow)
        {
            D10.DestroySimulation sim = ctrl.sim;
            if (sim == null || sim.bHp == null || sim.L == null) return;
            float dps = (float)Math.Max(0.05, (ctrl.cfg != null ? ctrl.cfg.attackDamage / Math.Max(0.1, ctrl.cfg.attackInterval) : 0.5));
            float windupCfg = (float)(ctrl.cfg != null ? ctrl.cfg.windupSeconds : 0.4);
            for (int i = 0; i < nBuildings; i++) { attackers[i] = 0f; score[i] = 0f; tti[i] = 99f; clusterScore[i] = 0f; committedHits[i] = 0; atSlot[i] = 0f; collapseEta[i] = 99f; firstHitDelay[i] = 99f; }
            // live attackers per building from real monster state
            var ms = sim.monsters;
            for (int mi = 0; mi < ms.Count; mi++)
            {
                D10.Monster m = ms[mi];
                if (!m.spawned || m.resolved || m.state == "stranded" || m.state == "dissipating") continue;
                int tb = m.targetBuilding;
                if (tb >= 0 && tb < nBuildings && sim.bAlive != null && sim.bAlive[tb])
                {
                    attackers[tb] += m.windingUp ? 1.35f : 0.8f;
                    if (m.state == "attacking")
                    {
                        atSlot[tb] += 1f;
                        committedHits[tb] += Math.Max(0, m.raidHitsLeft);
                        float d0 = m.windingUp ? Mathf.Max(0f, (float)(m.tWindupEnd - simNow))
                            : Mathf.Max(0f, (float)(m.nextWindupAt - simNow)) + Mathf.Max(0.05f, windupCfg * (float)m.prepScale);
                        if (d0 < firstHitDelay[tb]) firstHitDelay[tb] = d0;
                    }
                }
            }
            float fcx = ctrl.snap.fx + ctrl.snap.fw * 0.5f, fcy = ctrl.snap.fy + ctrl.snap.fh * 0.5f;
            Vector3 fw = world.CellToWorld(fcx, fcy);
            int resNearFountain = 0;
            float r2 = world.CellRadiusWorld(5.5); r2 *= r2;
            for (int mi = 0; mi < ms.Count; mi++)
            {
                D10.Monster m = ms[mi];
                if (!m.spawned || m.resolved || m.state == "stranded") continue;
                double px, py;
                sim.PosOf(m, simNow, out px, out py);
                Vector3 p = world.CellToWorld(px, py);
                if ((p - fw).sqrMagnitude < r2) resNearFountain++;
            }
            bool anyCollapseActive = false;
            float bestScore = -1f; int bestBi = -1;
            float clusterBest = -1f; int clusterBi = -1;
            for (int i = 0; i < nBuildings; i++)
            {
                if (sim.bHp == null || i >= sim.bHp.Length) break;
                int hits = sim.bHitsTaken != null && i < sim.bHitsTaken.Length ? sim.bHitsTaken[i] : 0;
                if (hits != prevHits[i])
                {
                    prevHits[i] = hits; lastHitAt[i] = simNow;
                    if (firstHitAt[i] < 0f)
                    {
                        firstHitAt[i] = simNow;
                        // first hit must land after the camera arrived on a focused shot
                        if (fullHitCandidate[i] && !(focusBi == i && moveT >= 0.92f && (ShotType == "close" || ShotType == "street")))
                            fullHitCandidate[i] = false;
                    }
                }
                bool alive = sim.bAlive != null && i < sim.bAlive.Length && sim.bAlive[i];
                int cst = world.CollapseState(i);
                bool collapsing = cst == 1 || cst == 3;
                bool destroyed = !alive || cst != 0;
                if (collapsing)
                {
                    anyCollapseActive = true;
                    if (collapseStartSeen[i] < 0f) { collapseStartSeen[i] = simNow; collapsesTotal++; }
                }
                if (destroyed && !collapsing) continue;
                float hp = (float)Math.Max(0.0, sim.bHp[i]);
                float mx = (float)Math.Max(1e-3, sim.bMaxHp != null && i < sim.bMaxHp.Length ? sim.bMaxHp[i] : 1.0);
                float hpFrac = hp / mx;
                float a = attackers[i];
                float t = a > 0.01f ? hp / (a * dps) : 99f;
                tti[i] = t;
                bool hitRecent = simNow - lastHitAt[i] < 2.6f;
                string stage = sim.bStage != null && i < sim.bStage.Length ? sim.bStage[i] : "intact";
                bool seq = world.HasSequenceArt(i);
                if (a < 0.1f && !hitRecent && !collapsing) continue;
                float sc = 0f;
                if (collapsing)
                {
                    // R10: only chase a collapse that just started; older ones cannot be caught from the start
                    float cAge = collapseStartSeen[i] >= 0f ? simNow - collapseStartSeen[i] : 0f;
                    sc += cAge <= 0.35f ? 170f : 40f;
                }
                else if (a >= 0.5f && t <= 2.6f) sc += 120f - t * 16f;
                bool fresh = marchMode && !collapsing && hits == 0 && a >= 1.3f;
                if (fresh) sc += 82f; // R10: catch the attack before the first hit lands
                bool predicted = false;
                if (!collapsing && atSlot[i] >= 1f)
                {
                    // R10: raidHitsLeft is exact committed damage, so this predicts the collapse moment
                    float dmgPerHit = Mathf.Max(0.01f, (float)(ctrl.cfg != null ? ctrl.cfg.attackDamage : 1.0) * (marchMode ? (float)sim.WardMult(i) : 1f));
                    int need = Mathf.Max(1, Mathf.CeilToInt((hp - 1e-4f) / dmgPerHit));
                    if (committedHits[i] >= need)
                    {
                        float eta = firstHitDelay[i] + (need - 1f) / atSlot[i] * Mathf.Max(0.25f, (float)(ctrl.cfg != null ? ctrl.cfg.attackInterval : 1.0));
                        Vector3 bctr = world.CellToWorld(ctrl.snap.buildings[i].x, ctrl.snap.buildings[i].y) + new Vector3(0f, 0.52f, 0f);
                        float tr = marchMode ? TravelDur(bctr, 1.0f, bctr) : 3f;
                        collapseEta[i] = eta;
                        // only chase collapses the camera can reach before the final hit lands
                        if (eta >= tr * 0.85f + 0.15f)
                        {
                            predicted = true;
                            if (eta <= 5.0f) sc += 150f - eta * 12f;
                            else if (eta <= 9.0f) sc += 60f;
                        }
                    }
                }
                sc += Mathf.Min(a, 4f) * 13f;
                sc += (1f - hpFrac) * 38f;
                if (hitRecent) sc += 26f;
                if (stage == "critical") sc += 14f; else if (stage == "damaged") sc += 6f;
                if (seq && (collapsing || (a >= 0.5f && t <= 3.0f))) sc += 30f;
                D10.SnapshotBuilding b = ctrl.snap.buildings[i];
                if (b.kind == D10.BuildingKind.Residence) sc += 5f;
                if (!collapsing && now < avoidUntil[i]) sc *= 0.25f;
                score[i] = sc;
                if (sc > bestScore) { bestScore = sc; bestBi = i; }
            }
            // cluster score: count hot neighbors within a small cell radius
            for (int i = 0; i < nBuildings; i++)
            {
                if (score[i] <= 0f) continue;
                D10.SnapshotBuilding b = ctrl.snap.buildings[i];
                float cxm = b.x + b.w * 0.5f, cym = b.y + b.h * 0.5f;
                int n = 0;
                for (int j = 0; j < nBuildings; j++)
                {
                    if (j == i || score[j] <= 0f) continue;
                    D10.SnapshotBuilding b2 = ctrl.snap.buildings[j];
                    float dx = b2.x + b2.w * 0.5f - cxm, dy = b2.y + b2.h * 0.5f - cym;
                    if (dx * dx + dy * dy <= 7f * 7f) n++;
                }
                clusterScore[i] = n;
                if (n >= 1 && score[i] + n * 12f > clusterBest) { clusterBest = score[i] + n * 12f; clusterBi = i; }
            }

            string fStage = sim.fountainStage ?? "";
            if (fStage != lastFountainStage) { lastFountainStage = fStage; fountainStagePending = true; }
            if (fountainStagePending && ShotType == "fountain" && moveT >= 0.9f) fountainStagePending = false;
            int fAtt = sim.fountainAttackers;
            bool fountainHot = fAtt >= 3 || resNearFountain >= 22;
            int collapsingNearBest = 0;
            if (bestBi >= 0 && (world.CollapseState(bestBi) == 1 || world.CollapseState(bestBi) == 3))
            {
                D10.SnapshotBuilding cb = ctrl.snap.buildings[bestBi];
                float ccx = cb.x + cb.w * 0.5f, ccy = cb.y + cb.h * 0.5f;
                for (int j = 0; j < nBuildings; j++)
                {
                    if (j == bestBi) continue;
                    int st2 = world.CollapseState(j);
                    if (st2 != 1 && st2 != 3) continue;
                    D10.SnapshotBuilding b2 = ctrl.snap.buildings[j];
                    float dx = b2.x + b2.w * 0.5f - ccx, dy = b2.y + b2.h * 0.5f - ccy;
                    if (dx * dx + dy * dy <= 9f * 9f) collapsingNearBest++;
                }
            }

            bool holdExpired = now >= holdUntil;
            int curSt = focusBi >= 0 && focusBi < nBuildings ? world.CollapseState(focusBi) : 0;
            bool focusCollapsing = curSt == 1 || curSt == 3;
            // committed to a collapse on screen: never preempt until it finishes + dwell
            if (focusCollapsing) return;
            float age = now - shotStart;
            bool wasOverview = ShotType == "overview";
            bool focusedShot = focusBi >= 0 && (ShotType == "close" || ShotType == "street");
            bool focusAlive = focusBi >= 0 && focusBi < nBuildings && curSt == 0
                && (sim.bAlive == null || focusBi >= sim.bAlive.Length || sim.bAlive[focusBi]);
            // only preempt for a collapse that is already playing, and never before the minimum hold
            bool urgent = (anyCollapseActive && bestBi >= 0 && bestBi != focusBi && score[bestBi] >= 160f)
                || (marchMode && bestBi >= 0 && bestBi != focusBi && collapseEta[bestBi] <= 3.2f && score[bestBi] >= 140f);
            if (!holdExpired && urgent && age >= (marchMode ? 2.0f : 4.0f)) holdExpired = true;
            // R10: a new fountain stage preempts the building shot after the minimum hold
            if (marchMode && fountainStagePending && ShotType != "fountain" && age >= 2.4f)
            {
                BeginFountainShot(fw, now);
                return;
            }
            if (!holdExpired) return;
            // R10: stay on an attacked building until it collapses so hit -> damage -> collapse -> ruin plays through
            if (marchMode && focusedShot && focusAlive && attackers[focusBi] >= 0.75f && tti[focusBi] <= 6.5f && age < 10.5f && !urgent)
            {
                holdUntil = now + 0.5f;
                return;
            }

            // choose the next shot
            bool wantOverview = false;
            bool hot = bestBi >= 0 && bestScore >= 60f;
            if (ShotType == "close" && bestBi == focusBi && !urgent && closeStreak >= 2)
            {
                BeginOverview(now);
                return;
            }
            if (!hot)
            {
                if (marchMode && fountainHot)
                {
                    if (now - lastOverviewAt > 18f && !wasOverview)
                    {
                        BeginOverview(now);
                        return;
                    }
                    BeginFountainShot(fw, now);
                    return;
                }
                wantOverview = true;
            }
            else
            {
                float tBest = tti[bestBi];
                bool imminent = bestScore >= 110f || tBest <= (marchMode ? 3.0f : 2.4f) || (marchMode && collapseEta[bestBi] <= 3.5f);
                bool seq = world.HasSequenceArt(bestBi);
                int bestCst = world.CollapseState(bestBi);
                if (marchMode && (bestCst == 1 || bestCst == 3) && collapsingNearBest >= 1 && bestScore >= 150f)
                {
                    Vector3 c = ClusterCenter(bestBi);
                    BeginShot("street", bestBi, c, 2.05f, TravelDur(c, 2.05f, c), true, false);
                    holdUntil = now + 4.6f;
                    return;
                }
                if (seq && (imminent || (marchMode && attackers[bestBi] >= 1.0f && tBest <= 3.6f)) && bestScore >= 80f)
                {
                    Vector3 anchor = world.CellToWorld(ctrl.snap.buildings[bestBi].x, ctrl.snap.buildings[bestBi].y);
                    Vector3 c = anchor + new Vector3(0f, 0.52f, 0f);
                    BeginShot("close", bestBi, c, 0.92f, TravelDur(c, 0.92f, anchor), true, false);
                    holdUntil = now + 6.5f;
                    return;
                }
                if (clusterBi >= 0 && clusterScore[clusterBi] >= 1f && clusterBest >= 70f)
                {
                    Vector3 c = ClusterCenter(clusterBi);
                    BeginShot("street", clusterBi, c, 1.78f, TravelDur(c, 1.78f, c), true, false);
                    holdUntil = now + 6.4f;
                    return;
                }
                if (imminent)
                {
                    Vector3 anchor = world.CellToWorld(ctrl.snap.buildings[bestBi].x, ctrl.snap.buildings[bestBi].y);
                    Vector3 c = anchor + new Vector3(0f, 0.52f, 0f);
                    BeginShot("close", bestBi, c, 1.05f, TravelDur(c, 1.05f, anchor), true, false);
                    holdUntil = now + 6.0f;
                    return;
                }
                Vector3 anchor2 = world.CellToWorld(ctrl.snap.buildings[bestBi].x, ctrl.snap.buildings[bestBi].y);
                Vector3 c2 = anchor2 + new Vector3(0f, 0.48f, 0f);
                BeginShot("street", bestBi, c2, 1.72f, TravelDur(c2, 1.72f, anchor2), true, false);
                holdUntil = now + 6.0f;
                return;
            }
            if (wantOverview)
            {
                if (wasOverview) { holdUntil = now + 0.6f; return; }
                BeginOverview(now);
            }
        }

        void BeginOverview(float now)
        {
            Vector3 oc = townCenter;
            BeginShot("overview", -1, oc, townSize, TravelDur(oc, townSize, oc), false, false);
            holdUntil = now + (marchMode ? 4.2f : 6.2f);
        }

        void BeginFountainShot(Vector3 fw, float now)
        {
            Vector3 c = fw + new Vector3(0f, 0.22f, 0f);
            lastFountainAt = now;
            fountainStagePending = false;
            BeginShot("fountain", -1, c, 2.35f, TravelDur(c, 2.35f, c), true, false);
            holdUntil = now + (marchMode ? 5.2f : 5.8f);
        }

        Vector3 ClusterCenter(int bi)
        {
            D10.SnapshotBuilding b0 = ctrl.snap.buildings[bi];
            float cx = b0.x + b0.w * 0.5f, cy = b0.y + b0.h * 0.5f;
            float sx = 0f, sy = 0f, wsum = 0f;
            for (int j = 0; j < nBuildings; j++)
            {
                if (score[j] <= 0f) continue;
                D10.SnapshotBuilding b2 = ctrl.snap.buildings[j];
                float dx = b2.x + b2.w * 0.5f - cx, dy = b2.y + b2.h * 0.5f - cy;
                if (dx * dx + dy * dy > 7f * 7f) continue;
                float w = 1f + score[j] / 60f;
                sx += (b2.x + b2.w * 0.5f) * w; sy += (b2.y + b2.h * 0.5f) * w; wsum += w;
            }
            Vector3 c = wsum > 0f ? world.CellToWorld(sx / wsum, sy / wsum) : world.CellToWorld(cx, cy);
            return c + new Vector3(0f, 0.44f, 0f);
        }

        float TravelDur(Vector3 center, float ortho, Vector3 focusAnchor)
        {
            Vector3 target = ClampTarget(center, ortho, out float o);
            float dist = (target - curCenter).magnitude;
            float dOrtho = Mathf.Abs(o - curOrtho);
            if (marchMode) return Mathf.Clamp(dist * 0.20f + dOrtho * 0.30f + 0.15f, 0.45f, 1.25f);
            return Mathf.Clamp(dist * 0.26f + dOrtho * 0.55f + 0.25f, 0.55f, 1.85f);
        }

        Vector3 ClampTarget(Vector3 center, float ortho, out float clampedOrtho)
        {
            Vector3 c = center;
            float o = ortho;
            if (cc != null)
            {
                Vector2 pmin = cc.PanLimitMin, pmax = cc.PanLimitMax;
                c.x = Mathf.Clamp(c.x, pmin.x, pmax.x);
                c.y = Mathf.Clamp(c.y, pmin.y, pmax.y);
                o = Mathf.Clamp(o, Mathf.Max(cc.MinZoomSize, 0.6f), cc.MaxZoomSize);
            }
            // keep the focus slightly below screen center so the top HUD does not cover the event
            c.y += o * 0.16f;
            if (cc != null)
            {
                Vector2 pmin = cc.PanLimitMin, pmax = cc.PanLimitMax;
                c.x = Mathf.Clamp(c.x, pmin.x, pmax.x);
                c.y = Mathf.Clamp(c.y, pmin.y, pmax.y);
            }
            c.z = 0f;
            clampedOrtho = o;
            return c;
        }

        void BeginShot(string type, int bi, Vector3 center, float ortho, float dur, bool allowCut, bool immediate)
        {
            float clampedOrtho;
            Vector3 tgt = ClampTarget(center, ortho, out clampedOrtho);
            float now = Time.unscaledTime;
            float prevHold = now - shotStart;
            if (ShotType == "overview" && type != "overview" && overviewHoldFrom > 0f)
            {
                float oh = now - overviewHoldFrom;
                if (oh > maxOverviewHold) maxOverviewHold = oh;
                if (oh > 8f) longOverviewHolds++;
            }
            if (type == "overview" && (ShotType != "overview" || overviewHoldFrom <= 0f)) overviewHoldFrom = now;
            if (focusBi >= 0 && focusBi < nBuildings && (ShotType == "close" || ShotType == "street") && world != null && world.CollapseState(focusBi) == 0 && avoidUntil != null)
                avoidUntil[focusBi] = now + 20f;
            float dist = (tgt - curCenter).magnitude;
            bool cut = !marchMode && allowCut && !immediate && dist > 6.5f && prevHold >= 4.0f && ShotType != "overview";
            int preSt = bi >= 0 && bi < nBuildings && world != null ? world.CollapseState(bi) : 0;
            bool preGone = bi >= 0 && bi < nBuildings && ctrl.sim != null && ctrl.sim.bAlive != null && bi < ctrl.sim.bAlive.Length && !ctrl.sim.bAlive[bi];
            if (marchMode && bi >= 0 && bi != focusBi && !immediate && (preSt != 0 || preGone)) collapsesSwitchedDuringCollapse++;
            if (fullHitCandidate != null && focusBi >= 0 && focusBi < nBuildings && focusBi != bi) fullHitCandidate[focusBi] = false;
            if (fullHitCandidate != null && bi >= 0 && bi < nBuildings && bi != focusBi)
                fullHitCandidate[bi] = (type == "close" || type == "street") && (firstHitAt[bi] < 0f || immediate);
            ShotType = type;
            focusBi = bi;
            focusCollapseStart = -1f;
            focusCollapseDone = false;
            if (bi >= 0 && collapseStartSeen != null && bi < nBuildings && (world.CollapseState(bi) == 1 || world.CollapseState(bi) == 3)) collapseCaptured[bi] = true;
            if (type == "overview") { shotsOverview++; lastOverviewAt = now; lastCloseBi = -1; closeStreak = 0; }
            else if (type == "fountain") { shotsFountain++; lastCloseBi = -1; closeStreak = 0; }
            else if (type == "street") { shotsStreet++; lastCloseBi = -1; closeStreak = 0; }
            else
            {
                shotsClose++;
                if (bi == lastCloseBi) closeStreak++; else { lastCloseBi = bi; closeStreak = 1; }
            }
            if (now - lastShotLogAt > 0.2f)
            {
                lastShotLogAt = now;
                if (holdN > 0 && prevHold > 0.1f)
                {
                    holdSum += prevHold;
                    if (prevHold < holdMin) holdMin = prevHold;
                    if (prevHold > holdMax) holdMax = prevHold;
                }
                lastHold = prevHold;
            }
            focusHitsAtBegin = bi >= 0 && bi < nBuildings && ctrl.sim != null && ctrl.sim.bHitsTaken != null && bi < ctrl.sim.bHitsTaken.Length ? ctrl.sim.bHitsTaken[bi] : 0;
            shotStart = now;
            targetCenter = tgt; targetOrtho = clampedOrtho;
            if (cut || immediate)
            {
                if (cut) cuts++;
                curCenter = tgt; curOrtho = clampedOrtho;
                moveFromCenter = tgt; moveFromOrtho = clampedOrtho;
                moveT = 1f; moveDur = 0.01f;
                if (cam != null)
                {
                    cam.transform.position = new Vector3(tgt.x, tgt.y, cam.transform.position.z);
                    cam.orthographicSize = clampedOrtho;
                    appliedPos = cam.transform.position;
                }
                appliedOrtho = clampedOrtho;
            }
            else
            {
                travels++;
                moveFromCenter = curCenter; moveFromOrtho = curOrtho;
                moveT = 0f; moveDur = Mathf.Max(0.1f, dur);
            }
            holdN++;
            if (shotLog.Count < 120)
            {
                shotLog.Add(new Dictionary<string, object>
                {
                    ["t"] = Math.Round(now - startedAt, 2), ["sim"] = Math.Round(ctrl.sim.now, 2), ["type"] = type, ["building"] = bi,
                    ["dist"] = Math.Round(dist, 2), ["ortho"] = Math.Round(clampedOrtho, 2), ["cut"] = cut, ["dur"] = Math.Round(moveDur, 2),
                });
            }
        }

        // Called from controller event drain so captures are counted against real destruction events.
        public void OnBuildingDestroyedEvent(int bi)
        {
            if (!Started) return;
            bool focused = focusBi == bi && (ShotType == "close" || ShotType == "street");
            bool inFrame = focused || IsInView(bi);
            if (!inFrame) { collapsesOffscreen++; return; }
            collapsesInFrame++;
            bool arrived = !focused || moveT >= 0.92f;
            if (arrived) collapsesInFrameArrived++;
            if (arrived && curOrtho <= 2.35f && IsInView(bi)) collapsesIdentifiable++;
            if (focused && arrived)
            {
                collapsesFocusedArrived++;
                // R10: camera parked before the destroying hit and stays through the collapse animation
                bool hitSeen = ctrl.sim != null && ctrl.sim.bHitsTaken != null && bi >= 0 && bi < ctrl.sim.bHitsTaken.Length && ctrl.sim.bHitsTaken[bi] > focusHitsAtBegin;
                if (hitSeen) collapsesFullHitToCollapse++;
                if (fullHitCandidate != null && bi >= 0 && bi < nBuildings && fullHitCandidate[bi]) collapsesFromFirstHit++;
            }
            if (focused && !arrived) collapsesArrivedLate++;
        }

        bool IsInView(int bi)
        {
            if (ctrl == null || ctrl.snap == null || world == null || bi < 0 || bi >= ctrl.snap.buildings.Count) return false;
            D10.SnapshotBuilding b = ctrl.snap.buildings[bi];
            Vector3 c = world.CellToWorld(b.x + b.w * 0.5f, b.y + b.h * 0.5f);
            float hw = curOrtho * aspect * 0.92f, hh = curOrtho * 0.92f;
            return Mathf.Abs(c.x - curCenter.x) <= hw && Mathf.Abs(c.y - curCenter.y) <= hh;
        }

        public Dictionary<string, object> Report()
        {
            return new Dictionary<string, object>
            {
                ["started"] = Started, ["enabled"] = enabled, ["shot"] = ShotType, ["focus"] = focusBi,
                ["manualPaused"] = ManualPaused, ["manualPauses"] = manualPauses, ["shake"] = ShakeEnabled,
                ["shots"] = new Dictionary<string, object> { ["overview"] = shotsOverview, ["street"] = shotsStreet, ["close"] = shotsClose, ["fountain"] = shotsFountain },
                ["cuts"] = cuts, ["travels"] = travels,
                ["collapsesInFrame"] = collapsesInFrame, ["collapsesTotal"] = collapsesTotal,
                ["collapsesOffscreen"] = collapsesOffscreen, ["collapsesInFrameArrived"] = collapsesInFrameArrived,
                ["collapsesAtIdentifiableDistance"] = collapsesIdentifiable,
                ["collapsesFullHitToCollapse"] = collapsesFullHitToCollapse,
                ["collapsesFocusedArrived"] = collapsesFocusedArrived,
                ["collapsesFromFirstHit"] = collapsesFromFirstHit,
                ["collapsesArrivedLate"] = collapsesArrivedLate,
                ["collapsesSwitchedDuringCollapse"] = collapsesSwitchedDuringCollapse,
                ["maxOverviewHold"] = Math.Round(maxOverviewHold, 2), ["longOverviewHolds"] = longOverviewHolds,
                ["marchMode"] = marchMode,
                ["lastHold"] = Math.Round(lastHold, 2), ["avgHold"] = holdN > 0 ? Math.Round(holdSum / Mathf.Max(1, holdN - 1), 2) : 0,
                ["holdMin"] = holdN > 1 ? Math.Round(holdMin, 2) : 0, ["holdMax"] = Math.Round(holdMax, 2),
                ["camera"] = new List<object> { Math.Round(curCenter.x, 3), Math.Round(curCenter.y, 3), Math.Round(curOrtho, 3) },
                ["log"] = shotLog,
            };
        }
    }
}
