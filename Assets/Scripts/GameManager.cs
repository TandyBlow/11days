// GameManager.cs (已修改以配合SpriteRenderer闪回)
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public enum GameState { MainMenu, Normal, Building, Transitioning, Finale }

public enum DailyFocus { None, Farm, Shop, Build }

public class GameManager : MonoBehaviour
{
    public const float DawnChoiceSeconds = 8f;

    private static GameManager _instance;
    // 不触发查找/报错的空实例检查，供 EditMode 与静态公式使用
    public static GameManager Existing => _instance;
    public static GameManager Instance
    {
        get
        {
            if (_instance == null)
            {
                _instance = FindObjectOfType<GameManager>();
                if (_instance == null)
                {
                    Debug.LogError("场景中找不到 GameManager 实例！");
                }
            }
            return _instance;
        }
    }
    public GameState CurrentState { get; private set; }
    public int day = 9;
    // 命令行验收可覆盖日长；0 表示用场景里的序列化值
    public static int DayDurationOverride;
    // 晨间推荐按“种子+天数”哈希，保证同种子的“听/不听”对照跑在同一条建议序列上
    public static int FocusSeed;
    private int focusSeedValue;
    public float dayDuration = 120f;
    public float transDuration = 15f;
    public float flashDuration = 3f;
    private float dayTimer;
    public float DayTimeRemaining => dayTimer;
    public bool DayStartPending { get; private set; }

    // 晨间焦点只在本日有效，读档回 None
    public DailyFocus CurrentFocus { get; private set; }
    public DailyFocus RecommendedFocus { get; private set; }
    // 不看误导时的“诚实推荐”；拒绝琪拉实验用它做对照
    public DailyFocus HonestFocus { get; private set; }
    public bool RecommendedFocusMisleading { get; private set; }
    public bool DawnChoicePending { get; private set; }
    private float dawnChoiceTimer;

    // 原始经营设计没有每日焦点加成
    public float FarmSpeedMultiplier => 1f;
    public float ShopSpeedMultiplier => 1f;
    public float BuildCostMultiplier => 1f;

    public int GetBuildCost(BuildingData data)
    {
        if (data == null) return 0;
        return Mathf.RoundToInt(data.cost * BuildCostMultiplier);
    }

    [Header("开局资源")]
    [Tooltip("新开局时的现金")]
    public int startingMoney = 300;
    [Tooltip("新开局时的货物")]
    public int startingGoods = 50;

    public int population = 0;
    public int money = 100;
    public int goods = 50;

    // 新手目标的轻量统计，只在本局内有效，不进存档
    public int totalMoneyCollected;
    public int totalGoodsHarvested;
    public int commercialBuiltCount;
    public int totalBuildingsPlaced;
    // 验收统计：收入来源与建造支出，只在本局内有效，不进存档
    public int totalRentIncome;
    public int totalShopIncome;
    public int totalTradeIncome;
    public int totalBuildSpend;
    public int foodShortageCount;
    public UIManager uiManager;
    public Transform worldRoot;
    public static bool IsNewGamePlusPending { get; set; } = false;
    public bool isNewGamePlus { get; private set; } = false;

    public static bool ShouldLoadGame = false;
    private LayoutData initialLayout;

    public BuildingData RequestedBuilding { get; private set; }
    
