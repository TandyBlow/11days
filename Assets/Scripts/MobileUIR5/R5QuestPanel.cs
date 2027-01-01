using System.Collections.Generic;
using EconomyR3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MobileUIR5
{
    // R12.4 任务条：顶部左侧（日期下方）显示当前未完成任务，可展开查看进度/奖励/定位。
    public class R5QuestPanel
    {
        private readonly R5MobileUI ui;
        private RectTransform root;
        private RectTransform headerHit;
        private RectTransform bodyRt;
        private TextMeshProUGUI titleText, subText, chevronText, descText, rewardText;
        private readonly TextMeshProUGUI[] needTexts = new TextMeshProUGUI[4];
        private float u = 1f, W, H, leftX, topY, panelW;
        private const float DateH = 200f;
        private const float HeaderH = 78f;
        private float curH = HeaderH;
        private bool expanded;
        private bool visible;
        private string currentQuestId = "";
        private int seenVersion = -1;
        private bool built;
        private float refreshTimer;

        public bool Expanded { get { return expanded; } }
        public bool Visible { get { return visible; } }
        public string CurrentQuestId { get { return currentQuestId; } }
        public float BlockWidthPx { get; private set; }
        public float BlockHeightPx { get; private set; }
        public RectTransform Root { get { return root; } }

        public R5QuestPanel(R5MobileUI owner)
        {
            ui = owner;
        }

        public void Layout(R5Metrics m)
        {
            u = m.u; W = m.W; H = m.H;
            leftX = Mathf.Max(0.028f * W, 40f * u);
            topY = Mathf.Max(0.014f * H, 12f * u);
            panelW = Mathf.Min(DateH * 1.956f * u, W - leftX * 2f);
            if (!built) Build();
            ApplyHeight();
        }

        private void Build()
        {
            built = true;
            root = R5UiKit.Rect(ui.hudLayer, "R5QuestPanel");
            root.anchorMin = root.anchorMax = R5UiKit.TopLeft;
            root.pivot = R5UiKit.TopLeft;
            R5Card card = R5Card.Build(root, "Card", 22f, u);
            card.root.anchorMin = Vector2.zero;
            card.root.anchorMax = Vector2.one;
            card.root.offsetMin = Vector2.zero;
            card.root.offsetMax = Vector2.zero;
            RectTransform header = R5UiKit.Rect(root, "Header");
            header.anchorMin = new Vector2(0f, 1f);
            header.anchorMax = new Vector2(1f, 1f);
            header.pivot = new Vector2(0.5f, 1f);
            header.anchoredPosition = Vector2.zero;
            header.sizeDelta = new Vector2(0f, HeaderH * u);
            RectTransform iconRt = R5UiKit.Rect(header, "XpIcon");
            R5UiKit.Place(iconRt, R5UiKit.TopLeft, R5UiKit.TopLeft, 14f * u, -14f * u, 42f * u, 42f * u);
            Image icon = iconRt.gameObject.AddComponent<Image>();
            icon.sprite = R5DropArt.Icon("xp");
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            titleText = R5UiKit.Text(header, "Title", "", 26f * u, R5Colors.DeepInk, TextAlignmentOptions.Left, true, true);
            R5UiKit.Place(titleText.rectTransform, R5UiKit.TopLeft, R5UiKit.TopLeft, 64f * u, -8f * u, panelW - 96f * u, 36f * u);
            titleText.enableWordWrapping = false;
            titleText.overflowMode = TextOverflowModes.Ellipsis;
            subText = R5UiKit.Text(header, "Sub", "", 20f * u, R5Colors.InkSoft, TextAlignmentOptions.Left, false, false);
            R5UiKit.Place(subText.rectTransform, R5UiKit.TopLeft, R5UiKit.TopLeft, 64f * u, -42f * u, panelW - 96f * u, 28f * u);
            subText.enableWordWrapping = false;
            subText.overflowMode = TextOverflowModes.Ellipsis;
            chevronText = R5UiKit.Text(header, "Chevron", "▼", 20f * u, R5Colors.InkSoft, TextAlignmentOptions.Center, false, true);
            R5UiKit.Place(chevronText.rectTransform, R5UiKit.TopRight, R5UiKit.TopRight, -12f * u, -24f * u, 30f * u, 30f * u);

            bodyRt = R5UiKit.Rect(root, "Body");
            bodyRt.anchorMin = bodyRt.anchorMax = R5UiKit.TopLeft;
            bodyRt.pivot = R5UiKit.TopLeft;
            bodyRt.anchoredPosition = new Vector2(0f, -HeaderH * u);
            float tw = panelW - 36f * u;
            descText = R5UiKit.Text(bodyRt, "Desc", "", 21f * u, R5Colors.InkSoft, TextAlignmentOptions.TopLeft, false, false, true);
            R5UiKit.Place(descText.rectTransform, R5UiKit.TopLeft, R5UiKit.TopLeft, 18f * u, -10f * u, tw, 30f * u);
            for (int i = 0; i < needTexts.Length; i++)
            {
                needTexts[i] = R5UiKit.Text(bodyRt, "Need" + i, "", 22f * u, R5Colors.DeepInk, TextAlignmentOptions.Left, false, true);
                R5UiKit.Place(needTexts[i].rectTransform, R5UiKit.TopLeft, R5UiKit.TopLeft, 18f * u, -(10f + 34f + i * 32f) * u, tw, 30f * u);
                needTexts[i].gameObject.SetActive(false);
            }
            rewardText = R5UiKit.Text(bodyRt, "Reward", "", 21f * u, R5Colors.DeepInk, TextAlignmentOptions.TopLeft, false, false, true);
            R5UiKit.Place(rewardText.rectTransform, R5UiKit.TopLeft, R5UiKit.TopLeft, 18f * u, -116f * u, tw - 150f * u, 56f * u);
            RectTransform locRt = R5UiKit.Rect(bodyRt, "Locate");
            locRt.anchorMin = locRt.anchorMax = R5UiKit.BottomRight;
            locRt.pivot = R5UiKit.BottomRight;
            locRt.anchoredPosition = new Vector2(-14f * u, 12f * u);
            locRt.sizeDelta = new Vector2(128f * u, 44f * u);
            R5UiKit.AddImage(locRt, R5UiKit.SolidRounded, R5Colors.Teal, true).type = Image.Type.Sliced;
            R5UiKit.MakeButton(locRt, OnLocateClick, "ui_click", 0.6f);
            TextMeshProUGUI lt = R5UiKit.Text(locRt, "T", "定位", 22f * u, R5Colors.Paper, TextAlignmentOptions.Center, true, true);
            lt.rectTransform.anchorMin = Vector2.zero; lt.rectTransform.anchorMax = Vector2.one;
            lt.rectTransform.offsetMin = Vector2.zero; lt.rectTransform.offsetMax = Vector2.zero;

            headerHit = R5UiKit.Rect(root, "HeaderHit");
            headerHit.anchorMin = new Vector2(0f, 1f);
            headerHit.anchorMax = new Vector2(1f, 1f);
            headerHit.pivot = new Vector2(0.5f, 1f);
            headerHit.anchoredPosition = Vector2.zero;
            headerHit.sizeDelta = new Vector2(0f, HeaderH * u);
            R5UiKit.MakeButton(headerHit, OnHeaderClick, "ui_click", 0.45f);
            bodyRt.gameObject.SetActive(false);
            root.gameObject.SetActive(false);
        }

        private void ApplyHeight()
        {
            if (root == null) return;
            curH = (expanded ? HeaderH * u + BodyHeight() : HeaderH * u);
            root.anchoredPosition = new Vector2(leftX, -(topY + DateH * u + 14f * u));
            root.sizeDelta = new Vector2(panelW, curH);
            if (bodyRt != null) bodyRt.sizeDelta = new Vector2(panelW, Mathf.Max(0f, curH - HeaderH * u));
            headerHit.sizeDelta = new Vector2(0f, HeaderH * u);
        }

        private float BodyHeight()
        {
            float tw = panelW - 36f * u;
            float descH = descText != null ? Mathf.Max(28f * u, descText.GetPreferredValues(descText.text, tw, 0f).y + 2f * u) : 28f * u;
            float needH = 30f * u * 2f;
            float rewH = rewardText != null ? Mathf.Max(28f * u, rewardText.GetPreferredValues(rewardText.text, tw - 150f * u, 0f).y + 2f * u) : 28f * u;
            return 10f * u + descH + 6f * u + needH + 6f * u + rewH + 12f * u + 60f * u;
        }

        public void Collapse()
        {
            if (!expanded) return;
            expanded = false;
            if (bodyRt != null) bodyRt.gameObject.SetActive(false);
            if (chevronText != null) chevronText.text = "▼";
            ApplyHeight();
        }

        public void SetExpanded(bool v)
        {
            if (expanded == v) return;
            expanded = v;
            if (bodyRt != null) bodyRt.gameObject.SetActive(v);
            if (chevronText != null) chevronText.text = v ? "▲" : "▼";
            ApplyHeight();
        }

        private void OnHeaderClick()
        {
            if (currentQuestId == "" && !visible) return;
            if (currentQuestId == "") return; // 全部完成时不可展开
            SetExpanded(!expanded);
        }

        public void Tick(float dt)
        {
            if (!built) return;
            refreshTimer -= dt;
            if (refreshTimer <= 0f)
            {
                refreshTimer = 0.15f;
                Refresh();
            }
            bool show = ui.Active && ui.HudVisible && R5Data.R3 && R5Data.Engine != null && R5Data.Engine.Prog != null
                && !ui.TutorialHiddenBySettings
                && !(ui.placement != null && ui.placement.IsVisible)
                && !(ui.planUi != null && ui.planUi.AcceptsMapPointer());
            if (show != visible)
            {
                visible = show;
                if (root != null) root.gameObject.SetActive(show);
                UpdateBlock();
            }
            else if (visible && root != null && !root.gameObject.activeSelf)
            {
                root.gameObject.SetActive(true);
            }
        }

        private void UpdateBlock()
        {
            BlockWidthPx = visible ? leftX + panelW + 18f * u : 0f;
            BlockHeightPx = visible ? topY + DateH * u + 14f * u + curH + 14f * u : 0f;
        }

        private void Refresh()
        {
            ER3Engine e = R5Data.Engine;
            if (e == null || e.Prog == null) return;
            ER3QuestDef q = null;
            foreach (var item in e.Prog.quests)
            {
                if (!e.quests_done.Contains(item.id)) { q = item; break; }
            }
            string id = q != null ? q.id : "";
            if (e.progression_version != seenVersion || id != currentQuestId)
            {
                seenVersion = e.progression_version;
                if (id != currentQuestId)
                {
                    currentQuestId = id;
                    if (expanded)
                    {
                        expanded = false;
                        if (bodyRt != null) bodyRt.gameObject.SetActive(false);
                        if (chevronText != null) chevronText.text = "▼";
                    }
                }
                ApplyHeight();
            }
            string title = q != null ? "任务 · " + q.name : "任务 · 全部完成";
            if (titleText.text != title) titleText.text = title;
            string prog = q != null ? e.QuestProgressText(q.id) : "新建筑已全部开放";
            if (subText.text != prog) subText.text = prog;
            if (expanded && q != null)
            {
                if (descText.text != q.desc) descText.text = q.desc;
                int idx = 0;
                foreach (var kv in q.need)
                {
                    if (idx >= needTexts.Length) break;
                    double have = e.QuestProgress(q)[kv.Key];
                    string line = "· " + e.NeedLabel(kv.Key) + "  " + R5Fmt.Num2(have) + " / " + R5Fmt.Num2(kv.Value);
                    needTexts[idx].gameObject.SetActive(true);
                    if (needTexts[idx].text != line) needTexts[idx].text = line;
                    idx++;
                }
                for (int i = idx; i < needTexts.Length; i++) needTexts[i].gameObject.SetActive(false);
                string rew = "奖励：" + (string.IsNullOrEmpty(q.reward) ? "解锁新建筑" : q.reward);
                if (rewardText.text != rew) rewardText.text = rew;
                ApplyHeight();
            }
            UpdateBlock();
        }

        private void OnLocateClick()
        {
            ER3Engine e = R5Data.Engine;
            if (e == null || e.Prog == null) return;
            ER3QuestDef q = null;
            foreach (var item in e.Prog.quests)
            {
                if (!e.quests_done.Contains(item.id)) { q = item; break; }
            }
            if (q == null) return;
            bool wantRes = q.need.ContainsKey("connected_residences") || q.need.ContainsKey("rent_collects");
            bool wantShop = q.need.ContainsKey("shop_batches");
            bool wantFarm = q.need.ContainsKey("harvests");
            ER3Building pick = null;
            foreach (var b in e.buildings)
            {
                if (b.state != 1 || b.d == null) continue;
                if (wantRes && b.d.cat == "residence") { pick = b; break; }
                if (wantShop && b.d.cat == "commerce") { pick = b; break; }
                if (wantFarm && b.d.cat == "production" && b.bid == "farm") { pick = b; break; }
            }
            if (pick == null)
            {
                foreach (var b in e.buildings)
                {
                    if (b.state != 1 || b.d == null) continue;
                    if (wantShop && b.d.cat == "commerce") { pick = b; break; }
                    if (wantFarm && b.d.cat == "production") { pick = b; break; }
                }
            }
            var grid = ui.Grid;
            if (pick != null && grid != null && ui.dropLayer != null)
            {
                ui.dropLayer.LocateWorld(grid.GetWorldPosition(pick.x, pick.y));
                ui.Toast("已定位到 " + pick.d.name);
                return;
            }
            string cat = wantRes ? "residence" : wantShop ? "commerce" : wantFarm ? "production" : null;
            if (cat != null && ui.catalog != null)
            {
                int ci = System.Array.IndexOf(R5Data.Categories, cat);
                if (ci >= 0)
                {
                    ui.catalog.OpenAt(ci, 0);
                    ui.Toast("请在目录中选择「" + R5Data.CategoryTitle(cat) + "」");
                }
            }
        }

        public void CollectBounds(List<KeyValuePair<string, Rect>> list, RectTransform space)
        {
            if (visible && root != null && root.gameObject.activeSelf)
                R5Catalog.AddBounds(list, "quest.panel", root, space);
        }
    }
}
