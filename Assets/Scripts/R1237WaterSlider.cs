// R1237WaterSlider.cs
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using MobileUIR5;

// R12.3.7 设置面板水彩控件：程序化贴图、水条、水滴、静音图标、贴合缩放
public static class R1237Art
{
    private static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();
    private static Shader waterShader;

    private static float SS(float e0, float e1, float x)
    {
        float t = Mathf.Clamp01((x - e0) / (e1 - e0));
        return t * t * (3f - 2f * t);
    }

    private static float RoundDist(float x, float y, float cx, float cy, float hx, float hy, float r)
    {
        float qx = Mathf.Abs(x - cx) - (hx - r);
        float qy = Mathf.Abs(y - cy) - (hy - r);
        float ox = Mathf.Max(qx, 0f), oy = Mathf.Max(qy, 0f);
        return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
    }

    private static float Seg(float px, float py, float ax, float ay, float bx, float by, float hw)
    {
        float vx = bx - ax, vy = by - ay;
        float wx = px - ax, wy = py - ay;
        float len2 = vx * vx + vy * vy;
        float t = len2 > 0f ? Mathf.Clamp01((wx * vx + wy * vy) / len2) : 0f;
        float dx = px - (ax + vx * t), dy = py - (ay + vy * t);
        return 1f - SS(hw - 0.012f, hw + 0.012f, Mathf.Sqrt(dx * dx + dy * dy));
    }

    private static float Oval(float x, float y, float cx, float cy, float rx, float ry, float aa = 0.02f)
    {
        float dx = (x - cx) / rx, dy = (y - cy) / ry;
        return 1f - SS(1f - aa, 1f + aa, Mathf.Sqrt(dx * dx + dy * dy));
    }

    private static float Box01(float x, float y, float x0, float x1, float y0, float y1, float aa = 0.02f)
    {
        float dx = Mathf.Max(x0 - x, x - x1), dy = Mathf.Max(y0 - y, y - y1);
        return 1f - SS(-aa, aa * 0.4f, Mathf.Max(dx, dy));
    }

