using System.Collections.Generic;
using EconomyR3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MobileUIR5
{
    // R12.4 实体掉落：待领图标 → 点击飞向资源栏 → 入账；飞行/数字变化期间冻结岛钟。
    public class R5DropLayer
    {
        private class Vis
        {
            public RectTransform root;
            public Image icon;
            public TextMeshProUGUI qty;
            public Button button;
        }

        private class Group
        {
            public string key, res;
            public int srcUid, x, y, firstId;
            public double amount;
            public ER3Drop first;
        }

        private class Flight
        {
            public RectTransform rt;
            public TextMeshProUGUI qty;
            public List<int> dropIds;
            public string res;
            public Vector2 from, to;
            public float t;
            public int phase; // 0 flight, 1 number pulse
            public float pulse;
        }

        private const float FlySec = 0.35f;
        private const float PulseSec = 0.22f;

        private readonly R5MobileUI ui;
        private RectTransform root;
        private RectTransform gateRoot;
        private TextMeshProUGUI gateText;
        private readonly List<RectTransform> gateRows = new List<RectTransform>();
        private readonly List<TextMeshProUGUI> gateRowTexts = new List<TextMeshProUGUI>();
        private RectTransform chip;
        private TextMeshProUGUI chipText;
        private RectTransform blocker;
        private readonly List<Vis> pool = new List<Vis>();
        private readonly List<Flight> flights = new List<Flight>();
        private float u = 1f, W, H;
        private bool gateVisible;
        private int gateSignature = -1;
        private bool offscreenFlag;

        public bool FlightActive { get { return flights.Count > 0; } }
        public int ActiveFlightCount { get { return flights.Count; } }
        public bool GateVisible { get { return gateVisible; } }
        public int VisibleDropCount { get; private set; }
        public int FlightCount { get; private set; }
        public int ClaimedCount { get; private set; }
        public string LastClaimedRes { get; private set; }
        public float LastFlightSeconds { get; private set; }
        public bool ChipVisible { get { return chip != null && chip.gameObject.activeSelf; } }
        public RectTransform GatePanel { get { return gateRoot; } }
        public RectTransform ChipRoot { get { return chip; } }

        public RectTransform VisRoot(int i)
        {
            if (i < 0 || i >= pool.Count || !pool[i].root.gameObject.activeSelf) return null;
            return pool[i].root;
        }

        public bool TryGetFlightInfo(int index, out Vector2 to, out int phase, out string res)
        {
            to = Vector2.zero; phase = -1; res = null;
            if (index < 0 || index >= flights.Count) return false;
            Flight f = flights[index];
            to = f.to; phase = f.phase; res = f.res;
            return true;
        }

        public R5DropLayer(R5MobileUI owner)
        {
            ui = owner;
        }

        public void Layout(R5Metrics m)
        {
            u = m.u; W = m.W; H = m.H;
            if (root == null)
            {
                root = R5UiKit.Stretch(ui.dropTopLayer, "R5DropLayer");
                root.SetAsLastSibling();
            }
            EnsureGate();
            for (int i = 0; i < pool.Count; i++) PlaceVis(pool[i]);
            EnsureChip();
            if (chip != null)
            {
                float topY = Mathf.Max(0.014f * H, 12f * u);
                R5UiKit.Place(chip, R5UiKit.TopRight, R5UiKit.TopRight, -Mathf.Max(0.040f * W, 56f * u), -(topY + 108f * u + 26f * u + 14f * u), 260f * u, 60f * u);
            }
        }

        private void PlaceVis(Vis v)
        {
            v.root.sizeDelta = new Vector2(78f * u, 78f * u);
            v.icon.rectTransform.sizeDelta = new Vector2(60f * u, 60f * u);
            v.qty.fontSize = 26f * u;
            v.qty.rectTransform.sizeDelta = new Vector2(140f * u, 34f * u);
            v.qty.rectTransform.anchoredPosition = new Vector2(0f, 22f * u);
        }

        private void EnsureChip()
        {
            if (chip != null) return;
            chip = R5UiKit.Rect(ui.dropTopLayer, "R5DropLocateChip");
            chip.anchorMin = chip.anchorMax = R5UiKit.TopRight;
            chip.pivot = R5UiKit.TopRight;
            R5UiKit.AddImage(chip, R5UiKit.SolidRounded, R5Colors.Teal, true).type = Image.Type.Sliced;
            chipText = R5UiKit.Text(chip, "Text", "", 24f * u, R5Colors.Paper, TextAlignmentOptions.Center, true, true);
            chipText.rectTransform.anchorMin = Vector2.zero;
            chipText.rectTransform.anchorMax = Vector2.one;
            chipText.rectTransform.offsetMin = Vector2.zero;
            chipText.rectTransform.offsetMax = Vector2.zero;
            R5UiKit.MakeButton(chip, OnChipClick, "ui_click", 0.6f);
            chip.gameObject.SetActive(false);
        }

        private void EnsureGate()
        {
            if (gateRoot != null) return;
            gateRoot = R5UiKit.Stretch(ui.dropTopLayer, "R5Day9Gate");
            RectTransform dim = R5UiKit.Stretch(gateRoot, "Dim");
            Image dimImg = dim.gameObject.AddComponent<Image>();
            dimImg.color = new Color(0.05f, 0.06f, 0.1f, 0.55f);
            dimImg.raycastTarget = true;
            R5Card card = R5Card.Build(gateRoot, "Card", 28f, u);
            card.root.anchorMin = card.root.anchorMax = R5UiKit.Center;
            card.root.pivot = R5UiKit.Center;
            card.root.sizeDelta = new Vector2(760f * u, 520f * u);
            gateText = R5UiKit.Text(card.root, "Title", "", 30f * u, R5Colors.DeepInk, TextAlignmentOptions.TopLeft, true, true, true);
            R5UiKit.Place(gateText.rectTransform, R5UiKit.TopLeft, R5UiKit.TopLeft, 36f * u, -30f * u, 688f * u, 92f * u);
            for (int i = 0; i < 10; i++)
            {
                int idx = i;
                RectTransform row = R5UiKit.Rect(card.root, "Row" + i);
                R5UiKit.Place(row, R5UiKit.TopLeft, R5UiKit.TopLeft, 36f * u, -(132f + i * 36f) * u, 688f * u, 34f * u);
                TextMeshProUGUI t = R5UiKit.Text(row, "Text", "", 24f * u, R5Colors.DeepInk, TextAlignmentOptions.Left, false, false);
                R5UiKit.Place(t.rectTransform, R5UiKit.CenterLeft, R5UiKit.CenterLeft, 0f, 0f, 360f * u, 34f * u);
                RectTransform locRt = R5UiKit.Rect(row, "Locate");
                R5UiKit.Place(locRt, R5UiKit.CenterRight, R5UiKit.CenterRight, -130f * u, 0f, 110f * u, 32f * u);
                R5UiKit.AddImage(locRt, R5UiKit.SolidRounded, R5Colors.PaperShade, true).type = Image.Type.Sliced;
                R5UiKit.MakeButton(locRt, () => OnGateLocateIndex(idx), "ui_click", 0.6f);
                TextMeshProUGUI locT = R5UiKit.Text(locRt, "T", "定位", 20f * u, R5Colors.DeepInk, TextAlignmentOptions.Center, false, true);
                locT.rectTransform.anchorMin = Vector2.zero; locT.rectTransform.anchorMax = Vector2.one;
                locT.rectTransform.offsetMin = Vector2.zero; locT.rectTransform.offsetMax = Vector2.zero;
                RectTransform clmRt = R5UiKit.Rect(row, "Claim");
                R5UiKit.Place(clmRt, R5UiKit.CenterRight, R5UiKit.CenterRight, 0f, 0f, 110f * u, 32f * u);
                R5UiKit.AddImage(clmRt, R5UiKit.SolidRounded, R5Colors.Teal, true).type = Image.Type.Sliced;
                R5UiKit.MakeButton(clmRt, () => OnGateClaimIndex(idx), "ui_click", 0.6f);
                TextMeshProUGUI clmT = R5UiKit.Text(clmRt, "T", "领取", 20f * u, R5Colors.Paper, TextAlignmentOptions.Center, false, true);
                clmT.rectTransform.anchorMin = Vector2.zero; clmT.rectTransform.anchorMax = Vector2.one;
                clmT.rectTransform.offsetMin = Vector2.zero; clmT.rectTransform.offsetMax = Vector2.zero;
                row.gameObject.SetActive(false);
                gateRows.Add(row); gateRowTexts.Add(t);
            }
            gateRoot.gameObject.SetActive(false);
        }

        public void Tick(float dt)
        {
            EnsureBlocker();
            TickFlight(dt);
            var e = R5Data.Engine;
            bool has = e != null && e.HasPendingDrops;
            bool gate = R5TimeControl.DayEndHold && has;
            if (gate != gateVisible)
            {
                gateVisible = gate;
                if (gateRoot != null) gateRoot.gameObject.SetActive(gate);
                gateSignature = -1;
            }
            if (gateVisible) RefreshGate(e);
            RefreshGroups(e);
            RefreshChip(e);
        }

        private void EnsureBlocker()
        {
            if (blocker == null)
            {
                blocker = R5UiKit.Stretch(ui.dropTopLayer, "R5DropBlocker");
                Image img = blocker.gameObject.AddComponent<Image>();
                img.color = new Color(0f, 0f, 0f, 0f);
                img.raycastTarget = false;
                blocker.gameObject.SetActive(false);
            }
        }

        private void RefreshGate(ER3Engine e)
        {
            if (gateRoot == null || e == null) return;
            int sig = e.pending_drops.Count * 131 + e.next_drop_id;
            for (int i = 0; i < e.pending_drops.Count && i < 10; i++)
            {
                var d = e.pending_drops[i];
                sig = sig * 31 + d.id * 7 + d.res.GetHashCode();
            }
            if (sig == gateSignature) return;
            gateSignature = sig;
            int n = Mathf.Min(e.pending_drops.Count, 10);
            gateText.text = "第九日结束前还有 " + e.pending_drops.Count + " 笔待领\n领取或入账后才能进入第十日；也可先定位来源再领取";
            for (int i = 0; i < gateRows.Count; i++)
            {
                bool show = i < n;
                if (gateRows[i].gameObject.activeSelf != show) gateRows[i].gameObject.SetActive(show);
                if (!show) continue;
                var d = e.pending_drops[i];
                ER3BuildingDef def = e.Def(d.srcBid);
                string srcName = def != null ? def.name : (d.src == "harvest" ? "农田" : d.src);
                gateRowTexts[i].text = R5DropArt.Label(d.res) + " " + R5DropArt.Qty(d.res, d.amount).TrimStart('+') + " · " + srcName + " (" + d.x + "," + d.y + ")";
            }
        }

        private void OnGateLocateIndex(int idx)
        {
            var e = R5Data.Engine;
            if (e == null || idx < 0 || idx >= e.pending_drops.Count) return;
            var d = e.pending_drops[idx];
            LocateDropCell(d.x, d.y);
        }

        private void OnGateClaimIndex(int idx)
        {
            var e = R5Data.Engine;
            if (e == null || idx < 0 || idx >= e.pending_drops.Count) return;
            OnClickDrop(e.pending_drops[idx].id);
        }

        private List<Group> BuildGroups(ER3Engine e)
        {
            var list = new List<Group>();
            if (e == null) return list;
            var map = new Dictionary<string, Group>();
            foreach (var d in e.pending_drops)
            {
                if (d.state != 0) continue; // 飞行中的由飞行物件表示
                string key = d.srcUid + "|" + d.res;
                Group g;
                if (!map.TryGetValue(key, out g))
                {
                    g = new Group { key = key, res = d.res, srcUid = d.srcUid, x = d.x, y = d.y, firstId = d.id, first = d };
                    map[key] = g;
                    list.Add(g);
                }
                g.amount += d.amount;
            }
            return list;
        }

        private Vector3 AnchorWorld(ER3Engine e, int srcUid, int x, int y)
        {
            var rt = EconomyR3Runtime.Instance;
            BuildingInstance inst = rt != null ? rt.InstanceForUid(srcUid) : null;
            if (inst != null) return inst.transform.position + Vector3.up * 0.55f;
            var grid = ui.Grid;
            if (grid != null) return grid.GetWorldPosition(x, y) + Vector3.up * 0.4f;
            return Vector3.zero;
        }

        private bool WorldToLocal(Vector3 world, out Vector2 local)
        {
            local = Vector2.zero;
            Camera cam = Camera.main;
            if (cam == null) return false;
            Vector3 sp = cam.WorldToScreenPoint(world);
            if (sp.z < 0f) return false;
            if (sp.x < 0f || sp.y < 0f || sp.x > Screen.width || sp.y > Screen.height) return false;
            return ui.ScreenToSafe(sp, out local);
        }

        private Vector2 DeterministicOffset(int id, string res)
        {
            uint h = (uint)(id * 2654435761u);
            for (int i = 0; i < res.Length; i++) h = h * 16777619u ^ (uint)res[i];
            float ang = (h & 1023) / 1024f * Mathf.PI * 2f;
            float rad = 30f * u + ((h >> 10) & 255) / 255f * 18f * u;
            return new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * rad;
        }

        private Vector2 ClampSafe(Vector2 p)
        {
            float m = 78f * u;
            float top = 150f * u;
            float bottom = 130f * u;
            p.x = Mathf.Clamp(p.x, m, Mathf.Max(m, W - m));
            p.y = Mathf.Clamp(p.y, bottom, Mathf.Max(bottom, H - top));
            float panelW = (ui.questPanel != null && ui.questPanel.BlockWidthPx > 0f) ? ui.questPanel.BlockWidthPx : 360f * u;
            float panelH = (ui.questPanel != null && ui.questPanel.BlockHeightPx > 0f) ? ui.questPanel.BlockHeightPx : 260f * u;
            if (p.x < panelW && p.y > H - panelH) p.x = Mathf.Min(W - m, panelW + 20f * u);
            return p;
        }

        private void RefreshGroups(ER3Engine e)
        {
            var groups = BuildGroups(e);
            bool anyOff = false;
            int used = 0;
            for (int i = 0; i < groups.Count; i++)
            {
                var g = groups[i];
                Vector2 local;
                if (!WorldToLocal(AnchorWorld(e, g.srcUid, g.x, g.y), out local)) { anyOff = true; continue; }
                local = ClampSafe(local + DeterministicOffset(g.firstId, g.res));
                Vis v = GetVis(used++);
                v.root.gameObject.SetActive(true);
                v.root.anchoredPosition = local;
                Sprite sp = R5DropArt.Icon(g.res);
                if (v.icon.sprite != sp) v.icon.sprite = sp;
                v.qty.text = R5DropArt.Qty(g.res, g.amount);
                v.button.onClick.RemoveAllListeners();
                string key = g.key;
                v.button.onClick.AddListener(() => OnClickGroup(key));
            }
            for (int i = used; i < pool.Count; i++)
                if (pool[i].root.gameObject.activeSelf) pool[i].root.gameObject.SetActive(false);
            VisibleDropCount = used;
            offscreenFlag = anyOff;
        }

        private Vis GetVis(int i)
        {
            while (pool.Count <= i) pool.Add(CreateVis());
            return pool[i];
        }

        private Vis CreateVis()
        {
            var v = new Vis();
            v.root = R5UiKit.Rect(root, "Drop" + pool.Count);
            v.root.anchorMin = v.root.anchorMax = R5UiKit.BottomLeft;
            v.root.pivot = R5UiKit.Center;
            v.button = R5UiKit.MakeButton(v.root, null, "ui_click", 0.7f);
            RectTransform sh = R5UiKit.Rect(v.root, "Shadow");
            sh.anchoredPosition = new Vector2(0f, -24f * u);
            sh.sizeDelta = new Vector2(56f * u, 16f * u);
            Image shImg = sh.gameObject.AddComponent<Image>();
            shImg.sprite = R5Glyphs.Dot();
            shImg.color = new Color(0.05f, 0.04f, 0.03f, 0.32f);
            shImg.raycastTarget = false;
            RectTransform ic = R5UiKit.Rect(v.root, "Icon");
            ic.sizeDelta = new Vector2(60f * u, 60f * u);
            v.icon = ic.gameObject.AddComponent<Image>();
            v.icon.preserveAspect = true;
            v.icon.raycastTarget = false;
            v.icon.color = Color.white;
            v.qty = R5UiKit.Text(v.root, "Qty", "", 26f * u, R5Colors.DeepInk, TextAlignmentOptions.Center, true, true);
            v.qty.rectTransform.anchoredPosition = new Vector2(0f, 22f * u);
            v.qty.rectTransform.sizeDelta = new Vector2(140f * u, 34f * u);
            v.qty.enableWordWrapping = false;
            v.qty.overflowMode = TextOverflowModes.Overflow;
            v.qty.outlineWidth = 0.2f;
            v.qty.outlineColor = new Color32(255, 248, 235, 255);
            v.root.gameObject.SetActive(false);
            return v;
        }

        private void RefreshChip(ER3Engine e)
        {
            if (chip == null) return;
            bool show = e != null && offscreenFlag && e.HasPendingDrops && !gateVisible && ui.Active && ui.HudVisible;
            if (chip.gameObject.activeSelf != show) chip.gameObject.SetActive(show);
            if (!show) return;
            int n = 0;
            foreach (var d in e.pending_drops) if (d.state == 0) n++;
            string txt = "待领 " + n + " · 定位";
            if (chipText.text != txt) chipText.text = txt;
        }

        private void OnChipClick()
        {
            var e = R5Data.Engine;
            if (e == null) return;
            foreach (var d in e.pending_drops)
            {
                if (d.state != 0) continue;
                LocateDropCell(d.x, d.y);
                return;
            }
        }

        public void LocateDropCell(int x, int y)
        {
            var grid = ui.Grid;
            if (grid == null) return;
            LocateWorld(grid.GetWorldPosition(x, y));
        }

        public void LocateWorld(Vector3 world)
        {
            CameraController cc = ui.CameraCtrl;
            Camera cam = Camera.main;
            if (cc == null || cam == null) return;
            ui.StartCoroutine(cc.MoveToView(world, cam.orthographicSize, 0.35f));
        }

        private void OnClickGroup(string key)
        {
            var e = R5Data.Engine;
            if (e == null) return;
            var ids = new List<int>();
            string res = null;
            double amount = 0;
            ER3Drop first = null;
            foreach (var d in e.pending_drops)
            {
                if (d.state != 0) continue;
                if (d.srcUid + "|" + d.res != key) continue;
                if (first == null) { first = d; res = d.res; }
                ids.Add(d.id);
                amount += d.amount;
            }
            if (ids.Count == 0) return;
            OnClickDrops(ids, res, amount, first);
        }

        public void OnClickDrop(int id)
        {
            var e = R5Data.Engine;
            if (e == null) return;
            var d = e.FindDrop(id);
            if (d == null || d.state != 0) return;
            OnClickDrops(new List<int> { id }, d.res, d.amount, d);
        }

        private void OnClickDrops(List<int> ids, string res, double amount, ER3Drop origin)
        {
            var e = R5Data.Engine;
            if (e == null || ids == null || ids.Count == 0) return;
            Vector2 from;
            if (!WorldToLocal(AnchorWorld(e, origin.srcUid, origin.x, origin.y), out from))
                from = new Vector2(W * 0.5f, H * 0.5f);
            RectTransform barRt = ui.topBar != null ? ui.topBar.GetBarRect(R5DropArt.BarIndex(res)) : null;
            Vector2 to = new Vector2(W * 0.5f, H - 60f * u);
            Vector2 bc;
            if (barRt != null && ui.RectCenterSafe(barRt, out bc)) to = bc;
            var claimed = new List<ER3Drop>();
            foreach (int id in ids)
            {
                var c = e.ClaimDrop(id);
                if (c != null) claimed.Add(c);
            }
            if (claimed.Count == 0) return;
            StartFlight(claimed, res, amount, from, to);
        }

        private void StartFlight(List<ER3Drop> claimed, string res, double amount, Vector2 from, Vector2 to)
        {
            R5TimeControl.BeginCollectFreeze();
            var f = new Flight { dropIds = new List<int>(), res = res, from = from, to = to, t = 0f, phase = 0 };
            foreach (var c in claimed) f.dropIds.Add(c.id);
            f.rt = R5UiKit.Rect(ui.dropTopLayer, "R5DropFlight");
            f.rt.anchorMin = f.rt.anchorMax = R5UiKit.BottomLeft;
            f.rt.pivot = R5UiKit.Center;
            f.rt.sizeDelta = new Vector2(72f * u, 72f * u);
            f.rt.anchoredPosition = from;
            RectTransform ic = R5UiKit.Rect(f.rt, "Icon");
            ic.sizeDelta = new Vector2(60f * u, 60f * u);
            Image icon = ic.gameObject.AddComponent<Image>();
            icon.sprite = R5DropArt.Icon(res);
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            f.qty = R5UiKit.Text(f.rt, "Qty", R5DropArt.Qty(res, amount), 26f * u, R5Colors.DeepInk, TextAlignmentOptions.Center, true, true);
            f.qty.rectTransform.anchoredPosition = new Vector2(0f, 22f * u);
            f.qty.rectTransform.sizeDelta = new Vector2(140f * u, 34f * u);
            f.qty.outlineWidth = 0.2f;
            f.qty.outlineColor = new Color32(255, 248, 235, 255);
            f.rt.SetAsLastSibling();
            flights.Add(f);
            FlightCount++;
        }

        private void TickFlight(float dt)
        {
            for (int fi = flights.Count - 1; fi >= 0; fi--)
            {
                Flight f = flights[fi];
                if (f.phase == 0)
                {
                    f.t += dt;
                    float k = Mathf.Clamp01(f.t / FlySec);
                    float e = k * k * (3f - 2f * k);
                    Vector2 pos = Vector2.Lerp(f.from, f.to, e);
                    pos.y += Mathf.Sin(e * Mathf.PI) * 60f * u;
                    f.rt.anchoredPosition = pos;
                    float s = Mathf.Lerp(1f, 0.72f, e);
                    f.rt.localScale = new Vector3(s, s, 1f);
                    if (k >= 1f)
                    {
                        LastFlightSeconds = f.t;
                        var eng = R5Data.Engine;
                        int creditedN = 0;
                        if (eng != null)
                        {
                            foreach (int id in f.dropIds)
                            {
                                var credited = eng.CreditDrop(id);
                                if (credited != null) creditedN++;
                            }
                        }
                        if (creditedN > 0)
                        {
                            ClaimedCount += creditedN;
                            LastClaimedRes = f.res;
                            var rt = EconomyR3Runtime.Instance;
                            if (rt != null) rt.SyncHud();
                            if (ui.topBar != null) ui.topBar.PulseBar(R5DropArt.BarIndex(f.res));
                            if (UnlockManager.Instance != null && GameManager.Instance != null)
                                UnlockManager.Instance.CheckForUnlocks(GameManager.Instance.day);
                        }
                        f.phase = 1;
                        f.pulse = 0f;
                        f.rt.anchoredPosition = f.to;
                    }
                }
                else
                {
                    f.pulse += dt;
                    float k = Mathf.Clamp01(f.pulse / PulseSec);
                    float s = Mathf.Lerp(1.18f, 0.55f, k);
                    f.rt.localScale = new Vector3(s, s, 1f);
                    CanvasGroup g = R5UiKit.Group(f.rt);
                    g.alpha = 1f - k;
                    bool pulseDone = k >= 1f && (ui.topBar == null || !ui.topBar.AnyPulseActive);
                    if (pulseDone)
                    {
                        if (f.rt != null) Object.Destroy(f.rt.gameObject);
                        R5TimeControl.EndCollectFreeze();
                        flights.RemoveAt(fi);
                    }
                }
            }
        }
    }
}
