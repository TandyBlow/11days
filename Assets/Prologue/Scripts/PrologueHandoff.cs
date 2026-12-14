// PrologueHandoff.cs
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

// SampleScene 内接管：云层散开 → 第一日标题 → 路牌与建造按钮点亮 → 铺路教学
public class PrologueHandoff : MonoBehaviour
{
    public static PrologueHandoff Instance;

    public bool TutorialStarted => tutorialStarted;
    public int TutorialStep => step;
    public string ObjectiveText => currentObjective;
    public bool TailDone => tutorialStarted;
    public float TailTime => t;
    public bool BuildButtonGlow => glowOnBuild;
    public bool RoadTabGlow => glowOnRoadTab;
    public bool SignShowing => host != null && host.SignVisible;
    public float RevealProgress => revealValue;
    public float TitleAlpha => titleAlpha;

    private PrologueHost host;
    private Camera cam;
    private CameraController camController;
    private UIManager ui;
    private GameManager gm;
    private BuildManager buildManager;
    private BuildMenuUI buildMenu;
    private KiraIdle kiraIdle;
    private RectTransform kiraRect;
    private GameObject hudPanel;
    private GameObject demolishBtn;
    private RectTransform buildBtnRect;

    private const float RevealStart = 0.12f;
    private const float RevealDur = 2.45f;
    private const float TitleIn = 1.95f;
    private const float TitleInDur = 0.75f;
    private const float TitleHoldEnd = 5.15f;
    private const float TitleOutDur = 0.8f;
    private const float SignIn = 1.75f;
    private const float RoadSubIn = 2.35f;
    private const float TutorialStartNormal = 5.75f;

    private float t;
    private int framesReady;
    private bool tutorialStarted;
    private enum Stage { Tail, Tutorial, Done }
    private Stage stage = Stage.Tail;
    private float revealValue = 1f;
    private float titleAlpha;
    private bool signShown, roadShown, dawnPlayed;
    private bool tailSkipped;
    private float inputLockUntil;
    private float tutorialRealStart;
    private bool roadLineDismissed;

