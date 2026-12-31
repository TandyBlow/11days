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

    public const float Rim = 5.5f;
    public const float KnobInset = 20f;

    public static Material NewWaterMaterial(float width, float height)
    {
        Shader sh = WaterShader;
        if (sh == null) return null;
        var mat = new Material(sh);
        mat.SetVector("_Size", new Vector4(width, height, 0f, 0f));
        mat.SetFloat("_Rim", Rim);
        mat.SetFloat("_EdgeInset", Mathf.Max(0f, KnobInset - Rim));
        mat.SetFloat("_Radius", Mathf.Max(0f, height * 0.5f - Rim));
        mat.SetColor("_ColA", R5Colors.Hex("0A8F9A"));
        mat.SetColor("_ColB", R5Colors.Hex("075A66"));
        mat.SetColor("_ColC", R5Colors.MintLine);
        mat.SetFloat("_Speed", 0.35f);
        mat.SetFloat("_Fill", 0f);
        mat.SetFloat("_TimeU", 0f);
        return mat;
    }

    private static Sprite Formal(string name)
    {
        string key = "r1241_" + name;
        Sprite sp;
        if (cache.TryGetValue(key, out sp) && sp != null) return sp;
        sp = Resources.Load<Sprite>("R1241/UI/" + name);
        cache[key] = sp;
        return sp;
    }

    public static Sprite SettingsPanel() { return Formal("settings_panel"); }
    public static Sprite SettingsTrack() { return Formal("settings_track"); }
    public static Sprite SettingsKnob() { return Formal("settings_knob"); }
    public static Sprite SettingsPrimary() { return Formal("settings_primary"); }
    public static Sprite SettingsSecondary() { return Formal("settings_secondary"); }

    private static Sprite waterWhite;
    // 水体着色器用 UV 归一化，需 0..1 整图 UV 的空白精灵
    public static Sprite WaterWhite()
    {
        if (waterWhite != null) return waterWhite;
        Texture2D t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        Color32[] px = { new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255) };
        t.SetPixels32(px);
        t.Apply(false, false);
        t.hideFlags = HideFlags.HideAndDontSave;
        waterWhite = Sprite.Create(t, new Rect(0f, 0f, 2f, 2f), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        waterWhite.hideFlags = HideFlags.HideAndDontSave;
        return waterWhite;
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

    public static Image SpriteImage(RectTransform rt, Sprite sp, float displayHeight, bool raycast = false)
    {
        var img = R5UiKit.AddImage(rt, sp, Color.white, raycast);
        if (sp != null && sp.border.sqrMagnitude > 0f)
        {
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = 1f / Mathf.Max(0.01f, displayHeight / sp.rect.height);
        }
        else
        {
            img.type = Image.Type.Simple;
        }
        return img;
    }

    public static Button BubbleButton(Transform parent, string label, Vector2 pos, Vector2 size, bool primary,
        Action onClick, float fontSize = 30f)
    {
        var root = UiKit.CreateRect(label + "_Btn", parent);
        root.anchoredPosition = pos;
        root.sizeDelta = size;
        Sprite sp = primary ? R1237Art.SettingsPrimary() : R1237Art.SettingsSecondary();
        Image bg = SpriteImage(root, sp, size.y, true);
        if (sp == null) bg.color = primary ? R5Colors.TealDark : R5Colors.PaperShade;

        var btn = root.gameObject.AddComponent<Button>();
        btn.targetGraphic = bg;
        btn.transition = Selectable.Transition.ColorTint;
        ColorBlock colors = btn.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1f, 1f, 1f, 0.93f);
        colors.pressedColor = new Color(0.80f, 0.86f, 0.90f, 1f);
        colors.selectedColor = Color.white;
        colors.disabledColor = new Color(0.62f, 0.62f, 0.62f, 0.5f);
        colors.fadeDuration = 0.06f;
        btn.colors = colors;

        var txt = R5UiKit.Text(root, "Label", label, fontSize, primary ? R5Colors.Paper : R5Colors.DeepInk,
            TextAlignmentOptions.Center, false, true);
        Stretch(txt.rectTransform);
        txt.enableWordWrapping = false;
        txt.enableAutoSizing = true;
        txt.fontSizeMin = fontSize * 0.72f;
        txt.fontSizeMax = fontSize;

        btn.onClick.AddListener(() =>
        {
            AudioManager.PlaySfx("ui_click", 0.7f);
            onClick?.Invoke();
        });
        return btn;
    }

    public static Button ToggleRow(Transform parent, string labelPrefix, float y, Func<bool> get, Action<bool> set)
    {
        var root = UiKit.CreateRect(labelPrefix + "_Toggle", parent);
        root.anchoredPosition = new Vector2(0f, y);
        root.sizeDelta = new Vector2(720f, 58f);
        var hit = root.gameObject.AddComponent<Image>();
        hit.color = new Color(0f, 0f, 0f, 0f);
        hit.raycastTarget = true;
        var btn = root.gameObject.AddComponent<Button>();
        btn.targetGraphic = hit;
        btn.transition = Selectable.Transition.None;

        var label = R5UiKit.Text(root, "Label", "", 26f, R5Colors.DeepInk, TextAlignmentOptions.Left, false, true);
        label.rectTransform.anchoredPosition = new Vector2(-187f, 0f);
        label.rectTransform.sizeDelta = new Vector2(230f, 40f);
        label.enableWordWrapping = false;
        label.enableAutoSizing = true;
        label.fontSizeMin = 18f;
        label.fontSizeMax = 26f;

        var track = UiKit.CreateRect("ToggleTrack", root);
        track.anchoredPosition = new Vector2(170f, 0f);
        track.sizeDelta = new Vector2(130f, 44f);
        SpriteImage(track, R1237Art.SettingsTrack(), 44f, false);

        var knob = UiKit.CreateRect("ToggleKnob", track);
        knob.sizeDelta = new Vector2(58f, 58f);
        Image knobImg = R5UiKit.AddImage(knob, R1237Art.SettingsKnob(), Color.white, false);
        knobImg.type = Image.Type.Simple;
        knobImg.preserveAspect = true;

        Action refresh = () =>
        {
            bool on = get != null && get();
            label.text = labelPrefix + (on ? "开" : "关");
            knob.anchoredPosition = new Vector2(on ? 36f : -36f, 0f);
        };
        btn.onClick.AddListener(() =>
        {
            bool next = !(get != null && get());
            if (set != null) set(next);
            refresh();
            AudioManager.PlaySfx("ui_click", 0.7f);
        });
        refresh();
        return btn;
    }
}

