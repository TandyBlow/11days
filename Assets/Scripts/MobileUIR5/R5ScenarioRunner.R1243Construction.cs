using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using EconomyR3;
using UnityEngine;

namespace MobileUIR5
{
    public partial class R5ScenarioRunner
    {
        private static bool R1243DustOpaqueUnion(R1236ConstructionSmoke sm, out Bounds covers, out int coverLayers, out int baseLayers)
        {
            covers = new Bounds(); coverLayers = 0; baseLayers = 0;
            bool any = false;
            if (sm == null) return false;
            foreach (SpriteRenderer sr in sm.GetComponentsInChildren<SpriteRenderer>(true))
            {
                if (sr == null || sr.sprite == null) continue;
                bool isBase = sr.gameObject.name.StartsWith("DustBase");
                bool isCover = sr.gameObject.name.StartsWith("DustCover");
                if (!isBase && !isCover) continue;
                if (isBase) { baseLayers++; continue; }
                float u0, v0, u1, v1;
                R123ConstructionVisual.OpaqueUvRect(sr.sprite, out u0, out v0, out u1, out v1);
                if (sr.flipX) { float t = u0; u0 = 1f - u1; u1 = 1f - t; }
                Bounds full = sr.bounds;
                Vector3 mn = full.min, mx = full.max;
                Vector3 a = new Vector3(mn.x + full.size.x * u0, mn.y + full.size.y * v0, full.center.z - 0.001f);
                Vector3 b = new Vector3(mn.x + full.size.x * u1, mn.y + full.size.y * v1, full.center.z + 0.001f);
                Bounds ob = new Bounds();
                ob.SetMinMax(a, b);
                if (!any) { covers = ob; any = true; } else covers.Encapsulate(ob);
                coverLayers++;
            }
            return any;
        }

        private static string R1243ViewportRect(Camera c, Bounds b)
        {
            if (c == null) return ",,,";
            Vector3 a = c.WorldToViewportPoint(new Vector3(b.min.x, b.min.y, 0f));
            Vector3 d = c.WorldToViewportPoint(new Vector3(b.max.x, b.max.y, 0f));
            return R1243F(Mathf.Min(a.x, d.x), "0.0000") + "," + R1243F(Mathf.Min(a.y, d.y), "0.0000") + ","
                + R1243F(Mathf.Max(a.x, d.x), "0.0000") + "," + R1243F(Mathf.Max(a.y, d.y), "0.0000");
        }

