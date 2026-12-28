using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Unity.Profiling;
using UnityEngine;
using D10 = Day10;

namespace Day10R7
{
    // Owns the fixed-step Day10 simulation for one battle. The view layer never computes damage or outcomes.
    public class R7BattleController : MonoBehaviour
    {
        public static R7BattleController Instance { get; private set; }
        public static Action<R7BattleController> Finished;

        public D10.DestroySimulation sim;
        public D10.Snapshot snap;
        public D10.Day10Config cfg;
        public string snapshotDescriptor = "";
        public string snapshotSourceId = "";
        public Dictionary<string, object> snapshotStats;
        public R7BattleWorld world;
        public R7Hud hud;
        public R7DebugOverlay debug;
        public R7OpeningDirector opening;
        public R9CameraDirector cameraDirector;
        bool camLocked;
        bool camFix;
        Vector3 camFixPos;
        float camFixSize;
        public bool openingRequested;
        public bool paused;
        public float speed = 1f;
        public bool autoPauseEnabled = true;
        public bool suspendPerf;
        public bool finished;
        public bool initialized;
        public float initMs;
        public double endSimTime;
        public float battleRealSeconds;
        public int eventsSeen;
        public R7BattleSummary summary;
        public Dictionary<string, object> report = new Dictionary<string, object>();

        private int eventCursor;
        private double accum;
        private bool finalizing;
        private float endingDelay;
        private double endViewTime;
        private float frameAccum;
        private int frameCount;
        private float maxFrameMs;
        private readonly List<float> frameMs = new List<float>();
        private readonly List<float> rawFrameMs = new List<float>();
        private readonly List<Dictionary<string, object>> perfSpikes = new List<Dictionary<string, object>>();
        private readonly List<Dictionary<string, object>> perfFirstFrames = new List<Dictionary<string, object>>();
        private float perfRealT0;
        private int perfFrameIndex;
        private Dictionary<string, object> perfPrevSections;
        private int gc0, gc1, gc2;
        private long memStart;
        private ProfilerRecorder drawRec, batchRec, setpassRec, triRec;
        private int renderFrames;
        private long drawSum, drawMax, batchSum, batchMax, setpassSum, setpassMax, triSum, triMax;
        private float fpsWindowTime;
        private int fpsWindowFrames;
        public float fpsCurrent;
        public float frameMsCurrent;
        private GameObject prepCover;
        private float prepStartT;
        private Dictionary<string, object> prepReport = new Dictionary<string, object>();
        private float[] visSeconds, visMinX, visMaxX, visMinY, visMaxY;
        private bool[] visDestroyed;
        private readonly List<int> visPendingDestroyed = new List<int>();
        private bool visReady;
        private double visLastNow;

        void OnDestroy()
        {
            if (prepCover != null) Destroy(prepCover);
            drawRec.Dispose(); batchRec.Dispose(); setpassRec.Dispose(); triRec.Dispose();
            if (Instance == this) Instance = null;
        }

        void CreatePrepCover()
        {
            prepCover = new GameObject("[R7PrepCover]");
            Canvas canvas = prepCover.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 65;
            UnityEngine.UI.Image img = new GameObject("Black").AddComponent<UnityEngine.UI.Image>();
            img.transform.SetParent(prepCover.transform, false);
            img.color = Color.black;
            img.raycastTarget = false;
            RectTransform rt = img.rectTransform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        }

        public void Initialize(D10.Snapshot snapshot, D10.Day10Config config, string descriptor,
            Dictionary<string, object> stats, bool autoPause)
        {
            prepStartT = Time.realtimeSinceStartup;
            snap = snapshot;
            cfg = config;
            snapshotDescriptor = descriptor ?? "";
            snapshotStats = stats ?? new Dictionary<string, object>();
            snapshotSourceId = snap != null ? snap.id : "";
            autoPauseEnabled = autoPause;
            speed = R7Day10Mode.InitialSpeed;
            sim = new D10.DestroySimulation(snap, cfg);
            eventCursor = 0;
            accum = 0;
            CreatePrepCover();
            StartCoroutine(InitRoutine());
        }