    private static Sprite Make(string key, int size, int border, Func<float, float, Color> fn)
    {
        Sprite sp;
        if (cache.TryGetValue(key, out sp) && sp != null) return sp;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.DontSave
        };
        var px = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Color c = fn((x + 0.5f) / size, (y + 0.5f) / size);
                c.a = Mathf.Clamp01(c.a);
                px[y * size + x] = c;
            }
        }
        tex.SetPixels32(px);
        tex.Apply(false, false);
        sp = border > 0
            ? Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(border, border, border, border))
            : Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        sp.hideFlags = HideFlags.DontSave;
        cache[key] = sp;
        return sp;
    }

    private static Sprite Mask(string key, int size, int border, Func<float, float, float> alpha)
    {
        return Make(key, size, border, (u, v) => new Color(1f, 1f, 1f, alpha(u, v)));
    }

    public static Shader WaterShader
    {
        get
        {
            if (waterShader == null) waterShader = Resources.Load<Shader>("Shaders/R1237WaterFill");
            if (waterShader == null) waterShader = Shader.Find("R1237/WaterFill");
            return waterShader;
        }
    }

    public static Material NewWaterMaterial(float width, float height)
    {
        Shader sh = WaterShader;
        if (sh == null) return null;
        var mat = new Material(sh);
        mat.SetVector("_Size", new Vector4(width, height, 0f, 0f));
        mat.SetFloat("_Radius", height * 0.5f);
        mat.SetColor("_ColA", R5Colors.Teal);
        mat.SetColor("_ColB", R5Colors.TealDark);
        mat.SetColor("_ColC", R5Colors.MintLine);
        mat.SetFloat("_Fill", 0f);
        return mat;
    }

    public static Sprite Panel()
    {
        return Make("r1237_panel", 192, 42, (u, v) =>
        {
            float x = u * 192f, y = v * 192f;
            float d = RoundDist(x, y, 96f, 96f, 96f, 96f, 42f);
            float cov = Mathf.Clamp01(0.5f - d);
            float rim = Mathf.Clamp01(1f + d / 7f) * cov;
            float grain = 1f + 0.012f * Mathf.Sin(x * 0.37f + y * 0.21f) + 0.01f * Mathf.Sin(y * 0.53f - x * 0.17f);
            Color paper = new Color(0.992f, 0.957f, 0.890f) * grain;
            Color edge = new Color(0.04f, 0.42f, 0.45f);
            Color c = Color.Lerp(paper, edge, rim * 0.55f);
            c.a = cov * Mathf.Lerp(0.94f, 0.99f, rim);
            return c;
        });
    }

    public static Sprite Bubble()
    {
        return Mask("r1237_bubble", 64, 24, (u, v) =>
        {
            float x = u * 64f, y = v * 64f;
            float d = RoundDist(x, y, 32f, 32f, 32f, 32f, 24f);
            float cov = Mathf.Clamp01(0.5f - d);
            float rim = Mathf.Clamp01(1f + d / 5f);
            return cov * Mathf.Lerp(0.78f, 1f, v) * Mathf.Lerp(0.88f, 0.98f, rim);
        });
    }

    public static Sprite Trough()
    {
        return Mask("r1237_trough", 64, 16, (u, v) =>
        {
            float x = u * 64f, y = v * 64f;
            float d = RoundDist(x, y, 32f, 32f, 32f, 32f, 15f);
            float cov = Mathf.Clamp01(0.5f - d);
            float rim = Mathf.Clamp01(1f + d / 4f);
            float glint = Mathf.Clamp01((v - 0.68f) / 0.2f) * Mathf.Clamp01(1f - Mathf.Abs(u - 0.5f) * 1.6f);
            return cov * (0.30f + rim * 0.55f + glint * 0.12f);
        });
    }

    public static Sprite Thumb()
    {
        return Make("r1237_thumb", 96, 0, (u, v) =>
        {
            float dx = u - 0.5f, dy = v - 0.5f;
            float r = Mathf.Sqrt(dx * dx + dy * dy);
            float body = 1f - SS(0.34f, 0.37f, r);
            float halo = (1f - SS(0.36f, 0.48f, r)) * 0.30f;
            Color c = Color.Lerp(R5Colors.Teal, R5Colors.TealDark, Mathf.Clamp01(v * 0.9f + 0.1f));
            float hi = Mathf.Clamp01(1f - Mathf.Sqrt((u - 0.4f) * (u - 0.4f) + (v - 0.62f) * (v - 0.62f)) / 0.22f);
            c = Color.Lerp(c, R5Colors.MintLine, 0.35f * hi);
            float hl = 1f - SS(0.07f, 0.11f, Mathf.Sqrt((u - 0.38f) * (u - 0.38f) + (v - 0.66f) * (v - 0.66f)));
            c = Color.Lerp(c, Color.white, hl * 0.85f);
            c = Color.Lerp(c, R5Colors.TealDark, SS(0.27f, 0.34f, r) * body * 0.6f);
            c.a = Mathf.Max(body, halo);
            return c;
        });
    }

    public static Sprite Droplet()
    {
        return Mask("r1237_drop", 64, 0, (u, v) =>
        {
            float cy = 0.36f;
            float dx = (u - 0.5f) / 0.27f, dy = (v - cy) / 0.27f;
            float body = 1f - SS(0.86f, 1.04f, Mathf.Sqrt(dx * dx + dy * dy));
            if (v > cy)
            {
                float top = Mathf.Clamp01((v - cy) / 0.52f);
                float halfW = Mathf.Lerp(0.30f, 0.02f, top);
                float tx = Mathf.Abs(u - 0.5f) / halfW;
                body = (1f - SS(0.8f, 1.05f, tx)) * (1f - SS(0.92f, 1f, top));
            }
            return body;
        });
    }

    public static Sprite Blob()
    {
        return Mask("r1237_blob", 128, 0, (u, v) =>
        {
            float dx = u - 0.5f, dy = v - 0.5f;
            float r = Mathf.Sqrt(dx * dx + dy * dy) * 2f;
            return Mathf.Pow(Mathf.Clamp01(1f - r), 1.6f);
        });
    }

    public static Sprite Vignette()
    {
        return Mask("r1237_vig", 128, 0, (u, v) =>
        {
            float dx = u - 0.5f, dy = v - 0.5f;
            float r = Mathf.Sqrt(dx * dx + dy * dy) * 1.414f;
            return SS(0.25f, 0.95f, r);
        });
    }

    private static float Ring(float x, float y, float cx, float cy, float radius, float hw)
    {
        float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
        return 1f - SS(hw - 0.012f, hw + 0.012f, Mathf.Abs(d - radius));
    }

    private static float SpeakerShape(float x, float y)
    {
        float a = Box01(x, y, 0.18f, 0.34f, 0.38f, 0.62f, 0.03f);
        if (x > 0.32f && x < 0.56f)
        {
            float t = Mathf.Clamp01((x - 0.34f) / 0.20f);
            float hh = Mathf.Lerp(0.10f, 0.24f, t);
            a = Mathf.Max(a, 1f - SS(hh - 0.02f, hh + 0.02f, Mathf.Abs(y - 0.5f)));
        }
        float ang = Mathf.Atan2(y - 0.5f, x - 0.52f);
        if (x > 0.52f && Mathf.Abs(ang) < 1.0f)
        {
            a = Mathf.Max(a, Ring(x, y, 0.52f, 0.5f, 0.19f, 0.042f));
            a = Mathf.Max(a, Ring(x, y, 0.52f, 0.5f, 0.31f, 0.042f));
        }
        return a;
    }

    private static float NoteShape(float x, float y)
    {
        float a = Oval(x, y, 0.33f, 0.25f, 0.14f, 0.105f);
        a = Mathf.Max(a, Oval(x, y, 0.67f, 0.33f, 0.14f, 0.105f));
        a = Mathf.Max(a, Seg(x, y, 0.45f, 0.29f, 0.45f, 0.78f, 0.042f));
        a = Mathf.Max(a, Seg(x, y, 0.79f, 0.37f, 0.79f, 0.86f, 0.042f));
        a = Mathf.Max(a, Seg(x, y, 0.45f, 0.78f, 0.79f, 0.86f, 0.052f));
        return a;
    }

    private static float BellShape(float x, float y)
    {
        float a = Oval(x, y, 0.5f, 0.52f, 0.25f, 0.25f);
        if (y < 0.45f) a = 0f;
        a = Mathf.Max(a, Box01(x, y, 0.27f, 0.73f, 0.24f, 0.55f, 0.04f));
        a = Mathf.Max(a, Seg(x, y, 0.23f, 0.24f, 0.77f, 0.24f, 0.038f));
        a = Mathf.Max(a, Oval(x, y, 0.5f, 0.14f, 0.075f, 0.075f));
        return a;
    }

    private static float MicShape(float x, float y)
    {
        float d = RoundDist(x, y, 0.5f, 0.63f, 0.12f, 0.25f, 0.10f);
        float a = 1f - SS(-0.015f, 0.015f, d);
        if (y < 0.56f)
        {
            a = Mathf.Max(a, Ring(x, y, 0.5f, 0.56f, 0.27f, 0.042f));
            a = Mathf.Max(a, Seg(x, y, 0.5f, 0.30f, 0.5f, 0.16f, 0.04f));
            a = Mathf.Max(a, Seg(x, y, 0.34f, 0.15f, 0.66f, 0.15f, 0.04f));
        }
        return a;
    }

    public static Sprite MuteIcon(int icon, bool muted)
    {
        return Mask("r1237_icon_" + icon + (muted ? "_m" : ""), 128, 0, (u, v) =>
        {
            float x = Mathf.Clamp01(u + 0.012f * Mathf.Sin(v * 17f + icon * 2.1f));
            float y = Mathf.Clamp01(v + 0.012f * Mathf.Sin(u * 15f + 0.7f));
            float a;
            if (icon == 0) a = SpeakerShape(x, y);
            else if (icon == 1) a = NoteShape(x, y);
            else if (icon == 2) a = BellShape(x, y);
            else a = MicShape(x, y);
            if (muted) a = Mathf.Max(a, Seg(x, y, 0.20f, 0.20f, 0.80f, 0.80f, 0.055f));
            return a;
        });
    }
}

