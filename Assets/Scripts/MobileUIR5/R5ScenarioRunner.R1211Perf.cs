using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using EconomyR3;
using UnityEngine;

namespace MobileUIR5
{
    // R12.1.1 perf: 500-building cached vs legacy preview, split phases, real drag latency/frames/GC/memory.
    public partial class R5ScenarioRunner
    {
        private static Dictionary<string, object> R1211Stat(List<double> xs)
        {
            if (xs == null || xs.Count == 0) return new Dictionary<string, object> { ["n"] = 0 };
            var s = new List<double>(xs);
            s.Sort();
            double sum = 0;
            foreach (double v in s) sum += v;
            int n = s.Count;
            Func<double, double> pct = p =>
            {
                int i = (int)Math.Ceiling(p * n) - 1;
                if (i < 0) i = 0;
                if (i >= n) i = n - 1;
                return Math.Round(s[i], 3);
            };
            return new Dictionary<string, object>
            {
                ["n"] = n, ["avg_ms"] = Math.Round(sum / n, 3), ["min_ms"] = Math.Round(s[0], 3),
                ["p50_ms"] = pct(0.50), ["p95_ms"] = pct(0.95), ["p99_ms"] = pct(0.99),
                ["max_ms"] = Math.Round(s[n - 1], 3),
            };
        }

        private static double R1211MeasurePlan(ER3PlanDraft d, bool cached, out string json)
        {
            bool old = ER3Engine.PreviewCacheEnabled;
            ER3Engine.PreviewCacheEnabled = cached;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            Dictionary<string, object> pv = null;
            try { pv = d.Preview(); } finally { ER3Engine.PreviewCacheEnabled = old; }
            sw.Stop();
            json = pv != null ? ER3Json.Write(pv, false) : "";
            return sw.Elapsed.TotalMilliseconds;
        }

        private static Dictionary<string, object> R1211PhaseBench(ER3Engine e, Action<ER3PlanDraft> build, bool cached, int reps)
        {
            ER3Engine.ResetPreviewTiming();
            ER3Engine.PreviewTimingEnabled = true;
            bool old = ER3Engine.PreviewCacheEnabled;
            ER3Engine.PreviewCacheEnabled = cached;
            try
            {
                for (int i = 0; i < reps; i++)
                {
                    var d = new ER3PlanDraft(e);
                    build(d);
                    d.Preview();
                }
            }
            finally
            {
                ER3Engine.PreviewCacheEnabled = old;
                ER3Engine.PreviewTimingEnabled = false;
            }
            int n = Math.Max(1, ER3Engine.PtSamples);
            return new Dictionary<string, object>
            {
                ["samples"] = ER3Engine.PtSamples,
                ["clone_incl_recompute_ms"] = Math.Round(ER3Engine.PtCloneMs / n, 3),
                ["mutate_ms"] = Math.Round(ER3Engine.PtMutateMs / n, 3),
                ["roads_ms"] = Math.Round(ER3Engine.PtRoadsMs / n, 3),
                ["combos_ms"] = Math.Round(ER3Engine.PtCombosMs / n, 3),
                ["buffs_ms"] = Math.Round(ER3Engine.PtBuffsMs / n, 3),
                ["public_ms"] = Math.Round(ER3Engine.PtPublicMs / n, 3),
                ["rewards_ms"] = Math.Round(ER3Engine.PtRewardsMs / n, 3),
                ["routes_ms"] = Math.Round(ER3Engine.PtRoutesMs / n, 3),
                ["fill_ms"] = Math.Round(ER3Engine.PtFillMs / n, 3),
                ["total_ms"] = Math.Round(ER3Engine.PtTotalMs / n, 3),
            };
        }

