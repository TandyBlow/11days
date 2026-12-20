using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EconomyR3
{
    public partial class EconomyR3Verifier
    {
        internal List<Vector2Int> BuildScanCells()
        {
            var e = rt.engine;
            float cx = e.map.fountainX + 4f, cy = e.map.fountainY + 4f;
            var list = new List<Vector2Int>(e.w * e.h);
            for (int y = 0; y < e.h; y++)
                for (int x = 0; x < e.w; x++) list.Add(new Vector2Int(x, y));
            list.Sort((a, b) =>
            {
                float da = Mathf.Abs(a.x - cx) + Mathf.Abs(a.y - cy);
                float db = Mathf.Abs(b.x - cx) + Mathf.Abs(b.y - cy);
                return da != db ? da.CompareTo(db) : (a.y != b.y ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x));
            });
            return list;
        }

        internal bool PlaceRealScan(BuildingData data, List<Vector2Int> cells, out int uid)
        {
            uid = -1;
            if (data == null) return false;
            var e = rt.engine;
            foreach (var c in cells)
            {
                if (c.x + data.width > e.w || c.y + data.height > e.h) continue;
                if (!rt.CanPlaceBuilding(data, c.x, c.y)) continue;
                if (PlaceReal(data, c.x, c.y))
                {
                    uid = e.buildings[e.buildings.Count - 1].uid;
                    return true;
                }
            }
            return false;
        }

        static bool RectAdjacent(int x1, int y1, int w1, int h1, int x2, int y2, int w2, int h2)
        {
            bool ox = x1 < x2 + w2 && x1 + w1 > x2;
            bool oy = y1 < y2 + h2 && y1 + h1 > y2;
            bool touchX = (x1 + w1 == x2 || x2 + w2 == x1) && oy;
            bool touchY = (y1 + h1 == y2 || y2 + h2 == y1) && ox;
            return touchX || touchY;
        }

        // ------------------------------------------------------------------ load fallback

        IEnumerator RunLoadFallbackImpl()
        {
            yield return WaitFor(() => SceneManager.GetActiveScene().name == "SampleScene" && rt != null && rt.engine != null && gm != null, 25);
            if (rt == null || rt.engine == null) { Check("fallback_engine", false); FinishAndQuit(); yield break; }
            yield return WaitFor(() => !string.IsNullOrEmpty(rt.lastNotice), 6);
            var e = rt.engine;
            Check("fallback_new_game", gm.day == 1 && Math.Abs(e.funds - 800) < 1e-6 && Math.Abs(e.stock - 120) < 1e-6
                && e.buildings.Count == 1 && e.buildings[0].bid == "fountain",
                $"day={gm.day} funds={e.funds} stock={e.stock} b={e.buildings.Count}");
            string notice = rt.lastNotice ?? "";
            bool noticeOk = expectArg == "corrupt"
                ? (notice.Contains("损坏") || notice.Contains("不兼容"))
                : notice.Contains("旧经营存档");
            Check("fallback_notice", noticeOk, notice);
            string saveDir = Path.GetDirectoryName(SaveManager.GetSaveFilePath());
            string prefix = expectArg == "corrupt" ? "savegame.r3_corrupt_" : "savegame.legacy_v4_";
            string[] backups = Directory.Exists(saveDir) ? Directory.GetFiles(saveDir, prefix + "*.json") : new string[0];
            Check("fallback_backup_exists", backups.Length >= 1, saveDir + " prefix=" + prefix);
            extra["notice"] = notice;
            extra["backups"] = backups.Select(Path.GetFileName).ToList();
            extra["save_dir"] = saveDir;
            yield return WaitRealtime(0.5f);
            FinishAndQuit();
        }

        // ------------------------------------------------------------------ UI data interface & 32-building detail

        IEnumerator RunUiCheckImpl()
        {
            yield return WaitFor(() => SceneManager.GetActiveScene().name == "SampleScene" && rt != null && rt.engine != null && rt.panel != null && rt.panel.IsBuilt && gm != null && gm.CurrentState == GameState.Normal, 25);
            if (rt == null || rt.engine == null) { Check("ui_engine", false); FinishAndQuit(); yield break; }
            yield return null;
            targetScale = 0f; Time.timeScale = 0f;
            yield return null; yield return null;
            var e = rt.engine;
            var cfg = rt.config;

            // --- day-1 API state before free build unlock
            var snap = EconomyR3Api.Snapshot();
            string[] needKeys = { "available", "day", "day_seconds", "day_elapsed", "day_time_remaining", "is_night", "funds", "stock", "cap", "pop",
                "prod_per_min", "consume_per_min", "sales_per_min", "demand_per_min", "income_per_min", "shop_income_per_min", "buildings", "warnings", "unlocked", "softlock" };
            bool keysOk = true;
            foreach (string k in needKeys) if (!snap.ContainsKey(k)) { keysOk = false; break; }
            Check("api_snapshot_keys", keysOk && J.Bool(snap, "available"), "keys=" + snap.Count);
            Check("api_new_game_values", Math.Abs(J.Num(snap, "funds") - 800) < 1e-6 && Math.Abs(J.Num(snap, "stock") - 120) < 1e-6
                && J.Int(snap, "day") == 1 && J.Int(snap, "pop") == 0, "");
            var buildable = EconomyR3Api.BuildableList();
            Check("api_buildable_count", buildable.Count == 31, "count=" + buildable.Count);
            var apartment = buildable.Select(J.Obj).FirstOrDefault(x => x != null && J.Str(x, "id") == "apartment");
            Check("api_lock_reason_day", apartment != null && !J.Bool(apartment, "unlocked") && (J.Str(apartment, "lock_reason") ?? "").Contains("第 7 日"), apartment != null ? J.Str(apartment, "lock_reason", "") : "null");
            var heartItem = buildable.Select(J.Obj).FirstOrDefault(x => x != null && J.Str(x, "id") == "heart_of_sea");
            Check("api_lock_ng_only", heartItem != null && J.Bool(heartItem, "ng_only") && !string.IsNullOrEmpty(J.Str(heartItem, "lock_reason", "")),
                heartItem != null ? J.Str(heartItem, "lock_reason", "") : "null");
            bool ngApi = J.Bool(snap, "is_new_game_plus");
            Check("api_true_cost_by_mode", apartment != null && (ngApi ? apartment["cost_true"] != null : apartment["cost_true"] == null), "ng=" + ngApi);
            Check("config_32_crops_4", cfg.buildings.Count == 32 && cfg.crops.Count == 4, $"{cfg.buildings.Count}/{cfg.crops.Count}");

            // --- database mapping & prefab completeness
            int existing = 0, placeholder = 0, prefabBad = 0, mappedPrefabs = 0;
            foreach (var d in cfg.buildings)
            {
                var bd = FindR3Data(d.id, false);
                if (bd == null || bd.prefab == null) { prefabBad++; continue; }
                var go = bd.prefab;
                if (go.GetComponent<BuildingInstance>() == null || go.GetComponent<SpriteRenderer>() == null || go.GetComponent<BoxCollider>() == null) prefabBad++;
                if (go.GetComponent<EconomyR3PlaceholderMarker>() != null) placeholder++; else existing++;
                var entry = WatercolorBuildingMap.EntryFor(d.id);
                if (entry != null && !string.IsNullOrEmpty(entry.prefab))
                {
                    GameObject expected = Resources.Load<GameObject>(entry.prefab);
                    if (expected != null && go == expected) mappedPrefabs++;
                }
            }
            Check("mapping_32_prefabs", prefabBad == 0 && existing + placeholder == 32, $"existing={existing} placeholder={placeholder} bad={prefabBad}");
            Check("mapping_24_existing_8_placeholder", existing == 24 && placeholder == 8, $"{existing}/{placeholder}");
            Check("mapping_r4_watercolor_14", mappedPrefabs == 14, "mapped=" + mappedPrefabs);
            var r3db = EconomyR3Mode.Database;
            var r3List = r3db.allBuildings.Where(x => x != null).ToList();
            Check("database_r3_32", r3List.Count == 32 && r3List.All(x => x.buildingName != null && x.buildingName.Length > 0), "n=" + r3List.Count);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            bool dbgFound = Resources.FindObjectsOfTypeAll<RectTransform>().Any(t => t != null && t.name == "R3Debug");
#else
            bool dbgFound = false;
#endif
            Check("debug_panel_matches_build", dbgFound == Debug.isDebugBuild, "found=" + dbgFound + " dev=" + Debug.isDebugBuild);

            // --- free unlock & funds for full 32-building detail coverage
            e.free_mode = true;
            e.funds = 60000.0;
            e.stock = 200.0;
            e.day_stats["start_funds"] = e.funds;
            e.day_stats["start_stock"] = e.stock;
            e.min_entry = e.MinEntryCost();
            yield return WaitRealtime(0.35f);
            Check("hud_sync_funds", gm.money >= 59999, "gm.money=" + gm.money);
            var cells = BuildScanCells();
            var placed = new Dictionary<string, int>();
            int placeFail = 0;
            foreach (var d in cfg.buildings)
            {
                if (d.id == "fountain" || d.id == "road") continue;
                var bd = FindR3Data(d.id, false);
                if (!PlaceRealScan(bd, cells, out int uid)) { placeFail++; Debug.LogWarning("[R3V] ui place failed " + d.id); }
                else placed[d.id] = uid;
            }
            // road + heart_of_sea included above (heart not skipped); place road separately
            {
                var roadBd = FindR3Data("road", false);
                var roadCells = BuildScanCells();
                int ruid;
                if (PlaceRealScan(roadBd, roadCells, out ruid)) placed["road"] = ruid; else placeFail++;
            }
            Check("ui_placed_all_31", placeFail == 0 && placed.Count == 31, "placed=" + placed.Count + " fail=" + placeFail);
            // let construction finish via manual ticks while paused
            for (int i = 0; i < 45; i++) rt.AdvanceRealtime(1.0);
            e.EnsureComputed();
            rt.SyncHud();
            yield return WaitRealtime(0.3f);

            int detailChecks = 0, detailFail = 0, sourceHits = 0, placeholderFlagOk = 0;
            var detailSamples = new Dictionary<string, object>();
            var shotTypes = new HashSet<string> { "harbor_hut", "stall", "farm", "well", "big_tree", "heart_of_sea" };
            foreach (var kv in placed)
            {
                int uid = kv.Value;
                if (!e.by_uid.ContainsKey(uid)) { detailFail++; continue; }
                rt.panel.ShowBuilding(uid);
                yield return null; yield return null;
                string txt = rt.panel.DetailText ?? "";
                var det = EconomyR3Api.BuildingDetail(uid);
                bool ok = rt.panel.DetailUid == uid && txt.Length > 10 && det != null && J.Str(det, "name", "").Length > 0;
                if (!ok) { detailFail++; continue; }
                string cat = J.Str(det, "cat", "");
                if (cat == "residence" && J.Arr(det, "terms") == null) detailFail++;
                if (cat == "commerce" && (!det.ContainsKey("customer_residences") || !det.ContainsKey("potential_sales_per_min"))) detailFail++;
                if (cat == "production" && kv.Key == "farm" && (J.Arr(det, "crops") == null || J.Arr(det, "crops").Count != 4)) detailFail++;
                if (J.Arr(det, "source_names") != null && J.Arr(det, "source_names").Count > 0) sourceHits++;
                bool isPh = J.Bool(det, "is_placeholder");
                var marker = FindR3Data(kv.Key, false).prefab.GetComponent<EconomyR3PlaceholderMarker>();
                if (isPh == (marker != null)) placeholderFlagOk++;
                detailChecks++;
                if (shotTypes.Contains(kv.Key))
                {
                    detailSamples[kv.Key] = new Dictionary<string, object>
                    {
                        ["uid"] = uid, ["name"] = J.Str(det, "name", ""), ["cat"] = cat,
                        ["text_len"] = txt.Length, ["is_placeholder"] = isPh,
                        ["keys"] = det.Keys.OrderBy(k => k).ToList(),
                    };
                    yield return Shot("ui_detail_" + kv.Key);
                }
            }
            rt.panel.CloseDetail();
            Check("ui_detail_all_31", detailFail == 0 && detailChecks == 31, $"ok={detailChecks} fail={detailFail}");
            Check("ui_detail_source_uid_breakdown", sourceHits > 0, "buildings_with_sources=" + sourceHits);
            Check("ui_detail_placeholder_flags", placeholderFlagOk == detailChecks, $"{placeholderFlagOk}/{detailChecks}");

            // farm crop switch through runtime + panel refresh
            if (placed.TryGetValue("farm", out int farmUid))
            {
                bool setOk = rt.SetCrop(farmUid, "carrot");
                var farmB = e.by_uid.ContainsKey(farmUid) ? e.by_uid[farmUid] : null;
                rt.panel.ShowBuilding(farmUid);
                yield return null; yield return null;
                string ftxt = rt.panel.DetailText ?? "";
                var fdet = EconomyR3Api.BuildingDetail(farmUid);
                Check("farm_crop_api", setOk && farmB != null && farmB.crop == "carrot" && fdet != null && J.Str(fdet, "crop", "") == "carrot",
                    "crop=" + (farmB != null ? farmB.crop : "null"));
                Check("farm_crop_ui", ftxt.Contains("胡萝卜") || ftxt.Contains("carrot"), "");
                yield return Shot("ui_detail_farm_carrot");
                rt.panel.CloseDetail();
            }

            // NG+ true version pricing & unlock UI data
            bool ng = e.ng;
            if (ng)
            {
                var trueList = um != null ? um.GetUnlockedTrueBuildingsForCategory(BuildingType.Residential) : new List<BuildingData>();
                var harborTrue = trueList.FirstOrDefault(x => x != null && x.name == "harbor_hut_True");
                int expCost = (int)Math.Floor(cfg.byId["harbor_hut"].cost * cfg.rules.ng_mult + 0.5);
                Check("ngplus_true_version_unlocked", harborTrue != null, "count=" + trueList.Count);
                Check("ngplus_true_cost_rule", harborTrue != null && harborTrue.cost == expCost, harborTrue != null ? "cost=" + harborTrue.cost + " exp=" + expCost : "null");
                Check("ngplus_normal_price_kept", Math.Abs(e.UnitCost("harbor_hut", false).Value - cfg.byId["harbor_hut"].cost) < 1e-9, "");
                if (harborTrue != null)
                {
                    var cells2 = BuildScanCells();
                    int tuid;
                    if (PlaceRealScan(harborTrue, cells2, out tuid))
                    {
                        var tb = e.by_uid[tuid];
                        Check("ngplus_true_placed", tb.is_true && Math.Abs(tb.paid - expCost) < 1e-9, "paid=" + tb.paid);
                    }
                    else Check("ngplus_true_placed", false, "no cell");
                }
                var bl = EconomyR3Api.BuildableList().Select(J.Obj).ToList();
                var gc = bl.FirstOrDefault(x => x != null && J.Str(x, "id") == "garden_cabin");
                Check("ngplus_true_cost_in_buildable", gc != null && gc["cost_true"] != null && Math.Abs(J.Num(gc, "cost_true") - Math.Floor(cfg.byId["garden_cabin"].cost * cfg.rules.ng_mult + 0.5)) < 1e-9, "");
            }
            yield return null;
            var snap2 = EconomyR3Api.Snapshot();
            string sum = rt.panel.SummaryText ?? "";
            Check("ui_summary_card", sum.Contains("第") && sum.Contains("现金"), sum.Replace("\n", " "));
            Check("api_warnings_list", EconomyR3Api.WarningsObjects() != null && snap2.ContainsKey("warnings"), "");
            extra["ui"] = new Dictionary<string, object>
            {
                ["placed"] = placed.Count, ["samples"] = detailSamples, ["summary"] = sum,
                ["mapping_existing"] = existing, ["mapping_placeholder"] = placeholder,
                ["source_hits"] = sourceHits, ["is_ngplus"] = ng,
            };
            FinishAndQuit();
        }

        // ------------------------------------------------------------------ performance probes

        IEnumerator RunPerfImpl()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = fpsArg > 0 ? fpsArg : -1;
            yield return WaitFor(() => SceneManager.GetActiveScene().name == "SampleScene" && rt != null && rt.engine != null && gm != null && gm.CurrentState == GameState.Normal, 25);
            if (rt == null || rt.engine == null) { Check("perf_engine", false); FinishAndQuit(); yield break; }
            targetScale = 1f; Time.timeScale = 1f;
            var e = rt.engine;
            e.funds = 1e9;
            e.free_mode = true;
            e.day_stats["start_funds"] = e.funds;
            e.day_stats["start_stock"] = e.stock;
            e.min_entry = e.MinEntryCost();
            yield return WaitRealtime(0.35f);
            int targetN = perfN > 0 ? perfN : 80;
            string[] cycle = { "harbor_hut", "stall", "farm", "garden_cabin", "bench", "lamp", "big_tree", "road", "stone_house", "flowerbed", "well", "bakery" };
            var cells = BuildScanCells();
            int placedN = 0, attempts = 0;
            float placeStart = Time.unscaledTime;
            while (placedN < targetN)
            {
                string bid = cycle[placedN % cycle.Length];
                var data = FindR3Data(bid, false);
                bool ok = false;
                while (attempts < cells.Count && !ok)
                {
                    var c = cells[attempts++];
                    if (c.x + data.width > e.w || c.y + data.height > e.h) continue;
                    if (!rt.CanPlaceBuilding(data, c.x, c.y)) continue;
                    ok = PlaceReal(data, c.x, c.y);
                }
                if (!ok) break;
                placedN++;
            }
            float placeSeconds = Time.unscaledTime - placeStart;
            Check("perf_placed", placedN == targetN, $"placed={placedN}/{targetN} in {placeSeconds:0.0}s");
            yield return WaitRealtime(0.6f);

            // frame timing sample
            var dts = new List<float>(1024);
            long mem0 = GC.GetTotalMemory(false);
            int g0a = GC.CollectionCount(0), g1a = GC.CollectionCount(1), g2a = GC.CollectionCount(2);
            float sampleStart = Time.unscaledTime;
            while (Time.unscaledTime - sampleStart < 4.0f && dts.Count < 4000)
            {
                yield return null;
                dts.Add(Time.unscaledDeltaTime);
            }
            float sampleSeconds = Time.unscaledTime - sampleStart;
            int sampleFrames = dts.Count;
            long mem1 = GC.GetTotalMemory(false);
            int g0b = GC.CollectionCount(0), g1b = GC.CollectionCount(1), g2b = GC.CollectionCount(2);
            dts.Sort();
            double sum = 0; foreach (float x in dts) sum += x;
            float avg = (float)(sum / dts.Count);
            float P(float q) => dts[Mathf.Min(dts.Count - 1, (int)(dts.Count * q))];
            int stutters = 0; foreach (float x in dts) if (x > avg * 2f && x > 0.05f) stutters++;

            // realtime settlement probes via AdvanceRealtime (1 tick per call)
            var advMs = new List<double>();
            var sw = new System.Diagnostics.Stopwatch();
            for (int i = 0; i < 30; i++)
            {
                sw.Restart();
                rt.AdvanceRealtime(1.0);
                sw.Stop();
                advMs.Add(sw.Elapsed.TotalMilliseconds);
            }
            int tAfterAdv = e.t;
            // clone: pure tick cost through day end + route recompute cost
            var clone = ER3Engine.FromState(e.ExportState(), rt.config, rt.map);
            clone.tick_log_enabled = false;
            clone.snapshot_days = false;
            int cloneDayTicks = (int)clone.rules.day_seconds;
            int remaining = Math.Max(1, clone.day * cloneDayTicks - clone.t);
            var tickMs = new List<double>();
            sw.Restart();
            for (int i = 0; i < remaining; i++)
            {
                var one = System.Diagnostics.Stopwatch.StartNew();
                clone.Tick();
                one.Stop();
                tickMs.Add(one.Elapsed.TotalMilliseconds);
            }
            sw.Stop();
            double flushTotal = sw.Elapsed.TotalMilliseconds;
            tickMs.Sort();
            double tickAvg = tickMs.Average(), tickP95 = tickMs[Mathf.Min(tickMs.Count - 1, (int)(tickMs.Count * 0.95))], tickMax = tickMs[tickMs.Count - 1];
            var recomputeMs = new List<double>();
            for (int i = 0; i < 5; i++)
            {
                clone.dirty_routes = true;
                sw.Restart();
                clone.EnsureComputed();
                sw.Stop();
                recomputeMs.Add(sw.Elapsed.TotalMilliseconds);
            }
            var syncMs = new List<double>();
            var roadMs = new List<double>();
            for (int i = 0; i < 5; i++)
            {
                sw.Restart(); rt.SyncAllVisuals(); sw.Stop(); syncMs.Add(sw.Elapsed.TotalMilliseconds);
                sw.Restart(); rt.RefreshRoadSprites(); sw.Stop(); roadMs.Add(sw.Elapsed.TotalMilliseconds);
            }
            var perf = new Dictionary<string, object>
            {
                ["requested_n"] = targetN, ["placed"] = placedN, ["place_seconds"] = placeSeconds,
                ["buildings"] = e.buildings.Count, ["roads"] = e.buildings.Count(b => b.is_road),
                ["window"] = Screen.width + "x" + Screen.height,
                ["target_fps"] = fpsArg > 0 ? (object)fpsArg : -1,
                ["frame_count"] = sampleFrames, ["sample_seconds"] = sampleSeconds,
                ["frame_ms_avg"] = avg * 1000.0, ["frame_ms_p50"] = P(0.5f) * 1000.0, ["frame_ms_p95"] = P(0.95f) * 1000.0,
                ["frame_ms_p99"] = P(0.99f) * 1000.0, ["frame_ms_max"] = dts[dts.Count - 1] * 1000.0,
                ["fps_avg"] = 1.0 / Math.Max(0.0001, avg), ["stutters"] = stutters,
                ["gc_gen0"] = g0b - g0a, ["gc_gen1"] = g1b - g1a, ["gc_gen2"] = g2b - g2a,
                ["managed_mem_kb_start"] = mem0 / 1024, ["managed_mem_kb_end"] = mem1 / 1024,
                ["managed_mem_delta_kb"] = (mem1 - mem0) / 1024,
                ["advance_realtime_avg_ms"] = advMs.Average(), ["advance_realtime_max_ms"] = advMs.Max(),
                ["advance_ticks"] = tAfterAdv, ["runtime_last_advance_ms"] = rt.lastAdvanceMs,
                ["tick_avg_ms"] = tickAvg, ["tick_p95_ms"] = tickP95, ["tick_max_ms"] = tickMax,
                ["flush_remaining_ticks"] = remaining, ["flush_total_ms"] = flushTotal,
                ["recompute_routes_avg_ms"] = recomputeMs.Average(), ["recompute_routes_max_ms"] = recomputeMs.Max(),
                ["sync_visuals_avg_ms"] = syncMs.Average(), ["road_refresh_avg_ms"] = roadMs.Average(),
                ["runtime_last_visual_sync_ms"] = rt.lastVisualSyncMs, ["runtime_last_road_refresh_ms"] = rt.lastRoadRefreshMs,
            };
            extra["perf"] = perf;
            Check("perf_frame_avg_under_16ms_60fps", avg * 1000.0 < 16.7 || fpsArg > 0, $"avg={avg * 1000.0:0.00}ms");
            FinishAndQuit();
        }

        // ------------------------------------------------------------------ in-game management video

        IEnumerator RunVideoImpl()
        {
            yield return WaitFor(() => SceneManager.GetActiveScene().name == "SampleScene" && rt != null && rt.engine != null && rt.panel != null && rt.panel.IsBuilt && gm != null && gm.CurrentState == GameState.Normal, 25);
            if (rt == null || rt.engine == null) { Check("video_engine", false); FinishAndQuit(); yield break; }
            targetScale = 1f; Time.timeScale = 1f;
            yield return WaitRealtime(0.5f);
            var e = rt.engine;
            // small real village near the fountain
            var roadData = FindR3Data("road", false);
            int rx = -1, ry = -1;
            for (int y = 48; y <= 62 && rx < 0; y++)
                for (int x = 24; x <= 38; x++)
                {
                    if (x + 2 > e.w || y + 2 > e.h) continue;
                    bool touch = RectAdjacent(x, y, 2, 2, e.map.fountainX, e.map.fountainY, 8, 8);
                    if (touch && rt.CanPlaceBuilding(roadData, x, y)) { rx = x; ry = y; break; }
                }
            if (rx >= 0) PlaceReal(roadData, rx, ry);
            int resUid = -1, shopUid = -1, farmUid = -1;
            var cells = BuildScanCells();
            var resData = FindR3Data("harbor_hut", false);
            var shopData = FindR3Data("stall", false);
            var farmData = FindR3Data("farm", false);
            foreach (var c in cells)
            {
                if (resUid < 0 && c.x + 4 <= e.w && c.y + 4 <= e.h && rt.CanPlaceBuilding(resData, c.x, c.y) && rx >= 0 && RectAdjacent(c.x, c.y, 4, 4, rx, ry, 2, 2))
                    if (PlaceReal(resData, c.x, c.y)) resUid = e.buildings[e.buildings.Count - 1].uid;
                if (shopUid < 0 && c.x + 2 <= e.w && c.y + 2 <= e.h && rt.CanPlaceBuilding(shopData, c.x, c.y) && rx >= 0 && RectAdjacent(c.x, c.y, 2, 2, rx, ry, 2, 2))
                    if (PlaceReal(shopData, c.x, c.y)) shopUid = e.buildings[e.buildings.Count - 1].uid;
                if (farmUid < 0 && c.x + 4 <= e.w && c.y + 4 <= e.h && rt.CanPlaceBuilding(farmData, c.x, c.y))
                    if (PlaceReal(farmData, c.x, c.y)) farmUid = e.buildings[e.buildings.Count - 1].uid;
                if (resUid >= 0 && shopUid >= 0 && farmUid >= 0) break;
            }
            Check("video_village_built", rx >= 0 && resUid >= 0 && shopUid >= 0 && farmUid >= 0, $"road=({rx},{ry}) res={resUid} shop={shopUid} farm={farmUid}");
            var menu = FindObjectOfType<BuildMenuUI>();
            string framesDir = Path.Combine(outDir, "video_frames");
            Directory.CreateDirectory(framesDir);
            float total = 26f;
            float t0 = Time.unscaledTime;
            int frame = 0;
            float nextShot = 0f;
            int phase = -1;
            while (Time.unscaledTime - t0 < total)
            {
                float local = Time.unscaledTime - t0;
                int ph = local < 4f ? 0 : local < 8f ? 1 : local < 13f ? 2 : local < 18f ? 3 : local < 23f ? 4 : 5;
                if (ph != phase)
                {
                    phase = ph;
                    if (ph == 1 && menu != null) menu.ToggleMenu();
                    if (ph == 2)
                    {
                        if (menu != null) menu.CloseMenuIfOpen();
                        if (resUid >= 0) rt.panel.ShowBuilding(resUid);
                    }
                    if (ph == 3 && shopUid >= 0) rt.panel.ShowBuilding(shopUid);
                    if (ph == 4 && farmUid >= 0) rt.panel.ShowBuilding(farmUid);
                    if (ph == 5) rt.panel.CloseDetail();
                }
                if (Time.unscaledTime >= nextShot)
                {
                    nextShot += 1f / 8f;
                    ScreenCapture.CaptureScreenshot(Path.Combine(framesDir, "f_" + frame.ToString("D4") + ".png"));
                    frame++;
                }
                yield return null;
            }
            if (menu != null) menu.CloseMenuIfOpen();
            rt.panel.CloseDetail();
            yield return WaitRealtime(0.4f);
            int files = Directory.Exists(framesDir) ? Directory.GetFiles(framesDir, "f_*.png").Length : 0;
            Check("video_frames", files >= 100, "frames=" + files + "/" + frame);
            extra["video"] = new Dictionary<string, object> { ["frames_dir"] = framesDir, ["captured"] = frame, ["files"] = files, ["seconds"] = total };
            FinishAndQuit();
        }

        // ------------------------------------------------------------------ real-flow extras (screenshots / details)

        IEnumerator ShotDetail(string tag, Func<ER3Building, bool> pick)
        {
            var e = rt.engine;
            var b = e.buildings.FirstOrDefault(pick);
            if (b == null) { Check("detail_found_" + tag, false, ""); yield break; }
            rt.panel.ShowBuilding(b.uid);
            yield return null; yield return null;
            Check("detail_open_" + tag, rt.panel.DetailUid == b.uid && (rt.panel.DetailText ?? "").Length > 10, "uid=" + b.uid + " bid=" + b.bid);
            yield return Shot("detail_" + tag);
            rt.panel.CloseDetail();
        }

        IEnumerator RunRealFlowExtrasImpl()
        {
            yield return WaitFor(() => rt != null && rt.engine != null && gm != null && gm.CurrentState == GameState.Normal, 30);
            if (rt == null || rt.engine == null) yield break;
            var e = rt.engine;
            yield return WaitFor(() => (e.t >= 30 && e.buildings.Any(b => b.state == 1 && b.bid != "fountain")) || e.t >= 70, 30);
            yield return Shot("day1_village");
            yield return ShotDetail("residence", b => b.state == 1 && b.d.cat == "residence");
            yield return WaitFor(() => rt.engine != null && rt.engine.buildings.Any(b => b.state == 1 && b.bid == "farm"), 25);
            yield return ShotDetail("farm", b => b.state == 1 && b.bid == "farm");
            yield return WaitFor(() => gm.day >= 3 && gm.CurrentState == GameState.Normal && rt.engine != null, 120);
            yield return Shot("day3_town");
            yield return ShotDetail("shop", b => b.state == 1 && b.d.cat == "commerce");
            yield return WaitFor(() => gm.day >= 6 && gm.CurrentState == GameState.Normal && rt.engine != null, 150);
            yield return Shot("day6_town");
            bool hasPublic = actions.Any(a => J.Str(a, "op") == "place" && rt.engine.config.buildings.Any(d => d.id == J.Str(a, "bid") && d.cat == "public"));
            if (hasPublic)
            {
                yield return WaitFor(() => rt.engine != null && rt.engine.buildings.Any(b => b.state == 1 && b.d.cat == "public"), 25);
                yield return ShotDetail("public", b => b.state == 1 && b.d.cat == "public");
            }
            if (scenario == "ngplus")
            {
                yield return WaitFor(() => rt.engine.buildings.Any(b => b.is_true && b.state == 1), 60);
                yield return ShotDetail("true_building", b => b.is_true && b.state == 1);
                yield return Shot("day7_ngplus_town");
                yield return WaitFor(() => rt.engine.buildings.Any(b => b.bid == "heart_of_sea" && b.state == 1), 200);
                yield return ShotDetail("heart_of_sea", b => b.bid == "heart_of_sea" && b.state == 1);
                yield return Shot("day9_heart");
            }
            else
            {
                yield return WaitFor(() => gm.day >= 9 && gm.CurrentState == GameState.Normal && rt.engine != null, 180);
                yield return Shot("day9_start");
                yield return ShotDetail("scenery", b => b.state == 1 && b.d.cat == "scenery");
            }
        }

        // ------------------------------------------------------------------ prologue -> tutorial (real R3, reflected)

        static class PrologueRefl
        {
            static readonly BindingFlags Inst = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            static readonly BindingFlags Stat = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

            static Type Find(string n)
            {
                foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
                {
                    var t = a.GetType(n, false);
                    if (t != null) return t;
                }
                return null;
            }

            static object InstProp(object o, string n)
            {
                if (o == null) return null;
                var pi = o.GetType().GetProperty(n, Inst);
                return pi != null ? pi.GetValue(o, null) : null;
            }

            static bool B(object o, string n)
            {
                var v = InstProp(o, n);
                return v is bool b && b;
            }

            static void Call(object o, string n, params object[] args)
            {
                if (o == null) return;
                var m = o.GetType().GetMethod(n, Inst);
                if (m != null) m.Invoke(o, args);
            }

            public static object Dir
            {
                get
                {
                    var t = Find("PrologueDirector");
                    var f = t != null ? t.GetField("Instance", Stat) : null;
                    return f != null ? f.GetValue(null) : null;
                }
            }

            public static object FindComponent(string typeName)
            {
                foreach (var mb in FindObjectsOfType<MonoBehaviour>(true))
                    if (mb != null && mb.GetType().Name == typeName) return mb;
                return null;
            }

            public static object ButtonRef(object ctrl, int index)
            {
                if (ctrl == null) return null;
                var m = ctrl.GetType().GetMethod("ButtonRef", Inst);
                return m != null ? m.Invoke(ctrl, new object[] { index }) : null;
            }

            public static UnityEngine.UI.Button ButtonOf(object wb)
            {
                return wb != null ? InstProp(wb, "Button") as UnityEngine.UI.Button : null;
            }

            public static object Handoff
            {
                get
                {
                    var t = Find("PrologueHandoff");
                    var f = t != null ? t.GetField("Instance", Stat) : null;
                    return f != null ? f.GetValue(null) : null;
                }
            }

            public static string Line(object d) => InstProp(d, "CurrentLineId") as string ?? "";
            public static bool Fully(object d) => B(d, "LineFullyShown");
            public static bool Exiting(object d) => B(d, "Exiting");
            public static bool IsChoice(object d) => InstProp(d, "Phase") != null && InstProp(d, "Phase").ToString() == "Choice";
            public static bool ChoiceVisible(object d) => B(d, "ChoiceVisible");
            public static bool Typing(object d) => B(d, "DebugTyping");
            public static int Cg(object d)
            {
                var v = InstProp(d, "CurrentCg");
                return v != null ? Convert.ToInt32(v) : 0;
            }
            public static void Advance(object d) => Call(d, "DebugAdvance");
            public static void Choose(object d, int i) => Call(d, "DebugChoose", i);
            public static void Click(object d, Vector2 pos) => Call(d, "DebugInjectClick", pos);
            public static void SetBlink(object d, float v)
            {
                var f = d != null ? d.GetType().GetField("DebugBlinkInterval", Inst) : null;
                if (f != null) f.SetValue(d, v);
            }
            public static Vector2 HandPoint(object d)
            {
                var m = d != null ? d.GetType().GetMethod("DebugHandScreenPoint", Inst) : null;
                var r = m != null ? m.Invoke(d, null) : null;
                return r is Vector2 v ? v : new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            }
            public static bool HStarted(object h) => B(h, "TutorialStarted");
            public static int HStep(object h)
            {
                var v = InstProp(h, "TutorialStep");
                return v != null ? Convert.ToInt32(v) : -1;
            }
            public static string HObjective(object h) => InstProp(h, "ObjectiveText") as string ?? "";
            public static string HDebug(object h)
            {
                if (h == null) return "null";
                var m = h.GetType().GetMethod("DebugState", Inst);
                return m != null ? m.Invoke(h, null) as string ?? "" : "";
            }
            public static bool HDialogueVisible(object h) => B(h, "DialogueVisible");
            public static bool HDialogueNext(object h) => B(h, "DialogueNextVisible");
            public static bool HDialogueTyping(object h) => B(h, "DialogueTyping");
            public static void HAdvanceLine(object h) => Call(h, "DebugAdvanceLine");
        }

        IEnumerator AdvanceOutOfLine(object dir)
        {
            float t0 = Time.unscaledTime;
            bool sent = false;
            while (dir != null && !PrologueRefl.Exiting(dir) && !PrologueRefl.Fully(dir) && !PrologueRefl.IsChoice(dir) && Time.unscaledTime - t0 < 12f)
            {
                if (!sent && PrologueRefl.Typing(dir)) { PrologueRefl.Advance(dir); sent = true; }
                yield return null;
            }
            yield return null;
            if (dir == null) yield break;
            string id = PrologueRefl.Line(dir);
            PrologueRefl.Advance(dir);
            t0 = Time.unscaledTime;
            while (dir != null && PrologueRefl.Line(dir) == id && !PrologueRefl.Exiting(dir) && !PrologueRefl.IsChoice(dir) && Time.unscaledTime - t0 < 12f)
                yield return null;
        }

        IEnumerator CompleteLineWait(object dir, float timeout = 12f)
        {
            float t0 = Time.unscaledTime;
            bool sent = false;
            while (dir != null && !PrologueRefl.Exiting(dir) && !PrologueRefl.Fully(dir) && !PrologueRefl.IsChoice(dir) && Time.unscaledTime - t0 < timeout)
            {
                if (!sent && PrologueRefl.Typing(dir)) { PrologueRefl.Advance(dir); sent = true; }
                yield return null;
            }
            yield return null;
        }

        IEnumerator RunPrologueImpl()
        {
            yield return DrivePrologueAndTutorial();
            FinishAndQuit();
        }

        IEnumerator DrivePrologueAndTutorial()
        {
            // 1) MainMenu_Waterline: click the real New Game button
            yield return WaitFor(() => PrologueRefl.FindComponent("WaterlineMenuController") != null, 25);
            yield return WaitRealtime(1.2f);
            var ctrl = PrologueRefl.FindComponent("WaterlineMenuController");
            Check("menu_controller", ctrl != null, "");
            if (ctrl == null) yield break;
            var wb = PrologueRefl.ButtonRef(ctrl, 1);
            var btn = PrologueRefl.ButtonOf(wb);
            Check("menu_new_button", wb != null && btn != null, "");
            if (btn == null) yield break;
            if (scenario != null && scenario.StartsWith("r4_"))
                r4HadCompletionAtMenu = SaveManager.HasCompletionFlag();
            btn.onClick.Invoke();
            if (scenario != null && scenario.StartsWith("r4_"))
            {
                yield return WaitRealtime(0.25f);
                object ctrl2 = PrologueRefl.FindComponent("WaterlineMenuController");
                if (ctrl2 != null && SceneManager.GetActiveScene().name == "MainMenu_Waterline")
                {
                    var pOpen = ctrl2.GetType().GetProperty("PanelOpen", BindingFlags.Instance | BindingFlags.Public);
                    if (pOpen != null && (bool)pOpen.GetValue(ctrl2, null))
                    {
                        var m = ctrl2.GetType().GetMethod("ConfirmNewGame", BindingFlags.Instance | BindingFlags.Public);
                        if (m != null) { m.Invoke(ctrl2, null); r4NewGameConfirmClicked = true; }
                    }
                }
            }
            yield return WaitFor(() => SceneManager.GetActiveScene().name == "Prologue" && PrologueRefl.Dir != null, 30);
            Check("menu_to_prologue", SceneManager.GetActiveScene().name == "Prologue" && PrologueRefl.Dir != null, "scene=" + SceneManager.GetActiveScene().name);
            object dir = PrologueRefl.Dir;
            if (dir == null) yield break;
            PrologueRefl.SetBlink(dir, 1.0f);
            yield return WaitFor(() => PrologueRefl.Line(dir) == "call", 12);
            yield return AdvanceOutOfLine(dir);
            yield return WaitFor(() => PrologueRefl.Line(dir) == "call2", 6);
            yield return AdvanceOutOfLine(dir);
            yield return WaitFor(() => PrologueRefl.Line(dir) == "awake" && PrologueRefl.Fully(dir), 12);
            yield return AdvanceOutOfLine(dir);
            yield return WaitFor(() => PrologueRefl.Line(dir) == "beach", 6);
            yield return AdvanceOutOfLine(dir);
            yield return WaitFor(() => PrologueRefl.IsChoice(dir) && PrologueRefl.ChoiceVisible(dir), 6);
            PrologueRefl.Choose(dir, 0);
            yield return WaitFor(() => PrologueRefl.Line(dir) == "answerA", 6);
            yield return AdvanceOutOfLine(dir);
            yield return WaitFor(() => PrologueRefl.Line(dir) == "intro", 6);
            yield return AdvanceOutOfLine(dir);
            yield return WaitFor(() => PrologueRefl.Cg(dir) == 2 && PrologueRefl.Line(dir) == "hand", 12);
            yield return CompleteLineWait(dir);
            PrologueRefl.Click(dir, PrologueRefl.HandPoint(dir));
            yield return WaitFor(() => PrologueRefl.Cg(dir) == 3 && PrologueRefl.Line(dir) == "view", 12);
            yield return AdvanceOutOfLine(dir);
            yield return WaitFor(() => PrologueRefl.Line(dir) == "dream", 6);
            yield return AdvanceOutOfLine(dir);
            yield return WaitFor(() => PrologueRefl.Line(dir) == "invite", 6);
            yield return CompleteLineWait(dir);
            PrologueRefl.Advance(dir);
            yield return WaitFor(() => SceneManager.GetActiveScene().name == "SampleScene" && PrologueRefl.Handoff != null, 18);
            Check("prologue_to_game", SceneManager.GetActiveScene().name == "SampleScene" && PrologueRefl.Handoff != null, "scene=" + SceneManager.GetActiveScene().name);
            object handoff = PrologueRefl.Handoff;
            gm = GameManager.Instance; rt = EconomyR3Runtime.Instance; bm = BuildManager.Instance;
            yield return WaitFor(() => rt != null && rt.engine != null && gm != null, 8);
            Check("r3_engine_started", rt != null && rt.engine != null && rt.engine.buildings.Count == 1 && rt.engine.buildings[0].bid == "fountain"
                && Math.Abs(rt.engine.funds - 800) < 1e-6 && Math.Abs(rt.engine.stock - 120) < 1e-6,
                rt != null && rt.engine != null ? $"day={gm.day} funds={rt.engine.funds} stock={rt.engine.stock} b={rt.engine.buildings.Count}" : "no-engine");
            if (handoff != null)
            {
                yield return WaitFor(() => PrologueRefl.HDialogueVisible(handoff), 12);
                yield return WaitFor(() => PrologueRefl.HDialogueNext(handoff) || PrologueRefl.HStarted(handoff), 10);
                if (!PrologueRefl.HStarted(handoff) && PrologueRefl.HDialogueTyping(handoff)) PrologueRefl.HAdvanceLine(handoff);
                yield return WaitFor(() => PrologueRefl.HStarted(handoff) || PrologueRefl.HDialogueNext(handoff), 8);
                if (!PrologueRefl.HStarted(handoff) && PrologueRefl.HDialogueNext(handoff)) PrologueRefl.HAdvanceLine(handoff);
            }
            yield return WaitFor(() => handoff != null && PrologueRefl.HStarted(handoff), 10);
            Check("tutorial_started", handoff != null && PrologueRefl.HStarted(handoff), PrologueRefl.HDebug(handoff));
            yield return WaitRealtime(0.6f);
            var menu = FindObjectOfType<BuildMenuUI>();
            Check("tutorial_r3_menu", menu != null && rt.engine != null && rt.config.buildings.Count == 32, "");
            if (handoff == null) yield break;
            if (menu != null) menu.ToggleMenu();
            yield return WaitFor(() => PrologueRefl.HStep(handoff) == 1, 4);
            Check("tutorial_step1_menu", PrologueRefl.HStep(handoff) == 1, "step=" + PrologueRefl.HStep(handoff) + " obj=" + PrologueRefl.HObjective(handoff));
            var roadData = FindR3Data("road", false);
            if (menu != null) menu.CloseMenuIfOpen();
            gm.RequestEnterBuildMode(roadData);
            yield return WaitFor(() => PrologueRefl.HStep(handoff) == 2, 4);
            Check("tutorial_step2_road", PrologueRefl.HStep(handoff) == 2 && gm.CurrentState == GameState.Building, "step=" + PrologueRefl.HStep(handoff));
            int rx = -1, ry = -1;
            {
                var e = rt.engine;
                for (int y = 44; y <= 68 && rx < 0; y++)
                    for (int x = 20; x <= 42; x++)
                    {
                        if (x + 2 > e.w || y + 2 > e.h) continue;
                        if (!RectAdjacent(x, y, 2, 2, e.map.fountainX, e.map.fountainY, 8, 8)) continue;
                        if (rt.CanPlaceBuilding(roadData, x, y)) { rx = x; ry = y; break; }
                    }
            }
            Check("tutorial_road_cell", rx >= 0, $"({rx},{ry})");
            if (rx >= 0)
            {
                var grid = bm.GetGrid();
                Vector3 cw = grid.GetWorldPosition(rx, ry);
                bm.HandleTapOnGrid(cw);
                bm.HandleTapOnGrid(cw);
                yield return null; yield return null;
            }
            yield return WaitFor(() => PrologueRefl.HStep(handoff) == 3, 5);
            var roadB = rt.engine.buildings.FirstOrDefault(b => b.is_road);
            Check("tutorial_road_in_r3", PrologueRefl.HStep(handoff) == 3 && roadB != null && roadB.state == 1, "step=" + PrologueRefl.HStep(handoff) + " roads=" + rt.engine.buildings.Count(b => b.is_road));
            if (menu != null) menu.ToggleMenu();
            yield return WaitFor(() => PrologueRefl.HStep(handoff) == 4, 5);
            Check("tutorial_step4", PrologueRefl.HStep(handoff) == 4 && gm.CurrentState == GameState.Normal, "step=" + PrologueRefl.HStep(handoff) + " state=" + gm.CurrentState);
            var resData = FindR3Data("harbor_hut", false);
            var shopData = FindR3Data("stall", false);
            int rUid = -1, sUid = -1;
            if (roadB != null)
            {
                var cells = BuildScanCells();
                foreach (var c in cells)
                {
                    if (rUid < 0 && c.x + resData.width <= rt.engine.w && c.y + resData.height <= rt.engine.h
                        && RectAdjacent(c.x, c.y, resData.width, resData.height, roadB.x, roadB.y, roadB.w, roadB.h)
                        && rt.CanPlaceBuilding(resData, c.x, c.y))
                    {
                        if (PlaceReal(resData, c.x, c.y)) rUid = rt.engine.buildings[rt.engine.buildings.Count - 1].uid;
                    }
                    if (sUid < 0 && c.x + shopData.width <= rt.engine.w && c.y + shopData.height <= rt.engine.h
                        && RectAdjacent(c.x, c.y, shopData.width, shopData.height, roadB.x, roadB.y, roadB.w, roadB.h)
                        && rt.CanPlaceBuilding(shopData, c.x, c.y))
                    {
                        if (PlaceReal(shopData, c.x, c.y)) sUid = rt.engine.buildings[rt.engine.buildings.Count - 1].uid;
                    }
                    if (rUid >= 0 && sUid >= 0) break;
                }
            }
            Check("tutorial_res_shop_placed", rUid >= 0 && sUid >= 0, $"res={rUid} shop={sUid}");
            yield return WaitFor(() => !PrologueBridge.TutorialActive || (rt.engine != null && rt.engine.buildings.Any(b => b.bid == "harbor_hut" && b.state == 1)
                && J.Num(rt.engine.day_stats, "gross_res") + J.Num(rt.engine.day_stats, "gross_shop") > 0), 30);
            yield return WaitRealtime(0.4f);
            bool tutorialDone = !PrologueBridge.TutorialActive;
            double gross = rt.engine != null ? J.Num(rt.engine.day_stats, "gross_res") + J.Num(rt.engine.day_stats, "gross_shop") : 0;
            Check("tutorial_finished_r3", tutorialDone || gross > 0, $"tutorialActive={PrologueBridge.TutorialActive} step={PrologueRefl.HStep(handoff)} gross={gross:0.###}");
            Check("tutorial_economy_running", gross > 0, "gross=" + gross);
            yield return Shot("prologue_tutorial_r3");
            extra["prologue"] = new Dictionary<string, object>
            {
                ["tutorial_active"] = PrologueBridge.TutorialActive, ["tutorial_step"] = PrologueRefl.HStep(handoff),
                ["gross"] = gross, ["buildings"] = rt.engine != null ? rt.engine.buildings.Count : -1,
                ["road"] = roadB != null ? new Dictionary<string, object> { ["x"] = roadB.x, ["y"] = roadB.y } : null,
                ["res_uid"] = rUid, ["shop_uid"] = sUid,
            };
        }
    }
}
