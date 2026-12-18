// DayLighting.cs
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>一天内的环境光：建筑 cel 着色、轮廓光方向与窗光随当天进度推进。</summary>
public class DayLighting : MonoBehaviour
{
    /// <summary>测试/截图用：强制时段进度 0–1；负值表示按真实时间。</summary>
    public static float ProgressOverride = -1f;
    public static float Progress { get; private set; }
    /// <summary>屏幕坐标系里指向太阳的方向（R41 用）。</summary>
    public static Vector2 LightDir { get; private set; } = new Vector2(-0.15f, 0.99f);
    /// <summary>太阳高度 0–1（R41 动态阴影长度用）。</summary>
    public static float SunElevation { get; private set; } = 1f;
    /// <summary>白昼强度 0–1；日落后退场（R41）。</summary>
    public static float SunStrength { get; private set; } = 1f;
    /// <summary>连续太阳色（R41）。</summary>
    public static Color SunColor { get; private set; } = Color.white;

    private struct Key
    {
        public float at;
        public Color tint;
        public Color rim;
        public float rimStrength;
        public Vector2 lightDir;
        public float windows;
    }

    // 亮度和色相都做轻一点：屏幕调色（DayCycleVisual）负责整体明暗，这里负责受光方向与窗光
    private static readonly Key[] Keys =
    {
        new Key { at = 0.00f, tint = new Color(1.04f, 1.01f, 0.95f), rim = new Color(1.00f, 0.90f, 0.72f), rimStrength = 0.26f, lightDir = new Vector2(-0.60f, 0.80f), windows = 0.12f },
        new Key { at = 0.35f, tint = Color.white,                         rim = new Color(1.00f, 0.95f, 0.85f), rimStrength = 0.16f, lightDir = new Vector2(-0.15f, 0.99f), windows = 0.05f },
        new Key { at = 0.65f, tint = new Color(1.04f, 0.98f, 0.92f), rim = new Color(1.00f, 0.72f, 0.45f), rimStrength = 0.42f, lightDir = new Vector2(0.65f, 0.60f),  windows = 0.55f },
        new Key { at = 0.85f, tint = new Color(0.90f, 0.94f, 1.08f), rim = new Color(0.74f, 0.82f, 1.00f), rimStrength = 0.20f, lightDir = new Vector2(0.85f, 0.25f),  windows = 1.00f },
        new Key { at = 1.00f, tint = new Color(0.88f, 0.92f, 1.06f), rim = new Color(0.60f, 0.70f, 0.98f), rimStrength = 0.10f, lightDir = new Vector2(0.90f, 0.10f),  windows = 1.00f },
    };

    private float remaining = 1f;
    private float total = 1f;
    private bool hasTime;
    private float lastApply;
    private SpriteRenderer island;
    private SpriteRenderer ocean;
    private Color islandBase = Color.white;
    private Color oceanBase = Color.white;
    private bool groundFound;
    // R7.1 开场冷色过渡读取原始底色
    public static Color IslandBaseColor = Color.white;
    public static Color OceanBaseColor = Color.white;
    public static SpriteRenderer IslandSr { get; private set; }
    public static SpriteRenderer OceanSr { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        SceneManager.sceneLoaded += (scene, mode) =>
        {
            if (scene.name != "SampleScene") return;
            var go = new GameObject("[DayLighting]");
            go.AddComponent<DayLighting>();
        };
        if (SceneManager.GetActiveScene().name == "SampleScene")
        {
            var go = new GameObject("[DayLighting]");
            go.AddComponent<DayLighting>();
        }
    }

    private void OnEnable() { GameManager.OnTimeUpdated += HandleTime; }
    private void OnDisable() { GameManager.OnTimeUpdated -= HandleTime; }

    private void Start()
    {
        Apply(ProgressOverride >= 0f ? Mathf.Clamp01(ProgressOverride) : 0f);
    }

    private void HandleTime(float dayTimer, float dayDuration)
    {
        hasTime = true;
        remaining = Mathf.Max(0f, dayTimer);
        total = Mathf.Max(0.0001f, dayDuration);
    }

