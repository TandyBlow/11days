// FeedbackFx.cs
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// 世界内的通用反馈：飘字、烟雾、金币飞溅、镜头震动。
/// 全部用程序化贴图和现有字体，不依赖额外素材。
/// </summary>
public static class FeedbackFx
{
    private static Sprite dotSprite;
    private static Sprite ringSprite;
    private static TMP_FontAsset worldFont;
    private static Material tracerMaterial;
    private static int activeShake;
    private static CameraShakeRunner shakeRunner;
    private static readonly List<Color> CoinColors = new List<Color>
    {
        new Color(1f, 0.84f, 0.35f),
        new Color(1f, 0.93f, 0.6f),
    };

    public static void Popup(Vector3 worldPosition, string text, Color color, float scale = 1f)
    {
        var go = new GameObject("[Popup]");
        go.transform.position = worldPosition + Vector3.up * 0.5f;
        go.transform.localScale = Vector3.one * 0.35f;
        var tmp = go.AddComponent<TextMeshPro>();
        tmp.text = text;
        tmp.fontSize = 6.5f * scale;
        tmp.color = color;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;
        tmp.enableWordWrapping = false;
        if (worldFont == null) worldFont = Resources.Load<TMP_FontAsset>("MaoKenZhuYuanTi-MaokenZhuyuanTi-2 SDF");
        if (worldFont != null) tmp.font = worldFont;
        var mr = go.GetComponent<MeshRenderer>();
        // 必须跟建筑在同一 Sorting Layer，否则 Default 层会排在整个岛屿下面
        mr.sortingLayerID = SortingLayer.NameToID("Building");
        mr.sortingOrder = 30000;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        go.AddComponent<FloatingTextRunner>();
    }

    public static void Crystal(Vector3 worldPosition, Color color, int count = 7, float spread = 0.5f)
    {
        if (dotSprite == null) dotSprite = MenuSpriteFactory.CreateSoftDot(32);
        var go = new GameObject("[Puff]");
        go.transform.position = worldPosition;
        var runner = go.AddComponent<PuffRunner>();
        runner.Init(dotSprite, color, count, spread);
    }

    public static void Coins(Vector3 worldPosition, int count = 4)
    {
        if (dotSprite == null) dotSprite = MenuSpriteFactory.CreateSoftDot(32);
        var go = new GameObject("[Coins]");
        go.transform.position = worldPosition;
        var runner = go.AddComponent<CoinRunner>();
        runner.Init(dotSprite, count);
    }

    /// <summary>建筑倒塌的尘土：慢、软、向上散。</summary>
    public static void Dust(Vector3 worldPosition, float scale = 1f, int sortingOrder = 29005)
    {
        if (dotSprite == null) dotSprite = MenuSpriteFactory.CreateSoftDot(32);
        var go = new GameObject("[Dust]");
        go.transform.position = worldPosition;
        var runner = go.AddComponent<DustRunner>();
        runner.Init(dotSprite, scale, sortingOrder);
    }

    /// <summary>倒塌碎块：小、快、受重力。</summary>
    public static void Debris(Vector3 worldPosition, float scale = 1f)
    {
        if (dotSprite == null) dotSprite = MenuSpriteFactory.CreateSoftDot(32);
        var go = new GameObject("[Debris]");
        go.transform.position = worldPosition;
        var runner = go.AddComponent<DebrisRunner>();
        runner.Init(dotSprite, scale);
    }

    /// <summary>炮塔射击的瞬时弹道线，让玩家看清防御塔在打谁。</summary>
    public static void Tracer(Vector3 from, Vector3 to, Color color, float duration = 0.12f)
    {
        if (tracerMaterial == null)
        {
            tracerMaterial = new Material(Shader.Find("Sprites/Default")) { hideFlags = HideFlags.HideAndDontSave };
        }
        var go = new GameObject("[Tracer]");
        var line = go.AddComponent<LineRenderer>();
        line.material = tracerMaterial;
        line.positionCount = 2;
        line.SetPosition(0, from);
        line.SetPosition(1, to);
        line.startWidth = 0.055f;
        line.endWidth = 0.015f;
        line.startColor = color;
        line.endColor = color;
        line.numCapVertices = 2;
        line.sortingLayerID = SortingLayer.NameToID("Building");
        line.sortingOrder = 29950;
        go.AddComponent<TracerRunner>().Init(line, color, duration);
    }

    /// <summary>范围弹命中：一圈贴地扩散的冲击波，和单体弹区分开。</summary>
    public static void Shockwave(Vector3 worldPosition, float radius, Color color)
    {
        if (ringSprite == null) ringSprite = CreateRingSprite();
        var go = new GameObject("[Shockwave]");
        go.transform.position = worldPosition;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = ringSprite;
        sr.color = color;
        sr.sortingLayerID = SortingLayer.NameToID("Building");
        sr.sortingOrder = 29900;
        go.AddComponent<ShockwaveRunner>().Init(sr, radius, color);
    }

