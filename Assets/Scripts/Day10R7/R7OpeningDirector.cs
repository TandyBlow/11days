using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using D10 = Day10;

namespace Day10R7
{
    // R7.2 midnight opening: silent explore -> camera loss -> frozen knocks -> break / Kira branch ->
    // island flood -> black -> layered street turn -> real battle handoff.
    public class R7OpeningDirector : MonoBehaviour
    {
        public static bool WorldSfxSuppressed;
        public bool Active { get; private set; }
        public float SimScale { get; private set; } = 1f;
        public string Phase { get; private set; } = "blackout";
        public int FocusHouse => focus;
        public float Clock => clock;
        public float FreezeTime => freezeT;
        public float StreetTime => streetT;
        public int FocusCoveragePct => Mathf.RoundToInt(lockCov * 100f);
        public string FocusState => focus >= 0 && layers.ContainsKey(focus) ? layers[focus].CurrentState : "";
        public string FocusPendingState => focus >= 0 && layers.ContainsKey(focus) ? layers[focus].PendingState : "";
        public int LayersTotal => layers.Count;
        public int LayersR73Count => LayersR73;

        R7BattleController ctrl;
        R7BattleWorld world;
        R7Hud hud;
        Camera cam;
        CameraController cc;
        Transform camT;
        R72Art art;
        R72Audio audioLayer;
        R72Overlay overlay;
        R72SoftLimiter limiter;
        R72NightGrade nightGrade;
        R72Flood flood;
        R72GazeArt gazeArt;
        R72GazeBakerActor gazeBaker;
        R72GazeCutActor gazeCut;
        AudioSource gazeFx;
        AudioClip turnTickClip;
        readonly List<R72GazeCrowd> gazeCrowd = new List<R72GazeCrowd>();
        readonly Dictionary<int, int> gazeType = new Dictionary<int, int>();

        readonly Dictionary<int, R73HouseLayer> layers = new Dictionary<int, R73HouseLayer>();
        readonly List<int> residences = new List<int>();
        readonly List<int> cutHouses = new List<int>();
        int focus = -1;
        int sealedHouse = -1;
        bool kiraBranch;

        float clock, phaseStart;
        float idle, dragHeld;
        float blackoutDur = 1.2f;
        float freezeT, cutT, pullT, allredT, blackT, streetT, sealT;
        float freezeMusicCutAt = -1f, freezeRedAt = -1f, freezeKnock1At = -1f, freezeKnock2At = -1f;
        bool flag2, flag5, flag8, flag95, flagSpreadFocus;
        bool windowOpen, windowResolved;
        bool armMouse, armTouch;
        bool prevMouseHeld;
        int prevTouchCount;
        float inputBlockedUntil;
        bool wasUnfocused;
        float autoSkipAt = -1f;
        float blockAt = -1f, blockDur = 0f;
        float lockCov, endpointCov;
        bool endpointFullBody;
        float lockSize;
        Vector3 lockRestPos;
        Vector3 exploreTownPos;
        float exploreTownSize;
        bool focusLoopStarted;
        int focusLoopReason;
        float lastFreezeCoverage;

        // push
        Vector3 pushFromPos, pushToPos, pushPrePos;
        float pushFromSize, pushToSize, pushDur, pushPreDur, pushT;
        bool pushPre;
        // camera tweens
        Vector3 pullFromPos, pullTargetPos;
        float pullFromSize, pullTargetSize, pullDur;
        // cut
        class CutSeg { public int house; public float dur; public float start; public bool spread; public bool started; }
        readonly List<CutSeg> cuts = new List<CutSeg>();
        int cutIndex = -1;
        float lastCutStart;
        readonly List<int> pendingRedden = new List<int>();
        readonly List<float> pendingReddenAt = new List<float>();
        readonly List<bool> pendingReddenDone = new List<bool>();
        float floodDur = 6.6f, floodProgress;
        bool floodStarted;
        bool receding;
        float recedeT;

        // gaze sequence
        class GazeCutInfo { public int resId, faceIdx; public Vector3 foot; }
        readonly List<GazeCutInfo> gazeCutList = new List<GazeCutInfo>();
        readonly List<float> gazeCutTimes = new List<float>();
        const float GazeTurnAt = 2.0f, GazeTurnDur = 0.52f, GazeHoldAfterTurn = 1.0f, GazeIslandHold = 3.0f, GazeTurnBackDur = 0.12f;
        bool emptyTown;
        int bakerId = -1;
        string bakerVariant = "";
        float bakerHeight = 0.38f;
        Vector3 closeCamPos;
        float closeSize;
        float closeUpperWorld, closeBottomCut, bakerRootScale;
        float cutStartAt = 3.52f, islandAt = 6.22f, turnBackAt = 9.22f, handoverAt = 9.34f;
        bool streetSetupDone;
        int prewarmSpawned, prewarmDamage, prewarmResidents;
        float prewarmSim;
        string stageReport = "", gazeAssignLog = "";
        int gazeBakerFrame = -1, gazeCutShown = -1, islandShown, gazeCutTotal, gazeCrowdTotal;
        bool gazeTurnLogged, gazeFrontLogged, gazeIslandLogged, gazeTurnBackLogged, gazeTurnBackDone;
        bool kiraGazeHook;
        bool battleLightStarted;
        float battleLightT;
        const float BattleLightDur = 1.6f;
        // dynamic island gaze framing
        const float GazeIslandMargin = 0.08f;
        int islandFitCount;
        float islandSize, islandCamX, islandCamY, islandAspect;
        Vector4 islandBounds;
        Vector4 islandPads; // left, right, top, bottom normalized screen fractions
        bool islandAllInside;
        // report numbers
        string pushWhy = "", breakWhy = "", farBranch = "";
        int farHouse = -1;
        float streetRevealAt, turnAt = -1f, islandAtActual = -1f, cutFirstAt = -1f;
        float finishReasonTime;
        bool skippedFinish;
        // occluders
        class Occ { public SpriteRenderer sr; public Color orig; public float cur = 1f, target = 1f; }
        readonly List<Occ> occs = new List<Occ>();
        // input tracking explore/locked
        bool mouseDown;
        Vector3 mouseLast, mouseStart;
        bool mouseDragging;
        int touchId = -1;
        Vector2 touchLast, touchStart;
        bool touchDragging, pinchActive;
        float pinchLastDist;
        // locked drag state
        bool lockPointerHeld;

        public void Initialize(R7BattleController c)
        {
            ctrl = c; world = c.world; hud = c.hud;
            cam = Camera.main;
            cc = cam != null ? cam.GetComponent<CameraController>() : null;
            camT = cam != null ? cam.transform : null;
            clock = 0f; phaseStart = 0f; Active = true; SimScale = 0f; Phase = "blackout";
            WorldSfxSuppressed = true;
            string sk = R7Day10Mode.ArgValue("-r72skip");
            if (!string.IsNullOrEmpty(sk) && float.TryParse(sk, NumberStyles.Float, CultureInfo.InvariantCulture, out float sv))
                autoSkipAt = Mathf.Max(0f, sv);
            string ba = R7Day10Mode.ArgValue("-r72blockAt");
            if (!string.IsNullOrEmpty(ba) && float.TryParse(ba, NumberStyles.Float, CultureInfo.InvariantCulture, out float bav))
            {
                blockAt = bav;
                string bd = R7Day10Mode.ArgValue("-r72blockDur");
                if (!string.IsNullOrEmpty(bd) && float.TryParse(bd, NumberStyles.Float, CultureInfo.InvariantCulture, out float bdv)) blockDur = Mathf.Max(0f, bdv);
            }
            if (R7Day10Mode.HasArg("-r72ignorefocus")) { /* test/recording path */ }

            Time.timeScale = 0f;
            AudioManager.R72CutAllNow();
            if (UIManager.Instance != null) UIManager.Instance.HideGameUIForFinale();
            if (hud != null)
            {
                hud.OnSkipTriggered = Skip;
                hud.SetSkipVisible(false);
                hud.SetWidgetsAlphaTarget(0f);
                hud.SetFogTarget(0f);
            }
            world.SetOpeningActive(true);
            world.SetCold(1f);
            ApplyMidnight();
            world.OnHouseDestroyedR72 = OnHouseDestroyed;
            if (cc != null) cc.SetCinematic(true);

            art = new R72Art();
            if (!art.Loaded) Debug.LogWarning("[R72] art load: " + art.LoadError);
            overlay = new R72Overlay();
            overlay.SetBlack(true);
            var audioGo = new GameObject("[R72Audio]");
            audioGo.transform.SetParent(transform, false);
            audioLayer = audioGo.AddComponent<R72Audio>();
            audioLayer.Setup();
            AudioListener listener = FindObjectOfType<AudioListener>();
            if (listener != null && listener.GetComponent<R72SoftLimiter>() == null)
            {
                limiter = listener.gameObject.AddComponent<R72SoftLimiter>();
            }
            turnTickClip = Resources.Load<AudioClip>("Day10R7/AudioR72/turn_tick");
            var fxGo = new GameObject("[R72GazeFx]");
            fxGo.transform.SetParent(transform, false);
            gazeFx = fxGo.AddComponent<AudioSource>();
            gazeFx.playOnAwake = false; gazeFx.spatialBlend = 0f; gazeFx.loop = false;
            kiraGazeHook = R7Day10Flow.KiraAllowed;
            if (kiraGazeHook) Debug.Log("[R72] kira gaze hook reserved");

            D10.Snapshot snap = ctrl.snap;
            kiraBranch = R7Day10Flow.KiraAllowed;
            residences.Clear();
            foreach (int h in world.GetResidenceIndices()) residences.Add(h);
            focus = PickFocus();
            foreach (int h in residences)
            {
                R7BattleWorld.HouseInfo info;
                if (!world.TryGetHouseInfo(h, out info)) continue;
                var layer = new R73HouseLayer(art, h, info.key, info.dir, info.anchor, info.baseOrder, world.transform);
                if (layer.Valid)
                {
                    layers[h] = layer;
                    world.MarkHouseR72(h);
                    if (layer.IsR73) r73LayerCount++;
                }
            }
            R73HouseLayer fl = FocusLayer;
            if (fl != null) fl.SetWarn(false);
            TownView(out exploreTownPos, out exploreTownSize);
            SetCam(exploreTownPos, exploreTownSize);
            ResetInputTracking();
            Debug.Log("[R72] sorting " + world.SortingSummary());
            Debug.Log("[R72] opening start snapshot=" + (snap != null ? snap.id : "?") + " seed=" + (ctrl.cfg != null ? ctrl.cfg.seed : 0)
                + " focus=" + focus + " residences=" + residences.Count + " layers=" + layers.Count + " r73=" + r73LayerCount + " kiraBranch=" + kiraBranch + " autoSkip=" + autoSkipAt.ToString("0.##", CultureInfo.InvariantCulture));
        }

        int r73LayerCount;
        int LayersR73 => r73LayerCount;

        // R9: fade the midnight night-grade out into the readable battle lighting preset.
        void StartBattleLighting()
        {
            battleLightStarted = true;
            battleLightT = 0f;
            if (world != null) world.BeginBattleLighting(R9BattleLighting.ResolvePreset());
            if (hud != null) hud.SetFogTarget(0.12f);
        }
        int LayersR72Fallback { get { int n = 0; foreach (var kv in layers) if (kv.Value != null && kv.Value.Valid && !kv.Value.IsR73) n++; return n; } }

