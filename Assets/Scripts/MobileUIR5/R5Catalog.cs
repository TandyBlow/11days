using System;
using System.Collections.Generic;
using EconomyR3;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MobileUIR5
{
    public class R5SwipeHandler : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public Action<PointerEventData> onBegin, onDrag, onEnd;

        public void OnBeginDrag(PointerEventData eventData) { if (onBegin != null) onBegin(eventData); }
        public void OnDrag(PointerEventData eventData) { if (onDrag != null) onDrag(eventData); }
        public void OnEndDrag(PointerEventData eventData) { if (onEnd != null) onEnd(eventData); }
    }

    public class R5TabRef
    {
        public string cat;
        public RectTransform root;
        public RectTransform visual;
        public Image bg;
        public Image icon;
        public TextMeshProUGUI label;
    }

    public class R5CardRef
    {
        public R5CatalogItem item;
        public int page;
        public RectTransform root;
        public RectTransform visual;
        public Image thumb;
        public Image lockIcon;
        public Image costIcon;
        public Image gridIcon;
        public Image trueBadge;
        public TextMeshProUGUI name;
        public TextMeshProUGUI cost;
        public TextMeshProUGUI size;
        public TextMeshProUGUI lockText;
        public RectTransform infoBtn;
    }

    public class R5Catalog
    {
        private R5MobileUI ui;
        private RectTransform root;
        private CanvasGroup rootGroup;
        private RectTransform sheet;
        private float paperW, paperH, sheetH;
        private float viewW, cardW, cardH, u;
        private RectTransform tabsRoot;
        private readonly List<R5TabRef> tabs = new List<R5TabRef>();
        private RectTransform viewport;
        private RectTransform strip;
        private readonly List<R5CardRef> cards = new List<R5CardRef>();
        private RectTransform dotsRoot;
        private readonly List<Image> dots = new List<Image>();
        private Image nextArrowCircle = null;
        private Button trueToggleBtn;
        private TextMeshProUGUI trueToggleText;
        private Image trueToggleBg;
        private int infoIndex = -1;
        private RectTransform infoPopup;
        private RectTransform infoBox;
        private TextMeshProUGUI infoTitle;
        private TextMeshProUGUI infoText;
        private RectTransform infoCloseRt;
        private RectTransform infoComboStrip;
        private RectTransform closeRt;

        public bool IsOpen { get; private set; }
        public int SelectedCat { get; private set; }
        public int SelectedPage { get { return SelectedCat >= 0 && SelectedCat < pagesByCat.Length ? pagesByCat[SelectedCat] : 0; } }
        private readonly int[] pagesByCat = new int[6];
        private readonly int[] pageCountByCat = new int[6];
        public bool trueOn;
        private float anim;
        private float sheetOffset;
        private List<R5CatalogItem> items = new List<R5CatalogItem>();
        private int pages = 1;
        private float stripX, targetStripX, velocity;
        private bool dragging;
        private float dragStartX;
        private float dragStartStrip;
        private bool movedEnough;
        private float refreshTimer;
        private float lastU;
        private bool ngPlusShown;
        private int lastDay = -1;
        private float pressPulse;

        public R5Catalog(R5MobileUI owner)
        {
            ui = owner;
            SelectedCat = 0;
        }

        private void EnsureRoot()
        {
            if (root != null) return;
            root = R5UiKit.Stretch(ui.hudLayer, "R5Catalog");
            rootGroup = R5UiKit.Group(root);
            rootGroup.blocksRaycasts = false;
            root.gameObject.SetActive(false);
        }

        public void Layout(R5Metrics m)
        {
            EnsureRoot();
            u = m.u;
            lastU = u;
            for (int i = root.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(root.GetChild(i).gameObject);
            tabs.Clear();
            cards.Clear();
            dots.Clear();
            nextArrowCircle = null;
            trueToggleBtn = null;
            infoIndex = -1;
            infoPopup = null;
            infoBox = null;
            infoTitle = null;
            infoText = null;
            infoCloseRt = null;
            infoComboStrip = null;
            closeRt = null;

            paperW = 0.897f * m.W;
            paperH = 418f * u;
            sheetH = paperH + 92f * u;
            float tabsH = 92f * u;
            float tabsBottomY = paperH - 26f * u;

            sheet = R5UiKit.Rect(root, "Sheet");
            R5UiKit.Place(sheet, R5UiKit.BottomCenter, R5UiKit.BottomCenter, 0f, 4f * u, paperW, sheetH);

            // paper panel
            RectTransform paper = R5UiKit.Rect(sheet, "Paper");
            R5UiKit.Place(paper, R5UiKit.BottomLeft, R5UiKit.BottomLeft, 0f, 0f, paperW, paperH);
            R5UiKit.Sliced(paper, "drawer", 0.85f * u, Color.white, true);
            Sprite pearl = R5Sprites.Get("pearl_drawer");
            if (pearl != null)
            {
                RectTransform prt = R5UiKit.Rect(paper, "Pearl");
                R5UiKit.Place(prt, R5UiKit.BottomCenter, R5UiKit.BottomCenter, 0f, 1f * u, 72f * 0.85f * u, 56f * 0.85f * u);
                R5UiKit.AddImage(prt, pearl, Color.white, false);
            }

            // tabs
            bool ng = R5Data.R3 ? R5Data.IsNgPlus() : (GameManager.Instance != null && GameManager.Instance.isNewGamePlus);
            ngPlusShown = ng;
            float headerY = -(sheetH - ((paperH - 26f * u) + tabsH * 0.5f)); // aligns with tab row center
            float tabsLeft = 92f * u;
            float closeSpace = (132f + (ng ? 144f : 0f)) * u;
            float gap = 14f * u;
            float avail = paperW - tabsLeft - closeSpace;
            // 尺寸按原图可见拱形内宽计算：两侧 70px 是描边/浪花，不参与内容可用宽度
            const float ArchInsetPx = 70f, ArchOverhangPx = 30f, TabPadXPx = 14f, IconGapPx = 6f;
            float baseFont = 26f * u;
            float baseIconH = 40f * u;
            tabsRoot = R5UiKit.Rect(sheet, "Tabs");
            R5UiKit.Place(tabsRoot, R5UiKit.BottomLeft, R5UiKit.BottomLeft, tabsLeft, tabsBottomY, avail, tabsH);
            float[] textW = new float[6];
            float[] iconAspect = new float[6];
            for (int i = 0; i < 6; i++)
            {
                string cat = R5Data.Categories[i];
                string title = R5Data.CategoryTitle(cat);
                var tab = new R5TabRef { cat = cat };
                RectTransform tr = R5UiKit.Rect(tabsRoot, "Tab_" + cat);
                R5UiKit.Place(tr, R5UiKit.BottomLeft, R5UiKit.BottomLeft, 0f, 0f, 1f, tabsH);
                tab.root = tr;
                int idx = i;
                R5UiKit.MakeButton(tr, () => OnTabClick(idx), "ui_click", 0.55f);
                RectTransform tv = R5UiKit.Stretch(tr, "Visual");
                tab.visual = tv;
                RectTransform bgRt = R5UiKit.Rect(tv, "Bg");
                R5UiKit.Place(bgRt, R5UiKit.BottomCenter, R5UiKit.BottomCenter, 0f, -4f * u, 1f, tabsH);
                tab.bg = R5UiKit.Sliced(bgRt, "tab_off", 0.70f * u, Color.white, false);
                RectTransform ir = R5UiKit.Rect(tv, "Icon");
                tab.icon = R5UiKit.IconNamed(ir, R5Data.CategoryIcon(cat), baseIconH, null);
                Sprite ic = tab.icon.sprite;
                iconAspect[i] = ic != null && ic.rect.height > 0f ? ic.rect.width / ic.rect.height : 1f;
                tab.label = R5UiKit.Text(tv, "Label", title, baseFont, R5Colors.DeepInk, TextAlignmentOptions.Left, false, true);
                tab.label.enableAutoSizing = false;
                tab.label.enableWordWrapping = false;
                tab.label.overflowMode = TextOverflowModes.Overflow;
                float prefW = tab.label.GetPreferredValues(title).x;
                textW[i] = prefW > 1f ? prefW : baseFont * title.Length;
                R5PressFx fx = tr.gameObject.AddComponent<R5PressFx>();
                fx.visual = tv;
                fx.button = tr.GetComponent<Button>();
                tabs.Add(tab);
            }
            // 可用宽度不足时只整体等比缩小图标与字号，内边距保持不变
            float sumContent = 0f;
            for (int i = 0; i < 6; i++) sumContent += baseIconH * iconAspect[i] + IconGapPx * u + textW[i];
            float fixedTotal = 6f * (2f * TabPadXPx * u + 2f * ArchInsetPx * u - 2f * ArchOverhangPx * u) + gap * 5f;
            float scale = Mathf.Clamp01((avail - fixedTotal) / Mathf.Max(1f, sumContent));
            float fontPx = baseFont * scale;
            float iconH = baseIconH * scale;
            float iconGap = IconGapPx * u * scale;
            float tx = 0f;
            for (int i = 0; i < 6; i++)
            {
                R5TabRef tab = tabs[i];
                float iconW = iconH * iconAspect[i];
                float scaledTextW = textW[i] * scale;
                float contentW = iconW + iconGap + scaledTextW;
                float bgW = contentW + 2f * TabPadXPx * u + 2f * ArchInsetPx * u;
                float slotW = bgW - 2f * ArchOverhangPx * u;
                if (scale < 0.999f) tab.label.fontSize = fontPx;
                R5UiKit.Place(tab.root, R5UiKit.BottomLeft, R5UiKit.BottomLeft, tx, 0f, slotW, tabsH);
                R5UiKit.Place((RectTransform)tab.bg.transform, R5UiKit.BottomCenter, R5UiKit.BottomCenter, 0f, -4f * u, bgW, tabsH);
                float left = -contentW * 0.5f;
                R5UiKit.Place((RectTransform)tab.icon.transform, R5UiKit.Center, R5UiKit.CenterLeft, left, 0f, iconW, iconH);
                R5UiKit.Place(tab.label.rectTransform, R5UiKit.Center, R5UiKit.CenterLeft, left + iconW + iconGap, 0f, scaledTextW + 8f * u, 50f * u);
                tx += slotW + gap;
            }

            // close button
            Button closeBtn = R5UiKit.IconButton(sheet, "Close", "close", 74f, 112f, () => Close(), u, "ui_click", 0.7f);
            closeRt = (RectTransform)closeBtn.transform;
            R5UiKit.Place(closeRt, R5UiKit.TopLeft, R5UiKit.Center, paperW - 66f * u, headerY, 112f * u, 112f * u);

            // NG+ true toggle
            if (ng)
            {
                RectTransform tt = R5UiKit.Rect(sheet, "TrueToggle");
                R5UiKit.Place(tt, R5UiKit.TopLeft, R5UiKit.Center, paperW - 196f * u, headerY, 124f * u, 56f * u);
                trueToggleBtn = R5UiKit.MakeButton(tt, OnTrueToggle, "ui_click", 0.55f);
                RectTransform tv = R5UiKit.Stretch(tt, "Visual");
                trueToggleBg = R5UiKit.SlicedSprite(tv, R5Glyphs.SoftRect(1f), 1.4f * u, R5Colors.PaperShade, false);
                trueToggleText = R5UiKit.Text(tv, "Label", "真建筑", 25f * u, R5Colors.DeepInk, TextAlignmentOptions.Center, false, true);
                trueToggleText.rectTransform.anchorMin = Vector2.zero; trueToggleText.rectTransform.anchorMax = Vector2.one;
                trueToggleText.rectTransform.offsetMin = Vector2.zero; trueToggleText.rectTransform.offsetMax = Vector2.zero;
                R5PressFx fx = tt.gameObject.AddComponent<R5PressFx>();
                fx.visual = tv;
                fx.button = trueToggleBtn;
            }

            // cards viewport
            float viewX = 0.085f * paperW;
            viewW = 0.82f * paperW;
            cardW = viewW / 5f;
            cardH = paperH - 48f * u - 54f * u;
            viewport = R5UiKit.Rect(sheet, "Viewport");
            R5UiKit.Place(viewport, R5UiKit.BottomLeft, R5UiKit.BottomLeft, viewX, 54f * u, viewW, cardH);
            Image vpRay = viewport.gameObject.AddComponent<Image>();
            vpRay.color = new Color(0f, 0f, 0f, 0f);
            vpRay.raycastTarget = true;
            viewport.gameObject.AddComponent<RectMask2D>();
            R5SwipeHandler swipe = viewport.gameObject.AddComponent<R5SwipeHandler>();
            swipe.onBegin = OnSwipeBegin;
            swipe.onDrag = OnSwipeDrag;
            swipe.onEnd = OnSwipeEnd;
            strip = R5UiKit.Rect(viewport, "Strip");
            R5UiKit.Place(strip, R5UiKit.BottomLeft, R5UiKit.BottomLeft, 0f, 0f, viewW, cardH);

            // dots
            dotsRoot = R5UiKit.Rect(sheet, "Dots");
            R5UiKit.Place(dotsRoot, R5UiKit.BottomCenter, R5UiKit.BottomCenter, 0f, 22f * u, 200f * u, 20f * u);

            // next arrow
            RectTransform nextRt = R5UiKit.Rect(sheet, "NextPage");
            R5UiKit.Place(nextRt, R5UiKit.BottomLeft, R5UiKit.Center, paperW - 58f * u, 54f * u + cardH * 0.42f, 112f * u, 112f * u);
            R5UiKit.MakeButton(nextRt, OnNextClick, "ui_click", 0.6f);
            RectTransform nv = R5UiKit.Stretch(nextRt, "Visual");
            RectTransform circleRt = R5UiKit.Rect(nv, "Circle");
            circleRt.sizeDelta = new Vector2(84f * u, 84f * u);
            nextArrowCircle = R5UiKit.AddImage(circleRt, R5Glyphs.Circle(), R5Colors.Teal, false);
            RectTransform chevRt = R5UiKit.Rect(circleRt, "Chevron");
            chevRt.sizeDelta = new Vector2(44f * u, 44f * u);
            R5UiKit.AddImage(chevRt, R5Glyphs.Chevron(0), Color.white, false);
            R5PressFx nfx = nextRt.gameObject.AddComponent<R5PressFx>();
            nfx.visual = nv;
            nfx.button = nextRt.GetComponent<Button>();

            anim = IsOpen ? 1f : 0f;
            ApplyAnim();
            RefreshTabs();
            RefreshItems();
        }

        private void OnTabClick(int idx)
        {
            if (SelectedCat == idx) return;
            SelectedCat = idx;
            RefreshTabs();
            RefreshItems();
            pressPulse = 0.18f;
        }

        public bool InfoOpen { get { return infoIndex >= 0; } }
        public string InfoTitle { get { return infoTitle != null ? infoTitle.text : ""; } }
        public string InfoText { get { return infoText != null ? infoText.text : ""; } }

        public bool TryGetInfoBtnCenterSafe(int cardIndex, out Vector2 c)
        {
            c = Vector2.zero;
            if (cardIndex < 0 || cardIndex >= cards.Count) return false;
            RectTransform rt = cards[cardIndex].infoBtn;
            return rt != null && ui.RectCenterSafe(rt, out c);
        }

        public bool TryGetInfoCloseCenterSafe(out Vector2 c)
        {
            c = Vector2.zero;
            return infoCloseRt != null && infoCloseRt.gameObject.activeInHierarchy && ui.RectCenterSafe(infoCloseRt, out c);
        }

        private void OnInfoClick(R5CatalogItem item, int cardIndex)
        {
            if (item == null) return;
            EnsureInfoPopup();
            infoIndex = cardIndex;
            bool trueSel = trueOn && item.hasTrue;
            int cost = trueSel ? item.costTrue : item.cost;
            if (infoTitle != null) infoTitle.text = item.name;
            var badgeIds = new List<string>();
            var comboLines = new List<string>();
            BuildComboInfo(item.id, badgeIds, comboLines);
            FillComboStrip(badgeIds);
            if (infoText != null)
            {
                bool r3 = R5Data.R3 && !string.IsNullOrEmpty(item.lockRule);
                string unlock = r3
                    ? (item.unlocked ? "已解锁（条件：" + item.lockRule + "）" : (item.lockReason ?? ("需 " + item.lockRule)))
                    : (item.unlocked ? "已解锁（第 " + item.unlockDay + " 日开放）" : (item.lockReason ?? ("第 " + item.unlockDay + " 日解锁")));
                string body = "效果：" + (string.IsNullOrEmpty(item.effectText) ? "—" : item.effectText) + "\n";
                body += "解锁：" + unlock + "\n";
                body += "占地：" + item.w + "×" + item.h + " · 费用：" + cost + " 金";
                if (item.hasTrue) body += "（真版 " + item.costTrue + " 金）";
                body += "\n放置：可建区空地，不可重叠";
                if (item.cat == "residence" || item.cat == "commerce") body += "；需接入喷泉路网才会营业（未接路网可先放置）";
                else if (item.cat == "road") body += "；道路需连续连通喷泉路网";
                if (comboLines.Count > 0)
                {
                    body += "\n\n参与组合（" + comboLines.Count + "）：";
                    for (int i = 0; i < comboLines.Count; i++) body += "\n" + comboLines[i];
                }
                else body += "\n\n不参与街区组合";
                infoText.text = body;
            }
            if (infoPopup != null)
            {
                infoPopup.gameObject.SetActive(true);
                infoPopup.SetAsLastSibling();
            }
        }

        private void BuildComboInfo(string itemId, List<string> badgeIds, List<string> lines)
        {
            ER3Engine e = R5Data.Engine;
            if (e == null || e.r12 == null) return;
            string baseId = itemId;
            BuildingData bd = R5Data.DataFor(itemId, false);
            if (bd != null && EconomyR3Runtime.Instance != null) baseId = EconomyR3Runtime.Instance.BaseId(bd);
            var counts = new Dictionary<string, int>();
            foreach (var b in e.buildings) if (b.state == 1)
            {
                counts.TryGetValue(b.bid, out int c);
                counts[b.bid] = c + 1;
            }
            var active = new HashSet<string>();
            foreach (var inst in e.combo_instances) active.Add((string)inst["combo"]);
            foreach (var combo in e.r12.combos)
            {
                if (System.Array.IndexOf(combo.members, baseId) < 0) continue;
                badgeIds.Add(combo.id);
                var owned = new List<string>();
                var missing = new List<string>();
                bool locked = false;
                foreach (string m in combo.members)
                {
                    if (m == baseId) continue;
                    var def = e.Def(m);
                    string nm = def != null ? def.name : m;
                    counts.TryGetValue(m, out int cnt);
                    if (cnt > 0) owned.Add(nm + (cnt > 1 ? "×" + cnt : ""));
                    else
                    {
                        if (!e.Unlocked(m))
                        {
                            locked = true;
                            string req = e.RequirementText(m);
                            missing.Add(nm + (string.IsNullOrEmpty(req) ? "（未解锁）" : "（需 " + req + "）"));
                        }
                        else missing.Add(nm + "（未拥有）");
                    }
                }
                string state;
                if (active.Contains(combo.id)) state = "已成型";
                else if (missing.Count == 0) state = "建筑已拥有，但距离或道路未凑成组合";
                else state = "还缺：" + string.Join("、", missing.ToArray());
                string line = "「" + combo.name + "」" + state + " · 效果：" + combo.effect;
                if (owned.Count > 0) line += " · 已有：" + string.Join("、", owned.ToArray());
                lines.Add(line);
            }
        }

        private void FillComboStrip(List<string> badgeIds)
        {
            if (infoComboStrip == null) return;
            for (int i = infoComboStrip.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(infoComboStrip.GetChild(i).gameObject);
            if (badgeIds == null || badgeIds.Count == 0) { infoComboStrip.gameObject.SetActive(false); return; }
            infoComboStrip.gameObject.SetActive(true);
            float x = 0f;
            float bh = 42f * u;
            TextMeshProUGUI lab = R5UiKit.Text(infoComboStrip, "Lab", "参与组合", 20f * u, R5Colors.InkSoft, TextAlignmentOptions.Left, false, false);
            R5UiKit.Place(lab.rectTransform, R5UiKit.BottomLeft, R5UiKit.CenterLeft, x, 0f, 92f * u, 34f * u);
            x += 98f * u;
            int n = Mathf.Min(badgeIds.Count, 4);
            for (int i = 0; i < n; i++)
            {
                RectTransform br = R5UiKit.Rect(infoComboStrip, "Badge_" + badgeIds[i]);
                R5UiKit.Place(br, R5UiKit.BottomLeft, R5UiKit.CenterLeft, x, 0f, bh, bh);
                Image bi = R5UiKit.AddImage(br, R5TownArt.ComboBadge(badgeIds[i]), Color.white, false);
                bi.preserveAspect = true;
                x += bh + 6f * u;
            }
            if (badgeIds.Count > n)
            {
                TextMeshProUGUI more = R5UiKit.Text(infoComboStrip, "More", "+" + (badgeIds.Count - n), 20f * u, R5Colors.InkSoft, TextAlignmentOptions.Left, false, true);
                R5UiKit.Place(more.rectTransform, R5UiKit.BottomLeft, R5UiKit.CenterLeft, x, 0f, 40f * u, 30f * u);
            }
        }

        public void CloseInfo()
        {
            if (infoIndex < 0 && (infoPopup == null || !infoPopup.gameObject.activeSelf)) return;
            infoIndex = -1;
            if (infoPopup != null) infoPopup.gameObject.SetActive(false);
        }

        private void EnsureInfoPopup()
        {
            if (infoPopup != null) return;
            EnsureRoot();
            infoPopup = R5UiKit.Stretch(root, "InfoPopup");
            R5UiKit.MakeButton(infoPopup, CloseInfo, "ui_click", 0.5f);
            RectTransform box = R5UiKit.Rect(infoPopup, "Box");
            float w = Mathf.Min(0.56f * ui.Meta.W, 980f * u);
            float h = Mathf.Min(ui.Meta.H - 36f * u, 700f * u);
            infoBox = box;
            R5UiKit.Place(box, R5UiKit.Center, R5UiKit.Center, 0f, 36f * u, w, h);
            R5UiKit.Sliced(box, "detail", 1.0f * u, Color.white, true);
            infoTitle = R5UiKit.Text(box, "Title", "", 36f * u, R5Colors.DeepInk, TextAlignmentOptions.Left, true, true);
            R5UiKit.Place(infoTitle.rectTransform, R5UiKit.TopLeft, R5UiKit.TopLeft, 48f * u, -28f * u, w - 190f * u, 52f * u);
            infoComboStrip = R5UiKit.Rect(box, "Combos");
            R5UiKit.Place(infoComboStrip, R5UiKit.TopLeft, R5UiKit.TopLeft, 42f * u, -88f * u, w - 96f * u, 44f * u);
            infoComboStrip.gameObject.SetActive(false);
            infoText = R5UiKit.Text(box, "Body", "", 24f * u, R5Colors.DeepInk, TextAlignmentOptions.TopLeft, false, false, true);
            R5UiKit.Place(infoText.rectTransform, R5UiKit.TopLeft, R5UiKit.TopLeft, 48f * u, -142f * u, w - 96f * u, h - 188f * u);
            infoText.enableAutoSizing = true;
            infoText.fontSizeMin = 14f * u;
            infoText.fontSizeMax = 24f * u;
            infoText.lineSpacing = 7f;
            Button cb = R5UiKit.IconButton(box, "InfoClose", "close", 46f, 84f, CloseInfo, u, "ui_click", 0.6f);
            infoCloseRt = (RectTransform)cb.transform;
            R5UiKit.Place(infoCloseRt, R5UiKit.TopRight, R5UiKit.Center, -56f * u, -62f * u, 84f * u, 84f * u);
        }

        private void OnTrueToggle()
        {
            trueOn = !trueOn;
            RefreshTabs();
            RefreshItems();
        }

        private void RefreshTabs()
        {
            for (int i = 0; i < tabs.Count; i++)
            {
                R5TabRef t = tabs[i];
                bool sel = i == SelectedCat;
                Sprite sp = R5Sprites.Get(sel ? "tab_on" : "tab_off");
                t.bg.sprite = sp;
                t.bg.type = sp != null && sp.border.sqrMagnitude > 0f ? Image.Type.Sliced : Image.Type.Simple;
                t.bg.pixelsPerUnitMultiplier = 1f / (0.70f * u);
                t.label.color = sel ? Color.white : R5Colors.DeepInk;
                t.icon.color = sel ? Color.white : Color.white;
                // 选中的标签在最上层，防止相邻标签的浪花边盖住它
                if (sel) t.root.SetAsLastSibling();
            }
            if (trueToggleBtn != null)
            {
                trueToggleBg.color = trueOn ? R5Colors.Teal : R5Colors.PaperShade;
                trueToggleText.color = trueOn ? Color.white : R5Colors.DeepInk;
                trueToggleText.text = trueOn ? "真建筑" : "普通建筑";
            }
        }

        public void RefreshItems()
        {
            if (strip == null) return;
            CloseInfo();
            for (int i = strip.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(strip.GetChild(i).gameObject);
            cards.Clear();
            string cat = R5Data.Categories[Mathf.Clamp(SelectedCat, 0, 5)];
            bool r3 = R5Data.R3;
            bool ng = r3 ? R5Data.IsNgPlus() : (GameManager.Instance != null && GameManager.Instance.isNewGamePlus);
            items = R5Data.CatalogItems(cat, r3, ng);
            pages = Mathf.Max(1, Mathf.CeilToInt(items.Count / 5f));
            pageCountByCat[SelectedCat] = pages;
            int page = Mathf.Clamp(pagesByCat[SelectedCat], 0, pages - 1);
            pagesByCat[SelectedCat] = page;
            strip.sizeDelta = new Vector2(viewW * pages, cardH);
            stripX = targetStripX = -page * viewW;
            velocity = 0f;
            for (int p = 0; p < pages; p++)
            {
                for (int k = 0; k < 5; k++)
                {
                    int idx = p * 5 + k;
                    if (idx >= items.Count) break;
                    BuildCard(items[idx], p, k);
                }
            }
            if (nextArrowCircle != null) nextArrowCircle.color = pages > 1 ? R5Colors.Teal : R5Colors.A(ColorsLockGrayTint, 0.75f);
            RebuildDots();
            movedEnough = false;
        }

        private static readonly Color ColorsLockGrayTint = R5Colors.Teal;

        private void BuildCard(R5CatalogItem item, int page, int slot)
        {
            var c = new R5CardRef { item = item, page = page };
            RectTransform cr = R5UiKit.Rect(strip, "Card_" + item.id);
            float x = page * viewW + slot * cardW;
            R5UiKit.Place(cr, R5UiKit.BottomLeft, R5UiKit.BottomLeft, x, 0f, cardW, cardH);
            c.root = cr;
            Button btn = R5UiKit.MakeButton(cr, () => OnCardClick(c), null);
            RectTransform vis = R5UiKit.Stretch(cr, "Visual");
            c.visual = vis;
            R5PressFx fx = cr.gameObject.AddComponent<R5PressFx>();
            fx.visual = vis;
            fx.button = btn;
            fx.pressScale = 0.96f;

            // lock / grey via CanvasGroup alpha per element
            bool locked = !item.unlocked;
            bool trueSelected = trueOn && item.hasTrue;
            int cost = trueSelected ? item.costTrue : item.cost;
            bool affordable = trueSelected ? item.trueAffordable : item.affordable;

            // thumbnail box
            RectTransform thumbBox = R5UiKit.Rect(vis, "Thumb");
            float thumbH = 142f * u;
            R5UiKit.Place(thumbBox, R5UiKit.TopCenter, R5UiKit.TopCenter, 0f, -4f * u, cardW - 24f * u, thumbH);
            RectTransform thumbRt = R5UiKit.Rect(thumbBox, "Image");
            Sprite sp = R5Data.Thumbnail(item.id);
            if (sp != null)
            {
                c.thumb = R5UiKit.AddImage(thumbRt, sp, Color.white, false);
                c.thumb.preserveAspect = true;
                c.thumb.type = Image.Type.Simple;
            }
            else
            {
                c.thumb = R5UiKit.AddImage(thumbRt, R5Sprites.Get(R5Data.CategoryIcon(item.cat)), Color.white, false);
                c.thumb.preserveAspect = true;
            }
            thumbRt.anchorMin = Vector2.zero; thumbRt.anchorMax = Vector2.one;
            thumbRt.offsetMin = new Vector2(6f * u, 4f * u); thumbRt.offsetMax = new Vector2(-6f * u, -4f * u);
            if (locked) c.thumb.color = new Color(0.72f, 0.72f, 0.76f, 0.55f);

            if (trueSelected)
            {
                RectTransform tb = R5UiKit.Rect(thumbBox, "TrueBadge");
                R5UiKit.Place(tb, R5UiKit.TopLeft, R5UiKit.TopLeft, 4f * u, -4f * u, 48f * u, 34f * u);
                c.trueBadge = R5UiKit.SlicedSprite(tb, R5Glyphs.SoftRect(1f), 0.7f * u, R5Colors.Teal, false);
                TextMeshProUGUI tt = R5UiKit.Text(tb, "T", "真", 22f * u, Color.white, TextAlignmentOptions.Center, false, true);
                tt.rectTransform.anchorMin = Vector2.zero; tt.rectTransform.anchorMax = Vector2.one;
                tt.rectTransform.offsetMin = Vector2.zero; tt.rectTransform.offsetMax = Vector2.zero;
            }
            if (locked)
            {
                RectTransform lk = R5UiKit.Rect(thumbBox, "Lock");
                c.lockIcon = R5UiKit.IconNamed(lk, "lock", 62f * u, Color.white);
                lk.anchoredPosition = Vector2.zero;
            }

            // 触屏信息入口
            int cardIndex = cards.Count;
            RectTransform ib = R5UiKit.Rect(vis, "InfoBtn");
            R5UiKit.Place(ib, R5UiKit.TopRight, R5UiKit.Center, -32f * u, -34f * u, 76f * u, 76f * u);
            Button ibtn = R5UiKit.MakeButton(ib, () => OnInfoClick(item, cardIndex), "ui_click", 0.55f);
            RectTransform ibv = R5UiKit.Stretch(ib, "Visual");
            RectTransform ibc = R5UiKit.Rect(ibv, "Circle");
            ibc.sizeDelta = new Vector2(50f * u, 50f * u);
            R5UiKit.AddImage(ibc, R5Glyphs.Circle(), R5Colors.A(R5Colors.Teal, locked ? 0.6f : 0.94f), false);
            TextMeshProUGUI ibt = R5UiKit.Text(ibc, "I", "i", 32f * u, Color.white, TextAlignmentOptions.Center, true, true);
            ibt.rectTransform.anchorMin = Vector2.zero; ibt.rectTransform.anchorMax = Vector2.one;
            ibt.rectTransform.offsetMin = Vector2.zero; ibt.rectTransform.offsetMax = Vector2.zero;
            R5PressFx ifx = ib.gameObject.AddComponent<R5PressFx>();
            ifx.visual = ibv;
            ifx.button = ibtn;
            c.infoBtn = ib;

            // name：优先给足宽度，必要时缩字号并最多两行
            c.name = R5UiKit.Text(vis, "Name", item.name, 36f * u, locked ? R5Colors.LockGray : R5Colors.DeepInk, TextAlignmentOptions.Center, true, true);
            R5UiKit.Place(c.name.rectTransform, R5UiKit.TopCenter, R5UiKit.TopCenter, 0f, -(thumbH + 6f * u), cardW - 6f * u, 66f * u);
            c.name.enableAutoSizing = true;
            c.name.fontSizeMin = 17f * u;
            c.name.fontSizeMax = 36f * u;
            c.name.enableWordWrapping = true;
            c.name.overflowMode = TextOverflowModes.Ellipsis;
            c.name.maxVisibleLines = 2;
            c.name.lineSpacing = 2f;

            // cost row
            float costY = thumbH + 6f * u + 66f * u + 2f * u;
            string costStr = cost.ToString();
            c.costIcon = R5UiKit.IconNamed(R5UiKit.Rect(vis, "Coin"), "coins", 34f * u, locked ? R5Colors.A(R5Colors.LockGray, 0.8f) : Color.white);
            RectTransform ci = (RectTransform)c.costIcon.transform;
            R5UiKit.Place(ci, R5UiKit.TopCenter, R5UiKit.CenterRight, -6f * u, -costY - 22f * u, ci.sizeDelta.x, 34f * u);
            c.cost = R5UiKit.Text(vis, "Cost", costStr, 38f * u, locked ? R5Colors.LockGray : (affordable ? R5Colors.DeepInk : R5Colors.Coral), TextAlignmentOptions.Left, true, true);
            R5UiKit.Place(c.cost.rectTransform, R5UiKit.TopCenter, R5UiKit.CenterLeft, -2f * u, -costY - 22f * u, cardW * 0.72f, 48f * u);
            c.cost.enableAutoSizing = true;
            c.cost.fontSizeMin = 18f * u;
            c.cost.fontSizeMax = 38f * u;
            c.cost.enableWordWrapping = false;

            // size / lock row：锁定提示允许两行完整显示
            float sizeY = costY + 44f * u;
            if (locked)
            {
                string shortLock = R5Data.R3 && !string.IsNullOrEmpty(item.lockRule) ? ("需 " + item.lockRule) : (item.lockReason ?? "未解锁");
                c.lockText = R5UiKit.Text(vis, "LockText", shortLock, 23f * u, R5Colors.CoralDark, TextAlignmentOptions.Center, false, false);
                R5UiKit.Place(c.lockText.rectTransform, R5UiKit.TopCenter, R5UiKit.TopCenter, 0f, -sizeY, cardW - 8f * u, 50f * u);
                c.lockText.enableAutoSizing = true;
                c.lockText.fontSizeMin = 15f * u;
                c.lockText.fontSizeMax = 23f * u;
                c.lockText.enableWordWrapping = true;
                c.lockText.overflowMode = TextOverflowModes.Ellipsis;
                c.lockText.maxVisibleLines = 2;
                c.lockText.lineSpacing = 2f;
            }
            else
            {
                c.gridIcon = R5UiKit.AddImage(R5UiKit.Rect(vis, "GridGlyph"), R5Glyphs.DiamondGrid(), R5Colors.DeepInk, false);
                R5UiKit.Place((RectTransform)c.gridIcon.transform, R5UiKit.TopCenter, R5UiKit.CenterRight, -6f * u, -sizeY - 15f * u, 26f * u, 26f * u);
                c.size = R5UiKit.Text(vis, "Size", item.w + "×" + item.h, 28f * u, R5Colors.InkSoft, TextAlignmentOptions.Left, false, false);
                R5UiKit.Place(c.size.rectTransform, R5UiKit.TopCenter, R5UiKit.CenterLeft, -2f * u, -sizeY - 15f * u, 120f * u, 34f * u);
            }
            cards.Add(c);
        }

        private void RebuildDots()
        {
            if (dotsRoot == null) return;
            for (int i = dotsRoot.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(dotsRoot.GetChild(i).gameObject);
            dots.Clear();
            dotsRoot.gameObject.SetActive(pages > 1);
            if (pages <= 1) return;
            float sp = 26f * u;
            float total = (pages - 1) * sp;
            for (int i = 0; i < pages; i++)
            {
                RectTransform dr = R5UiKit.Rect(dotsRoot, "Dot" + i);
                R5UiKit.Place(dr, R5UiKit.Center, R5UiKit.Center, -total * 0.5f + i * sp, 0f, 18f * u, 18f * u);
                Image img = R5UiKit.AddImage(dr, R5Glyphs.Dot(), R5Colors.PaperShade, false);
                dots.Add(img);
            }
            RefreshDots(pagesByCat[SelectedCat]);
        }

        private int CurrentPageFromScroll()
        {
            if (viewW <= 0f) return 0;
            int p = Mathf.RoundToInt(-stripX / viewW);
            return Mathf.Clamp(p, 0, pages - 1);
        }

        private void RefreshDots(int active)
        {
            for (int i = 0; i < dots.Count; i++)
            {
                bool on = i == active;
                dots[i].color = on ? R5Colors.Teal : R5Colors.A(R5Colors.InkSoft, 0.35f);
                dots[i].rectTransform.sizeDelta = on ? new Vector2(18f * u, 18f * u) : new Vector2(13f * u, 13f * u);
            }
        }

        private void OnSwipeBegin(PointerEventData e)
        {
            dragging = true;
            dragStartX = e.position.x;
            dragStartStrip = stripX;
            velocity = 0f;
            movedEnough = false;
            targetStripX = stripX;
        }

        private void OnSwipeDrag(PointerEventData e)
        {
            if (!dragging) return;
            float dx = e.position.x - dragStartX;
            float scale = ui.CanvasScale > 0 ? ui.CanvasScale : 1f;
            float localDx = dx / scale;
            if (Mathf.Abs(localDx) > 12f * u) movedEnough = true;
            float next = dragStartStrip + localDx;
            float minX = -(pages - 1) * viewW;
            // rubber band outside range
            if (next > 0f) next *= 0.35f;
            if (next < minX) next = minX + (next - minX) * 0.35f;
            float instVel = (next - stripX) / Mathf.Max(0.001f, Time.unscaledDeltaTime);
            velocity = Mathf.Lerp(velocity, instVel, 0.35f);
            stripX = next;
            targetStripX = stripX;
            int near = CurrentPageFromScroll();
            RefreshDots(near);
        }

        private void OnSwipeEnd(PointerEventData e)
        {
            if (!dragging) return;
            dragging = false;
            if (pages <= 1)
            {
                targetStripX = 0f;
                return;
            }
            float projected = stripX + velocity * 0.16f;
            int page = Mathf.Clamp(Mathf.RoundToInt(-projected / viewW), 0, pages - 1);
            if (movedEnough)
            {
                float rawTarget = -page * viewW;
                if (Mathf.Abs(velocity) > 250f * u)
                {
                    int dir = velocity < 0f ? 1 : -1;
                    int fromPage = Mathf.Clamp(Mathf.RoundToInt(-dragStartStrip / viewW), 0, pages - 1);
                    if (Mathf.Abs(velocity) > 900f * u) page = Mathf.Clamp(fromPage + dir, 0, pages - 1);
                }
                targetStripX = -page * viewW;
            }
            pagesByCat[SelectedCat] = page;
            velocity = 0f;
            RefreshDots(page);
        }

        private void OnNextClick()
        {
            if (pages <= 1) return;
            int page = (pagesByCat[SelectedCat] + 1) % pages;
            pagesByCat[SelectedCat] = page;
            targetStripX = -page * viewW;
            RefreshDots(page);
        }

        private void OnCardClick(R5CardRef c)
        {
            R5CatalogItem item = c.item;
            if (item == null) return;
            if (!item.unlocked)
            {
                AudioManager.PlaySfx("error", 0.5f);
                string reason = item.lockReason ?? "未解锁";
                if (R5Data.R3 && !string.IsNullOrEmpty(item.lockRule) && (string.IsNullOrEmpty(reason) || reason == "未解锁"))
                    reason = "未解锁：需 " + item.lockRule;
                ui.Toast(reason);
                return;
            }
            bool trueSelected = trueOn && item.hasTrue;
            double funds = R5Data.Funds();
            double cost = trueSelected ? item.costTrue : item.cost;
            if (!FreeBuildMode.Active && funds + 1e-6 < cost)
            {
                AudioManager.PlaySfx("error", 0.5f);
                int need = Mathf.CeilToInt((float)(cost - funds));
                ui.Toast("需要 " + Mathf.RoundToInt((float)cost) + " 金，当前 " + R5Data.FundsInt() + "，还差 " + need);
                return;
            }
            BuildingData data = R5Data.DataFor(item.id, trueSelected);
            if (data == null)
            {
                AudioManager.PlaySfx("error", 0.5f);
                ui.Toast("暂不可建：" + item.name);
                return;
            }
            ui.BeginPlacement(data, item);
        }

        public void Open(int catIndex = -1)
        {
            EnsureRoot();
            if (catIndex >= 0 && catIndex < 6) SelectedCat = catIndex;
            if (IsOpen && root.gameObject.activeSelf) return;
            IsOpen = true;
            root.gameObject.SetActive(true);
            rootGroup.blocksRaycasts = true;
            lastU = -1f;
            Layout(ui.Meta);
            anim = 0f;
            ApplyAnim();
            RefreshTabs();
            RefreshItems();
        }

        public void OpenAt(int catIndex, int page)
        {
            if (catIndex >= 0 && catIndex < 6)
            {
                SelectedCat = catIndex;
                pagesByCat[catIndex] = Mathf.Max(0, page);
            }
            IsOpen = false;
            Open(catIndex);
            // after RefreshItems clamps by actual page count
            int p = Mathf.Clamp(page, 0, pages - 1);
            pagesByCat[SelectedCat] = p;
            stripX = targetStripX = -p * viewW;
            RefreshDots(p);
        }

        public void Close()
        {
            if (!IsOpen) return;
            CloseInfo();
            IsOpen = false;
            dragging = false;
            if (rootGroup != null) rootGroup.blocksRaycasts = false;
        }

        // test/debug: simulate a horizontal swipe gesture in local units (negative = next page)
        public void DebugSwipe(float localDx, float velocityUnitsPerSec = 0f)
        {
            if (!IsOpen || strip == null) return;
            float next = stripX + localDx;
            float minX = -(pages - 1) * viewW;
            if (next > 0f) next *= 0.35f;
            if (next < minX) next = minX + (next - minX) * 0.35f;
            stripX = next;
            velocity = velocityUnitsPerSec;
            movedEnough = Mathf.Abs(localDx) > 12f * u;
            int page = Mathf.Clamp(Mathf.RoundToInt(-(stripX + velocity * 0.16f) / viewW), 0, pages - 1);
            if (movedEnough)
            {
                if (Mathf.Abs(velocity) > 250f * u)
                {
                    int dir = velocity < 0f ? 1 : -1;
                    int fromPage = Mathf.Clamp(Mathf.RoundToInt(-dragStartStrip / viewW), 0, pages - 1);
                    if (Mathf.Abs(velocity) > 900f * u) page = Mathf.Clamp(fromPage + dir, 0, pages - 1);
                }
                targetStripX = -page * viewW;
            }
            pagesByCat[SelectedCat] = page;
            RefreshDots(page);
        }

        public int PageCountForCurrentCat { get { return pages; } }

        public RectTransform RoadTabRect()
        {
            for (int i = 0; i < tabs.Count; i++)
                if (tabs[i] != null && tabs[i].cat == "road") return tabs[i].root;
            return null;
        }

        public RectTransform TabRect(string cat)
        {
            for (int i = 0; i < tabs.Count; i++)
                if (tabs[i] != null && tabs[i].cat == cat) return tabs[i].root;
            return null;
        }

        public RectTransform CardRect(int index)
        {
            if (index < 0 || index >= cards.Count || cards[index] == null) return null;
            return cards[index].root;
        }

        public RectTransform RoadCardRect()
        {
            for (int i = 0; i < cards.Count; i++)
                if (cards[i] != null && cards[i].item != null && cards[i].item.id == "road") return cards[i].root;
            return null;
        }

        public void ResetToDefaultCategory()
        {
            SelectedCat = 0;
            pagesByCat[0] = 0;
        }

        public void ForceCloseImmediate()
        {
            IsOpen = false;
            anim = 0f;
            dragging = false;
            if (rootGroup != null) rootGroup.blocksRaycasts = false;
            if (root != null) root.gameObject.SetActive(false);
        }

        private void ApplyAnim()
        {
            if (sheet == null) return;
            float t = anim;
            float e = 1f - (1f - t) * (1f - t);
            sheetOffset = -Mathf.Lerp(64f * u, 0f, e);
            sheet.anchoredPosition = new Vector2(0f, 4f * u + sheetOffset);
            if (rootGroup != null)
            {
                rootGroup.alpha = e;
                rootGroup.blocksRaycasts = IsOpen;
            }
        }

        public void Tick(float dt)
        {
            if (root == null) return;
            if (Mathf.Abs(lastU - ui.Meta.u) > 0.0001f && IsOpen)
            {
                Layout(ui.Meta);
            }
            if (!IsOpen && anim <= 0f)
            {
                if (root.gameObject.activeSelf) root.gameObject.SetActive(false);
                return;
            }
            anim = Mathf.MoveTowards(anim, IsOpen ? 1f : 0f, dt / (IsOpen ? 0.22f : 0.15f));
            ApplyAnim();
            if (anim <= 0f && !IsOpen)
            {
                root.gameObject.SetActive(false);
                return;
            }
            if (strip != null)
            {
                if (!dragging)
                {
                    if (velocity != 0f)
                    {
                        stripX += velocity * dt;
                        float minX = -(pages - 1) * viewW;
                        if (stripX > 0f) { stripX = 0f; velocity = 0f; }
                        if (stripX < minX) { stripX = minX; velocity = 0f; }
                        velocity *= Mathf.Exp(-6f * dt);
                        if (Mathf.Abs(velocity) < 12f * u) { velocity = 0f; targetStripX = -CurrentPageFromScroll() * viewW; }
                        if (velocity != 0f) targetStripX = stripX;
                    }
                    else
                    {
                        stripX = Mathf.Lerp(stripX, targetStripX, 1f - Mathf.Exp(-dt * 16f));
                        if (Mathf.Abs(stripX - targetStripX) < 0.5f) stripX = targetStripX;
                    }
                }
                strip.anchoredPosition = new Vector2(stripX, 0f);
            }
            if (pressPulse > 0f) pressPulse -= dt;
            refreshTimer -= dt;
            if (refreshTimer <= 0f && IsOpen)
            {
                refreshTimer = 0.4f;
                RefreshCardStates();
            }
            int day = R5Data.CurrentDay();
            if (day != lastDay)
            {
                lastDay = day;
                if (IsOpen) RefreshItems();
            }
        }

        private void RefreshCardStates()
        {
            double funds = R5Data.Funds();
            var snap = R5Data.Snapshot();
            int day = R5Data.CurrentDay();
            bool changed = false;
            for (int i = 0; i < cards.Count; i++)
            {
                R5CardRef c = cards[i];
                if (c.item == null) continue;
                // lock state may change with day only; affordability changes continuously
                bool trueSelected = trueOn && c.item.hasTrue;
                double cost = trueSelected ? c.item.costTrue : c.item.cost;
                string costStr = Mathf.RoundToInt((float)cost).ToString();
                if (c.cost != null && c.cost.text != costStr && c.item.unlocked) c.cost.text = costStr;
                if (c.item.unlocked && c.cost != null)
                {
                    Color want = funds + 1e-6 >= cost ? R5Colors.DeepInk : R5Colors.Coral;
                    if (c.cost.color != want) c.cost.color = want;
                }
            }
            if (changed) RebuildDots();
        }

        // test / automation accessors (safe-local coordinates)
        public int CardCount { get { return cards.Count; } }

        public bool TryGetCardItem(int index, out string id, out bool unlocked, out double cost)
        {
            id = null; unlocked = false; cost = 0;
            if (index < 0 || index >= cards.Count || cards[index].item == null) return false;
            R5CatalogItem it = cards[index].item;
            id = it.id;
            unlocked = it.unlocked;
            cost = it.cost;
            return true;
        }

        public bool TryGetCardCenterSafe(int index, out Vector2 c)
        {
            c = Vector2.zero;
            if (index < 0 || index >= cards.Count) return false;
            return ui.RectCenterSafe(cards[index].root, out c);
        }

        public bool TryGetCardAtSafe(Vector2 local, out int index, out string id)
        {
            index = -1;
            id = null;
            Rect r;
            for (int i = 0; i < cards.Count; i++)
            {
                if (!ui.RectSafe(cards[i].root, out r)) continue;
                if (r.Contains(local)) { index = i; id = cards[i].item != null ? cards[i].item.id : null; return true; }
            }
            return false;
        }

        public bool TryGetTabCenterSafe(int i, out Vector2 c)
        {
            c = Vector2.zero;
            if (i < 0 || i >= tabs.Count) return false;
            return ui.RectCenterSafe(tabs[i].root, out c);
        }

        public bool TryGetCloseCenterSafe(out Vector2 c)
        {
            c = Vector2.zero;
            if (sheet == null) return false;
            Transform t = sheet.Find("Close");
            return t != null && ui.RectCenterSafe(t as RectTransform, out c);
        }

        // 标签可见几何（safeRoot 坐标，u 为单位）：用于校验文字/图标落在拱形内框
        public bool TryGetTabLayoutSafe(int i, out Rect bg, out Rect label, out Rect icon, out float fontPx, out float needW)
        {
            bg = label = icon = new Rect();
            fontPx = 0f;
            needW = 0f;
            if (i < 0 || i >= tabs.Count || tabs[i] == null || tabs[i].label == null || tabs[i].icon == null || ui.safeRoot == null) return false;
            var tmp = new List<KeyValuePair<string, Rect>>(3);
            AddBounds(tmp, "bg", (RectTransform)tabs[i].bg.transform, ui.safeRoot);
            AddBounds(tmp, "label", tabs[i].label.rectTransform, ui.safeRoot);
            AddBounds(tmp, "icon", (RectTransform)tabs[i].icon.transform, ui.safeRoot);
            bg = tmp[0].Value; label = tmp[1].Value; icon = tmp[2].Value;
            fontPx = tabs[i].label.fontSize;
            needW = tabs[i].label.GetPreferredValues(R5Data.CategoryTitle(tabs[i].cat)).x;
            return true;
        }

        public bool TryGetViewportRectSafe(out Rect r)
        {
            r = new Rect();
            return viewport != null && ui.RectSafe(viewport, out r);
        }

        // 完全展开时的菜单纸面屏幕矩形（含标签/关闭/开关/卡片），去掉展开动画的位移
        public bool TryGetRestSheetScreenRect(out Rect screenRect)
        {
            screenRect = new Rect();
            if (!IsOpen || sheet == null || root == null || !root.gameObject.activeSelf) return false;
            Vector3[] c = new Vector3[4];
            sheet.GetWorldCorners(c);
            Vector2 mn = new Vector2(float.MaxValue, float.MaxValue), mx = new Vector2(float.MinValue, float.MinValue);
            for (int i = 0; i < 4; i++)
            {
                Vector2 sp = RectTransformUtility.WorldToScreenPoint(null, c[i]);
                mn = Vector2.Min(mn, sp); mx = Vector2.Max(mx, sp);
            }
            float lift = -sheetOffset * ui.CanvasScale;
            mn.y += lift; mx.y += lift;
            screenRect = Rect.MinMaxRect(mn.x, mn.y, mx.x, mx.y);
            return true;
        }

        // Layout inspection for tests / debug
        public void CollectBounds(List<KeyValuePair<string, Rect>> outList, RectTransform space)
        {
            if (root == null || !root.gameObject.activeInHierarchy) return;
            AddBounds(outList, "catalog.paper", sheet, space);
            if (viewport != null) AddBounds(outList, "catalog.viewport", viewport, space);
            for (int i = 0; i < tabs.Count; i++) AddBounds(outList, "catalog.tab." + tabs[i].cat, tabs[i].root, space);
            for (int i = 0; i < dots.Count; i++) AddBounds(outList, "catalog.dot." + i, dots[i].rectTransform, space);
            if (trueToggleBtn != null) AddBounds(outList, "catalog.truetoggle", (RectTransform)trueToggleBtn.transform, space);
            if (closeRt != null) AddBounds(outList, "catalog.close", closeRt, space);
            if (infoPopup != null && infoPopup.gameObject.activeInHierarchy && infoBox != null) AddBounds(outList, "catalog.info", infoBox, space);
        }

        public static void AddBounds(List<KeyValuePair<string, Rect>> outList, string name, RectTransform rt, RectTransform space)
        {
            if (rt == null) return;
            var buf = new Vector3[4];
            rt.GetWorldCorners(buf);
            Vector3 bl = space.InverseTransformPoint(buf[0]);
            Vector3 tr = space.InverseTransformPoint(buf[2]);
            Rect sr = space.rect;
            float x0 = bl.x - sr.xMin, y0 = bl.y - sr.yMin, x1 = tr.x - sr.xMin, y1 = tr.y - sr.yMin;
            outList.Add(new KeyValuePair<string, Rect>(name, Rect.MinMaxRect(Mathf.Min(x0, x1), Mathf.Min(y0, y1), Mathf.Max(x0, x1), Mathf.Max(y0, y1))));
        }
    }
}
