using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FlashbackR6
{
    public class FlashbackR6Player : MonoBehaviour
    {
        public const float DefaultAspect = 1846f / 852f;
        private const float FinishFadeSeconds = 0.22f;
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static bool BackgroundPauseEnabled = true;
        public static FlashbackR6Player Instance { get; private set; }

        private FlashbackR6View view;
        private bool viewBuilt;
        private FlashbackR6Session session = new FlashbackR6Session();
        private readonly FlashbackR6Audio audio = new FlashbackR6Audio();
        private FlashbackR6Options options = new FlashbackR6Options();
        private FlashbackR6DayPlan plan;
        private Action<FlashbackFinishReason> onDone;

        private readonly Dictionary<int, Texture2D> liveTextures = new Dictionary<int, Texture2D>();
        private readonly HashSet<int> prefetchedLive = new HashSet<int>();
        private ResourceRequest prefetchRequest;
        private int prefetchIndex = -1;
        private readonly List<ResourceRequest> staleRequests = new List<ResourceRequest>();
        private Texture2D prevTex;
        private int prevShotIndex = -1;
        private bool dissolveActive;
        private int currentShot = -1;
        private bool pendingFinish;
        private float finishTimer;
        private FlashbackFinishReason finalReason;
        private float savedTimeScale = 1f;
        private bool hasSavedTimeScale;

        private bool pollPointerActive;
        private bool pollPointerTouch;
        private int pollTouchId;
        private bool debugHidePause;

        private int autoShowDay;
        private FlashbackR6Options autoShowOptions;
        private float autoShowAt;
        private bool autoShowDone;

        public bool Showing { get; private set; }
        public FlashbackR6Session Session { get { return session; } }
        public FlashbackR6Options Options { get { return options; } }
        public FlashbackR6DayPlan Plan { get { return plan; } }
        public FlashbackR6View View { get { return view; } }
        public FlashbackR6Audio AudioEngine { get { return audio; } }
        public int CurrentShotIndex { get { return currentShot; } }
        public int LiveTextureCount { get { return liveTextures.Count; } }
        public int PrefetchHits { get; private set; }
        public int SyncLoads { get; private set; }
        public float LastLoadMs { get; private set; }
        public int TotalFinished { get; private set; }
        public FlashbackFinishReason LastFinishReason { get; private set; }
        public string LastMissingArt { get; private set; } = "";
        public readonly List<string> ShotLoadLog = new List<string>();
        public readonly List<string> ShotLog = new List<string>();
        public readonly List<string> CueLog = new List<string>();
        public readonly List<string> ErrorLog = new List<string>();
        public event Action<FlashbackFinishReason> OnFinished;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            try { audio.Dispose(); } catch (Exception e) { Debug.LogWarning("[FlashbackR6] dispose audio: " + e.Message); }
            if (view != null) view.DisposeCreatedTextures();
            if (hasSavedTimeScale)
            {
                Time.timeScale = savedTimeScale;
                hasSavedTimeScale = false;
            }
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (Showing) session.RequestFinish(FlashbackFinishReason.Aborted);
        }

        public void ScheduleAutoShow(int day, FlashbackR6Options opts)
        {
            autoShowDay = day;
            autoShowOptions = opts ?? new FlashbackR6Options();
            autoShowAt = Time.realtimeSinceStartup + 0.45f;
            autoShowDone = false;
        }

        private void EnsureView()
        {
            if (viewBuilt) return;
            viewBuilt = true;
            view = new FlashbackR6View();
            view.Build(transform);
            view.SetActive(false);
        }

        public bool BeginShow(FlashbackR6DayPlan dayPlan, FlashbackR6Options opts, Action<FlashbackFinishReason> done)
        {
            if (Showing)
            {
                Debug.LogWarning("[FlashbackR6] 已在播放，忽略重复触发");
                return false;
            }
            if (dayPlan == null || dayPlan.shots == null || dayPlan.shots.Length == 0) return false;
            EnsureView();
            view.RebindCreatedTextures();
            plan = dayPlan;
            options = opts ?? new FlashbackR6Options();
            onDone = done;
            ShotLoadLog.Clear();
            ShotLog.Clear();
            CueLog.Clear();
            ErrorLog.Clear();
            LastMissingArt = "";
            PrefetchHits = 0;
            SyncLoads = 0;
            LastLoadMs = 0f;
            pendingFinish = false;
            finishTimer = 0f;
            finalReason = FlashbackFinishReason.None;
            currentShot = -1;
            prefetchedLive.Clear();
            prevTex = null;
            prevShotIndex = -1;
            dissolveActive = false;
            pollPointerActive = false;
            pollPointerTouch = false;
            debugHidePause = false;

            savedTimeScale = Time.timeScale;
            hasSavedTimeScale = true;
            Time.timeScale = 0f;

            session = new FlashbackR6Session();
            session.Begin(plan, options);
            session.OnFinish += HandleSessionFinish;
            session.OnPauseChanged += HandlePauseChanged;
            session.OnLoop += HandleLoop;
            session.OnCue += HandleCue;

            view.SetActive(true);
            view.SetVisible(true, 0f);
            view.HidePause();
            view.SetSkipState(0f, false, 0f);
            view.RefreshLayout(DefaultAspect, FlashbackR6Data.LookFor(plan.shots[session.shotIndex].file).slot, true);
            session.skipRect = view.SkipHitBottomLeft;

            audio.Begin(transform, plan, options);
            Showing = true;
            if (!EnterShot(session.shotIndex))
            {
                // first shot missing: fallback immediately
                BeginFinishPending(FlashbackFinishReason.Fallback);
                AdvanceFinish(FinishFadeSeconds);
                return true;
            }
            return true;
        }

        private void HandleSessionFinish(FlashbackFinishReason reason)
        {
            if (pendingFinish) return;
            pendingFinish = true;
            finishTimer = 0f;
            finalReason = reason;
            if (reason == FlashbackFinishReason.Fallback) CueLog.Add("finish=fallback");
        }

        private void HandleCue(int shotIndex)
        {
            string entry = "day=" + plan.day + " shot=" + shotIndex + " t=" + session.elapsed.ToString("0.00", Inv);
            CueLog.Add(entry);
            audio.OnCue(shotIndex, session.elapsed);
        }

        private void HandlePauseChanged(bool paused)
        {
            if (paused) audio.Pause();
            else audio.Resume();
        }

        private void HandleLoop()
        {
            audio.OnLoop();
            view.EndDissolve();
            view.ClearUnder();
            prevTex = null;
            prevShotIndex = -1;
            dissolveActive = false;
        }

        private void Update()
        {
            PollPrefetch();
            if (!Showing)
            {
                if (autoShowDay > 0 && !autoShowDone && Time.realtimeSinceStartup >= autoShowAt)
                {
                    autoShowDone = true;
                    int day = autoShowDay;
                    autoShowDay = 0;
                    if (!FlashbackR6Runtime.DebugStartShowcase(day, autoShowOptions, null))
                        Debug.LogWarning("[FlashbackR6] 自动展示启动失败");
                }
                return;
            }

            float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0f, 0.5f);
            if (pendingFinish)
            {
                AdvanceFinish(dt);
                return;
            }

            if (!options.injectInput) PollInput();
            session.Tick(dt);
            if (pendingFinish)
            {
                AdvanceFinish(dt);
                return;
            }
            if (session.shotIndex != currentShot)
            {
                if (!EnterShot(session.shotIndex))
                {
                    AdvanceFinish(0f);
                    return;
                }
            }
            RenderFrame(dt);
        }

        private void PollPrefetch()
        {
            if (prefetchRequest != null && prefetchRequest.isDone)
            {
                int idx = prefetchIndex;
                ResourceRequest req = prefetchRequest;
                prefetchRequest = null;
                prefetchIndex = -1;
                if (idx >= 0 && Showing)
                {
                    Texture2D t = req.asset as Texture2D;
                    if (t != null)
                    {
                        liveTextures[idx] = t;
                        prefetchedLive.Add(idx);
                    }
                }
                else
                {
                    Texture2D t = req.asset as Texture2D;
                    if (t != null) Resources.UnloadAsset(t);
                }
            }
            for (int i = staleRequests.Count - 1; i >= 0; i--)
            {
                ResourceRequest r = staleRequests[i];
                if (r == null) { staleRequests.RemoveAt(i); continue; }
                if (!r.isDone) continue;
                Texture2D t = r.asset as Texture2D;
                if (t != null)
                {
                    bool live = false;
                    foreach (var kv in liveTextures)
                        if (kv.Value == t) { live = true; break; }
                    if (!live) Resources.UnloadAsset(t);
                }
                staleRequests.RemoveAt(i);
            }
        }

        private void StartPrefetch(int idx)
        {
            if (plan == null || idx < 0 || idx >= plan.shots.Length) return;
            if (liveTextures.ContainsKey(idx)) return;
            if (prefetchRequest != null && prefetchIndex == idx) return;
            if (prefetchRequest != null)
            {
                if (prefetchRequest.isDone)
                {
                    Texture2D t = prefetchRequest.asset as Texture2D;
                    if (t != null) Resources.UnloadAsset(t);
                }
                else staleRequests.Add(prefetchRequest);
                prefetchRequest = null;
                prefetchIndex = -1;
            }
            string stem = FlashbackR6Data.ArtStem(plan.shots[idx].file);
            if (options.ArtMissing(stem)) return;
            prefetchIndex = idx;
            prefetchRequest = Resources.LoadAsync<Texture2D>(FlashbackR6Data.ArtResourcePath(plan.shots[idx].file));
        }

        private Texture2D Acquire(int idx, out bool missing)
        {
            missing = false;
            FlashbackR6Shot shot = plan.shots[idx];
            string stem = FlashbackR6Data.ArtStem(shot.file);
            if (options.ArtMissing(stem))
            {
                missing = true;
                LastMissingArt = stem;
                ShotLoadLog.Add(stem + " simulated-missing");
                return null;
            }
            if (liveTextures.TryGetValue(idx, out Texture2D have) && have != null)
            {
                if (prefetchedLive.Remove(idx))
                {
                    PrefetchHits++;
                    ShotLoadLog.Add(stem + " prefetched");
                }
                return have;
            }
            Texture2D tex = null;
            bool fromPrefetch = false;
            if (prefetchRequest != null && prefetchIndex == idx)
            {
                ResourceRequest req = prefetchRequest;
                prefetchRequest = null;
                prefetchIndex = -1;
                if (req.isDone)
                {
                    tex = req.asset as Texture2D;
                    fromPrefetch = tex != null;
                }
                else
                {
                    staleRequests.Add(req);
                }
            }
            if (tex == null)
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                tex = Resources.Load<Texture2D>(FlashbackR6Data.ArtResourcePath(shot.file));
                sw.Stop();
                LastLoadMs = (float)sw.Elapsed.TotalMilliseconds;
                SyncLoads++;
                ShotLoadLog.Add(stem + " sync loadMs=" + LastLoadMs.ToString("0.00", Inv));
            }
            else
            {
                PrefetchHits++;
                ShotLoadLog.Add(stem + " prefetched");
            }
            if (tex == null)
            {
                missing = true;
                LastMissingArt = stem;
                ShotLoadLog.Add(stem + " MISSING");
                return null;
            }
            liveTextures[idx] = tex;
            return tex;
        }

        private bool EnterShot(int idx)
        {
            FlashbackR6Shot shot = plan.shots[idx];
            Texture2D tex = Acquire(idx, out bool missing);
            if (missing || tex == null)
            {
                string msg = "缺图，回退旧演出: " + shot.file;
                ErrorLog.Add(msg);
                Debug.LogWarning("[FlashbackR6] " + msg);
                session.RequestFinish(FlashbackFinishReason.Fallback);
                return false;
            }
            int prevIdx = -1;
            if (FlashbackR6Data.IsDissolveInto(plan.day, idx) && options.fxDissolve && idx > 0
                && liveTextures.TryGetValue(idx - 1, out Texture2D pt) && pt != null)
                prevIdx = idx - 1;

            view.ClearShotTextures();
            view.ClearUnder();
            prevTex = null;
            prevShotIndex = -1;
            dissolveActive = false;
            ReleaseAllExcept(idx, prevIdx, prefetchIndex);

            FlashbackShotLook look = FlashbackR6Data.LookFor(shot.file);
            view.SetBackdrop(look.boxTone);
            view.SetShot(tex, shot, 0f, options.fxZoom, options.reduceMotion);
            if (prevIdx >= 0)
            {
                prevTex = liveTextures[prevIdx];
                prevShotIndex = prevIdx;
                dissolveActive = true;
                view.SetDissolve(prevTex, plan.shots[prevIdx], 0f, options.fxZoom, options.reduceMotion);
            }
            view.ConfigureParticles(plan.day, idx, options.fxParticles);
            audio.OnShotEntered(idx);
            currentShot = idx;
            ShotLog.Add("t=" + session.elapsed.ToString("0.00", Inv) + " shot=" + idx + " " + FlashbackR6Data.ArtStem(shot.file));
            StartPrefetch(idx + 1);
            return true;
        }

        private void ReleaseTexture(int idx)
        {
            prefetchedLive.Remove(idx);
            if (!liveTextures.TryGetValue(idx, out Texture2D t)) return;
            liveTextures.Remove(idx);
            if (t != null) Resources.UnloadAsset(t);
        }

        private void ReleaseAllExcept(int keepA, int keepB, int keepC)
        {
            if (liveTextures.Count == 0) return;
            var keys = new List<int>(liveTextures.Keys);
            for (int i = 0; i < keys.Count; i++)
            {
                int k = keys[i];
                if (k == keepA || k == keepB || k == keepC) continue;
                ReleaseTexture(k);
            }
        }

        private void RenderFrame(float dt)
        {
            FlashbackR6Shot shot = plan.shots[session.shotIndex];
            FlashbackShotLook look = FlashbackR6Data.LookFor(shot.file);
            Texture2D curTex = liveTextures.TryGetValue(currentShot, out Texture2D ct) ? ct : null;
            float aspect = curTex != null && curTex.height > 0 ? curTex.width / (float)curTex.height : DefaultAspect;
            view.RefreshLayout(aspect, look.slot, false);
            session.skipRect = view.SkipHitBottomLeft;

            view.SetShot(curTex, shot, session.shotLocal, options.fxZoom, options.reduceMotion);
            if (dissolveActive && prevTex != null && prevShotIndex >= 0)
            {
                if (!options.fxDissolve || session.shotLocal >= FlashbackR6Data.DissolveSeconds
                    || !FlashbackR6Data.IsDissolveInto(plan.day, currentShot))
                {
                    view.EndDissolve();
                    ReleaseTexture(prevShotIndex);
                    prevTex = null;
                    prevShotIndex = -1;
                    dissolveActive = false;
                }
                else
                {
                    float k = FlashbackR6Data.Smooth(session.shotLocal / FlashbackR6Data.DissolveSeconds);
                    view.SetDissolve(prevTex, plan.shots[prevShotIndex], k, options.fxZoom, options.reduceMotion);
                }
            }

            float fade = FlashbackR6Data.FadeAlphaAt(session.elapsed, plan.total);
            view.SetFade(fade);
            audio.SetFade(fade);
            view.SetEffects(look, options.fxLight, options.fxParticles, session.elapsed, session.paused ? 0f : dt, session.paused);
            FlashbackR6Line line = session.ActiveLine();
            view.SetSubtitle(line, line != null, dt, look.slot);
            view.SetSkipState(session.skipProgress, session.skipHolding, dt);
            if (debugHidePause) view.HidePause();
            else view.SetPaused(session.paused, session.pausedByBackground, dt);
        }

        private void BeginFinishPending(FlashbackFinishReason reason)
        {
            if (pendingFinish) return;
            pendingFinish = true;
            finishTimer = 0f;
            finalReason = reason;
        }

        private void AdvanceFinish(float dt)
        {
            finishTimer += dt;
            float k = Mathf.Clamp01(finishTimer / FinishFadeSeconds);
            float minFade = 1f - FlashbackR6Data.Smooth(k);
            float baseFade = plan != null ? FlashbackR6Data.FadeAlphaAt(session.elapsed, plan.total) : 0f;
            float fade = Mathf.Min(baseFade, minFade);
            view.SetFade(fade);
            audio.SetFade(fade);
            if (k >= 1f) CompleteShow();
        }

        private void CompleteShow()
        {
            if (!Showing) return;
            Showing = false;
            pendingFinish = false;
            pollPointerActive = false;
            FlashbackFinishReason reason = finalReason;
            LastFinishReason = reason;
            TotalFinished++;
            Action<FlashbackFinishReason> cb = onDone;
            onDone = null;
            try
            {
                if (cb != null) cb(reason);
            }
            catch (Exception e)
            {
                Debug.LogError("[FlashbackR6] onDone exception: " + e);
                ErrorLog.Add("onDone: " + e.Message);
            }
            if (prefetchRequest != null)
            {
                if (!prefetchRequest.isDone) staleRequests.Add(prefetchRequest);
                prefetchRequest = null;
                prefetchIndex = -1;
            }
            view.ClearShotTextures();
            view.ClearUnder();
            view.EndDissolve();
            ReleaseAllExcept(-1, -1, -1);
            prevTex = null;
            prevShotIndex = -1;
            dissolveActive = false;
            try { audio.StopAndRelease(); }
            catch (Exception e) { Debug.LogWarning("[FlashbackR6] audio release: " + e.Message); }
            if (hasSavedTimeScale)
            {
                Time.timeScale = savedTimeScale;
                hasSavedTimeScale = false;
            }
            view.HidePause();
            view.SetVisible(false, 0f);
            view.SetSkipState(0f, false, 0f);
            view.DisposeCreatedTextures();
            currentShot = -1;
            session.skipRect = new Rect();
            try { OnFinished?.Invoke(reason); }
            catch (Exception e) { Debug.LogWarning("[FlashbackR6] OnFinished: " + e.Message); }
        }

        private void PollInput()
        {
            if (Input.touchCount > 0)
            {
                Touch t = Input.GetTouch(0);
                if (!pollPointerActive)
                {
                    if (t.phase == TouchPhase.Began)
                    {
                        pollPointerActive = true;
                        pollPointerTouch = true;
                        pollTouchId = t.fingerId;
                        session.PointerDown(t.fingerId, t.position);
                    }
                }
                else if (pollPointerTouch && t.fingerId == pollTouchId)
                {
                    if (t.phase == TouchPhase.Moved || t.phase == TouchPhase.Stationary) session.PointerMove(t.fingerId, t.position);
                    else if (t.phase == TouchPhase.Ended) { session.PointerUp(t.fingerId, t.position, false); pollPointerActive = false; }
                    else if (t.phase == TouchPhase.Canceled) { session.PointerUp(t.fingerId, t.position, true); pollPointerActive = false; }
                }
                return;
            }
            if (pollPointerTouch && pollPointerActive)
            {
                session.CancelPointer();
                pollPointerActive = false;
                pollPointerTouch = false;
            }
            if (Input.GetMouseButtonDown(0))
            {
                pollPointerActive = true;
                pollPointerTouch = false;
                session.PointerDown(0, Input.mousePosition);
            }
            else if (pollPointerActive && Input.GetMouseButton(0))
            {
                session.PointerMove(0, Input.mousePosition);
            }
            else if (pollPointerActive && Input.GetMouseButtonUp(0))
            {
                session.PointerUp(0, Input.mousePosition, false);
                pollPointerActive = false;
            }
            else if (pollPointerActive && !Input.GetMouseButton(0))
            {
                session.CancelPointer();
                pollPointerActive = false;
            }
        }

        private void OnApplicationPause(bool paused)
        {
            if (!Showing || !BackgroundPauseEnabled) return;
            if (paused) HandleBackgroundPause();
            else session.OnForeground();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!Showing || !BackgroundPauseEnabled) return;
            if (hasFocus) session.OnForeground();
            else HandleBackgroundPause();
        }

        private void HandleBackgroundPause()
        {
            pollPointerActive = false;
            session.OnBackground(true);
        }

        public void DebugPointerDown(int id, Vector2 pos)
        {
            if (Showing) session.PointerDown(id, pos);
        }

        public void DebugPointerMove(int id, Vector2 pos)
        {
            if (Showing) session.PointerMove(id, pos);
        }

        public void DebugPointerUp(int id, Vector2 pos, bool canceled = false)
        {
            if (Showing) session.PointerUp(id, pos, canceled);
        }

        public void DebugCancelPointer()
        {
            if (Showing) session.CancelPointer();
        }

        public void DebugBackground(bool background)
        {
            if (!Showing) return;
            if (background) HandleBackgroundPause();
            else session.OnForeground();
        }

        public void DebugRequestSkip()
        {
            if (Showing) session.RequestSkip();
        }

        public void DebugRequestFinish(FlashbackFinishReason reason)
        {
            if (Showing) session.RequestFinish(reason);
        }

        public Vector2 DebugSkipCenter()
        {
            Rect r = session.skipRect;
            return new Vector2(r.center.x, r.center.y);
        }

        public Vector2 DebugScreenCenter()
        {
            return new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
        }

        public bool DebugSetPaused(bool paused)
        {
            if (!Showing) return false;
            session.DebugTogglePause(paused);
            return true;
        }

        public void DebugSetFx(FlashbackR6Options o)
        {
            if (o == null) return;
            options.fxZoom = o.fxZoom;
            options.fxLight = o.fxLight;
            options.fxParticles = o.fxParticles;
            options.fxDissolve = o.fxDissolve;
            options.reduceMotion = o.reduceMotion;
        }

        public void DebugSetHidePause(bool hide)
        {
            debugHidePause = hide;
            if (hide && view != null) view.HidePause();
        }

        public string DebugState()
        {
            return "showing=" + Showing + " day=" + (plan != null ? plan.day : 0) + " shot=" + session.shotIndex
                + " current=" + currentShot + " elapsed=" + session.elapsed.ToString("0.00", Inv)
                + " paused=" + session.paused + " bg=" + session.pausedByBackground
                + " finishCount=" + session.finishCount + " reason=" + session.finishReason
                + " timeScale=" + Time.timeScale.ToString("0.00", Inv)
                + " liveTex=" + liveTextures.Count + " stale=" + staleRequests.Count
                + " audio=" + audio.DebugSummary();
        }
    }
}