        R73HouseLayer FocusLayer
        {
            get { R73HouseLayer l; return focus >= 0 && layers.TryGetValue(focus, out l) ? l : null; }
        }

        void ApplyMidnight()
        {
            Shader.SetGlobalColor("_DayLightTint", new Color(0.36f, 0.46f, 0.78f, 1f));
            Shader.SetGlobalColor("_DayRimColor", new Color(0.35f, 0.55f, 1f, 1f));
            Shader.SetGlobalFloat("_DayRimStrength", 0.10f);
            Shader.SetGlobalFloat("_R41SunStrength", 0.10f);
            Shader.SetGlobalColor("_R41SunColor", new Color(0.42f, 0.58f, 0.95f, 1f));
            Shader.SetGlobalFloat("_R41Night", 0.85f);
            WindowGlow.GlobalStrength = 0.85f;
            if (DayLighting.IslandSr != null)
            {
                Color b = DayLighting.IslandBaseColor;
                DayLighting.IslandSr.color = new Color(b.r * 0.34f, b.g * 0.44f, b.b * 0.68f, b.a);
            }
            if (DayLighting.OceanSr != null)
            {
                Color b = DayLighting.OceanBaseColor;
                DayLighting.OceanSr.color = new Color(b.r * 0.24f, b.g * 0.34f, b.b * 0.62f, b.a);
            }
            if (cam != null && nightGrade == null)
            {
                nightGrade = cam.gameObject.AddComponent<R72NightGrade>();
                nightGrade.strength = 1f;
            }
        }

        void ResetInputTracking()
        {
            mouseDown = false; mouseDragging = false; touchDragging = false; pinchActive = false; touchId = -1;
            lockPointerHeld = false; prevMouseHeld = Input.GetMouseButton(0); prevTouchCount = Input.touchCount;
            armMouse = !prevMouseHeld; armTouch = prevTouchCount == 0;
        }

        int PickFocus()
        {
            string ov = R7Day10Mode.ArgValue("-r72focus");
            int forced;
            if (!string.IsNullOrEmpty(ov) && int.TryParse(ov, out forced) && world.CanPresentHouse(forced)) return forced;
            uint seed = (uint)(ctrl.cfg != null ? ctrl.cfg.seed : 20261217);
            int best = -1; uint bestScore = 0;
            foreach (int h in residences)
            {
                if (!world.CanPresentHouse(h)) continue;
                R7BattleWorld.HouseInfo info;
                if (!world.TryGetHouseInfo(h, out info)) continue;
                uint x = seed * 2654435761u ^ (uint)(h * 7919 + 17);
                x ^= x >> 15; x *= 2246822519u; x ^= x >> 13; x *= 3266489917u; x ^= x >> 16;
                if (best < 0 || x > bestScore) { best = h; bestScore = x; }
            }
            if (best < 0 && residences.Count > 0) best = residences[0];
            return best;
        }

        public void HandleEvent(Dictionary<string, object> e) { }

        bool FocusOk()
        {
            if (blockAt >= 0f && blockDur > 0f && clock >= blockAt && clock < blockAt + blockDur) return false;
            if (R7Day10Mode.HasArg("-r72ignorefocus")) return true;
            if (ctrl != null && !ctrl.autoPauseEnabled && !R7Day10Mode.HasArg("-r72requirefocus")) return true;
            return Application.isFocused;
        }

        public void Tick(float udt)
        {
            if (!Active) return;
            bool focused = FocusOk();
            if (!focused)
            {
                if (!wasUnfocused)
                {
                    wasUnfocused = true;
                    Debug.Log("[R72] foreground lost t=" + clock.ToString("0.00", CultureInfo.InvariantCulture) + " phase=" + Phase);
                }
                return;
            }
            if (wasUnfocused)
            {
                wasUnfocused = false;
                inputBlockedUntil = clock + 0.25f;
                armMouse = false; armTouch = false;
                prevMouseHeld = Input.GetMouseButton(0);
                prevTouchCount = Input.touchCount;
                Debug.Log("[R72] foreground resumed t=" + clock.ToString("0.00", CultureInfo.InvariantCulture) + " phase=" + Phase);
            }
            float dt = udt;
            clock += dt;
            if (autoSkipAt >= 0f && clock >= autoSkipAt) { Skip(); return; }

            if (Phase == "blackout") { TickBlackout(dt); }
            else if (Phase == "explore") { TickExplore(dt); }
            else if (Phase == "locked") { TickLocked(dt); }
            else if (Phase == "push") { TickPush(dt); }
            else if (Phase == "freeze") { TickFreeze(dt); }
            else if (Phase == "cuts") { TickCuts(dt); }
            else if (Phase == "pullout") { TickPullout(dt); }
            else if (Phase == "allred") { TickAllRed(dt); }
            else if (Phase == "black") { TickBlack(dt); }
            else if (Phase == "seal") { TickSeal(dt); }
            else if (Phase == "far") { TickFar(dt); }
            else if (Phase == "street") { TickStreet(dt); }
            TickLayers(dt);
        }

        void TickLayers(float dt)
        {
            foreach (var kv in layers) if (kv.Value != null) kv.Value.Tick(dt);
        }

        void TickBlackout(float dt)
        {
            if (clock - phaseStart < blackoutDur) return;
            overlay.SetBlack(false);
            Time.timeScale = 1f;
            SetCam(exploreTownPos, exploreTownSize);
            Phase = "explore"; phaseStart = clock; idle = 0f; dragHeld = 0f;
            ResetInputTracking();
            Debug.Log("[R72] town reveal t=" + clock.ToString("0.00", CultureInfo.InvariantCulture) + " focus=" + focus + " townSize=" + exploreTownSize.ToString("0.00", CultureInfo.InvariantCulture));
        }

        bool InputBlocked => clock < inputBlockedUntil;

        void TickExplore(float dt)
        {
            float maxSize = cc != null ? Mathf.Min(cc.MaxZoomSize, exploreTownSize * 1.45f) : exploreTownSize * 1.45f;
            Vector3 beforePos = camT != null ? camT.position : Vector3.zero;
            float beforeSize = cam != null ? cam.orthographicSize : 0f;
            bool moved = false;
            bool pointerHeld = false;
            bool dragging = false;

            if (Input.touchCount > 0)
            {
                pointerHeld = true;
                if (Input.touchCount >= 2)
                {
                    Vector2 p0 = Input.GetTouch(0).position, p1 = Input.GetTouch(1).position;
                    float dist = Vector2.Distance(p0, p1);
                    Vector2 mid = (p0 + p1) * 0.5f;
                    if (!pinchActive) { pinchActive = true; pinchLastDist = dist; }
                    else if (pinchLastDist > 8f && dist > 8f)
                    {
                        float ratio = dist / pinchLastDist;
                        float ns = Mathf.Clamp(beforeSize / ratio, cc != null ? cc.MinZoomSize : 1f, maxSize);
                        if (Mathf.Abs(ns - beforeSize) > 1e-4f) { cc.ExternalZoom(ns, mid); moved = true; }
                    }
                    pinchLastDist = dist;
                    touchDragging = false;
                }
                else
                {
                    pinchActive = false;
                    Touch t = Input.GetTouch(0);
                    if (t.phase == TouchPhase.Began)
                    {
                        touchId = t.fingerId; touchLast = t.position; touchStart = t.position; touchDragging = false;
                    }
                    else if (t.fingerId == touchId && (t.phase == TouchPhase.Moved || t.phase == TouchPhase.Stationary))
                    {
                        Vector2 d = t.position - touchLast;
                        if (!touchDragging && (t.position - touchStart).magnitude > 4f) touchDragging = true;
                        if (touchDragging && d.sqrMagnitude > 0.01f) { cc.ExternalPan(d); moved = true; touchLast = t.position; dragging = true; }
                    }
                    else if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled)
                    {
                        touchDragging = false; touchId = -1;
                    }
                }
            }
            else
            {
                pinchActive = false; touchDragging = false; touchId = -1;
                float notches = Input.mouseScrollDelta.y;
                if (Mathf.Abs(notches) > 0.01f && !InputBlocked)
                {
                    float ns = Mathf.Clamp(beforeSize * (1f - notches * 0.15f), cc != null ? cc.MinZoomSize : 1f, maxSize);
                    if (Mathf.Abs(ns - beforeSize) > 1e-4f) { cc.ExternalZoom(ns, Input.mousePosition); moved = true; }
                }
                if (Input.GetMouseButtonDown(0) && !InputBlocked)
                {
                    mouseDown = true; mouseDragging = false; mouseLast = Input.mousePosition; mouseStart = mouseLast;
                }
                if (mouseDown && Input.GetMouseButton(0))
                {
                    pointerHeld = true;
                    Vector3 d = Input.mousePosition - mouseLast;
                    if (!mouseDragging && (Input.mousePosition - mouseStart).magnitude > 4f) mouseDragging = true;
                    if (mouseDragging && d.sqrMagnitude > 0.001f)
                    {
                        cc.ExternalPan(new Vector2(d.x, d.y)); moved = true; mouseLast = Input.mousePosition; dragging = true;
                    }
                }
                else if (mouseDown && Input.GetMouseButtonUp(0))
                {
                    mouseDown = false; mouseDragging = false;
                }
            }
            if (Input.GetMouseButton(0) || Input.touchCount > 0) pointerHeld = true;
            if (moved && !InputBlocked)
            {
                StartFocusMusic("camera");
                idle = 0f;
            }
            else if (!pointerHeld) idle += dt;
            if (pointerHeld && dragging) dragHeld += dt;
            else if (!pointerHeld) dragHeld = 0f;

            float cov = FocusCoverage();
            lastFreezeCoverage = cov;
            audioLayer.SetFocusCoverage(cov);
            if (cov >= 0.10f)
            {
                lockCov = cov;
                lockRestPos = camT != null ? camT.position : Vector3.zero;
                lockSize = cam != null ? cam.orthographicSize : exploreTownSize;
                Phase = "locked"; phaseStart = clock; idle = 0f; dragHeld = 0f;
                mouseDragging = false; touchDragging = false;
                Debug.Log("[R72] lock at coverage=" + cov.ToString("0.000", CultureInfo.InvariantCulture) + " size=" + lockSize.ToString("0.000", CultureInfo.InvariantCulture) + " t=" + clock.ToString("0.00", CultureInfo.InvariantCulture));
            }
            else
            {
                if (idle >= 6f) BeginPush("idle6");
                else if (dragHeld >= 24f) BeginPush("drag24");
            }
        }

        void StartFocusMusic(string why)
        {
            if (focusLoopStarted) return;
            focusLoopStarted = true;
            audioLayer.StartFocusLoop();
            focusLoopReason = why == "camera" ? 1 : 2;
            Debug.Log("[R72] focus loop start why=" + why + " t=" + clock.ToString("0.00", CultureInfo.InvariantCulture) + " cov=" + lastFreezeCoverage.ToString("0.000", CultureInfo.InvariantCulture));
        }

