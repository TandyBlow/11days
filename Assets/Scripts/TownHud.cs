// TownHud.cs
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>海玻璃风格城镇 HUD：顶部状态条、右下操作坞、自由建造工具。</summary>
public class TownHud : MonoBehaviour
{
    private Canvas canvas;
    private Transform hudParent;
    private RectTransform topBar;
    private RectTransform dock;
    private TextMeshProUGUI populationText;
    private TextMeshProUGUI dayText;
    private TextMeshProUGUI moneyText;
    private TextMeshProUGUI goodsText;
    private Button buildButton;
    private Button demolishButton;
    private Button moveButton;
    private Button undoButton;
    private Button redoButton;
    private Button saveButton;
    private Button loadButton;
    private Button clearButton;
    private RectTransform objectiveCard;
    private RectTransform supplyStrip;
    private TextMeshProUGUI objectiveText;
    private TextMeshProUGUI supplyText;
    private TextMeshProUGUI dayNameText;
    private bool restyledDirector;
    private int lastDay = -1;
    private int lastPopulation = -1;
    private int lastMoney = int.MinValue;
    private int lastGoods = int.MinValue;
    private bool lastMoveMode;
    private bool lastDemolishMode;
    private bool noteStamped;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        SceneManager.sceneLoaded += (scene, mode) =>
        {
            if (scene.name != "SampleScene") return;
            new GameObject("[TownHud]").AddComponent<TownHud>();
        };
        if (SceneManager.GetActiveScene().name == "SampleScene")
            new GameObject("[TownHud]").AddComponent<TownHud>();
    }

    private void Start()
    {
        UIManager ui = UIManager.Instance;
        if (ui == null || ui.MainCanvas == null) return;
        canvas = ui.MainCanvas;
        hudParent = ui.InGameUIParent;
        if (hudParent == null) return;
        LogHierarchy();
        BuildTopBar();
        BuildDock();
        RestyleDirectorWidgets();
    }

    private void LogHierarchy()
    {
        var sb = new System.Text.StringBuilder("[TownHud] hierarchy:\n");
        foreach (Transform child in hudParent)
        {
            sb.Append("  ").Append(child.name).Append(child.gameObject.activeSelf ? "" : "(off)");
            var rt = child as RectTransform;
            if (rt != null) sb.Append(" [").Append(rt.sizeDelta.x.ToString("0")).Append("x").Append(rt.sizeDelta.y.ToString("0")).Append(" @").Append(rt.anchoredPosition.ToString("0")).Append("]");
            int imgs = child.GetComponentsInChildren<Image>(true).Length;
            int texts = child.GetComponentsInChildren<TMP_Text>(true).Length;
            sb.Append(" img=").Append(imgs).Append(" txt=").Append(texts).AppendLine();
        }
        Debug.Log(sb.ToString());
    }

    private static Transform FindDeep(Transform root, string name)
    {
        if (root.name == name) return root;
        for (int i = 0; i < root.childCount; i++)
        {
            Transform hit = FindDeep(root.GetChild(i), name);
            if (hit != null) return hit;
        }
        return null;
    }

    private static Button FindButtonByLabel(Transform root, string label)
    {
        foreach (Button b in root.GetComponentsInChildren<Button>(true))
        {
            TMP_Text t = b.GetComponentInChildren<TMP_Text>(true);
            if (t != null && t.text != null && t.text.Contains(label)) return b;
        }
        return null;
    }

    private Transform TopAncestorUnderHud(Transform t)
    {
        while (t != null && t.parent != null && t.parent != hudParent) t = t.parent;
        return t;
    }

    private void BuildTopBar()
    {
        Transform dayT = FindDeep(hudParent, "Day_text");
        Transform moneyT = FindDeep(hudParent, "Money_text");
        Transform goodsT = FindDeep(hudParent, "Goods_text");
        Transform moneyI = FindDeep(hudParent, "Money_icon");
        Transform goodsI = FindDeep(hudParent, "Goods_icon");
        var legacyRoots = new HashSet<Transform>();
        foreach (Transform t in new[] { dayT, moneyT, goodsT, moneyI, goodsI })
            if (t != null) legacyRoots.Add(TopAncestorUnderHud(t));

        topBar = UiKit.CreateRect("TownTopBar", hudParent);
        topBar.anchorMin = topBar.anchorMax = new Vector2(0f, 1f);
        topBar.pivot = new Vector2(0f, 1f);
        topBar.anchoredPosition = new Vector2(18f, -14f);
        topBar.sizeDelta = new Vector2(860f, 72f);
        Image bg = UiKit.AddImage(topBar, TownSkin.Panel, Color.white, true);
        bg.type = Image.Type.Sliced;

        // 日期区
        var dayDot = UiKit.CreateRect("DayBadge", topBar);
        dayDot.anchorMin = dayDot.anchorMax = new Vector2(0f, 0.5f);
        dayDot.pivot = new Vector2(0f, 0.5f);
        dayDot.anchoredPosition = new Vector2(24f, 0f);
        dayDot.sizeDelta = new Vector2(50f, 50f);
        Image dotImg = UiKit.AddImage(dayDot, UiKit.DotSprite, new Color(0.18f, 0.48f, 0.58f, 0.95f));
        dotImg.raycastTarget = false;
        dayText = dayT != null ? dayT.GetComponent<TextMeshProUGUI>() : null;
        if (dayText != null)
        {
            dayText.transform.SetParent(dayDot, false);
            var dr = (RectTransform)dayText.transform;
            dr.anchorMin = dr.anchorMax = new Vector2(0.5f, 0.5f);
            dr.pivot = new Vector2(0.5f, 0.5f);
            dr.anchoredPosition = Vector2.zero;
            dr.sizeDelta = new Vector2(48f, 44f);
            dayText.fontSize = 30f;
            dayText.color = TownSkin.Text;
            dayText.alignment = TextAlignmentOptions.Center;
            dayText.enableWordWrapping = false;
        }
        dayNameText = MakeLabel(topBar, "DaySuffix", "日", new Vector2(84f, 10f), new Vector2(30f, 30f), 22f, TownSkin.Text);
        MakeLabel(topBar, "DayCaption", "岛上日子", new Vector2(86f, -14f), new Vector2(120f, 20f), 14f, new Color(0.68f, 0.84f, 0.94f, 0.7f));
        Divider(topBar, 192f);

        // 金币
        float x = 212f;
        if (moneyI != null) ReparentIcon(moneyI, topBar, new Vector2(x, 0f), 34f);
        moneyText = moneyT != null ? moneyT.GetComponent<TextMeshProUGUI>() : null;
        if (moneyText != null)
        {
            StyleTopValue(moneyText, topBar, new Vector2(x + 58f, 4f), 150f, TownSkin.Warm);
        }
        MakeLabel(topBar, "MoneyCaption", "金币", new Vector2(x + 58f, -18f), new Vector2(150f, 22f), 15f, TownSkin.Muted);
        Divider(topBar, 404f);

        // 货物
        x = 424f;
        if (goodsI != null) ReparentIcon(goodsI, topBar, new Vector2(x, 0f), 34f);
        goodsText = goodsT != null ? goodsT.GetComponent<TextMeshProUGUI>() : null;
        if (goodsText != null)
        {
            StyleTopValue(goodsText, topBar, new Vector2(x + 58f, 4f), 150f, TownSkin.Text);
        }
        MakeLabel(topBar, "GoodsCaption", "货物", new Vector2(x + 58f, -18f), new Vector2(150f, 22f), 15f, TownSkin.Muted);
        Divider(topBar, 618f);

        // 人口
        x = 638f;
        var popDot = UiKit.CreateRect("PopulationBadge", topBar);
        popDot.anchorMin = popDot.anchorMax = new Vector2(0f, 0.5f);
        popDot.pivot = new Vector2(0f, 0.5f);
        popDot.anchoredPosition = new Vector2(x, 0f);
        popDot.sizeDelta = new Vector2(34f, 34f);
        Image popImg = UiKit.AddImage(popDot, UiKit.DotSprite, new Color(0.2f, 0.42f, 0.36f, 0.9f));
        popImg.raycastTarget = false;
        populationText = MakeLabel(topBar, "PopulationValue", "0", new Vector2(x + 52f, 4f), new Vector2(130f, 34f), 28f, TownSkin.Good);
        MakeLabel(topBar, "PopulationCaption", "人口", new Vector2(x + 52f, -18f), new Vector2(130f, 22f), 15f, TownSkin.Muted);

        if (FreeBuildMode.Active)
        {
            var badge = UiKit.CreateRect("FreeBadge", hudParent);
            badge.anchorMin = badge.anchorMax = new Vector2(0f, 1f);
            badge.pivot = new Vector2(0f, 1f);
            badge.anchoredPosition = new Vector2(890f, -22f);
            badge.sizeDelta = new Vector2(150f, 56f);
            Image bi = UiKit.AddImage(badge, TownSkin.Pill, Color.white);
            bi.type = Image.Type.Sliced;
            MakeLabel(badge, "Label", "自由建造", Vector2.zero, new Vector2(134f, 44f), 24f, TownSkin.Accent, TextAlignmentOptions.Center);
        }

        foreach (Transform t in legacyRoots)
        {
            if (t == null || t == topBar) continue;
            t.gameObject.SetActive(false);
        }
    }

    private void ReparentIcon(Transform icon, Transform parent, Vector2 pos, float size)
    {
        icon.SetParent(parent, false);
        var rt = (RectTransform)icon;
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
        rt.pivot = new Vector2(0f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(size, size);
        Image img = icon.GetComponent<Image>();
        if (img != null)
        {
            img.preserveAspect = true;
            img.raycastTarget = false;
            img.color = Color.white;
        }
    }

    private void StyleTopValue(TextMeshProUGUI text, Transform parent, Vector2 pos, float width, Color color)
    {
        text.transform.SetParent(parent, false);
        var rt = text.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
        rt.pivot = new Vector2(0f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(width, 36f);
        text.fontSize = 28f;
        text.font = TownSkin.HeadingFont;
        text.color = color;
        text.alignment = TextAlignmentOptions.Left;
        text.enableWordWrapping = false;
        text.raycastTarget = false;
    }

    private TextMeshProUGUI MakeLabel(Transform parent, string name, string text, Vector2 pos, Vector2 size,
        float fontSize, Color color, TextAlignmentOptions align = TextAlignmentOptions.Left)
    {
        TextMeshProUGUI t = TownSkin.MakeText(parent, name, text, fontSize, pos, size, color, align);
        var rt = t.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
        rt.pivot = new Vector2(0f, 0.5f);
        return t;
    }

    private void Divider(Transform parent, float x)
    {
        var line = UiKit.CreateRect("Divider", parent);
        line.anchorMin = line.anchorMax = new Vector2(0f, 0.5f);
        line.pivot = new Vector2(0f, 0.5f);
        line.anchoredPosition = new Vector2(x, 0f);
        line.sizeDelta = new Vector2(1.5f, 36f);
        Image img = UiKit.AddImage(line, null, new Color(0.62f, 0.9f, 1f, 0.22f));
        img.raycastTarget = false;
    }

    private void BuildDock()
    {
        BuildMenuUI menu = FindObjectOfType<BuildMenuUI>();
        Transform buildRt = null;
        if (menu != null)
        {
            var field = typeof(BuildMenuUI).GetField("buildButtonRect",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            buildRt = field != null ? field.GetValue(menu) as Transform : null;
        }
        if (buildRt == null)
        {
            Button found = FindButtonByLabel(hudParent, "建造");
            if (found != null) buildRt = found.transform;
        }
        buildButton = buildRt != null ? buildRt.GetComponent<Button>() : null;
        demolishButton = FindButtonByLabel(hudParent, "拆除");

        dock = UiKit.CreateRect("TownDock", hudParent);
        dock.anchorMin = dock.anchorMax = new Vector2(1f, 0f);
        dock.pivot = new Vector2(1f, 0f);
        dock.anchoredPosition = new Vector2(-22f, 18f);
        dock.sizeDelta = new Vector2(520f, 140f);

        bool freeBuild = FreeBuildMode.Active;
        var utilityRow = UiKit.CreateRect("UtilityRow", dock);
        utilityRow.anchorMin = utilityRow.anchorMax = new Vector2(1f, 0f);
        utilityRow.pivot = new Vector2(1f, 0f);
        utilityRow.anchoredPosition = new Vector2(0f, 72f);
        utilityRow.sizeDelta = new Vector2(720f, 46f);

        undoButton = TownSkin.MakeButton(utilityRow, "UndoButton", "撤销", new Vector2(88f, 42f),
            new Vector2(-272f, 0f), () => BuildManager.Instance?.Undo(), TownSkin.ButtonSprite, 20);
        redoButton = TownSkin.MakeButton(utilityRow, "RedoButton", "重做", new Vector2(88f, 42f),
            new Vector2(-176f, 0f), () => BuildManager.Instance?.Redo(), TownSkin.ButtonSprite, 20);
        if (freeBuild)
        {
            saveButton = TownSkin.MakeButton(utilityRow, "SaveButton", "保存布局", new Vector2(112f, 42f),
                new Vector2(-68f, 0f), () => BuildManager.Instance?.SaveLayoutNow(), TownSkin.PrimarySprite, 20);
            loadButton = TownSkin.MakeButton(utilityRow, "LoadButton", "读取布局", new Vector2(104f, 42f),
                new Vector2(48f, 0f), () => BuildManager.Instance?.LoadSavedLayout(), TownSkin.ButtonSprite, 20);
            clearButton = TownSkin.MakeButton(utilityRow, "ClearButton", "清空岛屿", new Vector2(112f, 42f),
                new Vector2(164f, 0f), () => BuildManager.Instance?.ClearIsland(), TownSkin.DangerSprite, 20);
        }
#if UNITY_EDITOR || DEVELOPMENT_BUILD || TOWN_AUDIT_OVERLAY
        TownSkin.MakeButton(utilityRow, "GridButton", "网格 F6", new Vector2(88f, 42f),
            new Vector2(272f, 0f), () => BuildAuditOverlay.ToggleVisible(), TownSkin.ButtonSprite, 20);
#endif

        float y = 28f;
        moveButton = TownSkin.MakeButton(dock, "MoveButton", "移动 M", new Vector2(116f, 50f),
            new Vector2(-452f, y), () => BuildManager.Instance?.ToggleMoveMode(), TownSkin.ButtonSprite, 23);
        if (demolishButton != null)
        {
            demolishButton.transform.SetParent(dock, false);
            var dr = (RectTransform)demolishButton.transform;
            dr.anchorMin = dr.anchorMax = new Vector2(0.5f, 0f);
            dr.pivot = new Vector2(0.5f, 0.5f);
            dr.anchoredPosition = new Vector2(-322f, y);
            dr.sizeDelta = new Vector2(116f, 50f);
            StyleDockButton(demolishButton, false, 23);
        }
        if (buildButton != null)
        {
            buildButton.transform.SetParent(dock, false);
            var br = (RectTransform)buildButton.transform;
            br.anchorMin = br.anchorMax = new Vector2(0.5f, 0f);
            br.pivot = new Vector2(0.5f, 0.5f);
            br.anchoredPosition = new Vector2(-164f, y);
            br.sizeDelta = new Vector2(176f, 58f);
            StyleDockButton(buildButton, true, 28);
        }
        else
        {
            buildButton = TownSkin.MakeButton(dock, "BuildButton", "建造", new Vector2(176f, 58f),
                new Vector2(-164f, y), null, TownSkin.PrimarySprite, 28);
            buildButton.onClick.AddListener(() => UIManager.Instance?.onBuildButtonClicked());
        }
        TownSkin.MakeText(dock, "FreeHint", freeBuild ? "左键放置 · 右键取消 · Ctrl+Z 撤销" : "左键放置 · 右键取消",
            19f, new Vector2(-510f, 92f), new Vector2(480f, 24f), new Color(0.05f, 0.12f, 0.18f, 0.92f), TextAlignmentOptions.Right);
        // 向上移动提示行到坞上方
        Transform hint = dock.Find("FreeHint");
        if (hint != null)
        {
            var hr = (RectTransform)hint;
            hr.anchorMin = hr.anchorMax = new Vector2(1f, 0f);
            hr.pivot = new Vector2(1f, 0f);
            hr.anchoredPosition = new Vector2(-26f, 126f);
        }
    }

    private void StyleDockButton(Button btn, bool primary, int fontSize)
    {
        if (btn == null) return;
        Image img = btn.GetComponent<Image>();
        TownSkin.Style(img, primary ? TownSkin.PrimarySprite : TownSkin.ButtonSprite);
        ColorBlock colors = btn.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.12f, 1.16f, 1.2f, 1f);
        colors.pressedColor = new Color(0.84f, 0.92f, 1f, 1f);
        colors.disabledColor = new Color(0.62f, 0.62f, 0.62f, 0.55f);
        btn.colors = colors;
        TMP_Text label = btn.GetComponentInChildren<TMP_Text>(true);
        if (label != null)
        {
            label.font = TownSkin.HeadingFont;
            label.fontSize = fontSize;
            label.color = TownSkin.Text;
            label.alignment = TextAlignmentOptions.Center;
            label.enableWordWrapping = false;
        }
        if (btn.GetComponent<UiSound>() == null) btn.gameObject.AddComponent<UiSound>();
    }

    private void RestyleDirectorWidgets()
    {
        Transform card = FindDeep(hudParent, "ObjectiveCard");
        if (card != null)
        {
            objectiveCard = (RectTransform)card;
            Image img = card.GetComponent<Image>();
            TownSkin.Style(img, TownSkin.Panel);
            objectiveText = FindDeep(card, "Text")?.GetComponent<TextMeshProUGUI>();
            if (objectiveText != null)
            {
                objectiveText.font = TownSkin.HeadingFont;
                objectiveText.color = TownSkin.Text;
                objectiveText.fontSize = 24f;
            }
        }
        Transform supply = FindDeep(hudParent, "SupplyStrip");
        if (supply != null)
        {
            supplyStrip = (RectTransform)supply;
            Image img = supply.GetComponent<Image>();
            TownSkin.Style(img, TownSkin.Pill);
            supplyText = FindDeep(supply, "Text")?.GetComponent<TextMeshProUGUI>();
            if (supplyText != null)
            {
                supplyText.font = TownSkin.HeadingFont;
                supplyText.color = TownSkin.Muted;
                supplyText.fontSize = 19f;
            }
        }
        Transform popChip = FindDeep(hudParent, "PopulationChip");
        if (popChip != null) popChip.gameObject.SetActive(false);
    }

    private void Update()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null) return;
        if (dayText != null && gm.day != lastDay)
        {
            lastDay = gm.day;
            dayText.text = gm.day.ToString();
        }
        if (moneyText != null && gm.money != lastMoney)
        {
            lastMoney = gm.money;
            moneyText.text = gm.money >= 999999 ? "无限" : gm.money.ToString();
        }
        if (goodsText != null && gm.goods != lastGoods)
        {
            lastGoods = gm.goods;
            goodsText.text = gm.goods >= 9999 ? "无限" : gm.goods.ToString();
        }
        if (populationText != null && gm.population != lastPopulation)
        {
            lastPopulation = gm.population;
            populationText.text = gm.population.ToString();
        }

        if (!restyledDirector)
        {
            if (objectiveCard != null)
            {
                objectiveCard.anchoredPosition = new Vector2(0f, -96f);
                objectiveCard.sizeDelta = new Vector2(Mathf.Min(820f, objectiveCard.sizeDelta.x), 58f);
            }
            if (supplyStrip != null)
            {
                supplyStrip.anchorMin = supplyStrip.anchorMax = new Vector2(1f, 1f);
                supplyStrip.pivot = new Vector2(1f, 1f);
                supplyStrip.anchoredPosition = new Vector2(-22f, -88f);
                supplyStrip.sizeDelta = new Vector2(460f, 38f);
            }
            if (objectiveCard != null || supplyStrip != null) restyledDirector = true;
        }

        BuildManager bm = BuildManager.Instance;
        if (bm != null)
        {
            if (moveButton != null && lastMoveMode != bm.IsInMoveMode)
            {
                lastMoveMode = bm.IsInMoveMode;
                TownSkin.SetButtonSprite(moveButton, lastMoveMode ? TownSkin.PrimarySprite : TownSkin.ButtonSprite);
            }
            if (demolishButton != null && lastDemolishMode != bm.IsInDemolishMode)
            {
                lastDemolishMode = bm.IsInDemolishMode;
                TownSkin.SetButtonSprite(demolishButton, lastDemolishMode ? TownSkin.DangerSprite : TownSkin.ButtonSprite);
            }
            if (undoButton != null) undoButton.interactable = !EconomyR3Mode.Enabled && bm.CanUndo;
            if (redoButton != null) redoButton.interactable = !EconomyR3Mode.Enabled && bm.CanRedo;
            if (clearButton != null) clearButton.interactable = bm.CanClearIsland;
        }
        if (buildButton != null)
        {
            bool building = gm.CurrentState == GameState.Building;
            TownSkin.SetButtonSprite(buildButton, building ? TownSkin.ButtonSprite : TownSkin.PrimarySprite);
        }
        if (!noteStamped) EnsureKiraStamp();
    }

    private void EnsureKiraStamp()
    {
        KiraController kira = KiraController.Instance;
        if (kira == null || kira.SuggestionKiraVisual == null) return;
        Transform note = kira.SuggestionKiraVisual.transform.Find("SuggestionNote");
        if (note == null) return;
        if (note.Find("KiraStamp") == null)
        {
            TextMeshProUGUI stamp = TownSkin.MakeText(note, "KiraStamp", "琪拉", 22f,
                new Vector2(-146f, 100f), new Vector2(90f, 26f), new Color(0.58f, 0.38f, 0.26f));
            stamp.enableWordWrapping = false;
        }
        if (kira.SuggestionText != null)
        {
            kira.SuggestionText.fontSize = 36f;
            kira.SuggestionText.lineSpacing = 8f;
        }
        noteStamped = true;
    }
}
