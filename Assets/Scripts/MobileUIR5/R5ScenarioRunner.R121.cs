using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using EconomyR3;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MobileUIR5
{
    // R12.1 performance scenario: historical save idle/ops + flat synthetic towns 50..500 buildings.
    public partial class R5ScenarioRunner
    {
        private static Dictionary<string, object> R121Stat(List<double> xs)
        {
            if (xs == null || xs.Count == 0) return new Dictionary<string, object> { ["n"] = 0 };
            var s = new List<double>(xs);
            s.Sort();
            double sum = 0;
            foreach (double v in s) sum += v;
            int n = s.Count;
            return new Dictionary<string, object>
            {
                ["n"] = n, ["avg_ms"] = Math.Round(sum / n, 3), ["min_ms"] = Math.Round(s[0], 3),
                ["p50_ms"] = Math.Round(s[(n - 1) / 2], 3), ["p95_ms"] = Math.Round(s[Math.Min(n - 1, (int)Math.Ceiling(n * 0.95) - 1)], 3),
                ["max_ms"] = Math.Round(s[n - 1], 3),
            };
        }

        private static bool R121FindFree(ER3Engine e, string bid, out int fx, out int fy)
        {
            for (int y = 1; y < e.h - 6; y += 1)
                for (int x = 1; x < e.w - 6; x += 1)
                    if (e.CanPlace(bid, x, y, -1, 0)) { fx = x; fy = y; return true; }
            fx = fy = -1;
            return false;
        }

        private static ER3Map R121FlatMap()
        {
            var cells = new byte[100 * 130];
            return new ER3Map("r121_bench_flat", 0, 100, 130, cells, 50, 60);
        }

        private static ER3Engine R121BuildTown(ER3Map map, ER3Config cfg, int n, out double buildMs, out int placedOut)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var e = new ER3Engine(map, cfg, 1, false, init_fountain: false);
            e.free_mode = true;
            e.funds = 1e9;
            e.stock = 1e9;
            var bids = new[] { "harbor_hut", "grocery", "flower_shop", "farm", "stilt_house", "clock_tower" };
            int placed = 0;
            for (int row = 0; row * 6 + 6 <= e.h && placed < n; row++)
            {
                int roadY = row * 6;
                for (int gx = 0; gx + 2 <= e.w; gx += 2)
                    e.Place("road", gx, roadY, free: false, quiet: true);
                int by = roadY + 2;
                for (int gx = 0; gx + 4 <= e.w && placed < n; gx += 4)
                {
                    string bid = bids[placed % bids.Length];
                    if (e.Place(bid, gx, by, free: false, quiet: true, active: true) != null) placed++;
                }
            }
            e.Recompute();
            sw.Stop();
            buildMs = sw.Elapsed.TotalMilliseconds;
            placedOut = placed;
            return e;
        }

        private static Dictionary<string, object> R121BenchTown(ER3Map map, ER3Config cfg, int n, int reps)
        {
            double buildMs;
            int placed;
            var e = R121BuildTown(map, cfg, n, out buildMs, out placed);
            int roads = 0, accessible = 0, routes = 0;
            int sampleUid = -1;
            foreach (var b in e.buildings)
            {
                if (b.is_road) roads++;
                else
                {
                    if (b.accessible) accessible++;
                    if (sampleUid < 0 && b.state == 1 && !b.is_gift && b.d.cat != "road" && b.d.cat != "scenery") sampleUid = b.uid;
                }
            }
            if (e.routes != null) routes = e.routes.Count;
            int px = -1, py = -1, mx = -1, my = -1;
            bool hasFree = R121FindFree(e, "stilt_house", out px, out py);
            bool hasMoveFree = sampleUid > 0 && R121FindFree(e, "farm", out mx, out my);
            var res = new Dictionary<string, object>
            {
                ["n"] = n, ["placed"] = placed, ["buildings"] = e.buildings.Count, ["roads"] = roads,
                ["accessible"] = accessible, ["routes"] = routes, ["build_ms"] = Math.Round(buildMs, 2),
            };
            if (!hasFree) { res["error"] = "no free cell"; res["complete"] = false; return res; }

            int b0 = e.buildings.Count; double f0 = e.funds;
            var pvp = new List<double>(); var pvm = new List<double>();
            var sw = new System.Diagnostics.Stopwatch();
            bool pvOk = false, pmOk = false;
            for (int i = 0; i < reps; i++)
            {
                sw.Restart();
                var pv = e.PreviewPlace("stilt_house", px, py);
                sw.Stop(); pvp.Add(sw.Elapsed.TotalMilliseconds);
                pvOk = pv != null && J.Bool(pv, "ok");
                if (hasMoveFree && i < 2)
                {
                    sw.Restart();
                    var pm = e.PreviewMove(sampleUid, mx, my);
                    sw.Stop(); pvm.Add(sw.Elapsed.TotalMilliseconds);
                    pmOk = pm != null && J.Bool(pm, "ok");
                }
            }
            bool pure = e.buildings.Count == b0 && Math.Abs(e.funds - f0) < 1e-6;
            res["preview_place_ok"] = pvOk; res["preview_move_ok"] = pmOk; res["preview_side_effect_free"] = pure;
            res["preview_place"] = R121Stat(pvp); res["preview_move"] = R121Stat(pvm);

            var cloneMs = new List<double>(); var placeMs = new List<double>(); var moveMs = new List<double>(); var demoMs = new List<double>();
            for (int i = 0; i < reps; i++)
            {
                sw.Restart(); var c = e.CloneLight(); sw.Stop(); cloneMs.Add(sw.Elapsed.TotalMilliseconds);
                c.funds = 1e9;
                sw.Restart(); var nb = c.Place("stilt_house", px, py, free: false, quiet: true, active: true); c.EnsureComputed(); sw.Stop();
                placeMs.Add(nb != null ? sw.Elapsed.TotalMilliseconds : 0);
            }
            if (hasMoveFree)
            {
                for (int i = 0; i < reps; i++)
                {
                    var c = e.CloneLight(); c.funds = 1e9;
                    sw.Restart(); bool okm = c.Move(sampleUid, mx, my, quiet: true); c.EnsureComputed(); sw.Stop();
                    moveMs.Add(okm ? sw.Elapsed.TotalMilliseconds : 0);
                }
            }
            if (sampleUid > 0)
            {
                for (int i = 0; i < reps; i++)
                {
                    var c = e.CloneLight();
                    sw.Restart(); c.Demolish(sampleUid, true); c.EnsureComputed(); sw.Stop();
                    demoMs.Add(sw.Elapsed.TotalMilliseconds);
                }
            }
            res["clone_light"] = R121Stat(cloneMs);
            res["place_commit"] = R121Stat(placeMs);
            res["move_commit"] = R121Stat(moveMs);
            res["demolish_commit"] = R121Stat(demoMs);

            var inspMs = new List<double>();
            for (int i = 0; i < Math.Min(3, reps); i++)
            {
                sw.Restart(); e.RoadInspection(); sw.Stop(); inspMs.Add(sw.Elapsed.TotalMilliseconds);
            }
            res["road_inspection"] = R121Stat(inspMs);

            var expMs = new List<double>();
            for (int i = 0; i < Math.Min(3, reps); i++)
            {
                sw.Restart(); ER3Json.Write(e.ExportState()); sw.Stop(); expMs.Add(sw.Elapsed.TotalMilliseconds);
            }
            res["export_state"] = R121Stat(expMs);

            var idle = e.CloneLight();
            idle.t = (idle.day - 1) * (int)idle.rules.day_seconds + 1;
            idle.dirty = false; idle.dirty_routes = false;
            int rc0 = ER3Engine.RecomputeCount;
            sw.Restart();
            for (int i = 0; i < 20; i++) idle.Tick();
            sw.Stop();
            res["tick_20_ms"] = Math.Round(sw.Elapsed.TotalMilliseconds, 3);
            res["tick_recomputes"] = ER3Engine.RecomputeCount - rc0;
            res["tick_dirty_after"] = idle.dirty || idle.dirty_routes;
            res["complete"] = placed >= n;
            return res;
        }

        private static Dictionary<string, object> R121BenchExisting(ER3Engine e, int reps)
        {
            int roads = 0, accessible = 0, routes = 0, sampleUid = -1;
            foreach (var b in e.buildings)
            {
                if (b.is_road) roads++;
                else
                {
                    if (b.accessible) accessible++;
                    if (sampleUid < 0 && b.state == 1 && !b.is_gift && b.d.cat != "road" && b.d.cat != "scenery") sampleUid = b.uid;
                }
            }
            if (e.routes != null) routes = e.routes.Count;
            string bid = e.Unlocked("harbor_hut") ? "harbor_hut" : "farm";
            int px = -1, py = -1, mx = -1, my = -1;
            bool hasFree = R121FindFree(e, bid, out px, out py);
            bool hasMoveFree = sampleUid > 0 && R121FindFree(e, "farm", out mx, out my);
            var res = new Dictionary<string, object>
            {
                ["buildings"] = e.buildings.Count, ["roads"] = roads, ["accessible"] = accessible, ["routes"] = routes,
            };
            var sw = new System.Diagnostics.Stopwatch();
            int b0 = e.buildings.Count; double f0 = e.funds;
            if (hasFree)
            {
                var pvp = new List<double>();
                bool pvOk = false;
                for (int i = 0; i < Math.Min(3, reps); i++)
                {
                    sw.Restart(); var pv = e.PreviewPlace(bid, px, py); sw.Stop();
                    pvp.Add(sw.Elapsed.TotalMilliseconds);
                    pvOk = pv != null && J.Bool(pv, "ok");
                }
                res["preview_place"] = R121Stat(pvp);
                res["preview_place_ok"] = pvOk;
                res["preview_bid"] = bid;
            }
            if (hasMoveFree)
            {
                var pvm = new List<double>();
                bool pmOk = false;
                for (int i = 0; i < Math.Min(2, reps); i++)
                {
                    sw.Restart(); var pm = e.PreviewMove(sampleUid, mx, my); sw.Stop();
                    pvm.Add(sw.Elapsed.TotalMilliseconds);
                    pmOk = pm != null && J.Bool(pm, "ok");
                }
                res["preview_move"] = R121Stat(pvm);
                res["preview_move_ok"] = pmOk;
            }
            res["preview_side_effect_free"] = e.buildings.Count == b0 && Math.Abs(e.funds - f0) < 1e-6;

            var recMs = new List<double>();
            for (int i = 0; i < Math.Min(3, reps); i++)
            {
                var c = e.CloneLight();
                c.dirty_routes = true; c.dirty = true;
                sw.Restart(); c.Recompute(); sw.Stop();
                recMs.Add(sw.Elapsed.TotalMilliseconds);
            }
            res["full_recompute"] = R121Stat(recMs);

            var clMs = new List<double>();
            for (int i = 0; i < Math.Min(3, reps); i++)
            {
                sw.Restart(); e.CloneLight(); sw.Stop();
                clMs.Add(sw.Elapsed.TotalMilliseconds);
            }
            res["clone_light"] = R121Stat(clMs);

            var inspMs = new List<double>();
            for (int i = 0; i < Math.Min(3, reps); i++)
            {
                sw.Restart(); e.RoadInspection(); sw.Stop();
                inspMs.Add(sw.Elapsed.TotalMilliseconds);
            }
            res["road_inspection"] = R121Stat(inspMs);

            var expMs = new List<double>();
            for (int i = 0; i < Math.Min(3, reps); i++)
            {
                sw.Restart(); ER3Json.Write(e.ExportState()); sw.Stop();
                expMs.Add(sw.Elapsed.TotalMilliseconds);
            }
            res["export_state"] = R121Stat(expMs);

            int rc0 = ER3Engine.RecomputeCount;
            var idle = e.CloneLight();
            idle.dirty = false; idle.dirty_routes = false;
            rc0 = ER3Engine.RecomputeCount;
            sw.Restart();
            for (int i = 0; i < 20; i++) idle.Tick();
            sw.Stop();
            res["tick_20_ms"] = Math.Round(sw.Elapsed.TotalMilliseconds, 3);
            res["tick_recomputes"] = ER3Engine.RecomputeCount - rc0;
            res["tick_dirty_after"] = idle.dirty || idle.dirty_routes;
            return res;
        }

        private IEnumerator RunR121Perf()
        {
            Application.runInBackground = true;
            FlashbackR6.FlashbackR6Player.BackgroundPauseEnabled = false;
            yield return T7ContinueFromMenu();
            yield return WaitActive(30f);
            if (cam == null) cam = Camera.main;
            GameManager gm = GameManager.Instance;
            EconomyR3Runtime rt = EconomyR3Runtime.Instance;
            Check("r121 perf runtime", gm != null && rt != null && rt.engine != null, gm != null ? "day=" + gm.day : "null");
            if (gm == null || rt == null || rt.engine == null) yield break;
            for (int i = 0; i < 20 && ui != null && ui.dayIntro.Visible; i++) { ui.dayIntro.Skip(); yield return null; }
            yield return WaitReal(0.6f);
            Time.timeScale = 1f;
            var e0 = rt.engine;
            int reps = 5;
            int.TryParse(ArgOf(Environment.GetCommandLineArgs(), "-r121reps") ?? "5", out reps);
            reps = Math.Max(1, Math.Min(10, reps));
            var report = new Dictionary<string, object>
            {
                ["schema"] = "r121-perf-1",
                ["historical"] = new Dictionary<string, object>
                {
                    ["day"] = e0.day, ["t"] = e0.t, ["buildings"] = e0.buildings.Count, ["funds"] = Math.Round(e0.funds, 2),
                    ["pop"] = e0.TotalPop(), ["save_file"] = SaveManager.GetSaveFilePath(),
                },
            };

            ER3Engine.CloneCount = 0; ER3Engine.RecomputeCount = 0;
            var frames = new List<double>();
            float tEnd = Time.unscaledTime + 2.0f;
            float sum = 0f; int nf = 0; float max = 0f; float prev = Time.unscaledTime;
            while (Time.unscaledTime < tEnd)
            {
                yield return null;
                float now = Time.unscaledTime;
                float dt = now - prev; prev = now;
                if (dt > 0f) { frames.Add(dt * 1000.0); sum += dt; nf++; if (dt > max) max = dt; }
            }
            report["idle_realtime"] = new Dictionary<string, object>
            {
                ["seconds"] = Math.Round(sum, 2), ["frames"] = nf, ["avg_fps"] = nf > 0 ? Math.Round(nf / sum, 1) : 0,
                ["avg_frame_ms"] = nf > 0 ? Math.Round(sum / nf * 1000.0, 2) : 0, ["max_frame_ms"] = Math.Round(max * 1000.0, 2),
                ["p95_frame_ms"] = R121Stat(frames)["p95_ms"],
                ["clone_calls"] = ER3Engine.CloneCount, ["recompute_calls"] = ER3Engine.RecomputeCount,
                ["memory"] = R1162Mem("r121_idle"),
            };
            report["historical_ops"] = R121BenchExisting(e0, reps);

            string sizesArg = ArgOf(Environment.GetCommandLineArgs(), "-r121sizes") ?? "50,100,242,303,400,500";
            ER3Map flat = R121FlatMap();
            ER3Config cfg = e0.config;
            var rows = new List<object>();
            bool savedRoot = cfg.rules.require_fountain_root;
            cfg.rules.require_fountain_root = false;
            try
            {
                foreach (string part in sizesArg.Split(','))
                {
                    int n;
                    if (!int.TryParse(part.Trim(), out n) || n <= 0) continue;
                    var r = R121BenchTown(flat, cfg, n, reps);
                    rows.Add(r);
                    Debug.Log("[R121Perf] n=" + n + " placed=" + r["placed"] + " complete=" + r["complete"]);
                }
            }
            finally
            {
                cfg.rules.require_fountain_root = savedRoot;
            }
            report["synthetic_note"] = "flat 100x130 all-land test map; root prerequisite temporarily relaxed so every road cell is rooted; fountain omitted; buildings placed active with free_mode funds; restored after benchmark";
            report["engine_rows"] = rows;
            report["reps"] = reps;
            R6Write("r121_perf_report.json", report);
            yield return WaitReal(0.2f);
            Debug.Log("[R121Perf] done rows=" + rows.Count);
        }
    }
}