        void TickLocked(float dt)
        {
            if (camT == null || cam == null) { BeginPush("nocam"); return; }
            Vector3 pos = camT.position;
            float size = cam.orthographicSize;
            bool pointerHeld = Input.touchCount > 0 || Input.GetMouseButton(0);
            bool moved = false, dragging = false;
            Vector2 anchor = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            if (Input.touchCount > 0)
            {
                pointerHeld = true;
                if (Input.touchCount >= 2)
                {
                    Vector2 p0 = Input.GetTouch(0).position, p1 = Input.GetTouch(1).position;
                    float dist = Vector2.Distance(p0, p1);
                    Vector2 mid = (p0 + p1) * 0.5f;
                    if (!pinchActive) { pinchActive = true; pinchLastDist = dist; }
                    else if (pinchLastDist > 8f && dist > 8f)
                    {
                        float ns = size / (dist / pinchLastDist);
                        ApplyLockZoom(ref pos, ref size, ns, mid);
                        moved = true;
                    }
                    pinchLastDist = dist; touchDragging = false;
                }
                else
                {
                    pinchActive = false;
                    Touch t = Input.GetTouch(0);
                    if (t.phase == TouchPhase.Began) { touchId = t.fingerId; touchLast = t.position; touchStart = t.position; touchDragging = false; }
                    else if (t.fingerId == touchId && (t.phase == TouchPhase.Moved || t.phase == TouchPhase.Stationary))
                    {
                        Vector2 d = t.position - touchLast;
                        if (!touchDragging && (t.position - touchStart).magnitude > 4f) touchDragging = true;
                        if (touchDragging && d.sqrMagnitude > 0.01f) { ApplyLockPan(ref pos, size, d); touchLast = t.position; moved = true; dragging = true; }
                    }
                    else if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled) { touchDragging = false; touchId = -1; }
                }
            }
            else
            {
                pinchActive = false; touchDragging = false; touchId = -1;
                float notches = Input.mouseScrollDelta.y;
                if (Mathf.Abs(notches) > 0.01f && !InputBlocked)
                {
                    ApplyLockZoom(ref pos, ref size, size * (1f - notches * 0.15f), Input.mousePosition);
                    moved = true;
                }
                if (Input.GetMouseButtonDown(0) && !InputBlocked) { mouseDown = true; mouseDragging = false; mouseLast = Input.mousePosition; mouseStart = mouseLast; }
                if (mouseDown && Input.GetMouseButton(0))
                {
                    pointerHeld = true;
                    Vector3 d = Input.mousePosition - mouseLast;
                    if (!mouseDragging && (Input.mousePosition - mouseStart).magnitude > 4f) mouseDragging = true;
                    if (mouseDragging && d.sqrMagnitude > 0.001f) { ApplyLockPan(ref pos, size, new Vector2(d.x, d.y)); mouseLast = Input.mousePosition; moved = true; dragging = true; }
                }
                else if (mouseDown && Input.GetMouseButtonUp(0)) { mouseDown = false; mouseDragging = false; }
            }
            if (!dragging)
            {
                float k = 1f - Mathf.Exp(-dt * 2.2f);
                pos = Vector3.Lerp(pos, new Vector3(lockRestPos.x, lockRestPos.y, pos.z), k);
                ClampLockPos(ref pos, size);
            }
            pos.z = lockRestPos.z;
            camT.position = pos;
            cam.orthographicSize = size;
            if (moved) { StartFocusMusic("camera"); idle = 0f; }
            else if (!pointerHeld) idle += dt;
            if (pointerHeld && dragging) dragHeld += dt;
            else if (!pointerHeld) dragHeld = 0f;