        // R11.7: 先让黑幕渲染一帧，再把重负载搭景与预热放到黑幕后面，避免首战卡顿。
        System.Collections.IEnumerator InitRoutine()
        {
            yield return null;
            var swBuild = System.Diagnostics.Stopwatch.StartNew();
            world = gameObject.AddComponent<R7BattleWorld>();
            world.Initialize(this, snap, sim, cfg);
            InitCameraVisibility();
            hud = gameObject.AddComponent<R7Hud>();
            hud.Initialize(this);
            cameraDirector = gameObject.AddComponent<R9CameraDirector>();
            cameraDirector.Initialize(this);
            camLocked = R7Day10Mode.HasArg("-r7nocam");
            if (camLocked) cameraDirector.enabled = false;
            string camArg = R7Day10Mode.ArgValue("-r7cam");
            if (!string.IsNullOrEmpty(camArg))
            {
                string[] cp = camArg.Split(',');
                if (cp.Length >= 3
                    && float.TryParse(cp[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float cgx)
                    && float.TryParse(cp[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float cgy)
                    && float.TryParse(cp[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float csz))
                {
                    camFix = true; camFixPos = world.CellToWorld(cgx, cgy); camFixSize = csz; camLocked = true;
                    cameraDirector.enabled = false;
                    Camera mc = Camera.main;
                    if (mc != null) { CameraController mcc = mc.GetComponent<CameraController>(); if (mcc != null) mcc.enabled = false; }
                }
            }
            hud.OnResumeAuto = () => { if (cameraDirector != null) cameraDirector.ResumeAuto(); };
            hud.OnToggleShake = () => { if (cameraDirector != null) cameraDirector.ToggleShake(); };
            if (openingRequested)
            {
                opening = gameObject.AddComponent<R7OpeningDirector>();
                opening.Initialize(this);
            }
            if (R7DebugOverlay.ShouldCreate())
            {
                debug = gameObject.AddComponent<R7DebugOverlay>();
                debug.Initialize(this, snap, sim);
            }
            if (!openingRequested) StartMarchBattle();
            DrainEvents();
            initMs = (float)swBuild.Elapsed.TotalMilliseconds;
            yield return null;
            int warmFrames = 1;
            float maxWarmMs = 0f;
            int pumped = 0;
            int maxWarm = openingRequested ? 2 : 12;
            for (int i = 0; i < maxWarm && world != null; i++)
            {
                float f0 = Time.realtimeSinceStartup;
                yield return null;
                float dt = (Time.realtimeSinceStartup - f0) * 1000f;
                if (dt > maxWarmMs) maxWarmMs = dt;
                warmFrames++;
                if (openingRequested) continue;
                int n = world.PrewarmStep();
                pumped += n;
                if (WorldPrewarmDone(n)) break;
            }
            if (prepCover != null) { Destroy(prepCover); prepCover = null; }
            perfRealT0 = Time.realtimeSinceStartup;
            perfSpikes.Clear(); perfFirstFrames.Clear(); rawFrameMs.Clear();
            perfFrameIndex = 0; perfPrevSections = null;
            gc0 = GC.CollectionCount(0); gc1 = GC.CollectionCount(1); gc2 = GC.CollectionCount(2);
            memStart = GC.GetTotalMemory(false);
            drawRec = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            batchRec = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
            setpassRec = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            triRec = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            prepReport = new Dictionary<string, object>
            {
                ["cover_ms"] = Math.Round((perfRealT0 - prepStartT) * 1000.0, 1),
                ["build_ms"] = Math.Round((double)initMs, 1),
                ["warm_frames"] = warmFrames,
                ["warm_max_ms"] = Math.Round((double)maxWarmMs, 1),
                ["prewarm_uploads"] = pumped,
            };
            Instance = this;
            initialized = true;
            Debug.Log("[R7] battle init ms=" + Math.Round(initMs, 1) + " prep=" + D10.Json.Write(prepReport, false));
        }

        bool WorldPrewarmDone(int pumped)
        {
            return pumped == 0 && world != null && world.PrewarmPending == 0;
        }

        void InitCameraVisibility()
        {
            visReady = false;
            if (snap == null || snap.buildings == null || world == null) return;
            int n = snap.buildings.Count;
            visSeconds = new float[n]; visDestroyed = new bool[n];
            visMinX = new float[n]; visMaxX = new float[n]; visMinY = new float[n]; visMaxY = new float[n];
            for (int i = 0; i < n; i++)
            {
                D10.SnapshotBuilding b = snap.buildings[i];
                Vector3 a = world.CellToWorld(b.x, b.y), c = world.CellToWorld(b.x + b.w, b.y + b.h);
                visMinX[i] = Mathf.Min(a.x, c.x); visMaxX[i] = Mathf.Max(a.x, c.x);
                visMinY[i] = Mathf.Min(a.y, c.y); visMaxY[i] = Mathf.Max(a.y, c.y);
            }
            visLastNow = sim != null ? sim.now : 0;
            visReady = true;
        }

        void TrackCameraVisibility()
        {
            if (!visReady || snap == null || world == null || sim == null) return;
            Camera c = Camera.main;
            if (c == null || !c.orthographic) return;
            float hh = c.orthographicSize, hw = hh * c.aspect;
            Vector3 cp = c.transform.position;
            float vx0 = cp.x - hw, vx1 = cp.x + hw, vy0 = cp.y - hh, vy1 = cp.y + hh;
            if (visPendingDestroyed.Count > 0)
            {
                for (int k = 0; k < visPendingDestroyed.Count; k++)
                {
                    int bi = visPendingDestroyed[k];
                    if (bi >= 0 && bi < visMaxX.Length && visMaxX[bi] >= vx0 && visMinX[bi] <= vx1 && visMaxY[bi] >= vy0 && visMinY[bi] <= vy1)
                        visDestroyed[bi] = true;
                }
                visPendingDestroyed.Clear();
            }
            double now = sim.now;
            double dt = now - visLastNow;
            visLastNow = now;
            if (dt <= 0 || paused || finished || OpeningActive) return;
            if (dt > 0.5) dt = 0.5;
            int len = Mathf.Min(snap.buildings.Count, visMaxX.Length);
            for (int i = 0; i < len; i++)
            {
                D10.SnapshotBuilding b = snap.buildings[i];
                if (b.kind == D10.BuildingKind.Road || b.kind == D10.BuildingKind.Decoration) continue;
                if (sim.bAlive != null && i < sim.bAlive.Length && !sim.bAlive[i]) continue;
                if (visMaxX[i] >= vx0 && visMinX[i] <= vx1 && visMaxY[i] >= vy0 && visMinY[i] <= vy1) visSeconds[i] += (float)dt;
            }
        }

        public void SetPaused(bool p)
        {
            if (finished) return;
            if (p && opening != null && opening.Active) return;
            paused = p;
            if (hud != null) hud.OnPauseChanged(p);
        }

        bool OpeningActive => opening != null && opening.Active;

        // R10: formal battle origin; idempotent, drains staged resident spawn events.
        public void StartMarchBattle()
        {
            if (sim == null || !sim.d.IsMarch || sim.battleStarted) return;
            sim.BeginBattle();
            DrainEvents();
        }

        // R7.2 black-screen prewarm: advances only the real spawn lead-in and stops before any damage.
        public int AdvanceSimForOpening(double targetNow, out int spawnedWave1, out int damageEvents)
        {
            spawnedWave1 = 0; damageEvents = 0;
            if (sim == null) return 0;
            int before = eventsSeen;
            while (!sim.ended && sim.now + 1e-9 < targetNow)
            {
                int cur = sim.events.Count;
                sim.AdvanceOneTick();
                bool stop = false;
                for (int i = cur; i < sim.events.Count; i++)
                {
                    Dictionary<string, object> e = sim.events[i];
                    string ty = D10.Json.Str(e, "type", "");
                    if (ty == "spawn" && D10.Json.Int(e, "wave", 0) == 1) spawnedWave1++;
                    else if (ty == "building_hit" || ty == "building_destroyed" || ty == "ocean_heart_destroyed")
                    {
                        damageEvents++; stop = true;
                    }
                }
                DrainEvents();
                if (stop) break;
            }
            return eventsSeen - before;
        }

        public void InspectDrainEvents() { DrainEvents(); }

        public void TogglePause() { SetPaused(!paused); }

        public void SetSpeed(float s)
        {
            speed = Mathf.Clamp(s, 0.25f, 4f);
            if (hud != null) hud.OnSpeedChanged(speed);
        }

        void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus && autoPauseEnabled && initialized && !finished && !finalizing && !paused && !OpeningActive) SetPaused(true);
        }

        void LateUpdate()
        {
            if (!camFix || !initialized) return;
            Camera c = Camera.main;
            if (c == null) return;
            c.transform.position = new Vector3(camFixPos.x, camFixPos.y, -10f);
            c.orthographicSize = camFixSize;
        }

        void Update()
        {
            float udt = Time.unscaledDeltaTime;
            frameMsCurrent = udt * 1000f;
            fpsWindowTime += udt; fpsWindowFrames++;
            if (fpsWindowTime >= 0.5f)
            {
                fpsCurrent = fpsWindowFrames / fpsWindowTime;
                fpsWindowTime = 0f; fpsWindowFrames = 0;
            }
            if (!initialized) return;
            if (OpeningActive) opening.Tick(udt);
            bool openingNow = OpeningActive;
            float oscale = openingNow ? opening.SimScale : 1f;
            if (!finished && !finalizing)
            {
                if (!suspendPerf)
                {
                    float msRaw = udt * 1000f;
                    rawFrameMs.Add(msRaw);
                    var ent = new Dictionary<string, object>
                    {
                        ["frame"] = perfFrameIndex,
                        ["real_s"] = Math.Round(Time.realtimeSinceStartup - perfRealT0, 3),
                        ["ms"] = Math.Round((double)msRaw, 2),
                        ["sim"] = Math.Round(sim != null ? sim.now : 0, 2),
                        ["views"] = world != null ? world.ActiveResidentViews : 0,
                        ["fx"] = world != null ? world.ActiveFxCount : 0,
                        ["collapsing"] = world != null ? world.ActiveCollapseCount : 0,
                        ["art01_tex"] = world != null ? world.Art01LoadedTextures : 0,
                        ["art03_tex"] = world != null && world.collapseSeq != null ? world.collapseSeq.LoadedTextures : 0,
                    };
                    if (perfPrevSections != null) foreach (var kv in perfPrevSections) ent[kv.Key] = kv.Value;
                    if (msRaw > 100f)
                    {
                        perfSpikes.Add(ent);
                        Debug.Log("[R7Perf] spike ms=" + Math.Round((double)msRaw, 1) + " sim=" + Math.Round(sim != null ? sim.now : 0, 2)
                            + " views=" + (world != null ? world.ActiveResidentViews : 0) + " fx=" + (world != null ? world.ActiveFxCount : 0)
                            + " sections=" + (perfPrevSections != null ? D10.Json.Write(perfPrevSections, false) : "{}"));
                    }
                    if (perfFrameIndex < 8) perfFirstFrames.Add(ent);
                    perfFrameIndex++;
                    frameMs.Add(Mathf.Min(udt * 1000f, 500f));
                    if (udt * 1000f > maxFrameMs) maxFrameMs = udt * 1000f;
                    frameAccum += udt; frameCount++;
                    if (drawRec.Valid)
                    {
                        long dv = drawRec.LastValue, bv = batchRec.Valid ? batchRec.LastValue : 0;
                        long pv = setpassRec.Valid ? setpassRec.LastValue : 0, tv = triRec.Valid ? triRec.LastValue : 0;
                        renderFrames++;
                        drawSum += dv; if (dv > drawMax) drawMax = dv;
                        batchSum += bv; if (bv > batchMax) batchMax = bv;
                        setpassSum += pv; if (pv > setpassMax) setpassMax = pv;
                        triSum += tv; if (tv > triMax) triMax = tv;
                    }
                }
                battleRealSeconds += udt;
            }
            if (autoPauseEnabled && !openingNow && !finished && !finalizing && !paused && !Application.isFocused)
                SetPaused(true);
            if (!finished && !finalizing && !paused && !openingNow)
            {
                if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.P)) TogglePause();
                else if (Input.GetKeyDown(KeyCode.Alpha1)) SetSpeed(1f);
                else if (Input.GetKeyDown(KeyCode.Alpha2)) SetSpeed(2f);
                else if (Input.GetKeyDown(KeyCode.Alpha3)) SetSpeed(3f);
            }
            if (finalizing && !finished)
            {
                endingDelay -= udt;
                endViewTime += udt * speed;
                world.Tick(endViewTime, sim.now, true, speed, eventsSeen);
                hud.Tick();
                if (cameraDirector != null && !camLocked) cameraDirector.Tick();
                TrackCameraVisibility();
                if (debug != null) debug.Tick();
                if (endingDelay <= 0f) CompleteFinish();
                return;
            }
            if (finished) return;
            long pT0 = System.Diagnostics.Stopwatch.GetTimestamp();
            double viewTime = sim.now;
            int stepsRun = 0;
            if (!paused && !sim.ended)
            {
                accum += Mathf.Min(udt, 0.1f) * speed * oscale;
                long steps = (long)Math.Floor(accum / sim.dt + 1e-9);
                if (steps > 0)
                {
                    accum -= steps * sim.dt;
                    if (accum < 0) accum = 0;
                    for (long si = 0; si < steps && !sim.ended; si++) { sim.AdvanceOneTick(); stepsRun++; }
                    DrainEvents();
                }
                viewTime = sim.now;
            }
            long pT1 = System.Diagnostics.Stopwatch.GetTimestamp();
            if (sim.ended && !finalizing) BeginFinalize();
            world.Tick(viewTime, sim.now, !paused && !sim.ended, paused ? 0f : speed * oscale, eventsSeen);
            long pT2 = System.Diagnostics.Stopwatch.GetTimestamp();
            hud.Tick();
            long pT3 = System.Diagnostics.Stopwatch.GetTimestamp();
            if (cameraDirector != null && !camLocked) cameraDirector.Tick();
            long pT4 = System.Diagnostics.Stopwatch.GetTimestamp();
            if (debug != null) debug.Tick();
            long pT5 = System.Diagnostics.Stopwatch.GetTimestamp();
            perfPrevSections = new Dictionary<string, object>
            {
                ["steps"] = stepsRun,
                ["paused"] = paused,
                ["sim_ms"] = Math.Round((pT1 - pT0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency, 2),
                ["world_ms"] = Math.Round((pT2 - pT1) * 1000.0 / System.Diagnostics.Stopwatch.Frequency, 2),
                ["hud_ms"] = Math.Round((pT3 - pT2) * 1000.0 / System.Diagnostics.Stopwatch.Frequency, 2),
                ["cam_ms"] = Math.Round((pT4 - pT3) * 1000.0 / System.Diagnostics.Stopwatch.Frequency, 2),
                ["debug_ms"] = Math.Round((pT5 - pT4) * 1000.0 / System.Diagnostics.Stopwatch.Frequency, 2),
            };
            TrackCameraVisibility();
        }

