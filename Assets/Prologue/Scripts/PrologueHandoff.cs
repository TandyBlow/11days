// PrologueHandoff.cs
using System.Collections;
using System.Collections.Generic;
using EconomyR3;
using MobileUIR5;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// SampleScene 内接管：云层散开 → 干净岛屿 + 第一日 → 琪拉纸面台词 → 举牌铺路教学
public class PrologueHandoff : MonoBehaviour
{
    public static PrologueHandoff Instance;

    public bool TutorialStarted => tutorialStarted;
    public int TutorialStep => step;
    public string ObjectiveText => currentObjective;
    public bool TailDone => tutorialStarted;
    public float TailTime => t;
    public bool BuildButtonGlow => glowOnBuild;
    public bool RoadTabGlow => glowOnTab;
    public bool RoadCardGlow => glowOnCard;
    public bool SignShowing => false;
    public float RevealProgress => revealValue;
    public float TitleAlpha => titleAlpha;
    public string KiraPose => rig == null || !rig.Visible || Hid ? "none" : (rig.ShowingBoard ? "board" : "idle");
    public bool BoardVisible => rig != null && rig.ShowingBoard && !rig.Retracted && !Hid;
    private static bool Hid => PrologueBridge.TutorialOverlaysHidden;
    public bool BoardRetracted => rig != null && rig.Retracted;
    public string BoardLine1 => rig != null && rig.BoardLine1 != null ? rig.BoardLine1.text : "";
    public string BoardLine2 => rig != null && rig.BoardLine2 != null ? rig.BoardLine2.text : "";
    public bool DialogueVisible => dialogueView != null && dialogueView.Active && dialogueView.Alpha > 0.05f;
    public bool DialogueNextVisible => dialogueView != null && dialogueView.Active && dialogueView.NextVisible && dialogueView.NextAlpha > 0.5f;
    public float DialogueReveal => dialogueView != null ? dialogueView.Reveal : 0f;
    public string DialogueLine => dialogueView != null ? dialogueView.RawText : "";
    public bool DialogueTyping => dialogueView != null && dialogueView.IsTyping;
    public bool HudShown => hudPanel != null && hudPanel.activeInHierarchy;
    public bool InGameUiShown => ui != null && ui.InGameUIParent != null && ui.InGameUIParent.gameObject.activeInHierarchy;
    public bool OldKiraShown => kiraRootObj != null && kiraRootObj.activeSelf;
    public bool ObjectiveCardShown => HudDirector.ObjectiveCardVisible;
    public bool GlowActive => host != null && host.GlowActive;
    public float RigDockT => rig != null ? rig.DockT : 0f;
    public bool RigDockActive => rig != null && rig.DockActive;
    public bool RigDockPlanned => rig != null && rig.DockPlanned;
    public Rect RigWhiteCardScreenRect => rig != null ? rig.SignCardScreenRect() : new Rect();
    public bool RigBoardLineFits(int i) => rig == null || rig.BoardLineFits(i);
    public Vector4 RigBoardLineNormRect(int i) => rig != null ? rig.BoardLineNormRect(i) : Vector4.zero;
    public string GlowTargetName => host != null && host.GlowRect != null ? host.GlowRect.name : "";
    public string ManualPhase => manualPhase;
    public int ManualFocusUid => manualFocusUid;