        private IEnumerator R1243DustBuilding(string bid, int tapCount, List<string> rows, List<string> timings, List<string> overlays)
        {
            var inv = CultureInfo.InvariantCulture;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            ER3Engine e = r3 != null ? r3.engine : null;
            if (e == null) yield break;
            yield return R1241BuildPlace(bid);
            int uid = r1241BuildPlacedUid;
            ER3Building b = null; BuildingInstance inst = null;
            if (uid > 0 && e.by_uid.TryGetValue(uid, out b)) inst = r3.InstanceForUid(uid);
            Check("r1243 dust placed " + bid, uid > 0 && b != null && inst != null, r1241BuildPlaceDiag);
            if (inst == null) yield break;
            string nbid = bid == "stall" ? "harbor_hut" : "stall";
            BuildingData nd = R5Data.DataFor(nbid, false);
            int nw = nd != null ? nd.width : 2, nh = nd != null ? nd.height : 2;
            ER3Building nb = null; BuildingInstance ninst = null;
            for (int gap = 6; gap <= 12 && nb == null; gap++)
            {
                int[][] dirs = { new[] { 1, 0 }, new[] { -1, 0 }, new[] { 0, 1 }, new[] { 0, -1 } };
                for (int di = 0; di < dirs.Length && nb == null; di++)
                {
                    int nx, ny;
                    if (dirs[di][0] != 0) { nx = dirs[di][0] > 0 ? b.x + b.w + gap : b.x - gap - nw; ny = b.y + (b.h - nh) / 2; }
                    else { ny = dirs[di][1] > 0 ? b.y + b.h + gap : b.y - gap - nh; nx = b.x + (b.w - nw) / 2; }
                    if (nx < 0 || ny < 0 || nx + nw > e.w || ny + nh > e.h) continue;
                    if (!e.CanPlace(nbid, nx, ny, -1, 0)) continue;
                    nb = e.Place(nbid, nx, ny, free: true, quiet: true, active: true, rot: 0);
                    if (nb != null) { e.EnsureComputed(); R61SpawnVisual(nb); ninst = r3.InstanceForUid(nb.uid); }
                }
            }
            R1236ConstructionSmoke.Clear(inst);
            yield return null; yield return new WaitForEndOfFrame();
            Vector2 body;
            bool bodyOk = R123BodyPointFor(inst, b, out body);
            Check("r1243 dust body " + bid, bodyOk, bodyOk ? "" : "no body");
            if (!bodyOk) yield break;
            float swapElapsed = -1f, dissElapsed = -1f, holdElapsed = -1f, endElapsed = -1f, waitEnd = -1f;
            string worstInfo = "";
            int stageBefore = b.build_stage;
            int stageNew = Mathf.Min(b.build_stages, stageBefore + 1);
            Bounds ub = R123ConstructionVisual.StageOpaqueWorldBounds(inst, b, stageBefore);
            Bounds ubNew = stageNew >= b.build_stages ? R123ConstructionVisual.MainOpaqueWorldBounds(inst) : R123ConstructionVisual.StageOpaqueWorldBounds(inst, b, stageNew);
            if (ubNew.size.x > 0.01f && ubNew.size.y > 0.01f) ub.Encapsulate(ubNew);
            bool containAll = true, containOpaqueAll = true, flashBeforeSwap = false, swapHasDust = false, finishOk = false;
            int maxLayers = 0, minLayers = int.MaxValue, opaqueCoverN = 0;
            float maxOvershoot = 0f, maxNeighborOverlap = 0f;
            int neighborChecks = 0;
            double xp0 = R1241BuildXpTotal(e);
            int plays0 = R1236ConstructionSmoke.PlayCount(inst);
            if (tapCount > 0) yield return R1241BuildQuickTap(body, 120 + tapCount);
            bool sawActive = R1236ConstructionSmoke.DebugActive(inst), sawEnd = false;
            int guard = 0;
            float elapsedLast = 0f;
            while (guard++ < 1200)
            {
                yield return null;
                float el, rf, ca; bool sw; int dl; string ph; Bounds cbn, vbn;
                bool act = R1236ConstructionSmoke.TryDebug(inst, out el, out rf, out ca, out sw, out dl, out ph, out cbn, out vbn);
                if (act)
                {
                    sawActive = true;
                    elapsedLast = el;
                    maxLayers = Mathf.Max(maxLayers, dl);
                    minLayers = Mathf.Min(minLayers, dl);
                    if (!sw && b.build_stage > 0)
                    {
                        string vis = R1241BuildVisible(inst);
                        if (!vis.StartsWith("stage:")) flashBeforeSwap = true;
                    }
                    if (sw && swapElapsed < 0f)
                    {
                        swapElapsed = el;
                        R1236ConstructionSmoke sm1 = R1236ConstructionSmoke.Runner(inst);
                        Bounds cov; int cl, bl;
                        bool has = R1243DustOpaqueUnion(sm1, out cov, out cl, out bl);
                        swapHasDust = has && cl > 0 && ca > 0.95f;
                    }
                    if (ph == "hold" && holdElapsed < 0f)
                    {
                        holdElapsed = el;
                        Bounds hcov; int hcl, hbl;
                        if (R1243DustOpaqueUnion(R1236ConstructionSmoke.Runner(inst), out hcov, out hcl, out hbl))
                            overlays.Add("hold," + bid + ",cover," + el.ToString("0.000", inv) + "," + R1243ViewportRect(cam, hcov));
                        overlays.Add("hold," + bid + ",visible," + el.ToString("0.000", inv) + "," + R1243ViewportRect(cam, cbn));
                        if (ninst != null)
                        {
                            Bounds nob = R123ConstructionVisual.MainOpaqueWorldBounds(ninst);
                            if (nob.size.x > 0.05f && nob.size.y > 0.05f)
                                overlays.Add("hold," + bid + ",neighbor," + el.ToString("0.000", inv) + "," + R1243ViewportRect(cam, nob));
                        }
                        yield return ShotWin("r1243_dust_hold_" + bid + ".png");
                    }
                    if (ph == "dissipate" && dissElapsed < 0f) dissElapsed = el;
                    if (el >= 0.60f && el <= 1.88f)
                    {
                        Bounds covb; int cl, bl;
                        R1236ConstructionSmoke sm2 = R1236ConstructionSmoke.Runner(inst);
                        bool hasO = R1243DustOpaqueUnion(sm2, out covb, out cl, out bl);
                        if (hasO)
                        {
                            opaqueCoverN++;
                            if (!R1241BuildContains(covb, ub, 0.03f)) containOpaqueAll = false;
                            float dx = Mathf.Max(0f, Mathf.Max(ub.min.x - covb.min.x, covb.max.x - ub.max.x));
                            float dy = Mathf.Max(0f, Mathf.Max(ub.min.y - covb.min.y, covb.max.y - ub.max.y));
                            float over = Mathf.Max(dx / Mathf.Max(0.05f, ub.size.x), dy / Mathf.Max(0.05f, ub.size.y));
                            if (over > maxOvershoot)
                            {
                                maxOvershoot = over;
                                worstInfo = "el=" + el.ToString("0.00", inv) + " vis=" + R1241BuildVisible(inst) + " cov=[" + covb.min.x.ToString("0.00", inv) + "," + covb.min.y.ToString("0.00", inv) + ".." + covb.max.x.ToString("0.00", inv) + "," + covb.max.y.ToString("0.00", inv) + "] ub=[" + ub.min.x.ToString("0.00", inv) + "," + ub.min.y.ToString("0.00", inv) + ".." + ub.max.x.ToString("0.00", inv) + "," + ub.max.y.ToString("0.00", inv) + "] layers=" + cl;
                            }
                            if (ninst != null)
                            {
                                neighborChecks++;
                                Bounds ob = R123ConstructionVisual.MainOpaqueWorldBounds(ninst);
                                if (ob.size.x > 0.05f && ob.size.y > 0.05f)
                                {
                                    Vector3 c = ob.center;
                                    if (covb.Contains(new Vector3(c.x, c.y, covb.center.z))) maxNeighborOverlap = 1f;
                                    float ix = Mathf.Max(0f, Mathf.Min(covb.max.x, ob.max.x) - Mathf.Max(covb.min.x, ob.min.x));
                                    float iy = Mathf.Max(0f, Mathf.Min(covb.max.y, ob.max.y) - Mathf.Max(covb.min.y, ob.min.y));
                                    float area = ix * iy / Mathf.Max(1e-4f, ob.size.x * ob.size.y);
                                    if (area > maxNeighborOverlap) maxNeighborOverlap = area;
                                }
                            }
                            else if (b != null && neighborChecks < 2)
                            {
                                foreach (BuildingInstance other in UnityEngine.Object.FindObjectsOfType<BuildingInstance>())
                                {
                                    if (other == null || other == inst) continue;
                                    Bounds ob = R123ConstructionVisual.MainOpaqueWorldBounds(other);
                                    if (ob.size.x < 0.05f || ob.size.y < 0.05f) continue;
                                    if ((ob.center - covb.center).sqrMagnitude > 36f) continue;
                                    neighborChecks++;
                                    Vector3 c = ob.center;
                                    if (covb.Contains(new Vector3(c.x, c.y, covb.center.z))) maxNeighborOverlap = 1f;
                                    float ix = Mathf.Max(0f, Mathf.Min(covb.max.x, ob.max.x) - Mathf.Max(covb.min.x, ob.min.x));
                                    float iy = Mathf.Max(0f, Mathf.Min(covb.max.y, ob.max.y) - Mathf.Max(covb.min.y, ob.min.y));
                                    float area = ix * iy / Mathf.Max(1e-4f, ob.size.x * ob.size.y);
                                    if (area > maxNeighborOverlap) maxNeighborOverlap = area;
                                    break;
                                }
                            }
                        }
                        if (!R1241BuildContains(cbn, vbn, 0.05f)) containAll = false;
                    }
                    if (ph == "dissipate" && Mathf.Abs(el - 2.35f) < 0.25f && rows.Count < 4)
                    {
                        rows.Add("phase," + bid + "," + el.ToString("0.000", inv) + "," + ph + "," + dl + "," + R1241BuildVisible(inst));
                    }
                }
                else if (sawActive)
                {
                    sawEnd = true;
                    endElapsed = elapsedLast;
                    waitEnd = Time.unscaledTime;
                    break;
                }
            }
            string visEnd = R1241BuildVisible(inst);
            finishOk = sawEnd && !R1236ConstructionSmoke.DebugActive(inst) && b.build_stage == stageBefore + 1 && (visEnd.StartsWith("main:") || visEnd.StartsWith("stage:"))
                && (b.state == 1) == (b.build_stage == b.build_stages);
            double xp1 = R1241BuildXpTotal(e);
            timings.Add(bid + "," + tapCount + "," + plays0 + "->" + R1236ConstructionSmoke.PlayCount(inst) + "," + swapElapsed.ToString("0.000", inv) + "," + holdElapsed.ToString("0.000", inv) + "," + dissElapsed.ToString("0.000", inv)
                + "," + endElapsed.ToString("0.000", inv) + "," + elapsedLast.ToString("0.000", inv) + "," + opaqueCoverN + "," + maxLayers + "," + minLayers + "," + maxOvershoot.ToString("0.000", inv)
                + "," + maxNeighborOverlap.ToString("0.000", inv) + "," + containAll + "," + containOpaqueAll + "," + flashBeforeSwap + "," + swapHasDust + "," + finishOk + "," + (xp1 - xp0).ToString("0.###", inv));
            bool timingOk = swapElapsed >= 0.55f && swapElapsed <= 0.72f && holdElapsed >= 0.55f && holdElapsed <= 0.75f && dissElapsed >= 1.85f && dissElapsed <= 2.05f && endElapsed >= 2.9f && endElapsed <= 3.12f;
            Check("r1243 dust " + bid + " 3s stage swap 0.6s", timingOk && swapHasDust && finishOk && sawActive && minLayers >= 2,
                "swap=" + swapElapsed.ToString("0.00", inv) + " holdStart=" + holdElapsed.ToString("0.00", inv) + " dissipate=" + dissElapsed.ToString("0.00", inv) + " end=" + endElapsed.ToString("0.00", inv)
                + " swapDust=" + swapHasDust + " finish=" + finishOk + " layers=" + minLayers + ".." + maxLayers);
            Check("r1243 dust " + bid + " fits opaque union covers silhouette", opaqueCoverN >= 1 && containOpaqueAll && containAll && maxOvershoot <= 0.12f && !flashBeforeSwap,
                "samples=" + opaqueCoverN + " containsOpaque=" + containOpaqueAll + " contains=" + containAll + " overshoot=" + maxOvershoot.ToString("0.000", inv) + " flash=" + flashBeforeSwap + " " + worstInfo);
            Check("r1243 dust " + bid + " does not swallow neighbor", ninst != null && neighborChecks > 0 && maxNeighborOverlap <= 0.02f, "neighbor=" + (nb != null ? nbid + "@" + nb.x + "," + nb.y : "none") + " checks=" + neighborChecks + " overlap=" + maxNeighborOverlap.ToString("0.000", inv));
            yield return ShotWin("r1243_dust_done_" + bid + ".png");
        }