public static class R1237Ui
{
    public static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    public static RectTransform Content(Transform parent, string name)
    {
        var rt = UiKit.CreateRect(name, parent);
        Stretch(rt);
        return rt;
    }

    public static TextMeshProUGUI Label(Transform parent, string name, string text, float size, Vector2 pos,
        Vector2 rectSize, Color color, TextAlignmentOptions align, bool bold = true)
    {
        var t = R5UiKit.Text(parent, name, text, size, color, align, false, bold);
        t.rectTransform.anchoredPosition = pos;
        t.rectTransform.sizeDelta = rectSize;
        return t;
    }

    public static Button BubbleButton(Transform parent, string label, Vector2 pos, Vector2 size, bool primary,
        Action onClick, float fontSize = 30f)
    {
        var root = UiKit.CreateRect(label + "_Btn", parent);
        root.anchoredPosition = pos;
        root.sizeDelta = size;
        var hit = root.gameObject.AddComponent<Image>();
        hit.color = new Color(0f, 0f, 0f, 0f);
        hit.raycastTarget = true;
        var btn = root.gameObject.AddComponent<Button>();
        btn.targetGraphic = hit;
        btn.transition = Selectable.Transition.None;

        var vis = UiKit.CreateRect("Visual", root);
        vis.sizeDelta = size;
        if (primary)
        {
            var img = R5UiKit.AddImage(vis, R5Sprites.Get("primary"), Color.white, false);
            img.type = Image.Type.Sliced;
        }
        else
        {
            var rim = UiKit.CreateRect("Rim", vis);
            rim.sizeDelta = size;
            var rimImg = R5UiKit.AddImage(rim, R1237Art.Bubble(), R5Colors.TealDark, false);
            rimImg.type = Image.Type.Sliced;
            var fill = UiKit.CreateRect("Fill", vis);
            fill.sizeDelta = size - new Vector2(7f, 7f);
            var fillImg = R5UiKit.AddImage(fill, R1237Art.Bubble(), R5Colors.Paper, false);
            fillImg.type = Image.Type.Sliced;
        }
        var txt = R5UiKit.Text(vis, "Label", label, fontSize, primary ? Color.white : R5Colors.DeepInk,
            TextAlignmentOptions.Center, false, true);
        Stretch(txt.rectTransform);
        txt.enableWordWrapping = false;

        var fx = root.gameObject.AddComponent<R5PressFx>();
        fx.visual = vis;
        fx.button = btn;
        btn.onClick.AddListener(() =>
        {
            AudioManager.PlaySfx("ui_click", 0.7f);
            onClick?.Invoke();
        });
        return btn;
    }
}