    public static void AttachForResume(int savedStep)
    {
        PrologueBridge.ResumeTutorial = true;
        PrologueBridge.ResumeTutorialStep = Mathf.Max(0, savedStep);
        PrologueBridge.TutorialSaveStep = PrologueBridge.ResumeTutorialStep;
        PrologueBridge.SessionActive = true;
        PrologueBridge.TutorialActive = true;
        if (FindObjectOfType<PrologueHandoff>() == null)
            new GameObject("[PrologueHandoff]").AddComponent<PrologueHandoff>();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterResumeHook()
    {
        PrologueBridge.ResumeTutorialHandler = AttachForResume;
    }

    private PrologueHost host;
    private Camera cam;
    private CameraController camController;
    private UIManager ui;
    private GameManager gm;
    private BuildManager buildManager;
    private BuildMenuUI buildMenu;
    private KiraIdle kiraIdle;
    private RectTransform kiraRect;
    private GameObject kiraRootObj;
    private GameObject hudPanel;
    private GameObject demolishBtn;
    private RectTransform buildBtnRect;
    private PrologueOnboardingRig rig;
    private PrologueDialogueView dialogueView;

    private const float RevealStart = 0.10f;
    private const float RevealDur = 1.80f;
    private const float TitleIn = 2.25f;
    private const float TitleInDur = 0.62f;
    private const float TitleHoldEnd = 4.25f;
    private const float TitleOutDur = 0.55f;
    private const float LineStart = 4.85f;
    private const float LineAutoAdvance = 1.90f;
    private const float BoardIntroDur = 0.32f;

    private float t;
    private int framesReady;
    private bool tutorialStarted;
    private enum Stage { Tail, Tutorial, Done }
    private Stage stage = Stage.Tail;
    private float revealValue = 1f;
    private float titleAlpha;
    private bool dawnPlayed;
    private bool tailSkipped;
    private float inputLockUntil;
    private float tutorialRealStart;
    private bool lineStarted;
    private bool lineDone;
    private float lineCompleteAt = -1f;
    private int tailGen;
    private float origKiraScale = 0.56f;
    private Vector2 origKiraOffset;

    // 教学
    private int step = -1;
    private string currentObjective = "";
    private float stepTime;
    private float postRoadTime;
    private float nextPostRoadRefresh;
    private bool glowOnBuild, glowOnTab, glowOnCard;
    private bool failRetry;
    private int roadPlacedCount;
    private bool roadPlacedEver;
    private bool isolatedRoadHint;
    private string step4GlowCat = "";
    private bool subscribed;
    private string manualPhase = "None";
    private int manualFocusUid = -1;
    private bool overlaysHidden;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
        TryAttach();
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != "SampleScene") return;
        TryAttach();
    }

    private static void TryAttach()
    {
        if (SceneManager.GetActiveScene().name != "SampleScene") return;
        if (!PrologueBridge.TailActive && !PrologueBridge.ResumeTutorial) return;
        if (FindObjectOfType<PrologueHandoff>() != null) return;
        new GameObject("[PrologueHandoff]").AddComponent<PrologueHandoff>();
    }

    private void Awake()
    {
        Instance = this;
        host = PrologueHost.Instance;
        if (host == null) host = PrologueHost.Create();
        cam = Camera.main;
        ui = UIManager.Instance;
        gm = GameManager.Instance;
        buildManager = BuildManager.Instance;
        buildMenu = FindObjectOfType<BuildMenuUI>();
        kiraIdle = FindObjectOfType<KiraController>() != null ? FindObjectOfType<KiraController>().GetComponentInParent<KiraIdle>() : null;
        if (kiraIdle == null) kiraIdle = FindObjectOfType<KiraIdle>();
    }

    private void Start()
    {
        if (cam == null) cam = Camera.main;
        if (ui == null) ui = UIManager.Instance;
        if (gm == null) gm = GameManager.Instance;
        if (buildManager == null) buildManager = BuildManager.Instance;
        if (buildMenu == null) buildMenu = FindObjectOfType<BuildMenuUI>();
        if (camController == null && cam != null) camController = cam.GetComponent<CameraController>();
        if (camController != null) { camController.SetCinematic(true); camController.enabled = false; }
        if (ui != null && ui.InGameUIParent != null)
        {
            Transform mama = ui.InGameUIParent;
            hudPanel = FindChild(mama, "Panel");
            demolishBtn = FindChild(mama, "DemolishButton");
            GameObject buildBtn = FindChild(mama, "Button");
            if (buildBtn != null) buildBtnRect = (RectTransform)buildBtn.transform;
            GameObject kira = FindChild(mama, "Kira");
            if (kira != null)
            {
                kiraRect = (RectTransform)kira.transform;
                kiraRootObj = kira;
            }
        }
        if (buildMenu != null && buildBtnRect == null) buildBtnRect = buildMenu.BuildButtonRect;
        if (ui != null) ui.HideInGameUI();
        if (hudPanel != null) hudPanel.SetActive(false);
        if (demolishBtn != null) demolishBtn.SetActive(false);
        if (kiraRootObj != null) kiraRootObj.SetActive(false);
        origKiraScale = KiraIdle.LayoutScale;
        origKiraOffset = KiraIdle.LayoutOffset;
        KiraIdle.LayoutScale = 0.56f;
        KiraIdle.LayoutOffset = new Vector2(6f, -20f);
        if (kiraIdle != null) KiraIdle.Freeze = true;
        HudDirector.SetPrologueHidden(true);
        HudDirector.SetObjectiveHidden(true);
        if (host != null) host.HideGlow();

        rig = PrologueOnboardingRig.Create();
        rig.Layout(GetCanvasWidth(), 1080f);
        rig.HideAll(true);
        if (host != null && host.CanvasRect != null)
            dialogueView = new PrologueDialogueView(host.CanvasRect, null);
        if (dialogueView != null) { dialogueView.Hide(true); dialogueView.SetName("琪拉"); }
        if (!subscribed)
        {
            BuildManager.RoadPlaced += OnRoadPlaced;
            subscribed = true;
        }
        if (host != null)
        {
            host.ShowVeil(1f);
            if (PrologueBridge.SkippedStory)
            {
                host.SetSkipVisible(false);
                StartCoroutine(QuickToBoard(0.65f));
            }
            else
            {
                host.SetSkipVisible(true);
                if (host.Audio != null && host.Audio.CloudCount == 0) host.Audio.PlayCloud();
            }
        }
        t = 0f;
        framesReady = 0;
        ApplyCameraStart();
        if (PrologueBridge.ResumeTutorial)
        {
            PrologueBridge.ResumeTutorial = false;
            int savedStep = PrologueBridge.ResumeTutorialStep;
            int resumeStep = savedStep >= 2 && TutorialRoadConnected() ? 4 : 0;
            Debug.Log($"[PrologueHandoff] tutorial-resume savedStep={savedStep} resumeStep={resumeStep}");
            BeginTutorialState(resumeStep);
        }
    }

    private static GameObject FindChild(Transform parent, string name)
    {
        for (int i = 0; i < parent.childCount; i++)
            if (parent.GetChild(i).name == name) return parent.GetChild(i).gameObject;
        return null;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (subscribed) { BuildManager.RoadPlaced -= OnRoadPlaced; subscribed = false; }
        if (stage != Stage.Done && host != null)
        {
            Destroy(host.gameObject);
            host = null;
        }
        if (rig != null) { rig.Destroy(); rig = null; }
        if (camController != null) camController.enabled = true;
    }

    private void OnRoadPlaced()
    {
        roadPlacedEver = true;
        roadPlacedCount++;
        if (stage != Stage.Tutorial || step > 2) return;
        if (TutorialRoadConnected())
        {
            isolatedRoadHint = false;
            EnterStep(3);
        }
        else
        {
            isolatedRoadHint = true;
            if (step == 2) SetObjective(PrologueTutorialCopy.Step2Isolated);
        }
    }

    private bool TutorialRoadConnected()
    {
        if (EconomyR3Mode.Enabled && EconomyR3.EconomyR3Runtime.Active)
        {
            var eng = EconomyR3.EconomyR3Api.Engine;
            if (eng == null) return false;
            eng.EnsureComputed();
            foreach (var b in eng.buildings)
                if (b.is_road && b.accessible) return true;
            return false;
        }
        GridSystem grid = buildManager != null ? buildManager.GetGrid() : null;
        if (grid == null) return false;
        foreach (PlacedObject po in grid.GetAllPlacedObjects())
        {
            BuildingInstance inst = po.GetInstance();
            BuildingData d = inst != null ? inst.GetBuildingData() : null;
            if (d != null && d.buildingType == BuildingType.Road && inst.IsConnectedToRoad) return true;
        }
        return false;
    }

    private void ShowStep4Glow(string cat)
    {
        cat = cat ?? "";
        RectTransform tab = null;
        if (cat.Length > 0)
        {
            R5MobileUI r5 = R5MobileUI.Instance;
            if (r5 != null && r5.catalog != null) tab = r5.catalog.TabRect(cat);
        }
        if (cat == step4GlowCat && host != null && host.GlowRect == tab) return;
        step4GlowCat = cat;
        if (tab == null || host == null)
        {
            if (host != null) host.HideGlow();
            glowOnTab = false;
            return;
        }
        host.ShowGlow(tab, new Vector2(14f, 14f), new Color(1f, 0.86f, 0.52f, 0.95f), 30f);
        glowOnTab = true;
    }

    // ------------------------------------------------------------------ camera helpers

    private static readonly Vector3 CamStartPos = new Vector3(3.05f, 0.62f, -10f);
    private static readonly Vector3 CamEndPos = new Vector3(1.97f, 0.40f, -10f);
    private const float CamStartOrtho = 5.6f;
    private const float CamEndOrtho = 3.75f;

    private void ApplyCameraStart()
    {
        if (cam == null) return;
        cam.transform.position = CamStartPos;
        cam.orthographicSize = CamStartOrtho;
    }

    private static float Smooth(float x)
    {
        x = Mathf.Clamp01(x);
        return x * x * (3f - 2f * x);
    }

    // ------------------------------------------------------------------ update

    private void Update()
    {
        if (stage == Stage.Done) return;
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
        if (dialogueView != null && host != null && host.CanvasRect != null)
        {
            dialogueView.SetCanvasSize(host.CanvasRect.rect.width, host.CanvasRect.rect.height);
            dialogueView.Tick(dt, Time.unscaledTime);
        }
        if (rig != null) rig.Tick(dt, Time.unscaledTime);
        if (stage == Stage.Tail)
        {
            framesReady++;
            UpdateTail(dt);
        }
        else if (stage == Stage.Tutorial)
        {
            UpdateTutorial(dt);
        }
        ApplyOverlayGate();
    }

    // 暂停/设置/0× 时隐藏教学叠层，步进状态照常推进，恢复后按当前步重新显示
    private void ApplyOverlayGate()
    {
        bool hidden = PrologueBridge.TutorialOverlaysHidden;
        if (hidden == overlaysHidden && !hidden) return;
        overlaysHidden = hidden;
        if (rig != null) rig.SetOverlayHidden(hidden);
        if (dialogueView != null) dialogueView.SetOverlayHidden(hidden);
        if (host != null) host.SetOverlayHidden(hidden);
        if (hidden)
        {
            HudDirector.SetObjectiveHidden(true);
            R5MobileUI r5 = R5MobileUI.Instance;
            if (r5 != null) r5.SetTutorialObjective("");
        }
        else
        {
            HudDirector.SetObjectiveHidden(step <= 1);
            HudDirector.SetHintOverride(string.IsNullOrEmpty(currentObjective) ? null : currentObjective);
            PushR5Objective();
        }
    }

    private void LateUpdate()
    {
        if (stage == Stage.Done) return;
        if (stage == Stage.Tail && framesReady >= 3 && !tailSkipped && !PrologueBridge.SkippedStory)
        {
            float k = Smooth((t - RevealStart) / RevealDur);
            if (cam != null)
            {
                cam.transform.position = Vector3.Lerp(CamStartPos, CamEndPos, k);
                cam.orthographicSize = Mathf.Lerp(CamStartOrtho, CamEndOrtho, k);
            }
        }
        if (!tutorialStarted)
        {
            HudDirector.SetPrologueHidden(true);
            HudDirector.SetObjectiveHidden(true);
            if (hudPanel != null && hudPanel.activeSelf) hudPanel.SetActive(false);
            if (demolishBtn != null && demolishBtn.activeSelf) demolishBtn.SetActive(false);
            if (kiraRootObj != null && kiraRootObj.activeSelf) kiraRootObj.SetActive(false);
        }
        else if (stage == Stage.Tutorial)
        {
            if (kiraRootObj != null && kiraRootObj.activeSelf) kiraRootObj.SetActive(false);
        }
    }

    private void UpdateTail(float dt)
    {
        if (framesReady < 3)
        {
            if (host != null) host.ShowVeil(1f);
            revealValue = 1f;
            return;
        }
        if (tailSkipped || PrologueBridge.SkippedStory) return;
        if (!R1241Readiness.SampleSceneReady)
        {
            if (host != null) host.ShowVeil(1f);
            revealValue = 1f;
            return;
        }
        t += dt;

        // 转场跳过
        if (host != null && !tutorialStarted && !Hid)
        {
            bool skipClick = host.SkipContains(Input.mousePosition) && Input.GetMouseButtonDown(0);
            bool skipKey = Input.GetKeyDown(KeyCode.Escape);
            if (skipClick || skipKey)
            {
                SkipTail();
                return;
            }
        }

        float rk = Mathf.Clamp01((t - RevealStart) / RevealDur);
        rk = Smooth(rk);
        revealValue = 1f - rk;
        if (host != null)
        {
            if (revealValue > 0.001f) host.ShowVeil(revealValue);
            else host.HideVeil();
        }

        // 第一日标题（云散后，全程无 HUD/立绘/提示遮挡）
        if (t >= TitleIn)
        {
            float a;
            if (t < TitleHoldEnd) a = Mathf.Clamp01((t - TitleIn) / TitleInDur);
            else a = 1f - Mathf.Clamp01((t - TitleHoldEnd) / TitleOutDur);
            a = Smooth(a);
            titleAlpha = a;
            float inp = Smooth((t - TitleIn) / 1.05f);
            float scale = Mathf.Lerp(0.93f, 1.0f, inp);
            if (host != null) host.ShowTitle(a, scale, Mathf.Lerp(-12f, 4f, inp));
            if (!dawnPlayed && host != null && host.Audio != null)
            {
                host.Audio.PlayDawn();
                dawnPlayed = true;
            }
        }
        else
        {
            titleAlpha = 0f;
        }

        // 标题淡出后：琪拉 Idle + 纸面台词
        if (t >= LineStart)
        {
            if (!lineStarted) StartRoadLine();
            UpdateRoadLineInput();
        }
    }

    private void StartRoadLine()
    {
        lineStarted = true;
        lineDone = false;
        lineCompleteAt = -1f;
        PrologueLine road = PrologueData.Find(PrologueData.Load(), "road");
        bool plus = gm != null ? gm.isNewGamePlus : GameManager.IsNewGamePlusPending;
        string text = PrologueData.TextFor(road, plus);
        if (rig != null) rig.SetIdle(true);
        if (dialogueView != null) dialogueView.Show(3, text, true);
    }

    private void UpdateRoadLineInput()
    {
        if (lineDone || dialogueView == null) return;
        if (Hid) { lineCompleteAt = -1f; return; }
        bool advanceKey = Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) ||
                          Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.JoystickButton0);
        bool click = Input.GetMouseButtonDown(0);
        if (click && host != null && host.SkipContains(Input.mousePosition)) return;
        if (dialogueView.IsTyping)
        {
            if (click || advanceKey) dialogueView.FinishTyping();
            return;
        }
        if (!dialogueView.LineComplete)
        {
            if (click || advanceKey) dialogueView.Advance();
            return;
        }
        if (click || advanceKey) dialogueView.Advance();
        if (lineCompleteAt < 0f) lineCompleteAt = Time.unscaledTime;
        if (click || advanceKey || Time.unscaledTime - lineCompleteAt >= LineAutoAdvance)
        {
            lineDone = true;
            dialogueView.Hide(false);
            if (host != null) host.SetSkipVisible(false);
            if (rig != null)
            {
                rig.SetIdle(false);
                rig.SetBoard(true);
            }
            StartCoroutine(BoardIntroThenTutorial());
        }
    }

    private IEnumerator BoardIntroThenTutorial()
    {
        int gen = ++tailGen;
        yield return WaitUnscaled(BoardIntroDur);
        if (gen != tailGen) yield break;
        while (Input.GetMouseButton(0) || Input.GetMouseButtonDown(0)) yield return null;
        StartTutorial();
    }

    private IEnumerator WaitUnscaled(float seconds)
    {
        float e = 0f;
        while (e < seconds)
        {
            e += Time.unscaledDeltaTime;
            yield return null;
        }
    }

    private void SkipTail()
    {
        if (tailSkipped || tutorialStarted) return;
        tailSkipped = true;
        if (host != null)
        {
            host.SetSkipVisible(false);
            host.ShowTitle(0f, 1f, 0f);
        }
        if (dialogueView != null) dialogueView.Hide(true);
        if (rig != null) rig.HideAll(true);
        StartCoroutine(QuickToBoard(0.45f));
    }

    private IEnumerator QuickToBoard(float dur)
    {
        int gen = ++tailGen;
        // 就绪门：等 SampleScene 的 R52 岛面与首帧渲染完成再揭幕，期间云幕保持不透明
        float wait = 0f;
        while (!R1241Readiness.SampleSceneReady && wait < 10f)
        {
            wait += Time.unscaledDeltaTime;
            if (host != null) host.ShowVeil(1f);
            yield return null;
        }
        float e = 0f;
        while (e < dur)
        {
            e += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(e / dur);
            float kk = k * k * (3f - 2f * k);
            revealValue = 1f - kk;
            if (host != null) host.ShowVeil(revealValue);
            if (cam != null)
            {
                cam.transform.position = Vector3.Lerp(CamStartPos, CamEndPos, kk);
                cam.orthographicSize = Mathf.Lerp(CamStartOrtho, CamEndOrtho, kk);
            }
            yield return null;
        }
        if (gen != tailGen) yield break;
        if (host != null)
        {
            host.HideVeil();
            host.ShowTitle(0f, 1f, 0f);
            host.SetSkipVisible(false);
        }
        if (rig != null)
        {
            rig.HideAll(true);
            rig.SetBoard(true, true);
            rig.SetRetract(false);
        }
        yield return null;
        while (Input.GetMouseButton(0) || Input.GetMouseButtonDown(0)) yield return null;
        if (gen != tailGen) yield break;
        StartTutorial();
    }

    // ------------------------------------------------------------------ tutorial

    private void StartTutorial()
    {
        if (tutorialStarted) return;
        BeginTutorialState(0);
        Debug.Log($"[PrologueHandoff] tutorial-start skipped={PrologueBridge.SkippedStory} tailSkip={tailSkipped} t={t:F2}");
    }

    private void BeginTutorialState(int startStep)
    {
        if (tutorialStarted) return;
        tutorialStarted = true;
        stage = Stage.Tutorial;
        titleAlpha = 0f;
        tutorialRealStart = Time.unscaledTime;
        inputLockUntil = Time.unscaledTime + 0.35f;
        PrologueBridge.TailActive = false;
        PrologueBridge.TutorialActive = true;
        PrologueBridge.TutorialRoadTab = startStep <= 2;
        PrologueBridge.SessionActive = true;
        if (host != null)
        {
            host.HideVeil();
            host.SetSkipVisible(false);
            host.ShowTitle(0f, 1f, 0f);
            host.HideGlow();
        }
        if (cam != null)
        {
            cam.transform.position = CamEndPos;
            cam.orthographicSize = CamEndOrtho;
        }
        if (camController != null)
        {
            camController.enabled = true;
            camController.SetCinematic(false);
        }
        R5MobileUI r5 = R5MobileUI.Instance;
        if (r5 != null) r5.BeginTutorial();
        if (ui != null) ui.ShowInGameUI();
        HudDirector.SetPrologueHidden(false);
        HudDirector.SetObjectiveHidden(true);
        if (r5 == null)
        {
            if (hudPanel != null) hudPanel.SetActive(true);
            if (demolishBtn != null) demolishBtn.SetActive(true);
        }
        if (kiraRootObj != null) kiraRootObj.SetActive(false);
        if (rig != null)
        {
            rig.HideAll(false);
            rig.SetIdle(false);
            rig.SetBoard(true);
            rig.SetRetract(startStep >= 2);
            rig.Layout(GetCanvasWidth(), 1080f);
        }
        failRetry = false;
        EnterStep(startStep);
    }

    private float GetCanvasWidth()
    {
        if (host != null && host.CanvasRect != null) return host.CanvasRect.rect.width;
        return Screen.height > 0 ? 1080f * Screen.width / Screen.height : 1920f;
    }

    private void EnterStep(int newStep)
    {
        step = newStep;
        stepTime = 0f;
        PrologueBridge.TutorialSaveStep = newStep;
        PrologueBridge.TutorialRoadTab = newStep <= 2;
        PrologueBridge.TutorialAllowOverlay = newStep >= 4;
        switch (newStep)
        {
            case 0:
                SetObjective(PrologueTutorialCopy.Step0Objective);
                HudDirector.SetObjectiveHidden(true);
                if (rig != null)
                {
                    rig.SetRetract(false);
                    rig.SetBoard(true);
                    if (isolatedRoadHint) rig.SetBoardLines(PrologueTutorialCopy.Step0IsolatedBoard1, PrologueTutorialCopy.Step0IsolatedBoard2);
                    else if (failRetry) rig.SetBoardLines(PrologueTutorialCopy.Step0RetryBoard1, PrologueTutorialCopy.Step0RetryBoard2);
                    else rig.SetBoardLines(PrologueTutorialCopy.Step0Board1, PrologueTutorialCopy.Step0Board2);
                }
                {
                    RectTransform buildTarget = TutorialBuildRect();
                    if (buildTarget != null && host != null)
                    {
                        host.ShowGlow(buildTarget, new Vector2(22f, 22f), new Color(1f, 0.84f, 0.5f, 0.95f), 46f);
                        glowOnBuild = true; glowOnTab = false; glowOnCard = false;
                    }
                    else { glowOnBuild = false; glowOnTab = false; glowOnCard = false; }
                }
                failRetry = false;
                break;
            case 1:
                SetObjective(PrologueTutorialCopy.Step1Objective);
                HudDirector.SetObjectiveHidden(true);
                if (rig != null)
                {
                    rig.SetRetract(false);
                    rig.SetBoard(true);
                    rig.SetBoardLines(PrologueTutorialCopy.Step1Board1, PrologueTutorialCopy.Step1Board2);
                }
                glowOnBuild = false;
                {
                    R5MobileUI r5s = R5MobileUI.Instance;
                    if (r5s != null && r5s.catalog != null && r5s.catalog.IsOpen && r5s.catalog.SelectedCat != 5)
                        r5s.catalog.OpenAt(5, 0);
                    RectTransform card = FindRoadCardRect();
                    RectTransform target = card != null ? card : FindRoadTabRect();
                    if (target != null && host != null)
                    {
                        host.ShowGlow(target, new Vector2(14f, 14f), new Color(1f, 0.86f, 0.52f, 0.95f), 30f);
                        glowOnCard = card != null;
                        glowOnTab = card == null;
                    }
                    else { glowOnCard = false; glowOnTab = false; }
                }
                break;
            case 2:
                isolatedRoadHint = false;
                if (R5MobileUI.Instance != null) SetObjective(PrologueTutorialCopy.Step2ObjectivePick);
                else SetObjective(PrologueTutorialCopy.Step2LegacyPick);
                HudDirector.SetObjectiveHidden(false);
                if (rig != null)
                {
                    rig.SetRetract(true);
                    rig.SetBoard(false);
                }
                if (host != null) host.HideGlow();
                glowOnBuild = false; glowOnTab = false; glowOnCard = false;
                break;
            case 3:
                HudDirector.SetObjectiveHidden(false);
                if (rig != null)
                {
                    rig.SetRetract(true);
                    rig.SetBoard(false);
                }
                {
                    R5MobileUI r5 = R5MobileUI.Instance;
                    if (r5 != null)
                    {
                        // 确认铺路后会自动退出建造模式，这里不再需要点 ✕
                        SetObjective(PrologueTutorialCopy.Step3Objective);
                        HideTutorialGlow();
                    }
                    else
                    {
                        SetObjective(PrologueTutorialCopy.Step3LegacyObjective);
                        if (buildBtnRect != null && host != null)
                        {
                            host.ShowGlow(buildBtnRect, new Vector2(22f, 22f), new Color(1f, 0.84f, 0.5f, 0.95f), 46f);
                            glowOnBuild = true; glowOnTab = false; glowOnCard = false;
                        }
                    }
                }
                break;
            case 4:
                if (host != null) host.HideGlow();
                glowOnBuild = false; glowOnTab = false; glowOnCard = false;
                step4GlowCat = "";
                isolatedRoadHint = false;
                postRoadTime = 0f;
                nextPostRoadRefresh = 0f;
                manualPhase = "None";
                manualFocusUid = -1;
                HudDirector.SetObjectiveHidden(false);
                RestoreBuildButtonLabel();
                break;
        }
        PushR5Objective();
        Debug.Log($"[PrologueHandoff] step={step} obj={currentObjective}");
    }

    private RectTransform TutorialBuildRect()
    {
        R5MobileUI r5 = R5MobileUI.Instance;
        if (r5 != null && r5.actionBar != null && r5.actionBar.BuildButtonRect != null) return r5.actionBar.BuildButtonRect;
        return buildBtnRect;
    }

    private bool TutorialMenuOpen()
    {
        R5MobileUI r5 = R5MobileUI.Instance;
        if (r5 != null && r5.catalog != null) return r5.catalog.IsOpen;
        return BuildMenuUI.IsAnyMenuOpen;
    }

    private void PushR5Objective()
    {
        R5MobileUI r5 = R5MobileUI.Instance;
        if (r5 == null) return;
        r5.SetTutorialObjective(step >= 2 && !Hid ? currentObjective : "");
    }

    private RectTransform FindRoadTabRect()
    {
        R5MobileUI r5 = R5MobileUI.Instance;
        if (r5 != null && r5.catalog != null) return r5.catalog.RoadTabRect();
        if (buildMenu == null) buildMenu = FindObjectOfType<BuildMenuUI>();
        if (buildMenu != null && buildMenu.Tabs != null)
        {
            for (int i = 0; i < buildMenu.Tabs.Count; i++)
            {
                var tab = buildMenu.Tabs[i];
                if (tab != null && tab.Category == BuildingType.Road && tab.Toggle != null)
                    return (RectTransform)tab.Toggle.transform;
            }
        }
        return null;
    }

    private RectTransform FindRoadCardRect()
    {
        R5MobileUI r5 = R5MobileUI.Instance;
        if (r5 != null && r5.catalog != null) return r5.catalog.RoadCardRect();
        if (buildMenu == null) buildMenu = FindObjectOfType<BuildMenuUI>();
        if (buildMenu == null || buildMenu.ContentParent == null) return null;
        Transform content = buildMenu.ContentParent;
        for (int i = 0; i < content.childCount; i++)
        {
            Transform child = content.GetChild(i);
            if (!child.gameObject.activeInHierarchy) continue;
            BuildingListItemUI item = child.GetComponent<BuildingListItemUI>();
            if (item != null && item.Data != null && item.Data.buildingType == BuildingType.Road)
                return item.CardRect;
        }
        return null;
    }

    private void SetObjective(string text)
    {
        if (text == currentObjective) return;
        currentObjective = text;
        if (!Hid) HudDirector.SetHintOverride(text);
        PushR5Objective();
    }

    private void UpdateTutorial(float dt)
    {
        stepTime += dt;
        UpdateRigDock();
        HudDirector.SetObjectiveHidden(step <= 1 || Hid);
        if (step == 0)
        {
            if (TutorialMenuOpen() && Time.unscaledTime >= inputLockUntil)
                EnterStep(1);
        }
        else if (step == 1)
        {
            if (!TutorialMenuOpen() && gm.CurrentState != GameState.Building)
            {
                EnterStep(0);
            }
            else if (gm.CurrentState == GameState.Building)
            {
                var sel = buildManager != null ? buildManager.SelectedBuilding : null;
                if (sel != null && sel.buildingType == BuildingType.Road)
                    EnterStep(2);
            }
        }
        else if (step == 2)
        {
            if (gm.CurrentState == GameState.Normal && buildManager != null)
            {
                // 确认或取消都会退出建造；未连通则回到选路卡片重新铺
                if (!roadPlacedEver) failRetry = true;
                else isolatedRoadHint = !TutorialRoadConnected();
                EnterStep(0);
            }
            else if (gm.CurrentState == GameState.Building && buildManager != null)
            {
                R5MobileUI r5 = R5MobileUI.Instance;
                if (r5 != null)
                {
                    bool hasStart = r5.placement != null && r5.placement.RoadPhase == R123RoadPhase.End;
                    if (hasStart) isolatedRoadHint = false;
                    SetObjective(hasStart
                        ? PrologueTutorialCopy.Step2ObjectiveConfirm
                        : (isolatedRoadHint ? PrologueTutorialCopy.Step2Isolated : PrologueTutorialCopy.Step2ObjectivePick));
                }
                else
                {
                    string txt = buildManager.HasPreview
                        ? PrologueTutorialCopy.Step2LegacyConfirm
                        : PrologueTutorialCopy.Step2LegacyPick;
                    SetObjective(txt);
                }
            }
        }
        else if (step == 3)
        {
            if (gm.CurrentState == GameState.Normal)
                EnterStep(4);
        }
        else if (step == 4)
        {
            UpdatePostRoad(dt);
        }
    }

    private void UpdatePostRoad(float dt)
    {
        postRoadTime += dt;
        if (EconomyR3Mode.Enabled && EconomyR3.EconomyR3Runtime.Active)
        {
            var engM = EconomyR3.EconomyR3Api.Engine;
            if (engM != null && engM.manual)
            {
                UpdateManualPostRoad(engM);
                return;
            }
        }
        if (EconomyR3Mode.Enabled && EconomyR3.EconomyR3Runtime.Active)
        {
            var eng = EconomyR3.EconomyR3Api.Engine;
            if (eng == null) return;
            eng.EnsureComputed();
            bool hasConnRoad = false, resAny = false, shopAny = false, hasRes = false, hasShop = false, shopCustomer = false, resEarned = false, shopEarned = false;
            foreach (var b in eng.buildings)
            {
                if (b.is_road && b.accessible) hasConnRoad = true;
                if (b.bid == "road") continue;
                if (b.d.cat == "residence") resAny = true;
                if (b.d.cat == "commerce") shopAny = true;
                if (b.state != 1) continue;
                if (b.d.cat == "residence" && b.accessible && b.b.pop > 0)
                {
                    hasRes = true;
                    if (b.income_total > 0.0) resEarned = true;
                }
                if (b.d.cat == "commerce" && b.accessible)
                {
                    hasShop = true;
                    if (b.income_total > 0.0) shopEarned = true;
                }
            }
            foreach (var kv in eng.routes)
            {
                if (kv.Value == null) continue;
                if (!eng.by_uid.TryGetValue(kv.Key, out var rb) || rb.state != 1 || !rb.accessible) continue;
                foreach (var pair in kv.Value)
                {
                    if (!eng.by_uid.TryGetValue(pair[1], out var sb) || sb.state != 1 || !sb.accessible) continue;
                    shopCustomer = true;
                    break;
                }
                if (shopCustomer) break;
            }
            if (hasConnRoad && hasRes && resEarned && hasShop && shopCustomer && shopEarned)
            {
                FinishTutorial();
                return;
            }
            if (postRoadTime > 180f) { FinishTutorial(); return; }
            if (Time.unscaledTime < nextPostRoadRefresh) return;
            nextPostRoadRefresh = Time.unscaledTime + 0.2f;
            bool menuOpen = TutorialMenuOpen();
            if (!hasConnRoad)
            {
                SetObjective(PrologueTutorialCopy.Step4NeedRoad);
                ShowStep4Glow(menuOpen ? "road" : null);
            }
            else if (!resAny)
            {
                SetObjective(menuOpen ? PrologueTutorialCopy.Step4NeedHouseMenu : PrologueTutorialCopy.Step4NeedHouse);
                ShowStep4Glow(menuOpen ? "residence" : null);
            }
            else if (!hasRes)
            {
                SetObjective(PrologueTutorialCopy.Step4WaitHouse);
                ShowStep4Glow(null);
            }
            else if (!shopAny)
            {
                SetObjective(menuOpen ? PrologueTutorialCopy.Step4NeedShopMenu : PrologueTutorialCopy.Step4NeedShop);
                ShowStep4Glow(menuOpen ? "commerce" : null);
            }
            else
            {
                SetObjective(PrologueTutorialCopy.Step4AllSet);
                ShowStep4Glow(null);
            }
            return;
        }
        if (gm.totalMoneyCollected > 0)
        {
            FinishTutorial();
            return;
        }
        if (postRoadTime > 60f)
        {
            FinishTutorial();
            return;
        }
        if (Time.unscaledTime < nextPostRoadRefresh) return;
        nextPostRoadRefresh = Time.unscaledTime + 0.2f;
        bool bubble = false;
        Vector3 bubbleWorld = Vector3.zero;
        float minTimer = -1f;
        GridSystem grid = buildManager != null ? buildManager.GetGrid() : null;
        if (grid != null)
        {
            foreach (PlacedObject placed in grid.GetAllPlacedObjects())
            {
                BuildingInstance inst = placed.GetInstance();
                if (inst == null) continue;
                BuildingData data = inst.GetBuildingData();
                if (data == null || data.buildingType != BuildingType.Residential) continue;
                if (inst.CurrentState == BuildingInstance.BuildingState.rewardsRequired && inst.InteractionBubbleActive)
                {
                    bubble = true;
                    bubbleWorld = inst.transform.position + Vector3.up * 0.35f;
                    break;
                }
                if (inst.CurrentState == BuildingInstance.BuildingState.waiting && inst.IsConnectedToRoad)
                {
                    float tm = inst.StateTimer;
                    if (tm > 0f && (minTimer < 0f || tm < minTimer)) minTimer = tm;
                }
            }
        }
        if (bubble)
        {
            SetObjective("住宅冒泡泡啦！点它收下第一笔租金");
            if (cam != null && host != null)
            {
                Vector3 sp3 = cam.WorldToScreenPoint(bubbleWorld);
                host.ShowGlowPoint(new Vector2(sp3.x, sp3.y), 150f, new Color(1f, 0.86f, 0.52f, 1f));
            }
        }
        else
        {
            if (host != null) host.HideGlow();
            if (minTimer > 0f)
            {
                int secs = Mathf.Max(1, Mathf.CeilToInt(minTimer));
                SetObjective($"路铺好了！住宅约 {secs} 秒后冒泡泡，也可以先点农田播种或继续建造");
            }
            else
            {
                SetObjective("路铺好了！稍等片刻住宅就会冒泡泡，也可以先点农田播种或继续建造");
            }
        }
    }

    private void SetManualPhase(string phase, int focusUid, string objective, string glowKind = "")
    {
        if (manualPhase != phase || manualFocusUid != focusUid)
        {
            manualPhase = phase;
            manualFocusUid = focusUid;
            Debug.Log($"[PrologueHandoff] manual-phase={phase} uid={focusUid} focus={glowKind}");
        }
        if (objective != null) SetObjective(objective);
    }

    private void HideTutorialGlow()
    {
        glowOnBuild = false; glowOnTab = false; glowOnCard = false;
        if (host != null) host.HideGlow();
    }

    private void ShowTutorialGlow(RectTransform target, string kind)
    {
        if (target == null || host == null) { HideTutorialGlow(); return; }
        host.ShowGlow(target, new Vector2(14f, 14f), new Color(1f, 0.86f, 0.52f, 0.95f), 34f);
        glowOnBuild = kind == "build";
        glowOnTab = kind == "tab";
        glowOnCard = kind == "card";
    }

    // R12.3.6 手动教程高亮建筑本体，不再指向头顶图标
    private void GuideManualBody(int uid, string objective)
    {
        if (objective != null) SetObjective(objective);
        EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
        BuildingInstance inst = r3 != null ? r3.InstanceForUid(uid) : null;
        R5MobileUI r5 = R5MobileUI.Instance;
        Camera c = cam != null ? cam : Camera.main;
        if (inst == null || c == null || host == null || r5 == null
            || r5.catalog.IsOpen || r5.placement.CurrentMode != R5PlacementUi.Mode.None
            || r5.PausedNow || r5.dayIntro.Visible)
        {
            HideTutorialGlow();
            return;
        }
        Bounds vb;
        R123ConstructionVisual.VisibleTopWorld(inst, out vb);
        if (vb.size.x < 0.001f || vb.size.y < 0.001f)
        {
            Renderer rr = inst.GetComponentInChildren<Renderer>();
            vb = rr != null ? rr.bounds : new Bounds(inst.transform.position, new Vector3(0.6f, 0.6f, 0f));
        }
        Vector3 center = c.WorldToScreenPoint(vb.center);
        if (center.z < 0f) { HideTutorialGlow(); return; }
        Vector3 c0 = c.WorldToScreenPoint(new Vector3(vb.min.x, vb.min.y, vb.center.z));
        Vector3 c1 = c.WorldToScreenPoint(new Vector3(vb.max.x, vb.max.y, vb.center.z));
        float sizePx = Mathf.Clamp(Mathf.Max(Mathf.Abs(c1.x - c0.x), Mathf.Abs(c1.y - c0.y)) * 1.1f, 120f, 260f);
        // 画布单位换算，保证覆盖屏幕上的建筑范围
        float toCanvas = host.CanvasRect != null && host.CanvasRect.rect.height > 0.01f && Screen.height > 0
            ? host.CanvasRect.rect.height / Screen.height : 1f;
        host.ShowGlowPoint(new Vector2(center.x, center.y), sizePx * toCanvas, new Color(1f, 0.86f, 0.52f, 0.95f));
    }

    private static bool IsResidence(ER3Building b) => b != null && b.d != null && b.d.cat == "residence";
    private static bool IsCommerce(ER3Building b) => b != null && b.d != null && b.d.cat == "commerce";

    private void GuideManualPlace(string bid, int catIndex, BuildingType btype,
        string menuObj, string cardObj, string pageObj, string placeObj, string confirmObj, string cancelObj)
    {
        R5MobileUI r5 = R5MobileUI.Instance;
        GameManager gm2 = GameManager.Instance;
        if (r5 == null || gm2 == null) return;
        BuildingData sel = buildManager != null ? buildManager.SelectedBuilding : null;
        bool inBuild = gm2.CurrentState == GameState.Building && r5.placement.CurrentMode != R5PlacementUi.Mode.None;
        if (inBuild)
        {
            if (sel == null || sel.buildingType != btype || r5.placement.CurrentMode != R5PlacementUi.Mode.Place)
            {
                SetObjective(cancelObj);
                ShowTutorialGlow(r5.placement.CancelRect, "cancel");
                return;
            }
            if (r5.bm != null && r5.bm.PreviewCanBuild && r5.placement.ConfirmInteractable)
            {
                SetObjective(confirmObj);
                ShowTutorialGlow(r5.placement.ConfirmRect, "confirm");
            }
            else
            {
                SetObjective(placeObj);
                HideTutorialGlow();
            }
            return;
        }
        if (TutorialMenuOpen())
        {
            if (r5.catalog.SelectedCat != catIndex)
            {
                SetObjective(menuObj);
                ShowTutorialGlow(r5.catalog.TabRect(catIndex == 5 ? "road" : catIndex == 1 ? "commerce" : "residence"), "tab");
                return;
            }
            int cardIndex = -1;
            for (int i = 0; i < r5.catalog.CardCount; i++)
            {
                string cid; bool unl; double cost;
                if (r5.catalog.TryGetCardItem(i, out cid, out unl, out cost) && cid == bid) { cardIndex = i; break; }
            }
            if (cardIndex >= 0)
            {
                SetObjective(cardObj);
                ShowTutorialGlow(r5.catalog.CardRect(cardIndex), "card");
            }
            else
            {
                SetObjective(pageObj);
                HideTutorialGlow();
            }
            return;
        }
        SetObjective(menuObj);
        ShowTutorialGlow(TutorialBuildRect(), "build");
    }

    private void GuideManualRoad(string goal)
    {
        R5MobileUI r5 = R5MobileUI.Instance;
        GameManager gm2 = GameManager.Instance;
        if (r5 == null || gm2 == null) return;
        if (gm2.CurrentState == GameState.Building && r5.placement.CurrentMode == R5PlacementUi.Mode.Road)
        {
            if (r5.placement.RoadPhase == R123RoadPhase.End)
            {
                SetObjective(PrologueTutorialCopy.Step2ObjectiveConfirm);
                if (r5.placement.ConfirmInteractable) ShowTutorialGlow(r5.placement.ConfirmRect, "confirm");
                else HideTutorialGlow();
            }
            else
            {
                SetObjective(PrologueTutorialCopy.Step2ObjectivePick);
                if (r5.placement.ConfirmInteractable) ShowTutorialGlow(r5.placement.ConfirmRect, "confirm");
                else HideTutorialGlow();
            }
            return;
        }
        if (gm2.CurrentState == GameState.Building && r5.placement.CurrentMode != R5PlacementUi.Mode.None)
        {
            SetObjective("先点 ✕ 退出当前预览，再点「建造」选道路");
            ShowTutorialGlow(r5.placement.CancelRect, "cancel");
            return;
        }
        if (TutorialMenuOpen())
        {
            if (r5.catalog.SelectedCat != 5)
            {
                SetObjective("点「道路」分类");
                ShowTutorialGlow(r5.catalog.TabRect("road"), "tab");
            }
            else
            {
                RectTransform card = r5.catalog.RoadCardRect();
                if (card != null) { SetObjective("点一下「道路」卡片"); ShowTutorialGlow(card, "card"); }
                else { SetObjective(goal); HideTutorialGlow(); }
            }
            return;
        }
        SetObjective(goal);
        ShowTutorialGlow(TutorialBuildRect(), "build");
    }

    private void UpdateManualPostRoad(ER3Engine eng)
    {
        if (Time.unscaledTime < nextPostRoadRefresh) return;
        nextPostRoadRefresh = Time.unscaledTime + 0.12f;
        if (eng == null) return;
        eng.EnsureComputed();
        R5MobileUI r5 = R5MobileUI.Instance;
        GameManager gm2 = GameManager.Instance;
        if (r5 == null || gm2 == null) return;
        bool connectedRoad = false;
        ER3Building resB = null, shopB = null;
        foreach (var b in eng.buildings)
        {
            if (b.is_road)
            {
                if (b.accessible) connectedRoad = true;
                continue;
            }
            if (b.bid == "fountain" || b.bid == "heart_of_sea") continue;
            if (resB == null && IsResidence(b)) resB = b;
            if (shopB == null && IsCommerce(b)) shopB = b;
        }
        bool inPlace = gm2.CurrentState == GameState.Building || r5.placement.CurrentMode != R5PlacementUi.Mode.None;
        bool menuOpen = r5.catalog != null && r5.catalog.IsOpen;
        bool surfaceFree = !inPlace && !menuOpen;

        if (!connectedRoad)
        {
            SetManualPhase("RoadFix", -1, PrologueTutorialCopy.Step4NeedRoad);
            GuideManualRoad(PrologueTutorialCopy.Step4NeedRoad);
            return;
        }
        if (eng.HasPendingDrops)
        {
            SetManualPhase("CollectDrop", -1, PrologueTutorialCopy.Step4CollectDrop);
            HideTutorialGlow();
            return;
        }
        if (resB != null && shopB != null && resB.income_total > 0 && shopB.income_total > 0)
        {
            SetManualPhase("Done", -1, "", "");
            HideTutorialGlow();
            FinishTutorial();
            return;
        }
        if (resB == null)
        {
            SetManualPhase("PlaceHouse", -1, PrologueTutorialCopy.Step4BuildHouse);
            GuideManualPlace("harbor_hut", 0, BuildingType.Residential,
                PrologueTutorialCopy.Step4BuildHouse, PrologueTutorialCopy.Step4HouseCard, PrologueTutorialCopy.Step4HousePage,
                PrologueTutorialCopy.Step4HousePlace, PrologueTutorialCopy.Step4HouseConfirm, PrologueTutorialCopy.Step4HouseCancelWrong);
            return;
        }
        if (resB.state == 0)
        {
            if (!resB.accessible)
            {
                SetManualPhase("HouseRoadFix", resB.uid, PrologueTutorialCopy.Step4HouseRoadFix);
                GuideManualRoad(PrologueTutorialCopy.Step4HouseRoadFix);
                return;
            }
            var ms = eng.ManualStateOf(resB.uid);
            int stage = ms.ContainsKey("stage") ? System.Convert.ToInt32(ms["stage"]) : resB.build_stage;
            int stages = ms.ContainsKey("stages") ? System.Convert.ToInt32(ms["stages"]) : resB.build_stages;
            bool can = ms.ContainsKey("can_act") && ms["can_act"] is bool cb && cb;
            if (!can)
            {
                SetManualPhase("BuildHouseBusy", resB.uid, PrologueTutorialCopy.Step4HouseBusy);
                HideTutorialGlow();
                return;
            }
            string obj = string.Format(PrologueTutorialCopy.Step4HouseConstruct, stage, stages);
            SetManualPhase("BuildHouse", resB.uid, obj, "icon:build");
            GuideManualBody(resB.uid, obj);
            return;
        }
        if (resB.state == 1 && !resB.accessible)
        {
            SetManualPhase("HouseRoadFix", resB.uid, PrologueTutorialCopy.Step4HouseRoadFix);
            GuideManualRoad(PrologueTutorialCopy.Step4HouseRoadFix);
            return;
        }
        if (resB.income_ready && resB.pending_income > 0.001 && surfaceFree)
        {
            SetManualPhase("CollectHouse", resB.uid, PrologueTutorialCopy.Step4HouseCollect, "icon:collect");
            GuideManualBody(resB.uid, PrologueTutorialCopy.Step4HouseCollect);
            return;
        }
        if (shopB == null)
        {
            SetManualPhase("PlaceShop", -1, PrologueTutorialCopy.Step4ShopBuild);
            GuideManualPlace("stall", 1, BuildingType.Commercial,
                PrologueTutorialCopy.Step4ShopBuild, PrologueTutorialCopy.Step4ShopCard, PrologueTutorialCopy.Step4ShopPage,
                PrologueTutorialCopy.Step4ShopPlace, PrologueTutorialCopy.Step4ShopConfirm, PrologueTutorialCopy.Step4ShopCancelWrong);
            return;
        }
        if (shopB.state == 0)
        {
            if (!shopB.accessible)
            {
                SetManualPhase("ShopRoadFix", shopB.uid, PrologueTutorialCopy.Step4ShopRoadFix);
                GuideManualRoad(PrologueTutorialCopy.Step4ShopRoadFix);
                return;
            }
            var ms = eng.ManualStateOf(shopB.uid);
            int stage = ms.ContainsKey("stage") ? System.Convert.ToInt32(ms["stage"]) : shopB.build_stage;
            int stages = ms.ContainsKey("stages") ? System.Convert.ToInt32(ms["stages"]) : shopB.build_stages;
            bool can = ms.ContainsKey("can_act") && ms["can_act"] is bool cb && cb;
            if (!can)
            {
                SetManualPhase("BuildShopBusy", shopB.uid, PrologueTutorialCopy.Step4ShopBusy);
                HideTutorialGlow();
                return;
            }
            string obj = string.Format(PrologueTutorialCopy.Step4ShopConstruct, stage, stages);
            SetManualPhase("BuildShop", shopB.uid, obj, "icon:build");
            GuideManualBody(shopB.uid, obj);
            return;
        }
        if (shopB.state == 1 && !shopB.accessible)
        {
            SetManualPhase("ShopRoadFix", shopB.uid, PrologueTutorialCopy.Step4ShopRoadFix);
            GuideManualRoad(PrologueTutorialCopy.Step4ShopRoadFix);
            return;
        }
        if (shopB.shop_phase == 0)
        {
            if (resB.income_ready && resB.pending_income > 0.001 && surfaceFree)
            {
                SetManualPhase("CollectHouse", resB.uid, PrologueTutorialCopy.Step4HouseCollect, "icon:collect");
                GuideManualBody(resB.uid, PrologueTutorialCopy.Step4HouseCollect);
                return;
            }
            var ms = eng.ManualStateOf(shopB.uid);
            bool can = ms.ContainsKey("can_act") && ms["can_act"] is bool cb && cb;
            if (!can)
            {
                SetManualPhase("RestockWait", shopB.uid, PrologueTutorialCopy.Step4ShopNoStock);
                HideTutorialGlow();
                return;
            }
            SetManualPhase("Restock", shopB.uid, PrologueTutorialCopy.Step4ShopRestock, "icon:restock");
            GuideManualBody(shopB.uid, PrologueTutorialCopy.Step4ShopRestock);
            return;
        }
        if (shopB.shop_phase == 2)
        {
            string obj = shopB.pending_income > 0.001 ? PrologueTutorialCopy.Step4ShopCollect : PrologueTutorialCopy.Step4ShopZero;
            string ph = shopB.pending_income > 0.001 ? "CollectShop" : "ShopZero";
            SetManualPhase(ph, shopB.uid, obj, "icon:collect");
            GuideManualBody(shopB.uid, obj);
            return;
        }
        if (shopB.shop_phase == 1)
        {
            SetManualPhase("ShopOpen", shopB.uid, PrologueTutorialCopy.Step4ShopOpen);
            HideTutorialGlow();
            return;
        }
        SetManualPhase("Wait", -1, PrologueTutorialCopy.Step4AllSet);
        HideTutorialGlow();
    }

    // 菜单展开时把举牌立绘收到右上空白区，按实际渲染的菜单/顶栏边界避让
    private void UpdateRigDock()
    {
        if (rig == null || host == null || host.CanvasRect == null) return;
        if (!TutorialMenuOpen() || !rig.ShowingBoard)
        {
            rig.ClearDock();
            return;
        }
        R5MobileUI r5 = R5MobileUI.Instance;
        if (r5 == null || r5.safeRoot == null)
        {
            rig.ClearDock();
            return;
        }
        List<KeyValuePair<string, Rect>> bounds = r5.CollectLayoutBounds();
        var obstacles = new List<Rect>(bounds.Count + 1);
        for (int i = 0; i < bounds.Count; i++)
        {
            string key = bounds[i].Key;
            if (key.StartsWith("catalog.") || key.StartsWith("kira.")) continue;
            obstacles.Add(SafeRectToScreen(r5, bounds[i].Value));
        }
        Rect sheet;
        if (r5.catalog != null && r5.catalog.TryGetRestSheetScreenRect(out sheet))
            obstacles.Add(sheet);
        rig.SetDockObstaclesScreen(obstacles, PrologueDockLayout.DockMargin, PrologueDockLayout.DockGap);
    }

    private static Rect SafeRectToScreen(R5MobileUI r5, Rect r)
    {
        Vector2 a = r5.SafeToScreen(new Vector2(r.xMin, r.yMin));
        Vector2 b = r5.SafeToScreen(new Vector2(r.xMax, r.yMax));
        return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
    }

    public bool TryGetGlowScreenRect(out Rect screenRect)
    {
        screenRect = new Rect();
        if (host == null || host.GlowRect == null) return false;
        Vector3[] c = new Vector3[4];
        host.GlowRect.GetWorldCorners(c);
        Vector2 mn = new Vector2(float.MaxValue, float.MaxValue), mx = new Vector2(float.MinValue, float.MinValue);
        for (int i = 0; i < 4; i++)
        {
            Vector2 sp = RectTransformUtility.WorldToScreenPoint(null, c[i]);
            mn = Vector2.Min(mn, sp); mx = Vector2.Max(mx, sp);
        }
        screenRect = Rect.MinMaxRect(mn.x, mn.y, mx.x, mx.y);
        return true;
    }

    private void RestoreBuildButtonLabel()
    {
        if (buildBtnRect == null) return;
        var label = buildBtnRect.GetComponentInChildren<TMPro.TextMeshProUGUI>(true);
        if (label != null) label.text = "建造";
    }

    private void FinishTutorial()
    {
        Debug.Log($"[PrologueHandoff] tutorial-finish roads={roadPlacedCount} money={gm.totalMoneyCollected}");
        overlaysHidden = false;
        PrologueBridge.TutorialActive = false;
        PrologueBridge.TutorialRoadTab = false;
        PrologueBridge.TutorialAllowOverlay = false;
        PrologueBridge.SessionActive = false;
        manualPhase = "Done";
        manualFocusUid = -1;
        HudDirector.SetHintOverride(null);
        HudDirector.SetObjectiveHidden(false);
        RestoreBuildButtonLabel();
        R5MobileUI r5 = R5MobileUI.Instance;
        if (r5 != null)
        {
            r5.SetTutorialObjective("");
            if (r5.catalog != null) { r5.catalog.ForceCloseImmediate(); r5.catalog.ResetToDefaultCategory(); }
        }
        if (kiraRootObj != null && r5 == null) kiraRootObj.SetActive(true);
        KiraController kc = KiraController.Instance;
        if (kc != null)
        {
            if (kc.NormalKiraVisual != null) kc.NormalKiraVisual.SetActive(true);
            if (kc.SuggestionKiraVisual != null) kc.SuggestionKiraVisual.SetActive(false);
        }
        KiraIdle.Freeze = false;
        KiraIdle.LayoutScale = origKiraScale;
        KiraIdle.LayoutOffset = origKiraOffset;
        if (dialogueView != null) { dialogueView.Hide(true); dialogueView.Dispose(); dialogueView = null; }
        if (rig != null) { rig.Destroy(); rig = null; }
        if (host != null)
        {
            host.HideGlow();
            host.SetSkipVisible(false);
            host.SetSignVisible(false, true);
            host.HideRoadLine();
            if (host.Audio != null) host.Audio.StopAll();
            var h = host;
            host = null;
            Destroy(h.gameObject, 0.15f);
        }
        stage = Stage.Done;
        enabled = false;
    }

    // ------------------------------------------------------------------ debug helpers

    public void DebugSkipTail()
    {
        if (stage == Stage.Tail && framesReady > 2 && !tailSkipped && !PrologueBridge.SkippedStory)
            SkipTail();
    }

    public void DebugAdvanceLine()
    {
        if (stage == Stage.Tail && lineStarted && !lineDone)
        {
            if (dialogueView != null)
            {
                if (dialogueView.IsTyping) dialogueView.FinishTyping();
                else if (dialogueView.LineComplete)
                {
                    dialogueView.Advance();
                    lineDone = true;
                    dialogueView.Hide(false);
                    if (host != null) host.SetSkipVisible(false);
                    if (rig != null) { rig.SetIdle(false); rig.SetBoard(true); }
                    StartCoroutine(BoardIntroThenTutorial());
                }
            }
        }
    }

    public bool DebugBubbleScreenInfo(out Vector2 screenPos, out int secsLeft)
    {
        screenPos = Vector2.zero;
        secsLeft = -1;
        GridSystem grid = buildManager != null ? buildManager.GetGrid() : null;
        if (grid == null || cam == null) return false;
        float minTimer = -1f;
        foreach (PlacedObject placed in grid.GetAllPlacedObjects())
        {
            BuildingInstance inst = placed.GetInstance();
            if (inst == null) continue;
            BuildingData data = inst.GetBuildingData();
            if (data == null || data.buildingType != BuildingType.Residential) continue;
            if (inst.CurrentState == BuildingInstance.BuildingState.rewardsRequired && inst.InteractionBubbleActive)
            {
                Vector3 sp = cam.WorldToScreenPoint(inst.transform.position + Vector3.up * 0.35f);
                screenPos = new Vector2(sp.x, sp.y);
                secsLeft = 0;
                return true;
            }
            if (inst.CurrentState == BuildingInstance.BuildingState.waiting && inst.IsConnectedToRoad)
            {
                float tm = inst.StateTimer;
                if (tm > 0f && (minTimer < 0f || tm < minTimer)) minTimer = tm;
            }
        }
        secsLeft = minTimer > 0f ? Mathf.CeilToInt(minTimer) : -1;
        return false;
    }

    public Rect RigRectScreen(bool board)
    {
        if (rig == null) return new Rect();
        RectTransform rt = board ? rig.BoardRoot : rig.IdleRoot;
        if (rt == null || !rt.gameObject.activeInHierarchy) return new Rect();
        Vector3[] c = new Vector3[4];
        rt.GetWorldCorners(c);
        Vector2 mn = new Vector2(float.MaxValue, float.MaxValue), mx = new Vector2(float.MinValue, float.MinValue);
        for (int i = 0; i < 4; i++)
        {
            Vector2 sp = RectTransformUtility.WorldToScreenPoint(null, c[i]);
            mn = Vector2.Min(mn, sp); mx = Vector2.Max(mx, sp);
        }
        return Rect.MinMaxRect(mn.x, mn.y, mx.x, mx.y);
    }

    public Vector2 RigEyeScreen(bool board)
    {
        if (rig == null) return Vector2.zero;
        RectTransform rt = board ? rig.BoardRoot : rig.IdleRoot;
        float ex = board ? PrologueOnboardingRig.EyeBoardX : PrologueOnboardingRig.EyeIdleX;
        float ey = board ? PrologueOnboardingRig.EyeBoardY : PrologueOnboardingRig.EyeIdleY;
        Vector3 w = rt.TransformPoint(new Vector3(ex * PrologueOnboardingRig.Scale, -ey * PrologueOnboardingRig.Scale, 0f));
        Vector3 sp = RectTransformUtility.WorldToScreenPoint(null, w);
        return new Vector2(sp.x, sp.y);
    }

    public Rect RigBoardLineScreenRect(int i)
    {
        if (rig == null) return new Rect();
        var t = i == 0 ? rig.BoardLine1 : rig.BoardLine2;
        if (t == null) return new Rect();
        Vector3[] c = new Vector3[4];
        t.rectTransform.GetWorldCorners(c);
        Vector2 mn = new Vector2(float.MaxValue, float.MaxValue), mx = new Vector2(float.MinValue, float.MinValue);
        for (int k = 0; k < 4; k++)
        {
            Vector2 sp = RectTransformUtility.WorldToScreenPoint(null, c[k]);
            mn = Vector2.Min(mn, sp); mx = Vector2.Max(mx, sp);
        }
        return Rect.MinMaxRect(mn.x, mn.y, mx.x, mx.y);
    }

    public float RigBoardFontSize => rig != null && rig.BoardLine1 != null ? rig.BoardLine1.fontSize : 0f;
    public bool KiraLayoutRestored => KiraIdle.LayoutOffset == origKiraOffset && Mathf.Abs(KiraIdle.LayoutScale - origKiraScale) < 0.001f;
    public float RigRetractT => rig != null ? rig.RetractT : 0f;
    public string RigDebugRect => rig != null
        ? $"idlePos={rig.IdleRoot.anchoredPosition} boardPos={rig.BoardRoot.anchoredPosition} canvasPl={CanvasRectSize()}"
        : "no-rig";

    private string CanvasRectSize()
    {
        return host != null && host.CanvasRect != null ? host.CanvasRect.rect.width.ToString("F0") + "x" + host.CanvasRect.rect.height.ToString("F0") : "-";
    }

    public string DebugState()
    {
        return $"stage={stage} t={t:F2} reveal={revealValue:F2} title={titleAlpha:F2} step={step} " +
               $"tailSkip={tailSkipped} storySkip={PrologueBridge.SkippedStory} obj={currentObjective} " +
               $"glowBuild={glowOnBuild} glowTab={glowOnTab} glowCard={glowOnCard} roads={roadPlacedCount} " +
               $"kira={KiraPose} board={BoardVisible} retract={BoardRetracted} dock={RigDockT:F2}/{RigDockPlanned} line='{BoardLine1}|{BoardLine2}' " +
               $"dialogue={DialogueVisible} next={DialogueNextVisible} typing={DialogueTyping} " +
               $"hud={HudShown} oldKira={OldKiraShown} objCard={ObjectiveCardShown} " +
               $"gameState={(gm != null ? gm.CurrentState.ToString() : "-")} money={gm?.money}";
    }
}