    private static Sprite CreateRingSprite()
    {
        const int w = 128, h = 64;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.DontSave
        };
        var pixels = new Color32[w * h];
        float halfW = w * 0.5f, halfH = h * 0.5f;
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float dx = (x + 0.5f - halfW) / halfW;
                float dy = (y + 0.5f - halfH) / halfH;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float band = Mathf.Abs(d - 0.84f);
                float k = Mathf.Clamp01((band - 0.02f) / 0.10f);
                float a = 1f - k * k * (3f - 2f * k);
                pixels[y * w + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply(false, false);
        var sprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        sprite.hideFlags = HideFlags.DontSave;
        return sprite;
    }

    /// <summary>终局清场：飘字、烟尘、金币都是短命对象，统一收掉。</summary>
    public static void ClearAll()
    {
        foreach (var runner in Object.FindObjectsOfType<FloatingTextRunner>()) Object.Destroy(runner.gameObject);
        foreach (var runner in Object.FindObjectsOfType<PuffRunner>()) Object.Destroy(runner.gameObject);
        foreach (var runner in Object.FindObjectsOfType<CoinRunner>()) Object.Destroy(runner.gameObject);
        foreach (var runner in Object.FindObjectsOfType<DustRunner>()) Object.Destroy(runner.gameObject);
        foreach (var runner in Object.FindObjectsOfType<DebrisRunner>()) Object.Destroy(runner.gameObject);
        foreach (var runner in Object.FindObjectsOfType<TracerRunner>()) Object.Destroy(runner.gameObject);
        foreach (var runner in Object.FindObjectsOfType<ShockwaveRunner>()) Object.Destroy(runner.gameObject);
    }

    public static void Shake(float amplitude = 0.06f, float duration = 0.25f)
    {
        Camera cam = Camera.main;
        if (cam == null) return;
        if (shakeRunner == null || shakeRunner.gameObject != cam.gameObject)
        {
            shakeRunner = cam.GetComponent<CameraShakeRunner>();
            if (shakeRunner == null) shakeRunner = cam.gameObject.AddComponent<CameraShakeRunner>();
        }
        shakeRunner.Shake(amplitude, duration);
    }

    private class FloatingTextRunner : MonoBehaviour
    {
        private TextMeshPro text;
        private Color baseColor;
        private float timer;
        private Vector3 baseScale;
        private const float Life = 0.95f;

        private void Awake()
        {
            text = GetComponent<TextMeshPro>();
            baseColor = text.color;
            baseScale = transform.localScale;
        }

        private void Update()
        {
            timer += Time.deltaTime;
            float t = Mathf.Clamp01(timer / Life);
            transform.position += Vector3.up * (Time.deltaTime * Mathf.Lerp(0.7f, 0.12f, t));
            float scale = 1f + 0.18f * Mathf.Sin(Mathf.Clamp01(t * 4f) * Mathf.PI * 0.5f) * (1f - t);
            transform.localScale = baseScale * scale;
            float alpha = t < 0.55f ? 1f : 1f - (t - 0.55f) / 0.45f;
            text.color = new Color(baseColor.r, baseColor.g, baseColor.b, alpha);
            if (t >= 1f) Destroy(gameObject);
        }
    }

    private class PuffRunner : MonoBehaviour
    {
        private struct P
        {
            public Transform tr;
            public SpriteRenderer sr;
            public Vector3 velocity;
            public float life;
            public float age;
            public Color color;
        }

        private readonly List<P> parts = new List<P>();

