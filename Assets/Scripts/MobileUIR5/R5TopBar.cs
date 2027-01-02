using System.Collections.Generic;
using EconomyR3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MobileUIR5
{
    public class R5Card
    {
        public RectTransform root;
        public Image fill;
        public Image outline;
        public Image shadow;
        public Image shadow2;

        public static R5Card Build(Transform parent, string name, float radiusDesign, float u)
        {
            var c = new R5Card();
            c.root = R5UiKit.Rect(parent, name);
            RectTransform shadowRt = R5UiKit.Rect(c.root, "Shadow");
            shadowRt.anchorMin = Vector2.zero; shadowRt.anchorMax = Vector2.one;
            shadowRt.offsetMin = new Vector2(-6f * u, -9f * u);
            shadowRt.offsetMax = new Vector2(6f * u, 5f * u);
            Sprite soft = R5Glyphs.SoftRect(0.2f);
            Image si = shadowRt.gameObject.AddComponent<Image>();
            si.sprite = soft; si.type = Image.Type.Sliced; si.pixelsPerUnitMultiplier = 1f / (0.6f * u);
            si.color = R5Colors.Shadow; si.raycastTarget = false;
            c.shadow = si;
            c.fill = R5UiKit.Rect(c.root, "Fill").gameObject.AddComponent<Image>();
            var fr = (RectTransform)c.fill.transform;
            fr.anchorMin = Vector2.zero; fr.anchorMax = Vector2.one;
            fr.offsetMin = Vector2.zero; fr.offsetMax = Vector2.zero;
            c.fill.sprite = R5UiKit.SolidRounded;
            c.fill.type = Image.Type.Sliced;
            c.fill.pixelsPerUnitMultiplier = 1f / (Mathf.Max(0.1f, radiusDesign / 16f) * u);
            c.fill.color = R5Colors.Paper;
            c.fill.raycastTarget = true;
            c.outline = R5UiKit.Rect(c.root, "Outline").gameObject.AddComponent<Image>();
            var or = (RectTransform)c.outline.transform;
            or.anchorMin = Vector2.zero; or.anchorMax = Vector2.one;
            or.offsetMin = Vector2.zero; or.offsetMax = Vector2.zero;
            c.outline.sprite = R5UiKit.OutlineRounded;
            c.outline.type = Image.Type.Sliced;
            c.outline.pixelsPerUnitMultiplier = 1f / (Mathf.Max(0.1f, radiusDesign / 16f) * u);
            c.outline.color = R5Colors.A(R5Colors.PaperShade, 0.9f);
            c.outline.raycastTarget = false;
            return c;
        }
    }

    public class R5Popover
    {
        private R5MobileUI ui;
        private R5Card card;
        private TextMeshProUGUI titleText, bodyText;
        private CanvasGroup group;
        private float anim;
        private bool wantVisible;

        public bool Visible { get { return wantVisible; } }
        public RectTransform Root { get { return card != null ? card.root : null; } }

        public void Build(RectTransform parent, float u, R5MobileUI owner = null)
        {
            ui = owner;
            card = R5Card.Build(parent, "R5Popover", 28f, u);
            card.root.anchorMin = card.root.anchorMax = R5UiKit.BottomLeft;
            card.root.pivot = R5UiKit.TopLeft;
            group = R5UiKit.Group(card.root);
            group.alpha = 0f;
            group.blocksRaycasts = false;
            titleText = R5UiKit.Text(card.root, "Title", "", 30f * u, R5Colors.DeepInk, TextAlignmentOptions.Left, true, true);
            bodyText = R5UiKit.Text(card.root, "Body", "", 26f * u, R5Colors.DeepInk, TextAlignmentOptions.TopLeft, false, false, true);
            bodyText.lineSpacing = 8f;
            card.root.gameObject.SetActive(false);
        }

        public void Show(string title, string body, Vector2 topLeftBL, float width, float u)
        {
            if (card == null) return;
            card.root.gameObject.SetActive(true);
            wantVisible = true;
            titleText.text = title;
            bodyText.text = body;
            float pad = 30f * u;
            float titleH = 44f * u;
            float bodyH = Mathf.Max(60f * u, bodyText.GetPreferredValues(body, width - pad * 2f, 1000f).y);
            float h = pad + titleH + 6f * u + bodyH + pad;
            card.root.sizeDelta = new Vector2(width, h);
            float x = Mathf.Clamp(topLeftBL.x, 12f * u, ui.Meta.W - width - 12f * u);
            card.root.anchoredPosition = new Vector2(x, topLeftBL.y - 10f * u);
            R5UiKit.Place(titleText.rectTransform, R5UiKit.TopLeft, R5UiKit.TopLeft, pad, -pad, width - pad * 2f, titleH);
            R5UiKit.Place(bodyText.rectTransform, R5UiKit.TopLeft, R5UiKit.TopLeft, pad, -(pad + titleH + 4f * u), width - pad * 2f, bodyH);
            group.blocksRaycasts = true;
            anim = Mathf.Min(anim, 0.5f);
        }

        public void Hide()
        {
            if (!wantVisible) return;
            wantVisible = false;
            if (group != null) group.blocksRaycasts = false;
            anim = Mathf.Min(anim, 1f);
        }

        public void Tick(float dt)
        {
            if (card == null) return;
            if (wantVisible) anim = Mathf.MoveTowards(anim, 1f, dt / 0.14f);
            else anim = Mathf.MoveTowards(anim, 0f, dt / 0.12f);
            group.alpha = anim;
            if (!wantVisible && anim <= 0f && card.root.gameObject.activeSelf) card.root.gameObject.SetActive(false);
        }

        public void Destroy()
        {
            if (card != null && card.root != null) Object.Destroy(card.root.gameObject);
            card = null;
            wantVisible = false;
            anim = 0f;
        }
    }

    public class R5TopBar
    {
        private class ResBar
        {
            public string kind;
            public RectTransform root;
            public RectTransform visual;
            public TextMeshProUGUI value;
            public string lastText;
            public float pulse;
            public bool pulseGain;
            public Button button;
        }

        private R5MobileUI ui;
        private RectTransform root;
        private RectTransform dateRoot;
        private RectTransform clockHand;
        private Image clockTip;
        private TextMeshProUGUI dayText, timeText;
        private RectTransform resRoot;
        private readonly List<ResBar> bars = new List<ResBar>();
        private RectTransform rightRoot;
        private RectTransform comboBtn;
        private TextMeshProUGUI comboTitle, comboCount;
        private string comboLastLabel = "";
        private Button speedBtn, settingsBtn, demolishBtn;
        private RectTransform speedVisual, demolishVisual;
        private Image demolishRing;
        private bool demolishActive;
        private static Sprite demolishSprite;
        private TextMeshProUGUI speedBadge;
        private Image speedBadgeBg;
        private float speedBadgeDiameter;
        private string speedBadgeLastText;
        private float speedBadgeLastU;
        private R5Popover popover;
        private int openPopover = -1;
        private string lastDayLabel, lastTimeLabel;
        private float refreshTimer;
        private int popoverBarIndex = -1;
        private float popoverRefreshTimer;

        public R5TopBar(R5MobileUI owner)
        {
            ui = owner;
        }

        public void Layout(R5Metrics m)
        {
            if (root == null)
            {
                root = R5UiKit.Stretch(ui.hudLayer, "R5TopBar");
                root.SetAsFirstSibling();
            }
            for (int i = root.childCount - 1; i >= 0; i--) Object.Destroy(root.GetChild(i).gameObject);
            bars.Clear();
            popover = null;
            openPopover = -1;
            popoverBarIndex = -1;
            float u = m.u;

            // ---- date + clock (top-left)
            dateRoot = R5UiKit.Rect(root, "DateRoot");
            Sprite dateSp = R5Sprites.Get("date");
            float dateAspect = dateSp != null && dateSp.rect.height > 0 ? dateSp.rect.width / dateSp.rect.height : 1.956f;
            float dateH = 200f * u;
            float dateW = dateH * dateAspect;
            float leftX = Mathf.Max(0.028f * m.W, 40f * u);
            float topY = Mathf.Max(0.014f * m.H, 12f * u);
            R5UiKit.Place(dateRoot, R5UiKit.TopLeft, R5UiKit.TopLeft, leftX, -topY, dateW, dateH);
            RectTransform dateImgRt = R5UiKit.Rect(dateRoot, "DateImage");
            dateImgRt.anchorMin = Vector2.zero; dateImgRt.anchorMax = Vector2.one;
            dateImgRt.offsetMin = Vector2.zero; dateImgRt.offsetMax = Vector2.zero;
            R5UiKit.AddImage(dateImgRt, dateSp, Color.white, false);

            RectTransform clockRt = R5UiKit.Rect(dateRoot, "Clock");
            Sprite clockSp = R5Sprites.Get("clock");
            float clockH = 0.43f * dateW;
            float clockAspect = clockSp != null && clockSp.rect.height > 0 ? clockSp.rect.width / clockSp.rect.height : 1.01f;
            R5UiKit.Place(clockRt, R5UiKit.TopLeft, R5UiKit.Center, 0.247f * dateW, -0.492f * dateH, clockH * clockAspect, clockH);
            R5UiKit.AddImage(clockRt, clockSp, Color.white, false);
            clockHand = R5UiKit.Rect(clockRt, "Hand");
            clockHand.pivot = new Vector2(0.5f, 0.12f);
            clockHand.sizeDelta = new Vector2(4f * u, clockH * 0.40f);
            Image handImg = clockHand.gameObject.AddComponent<Image>();
            handImg.sprite = R5Glyphs.SoftRect(1f);
            handImg.type = Image.Type.Sliced;
            handImg.pixelsPerUnitMultiplier = 1f / (1.4f * u);
            handImg.color = R5Colors.DeepInk;
            handImg.raycastTarget = false;
            RectTransform tipRt = R5UiKit.Rect(clockHand, "Tip");
            tipRt.anchorMin = tipRt.anchorMax = new Vector2(0.5f, 1f);
            tipRt.anchoredPosition = Vector2.zero;
            tipRt.sizeDelta = new Vector2(14f * u, 14f * u);
            clockTip = R5UiKit.AddImage(tipRt, R5Glyphs.Dot(), R5Colors.Amber, false);

            dayText = R5UiKit.Text(dateRoot, "Day", "", 42f * u, R5Colors.DeepInk, TextAlignmentOptions.Center, true, true);
            R5UiKit.Place(dayText.rectTransform, R5UiKit.TopLeft, R5UiKit.Center, 0.72f * dateW, -0.33f * dateH, 0.52f * dateW, 60f * u);
            dayText.enableAutoSizing = true;
            dayText.fontSizeMin = 26f * u;
            dayText.fontSizeMax = 42f * u;
            dayText.enableWordWrapping = false;
            timeText = R5UiKit.Text(dateRoot, "Time", "", 40f * u, R5Colors.InkSoft, TextAlignmentOptions.Center, true, false);
            R5UiKit.Place(timeText.rectTransform, R5UiKit.TopLeft, R5UiKit.Center, 0.72f * dateW, -0.66f * dateH, 0.52f * dateW, 54f * u);
            timeText.enableAutoSizing = true;
            timeText.fontSizeMin = 24f * u;
            timeText.fontSizeMax = 40f * u;
            timeText.enableWordWrapping = false;

            // ---- resource bars (top-center): 资金 / 人口 / 库存 / 等级
            float gap = 16f * u;
            // 居中资源组需让开左上日期牌，避免压住 Day N 末位数字
            float resAvail = m.W - 2f * (leftX + dateW + 12f * u);
            float groupW = Mathf.Min(1280f * u, 0.60f * m.W, Mathf.Max(320f * u, resAvail));
            float pillW = (groupW - gap * 3f) / 4f;
            float pillH = 108f * u;
            resRoot = R5UiKit.Rect(root, "Resources");
            R5UiKit.Place(resRoot, R5UiKit.TopCenter, R5UiKit.TopCenter, 0f, -topY, groupW, pillH);
            string[] kinds = { "coins", "people", "goods", "xp" };
            for (int i = 0; i < 4; i++)
            {
                var bar = new ResBar { kind = kinds[i] };
                RectTransform pr = R5UiKit.Rect(resRoot, "Pill_" + kinds[i]);
                R5UiKit.Place(pr, R5UiKit.TopLeft, R5UiKit.TopLeft, i * (pillW + gap), 0f, pillW, pillH);
                bar.root = pr;
                int idx = i;
                bar.button = R5UiKit.MakeButton(pr, () => TogglePopover(idx), null);
                RectTransform visual = R5UiKit.Stretch(pr, "Visual");
                bar.visual = visual;
                RectTransform bg = R5UiKit.Rect(visual, "Bg");
                bg.anchorMin = Vector2.zero; bg.anchorMax = Vector2.one;
                bg.offsetMin = Vector2.zero; bg.offsetMax = Vector2.zero;
                R5UiKit.Sliced(bg, "resource", 0.766f * u, Color.white, false);
                Sprite pearl = R5Sprites.Get("pearl_resource");
                if (pearl != null)
                {
                    RectTransform prt = R5UiKit.Rect(visual, "Pearl");
                    float ph = 43f * 0.766f * u;
                    float pw = 60f * 0.766f * u;
                    R5UiKit.Place(prt, R5UiKit.BottomCenter, R5UiKit.BottomCenter, 0f, 2f * u, pw, ph);
                    R5UiKit.AddImage(prt, pearl, Color.white, false);
                }
                string iconName = kinds[i];
                RectTransform iconRt = R5UiKit.Rect(visual, "Icon");
                float iconH = 56f * u;
                Sprite dropSp = kinds[i] == "coins" ? R5DropArt.Icon("funds")
                    : kinds[i] == "goods" ? R5DropArt.Icon("goods")
                    : kinds[i] == "xp" ? R5DropArt.Icon("xp") : null;
                if (dropSp != null) R5UiKit.Icon(iconRt, dropSp, iconH, null);
                else R5UiKit.IconNamed(iconRt, iconName, iconH, null);
                R5UiKit.Place(iconRt, R5UiKit.CenterLeft, R5UiKit.CenterLeft, 24f * u, 2f * u, iconRt.sizeDelta.x, iconH);
                bar.value = R5UiKit.Text(visual, "Value", "", 42f * u, R5Colors.DeepInk, TextAlignmentOptions.Left, true, true);
                float vx = 28f * u + iconRt.sizeDelta.x + 8f * u;
                R5UiKit.Place(bar.value.rectTransform, R5UiKit.CenterLeft, R5UiKit.CenterLeft, vx, 2f * u, pillW - vx - 14f * u, 58f * u);
                bar.value.enableAutoSizing = true;
                bar.value.fontSizeMin = 24f * u;
                bar.value.fontSizeMax = 42f * u;
                bar.value.enableWordWrapping = false;
                bar.value.overflowMode = TextOverflowModes.Ellipsis;
                bars.Add(bar);
            }
            // 组合入口与 0/16 计数从正式界面隐藏，资源条保持居中

            // ---- right buttons (demolish left, speed middle, settings right)
            rightRoot = R5UiKit.Rect(root, "RightButtons");
            float visPx = 94f * u;
            float hitPx = visPx;
            float step = 112f * u;
            float rightW = step * 2f + hitPx;
            float rightX = Mathf.Max(0.040f * m.W, 56f * u);
            R5UiKit.Place(rightRoot, R5UiKit.TopRight, R5UiKit.TopRight, -rightX, -topY, rightW, hitPx);
            demolishBtn = R5UiKit.IconButton(rightRoot, "Demolish", "speed", visPx / u, hitPx / u, () => ui.OnDemolishButton(), u, "ui_click", 0.7f);
            R5UiKit.Place((RectTransform)demolishBtn.transform, R5UiKit.TopLeft, R5UiKit.TopLeft, 0f, 0f, hitPx, hitPx);
            demolishVisual = (RectTransform)demolishBtn.transform.Find("Visual");
            // 沿用倍速圆框，盖住双箭头后叠锤子图标
            RectTransform patchRt = R5UiKit.Rect(demolishVisual, "Patch");
            R5UiKit.Place(patchRt, R5UiKit.Center, R5UiKit.Center, 0f, 0f, 54f * u, 54f * u);
            R5UiKit.AddImage(patchRt, R5Glyphs.Circle(), R5Colors.Paper, false);
            if (demolishSprite == null) demolishSprite = Resources.Load<Sprite>("R1241/UI/ui_demolish");
            RectTransform hammerRt = R5UiKit.Rect(demolishVisual, "Hammer");
            R5UiKit.Place(hammerRt, R5UiKit.Center, R5UiKit.Center, 0f, 0f, 100f * u, 100f * u);
            Image hammerImg = R5UiKit.AddImage(hammerRt, demolishSprite, Color.white, false);
            hammerImg.type = Image.Type.Simple;
            hammerImg.preserveAspect = true;
            demolishRing = R5UiKit.AddImage(R5UiKit.Rect(demolishVisual, "ActiveRing"), R5Glyphs.Ring(), R5Colors.Teal, false);
            RectTransform demolishRingRt = demolishRing.rectTransform;
            demolishRingRt.anchorMin = Vector2.zero; demolishRingRt.anchorMax = Vector2.one;
            demolishRingRt.offsetMin = new Vector2(-9f * u, -9f * u);
            demolishRingRt.offsetMax = new Vector2(9f * u, 9f * u);
            demolishRing.gameObject.SetActive(false);
            demolishActive = false;
            speedBtn = R5UiKit.IconButton(rightRoot, "Speed", "speed", visPx / u, hitPx / u, () => ui.CycleSpeed(), u, "ui_click", 0.7f);
            R5UiKit.Place((RectTransform)speedBtn.transform, R5UiKit.TopLeft, R5UiKit.TopLeft, step, 0f, hitPx, hitPx);
            settingsBtn = R5UiKit.IconButton(rightRoot, "Settings", "settings", visPx / u, hitPx / u, () => ui.OpenSettings(), u, "ui_click", 0.7f);
            R5UiKit.Place((RectTransform)settingsBtn.transform, R5UiKit.TopLeft, R5UiKit.TopLeft, step * 2f, 0f, hitPx, hitPx);

            speedVisual = (RectTransform)speedBtn.transform.Find("Visual");
            RectTransform badge = R5UiKit.Rect(speedVisual, "SpeedBadge");
            float badgeD = 46f * u;
            R5UiKit.Place(badge, R5UiKit.TopRight, R5UiKit.TopRight, 6f * u, 4f * u, badgeD, badgeD);
            speedBadgeBg = R5UiKit.AddImage(badge, R5Glyphs.Circle(), R5Colors.PaperShade, false);
            R5UiKit.AddImage(R5UiKit.Rect(badge, "Ring"), R5Glyphs.Ring(), R5Colors.DeepInk, false);
            RectTransform ringRt = (RectTransform)badge.Find("Ring");
            ringRt.anchorMin = Vector2.zero; ringRt.anchorMax = Vector2.one; ringRt.offsetMin = Vector2.zero; ringRt.offsetMax = Vector2.zero;
            speedBadgeDiameter = badgeD;
            speedBadge = R5UiKit.Text(badge, "Text", R5TimeControl.Label, 20f * u, R5Colors.DeepInk, TextAlignmentOptions.Center, false, true);
            speedBadge.characterSpacing = -3f;
            speedBadge.enableWordWrapping = false;
            speedBadge.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            speedBadge.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            speedBadge.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            speedBadge.rectTransform.sizeDelta = new Vector2(badgeD, badgeD);
            speedBadge.rectTransform.anchoredPosition = Vector2.zero;
            speedBadgeLastText = null;
            speedBadgeLastU = 0f;

            // ---- popover
            popover = new R5Popover();
            popover.Build(root, u, ui);

            lastDayLabel = null;
            lastTimeLabel = null;
            refreshTimer = 0f;
            foreach (ResBar b in bars) b.lastText = null;
            RefreshSpeedBadge();
            Refresh(true);
        }

        public RectTransform GetBarRect(int index)
        {
            return index >= 0 && index < bars.Count ? bars[index].root : null;
        }

        public string DayLabelText { get { return dayText != null ? dayText.text : ""; } }
        public RectTransform DateRect { get { return dateRoot; } }
        public RectTransform ResourcesRect { get { return resRoot; } }

        public void CollectBounds(List<KeyValuePair<string, Rect>> outList, RectTransform space)
        {
            if (root == null || !root.gameObject.activeInHierarchy) return;
            if (dateRoot != null) R5Catalog.AddBounds(outList, "topbar.date", dateRoot, space);
            if (resRoot != null) R5Catalog.AddBounds(outList, "topbar.resources", resRoot, space);
            for (int i = 0; i < bars.Count; i++) R5Catalog.AddBounds(outList, "topbar.bar" + i, bars[i].root, space);
            if (comboBtn != null && comboBtn.gameObject.activeInHierarchy) R5Catalog.AddBounds(outList, "topbar.combo", comboBtn, space);
            if (rightRoot != null) R5Catalog.AddBounds(outList, "topbar.buttons", rightRoot, space);
            if (popover != null && popover.Visible && popover.Root != null) R5Catalog.AddBounds(outList, "topbar.popover", popover.Root, space);
        }

        private void TogglePopover(int index)
        {
            if (openPopover == index)
            {
                ClosePopover();
                return;
            }
            openPopover = index;
            popoverBarIndex = index;
            RefreshPopover(true);
        }

        public void ClosePopover()
        {
            if (openPopover < 0) return;
            openPopover = -1;
            popoverBarIndex = -1;
            if (popover != null) popover.Hide();
        }

        public bool PopoverVisible { get { return openPopover >= 0; } }

        private void RefreshPopover(bool force)
        {
            if (openPopover < 0 || popover == null) return;
            RectTransform barRt = GetBarRect(openPopover);
            if (barRt == null) return;
            float u = ui.Meta.u;
            Vector2 anchorBL = R5UiKit.SafeLocal(barRt, ui.safeRoot, new Vector2(0.5f, 0f));
            float width = 470f * u;
            string title, body;
            BuildPopoverText(openPopover, out title, out body);
            popover.Show(title, body, new Vector2(anchorBL.x - width * 0.5f, anchorBL.y), width, u);
        }

        private void BuildPopoverText(int index, out string title, out string body)
        {
            var snap = R5Data.Snapshot();
            if (snap != null)
            {
                if (index == 0)
                {
                    double grossRes = J.Num(snap, "today_gross_res");
                    double grossShop = J.Num(snap, "today_gross_shop");
                    double spend = J.Num(snap, "today_spend");
                    double funds = J.Num(snap, "funds");
                    double incMin = J.Num(snap, "income_per_min") + J.Num(snap, "shop_income_per_min");
                    title = "资金明细";
                    body = "当前资金  " + R5Fmt.Int(funds) + " 金\n" +
                           "今日收入  +" + R5Fmt.Num2(grossRes + grossShop) + "\n" +
                           "　住宅 +" + R5Fmt.Num2(grossRes) + "　商业 +" + R5Fmt.Num2(grossShop) + "\n" +
                           "今日支出  -" + R5Fmt.Num2(spend) + "\n" +
                           "每分钟收入  +" + R5Fmt.Num2(incMin) + "\n" +
                           "待领金币  +" + R5Fmt.Num2(J.Num(snap, "pending_funds")) + "（点击掉落领取）";
                }
                else if (index == 1)
                {
                    ER3Engine e = R5Data.Engine;
                    int res = e != null && e.active_res != null ? e.active_res.Count : 0;
                    title = "人口明细";
                    body = "总人口  " + R5Fmt.Int(J.Num(snap, "pop")) + "\n" +
                           "营业住宅  " + res + " 栋\n" +
                           "生活消耗  " + R5Fmt.Num2(J.Num(snap, "consume_per_min")) + " 货/分\n" +
                           "购物需求  " + R5Fmt.Num2(J.Num(snap, "demand_per_min")) + " 货/分";
                }
                else if (index == 2)
                {
                    title = "库存明细";
                    body = "库存  " + R5Fmt.Num2(J.Num(snap, "stock")) + " / " + R5Fmt.Int(J.Num(snap, "cap")) + "\n" +
                           "商品生产  +" + R5Fmt.Num2(J.Num(snap, "prod_per_min")) + " /分\n" +
                           "生活消耗  -" + R5Fmt.Num2(J.Num(snap, "consume_per_min")) + " /分\n" +
                           "商业销售  -" + R5Fmt.Num2(J.Num(snap, "sales_per_min")) + " /分\n" +
                           "购物需求  " + R5Fmt.Num2(J.Num(snap, "demand_per_min")) + " /分\n" +
                           "待领货物  +" + R5Fmt.Num2(J.Num(snap, "pending_goods")) + "（点击掉落领取）";
                }
                else
                {
                    int lv = J.Int(snap, "level", 1);
                    int maxLv = J.Int(snap, "max_level", 6);
                    double xp = J.Num(snap, "xp");
                    double next = J.Num(snap, "xp_level_next");
                    double pendingXp = J.Num(snap, "pending_xp");
                    title = "等级与经验";
                    body = "当前等级  Lv" + lv + (lv >= maxLv ? "（已满级）" : " / Lv" + maxLv) + "\n" +
                           "累计经验  " + R5Fmt.Num2(xp) + (lv >= maxLv ? "" : " / " + R5Fmt.Num2(next)) + "\n" +
                           (lv >= maxLv ? "" : "距离下一级  " + R5Fmt.Num2(Mathf.Max(0f, (float)(next - xp))) + "\n") +
                           "建造完成 +5 · 农田收获 +5\n" +
                           "待领经验  +" + R5Fmt.Num2(pendingXp) + "（点击掉落领取）\n" +
                           "升级与任务解锁新建筑，详见任务条";
                }
                return;
            }
            GameManager gm = GameManager.Instance;
            title = index == 0 ? "资金明细" : index == 1 ? "人口明细" : "库存明细";
            body = index == 0 ? "当前资金  " + (gm != null ? gm.money : 0) + " 金"
                 : index == 1 ? "总人口  " + (gm != null ? gm.population : 0)
                 : "当前库存  " + (gm != null ? gm.goods : 0) + " 货";
        }

        private const float PulseDur = 0.22f;

        public bool AnyPulseActive
        {
            get
            {
                for (int i = 0; i < bars.Count; i++) if (bars[i].pulse > 0f) return true;
                return false;
            }
        }

        public float PulseRemaining
        {
            get
            {
                float m = 0f;
                for (int i = 0; i < bars.Count; i++) if (bars[i].pulse > m) m = bars[i].pulse;
                return m;
            }
        }

        public void Tick(float dt)
        {
            if (root == null || ui == null) return;
            RefreshDemolishState();
            Refresh(false);
            if (popover != null)
            {
                popover.Tick(dt);
                if (openPopover >= 0)
                {
                    popoverRefreshTimer -= dt;
                    if (popoverRefreshTimer <= 0f)
                    {
                        popoverRefreshTimer = 0.25f;
                        RefreshPopover(false);
                    }
                }
            }
            for (int i = 0; i < bars.Count; i++)
            {
                ResBar b = bars[i];
                if (b.pulse > 0f)
                {
                    b.pulse -= dt;
                    float k = Mathf.Clamp01(1f - b.pulse / PulseDur);
                    float s = 1f + 0.09f * Mathf.Sin(k * Mathf.PI);
                    b.visual.localScale = new Vector3(s, s, 1f);
                    Color flash = b.pulseGain ? R5Colors.TealDark : R5Colors.CoralDark;
                    b.value.color = Color.Lerp(flash, R5Colors.DeepInk, k);
                    if (b.pulse <= 0f)
                    {
                        b.visual.localScale = Vector3.one;
                        b.value.color = R5Colors.DeepInk;
                    }
                }
            }
            RefreshSpeedBadge();
        }

        private void RefreshDemolishState()
        {
            bool active = ui.bm != null && ui.bm.IsInDemolishMode;
            if (active == demolishActive) return;
            demolishActive = active;
            if (demolishRing != null && demolishRing.gameObject.activeSelf != active)
                demolishRing.gameObject.SetActive(active);
        }

        public TextMeshProUGUI SpeedBadgeText { get { return speedBadge; } }
        public RectTransform SpeedBadgeRect { get { return speedBadge != null ? speedBadge.rectTransform : null; } }
        public float SpeedBadgeDiameter { get { return speedBadgeDiameter; } }

        public void RefreshSpeedBadge()
        {
            if (speedBadge == null) return;
            int idx = ui.SpeedIndex;
            string txt = R5TimeControl.Label;
            float u = ui.Meta.u;
            if (speedBadge.text != txt) speedBadge.text = txt;
            if (speedBadgeLastText != txt || Mathf.Abs(speedBadgeLastU - u) > 1e-4f)
            {
                speedBadgeLastText = txt;
                speedBadgeLastU = u;
                speedBadge.fontSize = 20f * u;
                speedBadge.rectTransform.sizeDelta = new Vector2(speedBadgeDiameter, speedBadgeDiameter);
                speedBadge.ForceMeshUpdate();
                Vector2 gc = Vector2.zero;
                var ti = speedBadge.textInfo;
                if (ti != null && ti.meshInfo != null)
                {
                    float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
                    int n = 0;
                    foreach (var mi in ti.meshInfo)
                    {
                        Vector3[] vs = mi.vertices;
                        if (vs == null) continue;
                        for (int i = 0; i < vs.Length; i++) { float x = vs[i].x, y = vs[i].y; if (x < minX) minX = x; if (x > maxX) maxX = x; if (y < minY) minY = y; if (y > maxY) maxY = y; n++; }
                    }
                    if (n > 0) gc = new Vector2((minX + maxX) * 0.5f, (minY + maxY) * 0.5f);
                }
                speedBadge.rectTransform.anchoredPosition = -gc;
            }
            Color bg = idx > 0 ? R5Colors.Teal : R5Colors.Paper;
            if (speedBadgeBg.color != bg) speedBadgeBg.color = bg;
            speedBadge.color = idx > 0 ? Color.white : R5Colors.DeepInk;
        }

        private void Refresh(bool force)
        {
            refreshTimer -= Time.unscaledDeltaTime;
            if (!force && refreshTimer > 0f) return;
            refreshTimer = 0.1f;

            int day = R5Data.CurrentDay();
            string dayLabel = R5Clock.DayName(day);
            if (dayLabel != lastDayLabel)
            {
                lastDayLabel = dayLabel;
                if (dayText != null) dayText.text = dayLabel;
            }
            int hour, minute;
            bool night;
            R5Clock.Map(R5Data.DayElapsed(), R5Data.DaySeconds(), R5Data.NightSeconds(), out hour, out minute, out night);
            if (clockHand != null)
            {
                // 12:00 at top (sun), 00:00 at bottom (moon), clockwise
                float frac = ((hour * 60f + minute) / 1440f);
                clockHand.localRotation = Quaternion.Euler(0f, 0f, (frac - 0.5f) * 360f);
            }
            if (clockTip != null) clockTip.color = night ? R5Colors.Hex("A9D4FF") : R5Colors.Amber;
            string timeLabel = R5Clock.Format(hour, minute);
            if (timeLabel != lastTimeLabel)
            {
                lastTimeLabel = timeLabel;
                if (timeText != null) timeText.text = timeLabel;
            }

            var snap = R5Data.Snapshot();
            string coinsTxt, peopleTxt, goodsTxt, xpTxt;
            if (snap != null)
            {
                coinsTxt = R5Fmt.Int(J.Num(snap, "funds"));
                peopleTxt = R5Fmt.Int(J.Num(snap, "pop"));
                goodsTxt = R5Fmt.Int(J.Num(snap, "stock")) + "/" + R5Fmt.Int(J.Num(snap, "cap"));
                xpTxt = "Lv" + J.Int(snap, "level", 1);
            }
            else
            {
                GameManager gm = GameManager.Instance;
                coinsTxt = gm != null ? gm.money.ToString() : "0";
                peopleTxt = gm != null ? gm.population.ToString() : "0";
                goodsTxt = gm != null ? gm.goods.ToString() : "0";
                xpTxt = "Lv1";
            }
            SetBar(0, coinsTxt);
            SetBar(1, peopleTxt);
            SetBar(2, goodsTxt);
            SetBar(3, xpTxt);
            RefreshComboCount();
        }

        public void PulseBar(int index)
        {
            if (index < 0 || index >= bars.Count) return;
            bars[index].pulse = PulseDur;
            bars[index].pulseGain = true;
        }

        private void RefreshComboCount()
        {
            if (comboCount == null) return;
            ER3Engine e = R5Data.Engine;
            int discovered = 0, total = 16;
            if (e != null && e.r12 != null)
            {
                total = e.r12.combos.Count;
                discovered = e.combo_discovered != null ? e.combo_discovered.Count : 0;
            }
            string label = discovered + "/" + total;
            if (label == comboLastLabel) return;
            comboLastLabel = label;
            comboCount.text = label;
        }

        public bool TryGetComboCenterSafe(out Vector2 c)
        {
            c = Vector2.zero;
            return comboBtn != null && comboBtn.gameObject.activeInHierarchy && ui.RectCenterSafe(comboBtn, out c);
        }

        private void SetBar(int i, string text)
        {
            if (i >= bars.Count) return;
            ResBar b = bars[i];
            if (b.value == null || b.lastText == text) return;
            if (b.lastText != null && !string.IsNullOrEmpty(b.lastText))
            {
                double a, c;
                double.TryParse(b.lastText.Replace("/", " ").Split(' ')[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out a);
                b.pulse = PulseDur;
                b.pulseGain = true;
            }
            b.lastText = text;
            b.value.text = text;
        }
    }
}