    private void Update()
    {
        float t = ProgressOverride >= 0f
            ? Mathf.Clamp01(ProgressOverride)
            : (hasTime ? 1f - Mathf.Clamp01(remaining / total) : 0f);
        Progress = t;

        // 10Hz 足够；强制进度时立即生效，方便测试与截图
        if (ProgressOverride < 0f && Time.unscaledTime - lastApply < 0.1f) return;
        lastApply = Time.unscaledTime;

        // 终局有独立焦土调色，时段光不再抢
        GameManager gm = GameManager.Instance;
        if (gm != null && gm.CurrentState == GameState.Finale) return;
        Apply(t);
    }

    private void Apply(float t)
    {
        Key k = Sample(t);
        Shader.SetGlobalFloat("_DayLightingOn", 1f);
        Shader.SetGlobalColor("_DayLightTint", k.tint);
        Shader.SetGlobalColor("_DayRimColor", k.rim);
        Shader.SetGlobalFloat("_DayRimStrength", k.rimStrength);
        Shader.SetGlobalVector("_DayLightDir", new Vector4(k.lightDir.x, k.lightDir.y, 0f, 0f));
        WindowGlow.GlobalStrength = k.windows;
        ApplyGround(t);

        // R41: continuous sun for dynamic shadows, window pools and NPR lighting
        LightDir = k.lightDir;
        SunElevation = Mathf.Clamp01(k.lightDir.y);
        SunStrength = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.66f, 0.84f, t));
        Shader.SetGlobalVector("_R41SunDir", new Vector4(k.lightDir.x, k.lightDir.y, 0f, 0f));
        Shader.SetGlobalFloat("_R41SunElev", SunElevation);
        Shader.SetGlobalFloat("_R41SunStrength", SunStrength);
        SunColor = Color.Lerp(Color.white, k.rim, 0.85f);
        Shader.SetGlobalColor("_R41SunColor", SunColor);
        Shader.SetGlobalFloat("_R41Night", Mathf.Clamp01((t - 0.70f) / 0.30f));
    }

    // 只给岛面/海面加冷色：夜里草地不再亮黄绿，建筑与 UI 不受影响
    private void ApplyGround(float t)
    {
        if (!groundFound)
        {
            GameObject islandGo = GameObject.Find("island_draw_1");
            GameObject oceanGo = GameObject.Find("OceanBackdrop");
            if (islandGo != null)
            {
                island = islandGo.GetComponent<SpriteRenderer>();
                if (island != null) { islandBase = island.color; IslandBaseColor = islandBase; IslandSr = island; }
            }
            if (oceanGo != null)
            {
                ocean = oceanGo.GetComponent<SpriteRenderer>();
                if (ocean != null) { oceanBase = ocean.color; OceanBaseColor = oceanBase; OceanSr = ocean; }
            }
            groundFound = island != null && ocean != null;
            if (!groundFound) return;
        }
        float night = Mathf.Clamp01((t - 0.70f) / 0.30f);
        Color islandTint = Color.Lerp(Color.white, new Color(0.80f, 0.87f, 1.05f), night);
        Color oceanTint = Color.Lerp(Color.white, new Color(0.74f, 0.84f, 1.06f), night);
        if (island != null)
            island.color = new Color(islandBase.r * islandTint.r, islandBase.g * islandTint.g,
                islandBase.b * islandTint.b, islandBase.a);
        if (ocean != null)
            ocean.color = new Color(oceanBase.r * oceanTint.r, oceanBase.g * oceanTint.g,
                oceanBase.b * oceanTint.b, oceanBase.a);
    }

    private static Key Sample(float t)
    {
        if (t <= Keys[0].at) return Keys[0];
        for (int i = 1; i < Keys.Length; i++)
        {
            if (t > Keys[i].at) continue;
            float f = Mathf.InverseLerp(Keys[i - 1].at, Keys[i].at, t);
            Key a = Keys[i - 1];
            Key b = Keys[i];
            return new Key
            {
                at = t,
                tint = Color.Lerp(a.tint, b.tint, f),
                rim = Color.Lerp(a.rim, b.rim, f),
                rimStrength = Mathf.Lerp(a.rimStrength, b.rimStrength, f),
                lightDir = Vector2.Lerp(a.lightDir, b.lightDir, f).normalized,
                windows = Mathf.Lerp(a.windows, b.windows, f),
            };
        }
        return Keys[Keys.Length - 1];
    }
}
