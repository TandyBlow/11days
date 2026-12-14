// WashiSkin19.cs
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Round 20: one paper/wood skin for pause, settings, help and main menu.</summary>
public static class WashiSkin19
{
    public static void ApplyPanel(RectTransform panel)
    {
        if (panel == null) return;
        var bg = panel.GetComponent<Image>();
        if (bg != null)
        {
            bg.sprite = TownSkin.Panel;
            bg.type = Image.Type.Sliced;
            bg.color = Color.white;
        }
        Transform border = panel.Find(panel.name + "_Border");
        if (border != null) border.gameObject.SetActive(false);

        foreach (Button b in panel.GetComponentsInChildren<Button>(true))
        {
            var img = b.GetComponent<Image>();
            if (img != null)
            {
                img.sprite = TownSkin.ButtonSprite;
                img.type = Image.Type.Sliced;
                img.color = Color.white;
                img.pixelsPerUnitMultiplier = 1f;
            }
            var colors = b.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.12f, 1.16f, 1.2f, 1f);
            colors.pressedColor = new Color(0.84f, 0.92f, 1f, 1f);
            colors.disabledColor = new Color(0.62f, 0.62f, 0.62f, 0.55f);
            colors.fadeDuration = 0.08f;
            b.colors = colors;
            foreach (TMP_Text label in b.GetComponentsInChildren<TMP_Text>(true))
            {
                label.color = TownSkin.Text;
                label.font = TownSkin.HeadingFont;
            }
        }
        foreach (Slider s in panel.GetComponentsInChildren<Slider>(true))
        {
            if (s.fillRect != null)
            {
                var fill = s.fillRect.GetComponent<Image>();
                if (fill != null) fill.color = TownSkin.Accent;
            }
            if (s.handleRect != null)
            {
                var handle = s.handleRect.GetComponent<Image>();
                if (handle != null) handle.color = Color.white;
            }
            Transform sbg = s.transform.Find("Background");
            if (sbg != null)
            {
                var img = sbg.GetComponent<Image>();
                if (img != null) img.color = new Color(0.62f, 0.88f, 1f, 0.28f);
            }
        }
        foreach (TMP_Text text in panel.GetComponentsInChildren<TMP_Text>(true))
        {
            if (text.GetComponentInParent<Button>(true) != null) continue;
            text.font = TownSkin.HeadingFont;
            text.color = text.name == "Info" || text.name == "Hint" ? TownSkin.Muted : TownSkin.Text;
        }
    }

    public static void ApplyMenu(Canvas canvas)
    {
        if (canvas == null) return;
        UiTheme19.Theme19 t = UiTheme19.Active;
        foreach (Button b in canvas.GetComponentsInChildren<Button>(true)) StyleButton(b, t);
    }

    public static void StyleButton(Button button, UiTheme19.Theme19 theme = null)
    {
        if (button == null) return;
        theme = theme ?? UiTheme19.Active;
        var img = button.GetComponent<Image>();
        if (img != null)
        {
            img.sprite = theme.Button;
            img.type = Image.Type.Sliced;
            img.color = Color.white;
            img.pixelsPerUnitMultiplier = 1f;
        }
        var colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1f, 0.965f, 0.88f);
        colors.pressedColor = new Color(0.9f, 0.835f, 0.72f);
        colors.disabledColor = new Color(1f, 1f, 1f, 0.42f);
        colors.fadeDuration = 0.08f;
        button.colors = colors;
        foreach (TMP_Text label in button.GetComponentsInChildren<TMP_Text>(true))
            label.color = theme.Ink;
    }

    private static void StyleSlider(Slider slider, UiTheme19.Theme19 theme)
    {
        if (slider.fillRect != null)
        {
            var fill = slider.fillRect.GetComponent<Image>();
            if (fill != null) fill.color = theme.Accent;
        }
        if (slider.handleRect != null)
        {
            var handle = slider.handleRect.GetComponent<Image>();
            if (handle != null) handle.color = new Color(0.33f, 0.22f, 0.15f, 1f);
        }
        Transform bg = slider.transform.Find("Background");
        if (bg != null)
        {
            var img = bg.GetComponent<Image>();
            if (img != null) img.color = new Color(0.34f, 0.26f, 0.18f, 0.22f);
        }
    }
}
