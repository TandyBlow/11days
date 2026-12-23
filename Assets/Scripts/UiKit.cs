// UiKit.cs
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>运行时 UI 小工具，统一项目里的奶油色面板与手写字体。</summary>
public static class UiKit
{
    public static readonly Color Ink = new Color(0.29f, 0.23f, 0.18f, 1f);
    public static readonly Color Cream = new Color(0.973f, 0.945f, 0.886f, 1f);
    public static readonly Color Teal = new Color(0.184f, 0.706f, 0.659f, 1f);
    public static readonly Color Shadow = new Color(0.16f, 0.12f, 0.09f, 0.28f);

    private static Sprite panelSprite;
    private static Sprite buttonSprite;
    private static Sprite dotSprite;
    private static TMP_FontAsset font;
    private static Sprite insetSprite;

    public static TMP_FontAsset Font
    {
        get
        {
            if (font == null) font = Resources.Load<TMP_FontAsset>("MaoKenZhuYuanTi-MaokenZhuyuanTi-2 SDF");
            return font;
        }
    }

    public static Sprite PanelSprite
    {
        get
        {
            if (panelSprite == null)
            {
                // 所有临时面板统一和纸 9-slice；缺失时才退回运行时圆角
                panelSprite = Resources.Load<Sprite>("UI19/a_panel_thin_9s");
                if (panelSprite == null) panelSprite = MenuSpriteFactory.CreateRoundedRect(28, 2, 1f, 1f);
            }
            return panelSprite;
        }
    }

    public static Sprite InsetSprite
    {
        get
        {
            if (insetSprite == null) insetSprite = MenuSpriteFactory.CreateRoundedRect(14, 2, 0.18f, 0.35f);
            return insetSprite;
        }
    }

    public static Sprite ButtonSprite
    {
        get
        {
            if (buttonSprite == null)
                buttonSprite = Resources.Load<Sprite>("UI/ui_button");
            if (buttonSprite == null)
            {
                // Resources 里没有就直接用圆角矩形兜底
                buttonSprite = MenuSpriteFactory.CreateRoundedRect(20, 3, 1f, 1f);
            }
            return buttonSprite;
        }
    }

    public static Sprite DotSprite
    {
        get
        {
            if (dotSprite == null) dotSprite = MenuSpriteFactory.CreateSoftDot(24);
            return dotSprite;
        }
    }

