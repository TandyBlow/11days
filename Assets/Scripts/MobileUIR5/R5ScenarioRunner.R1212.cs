using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Day10R7;
using UnityEngine;
using D10 = Day10;

namespace MobileUIR5
{
    // R12.1.2 acceptance: legal dense/sorting scenarios (r1212_g) and collapse loading/perf (r1212_perf).
    public partial class R5ScenarioRunner
    {
        IEnumerator R1212Begin()
        {
            Application.runInBackground = true;
            R7BattleController c = null;
            float wait = 0f;
            while (wait < 35f && (c = R7BattleController.Instance) == null) { wait += Time.unscaledDeltaTime; yield return null; }
            r8c = c;
            r8w = c != null ? c.world : null;
            Check("r1212 controller started", c != null && c.initialized && r8w != null, "fixture=" + R7Day10Mode.FixtureName + " wait=" + Math.Round(wait, 2));
            if (c == null || r8w == null) yield break;
            yield return WaitReal(1.0f);
            float cw = 0f;
            while (cw < 25f && Camera.main == null) { cw += Time.unscaledDeltaTime; yield return null; }
            cam = Camera.main;
            c.enabled = false;
            r8Speed = 1f;
            r8ViewTime = c.sim.now;
            R8TickAt(r8ViewTime);
            r8PerfT0 = Time.unscaledTime;
        }

        List<int> R1212Buildings(Func<D10.SnapshotBuilding, bool> pred)
        {
            var list = new List<int>();
            for (int i = 0; i < r8c.snap.buildings.Count; i++)
            {
                var b = r8c.snap.buildings[i];
                if (b.kind == D10.BuildingKind.Road) continue;
                if (pred == null || pred(b)) list.Add(i);
            }
            return list;
        }

        Dictionary<string, object> R1212Info(int bi)
        {
            return r8w.InspectInfo(bi, r8ViewTime);
        }

        void R1212Reset()
        {
            if (r8w.ActiveCollapseCount > 0) r8w.InspectResetAll();
            else r8w.InspectResetAll();
            R8TickAt(r8ViewTime);
        }

        IEnumerator R1212Collapse(List<int> targets, float dur = 3.4f, Action<int, int> sample = null)
        {
            double t0 = r8ViewTime;
            foreach (int bi in targets) R8Inject(bi, t0);
            R8TickAt(t0);
            float end = Time.unscaledTime + dur;
            while (Time.unscaledTime < end)
            {
                R8Step(Time.unscaledDeltaTime);
                if (sample != null) sample(r8w.ActiveCollapseCount, r8w.ActiveFxCount);
                yield return null;
            }
        }

        bool R1212AllDone(List<int> targets, out string detail)
        {
            bool ok = true;
            var parts = new List<string>();
            foreach (int bi in targets)
            {
                var info = R1212Info(bi);
                int cs = info != null ? Convert.ToInt32(info["collapseState"]) : -1;
                bool done = cs == 2 || cs == 4;
                bool seq = r8w.HasSequenceArt(bi);
                if (seq && Convert.ToInt32(info["frame"]) != Convert.ToInt32(info["lastFrame"])) done = false;
                if (!(bool)info["overlayActive"] || !(bool)info["originalsHidden"]) done = false;
                if (!done) ok = false;
                parts.Add(bi + ":" + cs + "/" + info["frame"]);
            }
            detail = string.Join(" ", parts.ToArray());
            return ok;
        }

        float R1212Dist(int a, int b)
        {
            D10.SnapshotBuilding x = r8c.snap.buildings[a], y = r8c.snap.buildings[b];
            float dx = (x.x + x.w * 0.5f) - (y.x + y.w * 0.5f);
            float dy = (x.y + x.h * 0.5f) - (y.y + y.h * 0.5f);
            return Mathf.Sqrt(dx * dx + dy * dy);
        }

        int R1212Nearest(List<int> cand, int self, List<int> used = null, Func<int, int, bool> extra = null)
        {
            int best = -1; float bd = float.MaxValue;
            foreach (int bi in cand)
            {
                if (bi == self) continue;
                if (used != null && used.Contains(bi)) continue;
                if (extra != null && !extra(self, bi)) continue;
                float d = R1212Dist(self, bi);
                if (d < bd) { bd = d; best = bi; }
            }
            return best;
        }

