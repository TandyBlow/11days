using System.Collections.Generic;
using EconomyR3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MobileUIR5
{
    // R12.1.3 building management status icons with real-rule entries, declutter, zoom LOD and click-to-explain.
    public class R5StatusOverlay
    {
        private class IconSlot
        {
            public RectTransform rt;
            public Image bg, ring, icon;
            public TextMeshProUGUI count;
            public Button btn;
            public int uid = -1;
            public Dictionary<string, object> entry;
        }
        private class Candidate
        {
            public int uid;
            public ER3Building b;
            public List<Dictionary<string, object>> entries;
            public Dictionary<string, object> top;
        }

        private readonly R5MobileUI ui;
        private RectTransform root;
        private RectTransform summaryRt;
        private TextMeshProUGUI summaryText;
        private readonly List<IconSlot> pool = new List<IconSlot>();
        private float u;
        private float lastU = -1f;
        private bool bound;
        private float refreshAt;
        private int lastActionUid = -1;
        private float lastActionAt = -99f;
        private readonly Dictionary<int, float> readyUntil = new Dictionary<int, float>();
        private readonly Dictionary<int, float> comboUntil = new Dictionary<int, float>();
        private readonly Dictionary<int, string> comboName = new Dictionary<int, string>();
        private readonly List<Candidate> candidates = new List<Candidate>();
        private readonly List<int> renderedUids = new List<int>();
        private readonly List<string> renderedCodes = new List<string>();
        private readonly List<Vector2> renderedScreen = new List<Vector2>();
        private readonly List<Rect> placedRects = new List<Rect>();

        public int RenderedCount { get { return renderedUids.Count; } }
        public int CandidateCount { get { return candidates.Count; } }
        public int MergedHiddenCount { get; private set; }
        public string HideReason { get; private set; }
        public int LastClickedUid { get; private set; }
        public string LastReasonText { get; private set; }
        public IList<int> RenderedUids { get { return renderedUids; } }
        public IList<string> RenderedCodes { get { return renderedCodes; } }
        public bool IsShowing { get { return root != null && root.gameObject.activeInHierarchy && HideReason == ""; } }

        public R5StatusOverlay(R5MobileUI owner)
        {
            ui = owner;
            HideReason = "init";
        }

        private void Bind()
        {
            if (bound) return;
            EconomyR3Runtime rt = EconomyR3Runtime.Instance;
            if (rt == null) return;
            rt.BuildingReady += OnBuildingReady;
            rt.ComboFirstDiscovered += OnComboDiscovered;
            bound = true;
        }

        public void Dispose()
        {
            EconomyR3Runtime rt = EconomyR3Runtime.Instance;
            if (bound && rt != null)
            {
                rt.BuildingReady -= OnBuildingReady;
                rt.ComboFirstDiscovered -= OnComboDiscovered;
            }
            bound = false;
        }

        private void OnBuildingReady(int uid, string bid)
        {
            readyUntil[uid] = Time.unscaledTime + 5.0f;
        }

        private void OnComboDiscovered(List<Dictionary<string, object>> list)
        {
            if (list == null) return;
            float now = Time.unscaledTime;
            foreach (var o in list)
            {
                var uids = o.ContainsKey("uids") ? o["uids"] as List<int> : null;
                if (uids == null) continue;
                foreach (int uid in uids)
                {
                    comboUntil[uid] = now + 6.0f;
                    comboName[uid] = J.Str(o, "name", "");
                }
            }
        }

        public void Layout(R5Metrics m)
        {
            EnsureRoot();
            u = m.u;
            lastU = u;
            for (int i = root.childCount - 1; i >= 0; i--) Object.Destroy(root.GetChild(i).gameObject);
            pool.Clear();
            BuildSummary();
            int n = 32;
            for (int i = 0; i < n; i++)
            {
                var s = new IconSlot();
                RectTransform rt = R5UiKit.Rect(root, "Status_" + i);
                rt.anchorMin = rt.anchorMax = R5UiKit.BottomLeft;
                rt.pivot = R5UiKit.Center;
                rt.sizeDelta = new Vector2(64f * u, 64f * u);
                s.rt = rt;
                s.btn = R5UiKit.MakeButton(rt, () => OnClick(s), null);
                RectTransform circleRt = R5UiKit.Rect(rt, "Bg");
                circleRt.sizeDelta = new Vector2(46f * u, 46f * u);
                s.bg = R5UiKit.AddImage(circleRt, R5Glyphs.Circle(), R5Colors.A(R5Colors.Paper, 0.94f), false);
                RectTransform ringRt = R5UiKit.Rect(rt, "Ring");
                ringRt.sizeDelta = new Vector2(48f * u, 48f * u);
                s.ring = R5UiKit.AddImage(ringRt, R5Glyphs.Ring(), R5Colors.Coral, false);
                RectTransform ir = R5UiKit.Rect(rt, "Icon");
                ir.sizeDelta = new Vector2(36f * u, 36f * u);
                s.icon = R5UiKit.AddImage(ir, null, Color.white, false);
                s.icon.preserveAspect = true;
                RectTransform cr = R5UiKit.Rect(rt, "Count");
                R5UiKit.Place(cr, R5UiKit.TopRight, R5UiKit.Center, -5f * u, -4f * u, 24f * u, 24f * u);
                Image cbg = R5UiKit.AddImage(cr, R5Glyphs.Circle(), R5Colors.Coral, false);
                s.count = R5UiKit.Text(cr, "T", "", 16f * u, Color.white, TextAlignmentOptions.Center, false, true);
                s.count.rectTransform.anchorMin = Vector2.zero; s.count.rectTransform.anchorMax = Vector2.one;
                s.count.rectTransform.offsetMin = Vector2.zero; s.count.rectTransform.offsetMax = Vector2.zero;
                s.count.fontSize = 16f * u;
                rt.gameObject.SetActive(false);
                pool.Add(s);
            }
            if (root.transform.childCount > 0) root.SetAsFirstSibling();
        }

        private void BuildSummary()
        {
            summaryRt = R5UiKit.Rect(root, "StatusSummary");
            R5UiKit.Place(summaryRt, R5UiKit.TopCenter, R5UiKit.TopCenter, 0f, -(Mathf.Max(0.014f * ui.Meta.H, 12f * u) + 118f * u), 300f * u, 34f * u);
            Image bg = R5UiKit.AddImage(summaryRt, R5Glyphs.SoftRect(1f), new Color(0.055f, 0.184f, 0.486f, 0.82f), false);
            bg.type = Image.Type.Sliced;
            bg.pixelsPerUnitMultiplier = 1f / (0.7f * u);
            summaryText = R5UiKit.Text(summaryRt, "Text", "", 19f * u, R5Colors.Paper, TextAlignmentOptions.Center, false, false);
            summaryText.enableAutoSizing = true; summaryText.fontSizeMin = 13f * u; summaryText.fontSizeMax = 19f * u;
            R5UiKit.Place(summaryText.rectTransform, R5UiKit.BottomLeft, R5UiKit.BottomLeft, 4f * u, 0f, 292f * u, 34f * u);
            summaryRt.gameObject.SetActive(false);
        }

        private void EnsureRoot()
        {
            if (root != null) return;
            root = R5UiKit.Stretch(ui.hudLayer, "R5StatusOverlay");
            root.SetAsFirstSibling();
        }

        private bool ComputeHidden(out string why)
        {
            why = "";
            if (!ui.Active || !ui.HudVisible || ui.dayIntro.Visible) { why = "hud_hidden"; return true; }
            if (ui.PausedNow) { why = "paused"; return true; }
            if (ui.catalog != null && ui.catalog.IsOpen) { why = "catalog"; return true; }
            if (ui.planUi != null && ui.planUi.Active) { why = "plan"; return true; }
            if (ui.comboBook != null && ui.comboBook.IsOpen) { why = "combo_book"; return true; }
            if (ui.placement != null && (ui.placement.CurrentMode != R5PlacementUi.Mode.None || ui.placement.ModalOpen)) { why = "placement"; return true; }
            if (ui.kira != null && ui.kira.StoryBusy) { why = "story"; return true; }
            if (PrologueBridge.TailActive || ((PrologueBridge.SessionActive || PrologueBridge.TutorialActive) && !PrologueBridge.TutorialAllowOverlay)) { why = "story"; return true; }
            GameManager gm = GameManager.Instance;
            if (gm == null || (gm.CurrentState != GameState.Normal && gm.CurrentState != GameState.Building)) { why = "not_normal"; return true; }
            return false;
        }

        public void Tick(float dt)
        {
            Bind();
            if (root == null) return;
            if (Mathf.Abs(lastU - ui.Meta.u) > 0.0001f) Layout(ui.Meta);
            string why;
            if (ComputeHidden(out why))
            {
                if (HideReason != why) HideReason = why;
                HideAll();
                return;
            }
            HideReason = "";
            if (!root.gameObject.activeSelf) root.gameObject.SetActive(true);
            float now = Time.unscaledTime;
            if (now >= refreshAt) { refreshAt = now + 0.25f; RefreshCandidates(now); }
            LayoutVisible(now);
        }

        private void HideAll()
        {
            if (root.gameObject.activeSelf) root.gameObject.SetActive(false);
            for (int i = 0; i < pool.Count; i++) if (pool[i].rt.gameObject.activeSelf) pool[i].rt.gameObject.SetActive(false);
            renderedUids.Clear(); renderedCodes.Clear(); renderedScreen.Clear();
            MergedHiddenCount = 0;
        }

        private void RefreshCandidates(float now)
        {
            candidates.Clear();
            ER3Engine e = R5Data.Engine;
            EconomyR3Runtime rt = EconomyR3Runtime.Instance;
            if (e == null || rt == null) return;
            e.EnsureComputed();
            var expired = new List<int>();
            foreach (var kv in readyUntil) if (kv.Value < now) expired.Add(kv.Key);
            foreach (int k in expired) readyUntil.Remove(k);
            expired.Clear();
            foreach (var kv in comboUntil) if (kv.Value < now) expired.Add(kv.Key);
            foreach (int k in expired) { comboUntil.Remove(k); comboName.Remove(k); }
            foreach (var b in e.buildings)
            {
                BuildingInstance inst = rt.InstanceForUid(b.uid);
                if (inst == null) continue;
                var entries = e.StatusEntriesOf(b.uid);
                float until;
                if (comboUntil.TryGetValue(b.uid, out until) && until >= now)
                {
                    string nm = "";
                    comboName.TryGetValue(b.uid, out nm);
                    entries.Add(new Dictionary<string, object>
                    {
                        ["code"] = "combo", ["icon"] = "combo", ["label"] = "组合生效",
                        ["reason"] = "街区组合「" + nm + "」正在生效。", ["solution"] = "保持相关建筑连通，效果会持续生效。",
                        ["severity"] = 20, ["phase"] = true,
                    });
                }
                if (readyUntil.TryGetValue(b.uid, out until) && until >= now)
                {
                    entries.Add(new Dictionary<string, object>
                    {
                        ["code"] = "ready", ["icon"] = "ready", ["label"] = "已完工",
                        ["reason"] = "已经完工，可以开始营业了。", ["solution"] = "稍等片刻，开始营业后就会正常产生收益。",
                        ["severity"] = 30, ["phase"] = true,
                    });
                }
                if (entries.Count == 0) continue;
                entries.Sort((x, y) =>
                {
                    int c = ((int)y["severity"]).CompareTo((int)x["severity"]);
                    return c != 0 ? c : string.CompareOrdinal((string)x["code"], (string)y["code"]);
                });
                candidates.Add(new Candidate { uid = b.uid, b = b, entries = entries, top = entries[0] });
            }
            candidates.Sort((a, c) =>
            {
                int cmp = ((int)c.top["severity"]).CompareTo((int)a.top["severity"]);
                return cmp != 0 ? cmp : a.uid.CompareTo(c.uid);
            });
        }

        private void LayoutVisible(float now)
        {
            renderedUids.Clear(); renderedCodes.Clear(); renderedScreen.Clear();
            MergedHiddenCount = 0;
            int mergedFar = 0;
            placedRects.Clear();
            Camera cam = Camera.main;
            if (cam == null) return;
            float ortho = cam.orthographicSize;
            bool tut = PrologueBridge.TutorialAllowOverlay;
            bool hidePhase = !tut && ortho > 4.7f;
            bool hideSecondary = !tut && ortho > 5.6f;
            bool onlyCritical = !tut && ortho > 6.6f;
            int shown = 0;
            for (int i = 0; i < candidates.Count; i++)
            {
                Candidate c = candidates[i];
                int sev = (int)c.top["severity"];
                bool phase = J.Bool(c.top, "phase");
                if ((hidePhase && phase) || (hideSecondary && sev < 80) || (onlyCritical && sev < 90))
                {
                    mergedFar++;
                    continue;
                }
                if (shown >= pool.Count) { MergedHiddenCount = candidates.Count - shown; break; }
                BuildingInstance inst = EconomyR3Runtime.Instance != null ? EconomyR3Runtime.Instance.InstanceForUid(c.uid) : null;
                if (inst == null) continue;
                Vector3 wp = BuildingTopWorld(inst);
                Vector3 sp3 = cam.WorldToScreenPoint(wp);
                if (sp3.z < 0f) continue;
                Vector2 local;
                if (!ui.ScreenToSafe(sp3, out local)) continue;
                local.y += 26f * u;
                float hs = 30f * u;
                bool placed = false;
                Vector2 chosen = local;
                for (int attempt = 0; attempt < 5 && !placed; attempt++)
                {
                    Vector2 cand = local;
                    if (attempt == 1) cand.y += 50f * u;
                    else if (attempt == 2) cand.x -= 52f * u;
                    else if (attempt == 3) cand.x += 52f * u;
                    else if (attempt == 4) cand.y += 100f * u;
                    cand.x = Mathf.Clamp(cand.x, hs + 4f * u, ui.Meta.W - hs - 4f * u);
                    cand.y = Mathf.Clamp(cand.y, hs + 4f * u, ui.Meta.H - hs - 4f * u);
                    Rect r = new Rect(cand.x - 27f * u, cand.y - 27f * u, 54f * u, 54f * u);
                    bool hit = false;
                    for (int k = 0; k < placedRects.Count; k++) if (placedRects[k].Overlaps(r)) { hit = true; break; }
                    if (!hit)
                    {
                        placedRects.Add(r);
                        chosen = cand;
                        placed = true;
                    }
                }
                if (!placed)
                {
                    MergedHiddenCount = 1;
                    continue;
                }
                IconSlot slot = pool[shown];
                slot.uid = c.uid;
                slot.entry = c.top;
                string iconCode = J.Str(c.top, "icon", "work");
                string iconKey = iconCode == "road_off" ? "warning" : iconCode;
                bool rich = R5TownArt.IsBubbleStatus(iconKey);
                slot.icon.sprite = R5TownArt.StatusIcon(iconCode);
                slot.icon.enabled = slot.icon.sprite != null;
                // 水彩气泡图标自带圆框：不再叠圆底与描边环（R12.3 #13E）
                if (slot.bg != null && slot.bg.transform.parent != null) slot.bg.transform.parent.gameObject.SetActive(!rich);
                if (slot.ring != null && slot.ring.transform.parent != null) slot.ring.transform.parent.gameObject.SetActive(!rich);
                slot.icon.rectTransform.sizeDelta = rich ? new Vector2(64f * u, 64f * u) : new Vector2(36f * u, 36f * u);
                Color ringCol = sev >= 90 ? R5Colors.Coral : (sev >= 60 ? R5Colors.Amber : R5Colors.Teal);
                slot.ring.color = ringCol;
                slot.bg.color = R5Colors.A(phase ? R5Colors.PaperShade : R5Colors.Paper, 0.94f);
                int extra = c.entries.Count - 1;
                slot.count.text = (extra > 0 && !rich) ? (extra + 1).ToString() : "";
                if (slot.count.transform.parent != null) slot.count.transform.parent.gameObject.SetActive(extra > 0 && !rich);
                slot.rt.anchoredPosition = chosen;
                if (!slot.rt.gameObject.activeSelf) slot.rt.gameObject.SetActive(true);
                renderedUids.Add(c.uid);
                renderedCodes.Add(J.Str(c.top, "code", ""));
                renderedScreen.Add(new Vector2(sp3.x, sp3.y));
                shown++;
            }
            for (int i = shown; i < pool.Count; i++) if (pool[i].rt.gameObject.activeSelf) pool[i].rt.gameObject.SetActive(false);
            MergedHiddenCount = Mathf.Max(mergedFar, MergedHiddenCount);
            if (summaryText != null)
            {
                bool showSum = mergedFar > 0;
                if (summaryRt.gameObject.activeSelf != showSum) summaryRt.gameObject.SetActive(showSum);
                if (showSum) summaryText.text = "远处已合并 " + mergedFar + " 处经营提示";
            }
            HideReason = "";
        }

        private static Vector3 BuildingTopWorld(BuildingInstance inst)
        {
            Renderer r = inst.GetComponentInChildren<Renderer>();
            if (r != null) return new Vector3(r.bounds.center.x, r.bounds.max.y, r.bounds.center.z);
            return inst.transform.position + Vector3.up * 0.8f;
        }

        private void OnClick(IconSlot slot)
        {
            if (slot == null || slot.uid < 0 || slot.entry == null) return;
            // 双击同一图标只执行一次，避免收完立即误触下一动作（补货/播种）
            if (slot.uid == lastActionUid && Time.unscaledTime - lastActionAt < 0.35f) return;
            lastActionUid = slot.uid;
            lastActionAt = Time.unscaledTime;
            LastClickedUid = slot.uid;
            string label = J.Str(slot.entry, "label", "");
            string reason = J.Str(slot.entry, "reason", "");
            string sol = J.Str(slot.entry, "solution", "");
            EconomyR3Runtime rt = EconomyR3Runtime.Instance;
            // 手动经营：点图标执行一次该建筑的主操作，不自动弹详情（R12.3 #13E）
            if (rt != null && rt.engine != null && rt.engine.manual)
            {
                string code = J.Str(slot.entry, "code", "");
                if (code == "build" || code == "sow" || code == "harvest" || code == "restock" || code == "collect")
                {
                    var res = rt.DoBuildingAction(slot.uid, null);
                    string lab = res != null ? J.Str(res, "label", label) : label;
                    string rsn = res != null ? J.Str(res, "reason", "") : "";
                    bool ok = res != null && J.Bool(res, "ok");
                    LastReasonText = string.IsNullOrEmpty(rsn) ? lab : (ok ? lab + "：" + rsn : rsn);
                    ui.Toast(LastReasonText, 2.6f);
                    return;
                }
            }
            LastReasonText = label + "：" + reason + " " + sol;
            BuildingInstance inst = rt != null ? rt.InstanceForUid(slot.uid) : null;
            if (inst != null) ui.OpenDetailFor(inst);
            ui.Toast(LastReasonText, 4.5f);
        }

        public bool TryGetRenderedCenterSafe(int i, out Vector2 local)
        {
            local = Vector2.zero;
            if (i < 0 || i >= renderedUids.Count) return false;
            for (int k = 0; k < pool.Count; k++)
                if (pool[k].uid == renderedUids[i] && pool[k].rt.gameObject.activeSelf)
                {
                    local = pool[k].rt.anchoredPosition;
                    return true;
                }
            return false;
        }

        public bool TryGetRenderedScreen(int i, out Vector2 screen)
        {
            screen = Vector2.zero;
            if (i < 0 || i >= renderedScreen.Count) return false;
            screen = renderedScreen[i];
            return true;
        }

        public bool TryGetSlot(int uid, out RectTransform rect, out Vector2 safeCenter, out string code)
        {
            rect = null; safeCenter = Vector2.zero; code = "";
            if (root == null || !root.gameObject.activeInHierarchy || HideReason != "") return false;
            for (int k = 0; k < pool.Count; k++)
            {
                IconSlot s = pool[k];
                if (s.uid != uid || s.rt == null || !s.rt.gameObject.activeInHierarchy) continue;
                rect = s.rt;
                safeCenter = s.rt.anchoredPosition;
                code = s.entry != null ? J.Str(s.entry, "code", "") : "";
                return true;
            }
            return false;
        }
    }
}