        private IEnumerator R1243RapidTaps(string bid, List<string> timings)
        {
            var inv = CultureInfo.InvariantCulture;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            ER3Engine e = r3 != null ? r3.engine : null;
            if (e == null) yield break;
            yield return R1241BuildPlace(bid);
            int uid = r1241BuildPlacedUid;
            ER3Building b = null; BuildingInstance inst = null;
            if (uid > 0 && e.by_uid.TryGetValue(uid, out b)) inst = r3.InstanceForUid(uid);
            if (inst == null) { Check("r1243 rapid placed " + bid, false, r1241BuildPlaceDiag); yield break; }
            R1236ConstructionSmoke.Clear(inst);
            yield return null; yield return new WaitForEndOfFrame();
            Vector2 body;
            if (!R123BodyPointFor(inst, b, out body)) { Check("r1243 rapid body " + bid, false); yield break; }
            double xp0 = R1241BuildXpTotal(e);
            yield return R1241BuildQuickTap(body, 140);
            bool firstOk = b.build_stage == 1 && b.state == 0 && R1236ConstructionSmoke.DebugActive(inst);
            int s0 = 0, s1 = 0, s2 = 0, p0 = 0, p1 = 0, p2 = 0;
            float elTap = -1f; bool did = false, rapidOk = false;
            int guard = 0;
            while (guard++ < 240 && !did)
            {
                yield return null;
                float el, rf, ca; bool sw; int dl; string ph; Bounds cb, vb;
                if (R1236ConstructionSmoke.DebugActive(inst) && R1236ConstructionSmoke.TryDebug(inst, out el, out rf, out ca, out sw, out dl, out ph, out cb, out vb) && el >= 0.26f)
                {
                    did = true; elTap = el;
                    s0 = b.build_stage; p0 = R1236ConstructionSmoke.PlayCount(inst);
                    yield return R1241BuildQuickTap(body, 141);
                    s1 = b.build_stage; p1 = R1236ConstructionSmoke.PlayCount(inst);
                    yield return R1241BuildQuickTap(body, 142);
                    s2 = b.build_stage; p2 = R1236ConstructionSmoke.PlayCount(inst);
                    int stages = b.build_stages;
                    bool t2 = s1 == Mathf.Min(stages, s0 + 1) && p1 == p0 + (s1 - s0);
                    bool t3 = s2 == Mathf.Min(stages, s1 + 1) && p2 == p1 + (s2 - s1);
                    rapidOk = t2 && t3 && (s1 - s0) <= 1 && (s2 - s1) <= 1 && s2 - s0 <= 1;
                }
            }
            double xp1 = R1241BuildXpTotal(e);
            bool done = b.state == 1 && b.build_stage == b.build_stages;
            timings.Add("rapid," + bid + ",stage=" + s0 + ">" + s1 + ">" + s2 + ",plays=" + p0 + ">" + p1 + ">" + p2 + "," + elTap.ToString("0.000", inv) + ",xp=" + (xp1 - xp0).ToString("0.###", inv));
            Check("r1243 rapid taps advance one stage per tap " + bid, firstOk && did && rapidOk && done, "stages=" + b.build_stages + " s=" + s0 + ">" + s1 + ">" + s2 + " p=" + p0 + ">" + p1 + ">" + p2 + " el=" + elTap.ToString("0.000", inv) + " state=" + b.state);
            yield return null;
        }