        IEnumerator RunR1212G()
        {
            yield return R1212Begin();
            if (r8c == null || r8w == null) yield break;
            var report = new Dictionary<string, object>
            {
                ["schema"] = "r1212-g-1", ["fixture"] = R7Day10Mode.FixtureName,
                ["snapshot_buildings"] = r8c.snap.buildings.Count,
                ["cases"] = new Dictionary<string, object>(),
            };
            var cases = (Dictionary<string, object>)report["cases"];
            var all = R1212Buildings(null);
            var seqs = new List<int>();
            var houses = R1212Buildings(b => b.kind == D10.BuildingKind.Residence);
            var shops = R1212Buildings(b => b.kind == D10.BuildingKind.Shop);
            for (int i = 0; i < r8c.snap.buildings.Count; i++) if (r8w.HasSequenceArt(i)) seqs.Add(i);
            report["houses"] = houses.Count;
            report["shops"] = shops.Count;
            report["sequence_buildings"] = seqs.Count;
            Check("r1212 g fixture has buildings", all.Count >= 10 && houses.Count > 0 && shops.Count > 0, "all=" + all.Count + " houses=" + houses.Count + " shops=" + shops.Count);

            // A single centered
            int single = seqs.Count > 0 ? seqs[0] : all[0];
            Vector3 center; float ortho = R8Frame(new List<int> { single }, 0.95f, -0.3f, 1.7f, 1.25f, out center);
            yield return R8FrameCamera(center, ortho);
            R1212Reset();
            var info0 = R1212Info(single);
            int orderBefore = Convert.ToInt32(info0["overlaySorting"]);
            int fxMax = 0, activeMax = 0;
            yield return R1212Collapse(new List<int> { single }, 3.4f, (a, fx) => { if (a > activeMax) activeMax = a; if (fx > fxMax) fxMax = fx; });
            string detA; bool okA = R1212AllDone(new List<int> { single }, out detA);
            var infoA = R1212Info(single);
            int orderAfter = Convert.ToInt32(infoA["overlaySorting"]);
            cases["A_single_center"] = new Dictionary<string, object> { ["bi"] = single, ["rid"] = infoA["rid"], ["dir"] = infoA["dir"], ["done"] = okA, ["detail"] = detA,
                ["order"] = orderAfter, ["order_before"] = orderBefore, ["active_max"] = activeMax, ["fx_max"] = fxMax,
                ["collider_enabled_after"] = r8w.InspectColliderCount(single) };
            Check("G-A single collapse done + sorted overlay", okA && orderAfter == orderBefore, detA + " order=" + orderBefore + "->" + orderAfter);
            yield return null;

            // B same-type tight pair
            R1212Reset();
            int b1 = -1, b2 = -1; float pairD = float.MaxValue;
            for (int i = 0; i < all.Count; i++)
                for (int j = i + 1; j < all.Count; j++)
                {
                    var x = r8c.snap.buildings[all[i]]; var y = r8c.snap.buildings[all[j]];
                    if (x.baseId != y.baseId || x.styleId != y.styleId) continue;
                    float d = R1212Dist(all[i], all[j]);
                    if (d < pairD) { pairD = d; b1 = all[i]; b2 = all[j]; }
                }
            Check("G-B same-type pair found", b1 >= 0 && b2 >= 0, "d=" + pairD.ToString("0.##"));
            if (b1 >= 0)
            {
                yield return R1212Collapse(new List<int> { b1, b2 });
                string detB; bool okB = R1212AllDone(new List<int> { b1, b2 }, out detB);
                var iB1 = R1212Info(b1); var iB2 = R1212Info(b2);
                cases["B_same_tight"] = new Dictionary<string, object> { ["bis"] = new List<object> { b1, b2 }, ["distance_cells"] = Math.Round(pairD, 2),
                    ["orders"] = new List<object> { iB1["overlaySorting"], iB2["overlaySorting"] }, ["done"] = okB, ["detail"] = detB,
                    ["colliders"] = new List<object> { r8w.InspectColliderCount(b1), r8w.InspectColliderCount(b2) } };
                Check("G-B same-type adjacent collapse", okB, detB);
            }

            // C different size adjacent
            R1212Reset();
            int c1 = -1, c2 = -1; float cd = float.MaxValue;
            for (int i = 0; i < all.Count; i++)
                for (int j = i + 1; j < all.Count; j++)
                {
                    var x = r8c.snap.buildings[all[i]]; var y = r8c.snap.buildings[all[j]];
                    if (x.w == y.w && x.h == y.h) continue;
                    float d = R1212Dist(all[i], all[j]);
                    if (d < cd) { cd = d; c1 = all[i]; c2 = all[j]; }
                }
            Check("G-C different-size pair found", c1 >= 0 && c2 >= 0, "d=" + cd.ToString("0.##"));
            if (c1 >= 0)
            {
                yield return R1212Collapse(new List<int> { c1, c2 });
                string detC; bool okC = R1212AllDone(new List<int> { c1, c2 }, out detC);
                var iC1 = R1212Info(c1); var iC2 = R1212Info(c2);
                float y1 = r8w.CellToWorld(r8c.snap.buildings[c1].x, r8c.snap.buildings[c1].y).y;
                float y2 = r8w.CellToWorld(r8c.snap.buildings[c2].x, r8c.snap.buildings[c2].y).y;
                bool sortOk = y1 < y2 ? Convert.ToInt32(iC1["overlaySorting"]) >= Convert.ToInt32(iC2["overlaySorting"])
                                      : Convert.ToInt32(iC2["overlaySorting"]) >= Convert.ToInt32(iC1["overlaySorting"]);
                cases["C_different_size"] = new Dictionary<string, object> { ["bis"] = new List<object> { c1, c2 },
                    ["sizes"] = new List<object> { r8c.snap.buildings[c1].w + "x" + r8c.snap.buildings[c1].h, r8c.snap.buildings[c2].w + "x" + r8c.snap.buildings[c2].h },
                    ["orders"] = new List<object> { iC1["overlaySorting"], iC2["overlaySorting"] }, ["order_front_back_ok"] = sortOk,
                    ["done"] = okC, ["detail"] = detC };
                Check("G-C different-size sorting by anchor depth", okC && sortOk, detC + " sort=" + sortOk);
            }

            // D..G simultaneous 2/4/8/16
            var pool = new List<int>(seqs);
            foreach (int bi in all) if (!pool.Contains(bi)) pool.Add(bi);
            foreach (int n in new[] { 2, 4, 8, 16 })
            {
                R1212Reset();
                if (pool.Count < n) { cases["collapse_" + n] = new Dictionary<string, object> { ["skipped"] = "pool=" + pool.Count }; continue; }
                var targets = pool.GetRange(0, n);
                int peak = 0, fxPeak = 0; bool sawPeak = false;
                double t0 = r8ViewTime;
                foreach (int bi in targets) R8Inject(bi, t0);
                R8TickAt(t0);
                int activeNow = r8w.ActiveCollapseCount;
                float end = Time.unscaledTime + 3.45f;
                while (Time.unscaledTime < end)
                {
                    R8Step(Time.unscaledDeltaTime);
                    peak = Mathf.Max(peak, r8w.ActiveCollapseCount);
                    fxPeak = Mathf.Max(fxPeak, r8w.ActiveFxCount);
                    if (activeNow >= n) sawPeak = true;
                    yield return null;
                }
                string det; bool ok = R1212AllDone(targets, out det);
                var seqCount = 0;
                foreach (int bi in targets) if (r8w.HasSequenceArt(bi)) seqCount++;
                cases["collapse_" + n] = new Dictionary<string, object> { ["n"] = n, ["targets"] = targets.Count, ["sequence_targets"] = seqCount,
                    ["active_at_start"] = activeNow, ["active_peak"] = peak, ["fx_peak"] = fxPeak, ["done"] = ok, ["detail"] = det,
                    ["sequence_buildings"] = r8w.SequenceCollapseCount };
                Check("G-" + n + " simultaneous collapse", activeNow == n && ok, "start=" + activeNow + " peak=" + peak + " " + det);
                R1212Reset();
            }

            // pause / resume and leave-screen return
            R1212Reset();
            if (seqs.Count > 0)
            {
                int bi = seqs[0];
                double t0 = r8ViewTime;
                R8Inject(bi, t0);
                R8TickAt(t0);
                for (int i = 0; i < 10; i++) { R8Step(0.05f); yield return null; }
                int f0 = r8w.CollapseFrameOf(bi);
                double hold = r8ViewTime;
                yield return new WaitForSecondsRealtime(0.3f);
                R8TickAt(hold);
                int f1 = r8w.CollapseFrameOf(bi);
                yield return R8RunFor(3.2f);
                int st = r8w.CollapseState(bi), fEnd = r8w.CollapseFrameOf(bi);
                R8ApplyCamera(center + new Vector3(8f, 6f, 0f), ortho);
                R8TickAt(r8ViewTime + 1.0f);
                R8ApplyCamera(center, ortho);
                int st2 = r8w.CollapseState(bi), fEnd2 = r8w.CollapseFrameOf(bi);
                cases["pause_resume_return"] = new Dictionary<string, object> { ["frame_paused_a"] = f0, ["frame_paused_b"] = f1,
                    ["state_done"] = st, ["frame_done"] = fEnd, ["state_after_camera_return"] = st2, ["frame_after_camera_return"] = fEnd2 };
                Check("G pause freezes and camera return does not replay", f0 == f1 && st == 2 && fEnd == 32 && st2 == 2 && fEnd2 == 32,
                    "f=" + f0 + "/" + f1 + " end=" + st + "/" + fEnd + " after=" + st2 + "/" + fEnd2);
                R1212Reset();
            }

            // H / K / L dense groups
            if (houses.Count >= 4)
            {
                R1212Reset();
                var hsel = new List<int>();
                int seedH = houses[houses.Count / 2];
                hsel.Add(seedH);
                while (hsel.Count < 4)
                {
                    int nx = R1212Nearest(houses, seedH, hsel);
                    if (nx < 0) break;
                    hsel.Add(nx);
                }
                float span = 0f;
                for (int i = 0; i < hsel.Count; i++) for (int j = i + 1; j < hsel.Count; j++) span = Mathf.Max(span, R1212Dist(hsel[i], hsel[j]));
                yield return R1212Collapse(hsel);
                string detH; bool okH = R1212AllDone(hsel, out detH);
                cases["H_L_residential_dense"] = new Dictionary<string, object> { ["targets"] = hsel.Count, ["span_cells"] = Math.Round(span, 2),
                    ["houses_total"] = houses.Count, ["done"] = okH, ["detail"] = detH };
                Check("G-H/L dense residences collapse", hsel.Count == 4 && okH, detH);
            }
            if (shops.Count >= 4)
            {
                R1212Reset();
                var ssel = new List<int>();
                int seedS = shops[shops.Count / 2];
                ssel.Add(seedS);
                while (ssel.Count < 4)
                {
                    int nx = R1212Nearest(shops, seedS, ssel);
                    if (nx < 0) break;
                    ssel.Add(nx);
                }
                float span = 0f;
                for (int i = 0; i < ssel.Count; i++) for (int j = i + 1; j < ssel.Count; j++) span = Mathf.Max(span, R1212Dist(ssel[i], ssel[j]));
                yield return R1212Collapse(ssel);
                string detS; bool okS = R1212AllDone(ssel, out detS);
                cases["K_commercial_dense"] = new Dictionary<string, object> { ["targets"] = ssel.Count, ["span_cells"] = Math.Round(span, 2),
                    ["shops_total"] = shops.Count, ["done"] = okS, ["detail"] = detS };
                Check("G-K dense commercial collapse", ssel.Count == 4 && okS, detS);
            }

            // I fountain edge
            Vector3 fc = r8w.CellToWorld(r8c.snap.fx + r8c.snap.fw * 0.5f, r8c.snap.fy + r8c.snap.fh * 0.5f);
            int nearF = -1; float fd = float.MaxValue;
            foreach (int bi in all)
            {
                var b = r8c.snap.buildings[bi];
                Vector3 p = r8w.CellToWorld(b.x + b.w * 0.5f, b.y + b.h * 0.5f);
                float d = Vector3.Distance(p, fc);
                if (d < fd) { fd = d; nearF = bi; }
            }
            Check("G-I fountain nearest building found", nearF >= 0, "d=" + fd.ToString("0.##"));
            if (nearF >= 0)
            {
                R1212Reset();
                yield return R1212Collapse(new List<int> { nearF });
                string detI; bool okI = R1212AllDone(new List<int> { nearF }, out detI);
                cases["I_fountain_edge"] = new Dictionary<string, object> { ["bi"] = nearF, ["distance_to_fountain_cells"] = Math.Round(fd, 2),
                    ["fountain_visual"] = r8w.fountainVisual != null, ["done"] = okI, ["detail"] = detI };
                Check("G-I fountain edge collapse keeps fountain", okI && r8w.fountainVisual != null, detI);
            }

            // J coast edge
            int nearCoast = -1; float coastD = float.MaxValue;
            foreach (int bi in all)
            {
                var b = r8c.snap.buildings[bi];
                float edge = Mathf.Min(Mathf.Min(b.x, b.y), Mathf.Min(r8c.snap.width - b.x - b.w, r8c.snap.height - b.y - b.h));
                if (edge < coastD) { coastD = edge; nearCoast = bi; }
            }
            Check("G-J coast-edge building found", nearCoast >= 0, "edge=" + coastD.ToString("0.#"));
            if (nearCoast >= 0)
            {
                R1212Reset();
                yield return R1212Collapse(new List<int> { nearCoast });
                string detJ; bool okJ = R1212AllDone(new List<int> { nearCoast }, out detJ);
                cases["J_coast_edge"] = new Dictionary<string, object> { ["bi"] = nearCoast, ["edge_distance_cells"] = coastD, ["done"] = okJ, ["detail"] = detJ };
                Check("G-J coast edge collapse", okJ, detJ);
            }

            // M normal + true mix
            var trueList = R1212Buildings(b => b.isTrue);
            var normList = R1212Buildings(b => !b.isTrue);
            if (trueList.Count > 0 && normList.Count > 0)
            {
                R1212Reset();
                var mix = new List<int> { trueList[0], normList[0] };
                yield return R1212Collapse(mix);
                string detM; bool okM = R1212AllDone(mix, out detM);
                var iM1 = R1212Info(mix[0]); var iM2 = R1212Info(mix[1]);
                cases["M_normal_true_mix"] = new Dictionary<string, object> { ["true_rid"] = iM1["rid"], ["true_flag"] = iM1["isTrue"],
                    ["normal_rid"] = iM2["rid"], ["normal_flag"] = iM2["isTrue"], ["done"] = okM, ["detail"] = detM };
                Check("G-M normal + true mix collapse", okM && (bool)iM1["isTrue"] && !(bool)iM2["isTrue"], detM);
            }
            else cases["M_normal_true_mix"] = new Dictionary<string, object> { ["skipped"] = "fixture has no true entries" };

            // N old + new sequence mix
            int oldSeq = -1, newSeq = -1;
            for (int i = 0; i < r8c.snap.buildings.Count; i++)
            {
                if (!r8w.HasSequenceArt(i)) continue;
                string sd = r8w.SeqDirOf(i);
                if (sd.StartsWith("r60_tailor")) oldSeq = i;
                else if (newSeq < 0) newSeq = i;
            }
            if (oldSeq >= 0 && newSeq >= 0)
            {
                R1212Reset();
                yield return R1212Collapse(new List<int> { oldSeq, newSeq });
                string detN; bool okN = R1212AllDone(new List<int> { oldSeq, newSeq }, out detN);
                cases["N_old_new_mix"] = new Dictionary<string, object> { ["old_seq"] = r8w.SeqDirOf(oldSeq), ["new_seq"] = r8w.SeqDirOf(newSeq),
                    ["old_bi"] = oldSeq, ["new_bi"] = newSeq, ["done"] = okN, ["detail"] = detN };
                Check("G-N old + new sequence mix collapse", okN, detN);
            }
            else cases["N_old_new_mix"] = new Dictionary<string, object> { ["skipped"] = "fixture missing old/new sequence" };

            // O camera move during collapse
            if (seqs.Count > 0)
            {
                R1212Reset();
                int bi = seqs[0];
                double t0 = r8ViewTime;
                R8Inject(bi, t0);
                R8TickAt(t0);
                Vector3 ov0 = r8w.InspectOverlayWorld(bi);
                double camX0 = cam.transform.position.x;
                for (int i = 0; i < 30; i++)
                {
                    R8ApplyCamera(center + new Vector3(i * 0.08f, i * 0.03f, 0f), Mathf.Lerp(ortho, ortho * 0.8f, i / 30f));
                    R8Step(0.1f);
                    yield return null;
                }
                Vector3 ov1 = r8w.InspectOverlayWorld(bi);
                yield return R8RunFor(1.3f);
                cases["O_camera_motion"] = new Dictionary<string, object> { ["bi"] = bi, ["overlay_drift"] = Math.Round(Vector3.Distance(ov0, ov1), 5),
                    ["camera_x_delta"] = Math.Round(cam.transform.position.x - camX0, 3), ["state"] = r8w.CollapseState(bi), ["frame"] = r8w.CollapseFrameOf(bi) };
                Check("G-O camera motion no overlay drift", Vector3.Distance(ov0, ov1) < 0.0001f && Math.Abs(cam.transform.position.x - camX0) > 0.2f,
                    "drift=" + Vector3.Distance(ov0, ov1).ToString("0.#####"));
            }
            report["pass"] = pass;
            report["fail"] = fail;
            report["hud_active"] = r8c.hud != null && r8c.hud.gameObject.activeInHierarchy;
            report["art01"] = r8w.Art01Report();
            R6Write("r1212_g.json", report);
            Debug.Log("[R1212G] done pass=" + pass + " fail=" + fail + " fixture=" + R7Day10Mode.FixtureName);
        }