public class R1237FitPanel : MonoBehaviour
{
    public Vector2 design = new Vector2(940f, 740f);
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
        root.sizeDelta = new Vector2(56f, 56f);
        var hit = root.gameObject.AddComponent<Image>();
        hit.color = new Color(0f, 0f, 0f, 0f);
        hit.raycastTarget = true;
        var btn = root.gameObject.AddComponent<R1237MuteButton>();
        btn.channel = channel;
        btn.icon = icon;

        var vis = UiKit.CreateRect("Visual", root);
        vis.sizeDelta = new Vector2(46f, 46f);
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
    private const int PoolSize = 24;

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
        layer = maskRt;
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
        int strands = Mathf.Clamp(count, 1, 3);
        for (int i = 0; i < count; i++)
        {
            Drop d = pool[cursor];
            cursor = (cursor + 1) % pool.Count;
            int lane = i % strands;
            // 左移分股：同次生成的水滴分到不同股道
            d.pos = new Vector2(lp.x - lane * 7f + UnityEngine.Random.Range(-4f, 4f),
                lp.y + lane * 5f + UnityEngine.Random.Range(-2f, 2f));
            d.vel = new Vector2(-UnityEngine.Random.Range(16f, 42f) - push * (0.30f + lane * 0.20f),
                UnityEngine.Random.Range(10f, 34f) + lane * 8f);
            d.life = 0f;
            d.maxLife = UnityEngine.Random.Range(0.42f, 0.66f);
            float size = UnityEngine.Random.Range(8f, 14f);
            d.active = true;
            d.rt.sizeDelta = new Vector2(size, size);
            d.rt.anchoredPosition = d.pos;
            d.rt.localScale = Vector3.one;
            float c = UnityEngine.Random.value;
            Color col = c < 0.45f ? R5Colors.Teal : c < 0.75f ? R5Colors.MintLine : R5Colors.TealDark;
            col.a = 0.92f;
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
            d.vel.y -= 950f * dt;
            d.vel.x *= 1f - Mathf.Min(0.9f, 1.4f * dt);
            d.pos += d.vel * dt;
            float k = d.life / d.maxLife;
            float a = (1f - Mathf.Clamp01((k - 0.45f) / 0.55f)) * 0.92f;
            Color c = d.img.color;
            c.a = a;
            d.img.color = c;
            float s = 1f - 0.32f * k;
            d.rt.localScale = new Vector3(s, s, 1f);
            d.rt.anchoredPosition = d.pos;
        }
    }
}

