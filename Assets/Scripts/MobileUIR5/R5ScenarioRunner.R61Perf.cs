using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using EconomyR3;
using FlashbackR6;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MobileUIR5
{
    // R61 performance probes: empty / 60 / 100 buildings / 100+ decorations, continuous build, zoom, day change, flashback, menu return.
    public partial class R5ScenarioRunner
    {
        private static Dictionary<string, object> R61Stats(List<double> raw, out long maxDraw, out int gc0, out int gc1, out int gc2)
        {
            maxDraw = -1; gc0 = gc1 = gc2 = 0;
            var d = new Dictionary<string, object>();
            if (raw == null || raw.Count == 0) { d["frames"] = 0; return d; }
            var sorted = new List<double>(raw);
            sorted.Sort();
            double sum = 0; int over33 = 0, over50 = 0;
            foreach (double x in raw) { sum += x; if (x > 33.0) over33++; if (x > 50.0) over50++; }
            Func<double, double> pct = q => sorted[Mathf.Min(sorted.Count - 1, (int)(sorted.Count * q))];
            d["frames"] = raw.Count;
            d["avg_ms"] = Math.Round(sum / raw.Count, 3);
            d["p50_ms"] = Math.Round(pct(0.50), 3);
            d["p95_ms"] = Math.Round(pct(0.95), 3);
            d["p99_ms"] = Math.Round(pct(0.99), 3);
            d["max_ms"] = Math.Round(sorted[sorted.Count - 1], 3);
            d["fps_avg"] = Math.Round(1000.0 / Math.Max(0.001, sum / raw.Count), 2);
            d["over33ms"] = over33;
            d["over50ms"] = over50;
            return d;
        }

        private static double R61Bpp(TextureFormat f)
        {
            switch (f)
            {
                case TextureFormat.RGBA32: case TextureFormat.ARGB32: return 4.0;
                case TextureFormat.RGB24: return 3.0;
                case TextureFormat.RGBA4444: case TextureFormat.ARGB4444: case TextureFormat.RGB565: return 2.0;
                case TextureFormat.DXT5: case TextureFormat.BC7: case TextureFormat.ETC2_RGBA8: case TextureFormat.BC5: return 1.0;
                case TextureFormat.DXT1: case TextureFormat.ETC_RGB4: return 0.5;
                default: return 4.0;
            }
        }

        private static Dictionary<string, object> R61TextureInfo()
        {
            int n = 0, icons = 0, sprites = 0, unreadable = 0, mipmaps = 0, readable = 0;
            long rgbaBytes = 0; double fmtBytes = 0;
            var byFmt = new Dictionary<string, object>();
            var samples = new List<object>();
            foreach (Texture2D t in Resources.FindObjectsOfTypeAll<Texture2D>())
            {
                if (t == null) continue;
                string nm = t.name ?? "";
                if (!nm.StartsWith("r61_", StringComparison.Ordinal)) continue;
                n++;
                bool isIcon = !nm.Contains("_o0") && !nm.Contains("_o1") && !nm.Contains("_m0") && !nm.Contains("_m1") && !nm.Contains("_m2") && !nm.Contains("_m3") && !nm.Contains("_m4") && !nm.Contains("_m5") && !nm.Contains("_m6") && !nm.Contains("_m7") && !nm.Contains("_m8") && !nm.Contains("_m9");
                if (isIcon && t.width <= 512) icons++; else sprites++;
                long b = (long)t.width * t.height * 4;
                if (t.mipmapCount > 1) { b = b * 4 / 3; mipmaps++; }
                rgbaBytes += b;
                double fb = (double)t.width * t.height * R61Bpp(t.format);
                if (t.mipmapCount > 1) fb = fb * 4.0 / 3.0;
                fmtBytes += fb;
                string key = t.width + "x" + t.height + ":" + t.format;
                int c; if (byFmt.TryGetValue(key, out object oval)) c = Convert.ToInt32(oval); else c = 0;
                byFmt[key] = c + 1;
                if (samples.Count < 48) samples.Add(nm + "|" + key);
                if (!t.isReadable) unreadable++; else readable++;
            }
            return new Dictionary<string, object>
            {
                ["count"] = n, ["icons"] = icons, ["sprites"] = sprites,
                ["rgba32_theoretical_mb"] = Math.Round(rgbaBytes / 1048576.0, 2),
                ["format_estimate_mb"] = Math.Round(fmtBytes / 1048576.0, 2),
                ["mipmapped"] = mipmaps, ["readable"] = readable, ["not_readable"] = unreadable,
                ["by_format"] = byFmt, ["samples"] = samples,
            };
        }

        private static long R61Draw(Unity.Profiling.ProfilerRecorder rec)
        {
            try { return rec.Valid ? rec.LastValue : -1; } catch { return -1; }
        }

        private IEnumerator R61Measure(string name, int frames, Dictionary<string, object> into, int warmup = 12)
        {
            for (int i = 0; i < warmup; i++) yield return new WaitForEndOfFrame();
            long mem0 = GC.GetTotalMemory(false);
            long mono0 = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong();
            long alloc0 = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong();
            long res0 = UnityEngine.Profiling.Profiler.GetTotalReservedMemoryLong();
            int g0 = GC.CollectionCount(0), g1 = GC.CollectionCount(1), g2 = GC.CollectionCount(2);
            var raw = new List<double>(frames);
            var sw = new System.Diagnostics.Stopwatch();
            Unity.Profiling.ProfilerRecorder drawRec = default;
            long maxDraw = -1;
            try { drawRec = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "Draw Calls Count"); } catch { }
            for (int i = 0; i < frames; i++)
            {
                sw.Restart();
                yield return new WaitForEndOfFrame();
                sw.Stop();
                raw.Add(sw.Elapsed.TotalMilliseconds);
                long dv = R61Draw(drawRec);
                if (dv > maxDraw) maxDraw = dv;
            }
            if (drawRec.Valid) drawRec.Dispose();
            int g0b = GC.CollectionCount(0), g1b = GC.CollectionCount(1), g2b = GC.CollectionCount(2);
            long mem1 = GC.GetTotalMemory(false);
            long mono1 = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong();
            long alloc1 = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong();
            long res1 = UnityEngine.Profiling.Profiler.GetTotalReservedMemoryLong();
            long maxDrawOut; int d0, d1, d2;
            var st = R61Stats(raw, out maxDrawOut, out d0, out d1, out d2);
            st["drawCallsMax"] = maxDraw;
            st["gc_gen0"] = g0b - g0; st["gc_gen1"] = g1b - g1; st["gc_gen2"] = g2b - g2;
            st["managed_start_mb"] = Math.Round(mem0 / 1048576.0, 2);
            st["managed_end_mb"] = Math.Round(mem1 / 1048576.0, 2);
            st["mono_used_mb"] = Math.Round(mono1 / 1048576.0, 2);
            st["total_allocated_mb"] = Math.Round(alloc1 / 1048576.0, 2);
            st["total_reserved_mb"] = Math.Round(res1 / 1048576.0, 2);
            st["working_set_mb"] = Math.Round(Environment.WorkingSet / 1048576.0, 2);
            st["textures"] = R61TextureInfo();
            into[name] = st;
        }

        private static bool R61FindCellInOrder(ER3Engine e, string bid, int rot, List<Vector2Int> order, out int ox, out int oy)
        {
            var def = e.Def(bid);
            ox = oy = -1;
            if (def == null) return false;
            ER3Engine.Footprint(def, rot, out int w, out int h);
            foreach (var c in order)
            {
                if (c.x + w > e.w || c.y + h > e.h) continue;
                if (e.CanPlace(bid, c.x, c.y, -1, rot)) { ox = c.x; oy = c.y; return true; }
            }
            return false;
        }

        private IEnumerator RunR61Perf()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            yield return WaitActive(30f);
            if (cam == null) cam = Camera.main;
            GameManager gm = GameManager.Instance;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            if (gm == null || r3 == null || r3.engine == null) { Check("r61 perf runtime", false); yield break; }
            yield return WaitReal(0.4f);
            if (ui != null && ui.dayIntro.Visible) { ui.dayIntro.Skip(); yield return WaitReal(0.3f); }
            var rep = new Dictionary<string, object>
            {
                ["schema"] = "r61-perf-1", ["width"] = Screen.width, ["height"] = Screen.height,
                ["gpu_measured"] = false, ["gpu"] = SystemInfo.graphicsDeviceName,
                ["note"] = "CPU frame wall-clock at WaitForEndOfFrame with vSync=0/targetFPS=-1; memory from Unity Profiler runtime; no external GPU timer",
                ["states"] = new Dictionary<string, object>(),
            };
            var states = (Dictionary<string, object>)rep["states"];
            int gpuMem = SystemInfo.graphicsMemorySize;
            rep["gpuMemoryMB"] = gpuMem;

            // 1) empty island (day 1, fountain only)
            yield return R61Measure("empty_island", 180, states);
            Check("r61 perf empty island", r3.engine.buildings.Count == 1, "b=" + r3.engine.buildings.Count);

            // 2) day change day1 -> day2 (no flashback)
            var dayDts = new List<double>();
            var swDay = new System.Diagnostics.Stopwatch();
            gm.SkipCurrentDay();
            float dead = Time.unscaledTime + 30f;
            while (Time.unscaledTime < dead)
            {
                swDay.Restart();
                yield return null;
                swDay.Stop();
                dayDts.Add(swDay.Elapsed.TotalMilliseconds);
                if (gm.day >= 2 && gm.CurrentState == GameState.Normal) break;
            }
            if (ui != null && ui.dayIntro.Visible) { ui.dayIntro.Skip(); yield return WaitReal(0.25f); }
            long dd; int dg0, dg1, dg2;
            var dayStats = R61Stats(dayDts, out dd, out dg0, out dg1, out dg2);
            dayStats["drawCallsMax"] = dd;
            states["day_change_day1_to_day2"] = dayStats;
            Check("r61 perf day change", gm.day == 2 && gm.CurrentState == GameState.Normal, "day=" + gm.day + " state=" + gm.CurrentState);

            // 3) build perf town: day 9, debug funds, roads + 60 then 100 buildings
            yield return PrepareDay(9);
            r3 = EconomyR3Runtime.Instance;
            ER3Engine e = r3.engine;
            R6SetFunds(e, 3000000);
            r3.SyncHud();
            var order = R7CellOrder(e, "near");
            int roads = 0;
            var roadSim = new R7Sim { e = e };
            R7BuildRoadCandidates(roadSim);
            foreach (var c in roadSim.roadCandidates)
            {
                if (roads >= 28) break;
                if (!e.CanPlace("road", c.x, c.y)) continue;
                if (!R7RoadConnected(e, c.x, c.y)) continue;
                if (R61PlaceLive(e, "road", c.x, c.y) > 0) roads++;
            }
            string[] cycle = { "harbor_hut", "stall", "farm", "garden_cabin", "stone_house", "grocery", "bakery", "fish_shop", "big_tree", "flowerbed", "lamp", "well", "stilt_house", "row_house" };
            int placedBase = 0, placeFail = 0;
            Action<int> fillTo = target =>
            {
                while (placedBase < target)
                {
                    string bid = cycle[placedBase % cycle.Length];
                    int x, y;
                    if (!R61FindCellInOrder(e, bid, 0, order, out x, out y) || R61PlaceLive(e, bid, x, y) <= 0) { placeFail++; break; }
                    placedBase++;
                }
            };
            fillTo(60);
            r3.SyncHud(); r3.SyncAllVisuals(); r3.RefreshRoadSprites();
            yield return WaitReal(0.4f);
            states["meta_city60"] = new Dictionary<string, object> { ["non_road"] = placedBase, ["roads"] = roads, ["total"] = e.buildings.Count, ["fail"] = placeFail };
            Check("r61 perf city60", placedBase >= 60, "placed=" + placedBase + " roads=" + roads + " fail=" + placeFail);
            yield return R61Measure("city60", 180, states);

            fillTo(100);
            r3.SyncHud(); r3.SyncAllVisuals(); r3.RefreshRoadSprites();
            yield return WaitReal(0.4f);
            states["meta_city100"] = new Dictionary<string, object> { ["non_road"] = placedBase, ["roads"] = roads, ["total"] = e.buildings.Count, ["fail"] = placeFail };
            Check("r61 perf city100", placedBase >= 100, "placed=" + placedBase + " roads=" + roads + " fail=" + placeFail);
            yield return R61Measure("city100", 180, states);

            // 4) continuous placement of 32 decorations
            var contDts = new List<double>();
            var contMs = new List<double>();
            var sw = new System.Diagnostics.Stopwatch();
            int placedDecor = 0;
            var tags = new List<string>(R61DecorationEconomy.Entries.Keys);
            for (int k = 0; k < tags.Count; k++)
            {
                string tag = tags[k];
                int rot = 0;
                if (R61DecorationEconomy.Entries[tag].swap_footprint && (k % 3 == 0)) rot = 1;
                int x, y;
                sw.Restart();
                bool ok = R61FindCellInOrder(e, tag, rot, order, out x, out y) && R61PlaceLive(e, tag, x, y, rot) > 0;
                sw.Stop();
                contMs.Add(sw.Elapsed.TotalMilliseconds);
                if (ok) placedDecor++;
                yield return null;
                contDts.Add(Time.unscaledDeltaTime * 1000.0);
            }
            r3.SyncHud(); r3.SyncAllVisuals();
            long cd; int cg0, cg1, cg2;
            var contStats = R61Stats(contDts, out cd, out cg0, out cg1, out cg2);
            contStats["drawCallsMax"] = cd;
            contStats["place_actions"] = placedDecor;
            contStats["place_ms_avg"] = Math.Round(contMs.Count > 0 ? contMs.Sum() / contMs.Count : 0, 2);
            contStats["place_ms_max"] = Math.Round(contMs.Count > 0 ? Max(contMs) : 0, 2);
            states["continuous_build_32decor"] = contStats;
            Check("r61 perf continuous 32 decor", placedDecor == 32, "placed=" + placedDecor);

            // 5) 100+ decorations: fill to 120 decoration instances
            int decorAdded = 0;
            for (int k = 0; placedDecor + decorAdded < 120 && k < 400; k++)
            {
                string tag = tags[k % tags.Count];
                int rot = (R61DecorationEconomy.Entries[tag].swap_footprint && k % 4 == 1) ? 1 : 0;
                int x, y;
                if (!R61FindCellInOrder(e, tag, rot, order, out x, out y)) break;
                if (R61PlaceLive(e, tag, x, y, rot) > 0) decorAdded++;
            }
            int decorTotal = 0;
            foreach (ER3Building b in e.buildings) if (b.bid != null && b.bid.StartsWith("r61_", StringComparison.Ordinal)) decorTotal++;
            r3.SyncHud(); r3.SyncAllVisuals();
            yield return WaitReal(0.4f);
            states["meta_decor"] = new Dictionary<string, object> { ["decorations"] = decorTotal, ["base_non_road"] = placedBase, ["roads"] = roads, ["total"] = e.buildings.Count };
            Check("r61 perf decor 100+", decorTotal >= 100, "decor=" + decorTotal + " total=" + e.buildings.Count);
            yield return R61Measure("decor100plus", 180, states);

            // 6) rapid zoom / pan
            var zoomDts = new List<double>();
            Vector3 camPos = cam.transform.position;
            float camOrtho = cam.orthographicSize;
            float t0 = Time.unscaledTime;
            while (Time.unscaledTime - t0 < 2.5f)
            {
                float t = Time.unscaledTime - t0;
                cam.transform.position = camPos + new Vector3(Mathf.Sin(t * 1.6f) * 0.8f, Mathf.Cos(t * 1.2f) * 0.5f, 0f);
                cam.orthographicSize = Mathf.Lerp(Mathf.Max(2f, camOrtho * 0.45f), camOrtho * 1.15f, (Mathf.Sin(t * 3f) + 1f) * 0.5f);
                yield return null;
                zoomDts.Add(Time.unscaledDeltaTime * 1000.0);
            }
            cam.transform.position = camPos; cam.orthographicSize = camOrtho;
            long zd; int zg0, zg1, zg2;
            var zoomStats = R61Stats(zoomDts, out zd, out zg0, out zg1, out zg2);
            zoomStats["drawCallsMax"] = zd;
            states["rapid_zoom"] = zoomStats;

            // 7) flashback day 4 while town is loaded
            var fbDts = new List<double>();
            bool fbStarted = FlashbackR6Runtime.DebugStartShowcase(4, new FlashbackR6Options { injectInput = true, startShot = 0 }, r => { });
            bool fbShowing = fbStarted;
            if (fbStarted)
            {
                var swF = new System.Diagnostics.Stopwatch();
                for (int i = 0; i < 120; i++)
                {
                    swF.Restart();
                    yield return null;
                    swF.Stop();
                    fbDts.Add(swF.Elapsed.TotalMilliseconds);
                }
                FlashbackR6Runtime.Player.DebugRequestSkip();
                float until = Time.realtimeSinceStartup + 3f;
                while (FlashbackR6Runtime.IsShowing && Time.realtimeSinceStartup < until) yield return null;
            }
            Time.timeScale = 1f;
            long fd; int fg0, fg1, fg2;
            var fbStats = R61Stats(fbDts, out fd, out fg0, out fg1, out fg2);
            fbStats["drawCallsMax"] = fd; fbStats["started"] = fbStarted;
            states["flashback_day4"] = fbStats;
            Check("r61 perf flashback", fbStarted && !FlashbackR6Runtime.IsShowing, "started=" + fbStarted + " showing=" + FlashbackR6Runtime.IsShowing);

            // 8) return to main menu and unload
            long allocBefore = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong();
            long resBefore = UnityEngine.Profiling.Profiler.GetTotalReservedMemoryLong();
            long monoBefore = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong();
            var texBefore = R61TextureInfo();
            SceneManager.LoadScene("MainMenu_Waterline");
            yield return null; yield return null;
            float menuUntil = Time.realtimeSinceStartup + 15f;
            while (Time.realtimeSinceStartup < menuUntil && SceneManager.GetActiveScene().name != "MainMenu_Waterline") yield return null;
            yield return WaitReal(0.8f);
            var texMenu = R61TextureInfo();
            long allocMenu = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong();
            long resMenu = UnityEngine.Profiling.Profiler.GetTotalReservedMemoryLong();
            long monoMenu = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong();
            yield return Resources.UnloadUnusedAssets();
            yield return null; yield return null;
            var texAfter = R61TextureInfo();
            long allocAfter = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong();
            long resAfter = UnityEngine.Profiling.Profiler.GetTotalReservedMemoryLong();
            long monoAfter = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong();
            states["return_menu"] = new Dictionary<string, object>
            {
                ["scene"] = SceneManager.GetActiveScene().name,
                ["total_allocated_before_mb"] = Math.Round(allocBefore / 1048576.0, 2),
                ["total_allocated_menu_mb"] = Math.Round(allocMenu / 1048576.0, 2),
                ["total_allocated_after_unload_mb"] = Math.Round(allocAfter / 1048576.0, 2),
                ["total_reserved_before_mb"] = Math.Round(resBefore / 1048576.0, 2),
                ["total_reserved_menu_mb"] = Math.Round(resMenu / 1048576.0, 2),
                ["total_reserved_after_unload_mb"] = Math.Round(resAfter / 1048576.0, 2),
                ["mono_used_before_mb"] = Math.Round(monoBefore / 1048576.0, 2),
                ["mono_used_menu_mb"] = Math.Round(monoMenu / 1048576.0, 2),
                ["mono_used_after_unload_mb"] = Math.Round(monoAfter / 1048576.0, 2),
                ["working_set_note"] = "Environment.WorkingSet returns 0 under Mono; Unity Profiler memory used instead",
                ["r61_textures_before"] = texBefore, ["r61_textures_menu"] = texMenu, ["r61_textures_after_unload"] = texAfter,
                ["note"] = "SceneManager.LoadScene(MainMenu_Waterline); Resources.UnloadUnusedAssets() after 2 frames; not real pause-overlay click",
            };
            Check("r61 perf return menu", SceneManager.GetActiveScene().name == "MainMenu_Waterline", "scene=" + SceneManager.GetActiveScene().name);
            R6Write("r61_perf_report.json", rep);
        }

        private static double Max(List<double> xs)
        {
            double m = 0;
            foreach (double x in xs) if (x > m) m = x;
            return m;
        }
    }
}
