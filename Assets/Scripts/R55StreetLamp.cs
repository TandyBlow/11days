// R55StreetLamp.cs
using UnityEngine;

/// <summary>R55 路灯：黄昏渐亮、夜间暖光池；灯罩自发光与地面光池分离。</summary>
public class R55StreetLamp : MonoBehaviour
{
    public const int PoolOrder = -1001;
    private const float HeadLocalY = 4.35f;
    private static Material additiveMat;

    private SpriteRenderer rootSr;
    private SpriteRenderer emissiveTint;
    private SpriteRenderer emissive;
    private SpriteRenderer halo;
    private SpriteRenderer pool;
    private float phase;
    private float phaseSpeed;

    public void Initialize()
    {
        rootSr = GetComponent<SpriteRenderer>();
        if (rootSr == null) return;
        Material warmMat = R54RoadStyle.DefaultSpriteMaterial;
        if (additiveMat == null)
        {
            Shader sh = Resources.Load<Shader>("Shaders/R41AdditiveGlow");
            if (sh != null)
                additiveMat = new Material(sh) { name = "R55LampHalo", hideFlags = HideFlags.HideAndDontSave };
        }
        float h = Mathf.Abs(transform.position.x * 12.9898f + transform.position.y * 78.233f);
        phase = (h - Mathf.Floor(h)) * Mathf.PI * 2f;
        phaseSpeed = 1.0f + 0.35f * ((h * 7.31f) % 1f);

        spriteEmissive = Resources.Load<Sprite>("R55/FountainFx/lamp_emissive");
        Sprite glow = Resources.Load<Sprite>("R55/FountainFx/soft_glow");
        Sprite poolSprite = Resources.Load<Sprite>("R55/FountainFx/lamp_light_pool");

        var ego = new GameObject("LampEmissiveTint");
        ego.transform.SetParent(transform, false);
        emissiveTint = ego.AddComponent<SpriteRenderer>();
        emissiveTint.sprite = spriteEmissive;
        emissiveTint.sharedMaterial = warmMat;
        emissiveTint.sortingLayerID = rootSr.sortingLayerID;
        emissiveTint.sortingOrder = rootSr.sortingOrder + 1;

        var e2 = new GameObject("LampEmissive");
        e2.transform.SetParent(transform, false);
        emissive = e2.AddComponent<SpriteRenderer>();
        emissive.sprite = spriteEmissive;
        emissive.sharedMaterial = additiveMat != null ? additiveMat : warmMat;
        emissive.sortingLayerID = rootSr.sortingLayerID;
        emissive.sortingOrder = rootSr.sortingOrder + 2;

        var hgo = new GameObject("LampHalo");
        hgo.transform.SetParent(transform, false);
        hgo.transform.localPosition = new Vector3(0f, HeadLocalY, 0f);
        halo = hgo.AddComponent<SpriteRenderer>();
        halo.sprite = glow;
        halo.sharedMaterial = additiveMat != null ? additiveMat : warmMat;
        halo.sortingLayerID = rootSr.sortingLayerID;
        halo.sortingOrder = rootSr.sortingOrder + 1;
        float haloWorld = 0.80f;
        float glowUnit = glow != null ? Mathf.Max(0.01f, glow.bounds.size.x) : 1f;
        float haloLocalScale = haloWorld / (glowUnit * 0.2f);
        hgo.transform.localScale = new Vector3(haloLocalScale, haloLocalScale * 0.92f, 1f);

        var pgo = new GameObject("LampPool");
        pgo.transform.SetParent(transform, false);
        pgo.transform.localPosition = new Vector3(0.05f, -0.08f, 0f);
        pool = pgo.AddComponent<SpriteRenderer>();
        pool.sprite = poolSprite;
        pool.sharedMaterial = warmMat;
        pool.sortingLayerID = rootSr.sortingLayerID;
        pool.sortingOrder = PoolOrder;
        float poolW = 1.45f, poolH = 0.80f;
        float uw = poolSprite != null ? Mathf.Max(0.01f, poolSprite.bounds.size.x) : 1f;
        float uh = poolSprite != null ? Mathf.Max(0.01f, poolSprite.bounds.size.y) : 1f;
        pgo.transform.localScale = new Vector3(poolW / (uw * 0.2f), poolH / (uh * 0.2f), 1f);
    }

    private Sprite spriteEmissive;

    private void LateUpdate()
    {
        if (rootSr == null) return;
        if (emissiveTint != null) emissiveTint.sortingOrder = rootSr.sortingOrder + 1;
        if (emissive != null) emissive.sortingOrder = rootSr.sortingOrder + 2;
        if (halo != null) halo.sortingOrder = rootSr.sortingOrder + 2;
        if (pool != null && pool.sortingOrder != PoolOrder) pool.sortingOrder = PoolOrder;

        float t = R55DayNight.Progress;
        float stagger = 0.018f * Mathf.Sin(phase);
        float n = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.56f + stagger, 0.82f + stagger, t));
        // 轻微暖光呼吸：各灯相位不同，避免机械同步
        float breathe = 1f + 0.035f * Mathf.Sin(Time.unscaledTime * phaseSpeed * 1.3f + phase)
                           + 0.018f * Mathf.Sin(Time.unscaledTime * phaseSpeed * 2.9f + phase * 1.7f);
        float lit = n * breathe;

        if (emissiveTint != null)
        {
            emissiveTint.enabled = lit > 0.01f;
            emissiveTint.color = new Color(0.42f, 0.20f, 0.08f, Mathf.Clamp01(lit * 0.85f));
        }
        if (emissive != null)
        {
            emissive.enabled = lit > 0.01f;
            emissive.color = new Color(1f, 0.55f, 0.14f, Mathf.Clamp01(lit * 0.75f));
        }
        if (halo != null)
        {
            halo.enabled = lit > 0.01f;
            halo.color = new Color(1f, 0.45f, 0.12f, Mathf.Clamp01(lit * 0.50f));
        }
        if (pool != null)
        {
            pool.enabled = lit > 0.01f;
            pool.color = new Color(1f, 0.55f, 0.15f, Mathf.Clamp01(lit * 0.72f));
        }
    }
}