        int R1212IndexOf(D10.SnapshotBuilding b) { return r8c.snap.buildings.IndexOf(b); }

        static Dictionary<string, object> R1212StatsMs(List<float> src)
        {
            var d = new Dictionary<string, object> { ["n"] = src.Count };
            if (src.Count == 0) return d;
            var s = new List<float>(src); s.Sort();
            double sum = 0; foreach (float x in s) sum += x;
            Func<double, double> pct = p =>
            {
                int i = (int)Math.Ceiling(p * s.Count) - 1;
                return Math.Round((double)s[Mathf.Clamp(i, 0, s.Count - 1)], 2);
            };
            int o16 = 0, o33 = 0, o50 = 0, o100 = 0, o250 = 0;
            foreach (float x in src) { if (x > 16.67f) o16++; if (x > 33.33f) o33++; if (x > 50f) o50++; if (x > 100f) o100++; if (x > 250f) o250++; }
            d["avg"] = Math.Round(sum / s.Count, 2); d["p50"] = pct(0.50); d["p95"] = pct(0.95); d["p99"] = pct(0.99); d["p999"] = pct(0.999);
            d["max"] = Math.Round((double)s[s.Count - 1], 2);
            d["over_16_67"] = o16; d["over_33_33"] = o33; d["over_50"] = o50; d["over_100"] = o100; d["over_250"] = o250;
            return d;
        }