public class R1237FitPanel : MonoBehaviour
{
    public Vector2 design = new Vector2(940f, 800f);
    private RectTransform panel;
    private CanvasGroup group;
    private Rect lastParent;
    private bool inited;
    private float fit = 1f;
    private float popT;

    private void Awake()
    {
        panel = (RectTransform)transform;
        group = GetComponent<CanvasGroup>();
        if (group == null) group = gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
    }

    private void Update()
    {
        var parent = panel.parent as RectTransform;
        if (parent != null)
        {
            Rect pr = parent.rect;
            if (pr.width > 1f && pr.height > 1f &&
                (!inited || Mathf.Abs(pr.width - lastParent.width) > 0.5f || Mathf.Abs(pr.height - lastParent.height) > 0.5f))
            {
                inited = true;
                lastParent = pr;
                fit = Mathf.Min(1f, (pr.width - 30f) / design.x, (pr.height - 30f) / design.y);
                if (fit <= 0f) fit = 0.1f;
            }
        }
        popT += Time.unscaledDeltaTime;
        float k = Mathf.Clamp01(popT / 0.18f);
        float pop = Mathf.LerpUnclamped(0.94f, 1f, k) + Mathf.Sin(k * Mathf.PI) * 0.012f;
        panel.localScale = new Vector3(fit * pop, fit * pop, 1f);
        if (group != null) group.alpha = k;
    }
}

