// BuildingBurnFlicker.cs
using UnityEngine;

/// <summary>
/// 第 6 天起，建筑会以随天数上升的概率短暂“烧一下”。
/// 这是设计文档里对主题的回应之一：玩家开始怀疑自己看到的是不是 bug。
/// 项目没有火焰帧动画，所以这里用 SpriteRenderer.color 做呼吸式泛红，不依赖新美术。
/// </summary>
public class BuildingBurnFlicker : MonoBehaviour
{
    [Header("外观")]
    [Tooltip("燃烧时泛到的颜色")]
    [SerializeField] private Color burnTint = new Color(1f, 0.42f, 0.18f, 1f);
    [Tooltip("泛红闪烁频率（每秒次数）")]
    [SerializeField] private float flickerSpeed = 9f;
    [Tooltip("泛红最弱时保留的比例")]
    [SerializeField, Range(0f, 1f)] private float minBlend = 0.25f;
    [Tooltip("泛红最强时的比例")]
    [SerializeField, Range(0f, 1f)] private float maxBlend = 0.8f;

    [Header("概率（随天数上升）")]
    [Tooltip("从第几天开始出现燃烧征兆")]
    [SerializeField] private int firstBurnDay = 6;
    [Tooltip("到第几天达到最高概率")]
    [SerializeField] private int lastBurnDay = 9;
    [Tooltip("每次判定触发燃烧的最高概率")]
    [SerializeField, Range(0f, 1f)] private float maxChancePerRoll = 0.35f;
    [Tooltip("多久判定一次（秒）")]
    [SerializeField] private float rollInterval = 6f;
    [Tooltip("单次燃烧持续时长（秒）")]
    [SerializeField] private float flickerDuration = 0.7f;

    private SpriteRenderer targetRenderer;
    private Color baseColor = Color.white;
    private float rollTimer;
    private float flickerTimer;
    private bool persistentBurn;
    private SpriteRenderer glow;
    private float glowScale = 1f;
    private float smokeTimer;

    public bool IsBurning => persistentBurn || flickerTimer > 0f;

    /// <summary>终局受损建筑持续燃烧。</summary>
    public void SetBurning(bool burning)
    {
        persistentBurn = burning;
        if (burning)
        {
            flickerTimer = 0f;
            EnsureGlow();
        }
        else
        {
            RestoreColor();
            if (glow != null) glow.enabled = false;
        }
    }

    // 世界空间火光：局部暖光比全屏红罩更接近真实燃烧
    private void EnsureGlow()
    {
        if (glow != null || targetRenderer == null)
        {
            if (glow != null) glow.enabled = true;
            return;
        }
        var go = new GameObject("BurnGlow");
        go.transform.SetParent(transform, false);
        Vector3 center = targetRenderer.bounds.center - transform.position;
        go.transform.localPosition = new Vector3(center.x, center.y, 0f);
        glowScale = Mathf.Max(targetRenderer.bounds.size.x, targetRenderer.bounds.size.y) * 1.1f;
        glow = go.AddComponent<SpriteRenderer>();
        glow.sprite = MenuSpriteFactory.CreateSoftDot(64);
        glow.color = new Color(1f, 0.42f, 0.12f, 0.22f);
        glow.sortingLayerID = targetRenderer.sortingLayerID;
        glow.sortingOrder = targetRenderer.sortingOrder - 1;
        glow.transform.localScale = new Vector3(glowScale, glowScale, 1f);
    }

    private void Awake()
    {
        targetRenderer = GetComponent<SpriteRenderer>();
        if (targetRenderer != null) baseColor = targetRenderer.color;
    }

    private void Start()
    {
        // 错开每栋建筑的判定时机，否则整座岛会同时闪
        rollTimer = Random.Range(0f, Mathf.Max(0.01f, rollInterval));
    }

    private void OnDisable()
    {
        RestoreColor();
    }

    private void Update()
    {
        if (targetRenderer == null) return;

        GameManager gm = GameManager.Instance;
        bool finale = gm != null && gm.CurrentState == GameState.Finale;
        if (!persistentBurn && (gm == null || (gm.CurrentState != GameState.Normal && !finale)))
        {
            // 换日、建造期间不该继续闪；第十日允许燃烧
            RestoreColor();
            flickerTimer = 0f;
            rollTimer = Random.Range(0f, Mathf.Max(0.01f, rollInterval));
            return;
        }

        if (persistentBurn || flickerTimer > 0f)
        {
            if (!persistentBurn) flickerTimer -= Time.deltaTime;
            float wave = (Mathf.Sin(Time.time * flickerSpeed) + 1f) * 0.5f;
            targetRenderer.color = Color.Lerp(baseColor, burnTint, Mathf.Lerp(minBlend, maxBlend, wave));

            if (persistentBurn && glow != null)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 3.1f + GetInstanceID() * 0.001f);
                glow.color = new Color(1f, 0.42f, 0.12f, 0.14f + 0.14f * pulse);
                glow.sortingOrder = targetRenderer.sortingOrder - 1;
                float s = glowScale * (0.94f + 0.10f * pulse);
                glow.transform.localScale = new Vector3(s, s, 1f);
                smokeTimer -= Time.deltaTime;
                if (smokeTimer <= 0f)
                {
                    smokeTimer = Random.Range(1.8f, 3.2f);
                    FeedbackFx.Dust(transform.position + Vector3.up * 0.45f, 0.35f);
                }
            }

            if (!persistentBurn && flickerTimer <= 0f) RestoreColor();
            return;
        }

        rollTimer -= Time.deltaTime;
        if (rollTimer > 0f) return;

        rollTimer = rollInterval * Random.Range(0.7f, 1.3f);
        float chance = finale ? 0.5f : ChanceForDay(gm.day);
        if (Random.value < chance)
        {
            flickerTimer = flickerDuration;
        }
    }

    private float ChanceForDay(int day)
    {
        if (day < firstBurnDay) return 0f;

        int span = Mathf.Max(1, lastBurnDay - firstBurnDay + 1);
        float progress = Mathf.Clamp01((day - firstBurnDay + 1f) / span);
        return maxChancePerRoll * progress;
    }

    private void RestoreColor()
    {
        if (targetRenderer != null) targetRenderer.color = baseColor;
    }
}