        IEnumerator R1212PerfRun(List<int> targets, Dictionary<string, object> block, float seconds, int repeats)
        {
            var lib = r8w.collapseSeq;
            R1212Reset();
            lib.BeginPhase();
            int async0 = lib.AsyncDecodes, sync0 = lib.SyncFallbacks, tasks0 = lib.TasksStarted;
            double dec0 = lib.DecodeMsTotal, up0 = lib.UploadMsTotal, loadMs0 = lib.PhaseLoadMs;
            var dts = new List<float>();
            int gc0 = GC.CollectionCount(0), gc1 = GC.CollectionCount(1), gc2 = GC.CollectionCount(2);
            long ws0, priv0, peak0; R8Mem(out ws0, out priv0, out peak0);
            long ualloc0 = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong(), ures0 = UnityEngine.Profiling.Profiler.GetTotalReservedMemoryLong();
            int doneTotal = 0;
            for (int r = 0; r < repeats; r++)
            {
                R1212Reset();
                double t0 = r8ViewTime;
                foreach (int bi in targets) R8Inject(bi, t0);
                R8TickAt(t0);
                float end = Time.unscaledTime + seconds;
                while (Time.unscaledTime < end)
                {
                    R8Step(Time.unscaledDeltaTime);
                    dts.Add(Time.unscaledDeltaTime * 1000f);
                    yield return null;
                }
                int done = 0;
                foreach (int bi in targets) { int st = r8w.CollapseState(bi); if (st == 2 || st == 4) done++; }
                if (done == targets.Count) doneTotal++;
            }
            long ws1, priv1, peak1; R8Mem(out ws1, out priv1, out peak1);
            long ualloc1 = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong(), ures1 = UnityEngine.Profiling.Profiler.GetTotalReservedMemoryLong();
            long gcm1 = GC.GetTotalMemory(false);
            var seqSpriteCount = 0;
            var texSet = new HashSet<Texture2D>();
            var dupTex = 0;
            var perSeq = new List<object>();
            string[][] keyPairs =
            {
                new[] { "r60_clock_shop", "SE" }, new[] { "r60_clock_shop", "SW" }, new[] { "r60_tailor", "SE" }, new[] { "r60_tailor", "SW" },
                new[] { "r53_courtyard_house", "SE" }, new[] { "r53_courtyard_house", "SW" }, new[] { "r53_courtyard_house", "SE_B" },
                new[] { "r53_courtyard_house", "SW_B" }, new[] { "pottery_shop", "SE" },
            };
            foreach (string[] kp in keyPairs)
            {
                var seq = lib.Find(kp[0], kp[1]);
                if (seq == null) continue;
                foreach (var kv in seq.sprites) seqSpriteCount++;
                foreach (var kv in seq.textures) { if (kv.Value != null) { if (!texSet.Add(kv.Value)) dupTex++; } }
                perSeq.Add(new Dictionary<string, object> { ["key"] = seq.key, ["loaded"] = seq.textures.Count, ["uses"] = seq.uses, ["users"] = seq.users });
            }
            // library report list
            var libRep = lib.Report();
            block["frame_ms"] = R1212StatsMs(dts);
            block["runs"] = repeats;
            block["completed_runs"] = doneTotal;
            block["targets"] = targets.Count;
            block["sequence_targets"] = targets.FindAll(bi => r8w.HasSequenceArt(bi)).Count;
            block["loads"] = new Dictionary<string, object>
            {
                ["phase_loads"] = lib.PhaseLoads, ["phase_load_ms"] = Math.Round(lib.PhaseLoadMs, 2),
                ["phase_max_load_ms"] = Math.Round(lib.PhaseMaxLoadMs, 2), ["total_loads"] = lib.TotalLoads,
                ["max_load_ms"] = Math.Round(lib.MaxLoadMs, 2), ["decodes_async"] = lib.AsyncDecodes - async0,
                ["sync_fallbacks"] = lib.SyncFallbacks - sync0, ["tasks_started"] = lib.TasksStarted - tasks0,
                ["decode_ms_total"] = Math.Round(lib.DecodeMsTotal - dec0, 2), ["decode_ms_max"] = Math.Round(lib.DecodeMsMax, 2),
                ["upload_ms_total"] = Math.Round(lib.UploadMsTotal - up0, 2), ["upload_ms_max"] = Math.Round(lib.UploadMsMax, 2),
                ["pending_tasks"] = lib.PendingTasks,
            };
            block["textures"] = new Dictionary<string, object>
            {
                ["art03_loaded_at_end"] = lib.LoadedTextures, ["art03_bytes_at_end"] = lib.LoadedTextureBytes,
                ["art03_peak_textures"] = lib.PhasePeakTextures, ["art03_peak_bytes"] = lib.PhasePeakBytes,
                ["art03_evictions_phase"] = lib.PhaseEvictions, ["art03_evictions_total"] = lib.Evictions,
                ["art01_loaded_textures"] = r8w.Art01LoadedTextures, ["art01_bytes"] = r8w.Art01TextureBytes,
                ["art02_loaded_textures"] = r8w.art != null ? r8w.art.LoadedTextures : 0, ["art02_bytes"] = r8w.art != null ? r8w.art.LoadedTextureBytes : 0,
                ["sprites_art03"] = seqSpriteCount, ["duplicate_textures"] = dupTex, ["sequence_detail"] = perSeq,
            };
            block["memory"] = new Dictionary<string, object>
            {
                ["ws_before_mb"] = Math.Round(ws0 / 1048576.0, 1), ["ws_after_mb"] = Math.Round(ws1 / 1048576.0, 1),
                ["private_before_mb"] = Math.Round(priv0 / 1048576.0, 1), ["private_after_mb"] = Math.Round(priv1 / 1048576.0, 1),
                ["peak_ws_mb"] = Math.Round(peak1 / 1048576.0, 1), ["managed_after_mb"] = Math.Round(gcm1 / 1048576.0, 2),
                ["unity_alloc_before_mb"] = Math.Round(ualloc0 / 1048576.0, 1), ["unity_alloc_after_mb"] = Math.Round(ualloc1 / 1048576.0, 1),
                ["unity_reserved_before_mb"] = Math.Round(ures0 / 1048576.0, 1), ["unity_reserved_after_mb"] = Math.Round(ures1 / 1048576.0, 1),
                ["gc0"] = GC.CollectionCount(0) - gc0, ["gc1"] = GC.CollectionCount(1) - gc1, ["gc2"] = GC.CollectionCount(2) - gc2,
            };
            block["art03_report"] = libRep;
            block["sequence_buildings"] = r8w.SequenceCollapseCount;
            Check("r1212 perf " + block["label"] + " completed", doneTotal == repeats, "runs=" + doneTotal + "/" + repeats);
        }