        private IEnumerator RunR1243Construction()
        {
            Application.runInBackground = true;
            yield return WaitActive(30f);
            yield return R1243EnterDay(9);
            if (cam == null) cam = Camera.main;
            GameManager gm = GameManager.Instance;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            ER3Engine e = r3 != null ? r3.engine : null;
            Check("r1243 construction ready", ui != null && gm != null && e != null && e.manual && !PrologueBridge.TutorialActive && gm.CurrentState == GameState.Normal,
                "state=" + (gm != null ? gm.CurrentState.ToString() : "null") + " manual=" + (e != null && e.manual));
            if (ui == null || gm == null || e == null) yield break;
            ui.touch.InjectMode = true;
            R1241BuildSpeed(1);
            yield return null;
            string rec = R1243Arg("-r1243rec");
            if (!string.IsNullOrEmpty(rec)) { R123FrameRecorder.Begin(rec, 30, 84, 25f); R123FrameRecorder.Mark("construction_start"); }
            var rows = new List<string> { "kind,building,value,phase,layers,visible" };
            var timings = new List<string> { "building,taps,plays_tap,swap_sim,hold_start_sim,dissipate_sim,end_sim,elapsed_last,opaque_samples,max_layers,min_layers,max_overshoot,neighbor_overlap,contains_all,contains_opaque,flash_before_swap,swap_dust,finish_ok,xp_delta" };
            var overlays = new List<string> { "case,building,kind,elapsed,vminx,vminy,vmaxx,vmaxy" };
            yield return R1243DustBuilding("harbor_hut", 1, rows, timings, overlays);
            yield return R123CleanupPlacement();
            BuildingData wide = R5Data.DataFor("stall", false);
            if (wide != null)
            {
                yield return R1243DustBuilding("stall", 1, rows, timings, overlays);
                yield return R123CleanupPlacement();
            }
            yield return R1243RapidTaps("harbor_hut", timings);
            yield return R123CleanupPlacement();
            if (!string.IsNullOrEmpty(rec)) { R123FrameRecorder.Mark("construction_done"); yield return WaitReal(0.2f); R123FrameRecorder.Stop(); }
            R1243WriteCsv("construction_dust.csv", rows);
            R1243WriteCsv("construction_overlays.csv", overlays);
            R1243WriteCsv("construction_timings.csv", timings);
            Debug.Log("[R1243Construction] timings=" + string.Join(" | ", timings.ToArray()));
        }
    }
}
