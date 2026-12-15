// UIManager.cs
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections;

public class UIManager : MonoBehaviour
{
    public static UIManager Instance { get; private set; }

    // 【改动】将这些UI元素的直接引用设为私有或移除，因为我们将通过父对象控制它们
    [SerializeField] private TextMeshProUGUI moneyText;
    [SerializeField] private TextMeshProUGUI goodsText;
    [SerializeField] private TextMeshProUGUI dayText;
    [SerializeField] public Image fadeScreen;
    [SerializeField] private GameObject overlayMask;
    [SerializeField] private BuildMenuUI buildMenuUI;

    // 【新增】用于控制所有游戏内UI的父对象
    [Header("UI Parents")]
    [SerializeField] private GameObject inGameUIParent;
    [SerializeField] private GameObject rootCanvasObject; // 保持这个，用于FadeScreen的检查

    [Header("进场淡入")]
    [Tooltip("主菜单淡黑后切场景，这里接着从黑屏淡入，避免黑屏瞬间变全亮的硬切")]
    [SerializeField] private float openingFadeSeconds = 0.8f;

    /// <summary>主 UI 画布。运行时另有闪回/结局画布，不能再用 FindObjectOfType 猜。</summary>
    public Canvas MainCanvas =>
        rootCanvasObject != null ? rootCanvasObject.GetComponent<Canvas>() : GetComponentInParent<Canvas>();

    /// <summary>可随 ShowInGameUI/HideInGameUI 一起显隐的 HUD 父级。</summary>
    public Transform InGameUIParent =>
        inGameUIParent != null ? inGameUIParent.transform
        : MainCanvas != null ? MainCanvas.transform : transform;

    private void Awake()
    {
        if (Instance != null)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        if (rootCanvasObject == null)
        {
            Debug.LogError("致命错误: UIManager上的 'Root Canvas Object' 字段没有被指定！");
        }
        if (inGameUIParent == null)
        {
            Debug.LogError("致命错误: UIManager上的 'In Game UI Parent' 字段没有被指定！请参考文档设置。");
        }
    }

    private void Start()
    {
        if (PrologueBridge.SessionActive)
        {
            // 序章云幕接管淡入，跳过黑屏开场
            if (fadeScreen != null) { fadeScreen.color = new Color(0f, 0f, 0f, 0f); fadeScreen.raycastTarget = false; }
            return;
        }
        // 上一屏（主菜单）退出时已经把画面淡到全黑，这里接住这个黑，再淡入游戏画面
        if (fadeScreen == null) return;
        fadeScreen.color = Color.black;
        fadeScreen.raycastTarget = true;
        StartCoroutine(OpeningFadeIn());
    }

    private IEnumerator OpeningFadeIn()
    {
        // 等一帧，保证游戏画面的第一帧是黑的
        yield return null;
        yield return StartCoroutine(FadeScreen(false, openingFadeSeconds));
    }

    private void OnEnable()
    {
        GameManager.OnDayStart += HandleDayStart;
    }

    private void OnDisable()
    {
        GameManager.OnDayStart -= HandleDayStart;
    }

    private int lastMoney = int.MinValue;
    private int lastGoods = int.MinValue;
    private Coroutine moneyPunch;
    private Coroutine goodsPunch;
    private Coroutine dayPunch;
    private bool baseColorsCaptured;
    private Color moneyBaseColor;
    private Color goodsBaseColor;

    private static readonly string[] DayTitles =
    {
        "", "海风，与陌生的她", "第一笔租金", "岛的另一面", "荡秋千的人",
        "越来越热闹", "灰色的雾", "火光", "第十天会来吗", "她不再看你的眼睛",
    };

    private void HandleDayStart(int newDay)
    {
        dayText.text = newDay.ToString();
        if (PrologueBridge.SessionActive) return;
        if (dayPunch != null) StopCoroutine(dayPunch);
        dayPunch = StartCoroutine(ScalePulse(dayText.rectTransform, 1.18f, 0.35f));
        StartCoroutine(ShowDayBanner(newDay));
    }

    private IEnumerator ShowDayBanner(int day)
    {
        Canvas canvas = dayText != null ? dayText.canvas : FindObjectOfType<Canvas>();
        if (canvas == null) yield break;

        var root = UiKit.CreateRect("DayBanner", canvas.transform);
        root.anchoredPosition = new Vector2(0f, 118f);
        root.sizeDelta = new Vector2(900f, 180f);
        var group = root.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;

        var halo = UiKit.CreateRect("Halo", root);
        halo.sizeDelta = new Vector2(760f, 170f);
        var haloImg = UiKit.AddImage(halo, UiKit.DotSprite, new Color(0.05f, 0.05f, 0.04f, 0.30f));
        haloImg.raycastTarget = false;
        halo.SetAsFirstSibling();

        UiKit.CreateText(root, "Number", $"第 {day} 日", 76f, new Vector2(0f, 34f),
            new Vector2(700f, 90f), new Color(0.99f, 0.96f, 0.88f));
        string subtitle = day >= 0 && day < DayTitles.Length ? DayTitles[day] : "";
        if (!string.IsNullOrEmpty(subtitle))
        {
            UiKit.CreateText(root, "Sub", subtitle, 28f, new Vector2(0f, -34f),
                new Vector2(700f, 40f), new Color(0.98f, 0.93f, 0.82f, 0.85f));
        }
        var line = UiKit.CreateRect("Line", root);
        line.anchoredPosition = new Vector2(0f, 4f);
        line.sizeDelta = new Vector2(280f, 2f);
        UiKit.AddImage(line, null, new Color(0.98f, 0.92f, 0.8f, 0.55f));

        float t = 0f;
        while (t < 0.5f) { t += Time.unscaledDeltaTime; group.alpha = Mathf.Clamp01(t / 0.5f); yield return null; }
        yield return new WaitForSecondsRealtime(1.6f);
        t = 0f;
        while (t < 0.8f) { t += Time.unscaledDeltaTime; group.alpha = 1f - Mathf.Clamp01(t / 0.8f); yield return null; }
        Destroy(root.gameObject);
    }