        IEnumerator RunR1212Perf()
        {
            yield return R1212Begin();
            if (r8c == null || r8w == null) yield break;
            r8Draw = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "Draw Calls Count");
            r8Batch = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "Batches Count");
            r8SetPass = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "SetPass Calls Count");
            r8Tri = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "Triangles Count");
            r8Main = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Internal, "Main Thread");
            r8Gpu = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Internal, "GPU Frame Time");
            var seqs = new List<int>();
            for (int i = 0; i < r8c.snap.buildings.Count; i++) if (r8w.HasSequenceArt(i)) seqs.Add(i);
            var all = R1212Buildings(null);
            var pool = new List<int>(seqs);
            foreach (int bi in all) if (!pool.Contains(bi)) pool.Add(bi);
            var report = new Dictionary<string, object>
            {
                ["schema"] = "r1212-perf-1", ["fixture"] = R7Day10Mode.FixtureName,
                ["device"] = new Dictionary<string, object>
                {
                    ["processor"] = SystemInfo.processorType, ["processor_count"] = SystemInfo.processorCount,
                    ["graphics"] = SystemInfo.graphicsDeviceName, ["graphics_memory_mb"] = SystemInfo.graphicsMemorySize,
                    ["system_memory_mb"] = SystemInfo.systemMemorySize, ["os"] = SystemInfo.operatingSystem,
                    ["resolution"] = Screen.width + "x" + Screen.height, ["v_sync"] = QualitySettings.vSyncCount,
                    ["target_frame_rate"] = Application.targetFrameRate,
                },
                ["phases"] = new List<object>(),
                ["init_ms"] = Math.Round(r8c.initMs, 1),
                ["prep"] = r8c.report.ContainsKey("prep") ? r8c.report["prep"] : null,
            };
            var phases = (List<object>)report["phases"];
            int coldCycles = 0;

            // first use: cover distinct keys
            var distinct = new List<int>();
            var seenKeys = new HashSet<string>();
            foreach (int bi in seqs)
            {
                string k = r8w.SeqDirOf(bi);
                if (seenKeys.Add(k)) distinct.Add(bi);
            }
            report["distinct_sequence_keys"] = seenKeys.Count;
            report["sequence_keys"] = new List<object>(seenKeys);
            Check("r1212 perf covers sequences", distinct.Count >= 1, "distinct=" + distinct.Count + " fixture=" + R7Day10Mode.FixtureName);
            var first = new Dictionary<string, object> { ["label"] = "first_use", ["keys"] = new List<object>(seenKeys) };
            yield return R1212PerfRun(distinct, first, 3.3f, 1);
            phases.Add(first);
            yield return null;
            var repeat = new Dictionary<string, object> { ["label"] = "repeat_use", ["keys"] = new List<object>(seenKeys) };
            yield return R1212PerfRun(distinct, repeat, 3.3f, 1);
            phases.Add(repeat);
            yield return null;

            foreach (int n in new[] { 1, 4, 8, 16 })
            {
                if (pool.Count < n) { phases.Add(new Dictionary<string, object> { ["label"] = "collapse_" + n, ["skipped"] = "pool=" + pool.Count }); continue; }
                var block = new Dictionary<string, object> { ["label"] = "collapse_" + n, ["n"] = n };
                yield return R1212PerfRun(pool.GetRange(0, n), block, 3.3f, 1);
                phases.Add(block);
                yield return null;
            }
            // 3 repeat cycles on same sequences: leak/watch check
            var cycles = new List<object>();
            for (int cyc = 0; cyc < 3; cyc++)
            {
                var block = new Dictionary<string, object> { ["label"] = "cycle_" + (cyc + 1) };
                yield return R1212PerfRun(distinct, block, 3.3f, 1);
                cycles.Add(new Dictionary<string, object> { ["cycle"] = cyc + 1, ["textures"] = r8w.collapseSeq.LoadedTextures,
                    ["bytes"] = r8w.collapseSeq.LoadedTextureBytes, ["totalLoads"] = r8w.collapseSeq.TotalLoads,
                    ["evictions"] = r8w.collapseSeq.Evictions, ["ws_mb"] = ((Dictionary<string, object>)block["memory"])["ws_after_mb"],
                    ["managed_mb"] = ((Dictionary<string, object>)block["memory"])["managed_after_mb"] });
                coldCycles++;
            }
            report["cycles"] = cycles;
            report["art03_final"] = r8w.collapseSeq.Report();
            report["art03_collapse_report"] = r8w.CollapseReport();
            report["total_seconds"] = Math.Round(Time.unscaledTime - r8PerfT0, 1);
            R8DisposeRecorders();
            R6Write("r1212_perf.json", report);
            Debug.Log("[R1212Perf] done fixture=" + R7Day10Mode.FixtureName + " keys=" + seenKeys.Count + " seconds=" + report["total_seconds"]);
        }
    }
}