    // 教学
    private int step = -1;
    private string currentObjective = "";
    private float stepTime;
    private float postRoadTime;
    private float nextPostRoadRefresh;
    private bool glowOnBuild, glowOnRoadTab;
    private int roadPlacedCount;
    private bool keepKiraFrozen;
    private bool roadPlacedEver;
    private bool subscribed;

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
        if (!PrologueBridge.TailActive) return;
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
            if (kira != null) kiraRect = (RectTransform)kira.transform;
        }
        if (buildMenu != null && buildBtnRect == null) buildBtnRect = buildMenu.BuildButtonRect;
        if (hudPanel != null) hudPanel.SetActive(false);
        if (demolishBtn != null) demolishBtn.SetActive(false);
        KiraIdle.LayoutScale = 0.56f;
        KiraIdle.LayoutOffset = new Vector2(6f, -20f);
        keepKiraFrozen = true;
        if (!subscribed)
        {
            BuildManager.RoadPlaced += OnRoadPlaced;
            subscribed = true;
        }
        if (host != null)
        {
            host.ShowVeil(1f);
            if (!PrologueBridge.SkippedStory)
            {
                host.SetSkipVisible(true);
                if (host.Audio != null && host.Audio.CloudCount == 0) host.Audio.PlayCloud();
            }
        }
        t = 0f;
        framesReady = 0;
        ApplyCameraStart();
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
        if (camController != null) camController.enabled = true;
    }

    private void OnRoadPlaced()
    {
        roadPlacedEver = true;
        roadPlacedCount++;
        if (stage == Stage.Tutorial && step <= 2)
        {
            EnterStep(3);
        }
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
        if (stage == Stage.Tail)
        {
            framesReady++;
            UpdateTail(dt);
        }
        else if (stage == Stage.Tutorial)
        {
            UpdateTutorial(dt);
        }
    }

    private void LateUpdate()
    {
        if (stage == Stage.Done) return;
        if (stage == Stage.Tail && framesReady >= 3 && !tailSkipped)
        {
            float k;
            if (PrologueBridge.SkippedStory)
                k = Smooth((t - RevealStart) / 0.9f);
            else
                k = Smooth((t - 0.10f) / 2.9f);
            if (cam != null)
            {
                cam.transform.position = Vector3.Lerp(CamStartPos, CamEndPos, k);
                cam.orthographicSize = Mathf.Lerp(CamStartOrtho, CamEndOrtho, k);
            }
        }
        // 隐藏 HUD 部件（HudDirector 的 Start 可能晚于本组件的 Start）
        if (stage != Stage.Done && !tutorialStarted)
        {
            HudDirector.SetPrologueHidden(true);
            if (hudPanel != null && hudPanel.activeSelf) hudPanel.SetActive(false);
            if (demolishBtn != null && demolishBtn.activeSelf) demolishBtn.SetActive(false);
        }
        // 冻结琪拉立绘并摆放路牌
        if (kiraIdle != null)
        {
            if (keepKiraFrozen) KiraIdle.Freeze = true;
        }
        if (host != null && host.SignVisible && kiraRect != null)
        {
            Vector3 w = kiraRect.TransformPoint(new Vector3(kiraRect.rect.width * 0.60f, kiraRect.rect.height * 0.80f, 0f));
            Vector2 sp = RectTransformUtility.WorldToScreenPoint(null, w);
            host.PlaceSignScreen(sp, new Vector2(96f, 34f));
        }
    }

    private void UpdateTail(float dt)
    {
        float skipDur = tailSkipped ? 0.75f : 0.95f;
        bool skipped = PrologueBridge.SkippedStory;
        float startAt = RevealStart;
        float dur = skipped || tailSkipped ? skipDur : RevealDur;

        // 尾段跳过按钮
        if (!skipped && host != null && !tailSkipped && framesReady > 2)
        {
            bool skipClick = host.SkipContains(Input.mousePosition) && Input.GetMouseButtonDown(0);
            bool skipKey = Input.GetKeyDown(KeyCode.Escape);
            if (skipClick || skipKey)
            {
                tailSkipped = true;
                host.SetSkipVisible(false);
                t = Mathf.Max(t, startAt);
                RevealStartJump(skipDur);
                return;
            }
        }

        if (framesReady < 3)
        {
            if (host != null) host.ShowVeil(1f);
            revealValue = 1f;
            return;
        }
        if (tailSkipped) return; // QuickReveal 协程接管云幕与镜头
        t += dt;
        float k = Mathf.Clamp01((t - startAt) / dur);
        k = skipped ? k * k * (3f - 2f * k) : Smooth(k);
        revealValue = 1f - k;
        if (host != null)
        {
            if (revealValue > 0.001f) host.ShowVeil(revealValue);
            else host.HideVeil();
        }

        if (skipped)
        {
            if (t >= startAt + dur)
            {
                if (host != null) host.HideVeil();
                StartTutorial();
            }
            return;
        }

        // 路牌与建造按钮高亮
        if (t >= SignIn)
        {
            if (!signShown && host != null)
            {
                host.SetSignVisible(true);
                signShown = true;
            }
            if (!glowOnBuild && buildBtnRect != null && host != null)
            {
                host.ShowGlow(buildBtnRect, new Vector2(22f, 22f), new Color(1f, 0.84f, 0.5f, 0.95f), 46f);
                glowOnBuild = true;
            }
        }
        // 第一日标题
        if (t >= TitleIn)
        {
            float a;
            if (t < TitleHoldEnd) a = Mathf.Clamp01((t - TitleIn) / TitleInDur);
            else a = 1f - Mathf.Clamp01((t - TitleHoldEnd) / TitleOutDur);
            a = Smooth(a);
            titleAlpha = a;
            float inp = Smooth((t - TitleIn) / 1.1f);
            float scale = Mathf.Lerp(0.93f, 1.0f, inp);
            host.ShowTitle(a, scale, Mathf.Lerp(-12f, 4f, inp));
            if (!dawnPlayed && host.Audio != null)
            {
                host.Audio.PlayDawn();
                dawnPlayed = true;
            }
        }
        // 琪拉尾句
        if (t >= RoadSubIn && !roadShown && host != null)
        {
            PrologueLine road = PrologueData.Find(PrologueData.Load(), "road");
            bool plus = gm != null ? gm.isNewGamePlus : GameManager.IsNewGamePlusPending;
            host.BeginRoadLine(PrologueData.TextFor(road, plus));
            roadShown = true;
        }
        if (t >= TutorialStartNormal)
        {
            StartTutorial();
        }
    }

    private void RevealStartJump(float skipDur)
    {
        // 跳过尾段演出：快速掀开云幕
        StartCoroutine(QuickReveal(skipDur));
    }

    private IEnumerator QuickReveal(float dur)
    {
        float e = 0f;
        while (e < dur)
        {
            e += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(e / dur);
            revealValue = 1f - k * k * (3f - 2f * k);
            if (host != null) host.ShowVeil(revealValue);
            if (cam != null)
            {
                float kk = Smooth(e / dur);
                cam.transform.position = Vector3.Lerp(CamStartPos, CamEndPos, kk);
                cam.orthographicSize = Mathf.Lerp(CamStartOrtho, CamEndOrtho, kk);
            }
            yield return null;
        }
        if (host != null) host.HideVeil();
        if (stage == Stage.Tail) StartTutorial();
    }

    // ------------------------------------------------------------------ tutorial

    private void StartTutorial()
    {
        if (tutorialStarted) return;
        tutorialStarted = true;
        stage = Stage.Tutorial;
        titleAlpha = 0f;
        tutorialRealStart = Time.unscaledTime;
        inputLockUntil = Time.unscaledTime + 0.35f;
        PrologueBridge.TailActive = false;
        PrologueBridge.TutorialActive = true;
        PrologueBridge.TutorialRoadTab = true;
        PrologueBridge.SessionActive = true;
        if (host != null)
        {
            host.HideVeil();
            host.SetSkipVisible(false);
            host.ShowTitle(0f, 1f, 0f);
            if (!PrologueBridge.SkippedStory)
            {
                host.SetSignVisible(true);
                signShown = true;
            }
            else
            {
                host.SetSignVisible(false, true);
                signShown = false;
                keepKiraFrozen = false;
            }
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
        HudDirector.SetPrologueHidden(false);
        if (hudPanel != null) hudPanel.SetActive(true);
        if (demolishBtn != null) demolishBtn.SetActive(true);
        EnterStep(0);
        Debug.Log($"[PrologueHandoff] tutorial-start skipped={PrologueBridge.SkippedStory} t={t:F2}");
    }

    private void EnterStep(int newStep)
    {
        step = newStep;
        stepTime = 0f;
        if (host == null) return;
        PrologueBridge.TutorialRoadTab = newStep <= 2;
        switch (newStep)
        {
            case 0:
                SetObjective("点击右下角的建造按钮，打开建造菜单");
                if (buildBtnRect != null)
                {
                    host.ShowGlow(buildBtnRect, new Vector2(22f, 22f), new Color(1f, 0.84f, 0.5f, 0.95f), 46f);
                    glowOnBuild = true; glowOnRoadTab = false;
                }
                break;
            case 1:
                SetObjective("选择路分类，点击道路卡片");
                glowOnBuild = false;
                RectTransform tabRect = FindRoadTabRect();
                if (tabRect != null)
                {
                    host.ShowGlow(tabRect, new Vector2(14f, 14f), new Color(1f, 0.86f, 0.52f, 0.95f), 30f);
                    glowOnRoadTab = true;
                }
                break;
            case 2:
                SetObjective("在地面上点一下放下路，再点一下确认（绿色格子可铺）");
                host.HideGlow();
                glowOnBuild = false; glowOnRoadTab = false;
                break;
            case 3:
                SetObjective("路铺好了！再点右下角的取消按钮结束连续铺路");
                host.SetSignVisible(false);
                keepKiraFrozen = false;
                if (buildBtnRect != null)
                {
                    host.ShowGlow(buildBtnRect, new Vector2(22f, 22f), new Color(1f, 0.84f, 0.5f, 0.95f), 46f);
                    glowOnBuild = true; glowOnRoadTab = false;
                }
                break;
            case 4:
                host.HideGlow();
                glowOnBuild = false; glowOnRoadTab = false;
                postRoadTime = 0f;
                break;
        }
        Debug.Log($"[PrologueHandoff] step={step} obj={currentObjective}");
    }

    private RectTransform FindRoadTabRect()
    {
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

    private void SetObjective(string text)
    {
        if (text == currentObjective) return;
        currentObjective = text;
        HudDirector.SetHintOverride(text);
    }

    private void UpdateTutorial(float dt)
    {
        stepTime += dt;
        if (step == 0)
        {
            if (BuildMenuUI.IsAnyMenuOpen)
            {
                if (Time.unscaledTime >= inputLockUntil) EnterStep(1);
            }
        }
        else if (step == 1)
        {
            if (!BuildMenuUI.IsAnyMenuOpen && gm.CurrentState != GameState.Building)
            {
                EnterStep(0);
            }
            else if (gm.CurrentState == GameState.Building)
            {
                var sel = buildManager != null ? buildManager.SelectedBuilding : null;
                if (sel != null && sel.buildingType == BuildingType.Road)
                {
                    EnterStep(2);
                }
            }
        }
        else if (step == 2)
        {
            if (gm.CurrentState == GameState.Normal && !roadPlacedEver)
            {
                EnterStep(0);
                SetObjective("还没铺路呢：再点右下角的建造按钮试一次");
            }
            else if (gm.CurrentState == GameState.Building && buildManager != null)
            {
                string txt = buildManager.HasPreview
                    ? "再点一下相同位置确认铺路（可连续铺路）"
                    : "在地面上点一下放下路，再点一下确认（绿色格子可铺）";
                SetObjective(txt);
            }
        }
        else if (step == 3)
        {
            if (gm.CurrentState == GameState.Normal)
            {
                EnterStep(4);
            }
        }
        else if (step == 4)
        {
            UpdatePostRoad(dt);
        }

        // 尾句字幕：菜单打开或稍后自动收起
        if (roadShown && !roadLineDismissed && host != null)
        {
            bool menuOpen = BuildMenuUI.IsAnyMenuOpen;
            if (menuOpen || gm.CurrentState == GameState.Building || Time.unscaledTime - tutorialRealStart > 2.2f)
            {
                host.HideRoadLine();
                roadLineDismissed = true;
            }
        }
    }

    private void UpdatePostRoad(float dt)
    {
        postRoadTime += dt;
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

    private void FinishTutorial()
    {
        Debug.Log($"[PrologueHandoff] tutorial-finish roads={roadPlacedCount} money={gm.totalMoneyCollected}");
        PrologueBridge.TutorialActive = false;
        PrologueBridge.TutorialRoadTab = false;
        PrologueBridge.SessionActive = false;
        HudDirector.SetHintOverride(null);
        keepKiraFrozen = false;
        KiraIdle.Freeze = false;
        if (host != null)
        {
            host.HideGlow();
            host.SetSkipVisible(false);
            host.SetSignVisible(false, true);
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
        {
            tailSkipped = true;
            if (host != null) host.SetSkipVisible(false);
            t = Mathf.Max(t, RevealStart);
            RevealStartJump(0.75f);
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

    public string DebugState()
    {
        return $"stage={stage} t={t:F2} reveal={revealValue:F2} title={titleAlpha:F2} step={step} " +
               $"tailSkip={tailSkipped} storySkip={PrologueBridge.SkippedStory} obj={currentObjective} " +
               $"glowBuild={glowOnBuild} glowTab={glowOnRoadTab} sign={SignShowing} roads={roadPlacedCount} " +
               $"gameState={(gm != null ? gm.CurrentState.ToString() : "-")} money={gm?.money} " +
               $"timer={(gm != null ? "?" : "-")}";
    }
}