        void DrainEvents()
        {
            while (eventCursor < sim.events.Count)
            {
                Dictionary<string, object> e = sim.events[eventCursor++];
                eventsSeen++;
                try
                {
                    string ety = D10.Json.Str(e, "type", "");
                    if (ety == "building_destroyed" || ety == "ocean_heart_destroyed")
                    {
                        int dbi = D10.Json.Int(e, "building", -1);
                        if (dbi >= 0) visPendingDestroyed.Add(dbi);
                    }
                    world.HandleEvent(e);
                    hud.HandleEvent(e);
                    if (opening != null) opening.HandleEvent(e);
                    if (cameraDirector != null && !camLocked && D10.Json.Str(e, "type", "") == "building_destroyed")
                        cameraDirector.OnBuildingDestroyedEvent(D10.Json.Int(e, "building", -1));
                    if (debug != null) debug.HandleEvent(e);
                }
                catch (Exception ex)
                {
                    Debug.LogError("[R7] event handler error type=" + (e.ContainsKey("type") ? e["type"] : "?") + " " + ex);
                }
            }
        }

        void BeginFinalize()
        {
            finalizing = true;
            if (opening != null) opening.ForceEnd();
            endingDelay = 1.0f;
            endViewTime = sim.now;
            endSimTime = sim.now;
            if (world != null)
            {
                float remain = world.RemainingCollapseSeconds(endViewTime);
                if (remain > 0f) endingDelay = Mathf.Max(endingDelay, remain / Mathf.Max(0.25f, speed) + 0.05f);
            }
            try
            {
                if (!sim.finalized) sim.FinalizeResult();
                summary = sim.summary != null ? new R7BattleSummary(sim.summary) : null;
            }
            catch (Exception ex) { Debug.LogError("[R7] finalize failed: " + ex); }
            BuildReport();
            if (AudioManager.Instance != null) { AudioManager.StopHeartbeat(); AudioManager.SetHeartbeatIntensity(0f); }
            if (world != null) world.OnSimulationEnded();
            if (hud != null) hud.OnSimulationEnded();
            WriteOutputs();
        }