public class R1237MuteButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler,
    IPointerUpHandler, IPointerClickHandler
{
    public int channel;
    public int icon;
    public RectTransform visual;
    public Image glyph;
    public Image back;
    private bool muted;
    private bool hovered;
    private bool pressed;
    private float scale = 1f;
    private float bright;
    private Color baseColor = Color.white;

    public static R1237MuteButton Create(Transform parent, int channel, int icon, Vector2 pos)
    {
        var root = UiKit.CreateRect("Mute_" + channel, parent);
        root.anchoredPosition = pos;
        root.sizeDelta = new Vector2(52f, 52f);
        var hit = root.gameObject.AddComponent<Image>();
        hit.color = new Color(0f, 0f, 0f, 0f);
        hit.raycastTarget = true;
        var btn = root.gameObject.AddComponent<R1237MuteButton>();
        btn.channel = channel;
        btn.icon = icon;

        var vis = UiKit.CreateRect("Visual", root);
        vis.sizeDelta = new Vector2(44f, 44f);
        btn.visual = vis;
        var bg = UiKit.CreateRect("Back", vis);
        bg.sizeDelta = new Vector2(46f, 46f);
        btn.back = R5UiKit.AddImage(bg, R1237Art.Blob(), new Color(1f, 1f, 1f, 0.2f), false);
        var g = UiKit.CreateRect("Glyph", vis);
        g.sizeDelta = new Vector2(38f, 38f);
        btn.glyph = g.gameObject.AddComponent<Image>();
        btn.glyph.raycastTarget = false;
        btn.glyph.preserveAspect = true;
        btn.SetMuted(AudioManager.IsMuted(channel));
        return btn;
    }

    public void SetMuted(bool m)
    {
        muted = m;
        if (glyph != null) glyph.sprite = R1237Art.MuteIcon(icon, muted);
        baseColor = muted ? R5Colors.Coral : R5Colors.GlyphBlue;
        if (back != null) back.color = muted ? new Color(0.99f, 0.44f, 0.35f, 0.22f) : new Color(0.06f, 0.56f, 0.60f, 0.18f);
        ApplyColor(bright);
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        float target = pressed ? 0.88f : hovered ? 1.1f : 1f;
        scale = Mathf.MoveTowards(scale, target, dt * 9f);
        if (visual != null) visual.localScale = new Vector3(scale, scale, 1f);
        bright = Mathf.MoveTowards(bright, hovered && !pressed ? 1f : 0f, dt * 8f);
        ApplyColor(bright);
    }

    private void ApplyColor(float b)
    {
        if (glyph == null) return;
        Color c = Color.Lerp(baseColor, muted ? R5Colors.Coral : R5Colors.Teal, b * 0.8f);
        c = Color.Lerp(c, Color.white, b * 0.25f);
        c.a = 1f;
        glyph.color = c;
    }

    public void OnPointerEnter(PointerEventData eventData) { hovered = true; }
    public void OnPointerExit(PointerEventData eventData) { hovered = false; pressed = false; }
    public void OnPointerDown(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left) pressed = true;
    }
    public void OnPointerUp(PointerEventData eventData) { pressed = false; }
    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left) return;
        muted = !muted;
        AudioManager.SetMuted(channel, muted);
        AudioManager.PlaySfx("ui_click", 0.55f);
        SetMuted(muted);
    }
}

public class R1237DropletLayer : MonoBehaviour
{
    private const int PoolSize = 20;

    private class Drop
    {
        public RectTransform rt;
        public Image img;
        public Vector2 pos;
        public Vector2 vel;
        public float life;
        public float maxLife;
        public bool active;
    }

    private readonly List<Drop> pool = new List<Drop>();
    private RectTransform layer;
    private int cursor;

    public void Init(RectTransform maskRt)
    {
        layer = UiKit.CreateRect("Drops", maskRt);
        R1237Ui.Stretch(layer);
        Sprite sp = R1237Art.Droplet();
        for (int i = 0; i < PoolSize; i++)
        {
            var rt = UiKit.CreateRect("Drop" + i, layer);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sp;
            img.raycastTarget = false;
            img.color = new Color(1f, 1f, 1f, 0f);
            rt.gameObject.SetActive(false);
            pool.Add(new Drop { rt = rt, img = img });
        }
    }

