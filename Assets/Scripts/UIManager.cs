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

    private void HandleDayStart(int newDay)
    {
        dayText.text = $"第{newDay}日";
        if (dayPunch != null) StopCoroutine(dayPunch);
        dayPunch = StartCoroutine(ScalePulse(dayText.rectTransform, 1.18f, 0.35f));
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
        Vector3 baseScale = text.rectTransform.localScale;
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
        Vector3 baseScale = target.localScale;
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
        if (fadeScreen == null) yield break;
        if (rootCanvasObject != null && !rootCanvasObject.activeInHierarchy)
        {
            rootCanvasObject.SetActive(true);
        }

        float timer = 0f;
        Color startColor = fadeScreen.color;
        Color endColor = toBlack ? Color.black : Color.clear;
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
        if (!toBlack)
        {
            fadeScreen.raycastTarget = false;
        }
    }

    public void onBuildButtonClicked()
    {
        if (buildMenuUI != null) buildMenuUI.ToggleMenu();
    }

    public void HideGameUIForFinale()
    {
        // 【改动】现在这个方法只调用通用的隐藏方法
        HideInGameUI();
    }
}