        void CompleteFinish()
        {
            if (finished) return;
            finished = true;
            try { Finished?.Invoke(this); } catch (Exception ex) { Debug.LogError("[R7] finish callback error: " + ex); }
        }

        public float Percentile(List<float> src, float q)
        {
            if (src == null || src.Count == 0) return 0f;
            var copy = new List<float>(src);
            copy.Sort();
            int idx = Mathf.Clamp((int)(copy.Count * q), 0, copy.Count - 1);
            return copy[idx];
        }

        void BuildReport()
        {
            report = new Dictionary<string, object>
            {
                ["schema"] = "r7-unity-battle-report-2",
                ["battleMode"] = sim != null && sim.d != null && sim.d.IsMarch ? "march" : "destroy",
                ["fountainHp"] = sim != null ? Math.Round(sim.fountainHp, 2) : 0.0,
                ["fountainMaxHp"] = sim != null ? Math.Round(sim.fountainMaxHp, 2) : 0.0,
                ["fountainStage"] = sim != null ? sim.fountainStage : "",
                ["fountainDestroyed"] = sim != null && sim.fountainDestroyed,
                ["fountainAttackersMax"] = sim != null ? sim.maxFountainAttackersSeen : 0,
                ["provokes"] = sim != null ? sim.provokes : 0,
                ["angerRaids"] = sim != null ? sim.angerRaids : 0,
                ["raidStarts"] = sim != null ? sim.raidStarts : 0,
                ["wardedBuildings"] = WardedAlive(sim),
                ["dawnSeconds"] = sim != null && sim.d != null ? sim.d.dawnSeconds : 0.0,
                ["snapshot_id"] = snapshotSourceId,
                ["snapshot_descriptor"] = snapshotDescriptor,
                ["seed"] = cfg.seed,
                ["ending_scheme"] = "a4_destroy",
                ["ending_ngplus"] = cfg.endingNgPlus,
                ["outcome"] = summary != null ? summary.outcome : "none",
                ["ending"] = summary != null ? summary.ending : "none",
                ["rawOutcome"] = summary != null ? summary.rawOutcome : sim.outcome,
                ["rawEnding"] = summary != null ? summary.rawEnding : sim.ending,
                ["outcomeReason"] = summary != null ? summary.outcomeReason : sim.outcomeReason,
                ["durationSeconds"] = summary != null ? summary.durationSeconds : sim.now,
                ["invalid"] = sim.invalidLayout,
                ["invalidReasons"] = new List<object>(sim.invalidReasons.ConvertAll(x => (object)x)),
                ["populationTotal"] = sim.populationRequested,
                ["populationAllocated"] = sim.populationAllocated,
                ["populationUnassigned"] = sim.populationUnassigned,
                ["populationBasis"] = sim.populationBasis,
                ["residentsTotal"] = summary != null ? summary.residentsTotal : sim.monsters.Count,
                ["reachableResidents"] = summary != null ? summary.reachableResidents : 0,
                ["strandedResidents"] = summary != null ? summary.strandedResidents : 0,
                ["strandedDuringBattle"] = summary != null ? summary.strandedDuringBattle : 0,
                ["rescued"] = summary != null ? summary.rescued : 0,
                ["dissipated"] = summary != null ? summary.dissipated : 0,
                ["attacksLanded"] = summary != null ? summary.attacksLanded : 0,
                ["damageDealt"] = summary != null ? summary.damageDealt : 0,
                ["buildingsTotal"] = summary != null ? summary.buildingsTotal : 0,
                ["buildingsDestroyed"] = summary != null ? summary.buildingsDestroyed : 0,
                ["buildingsSurvived"] = summary != null ? summary.buildingsSurvived : 0,
                ["residencesTotal"] = summary != null ? summary.residencesTotal : 0,
                ["residencesDestroyed"] = summary != null ? summary.residencesDestroyed : 0,
                ["shopsTotal"] = summary != null ? summary.shopsTotal : 0,
                ["shopsDestroyed"] = summary != null ? summary.shopsDestroyed : 0,
                ["heartBuilt"] = summary != null && summary.heartBuilt,
                ["heartAlive"] = summary != null && summary.heartAlive,
                ["heartDestroyed"] = summary != null && summary.heartDestroyed,
                ["heartHp"] = summary != null && summary.data.ContainsKey("heartHp") ? summary.data["heartHp"] : null,
                ["waveCount"] = summary != null ? summary.waveCount : (sim.waves != null ? sim.waves.Length : 0),
                ["kiraCasts"] = sim.kiraCasts,
                ["kiraRescued"] = sim.kiraRescued,
                ["kiraAllowed"] = R7Day10Flow.KiraAllowed,
                ["r72_opening"] = opening != null ? opening.Report() : null,
                ["events"] = sim.events.Count,
                ["warnings"] = new List<object>(sim.warnings.ConvertAll(x => (object)x)),
                ["layoutWarnings"] = new List<object>(sim.L != null ? sim.L.warnings.ConvertAll(x => (object)x) : new List<object>()),
                ["blockedHouses"] = new List<object>(sim.blockedHousesInfo.ConvertAll(x => (object)x)),
                ["stallCounts"] = DictToObj(sim.stallCounts),
                ["anomalies"] = summary != null ? new List<object>(summary.anomalies.ConvertAll(x => (object)x)) : new List<object>(),
                ["perCategory"] = summary != null && summary.data.ContainsKey("perCategory") ? summary.data["perCategory"] : null,
                ["perDecoShop"] = summary != null && summary.data.ContainsKey("perDecoShop") ? summary.data["perDecoShop"] : null,
                ["art01"] = world != null ? world.Art01Report() : null,
                ["art03"] = world != null ? world.CollapseReport() : null,
                ["camera_visibility"] = world != null && visReady ? world.CameraVisibilityReport(visSeconds, visDestroyed) : null,
                ["r9_lighting"] = world != null ? world.BattleLightingReport() : null,
                ["r9_camera"] = cameraDirector != null ? cameraDirector.Report() : null,
                ["realSeconds"] = Math.Round(battleRealSeconds, 2),
                ["speed_at_end"] = speed,
                ["prep"] = prepReport,
                ["perf"] = new Dictionary<string, object>
                {
                    ["frames"] = frameMs.Count,
                    ["avg_ms"] = frameCount > 0 ? Math.Round(frameAccum / frameCount * 1000.0, 2) : 0,
                    ["p95_ms"] = Math.Round(Percentile(frameMs, 0.95f), 2),
                    ["p99_ms"] = Math.Round(Percentile(frameMs, 0.99f), 2),
                    ["max_ms"] = Math.Round(maxFrameMs, 2),
                    ["over_33ms"] = CountOver(frameMs, 33f),
                    ["gc0"] = GC.CollectionCount(0) - gc0,
                    ["gc1"] = GC.CollectionCount(1) - gc1,
                    ["gc2"] = GC.CollectionCount(2) - gc2,
                    ["managed_delta_kb"] = (GC.GetTotalMemory(false) - memStart) / 1024,
                    ["init_ms"] = Math.Round(initMs, 1),
                    ["ws_mb"] = MemoryMb(),
                    ["render_profiler_valid"] = drawRec.Valid,
                    ["render_frames"] = renderFrames,
                    ["draw_calls_avg"] = renderFrames > 0 ? Math.Round((double)drawSum / renderFrames, 1) : null,
                    ["draw_calls_max"] = renderFrames > 0 ? drawMax : (long?)null,
                    ["batches_avg"] = renderFrames > 0 ? Math.Round((double)batchSum / renderFrames, 1) : null,
                    ["batches_max"] = renderFrames > 0 ? batchMax : (long?)null,
                    ["setpass_avg"] = renderFrames > 0 ? Math.Round((double)setpassSum / renderFrames, 1) : null,
                    ["setpass_max"] = renderFrames > 0 ? setpassMax : (long?)null,
                    ["triangles_avg"] = renderFrames > 0 ? Math.Round((double)triSum / renderFrames, 1) : null,
                    ["triangles_max"] = renderFrames > 0 ? triMax : (long?)null,
                    ["sprites_loaded"] = world != null && world.art != null ? world.art.LoadedSprites : 0,
                    ["textures_loaded"] = world != null && world.art != null ? world.art.LoadedTextures : 0,
                    ["texture_est_mb"] = world != null && world.art != null ? Math.Round(world.art.LoadedTextureBytes / 1048576.0, 1) : 0,
                    ["art01_sprites_loaded"] = world != null ? world.Art01LoadedSprites : 0,
                    ["art01_textures_loaded"] = world != null ? world.Art01LoadedTextures : 0,
                    ["art01_texture_est_mb"] = world != null ? Math.Round(world.Art01TextureBytes / 1048576.0, 1) : 0,
                    ["art03_textures_loaded"] = world != null && world.collapseSeq != null ? world.collapseSeq.LoadedTextures : 0,
                    ["art03_texture_est_mb"] = world != null && world.collapseSeq != null ? Math.Round(world.collapseSeq.LoadedTextureBytes / 1048576.0, 2) : 0,
                    ["art03_peak_textures"] = world != null && world.collapseSeq != null ? world.collapseSeq.PeakTextures : 0,
                    ["art03_peak_texture_mb"] = world != null && world.collapseSeq != null ? Math.Round(world.collapseSeq.PeakTextureBytes / 1048576.0, 2) : 0,
                    ["raw_frames"] = rawFrameMs.Count,
                    ["p50_ms"] = rawFrameMs.Count > 0 ? Math.Round(Percentile(rawFrameMs, 0.5f), 2) : 0,
                    ["raw_p95_ms"] = rawFrameMs.Count > 0 ? Math.Round(Percentile(rawFrameMs, 0.95f), 2) : 0,
                    ["raw_p99_ms"] = rawFrameMs.Count > 0 ? Math.Round(Percentile(rawFrameMs, 0.99f), 2) : 0,
                    ["raw_p999_ms"] = rawFrameMs.Count > 0 ? Math.Round(Percentile(rawFrameMs, 0.999f), 2) : 0,
                    ["raw_max_ms"] = rawFrameMs.Count > 0 ? Math.Round((double)maxFrameMs, 2) : 0,
                    ["over_16_67ms"] = CountOver(rawFrameMs, 16.67f),
                    ["over_33_33ms"] = CountOver(rawFrameMs, 33.33f),
                    ["over_50ms"] = CountOver(rawFrameMs, 50f),
                    ["over_100ms"] = CountOver(rawFrameMs, 100f),
                    ["over_500ms"] = CountOver(rawFrameMs, 500f),
                    ["spikes_gt100"] = perfSpikes,
                    ["first_frames"] = perfFirstFrames,
                },
                ["snapshot_stats"] = snapshotStats
            };
        }