        private static Dictionary<string, object> R1211PerfCase(ER3Engine e, string name, Action<ER3PlanDraft> build, int reps, bool withPhase)
        {
            var tc = new List<double>(); var tl = new List<double>();
            bool equal = true; bool okAll = true; string error = null; int jsonLen = 0;
            for (int i = 0; i < reps; i++)
            {
                var d = new ER3PlanDraft(e);
                build(d);
                string cj, lj; double c, l;
                if ((i & 1) == 0)
                {
                    c = R1211MeasurePlan(d, true, out cj);
                    l = R1211MeasurePlan(d, false, out lj);
                }
                else
                {
                    l = R1211MeasurePlan(d, false, out lj);
                    c = R1211MeasurePlan(d, true, out cj);
                }
                tc.Add(c); tl.Add(l);
                if (cj != lj) equal = false;
                jsonLen = cj.Length;
                var pv = cj.Length > 0 ? J.Obj(ER3Json.Parse(cj)) : null;
                if (pv == null || !J.Bool(pv, "ok")) { okAll = false; error = pv != null ? J.Str(pv, "deny_reason", "") : "parse"; }
            }
            var res = new Dictionary<string, object>
            {
                ["case"] = name, ["reps"] = reps, ["ok"] = okAll, ["deny"] = error,
                ["cached_equals_legacy"] = equal, ["json_bytes"] = jsonLen,
                ["cached"] = R1211Stat(tc), ["legacy"] = R1211Stat(tl),
            };
            if (okAll && tc.Count > 0 && tl.Count > 0)
            {
                double ca = 0, la = 0;
                foreach (double v in tc) ca += v;
                foreach (double v in tl) la += v;
                ca /= tc.Count; la /= tl.Count;
                res["speedup_avg"] = la > 1e-9 ? Math.Round(ca / la, 3) : 0;
            }
            if (withPhase && okAll)
            {
                res["phases_cached"] = R1211PhaseBench(e, build, true, 5);
                res["phases_legacy"] = R1211PhaseBench(e, build, false, 5);
            }
            return res;
        }

        private static bool R1211FreeAt(ER3Engine e, string bid, int x, int y, List<RectInt> used)
        {
            if (x < 0 || y < 0 || x + 4 > e.w || y + 4 > e.h) return false;
            for (int i = 0; i < used.Count; i++)
                if (used[i].Overlaps(new RectInt(x, y, 4, 4))) return false;
            return e.CanPlace(bid, x, y, -1, 0);
        }

        private static bool R1211FindFreeCells(ER3Engine e, List<string> bids, List<RectInt> used, out List<Vector2Int> cells)
        {
            cells = new List<Vector2Int>();
            foreach (string bid in bids)
            {
                bool found = false;
                for (int y = e.h - 4; y >= 0 && !found; y -= 2)
                    for (int x = 0; x + 4 <= e.w && !found; x += 4)
                        if (R1211FreeAt(e, bid, x, y, used))
                        {
                            used.Add(new RectInt(x, y, 4, 4));
                            cells.Add(new Vector2Int(x, y));
                            found = true;
                        }
                if (!found) return false;
            }
            return true;
        }