    // 【新增】显示游戏UI
    public void ShowInGameUI()
    {
        if (inGameUIParent != null) inGameUIParent.SetActive(true);
    }

    // 【新增】隐藏游戏UI
    public void HideInGameUI()
    {
        if (inGameUIParent != null) inGameUIParent.SetActive(false);
    }

    public void ShowOverlay()
    {
        if (overlayMask != null) overlayMask.SetActive(true);
    }
    public void HideOverlay()
    {
        if (overlayMask != null) overlayMask.SetActive(false);
    }

    public void UpdateAllDisplays(int money, int goods)
    {
        if (!baseColorsCaptured && moneyText != null)
        {
            moneyBaseColor = moneyText.color;
            goodsBaseColor = goodsText.color;
            baseColorsCaptured = true;
        }

        bool moneyChanged = lastMoney != int.MinValue && lastMoney != money;
        bool goodsChanged = lastGoods != int.MinValue && lastGoods != goods;

        moneyText.text = $"{money}";
        goodsText.text = $"{goods}";

        if (moneyChanged) Punch(moneyText, money > lastMoney, ref moneyPunch, moneyBaseColor);
        if (goodsChanged) Punch(goodsText, goods > lastGoods, ref goodsPunch, goodsBaseColor);

        lastMoney = money;
        lastGoods = goods;
    }

    private void Punch(TextMeshProUGUI text, bool gain, ref Coroutine routine, Color baseColor)
    {
        if (routine != null) StopCoroutine(routine);
        routine = StartCoroutine(PunchRoutine(text, gain, baseColor));
    }

    private IEnumerator PunchRoutine(TextMeshProUGUI text, bool gain, Color baseColor)
    {
        // 旧脉冲被中断时会停在放大状态；基准固定为 1，避免数字越点越大
        Vector3 baseScale = Vector3.one;
        Color flash = gain ? new Color(0.42f, 0.82f, 0.45f, baseColor.a) : new Color(0.9f, 0.36f, 0.3f, baseColor.a);
        float t = 0f;
        const float duration = 0.32f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / duration);
            text.rectTransform.localScale = baseScale * (1f + 0.16f * Mathf.Sin(k * Mathf.PI));
            text.color = Color.Lerp(flash, baseColor, k);
            yield return null;
        }
        text.rectTransform.localScale = baseScale;
        text.color = baseColor;
    }

    private IEnumerator ScalePulse(RectTransform target, float strength, float duration)
    {
        Vector3 baseScale = Vector3.one;
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / duration);
            target.localScale = baseScale * (1f + (strength - 1f) * Mathf.Sin(k * Mathf.PI));
            yield return null;
        }
        target.localScale = baseScale;
    }

    public IEnumerator FadeScreen(bool toBlack, float duration)
    {
        yield return FadeScreenTo(toBlack ? Color.black : Color.clear, duration);
    }

    /// <summary>淡到任意颜色；透明度归零时自动放开点击。</summary>
    public IEnumerator FadeScreenTo(Color endColor, float duration)
    {
        if (fadeScreen == null) yield break;
        if (rootCanvasObject != null && !rootCanvasObject.activeInHierarchy)
        {
            rootCanvasObject.SetActive(true);
        }

        float timer = 0f;
        Color startColor = fadeScreen.color;
        fadeScreen.raycastTarget = true;

        while (timer < duration)
        {
            // 切场景后的头几帧 unscaledDeltaTime 会异常大（加载耗时算进了 delta），
            // 直接把整段淡入在一帧里吃完，所以单帧步进要夹一下。
            timer += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            fadeScreen.color = Color.Lerp(startColor, endColor, Mathf.Clamp01(timer / duration));
            yield return null;
        }

        fadeScreen.color = endColor;
        if (endColor.a < 0.01f)
        {
            fadeScreen.raycastTarget = false;
        }
    }

    public void onBuildButtonClicked()
    {
        // 建造模式里再点“建造”= 取消，而不是叠开一个菜单
        if (GameManager.Instance != null && GameManager.Instance.CurrentState == GameState.Building)
        {
            GameManager.Instance.RequestEnterNormalMode();
            return;
        }
        if (buildMenuUI != null) buildMenuUI.ToggleMenu();
    }

    public void HideGameUIForFinale()
    {
        // 【改动】现在这个方法只调用通用的隐藏方法
        HideInGameUI();
    }
}