    public static RectTransform CreateRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        return rt;
    }

    public static Image AddImage(RectTransform rt, Sprite sprite, Color color, bool raycast = false)
    {
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.type = sprite != null && sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
        img.raycastTarget = raycast;
        return img;
    }

    /// 奶油色圆角面板，带一层柔和投影。
    public static RectTransform CreatePanel(Transform parent, string name, Vector2 size, Color? color = null)
    {
        var shadow = CreateRect(name + "_Shadow", parent);
        shadow.sizeDelta = size + new Vector2(10f, 14f);
        shadow.anchoredPosition = new Vector2(0f, -7f);
        AddImage(shadow, PanelSprite, Shadow);

        var panel = CreateRect(name, parent);
        panel.sizeDelta = size;
        AddImage(panel, PanelSprite, color ?? Cream, true);

        var border = CreateRect(name + "_Border", panel);
        border.sizeDelta = new Vector2(size.x - 10f, size.y - 10f);
        var bimg = AddImage(border, InsetSprite, new Color(1f, 1f, 1f, 0.35f));
        bimg.raycastTarget = false;
        textCache.Clear();
        return panel;
    }

    private static readonly System.Collections.Generic.Dictionary<RectTransform, TextMeshProUGUI> textCache =
        new System.Collections.Generic.Dictionary<RectTransform, TextMeshProUGUI>();

    public static TextMeshProUGUI CreateText(Transform parent, string name, string content, float size,
        Vector2 position, Vector2 rectSize, Color? color = null, TextAlignmentOptions align = TextAlignmentOptions.Center)
    {
        var rt = CreateRect(name, parent);
        rt.anchoredPosition = position;
        rt.sizeDelta = rectSize;
        var text = rt.gameObject.AddComponent<TextMeshProUGUI>();
        text.text = content;
        text.fontSize = size;
        text.color = color ?? Ink;
        text.alignment = align;
        text.raycastTarget = false;
        text.enableWordWrapping = true;
        text.lineSpacing = 8f;
        if (Font != null) text.font = Font;
        return text;
    }

    public static Button CreateButton(Transform parent, string label, Vector2 size, Vector2 position,
        Action onClick, float fontSize = 36f)
    {
        var rt = CreateRect(label + "_Button", parent);
        rt.sizeDelta = size;
        rt.anchoredPosition = position;
        var img = AddImage(rt, ButtonSprite, Color.white, true);
        img.type = Image.Type.Sliced;

        var button = rt.gameObject.AddComponent<Button>();
        button.targetGraphic = img;
        var colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1f, 0.98f, 0.9f);
        colors.pressedColor = new Color(0.9f, 0.86f, 0.76f);
        colors.disabledColor = new Color(1f, 1f, 1f, 0.4f);
        colors.fadeDuration = 0.08f;
        button.colors = colors;
        if (onClick != null) button.onClick.AddListener(() => onClick());
        rt.gameObject.AddComponent<UiSound>();
        if (rt.GetComponent<MenuButtonFeedback>() == null) rt.gameObject.AddComponent<MenuButtonFeedback>();

        var text = CreateText(rt, "Label", label, fontSize, Vector2.zero, size - new Vector2(24f, 8f), Ink);
        text.fontStyle = FontStyles.Normal;
        return button;
    }

    public static Slider CreateSlider(Transform parent, string label, float value, Vector2 position,
        Action<float> onChanged, float width = 420f)
    {
        var rt = CreateRect(label + "_SliderRoot", parent);
        rt.sizeDelta = new Vector2(width, 64f);
        rt.anchoredPosition = position;

        var title = CreateText(rt, "Title", label, 30f, new Vector2(-width * 0.5f + 60f, 22f),
            new Vector2(220f, 40f), Ink, TextAlignmentOptions.Left);
        title.enableWordWrapping = false;

        var valueText = CreateText(rt, "Value", Mathf.RoundToInt(value * 100f) + "%", 28f,
            new Vector2(width * 0.5f - 40f, 22f), new Vector2(100f, 40f), Ink, TextAlignmentOptions.Right);

        var sliderRt = CreateRect(label + "_Slider", rt);
        sliderRt.anchoredPosition = new Vector2(0f, -18f);
        sliderRt.sizeDelta = new Vector2(width, 44f);
        // 整条轨道都可点按拖动，不再只有小滑块能命中
        var trackHit = sliderRt.gameObject.AddComponent<Image>();
        trackHit.color = new Color(0f, 0f, 0f, 0f);
        trackHit.raycastTarget = true;

        var bg = CreateRect("Background", sliderRt);
        bg.sizeDelta = new Vector2(width, 12f);
        bg.anchoredPosition = Vector2.zero;
        AddImage(bg, MenuSpriteFactory.CreateRoundedRect(8, 1, 0.8f, 1f), new Color(0.34f, 0.29f, 0.24f, 0.25f));

        var fillArea = CreateRect("Fill Area", sliderRt);
        fillArea.sizeDelta = new Vector2(width - 16f, 12f);
        fillArea.anchoredPosition = Vector2.zero;
        var fill = CreateRect("Fill", fillArea);
        fill.sizeDelta = new Vector2(0f, 12f);
        var fillImg = AddImage(fill, MenuSpriteFactory.CreateRoundedRect(8, 1, 1f, 1f), Teal);

        var handleArea = CreateRect("Handle Slide Area", sliderRt);
        handleArea.sizeDelta = new Vector2(width - 16f, 40f);
        var handle = CreateRect("Handle", handleArea);
        handle.sizeDelta = new Vector2(36f, 36f);
        var handleImg = AddImage(handle, DotSprite, new Color(0.13f, 0.36f, 0.34f, 1f), true);

        var slider = sliderRt.gameObject.AddComponent<Slider>();
        slider.fillRect = fill;
        slider.handleRect = handle;
        slider.targetGraphic = handleImg;
        slider.direction = Slider.Direction.LeftToRight;
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.value = value;
        slider.onValueChanged.AddListener(v =>
        {
            valueText.text = Mathf.RoundToInt(v * 100f) + "%";
            onChanged?.Invoke(v);
        });

        // fill 的宽度由 Slider 接管
        fillImg.type = Image.Type.Sliced;
        return slider;
    }

    public static void DestroyChildren(Transform parent)
    {
        for (int i = parent.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(parent.GetChild(i).gameObject);
    }
}
