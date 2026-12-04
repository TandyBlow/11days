// BuildMenuSkin19.cs
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>建造菜单的三套主题排布：竖排木牌、绘本大卡、玻璃横条。</summary>
public static class BuildMenuSkin19
{
    public static void Apply(BuildMenuUI menu)
    {
        if (menu == null || menu.PanelRect == null) return;
        UiTheme19.Theme19 t = UiTheme19.Active;
        RectTransform panel = menu.PanelRect;
        panel.anchorMin = panel.anchorMax = new Vector2(1f, 0f);
        panel.pivot = new Vector2(1f, 0f);
        panel.sizeDelta = new Vector2(1160f, t.PanelHeight);
        panel.anchoredPosition = new Vector2(-220f, 20f);
        menu.SetOpenX(panel.anchoredPosition.x);

        var bg = panel.GetComponent<Image>();
        if (bg != null)
        {
            bg.sprite = t.Panel;
            bg.type = Image.Type.Sliced;
            bg.color = Color.white;
        }

        ApplyTitle(panel, t);
        ApplyTabs(menu, t);
        ApplyScroll(menu, t);
        if (menu.ContentParent != null)
        {
            foreach (var item in menu.ContentParent.GetComponentsInChildren<BuildingListItemUI>(true))
                item.RefreshTheme();
        }
    }

    public static void RefreshOpenMenu()
    {
        BuildMenuUI menu = Object.FindObjectOfType<BuildMenuUI>();
        if (menu != null && BuildMenuUI.IsAnyMenuOpen) Apply(menu);
    }

    private static void ApplyTitle(RectTransform panel, UiTheme19.Theme19 t)
    {
        Transform old = panel.Find("MenuTitle19");
        TMP_Text title = old != null ? old.GetComponent<TMP_Text>() : null;
        if (title == null)
        {
            title = UiKit.CreateText(panel, "MenuTitle19", "", 20f, Vector2.zero, new Vector2(220f, 28f));
            title.raycastTarget = false;
        }
        var rt = title.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(1f, 1f);
        rt.anchoredPosition = new Vector2(-26f, -10f);
        rt.sizeDelta = new Vector2(240f, 28f);
        title.alignment = TextAlignmentOptions.Right;
        title.enableWordWrapping = false;
        if (t.Id == UiTheme19.ThemeId.Washi) rt.anchoredPosition = new Vector2(-26f, -46f);
        if (t.Id == UiTheme19.ThemeId.NightGlass)
        {
            title.text = "B U I L D";
            title.fontSize = 15f;
            title.color = new Color(t.Accent.r, t.Accent.g, t.Accent.b, 0.9f);
        }
        else if (t.Id == UiTheme19.ThemeId.Washi)
        {
            title.text = "建 造";
            title.fontSize = 22f;
            title.characterSpacing = 4f;
            title.color = t.Ink;
        }
        else
        {
            title.text = "建 造";
            title.fontSize = 23f;
            title.characterSpacing = 3f;
            title.color = new Color(t.Muted.r, t.Muted.g, t.Muted.b, 0.95f);
        }
    }

