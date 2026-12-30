// KiraController.cs (Updated for Sprite Swapping)
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

public class KiraController : MonoBehaviour
{
    // public static KiraController Instance { get; private set; }
    private static KiraController _instance;
    public static KiraController Instance
    {
        get
        {
            if (_instance == null)
            {
                _instance = FindObjectOfType<KiraController>();
            }
            return _instance;
        }
    }
    private SuggestionDatabase suggestionDatabase;

    [Header("视觉与UI组件")]
    [Tooltip("包含普通立绘的GameObject")]
    [SerializeField] private GameObject normalKiraVisual; 
    [Tooltip("包含举牌立绘和建议文本的GameObject")]
    [SerializeField] private GameObject suggestionKiraVisual; 
    [Tooltip("显示建议文本的TextMeshPro组件")]
    [SerializeField] private TextMeshProUGUI suggestionText; 

    [Header("系统参数")]
    [Tooltip("基础检查间隔（秒），每隔这么久尝试触发一次通用建议")]
    [SerializeField] private float generalCheckInterval = 45f;
    [Tooltip("建议显示时长（秒）")]
    [SerializeField] private float suggestionDisplayTime = 8f;

    [Header("随天数变化的立绘")]
    [Tooltip("第 1 天的立绘颜色")]
    [SerializeField] private Color firstDayTint = Color.white;
    [Tooltip("最后一天的立绘颜色（设计文档：眼睛由蓝变暗、最后一天变红）")]
    [SerializeField] private Color finalDayTint = new Color(1f, 0.74f, 0.69f, 1f);
    [Tooltip("到第几天达到最终颜色")]
    [SerializeField] private int finalTintDay = 9;

    [Header("情境触发")]
    [Tooltip("多久检查一次情境建议（秒）")]
    [SerializeField] private float contextCheckInterval = 3f;
    [Tooltip("建议没有填 triggerValue 时，低现金建议的默认阈值")]
    [SerializeField] private float defaultLowMoneyThreshold = 150f;
    [Tooltip("建议没有填 triggerValue 时，低货物建议的默认阈值")]
    [SerializeField] private float defaultLowGoodsThreshold = 20f;

    public GameObject NormalKiraVisual => normalKiraVisual;
    public GameObject SuggestionKiraVisual => suggestionKiraVisual;
    public TextMeshProUGUI SuggestionText => suggestionText;
    public Sprite PortraitSprite => normalKiraImage != null ? normalKiraImage.sprite : null;
    public Color CurrentTint => normalKiraImage != null ? normalKiraImage.color : Color.white;
    public Sprite SuggestionSprite => suggestionKiraImage != null ? suggestionKiraImage.sprite : null;
    public KiraExpression.State CurrentExpression => KiraExpression.Current;
    public void SetExpression(KiraExpression.State state) => KiraExpression.SetExpression(state);
    public void ForceBlink() => KiraExpression.ForceBlinkAll();

    public KiraLineEvent LastLineEvent { get; private set; }
    public string LastLineText { get; private set; }
    public bool SpeechBubbleVisible => bubbleRoot != null && bubbleRoot.gameObject.activeSelf;
    public TextMeshProUGUI SpeechBubbleText => bubbleText;
    public RectTransform SpeechBubbleRect => bubbleRoot;
    public bool HasPlayedLine(KiraLineEvent evt) => playedLines.Contains(evt);
    public bool IsSpeaking => isShowingSuggestion;
    public bool CanShowSuggestion => !isShowingSuggestion && Time.unscaledTime >= nextSuggestionReadyAt;

    // 内部状态
    private Dictionary<SuggestionData, float> suggestionCooldowns = new Dictionary<SuggestionData, float>();
    private bool isShowingSuggestion = false;
    private float generalCheckTimer;
    private float contextCheckTimer;
    private Image normalKiraImage;
    private Image suggestionKiraImage;

    // 行为台词气泡：380×150，贴脸，30 字/秒打字机
    private const float SpeechCharsPerSecond = 30f;
    private const float SuggestionGlobalCooldown = 22f;
    private static readonly Vector2 SpeechBubbleSize = new Vector2(440f, 180f);
    private RectTransform bubbleRoot;
    private TextMeshProUGUI bubbleText;
    private readonly HashSet<KiraLineEvent> playedLines = new HashSet<KiraLineEvent>();
    private KiraLine pendingLine;
    private float nextSuggestionReadyAt;
    private bool skipBubble;