            float cov = FocusCoverage();
            lastFreezeCoverage = cov;
            audioLayer.SetFocusCoverage(cov);
            if (cov >= 0.25f) { lockCov = cov; BeginPush("coverage25"); return; }
            if (idle >= 6f) { BeginPush("idle6"); return; }
            if (dragHeld >= 24f) { BeginPush("drag24"); return; }
        }

        void ApplyLockPan(ref Vector3 pos, float size, Vector2 screenDelta)
        {
            float worldPerPixel = (2f * size) / Mathf.Max(1f, Screen.height);
            Vector3 move = -(Vector3)screenDelta * (worldPerPixel * 0.35f);
            pos += new Vector3(move.x, move.y, 0f);
            float maxOff = lockSize * 0.32f;
            Vector3 off = pos - new Vector3(lockRestPos.x, lockRestPos.y, pos.z);
            off.z = 0f;
            if (off.magnitude > maxOff) pos = new Vector3(lockRestPos.x, lockRestPos.y, pos.z) + off.normalized * maxOff;
            ClampLockPos(ref pos, size);
        }

        void ApplyLockZoom(ref Vector3 pos, ref float size, float wantedSize, Vector2 anchorScreen)
        {
            float minSize = cc != null ? cc.MinZoomSize : 1f;
            float ns = Mathf.Clamp(wantedSize, minSize, lockSize);
            if (Mathf.Abs(ns - size) < 1e-5f) return;
            Vector3 anchorW = ScreenToWorld(pos, size, anchorScreen);
            float ratio = ns / Mathf.Max(0.0001f, size);
            pos = anchorW + (pos - anchorW) * ratio;
            size = ns;
            ClampLockPos(ref pos, size);
        }

        void ClampLockPos(ref Vector3 pos, float size)
        {
            Rect body = FocusRectWorld();
            Vector3 c = new Vector3(body.center.x, body.center.y, pos.z);
            float halfH = size, halfW = size * ViewAspect;
            float mx = Mathf.Min(halfW * 0.9f, Mathf.Max(0f, halfW - 0.05f * size));
            float my = Mathf.Min(halfH * 0.9f, Mathf.Max(0f, halfH - 0.05f * size));
            pos.x = Mathf.Clamp(pos.x, c.x - mx, c.x + mx);
            pos.y = Mathf.Clamp(pos.y, c.y - my, c.y + my);
        }

        float ViewAspect => cam != null ? Mathf.Max(0.1f, cam.aspect) : 1.78f;

        Vector3 ScreenToWorld(Vector3 camPos, float size, Vector2 screen)
        {
            float wpp = (2f * size) / Mathf.Max(1f, Screen.height);
            return new Vector3(camPos.x + (screen.x - Screen.width * 0.5f) * wpp, camPos.y + (screen.y - Screen.height * 0.5f) * wpp, camPos.z);
        }

        Rect FocusRectWorld()
        {
            if (focus < 0) return new Rect(0, 0, 0.1f, 0.1f);
            R7BattleWorld.HouseInfo info;
            if (!world.TryGetHouseInfo(focus, out info)) return new Rect(0, 0, 0.1f, 0.1f);
            Rect body;
            if (!R73HouseLayer.BodyLocalRect(info.key, info.dir == "SW", out body)) body = Rect.MinMaxRect(-0.8f, 0f, 0.8f, 1.4f);
            return new Rect(info.anchor.x + body.xMin, info.anchor.y + body.yMin, body.width, body.height);
        }

        float FocusCoverage()
        {
            if (camT == null || cam == null) return 0f;
            return Coverage(camT.position, cam.orthographicSize, FocusRectWorld());
        }

        float Coverage(Vector3 pos, float size, Rect target)
        {
            float halfH = size, halfW = size * ViewAspect;
            float x0 = Mathf.Max(target.xMin, pos.x - halfW), x1 = Mathf.Min(target.xMax, pos.x + halfW);
            float y0 = Mathf.Max(target.yMin, pos.y - halfH), y1 = Mathf.Min(target.yMax, pos.y + halfH);
            if (x1 <= x0 || y1 <= y0) return 0f;
            return ((x1 - x0) * (y1 - y0)) / Mathf.Max(0.0001f, 4f * halfH * halfW);
        }

        void HouseEndpoint(R7BattleWorld.HouseInfo info, out Vector3 pos, out float size, out float cov, out bool fullBody)
        {
            Vector3 p; float s; float c; bool fb;
            bool flip = info.dir == "SW";
            Rect local;
            if (!R73HouseLayer.BodyLocalRect(info.key, flip, out local))
            {
                Rect b = Rect.MinMaxRect(info.anchor.x - 0.8f, info.anchor.y, info.anchor.x + 0.8f, info.anchor.y + 1.4f);
                EndpointFor(b, out p, out s, out c, out fb);
                pos = p; size = s; cov = c; fullBody = fb;
                return;
            }
            Rect target = new Rect(info.anchor.x + local.xMin, info.anchor.y + local.yMin, local.width, local.height);
            float a = ViewAspect;
            float area = target.width * target.height;
            float oFit = Mathf.Max(target.height * 0.5f, target.width / (2f * a)) * 1.04f;
            float maxCov = area / Mathf.Max(0.0001f, 4f * a * oFit * oFit);
            pos = new Vector3(target.center.x, target.center.y, camT != null ? camT.position.z : -10f);
            if (maxCov >= 0.75f)
            {
                size = Mathf.Sqrt(area / (4f * a * 0.75f));
                cov = 0.75f; fullBody = true;
                return;
            }
            // Reach 75% by cropping at most 15% of either body edge; otherwise stop at full-body fit.
            float o = Mathf.Sqrt(area / (4f * a * 0.75f));
            for (int it = 0; it < 10; it++)
            {
                float cv = Coverage(pos, o, target);
                if (Mathf.Abs(cv - 0.75f) < 0.001f) break;
                o *= cv < 0.75f ? (cv / 0.75f) : Mathf.Sqrt(cv / 0.75f);
            }
            bool fits = 2f * a * o >= target.width * 0.85f && 2f * o >= target.height * 0.85f;
            if (fits && Coverage(pos, o, target) >= 0.73f)
            {
                size = o; cov = 0.75f; fullBody = false;
                return;
            }
            size = oFit; cov = maxCov; fullBody = true;
        }

        bool EndpointFor(Rect target, out Vector3 pos, out float size, out float cov, out bool fullBody)
        {
            float a = ViewAspect;
            float w = target.width, h = target.height;
            float area = w * h;
            float oFit = Mathf.Max(h * 0.5f, w / (2f * a)) * 1.04f;
            float maxCov = area / Mathf.Max(0.0001f, 4f * a * oFit * oFit);
            if (maxCov >= 0.75f)
            {
                size = Mathf.Sqrt(area / (4f * a * 0.75f));
                cov = 0.75f; fullBody = true;
            }
            else
            {
                size = oFit;
                cov = maxCov; fullBody = false;
            }
            pos = new Vector3(target.center.x, target.center.y, camT != null ? camT.position.z : -10f);
            return true;
        }

        void BeginPush(string why)
        {
            if (Phase == "push") return;
            pushWhy = why;
            Phase = "push"; phaseStart = clock; pushT = 0f;
            pushFromPos = camT != null ? camT.position : Vector3.zero;
            pushFromSize = cam != null ? cam.orthographicSize : exploreTownSize;
            Rect rect = FocusRectWorld();
            R7BattleWorld.HouseInfo finfo;
            if (focus >= 0 && world.TryGetHouseInfo(focus, out finfo))
                HouseEndpoint(finfo, out pushToPos, out pushToSize, out endpointCov, out endpointFullBody);
            else
                EndpointFor(rect, out pushToPos, out pushToSize, out endpointCov, out endpointFullBody);
            float halfH = pushFromSize, halfW = pushFromSize * ViewAspect;
            bool centerOn = rect.center.x >= pushFromPos.x - halfW && rect.center.x <= pushFromPos.x + halfW
                && rect.center.y >= pushFromPos.y - halfH && rect.center.y <= pushFromPos.y + halfH;
            pushPre = !centerOn;
            pushPreDur = 1.2f;
            pushDur = 5.0f;
            pushPrePos = new Vector3(rect.center.x, rect.center.y, pushFromPos.z);
            if (!focusLoopStarted) StartFocusMusic("autopush");
            CollectOccluders(pushToPos, pushToSize);
            Debug.Log("[R72] push start why=" + why + " prePan=" + pushPre + " from=" + pushFromSize.ToString("0.000", CultureInfo.InvariantCulture)
                + " to=" + pushToSize.ToString("0.000", CultureInfo.InvariantCulture) + " cov=" + endpointCov.ToString("0.000", CultureInfo.InvariantCulture)
                + " fullBody=" + endpointFullBody + " t=" + clock.ToString("0.00", CultureInfo.InvariantCulture));
        }

        static float Smooth01(float k) { k = Mathf.Clamp01(k); return k * k * (3f - 2f * k); }

        void TickPush(float dt)
        {
            pushT += dt;
            Vector3 pos;
            float size;
            if (pushPre && pushT < pushPreDur)
            {
                float k = Smooth01(pushT / pushPreDur);
                pos = Vector3.Lerp(pushFromPos, pushPrePos, k);
                size = pushFromSize;
            }
            else if (pushPre)
            {
                float k = Smooth01((pushT - pushPreDur) / (pushDur - pushPreDur));
                pos = Vector3.Lerp(pushPrePos, pushToPos, k);
                size = Mathf.Lerp(pushFromSize, pushToSize, k);
            }
            else
            {
                float k = Smooth01(pushT / pushDur);
                pos = Vector3.Lerp(pushFromPos, pushToPos, k);
                size = Mathf.Lerp(pushFromSize, pushToSize, k);
            }
            SetCam(pos, size);
            float cov = FocusCoverage();
            lastFreezeCoverage = cov;
            audioLayer.SetFocusCoverage(cov);
            if (pushT >= pushDur)
            {
                SetCam(pushToPos, pushToSize);
                lockCov = endpointCov;
                Phase = "freeze"; freezeT = 0f; phaseStart = clock;
                if (focus >= 0) world.MarkHouseR72(focus);
                R73HouseLayer fl = FocusLayer;
                if (fl != null) fl.SetWarn(false);
                Debug.Log("[R72] freeze start focus=" + focus + " cov=" + endpointCov.ToString("0.000", CultureInfo.InvariantCulture)
                    + " fullBody=" + endpointFullBody + " size=" + pushToSize.ToString("0.000", CultureInfo.InvariantCulture) + " t=" + clock.ToString("0.00", CultureInfo.InvariantCulture));
            }
        }

        void TickFreeze(float dt)
        {
            freezeT += dt;
            R73HouseLayer fl = FocusLayer;
            if (!flag2 && freezeT >= 2f)
            {
                flag2 = true; freezeMusicCutAt = freezeT;
                audioLayer.StopFocusLoop();
                Time.timeScale = 0f;
                Debug.Log("[R72] freeze t=2 music cut world frozen t=" + clock.ToString("0.00", CultureInfo.InvariantCulture));
            }
            if (!flag5 && freezeT >= 5f)
            {
                flag5 = true; freezeRedAt = freezeT;
                if (fl != null) fl.SetWarn(true);
                Debug.Log("[R72] freeze t=5 red windows t=" + clock.ToString("0.00", CultureInfo.InvariantCulture));
            }
            if (!flag8 && freezeT >= 8f)
            {
                flag8 = true; freezeKnock1At = freezeT;
                audioLayer.PlayKnock(1);
                if (fl != null) fl.Knock(1);
                Debug.Log("[R72] knock1 t=" + clock.ToString("0.00", CultureInfo.InvariantCulture));
            }
            if (!flag95 && freezeT >= 9.5f)
            {
                flag95 = true; freezeKnock2At = freezeT;
                audioLayer.PlayKnock(2);
                if (fl != null) fl.Knock(2);
                windowOpen = true;
                armMouse = !Input.GetMouseButton(0) && clock >= inputBlockedUntil;
                armTouch = Input.touchCount == 0 && clock >= inputBlockedUntil;
                prevMouseHeld = Input.GetMouseButton(0); prevTouchCount = Input.touchCount;
                if (kiraBranch)
                {
                    overlay.ShowKira("别碰那扇门。");
                    audioLayer.PlayChime();
                    Debug.Log("[R72] kira callout shown t=" + clock.ToString("0.00", CultureInfo.InvariantCulture));
                }
                Debug.Log("[R72] knock2 window open t=" + clock.ToString("0.00", CultureInfo.InvariantCulture));
            }
            if (windowOpen && !windowResolved)
            {
                TickWindowInput();
                if (windowResolved) return;
                if (freezeT >= 14.5f)
                {
                    windowOpen = false; windowResolved = true;
                    if (kiraBranch) StartKiraSeal();
                    else StartStandardBreak("timeout");
                }
            }
        }

        void TickWindowInput()
        {
            float now = clock;
            bool mouseHeld = Input.GetMouseButton(0);
            bool mouseDownNow = Input.GetMouseButtonDown(0);
            if (!mouseHeld) armMouse = now >= inputBlockedUntil;
            else if (!prevMouseHeld && armMouse && mouseDownNow && !mouseDragging && !pinchActive && now >= inputBlockedUntil)
            {
                TriggerClickBreak();
                return;
            }
            prevMouseHeld = mouseHeld;

            int tc = Input.touchCount;
            if (tc == 0) { armTouch = now >= inputBlockedUntil; prevTouchCount = 0; return; }
            if (tc == 1)
            {
                Touch t = Input.GetTouch(0);
                if (t.phase == TouchPhase.Began && prevTouchCount == 0 && armTouch && now >= inputBlockedUntil)
                {
                    TriggerClickBreak();
                    return;
                }
            }
            prevTouchCount = tc;
        }

        void TriggerClickBreak()
        {
            if (windowResolved) return;
            windowOpen = false; windowResolved = true;
            if (kiraBranch) { overlay.HideKira(); Debug.Log("[R72] kira branch player tapped t=" + clock.ToString("0.00", CultureInfo.InvariantCulture)); }
            StartStandardBreak("click");
        }

        void StartStandardBreak(string why)
        {
            breakWhy = why;
            Phase = "cuts"; phaseStart = clock; cutT = 0f;
            Time.timeScale = 1f;
            audioLayer.PlayBreakSequence(1f);
            R73HouseLayer fl = FocusLayer;
            if (fl != null) fl.Break(0.5f, 0.05f, 3.2f);
            flagSpreadFocus = false;
            BuildCuts();
            cutIndex = -1;
            float[] holds = { 2.0f, 1.0f, 0.5f };
            cuts.Clear();
            for (int i = 0; i < cutHouses.Count && i < holds.Length; i++)
                cuts.Add(new CutSeg { house = cutHouses[i], dur = holds[i], start = -1f });
            Debug.Log("[R72] break why=" + why + " focusBurst t=" + clock.ToString("0.00", CultureInfo.InvariantCulture) + " cuts=" + cuts.Count);
        }

        void BuildCuts()
        {
            cutHouses.Clear();
            R7BattleWorld.HouseInfo finfo;
            Vector3 fa = world.TryGetHouseInfo(focus, out finfo) ? finfo.anchor : Vector3.zero;
            var list = new List<KeyValuePair<float, int>>();
            foreach (int h in residences)
            {
                if (h == focus) continue;
                R7BattleWorld.HouseInfo info;
                if (!world.TryGetHouseInfo(h, out info)) continue;
                float d = (info.anchor - fa).sqrMagnitude;
                list.Add(new KeyValuePair<float, int>(d, h));
            }
            list.Sort((a, b) => a.Key != b.Key ? a.Key.CompareTo(b.Key) : a.Value.CompareTo(b.Value));
            for (int i = 0; i < list.Count && i < 3; i++) cutHouses.Add(list[i].Value);
        }

        void StartCut(int idx)
        {
            cutIndex = idx;
            RestoreOccluders();
            CutSeg seg = cuts[idx];
            lastCutStart = cutT;
            seg.start = cutT;
            R7BattleWorld.HouseInfo info;
            if (!world.TryGetHouseInfo(seg.house, out info)) return;
            Vector3 p; float s, c; bool fb;
            HouseEndpoint(info, out p, out s, out c, out fb);
            SetCam(p, s);
            R73HouseLayer l;
            if (layers.TryGetValue(seg.house, out l)) l.Break(0.4f, 0.035f, 3.0f);
            Debug.Log("[R72] cut " + idx + " house=" + seg.house + " key=" + info.key + " hold=" + seg.dur.ToString("0.0", CultureInfo.InvariantCulture) + " t=" + clock.ToString("0.00", CultureInfo.InvariantCulture));
        }

        void TickCuts(float dt)
        {
            cutT += dt;
            R73HouseLayer fl = FocusLayer;
            if (!flagSpreadFocus && cutT >= 0.42f)
            {
                flagSpreadFocus = true;
                if (fl != null) fl.Spread();
            }
            if (cutIndex >= 0 && cutIndex < cuts.Count)
            {
                CutSeg seg = cuts[cutIndex];
                R73HouseLayer l;
                if (!seg.spread && cutT - seg.start >= 0.4f)
                {
                    seg.spread = true;
                    if (layers.TryGetValue(seg.house, out l)) l.Spread();
                }
                if (cutT - seg.start >= seg.dur)
                {
                    if (cutIndex + 1 < cuts.Count) StartCut(cutIndex + 1);
                    else EnterPullout(FocusSourceCell(), sealedHouse, -1);
                    return;
                }
            }
            else if (cutT >= 0.95f)
            {
                if (cuts.Count > 0) StartCut(0);
                else { RestoreOccluders(); EnterPullout(FocusSourceCell(), sealedHouse, -1); }
            }
        }

        bool LayerDoorWorld(int h, out Vector3 door, out Vector3 anchor)
        {
            R73HouseLayer l;
            if (layers.TryGetValue(h, out l) && l != null && l.DoorWorld(out door)) { anchor = l.anchor; return true; }
            return world.GetHouseDoorWorld(h, out door, out anchor);
        }

        Vector2 FocusSourceCell()
        {
            Vector3 door, anchor;
            if (focus >= 0 && LayerDoorWorld(focus, out door, out anchor))
                return world.WorldToCell(door + new Vector3(0f, -0.18f, 0f));
            return world.WorldToCell(exploreTownPos);
        }

        void EnterPullout(Vector2 sourceCell, int sealedH, int farExcluded)
        {
            Phase = "pullout"; phaseStart = clock; pullT = 0f;
            Time.timeScale = 1f;
            pullFromPos = camT != null ? camT.position : Vector3.zero;
            pullFromSize = cam != null ? cam.orthographicSize : exploreTownSize;
            TownView(out pullTargetPos, out pullTargetSize);
            pullDur = 1.6f;
            if (flood == null)
            {
                D10.Snapshot snap = ctrl.snap;
                string liftReport;
                world.LiftRoadsForFlood(30000, out liftReport);
                Debug.Log("[R72] roads lift " + liftReport);
                flood = new R72Flood(world, snap, sourceCell, snap.fx, snap.fy, snap.fw, snap.fh);
                Debug.Log("[R72] flood built valid=" + flood.Valid + " " + flood.Stats);
            }
            pendingRedden.Clear(); pendingReddenAt.Clear(); pendingReddenDone.Clear();
            var red = new List<int>();
            foreach (int h in residences)
            {
                if (h == focus || h == farExcluded || h == sealedH) continue;
                if (cutHouses.Contains(h) && !kiraBranch) continue;
                if (kiraBranch && cutHouses.Contains(h) && h != farExcluded) continue;
                red.Add(h);
            }
            // In seal branch cutHouses is empty; standard cuts already burst.
            red.Sort();
            for (int i = 0; i < red.Count; i++)
            {
                int h = red[i]; if (h == focus || h == farExcluded || h == sealedH) continue;
                if (cuts.Exists(x => x.house == h)) continue;
                pendingRedden.Add(h); pendingReddenAt.Add(0.35f + i * 0.42f); pendingReddenDone.Add(false);
            }
            floodDur = 6.6f; floodProgress = 0f; floodStarted = false;
            Debug.Log("[R72] pullout source=" + flood.SourceCell.x.ToString("0.0") + "," + flood.SourceCell.y.ToString("0.0") + " redden=" + pendingRedden.Count + " t=" + clock.ToString("0.00", CultureInfo.InvariantCulture));
        }

        void TickPullout(float dt)
        {
            pullT += dt;
            float k = Smooth01(Mathf.Min(1f, pullT / pullDur));
            SetCam(Vector3.Lerp(pullFromPos, pullTargetPos, k), Mathf.Lerp(pullFromSize, pullTargetSize, k));
            for (int i = 0; i < pendingRedden.Count; i++)
            {
                if (pendingReddenDone[i] || pullT < pendingReddenAt[i]) continue;
                pendingReddenDone[i] = true;
                R73HouseLayer l;
                if (layers.TryGetValue(pendingRedden[i], out l)) l.Pool();
            }
            if (flood != null && flood.Valid)
            {
                float fp = Mathf.Clamp((pullT - 0.15f) / floodDur, 0f, 1f) * 1.05f;
                floodProgress = fp;
                flood.SetProgress(fp);
                if (fp >= 1.05f)
                {
                    Phase = "allred"; phaseStart = clock; allredT = 0f;
                    Debug.Log("[R72] flood complete t=" + clock.ToString("0.00", CultureInfo.InvariantCulture));
                }
            }
            else if (pullT >= pullDur)
            {
                Phase = "allred"; phaseStart = clock; allredT = 0f;
            }
        }

        void TickAllRed(float dt)
        {
            allredT += dt;
            if (flood != null) flood.SetProgress(1.05f);
            if (allredT >= 3f) EnterBlack();
        }

        void EnterBlack()
        {
            Phase = "black"; phaseStart = clock; blackT = 0f;
            overlay.SetBlack(true);
            overlay.HideKira();
            audioLayer.StopAll();
            Time.timeScale = 0f;
            Debug.Log("[R72] black t=" + clock.ToString("0.00", CultureInfo.InvariantCulture));
            PrewarmAndSetupBaker();
        }

        void TickBlack(float dt)
        {
            blackT += dt;
            if (blackT < 3f) return;
            if (emptyTown || gazeBaker == null)
            {
                FinishEmptyTown();
                return;
            }
            overlay.SetBlack(false);
            Phase = "street"; phaseStart = clock; streetT = 0f; streetRevealAt = clock;
            world.SetGazeResidentsHidden(true);
            world.RefreshResidentsForOpening();
            gazeBaker.Show(0); gazeBakerFrame = 0;
            if (gazeCut != null) gazeCut.Hide();
            SetCam(closeCamPos, closeSize);
            Debug.Log("[R72] gaze reveal baker=" + bakerId + " variant=" + bakerVariant + " height=" + bakerHeight.ToString("0.000", CultureInfo.InvariantCulture)
                + " pos=" + closeCamPos.x.ToString("0.00", CultureInfo.InvariantCulture) + "," + closeCamPos.y.ToString("0.00", CultureInfo.InvariantCulture)
                + " closeSize=" + closeSize.ToString("0.000", CultureInfo.InvariantCulture) + " cuts=" + gazeCutList.Count + " crowd=" + gazeCrowd.Count
                + " kiraHook=" + kiraGazeHook + " t=" + clock.ToString("0.00", CultureInfo.InvariantCulture));
        }

        void PrewarmAndSetupBaker()
        {
            emptyTown = false; streetSetupDone = false;
            double target = 10.5;
            int spawned = 0, damage = 0;
            ctrl.sim.r72HoldDamage = true;
            int events = ctrl.AdvanceSimForOpening(target, out spawned, out damage);
            prewarmSim = (float)ctrl.sim.now;
            prewarmDamage = damage;
            int seed = ctrl.cfg != null ? ctrl.cfg.seed : 0;
            stageReport = "";
            int staged = world.StageOpeningResidents(seed, out stageReport);
            Debug.Log("[R72] stage " + stageReport);
            world.RefreshResidentsForOpening();
            List<R7BattleWorld.ResidentBrief> res = world.GetSpawnedResidents();
            prewarmResidents = res.Count;
            for (int i = 0; i < res.Count; i++)
                Debug.Log("[R72] prewarm res id=" + res[i].id + " house=" + res[i].house + " var=" + res[i].variant + " dir=" + res[i].dir + " pos="
                    + res[i].pos.x.ToString("0.00", CultureInfo.InvariantCulture) + "," + res[i].pos.y.ToString("0.00", CultureInfo.InvariantCulture)
                    + " h=" + res[i].height.ToString("0.000", CultureInfo.InvariantCulture));
            gazeArt = new R72GazeArt();
            if (!gazeArt.Loaded) Debug.LogWarning("[R72] gaze art load: " + gazeArt.Error);
            if (damage > 0 || res.Count == 0 || !gazeArt.Loaded)
            {
                if (res.Count == 0 || !gazeArt.Loaded) emptyTown = true;
                Debug.Log("[R72] prewarm sim=" + prewarmSim.ToString("0.00", CultureInfo.InvariantCulture) + " spawned=" + spawned + " staged=" + staged
                    + " residents=" + res.Count + " damage=" + damage + " emptyTown=" + emptyTown + " events=" + events
                    + " gazeArt=" + gazeArt.Loaded);
                if (emptyTown) ctrl.sim.r72HoldDamage = false;
                return;
            }
            R7BattleWorld.ResidentBrief chosen = null;
            for (int i = 0; i < res.Count; i++)
                if (res[i].variant == "面包师") { chosen = res[i]; break; }
            if (chosen == null)
            {
                chosen = res[0];
                for (int i = 1; i < res.Count; i++) if (res[i].id < chosen.id) chosen = res[i];
            }
            bakerId = chosen.id; bakerVariant = chosen.variant ?? ""; bakerHeight = chosen.height > 0.05f ? chosen.height : 0.384f;
            Vector3 foot = chosen.pos;
            world.SetResidentHidden(bakerId, true);
            gazeBakerFrame = -1; gazeCutShown = -1; islandShown = 0;
            gazeTurnLogged = gazeFrontLogged = gazeIslandLogged = gazeTurnBackLogged = gazeTurnBackDone = false;
            islandAtActual = -1f; turnAt = -1f; cutFirstAt = -1f;
            Transform parent = world.transform;
            AssignGazeTypes(res, bakerId, seed);
            gazeCrowd.Clear();
            for (int i = 0; i < res.Count; i++)
            {
                int ci = 1;
                gazeType.TryGetValue(res[i].id, out ci);
                R72GazeCrowd actor = CreateCrowdActor(res[i], ci, seed, parent);
                if (actor != null) gazeCrowd.Add(actor);
            }
            bakerRootScale = gazeArt.BakerRootScale(bakerHeight);
            gazeBaker = new R72GazeBakerActor(gazeArt, parent, foot, bakerRootScale);
            closeUpperWorld = gazeArt.BakerUpperWorld(bakerRootScale);
            closeSize = (closeUpperWorld / R72GazeArt.CloseFill) * 0.5f;
            closeBottomCut = gazeArt.BakerBottomLocal(bakerRootScale);
            float camZ = camT != null ? camT.position.z : -10f;
            closeCamPos = new Vector3(foot.x, foot.y + closeBottomCut + closeSize, camZ);
            gazeCut = new R72GazeCutActor(gazeArt, parent);
            BuildGazeCutList(res, seed);
            gazeCutTotal = gazeCutList.Count; gazeCrowdTotal = gazeCrowd.Count;
            streetSetupDone = true;
            SetCam(closeCamPos, closeSize);
            Debug.Log("[R72] prewarm sim=" + prewarmSim.ToString("0.00", CultureInfo.InvariantCulture) + " spawned=" + spawned + " staged=" + staged
                + " residents=" + res.Count + " damage=" + damage + " events=" + events + " baker=" + bakerId + " variant=" + bakerVariant
                + " h=" + bakerHeight.ToString("0.000", CultureInfo.InvariantCulture) + " closeSize=" + closeSize.ToString("0.000", CultureInfo.InvariantCulture)
                + " closeCam=" + closeCamPos.x.ToString("0.000", CultureInfo.InvariantCulture) + "," + closeCamPos.y.ToString("0.000", CultureInfo.InvariantCulture)
                + " cuts=" + gazeCutList.Count + " assign=" + gazeAssignLog);
        }

        static int GazeBaseType(string variant)
        {
            if (variant == "渔夫") return 1;
            if (variant == "裁缝") return 2;
            if (variant == "钟表匠") return 3;
            if (variant == "旅人") return 4;
            if (variant == "花匠") return 5;
            if (variant == "面包师") return 6;
            return 3;
        }

        static bool GazeNear(List<KeyValuePair<Vector3, int>> placed, int type, Vector3 p, float r)
        {
            float r2 = r * r;
            for (int i = 0; i < placed.Count; i++)
            {
                if (placed[i].Value != type) continue;
                if ((placed[i].Key - p).sqrMagnitude < r2) return true;
            }
            return false;
        }

        void AssignGazeTypes(List<R7BattleWorld.ResidentBrief> res, int baker, int seed)
        {
            gazeType.Clear();
            bool[] usedNonBaker = new bool[7];
            var placed = new List<KeyValuePair<Vector3, int>>();
            var sb = new System.Text.StringBuilder();
            int nonBakerType6 = 0;
            for (int i = 0; i < res.Count; i++)
            {
                var r = res[i];
                if (r.id == baker) continue;
                int baseT = GazeBaseType(r.variant);
                int t = baseT;
                if (baseT == 2 && usedNonBaker[2] && !usedNonBaker[6] && nonBakerType6 == 0) { t = 6; nonBakerType6 = 1; }
                else
                {
                    for (int k = 0; k < 6; k++)
                    {
                        if (!GazeNear(placed, t, r.pos, 1.05f)) break;
                        t = (t % 6) + 1;
                    }
                }
                gazeType[r.id] = t;
                usedNonBaker[t] = true;
                placed.Add(new KeyValuePair<Vector3, int>(r.pos, t));
                if (sb.Length > 0) sb.Append(' ');
                sb.Append(r.id).Append(':').Append(r.variant).Append('>').Append(t);
            }
            int bt = 6;
            Vector3 bp = Vector3.zero;
            for (int i = 0; i < res.Count; i++) if (res[i].id == baker) { bp = res[i].pos; break; }
            for (int k = 0; k < 6; k++)
            {
                if (!GazeNear(placed, bt, bp, 1.05f)) break;
                bt = (bt % 6) + 1;
            }
            gazeType[baker] = bt;
            sb.Append(' ').Append(baker).Append(":baker>").Append(bt);
            gazeAssignLog = sb.ToString();
        }

        static uint GazeHash(int id, int seed)
        {
            uint v = (uint)(id * 374761393 + seed * 668265263) | 1u;
            v ^= v >> 13; v *= 1274126177u; v ^= v >> 16;
            return v;
        }

        R72GazeCrowd CreateCrowdActor(R7BattleWorld.ResidentBrief r, int type, int seed, Transform parent)
        {
            int ci = Mathf.Clamp(type - 1, 0, 5);
            if (gazeArt == null || ci >= gazeArt.crowd.Length || gazeArt.crowd[ci] == null) return null;
            var go = new GameObject("[R72GazeCrowd]");
            go.transform.SetParent(parent, false);
            go.transform.position = r.pos;
            float content = gazeArt.CrowdContentWorld(ci);
            float h = r.height > 0.05f ? r.height : 0.384f;
            float sc = h / Mathf.Max(0.0001f, content);
            uint hsh = GazeHash(r.id, seed);
            bool flip = (r.dir == "SW" || r.dir == "NW");
            if (string.IsNullOrEmpty(r.dir)) flip = (hsh & 1u) != 0u;
            float tilt = ((((hsh >> 20) & 255u) / 255f) - 0.5f) * 3.0f;
            go.transform.localScale = new Vector3(sc, sc, 1f);
            go.transform.localRotation = Quaternion.Euler(0f, 0f, tilt);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingLayerName = "Building";
            sr.sortingOrder = 15000 + r.id;
            sr.sprite = gazeArt.crowd[ci];
            sr.flipX = flip;
            float br = 1.02f + (((hsh >> 4) & 255u) / 255f) * 0.10f;
            float hs = ((((hsh >> 12) & 255u) / 255f) - 0.5f) * 0.10f;
            sr.color = new Color(Mathf.Clamp01(br + hs * 0.6f), Mathf.Clamp01(br - hs * 0.25f), Mathf.Clamp01(br - hs * 0.55f), 1f);
            go.SetActive(false);
            return new R72GazeCrowd { id = r.id, crowdIdx = ci, go = go, sr = sr, foot = r.pos };
        }

        void BuildGazeCutList(List<R7BattleWorld.ResidentBrief> res, int seed)
        {
            gazeCutList.Clear();
            gazeCutTimes.Clear();
            var ids = new HashSet<int>();
            for (int face = 1; face <= 6 && gazeCutList.Count < 6; face++)
            {
                for (int i = 0; i < res.Count; i++)
                {
                    if (res[i].id == bakerId || ids.Contains(res[i].id)) continue;
                    int t = 1; gazeType.TryGetValue(res[i].id, out t);
                    if (t != face) continue;
                    gazeCutList.Add(new GazeCutInfo { resId = res[i].id, faceIdx = face, foot = res[i].pos });
                    ids.Add(res[i].id);
                    break;
                }
            }
            for (int i = 0; i < res.Count && gazeCutList.Count < 6; i++)
            {
                if (res[i].id == bakerId || ids.Contains(res[i].id)) continue;
                int t = 1; gazeType.TryGetValue(res[i].id, out t);
                gazeCutList.Add(new GazeCutInfo { resId = res[i].id, faceIdx = Mathf.Clamp(t, 1, 6), foot = res[i].pos });
                ids.Add(res[i].id);
            }
            float[] intervals = { 0.85f, 0.65f, 0.48f, 0.34f, 0.23f, 0.15f };
            cutStartAt = GazeTurnAt + GazeTurnDur + GazeHoldAfterTurn;
            float acc = cutStartAt;
            for (int i = 0; i < gazeCutList.Count; i++)
            {
                gazeCutTimes.Add(acc);
                acc += intervals[Mathf.Min(i, intervals.Length - 1)];
            }
            islandAt = acc;
            turnBackAt = islandAt + GazeIslandHold;
            handoverAt = turnBackAt + GazeTurnBackDur;
        }

        void SetBakerFrame(int f)
        {
            f = Mathf.Clamp(f, 0, 8);
            if (gazeBaker == null || gazeBakerFrame == f) return;
            gazeBakerFrame = f;
            gazeBaker.SetFrame(f);
        }

        void ShowAllCrowd()
        {
            islandShown = 0;
            for (int i = 0; i < gazeCrowd.Count; i++)
            {
                if (gazeCrowd[i] == null || gazeCrowd[i].go == null) continue;
                gazeCrowd[i].go.SetActive(true);
                islandShown++;
            }
        }

        // Fit ortho camera around every visible gaze actor with ~8% margin per side (aspect aware), hard cut.
        void FrameGazeCrowd(Vector3 fallbackPos, float fallbackSize, float t)
        {
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            int n = 0;
            for (int i = 0; i < gazeCrowd.Count; i++)
            {
                R72GazeCrowd c = gazeCrowd[i];
                if (c == null || c.go == null || c.sr == null || !c.go.activeInHierarchy) continue;
                float lx0, lx1, ly0, ly1;
                if (gazeArt == null || !gazeArt.CrowdContentLocalRect(c.crowdIdx, out lx0, out lx1, out ly0, out ly1)) continue;
                float sc = c.go.transform.localScale.x;
                float tilt = c.go.transform.localEulerAngles.z * Mathf.Deg2Rad;
                float cs = Mathf.Cos(tilt), sn = Mathf.Sin(tilt);
                bool fx = c.sr.flipX;
                for (int k = 0; k < 4; k++)
                {
                    float ax = (k & 1) == 0 ? lx0 : lx1;
                    float ay = (k & 2) == 0 ? ly0 : ly1;
                    float px = (fx ? -ax : ax) * sc, py = ay * sc;
                    float wx = c.foot.x + px * cs - py * sn;
                    float wy = c.foot.y + px * sn + py * cs;
                    if (wx < minX) minX = wx; if (wx > maxX) maxX = wx;
                    if (wy < minY) minY = wy; if (wy > maxY) maxY = wy;
                }
                n++;
            }
            islandFitCount = n;
            islandAspect = ViewAspect;
            float z = camT != null ? camT.position.z : -10f;
            if (n == 0)
            {
                islandSize = fallbackSize; islandCamX = fallbackPos.x; islandCamY = fallbackPos.y;
                islandBounds = Vector4.zero; islandPads = Vector4.zero; islandAllInside = false;
                SetCam(fallbackPos, fallbackSize);
                Debug.Log("[R72] gaze island n=0 fallback size=" + fallbackSize.ToString("0.000", CultureInfo.InvariantCulture));
                return;
            }
            float bw = maxX - minX, bh = maxY - minY;
            float keep = 1f - 2f * GazeIslandMargin;
            float size = Mathf.Max(bh * 0.5f / keep, bw * 0.5f / (islandAspect * keep));
            Vector3 pos = new Vector3((minX + maxX) * 0.5f, (minY + maxY) * 0.5f, z);
            SetCam(pos, size);
            float halfW = size * islandAspect, halfH = size;
            float pl = (minX - (pos.x - halfW)) / (2f * halfW);
            float pr = ((pos.x + halfW) - maxX) / (2f * halfW);
            float pt = ((pos.y + halfH) - maxY) / (2f * halfH);
            float pb = (minY - (pos.y - halfH)) / (2f * halfH);
            islandSize = size; islandCamX = pos.x; islandCamY = pos.y;
            islandBounds = new Vector4(minX, minY, maxX, maxY);
            islandPads = new Vector4(pl, pr, pt, pb);
            islandAllInside = pl >= -0.0005f && pr >= -0.0005f && pt >= -0.0005f && pb >= -0.0005f;
            Debug.Log("[R72] gaze island n=" + n + " bounds=" + minX.ToString("0.00", CultureInfo.InvariantCulture) + "," + minY.ToString("0.00", CultureInfo.InvariantCulture)
                + ".." + maxX.ToString("0.00", CultureInfo.InvariantCulture) + "," + maxY.ToString("0.00", CultureInfo.InvariantCulture)
                + " cam=" + pos.x.ToString("0.000", CultureInfo.InvariantCulture) + "," + pos.y.ToString("0.000", CultureInfo.InvariantCulture)
                + " size=" + size.ToString("0.000", CultureInfo.InvariantCulture) + " aspect=" + islandAspect.ToString("0.000", CultureInfo.InvariantCulture)
                + " margin=" + GazeIslandMargin.ToString("0.00", CultureInfo.InvariantCulture)
                + " pads=" + pl.ToString("0.000", CultureInfo.InvariantCulture) + "," + pr.ToString("0.000", CultureInfo.InvariantCulture) + "," + pt.ToString("0.000", CultureInfo.InvariantCulture) + "," + pb.ToString("0.000", CultureInfo.InvariantCulture)
                + " inside=" + islandAllInside + " t=" + t.ToString("0.00", CultureInfo.InvariantCulture));
        }

        void TickStreet(float dt)
        {
            streetT += dt;
            float t = streetT;
            if (t < GazeTurnAt) { SetBakerFrame(0); return; }
            if (t < GazeTurnAt + GazeTurnDur)
            {
                if (!gazeTurnLogged)
                {
                    gazeTurnLogged = true; turnAt = t;
                    if (turnTickClip != null && gazeFx != null)
                        gazeFx.PlayOneShot(turnTickClip, Mathf.Clamp01(AudioManager.SfxVolume * AudioManager.MasterVolume));
                    Debug.Log("[R72] gaze turn start t=" + t.ToString("0.00", CultureInfo.InvariantCulture) + " clock=" + clock.ToString("0.00", CultureInfo.InvariantCulture));
                }
                float u = Mathf.Clamp01((t - GazeTurnAt) / GazeTurnDur);
                SetBakerFrame(Mathf.Min(8, Mathf.FloorToInt(u * 9f)));
                return;
            }
            if (t < cutStartAt)
            {
                SetBakerFrame(8);
                if (!gazeFrontLogged)
                {
                    gazeFrontLogged = true;
                    Debug.Log("[R72] gaze front hold t=" + t.ToString("0.00", CultureInfo.InvariantCulture));
                }
                return;
            }
            if (t < islandAt && gazeCutList.Count > 0)
            {
                int idx = -1;
                for (int i = 0; i < gazeCutTimes.Count; i++) if (t >= gazeCutTimes[i]) idx = i;
                if (idx >= 0 && idx != gazeCutShown)
                {
                    if (idx == 0) cutFirstAt = t;
                    gazeCutShown = idx;
                    var info = gazeCutList[idx];
                    if (gazeBaker != null) gazeBaker.Hide();
                    if (gazeCut != null) gazeCut.Show(info.faceIdx, new Vector3(info.foot.x, info.foot.y + closeBottomCut, 0f), closeUpperWorld);
                    SetCam(new Vector3(info.foot.x, info.foot.y + closeBottomCut + closeSize, closeCamPos.z), closeSize);
                    Debug.Log("[R72] gaze cut " + idx + " face=" + info.faceIdx + " res=" + info.resId + " t=" + t.ToString("0.00", CultureInfo.InvariantCulture));
                }
                return;
            }
            if (t < turnBackAt)
            {
                if (!gazeIslandLogged)
                {
                    gazeIslandLogged = true; islandAtActual = t;
                    if (gazeBaker != null) gazeBaker.Hide();
                    if (gazeCut != null) gazeCut.Hide();
                    ShowAllCrowd();
                    FrameGazeCrowd(exploreTownPos, exploreTownSize, t);
                }
                return;
            }
            if (!gazeTurnBackLogged)
            {
                gazeTurnBackLogged = true;
                Debug.Log("[R72] gaze turnback start t=" + t.ToString("0.00", CultureInfo.InvariantCulture));
            }
            if (!gazeTurnBackDone && t >= turnBackAt + 0.06f)
            {
                gazeTurnBackDone = true;
                for (int i = 0; i < gazeCrowd.Count; i++)
                    if (gazeCrowd[i] != null && gazeCrowd[i].go != null) gazeCrowd[i].go.SetActive(false);
                if (world != null)
                {
                    world.SetGazeResidentsHidden(false);
                    if (bakerId >= 0) world.SetResidentHidden(bakerId, false);
                    world.RefreshResidentsForOpening();
                }
                Debug.Log("[R72] gaze turnback swap t=" + t.ToString("0.00", CultureInfo.InvariantCulture));
            }
            if (t >= handoverAt) FinishOpening();
        }

        void FinishEmptyTown()
        {
            overlay.SetBlack(false);
            Time.timeScale = 1f;
            RestoreOccluders();
            SetCam(exploreTownPos, exploreTownSize);
            if (ctrl != null && ctrl.sim != null) ctrl.sim.r72HoldDamage = false;
            DisposeGazeActors(true);
            if (world != null)
            {
                world.SetGazeResidentsHidden(false);
                if (bakerId >= 0) world.SetResidentHidden(bakerId, false);
                world.SetOpeningActive(false); world.SetStreetWatchMode(false, -1);
            }
            if (hud != null) { hud.SetWidgetsAlphaTarget(1f); hud.SetFogTarget(0.12f); hud.EndOpening(); }
            AudioManager.BeginR71BattleMusic();
            if (cc != null) cc.SetCinematic(false);
            WorldSfxSuppressed = false;
            SimScale = 1f; Active = false; Phase = "done";
            StartBattleLighting();
            Debug.Log("[R72] opening finished skipped=false why=emptyTown focus=" + focus + " real=" + clock.ToString("0.00", CultureInfo.InvariantCulture));
        }

        void FinishOpening()
        {
            if (gazeBaker != null) gazeBaker.Hide();
            if (gazeCut != null) gazeCut.Hide();
            if (world != null)
            {
                world.SetGazeResidentsHidden(false);
                if (bakerId >= 0) world.SetResidentHidden(bakerId, false);
                world.SetStreetWatchMode(false, -1);
                world.SetOpeningActive(false);
            }
            if (ctrl != null && ctrl.sim != null) ctrl.sim.r72HoldDamage = false;
            Time.timeScale = 1f;
            if (cc != null) cc.SetCinematic(false);
            if (hud != null)
            {
                hud.SetWidgetsAlphaTarget(1f);
                hud.SetFogTarget(0.12f);
                hud.EndOpening();
            }
            AudioManager.BeginR71BattleMusic();
            RestoreOccluders();
            StartBattleLighting();
            if (flood != null && flood.Valid) { receding = true; recedeT = 0f; }
            foreach (var kv in layers) if (kv.Value != null) kv.Value.SetFlowAlpha(0.6f);
            WorldSfxSuppressed = false;
            finishReasonTime = clock;
            SimScale = 1f; Active = false; Phase = "done";
            Debug.Log("[R72] opening finished skipped=false why=street focus=" + focus
                + " real=" + clock.ToString("0.00", CultureInfo.InvariantCulture) + " sim=" + (ctrl.sim != null ? ctrl.sim.now.ToString("0.00", CultureInfo.InvariantCulture) : "?")
                + " kiraBranch=" + kiraBranch + " break=" + breakWhy + " push=" + pushWhy
                + " gazeCuts=" + gazeCutTotal + " crowd=" + islandShown + " turnAt=" + turnAt.ToString("0.00", CultureInfo.InvariantCulture)
                + " islandAt=" + islandAtActual.ToString("0.00", CultureInfo.InvariantCulture) + " handover=" + streetT.ToString("0.00", CultureInfo.InvariantCulture));
            DisposeGazeActors(true);
        }

        void DisposeGazeActors(bool disposeArt)
        {
            for (int i = 0; i < gazeCrowd.Count; i++)
            {
                if (gazeCrowd[i] != null && gazeCrowd[i].go != null) Destroy(gazeCrowd[i].go);
                gazeCrowd[i] = null;
            }
            gazeCrowd.Clear();
            if (gazeBaker != null) { gazeBaker.Dispose(); gazeBaker = null; }
            if (gazeCut != null) { gazeCut.Dispose(); gazeCut = null; }
            if (disposeArt && gazeArt != null) { gazeArt.Dispose(); gazeArt = null; }
            gazeType.Clear(); gazeCutList.Clear(); gazeCutTimes.Clear();
        }

        // ============================================================ Kira seal branch

        void StartKiraSeal()
        {
            breakWhy = "kira_seal";
            Phase = "seal"; phaseStart = clock; sealT = 0f;
            sealedHouse = focus;
            farBranch = "seal";
            overlay.HideKira();
            R73HouseLayer fl = FocusLayer;
            if (fl != null) fl.Reset();
            audioLayer.PlayAuxSfx("wl_release", 0.5f);
            if (R7Day10Mode.HasArg("-r72ignorefocus")) { }
            Debug.Log("[R72] kira seal focus=" + focus + " t=" + clock.ToString("0.00", CultureInfo.InvariantCulture));
        }

        void TickSeal(float dt)
        {
            sealT += dt;
            if (sealT < 0.45f) return;
            // Farthest other residence bursts; single residence -> street crack.
            int far = -1; float best = -1f;
            R7BattleWorld.HouseInfo fi;
            Vector3 fa = world.TryGetHouseInfo(focus, out fi) ? fi.anchor : Vector3.zero;
            foreach (int h in residences)
            {
                if (h == focus) continue;
                R7BattleWorld.HouseInfo info;
                if (!world.TryGetHouseInfo(h, out info)) continue;
                float d = (info.anchor - fa).sqrMagnitude;
                if (d > best) { best = d; far = h; }
            }
            RestoreOccluders();
            if (far >= 0)
            {
                farHouse = far; farBranch = "far";
                R73HouseLayer l;
                if (layers.TryGetValue(far, out l)) l.Break(0.4f, 0.04f, 3.0f);
                R7BattleWorld.HouseInfo info;
                if (world.TryGetHouseInfo(far, out info))
                {
                    Vector3 p; float s, c; bool fb;
                    HouseEndpoint(info, out p, out s, out c, out fb);
                    SetCam(p, s);
                }
                audioLayer.PlayBreakSequence(1f);
                Time.timeScale = 1f;
                Phase = "far"; phaseStart = clock; sealT = 0f;
                Debug.Log("[R72] far house burst=" + far + " t=" + clock.ToString("0.00", CultureInfo.InvariantCulture));
            }
            else
            {
                farBranch = "crack";
                Vector3 door, anchor;
                LayerDoorWorld(focus, out door, out anchor);
                Vector3 crack = door + new Vector3(0f, -0.32f, 0f);
                SpawnStreetCrack(crack);
                Vector3 p; float s, c; bool fb;
                R7BattleWorld.HouseInfo fi2;
                if (world.TryGetHouseInfo(focus, out fi2)) HouseEndpoint(fi2, out p, out s, out c, out fb);
                else { EndpointFor(FocusRectWorld(), out p, out s, out c, out fb); }
                p.y -= 0.22f * s;
                SetCam(p, s);
                audioLayer.PlayBreakSequence(0.95f);
                Time.timeScale = 1f;
                Phase = "far"; phaseStart = clock; sealT = 0f;
                Debug.Log("[R72] street crack fallback at " + crack.x.ToString("0.00", CultureInfo.InvariantCulture) + "," + crack.y.ToString("0.00", CultureInfo.InvariantCulture) + " t=" + clock.ToString("0.00", CultureInfo.InvariantCulture));
            }
        }

        Vector3 crackWorld;

        void SpawnStreetCrack(Vector3 pos)
        {
            crackWorld = pos;
            if (art == null || !art.Loaded) return;
            var rootGo = new GameObject("R72_StreetCrack");
            rootGo.transform.position = new Vector3(0f, 0f, 0f);
            // Reuse a house layer-free sprite through a tiny standalone overlay.
            Sprite sp = art.flowSlices["spread"];
            var child = new GameObject("CrackFlow");
            child.transform.SetParent(rootGo.transform, false);
            child.transform.position = pos;
            float sc = 0.46f;
            child.transform.localScale = new Vector3(sc, sc, 1f);
            var sr = child.AddComponent<SpriteRenderer>();
            sr.sprite = sp;
            sr.sortingLayerName = "Ground";
            sr.sortingOrder = 32500;
            var mat = new Material(art.flowShader);
            mat.SetFloat("_Ripple", 1f);
            mat.SetFloat("_DimGlow", 0f);
            mat.SetFloat("_RevealRadius", 0f);
            mat.SetFloat("_AlphaMul", 1f);
            sr.sharedMaterial = mat;
            crackRoot = rootGo; crackSr = sr; crackMat = mat; crackGo = child; crackReveal = 0f; crackSc = sc;
        }

        GameObject crackRoot, crackGo;
        SpriteRenderer crackSr;
        Material crackMat;
        float crackReveal, crackSc;

        void TickFar(float dt)
        {
            sealT += dt;
            if (farBranch == "far" && farHouse >= 0 && sealT >= 0.4f)
            {
                R73HouseLayer l;
                if (layers.TryGetValue(farHouse, out l) && l != null) l.Spread();
            }
            if (crackMat != null && crackReveal < 1f)
            {
                crackReveal = Mathf.MoveTowards(crackReveal, 1f, dt * 1.3f);
                crackMat.SetFloat("_RevealRadius", crackReveal * 1.45f);
            }
            if (sealT >= 1.35f)
            {
                Vector2 src = farBranch == "far" && farHouse >= 0 ? SourceCellForHouse(farHouse) : world.WorldToCell(crackWorld);
                EnterPullout(src, sealedHouse, farHouse);
            }
        }

        Vector2 SourceCellForHouse(int h)
        {
            Vector3 door, anchor;
            if (LayerDoorWorld(h, out door, out anchor))
                return world.WorldToCell(door + new Vector3(0f, -0.18f, 0f));
            return world.WorldToCell(exploreTownPos);
        }

        // ============================================================ camera / occluders / timing

        void SetCam(Vector3 pos, float size)
        {
            if (camT != null) camT.position = new Vector3(pos.x, pos.y, camT.position.z);
            if (cam != null) cam.orthographicSize = Mathf.Max(0.02f, size);
        }

        void TownView(out Vector3 pos, out float size)
        {
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            D10.Snapshot snap = ctrl.snap;
            if (snap != null)
            {
                foreach (D10.SnapshotBuilding b in snap.buildings)
                {
                    Vector3[] pts =
                    {
                        world.CellToWorld(b.x, b.y), world.CellToWorld(b.x + b.w, b.y),
                        world.CellToWorld(b.x, b.y + b.h), world.CellToWorld(b.x + b.w, b.y + b.h)
                    };
                    foreach (Vector3 p in pts)
                    {
                        minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x);
                        minY = Mathf.Min(minY, p.y); maxY = Mathf.Max(maxY, p.y);
                    }
                }
            }
            if (minX > maxX) { pos = camT != null ? camT.position : Vector3.zero; size = 4f; return; }
            float aspect = ViewAspect;
            float ex = (maxX - minX) * 0.5f, ey = (maxY - minY) * 0.5f;
            pos = new Vector3((minX + maxX) * 0.5f, (minY + maxY) * 0.5f, camT != null ? camT.position.z : -10f);
            size = Mathf.Clamp(Mathf.Max(ey, ex / aspect) * 1.15f, 3.2f, 6.8f);
        }

        void CollectOccluders(Vector3 viewPos, float viewSize)
        {
            RestoreOccluders();
            float halfH = viewSize, halfW = viewSize * ViewAspect;
            Bounds vb = new Bounds(new Vector3(viewPos.x, viewPos.y, 0f), new Vector3(halfW * 2f, halfH * 2f, 200f));
            int focusOrder = -999999;
            R7BattleWorld.HouseInfo fi;
            if (focus >= 0 && world.TryGetHouseInfo(focus, out fi)) focusOrder = fi.baseOrder;
            SpriteRenderer[] all = FindObjectsOfType<SpriteRenderer>();
            foreach (SpriteRenderer sr in all)
            {
                if (sr == null || !sr.enabled || !sr.gameObject.activeInHierarchy || sr.sprite == null) continue;
                if (sr.sortingLayerName != "Building") continue;
                if (sr.sortingOrder <= focusOrder + 3) continue;
                Bounds sb = sr.bounds;
                if (sb.size.x < 0.001f || sb.size.y < 0.001f) continue;
                if (!sb.Intersects(vb)) continue;
                if (IsR72Renderer(sr)) continue;
                occs.Add(new Occ { sr = sr, orig = sr.color, cur = 1f, target = 0.16f });
            }
            Debug.Log("[R72] occluders fade=" + occs.Count);
        }

        bool IsR72Renderer(SpriteRenderer sr)
        {
            if (sr.sharedMaterial != null && sr.sharedMaterial.shader != null && sr.sharedMaterial.shader.name == "R72/Flow") return true;
            Transform t = sr.transform;
            while (t != null)
            {
                if (t.name.StartsWith("R72House_") || t.name == "[R72Baker]" || t.name == "R72_StreetCrack") return true;
                t = t.parent;
            }
            return false;
        }

        void RestoreOccluders()
        {
            for (int i = 0; i < occs.Count; i++) occs[i].target = 1f;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (battleLightStarted && nightGrade != null)
            {
                battleLightT += dt / BattleLightDur;
                float k = Mathf.Clamp01(battleLightT);
                float e = k * k * (3f - 2f * k);
                if (world != null) world.ApplyBattleLighting(e);
                nightGrade.strength = 1f - e;
                if (k >= 1f)
                {
                    Destroy(nightGrade);
                    nightGrade = null;
                    battleLightStarted = false;
                }
            }
            if (nightGrade != null && ctrl != null && ctrl.sim != null && (ctrl.sim.ended || ctrl.finished))
            {
                Destroy(nightGrade);
                nightGrade = null;
            }
            if (occs.Count > 0)
            {
                for (int i = occs.Count - 1; i >= 0; i--)
                {
                    Occ o = occs[i];
                    if (o.sr == null) { occs.RemoveAt(i); continue; }
                    if (!Mathf.Approximately(o.cur, o.target))
                    {
                        o.cur = Mathf.MoveTowards(o.cur, o.target, dt / (o.target < o.cur ? 0.22f : 0.35f));
                        Color c = o.orig; c.a = o.orig.a * o.cur;
                        o.sr.color = c;
                    }
                    else if (o.target >= 0.999f) { o.sr.color = o.orig; occs.RemoveAt(i); }
                }
            }
            if (receding && flood != null)
            {
                recedeT += dt;
                flood.SetRecede(Mathf.Clamp01(recedeT / 1.6f));
                if (recedeT >= 1.6f) receding = false;
            }
        }

        void OnHouseDestroyed(int house)
        {
            R73HouseLayer l;
            if (layers.TryGetValue(house, out l) && l != null) l.Hide();
        }

        // ============================================================ skip / cleanup

        public void Skip()
        {
            if (!Active) return;
            skippedFinish = true;
            FinishAborted(true, "skip");
        }

        public void ForceEnd()
        {
            if (!Active) return;
            skippedFinish = true;
            FinishAborted(false, "force");
        }

        void FinishAborted(bool skipped, string why)
        {
            Active = false; SimScale = 1f; Phase = "done";
            if (overlay != null) { overlay.SetBlack(false); overlay.HideKira(); }
            if (audioLayer != null) audioLayer.StopAll();
            DisposeGazeActors(true);
            if (ctrl != null && ctrl.sim != null) ctrl.sim.r72HoldDamage = false;
            if (world != null)
            {
                world.SetGazeResidentsHidden(false);
                if (bakerId >= 0) world.SetResidentHidden(bakerId, false);
                bakerId = -1;
                world.SetStreetWatchMode(false, -1);
                world.SetOpeningActive(false);
                world.OnHouseDestroyedR72 = null;
            }
            Time.timeScale = 1f;
            RestoreOccludersNow();
            if (cc != null) cc.SetCinematic(false);
            if (hud != null)
            {
                hud.SetWidgetsAlphaTarget(1f);
                hud.SetFogTarget(0.12f);
                hud.EndOpening();
            }
            AudioManager.BeginR71BattleMusic();
            StartBattleLighting();
            if (flood != null) { flood.Dispose(); flood = null; }
            if (world != null) world.RestoreRoadsFromFlood();
            DisposeLayers();
            if (crackMat != null) { Destroy(crackMat); crackMat = null; }
            if (crackGo != null) { Destroy(crackGo); crackGo = null; }
            if (crackRoot != null) { Destroy(crackRoot); crackRoot = null; }
            if (overlay != null) { overlay.Dispose(); overlay = null; }
            WorldSfxSuppressed = false;
            Debug.Log("[R72] opening finished skipped=" + skipped + " why=" + why + " focus=" + focus
                + " real=" + clock.ToString("0.00", CultureInfo.InvariantCulture) + " sim=" + (ctrl != null && ctrl.sim != null ? ctrl.sim.now.ToString("0.00", CultureInfo.InvariantCulture) : "?"));
        }

        void RestoreOccludersNow()
        {
            for (int i = 0; i < occs.Count; i++) if (occs[i].sr != null) occs[i].sr.color = occs[i].orig;
            occs.Clear();
        }

        void DisposeLayers()
        {
            foreach (var kv in layers) if (kv.Value != null) kv.Value.Dispose();
            layers.Clear();
        }

        void OnDestroy()
        {
            WorldSfxSuppressed = false;
            if (Active)
            {
                Active = false; SimScale = 1f;
                Time.timeScale = 1f;
                if (ctrl != null && ctrl.sim != null) ctrl.sim.r72HoldDamage = false;
                DisposeGazeActors(true);
                if (world != null)
                {
                    world.SetGazeResidentsHidden(false);
                    if (bakerId >= 0) world.SetResidentHidden(bakerId, false);
                    world.SetStreetWatchMode(false, -1);
                    world.SetOpeningActive(false);
                    world.OnHouseDestroyedR72 = null;
                }
                if (cc != null) cc.SetCinematic(false);
                if (world != null) world.RestoreRoadsFromFlood();
            }
            RestoreOccludersNow();
            if (audioLayer != null) audioLayer.StopAll();
            if (crackMat != null) Destroy(crackMat);
            if (crackGo != null) Destroy(crackGo);
            if (crackRoot != null) Destroy(crackRoot);
            if (flood != null) flood.Dispose();
            DisposeLayers();
            if (overlay != null) overlay.Dispose();
            if (art != null) art.Dispose();
            if (limiter != null) Destroy(limiter);
            if (nightGrade != null) Destroy(nightGrade);
        }

        public Dictionary<string, object> Report()
        {
            var r = new Dictionary<string, object>
            {
                ["phase"] = Phase,
                ["clock"] = Math.Round(clock, 2),
                ["focus"] = focus,
                ["focusKey"] = focus >= 0 && layers.ContainsKey(focus) ? layers[focus].key : "",
                ["residences"] = residences.Count,
                ["layers"] = layers.Count,
                ["pushWhy"] = pushWhy,
                ["breakWhy"] = breakWhy,
                ["lockCoverage"] = Math.Round(lockCov, 4),
                ["endpointCoverage"] = Math.Round(endpointCov, 4),
                ["endpointFullBody"] = endpointFullBody,
                ["focusLoopStarted"] = focusLoopStarted,
                ["focusLoopReason"] = focusLoopReason,
                ["freezeT"] = Math.Round(freezeT, 2),
                ["freezeMusicCutAt"] = Math.Round(freezeMusicCutAt, 2),
                ["freezeRedAt"] = Math.Round(freezeRedAt, 2),
                ["freezeKnock1At"] = Math.Round(freezeKnock1At, 2),
                ["freezeKnock2At"] = Math.Round(freezeKnock2At, 2),
                ["kiraBranch"] = kiraBranch,
                ["kiraAllowed"] = R7Day10Flow.KiraAllowed,
                ["farBranch"] = farBranch,
                ["farHouse"] = farHouse,
                ["sealedHouse"] = sealedHouse,
                ["cutHouses"] = new List<object>(cutHouses.ConvertAll(x => (object)x)),
                ["floodValid"] = flood != null && flood.Valid,
                ["floodStats"] = flood != null ? flood.Stats : "",
                ["floodProgress"] = Math.Round(floodProgress, 3),
                ["prewarmSim"] = Math.Round(prewarmSim, 2),
                ["prewarmResidents"] = prewarmResidents,
                ["prewarmDamage"] = prewarmDamage,
                ["bakerId"] = bakerId,
                ["bakerVariant"] = bakerVariant,
                ["bakerHeight"] = Math.Round(bakerHeight, 3),
                ["emptyTown"] = emptyTown,
                ["streetRevealAt"] = Math.Round(streetRevealAt, 2),
                ["turnAt"] = Math.Round(turnAt, 2),
                ["cutFirstAt"] = Math.Round(cutFirstAt, 2),
                ["islandAt"] = Math.Round(islandAtActual, 2),
                ["cutCount"] = gazeCutTotal,
                ["crowdTotal"] = gazeCrowdTotal,
                ["crowdShown"] = islandShown,
                ["layersR73"] = LayersR73,
                ["layersR72Fallback"] = LayersR72Fallback,
                ["focusMode"] = focus >= 0 && layers.ContainsKey(focus) ? layers[focus].Mode : "",
                ["focusState"] = focus >= 0 && layers.ContainsKey(focus) ? layers[focus].CurrentState : "",
                ["islandFitN"] = islandFitCount,
                ["islandSize"] = Math.Round(islandSize, 3),
                ["islandCam"] = new List<object> { Math.Round(islandCamX, 3), Math.Round(islandCamY, 3) },
                ["islandBounds"] = new List<object> { Math.Round(islandBounds.x, 3), Math.Round(islandBounds.y, 3), Math.Round(islandBounds.z, 3), Math.Round(islandBounds.w, 3) },
                ["islandPads"] = new List<object> { Math.Round(islandPads.x, 4), Math.Round(islandPads.y, 4), Math.Round(islandPads.z, 4), Math.Round(islandPads.w, 4) },
                ["islandMargin"] = GazeIslandMargin,
                ["islandAspect"] = Math.Round(islandAspect, 3),
                ["islandAllInside"] = islandAllInside,
                ["kiraGazeHook"] = kiraGazeHook,
                ["stage"] = stageReport,
                ["gazeAssign"] = gazeAssignLog,
                ["finishAt"] = Math.Round(finishReasonTime, 2),
                ["skipped"] = skippedFinish,
                ["timeScale"] = Time.timeScale,
            };
            return r;
        }
    }
}
