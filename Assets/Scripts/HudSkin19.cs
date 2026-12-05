// HudSkin19.cs
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>Round 19 HUD：把日期、资源、人口收进一条状态栏，并按三套主题排布。</summary>
public class HudSkin19 : MonoBehaviour
{
    public static HudSkin19 Instance { get; private set; }

    private Canvas canvas;
    private Transform hudParent;
    private GameObject cluster;
    private Image clusterBg;
    private RectTransform dayTextRect;
    private RectTransform moneyIcon, moneyTextRect, goodsIcon, goodsTextRect;
    private TextMeshProUGUI moneyLabel, goodsLabel;
    private GameObject dayIcon;
    private GameObject objectiveCard;
    private RectTransform supplyRect, focusRect;
    private Button harvest, restock, trade, buildButton, demolishButton;
    private GameObject noteBacking;
    private TextMeshProUGUI suggestionText;
    private Image dayBarFill;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        SceneManager.sceneLoaded += (scene, mode) =>
        {
            if (scene.name != "SampleScene") return;
            new GameObject("[HudSkin19]").AddComponent<HudSkin19>();
        };
        if (SceneManager.GetActiveScene().name == "SampleScene")
            new GameObject("[HudSkin19]").AddComponent<HudSkin19>();
    }

    private void Awake()
    {
        Instance = this;
    }

    private IEnumerator Start()
    {
        yield return new WaitForSeconds(0.9f);
        Apply();
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.F7))
        {
            UiTheme19.Cycle();
            Debug.Log("UI theme -> " + UiTheme19.Active.Name);
        }
    }

    public static void RefreshAll()
    {
        if (Instance != null) Instance.Apply();
    }

    public void ApplyObjectiveLayout()
    {
        if (cluster == null) return;
        LayoutObjective(UiTheme19.Active);
    }

    private void Apply()
    {
        UIManager ui = UIManager.Instance;
        if (ui == null || ui.MainCanvas == null) return;
        canvas = ui.MainCanvas;
        hudParent = ui.InGameUIParent;
        if (hudParent == null) return;

        UiTheme19.Theme19 t = UiTheme19.Active;
        Cache();
        BuildCluster(t);
        StyleDay(t);
        StyleResources(t);
        StylePopulation(t);
        StyleBottom(t);
        StyleButtons(t);
        StyleNote(t);
        LayoutObjective(t);
    }

    private void Cache()
    {
        dayIcon = Find(hudParent, "Day_icon")?.gameObject;
        Transform day = Find(hudParent, "Day_text");
        Transform money = Find(hudParent, "Money_text");
        Transform goods = Find(hudParent, "Goods_text");
        dayTextRect = day as RectTransform;
        moneyTextRect = money as RectTransform;
        goodsTextRect = goods as RectTransform;
        moneyIcon = Find(hudParent, "Money_icon") as RectTransform;
        goodsIcon = Find(hudParent, "Goods_icon") as RectTransform;
        buildingButtonRefs();
    }

    private void BuildCluster(UiTheme19.Theme19 t)
    {
        if (cluster == null)
        {
            RectTransform root = UiKit.CreateRect("HudCluster19", hudParent);
            root.anchorMin = root.anchorMax = new Vector2(0f, 1f);
            root.pivot = new Vector2(0f, 1f);
            cluster = root.gameObject;
            clusterBg = UiKit.AddImage(root, t.Hud, Color.white);
            clusterBg.type = Image.Type.Sliced;
            clusterBg.pixelsPerUnitMultiplier = 1.6f;
            clusterBg.raycastTarget = false;
        }
        var rt = (RectTransform)cluster.transform;
        rt.sizeDelta = new Vector2(t.HudWidth, t.HudHeight);
        rt.anchoredPosition = new Vector2(16f, -10f);
        clusterBg.sprite = t.Hud;
        cluster.SetActive(true);

        if (dayTextRect != null && dayTextRect.parent != cluster.transform)
        {
            var d = dayTextRect;
            d.SetParent(cluster.transform, false);
            d.anchorMin = d.anchorMax = new Vector2(0f, 1f);
            d.pivot = new Vector2(0f, 1f);
        }
        if (moneyIcon != null && moneyIcon.parent != cluster.transform)
            Reparent(moneyIcon, cluster.transform);
        if (moneyTextRect != null && moneyTextRect.parent != cluster.transform)
            Reparent(moneyTextRect, cluster.transform);
        if (goodsIcon != null && goodsIcon.parent != cluster.transform)
            Reparent(goodsIcon, cluster.transform);
        if (goodsTextRect != null && goodsTextRect.parent != cluster.transform)
            Reparent(goodsTextRect, cluster.transform);

        moneyLabel = EnsureLabel("MoneyLabel19", "金币");
        goodsLabel = EnsureLabel("GoodsLabel19", "货物");
        if (dayIcon != null) dayIcon.SetActive(false);
        EnsureDivider("DividerA19", 0);
        EnsureDivider("DividerB19", 1);
        EnsureDivider("DividerC19", 2);
        EnsureDayPlate(t);
        EnsureDayProgress(t);
    }

    private void EnsureDayProgress(UiTheme19.Theme19 t)
    {
        Transform old = cluster.transform.Find("DayProgress19");
        RectTransform root;
        if (old == null)
        {
            root = UiKit.CreateRect("DayProgress19", cluster.transform);
            var bg = UiKit.AddImage(root, null, new Color(1f, 1f, 1f, 0.18f));
            bg.raycastTarget = false;
            var fillRT = UiKit.CreateRect("Fill", root);
            fillRT.anchorMin = Vector2.zero;
            fillRT.anchorMax = Vector2.one;
            fillRT.offsetMin = fillRT.offsetMax = Vector2.zero;
            dayBarFill = UiKit.AddImage(fillRT, MenuSpriteFactory.CreateSoftBand(8), t.Accent);
            dayBarFill.type = Image.Type.Filled;
            dayBarFill.fillMethod = Image.FillMethod.Horizontal;
            dayBarFill.fillOrigin = (int)Image.OriginHorizontal.Left;
            dayBarFill.fillAmount = 0f;
            dayBarFill.raycastTarget = false;
        }
        else
        {
            root = (RectTransform)old;
            dayBarFill = root.Find("Fill")?.GetComponent<Image>();
        }
        root.anchorMin = root.anchorMax = new Vector2(0f, 1f);
        root.pivot = new Vector2(0f, 1f);
        if (t.Id == UiTheme19.ThemeId.Washi)
        {
            root.anchoredPosition = new Vector2(22f, -96f);
            root.sizeDelta = new Vector2(82f, 4f);
        }
        else if (t.Id == UiTheme19.ThemeId.PictureBook)
        {
            root.anchoredPosition = new Vector2(18f, -108f);
            root.sizeDelta = new Vector2(120f, 4f);
        }
        else
        {
            root.anchoredPosition = new Vector2(30f, -90f);
            root.sizeDelta = new Vector2(120f, 3f);
        }
        if (dayBarFill != null) dayBarFill.color = t.Accent;
    }

    private void OnEnable()
    {
        GameManager.OnTimeUpdated += HandleTime;
    }

    private void OnDisable()
    {
        GameManager.OnTimeUpdated -= HandleTime;
    }

    private void HandleTime(float remaining, float duration)
    {
        if (dayBarFill == null) return;
        dayBarFill.fillAmount = Mathf.Clamp01(1f - remaining / Mathf.Max(1f, duration));
    }

    private void EnsureDayPlate(UiTheme19.Theme19 t)
    {
        Transform plate = cluster.transform.Find("DayPlate19");
        if (plate == null)
        {
            RectTransform rt = UiKit.CreateRect("DayPlate19", cluster.transform);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            var img = UiKit.AddImage(rt, t.Id == UiTheme19.ThemeId.Washi ? t.Stamp
                : t.Id == UiTheme19.ThemeId.PictureBook ? t.TabOn : null,
                Color.white);
            img.raycastTarget = false;
            plate = rt;
        }
        var pr = (RectTransform)plate;
        var pim = plate.GetComponent<Image>();
        pim.sprite = t.Id == UiTheme19.ThemeId.Washi ? t.Stamp
            : t.Id == UiTheme19.ThemeId.PictureBook ? t.TabOn : null;
        pim.color = Color.white;
        if (t.Id == UiTheme19.ThemeId.Washi)
        {
            pr.sizeDelta = new Vector2(94f, 94f);
            pr.anchoredPosition = new Vector2(16f, -10f);
        }
        else if (t.Id == UiTheme19.ThemeId.PictureBook)
        {
            pr.sizeDelta = new Vector2(136f, 94f);
            pr.anchoredPosition = new Vector2(8f, -8f);
            pim.color = t.Accent;
        }
        else
        {
            pr.sizeDelta = new Vector2(4f, 62f);
            pr.anchoredPosition = new Vector2(10f, -25f);
            pim.color = t.Accent;
        }
        if (dayTextRect != null) dayTextRect.SetAsLastSibling();
    }

    private TextMeshProUGUI EnsureLabel(string name, string content)
    {
        Transform old = cluster.transform.Find(name);
        if (old != null) return old.GetComponent<TextMeshProUGUI>();
        var text = UiKit.CreateText(cluster.transform, name, content, 20f, Vector2.zero,
            new Vector2(160f, 24f), UiTheme19.Active.Muted, TextAlignmentOptions.Left);
        text.enableWordWrapping = false;
        var rt = text.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        return text;
    }

    private void EnsureDivider(string name, int index)
    {
        Transform old = cluster.transform.Find(name);
        Image img;
        if (old == null)
        {
            var rt = UiKit.CreateRect(name, cluster.transform);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            img = UiKit.AddImage(rt, null, UiTheme19.Active.Accent2);
            img.raycastTarget = false;
        }
        else img = old.GetComponent<Image>();
        img.color = new Color(UiTheme19.Active.Accent2.r, UiTheme19.Active.Accent2.g,
            UiTheme19.Active.Accent2.b, 0.4f);
    }

    private void StyleDay(UiTheme19.Theme19 t)
    {
        if (dayTextRect == null) return;
        bool glass = t.Id == UiTheme19.ThemeId.NightGlass;
        var tmp = dayTextRect.GetComponent<TMP_Text>();
        if (tmp != null)
        {
            tmp.text = GameManager.Instance != null ? GameManager.Instance.day.ToString() : "1";
            tmp.fontSize = glass ? 46f : 42f;
            tmp.color = t.Id == UiTheme19.ThemeId.NightGlass ? t.Ink : new Color(1f, 0.97f, 0.93f);
            tmp.alignment = TextAlignmentOptions.Center;
        }
        if (t.Id == UiTheme19.ThemeId.Washi)
        {
            dayTextRect.sizeDelta = new Vector2(88f, 54f);
            dayTextRect.anchoredPosition = new Vector2(0f, 8f);
        }
        else if (t.Id == UiTheme19.ThemeId.PictureBook)
        {
            dayTextRect.sizeDelta = new Vector2(132f, 54f);
            dayTextRect.anchoredPosition = new Vector2(0f, 10f);
        }
        else
        {
            dayTextRect.sizeDelta = new Vector2(120f, 58f);
            dayTextRect.anchoredPosition = new Vector2(30f, -18f);
        }
        Transform plate = cluster.transform.Find("DayPlate19");
        if (plate != null && !glass)
        {
            dayTextRect.SetParent(plate, false);
            dayTextRect.anchorMin = dayTextRect.anchorMax = new Vector2(0.5f, 0.5f);
            dayTextRect.pivot = new Vector2(0.5f, 0.5f);
        }
        else
        {
            dayTextRect.SetParent(cluster.transform, false);
            dayTextRect.anchorMin = dayTextRect.anchorMax = new Vector2(0f, 1f);
            dayTextRect.pivot = new Vector2(0f, 1f);
        }
        EnsureDaySub(t, plate);
    }

    private void EnsureDaySub(UiTheme19.Theme19 t, Transform plate)
    {
        Transform parent = t.Id == UiTheme19.ThemeId.NightGlass ? cluster.transform : plate;
        if (parent == null) return;
        Transform old = Find(cluster.transform, "DaySub19");
        TextMeshProUGUI sub = old != null ? old.GetComponent<TextMeshProUGUI>()
            : UiKit.CreateText(parent, "DaySub19", "", 16f, Vector2.zero, new Vector2(70f, 22f));
        if (sub.transform.parent != parent) sub.transform.SetParent(parent, false);
        var rt = sub.rectTransform;
        rt.anchorMin = rt.anchorMax = t.Id == UiTheme19.ThemeId.NightGlass
            ? new Vector2(0f, 1f) : new Vector2(0.5f, 0f);
        rt.pivot = t.Id == UiTheme19.ThemeId.NightGlass
            ? new Vector2(0f, 1f) : new Vector2(0.5f, 0f);
        if (t.Id == UiTheme19.ThemeId.NightGlass)
        {
            sub.text = "DAY";
            sub.fontSize = 15f;
            sub.characterSpacing = 6f;
            sub.color = t.Accent;
            rt.anchoredPosition = new Vector2(32f, -62f);
            rt.sizeDelta = new Vector2(90f, 20f);
        }
        else
        {
            sub.text = "日";
            sub.fontSize = 16f;
            sub.color = new Color(1f, 0.95f, 0.88f, 0.9f);
            // 抬高避开印章圆环，原 6 会压到双环
            rt.anchoredPosition = new Vector2(0f, 20f);
            rt.sizeDelta = new Vector2(40f, 20f);
        }
        sub.alignment = t.Id == UiTheme19.ThemeId.NightGlass
            ? TextAlignmentOptions.Left : TextAlignmentOptions.Center;
        sub.enableWordWrapping = false;
        sub.raycastTarget = false;
    }

    private void StyleResources(UiTheme19.Theme19 t)
    {
        if (moneyIcon == null || moneyTextRect == null) return;
        bool glass = t.Id == UiTheme19.ThemeId.NightGlass;
        bool book = t.Id == UiTheme19.ThemeId.PictureBook;
        float icon = glass ? 44f : 52f;
        float y = glass ? -26f : -22f;
        Place(moneyIcon, new Vector2(glass ? 176f : 146f, y), new Vector2(icon, icon));
        Place(moneyTextRect, new Vector2(glass ? 224f : 204f, y + 2f), new Vector2(156f, 50f));
        Place(goodsIcon, new Vector2(glass ? 402f : 396f, y), new Vector2(icon, icon));
        Place(goodsTextRect, new Vector2(glass ? 450f : 454f, y + 2f), new Vector2(156f, 50f));
        SetText(moneyTextRect, glass ? 40f : 42f, t.HudText, TextAlignmentOptions.Left);
        SetText(goodsTextRect, glass ? 40f : 42f, t.HudText, TextAlignmentOptions.Left);
        if (moneyIcon != null) moneyIcon.GetComponent<Image>().preserveAspect = true;
        if (goodsIcon != null) goodsIcon.GetComponent<Image>().preserveAspect = true;

        Place(moneyLabel.rectTransform, new Vector2(glass ? 224f : 204f, glass ? -62f : -68f),
            new Vector2(150f, 24f));
        Place(goodsLabel.rectTransform, new Vector2(glass ? 450f : 454f, glass ? -62f : -68f),
            new Vector2(150f, 24f));
        moneyLabel.color = t.Muted;
        goodsLabel.color = t.Muted;
        moneyLabel.fontSize = 20f;
        goodsLabel.fontSize = 20f;

        Image da = Divider("DividerA19");
        Image db = Divider("DividerB19");
        Image dc = Divider("DividerC19");
        float dayDivider = glass ? 160f : 130f;
        float moneyDivider = glass ? 380f : 370f;
        float goodsDivider = glass ? 600f : 612f;
        if (da != null) PlaceDivider(da, dayDivider, glass ? 52f : 76f);
        if (db != null) PlaceDivider(db, moneyDivider, glass ? 52f : 76f);
        if (dc != null) PlaceDivider(dc, goodsDivider, glass ? 52f : 76f);
        var labels = t.Id == UiTheme19.ThemeId.NightGlass ? 0f : 1f;
        moneyLabel.alpha = labels;
        goodsLabel.alpha = labels;
    }

    private Image Divider(string name)
    {
        Transform t = cluster != null ? cluster.transform.Find(name) : null;
        return t != null ? t.GetComponent<Image>() : null;
    }

    private static void PlaceDivider(Image img, float x, float height)
    {
        var rt = img.rectTransform;
        rt.sizeDelta = new Vector2(2f, height);
        rt.anchoredPosition = new Vector2(x, -(UiTheme19.Active.HudHeight - height) * 0.5f);
    }

    private void StylePopulation(UiTheme19.Theme19 t)
    {
        Transform chip = Find(hudParent, "PopulationChip");
        if (chip == null) return;
        var rt = (RectTransform)chip;
        if (rt.parent != cluster.transform) Reparent(rt, cluster.transform);
        bool glass = t.Id == UiTheme19.ThemeId.NightGlass;
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(glass ? 640f : 676f, glass ? -18f : -22f);
        rt.sizeDelta = new Vector2(glass ? 150f : 188f, 76f);

        Transform bg = chip.Find("Bg");
        if (bg != null) bg.gameObject.SetActive(false);

        var icon = chip.Find("Icon") as RectTransform;
        if (icon != null)
        {
            var img = icon.GetComponent<Image>();
            if (img != null)
            {
                img.color = glass ? new Color(0.85f, 1f, 0.96f) : Color.white;
                img.preserveAspect = true;
            }
            icon.anchorMin = icon.anchorMax = new Vector2(0f, 0.5f);
            icon.pivot = new Vector2(0f, 0.5f);
            icon.anchoredPosition = new Vector2(0f, 0f);
            icon.sizeDelta = new Vector2(48f, 48f);
        }
        var count = chip.Find("Count") as RectTransform;
        if (count != null)
        {
            var text = count.GetComponent<TMP_Text>();
            if (text != null)
            {
                text.fontSize = glass ? 36f : 36f;
                text.color = t.HudText;
                text.alignment = TextAlignmentOptions.Left;
                text.enableWordWrapping = false;
            }
            count.anchorMin = count.anchorMax = new Vector2(0f, 0.5f);
            count.pivot = new Vector2(0f, 0.5f);
            count.anchoredPosition = new Vector2(56f, 7f);
            count.sizeDelta = new Vector2(124f, 38f);
        }
        var label = chip.Find("Label") as RectTransform;
        if (label != null)
        {
            var text = label.GetComponent<TMP_Text>();
            if (text != null)
            {
                text.color = t.Muted;
                text.alpha = glass ? 0f : 1f;
                text.fontSize = 17f;
                text.alignment = TextAlignmentOptions.Left;
            }
            label.anchorMin = label.anchorMax = new Vector2(0f, 0.5f);
            label.pivot = new Vector2(0f, 0.5f);
            label.anchoredPosition = new Vector2(58f, -20f);
            label.sizeDelta = new Vector2(110f, 22f);
        }
        var divider = chip.Find("Divider19");
        if (divider == null)
        {
            var dr = UiKit.CreateRect("Divider19", chip);
            var img = UiKit.AddImage(dr, null, new Color(t.Accent2.r, t.Accent2.g, t.Accent2.b, 0.4f));
            img.raycastTarget = false;
            divider = dr;
        }
        var drt = (RectTransform)divider;
        drt.anchorMin = drt.anchorMax = new Vector2(0f, 0.5f);
        drt.pivot = new Vector2(0f, 0.5f);
        drt.anchoredPosition = new Vector2(-10f, 0f);
        drt.sizeDelta = new Vector2(2f, 52f);
    }

    private void LayoutObjective(UiTheme19.Theme19 t)
    {
        Transform card = Find(hudParent, "ObjectiveCard");
        if (card == null) return;
        objectiveCard = card.gameObject;
        var rt = (RectTransform)card;
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(20f, -(t.HudHeight + 20f));
        // 只托底最小尺寸，让 HudDirector 按文案继续加宽/加高
        float minWidth = 690f;
        float minHeight = t.Id == UiTheme19.ThemeId.NightGlass ? 70f : 92f;
        rt.sizeDelta = new Vector2(Mathf.Max(rt.sizeDelta.x, minWidth),
            Mathf.Max(rt.sizeDelta.y, minHeight));
        var bg = card.GetComponent<Image>();
        if (bg != null)
        {
            bg.sprite = t.Banner;
            bg.type = Image.Type.Simple;
            bg.color = Color.white;
        }
        Transform dot = card.Find("Dot");
        if (dot != null)
        {
            var dr = (RectTransform)dot;
            dr.anchorMin = dr.anchorMax = new Vector2(0f, 0.5f);
            dr.pivot = new Vector2(0.5f, 0.5f);
            dr.anchoredPosition = new Vector2(42f, 0f);
            dr.sizeDelta = new Vector2(28f, 28f);
            var di = dot.GetComponent<Image>();
            if (di != null) di.color = t.Accent;
        }
        var text = card.Find("Text")?.GetComponent<TMP_Text>();
        if (text != null)
        {
            var tr = text.rectTransform;
            tr.anchorMin = tr.anchorMax = new Vector2(0f, 0.5f);
            tr.pivot = new Vector2(0f, 0.5f);
            tr.anchoredPosition = new Vector2(72f, 0f);
            tr.sizeDelta = new Vector2(rt.sizeDelta.x - 104f, Mathf.Max(24f, rt.sizeDelta.y - 14f));
            text.color = t.Ink;
            text.fontSize = t.Id == UiTheme19.ThemeId.NightGlass ? 27f
                : t.Id == UiTheme19.ThemeId.PictureBook ? 30f : 29f;
            text.alignment = TextAlignmentOptions.Left;
        }
    }

    private void StyleBottom(UiTheme19.Theme19 t)
    {
        supplyRect = Find(hudParent, "SupplyStrip") as RectTransform;
        focusRect = Find(hudParent, "FocusChip") as RectTransform;
        bool glass = t.Id == UiTheme19.ThemeId.NightGlass;
        if (supplyRect != null)
        {
            supplyRect.anchorMin = supplyRect.anchorMax = new Vector2(1f, 1f);
            supplyRect.pivot = new Vector2(1f, 1f);
            supplyRect.anchoredPosition = new Vector2(-24f, -96f);
            supplyRect.sizeDelta = new Vector2(648f, 44f);
            var img = supplyRect.GetComponent<Image>();
            if (img != null)
            {
                img.sprite = t.Id == UiTheme19.ThemeId.Washi ? t.Button : UiKit.ButtonSprite;
                img.type = Image.Type.Sliced;
                img.color = glass ? new Color(0.06f, 0.1f, 0.13f, 0.94f)
                    : t.Id == UiTheme19.ThemeId.Washi ? Color.white : new Color(1f, 0.97f, 0.9f, 1f);
            }
            var text = supplyRect.Find("Text")?.GetComponent<TMP_Text>();
            if (text != null)
            {
                // 缺粮时句子最长；自适应防止顶到屏幕右缘
                text.rectTransform.sizeDelta = new Vector2(600f, 36f);
                text.enableAutoSizing = true;
                text.fontSizeMin = 16f;
                text.fontSizeMax = 22f;
                text.color = glass ? t.Ink : new Color(0.33f, 0.28f, 0.22f);
            }
        }
        if (focusRect != null)
        {
            focusRect.anchorMin = focusRect.anchorMax = new Vector2(1f, 1f);
            focusRect.pivot = new Vector2(1f, 1f);
            focusRect.anchoredPosition = new Vector2(-24f, -148f);
            focusRect.sizeDelta = new Vector2(180f, 44f);
            var img = focusRect.GetComponent<Image>();
            if (img != null)
            {
                img.sprite = t.Id == UiTheme19.ThemeId.Washi ? t.Button : UiKit.ButtonSprite;
                img.type = Image.Type.Sliced;
                img.color = glass ? new Color(0.06f, 0.12f, 0.14f, 0.92f)
                    : t.Id == UiTheme19.ThemeId.Washi ? Color.white : new Color(0.93f, 0.98f, 0.92f, 1f);
            }
            var text = focusRect.Find("Text")?.GetComponent<TMP_Text>();
            if (text != null) { text.color = glass ? t.Accent : new Color(0.18f, 0.45f, 0.4f); text.fontSize = 21f; }
        }

        harvest = FindButton("收获全部");
        restock = FindButton("补货全部");
        trade = FindButton("外销余货");
        StyleChipButton(harvest, new Vector2(-110f, 60f), t);
        StyleChipButton(restock, new Vector2(104f, 60f), t);
        StyleChipButton(trade, new Vector2(310f, 60f), t);
    }

    private void StyleChipButton(Button b, Vector2 pos, UiTheme19.Theme19 t)
    {
        if (b == null) return;
        var rt = (RectTransform)b.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(196f, 56f);
        var img = b.GetComponent<Image>();
        if (img != null)
        {
            img.sprite = t.Id == UiTheme19.ThemeId.Washi ? t.Button : UiKit.ButtonSprite;
            img.type = Image.Type.Sliced;
            img.color = t.Id == UiTheme19.ThemeId.NightGlass
                ? new Color(0.08f, 0.14f, 0.18f, 0.96f)
                : t.Id == UiTheme19.ThemeId.Washi ? Color.white : new Color(1f, 0.965f, 0.89f, 1f);
        }
        var text = b.GetComponentInChildren<TMP_Text>(true);
        if (text != null)
        {
            text.color = t.Id == UiTheme19.ThemeId.NightGlass ? new Color(0.92f, 0.97f, 0.96f) : t.Ink;
            text.fontSize = 24f;
        }
    }

    private void StyleButtons(UiTheme19.Theme19 t)
    {
        bool washi = t.Id == UiTheme19.ThemeId.Washi;
        if (buildButton != null)
        {
            var rt = (RectTransform)buildButton.transform;
            if (washi)
            {
                rt.sizeDelta = new Vector2(200f, 72f);
                rt.anchoredPosition = new Vector2(-116f, 56f);
            }
            else
            {
                rt.sizeDelta = new Vector2(t.BuildButtonSize, t.BuildButtonSize);
                rt.anchoredPosition = new Vector2(-108f, 112f);
            }
            var img = buildButton.GetComponent<Image>();
            if (img != null)
            {
                img.sprite = washi ? t.Button : t.Build;
                img.type = washi ? Image.Type.Sliced : Image.Type.Simple;
                img.color = Color.white;
            }
            var label = buildButton.GetComponentInChildren<TMP_Text>(true);
            if (label != null)
            {
                label.text = "建造";
                label.fontSize = washi ? 30f : 38f;
                label.color = washi ? t.Ink : Color.white;
            }
        }
        if (demolishButton != null)
        {
            var rt = (RectTransform)demolishButton.transform;
            if (washi)
            {
                rt.sizeDelta = new Vector2(168f, 60f);
                rt.anchoredPosition = new Vector2(-132f, 132f);
            }
            else
            {
                rt.sizeDelta = new Vector2(104f, 104f);
                rt.anchoredPosition = new Vector2(-96f, 246f);
            }
            var img = demolishButton.GetComponent<Image>();
            if (img != null)
            {
                img.sprite = washi ? t.Button : t.Build;
                img.type = washi ? Image.Type.Sliced : Image.Type.Simple;
                img.color = washi ? Color.white
                    : t.Id == UiTheme19.ThemeId.PictureBook
                        ? new Color(0.64f, 0.72f, 0.76f)
                        : new Color(0.35f, 0.45f, 0.48f);
            }
            var label = demolishButton.GetComponentInChildren<TMP_Text>(true);
            if (label != null) { label.fontSize = washi ? 24f : 26f; label.color = washi ? t.Ink : Color.white; }
        }
    }

    private void StyleNote(UiTheme19.Theme19 t)
    {
        KiraController kira = KiraController.Instance;
        if (kira == null || kira.SuggestionKiraVisual == null) return;
        Transform note = kira.SuggestionKiraVisual.transform.Find("SuggestionNote");
        if (note == null) return;
        suggestionText = kira.SuggestionText;
        if (suggestionText != null)
        {
            // 便签本身是奶油纸，三套主题都保持深色字
            suggestionText.color = new Color(0.24f, 0.19f, 0.15f);
            suggestionText.fontSize = 36f;
            suggestionText.lineSpacing = 8f;
        }
        var nr = (RectTransform)note;
        if (noteBacking == null)
        {
            var rt = UiKit.CreateRect("NoteBacking19", note.parent);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            var img = UiKit.AddImage(rt, t.Panel, Color.white);
            img.type = Image.Type.Sliced;
            img.raycastTarget = false;
            noteBacking = rt.gameObject;
        }
        var br = (RectTransform)noteBacking.transform;
        br.SetSiblingIndex(Mathf.Max(0, note.GetSiblingIndex()));
        br.anchoredPosition = nr.anchoredPosition;
        br.sizeDelta = nr.sizeDelta + new Vector2(34f, 30f);
        var bg = noteBacking.GetComponent<Image>();
        bg.sprite = t.Panel;
        bg.color = t.Id == UiTheme19.ThemeId.NightGlass
            ? new Color(0.06f, 0.11f, 0.15f, 0.9f)
            : t.Id == UiTheme19.ThemeId.PictureBook
                ? new Color(1f, 0.97f, 0.9f, 0.98f)
                : new Color(0.34f, 0.24f, 0.17f, 0.95f);
        if (note.Find("KiraStamp") == null)
        {
            var stamp = UiKit.CreateText(note, "KiraStamp", "琪拉", 20f,
                new Vector2(-146f, 100f), new Vector2(90f, 26f), t.Id == UiTheme19.ThemeId.Washi
                    ? new Color(0.79f, 0.63f, 0.35f) : t.Accent, TextAlignmentOptions.Left);
            stamp.enableWordWrapping = false;
        }
        else
        {
            var stamp = note.Find("KiraStamp").GetComponent<TMP_Text>();
            stamp.color = t.Id == UiTheme19.ThemeId.Washi ? new Color(0.79f, 0.63f, 0.35f) : t.Accent;
        }
    }

    private void buildingButtonRefs()
    {
        buildButton = Find(hudParent, "Button")?.GetComponent<Button>();
        demolishButton = Find(hudParent, "DemolishButton")?.GetComponent<Button>();
    }

    private Button FindButton(string label)
    {
        foreach (var b in hudParent.GetComponentsInChildren<Button>(true))
        {
            var text = b.GetComponentInChildren<TMP_Text>(true);
            if (text != null && text.text == label) return b;
        }
        return null;
    }

    private static void Reparent(RectTransform rt, Transform parent)
    {
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
    }

    private static void Place(RectTransform rt, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    private static void SetText(RectTransform rt, float size, Color color, TextAlignmentOptions align)
    {
        var text = rt.GetComponent<TMP_Text>();
        if (text == null) return;
        text.fontSize = size;
        text.color = color;
        text.alignment = align;
        text.enableWordWrapping = false;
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
