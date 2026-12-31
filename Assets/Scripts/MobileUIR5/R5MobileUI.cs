using System.Collections.Generic;
using EconomyR3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MobileUIR5
{
    // R5 mobile management UI owner: builds the widget tree over the legacy HUD, owns touch routing,
    // speed/pause, day-intro handoff and data mirrors. All business numbers come from R3 / GameManager.
    public class R5MobileUI : MonoBehaviour
    {
        public static R5MobileUI Instance;
        public static bool ForceOn;
        private static int argsForce = -1;

        public RectTransform root;
        public RectTransform safeRoot;
        public RectTransform overlayLayer;
        public RectTransform hudLayer;
        public RectTransform dayLayer;
        public RectTransform dropTopLayer;

        public BuildManager bm;
        public PauseMenu pauseMenu;
        public R5WorldOverlay overlay;
        public R5TopBar topBar;
        public R5Catalog catalog;
        public R5Detail detail;
        public R5PlacementUi placement;
        public R5PlanUi planUi;
        public R5KiraWidget kira;
        public R5ComboCeremony comboCeremony;
        public R5ComboBook comboBook;
        public R5StatusOverlay statusOverlay;
        public R5ActionBar actionBar;
        public R5DayIntro dayIntro;
        public R5Touch touch;
        public R5DropLayer dropLayer;
        public R5QuestPanel questPanel;
        public R5LegacySuppressor suppressor;
        public R5DebugOverlay debug;
        public R5BoundsOverlay boundsOverlay;

        public R5Metrics Meta { get { return meta; } }
        private R5Metrics meta;
        private Canvas canvas;
        private CanvasGroup hudGroup;
        public bool Active { get; private set; }
        public bool HudVisible { get; private set; }
        public bool PointerIsTouch;
        public int SpeedIndex { get { return R5TimeControl.SpeedIndex; } }
        public static readonly float[] SpeedValues = { 0f, 1f, 2f };
        public CameraController CameraCtrl { get; private set; }
        public GridSystem Grid { get { return bm != null ? bm.GetGrid() : null; } }
        public float CanvasScale { get { return canvas != null ? Mathf.Max(0.01f, canvas.scaleFactor) : 1f; } }

        private bool owning;
        private bool pausedByR5;
        private bool settingsFromTopBar;
        private int pendingDayStart = -1;
        private string pendingSettleText;
        private RectTransform tutorialObjRt;
        private Image tutorialObjBg;
        private TextMeshProUGUI tutorialObjText;
        private string tutorialObjective = "";
        private Vector2 nudgeRemaining;
        private Rect lastRootRect;
        private Rect lastSafeNorm;
        private bool metricsValid;
        private bool built;

        // toast
        private RectTransform toastRt;
        private CanvasGroup toastGroup;
        private Image toastBg;
        private TextMeshProUGUI toastText;
        private float toastTimer, toastAnim, toastDur;
        private float toastW;
        private string lastToast = "";
        private readonly List<string> toastLog = new List<string>();
        public string LastToast { get { return lastToast; } }
        public IList<string> ToastLog { get { return toastLog; } }

        // placement return state
        private int returnCat, returnPage;
        private bool returnTrueOn;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "SampleScene") Ensure();
        }

        private static void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
        {
            if (scene.name == "SampleScene") Ensure();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            ForceOn = false;
            argsForce = -1;
            R5TownArt.Reset();
            R5DropArt.Reset();
            R5TimeControl.Reset();
        }

        private static bool ArgsForceOn()
        {
            if (argsForce >= 0) return argsForce == 1;
            bool on = false;
            try
            {
                string[] args = System.Environment.GetCommandLineArgs();
                for (int i = 0; i < args.Length; i++)
                {
                    string a = args[i];
                    if (a == "-r5scenario" || a == "-r5debug" || a == "-r5frames" || a == "-r5bounds"
                        || a == "-noPrologue" || a == FreeBuildMode.Flag) { on = true; break; }
                }
            }
            catch { }
            argsForce = on ? 1 : 0;
            return on;
        }

        private static bool EngageFlow()
        {
            // R5 只接管正式流程进入的游戏场景；直接加载 SampleScene 保留旧 UI
            return ForceOn || ArgsForceOn() || FreeBuildMode.Wanted
                || PrologueBridge.SessionActive || PrologueBridge.TailActive || PrologueBridge.TutorialActive
                || PrologueBridge.MenuEnterPending || GameManager.ShouldLoadGame;
        }

        private static void Ensure()
        {
            if (!EngageFlow()) return;
            if (FindObjectOfType<R5MobileUI>() != null) return;
            var go = new GameObject("[R5MobileUI]");
            go.AddComponent<R5MobileUI>();
        }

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
            GameManager.OnDayStart += HandleDayStart;
            GameManager.OnGameStateChanged += HandleGameStateChanged;
            EconomyR3Api.DaySettled += HandleDaySettled;
        }

        private void OnDisable()
        {
            GameManager.OnDayStart -= HandleDayStart;
            GameManager.OnGameStateChanged -= HandleGameStateChanged;
            EconomyR3Api.DaySettled -= HandleDaySettled;
        }

        private void OnDestroy()
        {
            bool wasOwner = Instance == this;
            if (wasOwner) Instance = null;
            if (comboCeremony != null) comboCeremony.Dispose();
            if (statusOverlay != null) statusOverlay.Dispose();
            if (kira != null) kira.Dispose();
            if (CameraCtrl != null) CameraCtrl.PopBuildablePanLimits();
            if (owning)
            {
                BuildManager.ExternalInputActive = false;
                BuildManager.ExternalCenterPointer = false;
                CameraController.ExternalGestureActive = false;
                BuildingTooltip.Suppressed = false;
            }
            if (!wasOwner) return;
            if (settingsFromTopBar) { settingsFromTopBar = false; OverlayPanels.HideSettings(); }
            Time.timeScale = 1f;
            R5TimeControl.Reset();
        }

        private void Start()
        {
            EnsureBuilt();
        }

        private void EnsureBuilt()
        {
            if (built) return;
            UIManager mgr = UIManager.Instance;
            canvas = mgr != null && mgr.MainCanvas != null ? mgr.MainCanvas : FindObjectOfType<Canvas>();
            Transform mama = mgr != null ? mgr.InGameUIParent : null;
            if (mama == null && canvas != null) mama = canvas.transform;
            if (mama == null) return;
            if (canvas == null) canvas = mama.GetComponentInParent<Canvas>();

            root = R5UiKit.Rect(mama, "R5Root");
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.pivot = R5UiKit.Center;
            root.offsetMin = Vector2.zero;
            root.offsetMax = Vector2.zero;

            safeRoot = R5UiKit.Stretch(root, "SafeRoot");
            overlayLayer = R5UiKit.Stretch(safeRoot, "OverlayLayer");
            overlayLayer.pivot = new Vector2(0f, 0f);
            Image dummy = overlayLayer.gameObject.AddComponent<Image>();
            dummy.color = new Color(0f, 0f, 0f, 0f);
            dummy.raycastTarget = false;
            hudLayer = R5UiKit.Stretch(safeRoot, "HudLayer");
            hudGroup = R5UiKit.Group(hudLayer);
            hudGroup.alpha = 0f;
            hudGroup.blocksRaycasts = false;
            hudGroup.interactable = false;
            dayLayer = R5UiKit.Stretch(safeRoot, "DayLayer");
            dropTopLayer = R5UiKit.Stretch(safeRoot, "DropTopLayer");

            suppressor = new R5LegacySuppressor(this);
            overlay = new R5WorldOverlay(this);
            topBar = new R5TopBar(this);
            kira = new R5KiraWidget(this);
            actionBar = new R5ActionBar(this);
            placement = new R5PlacementUi(this);
            planUi = new R5PlanUi(this);
            detail = new R5Detail(this);
            catalog = new R5Catalog(this);
            dayIntro = new R5DayIntro(this);
            comboCeremony = new R5ComboCeremony(this);
            comboBook = new R5ComboBook(this);
            statusOverlay = new R5StatusOverlay(this);
            dropLayer = new R5DropLayer(this);
            questPanel = new R5QuestPanel(this);
            touch = new R5Touch(this);
            debug = new R5DebugOverlay(this);
            boundsOverlay = new R5BoundsOverlay(this);
            BuildTutorialObjective();

            built = true;
            RecomputeMetrics(true);
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "-r5debug") debug.TryEnableFromArgs(args);
                if (args[i] == "-r5bounds" && boundsOverlay != null) boundsOverlay.SetVisible(true);
            }
        }

        private void ResolveRefs()
        {
            if (bm == null) bm = BuildManager.Instance;
            if (pauseMenu == null) pauseMenu = FindObjectOfType<PauseMenu>();
            if (CameraCtrl == null && Camera.main != null) CameraCtrl = Camera.main.GetComponent<CameraController>();
            if (canvas == null)
            {
                UIManager mgr = UIManager.Instance;
                if (mgr != null) canvas = mgr.MainCanvas;
            }
        }

        private static bool Approx(Rect a, Rect b)
        {
            return Mathf.Abs(a.xMin - b.xMin) < 0.001f && Mathf.Abs(a.yMin - b.yMin) < 0.001f
                && Mathf.Abs(a.xMax - b.xMax) < 0.001f && Mathf.Abs(a.yMax - b.yMax) < 0.001f;
        }

        private void RecomputeMetrics(bool force)
        {
            if (root == null || safeRoot == null) return;
            Rect rr = root.rect;
            if (rr.width < 10f || rr.height < 10f) return;
            Rect norm = R5SafeArea.GetNormalized();
            bool changed = force || !metricsValid || Mathf.Abs(rr.width - lastRootRect.width) > 0.5f
                || Mathf.Abs(rr.height - lastRootRect.height) > 0.5f || !Approx(norm, lastSafeNorm);
            if (!changed) return;
            lastRootRect = rr;
            lastSafeNorm = norm;
            metricsValid = true;
            R5SafeArea.ApplyInset(safeRoot, rr, norm);
            Canvas.ForceUpdateCanvases();
            Rect sr = safeRoot.rect;
            float W = sr.width, H = sr.height;
            float u = Mathf.Min(H / 1080f, W / 1920f);
            if (u <= 0f) u = 1f;
            meta = new R5Metrics { W = W, H = H, u = u, FullW = rr.width, FullH = rr.height, safeNorm = norm };
            LayoutWidgets();
        }

        public int LayoutBuildCount { get; private set; }

        private void LayoutWidgets()
        {
            LayoutBuildCount++;
            topBar.Layout(meta);
            kira.Layout(meta);
            actionBar.Layout(meta);
            placement.Layout(meta);
            planUi.Layout(meta);
            detail.Layout(meta);
            catalog.Layout(meta);
            dayIntro.Layout(meta);
            if (comboCeremony != null) comboCeremony.Layout(meta);
            if (comboBook != null) comboBook.Layout(meta);
            if (statusOverlay != null) statusOverlay.Layout(meta);
            if (dropLayer != null) dropLayer.Layout(meta);
            if (questPanel != null) questPanel.Layout(meta);
            BuildToast();
            LayoutTutorialObjective();
            if (debug != null) debug.Layout(meta);
            if (boundsOverlay != null) boundsOverlay.Build();
            if (debug != null && debug.Enabled && boundsOverlay != null && boundsOverlay.Visible)
                boundsOverlay.Refresh(CollectLayoutBounds());
        }

        private void BuildTutorialObjective()
        {
            tutorialObjRt = R5UiKit.Rect(hudLayer, "R5TutorialObjective");
            tutorialObjRt.anchorMin = tutorialObjRt.anchorMax = R5UiKit.TopCenter;
            tutorialObjRt.pivot = R5UiKit.TopCenter;
            tutorialObjBg = R5UiKit.AddImage(tutorialObjRt, R5Glyphs.SoftRect(1f), new Color(0.055f, 0.184f, 0.486f, 0.92f), false);
            tutorialObjBg.type = Image.Type.Sliced;
            tutorialObjText = R5UiKit.Text(tutorialObjRt, "Text", "", 28f, R5Colors.Paper, TextAlignmentOptions.Center, false, true);
            tutorialObjText.rectTransform.anchorMin = Vector2.zero;
            tutorialObjText.rectTransform.anchorMax = Vector2.one;
            tutorialObjText.rectTransform.offsetMin = new Vector2(24f, 0f);
            tutorialObjText.rectTransform.offsetMax = new Vector2(-24f, 0f);
            tutorialObjText.enableWordWrapping = false;
            tutorialObjText.enableAutoSizing = true;
            tutorialObjText.fontSizeMin = 18f;
            tutorialObjText.fontSizeMax = 28f;
            tutorialObjRt.gameObject.SetActive(false);
        }

        private void LayoutTutorialObjective()
        {
            if (tutorialObjRt == null) return;
            float u = meta.u;
            float topY = Mathf.Max(0.014f * meta.H, 12f * u);
            tutorialObjRt.anchoredPosition = new Vector2(0f, -(topY + 108f * u + 26f * u + 70f * u));
            tutorialObjRt.sizeDelta = new Vector2(Mathf.Min(meta.W - 80f * u, 900f * u), 64f * u);
            tutorialObjBg.pixelsPerUnitMultiplier = 1f / (1f * u);
            tutorialObjText.fontSizeMin = 18f * u;
            tutorialObjText.fontSizeMax = 28f * u;
            tutorialObjText.text = tutorialObjective;
            tutorialObjRt.gameObject.SetActive(TutorialObjectiveShouldShow);
        }

        public void SetTutorialObjective(string text)
        {
            tutorialObjective = text ?? "";
            if (tutorialObjText == null) return;
            tutorialObjText.text = tutorialObjective;
            RefreshTutorialObjectiveVisibility();
        }

        public string TutorialObjectiveText { get { return tutorialObjective; } }
        // 放置界面开着时大蓝条让位给紧凑 chip，不再重复弹整条目标
        public bool TutorialObjectiveVisible { get { return tutorialObjRt != null && tutorialObjRt.gameObject.activeSelf; } }
        private bool TutorialObjectiveShouldShow { get { return R5TimeControl.Scale > 0f && !string.IsNullOrEmpty(tutorialObjective) && !(placement != null && placement.IsVisible); } }
        private void RefreshTutorialObjectiveVisibility()
        {
            if (tutorialObjRt == null) return;
            bool show = TutorialObjectiveShouldShow;
            if (tutorialObjRt.gameObject.activeSelf != show) tutorialObjRt.gameObject.SetActive(show);
        }
        public bool PointerCapturesRaw { get { return placement != null && placement.CapturesRawPointer && placement.AcceptsMapPointer(); } }
        public bool CanMapLongPress
        {
            get
            {
                if (!Active || !HudVisible || dayIntro.Visible) return false;
                if (placement == null || placement.CurrentMode != R5PlacementUi.Mode.None) return false;
                if (planUi != null && planUi.AcceptsMapPointer()) return false;
                if (comboBook != null && comboBook.IsOpen) return false;
                if (dropLayer != null && (dropLayer.FlightActive || dropLayer.GateVisible)) return false;
                if (catalog.IsOpen || detail.IsOpen || kira.PanelOpen) return false;
                return true;
            }
        }
        public bool Owning { get { return owning; } }
        public bool Built { get { return built; } }
        public float HudAlpha { get { return hudGroup != null ? hudGroup.alpha : 0f; } }

        private void BuildToast()
        {
            if (dayLayer == null) return;
            Transform old = dayLayer.Find("R5Toast");
            if (old != null) Destroy(old.gameObject);
            float u = meta.u;
            toastRt = R5UiKit.Rect(dayLayer, "R5Toast");
            toastRt.anchorMin = toastRt.anchorMax = R5UiKit.TopCenter;
            toastRt.pivot = R5UiKit.TopCenter;
            float topY = Mathf.Max(0.014f * meta.H, 12f * u);
            toastRt.anchoredPosition = new Vector2(0f, -(topY + 108f * u + 26f * u));
            toastRt.sizeDelta = new Vector2(360f * u, 64f * u);
            toastGroup = R5UiKit.Group(toastRt);
            toastGroup.alpha = 0f;
            toastGroup.blocksRaycasts = false;
            toastGroup.interactable = false;
            toastBg = R5UiKit.AddImage(toastRt, R5Glyphs.SoftRect(1f), new Color(0.055f, 0.184f, 0.486f, 0.94f), false);
            toastBg.type = Image.Type.Sliced;
            toastBg.pixelsPerUnitMultiplier = 1f / (1f * u);
            toastText = R5UiKit.Text(toastRt, "Text", "", 28f * u, R5Colors.Paper, TextAlignmentOptions.Center, false, true);
            toastText.rectTransform.anchorMin = Vector2.zero;
            toastText.rectTransform.anchorMax = Vector2.one;
            toastText.rectTransform.offsetMin = new Vector2(24f * u, 0f);
            toastText.rectTransform.offsetMax = new Vector2(-24f * u, 0f);
            toastText.enableWordWrapping = false;
            toastText.enableAutoSizing = true;
            toastText.fontSizeMin = 20f * u;
            toastText.fontSizeMax = 28f * u;
            toastRt.gameObject.SetActive(false);
            toastAnim = 0f;
        }

        public void Toast(string text)
        {
            Toast(text, 2.2f);
        }

        public void Toast(string text, float seconds)
        {
            if (string.IsNullOrEmpty(text)) return;
            lastToast = text;
            toastLog.Add(text);
            if (toastLog.Count > 120) toastLog.RemoveAt(0);
            if (toastRt == null) return;
            float u = meta.u;
            toastText.text = text;
            float prefW = toastText.GetPreferredValues(text).x + 56f * u;
            toastW = Mathf.Clamp(prefW, 200f * u, Mathf.Max(220f * u, meta.W - 60f * u));
            toastRt.sizeDelta = new Vector2(toastW, 64f * u);
            toastRt.gameObject.SetActive(true);
            toastRt.SetAsLastSibling();
            toastTimer = Mathf.Max(0.4f, seconds);
            toastDur = toastTimer;
            if (toastAnim <= 0f) toastAnim = 0f;
        }

        private void TickToast(float dt)
        {
            if (toastRt == null) return;
            if (toastTimer > 0f) toastTimer -= dt;
            bool show = toastTimer > 0f;
            toastAnim = Mathf.MoveTowards(toastAnim, show ? 1f : 0f, dt / 0.16f);
            if (toastGroup != null) toastGroup.alpha = toastAnim;
            if (!show && toastAnim <= 0f && toastRt.gameObject.activeSelf) toastRt.gameObject.SetActive(false);
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private ArtReviewPanel artReview;
        private int lastDevScanFrame = -1;
#endif

        private void Update()
        {
            if (Instance != this) return;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // 隐藏遗留美术评审面板（其阴影节点默认可见）
            if (Time.frameCount - lastDevScanFrame > 12)
            {
                lastDevScanFrame = Time.frameCount;
                if (artReview == null) artReview = FindObjectOfType<ArtReviewPanel>();
                if (artReview != null && artReview.gameObject.activeSelf) artReview.gameObject.SetActive(false);
            }
#endif
            if (!built)
            {
                EnsureBuilt();
                if (!built) return;
            }
            float dt = Time.unscaledDeltaTime;
            if (Time.timeScale != 1f) Time.timeScale = 1f;
            RecomputeMetrics(false);
            ResolveRefs();
            UpdateOwnership();
            if (!metricsValid)
            {
                UpdateSpeedState();
                return;
            }
            ProcessPendingDayStart();
            UpdateSpeedState();
            ComputeHudVisible();

            BuildManager.ExternalInputActive = Active;
            BuildManager.ExternalCenterPointer = Active;
            CameraController.ExternalGestureActive = Active;
            if (kira != null) kira.SetHidden(PrologueBridge.TutorialActive);

            touch.Tick();
            dayIntro.Tick(dt);
            topBar.Tick(dt);
            kira.Tick(dt);
            actionBar.Tick(dt);
            placement.Tick(dt);
            placement.SetTutorialHint(placement.IsVisible ? tutorialObjective : "");
            RefreshTutorialObjectiveVisibility();
            if (CameraCtrl != null)
            {
                if (placement.CurrentMode == R5PlacementUi.Mode.Place || placement.CurrentMode == R5PlacementUi.Mode.Road)
                    CameraCtrl.PushBuildablePanLimits();
                else
                    CameraCtrl.PopBuildablePanLimits();
            }
            planUi.Tick(dt);
            detail.Tick(dt);
            catalog.Tick(dt);
            if (comboBook != null) comboBook.Tick(dt);
            if (comboCeremony != null) comboCeremony.Tick(dt);
            if (statusOverlay != null) statusOverlay.Tick(dt);
            if (dropLayer != null) dropLayer.Tick(dt);
            if (questPanel != null) questPanel.Tick(dt);
            TickProgression();
            overlay.Tick();
            debug.Tick(dt);
            TickToast(dt);
            TickNudge(dt);
            if (hudGroup != null)
            {
                hudGroup.alpha = Mathf.MoveTowards(hudGroup.alpha, HudVisible ? 1f : 0f, dt / 0.14f);
                hudGroup.blocksRaycasts = HudVisible;
                hudGroup.interactable = HudVisible;
            }
        }

        private void LateUpdate()
        {
            if (Instance != this || suppressor == null || !owning) return;
            suppressor.LateTick();
        }

        private void UpdateOwnership()
        {
            GameManager gm = GameManager.Instance;
            bool gate = gm != null
                && (gm.CurrentState == GameState.Normal || gm.CurrentState == GameState.Building)
                && !PrologueBridge.TailActive && (!PrologueBridge.SessionActive || PrologueBridge.TutorialActive);
            if (gate && !owning)
            {
                owning = true;
                suppressor.Apply();
                pausedByR5 = false;
                settingsFromTopBar = false;
            }
            bool active = owning && gate;
            if (active != Active)
            {
                Active = active;
                if (!active) touch.ResetAll();
            }
        }

        public void BeginTutorial()
        {
            if (!built) EnsureBuilt();
            if (!built || owning) return;
            owning = true;
            suppressor.Apply();
            pausedByR5 = false;
            settingsFromTopBar = false;
        }

        private void ComputeHudVisible()
        {
            bool hud = Active && !dayIntro.Visible;
            HudVisible = hud;
        }

        private void ProcessPendingDayStart()
        {
            if (pendingDayStart < 0) return;
            int day = pendingDayStart;
            pendingDayStart = -1;
            if (!Active) return;
            dayIntro.Show(day);
            HudVisible = false;
        }

        private void UpdateSpeedState()
        {
            bool overlayPause = OverlayPanels.SettingsVisible || OverlayPanels.HelpVisible;
            bool pauseVisible = IsPauseOverlayVisible();
            if (!pauseVisible && !overlayPause && !settingsFromTopBar && pausedByR5) pausedByR5 = false;
            if (!Active)
            {
                R5TimeControl.Hold = false;
                R5TimeControl.DayEndHold = false;
                return;
            }
            R5TimeControl.Hold = pausedByR5 || pauseVisible || OverlayPanels.HelpVisible || (dayIntro != null && dayIntro.Visible);
        }

        private bool IsPauseOverlayVisible()
        {
            if (canvas == null) return false;
            Transform po = canvas.transform.Find("PauseOverlay");
            return po != null && po.gameObject.activeSelf;
        }

        public bool PausedNow
        {
            get { return pausedByR5 || IsPauseOverlayVisible() || R5TimeControl.SettingsOpen || R5TimeControl.ModalHold || OverlayPanels.SettingsVisible || OverlayPanels.HelpVisible || SaveDialog.Visible; }
        }

        public void TogglePause()
        {
            if (PausedNow) Resume();
            else Pause();
        }

        public void Pause()
        {
            if (!Active || PausedNow) return;
            if (pauseMenu == null) pauseMenu = FindObjectOfType<PauseMenu>();
            pausedByR5 = true;
            if (pauseMenu != null) pauseMenu.TogglePause();
        }

        public void Resume()
        {
            if (OverlayPanels.SettingsVisible) OverlayPanels.HideSettings();
            if (R5TimeControl.SettingsOpen) R5TimeControl.CloseSettings();
            if (OverlayPanels.HelpVisible) OverlayPanels.HideHelp();
            if (pauseMenu != null && IsPauseOverlayVisible()) pauseMenu.TogglePause();
            settingsFromTopBar = false;
            pausedByR5 = false;
            if (topBar != null) topBar.RefreshSpeedBadge();
        }

        public void CycleSpeed()
        {
            if (!Active || PausedNow) return;
            R5TimeControl.Cycle();
            AudioManager.PlaySfx("ui_click", 0.55f);
            if (topBar != null) topBar.RefreshSpeedBadge();
            UpdateSpeedState();
        }

        public void OpenSettings()
        {
            if (!Active || pausedByR5 || OverlayPanels.SettingsVisible) return;
            if (canvas == null) return;
            R5TimeControl.OpenSettings();
            settingsFromTopBar = true;
            AudioManager.PlaySfx("ui_click", 0.7f);
            OverlayPanels.ShowSettings(canvas, OnTopSettingsClosed);
        }

        private void OnTopSettingsClosed()
        {
            settingsFromTopBar = false;
            R5TimeControl.CloseSettings();
            if (topBar != null) topBar.RefreshSpeedBadge();
        }

        private void HandleDayStart(int day)
        {
            // 读档续玩时 OnDayStart 可能早于 R5 取得所有权，先排队待 Active 后弹晨间卡
            pendingDayStart = day;
        }

        private void HandleGameStateChanged(GameState s)
        {
            if (!owning) return;
            if (s == GameState.Transitioning || s == GameState.Finale)
                CollapseForDayChange(s == GameState.Finale);
        }

        private void HandleDaySettled(int day)
        {
            if (!owning || !R5Data.R3) return;
            ER3Engine e = R5Data.Engine;
            if (e == null || e.daily == null || e.daily.Count == 0) return;
            Dictionary<string, object> row = e.daily[e.daily.Count - 1];
            double income = J.Num(row, "gross_income");
            double spend = J.Num(row, "spend");
            double refund = J.Num(row, "refund");
            double funds = J.Num(row, "funds");
            string txt = "第 " + day + " 天结算：收入 +" + R5Fmt.Num2(income) + " · 支出 -" + R5Fmt.Num2(spend);
            if (refund > 0.005) txt += " · 退款 +" + R5Fmt.Num2(refund);
            txt += " · 资金 " + R5Fmt.Int(funds);
            pendingSettleText = txt;
        }

        private void CollapseForDayChange(bool finale)
        {
            catalog.ForceCloseImmediate();
            topBar.ClosePopover();
            if (comboBook != null) comboBook.Close();
            if (comboCeremony != null) comboCeremony.Clear();
            kira.ClosePanel();
            if (detail.IsOpen)
            {
                detail.ForceCloseImmediate();
                if (R5Data.R3) EconomyR3Api.RaiseSelection(-1);
            }
            if (placement.ModalOpen) placement.CloseDemolishModal();
            if (planUi != null) planUi.ForceClose();
            if (questPanel != null) questPanel.Collapse();
            overlay.ClearAll();
            dayIntro.HideImmediate();
            pendingDayStart = -1;
            pendingSettleText = null;
            touch.ResetAll();
            HudVisible = false;
        }

        public void OnIntroFinished()
        {
            if (!string.IsNullOrEmpty(pendingSettleText))
            {
                Toast(pendingSettleText, 3.0f);
                pendingSettleText = null;
            }
        }

        // R12.4 升级/任务解锁提示；引擎进度变化时刷新解锁集合与目录
        private ER3Engine progEngine;
        private int progSeenVersion = -1;
        private int progSeenQuestVersion = -1;
        private readonly HashSet<string> progKnownUnlocked = new HashSet<string>();

        private void TickProgression()
        {
            if (!R5Data.R3) return;
            ER3Engine e = R5Data.Engine;
            if (e == null || e.Prog == null) return;
            if (!ReferenceEquals(e, progEngine))
            {
                progEngine = e;
                progSeenVersion = e.progression_version;
                progSeenQuestVersion = e.last_quest_completed_version;
                progKnownUnlocked.Clear();
                foreach (var d in e.config.buildings) if (d != null && !d.gift && e.Unlocked(d.id)) progKnownUnlocked.Add(d.id);
                foreach (var d in e.config.decorations) if (d != null && !d.gift && e.Unlocked(d.id)) progKnownUnlocked.Add(d.id);
                return;
            }
            if (e.progression_version == progSeenVersion) return;
            progSeenVersion = e.progression_version;
            var fresh = new List<string>();
            foreach (var d in e.config.buildings)
                if (d != null && !d.gift && e.Unlocked(d.id) && progKnownUnlocked.Add(d.id)) fresh.Add(d.name);
            foreach (var d in e.config.decorations)
                if (d != null && !d.gift && e.Unlocked(d.id) && progKnownUnlocked.Add(d.id)) fresh.Add(d.name);
            string msg = "";
            if (e.last_quest_completed_version != progSeenQuestVersion)
            {
                progSeenQuestVersion = e.last_quest_completed_version;
                ER3QuestDef q = e.Prog.Quest(e.last_quest_completed_id);
                if (q != null) msg = "任务完成：「" + q.name + "」";
            }
            if (fresh.Count > 0)
            {
                string s = "新建筑开放：" + string.Join("、", fresh.ToArray());
                msg = string.IsNullOrEmpty(msg) ? s : msg + " · " + s;
            }
            if (!string.IsNullOrEmpty(msg))
            {
                Toast(msg, 3.0f);
                AudioManager.PlaySfx("unlock", 0.7f);
            }
            if (UnlockManager.Instance != null) UnlockManager.Instance.CheckForUnlocks(R5Data.CurrentDay());
            if (catalog != null && catalog.IsOpen) catalog.RefreshItems();
        }

        private void TickNudge(float dt)
        {
            if (nudgeRemaining.sqrMagnitude < 0.25f)
            {
                nudgeRemaining = Vector2.zero;
                return;
            }
            CameraController cc = CameraCtrl;
            if (cc == null) { nudgeRemaining = Vector2.zero; return; }
            Vector2 step = nudgeRemaining * Mathf.Clamp01(dt * 9f);
            cc.ExternalPan(step);
            nudgeRemaining -= step;
        }

        public void NudgeCamera(Vector2 deltaScreenPx)
        {
            nudgeRemaining += deltaScreenPx;
        }

        // ===== touch routing

        public bool OnMapPointerDown(Vector2 pos)
        {
            if (!Active) return false;
            if (dropLayer != null && (dropLayer.FlightActive || dropLayer.GateVisible)) return true;
            if (planUi != null && planUi.AcceptsMapPointer()) return planUi.OnMapDown(pos);
            if (placement.AcceptsMapPointer())
            {
                placement.OnMapDown(pos);
                return true;
            }
            return true;
        }

        public void OnMapPointerDrag(Vector2 pos, Vector2 delta)
        {
            if (!Active) return;
            if (dropLayer != null && (dropLayer.FlightActive || dropLayer.GateVisible)) return;
            if (planUi != null && planUi.AcceptsMapPointer())
            {
                if (planUi.OnMapDrag(pos, delta)) return;
                if (CameraCtrl != null) CameraCtrl.ExternalPan(delta);
                return;
            }
            if (placement.AcceptsMapPointer())
            {
                placement.OnMapDrag(pos, delta);
                if (placement.MapDragPansCamera && CameraCtrl != null)
                    CameraCtrl.ExternalPan(delta);
                return;
            }
            if (CameraCtrl != null) CameraCtrl.ExternalPan(delta);
        }

        public void OnMapPointerUp(Vector2 pos, bool canceled)
        {
            if (!Active) return;
            if (planUi != null && planUi.AcceptsMapPointer())
            {
                planUi.OnMapUp(pos);
                return;
            }
            if (placement.AcceptsMapPointer())
            {
                placement.OnMapUp(pos);
            }
        }

        public void OnMapTap(Vector2 pos)
        {
            if (!Active) return;
            if (dropLayer != null && (dropLayer.FlightActive || dropLayer.GateVisible)) return;
            if (comboBook != null && comboBook.IsOpen) return;
            if (planUi != null && planUi.AcceptsMapPointer()) { planUi.OnMapTap(pos); return; }
            if (topBar.PopoverVisible) { topBar.ClosePopover(); return; }
            if (kira.PanelOpen) { kira.ClosePanel(); return; }
            if (placement.AcceptsMapPointer())
            {
                if (!placement.MapTapIgnored) placement.OnMapTap(pos);
                return;
            }
            if (catalog.IsOpen) { catalog.Close(); return; }
            BuildingInstance hit = bm != null ? bm.PickBuildingAtScreen(pos) : null;
            if (hit != null)
            {
                if (!R1236DirectInteract.TryHandleBuildingTap(this, hit)) OpenDetailFor(hit);
            }
            else if (detail.IsOpen) detail.Close();
        }

        public void OnMapLongPress(Vector2 pos)
        {
            if (!CanMapLongPress) return;
            R1236DirectInteract.OnLongPress(this, pos);
        }

        public void HandleRightClick()
        {
            if (!Active) return;
            if (comboBook != null && comboBook.IsOpen) { comboBook.Close(); return; }
            if (planUi != null && planUi.AcceptsMapPointer()) { planUi.OnCancel(); return; }
            if (placement.ModalOpen || placement.CurrentMode != R5PlacementUi.Mode.None)
            {
                placement.HandleBack();
                return;
            }
            if (topBar.PopoverVisible) { topBar.ClosePopover(); return; }
            if (kira.PanelOpen) { kira.ClosePanel(); return; }
            if (detail.IsOpen) { detail.Close(); return; }
            if (catalog.IsOpen) { if (catalog.InfoOpen) catalog.CloseInfo(); else catalog.Close(); }
        }

        public bool HandleBack()
        {
            if (!Active) return false;
            if (dropLayer != null && (dropLayer.FlightActive || dropLayer.GateVisible)) return true;
            if (OverlayPanels.SettingsVisible) { OverlayPanels.HideSettings(); return true; }
            if (dayIntro.Visible) { dayIntro.Skip(); return true; }
            if (comboBook != null && comboBook.IsOpen) { comboBook.Close(); return true; }
            if (PausedNow) { Resume(); return true; }
            if (planUi != null && planUi.AcceptsMapPointer()) { planUi.OnCancel(); return true; }
            if (topBar.PopoverVisible) { topBar.ClosePopover(); return true; }
            if (placement.ModalOpen || placement.CurrentMode != R5PlacementUi.Mode.None)
            {
                placement.HandleBack();
                return true;
            }
            if (detail.IsOpen) { detail.Close(); return true; }
            if (kira.PanelOpen) { kira.ClosePanel(); return true; }
            if (catalog.IsOpen) { if (catalog.InfoOpen) catalog.CloseInfo(); else catalog.Close(); return true; }
            OpenSettings();
            return true;
        }

        public void OnBuildButton()
        {
            if (!Active || !HudVisible) return;
            if (planUi != null && planUi.Active) return;
            if (placement.CurrentMode != R5PlacementUi.Mode.None) return;
            if (detail.IsOpen) detail.Close();
            topBar.ClosePopover();
            kira.ClosePanel();
            if (catalog.IsOpen) catalog.Close();
            else catalog.Open(PrologueBridge.TutorialRoadTab ? 5 : -1);
        }

        public void OnMoveButton()
        {
            if (!Active || !HudVisible || bm == null) return;
            if (planUi != null && planUi.Active) return;
            if (placement.CurrentMode != R5PlacementUi.Mode.None) return;
            if (catalog.IsOpen) catalog.Close();
            if (detail.IsOpen) detail.Close();
            topBar.ClosePopover();
            kira.ClosePanel();
            if (bm.IsInMoveMode) { bm.ExitMoveMode(); return; }
            bm.EnterMoveMode();
        }

        public void OnDemolishButton()
        {
            if (!Active || !HudVisible || bm == null) return;
            if (planUi != null && planUi.Active) return;
            if (placement.CurrentMode != R5PlacementUi.Mode.None) return;
            if (catalog.IsOpen) catalog.Close();
            if (detail.IsOpen) detail.Close();
            topBar.ClosePopover();
            kira.ClosePanel();
            if (bm.IsInDemolishMode) { bm.ExitDemolishMode(); return; }
            bm.EnterDemolishMode();
        }

        public void ForceRelayout()
        {
            metricsValid = false;
            RecomputeMetrics(true);
        }

        public void DevSkipDayIntro()
        {
            pendingDayStart = -1;
            dayIntro.HideImmediate();
        }

        public void OpenDetailFor(BuildingInstance hit)
        {
            if (hit == null) return;
            topBar.ClosePopover();
            kira.ClosePanel();
            if (R5Data.R3 && EconomyR3Runtime.Instance != null)
            {
                int uid = EconomyR3Runtime.Instance.UidFor(hit);
                if (uid >= 0)
                {
                    detail.Show(uid);
                    return;
                }
            }
            detail.ShowLegacy(hit);
        }

        public void OnDetailClosed()
        {
        }

        public void NotifyKiraThink(string reason)
        {
            if (kira != null && kira.town != null) kira.town.NotifyThink(reason);
        }

        public void DebugOpenCatalog()
        {
            if (!Active || !HudVisible) return;
            if (catalog.IsOpen) catalog.Close();
            else catalog.Open();
        }

        public void DebugOpenFirstDetail()
        {
            if (!Active || !HudVisible || bm == null) return;
            GridSystem grid = bm.GetGrid();
            if (grid == null) return;
            BuildingInstance first = null;
            foreach (PlacedObject po in grid.GetAllPlacedObjects())
            {
                BuildingInstance inst = po.GetInstance();
                if (inst == null) continue;
                BuildingData data = inst.GetBuildingData();
                if (data == null || data.buildingType == BuildingType.Road) continue;
                if (data == bm.FountainBuildingData) continue;
                first = inst;
                if (data.buildingType == BuildingType.Commercial) break;
            }
            if (first != null) OpenDetailFor(first);
        }

        // ===== catalog / placement handoff

        public void BeginPlacement(BuildingData data, R5CatalogItem item)
        {
            if (!Active || data == null || bm == null) return;
            GameManager gm = GameManager.Instance;
            if (gm == null) return;
            returnCat = catalog.SelectedCat;
            returnPage = catalog.SelectedPage;
            returnTrueOn = catalog.trueOn;
            touch.ArmSwallow();
            topBar.ClosePopover();
            kira.ClosePanel();
            if (detail.IsOpen) detail.Close();
            catalog.Close();
            gm.RequestEnterBuildMode(data);
            if (bm.InBuildMode && bm.SelectedBuilding == data)
            {
                bm.BeginCenterPlacement(SafeViewportCenterScreen());
            }
            else
            {
                ReopenCatalog();
            }
        }

        public void CancelPlacement()
        {
            FinishPlacement();
            if (!PrologueBridge.TutorialActive) ReopenCatalog();
        }

        public void FinishPlacement()
        {
            if (bm != null && bm.InBuildMode) bm.ExternalCancelBuild();
            GameManager gm = GameManager.Instance;
            if (gm != null && gm.CurrentState == GameState.Building) gm.RequestEnterNormalMode();
            if (overlay != null) overlay.ClearStatic();
        }

        public Vector2 SafeViewportCenterScreen()
        {
            return SafeToScreen(new Vector2(meta.W * 0.5f, meta.H * 0.5f));
        }

        private void ReopenCatalog()
        {
            if (catalog == null || !Active) return;
            catalog.trueOn = returnTrueOn;
            catalog.OpenAt(returnCat, returnPage);
        }

        public void BeginMoveFromDetail(BuildingInstance inst)
        {
            if (!Active || inst == null || bm == null) return;
            detail.ForceCloseImmediate();
            if (R5Data.R3) EconomyR3Api.RaiseSelection(-1);
            overlay.ClearPulse();
            catalog.ForceCloseImmediate();
            topBar.ClosePopover();
            kira.ClosePanel();
            GameManager gm = GameManager.Instance;
            if (gm != null && gm.CurrentState == GameState.Building) gm.RequestEnterNormalMode();
            bm.EnterMoveMode();
            Camera cam = Camera.main;
            Vector2 sp = cam != null
                ? (Vector2)cam.WorldToScreenPoint(inst.transform.position)
                : new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            if (!bm.ExternalBeginCarry(inst, sp)) Toast("这座建筑无法移动");
            else placement.NoteCarryStart(inst);
        }

        public void BeginDemolishFromDetail(BuildingInstance inst)
        {
            if (!Active || inst == null) return;
            int refund = R5Data.RefundFor(inst);
            if (refund < 0)
            {
                AudioManager.PlaySfx("error", 0.6f);
                Toast("喷泉无法拆除");
                return;
            }
            int uid = R5Data.R3 && EconomyR3Runtime.Instance != null ? EconomyR3Runtime.Instance.UidFor(inst) : -1;
            detail.Close();
            placement.OpenDemolishModal(inst, uid, refund);
        }

        // ===== coordinate helpers / layout inspection

        public bool ScreenToSafe(Vector3 screenPos, out Vector2 local)
        {
            local = Vector2.zero;
            if (safeRoot == null) return false;
            Camera uiCam = null;
            if (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay) uiCam = canvas.worldCamera;
            Vector2 lp;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(safeRoot, screenPos, uiCam, out lp)) return false;
            Rect r = safeRoot.rect;
            local = new Vector2(lp.x - r.xMin, lp.y - r.yMin);
            return true;
        }

        public bool WorldToSafe(Vector3 world, out Vector2 local)
        {
            local = Vector2.zero;
            if (safeRoot == null) return false;
            Camera uiCam = null;
            if (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay) uiCam = canvas.worldCamera;
            Vector3 sp = RectTransformUtility.WorldToScreenPoint(uiCam, world);
            return ScreenToSafe(sp, out local);
        }

        public bool RectCenterSafe(RectTransform rt, out Vector2 center)
        {
            center = Vector2.zero;
            if (rt == null || safeRoot == null) return false;
            Vector3[] buf = new Vector3[4];
            rt.GetWorldCorners(buf);
            return WorldToSafe((buf[0] + buf[2]) * 0.5f, out center);
        }

        public bool RectSafe(RectTransform rt, out Rect r)
        {
            r = new Rect();
            if (rt == null || safeRoot == null) return false;
            Vector3[] buf = new Vector3[4];
            rt.GetWorldCorners(buf);
            Vector2 a, b, c, d;
            if (!WorldToSafe(buf[0], out a) || !WorldToSafe(buf[2], out c)) return false;
            r = Rect.MinMaxRect(Mathf.Min(a.x, c.x), Mathf.Min(a.y, c.y), Mathf.Max(a.x, c.x), Mathf.Max(a.y, c.y));
            return true;
        }

        // safe-local point -> screen/RT pixel point (works in overlay and ScreenSpaceCamera/RT capture)
        public Vector2 SafeToScreen(Vector2 local)
        {
            if (safeRoot == null) return local;
            Rect r = safeRoot.rect;
            Vector3 world = safeRoot.TransformPoint(new Vector3(r.xMin + local.x, r.yMin + local.y, 0f));
            Camera uiCam = null;
            if (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay) uiCam = canvas.worldCamera;
            Vector3 sp = RectTransformUtility.WorldToScreenPoint(uiCam, world);
            return new Vector2(sp.x, sp.y);
        }

        public List<KeyValuePair<string, Rect>> CollectLayoutBounds()
        {
            var list = new List<KeyValuePair<string, Rect>>();
            if (safeRoot == null) return list;
            topBar.CollectBounds(list, safeRoot);
            kira.CollectBounds(list, safeRoot);
            actionBar.CollectBounds(list, safeRoot);
            placement.CollectBounds(list, safeRoot);
            if (planUi != null) planUi.CollectBounds(list, safeRoot);
            detail.CollectBounds(list, safeRoot);
            catalog.CollectBounds(list, safeRoot);
            dayIntro.CollectBounds(list, safeRoot);
            if (toastRt != null && toastRt.gameObject.activeSelf) R5Catalog.AddBounds(list, "toast", toastRt, safeRoot);
            if (tutorialObjRt != null && tutorialObjRt.gameObject.activeSelf) R5Catalog.AddBounds(list, "tutorial.objective", tutorialObjRt, safeRoot);
            if (questPanel != null) questPanel.CollectBounds(list, safeRoot);
            if (dropLayer != null && dropLayer.ChipVisible && dropLayer.ChipRoot != null) R5Catalog.AddBounds(list, "drop.chip", dropLayer.ChipRoot, safeRoot);
            if (dropLayer != null && dropLayer.GateVisible && dropLayer.GatePanel != null) R5Catalog.AddBounds(list, "drop.gate", dropLayer.GatePanel, safeRoot);
            return list;
        }
    }
}