        static int WardedAlive(D10.DestroySimulation s)
        {
            if (s == null || s.bWardMult == null || s.bAlive == null) return 0;
            int n = 0;
            int len = Mathf.Min(s.bWardMult.Length, s.bAlive.Length);
            for (int i = 0; i < len; i++) if (s.bAlive[i] && s.bWardMult[i] < 0.999) n++;
            return n;
        }

        static double MemoryMb()
        {
            try
            {
                double ws = System.Diagnostics.Process.GetCurrentProcess().WorkingSet64 / 1048576.0;
                if (ws > 1.0) return Math.Round(ws, 1);
            }
            catch { }
            return Math.Round(UnityEngine.Profiling.Profiler.GetTotalReservedMemoryLong() / 1048576.0, 1);
        }

        static Dictionary<string, object> DictToObj(Dictionary<string, int> d)
        {
            var o = new Dictionary<string, object>();
            if (d != null) foreach (var kv in d) o[kv.Key] = kv.Value;
            return o;
        }

        static int CountOver(List<float> list, float limit)
        {
            int n = 0;
            foreach (float f in list) if (f > limit) n++;
            return n;
        }

        void WriteOutputs()
        {
            string dir = R7Day10Mode.DebugOutDir;
            if (string.IsNullOrEmpty(dir)) return;
            try
            {
                Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "r7_battle_report.json"),
                    D10.Json.Write(report, true), new UTF8Encoding(false));
                if (sim != null)
                {
                    File.WriteAllText(Path.Combine(dir, "r7_result.json"), sim.ResultJsonString(false), new UTF8Encoding(false));
                    File.WriteAllText(Path.Combine(dir, "r7_snapshot.json"), D10.Json.Write(sim.SnapshotJson(), false), new UTF8Encoding(false));
                }
            }
            catch (Exception e) { Debug.LogError("[R7] write outputs failed: " + e); }
        }
    }
}