    public void Spawn(int count, Vector3 worldPos, float speed)
    {
        if (layer == null || pool.Count == 0) return;
        Vector3 lp = layer.InverseTransformPoint(worldPos);
        float push = Mathf.Clamp(speed * 0.05f, 10f, 90f);
        for (int i = 0; i < count; i++)
        {
            Drop d = pool[cursor];
            cursor = (cursor + 1) % pool.Count;
            d.pos = new Vector2(lp.x + UnityEngine.Random.Range(-6f, 6f), lp.y + UnityEngine.Random.Range(-2f, 3f));
            d.vel = new Vector2(-UnityEngine.Random.Range(12f, 46f) - push * 0.4f, UnityEngine.Random.Range(6f, 44f));
            d.life = 0f;
            d.maxLife = UnityEngine.Random.Range(0.42f, 0.62f);
            float size = UnityEngine.Random.Range(8f, 15f);
            d.active = true;
            d.rt.sizeDelta = new Vector2(size, size);
            d.rt.anchoredPosition = d.pos;
            d.rt.localScale = Vector3.one;
            float c = UnityEngine.Random.value;
            Color col = c < 0.45f ? R5Colors.Teal : c < 0.75f ? R5Colors.MintLine : R5Colors.TealDark;
            col.a = 0.9f;
            d.img.color = col;
            d.rt.SetAsLastSibling();
            d.rt.gameObject.SetActive(true);
        }
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        if (dt <= 0f) return;
        for (int i = 0; i < pool.Count; i++)
        {
            Drop d = pool[i];
            if (!d.active) continue;
            d.life += dt;
            if (d.life >= d.maxLife)
            {
                d.active = false;
                d.rt.gameObject.SetActive(false);
                continue;
            }
            d.vel.y -= 1050f * dt;
            d.vel.x *= 1f - Mathf.Min(0.9f, 1.6f * dt);
            d.pos += d.vel * dt;
            float k = d.life / d.maxLife;
            float a = (1f - Mathf.Clamp01((k - 0.45f) / 0.55f)) * 0.9f;
            Color c = d.img.color;
            c.a = a;
            d.img.color = c;
            float s = 1f - 0.35f * k;
            d.rt.localScale = new Vector3(s, s, 1f);
            d.rt.anchoredPosition = d.pos;
        }
    }
}

