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
        UiTheme19.Theme19 t = UiTheme19.Active;
        var bg = panel.GetComponent<Image>();
        if (bg != null)
        {
            bg.sprite = t.Panel;
            bg.type = Image.Type.Sliced;
            bg.color = Color.white;
        }
        Transform border = panel.Find(panel.name + "_Border");
        if (border != null) border.gameObject.SetActive(false);

        foreach (Button b in panel.GetComponentsInChildren<Button>(true)) StyleButton(b, t);
        foreach (Slider s in panel.GetComponentsInChildren<Slider>(true)) StyleSlider(s, t);
        foreach (TMP_Text text in panel.GetComponentsInChildren<TMP_Text>(true)) text.color = t.Ink;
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
