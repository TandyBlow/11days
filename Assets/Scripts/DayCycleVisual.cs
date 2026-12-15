// DayCycleVisual.cs
using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 一天之内的时间表现：
///   1. 世界层盖一张全屏色温图（在 UI 下面，所以字和按钮永远清晰），随当天进度从正午走到夜里；
///   2. 日卡右侧那根青色条当倒计时，越少越短、越少越红。
/// 数据全部来自 GameManager.OnTimeUpdated，本脚本不自己计时。
/// </summary>
public class DayCycleVisual : MonoBehaviour
{
    [Serializable]
    public struct GradeKey
    {
        [Tooltip("当天进度：0 = 刚开工，1 = 这一天结束")]
        public float at;
        public Color color;
    }

    [Header("引用")]
    [SerializeField] private Image gradeOverlay;
    [SerializeField] private Image dayBar;

    [Header("天色关键帧")]
    [SerializeField] private GradeKey[] gradeKeys = new GradeKey[0];

    [Header("倒计时条")]
    [SerializeField] private Color barNormal = new Color(0.184f, 0.706f, 0.659f, 1f);
    [SerializeField] private Color barWarning = new Color(0.941f, 0.639f, 0.235f, 1f);
    [SerializeField] private Color barDanger = new Color(0.910f, 0.329f, 0.290f, 1f);
    [Tooltip("剩余比例低于这个值，条开始变琥珀")]
    [SerializeField] private float warningRatio = 0.25f;
    [Tooltip("剩余秒数低于这个值，条变红")]
    [SerializeField] private float dangerSeconds = 10f;

    [Header("收尾脉动")]
    [SerializeField] private float pulseSpeed = 2.6f;
    [SerializeField] private float pulseAlpha = 0.10f;
    [SerializeField] private Color pulseColor = new Color(0.85f, 0.18f, 0.12f, 1f);

    [Header("随天数变化的环境色")]
    [SerializeField] private Color dayTintEarly = new Color(0f, 0f, 0f, 0f);
    [SerializeField] private Color dayTintMid = new Color(0.55f, 0.6f, 0.52f, 0.08f);
    [SerializeField] private Color dayTintLate = new Color(0.9f, 0.32f, 0.24f, 0.16f);

    /// <summary>测试/录像用：强制时段进度 0–1；负值表示按真实时间。</summary>
    public static float ProgressOverride = -1f;

    private float remaining = 1f;
    private float total = 1f;
    private bool hasTime;
    private int currentDay = 1;
    private float lastVisualUpdate;
    private Material gradeMultiply;

    // 乘法色罩：key 的 rgb × alpha 权重 = 压暗系数；午后压暖、夜里压深蓝
    private static readonly GradeKey[] DefaultKeys =
    {
        new GradeKey { at = 0f,    color = new Color(1f,    1f,    1f,    0f)    },
        new GradeKey { at = 0.50f, color = new Color(0.86f, 0.74f, 0.54f, 0.28f) },
        new GradeKey { at = 0.70f, color = new Color(0.80f, 0.60f, 0.40f, 0.50f) },
        new GradeKey { at = 0.85f, color = new Color(0.22f, 0.30f, 0.52f, 0.52f) },
        new GradeKey { at = 1f,    color = new Color(0.14f, 0.19f, 0.42f, 0.76f) },
    };

    private void OnEnable()
    {
        EnsureGradeMaterial();
        GameManager.OnTimeUpdated += HandleTimeUpdated;
        GameManager.OnDayStart += HandleDayStart;
    }

    private void OnDisable()
    {
        GameManager.OnTimeUpdated -= HandleTimeUpdated;
        GameManager.OnDayStart -= HandleDayStart;
    }

    private void OnDestroy()
    {
        if (gradeMultiply != null) Destroy(gradeMultiply);
    }

    // 普通 UI 色罩只是蒙灰；乘法压暗才让夜色真正变暗、窗光才有对比
    private void EnsureGradeMaterial()
    {
        if (gradeOverlay == null || gradeMultiply != null) return;
        Shader shader = Shader.Find("UI/DayGradeMultiply");
        if (shader == null)
        {
            Debug.LogWarning("[DayCycleVisual] 找不到乘法色罩 shader，退回普通叠色。");
            return;
        }
        gradeMultiply = new Material(shader) { hideFlags = HideFlags.DontSave };
        gradeOverlay.material = gradeMultiply;
    }

    private void HandleDayStart(int day)
    {
        currentDay = day;
        Apply(hasTime ? 1f - Mathf.Clamp01(remaining / total) : 0f);
    }