public class R1237VolumeRow : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    private const float BarW = 470f;
    private const float TroughX = 75f;
    private const float TroughY = -10f;

    public int channel;
    private float value;
    private RectTransform trough;
    private Image water;
    private Image thumb;
    private TextMeshProUGUI valueLabel;
    private Material mat;
    private bool dragging;
    private float thumbScale = 1f;
    private float pendingDrops;
    private float lastTime;

    public static R1237VolumeRow Create(Transform parent, string label, int channel, float y, int icon)
    {
        var rootRt = UiKit.CreateRect(label + "_Row", parent);
        rootRt.sizeDelta = new Vector2(880f, 100f);
        rootRt.anchoredPosition = new Vector2(0f, y);
        var row = rootRt.gameObject.AddComponent<R1237VolumeRow>();
        row.channel = channel;
        row.value = Mathf.Clamp01(AudioManager.GetChannelVolume(channel));

        R1237MuteButton.Create(rootRt, channel, icon, new Vector2(-400f, 30f));
        R1237Ui.Label(rootRt, "Name", label, 30f, new Vector2(-275f, 30f), new Vector2(170f, 40f),
            R5Colors.DeepInk, TextAlignmentOptions.Left).enableWordWrapping = false;

        var tr = UiKit.CreateRect("Trough", rootRt);
        tr.anchoredPosition = new Vector2(TroughX, TroughY);
        tr.sizeDelta = new Vector2(BarW, 44f);
        row.trough = tr;

        var bgRt = UiKit.CreateRect("Glass", tr);
        bgRt.sizeDelta = new Vector2(BarW, 30f);
        var bgImg = R5UiKit.AddImage(bgRt, R1237Art.Trough(), new Color(0.92f, 0.99f, 1f, 0.60f), false);
        bgImg.type = Image.Type.Sliced;

        var wRt = UiKit.CreateRect("Water", tr);
        wRt.sizeDelta = new Vector2(BarW, 30f);
        row.water = wRt.gameObject.AddComponent<Image>();
        row.water.color = Color.white;
        row.water.raycastTarget = false;
        row.mat = R1237Art.NewWaterMaterial(BarW, 30f);
        if (row.mat != null) row.water.material = row.mat;
        else row.water.gameObject.SetActive(false);

        var th = UiKit.CreateRect("Thumb", tr);
        th.sizeDelta = new Vector2(40f, 40f);
        row.thumb = th.gameObject.AddComponent<Image>();
        row.thumb.sprite = R1237Art.Thumb();
        row.thumb.preserveAspect = true;
        row.thumb.raycastTarget = false;
        row.thumb.color = Color.white;

        var hitRt = UiKit.CreateRect("Hit", tr);
        hitRt.sizeDelta = new Vector2(BarW, 44f);
        var hitImg = hitRt.gameObject.AddComponent<Image>();
        hitImg.color = new Color(0f, 0f, 0f, 0f);
        hitImg.raycastTarget = true;

        row.valueLabel = R1237Ui.Label(rootRt, "Value", "", 26f, new Vector2(392f, TroughY), new Vector2(84f, 36f),
            R5Colors.InkSoft, TextAlignmentOptions.Right);
        row.valueLabel.enableWordWrapping = false;

        var maskRt = UiKit.CreateRect("DropletsMask", rootRt);
        maskRt.anchoredPosition = new Vector2(0f, -22f);
        maskRt.sizeDelta = new Vector2(880f, 56f);
        maskRt.gameObject.AddComponent<RectMask2D>();
        row.droplets = maskRt.gameObject.AddComponent<R1237DropletLayer>();
        row.droplets.Init(maskRt);

        row.Refresh();
        return row;
    }

    private R1237DropletLayer droplets;

    private void Refresh()
    {
        value = Mathf.Clamp01(value);
        if (mat != null) mat.SetFloat("_Fill", value);
        if (thumb != null) thumb.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(-BarW * 0.5f, BarW * 0.5f, value), 0f);
        if (valueLabel != null) valueLabel.text = Mathf.RoundToInt(value * 100f) + "%";
    }

    private void Update()
    {
        if (thumb == null) return;
        thumbScale = Mathf.MoveTowards(thumbScale, dragging ? 1.14f : 1f, Time.unscaledDeltaTime * 8f);
        thumb.rectTransform.localScale = new Vector3(thumbScale, thumbScale, 1f);
    }

    private void OnDestroy()
    {
        if (mat != null) Destroy(mat);
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        dragging = true;
        lastTime = Time.unscaledTime;
        ApplyPointer(eventData);
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (!dragging) dragging = true;
        ApplyPointer(eventData);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        dragging = false;
    }

    private void OnDisable()
    {
        dragging = false;
        thumbScale = 1f;
        pendingDrops = 0f;
    }

    private void ApplyPointer(PointerEventData eventData)
    {
        if (trough == null) return;
        Vector2 lp;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(trough, eventData.position,
                eventData.pressEventCamera, out lp)) return;
        float half = trough.rect.width * 0.5f;
        float nv = Mathf.Clamp01((lp.x + half) / Mathf.Max(1f, half * 2f));
        float old = value;
        float now = Time.unscaledTime;
        float dt = Mathf.Max(1f / 120f, now - lastTime);
        float oldX = Mathf.Lerp(-half, half, old);
        float newX = Mathf.Lerp(-half, half, nv);
        float speed = Mathf.Abs(newX - oldX) / dt;
        if (nv < old - 0.0004f && old > 0.0005f)
        {
            float drop = old - nv;
            float amount = Mathf.Min(drop * BarW * 0.05f, 4f) + Mathf.Clamp01(speed / 800f) * 1.2f;
            pendingDrops += amount;
            int spawn = 0;
            while (pendingDrops >= 1f && spawn < 4)
            {
                pendingDrops -= 1f;
                spawn++;
            }
            if (pendingDrops > 5f) pendingDrops = 5f;
            if (spawn > 0 && droplets != null)
                droplets.Spawn(spawn, trough.TransformPoint(new Vector3(newX, -6f, 0f)), speed);
        }
        else if (nv >= old)
        {
            pendingDrops = 0f;
        }
        lastTime = now;
        value = nv;
        Refresh();
        AudioManager.SetChannelVolume(channel, value);
    }
}
