using System.Collections.Generic;
using EconomyR3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MobileUIR5
{
    // R12.1.3 combo first-discovery ceremony: non-blocking, sequential, never pauses or steals input.
    public class R5ComboCeremony
    {
        public const float Duration = 1.65f;
        private readonly R5MobileUI ui;
        private RectTransform root;
        private CanvasGroup group;
        private Image badge;
        private Image cardBg, cardBorder;
        private TextMeshProUGUI title, effect, reward, queueLabel;
        private float u;
        private float lastU = -1f;
        private readonly Queue<Dictionary<string, object>> queue = new Queue<Dictionary<string, object>>();
        private Dictionary<string, object> current;
        private float timer, anim;
        private bool bound;
        private int shownCount;
        private string lastShownId = "";

        public bool Active { get { return current != null; } }
        public int ShownCount { get { return shownCount; } }
        public string LastShownId { get { return lastShownId; } }
        public int QueuedCount { get { return queue.Count; } }
        public string CurrentText { get { return title != null ? title.text : ""; } }

        public R5ComboCeremony(R5MobileUI owner)
        {
            ui = owner;
        }

        private void Bind()
        {
            if (bound) return;
            EconomyR3Runtime rt = EconomyR3Runtime.Instance;
            if (rt == null) return;
            rt.ComboFirstDiscovered += Enqueue;
            bound = true;
        }

        public void Dispose()
        {
            EconomyR3Runtime rt = EconomyR3Runtime.Instance;
            if (bound && rt != null) rt.ComboFirstDiscovered -= Enqueue;
            bound = false;
        }

        public void Layout(R5Metrics m)
        {
            if (root == null)
            {
                root = R5UiKit.Rect(ui.hudLayer, "R5ComboCeremony");
                group = R5UiKit.Group(root);
                group.blocksRaycasts = false;
                group.interactable = false;
                RectTransform card = R5UiKit.Rect(root, "Card");
                card.anchorMin = Vector2.zero; card.anchorMax = Vector2.one;
                card.offsetMin = Vector2.zero; card.offsetMax = Vector2.zero;
                cardBg = R5UiKit.AddImage(card, R5Glyphs.SoftRect(1f), R5Colors.Paper, false);
                cardBg.type = Image.Type.Sliced;
                RectTransform borderRt = R5UiKit.Stretch(card, "Border");
                cardBorder = R5UiKit.AddImage(borderRt, R5UiKit.OutlineRounded, R5Colors.Amber, false);
                cardBorder.type = Image.Type.Sliced;
                RectTransform br = R5UiKit.Rect(root, "Badge");
                badge = R5UiKit.AddImage(br, null, Color.white, false);
                badge.preserveAspect = true;
                title = R5UiKit.Text(root, "Title", "", 30f, R5Colors.DeepInk, TextAlignmentOptions.TopLeft, true, true);
                effect = R5UiKit.Text(root, "Effect", "", 21f, R5Colors.InkSoft, TextAlignmentOptions.TopLeft, false, false, true);
                reward = R5UiKit.Text(root, "Reward", "", 20f, R5Colors.Hex("8A5A12"), TextAlignmentOptions.TopLeft, false, true, true);
                queueLabel = R5UiKit.Text(root, "Queue", "", 18f, R5Colors.InkSoft, TextAlignmentOptions.TopRight, false, false);
                reward.enableWordWrapping = false;
                root.gameObject.SetActive(false);
            }
            u = m.u;
            lastU = u;
            float W = Mathf.Min(m.W - 40f * u, 640f * u);
            float H = 128f * u;
            float topY = Mathf.Max(0.014f * m.H, 12f * u);
            R5UiKit.Place(root, R5UiKit.TopCenter, R5UiKit.TopCenter, 0f, -(topY + 286f * u), W, H);
            float pad = 16f * u;
            R5UiKit.Place((RectTransform)badge.transform, R5UiKit.CenterLeft, R5UiKit.CenterLeft, pad, 0f, 92f * u, 92f * u);
            float tx = pad + 104f * u;
            float tw = W - tx - pad - 70f * u;
            R5UiKit.Place(title.rectTransform, R5UiKit.TopLeft, R5UiKit.TopLeft, tx, -10f * u, tw, 38f * u);
            R5UiKit.Place(effect.rectTransform, R5UiKit.TopLeft, R5UiKit.TopLeft, tx, -50f * u, tw, 34f * u);
            R5UiKit.Place(reward.rectTransform, R5UiKit.TopLeft, R5UiKit.TopLeft, tx, -86f * u, tw, 30f * u);
            R5UiKit.Place(queueLabel.rectTransform, R5UiKit.TopRight, R5UiKit.TopRight, -pad, -12f * u, 90f * u, 28f * u);
            title.fontSize = 30f * u;
            effect.fontSize = 21f * u;
            reward.fontSize = 20f * u;
            queueLabel.fontSize = 18f * u;
            if (cardBg != null) cardBg.pixelsPerUnitMultiplier = 1f / (0.8f * u);
            if (cardBorder != null) cardBorder.pixelsPerUnitMultiplier = 1f / (0.8f * u);
        }

        private void Enqueue(List<Dictionary<string, object>> items)
        {
            if (items == null || items.Count == 0) return;
            for (int i = 0; i < items.Count; i++) queue.Enqueue(items[i]);
            if (current == null) PlayNext();
        }

        private void PlayNext()
        {
            current = queue.Count > 0 ? queue.Dequeue() : null;
            if (current == null)
            {
                timer = 0f;
                return;
            }
            string id = J.Str(current, "id");
            lastShownId = id;
            shownCount++;
            Sprite sp = R5TownArt.ComboBadge(id);
            badge.sprite = sp;
            badge.enabled = sp != null;
            title.text = "新组合 · " + J.Str(current, "name", id);
            effect.text = J.Str(current, "effect", J.Str(current, "desc", ""));
            double rebate = J.Num(current, "rebate");
            if (rebate > 0.0001) reward.text = "本次返利 +" + R5Fmt.Num2(rebate) + " 金";
            else reward.text = "组合效果已生效";
            queueLabel.text = queue.Count > 0 ? "还有 " + queue.Count + " 个" : "";
            root.gameObject.SetActive(true);
            root.SetAsLastSibling();
            if (ui.overlay != null && current.ContainsKey("uids"))
            {
                var uids = current["uids"] as List<int>;
                if (uids != null) ui.overlay.ShowComboHighlight(uids, R5Colors.Amber, Duration);
            }
            timer = Duration;
            anim = 0f;
            if (root.localScale.x != 0.94f) root.localScale = new Vector3(0.94f, 0.94f, 1f);
        }

        public void Clear()
        {
            queue.Clear();
            current = null;
            timer = 0f;
            anim = 0f;
            if (root != null)
            {
                root.gameObject.SetActive(false);
                root.localScale = Vector3.one;
            }
            if (group != null) group.alpha = 0f;
        }

        public void Tick(float dt)
        {
            Bind();
            if (root == null) return;
            if (Mathf.Abs(lastU - ui.Meta.u) > 0.0001f) Layout(ui.Meta);
            if (current == null)
            {
                if (queue.Count > 0) PlayNext();
                return;
            }
            bool hold = !ui.Active || ui.dayIntro.Visible || ui.PausedNow;
            if (!hold) timer -= dt;
            if (timer <= 0f)
            {
                current = null;
                if (queue.Count > 0) PlayNext();
                else
                {
                    if (group != null) group.alpha = 0f;
                    if (root.gameObject.activeSelf) root.gameObject.SetActive(false);
                }
                return;
            }
            float elapsed = Duration - timer;
            float a = elapsed < 0.14f ? elapsed / 0.14f : (timer < 0.2f ? timer / 0.2f : 1f);
            anim = Mathf.MoveTowards(anim, hold ? anim : a, dt / 0.05f);
            if (group != null) group.alpha = anim;
            float s = Mathf.Lerp(0.94f, 1f, Mathf.Clamp01(elapsed / 0.16f));
            root.localScale = new Vector3(s, s, 1f);
        }
    }

    // R12.1.3 combo collection: 16 entries, discovered vs active, silhouettes for undiscovered.
    public class R5ComboBook
    {
        private readonly R5MobileUI ui;
        private RectTransform root;
        private CanvasGroup group;
        private RectTransform panel, gridRoot;
        private TextMeshProUGUI header, detail;
        private float u;
        private float lastU = -1f;
        private bool animOpen;
        private float anim;
        private List<Dictionary<string, object>> rows = new List<Dictionary<string, object>>();
        private string selectedId = "";
        private float refreshTimer;
        private string signature = "";
        public int DiscoveredCount { get; private set; }
        public int ActiveCount { get; private set; }
        public int EntryCount { get { return rows.Count; } }
        public string SelectedId { get { return selectedId; } }
        public bool IsOpen { get; private set; }
        public string HeaderText { get { return header != null ? header.text : ""; } }
        public string DetailText { get { return detail != null ? detail.text : ""; } }

        public R5ComboBook(R5MobileUI owner) { ui = owner; }

        private void EnsureRoot()
        {
            if (root != null) return;
            root = R5UiKit.Stretch(ui.dayLayer, "R5ComboBook");
            group = R5UiKit.Group(root);
            group.alpha = 0f;
            group.blocksRaycasts = false;
            RectTransform dim = R5UiKit.Stretch(root, "Dim");
            Image dimImg = R5UiKit.AddImage(dim, null, new Color(0.04f, 0.09f, 0.18f, 0.56f), true);
            R5UiKit.MakeButton(dim, Close, "ui_click", 0.4f);
            panel = R5UiKit.Rect(root, "Panel");
            R5UiKit.Sliced(panel, "detail", 1.0f, Color.white, true);
            header = R5UiKit.Text(panel, "Header", "", 32f, R5Colors.DeepInk, TextAlignmentOptions.Left, true, true);
            detail = R5UiKit.Text(panel, "Detail", "", 22f, R5Colors.InkSoft, TextAlignmentOptions.TopLeft, false, false, true);
            gridRoot = R5UiKit.Rect(panel, "Grid");
            Button close = R5UiKit.IconButton(panel, "Close", "close", 44f, 84f, Close, u, "ui_click", 0.6f);
            R5UiKit.Place((RectTransform)close.transform, R5UiKit.TopRight, R5UiKit.Center, -50f, -44f, 84f, 84f);
            root.gameObject.SetActive(false);
        }

        public void Layout(R5Metrics m)
        {
            EnsureRoot();
            u = m.u;
            lastU = u;
            float W = Mathf.Min(m.W - 60f * u, 1180f * u);
            float H = Mathf.Min(m.H - 60f * u, 760f * u);
            R5UiKit.Place(panel, R5UiKit.Center, R5UiKit.Center, 0f, 0f, W, H);
            Image pbg = panel.GetComponent<Image>();
            if (pbg != null) pbg.pixelsPerUnitMultiplier = 1f / (1.0f * u);
            float pad = 30f * u;
            R5UiKit.Place(header.rectTransform, R5UiKit.TopLeft, R5UiKit.TopLeft, pad + 8f * u, -18f * u, W - pad * 2f - 96f * u, 46f * u);
            header.fontSize = 32f * u;
            float detailH = 86f * u;
            float gridH = H - 84f * u - detailH - 26f * u;
            R5UiKit.Place(gridRoot, R5UiKit.TopLeft, R5UiKit.TopLeft, pad, -84f * u, W - pad * 2f, gridH);
            R5UiKit.Place(detail.rectTransform, R5UiKit.BottomLeft, R5UiKit.BottomLeft, pad + 6f * u, 14f * u, W - pad * 2f - 12f * u, detailH - 14f * u);
            detail.fontSize = 22f * u;
            signature = "";
            Refresh(true);
        }

        public void Open()
        {
            EnsureRoot();
            if (IsOpen) return;
            IsOpen = true;
            animOpen = true;
            root.gameObject.SetActive(true);
            root.SetAsLastSibling();
            Layout(ui.Meta);
            AudioManager.PlaySfx("ui_click", 0.55f);
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            animOpen = false;
            if (group != null) group.blocksRaycasts = false;
        }

        public void Tick(float dt)
        {
            if (root == null) return;
            if (IsOpen && Mathf.Abs(lastU - ui.Meta.u) > 0.0001f) Layout(ui.Meta);
            anim = Mathf.MoveTowards(anim, animOpen ? 1f : 0f, dt / 0.16f);
            if (group != null)
            {
                group.alpha = anim;
                group.blocksRaycasts = animOpen && anim > 0.4f;
            }
            if (!animOpen && anim <= 0f && root.gameObject.activeSelf) root.gameObject.SetActive(false);
            if (!IsOpen) return;
            refreshTimer -= dt;
            if (refreshTimer <= 0f)
            {
                refreshTimer = 0.4f;
                Refresh(false);
            }
        }

        private void Refresh(bool force)
        {
            ER3Engine e = R5Data.Engine;
            if (e == null) { rows.Clear(); return; }
            rows = e.ComboCollection();
            int disc = 0, act = 0;
            var sb = new System.Text.StringBuilder();
            foreach (var r in rows)
            {
                bool d = J.Bool(r, "discovered"), a = J.Bool(r, "active");
                if (d) disc++;
                if (a) act++;
                sb.Append(J.Str(r, "id")).Append(d ? '1' : '0').Append(a ? '1' : '0');
            }
            DiscoveredCount = disc;
            ActiveCount = act;
            header.text = "街区组合图鉴 · 已发现 " + disc + "/" + rows.Count + " · 生效中 " + act;
            string sig = sb.ToString() + "|" + selectedId + "|" + Mathf.RoundToInt(u * 100f);
            if (!force && sig == signature) return;
            signature = sig;
            if (string.IsNullOrEmpty(selectedId) && rows.Count > 0)
            {
                foreach (var r in rows) if (J.Bool(r, "discovered")) { selectedId = J.Str(r, "id"); break; }
            }
            RebuildGrid();
            RefreshDetail();
        }

        private void RebuildGrid()
        {
            for (int i = gridRoot.childCount - 1; i >= 0; i--) Object.Destroy(gridRoot.GetChild(i).gameObject);
            if (rows.Count == 0) return;
            Rect gr = gridRoot.rect;
            float gw = gridRoot.sizeDelta.x;
            float gh = gridRoot.sizeDelta.y;
            float gap = 10f * u;
            float cw = (gw - gap * 3f) / 4f;
            float ch = (gh - gap * 3f) / 4f;
            for (int i = 0; i < rows.Count && i < 16; i++)
            {
                var r = rows[i];
                int idx = i;
                string id = J.Str(r, "id");
                bool disc = J.Bool(r, "discovered"), act = J.Bool(r, "active");
                RectTransform cell = R5UiKit.Rect(gridRoot, "Cell_" + id);
                R5UiKit.Place(cell, R5UiKit.TopLeft, R5UiKit.TopLeft, (i % 4) * (cw + gap), -(i / 4) * (ch + gap), cw, ch);
                Image bg = R5UiKit.AddImage(cell, R5Glyphs.SoftRect(1f), act ? R5Colors.Mint : R5Colors.A(R5Colors.PaperShade, 0.7f), true);
                bg.type = Image.Type.Sliced;
                bg.pixelsPerUnitMultiplier = 1f / (0.75f * u);
                R5UiKit.MakeButton(cell, () => Select(id), "ui_click", 0.4f).targetGraphic = bg;
                if (id == selectedId)
                {
                    RectTransform ring = R5UiKit.Rect(cell, "Ring");
                    ring.anchorMin = Vector2.zero; ring.anchorMax = Vector2.one;
                    ring.offsetMin = new Vector2(-1f, -1f); ring.offsetMax = new Vector2(1f, 1f);
                    Image ri = R5UiKit.AddImage(ring, R5UiKit.OutlineRounded, R5Colors.Teal, false);
                    ri.type = Image.Type.Sliced;
                    ri.pixelsPerUnitMultiplier = 1f / (0.75f * u);
                }
                float bh = Mathf.Min(62f * u, ch * 0.48f);
                RectTransform br = R5UiKit.Rect(cell, "Badge");
                R5UiKit.Place(br, R5UiKit.TopCenter, R5UiKit.TopCenter, 0f, -4f * u, bh, bh);
                Image bi = R5UiKit.AddImage(br, R5TownArt.ComboBadge(id), disc ? Color.white : new Color(0.10f, 0.15f, 0.24f, 0.32f), false);
                bi.preserveAspect = true;
                string nm = disc ? J.Str(r, "name", id) : "未发现的组合";
                TextMeshProUGUI nt = R5UiKit.Text(cell, "Name", nm, 22f * u, disc ? R5Colors.DeepInk : R5Colors.LockGray, TextAlignmentOptions.Center, false, true);
                R5UiKit.Place(nt.rectTransform, R5UiKit.TopCenter, R5UiKit.TopCenter, 0f, -(bh + 8f * u), cw - 8f * u, 30f * u);
                nt.enableAutoSizing = true; nt.fontSizeMin = 15f * u; nt.fontSizeMax = 22f * u;
                nt.enableWordWrapping = false;
                nt.overflowMode = TextOverflowModes.Ellipsis;
                string tag = act ? "生效中" : (disc ? "已发现" : "未发现");
                TextMeshProUGUI tt = R5UiKit.Text(cell, "Tag", tag, 18f * u, act ? R5Colors.Hex("1E6B3A") : R5Colors.InkSoft, TextAlignmentOptions.Center, false, false);
                R5UiKit.Place(tt.rectTransform, R5UiKit.BottomCenter, R5UiKit.BottomCenter, 0f, 4f * u, cw - 8f * u, 26f * u);
                tt.fontSize = 18f * u;
            }
        }

        public void Select(string id)
        {
            selectedId = id ?? "";
            signature = "";
            Refresh(true);
        }

        private void RefreshDetail()
        {
            if (detail == null) return;
            Dictionary<string, object> row = null;
            foreach (var r in rows) if (J.Str(r, "id") == selectedId) { row = r; break; }
            if (row == null)
            {
                detail.text = "尚未发现任何街区组合。把住宅、商店和生产建筑用道路连在一起试试。";
                return;
            }
            if (!J.Bool(row, "discovered"))
            {
                detail.text = "这个组合还没有被发现。把不同建筑沿道路安放在同一片街区，可能会出现新的组合。";
                return;
            }
            var names = new List<string>();
            var ml = J.Arr(row, "members");
            if (ml != null)
                foreach (var o in ml)
                {
                    var md = o as Dictionary<string, object>;
                    if (md != null) names.Add(J.Str(md, "name", J.Str(md, "bid", "")));
                }
            string state = J.Bool(row, "active") ? "当前生效" : "曾经达成";
            detail.text = J.Str(row, "name") + " · " + state + "\n成员：" + string.Join("、", names.ToArray()) + "\n效果：" + J.Str(row, "effect", "");
        }

        public bool TryGetEntry(int i, out string id, out bool discovered, out bool active)
        {
            id = null; discovered = active = false;
            if (i < 0 || i >= rows.Count) return false;
            id = J.Str(rows[i], "id");
            discovered = J.Bool(rows[i], "discovered");
            active = J.Bool(rows[i], "active");
            return true;
        }

        public bool TryGetCellCenterSafe(int i, out Vector2 c)
        {
            c = Vector2.zero;
            if (gridRoot == null || i < 0 || i >= gridRoot.childCount) return false;
            return ui.RectCenterSafe((RectTransform)gridRoot.GetChild(i), out c);
        }
    }
}