    private void Start()
    {
        // 场景刚起来时事件可能还没发过，先按“满进度”画一次，避免条是空的
        Apply(ProgressOverride >= 0f ? Mathf.Clamp01(ProgressOverride) : (hasTime ? 1f - Mathf.Clamp01(remaining / total) : 0f));
    }

    private void Update()
    {
        if (ProgressOverride >= 0f) Apply(Mathf.Clamp01(ProgressOverride));
    }

    public Color GradeColor => gradeOverlay != null ? gradeOverlay.color : new Color(1f, 1f, 1f, 0f);

    private void HandleTimeUpdated(float dayTimer, float dayDuration)
    {
        hasTime = true;
        remaining = Mathf.Max(0f, dayTimer);
        total = Mathf.Max(0.0001f, dayDuration);

        // 事件每帧都发；10Hz（最后 10 秒 30Hz）足够，避免每帧重画整个 HUD 画布
        float now = Time.unscaledTime;
        float interval = remaining <= dangerSeconds ? 0.033f : 0.1f;
        if (now - lastVisualUpdate < interval) return;
        lastVisualUpdate = now;
        Apply(1f - Mathf.Clamp01(remaining / total));
    }

    private void Apply(float dayProgress)
    {
        ApplyGrade(dayProgress);
        ApplyBar();
    }

    private void ApplyGrade(float dayProgress)
    {
        if (gradeOverlay == null) return;

        GradeKey[] keys = gradeKeys != null && gradeKeys.Length > 0 ? gradeKeys : DefaultKeys;
        Color color = keys[keys.Length - 1].color;
        if (dayProgress <= keys[0].at)
        {
            color = keys[0].color;
        }
        else
        {
            for (int i = 1; i < keys.Length; i++)
            {
                if (dayProgress > keys[i].at) continue;
                float span = Mathf.Max(0.0001f, keys[i].at - keys[i - 1].at);
                color = Color.Lerp(keys[i - 1].color, keys[i].color, (dayProgress - keys[i - 1].at) / span);
                break;
            }
        }

        // 天数越靠后，整座岛越褪色、越偏红；与琪拉立绘的染色同步叙事。
        // 暮色后收掉这层红，避免把蓝灰夜色染成紫褐
        Color dayTint = DayTint(GameManager.Instance != null ? GameManager.Instance.day : currentDay);
        dayTint.a *= Mathf.Clamp01((0.75f - dayProgress) / 0.20f);
        color = Blend(color, dayTint);

        // 最后 dangerSeconds 秒叠一层暗红呼吸：不看 UI 也知道今天要收了
        if (remaining <= dangerSeconds && remaining > 0f)
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * pulseSpeed * Mathf.PI * 2f);
            color = Blend(color, new Color(pulseColor.r, pulseColor.g, pulseColor.b, pulseAlpha * pulse));
        }

        gradeOverlay.color = color;
    }

    private void ApplyBar()
    {
        if (dayBar == null) return;

        float ratio = Mathf.Clamp01(remaining / total);
        dayBar.fillAmount = ratio;

        Color color = barNormal;
        if (ratio < warningRatio)
        {
            float k = 1f - Mathf.Clamp01(ratio / Mathf.Max(0.0001f, warningRatio));
            color = Color.Lerp(barNormal, barWarning, k);
        }
        if (remaining <= dangerSeconds)
        {
            float k = 1f - Mathf.Clamp01(remaining / Mathf.Max(0.0001f, dangerSeconds));
            color = Color.Lerp(barWarning, barDanger, k);
        }
        dayBar.color = color;
    }

    private Color DayTint(int day)
    {
        if (day <= 3) return dayTintEarly;
        if (day <= 5) return Color.Lerp(dayTintEarly, dayTintMid, (day - 3) / 2f);
        if (day <= 7) return dayTintMid;
        return Color.Lerp(dayTintMid, dayTintLate, Mathf.Clamp01((day - 7) / 2f));
    }

    /// 普通 alpha 混合：src 盖在 dst 上面
    private static Color Blend(Color dst, Color src)
    {
        float a = src.a + dst.a * (1f - src.a);
        if (a <= 0.0001f) return new Color(0f, 0f, 0f, 0f);
        return new Color(
            (src.r * src.a + dst.r * dst.a * (1f - src.a)) / a,
            (src.g * src.a + dst.g * dst.a * (1f - src.a)) / a,
            (src.b * src.a + dst.b * dst.a * (1f - src.a)) / a,
            a);
    }
}
