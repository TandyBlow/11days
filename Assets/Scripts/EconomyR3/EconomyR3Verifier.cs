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
    // Player-side acceptance harness for R3: fixed fixture replay (parity / save), real-flow
    // 9-day runs, UI checks, perf probes, prologue flow and video frame capture. Runs only with
    // -r3scenario <name>; writes result_<scenario>.json to -r3out.
    [DefaultExecutionOrder(30000)]
    public partial class EconomyR3Verifier : MonoBehaviour
    {
        internal static string scenario, outDir, actionsPath, shotDir;
        internal static int dayDurArg, fpsArg, perfN;
        internal static float scaleArg = 1f;
        internal static bool hasScale;
        internal static string expectArg;

        internal GameManager gm;
        internal BuildManager bm;
        internal EconomyR3Runtime rt;
        internal UnlockManager um;

        internal Dictionary<string, object> fixture;
        internal List<Dictionary<string, object>> actions = new List<Dictionary<string, object>>();
        internal string fixtureName = "";
        internal int playthrough = 1;
        internal int restoreAt = -1;
        internal Dictionary<string, object> setup;
        internal int actionCursor;
        internal bool restoreChecked;
        internal int stopTick = -1;
        internal bool suppressAtStop;
        internal bool replayFixture, realFlow, saveWrite, saveResume, traceEnabled;
        internal bool waitingFinale, finaleSeen, saveDone;
        internal float finaleAt = -1f;
        internal bool sceneReady;
        internal bool dayStartPending;
        internal int pendingDay;
        internal float targetScale = 1f;
        internal float startRealtime;
        internal float finaleWaitOverride = 2.2f;
        internal bool allowQuit;

        internal readonly List<string> checks = new List<string>();
        internal readonly Dictionary<string, object> extra = new Dictionary<string, object>();
        internal int failCount;
        internal bool finished;
        internal int shotsTaken;

        static string Arg(string[] a, string key)
        {
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == key) return a[i + 1];
            return null;
        }

        static bool Has(string[] a, string key)
        {
            foreach (string s in a) if (string.Equals(s, key, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            string[] args = Environment.GetCommandLineArgs();
            string scn = Arg(args, "-r3scenario");
            string savedir = Arg(args, "-savedir");
            if (string.IsNullOrEmpty(scn))
            {
                if (!string.IsNullOrEmpty(savedir)) SaveManager.BeginIsolation(savedir, true);
                return;
            }
            scenario = scn;
            actionsPath = Arg(args, "-r3actions");
            outDir = Arg(args, "-r3out") ?? Path.Combine(Application.persistentDataPath, "r3verify", scn);
            shotDir = Arg(args, "-r3shotdir") ?? Path.Combine(outDir, "shots");
            Directory.CreateDirectory(outDir);
            if (!string.IsNullOrEmpty(savedir)) SaveManager.BeginIsolation(savedir, true);
            int.TryParse(Arg(args, "-r3day") ?? "", out dayDurArg);
            if (dayDurArg > 0) GameManager.DayDurationOverride = dayDurArg;
            int.TryParse(Arg(args, "-r3fps") ?? "", out fpsArg);
            int.TryParse(Arg(args, "-r3perfN") ?? "", out perfN);
            string ts = Arg(args, "-r3timescale");
            if (!string.IsNullOrEmpty(ts) && float.TryParse(ts, out float sv) && sv > 0f) { scaleArg = sv; hasScale = true; }
            expectArg = Arg(args, "-r3expect");
            if (Has(args, "-r3ng")) GameManager.IsNewGamePlusPending = true;
            if (Has(args, "-r3loadsave")) GameManager.ShouldLoadGame = true;
            if (scenario == "save_resume" || scenario == "savemid_resume" || scenario == "load_fallback") GameManager.ShouldLoadGame = true;

            // peek fixture for playthrough / restore_at so statics are set before GameManager.Awake
            if (!string.IsNullOrEmpty(actionsPath) && File.Exists(actionsPath))
            {
                try
                {
                    var root = J.Obj(ER3Json.Parse(File.ReadAllText(actionsPath)));
                    if (root != null)
                    {
                        int p = J.Int(root, "playthrough", 1);
                        if (p == 2 && scenario != "save_resume" && scenario != "savemid_resume") GameManager.IsNewGamePlusPending = true;
                    }
                }
                catch (Exception e) { Debug.LogError("[R3V] fixture peek failed: " + e.Message); }
            }
            if (fpsArg > 0) { QualitySettings.vSyncCount = 0; Application.targetFrameRate = fpsArg; }
            var go = new GameObject("[EconomyR3Verifier]");
            DontDestroyOnLoad(go);
            go.AddComponent<EconomyR3Verifier>();
        }

        void Awake()
        {
            GameManager.OnDayStart += HandleDayStart;
            GameManager.OnDayEnd += HandleDayEnd;
            SceneManager.sceneLoaded += HandleSceneLoaded;
            EconomyR3Runtime.AfterTick = HandleAfterTick;
            Application.wantsToQuit += OnWantsToQuitLog;
            targetScale = hasScale ? scaleArg : 1f;
            startRealtime = Time.realtimeSinceStartup;
            LoadFixtureIfAny();
        }

        void OnDestroy()
        {
            GameManager.OnDayStart -= HandleDayStart;
            GameManager.OnDayEnd -= HandleDayEnd;
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            if (EconomyR3Runtime.AfterTick == (Action<ER3Engine>)HandleAfterTick) EconomyR3Runtime.AfterTick = null;
        }

        void LoadFixtureIfAny()
        {
            if (string.IsNullOrEmpty(actionsPath) || !File.Exists(actionsPath)) return;
            fixture = J.Obj(ER3Json.Parse(File.ReadAllText(actionsPath)));
            if (fixture == null) return;
            fixtureName = J.Str(fixture, "name", "");
            playthrough = J.Int(fixture, "playthrough", 1);
            restoreAt = J.Int(fixture, "restore_at", -1);
            setup = J.Obj(fixture, "setup");
            var list = J.Arr(fixture, "actions");
            if (list != null)
            {
                foreach (var o in list)
                {
                    var a = J.Obj(o);
                    if (a != null) actions.Add(a);
                }
            }
            actions = actions.Select((a, i) => new { a, i })
                .OrderBy(x => J.Int(x.a, "t")).ThenBy(x => x.i)
                .Select(x => x.a).ToList();
        }

        void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name == "SampleScene")
            {
                sceneReady = true;
                if (rt == null) rt = EconomyR3Runtime.Instance;
                if (gm == null) gm = GameManager.Instance;
            }
        }

        internal void InitScenarioFlags()
        {
            if (replayFixture) return;
            replayFixture = !string.IsNullOrEmpty(actionsPath) && actions.Count > 0;
            switch (scenario)
            {
                case "parity":
                    realFlow = false; traceEnabled = true; waitingFinale = true;
                    break;
                case "nine_day":
                case "ngplus":
                    realFlow = true; traceEnabled = true; waitingFinale = true;
                    break;
                case "save_write":
                case "savemid_write":
                    realFlow = false; traceEnabled = true; saveWrite = true; stopTick = restoreAt; suppressAtStop = true;
                    if (restoreAt < 0) Check("fixture_restore_at", false, "missing restore_at");
                    break;
                case "save_resume":
                case "savemid_resume":
                    realFlow = false; traceEnabled = true; saveResume = true; stopTick = restoreAt; waitingFinale = true;
                    break;
                case "quickexit":
                    realFlow = false; traceEnabled = true;
                    break;
                case "fps":
                case "speed":
                    realFlow = false; traceEnabled = true; stopTick = 240; suppressAtStop = true;
                    break;
                default:
                    break;
            }
        }

        void Start()
        {
            InitScenarioFlags();
            if (scenario.StartsWith("r4_")) { StartCoroutine(RunR4Flow()); return; }
            if (ScenarioNeedsSampleScene() && SceneManager.GetActiveScene().name != "SampleScene")
                SceneManager.LoadScene("SampleScene");
            if (scenario == "prologue") { StartCoroutine(RunPrologue()); return; }
            if (scenario == "load_fallback") { StartCoroutine(RunLoadFallback()); return; }
            if (scenario == "behavior") { StartCoroutine(RunBehavior()); return; }
            if (scenario == "ui_check") { StartCoroutine(RunUiCheck()); return; }
            if (scenario == "perf") { StartCoroutine(RunPerf()); return; }
            if (scenario == "video") { StartCoroutine(RunVideo()); return; }
            if (scenario == "nine_day" || scenario == "ngplus") StartCoroutine(RunRealFlowExtras());
        }

        internal bool ScenarioNeedsSampleScene()
        {
            return scenario != "prologue" && !(scenario ?? "").StartsWith("r4_");
        }

        void HandleDayStart(int day)
        {
            if (finished) return;
            if ((scenario ?? "").StartsWith("r4_")) return;
            pendingDay = day;
            dayStartPending = true;
            // Hold the clock until day-start setup/actions run in our Update (order 30000).
            Time.timeScale = 0f;
        }

        void HandleDayEnd(int day)
        {
            if (finished) return;
        }

        int quickExitTick = 500;
        bool quitRequested;

        void HandleAfterTick(ER3Engine e)
        {
            if (finished || e == null || !replayFixture) return;
            if (scenario == "quickexit")
            {
                if (e.t >= quickExitTick)
                {
                    if (!quitRequested) { quitRequested = true; allowQuit = true; Application.Quit(0); }
                    return;
                }
            }
            if (suppressAtStop && stopTick >= 0 && e.t >= stopTick) return;
            int dayTicks = (int)e.rules.day_seconds;
            if (e.t > 0 && e.t % dayTicks == 0) return; // day-start actions run in ProcessDayStart
            ApplyActionsAt(e, e.t);
        }

        bool OnWantsToQuitLog()
        {
            if (allowQuit) return true;
            Debug.Log("[R3V] external quit request ignored during scenario");
            return false;
        }

        void OnApplicationQuit()
        {
            if (scenario == "quickexit" && !finished)
            {
                finished = true;
                try
                {
                    Check("quick_exit_tick", rt != null && rt.engine != null && rt.engine.t == quickExitTick && gm != null && gm.day == 5,
                        rt != null && rt.engine != null ? "t=" + rt.engine.t + " day=" + (gm != null ? gm.day : -1) : "no-engine");
                    WriteResult();
                }
                catch (Exception e) { Debug.LogError("[R3V] quickexit write failed: " + e); }
            }
        }

        internal void EnsureTrace(ER3Engine e)
        {
            if (!traceEnabled || e == null) return;
            e.tick_log_enabled = true;
            e.snapshot_days = true;
        }

        internal void ApplyActionsAt(ER3Engine e, int tick)
        {
            if (e == null || !replayFixture) return;
            if (suppressAtStop && stopTick >= 0 && tick >= stopTick) return;
            while (actionCursor < actions.Count && J.Int(actions[actionCursor], "t") < tick) actionCursor++;
            while (actionCursor < actions.Count && J.Int(actions[actionCursor], "t") == tick)
            {
                var a = actions[actionCursor];
                bool ok = realFlow ? ApplyRealAction(a, e) : e.ApplyAction(a);
                if (!ok) Check($"action_ok_{tick}_{J.Str(a, "op")}_{J.Str(a, "bid", "?")}", false, "t=" + tick + " x=" + J.Int(a, "x") + " y=" + J.Int(a, "y"));
                actionCursor++;
            }
        }

        internal BuildingData FindR3Data(string bid, bool isTrue)
        {
            if (isTrue)
            {
                if (um == null) um = UnlockManager.Instance;
                return um != null ? um.GetTrueVersionByName(bid + UnlockManager.TrueVersionSuffix) : null;
            }
            foreach (var d in EconomyR3Mode.Database.allBuildings)
                if (d != null && d.name == bid) return d;
            return null;
        }

        internal bool ApplyRealAction(Dictionary<string, object> a, ER3Engine e)
        {
            string op = J.Str(a, "op");
            if (op != "place") { e.ApplyAction(a); return true; }
            string bid = J.Str(a, "bid");
            bool isTrue = J.Bool(a, "is_true");
            BuildingData data = FindR3Data(bid, isTrue);
            if (data == null) { Debug.LogError("[R3V] missing BuildingData " + bid + (isTrue ? "_True" : "")); return false; }
            return PlaceReal(data, J.Int(a, "x"), J.Int(a, "y"));
        }

        internal bool PlaceReal(BuildingData data, int x, int y)
        {
            if (gm == null) gm = GameManager.Instance;
            if (bm == null) bm = BuildManager.Instance;
            if (rt == null) rt = EconomyR3Runtime.Instance;
            if (gm == null || bm == null || rt == null || rt.engine == null || data == null) return false;
            int before = rt.engine.buildings.Count;
            gm.RequestEnterBuildMode(data);
            if (gm.CurrentState != GameState.Building) return false;
            var mi = typeof(BuildManager).GetMethod("PlaceBuilding", BindingFlags.Instance | BindingFlags.NonPublic);
            if (mi == null) return false;
            mi.Invoke(bm, new object[] { x, y });
            if (gm.CurrentState == GameState.Building) gm.RequestEnterNormalMode();
            return rt.engine.buildings.Count == before + 1;
        }

        internal void Check(string name, bool ok, string detail = "")
        {
            if (!ok) failCount++;
            string line = (ok ? "PASS " : "FAIL ") + name + (string.IsNullOrEmpty(detail) ? "" : " | " + detail);
            checks.Add(line);
            if (!ok) Debug.LogWarning("[R3V] " + line);
        }

        // Called from Update once per frame; scenario state machine for fixture replay.
        void Update()
        {
            if (finished) return;
            if (sceneReady && (gm == null || rt == null))
            {
                gm = GameManager.Instance;
                bm = BuildManager.Instance;
                rt = EconomyR3Runtime.Instance;
                um = UnlockManager.Instance;
            }
            if (dayStartPending)
            {
                dayStartPending = false;
                ProcessDayStart();
                if (!finished) Time.timeScale = targetScale;
            }
            if (finished) return;
            if (rt != null && rt.engine != null && traceEnabled) EnsureTrace(rt.engine);

            if (scenario == "save_write" || scenario == "savemid_write")
            {
                if (rt != null && rt.engine != null && stopTick >= 0 && stopTick % 120 != 0 && !saveDone
                    && gm != null && gm.CurrentState == GameState.Normal && rt.engine.t >= stopTick)
                {
                    saveDone = true;
                    Time.timeScale = 0f;
                    DoSaveAtStop();
                }
                return;
            }
            if (scenario == "fps" || scenario == "speed") return;
            if (waitingFinale && gm != null)
            {
                if (!finaleSeen && gm.day >= 10 && gm.CurrentState == GameState.Finale)
                {
                    finaleSeen = true;
                    finaleAt = Time.unscaledTime;
                }
                if (finaleSeen && Time.unscaledTime - finaleAt >= finaleWaitOverride)
                {
                    if ((scenario == "nine_day" || scenario == "ngplus") && !finaleShotDone)
                    {
                        finaleShotDone = true;
                        waitingFinale = false;
                        StartCoroutine(FinaleShotThenFinish());
                        return;
                    }
                    RecordFinaleState();
                    FinishAndQuit();
                }
            }
        }

        bool finaleShotDone;

        IEnumerator FinaleShotThenFinish()
        {
            yield return null;
            yield return Shot("day10_finale");
            RecordFinaleState();
            FinishAndQuit();
        }

        void ProcessDayStart()
        {
            if (scenario == "save_write" || scenario == "savemid_write")
            {
                if (rt != null && rt.engine != null && stopTick >= 0 && stopTick % 120 == 0 && !saveDone && rt.engine.t >= stopTick)
                {
                    saveDone = true;
                    Time.timeScale = 0f;
                    DoSaveAtStop();
                    return;
                }
            }
            if (rt == null || rt.engine == null || gm == null) return;
            EnsureTrace(rt.engine);
            if (saveResume && !restoreChecked && fixture != null)
            {
                restoreChecked = true;
                var rs = J.Obj(fixture, "restore_state");
                if (rs != null)
                {
                    var e = rt.engine;
                    int rb = J.Arr(rs, "buildings") != null ? J.Arr(rs, "buildings").Count : -1;
                    bool ok = e.t == J.Int(rs, "t") && e.day == J.Int(rs, "day")
                        && Math.Abs(e.funds - J.Num(rs, "funds")) < 1e-6 && Math.Abs(e.stock - J.Num(rs, "stock")) < 1e-6
                        && e.buildings.Count == rb;
                    Check("resume_state_match", ok, $"t={e.t} day={e.day} funds={e.funds:0.###} stock={e.stock:0.###} b={e.buildings.Count}/{rb}");
                    extra["restored_state"] = new Dictionary<string, object>
                    {
                        ["t"] = e.t, ["day"] = e.day, ["funds"] = e.funds, ["stock"] = e.stock,
                        ["buildings"] = e.buildings.Count, ["day_timer"] = gm.DayTimeRemaining,
                    };
                }
            }
            if ((scenario == "fps" || scenario == "speed") && rt.engine.t >= stopTick)
            {
                Check("fps_stop_tick", rt.engine.t == stopTick, "t=" + rt.engine.t);
                Time.timeScale = 0f;
                FinishAndQuit();
                return;
            }
            if (scenario == "savemid_write" && replayFixture && rt.engine.t < stopTick)
            {
                while (rt.engine.t < stopTick) rt.AdvanceRealtime(1.0);
                var f = typeof(GameManager).GetField("dayTimer", BindingFlags.Instance | BindingFlags.NonPublic);
                int dayTicks = (int)rt.engine.rules.day_seconds;
                if (f != null) f.SetValue(gm, gm.dayDuration - (stopTick - (gm.day - 1) * dayTicks));
            }
            if (replayFixture && !realFlow) ApplySetupIfNeeded();
            ApplyActionsAt(rt.engine, rt.engine.t);
            if (realFlow) rt.engine.EnsureComputed();
        }

        bool setupApplied;
        void ApplySetupIfNeeded()
        {
            if (setup == null || setupApplied || rt == null || rt.engine == null) return;
            setupApplied = true;
            var e = rt.engine;
            if (setup.ContainsKey("funds"))
            {
                e.funds = J.Num(setup, "funds");
                e.day_stats["start_funds"] = e.funds;
            }
            if (setup.ContainsKey("stock"))
            {
                e.stock = J.Num(setup, "stock");
                e.day_stats["start_stock"] = e.stock;
            }
            e.min_entry = e.MinEntryCost();
            e.EnsureComputed();
            if (rt != null) rt.SyncHud();
        }

        void DoSaveAtStop()
        {
            try
            {
                SaveManager.RequireIsolation();
                gm.SaveGameState();
                string path = SaveManager.GetSaveFilePath();
                bool exists = File.Exists(path);
                string copy = Path.Combine(outDir, "savegame_written.json");
                if (exists) File.Copy(path, copy, true);
                Check("save_written", exists, path);
                extra["save_path"] = path;
                extra["stop_tick"] = stopTick;
                extra["saved_day"] = gm.day;
                extra["saved_day_timer"] = gm.DayTimeRemaining;
                try
                {
                    var data = SaveManager.LoadGame();
                    bool hasR3 = data != null && !string.IsNullOrEmpty(data.economyR3State);
                    Check("save_has_r3_state", hasR3, data != null ? "day=" + data.day : "null");
                    if (hasR3)
                    {
                        var root = J.Obj(ER3Json.Parse(data.economyR3State));
                        var eng = J.Obj(root, "engine");
                        extra["saved_state_summary"] = new Dictionary<string, object>
                        {
                            ["r3_version"] = J.Int(root, "r3_version", 0),
                            ["map_hash"] = J.Str(root, "map_hash", ""),
                            ["day"] = J.Int(eng, "day", 0),
                            ["t"] = J.Int(eng, "t", 0),
                            ["funds"] = J.Num(eng, "funds"),
                            ["stock"] = J.Num(eng, "stock"),
                            ["buildings"] = J.Arr(eng, "buildings") != null ? J.Arr(eng, "buildings").Count : 0,
                            ["day_timer"] = J.Num(root, "day_timer"),
                            ["day_duration"] = J.Num(root, "day_duration"),
                        };
                    }
                }
                catch (Exception e) { Check("save_reload_check", false, e.Message); }
            }
            catch (Exception e)
            {
                Check("save_written", false, e.Message);
            }
            FinishAndQuit();
        }

        internal void RecordFinaleState()
        {
            var fm = FinaleManager.Instance;
            var rtSnap = new Dictionary<string, object>();
            if (fm != null)
            {
                rtSnap["total_buildings"] = fm.TotalBuildings;
                rtSnap["active_buildings"] = fm.activeBuildings != null ? fm.activeBuildings.Count : 0;
                rtSnap["active_monsters"] = fm.activeMonsters != null ? fm.activeMonsters.Count : 0;
                rtSnap["active_residents"] = fm.activeResidents != null ? fm.activeResidents.Count : 0;
                rtSnap["total_waves"] = fm.TotalWaves;
                rtSnap["current_wave"] = fm.CurrentWave;
                rtSnap["total_spawned"] = fm.TotalSpawned;
                rtSnap["monster_health"] = fm.currentMonsterHealth;
                rtSnap["monster_damage"] = fm.currentMonsterDamage;
            }
            rtSnap["day10_snapshot_written"] = rt != null && rt.day10Snapshot != null;
            extra["finale"] = rtSnap;
            Check("finale_started", gm != null && gm.day >= 10 && gm.CurrentState == GameState.Finale, gm != null ? "day=" + gm.day + " state=" + gm.CurrentState : "no-gm");
            Check("finale_day10_snapshot", rt != null && rt.day10Snapshot != null && rt.day10Snapshot.Count > 0, "");
        }

        internal void FinishAndQuit()
        {
            if (finished) return;
            finished = true;
            try { WriteResult(); }
            catch (Exception e) { Debug.LogError("[R3V] write result failed: " + e); }
            Debug.Log($"[R3V] finish scenario={scenario} fail={failCount} checks={checks.Count}");
            try { File.WriteAllText(Path.Combine(outDir, "exit_code.txt"), (failCount > 0 ? 1 : 0).ToString()); } catch { }
            allowQuit = true;
            Application.Quit(failCount > 0 ? 1 : 0);
        }

        void WriteResult()
        {
            var root = new Dictionary<string, object>();
            root["scenario"] = scenario;
            root["fixture"] = fixtureName;
            root["pass"] = checks.Count - failCount;
            root["fail"] = failCount;
            root["checks"] = checks;
            root["extra"] = extra;
            root["elapsed_seconds"] = Time.realtimeSinceStartup - startRealtime;
            var e = rt != null ? rt.engine : null;
            if (e != null)
            {
                root["engine"] = new Dictionary<string, object>
                {
                    ["day"] = e.day, ["t"] = e.t, ["funds"] = e.funds, ["stock"] = e.stock,
                    ["pop"] = e.TotalPop(), ["buildings"] = e.buildings.Count,
                    ["cap"] = e.cap, ["ng"] = e.ng, ["map_hash"] = e.map.terrainHash,
                };
                root["tick_log"] = e.tick_log ?? new List<double[]>();
                root["daily"] = e.daily;
                root["state"] = e.ExportState();
                int fullT = (int)e.rules.days * (int)e.rules.day_seconds;
                if (e.t >= fullT)
                    root["summary"] = e.summary_data ?? e.FinalizeGame();
                if (rt.day10Snapshot != null) root["day10_snapshot"] = rt.day10Snapshot;
                if (rt.panel != null)
                {
                    root["panel_summary"] = rt.panel.SummaryText;
                    root["panel_detail"] = rt.panel.DetailText;
                    root["panel_uid"] = rt.panel.DetailUid;
                }
            }
            root["notice"] = rt != null ? rt.lastNotice : "";
            root["map_mismatches"] = rt != null ? rt.mapMismatches : -1;
            root["save_root"] = SaveManager.IsIsolated ? "isolated" : "NOT-ISOLATED";
            string path = Path.Combine(outDir, "result_" + scenario + ".json");
            File.WriteAllText(path, ER3Json.Write(root, false), new UTF8Encoding(false));
            Debug.Log("[R3V] result -> " + path);
        }

        // ------------------------------------------------------------------ helpers for coroutines

        internal IEnumerator WaitFor(Func<bool> cond, float timeoutRealtime)
        {
            float t0 = Time.unscaledTime;
            while (!cond() && Time.unscaledTime - t0 < timeoutRealtime) yield return null;
        }

        internal IEnumerator WaitRealtime(float seconds)
        {
            float t0 = Time.unscaledTime;
            while (Time.unscaledTime - t0 < seconds) yield return null;
        }

        internal IEnumerator Shot(string name)
        {
            Directory.CreateDirectory(shotDir);
            string path = Path.Combine(shotDir, name + ".png");
            if (File.Exists(path)) File.Delete(path);
            ScreenCapture.CaptureScreenshot(path);
            float t0 = Time.unscaledTime;
            long lastLen = -1;
            while (Time.unscaledTime - t0 < 4f)
            {
                if (File.Exists(path))
                {
                    long len = new FileInfo(path).Length;
                    if (len > 2000 && len == lastLen) break;
                    lastLen = len;
                }
                yield return null;
            }
            yield return null;
            bool ok = File.Exists(path) && new FileInfo(path).Length > 2000;
            shotsTaken++;
            Check("shot_" + name, ok, path);
        }

        // ------------------------------------------------------------------ behavior scenario

        IEnumerator RunBehavior()
        {
            yield return WaitFor(() => rt != null && rt.engine != null && gm != null && gm.CurrentState == GameState.Normal, 20);
            if (rt == null || rt.engine == null) { Check("engine_ready", false); FinishAndQuit(); yield break; }
            var e = rt.engine;
            Check("new_game_defaults", gm.day == 1 && Math.Abs(e.funds - 800) < 1e-6 && Math.Abs(e.stock - 120) < 1e-6
                && e.buildings.Count == 1 && e.buildings[0].bid == "fountain" && e.TotalPop() == 0,
                $"day={gm.day} funds={e.funds} stock={e.stock} b={e.buildings.Count}");
            Check("map_hash_real", e.map.terrainHash == "0ea767c63fd0" && rt.mapMismatches == 0, $"hash={e.map.terrainHash} mism={rt.mapMismatches}");
            targetScale = 1f; Time.timeScale = 1f;
            int tStart = e.t;
            yield return WaitFor(() => e.t >= tStart + 2, 10);
            Check("normal_ticks", e.t >= tStart + 2, "t=" + e.t);

            int t0 = e.t; float rem0 = gm.DayTimeRemaining;
            var roadData = FindR3Data("road", false);
            gm.RequestEnterBuildMode(roadData);
            Check("entered_build_mode", gm.CurrentState == GameState.Building && bm != null && bm.SelectedBuilding == roadData, "");
            yield return WaitRealtime(1.5f);
            Check("build_mode_pauses_engine", e.t == t0 && Mathf.Abs(gm.DayTimeRemaining - rem0) < 0.05f, $"t={e.t}/{t0} timer={gm.DayTimeRemaining:0.###}/{rem0:0.###}");
            gm.RequestEnterNormalMode();
            yield return WaitFor(() => e.t > t0 + 1, 10);
            Check("normal_resumes", e.t > t0 + 1, "t=" + e.t);

            targetScale = 0f; Time.timeScale = 0f;
            yield return null; yield return null;
            int t1 = e.t; float rem1 = gm.DayTimeRemaining;
            yield return WaitRealtime(1.2f);
            Check("timescale0_pauses", e.t == t1 && Mathf.Abs(gm.DayTimeRemaining - rem1) < 0.01f, $"t={e.t}/{t1} timer={gm.DayTimeRemaining:0.###}/{rem1:0.###}");

            targetScale = 1f; Time.timeScale = 1f;
            yield return WaitFor(() => e.t > t1, 10);
            Check("timescale_resume", e.t > t1, "t=" + e.t);

            int t2 = e.t; float realA = Time.unscaledTime;
            targetScale = 2f; Time.timeScale = 2f;
            yield return WaitRealtime(2.4f);
            float realB = Time.unscaledTime;
            int ticksAt2 = e.t - t2;
            targetScale = 1f; Time.timeScale = 1f;
            Check("timescale2_accelerates", ticksAt2 >= Math.Max(2, (int)Math.Floor((realB - realA) * 1.2f)),
                $"ticks={ticksAt2} real={realB - realA:0.00}s");
            extra["behavior"] = new Dictionary<string, object>
            {
                ["ticks_at_scale2"] = ticksAt2, ["real_at_scale2"] = realB - realA,
                ["timer_after_buildmode"] = rem0, ["timer_frozen"] = rem1,
            };
            FinishAndQuit();
        }

        // ------------------------------------------------------------------ prologue / menu scenario (in other partial file)

        IEnumerator RunLoadFallback() { yield return RunLoadFallbackImpl(); }
        IEnumerator RunUiCheck() { yield return RunUiCheckImpl(); }
        IEnumerator RunPerf() { yield return RunPerfImpl(); }
        IEnumerator RunVideo() { yield return RunVideoImpl(); }
        IEnumerator RunPrologue() { yield return RunPrologueImpl(); }
        IEnumerator RunRealFlowExtras() { yield return RunRealFlowExtrasImpl(); }
    }
}
