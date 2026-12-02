using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>喷泉：顶部细水花 + 水面扩散波纹；参数在 Inspector 可调。</summary>
public class FountainController : MonoBehaviour
{
    [Header("水花")]
    [SerializeField] private bool enableSpray = true;
    [SerializeField] private float sprayRate = 40f;
    [SerializeField] private float spraySpeed = 6.5f;
    [SerializeField] private float sprayLifetime = 0.7f;
    [SerializeField] private float spraySize = 0.9f;
    [SerializeField] private float gravity = 0.02f;

    [Header("波纹")]
    [SerializeField] private float rippleInterval = 2f;
    [SerializeField] private Vector2 rippleScale = new Vector2(1.8f, 0.6f);
    [SerializeField] private float rippleAlpha = 0.65f;
    [SerializeField] private int rippleCount = 3;

    private struct Ripple
    {
        public Transform tr;
        public SpriteRenderer sr;
        public float phase;
    }

    private SpriteRenderer fountain;
    private readonly List<Ripple> ripples = new List<Ripple>();
    private static Sprite ringSprite;

    private void Start()
    {
        StartCoroutine(BuildAfterSort());
    }

    private IEnumerator BuildAfterSort()
    {
        // 等 IsometricSorter 完成第一帧排序后再挂子特效
        yield return null;
        Build();
    }

    private void Build()
    {
        fountain = GetComponent<SpriteRenderer>();
        if (fountain == null || fountain.sprite == null) return;

        Bounds b = fountain.sprite.bounds;
        if (enableSpray) BuildSpray(new Vector3(b.center.x, b.center.y + b.extents.y * 0.66f, 0f));
        BuildRipples(new Vector3(b.center.x, b.center.y - b.extents.y * 0.23f, 0f));
    }

    private void BuildSpray(Vector3 localPos)
    {
        GameObject go = new GameObject("FountainSpray");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);

        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.loop = true;
        main.playOnAwake = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(sprayLifetime * 0.75f, sprayLifetime);
        main.startSpeed = new ParticleSystem.MinMaxCurve(spraySpeed * 0.75f, spraySpeed * 1.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(spraySize * 0.75f, spraySize * 1.2f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.72f, 0.9f, 1f, 0.95f),
            new Color(1f, 1f, 1f, 0.8f));
        main.gravityModifier = gravity;
        main.maxParticles = 100;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 14f;
        shape.radius = 0.12f;

        var emission = ps.emission;
        emission.rateOverTime = sprayRate;

        var color = ps.colorOverLifetime;
        color.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(1f, 0.15f),
                new GradientAlphaKey(0.75f, 0.6f),
                new GradientAlphaKey(0f, 1f),
            });
        color.color = new ParticleSystem.MinMaxGradient(grad);

        var psr = go.GetComponent<ParticleSystemRenderer>();
        psr.renderMode = ParticleSystemRenderMode.Billboard;
        Shader shader = Shader.Find("Sprites/Default");
        Sprite droplet = CreateDropletSprite(32);
        if (shader != null && droplet != null)
        {
            var mat = new Material(shader);
            mat.mainTexture = droplet.texture;
            psr.material = mat;
        }
        psr.sortingLayerID = fountain.sortingLayerID;
        psr.sortingOrder = fountain.sortingOrder + 3;
    }

    private void BuildRipples(Vector3 localPos)
    {
        if (ringSprite == null) ringSprite = CreateRingSprite(64);
        for (int i = 0; i < rippleCount; i++)
        {
            var go = new GameObject("FountainRipple" + i);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = new Vector3(rippleScale.x, rippleScale.y, 1f) * 0.35f;

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = ringSprite;
            sr.sortingLayerID = fountain.sortingLayerID;
            sr.sortingOrder = fountain.sortingOrder + 2;
            sr.color = new Color(0.85f, 0.95f, 1f, 0f);

            ripples.Add(new Ripple
            {
                tr = go.transform,
                sr = sr,
                phase = i * (rippleInterval / Mathf.Max(1, rippleCount)),
            });
        }
    }

    private void Update()
    {
        if (ripples.Count == 0) return;
        float now = Time.time;
        for (int i = 0; i < ripples.Count; i++)
        {
            Ripple r = ripples[i];
            float k = Mathf.Repeat(now + r.phase, rippleInterval) / rippleInterval;
            float scale = Mathf.Lerp(0.35f, 1f, k);
            r.tr.localScale = new Vector3(rippleScale.x * scale, rippleScale.y * scale, 1f);
            Color c = r.sr.color;
            c.a = Mathf.Sin(k * Mathf.PI) * rippleAlpha;
            r.sr.color = c;
        }
    }

    private static Sprite CreateDropletSprite(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        var pixels = new Color[size * size];
        float half = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x - half) / half;
                float dy = (y - half) / half;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(1f - d);
                a *= a;
                pixels[y * size + x] = new Color(0.88f, 0.96f, 1f, a);
            }
        }
        tex.SetPixels(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 16f);
    }

    private static Sprite CreateRingSprite(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        var pixels = new Color[size * size];
        float half = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x - half) / half;
                float dy = (y - half) / half;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float ring = Mathf.Clamp01(1f - Mathf.Abs(d - 0.80f) / 0.18f);
                ring = ring * ring * (3f - 2f * ring);
                pixels[y * size + x] = new Color(0.85f, 0.95f, 1f, ring * 0.9f);
            }
        }
        tex.SetPixels(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 16f);
    }
}