        private IEnumerator RunR1211Perf()
        {
            Application.runInBackground = true;
            FlashbackR6.FlashbackR6Player.BackgroundPauseEnabled = false;
            yield return T7ContinueFromMenu();
            yield return WaitActive(30f);
            if (cam == null) cam = Camera.main;
            GameManager gm = GameManager.Instance;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            Check("r1211 perf runtime", gm != null && r3 != null && r3.engine != null && ui != null);
            if (gm == null || r3 == null || r3.engine == null || ui == null) yield break;
            for (int i = 0; i < 20 && ui.dayIntro.Visible; i++) { ui.dayIntro.Skip(); yield return null; }
            yield return WaitReal(0.5f);
            Time.timeScale = 1f;
            var report = new Dictionary<string, object> { ["schema"] = "r1211-perf-1" };
            int reps = 20;
            int.TryParse(ArgOf(Environment.GetCommandLineArgs(), "-r1211reps") ?? "20", out reps);
            reps = Math.Max(5, Math.Min(50, reps));

            // ---- A. engine bench on a fixed 500-building flat town, cached vs legacy
            ER3Config cfg = r3.engine.config;
            bool savedRoot = cfg.rules.require_fountain_root;
            cfg.rules.require_fountain_root = false;
            try
            {
                double buildMs; int placed;
                var e = R121BuildTown(R121FlatMap(), cfg, 500, out buildMs, out placed);
                Check("r1211 perf town 500 placed=" + placed, placed >= 500 && e.buildings.Count >= 500);
                var movable = new List<ER3Building>();
                ER3Building roadB = null, shopB = null;
                foreach (var b in e.buildings)
                {
                    if (b.is_gift || b.bid == "fountain") continue;
                    if (b.is_road && roadB == null && b.state == 1) roadB = b;
                    if (!b.is_road && b.state == 1)
                    {
                        movable.Add(b);
                        if (shopB == null && b.d.cat == "commerce") shopB = b;
                    }
                }
                report["town"] = new Dictionary<string, object>
                {
                    ["buildings"] = e.buildings.Count, ["placed"] = placed, ["movable"] = movable.Count,
                    ["build_ms"] = Math.Round(buildMs, 2), ["roads"] = e.routes != null ? e.routes.Count : 0,
                };
                var used = new List<RectInt>();
                var cases = new List<object>();
                bool allEqual = true, allOk = true;

                if (movable.Count > 0)
                {
                    var b0 = movable[0];
                    List<Vector2Int> c1;
                    if (R1211FindFreeCells(e, new List<string> { b0.bid }, used, out c1))
                    {
                        int dx0 = c1[0].x, dy0 = c1[0].y;
                        Action<ER3PlanDraft> single = d => d.AddMove(b0.uid, dx0, dy0, b0.rot);
                        var r = R1211PerfCase(e, "single_move", single, reps, true);
                        cases.Add(r); allEqual &= J.Bool(r, "cached_equals_legacy"); allOk &= J.Bool(r, "ok");
                        Debug.Log("[R1211Perf] case single_move cached=" + J.Num(J.Obj(r, "cached"), "avg_ms") + " legacy=" + J.Num(J.Obj(r, "legacy"), "avg_ms"));
                    }
                }
                if (movable.Count >= 5)
                {
                    var picks = new List<ER3Building>();
                    for (int i = 0; i < movable.Count && picks.Count < 5; i += Math.Max(1, movable.Count / 5)) picks.Add(movable[i]);
                    while (picks.Count < 5) picks.Add(movable[picks.Count]);
                    var bids = new List<string>();
                    foreach (var p in picks) bids.Add(p.bid);
                    List<Vector2Int> cells;
                    if (R1211FindFreeCells(e, bids, used, out cells))
                    {
                        Action<ER3PlanDraft> batch = d =>
                        {
                            for (int i = 0; i < 5; i++) d.AddMove(picks[i].uid, cells[i].x, cells[i].y, picks[i].rot);
                        };
                        var r = R1211PerfCase(e, "batch_5_moves", batch, reps, true);
                        cases.Add(r); allEqual &= J.Bool(r, "cached_equals_legacy"); allOk &= J.Bool(r, "ok");
                        Debug.Log("[R1211Perf] case batch_5_moves cached=" + J.Num(J.Obj(r, "cached"), "avg_ms") + " legacy=" + J.Num(J.Obj(r, "legacy"), "avg_ms"));
                    }
                }
                if (roadB != null)
                {
                    int ox = roadB.x, oy = roadB.y, ouid = roadB.uid;
                    List<Vector2Int> rc;
                    if (R1211FindFreeCells(e, new List<string> { "road" }, used, out rc))
                    {
                        int rx = rc[0].x, ry = rc[0].y;
                        Action<ER3PlanDraft> cut = d => d.AddMove(ouid, rx, ry, roadB.rot);
                        var r = R1211PerfCase(e, "bridge_cut_road_move", cut, reps, true);
                        cases.Add(r); allEqual &= J.Bool(r, "cached_equals_legacy"); allOk &= J.Bool(r, "ok");
                        if (e.Move(ouid, rx, ry, quiet: true))
                        {
                            e.EnsureComputed();
                            Action<ER3PlanDraft> back = d => d.AddMove(ouid, ox, oy, roadB.rot);
                            var r2 = R1211PerfCase(e, "reconnect_road_back", back, reps, false);
                            cases.Add(r2); allEqual &= J.Bool(r2, "cached_equals_legacy"); allOk &= J.Bool(r2, "ok");
                            e.Move(ouid, ox, oy, quiet: true);
                            e.EnsureComputed();
                        }
                    }
                }
                if (shopB != null)
                {
                    List<Vector2Int> sc;
                    if (R1211FindFreeCells(e, new List<string> { shopB.bid }, used, out sc))
                    {
                        int sx = sc[0].x, sy = sc[0].y;
                        Action<ER3PlanDraft> comp = d => d.AddMove(shopB.uid, sx, sy, shopB.rot);
                        var r = R1211PerfCase(e, "shop_competition_move", comp, reps, false);
                        cases.Add(r); allEqual &= J.Bool(r, "cached_equals_legacy"); allOk &= J.Bool(r, "ok");
                    }
                }
                if (movable.Count > 0)
                {
                    var b0 = movable[0];
                    List<Vector2Int> c2;
                    if (R1211FindFreeCells(e, new List<string> { b0.bid }, used, out c2))
                    {
                        int dx1 = c2[0].x, dy1 = c2[0].y;
                        e.stock = 0;
                        e.EnsureComputed();
                        Action<ER3PlanDraft> stockCase = d => d.AddMove(b0.uid, dx1, dy1, b0.rot);
                        var r = R1211PerfCase(e, "stock_empty_preview", stockCase, reps, false);
                        cases.Add(r); allEqual &= J.Bool(r, "cached_equals_legacy"); allOk &= J.Bool(r, "ok");
                        e.stock = 1e9;
                        e.EnsureComputed();
                    }
                }
                report["engine_cases"] = cases;
                report["engine_all_equal"] = allEqual;
                report["engine_all_ok"] = allOk;
                Check("perf engine cached equals legacy", allEqual);
                Check("perf engine cases valid", allOk);
                Debug.Log("[R1211Perf] engine cases done n=" + cases.Count + " equal=" + allEqual + " ok=" + allOk);
            }
            finally
            {
                cfg.rules.require_fountain_root = savedRoot;
            }

            // ---- B. runtime 500-building town: real plan UI drag cached vs legacy
            yield return WaitActive(2f);
            var e0 = r3.engine;
            double savedFunds = e0.funds;
            e0.funds = 1e7;
            r3.SyncHud();
            BuildingData stallData = r3.DataFor("stall", false);
            ER3Building target = null; int destX = 0, destY = 0;
            if (stallData != null)
            {
                foreach (var b in e0.buildings)
                {
                    if (b.state != 1 || b.is_road || b.is_gift || b.bid == "fountain") continue;
                    bool found = false;
                    for (int r = 8; r <= 18 && !found; r++)
                        for (int dy = -r; dy <= r && !found; dy++)
                            for (int dx = -r; dx <= r && !found; dx++)
                            {
                                if (Math.Abs(dx) + Math.Abs(dy) < 6 || Math.Abs(dx) + Math.Abs(dy) > r) continue;
                                int nx = b.x + dx, ny = b.y + dy;
                                if (nx < 1 || ny < 1 || nx + b.w > e0.w - 1 || ny + b.h > e0.h - 1) continue;
                                if (!e0.CanPlace(b.bid, nx, ny, b.uid, b.rot)) continue;
                                bool pathOk = true;
                                for (int k = 1; k <= 3 && pathOk; k++)
                                {
                                    int px = b.x + (int)Math.Round((nx - b.x) * (k / 4.0));
                                    int py = b.y + (int)Math.Round((ny - b.y) * (k / 4.0));
                                    if (px == b.x && py == b.y) continue;
                                    if (!e0.CanPlace(b.bid, px, py, b.uid, b.rot)) pathOk = false;
                                }
                                if (!pathOk) continue;
                                target = b; destX = nx; destY = ny; found = true;
                            }
                    if (found) break;
                }
            }
            Check("perf drag target found", target != null);
            var reserve = new List<RectInt>();
            if (target != null)
            {
                for (int k = 0; k <= 4; k++)
                {
                    int px = target.x + (int)Math.Round((destX - target.x) * (k / 4.0));
                    int py = target.y + (int)Math.Round((destY - target.y) * (k / 4.0));
                    reserve.Add(new RectInt(px - 1, py - 1, target.w + 2, target.h + 2));
                }
            }
            int added = 0;
            int startCount = e0.buildings.Count;
            if (stallData != null)
            {
                for (int y = 1; y + 2 <= e0.h - 1 && e0.buildings.Count < 500; y += 2)
                    for (int x = 1; x + 2 <= e0.w - 1 && e0.buildings.Count < 500; x += 2)
                    {
                        bool blocked = false;
                        for (int i = 0; i < reserve.Count; i++)
                            if (reserve[i].Overlaps(new RectInt(x, y, 2, 2))) { blocked = true; break; }
                        if (blocked) continue;
                        if (!r3.CanPlaceBuilding(stallData, x, y)) continue;
                        int uid = TrySpawn("stall", x, y);
                        if (uid >= 0) added++;
                    }
            }
            r3.SyncHud(); r3.SyncAllVisuals();
            yield return WaitReal(0.4f);
            int runtimeBuildings = e0.buildings.Count;
            report["ui_town"] = new Dictionary<string, object>
            {
                ["start_buildings"] = startCount, ["added"] = added, ["buildings"] = runtimeBuildings,
                ["target_uid"] = target != null ? target.uid : -1,
                ["from"] = target != null ? target.x + "," + target.y : "",
                ["to"] = destX + "," + destY,
            };
            Check("perf runtime town >= 450 buildings=" + runtimeBuildings, runtimeBuildings >= 450);
            if (target == null) { e0.funds = savedFunds; r3.SyncHud(); yield break; }

            Vector2 entryC;
            Check("perf plan entry bounds", ui.planUi.TryGetButtonCenterSafe("entry", out entryC));
            T7ApplyCamera((target.x + destX) * 0.5f, (target.y + destY) * 0.5f, 4.6f);
            yield return WaitReal(0.4f);
            ui.touch.InjectMode = true;
            int dxMove = destX - target.x, dyMove = destY - target.y;
            Vector2 tScr = PlanBuildingScreen(target);
            Check("perf drag target not under UI", !ui.touch.IsOverUi(tScr));

            var uiPasses = new Dictionary<string, object>();
            int pid = 80;
            foreach (bool cached in new[] { true, false })
            {
                string label = cached ? "cached" : "legacy";
                ER3Engine.PreviewCacheEnabled = cached;
                R5PlanUi.ResetTelemetry();
                var lat = new List<double>(); var frames = new List<double>();
                int previewsOk = 0, cycles = 3;
                int gc0 = GC.CollectionCount(0), gc1 = GC.CollectionCount(1), gc2 = GC.CollectionCount(2);
                var memBefore = R1162Mem("r1211_ui_" + label + "_before");
                for (int cyc = 0; cyc < cycles; cyc++)
                {
                    Vector2 ec;
                    if (!ui.planUi.TryGetButtonCenterSafe("entry", out ec)) break;
                    ClickSafe("perf-entry-" + label + "-" + cyc, ec);
                    yield return WaitReal(0.35f);
                    if (!ui.planUi.Active) break;
                    yield return PlanPerfDrag(target, dxMove, dyMove, pid++, lat, frames);
                    var pv = ui.planUi.LastPreview;
                    if (pv != null && J.Bool(pv, "ok")) previewsOk++;
                    Vector2 cc;
                    if (ui.planUi.TryGetButtonCenterSafe("cancel", out cc)) ClickSafe("perf-cancel-" + label + "-" + cyc, cc);
                    yield return WaitReal(0.35f);
                }
                ER3Engine.PreviewCacheEnabled = true;
                var memAfter = R1162Mem("r1211_ui_" + label + "_after");
                var pt = new List<double>(R5PlanUi.PreviewTimes);
                int gt33 = 0, gt50 = 0; double fmax = 0;
                foreach (double f in frames) { if (f > 33.3) gt33++; if (f > 50.0) gt50++; if (f > fmax) fmax = f; }
                uiPasses[label] = new Dictionary<string, object>
                {
                    ["cycles"] = cycles, ["preview_count"] = pt.Count, ["preview_samples"] = R1211Stat(pt),
                    ["input_to_display_samples"] = R1211Stat(lat),
                    ["preview_last_ok_cycles"] = previewsOk,
                    ["frame_samples"] = frames.Count, ["frame_drops_over_33ms"] = gt33, ["frame_drops_over_50ms"] = gt50,
                    ["frame_max_ms"] = Math.Round(fmax, 2),
                    ["gc_gen0_delta"] = GC.CollectionCount(0) - gc0,
                    ["gc_gen1_delta"] = GC.CollectionCount(1) - gc1,
                    ["gc_gen2_delta"] = GC.CollectionCount(2) - gc2,
                    ["managed_mb_before"] = Math.Round(GC.GetTotalMemory(false) / 1048576.0, 2),
                    ["managed_mb_after"] = Math.Round(GC.GetTotalMemory(false) / 1048576.0, 2),
                    ["memory_before"] = memBefore, ["memory_after"] = memAfter,
                    ["throttle_ms"] = 0, ["preview_gate"] = "per-frame dirty flag",
                    ["preview_cache_enabled"] = cached,
                };
                Debug.Log("[R1211Perf] ui pass " + label + " previews=" + pt.Count + " lat=" + lat.Count + " frames=" + frames.Count);
            }
            ER3Engine.PreviewCacheEnabled = true;
            report["ui_drag"] = uiPasses;
            ui.touch.InjectMode = false;
            e0.funds = savedFunds;
            r3.SyncHud();
            var pc = J.Obj(uiPasses, "cached"); var pl = J.Obj(uiPasses, "legacy");
            Check("perf ui cached previews recorded", J.Int(J.Obj(pc, "preview_samples"), "n") > 0);
            Check("perf ui legacy previews recorded", J.Int(J.Obj(pl, "preview_samples"), "n") > 0);
            R6Write("r1211_perf_report.json", report);
            yield return WaitReal(0.2f);
            Debug.Log("[R1211Perf] done");
        }

