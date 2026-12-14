// BuildMenuSkin19.cs
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>建筑图鉴：海玻璃横排目录，缩略图 + 名称 + 造价 + 占地 + 效果。</summary>
public static class BuildMenuSkin19
{
    public static void Apply(BuildMenuUI menu)
    {
        if (menu == null || menu.PanelRect == null) return;
        RectTransform panel = menu.PanelRect;
        panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
        panel.pivot = new Vector2(0.5f, 0f);
        panel.sizeDelta = new Vector2(1180f, 328f);
        panel.anchoredPosition = new Vector2(0f, 176f);
        menu.SetOpenX(panel.anchoredPosition.x);

        var bg = panel.GetComponent<Image>();
        if (bg != null)
        {
            bg.sprite = TownSkin.Panel;
            bg.type = Image.Type.Sliced;
            bg.color = Color.white;
        }

        ApplyTitle(panel);
        ApplyTabs(menu);
        ApplyScroll(menu);
        if (menu.ContentParent != null)
        {
            foreach (var item in menu.ContentParent.GetComponentsInChildren<BuildingListItemUI>(true))
            {
                item.RefreshTheme();
            }
        }
    }

    public static void RefreshOpenMenu()
    {
        BuildMenuUI menu = Object.FindObjectOfType<BuildMenuUI>();
        if (menu != null && BuildMenuUI.IsAnyMenuOpen) Apply(menu);
    }

    private static void ApplyTitle(RectTransform panel)
    {
        Transform old = panel.Find("MenuTitle19");
        TMP_Text title = old != null ? old.GetComponent<TMP_Text>() : null;
        if (title == null)
        {
            title = UiKit.CreateText(panel, "MenuTitle19", "", 20f, Vector2.zero, new Vector2(220f, 28f));
            title.raycastTarget = false;
        }
        var rt = title.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(26f, -12f);
        rt.sizeDelta = new Vector2(360f, 32f);
        title.font = TownSkin.HeadingFont;
        title.text = "建筑图鉴";
        title.fontSize = 26f;
        title.characterSpacing = 2f;
        title.alignment = TextAlignmentOptions.Left;
        title.color = TownSkin.Text;
        title.enableWordWrapping = false;

        Transform hint = panel.Find("MenuCount19");
        TMP_Text sub = hint != null ? hint.GetComponent<TMP_Text>() : null;
        if (sub == null)
        {
            sub = UiKit.CreateText(panel, "MenuCount19", "", 18f, Vector2.zero, new Vector2(360f, 26f));
            sub.raycastTarget = false;
        }
        var sr = sub.rectTransform;
        sr.anchorMin = sr.anchorMax = new Vector2(1f, 1f);
        sr.pivot = new Vector2(1f, 1f);
        sr.anchoredPosition = new Vector2(-24f, -14f);
        sr.sizeDelta = new Vector2(360f, 26f);
        sub.font = TownSkin.HeadingFont;
        sub.text = "选一栋放到岛上 · 滚轮横向浏览";
        sub.fontSize = 17f;
        sub.alignment = TextAlignmentOptions.Right;
        sub.color = TownSkin.Muted;
        sub.enableWordWrapping = false;
    }

    private static void ApplyTabs(BuildMenuUI menu)
    {
        RectTransform tabsRoot = menu.PanelRect.Find("TabsContainer") as RectTransform;
        if (tabsRoot != null)
        {
            foreach (var group in tabsRoot.GetComponents<LayoutGroup>()) group.enabled = false;
            foreach (var fitter in tabsRoot.GetComponents<ContentSizeFitter>()) fitter.enabled = false;
            tabsRoot.anchorMin = tabsRoot.anchorMax = new Vector2(0f, 1f);
            tabsRoot.pivot = new Vector2(0f, 1f);
            tabsRoot.anchoredPosition = new Vector2(22f, -52f);
            tabsRoot.sizeDelta = new Vector2(900f, 48f);
        }
        for (int i = 0; i < menu.Tabs.Count; i++)
        {
            BuildMenuUI.TabButton tab = menu.Tabs[i];
            if (tab == null || tab.Toggle == null) continue;
            var rt = (RectTransform)tab.Toggle.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(i * 116f, 0f);
            rt.sizeDelta = new Vector2(108f, 44f);
            tab.Toggle.transition = Selectable.Transition.None;

            Image tabBg = tab.BackgroundImage;
            if (tabBg == null) tabBg = rt.GetComponent<Image>();
            if (tabBg != null)
            {
                tabBg.sprite = tab.Toggle.isOn ? TownSkin.TabOn : TownSkin.TabOff;
                tabBg.type = Image.Type.Sliced;
                tabBg.color = Color.white;
            }
            tab.SelectedColor = Color.white;
            tab.DeselectedColor = Color.white;
            foreach (Image img in rt.GetComponentsInChildren<Image>(true))
            {
                if (img == tabBg) continue;
                img.gameObject.SetActive(false);
            }
            foreach (TMP_Text label in rt.GetComponentsInChildren<TMP_Text>(true))
            {
                label.font = TownSkin.HeadingFont;
                label.fontSize = 21f;
                label.color = TownSkin.Text;
                label.alignment = TextAlignmentOptions.Center;
                label.enableWordWrapping = false;
                var lr = label.rectTransform;
                lr.anchorMin = lr.anchorMax = new Vector2(0.5f, 0.5f);
                lr.pivot = new Vector2(0.5f, 0.5f);
                lr.anchoredPosition = Vector2.zero;
                lr.sizeDelta = new Vector2(100f, 36f);
            }
        }
    }

    private static void ApplyScroll(BuildMenuUI menu)
    {
        RectTransform panel = menu.PanelRect;
        ScrollRect scroll = menu.ListScroll;
        if (scroll != null)
        {
            var srt = (RectTransform)scroll.transform;
            srt.anchorMin = new Vector2(0f, 0f);
            srt.anchorMax = new Vector2(1f, 1f);
            srt.offsetMin = new Vector2(18f, 14f);
            srt.offsetMax = new Vector2(-18f, -102f);
            scroll.horizontal = true;
            scroll.vertical = false;
            scroll.scrollSensitivity = 40f;
            if (scroll.viewport != null)
            {
                scroll.viewport.anchorMin = Vector2.zero;
                scroll.viewport.anchorMax = Vector2.one;
                scroll.viewport.offsetMin = Vector2.zero;
                scroll.viewport.offsetMax = Vector2.zero;
            }
        }
        Transform content = menu.ContentParent;
        if (content != null)
        {
            var layout = content.GetComponent<HorizontalLayoutGroup>();
            if (layout != null)
            {
                layout.spacing = 12f;
                layout.padding = new RectOffset(4, 4, 0, 0);
                layout.childAlignment = TextAnchor.MiddleLeft;
                layout.childControlWidth = false;
                layout.childControlHeight = false;
                layout.childForceExpandWidth = false;
                layout.childForceExpandHeight = false;
            }
        }
    }
}