public class R1237VolumeRow : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    public const float RowWidth = 720f;
    public const float RowHeight = 80f;
    public const float TrackW = 430f;
    public const float TrackH = 54f;
    public const float TrackX = 42f;
    public const float KnobSize = 70f;
    private const float MuteX = -330f;
    private const float NameX = -250f;
    private const float ValueX = 318f;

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
    private R1237DropletLayer droplets;

    public static R1237VolumeRow Create(Transform parent, string label, int channel, float y, int icon)
    {
        var rootRt = UiKit.CreateRect(label + "_Row", parent);
        rootRt.sizeDelta = new Vector2(RowWidth, RowHeight);
        rootRt.anchoredPosition = new Vector2(0f, y);
        var row = rootRt.gameObject.AddComponent<R1237VolumeRow>();
        row.channel = channel;
        row.value = Mathf.Clamp01(AudioManager.GetChannelVolume(channel));

        R1237MuteButton.Create(rootRt, channel, icon, new Vector2(MuteX, 0f));
        var nameLabel = R1237Ui.Label(rootRt, "Name", label, 26f, new Vector2(NameX, 0f), new Vector2(100f, 38f),
            R5Colors.DeepInk, TextAlignmentOptions.Left);
        nameLabel.enableWordWrapping = false;
        nameLabel.enableAutoSizing = true;
        nameLabel.fontSizeMin = 18f;
        nameLabel.fontSizeMax = 26f;

        var tr = UiKit.CreateRect("Trough", rootRt);
        tr.anchoredPosition = new Vector2(TrackX, 0f);
        tr.sizeDelta = new Vector2(TrackW, TrackH);
        row.trough = tr;

        var trackRt = UiKit.CreateRect("Track", tr);
        trackRt.sizeDelta = new Vector2(TrackW, TrackH);
        R1237Ui.SpriteImage(trackRt, R1237Art.SettingsTrack(), TrackH, false);

        var wRt = UiKit.CreateRect("Water", tr);
        wRt.sizeDelta = new Vector2(TrackW, TrackH);
        row.water = wRt.gameObject.AddComponent<Image>();
        row.water.sprite = R1237Art.WaterWhite();
        row.water.type = Image.Type.Simple;
        row.water.color = Color.white;
        row.water.raycastTarget = false;
        row.mat = R1237Art.NewWaterMaterial(TrackW, TrackH);
        if (row.mat != null) row.water.material = row.mat;
        else row.water.gameObject.SetActive(false);

        var th = UiKit.CreateRect("Knob", tr);
        th.sizeDelta = new Vector2(KnobSize, KnobSize);
        row.thumb = R5UiKit.AddImage(th, R1237Art.SettingsKnob(), Color.white, false);
        row.thumb.type = Image.Type.Simple;
        row.thumb.preserveAspect = true;

        var hitRt = UiKit.CreateRect("Hit", tr);
        hitRt.sizeDelta = new Vector2(TrackW + 40f, RowHeight);
        var hitImg = hitRt.gameObject.AddComponent<Image>();
        hitImg.color = new Color(0f, 0f, 0f, 0f);
        hitImg.raycastTarget = true;

        row.valueLabel = R1237Ui.Label(rootRt, "Value", "", 26f, new Vector2(ValueX, 0f), new Vector2(84f, 36f),
            R5Colors.DeepInk, TextAlignmentOptions.Right);
        row.valueLabel.enableWordWrapping = false;
        row.valueLabel.enableAutoSizing = true;
        row.valueLabel.fontSizeMin = 18f;
        row.valueLabel.fontSizeMax = 26f;

        var maskRt = UiKit.CreateRect("DropletsMask", rootRt);
        maskRt.anchoredPosition = new Vector2(TrackX, -22f);
        maskRt.sizeDelta = new Vector2(TrackW, 50f);
        maskRt.gameObject.AddComponent<RectMask2D>();
        row.droplets = maskRt.gameObject.AddComponent<R1237DropletLayer>();
        row.droplets.Init(maskRt);

        row.Refresh();
        return row;
    }

    private void Refresh()
    {
        value = Mathf.Clamp01(value);
        if (mat != null) mat.SetFloat("_Fill", value);
        if (thumb != null)
        {
            float half = trough != null && trough.rect.width > 1f ? trough.rect.width * 0.5f : TrackW * 0.5f;
            float inset = Mathf.Min(R1237Art.KnobInset, half);
            thumb.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(-half + inset, half - inset, value), 0f);
        }
        if (valueLabel != null) valueLabel.text = Mathf.RoundToInt(value * 100f) + "%";
    }

    private void Update()
    {
        if (mat != null) mat.SetFloat("_TimeU", Time.unscaledTime);
        if (thumb == null) return;
        thumbScale = Mathf.MoveTowards(thumbScale, dragging ? 1.06f : 1f, Time.unscaledDeltaTime * 8f);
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
            float amount = Mathf.Min(drop * TrackW * 0.05f, 4f) + Mathf.Clamp01(speed / 800f) * 1.4f;
            pendingDrops += amount;
            int spawn = 0;
            while (pendingDrops >= 1f && spawn < 4)
            {
                pendingDrops -= 1f;
                spawn++;
            }
            if (pendingDrops > 5f) pendingDrops = 5f;
            if (spawn > 0 && droplets != null)
            {
                float knobX = Mathf.Lerp(-half + R1237Art.KnobInset, half - R1237Art.KnobInset, nv);
                droplets.Spawn(spawn, trough.TransformPoint(new Vector3(knobX, -16f, 0f)), speed);
            }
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