    private static void ApplyTabs(BuildMenuUI menu, UiTheme19.Theme19 t)
    {
        RectTransform tabsRoot = menu.PanelRect.Find("TabsContainer") as RectTransform;
        if (tabsRoot != null)
        {
            foreach (var group in tabsRoot.GetComponents<LayoutGroup>()) group.enabled = false;
            foreach (var fitter in tabsRoot.GetComponents<ContentSizeFitter>()) fitter.enabled = false;
            tabsRoot.anchorMin = tabsRoot.anchorMax = new Vector2(0f, 1f);
            tabsRoot.pivot = new Vector2(0f, 1f);
            tabsRoot.anchoredPosition = new Vector2(t.VerticalTabs ? 30f : 16f, -14f);
            tabsRoot.sizeDelta = t.VerticalTabs
                ? new Vector2(112f, 400f)
                : new Vector2(900f, t.TabSize.y);
        }

        for (int i = 0; i < menu.Tabs.Count; i++)
        {
            BuildMenuUI.TabButton tab = menu.Tabs[i];
            if (tab == null || tab.Toggle == null) continue;
            var rt = (RectTransform)tab.Toggle.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = t.VerticalTabs
                ? new Vector2(0f, -i * (t.TabSize.y + t.TabGap))
                : new Vector2(i * (t.TabSize.x + t.TabGap), 0f);
            rt.sizeDelta = t.TabSize;
            tab.Toggle.transition = Selectable.Transition.None;

            Image tabBg = tab.BackgroundImage;
            if (tabBg == null) tabBg = rt.GetComponent<Image>();
            if (tabBg != null)
            {
                tabBg.sprite = tab.Toggle.isOn ? t.TabOn : t.TabOff;
                tabBg.type = Image.Type.Simple;
                tabBg.color = Color.white;
            }
            tab.SelectedColor = Color.white;
            tab.DeselectedColor = Color.white;

            bool compactTab = t.Id == UiTheme19.ThemeId.NightGlass
                || (t.Id == UiTheme19.ThemeId.Washi && !t.VerticalTabs);
            bool washiTab = t.Id == UiTheme19.ThemeId.Washi && compactTab;
            TMP_Text label = rt.Find("Label")?.GetComponent<TMP_Text>();
            if (label != null)
            {
                label.fontSize = t.VerticalTabs ? 24f : washiTab ? 19f
                    : t.Id == UiTheme19.ThemeId.NightGlass ? 17f : 27f;
                label.color = t.TabText(tab.Toggle.isOn);
                label.alignment = compactTab ? TextAlignmentOptions.Center : TextAlignmentOptions.Left;
                var lr = label.rectTransform;
                lr.anchorMin = lr.anchorMax = compactTab ? new Vector2(0.5f, 1f) : new Vector2(0f, 0.5f);
                lr.pivot = lr.anchorMin;
                lr.anchoredPosition = t.VerticalTabs ? new Vector2(58f, 0f)
                    : washiTab ? new Vector2(0f, -48f)
                    : t.Id == UiTheme19.ThemeId.NightGlass ? new Vector2(0f, -26f)
                    : new Vector2(56f, 0f);
                lr.sizeDelta = t.VerticalTabs ? new Vector2(52f, 68f)
                    : compactTab ? new Vector2(88f, 22f)
                    : new Vector2(86f, 60f);
            }

            Image icon = rt.Find("TabIcon19")?.GetComponent<Image>();
            if (icon == null)
            {
                RectTransform ir = UiKit.CreateRect("TabIcon19", rt);
                icon = UiKit.AddImage(ir, null, Color.white);
                icon.raycastTarget = false;
            }
            icon.sprite = t.CategoryIcon(tab.Category);
            icon.preserveAspect = true;
            icon.color = t.Id == UiTheme19.ThemeId.NightGlass
                ? (tab.Toggle.isOn ? t.Accent : new Color(0.62f, 0.78f, 0.8f, 0.8f))
                : washiTab
                    ? (tab.Toggle.isOn ? t.Accent : new Color(t.Muted.r, t.Muted.g, t.Muted.b, 0.8f))
                    : (tab.Toggle.isOn ? t.Ink : new Color(t.Muted.r, t.Muted.g, t.Muted.b, 0.8f));
            var irt = icon.rectTransform;
            irt.anchorMin = irt.anchorMax = compactTab ? new Vector2(0.5f, 1f) : new Vector2(0f, 0.5f);
            irt.pivot = irt.anchorMin;
            irt.anchoredPosition = t.VerticalTabs ? new Vector2(12f, 0f)
                : washiTab ? new Vector2(0f, -8f)
                : t.Id == UiTheme19.ThemeId.NightGlass ? new Vector2(0f, -10f)
                : new Vector2(12f, 0f);
            irt.sizeDelta = washiTab ? new Vector2(32f, 32f)
                : t.Id == UiTheme19.ThemeId.NightGlass ? new Vector2(38f, 38f) : new Vector2(36f, 36f);
            icon.rectTransform.SetAsLastSibling();
            label?.rectTransform.SetAsLastSibling();

            var watcher = rt.GetComponent<ThemeTabWatcher19>();
            if (watcher == null) watcher = rt.gameObject.AddComponent<ThemeTabWatcher19>();
            watcher.Bind(tab.Toggle, tabBg, label, icon, t);
        }
    }

    private static void ApplyScroll(BuildMenuUI menu, UiTheme19.Theme19 t)
    {
        var scrollRt = menu.ListScroll != null ? menu.ListScroll.transform as RectTransform : null;
        if (scrollRt == null) return;
        scrollRt.anchorMin = new Vector2(0f, 0f);
        scrollRt.anchorMax = new Vector2(1f, 1f);
        scrollRt.pivot = new Vector2(0.5f, 0.5f);
        scrollRt.offsetMin = new Vector2(t.VerticalTabs ? 160f : 22f, 18f);
        scrollRt.offsetMax = new Vector2(-22f, -t.ScrollTop);

        RectTransform content = menu.ContentParent as RectTransform;
        if (content == null) return;
        var layout = content.GetComponent<HorizontalLayoutGroup>();
        if (layout != null)
        {
            layout.spacing = t.Id == UiTheme19.ThemeId.NightGlass ? 12f : t.Id == UiTheme19.ThemeId.PictureBook ? 16f : 10f;
            layout.padding = new RectOffset(6, 6, 6, 6);
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childAlignment = TextAnchor.MiddleLeft;
        }
    }
}

/// <summary>标签选中态：换底图、换字色，不依赖 Toggle 的着色。</summary>
public class ThemeTabWatcher19 : MonoBehaviour
{
    private Toggle toggle;
    private Image background;
    private TMP_Text label;
    private Image icon;
    private UiTheme19.Theme19 theme;
    private bool last;

    public void Bind(Toggle t, Image bg, TMP_Text text, Image ic, UiTheme19.Theme19 th)
    {
        toggle = t;
        background = bg;
        label = text;
        icon = ic;
        theme = th;
        last = !t.isOn;
        Refresh();
    }

    private void Update()
    {
        if (toggle != null && toggle.isOn != last) Refresh();
    }

    private void Refresh()
    {
        if (toggle == null || theme == null) return;
        last = toggle.isOn;
        if (background != null)
        {
            background.sprite = last ? theme.TabOn : theme.TabOff;
            background.type = Image.Type.Simple;
            background.color = Color.white;
        }
        if (label != null) label.color = theme.TabText(last);
        if (icon != null)
            icon.color = theme.Id == UiTheme19.ThemeId.NightGlass
                ? (last ? theme.Accent : new Color(0.62f, 0.78f, 0.8f, 0.8f))
                : theme.Id == UiTheme19.ThemeId.Washi
                    ? (last ? theme.Accent : new Color(theme.Muted.r, theme.Muted.g, theme.Muted.b, 0.8f))
                    : (last ? theme.Ink : new Color(theme.Muted.r, theme.Muted.g, theme.Muted.b, 0.8f));
    }
}
