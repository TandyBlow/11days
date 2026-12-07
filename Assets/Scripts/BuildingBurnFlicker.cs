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
    private SpriteRenderer fireWash;
    private SpriteRenderer groundPool;
    private float groundBaseScale;
    private static Material additiveGlow;
    private SpriteRenderer[] flames;
    private MeshRenderer[] paint3D;
    private MaterialPropertyBlock paintBlock;
    private float[] flameBaseAlpha;
    private float[] flameBaseScale;
    private float glowScale = 1f;
    private static Sprite flameSprite;
    private float smokeTimer;
    private float damageLevel;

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
            ClearThreeDTint();
            if (glow != null) glow.enabled = false;
            if (groundPool != null) groundPool.enabled = false;
            if (fireWash != null) fireWash.enabled = false;
            if (flames != null)
                for (int i = 0; i < flames.Length; i++) if (flames[i] != null) flames[i].enabled = false;
        }
    }

    /// <summary>0=完好，1=即将倒塌；用于三档损伤压暗。</summary>
    public void SetDamage(float normalized)
    {
        damageLevel = Mathf.Clamp01(1f - normalized);
        if (persistentBurn) EnsureGlow();
    }

    // 世界空间火光：局部暖光比全屏红罩更接近真实燃烧
    private void EnsureGlow()
    {
        if (glow != null || targetRenderer == null)
        {
            if (glow != null) glow.enabled = true;
            return;
        }
        if (flameSprite == null) flameSprite = Resources.Load<Sprite>("Town/flame");
        float ps = Mathf.Max(0.001f, transform.lossyScale.x);
        Bounds fx = targetRenderer.bounds;
        var marker = GetComponent<R41ThreeDVisual>();
        if (marker != null)
        {
            Transform vis = transform.Find("R40_" + marker.typeName);
            if (vis != null)
            {
                bool has = false;
                Bounds bb = new Bounds(vis.position, Vector3.zero);
                foreach (Renderer r in vis.GetComponentsInChildren<Renderer>())
                {
                    if (!(r is MeshRenderer)) continue;
                    if (has) bb.Encapsulate(r.bounds); else { bb = r.bounds; has = true; }
                }
                if (has) fx = bb;
                var plist = new System.Collections.Generic.List<MeshRenderer>();
                foreach (MeshRenderer mr in vis.GetComponentsInChildren<MeshRenderer>())
                {
                    if (mr.sharedMaterial != null && mr.sharedMaterial.shader != null &&
                        mr.sharedMaterial.shader.name == "R41/NprBuilding") plist.Add(mr);
                }
                paint3D = plist.ToArray();
                paintBlock = new MaterialPropertyBlock();
            }
        }
        Vector3 center = fx.center - transform.position;
        var go = new GameObject("BurnGlow");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = new Vector3(center.x / ps, center.y / ps, 0f);
        glowScale = Mathf.Max(fx.size.x, fx.size.y) * 1.5f;
        glow = go.AddComponent<SpriteRenderer>();
        glow.sprite = MenuSpriteFactory.CreateSoftDot(64);
        glow.color = new Color(1f, 0.42f, 0.12f, 0.30f);
        glow.sortingLayerID = targetRenderer.sortingLayerID;
        glow.sortingOrder = targetRenderer.sortingOrder - 1;
        glow.transform.localScale = new Vector3(glowScale / ps, glowScale / ps, 1f);

        // R41：火光落到地面上，随火势闪动
        if (additiveGlow == null)
        {
            Shader sh = Resources.Load<Shader>("Shaders/R41AdditiveGlow");
            if (sh != null) additiveGlow = new Material(sh) { name = "R41FireGlow (Runtime)" };
        }
        if (additiveGlow != null)
        {
            var g = new GameObject("BurnGroundPool");
            g.transform.SetParent(transform, false);
            var gsr = g.AddComponent<SpriteRenderer>();
            gsr.sprite = glow.sprite;
            gsr.sharedMaterial = additiveGlow;
            gsr.color = new Color(1f, 0.42f, 0.12f, 0f);
            gsr.sortingLayerID = targetRenderer.sortingLayerID;
            gsr.sortingOrder = targetRenderer.sortingOrder - 1;
            float poolW = Mathf.Max(0.6f, fx.size.x * 1.8f) / ps;
            groundBaseScale = poolW;
            g.transform.localPosition = new Vector3(
                (fx.center.x - transform.position.x) / ps,
                (fx.min.y - transform.position.y + 0.03f) / ps, 0f);
            g.transform.localScale = new Vector3(poolW, poolW * 0.45f, 1f);
            gsr.enabled = false;
            groundPool = gsr;

            // R41：墙面前方的暖光洗，让火真的照亮建筑而不是只在背后发光
            var w = new GameObject("BurnWash");
            w.transform.SetParent(transform, false);
            var wsr = w.AddComponent<SpriteRenderer>();
            wsr.sprite = glow.sprite;
            wsr.sharedMaterial = additiveGlow;
            wsr.color = new Color(1f, 0.40f, 0.10f, 0f);
            wsr.sortingLayerID = targetRenderer.sortingLayerID;
            wsr.sortingOrder = targetRenderer.sortingOrder + 2;
            w.transform.localPosition = new Vector3(
                (fx.center.x - transform.position.x) / ps,
                (fx.center.y - transform.position.y) / ps, -0.02f);
            w.transform.localScale = new Vector3(glowScale * 1.15f / ps, glowScale * 1.15f / ps, 1f);
            wsr.enabled = false;
            fireWash = wsr;
        }

        // 三簇火舌：暖色小软点叠在屋顶/墙面，替代纯泛红
        Vector3 size = fx.size;
        flames = new SpriteRenderer[3];
        flameBaseAlpha = new float[3];
        flameBaseScale = new float[3];
        for (int i = 0; i < flames.Length; i++)
        {
            var f = new GameObject("Flame" + i);
            f.transform.SetParent(transform, false);
            var fsr = f.AddComponent<SpriteRenderer>();
            fsr.sprite = flameSprite != null ? flameSprite : glow.sprite;
            fsr.color = i == 0 ? new Color(1f, 0.45f, 0.12f, 0.9f)
                : i == 1 ? new Color(1f, 0.72f, 0.22f, 0.8f)
                : new Color(1f, 0.28f, 0.06f, 0.7f);
            if (additiveGlow != null) fsr.sharedMaterial = additiveGlow;
            fsr.sortingLayerID = targetRenderer.sortingLayerID;
            fsr.sortingOrder = 28010 + i;
            float wx = (i - 1) * size.x * 0.24f + Random.Range(-0.04f, 0.04f);
            float wy = fx.center.y + size.y * 0.30f + i * size.y * 0.08f;
            // world placement: the parent-scale division double-counted the centre offset
            f.transform.position = new Vector3(fx.center.x + wx, wy, 0.02f);
            float ws = Random.Range(0.60f, 0.85f) * size.x;
            f.transform.localScale = new Vector3(ws / ps, ws / ps, 1f);
            flameBaseAlpha[i] = fsr.color.a;
            flameBaseScale[i] = ws / ps;
            flames[i] = fsr;
        }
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

    private void ClearThreeDTint()
    {
        if (paint3D == null) return;
        if (paintBlock == null) paintBlock = new MaterialPropertyBlock();
        for (int i = 0; i < paint3D.Length; i++)
        {
            if (paint3D[i] == null) continue;
            paint3D[i].GetPropertyBlock(paintBlock);
            paintBlock.SetColor("_Color", Color.white);
            paint3D[i].SetPropertyBlock(paintBlock);
        }
    }

    private void OnDisable()
    {
        RestoreColor();
        ClearThreeDTint();
        if (groundPool != null) groundPool.enabled = false;
        if (fireWash != null) fireWash.enabled = false;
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
            Color damaged = new Color(baseColor.r * (1f - 0.28f * damageLevel),
                baseColor.g * (1f - 0.28f * damageLevel), baseColor.b * (1f - 0.30f * damageLevel), baseColor.a);
            targetRenderer.color = Color.Lerp(damaged, burnTint, Mathf.Lerp(minBlend, maxBlend, wave));
            if (persistentBurn && paint3D != null)
            {
                float tw = Mathf.Lerp(0.35f, 0.70f, wave) * (1f + damageLevel * 0.4f);
                Color warm = Color.Lerp(Color.white, new Color(1.25f, 0.62f, 0.35f), tw);
                if (paintBlock == null) paintBlock = new MaterialPropertyBlock();
                for (int pi = 0; pi < paint3D.Length; pi++)
                {
                    if (paint3D[pi] == null) continue;
                    paint3D[pi].GetPropertyBlock(paintBlock);
                    paintBlock.SetColor("_Color", warm);
                    paint3D[pi].SetPropertyBlock(paintBlock);
                }
            }

            if (persistentBurn && glow != null)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 3.1f + GetInstanceID() * 0.001f);
                glow.color = new Color(1f, 0.42f, 0.12f, (0.28f + 0.20f * pulse) * (1f + damageLevel));
                glow.sortingOrder = targetRenderer.sortingOrder - 1;
                float ps = Mathf.Max(0.001f, transform.lossyScale.x);
                float s = glowScale * (0.94f + 0.10f * pulse) / ps;
                glow.transform.localScale = new Vector3(s, s, 1f);

                if (flames != null)
                {
                    for (int i = 0; i < flames.Length; i++)
                    {
                        SpriteRenderer flame = flames[i];
                        if (flame == null) continue;
                        flame.enabled = true;
                        float fw = 0.5f + 0.5f * Mathf.Sin(Time.time * (6f + i * 1.7f) + i);
                        Color fc = flame.color;
                        fc.a = flameBaseAlpha[i] * (0.75f + 0.25f * fw);
                        flame.color = fc;
                        float fs = flameBaseScale[i] * (0.85f + 0.30f * fw);
                        flame.transform.localScale = new Vector3(fs, fs, 1f);
                    }
                }

                if (groundPool != null)
                {
                    float gp = 0.5f + 0.5f * Mathf.Sin(Time.time * 4.3f + GetInstanceID() * 0.002f);
                    groundPool.enabled = true;
                    groundPool.color = new Color(1f, 0.44f, 0.12f, (0.42f + 0.22f * gp) * (1f + damageLevel * 0.6f));
                    float gs = groundBaseScale * (0.92f + 0.16f * gp);
                    groundPool.transform.localScale = new Vector3(gs, gs * 0.45f, 1f);
                }
                if (fireWash != null)
                {
                    float fwp = 0.5f + 0.5f * Mathf.Sin(Time.time * 5.7f + GetInstanceID() * 0.003f);
                    fireWash.enabled = true;
                    fireWash.color = new Color(1f, 0.40f, 0.10f, (0.22f + 0.16f * fwp) * (1f + damageLevel));
                    float pscale = Mathf.Max(0.001f, transform.lossyScale.x);
                    float fws = glowScale * 1.15f * (0.92f + 0.10f * fwp) / pscale;
                    fireWash.transform.localScale = new Vector3(fws, fws, 1f);
                }

                smokeTimer -= Time.deltaTime;
                if (smokeTimer <= 0f)
                {
                    smokeTimer = Random.Range(5.0f, 8.0f);
                    FeedbackFx.Dust(transform.position + Vector3.up * 0.45f, 0.14f, targetRenderer.sortingOrder + 5);
                }
            }

            if (!persistentBurn && flickerTimer <= 0f) RestoreColor();
            return;
        }

        // 第十日只有真正受损的建筑才着火，未受损建筑不再随机泛红
        if (finale) return;

        rollTimer -= Time.deltaTime;
        if (rollTimer > 0f) return;

        rollTimer = rollInterval * Random.Range(0.7f, 1.3f);
        float chance = ChanceForDay(gm.day);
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
