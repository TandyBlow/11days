using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace EconomyR3
{
    public partial class EconomyR3Verifier
    {
        private class R4QueueItem
        {
            public string bid;
            public bool isTrue;
            public bool road;
            public int x, y;
            public int minDay;
            public int actT;
            public bool autoSlot;
            public bool done;
            public bool failed;
            public bool isHeart => bid == "heart_of_sea";
        }

        // Fixed nine-day placement plans exported from R3 r2_rec lab fixtures.
        const string R4P1Plan = "0,garden_cabin,24,44,0;0,road,24,50,0;0,road,22,50,0;0,road,30,50,0;0,road,32,50,0;0,road,34,50,0;0,road,36,50,0;0,road,38,50,0;0,road,38,48,0;0,road,38,46,0;0,road,38,44,0;0,road,38,42,0;0,road,38,40,0;0,road,38,38,0;0,road,38,36,0;0,road,38,34,0;0,road,38,32,0;0,road,38,30,0;0,road,38,28,0;0,road,38,26,0;0,road,38,24,0;0,road,38,52,0;0,road,38,54,0;0,road,38,56,0;0,road,38,58,0;0,road,38,60,0;0,road,38,62,0;0,farm,40,46,0;0,farm,18,52,0;0,stall,40,25,0;120,flowerbed,44,46,0;120,bench,30,47,0;120,lamp,30,46,0;120,bakery,32,60,0;120,grocery,40,36,0;360,fish_shop,34,24,0;600,T,0,0,0;600,T,0,0,0;600,T,0,0,0;600,T,0,0,0;600,T,0,0,0;600,T,0,0,0;600,T,0,0,0;600,T,0,0,0;600,T,0,0,0;600,T,0,0,0;600,T,0,0,0;600,T,0,0,0;600,T,0,0,0;600,T,0,0,0;600,T,0,0,0;600,T,0,0,0;600,T,0,0,0;600,T,0,0,0;600,T,0,0,0;600,T,0,0,0;1060,flower_shop,40,27,0";
        const string R4P2Plan = "0,road,24,50,0;0,harbor_hut,40,21,0;0,road,30,50,0;0,road,32,50,0;0,road,34,50,0;0,road,36,50,0;0,road,38,50,0;0,road,38,48,0;0,road,38,46,0;0,road,38,44,0;0,road,38,42,0;0,road,38,40,0;0,road,38,38,0;0,road,38,36,0;0,road,38,34,0;0,road,38,32,0;0,road,38,30,0;0,road,38,28,0;0,road,38,26,0;0,road,38,24,0;0,stall,40,25,0;1,harbor_hut,50,25,0;1,road,40,50,0;1,road,42,50,0;1,road,44,50,0;1,road,46,50,0;1,road,48,50,0;1,road,50,50,0;1,road,52,50,0;1,road,54,50,0;1,road,54,48,0;1,road,54,46,0;1,road,54,44,0;1,road,54,42,0;1,road,54,40,0;1,road,54,38,0;1,road,54,36,0;1,road,54,34,0;1,road,54,32,0;1,road,54,30,0;1,road,54,28,0;2,farm,40,58,0;27,stall,52,29,0;164,garden_cabin,24,44,1;198,stall,30,48,0;223,farm,32,46,0;250,farm,40,62,0;254,harbor_hut,56,29,0;275,stall,56,27,0;300,harbor_hut,34,20,0;300,road,38,22,0;318,stall,36,24,0;359,garden_cabin,40,52,0;393,harbor_hut,61,30,0;393,road,56,34,0;393,road,58,34,0;393,road,60,34,0;407,stall,59,36,0;454,stone_house,40,44,0;470,harbor_hut,65,30,0;470,road,62,34,0;470,road,64,34,0;480,stall,63,36,0;526,orchard,32,40,0;569,stone_house,44,44,0;588,harbor_hut,31,14,1;588,road,38,20,0;588,road,38,18,0;588,road,36,18,0;588,road,34,18,0;597,stall,35,16,0;611,harbor_hut,44,20,0;611,road,40,18,0;611,road,42,18,0;611,road,44,18,0;621,stall,40,16,0;641,garden_cabin,40,38,1;649,stall,20,48,0;649,road,22,50,0;649,road,20,50,0;662,harbor_hut,24,14,0;662,road,22,48,0;662,road,22,46,0;662,road,22,44,0;662,road,22,42,0;662,road,22,40,0;662,road,22,38,0;662,road,22,36,0;662,road,22,34,0;662,road,22,32,0;662,road,22,30,0;662,road,22,28,0;662,road,22,26,0;662,road,22,24,0;662,road,22,22,0;662,road,22,20,0;662,road,22,18,0;662,road,24,18,0;669,stall,28,16,0;669,road,26,18,0;669,road,28,18,0;677,harbor_hut,18,14,0;677,road,20,18,0;683,stall,20,20,0;708,stone_house,18,52,1;714,farm,24,60,0;1069,heart_of_sea,42,25,0";

        internal bool r4HadCompletionAtMenu;
        internal bool r4NewGameConfirmClicked;
        private readonly List<R4QueueItem> r4Queue = new List<R4QueueItem>();
        private readonly List<string> r4DayLog = new List<string>();
        private readonly List<string> r4TransitionLog = new List<string>();
        private readonly List<int> r4FlashbackDaysSeen = new List<int>();
        private readonly Dictionary<string, object> r4Battle = new Dictionary<string, object>();
        private readonly List<string> r4BuildLog = new List<string>();
        private readonly List<string> r4BattleDiag = new List<string>();
        private float r4LastDiagAt = -99f;
        private bool r4HeartPlaced;
        private bool r4HeartFailed;
        private bool r4FlashbackShowing;
        private string r4LastLoggedState = "";
        private int r4LastLoggedDay = -1;
        private float r4NextAutoAt;
        private string r4EndingTitle = "";
        private string r4EndingBody = "";
        private string r4EndingStats = "";
        private string r4EndingStats2 = "";
        private bool r4EndingSeen;
        private bool r4BattleShot;
        private bool r4BattleInit;
        private int r4BattleStartTotal;
        private int r4BattleStartActive;
        private int r4MaxSpawned;
        private int r4MaxMonsters;
        private int r4MinBuildings = int.MaxValue;
        private readonly List<float> r4FlowEconomyDts = new List<float>();
        private readonly List<float> r4FlowTransitionDts = new List<float>();
        private readonly List<float> r4FlowBattleDts = new List<float>();
        private readonly List<float> r4FlowEndingDts = new List<float>();
        private int r4FlowGc0, r4FlowGc1, r4FlowGc2;
        private long r4FlowMem0;
        private long r4FlowWs0;

        private static Dictionary<string, object> R4DtSummary(List<float> raw)
        {
            var d = new Dictionary<string, object>();
            if (raw == null || raw.Count == 0)
            {
                d["frames"] = 0; return d;
            }
            var dts = new List<float>(raw);
            dts.Sort();
            double sum = 0; foreach (float x in dts) sum += x;
            float avg = (float)(sum / dts.Count);
            float P(float q) => dts[Mathf.Min(dts.Count - 1, (int)(dts.Count * q))];
            int stutters = 0;
            foreach (float x in raw) if (x > avg * 2f && x > 0.05f) stutters++;
            d["frames"] = raw.Count;
            d["avg_ms"] = avg * 1000.0;
            d["p50_ms"] = P(0.5f) * 1000.0;
            d["p95_ms"] = P(0.95f) * 1000.0;
            d["p99_ms"] = P(0.99f) * 1000.0;
            d["max_ms"] = dts[dts.Count - 1] * 1000.0;
            d["fps_avg"] = 1.0 / Math.Max(0.0001, avg);
            d["stutters"] = stutters;
            return d;
        }

        IEnumerator R4SampleFrames(List<float> dts, float seconds)
        {
            float t0 = Time.unscaledTime;
            while (Time.unscaledTime - t0 < seconds)
            {
                yield return null;
                dts.Add(Time.unscaledDeltaTime);
            }
        }

        IEnumerator RunR4PerfFlow()
        {
            int requestedN = perfN > 0 ? perfN : 80;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = fpsArg > 0 ? fpsArg : -1;
            targetScale = 1f; Time.timeScale = 1f;
            yield return null;
            if (SceneManager.GetActiveScene().name != "SampleScene") SceneManager.LoadScene("SampleScene");
            yield return WaitFor(() => SceneManager.GetActiveScene().name == "SampleScene"
                && EconomyR3Runtime.Instance != null && EconomyR3Runtime.Instance.engine != null
                && GameManager.Instance != null && GameManager.Instance.CurrentState == GameState.Normal, 25);
            gm = GameManager.Instance; bm = BuildManager.Instance; rt = EconomyR3Runtime.Instance; um = UnlockManager.Instance;
            if (gm == null || rt == null || rt.engine == null) { Check("r4_perf_engine", false); FinishAndQuit(); yield break; }
            var e = rt.engine;
            Check("r4_perf_formal", EconomyR3Mode.Enabled && WatercolorBuildingMap.Formal && e.map.terrainHash == "0ea767c63fd0",
                "map=" + e.map.terrainHash);
            e.funds = 1e9; e.free_mode = true;
            e.day_stats["start_funds"] = e.funds; e.day_stats["start_stock"] = e.stock;
            e.min_entry = e.MinEntryCost();
            yield return WaitRealtime(0.35f);
            long memStart = GC.GetTotalMemory(false);
            long wsStart = Environment.WorkingSet;
            int g0 = GC.CollectionCount(0), g1 = GC.CollectionCount(1), g2 = GC.CollectionCount(2);
            string[] cycle = { "harbor_hut", "stall", "farm", "garden_cabin", "bench", "lamp", "big_tree", "road", "stone_house", "flowerbed", "well", "bakery" };
            var cells = BuildScanCells();
            var placeMs = new List<double>();
            var placeDts = new List<float>();
            var sw = new System.Diagnostics.Stopwatch();
            int placedN = 0, attempts = 0;
            float placeStart = Time.unscaledTime;
            while (placedN < requestedN)
            {
                string bid = cycle[placedN % cycle.Length];
                var data = FindR3Data(bid, false);
                bool ok = false;
                sw.Restart();
                while (attempts < cells.Count && !ok)
                {
                    var c = cells[attempts++];
                    if (c.x + data.width > e.w || c.y + data.height > e.h) continue;
                    if (!rt.CanPlaceBuilding(data, c.x, c.y)) continue;
                    ok = PlaceReal(data, c.x, c.y);
                }
                sw.Stop();
                if (!ok) break;
                placeMs.Add(sw.Elapsed.TotalMilliseconds);
                placedN++;
                yield return null;
                placeDts.Add(Time.unscaledDeltaTime);
            }
            float placeSeconds = Time.unscaledTime - placeStart;
            Check("r4_perf_placed", placedN == requestedN, $"placed={placedN}/{requestedN} in {placeSeconds:0.0}s");
            for (int i = 0; i < 7; i++) rt.AdvanceRealtime(1.0);
            e.EnsureComputed(); rt.SyncHud();
            yield return null; yield return null;

            var econDts = new List<float>();
            long memEcon0 = GC.GetTotalMemory(false);
            int eg0 = GC.CollectionCount(0), eg1 = GC.CollectionCount(1), eg2 = GC.CollectionCount(2);
            yield return R4SampleFrames(econDts, 3.0f);
            long memEcon1 = GC.GetTotalMemory(false);
            int eg0b = GC.CollectionCount(0), eg1b = GC.CollectionCount(1), eg2b = GC.CollectionCount(2);

            var camDts = new List<float>();
            var cam = Camera.main;
            Vector3 camPos = cam != null ? cam.transform.position : Vector3.zero;
            float camSize = cam != null ? cam.orthographicSize : 5f;
            float camT0 = Time.unscaledTime;
            while (cam != null && Time.unscaledTime - camT0 < 2.5f)
            {
                float t = Time.unscaledTime - camT0;
                cam.transform.position = camPos + new Vector3(Mathf.Sin(t * 1.3f) * 1.6f, Mathf.Cos(t * 1.1f) * 0.9f, 0f);
                cam.orthographicSize = Mathf.Lerp(2.5f, 7.0f, (Mathf.Sin(t * 0.9f) + 1f) * 0.5f);
                yield return null;
                camDts.Add(Time.unscaledDeltaTime);
            }
            if (cam != null) { cam.transform.position = camPos; cam.orthographicSize = camSize; }

            double saveMs = -1, loadFileMs = -1, restoreMs = -1; long saveBytes = -1; bool restoreOk = false;
            try
            {
                sw.Restart(); gm.SaveGameState(); sw.Stop(); saveMs = sw.Elapsed.TotalMilliseconds;
                string savePath = SaveManager.GetSaveFilePath();
                if (File.Exists(savePath)) saveBytes = new FileInfo(savePath).Length;
                sw.Restart(); var data = SaveManager.LoadGame(); sw.Stop(); loadFileMs = sw.Elapsed.TotalMilliseconds;
                string r3 = data != null ? data.economyR3State : null;
                if (!string.IsNullOrEmpty(r3))
                {
                    var root = J.Obj(ER3Json.Parse(r3));
                    var engJ = J.Obj(root, "engine");
                    sw.Restart();
                    var restored = ER3Engine.FromState(engJ, rt.config, rt.map);
                    sw.Stop(); restoreMs = sw.Elapsed.TotalMilliseconds;
                    restoreOk = restored.day == e.day && restored.buildings.Count == e.buildings.Count;
                }
            }
            catch (Exception ex) { Check("r4_perf_save_load_exception", false, ex.Message); }
            Check("r4_perf_save_load", saveBytes > 1000 && restoreOk, $"bytes={saveBytes} save={saveMs:0.##}ms loadFile={loadFileMs:0.##}ms restore={restoreMs:0.##}ms");

            var transDts = new List<float>();
            float transT0 = Time.unscaledTime;
            gm.SkipCurrentDay();
            while (Time.unscaledTime - transT0 < 20f)
            {
                yield return null;
                transDts.Add(Time.unscaledDeltaTime);
                if (gm.day >= 2 && gm.CurrentState == GameState.Normal) break;
            }
            double transMs = (Time.unscaledTime - transT0) * 1000.0;
            Check("r4_perf_transition", gm.day == 2 && gm.CurrentState == GameState.Normal, $"day={gm.day} state={gm.CurrentState} real={transMs:0}ms");

            long memEnd = GC.GetTotalMemory(false);
            long wsEnd = Environment.WorkingSet;
            double placeAvg = placeMs.Count > 0 ? placeMs.Average() : 0;
            var placeSorted = new List<double>(placeMs); placeSorted.Sort();
            double placeP95 = placeSorted.Count > 0 ? placeSorted[Mathf.Min(placeSorted.Count - 1, (int)(placeSorted.Count * 0.95))] : 0;
            extra["r4_perf"] = new Dictionary<string, object>
            {
                ["requested_n"] = requestedN, ["placed"] = placedN, ["buildings"] = e.buildings.Count,
                ["roads"] = e.buildings.Count(b => b.is_road),
                ["window"] = Screen.width + "x" + Screen.height,
                ["target_fps"] = fpsArg > 0 ? (object)fpsArg : -1,
                ["vSync"] = QualitySettings.vSyncCount,
                ["place_seconds"] = placeSeconds,
                ["place_avg_ms"] = placeAvg, ["place_p95_ms"] = placeP95,
                ["place_dts"] = R4DtSummary(placeDts),
                ["economy"] = R4DtSummary(econDts),
                ["economy_gc"] = new Dictionary<string, object>
                {
                    ["gen0"] = eg0b - eg0, ["gen1"] = eg1b - eg1, ["gen2"] = eg2b - eg2,
                    ["mem_start_kb"] = memEcon0 / 1024, ["mem_end_kb"] = memEcon1 / 1024,
                },
                ["camera"] = R4DtSummary(camDts),
                ["save_load"] = new Dictionary<string, object>
                {
                    ["save_ms"] = saveMs, ["save_bytes"] = saveBytes, ["load_file_ms"] = loadFileMs,
                    ["restore_engine_ms"] = restoreMs, ["restore_ok"] = restoreOk,
                },
                ["transition"] = R4DtSummary(transDts),
                ["transition_real_ms"] = transMs,
                ["flow_gc_gen0"] = GC.CollectionCount(0) - g0, ["flow_gc_gen1"] = GC.CollectionCount(1) - g1,
                ["flow_gc_gen2"] = GC.CollectionCount(2) - g2,
                ["mem_start_kb"] = memStart / 1024, ["mem_end_kb"] = memEnd / 1024,
                ["working_set_start_mb"] = wsStart / 1048576.0, ["working_set_end_mb"] = wsEnd / 1048576.0,
            };
            FinishAndQuit();
        }

        IEnumerator RunR4Flow()
        {
            if (scenario == "r4_save") { yield return RunR4SaveFlow(); yield break; }
            if (scenario == "r4_perf") { yield return RunR4PerfFlow(); yield break; }
            string mode = scenario == "r4_full_p1" || scenario == "r4_battle_ts1" ? "p1"
                : scenario == "r4_fail" ? "fail"
                : scenario == "r4_full_ngplus" ? "ngplus" : "smoke";
            extra["r4_mode"] = mode;
            yield return DrivePrologueAndTutorial();
            gm = GameManager.Instance;
            bm = BuildManager.Instance;
            rt = EconomyR3Runtime.Instance;
            um = UnlockManager.Instance;
            if (gm == null || bm == null || rt == null || rt.engine == null || failCount > 0)
            {
                Check("r4_engine_after_tutorial", gm != null && rt != null && rt.engine != null && failCount == 0, "fail=" + failCount);
                FinishAndQuit();
                yield break;
            }
            Check("r4_entered_via_menu_prologue_tutorial",
                gm.day == 1 && rt.engine.buildings.Any(b => b.bid == "fountain" && b.state == 1),
                $"day={gm.day} buildings={rt.engine.buildings.Count}");
            Check("r4_formal_economy_and_map", EconomyR3Mode.Enabled && WatercolorBuildingMap.Formal, "");
            Check("r4_ng_state", mode == "ngplus" ? rt.engine.ng : !rt.engine.ng, "ng=" + rt.engine.ng + " mode=" + mode);
            if (mode == "ngplus")
                Check("r4_ngplus_from_completion_unlock", r4HadCompletionAtMenu && rt.engine.ng,
                    "hadFlag=" + r4HadCompletionAtMenu + " confirmClick=" + r4NewGameConfirmClicked);
            R4CheckFormalVisuals();
            extra["flashbacks_dump"] = R4DumpFlashbacks();
            if (mode == "smoke")
            {
                yield return Shot("r4_smoke_tutorial_town");
                Check("r4_smoke_complete", failCount == 0, "fail=" + failCount);
                FinishAndQuit();
                yield break;
            }

            targetScale = hasScale ? scaleArg : 1f;
            Time.timeScale = targetScale;
            R4SetupQueue(mode);
            float deadline = Time.unscaledTime + 2400f;
            int lastDay = gm.day;
            r4LastLoggedDay = gm.day;
            r4LastLoggedState = gm.CurrentState.ToString();
            r4DayLog.Add($"day={lastDay} real={Time.unscaledTime - startRealtime:0.0} buildings={rt.engine.buildings.Count} pop={rt.engine.TotalPop()} funds={rt.engine.funds:0.0}");
            float dayChangedAt = Time.unscaledTime;
            var shotDays = new HashSet<int> { 1, 3, 5, 7, 9 };
            var shotDone = new HashSet<int>();
            r4NextAutoAt = 0f;
            r4FlowMem0 = GC.GetTotalMemory(false);
            r4FlowWs0 = Environment.WorkingSet;
            r4FlowGc0 = GC.CollectionCount(0); r4FlowGc1 = GC.CollectionCount(1); r4FlowGc2 = GC.CollectionCount(2);
            while (Time.unscaledTime < deadline)
            {
                yield return null;
                if (gm == null || rt == null || rt.engine == null) break;
                if (gm.CurrentState == GameState.Normal) r4FlowEconomyDts.Add(Time.unscaledDeltaTime);
                else if (gm.CurrentState != GameState.Finale) r4FlowTransitionDts.Add(Time.unscaledDeltaTime);
                if (gm.CurrentState.ToString() != r4LastLoggedState)
                {
                    r4LastLoggedState = gm.CurrentState.ToString();
                    r4TransitionLog.Add($"state={r4LastLoggedState} day={gm.day} engineDay={rt.engine.day} t={rt.engine.t} real={Time.unscaledTime - startRealtime:0.0}");
                }
                bool fb = R4FlashbackShowing();
                if (fb != r4FlashbackShowing)
                {
                    r4FlashbackShowing = fb;
                    if (fb) r4FlashbackDaysSeen.Add(gm.day);
                    r4TransitionLog.Add($"flashback={(fb ? "show" : "hide")} day={gm.day} nextDay={gm.day + 1} real={Time.unscaledTime - startRealtime:0.0}");
                }
                if (gm.day != lastDay)
                {
                    lastDay = gm.day;
                    dayChangedAt = Time.unscaledTime;
                    r4DayLog.Add($"day={lastDay} real={Time.unscaledTime - startRealtime:0.0} engineDay={rt.engine.day} t={rt.engine.t} buildings={rt.engine.buildings.Count} pop={rt.engine.TotalPop()} funds={rt.engine.funds:0.0}");
                }
                if (gm.day >= 10 || gm.CurrentState == GameState.Finale)
                {
                    if (scenario == "r4_battle_ts1") { targetScale = 1f; Time.timeScale = 1f; }
                    break;
                }
                if (gm.CurrentState == GameState.Normal && Time.timeScale > 0f && rt.engine != null)
                {
                    if (shotDays.Contains(gm.day) && !shotDone.Contains(gm.day) && Time.unscaledTime - dayChangedAt > 2.0f)
                    {
                        shotDone.Add(gm.day);
                        yield return Shot("day" + gm.day + "_town");
                    }
                    if (Time.unscaledTime >= r4NextAutoAt)
                    {
                        r4NextAutoAt = Time.unscaledTime + 0.12f;
                        R4AutoStep(mode);
                    }
                }
            }
            Check("r4_reached_day10_finale", gm.day >= 10 && gm.CurrentState == GameState.Finale,
                $"day={gm.day} state={gm.CurrentState} engineDay={rt.engine.day} t={rt.engine.t} buildings={rt.engine.buildings.Count} pop={rt.engine.TotalPop()} funds={rt.engine.funds:0.0}");
            if (gm.day >= 10 && rt.engine != null)
            {
                r4DayLog.Add($"day={gm.day} real={Time.unscaledTime - startRealtime:0.0} engineDay={rt.engine.day} t={rt.engine.t} finaleState={gm.CurrentState}");
            }
            yield return R4WaitBattleAndEnding(mode);

            extra["r4_days"] = r4DayLog;
            extra["r4_transitions"] = r4TransitionLog;
            extra["r4_flashback_days"] = r4FlashbackDaysSeen;
            if (mode != "smoke")
            {
                var fbDump = R4DumpFlashbacks() as List<int>;
                bool fbOk = fbDump == null || fbDump.All(d => r4FlashbackDaysSeen.Contains(d));
                Check("r4_day_transitions_and_flashbacks", r4DayLog.Count >= 10 && fbOk,
                    $"days={r4DayLog.Count} seen=[{string.Join(",", r4FlashbackDaysSeen)}] configured=[{string.Join(",", fbDump ?? new List<int>())}]");
            }
            extra["r4_builds_done"] = r4Queue.Where(i => i.done).Select(i => (i.road ? "road@" + i.x + "," + i.y : i.bid + (i.isTrue ? "_True" : ""))).ToList();
            extra["r4_builds_skipped"] = r4Queue.Where(i => i.failed).Select(i => (i.road ? "road@" + i.x + "," + i.y : i.bid + (i.isTrue ? "_True" : ""))).ToList();
            extra["r4_build_log_tail"] = r4BuildLog.Count > 40 ? r4BuildLog.GetRange(r4BuildLog.Count - 40, 40) : r4BuildLog;
            extra["r4_battle"] = r4Battle;
            extra["r4_battle_diag"] = r4BattleDiag;
            extra["r4_ending"] = new Dictionary<string, object>
            {
                ["title"] = r4EndingTitle, ["body"] = r4EndingBody,
                ["stats"] = r4EndingStats, ["stats2"] = r4EndingStats2,
            };
            if (!extra.ContainsKey("r4_post_ending"))
            {
                extra["r4_post_ending"] = new Dictionary<string, object>
                {
                    ["completion_flag"] = SaveManager.HasCompletionFlag(),
                    ["save_exists"] = SaveManager.HasSaveData(),
                    ["scene"] = SceneManager.GetActiveScene().name,
                };
            }
            extra["r4_perf_flow"] = new Dictionary<string, object>
            {
                ["window"] = Screen.width + "x" + Screen.height,
                ["time_scale"] = hasScale ? scaleArg : 1f,
                ["economy"] = R4DtSummary(r4FlowEconomyDts),
                ["transition"] = R4DtSummary(r4FlowTransitionDts),
                ["battle"] = R4DtSummary(r4FlowBattleDts),
                ["ending"] = R4DtSummary(r4FlowEndingDts),
                ["gc_gen0"] = GC.CollectionCount(0) - r4FlowGc0,
                ["gc_gen1"] = GC.CollectionCount(1) - r4FlowGc1,
                ["gc_gen2"] = GC.CollectionCount(2) - r4FlowGc2,
                ["managed_mem_start_kb"] = r4FlowMem0 / 1024,
                ["managed_mem_end_kb"] = GC.GetTotalMemory(false) / 1024,
                ["working_set_start_mb"] = r4FlowWs0 / 1048576.0,
                ["working_set_end_mb"] = Environment.WorkingSet / 1048576.0,
            };
            FinishAndQuit();
        }

        private void R4CheckFormalVisuals()
        {
            var e = rt.engine;
            var fb = e.fountain;
            var fInst = fb != null ? rt.InstanceForUid(fb.uid) : null;
            Check("r4_fountain_runtime_visuals", fInst != null && fInst.GetComponent<R55FountainVisual>() != null && R55PlazaVisual.ActiveCount >= 1,
                $"inst={(fInst != null)} plaza={R55PlazaVisual.ActiveCount}");
            var harbor = e.buildings.FirstOrDefault(b => b.bid == "harbor_hut");
            var hInst = harbor != null ? rt.InstanceForUid(harbor.uid) : null;
            bool hMap = hInst != null && hInst.GetBuildingData() != null && hInst.GetBuildingData().prefab != null
                && hInst.GetBuildingData().prefab.name == "r54_blue_house_6x6" && hInst.GetComponent<R54SoftShadow>() != null;
            Check("r4_mapped_prefab_softshadow", hMap, hInst != null && hInst.GetBuildingData() != null && hInst.GetBuildingData().prefab != null ? hInst.GetBuildingData().prefab.name : "null");
            var road = e.buildings.FirstOrDefault(b => b.is_road);
            var rInst = road != null ? rt.InstanceForUid(road.uid) : null;
            bool roadStyle = rInst != null && R54RoadStyle.Active && rInst.GetComponent<SpriteRenderer>() != null
                && rInst.GetComponent<SpriteRenderer>().sharedMaterial != null
                && rInst.GetComponent<SpriteRenderer>().sharedMaterial.name.StartsWith("R54Road_");
            Check("r4_road_shader_formal", roadStyle, rInst != null && rInst.GetComponent<SpriteRenderer>() != null && rInst.GetComponent<SpriteRenderer>().sharedMaterial != null ? rInst.GetComponent<SpriteRenderer>().sharedMaterial.name : "null");
            Check("r4_no_debug_panel_release", !Debug.isDebugBuild && Resources.FindObjectsOfTypeAll<RectTransform>().All(t => t == null || t.name != "R3Debug"), "dev=" + Debug.isDebugBuild);
            var compat = new Dictionary<string, TowerRole>
            {
                ["well"] = TowerRole.Protect, ["clinic"] = TowerRole.Protect, ["bench"] = TowerRole.Protect,
                ["market"] = TowerRole.Support, ["flowerbed"] = TowerRole.Support, ["lamp"] = TowerRole.Support,
                ["clock_tower"] = TowerRole.Slow, ["lookout"] = TowerRole.Aoe, ["big_tree"] = TowerRole.Single,
            };
            bool compatOk = true;
            foreach (var kv in compat)
            {
                var bd = FindR3Data(kv.Key, false);
                if (bd == null || bd.doesNotBecomeTower || bd.towerRole != kv.Value) compatOk = false;
            }
            Check("r4_compat_defense_roles", compatOk, "well/clinic/bench=Protect market/flowerbed/lamp=Support clock=Slow lookout=Aoe tree=Single");
        }

        private object R4DumpFlashbacks()
        {
            var fm = FlashbackManager.Instance;
            if (fm == null) return new List<int>();
            var f = typeof(FlashbackManager).GetField("flashbacks", BindingFlags.Instance | BindingFlags.NonPublic);
            var list = f != null ? f.GetValue(fm) as IEnumerable : null;
            var days = new List<int>();
            if (list != null)
                foreach (object o in list)
                {
                    var df = o != null ? o.GetType().GetField("day") : null;
                    if (df != null) days.Add(Convert.ToInt32(df.GetValue(o)));
                }
            return days;
        }

        private bool R4FlashbackShowing()
        {
            if (FlashbackR6.FlashbackR6Runtime.IsShowing) return true;
            var fm = FlashbackManager.Instance;
            if (fm == null) return false;
            var f = typeof(FlashbackManager).GetField("showing", BindingFlags.Instance | BindingFlags.NonPublic);
            return f != null && (bool)f.GetValue(fm);
        }

        private void R4AddRoad(List<R4QueueItem> q, int x, int y)
        {
            q.Add(new R4QueueItem { bid = "road", road = true, x = x, y = y, minDay = 1 });
        }

        private void R4AddBuild(List<R4QueueItem> q, string bid, int count, bool isTrue = false)
        {
            var def = rt.config.byId[bid];
            for (int i = 0; i < count; i++)
                q.Add(new R4QueueItem { bid = bid, isTrue = isTrue, minDay = def.day });
        }

        private void R4SetupQueue(string mode)
        {
            r4Queue.Clear();
            r4HeartPlaced = false;
            r4HeartFailed = false;
            if (mode != "p1" && mode != "ngplus") return;
            string plan = mode == "p1" ? R4P1Plan : R4P2Plan;
            foreach (string part in plan.Split(';'))
            {
                string[] f = part.Split(',');
                if (f.Length != 5) continue;
                string bid = f[1] == "T" ? "big_tree" : f[1];
                var def = rt.config.byId.ContainsKey(bid) ? rt.config.byId[bid] : null;
                r4Queue.Add(new R4QueueItem
                {
                    actT = int.Parse(f[0]),
                    bid = bid,
                    x = int.Parse(f[2]),
                    y = int.Parse(f[3]),
                    isTrue = f[4] == "1",
                    autoSlot = f[1] == "T",
                    road = bid == "road",
                    minDay = def != null ? def.day : 1,
                });
            }
        }

        private void R4AutoStep(string mode)
        {
            var e = rt.engine;
            if (e == null || gm == null || rt == null || bm == null) return;
            int placedNow = 0;
            for (int n = 0; n < r4Queue.Count && placedNow < 2; n++)
            {
                R4QueueItem it = r4Queue[n];
                if (it.done || it.failed) continue;
                if (e.t < it.actT || gm.day < it.minDay) break;
                BuildingData data = FindR3Data(it.bid, it.isTrue);
                if (data == null) break;
                int px = it.x, py = it.y;
                if (it.autoSlot)
                {
                    if (!R4FindAutoSlot(data, out px, out py)) break;
                }
                if (!rt.CanPlaceBuilding(data, px, py))
                {
                    string why = rt.DenyReason(data, px, py);
                    if (why == "现金不足" || why == "未解锁") break;
                    it.failed = true;
                    r4BuildLog.Add($"skip {it.bid}@{px},{py} t={e.t} reason={why}");
                    continue;
                }
                if (PlaceReal(data, px, py))
                {
                    it.done = true;
                    placedNow++;
                    if (it.isHeart) r4HeartPlaced = true;
                    r4BuildLog.Add($"done {it.bid}{(it.isTrue ? "_True" : "")}@{px},{py} t={e.t} day={gm.day} funds={e.funds:0.0}");
                }
                else
                {
                    if (it.isHeart) r4HeartFailed = true;
                    r4BuildLog.Add($"failed {it.bid}{(it.isTrue ? "_True" : "")}@{px},{py} t={e.t} day={gm.day}");
                    it.failed = true;
                }
            }
        }

        private static readonly int[] R4SaveRoads =
        {
            26, 48, 28, 48, 30, 48, 30, 50, 32, 50,
            34, 50, 36, 50, 38, 50, 38, 48, 38, 46, 38, 44, 38, 42, 38, 40, 38, 38, 38, 36,
            38, 34, 38, 32, 38, 30, 38, 28, 38, 26, 38, 24
        };

        private readonly Dictionary<string, string> r4SaveLayoutLog = new Dictionary<string, string>();

        private bool R4PlaceRoadsSync()
        {
            var data = FindR3Data("road", false);
            if (data == null) return false;
            for (int i = 0; i < R4SaveRoads.Length; i += 2)
            {
                if (!rt.CanPlaceBuilding(data, R4SaveRoads[i], R4SaveRoads[i + 1])) return false;
                if (!PlaceReal(data, R4SaveRoads[i], R4SaveRoads[i + 1])) return false;
            }
            return true;
        }

        IEnumerator RunR4SaveFlow()
        {
            string stage = EconomyR3Mode.ArgValue("-r4stage") ?? "day1";
            bool loadMode = EconomyR3Mode.HasArg("-r3loadsave");
            extra["r4_save_stage"] = stage;
            extra["r4_save_mode"] = loadMode ? "load" : "write";
            string savePath = SaveManager.GetSaveFilePath();
            if (!loadMode)
            {
                yield return DrivePrologueAndTutorial();
                gm = GameManager.Instance; bm = BuildManager.Instance; rt = EconomyR3Runtime.Instance; um = UnlockManager.Instance;
                if (gm == null || bm == null || rt == null || rt.engine == null || failCount > 0)
                {
                    Check("r4_save_boot", false, "fail=" + failCount);
                    FinishAndQuit(); yield break;
                }
                targetScale = hasScale ? scaleArg : 1f; Time.timeScale = targetScale;
                int targetDay = stage == "day3" ? 3 : stage == "day5" ? 5 : stage == "day7" ? 7 : stage == "day9" ? 9 : 1;
                while (gm.day < targetDay)
                {
                    int old = gm.day;
                    gm.SkipCurrentDay();
                    yield return WaitFor(() => gm.day > old && gm.CurrentState == GameState.Normal, 25);
                }
                Check("r4_save_day_reached", gm.day == targetDay, $"day={gm.day} target={targetDay} t={rt.engine.t}");
                if (stage == "day3")
                {
                    bool built = R4PlaceRoadsSync();
                    var stall = FindR3Data("stall", false);
                    bool okStall = built && stall != null && rt.CanPlaceBuilding(stall, 40, 25) && PlaceReal(stall, 40, 25);
                    Check("r4_save_day3_build", okStall, "roads+stall@40,25");
                    yield return WaitFor(() => rt.engine.buildings.Any(b => b.bid == "stall" && b.state == 1), 15);
                    Check("r4_save_day3_stall_open", rt.engine.buildings.Any(b => b.bid == "stall" && b.state == 1), "");
                }
                else if (stage == "day5")
                {
                    bool built = R4PlaceRoadsSync();
                    var grocery = FindR3Data("grocery", false);
                    var farm = FindR3Data("farm", false);
                    bool okG = built && grocery != null && rt.CanPlaceBuilding(grocery, 40, 36) && PlaceReal(grocery, 40, 36);
                    int gUid = -1;
                    if (okG) gUid = rt.engine.buildings.FirstOrDefault(b => b.bid == "grocery")?.uid ?? -1;
                    var gInst = gUid >= 0 ? rt.InstanceForUid(gUid) : null;
                    var store = gInst != null ? gInst.GetComponent<R56Storefront>() : null;
                    if (store != null) store.SetState(5);
                    bool okF = built && farm != null && rt.CanPlaceBuilding(farm, 18, 52) && PlaceReal(farm, 18, 52);
                    Check("r4_save_day5_build", okG && store != null && store.State == 5 && okF,
                        $"grocery={okG} store={(store != null ? store.State.ToString() : "null")} farm={okF}");
                    Check("r4_save_day5_under_construction",
                        rt.engine.buildings.Any(b => b.bid == "grocery" && b.state == 0)
                        && rt.engine.buildings.Any(b => b.bid == "farm" && b.state == 0),
                        $"gState={rt.engine.buildings.FirstOrDefault(b => b.bid == "grocery")?.state} fState={rt.engine.buildings.FirstOrDefault(b => b.bid == "farm")?.state}");
                }
                else if (stage == "day7" || stage == "day9")
                {
                    bool built = R4PlaceRoadsSync();
                    var layout = new (string bid, int x, int y)[]
                    {
                        ("garden_cabin", 24, 44), ("farm", 40, 46), ("flowerbed", 44, 46),
                        ("bench", 30, 47), ("lamp", 30, 46), ("stall", 40, 25), ("farm", 18, 52),
                    };
                    int placed = built ? 1 : 0;
                    foreach (var it in layout)
                    {
                        var d = FindR3Data(it.bid, false);
                        if (d == null) { r4SaveLayoutLog[it.bid + "@" + it.x + "," + it.y] = "no-data"; continue; }
                        if (!rt.CanPlaceBuilding(d, it.x, it.y)) { r4SaveLayoutLog[it.bid + "@" + it.x + "," + it.y] = rt.DenyReason(d, it.x, it.y); continue; }
                        bool ok = PlaceReal(d, it.x, it.y);
                        r4SaveLayoutLog[it.bid + "@" + it.x + "," + it.y] = ok ? "placed" : "fail";
                        if (ok) placed++;
                    }
                    var tree = FindR3Data("big_tree", false);
                    if (tree != null && R4FindAutoSlot(tree, out int tx, out int ty) && rt.CanPlaceBuilding(tree, tx, ty) && PlaceReal(tree, tx, ty))
                    {
                        r4SaveLayoutLog["big_tree@" + tx + "," + ty] = "placed"; placed++;
                    }
                    Check("r4_save_layout_built", built && placed >= 6, "placed=" + placed + " roads=" + R4SaveRoads.Length / 2);
                    extra["r4_save_layout"] = r4SaveLayoutLog;
                    yield return WaitFor(() => rt.engine.buildings.Count(b => b.state == 0) == 0, 20);
                    Check("r4_save_layout_connected",
                        rt.engine.buildings.Where(b => b.d.cat == "residence" || b.d.cat == "commerce").All(b => b.accessible),
                        "conn=" + rt.engine.buildings.Count(b => b.accessible) + " b=" + rt.engine.buildings.Count);
                    if (stage == "day9")
                    {
                        targetScale = hasScale ? Mathf.Max(scaleArg, 6f) : 6f; Time.timeScale = targetScale;
                        yield return WaitFor(() => gm.day == 9 && gm.CurrentState == GameState.Normal && gm.DayTimeRemaining <= 3f, 40);
                        targetScale = 0f; Time.timeScale = 0f;
                        yield return null; yield return null;
                        Check("r4_save_day9_near_transition", gm.day == 9 && gm.CurrentState == GameState.Normal && gm.DayTimeRemaining > 0f && gm.DayTimeRemaining <= 3.2f,
                            $"day={gm.day} remain={gm.DayTimeRemaining:0.##} state={gm.CurrentState}");
                    }
                }
                gm.SaveGameState();
                Check("r4_save_written", File.Exists(savePath) && new FileInfo(savePath).Length > 1000, savePath);
                var raw = File.Exists(savePath) ? J.Obj(ER3Json.Parse(File.ReadAllText(savePath))) : null;
                var r3 = raw != null ? J.Str(raw, "economyR3State") : null;
                var root = !string.IsNullOrEmpty(r3) ? J.Obj(ER3Json.Parse(r3)) : null;
                var eng = root != null ? J.Obj(root, "engine") : null;
                int bSaved = eng != null && J.Arr(eng, "buildings") != null ? J.Arr(eng, "buildings").Count : -1;
                Check("r4_save_has_r3_state", eng != null && J.Int(eng, "day") == rt.engine.day
                    && Math.Abs(J.Num(eng, "funds") - rt.engine.funds) < 1e-3 && bSaved == rt.engine.buildings.Count,
                    eng != null ? $"day={J.Int(eng, "day")} funds={J.Num(eng, "funds"):0.##} b={bSaved} live={rt.engine.buildings.Count}" : "no r3 state");
                if (stage == "day5")
                {
                    var pbs = J.Arr(raw, "placedBuildings");
                    int rot = -1; int cstate = -1;
                    if (pbs != null)
                        foreach (var o in pbs)
                        {
                            var pb = J.Obj(o);
                            if (pb == null || J.Str(pb, "buildingName") != "grocery") continue;
                            rot = J.Int(pb, "rotation");
                            cstate = J.Int(pb, "constructionStage", 0);
                        }
                    Check("r4_save_store_state_serialized", rot == 5, "grocery rotation=" + rot + " constructionStage=" + cstate);
                    extra["r4_save_day5_live"] = new Dictionary<string, object>
                    {
                        ["day"] = rt.engine.day, ["t"] = rt.engine.t, ["funds"] = rt.engine.funds,
                        ["stock"] = rt.engine.stock, ["buildings"] = rt.engine.buildings.Count,
                    };
                }
                extra["r4_save_live"] = R4SaveStateSummary();
                FinishAndQuit();
                yield break;
            }

            targetScale = 0f; Time.timeScale = 0f;
            if (SceneManager.GetActiveScene().name != "SampleScene") SceneManager.LoadScene("SampleScene");
            yield return null;
            Time.timeScale = 0f;
            yield return WaitFor(() => SceneManager.GetActiveScene().name == "SampleScene"
                && GameManager.Instance != null && EconomyR3Runtime.Instance != null
                && EconomyR3Runtime.Instance.engine != null && GameManager.Instance.CurrentState == GameState.Normal, 25);
            gm = GameManager.Instance; bm = BuildManager.Instance; rt = EconomyR3Runtime.Instance; um = UnlockManager.Instance;
            if (gm == null || rt == null || rt.engine == null)
            {
                Check("r4_load_boot", false, "scene=" + SceneManager.GetActiveScene().name);
                FinishAndQuit(); yield break;
            }
            var rawL = J.Obj(ER3Json.Parse(File.ReadAllText(savePath)));
            var r3L = J.Str(rawL, "economyR3State");
            var rootL = J.Obj(ER3Json.Parse(r3L));
            var engL = J.Obj(rootL, "engine");
            var eL = rt.engine;
            var savedB = J.Arr(engL, "buildings");
            bool stateOk = J.Int(engL, "day") == eL.day && J.Int(engL, "t") == eL.t
                && Math.Abs(J.Num(engL, "funds") - eL.funds) < 1e-4 && Math.Abs(J.Num(engL, "stock") - eL.stock) < 1e-4
                && savedB != null && savedB.Count == eL.buildings.Count && gm.day == eL.day;
            Check("r4_load_state_matches_save", stateOk,
                $"day={eL.day}/{J.Int(engL, "day")} t={eL.t}/{J.Int(engL, "t")} funds={eL.funds:0.##}/{J.Num(engL, "funds"):0.##} stock={eL.stock:0.##}/{J.Num(engL, "stock"):0.##} b={eL.buildings.Count}/{savedB?.Count} gmDay={gm.day}");
            int coordBad = 0;
            foreach (var b in eL.buildings)
            {
                bool found = false;
                foreach (var o in savedB)
                {
                    var ob = J.Obj(o);
                    if (ob == null) continue;
                    if (J.Str(ob, "bid") == b.bid && J.Int(ob, "x") == b.x && J.Int(ob, "y") == b.y && J.Int(ob, "state") == b.state) { found = true; break; }
                }
                if (!found) coordBad++;
            }
            Check("r4_load_building_coords_states", coordBad == 0, "mismatch=" + coordBad);
            var savedPb = J.Arr(rawL, "placedBuildings");
            int visBad = 0; int storeChecked = 0;
            if (savedPb != null)
            {
                foreach (var o in savedPb)
                {
                    var pb = J.Obj(o); if (pb == null) continue;
                    string nm = J.Str(pb, "buildingName"); int gx = J.Int(pb, "gridX"), gy = J.Int(pb, "gridY"), rot = J.Int(pb, "rotation");
                    var engB = eL.buildings.FirstOrDefault(b => b.bid == WatercolorBuildingMap.BaseId(nm) && b.x == gx && b.y == gy);
                    if (engB == null) { visBad++; continue; }
                    var inst = rt.InstanceForUid(engB.uid);
                    if (inst == null) { visBad++; continue; }
                    var store = inst.GetComponent<R56Storefront>();
                    if (store != null) { storeChecked++; if (store.State != rot) visBad++; }
                    var orient = inst.GetComponent<R55Orientable>();
                    if (orient != null && orient.State != rot) visBad++;
                }
            }
            Check("r4_load_visual_matches_saved", visBad == 0 && (stage != "day5" || storeChecked >= 1),
                $"bad={visBad} storeChecked={storeChecked}");
            if (stage == "day5")
            {
                var gb = eL.buildings.FirstOrDefault(b => b.bid == "grocery");
                var gi = gb != null ? rt.InstanceForUid(gb.uid) : null;
                var st = gi != null ? gi.GetComponent<R56Storefront>() : null;
                bool under = gb != null && gb.state == 0 && gi != null && gi.Er3Constructing;
                Check("r4_load_day5_under_construction_visual", under && st != null && st.State == 5,
                    $"state={(gb != null ? gb.state.ToString() : "null")} under={(gi != null && gi.Er3Constructing)} store={(st != null ? st.State.ToString() : "null")}");
                var fb = eL.buildings.FirstOrDefault(b => b.bid == "farm");
                Check("r4_load_day5_farm_constructing", fb != null && fb.state == 0, fb != null ? "state=" + fb.state : "missing");
            }
            if (stage == "day7" || stage == "day9")
            {
                Check("r4_load_layout_connected",
                    eL.buildings.Where(b => b.d.cat == "residence" || b.d.cat == "commerce").All(b => b.accessible),
                    "conn=" + eL.buildings.Count(b => b.accessible) + " b=" + eL.buildings.Count);
                Check("r4_load_layout_variety",
                    eL.buildings.Any(b => b.bid == "flowerbed") && eL.buildings.Any(b => b.bid == "bench")
                    && eL.buildings.Any(b => b.bid == "lamp") && eL.buildings.Any(b => b.bid == "big_tree"),
                    "types=" + eL.buildings.Select(b => b.bid).Distinct().Count());
            }
            if (stage == "day9")
            {
                float savedRemain = (float)J.Num(rootL, "day_timer", -1);
                Check("r4_load_day9_timer", gm.day == 9 && Mathf.Abs(gm.DayTimeRemaining - savedRemain) < 0.8f,
                    $"gmRemain={gm.DayTimeRemaining:0.##} saved={savedRemain:0.##}");
            }
            var road = eL.buildings.FirstOrDefault(b => b.is_road);
            var rInst = road != null ? rt.InstanceForUid(road.uid) : null;
            Check("r4_load_road_shader", rInst != null && R54RoadStyle.Active && rInst.GetComponent<SpriteRenderer>() != null
                && rInst.GetComponent<SpriteRenderer>().sharedMaterial != null
                && rInst.GetComponent<SpriteRenderer>().sharedMaterial.name.StartsWith("R54Road_"), "");
            var gData = FindR3Data("grocery", false);
            Check("r4_load_mapped_prefab", gData != null && gData.prefab != null && gData.prefab.name == "r56_grocery", gData != null && gData.prefab != null ? gData.prefab.name : "null");
            extra["r4_load_state"] = R4SaveStateSummary();
            targetScale = 1f; Time.timeScale = 1f;
            yield return null;
            FinishAndQuit();
        }

        private Dictionary<string, object> R4SaveStateSummary()
        {
            var e = rt != null ? rt.engine : null;
            if (e == null) return new Dictionary<string, object>();
            return new Dictionary<string, object>
            {
                ["day"] = e.day, ["t"] = e.t, ["funds"] = e.funds, ["stock"] = e.stock,
                ["pop"] = e.TotalPop(), ["buildings"] = e.buildings.Count, ["ng"] = e.ng,
                ["roads"] = e.buildings.Count(b => b.is_road),
                ["under_construction"] = e.buildings.Count(b => b.state == 0),
            };
        }

        private bool R4FindAutoSlot(BuildingData data, out int bx, out int by)
        {
            bx = -1; by = -1;
            var e = rt.engine;
            int w = data.width, h = data.height;
            int fcx = e.map.fountainX + 4, fcy = e.map.fountainY + 4;
            int best = int.MaxValue;
            for (int y = 6; y <= 96 - h; y++)
            {
                for (int x = 8; x <= 72 - w; x++)
                {
                    if (!rt.CanPlaceBuilding(data, x, y)) continue;
                    int score = Math.Abs(x + w / 2 - fcx) + Math.Abs(y + h / 2 - fcy);
                    if (score < best) { best = score; bx = x; by = y; }
                }
            }
            return bx >= 0;
        }

        private IEnumerator R4WaitBattleAndEnding(string mode)
        {
            float battleStart = Time.unscaledTime;
            bool sawFinale = false;
            float deadline = Time.unscaledTime + (scenario == "r4_battle_ts1" ? 420f : ((hasScale && scaleArg > 1.01f) ? 130f : 420f));
            while (Time.unscaledTime < deadline)
            {
                yield return null;
                r4FlowBattleDts.Add(Time.unscaledDeltaTime);
                var fm = FinaleManager.Instance;
                if (fm != null && gm.CurrentState == GameState.Finale)
                {
                    if (!sawFinale) sawFinale = true;
                    if (!r4BattleInit && fm.TotalBuildings > 0)
                    {
                        r4BattleInit = true;
                        r4BattleStartTotal = fm.TotalBuildings;
                        r4BattleStartActive = fm.activeBuildings != null ? fm.activeBuildings.Count : 0;
                        r4Battle["finale_started"] = true;
                        r4Battle["active_buildings_at_start"] = r4BattleStartActive;
                        r4Battle["total_buildings"] = r4BattleStartTotal;
                        r4Battle["monster_health"] = fm.currentMonsterHealth;
                        r4Battle["monster_damage"] = fm.currentMonsterDamage;
                        r4Battle["day10_snapshot"] = rt != null && rt.day10Snapshot != null && rt.day10Snapshot.Count > 0;
                        Check("r4_day10_snapshot", rt != null && rt.day10Snapshot != null && rt.day10Snapshot.Count > 0, "");
                    }
                    int spawned = fm.TotalSpawned;
                    int monsters = fm.activeMonsters != null ? fm.activeMonsters.Count : 0;
                    int blds = fm.activeBuildings != null ? fm.activeBuildings.Count : 0;
                    r4MaxSpawned = Math.Max(r4MaxSpawned, spawned);
                    r4MaxMonsters = Math.Max(r4MaxMonsters, monsters);
                    if (blds > 0) r4MinBuildings = Math.Min(r4MinBuildings, blds);
                    if (Time.unscaledTime - r4LastDiagAt > 4f)
                    {
                        r4LastDiagAt = Time.unscaledTime;
                        var isRunF = typeof(FinaleManager).GetField("isFinaleRunning", BindingFlags.Instance | BindingFlags.NonPublic);
                        var allSpawnF = typeof(FinaleManager).GetField("allWavesSpawned", BindingFlags.Instance | BindingFlags.NonPublic);
                        string mon = "";
                        if (fm.activeMonsters != null && fm.activeMonsters.Count > 0 && fm.activeMonsters[0] != null)
                        {
                            var m = fm.activeMonsters[0];
                            var stF = typeof(MonsterAI).GetField("currentState", BindingFlags.Instance | BindingFlags.NonPublic);
                            var tgF = typeof(MonsterAI).GetField("targetBuilding", BindingFlags.Instance | BindingFlags.NonPublic);
                            var exF = typeof(MonsterAI).GetField("isExecutingAttack", BindingFlags.Instance | BindingFlags.NonPublic);
                            var h = m.GetComponent<Health>();
                            string tg = "null";
                            var target = tgF != null ? tgF.GetValue(m) as Health : null;
                            if (target != null) tg = target.name + ":" + target.CurrentHealth.ToString("0");
                            var atkF = typeof(MonsterAI).GetField("attackTimer", BindingFlags.Instance | BindingFlags.NonPublic);
                            float atk = atkF != null ? Convert.ToSingle(atkF.GetValue(m)) : -1f;
                            float nearT = 999f; int inRange = 0;
                            if (fm.activeBuildings != null)
                                foreach (var bh in fm.activeBuildings)
                                {
                                    var ta = bh != null ? bh.GetComponent<TowerAI>() : null;
                                    if (ta == null || !ta.IsAttackTower) continue;
                                    float d = Vector3.Distance(ta.transform.position, m.transform.position);
                                    if (d < nearT) nearT = d;
                                    if (d <= ta.AttackRange) inRange++;
                                }
                            mon = $"state={(stF != null ? stF.GetValue(m) : "?")} exec={(exF != null ? exF.GetValue(m) : "?")} atk={atk:0.00} nearT={nearT:0.00} inRange={inRange} target={tg} pos={m.transform.position}";
                        }
                        r4BattleDiag.Add($"u={Time.unscaledTime - battleStart:0.0} ts={Time.timeScale:0.##} run={(isRunF != null ? isRunF.GetValue(fm) : "?")} allSpawned={(allSpawnF != null ? allSpawnF.GetValue(fm) : "?")} wave={fm.CurrentWave}/{fm.TotalWaves} spawned={spawned} monsters={monsters} blds={blds} mon0=[{mon}]");
                    }
                    if (!r4BattleShot && spawned >= 3 && monsters > 0 && Time.unscaledTime - battleStart > 8f)
                    {
                        r4BattleShot = true;
                        yield return Shot("day10_battle");
                    }
                }
                FinalePresentation pres = FindObjectOfType<FinalePresentation>();
                if (pres == null) continue;
                if (!R4EndingReady(pres, out Button retBtn, out string title, out string body, out string stats, out string stats2)) continue;
                r4EndingTitle = title;
                r4EndingBody = body;
                r4EndingStats = stats;
                r4EndingStats2 = stats2;
                r4EndingSeen = true;
                string kind = title == "真结局" ? "true" : title == "坏结局" ? "bad" : title == "好结局" ? "good" : "unknown";
                r4Battle["max_spawned"] = r4MaxSpawned;
                r4Battle["max_active_monsters"] = r4MaxMonsters;
                r4Battle["min_active_buildings"] = r4MinBuildings == int.MaxValue ? 0 : r4MinBuildings;
                r4Battle["ending_kind"] = kind;
                r4Battle["ending_title"] = title;
                r4Battle["elapsed_after_finale"] = Time.unscaledTime - battleStart;
                if (fm != null)
                {
                    r4Battle["final_active_monsters"] = fm.activeMonsters != null ? fm.activeMonsters.Count : 0;
                    r4Battle["final_active_buildings"] = fm.activeBuildings != null ? fm.activeBuildings.Count : 0;
                    r4Battle["final_active_residents"] = fm.activeResidents != null ? fm.activeResidents.Count : 0;
                }
                if (rt != null && rt.engine != null)
                {
                    extra["r4_engine_end"] = new Dictionary<string, object>
                    {
                        ["day"] = rt.engine.day, ["t"] = rt.engine.t, ["funds"] = rt.engine.funds,
                        ["stock"] = rt.engine.stock, ["pop"] = rt.engine.TotalPop(),
                        ["buildings"] = rt.engine.buildings.Count, ["ng"] = rt.engine.ng,
                        ["true_building_count"] = rt.engine.buildings.Count(b => b.is_true),
                    };
                    extra["r4_engine_daily"] = rt.engine.daily;
                }
                yield return Shot("ending_" + kind);
                float endT0 = Time.unscaledTime;
                while (Time.unscaledTime - endT0 < 0.7f) { yield return null; r4FlowEndingDts.Add(Time.unscaledDeltaTime); }
                if (retBtn != null) retBtn.onClick.Invoke();
                break;
            }
            Check("r4_battle_on_town", r4BattleInit && r4BattleStartTotal > 0 && r4BattleStartActive > 0,
                $"total={r4BattleStartTotal} active={r4BattleStartActive} init={r4BattleInit}");
            Check("r4_battle_started_and_spawned", sawFinale && r4MaxSpawned > 0,
                $"finale={sawFinale} spawned={r4MaxSpawned} maxMonsters={r4MaxMonsters}");
            Check("r4_ending_reached", r4EndingSeen, "title=" + r4EndingTitle);
            string expectTitle = mode == "p1" ? "好结局" : mode == "fail" ? "坏结局" : "真结局";
            Check("r4_ending_matches_route", r4EndingTitle == expectTitle, "actual=" + r4EndingTitle + " expect=" + expectTitle);
            yield return WaitFor(() => SceneManager.GetActiveScene().name == "MainMenu_Waterline" && PrologueRefl.FindComponent("WaterlineMenuController") != null, 25);
            yield return WaitRealtime(1.8f);
            bool atMenu = SceneManager.GetActiveScene().name == "MainMenu_Waterline" && PrologueRefl.FindComponent("WaterlineMenuController") != null;
            Check("r4_returned_to_menu", atMenu, "scene=" + SceneManager.GetActiveScene().name);
            if (atMenu)
            {
                var mc = PrologueRefl.FindComponent("WaterlineMenuController");
                var mcProp = BindingFlags.Instance | BindingFlags.Public;
                bool mcHasSave = mc != null && mc.GetType().GetProperty("HasSaveState", mcProp)?.GetValue(mc, null) is bool hs && hs;
                bool mcContinue = mc != null && mc.GetType().GetProperty("ContinueVisible", mcProp)?.GetValue(mc, null) is bool cv && cv;
                int mcSavedDay = mc != null && mc.GetType().GetProperty("SavedDay", mcProp)?.GetValue(mc, null) is int sd ? sd : -1;
                extra["r4_post_ending"] = new Dictionary<string, object>
                {
                    ["completion_flag"] = SaveManager.HasCompletionFlag(),
                    ["save_exists"] = SaveManager.HasSaveData(),
                    ["scene"] = SceneManager.GetActiveScene().name,
                    ["continue_visible"] = mcContinue,
                    ["saved_day"] = mcSavedDay,
                };
                yield return Shot("menu_after_ending");
                if (mode == "p1")
                    Check("r4_completion_flag_after_good_end", SaveManager.HasCompletionFlag(), "flag=" + SaveManager.HasCompletionFlag());
                if (mode == "ngplus")
                    Check("r4_true_ending_original_record_behavior", !SaveManager.HasCompletionFlag() && !SaveManager.HasSaveData(),
                        $"flag={SaveManager.HasCompletionFlag()} save={SaveManager.HasSaveData()}");
                if (mode == "p1" || mode == "fail")
                {
                    Check("r4_post_ending_continue_menu", mc != null && mcHasSave && mcContinue && mcSavedDay == 9,
                        mc != null ? $"has={mcHasSave} vis={mcContinue} day={mcSavedDay}" : "no-mc");
                    if (mc != null && mcContinue)
                    {
                        var clickM = mc.GetType().GetMethod("ClickButton", BindingFlags.Instance | BindingFlags.Public);
                        if (clickM != null) clickM.Invoke(mc, new object[] { 0 });
                    }
                    yield return WaitFor(() => SceneManager.GetActiveScene().name == "SampleScene"
                        && GameManager.Instance != null && EconomyR3Runtime.Instance != null && EconomyR3Runtime.Instance.engine != null
                        && GameManager.Instance.CurrentState == GameState.Normal, 25);
                    gm = GameManager.Instance; rt = EconomyR3Runtime.Instance; bm = BuildManager.Instance;
                    bool continueOk = gm != null && rt != null && rt.engine != null && gm.day == 9 && rt.engine.day == 9
                        && rt.engine.buildings.Count > 1 && gm.CurrentState == GameState.Normal;
                    Check("r4_continue_after_ending_valid_day9", continueOk,
                        gm != null && rt != null && rt.engine != null
                            ? $"scene={SceneManager.GetActiveScene().name} gmDay={gm.day} engDay={rt.engine.day} state={gm.CurrentState} b={rt.engine.buildings.Count} t={rt.engine.t}"
                            : "no-runtime");
                    if (continueOk)
                    {
                        extra["r4_continue_after_ending"] = new Dictionary<string, object>
                        {
                            ["day"] = gm.day, ["engine_day"] = rt.engine.day, ["t"] = rt.engine.t,
                            ["funds"] = rt.engine.funds, ["stock"] = rt.engine.stock,
                            ["buildings"] = rt.engine.buildings.Count, ["pop"] = rt.engine.TotalPop(),
                            ["ng"] = rt.engine.ng,
                        };
                        yield return Shot("continue_after_ending_day9");
                    }
                }
            }
        }

        private bool R4EndingReady(FinalePresentation pres, out Button retBtn, out string title, out string body, out string stats, out string stats2)
        {
            retBtn = null; title = ""; body = ""; stats = ""; stats2 = "";
            var t = typeof(FinalePresentation);
            BindingFlags bf = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
            var rootF = t.GetField("endingRoot", bf);
            var root = rootF != null ? rootF.GetValue(pres) as GameObject : null;
            if (root == null || !root.activeSelf) return false;
            var titleF = t.GetField("endingTitle", bf);
            var bodyF = t.GetField("endingBody", bf);
            var statsF = t.GetField("endingStats", bf);
            var stats2F = t.GetField("endingStats2", bf);
            var tt = titleF != null ? titleF.GetValue(pres) as TMP_Text : null;
            if (tt == null) return false;
            title = tt.text ?? "";
            body = bodyF != null && bodyF.GetValue(pres) is TMP_Text bt ? (bt.text ?? "") : "";
            stats = statsF != null && statsF.GetValue(pres) is TMP_Text st ? (st.text ?? "") : "";
            stats2 = stats2F != null && stats2F.GetValue(pres) is TMP_Text s2 ? (s2.text ?? "") : "";
            Transform btnT = root.transform.Find("回到主菜单_Button");
            if (btnT == null) return false;
            retBtn = btnT.GetComponent<Button>();
            if (retBtn == null) return false;
            var cg = btnT.GetComponent<CanvasGroup>();
            if (cg != null && (!cg.interactable || cg.alpha < 0.85f)) return false;
            return !string.IsNullOrEmpty(title);
        }
    }
}
