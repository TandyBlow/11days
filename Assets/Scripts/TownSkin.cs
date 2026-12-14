// TownSkin.cs
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

/// <summary>城镇 HUD 共用的海玻璃视觉：深蓝半透明、青色边光、浅色文字。</summary>
public static class TownSkin
{
    public static readonly Color Text = new Color(0.92f, 0.98f, 1f, 1f);
    public static readonly Color Muted = new Color(0.68f, 0.84f, 0.94f, 0.88f);
    public static readonly Color Accent = new Color(0.62f, 0.93f, 1f, 1f);
    public static readonly Color Warm = new Color(1f, 0.84f, 0.56f, 1f);
    public static readonly Color Good = new Color(0.55f, 0.95f, 0.74f, 1f);
    public static readonly Color Bad = new Color(1f, 0.62f, 0.54f, 1f);
    public static readonly Color CardBg = new Color(0.05f, 0.11f, 0.17f, 0.94f);

    private static Sprite panel, pill, card, tabOn, tabOff, button, primary, warm, danger, hint;

    private static Sprite Load(string name, Vector4 border)
    {
        Texture2D tex = Resources.Load<Texture2D>("UI/Town/" + name);
        if (tex == null) return null;
        return Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0,
            SpriteMeshType.FullRect, border);
    }

    public static Sprite Panel => panel != null ? panel : panel = Load("panel", new Vector4(34, 34, 34, 34));
    public static Sprite Pill => pill != null ? pill : pill = Load("pill", new Vector4(26, 26, 26, 26));
    public static Sprite Card => card != null ? card : card = Load("card", new Vector4(26, 26, 26, 26));
    public static Sprite TabOn => tabOn != null ? tabOn : tabOn = Load("tab_on", new Vector4(24, 24, 24, 24));
    public static Sprite TabOff => tabOff != null ? tabOff : tabOff = Load("tab_off", new Vector4(24, 24, 24, 24));
    public static Sprite ButtonSprite => button != null ? button : button = Load("btn", new Vector4(24, 24, 24, 24));
    public static Sprite PrimarySprite => primary != null ? primary : primary = Load("btn_primary", new Vector4(26, 26, 26, 26));
    public static Sprite WarmSprite => warm != null ? warm : warm = Load("btn_warm", new Vector4(26, 26, 26, 26));
    public static Sprite DangerSprite => danger != null ? danger : danger = Load("btn_danger", new Vector4(24, 24, 24, 24));
    public static Sprite HintSprite => hint != null ? hint : hint = Load("hint", new Vector4(16, 16, 16, 16));

    private static TMP_FontAsset headingFont;

    public static TMP_FontAsset HeadingFont
    {
        get
        {
            if (headingFont != null) return headingFont;
            Font font = Resources.Load<Font>("Waterline/Fonts/NotoSerifCJKsc-Light");
            if (font != null)
            {
                headingFont = TMP_FontAsset.CreateFontAsset(font, 96, 8, GlyphRenderMode.SDFAA,
                    2048, 2048, AtlasPopulationMode.Dynamic, true);
                if (headingFont != null) headingFont.name = "TownSerif SDF";
            }
            if (headingFont == null) headingFont = UiKit.Font;
            return headingFont;
        }
    }

    public static TextMeshProUGUI MakeText(Transform parent, string name, string text, float size,
        Vector2 anchored, Vector2 sizeDelta, Color color, TextAlignmentOptions align = TextAlignmentOptions.Left,
        bool heading = true)
    {
        TextMeshProUGUI t = UiKit.CreateText(parent, name, text, size, anchored, sizeDelta, color, align);
        TMP_FontAsset font = heading ? HeadingFont : UiKit.Font;
        if (font != null) t.font = font;
        t.raycastTarget = false;
        return t;
    }

    public static Image Style(Image img, Sprite sprite, bool sliced = true)
    {
        if (img == null) return null;
        if (sprite != null)
        {
            img.sprite = sprite;
            img.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
        }
        img.color = Color.white;
        return img;
    }

    public static Button MakeButton(Transform parent, string name, string label, Vector2 size, Vector2 anchored,
        UnityAction onClick, Sprite sprite = null, int fontSize = 26)
    {
        RectTransform rt = UiKit.CreateRect(name, parent);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = anchored;
        Image img = UiKit.AddImage(rt, sprite != null ? sprite : ButtonSprite, Color.white, true);
        img.type = Image.Type.Sliced;
        Button btn = rt.gameObject.AddComponent<Button>();
        btn.targetGraphic = img;
        ColorBlock colors = btn.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.12f, 1.16f, 1.2f, 1f);
        colors.pressedColor = new Color(0.84f, 0.92f, 1f, 1f);
        colors.disabledColor = new Color(0.62f, 0.62f, 0.62f, 0.55f);
        colors.fadeDuration = 0.08f;
        btn.colors = colors;
        if (rt.GetComponent<UiSound>() == null) rt.gameObject.AddComponent<UiSound>();
        TextMeshProUGUI text = MakeText(rt, "Label", label, fontSize, Vector2.zero,
            new Vector2(size.x - 16f, size.y - 8f), Text, TextAlignmentOptions.Center, true);
        text.enableWordWrapping = false;
        if (onClick != null) btn.onClick.AddListener(onClick);
        return btn;
    }

    public static void SetButtonLabel(Button btn, string label)
    {
        if (btn == null) return;
        TextMeshProUGUI text = btn.GetComponentInChildren<TextMeshProUGUI>(true);
        if (text != null) text.text = label;
    }

    public static void SetButtonSprite(Button btn, Sprite sprite)
    {
        if (btn == null) return;
        Image img = btn.GetComponent<Image>();
        if (img != null && sprite != null)
        {
            img.sprite = sprite;
            img.type = Image.Type.Sliced;
            img.color = Color.white;
        }
    }
}