        public void Init(Sprite sprite, Color color, int count, float spread)
        {
            for (int i = 0; i < count; i++)
            {
                var go = new GameObject("p");
                go.transform.SetParent(transform, false);
                go.transform.localPosition = new Vector3(Random.Range(-0.08f, 0.08f), Random.Range(-0.05f, 0.1f), 0f);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = sprite;
                sr.color = color;
                sr.sortingLayerID = SortingLayer.NameToID("Building");
                sr.sortingOrder = 29000;
                float angle = Random.Range(0f, Mathf.PI * 2f);
                float speed = Random.Range(0.25f, 1f) * spread;
                parts.Add(new P
                {
                    tr = go.transform,
                    sr = sr,
                    velocity = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle) * 0.65f + 0.35f, 0f) * speed,
                    life = Random.Range(0.45f, 0.8f),
                    color = color,
                });
            }
        }

        private void Update()
        {
            bool alive = false;
            for (int i = parts.Count - 1; i >= 0; i--)
            {
                P p = parts[i];
                p.age += Time.deltaTime;
                if (p.age >= p.life)
                {
                    Destroy(p.tr.gameObject);
                    parts.RemoveAt(i);
                    continue;
                }
                alive = true;
                p.velocity *= 1f - Time.deltaTime * 2.2f;
                p.tr.position += p.velocity * Time.deltaTime;
                float k = 1f - p.age / p.life;
                p.sr.color = new Color(p.color.r, p.color.g, p.color.b, p.color.a * k);
                p.tr.localScale = Vector3.one * (0.55f + 0.4f * k);
                parts[i] = p;
            }
            if (!alive) Destroy(gameObject);
        }
    }

    private class CoinRunner : MonoBehaviour
    {
        private struct C
        {
            public Transform tr;
            public SpriteRenderer sr;
            public Vector3 start;
            public Vector3 control;
            public float delay;
            public float age;
        }

        private readonly List<C> coins = new List<C>();
        private const float Life = 0.75f;

        public void Init(Sprite sprite, int count)
        {
            for (int i = 0; i < count; i++)
            {
                var go = new GameObject("coin");
                go.transform.SetParent(transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = sprite;
                sr.color = CoinColors[i % CoinColors.Count];
                sr.sortingLayerID = SortingLayer.NameToID("Building");
                sr.sortingOrder = 29001;
                go.transform.localScale = Vector3.one * 0.4f;
                Vector3 start = new Vector3(Random.Range(-0.12f, 0.12f), Random.Range(-0.05f, 0.05f), 0f);
                coins.Add(new C
                {
                    tr = go.transform,
                    sr = sr,
                    start = start,
                    control = start + new Vector3(Random.Range(-0.5f, 0.5f), Random.Range(0.9f, 1.4f), 0f),
                    delay = i * 0.05f,
                });
            }
        }

        private void Update()
        {
            bool alive = false;
            for (int i = coins.Count - 1; i >= 0; i--)
            {
                C c = coins[i];
                c.age += Time.deltaTime;
                if (c.age < c.delay) { coins[i] = c; alive = true; continue; }
                float t = (c.age - c.delay) / Life;
                if (t >= 1f)
                {
                    Destroy(c.tr.gameObject);
                    coins.RemoveAt(i);
                    continue;
                }
                alive = true;
                Vector3 a = Vector3.Lerp(c.start, c.control, t);
                Vector3 b = Vector3.Lerp(c.control, c.start + Vector3.up * 0.4f, t);
                c.tr.localPosition = Vector3.Lerp(a, b, t);
                float alpha = t < 0.7f ? 1f : 1f - (t - 0.7f) / 0.3f;
                c.sr.color = new Color(c.sr.color.r, c.sr.color.g, c.sr.color.b, alpha);
                c.tr.localScale = Vector3.one * (0.4f * (1f - t * 0.35f));
                coins[i] = c;
            }
            if (!alive) Destroy(gameObject);
        }
    }

    private class DustRunner : MonoBehaviour
    {
        private struct D
        {
            public Transform tr;
            public SpriteRenderer sr;
            public Vector3 velocity;
            public float baseScale;
            public float life;
            public float age;
        }

        private readonly List<D> parts = new List<D>();

        public void Init(Sprite sprite, float scale, int sortingOrder = 29005)
        {
            for (int i = 0; i < 12; i++)
            {
                var go = new GameObject("d");
                go.transform.SetParent(transform, false);
                go.transform.localPosition = new Vector3(Random.Range(-0.35f, 0.35f), Random.Range(-0.1f, 0.25f), 0f);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = sprite;
                sr.color = new Color(0.62f, 0.56f, 0.46f, Random.Range(0.28f, 0.5f));
                sr.sortingLayerID = SortingLayer.NameToID("Building");
                sr.sortingOrder = sortingOrder;
                float angle = Random.Range(0f, Mathf.PI * 2f);
                parts.Add(new D
                {
                    tr = go.transform,
                    sr = sr,
                    velocity = new Vector3(Mathf.Cos(angle) * Random.Range(0.25f, 0.8f),
                        Random.Range(0.15f, 0.55f), 0f) * scale,
                    baseScale = Random.Range(1.1f, 2.4f) * scale,
                    life = Random.Range(0.9f, 1.5f),
                });
            }
        }

        private void Update()
        {
            bool alive = false;
            for (int i = parts.Count - 1; i >= 0; i--)
            {
                D p = parts[i];
                p.age += Time.deltaTime;
                if (p.age >= p.life)
                {
                    Destroy(p.tr.gameObject);
                    parts.RemoveAt(i);
                    continue;
                }
                alive = true;
                p.velocity *= 1f - Time.deltaTime * 1.4f;
                p.tr.position += p.velocity * Time.deltaTime;
                float k = 1f - p.age / p.life;
                p.sr.color = new Color(p.sr.color.r, p.sr.color.g, p.sr.color.b, p.sr.color.a * k);
                p.tr.localScale = Vector3.one * p.baseScale * (1f + p.age * 0.5f);
                parts[i] = p;
            }
            if (!alive) Destroy(gameObject);
        }
    }

    private class DebrisRunner : MonoBehaviour
    {
        private struct B
        {
            public Transform tr;
            public SpriteRenderer sr;
            public Vector3 velocity;
            public float spin;
            public float life;
            public float age;
        }

        private readonly List<B> parts = new List<B>();

        public void Init(Sprite sprite, float scale, int sortingOrder = 29005)
        {
            Color[] colors =
            {
                new Color(0.42f, 0.31f, 0.22f, 1f),
                new Color(0.58f, 0.42f, 0.28f, 1f),
                new Color(0.95f, 0.55f, 0.25f, 1f),
            };
            for (int i = 0; i < 8; i++)
            {
                var go = new GameObject("b");
                go.transform.SetParent(transform, false);
                go.transform.localPosition = new Vector3(Random.Range(-0.2f, 0.2f), Random.Range(0f, 0.3f), 0f);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = sprite;
                sr.color = colors[i % colors.Length];
                sr.sortingLayerID = SortingLayer.NameToID("Building");
                sr.sortingOrder = 29006;
                go.transform.localScale = Vector3.one * Random.Range(0.12f, 0.2f) * scale;
                parts.Add(new B
                {
                    tr = go.transform,
                    sr = sr,
                    velocity = new Vector3(Random.Range(-1.4f, 1.4f), Random.Range(1.2f, 2.4f), 0f) * scale,
                    spin = Random.Range(-360f, 360f),
                    life = Random.Range(0.7f, 1.1f),
                });
            }
        }

        private void Update()
        {
            bool alive = false;
            for (int i = parts.Count - 1; i >= 0; i--)
            {
                B p = parts[i];
                p.age += Time.deltaTime;
                if (p.age >= p.life)
                {
                    Destroy(p.tr.gameObject);
                    parts.RemoveAt(i);
                    continue;
                }
                alive = true;
                p.velocity += Vector3.down * (6f * Time.deltaTime);
                p.tr.position += p.velocity * Time.deltaTime;
                p.tr.Rotate(0f, 0f, p.spin * Time.deltaTime);
                float k = 1f - p.age / p.life;
                p.sr.color = new Color(p.sr.color.r, p.sr.color.g, p.sr.color.b, k);
                parts[i] = p;
            }
            if (!alive) Destroy(gameObject);
        }
    }

    private class TracerRunner : MonoBehaviour
    {
        private LineRenderer line;
        private Color color;
        private float duration;
        private float age;

        public void Init(LineRenderer target, Color tint, float life)
        {
            line = target;
            color = tint;
            duration = Mathf.Max(0.02f, life);
        }

        private void Update()
        {
            age += Time.deltaTime;
            float k = Mathf.Clamp01(age / duration);
            Color faded = color;
            faded.a *= 1f - k;
            line.startColor = faded;
            line.endColor = faded;
            if (k >= 1f) Destroy(gameObject);
        }
    }

    private class ShockwaveRunner : MonoBehaviour
    {
        private SpriteRenderer sr;
        private Color color;
        private float radius;
        private float age;
        private const float Life = 0.38f;

        public void Init(SpriteRenderer renderer, float targetRadius, Color tint)
        {
            sr = renderer;
            radius = targetRadius;
            color = tint;
        }

        private void Update()
        {
            age += Time.deltaTime;
            float k = Mathf.Clamp01(age / Life);
            float unit = Mathf.Max(0.001f, sr.sprite.bounds.size.x);
            float width = radius * 2f * Mathf.Lerp(0.2f, 1f, k);
            transform.localScale = new Vector3(width / unit, width / unit, 1f);
            sr.color = new Color(color.r, color.g, color.b, color.a * (1f - k));
            if (k >= 1f) Destroy(gameObject);
        }
    }

    private class CameraShakeRunner : MonoBehaviour
    {
        private float amplitude;
        private float remaining;
        private float duration;
        private Vector3 offset;

        public void Shake(float amp, float dur)
        {
            amplitude = Mathf.Max(amplitude, amp);
            duration = Mathf.Max(remaining, dur);
            remaining = duration;
        }

        private void LateUpdate()
        {
            // 先撤掉上一帧的偏移，否则震动结束后镜头会永久歪掉
            if (offset != Vector3.zero)
            {
                transform.position -= offset;
                offset = Vector3.zero;
            }

            if (remaining <= 0f) return;

            remaining -= Time.unscaledDeltaTime;
            if (remaining <= 0f) return;

            offset = (Vector3)Random.insideUnitCircle *
                     (amplitude * Mathf.Clamp01(remaining / Mathf.Max(0.01f, duration)));
            transform.position += offset;
        }
    }
}