    public static event Action<GameState> OnGameStateChanged;
    public static event Action<int> OnDayStart;
    public static event Action<int> OnDayEnd;
    public static event Action<float, float> OnTimeUpdated;

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }
        _instance = this;
        if (DayDurationOverride > 0) dayDuration = DayDurationOverride;

        if (SaveManager.IsolationFailed || (SaveManager.IsolationRequired && !SaveManager.IsIsolated))
        {
            Debug.LogError("[GameManager] 存档隔离未就绪，终止本局，避免触碰真实存档。");
            enabled = false;
            return;
        }

        initialLayout = Resources.Load<LayoutData>("InitialLayout");
        if (initialLayout == null)
        {
            Debug.LogError("!!!!!!!!!! 紧急错误：无法从 Resources 文件夹加载 InitialLayout！请检查文件名和位置！ !!!!!!!!!!");
        }
        if (IsNewGamePlusPending)
        {
            this.isNewGamePlus = true;
        }
    }

    public bool IsFreeBuild => FreeBuildMode.Active;

    private void Start()
    {
        if (Day10R7.R7Day10Mode.UseR7 && Day10R7.R7Day10Mode.QuickFixture)
        {
            StartCoroutine(Day10R7.R7FixtureTown.QuickRoutine(this));
            return;
        }
        if (FreeBuildMode.Wanted)
        {
            EnterFreeBuild();
        }
        else if (ShouldLoadGame)
        {
            LoadGameState();
        }
        else
        {
            StartNewGame();
        }
    }

    // 自由建造入口：空岛开局，可选继续上次自由建造布局；不读初始布局、不触发剧情/解锁/换日
    private void EnterFreeBuild()
    {
        FreeBuildMode.Active = true;
        GameManager.ShouldLoadGame = false;
        GameManager.IsNewGamePlusPending = false;
        day = 1;
        dayTimer = 0f;
        DawnChoicePending = false;
        dawnChoiceTimer = 0f;
        money = 999999;
        goods = 9999;
        population = 0;
        totalMoneyCollected = 0;
        totalGoodsHarvested = 0;
        commercialBuiltCount = 0;
        totalBuildingsPlaced = 0;
        totalRentIncome = 0;
        totalShopIncome = 0;
        totalTradeIncome = 0;
        totalBuildSpend = 0;
        foodShortageCount = 0;

        if (UnlockManager.Instance != null) UnlockManager.Instance.UnlockAllForFreeBuild();
        if (BuildManager.Instance != null)
        {
            BuildManager.Instance.LoadBuildingsFromSave(new List<BuildingSaveData>());
        }

        string layoutPath = FreeBuildMode.LayoutPathOverride ?? FreeBuildMode.ArgValue("-fbLayout");
        FreeBuildLayout layout = null;
        if (!string.IsNullOrEmpty(layoutPath) && System.IO.File.Exists(layoutPath))
            layout = SaveManager.LoadFreeBuildLayoutFromFile(layoutPath);
        else if (Array.IndexOf(Environment.GetCommandLineArgs(), "-fbNew") < 0)
            layout = SaveManager.LoadFreeBuildLayout();
        if (layout != null && layout.buildings != null && layout.buildings.Count > 0 && BuildManager.Instance != null)
            BuildManager.Instance.LoadBuildingsFromSave(layout.buildings);

        RecalculatePopulation();
        UpdateGameState(GameState.Normal);
        if (uiManager != null) uiManager.UpdateAllDisplays(money, goods);
        Debug.Log($"[FreeBuild] 进入自由建造：{BuildManager.Instance?.GetPlacedBuildingsSaveData().Count ?? 0} 栋建筑");
    }

    // 新游戏的唯一入口：Start() 与“读档失败”的回退都走这里，
    // 避免出现 day/money/population 没重置、解锁状态没清空的半初始化对局。
    private void StartNewGame()
    {
        DayStartPending = false;
        focusSeedValue = FocusSeed != 0 ? FocusSeed : System.Environment.TickCount;
        TradeManager.ResetDailyOrder();
        UnlockManager.Instance.ResetUnlocks();
        SuggestionTracker.Reset();
        day = 1;
        money = startingMoney;
        goods = startingGoods;
        population = 0;
        totalMoneyCollected = 0;
        totalGoodsHarvested = 0;
        commercialBuiltCount = 0;
        totalBuildingsPlaced = 0;
        totalRentIncome = 0;
        totalShopIncome = 0;
        totalTradeIncome = 0;
        totalBuildSpend = 0;
        foodShortageCount = 0;
        // R3 经营：新开局由引擎只放喷泉，不加载旧初始布局
        if (!EconomyR3Mode.Enabled && initialLayout != null)
        {
            BuildManager.Instance.LoadLayout(initialLayout);
            // 初始布局是“已经建好的镇子”，不能变成一堆工地
            BuildManager.Instance.CompleteAllConstruction();
        }
        RecalculateKiraMood();
        StartNewDay();
        StartCoroutine(TownMemory.CaptureInitialAfter(2.5f));
    }

    private void Update()
    {
        if (FreeBuildMode.Active) return;
        // 序章云层揭示与标题期间不计时
        if (PrologueBridge.TailActive) return;
        if (DayStartPending) return;
        if (MobileUIR5.R5MobileUI.Instance != null && MobileUIR5.R5MobileUI.Instance.dayIntro != null
            && MobileUIR5.R5MobileUI.Instance.dayIntro.Visible) return;
        // 晨卡按真实时间倒数；暂停时停表，避免选卡被悄悄跳过
        if (DawnChoicePending)
        {
            if (Time.timeScale > 0f && MobileUIR5.R5TimeControl.SimRunning) dawnChoiceTimer -= Time.unscaledDeltaTime;
            if (dawnChoiceTimer <= 0f) ChooseFocus(DailyFocus.None);
        }

        if (CurrentState != GameState.Normal) return;
        if (DawnChoicePending) return;
        if (EconomyR3Mode.Enabled && EconomyR3.EconomyR3Runtime.PlanFreeze)
        {
            OnTimeUpdated?.Invoke(dayTimer, dayDuration);
            return;
        }
        dayTimer -= MobileUIR5.R5TimeControl.SimDeltaTime;
        OnTimeUpdated?.Invoke(dayTimer, dayDuration);

        if (dayTimer <= 0)
        {
            // R12.4: 第九日结束前有未领掉落时停在结算前
            if (day == 9 && EconomyR3Mode.Enabled && EconomyR3.EconomyR3Runtime.Instance != null
                && EconomyR3.EconomyR3Runtime.Instance.engine != null
                && EconomyR3.EconomyR3Runtime.Instance.engine.HasPendingDrops)
            {
                dayTimer = 0f;
                MobileUIR5.R5TimeControl.DayEndHold = true;
                OnTimeUpdated?.Invoke(dayTimer, dayDuration);
                return;
            }
            MobileUIR5.R5TimeControl.DayEndHold = false;
            UpdateGameState(GameState.Transitioning);
            OnDayEnd?.Invoke(day);
            StartCoroutine(DayTransitionCoroutine());
        }
    }

    private IEnumerator DayTransitionCoroutine()
    {
        // R7.1：第九日结束直接进入第十日开场演出，保留玩家镜头不做黑场
        if (day == 9 && Day10R7.R7Day10Mode.UseR7 && !Day10R7.R7Day10Mode.LegacyRequested)
        {
            UpdateGameState(GameState.Transitioning);
            day++;
            dayTimer = dayDuration;
            yield return StartCoroutine(SaveCheckpointGuarded(day - 1, day, "day-end-day" + (day - 1)));
            if (worldRoot != null) worldRoot.gameObject.SetActive(true);
            UpdateGameState(GameState.Finale);
            Day10R7.R7Day10Flow.StartLiveOpening();
            yield break;
        }
        UpdateGameState(GameState.Transitioning);
        CameraController camController = Camera.main.GetComponent<CameraController>();

        // 1. 镜头平滑移动
        if (camController != null)
        {
            yield return StartCoroutine(camController.MoveToView(camController.flashbackCameraPosition, camController.flashbackCameraSize, 1.5f));
        }

        // 2. 屏幕沉入夜色；有闪回的日子用纯黑，普通日子用暖褐色，像黄昏而不是黑屏
        var flashbackEntry = FlashbackManager.Instance.GetFlashbackForDay(day);
        bool r6Flashback = FlashbackR6.FlashbackR6Runtime.IsAvailableFor(day);
        Color transitionColor = flashbackEntry != null || r6Flashback
            ? Color.black
            : new Color(0.16f, 0.09f, 0.07f, 1f);
        yield return StartCoroutine(uiManager.FadeScreenTo(transitionColor, 1.0f));

        if (flashbackEntry != null || r6Flashback)
        {
            // 在黑屏时，隐藏主游戏世界，并准备好闪回画面
            worldRoot.gameObject.SetActive(false);
            uiManager.HideInGameUI();

            bool r6Done = false;
            FlashbackR6.FlashbackFinishReason r6Reason = FlashbackR6.FlashbackFinishReason.None;
            bool r6Started = FlashbackR6.FlashbackR6Runtime.TryShow(day, reason =>
            {
                if (uiManager != null && uiManager.fadeScreen != null)
                {
                    uiManager.fadeScreen.color = Color.black;
                    uiManager.fadeScreen.raycastTarget = true;
                }
                r6Reason = reason;
                r6Done = true;
            });
            if (r6Started)
            {
                // 新闪回自带黑场与淡入，撤掉旧黑幕
                yield return StartCoroutine(uiManager.FadeScreen(false, 0.02f));
                yield return new WaitUntil(() => r6Done);
                if (r6Reason == FlashbackR6.FlashbackFinishReason.Fallback && flashbackEntry != null)
                {
                    yield return PlayLegacyFlashback(flashbackEntry);
                }
            }
            else if (flashbackEntry != null)
            {
                yield return PlayLegacyFlashback(flashbackEntry);
            }
        }
        else
        {
            // --- 普通日流程 ---
            yield return new WaitForSeconds(1.0f);
        }

        // --- 后续通用流程 ---
        // 8. 在黑屏期间处理后台逻辑
        // 这里不再直接触发 OnDayStart：解锁、天数 UI、立绘染色统一由 StartNewDay 触发一次。
        // 原先这里和 StartNewDay 各触发一次，同一天会跑两遍。
        day++;
        dayTimer = dayDuration;

        if (day == 10)
        {
            // 兼容/旧结局路径也先写第九日检查点，避免在存档前直接进入结局
            yield return StartCoroutine(SaveCheckpointGuarded(day - 1, day, "day-end-day" + (day - 1)));
            // 【改动】在进入结局前，确保主世界是可见的
            worldRoot.gameObject.SetActive(true);
            uiManager.ShowInGameUI();
            UpdateGameState(GameState.Finale);
            if (Day10R7.R7Day10Mode.UseR7)
            {
                Day10R7.R7Day10Flow.StartLive();
            }
            else if (FinaleManager.Instance != null) FinaleManager.Instance.StartFinale();
            else Debug.LogError("场景中找不到 FinaleManager!");
            yield break;
        }

        // 【改动】在恢复相机前，确保主世界重新可见
        worldRoot.gameObject.SetActive(true);
        uiManager.ShowInGameUI();

        if (camController != null)
        {
            yield return StartCoroutine(camController.RestoreOriginalView(0.01f));
        }

        // 9. 屏幕缓缓变亮
        yield return StartCoroutine(uiManager.FadeScreen(false, 1.0f));

        // 10. 开始新的一天（解锁、天数 UI、立绘都在这里触发）
        StartNewDay();
        // 11. 解锁完成后再写日结检查点（失败时提示重试/确认继续，不重复结算）
        yield return StartCoroutine(SaveCheckpointGuarded(day - 1, day, "day-end-day" + (day - 1)));
    }

    private IEnumerator PlayLegacyFlashback(FlashbackManager.FlashbackEntry legacyEntry)
    {
        FlashbackManager.Instance.ShowFlashback(legacyEntry);
        uiManager.fadeScreen.color = Color.black;
        yield return StartCoroutine(uiManager.FadeScreen(false, 0.5f));
        yield return new WaitForSeconds(flashDuration);
        yield return StartCoroutine(uiManager.FadeScreen(true, 0.45f));
        FlashbackManager.Instance.HideFlashback();
    }

    private void StartNewDay()
    {
        if (uiManager != null)
        {
            uiManager.UpdateAllDisplays(money, goods);
        }
        dayTimer = dayDuration;
        if (EconomyR3Mode.Enabled)
        {
            float r3Remaining;
            if (EconomyR3.EconomyR3Runtime.ConsumeRestoredDayTimer(out r3Remaining, dayDuration))
                dayTimer = r3Remaining;
        }
        CurrentFocus = DailyFocus.None;
        RecommendedFocus = PickRecommendedFocus();
        DawnChoicePending = false;
        dawnChoiceTimer = 0f;
        UpdateGameState(GameState.Normal);
        // 晨间台词可能带自己的表情，先按情绪定底色，再让 OnDayStart 覆盖
        KiraExpression.SetExpression(KiraMood.Expression);
        OnDayStart?.Invoke(day);
    }

    /// <summary>晨卡选择；超时传 None。选完焦点当天生效，次日 StartNewDay 重置。</summary>
    public void ChooseFocus(DailyFocus focus)
    {
        if (FreeBuildMode.Active || !DawnChoicePending) return;
        DawnChoicePending = false;
        CurrentFocus = focus;
        dawnChoiceTimer = 0f;
        if (focus == DailyFocus.None) return;
        if (focus != RecommendedFocus)
        {
            KiraMood.Notify(KiraSignal.WarningIgnored);
            KiraController.Instance?.ShowLine(KiraLineEvent.WarningIgnored);
            return;
        }
        KiraMood.Notify(RecommendedFocusMisleading ? KiraSignal.MisleadingTrusted : KiraSignal.WarningHeeded);
        KiraController.Instance?.ShowLine(RecommendedFocusMisleading
            ? KiraLineEvent.MisleadingTrusted
            : KiraLineEvent.WarningHeeded);
    }

    private DailyFocus PickRecommendedFocus()
    {
        EconomyMath.TownFlow flow = EconomyMath.MeasureTown(population);
        DailyFocus honest;
        if (flow.Shops == 0) honest = DailyFocus.Shop;
        else if (flow.GoodsPerMinute + 0.01f < flow.FoodPerMinute + flow.DemandPerMinute) honest = DailyFocus.Farm;
        else if (money >= 800) honest = DailyFocus.Build;
        else honest = DailyFocus.Shop;

        HonestFocus = honest;
        // 误导建议只推“今天就能多卖钱”的商铺：短期真的多赚，长期拖慢农田；
        // 其他类型的误导在缺粮时是纯损失，不算“有吸引力的错”。
        RecommendedFocusMisleading = false;
        float misleadingChance = Mathf.Clamp01((day - 1) / 8f);
        int seed = focusSeedValue != 0 ? focusSeedValue : FocusSeed;
        double roll = new System.Random(unchecked(seed * 73856093 ^ day * 19349663)).NextDouble();
        if (roll < misleadingChance && honest != DailyFocus.Shop && flow.Shops > 0 && goods >= 10)
        {
            honest = DailyFocus.Shop;
            RecommendedFocusMisleading = true;
        }
        return honest;
    }

    public static string FocusName(DailyFocus focus)
    {
        switch (focus)
        {
            case DailyFocus.Farm: return "农田";
            case DailyFocus.Shop: return "商铺";
            case DailyFocus.Build: return "建造";
            default: return "无";
        }
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused) SaveIfPlaying();
    }

    private void OnApplicationQuit()
    {
        SaveIfPlaying();
    }

    public void SaveIfPlaying()
    {
        SaveManager.RecordSkip("SaveIfPlaying", "mid-day-save-disabled");
    }

    public void SaveGameState()
    {
        SaveManager.RecordSkip("SaveGameState", "mid-day-save-disabled");
    }

    private SaveData BuildSaveData(int completedDay, int resumeDay)
    {
        SaveData data = new SaveData();
        data.checkpoint = true;
        data.completedDay = completedDay;
        data.resumeDay = resumeDay;
        data.day = resumeDay;
        data.money = money;
        data.goods = goods;
        data.population = population;
        data.placedBuildings = BuildManager.Instance.GetPlacedBuildingsSaveData();
        data.unlockedBuildingNames = UnlockManager.Instance.GetSaveData();
        data.isNewGamePlus = isNewGamePlus;
        data.suggestionCount = SuggestionTracker.ShownCount;
        data.misleadingSuggestionCount = SuggestionTracker.MisleadingCount;
        SuggestionTracker.CopyTextsTo(data.misleadingSuggestionTexts);
        if (EconomyR3Mode.Enabled && EconomyR3.EconomyR3Runtime.Instance != null)
            EconomyR3.EconomyR3Runtime.Instance.FillSaveData(data);
        if (PrologueBridge.TutorialActive)
        {
            data.tutorialActive = true;
            data.tutorialStep = PrologueBridge.TutorialSaveStep;
        }
        return data;
    }

    private bool SaveCheckpoint(int completedDay, int resumeDay, string source)
    {
        if (FreeBuildMode.Active) { SaveManager.RecordSkip(source, "free-build"); return false; }
        string missing = SaveManager.FaultComponent;
        if (string.IsNullOrEmpty(missing) && (BuildManager.Instance == null || UnlockManager.Instance == null))
            missing = "missing-managers";
        if (!string.IsNullOrEmpty(missing))
        {
            SaveManager.RecordFail(source, missing);
            return false;
        }
        if (EconomyR3Mode.Enabled && (EconomyR3.EconomyR3Runtime.Instance == null
            || EconomyR3.EconomyR3Runtime.Instance.engine == null))
        {
            SaveManager.RecordFail(source, "r3-engine-missing");
            return false;
        }
        return SaveManager.SaveGame(BuildSaveData(completedDay, resumeDay), source);
    }

    // 日结保存失败：明确提示、允许重试或确认风险后继续；重试只重新写盘，不会重跑结算/解锁/换日
    private IEnumerator SaveCheckpointGuarded(int completedDay, int resumeDay, string source)
    {
        if (FreeBuildMode.Active) { SaveManager.RecordSkip(source, "free-build"); yield break; }
        while (true)
        {
            bool ok = SaveCheckpoint(completedDay, resumeDay, source);
            if (ok) yield break;
            if (SaveManager.LastErrorCode == "free-build") yield break;
            bool retry = false, proceed = false;
            string msg = "第 " + completedDay + " 日的进度未能保存：" + SaveManager.DescribeError(SaveManager.LastErrorCode) + "。\n" +
                         "此前有效的存档已保留；重试只重新写入本次进度，不会重复结算、发放收入或进入下一天。";
            SaveDialog.Show("存档失败", msg, new[]
            {
                SaveDialog.Button("重试保存", true, () => { retry = true; }),
                SaveDialog.Button("仍然继续", false, () => { proceed = true; }),
            });
            while (!retry && !proceed) yield return null;
            SaveDialog.Hide();
            if (retry)
            {
                yield return null;
                continue;
            }
            Debug.LogWarning("[Save] player continued after failure source=" + source + " completedDay=" + completedDay + " err=" + SaveManager.LastErrorCode);
            yield break;
        }
    }

    private void ShowLoadFailure(string title, string message, string reason)
    {
        Debug.LogError("[Load] " + title + " reason=" + (reason ?? ""));
        Time.timeScale = 1f;
        PrologueBridge.SessionActive = false;
        PrologueBridge.TailActive = false;
        SaveDialog.Show(title, message, new[]
        {
            SaveDialog.Button("返回主菜单", false, () =>
            {
                SaveDialog.Hide();
                MobileUIR5.R5TimeControl.Reset();
                OverlayPanels.HideAll();
                Time.timeScale = 1f;
                SceneManager.LoadScene(Application.CanStreamedLevelBeLoaded(PrologueSwitch.MenuScene)
                    ? PrologueSwitch.MenuScene : "MainMenu");
            }),
            SaveDialog.Button("备份原文件并开始新游戏", true, () =>
            {
                string kept = SaveManager.BackupCurrentSaveFiles("unreadable");
                SaveManager.DeleteSaveData();
                SaveDialog.Hide();
                bool ng = SaveManager.HasCompletionFlag();
                IsNewGamePlusPending = ng;
                this.isNewGamePlus = ng;
                ShouldLoadGame = false;
                PrologueBridge.ResetAll();
                Debug.LogWarning("[Load] user chose new game; originals preserved: " + kept);
                StartNewGame();
            }),
        });
    }

    private void ShowRestoreNotice(int day)
    {
        Debug.LogWarning("[Load] restored from backup day=" + day);
        SaveDialog.Show("已从备份恢复",
            "主存档损坏或缺失，已从备份恢复到 Day " + day + "（第 " + day + " 日）。\n原主存档文件已保留，下次日结保存前不会覆盖备份。",
            new[] { SaveDialog.Button("知道了", true, () => SaveDialog.Hide()) });
    }

    public void QuitToMainMenuNoSave()
    {
        SaveManager.RecordSkip("QuitToMainMenuNoSave", "no-save");
        Time.timeScale = 1f;
        MobileUIR5.R5TimeControl.Reset();
        OverlayPanels.HideAll();
        PauseMenu pm = FindObjectOfType<PauseMenu>();
        if (pm != null) pm.ClearPausedState();
        SceneManager.LoadScene(Application.CanStreamedLevelBeLoaded(PrologueSwitch.MenuScene)
            ? PrologueSwitch.MenuScene : "MainMenu");
    }

    public void LoadGameState()
    {
        if (focusSeedValue == 0) focusSeedValue = FocusSeed != 0 ? FocusSeed : System.Environment.TickCount;
        TradeManager.ResetDailyOrder();
        SaveManager.SaveLoadInfo info = SaveManager.LoadGameDetailed();
        if (info.data == null)
        {
            ShowLoadFailure("存档无法读取", "主存档与备份均无法读取，原文件已原样保留，未被覆盖。", null);
            return;
        }
        SaveData data = info.data;
        bool fromBackup = info.source == SaveManager.SaveSource.Backup;
        if (EconomyR3Mode.Enabled && EconomyR3.EconomyR3Runtime.Instance != null)
        {
            EconomyR3.EconomyR3Runtime rt = EconomyR3.EconomyR3Runtime.Instance;
            SaveData r3Data;
            bool ok = rt.PreLoad(data, out r3Data);
            if (ok)
            {
                data = r3Data;
            }
            else
            {
                string mainReason = rt.LastPreLoadError ?? "r3-load-failed";
                SaveData bak;
                if (!fromBackup && SaveManager.TryLoadBackup(out bak))
                {
                    SaveData bakR3;
                    if (rt.PreLoad(bak, out bakR3))
                    {
                        data = bakR3;
                        fromBackup = true;
                        ok = true;
                        Debug.LogWarning("[Load] main save rejected (" + mainReason + "), restored backup");
                    }
                    else
                    {
                        mainReason = "主存档：" + mainReason + "；备份：" + (rt.LastPreLoadError ?? "r3-load-failed");
                    }
                }
                if (!ok)
                {
                    ShowLoadFailure("存档无法读取", "存档内容损坏或版本不兼容（" + mainReason + "）。\n原存档文件已原样保留，未被覆盖。", mainReason);
                    return;
                }
            }
        }
        bool checkpoint = data.version >= 5 && data.checkpoint;
        this.day = checkpoint ? data.resumeDay : data.day;
        this.money = data.money;
        this.goods = data.goods;
        this.population = data.population;
        this.isNewGamePlus = data.isNewGamePlus;
        // v3：2:1 投影把网格原点下移，旧存档的格子坐标要同步上移，否则会整体错位。
        if (data.version < 3)
        {
            if (data.placedBuildings != null)
            {
                foreach (BuildingSaveData building in data.placedBuildings)
                {
                    building.gridY += SaveData.V3GridYOffset;
                }
            }
            data.version = 3;
        }
        // v4：老存档里的建筑没有施工阶段，一律按已完工处理
        if (data.version < 4)
        {
            if (data.placedBuildings != null)
            {
                foreach (BuildingSaveData building in data.placedBuildings)
                {
                    building.constructionStage = -1;
                }
            }
            data.version = 4;
        }
        if (data.version < 5) data.version = 5;
        if (data.version < 6) data.version = 6;
        SuggestionTracker.LoadFrom(data.suggestionCount, data.misleadingSuggestionCount, data.misleadingSuggestionTexts);
        UnlockManager.Instance.LoadFromSave(data.unlockedBuildingNames);
        if (EconomyR3Mode.Enabled && EconomyR3.EconomyR3Runtime.Instance != null)
            EconomyR3.EconomyR3Runtime.Instance.RestoreWorld();
        else
            BuildManager.Instance.LoadBuildingsFromSave(data.placedBuildings);
        RecalculateKiraMood();
        int resumeDay = SaveManager.GetResumeDay(data);
        if (this.day >= 10)
        {
            dayTimer = dayDuration;
            EnterDay10FromLoad();
            if (fromBackup) ShowRestoreNotice(resumeDay);
            return;
        }
        if (checkpoint)
        {
            DayStartPending = true;
            dayTimer = dayDuration;
            UpdateGameState(GameState.Normal);
            StartCoroutine(StartCheckpointDay(data.tutorialActive, data.tutorialStep));
            if (fromBackup) ShowRestoreNotice(resumeDay);
            return;
        }
        StartNewDay();
        if (data.tutorialActive) PrologueBridge.RequestTutorialResume(data.tutorialStep);
        if (fromBackup) ShowRestoreNotice(resumeDay);
    }

    private IEnumerator StartCheckpointDay(bool tutorialActive, int tutorialStep)
    {
        yield return null;
        StartNewDay();
        if (tutorialActive) PrologueBridge.RequestTutorialResume(tutorialStep);
        yield return null;
        DayStartPending = false;
    }

    private void EnterDay10FromLoad()
    {
        if (worldRoot != null) worldRoot.gameObject.SetActive(true);
        if (uiManager != null) uiManager.ShowInGameUI();
        UpdateGameState(GameState.Finale);
        if (Day10R7.R7Day10Mode.UseR7)
        {
            // 检查点写于第九日结算后、开场演出之前；继续游戏重走同一开场与战斗
            Day10R7.R7Day10Flow.StartLiveOpening();
        }
        else if (FinaleManager.Instance != null) FinaleManager.Instance.StartFinale();
        else Debug.LogError("场景中找不到 FinaleManager!");
    }

    // 情绪不进存档：读档/新开局按世界重建，不携带上一局
    private void RecalculateKiraMood()
    {
        int trees = BuildManager.Instance != null
            ? BuildManager.Instance.CountBuildings(BuildingType.Decoration, "Decoration_01")
            : 0;
        if (EconomyR3Mode.Enabled && BuildManager.Instance != null && BuildManager.Instance.GetGrid() != null)
        {
            foreach (PlacedObject placed in BuildManager.Instance.GetGrid().GetAllPlacedObjects())
            {
                BuildingData d = placed != null ? placed.GetBuildingData() : null;
                if (d != null && d.buildingType == BuildingType.Decoration && WatercolorBuildingMap.IsTree(d.name)) trees++;
            }
        }
        KiraMood.RecalculateFromWorld(day, population, trees, money,
            SuggestionTracker.ShownCount, SuggestionTracker.MisleadingCount);
    }

    public void RequestEnterBuildMode(BuildingData buildingToBuild)
    {
        if (buildingToBuild == null) return;

        if (buildingToBuild.isSpecialReplacement && !FreeBuildMode.Active)
        {
            // 特殊替换不是“进入建造模式”，而是直接替换场上已有的建筑
            if (CurrentState == GameState.Building)
            {
                RequestEnterNormalMode();
            }
            BuildManager.Instance.TrySpecialReplacement(buildingToBuild);
            return;
        }

        RequestedBuilding = buildingToBuild;

        if (CurrentState == GameState.Building)
        {
            // 已经处于建造模式时状态不会变化，OnGameStateChanged 不会触发，
            // 必须直接通知 BuildManager 换选建筑，否则再点另一个建筑没反应。
            BuildManager.Instance.SetSelectedBuilding(buildingToBuild);
        }
        else
        {
            UpdateGameState(GameState.Building);
        }
    }

    public void RequestEnterNormalMode()
    {
        UpdateGameState(GameState.Normal);
    }

    /// 开发期调试：立刻结束今天，后续走正常的换日流程（闪回、存档、解锁都会正常跑）。
    public void SkipCurrentDay()
    {
        if (FreeBuildMode.Active) return;
        if (CurrentState != GameState.Normal) return;
        // 跳日不再等晨卡
        if (DawnChoicePending) ChooseFocus(DailyFocus.None);
        dayTimer = 0f;
    }

    /// 开发期调试：直接跳到第 9 天末尾，用来快速看到最终战与结局。
    public void JumpToFinale()
    {
        if (FreeBuildMode.Active) return;
        if (CurrentState != GameState.Normal) return;

        if (day < 9)
        {
            day = 9;
            StartNewDay();
        }
        SkipCurrentDay();
    }

    public void AddMoney(int amount)
    {
        money += amount;
        if (money < 0) money = 0;
        if (uiManager != null) uiManager.UpdateAllDisplays(money, goods);
    }

    public void AddGoods(int amount)
    {
        goods += amount;
        if (goods < 0) goods = 0;
        if (uiManager != null) uiManager.UpdateAllDisplays(money, goods);
    }
    
    public void AddPopulation(int amount)
    {
        population += amount;
        if (population < 0) population = 0;
    }

    // 人口由场上的住宅建筑推导，而不是在加载时累加。
    // 否则每次读档都会把住宅人口重新加一遍（存档里已经有一份），人口会不断翻倍。
    public void RecalculatePopulation()
    {
        if (EconomyR3Mode.Enabled && EconomyR3.EconomyR3Runtime.Active)
        {
            population = EconomyR3.EconomyR3Runtime.Instance.engine.TotalPop();
            return;
        }
        int total = 0;
        GridSystem grid = BuildManager.Instance != null ? BuildManager.Instance.GetGrid() : null;
        if (grid != null)
        {
            foreach (PlacedObject placedObject in grid.GetAllPlacedObjects())
            {
                BuildingData data = placedObject.GetBuildingData();
                if (data == null || data.buildingType != BuildingType.Residential) continue;
                // 工地不算入住，人口要等房子真正完工
                BuildingInstance instance = placedObject.GetInstance();
                if (instance != null && instance.IsUnderConstruction) continue;
                total += data.population;
            }
        }
        population = total;
    }

    internal void UpdateGameState(GameState newState)
    {
        if (CurrentState == newState) return;
        CurrentState = newState;
        if (newState != GameState.Building)
        {
            RequestedBuilding = null;
        }
        OnGameStateChanged?.Invoke(newState);
    }
}