        private IEnumerator PlanPerfDrag(ER3Building b, int dx, int dy, int pid, List<double> lat, List<double> frames)
        {
            Vector2 start = PlanBuildingScreen(b);
            Vector2Int c0;
            if (!PlanPointerCell(start, out c0)) yield break;
            Vector2 end = CellPx(c0.x + dx, c0.y + dy);
            float dist = Vector2.Distance(start, end);
            int steps = Mathf.Clamp(Mathf.RoundToInt(dist / 35f), 2, 10);
            ui.touch.InjectDown(pid, start);
            yield return null;
            for (int i = 1; i <= steps; i++)
            {
                Vector2 p = Vector2.Lerp(start, end, i / (float)steps);
                int v0 = R5PlanUi.PreviewVersion;
                long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
                ui.touch.InjectMove(pid, p);
                float tw = Time.unscaledTime;
                while (R5PlanUi.PreviewVersion == v0 && Time.unscaledTime - tw < 2.0f)
                {
                    frames.Add(Time.unscaledDeltaTime * 1000.0);
                    yield return null;
                }
                yield return new WaitForEndOfFrame();
                frames.Add(Time.unscaledDeltaTime * 1000.0);
                lat.Add((System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency);
            }
            ui.touch.InjectUp(pid, end);
            yield return WaitReal(0.25f);
        }
    }
}