    // 情境建议的检查顺序：越具体越先检查，避免只缺货的时候先弹出泛泛的闲聊
    private static readonly SuggestionTrigger[] ContextualTriggers =
    {
        SuggestionTrigger.LowGoods,
        SuggestionTrigger.LowMoney,
        SuggestionTrigger.NoCommercial
    };

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }
        _instance = this;
        // --- 紧急修复：在这里加载资源 ---
        suggestionDatabase = Resources.Load<SuggestionDatabase>("SuggestionDatabase"); // <-- 把 "SuggestionDatabase" 换成你的文件名
        if (suggestionDatabase == null)
        {
            Debug.LogError("!!!!!!!!!! 紧急错误：无法从 Resources 文件夹加载 SuggestionDatabase！请检查文件名和位置！ !!!!!!!!!!");
        }

        // 立绘随天数变化只需要改 Image.color，不需要新美术
        if (normalKiraVisual != null) normalKiraImage = normalKiraVisual.GetComponent<Image>();
        if (suggestionKiraVisual != null) suggestionKiraImage = suggestionKiraVisual.GetComponent<Image>();
        AttachExpression(normalKiraImage);
        AttachExpression(suggestionKiraImage);
        if (normalKiraImage == null)
        {
            Debug.LogWarning("KiraController：normalKiraVisual 上找不到 Image，立绘随天数变化不会生效。");
        }
        BuildSpeechBubble();
    }

    private void OnEnable()
    {
        GameManager.OnDayStart += HandleDayStart;
        GameManager.OnDayEnd += HandleDayEnd;
        KiraMood.Changed += HandleMoodChanged;
    }

    private void OnDisable()
    {
        GameManager.OnDayStart -= HandleDayStart;
        GameManager.OnDayEnd -= HandleDayEnd;
        KiraMood.Changed -= HandleMoodChanged;
        if (bubbleRoot != null) bubbleRoot.gameObject.SetActive(false);
        isShowingSuggestion = false;
    }

    private static readonly string[] MorningLines =
    {
        "", "你醒了。今天，我们从这里开始。", "看，岛已经开始像样了。", "房子冒起泡泡时，记得去收租金。",
        "我昨晚梦见火。大概只是梦吧。", "今天的风，有点奇怪。", "你听见灰烬的声音了吗？没有吗。",
        "别去看那些树。它们只是树。", "如果……我是说如果，你会站在我这边吗？", "明天，岛上会很热闹。相信我。",
    };

    private void HandleDayStart(int newDay)
    {
        ApplyDayTint(newDay);
        // 序章已演过苏醒与初见，第一天不再重复晨间台词
        if (PrologueBridge.SessionActive) return;
        // 第 4 天和第 8 天的关键句必现，且各只出现一次
        if (newDay == 4)
        {
            ShowLine(KiraLineEvent.DayFourHint);
            return;
        }
        if (newDay == 8)
        {
            ShowLine(KiraLineEvent.DayEightDoubt);
            return;
        }
        StartCoroutine(MorningComment(newDay));
    }

    private void HandleDayEnd(int endedDay)
    {
        GameManager gm = GameManager.Instance;
        if (gm == null) return;
        if (KiraMood.NotifyDayEnd(gm.money)) ShowLine(KiraLineEvent.CashHoard);
    }

    private void HandleMoodChanged()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null || gm.CurrentState != GameState.Normal) return;
        KiraExpression.SetExpression(KiraMood.Expression);
    }

    private IEnumerator MorningComment(int newDay)
    {
        yield return new WaitForSeconds(2.2f);
        if (newDay >= 0 && newDay < MorningLines.Length && !isShowingSuggestion)
        {
            string line = MorningLines[newDay];
            // 二周目开场：她记得上一次，玩家也该注意到“有些东西不一样”
            if (GameManager.Instance != null && GameManager.Instance.isNewGamePlus)
            {
                if (newDay == 1) line = "你回来了。……这次，有些东西不一样了。";
                else if (newDay == 2) line = "建造列表的最后，多了些我也看不懂的东西。你要试试吗？";
            }
            // 每早的表情跟着台词走：第 9 天她嘴上说“相信我”
            KiraExpression.State morningMood = newDay == 9 ? KiraExpression.State.Concealing
                : newDay == 5 || newDay == 6 ? KiraExpression.State.Worried
                : newDay == 7 ? KiraExpression.State.Cold
                : KiraExpression.State.Soft;
            KiraExpression.SetExpression(morningMood);
            ShowComment(line, 4.2f);
        }
    }

    /// 第 1 天原色，越往后越暗，最后一天偏红。用乘法染色，所以不需要额外立绘资源。
    private void ApplyDayTint(int currentDay)
    {
        float divisor = Mathf.Max(1, finalTintDay - 1);
        float progress = Mathf.Clamp01((currentDay - 1f) / divisor);
        Color tint = Color.Lerp(firstDayTint, finalDayTint, progress);

        if (normalKiraImage != null) normalKiraImage.color = tint;
        if (suggestionKiraImage != null) suggestionKiraImage.color = tint;
        if (normalKiraImage != null) normalKiraImage.GetComponent<KiraExpression>()?.SetTint(tint);
        if (suggestionKiraImage != null) suggestionKiraImage.GetComponent<KiraExpression>()?.SetTint(tint);
    }

    private static void AttachExpression(Image image)
    {
        if (image != null && image.GetComponent<KiraExpression>() == null)
        {
            image.gameObject.AddComponent<KiraExpression>();
        }
    }

    // 气泡放 mama 下，避免被 KiraIdle 的 0.75 缩放一起压小
    private void BuildSpeechBubble()
    {
        Transform kiraRoot = normalKiraVisual != null ? normalKiraVisual.transform.parent : null;
        Transform parent = kiraRoot != null ? kiraRoot.parent : transform;
        if (parent == null) return;

        bubbleRoot = UiKit.CreateRect("KiraSpeechBubble", parent);
        bubbleRoot.anchorMin = bubbleRoot.anchorMax = Vector2.zero;
        bubbleRoot.pivot = Vector2.zero;
        // Kira 常态右边缘约 369（0.56 缩放）；气泡从 390 起，不再压住立绘
        bubbleRoot.anchoredPosition = new Vector2(390f, 560f);
        bubbleRoot.sizeDelta = SpeechBubbleSize;
        UiKit.AddImage(bubbleRoot, UiKit.PanelSprite, UiKit.Cream);
        if (kiraRoot != null) bubbleRoot.SetSiblingIndex(kiraRoot.GetSiblingIndex() + 1);

        var tail = UiKit.CreateRect("KiraSpeechTail", bubbleRoot);
        tail.anchorMin = tail.anchorMax = Vector2.zero;
        tail.sizeDelta = new Vector2(26f, 26f);
        tail.anchoredPosition = new Vector2(14f, 30f);
        tail.localEulerAngles = new Vector3(0f, 0f, 45f);
        UiKit.AddImage(tail, UiKit.PanelSprite, UiKit.Cream);

        bubbleText = UiKit.CreateText(bubbleRoot, "KiraSpeechText", "", 26f, Vector2.zero,
            SpeechBubbleSize - new Vector2(40f, 26f), UiKit.Ink, TextAlignmentOptions.TopLeft);
        bubbleText.enableWordWrapping = true;
        bubbleRoot.gameObject.SetActive(false);
    }

    // 气泡按文字高度收缩，短句不再留大片空白
    private void FitBubbleHeight(float textWidth)
    {
        float textHeight = Mathf.Clamp(bubbleText.preferredHeight, 24f, SpeechBubbleSize.y - 26f);
        float height = Mathf.Clamp(textHeight + 26f, 96f, SpeechBubbleSize.y);
        bubbleRoot.sizeDelta = new Vector2(SpeechBubbleSize.x, height);
        bubbleText.rectTransform.sizeDelta = new Vector2(textWidth, textHeight);
    }

    // 中文断行平衡：末行孤字时逐步收窄，取末行最满的宽度
    private float BalanceTextWidth()
    {
        float baseWidth = SpeechBubbleSize.x - 40f;
        float best = baseWidth;
        int bestChars = -1;
        for (int i = 0; i <= 10; i++)
        {
            float width = baseWidth - i * 8f;
            bubbleText.rectTransform.sizeDelta = new Vector2(width, bubbleText.rectTransform.sizeDelta.y);
            bubbleText.ForceMeshUpdate();
            var info = bubbleText.textInfo;
            if (info.lineCount <= 1) return width;
            int last = info.lineCount - 1;
            int chars = info.lineInfo[last].characterCount;
            if (chars > bestChars) { bestChars = chars; best = width; }
            if (chars >= 4) break;
        }
        bubbleText.rectTransform.sizeDelta = new Vector2(best, bubbleText.rectTransform.sizeDelta.y);
        bubbleText.ForceMeshUpdate();
        return best;
    }

    private void Start()
    {
        if (FreeBuildMode.Active)
        {
            if (normalKiraVisual != null) normalKiraVisual.SetActive(false);
            if (suggestionKiraVisual != null) suggestionKiraVisual.SetActive(false);
            if (bubbleRoot != null) bubbleRoot.gameObject.SetActive(false);
            return;
        }
        // 确保游戏开始时显示的是普通立绘
        if (normalKiraVisual != null) normalKiraVisual.SetActive(true);
        if (suggestionKiraVisual != null) suggestionKiraVisual.SetActive(false);
        generalCheckTimer = generalCheckInterval;
        contextCheckTimer = contextCheckInterval;

        // 表情是静态共享状态，重进场景要复位；有情绪时按三轴优先级显示
        KiraExpression.SetExpression(KiraMood.Expression);

        // 进入场景时 GameManager 可能还没跑完 Start，这里主动补一次，避免第一天是原色、第二天才突然变暗
        GameManager gm = GameManager.Instance;
        if (gm != null) ApplyDayTint(gm.day);

        KiraMouth.Attach(normalKiraImage);
        KiraMouth.Attach(suggestionKiraImage);
    }

    private readonly List<SuggestionData> cooldownKeys = new List<SuggestionData>();

    private void Update()
    {
        if (FreeBuildMode.Active) return;
        // 用缓存键列表更新冷却，避免每帧 ToList() 分配
        for (int i = cooldownKeys.Count - 1; i >= 0; i--)
        {
            SuggestionData suggestion = cooldownKeys[i];
            float remaining = suggestionCooldowns[suggestion] - Time.deltaTime;
            if (remaining <= 0f)
            {
                suggestionCooldowns.Remove(suggestion);
                cooldownKeys.RemoveAt(i);
            }
            else
            {
                suggestionCooldowns[suggestion] = remaining;
            }
        }

        // 建造状态会打开右侧菜单，气泡先让位
        GameManager gm = GameManager.Instance;
        if (gm != null && gm.CurrentState == GameState.Building
            && bubbleRoot != null && bubbleRoot.gameObject.activeSelf)
        {
            bubbleRoot.gameObject.SetActive(false);
        }

        // 空格跳过当前气泡：结束打字并停语音
        if (bubbleRoot != null && bubbleRoot.gameObject.activeSelf && Input.GetKeyDown(KeyCode.Space))
        {
            skipBubble = true;
        }

        // 如果正在显示建议或游戏不处于Normal状态，则不进行新的建议检查
        if (gm == null || isShowingSuggestion || gm.CurrentState != GameState.Normal
            || PrologueBridge.TutorialActive || PrologueBridge.SessionActive)
        {
            return;
        }

        // 情境建议优先：真的缺货、缺钱、缺某类建筑时才说对应的话
        contextCheckTimer -= Time.deltaTime;
        if (contextCheckTimer <= 0f)
        {
            contextCheckTimer = contextCheckInterval;
            TryShowContextualSuggestion();
        }

        // 通用建议兜底，保证琪拉一直在旁边说话
        generalCheckTimer -= Time.deltaTime;
        if (generalCheckTimer <= 0f)
        {
            generalCheckTimer = generalCheckInterval;
            TryShowSuggestion(SuggestionTrigger.General);
        }
    }

    private void TryShowContextualSuggestion()
    {
        foreach (SuggestionTrigger trigger in ContextualTriggers)
        {
            if (TryShowSuggestion(trigger)) return;
        }
    }

    /// 尝试用指定触发器弹一条建议。返回是否真的弹了（调用方靠它决定还要不要试下一个触发器）。
    public bool TryShowSuggestion(SuggestionTrigger triggerType)
    {
        if (PrologueBridge.TutorialActive) return false;
        if (MobileUIR5.R5MobileUI.Instance != null) return false;
        if (!CanShowSuggestion) return false;
        if (suggestionDatabase == null) return false;

        GameManager gm = GameManager.Instance;
        if (gm == null) return false;
        // 第一天先让目标卡和问候说话；玩家建下第一栋建筑后再插话
        if (gm.day == 1 && gm.totalBuildingsPlaced == 0) return false;

        int currentDay = gm.day;
        float misleadingChance = Mathf.Clamp01((float)(currentDay - 1) / 8.0f);

        // 建筑数量按需统计一次，避免每条候选建议都扫一遍网格
        int farmlandCount = -1;
        int commercialCount = -1;

        bool MatchesContext(SuggestionData s)
        {
            switch (s.trigger)
            {
                case SuggestionTrigger.LowMoney:
                {
                    float threshold = s.triggerValue > 0f ? s.triggerValue : defaultLowMoneyThreshold;
                    return gm.money < threshold;
                }
                case SuggestionTrigger.LowGoods:
                {
                    float threshold = s.triggerValue > 0f ? s.triggerValue : defaultLowGoodsThreshold;
                    return gm.goods < threshold;
                }
                case SuggestionTrigger.NoFarmland:
                    if (farmlandCount < 0) farmlandCount = CountBuildings(BuildingType.Farmland);
                    return farmlandCount == 0;
                case SuggestionTrigger.NoCommercial:
                    if (commercialCount < 0) commercialCount = CountBuildings(BuildingType.Commercial);
                    return commercialCount == 0;
                case SuggestionTrigger.NoResidential:
                    // 人口由场上的住宅推导，人口为 0 就等价于没有住宅
                    return gm.population <= 0;
                default:
                    return true;
            }
        }

        List<SuggestionData> eligibleSuggestions = suggestionDatabase.allSuggestions
            .Where(s => s != null)
            .Where(s => s.trigger == triggerType)
            .Where(s => currentDay >= s.minDayToShow)
            .Where(MatchesContext)
            .Where(s => !suggestionCooldowns.ContainsKey(s) || suggestionCooldowns[s] <= 0)
            .ToList();

        if (eligibleSuggestions.Count == 0) return false;

        bool showMisleading = Random.value < misleadingChance;
        List<SuggestionData> finalCandidates = eligibleSuggestions.Where(s => s.isMisleading == showMisleading).ToList();

        if (finalCandidates.Count == 0)
        {
            finalCandidates = eligibleSuggestions.Where(s => s.isMisleading != showMisleading).ToList();
        }

        if (finalCandidates.Count == 0) return false;

        SuggestionData selectedSuggestion = finalCandidates[Random.Range(0, finalCandidates.Count)];
        StartCoroutine(ShowSuggestionCoroutine(selectedSuggestion));
        return true;
    }

    private int CountBuildings(BuildingType type)
    {
        BuildManager buildManager = BuildManager.Instance;
        if (buildManager == null) return 0;

        GridSystem grid = buildManager.GetGrid();
        if (grid == null) return 0;

        int count = 0;
        foreach (PlacedObject placedObject in grid.GetAllPlacedObjects())
        {
            BuildingData data = placedObject != null ? placedObject.GetBuildingData() : null;
            if (data != null && data.buildingType == type) count++;
        }
        return count;
    }

    private string pendingComment;

    /// <summary>不记账的随口台词（每日问候、放置建筑时的点评），走奶油气泡和 Kira_01。</summary>
    public void ShowComment(string text, float duration = 4f)
    {
        if (FreeBuildMode.Active || PrologueBridge.TutorialActive || string.IsNullOrEmpty(text)) return;
        if (isShowingSuggestion)
        {
            // 正在说话时先排队，尤其是真建筑那句“这是什么？”不能丢
            pendingComment = text;
            return;
        }
        StartCoroutine(ShowBubbleCoroutine(text, duration));
    }

    /// <summary>行为/关键节拍台词；同一事件的一次性台词只播一次。</summary>
    public bool ShowLine(KiraLineEvent evt)
    {
        if (FreeBuildMode.Active) return false;
        int day = GameManager.Instance != null ? GameManager.Instance.day : 1;
        KiraLine line = KiraLineBank.Pick(evt, day, playedLines);
        if (line == null) return false;

        if (isShowingSuggestion)
        {
            // 一次性关键句不能被随口点评顶掉
            if (pendingLine == null || !pendingLine.Once) pendingLine = line;
            return true;
        }
        PlayLine(line);
        return true;
    }

    private void PlayLine(KiraLine line)
    {
        if (PrologueBridge.TutorialActive) return;
        if (line == null) return;
        if (line.Once) playedLines.Add(line.Evt);
        LastLineEvent = line.Evt;
        LastLineText = line.Text;
        KiraExpression.SetExpression(line.Expression);
        StartCoroutine(ShowBubbleCoroutine(line.Text, line.Hold));
    }

    private void FlushPending()
    {
        if (pendingLine != null)
        {
            KiraLine line = pendingLine;
            pendingLine = null;
            PlayLine(line);
            return;
        }
        if (string.IsNullOrEmpty(pendingComment)) return;
        string next = pendingComment;
        pendingComment = null;
        StartCoroutine(ShowBubbleCoroutine(next, 3.4f));
    }

    private IEnumerator ShowBubbleCoroutine(string text, float hold)
    {
        isShowingSuggestion = true;
        skipBubble = false;
        KiraVoice.PlayFor(text);
        if (suggestionKiraVisual != null) suggestionKiraVisual.SetActive(false);
        if (normalKiraVisual != null) normalKiraVisual.SetActive(true);

        if (bubbleRoot != null && bubbleText != null)
        {
            bubbleRoot.gameObject.SetActive(true);
            bubbleText.text = text;
            bubbleText.ForceMeshUpdate();
            FitBubbleHeight(BalanceTextWidth());
            bubbleText.maxVisibleCharacters = 0;
            bubbleText.ForceMeshUpdate();
            int total = bubbleText.textInfo.characterCount;
            AudioClip voiceClip = KiraVoice.GetClip(text);
            float speechSeconds = voiceClip != null && total > 0
                ? voiceClip.length
                : total / SpeechCharsPerSecond;
            float perChar = total > 0 ? speechSeconds / total : 0f;
            float elapsed = 0f;
            int visible = 0;
            while (visible < total)
            {
                if (skipBubble)
                {
                    bubbleText.maxVisibleCharacters = total;
                    break;
                }
                elapsed += Time.unscaledDeltaTime;
                int target = Mathf.Min(total, Mathf.FloorToInt(elapsed / perChar));
                if (target != visible)
                {
                    visible = target;
                    bubbleText.maxVisibleCharacters = visible;
                }
                yield return null;
            }
            bubbleText.maxVisibleCharacters = total;
            AudioManager.PlaySfx("kira", voiceClip != null ? 0.25f : 0.55f);
            float linger = voiceClip != null ? Mathf.Max(hold, voiceClip.length + 0.3f) : hold;
            float wait = Mathf.Max(1.2f, linger);
            float t = 0f;
            while (t < wait)
            {
                if (skipBubble)
                {
                    KiraVoice.Stop();
                    break;
                }
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            skipBubble = false;
            bubbleRoot.gameObject.SetActive(false);
        }
        else
        {
            yield return new WaitForSecondsRealtime(Mathf.Max(1.2f, hold));
        }

        isShowingSuggestion = false;
        FlushPending();
    }

    // 显示建议的协程
    private IEnumerator ShowSuggestionCoroutine(SuggestionData suggestion)
    {
        isShowingSuggestion = true;
        nextSuggestionReadyAt = Time.unscaledTime + SuggestionGlobalCooldown;
        if (bubbleRoot != null) bubbleRoot.gameObject.SetActive(false);

        // 1. 设置文本内容
        if (suggestionText != null) suggestionText.text = suggestion.suggestionText;
        KiraVoice.PlayFor(suggestion.suggestionText);

        // 记一笔账，结局要用
        SuggestionTracker.Record(suggestion);

        // 2. 切换立绘（举牌时弹一下，避免整块图生硬出现）
        if (normalKiraVisual != null) normalKiraVisual.SetActive(false);
        if (suggestionKiraVisual != null)
        {
            suggestionKiraVisual.SetActive(true);
            StartCoroutine(PopIn(suggestionKiraVisual.transform));
        }
        AudioManager.PlaySfx("kira", 0.65f);

        // 3. 等待显示时间
        yield return new WaitForSeconds(suggestionDisplayTime);

        // 4. 切换回普通立绘
        if (suggestionKiraVisual != null) suggestionKiraVisual.SetActive(false);
        if (normalKiraVisual != null) normalKiraVisual.SetActive(true);

        // 5. 设置冷却时间并重置状态
        suggestionCooldowns[suggestion] = suggestion.cooldown;
        if (!cooldownKeys.Contains(suggestion)) cooldownKeys.Add(suggestion);
        isShowingSuggestion = false;
        FlushPending();
    }

    private IEnumerator PopIn(Transform target)
    {
        Vector3 baseScale = Vector3.one;
        float t = 0f;
        while (t < 0.3f)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / 0.3f);
            float s = Mathf.LerpUnclamped(0.9f, 1f, k) + Mathf.Sin(k * Mathf.PI) * 0.045f;
            target.localScale = baseScale * s;
            yield return null;
        }
        target.localScale = baseScale;
    }
}
