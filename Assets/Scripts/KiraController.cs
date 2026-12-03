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
    [SerializeField] private float generalCheckInterval = 30f; 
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
    public Sprite SuggestionSprite => suggestionKiraImage != null ? suggestionKiraImage.sprite : null;
    public KiraExpression.State CurrentExpression => KiraExpression.Current;
    public void SetExpression(KiraExpression.State state) => KiraExpression.SetExpression(state);
    public void ForceBlink() => KiraExpression.ForceBlinkAll();

    // 内部状态
    private Dictionary<SuggestionData, float> suggestionCooldowns = new Dictionary<SuggestionData, float>();
    private bool isShowingSuggestion = false;
    private float generalCheckTimer;
    private float contextCheckTimer;
    private Image normalKiraImage;
    private Image suggestionKiraImage;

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
    }

    private void OnEnable()
    {
        GameManager.OnDayStart += HandleDayStart;
    }

    private void OnDisable()
    {
        GameManager.OnDayStart -= HandleDayStart;
    }

    private static readonly string[] MorningLines =
    {
        "", "你醒了。今天，我们从这里开始。", "看，岛已经开始像样了。", "今天开始，租金我替你收。你只管把岛建好。",
        "我昨晚梦见火。大概只是梦吧。", "今天的风，有点奇怪。", "你听见灰烬的声音了吗？没有吗。",
        "别去看那些树。它们只是树。", "如果……我是说如果，你会站在我这边吗？", "明天，岛上会很热闹。相信我。",
    };

    private void HandleDayStart(int newDay)
    {
        ApplyDayTint(newDay);
        StartCoroutine(MorningComment(newDay));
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

    private void Start()
    {
        // 确保游戏开始时显示的是普通立绘
        if (normalKiraVisual != null) normalKiraVisual.SetActive(true);
        if (suggestionKiraVisual != null) suggestionKiraVisual.SetActive(false);
        generalCheckTimer = generalCheckInterval;
        contextCheckTimer = contextCheckInterval;

        // 表情是静态共享状态，重进场景要复位
        KiraExpression.SetExpression(KiraExpression.State.Soft);

        // 进入场景时 GameManager 可能还没跑完 Start，这里主动补一次，避免第一天是原色、第二天才突然变暗
        GameManager gm = GameManager.Instance;
        if (gm != null) ApplyDayTint(gm.day);
    }

    private readonly List<SuggestionData> cooldownKeys = new List<SuggestionData>();

    private void Update()
    {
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

        // 如果正在显示建议或游戏不处于Normal状态，则不进行新的建议检查
        GameManager gm = GameManager.Instance;
        if (gm == null || isShowingSuggestion || gm.CurrentState != GameState.Normal)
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
        if (isShowingSuggestion) return false;
        if (suggestionDatabase == null) return false;

        GameManager gm = GameManager.Instance;
        if (gm == null) return false;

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

    /// <summary>不记账的随口台词（每日问候、放置建筑时的点评）。</summary>
    public void ShowComment(string text, float duration = 4f)
    {
        if (string.IsNullOrEmpty(text)) return;
        if (isShowingSuggestion)
        {
            // 正在举牌时先排队，尤其是真建筑那句“这是什么？”不能丢
            pendingComment = text;
            return;
        }
        StartCoroutine(ShowCommentCoroutine(text, duration));
    }

    private void FlushPendingComment()
    {
        if (string.IsNullOrEmpty(pendingComment)) return;
        string next = pendingComment;
        pendingComment = null;
        StartCoroutine(ShowCommentCoroutine(next, 3.4f));
    }

    private IEnumerator ShowCommentCoroutine(string text, float duration)
    {
        isShowingSuggestion = true;
        if (suggestionText != null) suggestionText.text = text;
        if (normalKiraVisual != null) normalKiraVisual.SetActive(false);
        if (suggestionKiraVisual != null)
        {
            suggestionKiraVisual.SetActive(true);
            StartCoroutine(PopIn(suggestionKiraVisual.transform));
        }
        AudioManager.PlaySfx("kira", 0.55f);
        yield return new WaitForSeconds(duration);
        if (suggestionKiraVisual != null) suggestionKiraVisual.SetActive(false);
        if (normalKiraVisual != null) normalKiraVisual.SetActive(true);
        isShowingSuggestion = false;
        FlushPendingComment();
    }

    // 显示建议的协程
    private IEnumerator ShowSuggestionCoroutine(SuggestionData suggestion)
    {
        isShowingSuggestion = true;

        // 1. 设置文本内容
        if (suggestionText != null) suggestionText.text = suggestion.suggestionText;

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
        FlushPendingComment();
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
