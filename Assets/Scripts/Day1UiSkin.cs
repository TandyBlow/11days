using System.Collections;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

/// <summary>Day 1 HUD 换肤：资源胶囊、日期牌、按钮、琪拉便签与建造菜单统一到暖纸/金线风格。</summary>
public class Day1UiSkin : MonoBehaviour
{
    private static readonly Color Ink = new Color(0.24f, 0.19f, 0.15f, 1f);
    private static readonly Color Gold = new Color(0.78f, 0.62f, 0.36f, 1f);
    private static readonly Color Teal = new Color(0.12f, 0.36f, 0.33f, 1f);
    private static readonly Color Terra = new Color(0.60f, 0.25f, 0.19f, 1f);
    private static readonly Color Paper = new Color(1f, 0.975f, 0.925f, 0.96f);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        SceneManager.sceneLoaded += (scene, mode) =>
        {
            if (scene.name != "SampleScene") return;
            var go = new GameObject("[Day1UiSkin]");
            go.AddComponent<Day1UiSkin>();
        };
        if (SceneManager.GetActiveScene().name == "SampleScene")
        {
            var go = new GameObject("[Day1UiSkin]");
            go.AddComponent<Day1UiSkin>();
        }
    }

    private IEnumerator Start()
    {
        yield return new WaitForSeconds(0.6f);
        Apply();
        yield return new WaitForSeconds(1.4f);
        Apply();
    }

    private void Apply()
    {
        UIManager ui = UIManager.Instance;
        if (ui == null || ui.MainCanvas == null) return;
        Transform root = ui.MainCanvas.transform;

        RestyleResources(root);
        RestyleDay(root);
        RestyleActionButtons(root);
        RestyleChips(root);
        RestyleKiraNote(root);
        RestyleBuildMenu(root);
    }

    private void RestyleResources(Transform root)
    {
        Transform moneyIcon = Find(root, "Money_icon");
        Transform moneyText = Find(root, "Money_text");
        Transform goodsIcon = Find(root, "Goods_icon");
        Transform goodsText = Find(root, "Goods_text");
        if (moneyText == null) return;
        Transform hud = moneyText.parent;

        MakePill(hud, "MoneyPill", new Vector2(-120f, -50f), new Vector2(320f, 88f));
        MakePill(hud, "GoodsPill", new Vector2(420f, -50f), new Vector2(320f, 88f));

        if (moneyIcon != null)
        {
            RectTransform rt = (RectTransform)moneyIcon;
            rt.anchoredPosition = new Vector2(-240f, -20f);
            rt.sizeDelta = new Vector2(68f, 68f);
            rt.SetAsLastSibling();
        }
        if (goodsIcon != null)
        {
            RectTransform rt = (RectTransform)goodsIcon;
            rt.anchoredPosition = new Vector2(300f, -20f);
            rt.sizeDelta = new Vector2(68f, 68f);
            rt.SetAsLastSibling();
        }
        if (moneyText != null)
        {
            RectTransform rt = (RectTransform)moneyText;
            rt.anchoredPosition = new Vector2(-112f, -24f);
            rt.sizeDelta = new Vector2(170f, 48f);
            var tmp = moneyText.GetComponent<TMP_Text>();
            if (tmp != null) { tmp.fontSize = 38; tmp.color = Ink; tmp.alignment = TextAlignmentOptions.Left; }
            moneyText.SetAsLastSibling();
        }
        if (goodsText != null)
        {
            RectTransform rt = (RectTransform)goodsText;
            rt.anchoredPosition = new Vector2(428f, -24f);
            rt.sizeDelta = new Vector2(170f, 48f);
            var tmp = goodsText.GetComponent<TMP_Text>();
            if (tmp != null) { tmp.fontSize = 38; tmp.color = Ink; tmp.alignment = TextAlignmentOptions.Left; }
            goodsText.SetAsLastSibling();
        }

        if (Find(hud, "MoneyLabel") == null)
        {
            var l1 = UiKit.CreateText(hud, "MoneyLabel", "金币", 18f, new Vector2(-112f, -64f),
                new Vector2(150f, 26f), new Color(0.42f, 0.34f, 0.26f), TextAlignmentOptions.Left);
            l1.enableWordWrapping = false;
            SetTop(l1.rectTransform, new Vector2(-112f, -64f));
            var l2 = UiKit.CreateText(hud, "GoodsLabel", "货物", 18f, new Vector2(428f, -64f),
                new Vector2(150f, 26f), new Color(0.42f, 0.34f, 0.26f), TextAlignmentOptions.Left);
            l2.enableWordWrapping = false;
            SetTop(l2.rectTransform, new Vector2(428f, -64f));
        }
    }

    private void MakePill(Transform root, string name, Vector2 pos, Vector2 size)
    {
        Transform old = Find(root, name);
        if (old != null) return;
        RectTransform panel = UiKit.CreatePanel(root, name, size, Paper);
        panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 1f);
        panel.pivot = new Vector2(0.5f, 0.5f);
        panel.anchoredPosition = pos;
        var img = panel.GetComponent<Image>();
        if (img != null) img.raycastTarget = false;
        // CreatePanel 的投影是独立 sibling，会留在屏幕中心形成暗块；胶囊本身够亮，直接去掉
        Transform shadow = Find(root, name + "_Shadow");
        if (shadow != null) shadow.gameObject.SetActive(false);
        foreach (var child in panel.GetComponentsInChildren<Image>(true)) child.raycastTarget = false;
        panel.SetSiblingIndex(1);
        // 金色细线，压在胶囊底部
        var line = UiKit.CreateRect(name + "_GoldLine", panel);
        line.anchorMin = new Vector2(0.5f, 0f);
        line.anchorMax = new Vector2(0.5f, 0f);
        line.pivot = new Vector2(0.5f, 0f);
        line.anchoredPosition = new Vector2(0f, 10f);
        line.sizeDelta = new Vector2(size.x - 44f, 2f);
        UiKit.AddImage(line, null, new Color(Gold.r, Gold.g, Gold.b, 0.45f));
    }

    private void RestyleDay(Transform root)
    {
        Transform dayIcon = Find(root, "Day_icon");
        if (dayIcon != null)
        {
            // 紧凑日期牌，去掉下方大片空白
            ((RectTransform)dayIcon).sizeDelta = new Vector2(260f, 150f);
        }
        Transform dayText = Find(root, "Day_text");
        if (dayText != null)
        {
            var tmp = dayText.GetComponent<TMP_Text>();
            if (tmp != null) { tmp.color = Ink; tmp.fontSize = 40; }
        }
        Transform bar = Find(root, "Day_bar");
        if (bar != null)
        {
            var rt = (RectTransform)bar;
            rt.anchorMin = new Vector2(0.06f, 0.22f);
            rt.anchorMax = new Vector2(0.94f, 0.30f);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var img = bar.GetComponent<Image>();
            if (img != null) img.color = new Color(0.80f, 0.64f, 0.36f, 1f);
        }
    }

    private void RestyleActionButtons(Transform root)
    {
        StyleButton(Find(root, "Button"), "建造", Teal, 42f);
        StyleButton(Find(root, "DemolishButton"), "拆除", Terra, 34f);
    }

    private void StyleButton(Transform t, string label, Color color, float size)
    {
        if (t == null) return;
        var text = t.GetComponentInChildren<TMP_Text>(true);
        if (text != null) { text.text = label; text.color = color; text.fontSize = size; }
        var img = t.GetComponent<Image>();
        if (img != null) img.color = Color.white;
    }

    private void RestyleChips(Transform root)
    {
        Transform pop = Find(root, "PopulationChip");
        if (pop != null)
        {
            var bg = Find(pop, "Bg");
            if (bg != null)
            {
                var img = bg.GetComponent<Image>();
                if (img != null) { img.sprite = UiKit.PanelSprite; img.type = Image.Type.Sliced; img.color = Paper; }
            }
            var count = Find(pop, "Count");
            if (count != null) { var t = count.GetComponent<TMP_Text>(); if (t != null) { t.color = Ink; t.fontSize = 34; } }
        }
        Transform objective = Find(root, "ObjectiveCard");
        if (objective != null)
        {
            var img = objective.GetComponent<Image>();
            if (img != null) { img.sprite = UiKit.PanelSprite; img.type = Image.Type.Sliced; img.color = new Color(1f, 0.98f, 0.93f, 0.94f); }
            var dot = Find(objective, "Dot");
            if (dot != null) { var di = dot.GetComponent<Image>(); if (di != null) di.color = Gold; }
            var text = Find(objective, "Text");
            if (text != null) { var t = text.GetComponent<TMP_Text>(); if (t != null) t.color = Ink; }
        }
    }

    private void RestyleKiraNote(Transform root)
    {
        KiraController kira = Object.FindObjectOfType<KiraController>();
        if (kira == null) return;
        var field = typeof(KiraController).GetField("suggestionKiraVisual", BindingFlags.Instance | BindingFlags.NonPublic);
        var visual = field?.GetValue(kira) as GameObject;
        if (visual == null) return;
        Image note = null;
        foreach (var img in visual.GetComponentsInChildren<Image>(true))
        {
            if (img.name == "SuggestionNote" || (img.sprite != null && img.sprite.name == "suggestion_note"))
            {
                note = img; break;
            }
        }
        if (note == null) return;
        Sprite paper = Resources.Load<Sprite>("UI/suggestion_note");
        if (paper != null) { note.sprite = paper; note.type = Image.Type.Simple; }
        note.rectTransform.sizeDelta = new Vector2(420f, 272f);
        note.color = Color.white;
        var text = note.GetComponentInChildren<TMP_Text>(true);
        if (text != null) { text.color = new Color(0.24f, 0.19f, 0.15f, 1f); text.fontSize = 36f; text.lineSpacing = 8f; }
        if (note.transform.Find("KiraStamp") == null)
        {
            var stamp = UiKit.CreateText(note.transform, "KiraStamp", "琪拉", 20f,
                new Vector2(-168f, 116f), new Vector2(90f, 26f), Gold, TextAlignmentOptions.Left);
            stamp.enableWordWrapping = false;
        }
    }

    private void RestyleBuildMenu(Transform root)
    {
        Transform panel = Find(root, "BuildMenuPanel");
        if (panel == null) return;
        var img = panel.GetComponent<Image>();
        if (img != null) { img.color = Color.white; }
        foreach (var t in panel.GetComponentsInChildren<Transform>(true))
            if (t.name == "Scrollbar Horizontal" || t.name == "Scrollbar Vertical") t.gameObject.SetActive(false);
        var menu = panel.GetComponentInParent<BuildMenuUI>();
        var safe = typeof(BuildMenuUI).GetField("kiraSafeWidth", BindingFlags.Instance | BindingFlags.NonPublic);
        if (menu != null && safe != null) safe.SetValue(menu, 520f);
        foreach (var tab in panel.GetComponentsInChildren<Transform>(true))
        {
            if (tab.name == "Background" && tab.GetComponent<Image>() != null)
            {
                // 标签由 Toggle 的选中色控制，这里不强行覆盖，避免选中态丢失
            }
        }
    }

    private static void SetTop(RectTransform rt, Vector2 pos)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = pos;
    }

    private static Transform Find(Transform root, string name)
    {
        if (root == null) return null;
        if (root.name == name) return root;
        for (int i = 0; i < root.childCount; i++)
        {
            Transform found = Find(root.GetChild(i), name);
            if (found != null) return found;
        }
        return null;
    }
}
