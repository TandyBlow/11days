using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using EconomyR3;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MobileUIR5
{
    public class R5DragScroll : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public RectTransform content;
        public float viewH;
        public float contentH;
        public float scrollY;
        public float canvasScale = 1f;
        private float startY;
        private float startScroll;

        public float MaxScroll { get { return Mathf.Max(0f, contentH - viewH); } }

        public void ClampAndApply()
        {
            scrollY = Mathf.Clamp(scrollY, 0f, MaxScroll);
            if (content != null) content.anchoredPosition = new Vector2(0f, scrollY);
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            startY = eventData.position.y;
            startScroll = scrollY;
        }

        public void OnDrag(PointerEventData eventData)
        {
            float dy = (eventData.position.y - startY) / Mathf.Max(0.01f, canvasScale);
            scrollY = Mathf.Clamp(startScroll - dy, 0f, MaxScroll);
            ClampAndApply();
        }

        public void OnEndDrag(PointerEventData eventData) { }
    }

    public class R5RowSpec
    {
        public string key, label, value, badge;
        public Color valueColor = R5Colors.DeepInk;
        public bool expandable, expanded, highlight;
        public List<string> childLines = new List<string>();
        public List<string> badgeIds = new List<string>();
        public List<string> statusIcons = new List<string>();
    }

    public class R5RowRef
    {
        public R5RowSpec spec;
        public TextMeshProUGUI value;
        public Image bg;
        public Image chevron;
        public List<TextMeshProUGUI> children = new List<TextMeshProUGUI>();
    }

    // 两行标注文本规则（纯函数，便于单元测试）
    public static class R5LabelFormat
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        // 剩余秒向上取整到整秒，暂停时读数不变
        public static string FormatClock(double seconds)
        {
            int total = seconds > 0 ? (int)Math.Ceiling(seconds - 1e-6) : 0;
            if (total < 0) total = 0;
            return (total / 60).ToString("00", Inv) + ":" + (total % 60).ToString("00", Inv);
        }

        public static string FormatAmount(double v)
        {
            if (v <= 0) return "0";
            double r = Math.Round(v, 2);
            if (r < 0.005) r = 0.01;
            return r.ToString("0.##", Inv);
        }

        public static string FormatRemainPart(double v)
        {
            if (v <= 0) return "0";
            double r = Math.Round(v, 2);
            if (r < 0.01) r = 0.01;
            return r.ToString("0.##", Inv);
        }

        public static string FormatRemaining(double lot, double total)
        {
            return FormatRemainPart(lot) + "/" + FormatRemainPart(total);
        }

        public static string CollectStatus(double amount)
        {
            return "可收取 " + FormatAmount(amount) + " 金币";
        }

        public static string RipeStatus(double secondsLeft)
        {
            return "距离成熟 " + FormatClock(secondsLeft);
        }

        public static string IncomeStatus(double secondsLeft)
        {
            return "距离收益 " + FormatClock(secondsLeft);
        }

        public static string ShopOpenStatus(double lot, double total)
        {
            return "营业中 剩余 " + FormatRemaining(lot, total);
        }
    }

    // R12.4.1-B 建筑标注：默认两行无底板白字深描边；长按按需展开详情面板
    public class R5Detail
    {
        private R5MobileUI ui;
        private RectTransform root;
        private CanvasGroup group;
        private RectTransform labelRoot;
        private TextMeshProUGUI labelTitle, labelStatus;
        private float labelW, labelH;
        private string labelFullTitle = "", labelFullStatus = "";
        private string compactSig;
        private bool detailMode;
        private R5Card card;
        private RectTransform panel;
        private float panelW, panelH, u;
        private float anim;
        private int uid = -1;
        private int displayUid = -1;
        private BuildingInstance legacyTarget;
        private TextMeshProUGUI title, chipText, infoText, buffText;
        private Image chipBg;
        private RectTransform chipRt, cropRow;
        private readonly List<Button> cropBtns = new List<Button>();
        private string signature;
        private float refreshTimer;
        private bool dirty;
        private Dictionary<string, object> lastDetail;
        private float lastU = -1f;
        private readonly List<int> related = new List<int>();

        public bool IsOpen { get { return uid >= 0 || legacyTarget != null; } }
        public bool IsLegacy { get { return legacyTarget != null; } }
        public int Uid { get { return uid; } }
        public bool IsDetailOpen { get { return IsOpen && detailMode; } }
        public bool IsLabelMode { get { return IsOpen && !detailMode; } }
        public string TitleText { get { return title != null ? title.text : ""; } }
        public string StatusText { get { return chipText != null ? chipText.text : ""; } }
        public string FullTitle { get { return labelFullTitle; } }
        public string FullStatus { get { return labelFullStatus; } }
        public TextMeshProUGUI TitleLabel { get { return labelTitle; } }
        public TextMeshProUGUI StatusLabel { get { return labelStatus; } }
        public RectTransform LabelRoot { get { return labelRoot; } }
        public float PanelAnim { get { return anim; } }
        public Dictionary<string, object> LastDetail { get { return lastDetail; } }
        public RectTransform Panel { get { return detailMode ? panel : labelRoot; } }

        public R5Detail(R5MobileUI owner)
        {
            ui = owner;
        }

        private void EnsureRoot()
        {
            if (root != null) return;
            root = R5UiKit.Stretch(ui.hudLayer, "R5Detail");
            group = R5UiKit.Group(root);
            group.alpha = 1f;
            group.blocksRaycasts = false;
            group.interactable = true;
            root.gameObject.SetActive(false);
        }

        public void Layout(R5Metrics m)
        {
            EnsureRoot();
            u = m.u;
            lastU = u;
            if (labelRoot != null)
            {
                labelRoot.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(labelRoot.gameObject);
            }
            if (panel != null)
            {
                panel.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(panel.gameObject);
            }
            cropBtns.Clear();
            card = null;
            panel = null;
            title = chipText = infoText = buffText = null;
            chipBg = null;
            chipRt = null;
            cropRow = null;
            labelRoot = null;
            labelTitle = labelStatus = null;
            labelW = labelH = 0f;
            signature = null;
            compactSig = null;
            BuildCompactRoot();
            // 标注先激活再量字，否则首帧 TMP 未初始化导致尺寸过小
            if (labelRoot != null) labelRoot.gameObject.SetActive(!detailMode);
            if (IsOpen)
            {
                if (detailMode)
                {
                    EnsureDetailCard();
                    RefreshData(true, true);
                    SnapDetailPanel();
                }
                else
                {
                    RefreshCompact(true);
                    SnapLabel();
                }
            }
        }

        private void BuildCompactRoot()
        {
            labelRoot = R5UiKit.Rect(root, "Label");
            labelRoot.anchorMin = labelRoot.anchorMax = R5UiKit.BottomLeft;
            labelRoot.pivot = R5UiKit.BottomCenter;
            labelRoot.anchoredPosition = new Vector2(ui.Meta.W * 0.5f, ui.Meta.H * 0.5f);
            labelRoot.sizeDelta = Vector2.zero;
            labelTitle = R5UiKit.Text(labelRoot, "Title", "", 28f * Mathf.Max(0.01f, u), Color.white, TextAlignmentOptions.Center, false, true);
            ConfigureOutline(labelTitle);
            labelStatus = R5UiKit.Text(labelRoot, "Status", "", 22f * Mathf.Max(0.01f, u), Color.white, TextAlignmentOptions.Center, false, false);
            ConfigureOutline(labelStatus);
            labelRoot.gameObject.SetActive(false);
        }

        private static void ConfigureOutline(TextMeshProUGUI t)
        {
            if (t == null) return;
            t.color = Color.white;
            t.outlineColor = new Color32(20, 30, 40, 255);
            t.outlineWidth = 0.24f;
            t.raycastTarget = false;
            t.enableWordWrapping = false;
            t.richText = false;
        }

        private void EnsureDetailCard()
        {
            if (panel != null || root == null) return;
            card = R5Card.Build(root, "Detail", 22f, Mathf.Max(0.01f, u));
            if (card.fill != null) card.fill.raycastTarget = false;
            panel = card.root;
            panel.anchorMin = panel.anchorMax = R5UiKit.BottomLeft;
            panel.pivot = R5UiKit.BottomCenter;
            panel.anchoredPosition = new Vector2(ui.Meta.W * 0.5f, ui.Meta.H * 0.5f);
            panelW = Mathf.Min(320f * u, ui.Meta.W - 24f * u);
            panelH = 80f * u;
            panel.sizeDelta = new Vector2(panelW, panelH);
            signature = null;
            panel.gameObject.SetActive(IsOpen && detailMode);
            title = chipText = infoText = buffText = null;
            chipBg = null;
            chipRt = null;
            cropRow = null;
            cropBtns.Clear();
        }

        public void Show(int targetUid)
        {
            ShowInternal(targetUid, false);
        }

        public void ShowDetail(int targetUid)
        {
            ShowInternal(targetUid, true);
        }

        public void ShowLegacy(BuildingInstance inst)
        {
            ShowLegacyInternal(inst, false);
        }

        public void ShowLegacyDetail(BuildingInstance inst)
        {
            ShowLegacyInternal(inst, true);
        }

        private void ShowInternal(int targetUid, bool detail)
        {
            if (targetUid < 0) { Close(); return; }
            EnsureRoot();
            bool changed = uid != targetUid || legacyTarget != null || detailMode != detail;
            legacyTarget = null;
            uid = targetUid;
            displayUid = targetUid;
            detailMode = detail;
            if (changed) { signature = null; compactSig = null; }
            root.gameObject.SetActive(true);
            anim = 1f;
            if (group != null) group.alpha = 1f;
            bool relaid = false;
            if (labelRoot == null || lastU < 0f || Mathf.Abs(lastU - ui.Meta.u) > 0.0001f || u <= 0f)
            {
                Layout(ui.Meta);
                relaid = true;
            }
            if (!relaid)
            {
                if (detailMode)
                {
                    EnsureDetailCard();
                    if (panel != null && !panel.gameObject.activeSelf) panel.gameObject.SetActive(true);
                    RefreshData(true, true);
                    SnapDetailPanel();
                }
                else
                {
                    if (labelRoot != null && labelRoot.gameObject.activeSelf) labelRoot.gameObject.SetActive(true);
                    if (panel != null && panel.gameObject.activeSelf) panel.gameObject.SetActive(false);
                    RefreshCompact(true);
                    SnapLabel();
                }
            }
            ApplyLayerMode();
            dirty = true;
            if (R5Data.R3 && !detailMode) EconomyR3Api.RaiseSelection(uid);
            UpdateOverlay();
        }

        private void ShowLegacyInternal(BuildingInstance inst, bool detail)
        {
            if (inst == null) { Close(); return; }
            EnsureRoot();
            bool changed = legacyTarget != inst || uid >= 0 || detailMode != detail;
            legacyTarget = inst;
            uid = -1;
            displayUid = -1;
            detailMode = detail;
            if (changed) { signature = null; compactSig = null; }
            root.gameObject.SetActive(true);
            anim = 1f;
            if (group != null) group.alpha = 1f;
            bool relaid = false;
            if (labelRoot == null || lastU < 0f || Mathf.Abs(lastU - ui.Meta.u) > 0.0001f || u <= 0f)
            {
                Layout(ui.Meta);
                relaid = true;
            }
            if (!relaid)
            {
                if (detailMode)
                {
                    EnsureDetailCard();
                    if (panel != null && !panel.gameObject.activeSelf) panel.gameObject.SetActive(true);
                    RefreshData(true, true);
                    SnapDetailPanel();
                }
                else
                {
                    if (labelRoot != null && labelRoot.gameObject.activeSelf) labelRoot.gameObject.SetActive(true);
                    if (panel != null && panel.gameObject.activeSelf) panel.gameObject.SetActive(false);
                    RefreshCompact(true);
                    SnapLabel();
                }
            }
            ApplyLayerMode();
            dirty = true;
            UpdateOverlay();
        }

        // 空闲农田直点：按需详情并显示作物条
        public void ShowCrops(int targetUid)
        {
            if (targetUid < 0) return;
            if (uid != targetUid || legacyTarget != null || !detailMode) ShowInternal(targetUid, true);
            dirty = true;
            RefreshData(true, true);
            SnapDetailPanel();
        }

        private void ApplyLayerMode()
        {
            if (!detailMode && labelRoot != null)
            {
                title = labelTitle;
                chipText = labelStatus;
                infoText = null;
                buffText = null;
                chipBg = null;
            }
            if (group != null)
            {
                group.blocksRaycasts = detailMode;
            }
            if (detailMode)
            {
                if (labelRoot != null && labelRoot.gameObject.activeSelf) labelRoot.gameObject.SetActive(false);
                if (panel != null && !panel.gameObject.activeSelf) panel.gameObject.SetActive(true);
            }
            else
            {
                if (panel != null && panel.gameObject.activeSelf) panel.gameObject.SetActive(false);
                if (labelRoot != null && !labelRoot.gameObject.activeSelf) labelRoot.gameObject.SetActive(true);
            }
        }

        public void Close()
        {
            bool wasOpen = uid >= 0 || legacyTarget != null;
            bool wasLegacy = legacyTarget != null;
            uid = -1;
            displayUid = -1;
            legacyTarget = null;
            detailMode = false;
            anim = 0f;
            if (group != null) { group.alpha = 1f; group.blocksRaycasts = false; }
            if (labelRoot != null && labelRoot.gameObject.activeSelf) labelRoot.gameObject.SetActive(false);
            if (panel != null && panel.gameObject.activeSelf) panel.gameObject.SetActive(false);
            if (root != null && root.gameObject.activeSelf) root.gameObject.SetActive(false);
            if (wasOpen)
            {
                if (!wasLegacy && R5Data.R3) EconomyR3Api.RaiseSelection(-1);
                if (ui != null && ui.overlay != null) ui.overlay.ClearPulse();
                if (ui != null) ui.OnDetailClosed();
            }
        }

        public void ForceCloseImmediate()
        {
            uid = -1;
            displayUid = -1;
            legacyTarget = null;
            detailMode = false;
            anim = 0f;
            if (group != null) { group.alpha = 1f; group.blocksRaycasts = false; }
            if (labelRoot != null && labelRoot.gameObject.activeSelf) labelRoot.gameObject.SetActive(false);
            if (panel != null && panel.gameObject.activeSelf) panel.gameObject.SetActive(false);
            if (root != null && root.gameObject.activeSelf) root.gameObject.SetActive(false);
        }

        private BuildingInstance CurrentInstance()
        {
            if (legacyTarget != null) return legacyTarget;
            if (!R5Data.R3 || uid < 0) return null;
            EconomyR3Runtime rt = EconomyR3Runtime.Instance;
            return rt != null ? rt.InstanceForUid(uid) : null;
        }

        public void MarkDirty()
        {
            dirty = true;
        }

        private void UpdateOverlay()
        {
            if (uid < 0 || legacyTarget != null || !R5Data.R3) { ui.overlay.ClearPulse(); return; }
            related.Clear();
            related.AddRange(R5Data.RelatedUids(uid));
            ui.overlay.ShowSelection(ui.Grid, uid, related);
        }

        public void Tick(float dt)
        {
            if (root == null) return;
            if (IsOpen && Mathf.Abs(lastU - ui.Meta.u) > 0.0001f) Layout(ui.Meta);
            if (!IsOpen)
            {
                if (root.gameObject.activeSelf) root.gameObject.SetActive(false);
                return;
            }
            BuildingInstance inst = CurrentInstance();
            if (inst == null || !inst.gameObject.activeInHierarchy)
            {
                Close();
                return;
            }
            if (!root.gameObject.activeSelf) root.gameObject.SetActive(true);
            if (group != null) group.alpha = 1f;
            anim = 1f;
            refreshTimer -= dt;
            bool refresh = dirty || refreshTimer <= 0f;
            if (refresh) refreshTimer = 0.25f;
            if (detailMode)
            {
                if (panel == null) EnsureDetailCard();
                if (group != null) group.blocksRaycasts = true;
                if (labelRoot != null && labelRoot.gameObject.activeSelf) labelRoot.gameObject.SetActive(false);
                if (panel != null && !panel.gameObject.activeSelf) panel.gameObject.SetActive(true);
                if (refresh)
                {
                    RefreshData(false, dirty);
                }
                SnapDetailPanel(inst);
            }
            else
            {
                if (group != null) group.blocksRaycasts = false;
                if (panel != null && panel.gameObject.activeSelf) panel.gameObject.SetActive(false);
                if (labelRoot != null && !labelRoot.gameObject.activeSelf) labelRoot.gameObject.SetActive(true);
                if (refresh)
                {
                    RefreshCompact(false);
                }
                SnapLabel(inst);
            }
            dirty = false;
        }

        // ---------------- compact two-line label

        private void RefreshCompact(bool force)
        {
            if (uid < 0 && legacyTarget == null) return;
            string t, s;
            ComputeCompact(out t, out s);
            labelFullTitle = t ?? "";
            labelFullStatus = s ?? "";
            string sig = labelFullTitle + "|" + labelFullStatus;
            if (force || compactSig == null || sig != compactSig || labelRoot == null)
            {
                compactSig = sig;
                RebuildCompact(labelFullTitle, labelFullStatus);
            }
            title = labelTitle;
            chipText = labelStatus;
            infoText = null;
            buffText = null;
            chipBg = null;
        }

        private void ComputeCompact(out string titleStr, out string statusStr)
        {
            titleStr = "";
            statusStr = "";
            bool useLegacy = legacyTarget != null || !R5Data.R3;
            if (!useLegacy)
            {
                Dictionary<string, object> d = EconomyR3Api.BuildingDetail(uid);
                lastDetail = d;
                if (d == null) return;
                ER3Engine e = R5Data.Engine;
                ER3Building b = null;
                if (e != null) e.by_uid.TryGetValue(uid, out b);
                string bid = J.Str(d, "bid");
                string cat = J.Str(d, "cat");
                string cropId = J.Str(d, "crop", "");
                bool isGift = J.Bool(d, "is_gift");
                bool manualMode = e != null && e.manual;
                Dictionary<string, object> ms = manualMode && e != null ? e.ManualStateOf(uid) : null;
                string name = J.Str(d, "name", bid);
                if (string.IsNullOrEmpty(name) || name == bid) name = R5Data.UnlockName(bid);
                string skinId = uid >= 0 && R5Data.R3 && EconomyR3Runtime.Instance != null
                    ? EconomyR3Runtime.Instance.SkinIdForUid(uid) : null;
                if (!string.IsNullOrEmpty(skinId))
                {
                    string skinName = R5Data.UnlockName(skinId);
                    if (!string.IsNullOrEmpty(skinName)) name = skinName;
                }
                titleStr = name ?? "";
                bool isFarm = bid == "farm";
                int state = J.Int(d, "state", 1);
                double eT = e != null ? e.t : 0;
                if (isFarm && state == 1 && !string.IsNullOrEmpty(cropId))
                {
                    bool occupied = manualMode && ms != null ? J.Int(ms, "phase", 0) > 0 : J.Num(d, "next_yield", -1) >= 0;
                    if (occupied)
                    {
                        string cn = CropName(d, cropId);
                        if (!string.IsNullOrEmpty(cn) && cn != "—") titleStr = cn;
                    }
                }
                bool roadLike = cat == "road" || (b != null && b.is_road);
                bool needsRoad = cat == "residence" || cat == "commerce";
                bool accessible = b != null ? b.accessible : true;
                if (roadLike) statusStr = accessible ? "已连通" : "道路未连通";
                else if (needsRoad && !accessible) statusStr = "道路未连通";
                else if (state != 1)
                {
                    if (manualMode && ms != null && J.Str(ms, "mode", "") == "construction")
                    {
                        int stages = Mathf.Max(1, J.Int(ms, "stages", 1));
                        int stage = Mathf.Clamp(J.Int(ms, "stage", 0), 0, stages);
                        statusStr = "施工中 " + stage + "/" + stages;
                    }
                    else statusStr = "施工中";
                }
                else if (isGift)
                {
                    statusStr = "地标";
                }
                else if (manualMode && ms != null && J.Str(ms, "mode", "") != "other")
                {
                    statusStr = ManualCompactStatus(d, ms, bid, cat, isFarm, eT);
                }
                else
                {
                    statusStr = AutoCompactStatus(d, bid, cat, isFarm, eT);
                }
                if (string.IsNullOrEmpty(statusStr)) statusStr = "生效中";
                return;
            }
            BuildingInstance inst = legacyTarget;
            if (inst == null && uid >= 0 && EconomyR3Runtime.Instance != null)
                inst = EconomyR3Runtime.Instance.InstanceForUid(uid);
            BuildingData bd = inst != null ? inst.GetBuildingData() : null;
            if (bd != null)
            {
                string bid = bd.name;
                titleStr = !string.IsNullOrEmpty(bd.buildingName) ? bd.buildingName : R5Data.UnlockName(bid);
                bool gift = bd == (BuildManager.Instance != null ? BuildManager.Instance.FountainBuildingData : null) || bd.isSpecialReplacement;
                if (gift) statusStr = "地标";
                else if (bd.buildingType == BuildingType.Road) statusStr = "已连通";
                else if (inst != null && inst.IsUnderConstruction) statusStr = "施工中";
                else statusStr = "营业中";
            }
            else
            {
                statusStr = "生效中";
            }
        }

        private static string ManualCompactStatus(Dictionary<string, object> d, Dictionary<string, object> ms,
            string bid, string cat, bool isFarm, double eT)
        {
            string mode = J.Str(ms, "mode", "");
            string action = J.Str(ms, "action", "none");
            bool canAct = J.Bool(ms, "can_act");
            string reason = J.Str(ms, "reason", "");
            if (mode == "residence")
            {
                if (action == "collect" || canAct)
                    return R5LabelFormat.CollectStatus(J.Num(ms, "pending_income", 0));
                double next = J.Num(ms, "next_income_at", 0);
                return R5LabelFormat.IncomeStatus(next > eT ? next - eT : 0);
            }
            if (mode == "shop")
            {
                int phase = J.Int(ms, "phase", 0);
                if (phase == 2) return R5LabelFormat.CollectStatus(J.Num(ms, "pending_income", 0));
                if (phase == 1) return R5LabelFormat.ShopOpenStatus(J.Num(ms, "lot_goods", 0), J.Num(ms, "restock", 0));
                if (canAct) return "需补货";
                return string.IsNullOrEmpty(reason) ? "需补货" : "需补货（" + reason + "）";
            }
            if (mode == "farm")
            {
                int phase = J.Int(ms, "phase", 0);
                if (phase == 0) return "可种植";
                if (phase == 1)
                {
                    double ripe = J.Num(ms, "ripe_at", 0);
                    return R5LabelFormat.RipeStatus(ripe > eT ? ripe - eT : 0);
                }
                if (phase == 2)
                {
                    if (canAct) return "可收获";
                    return string.IsNullOrEmpty(reason) ? "可收获" : "可收获（" + reason + "）";
                }
                return "生长中";
            }
            return AutoCompactStatus(d, bid, cat, isFarm, eT);
        }

        private static string AutoCompactStatus(Dictionary<string, object> d, string bid, string cat, bool isFarm, double eT)
        {
            if (isFarm)
            {
                double ny = J.Num(d, "next_yield", -1);
                if (ny > eT) return R5LabelFormat.RipeStatus(ny - eT);
                return "生长中";
            }
            if (cat == "residence")
            {
                if (J.Bool(d, "shortage_active")) return "缺粮";
                double ni = J.Num(d, "next_income_at", -1);
                if (ni > eT) return R5LabelFormat.IncomeStatus(ni - eT);
                return "营业中";
            }
            if (cat == "commerce")
            {
                if (J.Bool(d, "stocked_out")) return "缺货";
                return "营业中";
            }
            if (cat == "production")
            {
                double cycle = J.Num(d, "cycle", 0);
                double ny = J.Num(d, "next_yield", -1);
                if (ny > eT && cycle > 0.01)
                {
                    float prog = Mathf.Clamp01((float)(1.0 - (ny - eT) / cycle));
                    return "生产中 " + Mathf.RoundToInt(prog * 100f) + "%";
                }
                return "运转中";
            }
            if (cat == "public" || cat == "scenery") return "生效中";
            return "";
        }

        private void RebuildCompact(string titleStr, string statusStr)
        {
            if (labelRoot == null || labelTitle == null || labelStatus == null) return;
            float uu = Mathf.Max(0.01f, u);
            float W = ui.Meta.W;
            float edge = 8f * uu;
            float padX = 4f * uu, padY = 3f * uu, gap = 1f * uu;
            float maxOuter = Mathf.Min(420f * uu, Mathf.Max(60f * uu, W - edge * 2f - 4f * uu));
            float maxContent = Mathf.Max(40f, maxOuter - padX * 2f);
            float tFs, tW, tH, sFs, sW, sH;
            FitLine(labelTitle, titleStr, 28f * uu, 15f * uu, maxContent, out tFs, out tW, out tH);
            bool hasStatus = !string.IsNullOrEmpty(statusStr);
            if (hasStatus) FitLine(labelStatus, statusStr, 22f * uu, 13f * uu, maxContent, out sFs, out sW, out sH);
            else { sFs = 22f * uu; sW = 0f; sH = 0f; }

            float contentW = Mathf.Max(tW, hasStatus ? sW : 0f);
            contentW = Mathf.Clamp(contentW, Mathf.Min(48f * uu, maxContent), maxContent);
            labelW = contentW + padX * 2f;
            labelH = padY * 2f + tH + (hasStatus ? gap + sH : 0f);
            labelRoot.sizeDelta = new Vector2(labelW, labelH);

            float rectW = labelW - padX * 2f;
            R5UiKit.Place(labelTitle.rectTransform, R5UiKit.TopCenter, R5UiKit.TopCenter, 0f, -padY, rectW, tH);
            if (hasStatus)
                R5UiKit.Place(labelStatus.rectTransform, R5UiKit.TopCenter, R5UiKit.TopCenter, 0f, -(padY + tH + gap), rectW, sH);
            labelTitle.ForceMeshUpdate();
            if (hasStatus) labelStatus.ForceMeshUpdate();
        }

        public static void FitLine(TextMeshProUGUI t, string s, float maxSize, float minSize, float maxW,
            out float fs, out float w, out float h)
        {
            fs = maxSize;
            w = 0f;
            h = 0f;
            if (t == null) return;
            string txt = s ?? "";
            t.text = txt;
            t.enableAutoSizing = false;
            t.enableWordWrapping = false;
            t.fontSize = maxSize;
            t.overflowMode = TextOverflowModes.Overflow;
            t.ForceMeshUpdate();
            Vector2 pref = t.GetPreferredValues(txt, 0f, 0f);
            if (pref.x > maxW && pref.x > 0.01f)
            {
                float scaled = Mathf.Max(minSize, maxSize * maxW / pref.x);
                fs = scaled;
                t.fontSize = fs;
                t.ForceMeshUpdate();
                pref = t.GetPreferredValues(txt, 0f, 0f);
                if (pref.x > maxW + 0.5f)
                {
                    t.overflowMode = TextOverflowModes.Ellipsis;
                    t.ForceMeshUpdate();
                    w = maxW;
                    h = pref.y;
                    return;
                }
                w = pref.x;
                h = pref.y;
                return;
            }
            w = pref.x;
            h = pref.y;
        }

        private void SnapLabel(BuildingInstance inst = null)
        {
            if (labelRoot == null) return;
            if (inst == null) inst = CurrentInstance();
            if (inst == null)
            {
                if (labelRoot.gameObject.activeSelf) labelRoot.gameObject.SetActive(false);
                return;
            }
            Camera cam = Camera.main;
            if (cam == null) return;
            Bounds vb;
            Vector3 top = R123ConstructionVisual.VisibleTopWorld(inst, out vb) + Vector3.up * 0.08f;
            Vector3 sp = cam.WorldToScreenPoint(top);
            if (sp.z <= 0.01f)
            {
                if (labelRoot.gameObject.activeSelf) labelRoot.gameObject.SetActive(false);
                return;
            }
            Vector2 a;
            if (!ui.ScreenToSafe(sp, out a)) return;
            if (!labelRoot.gameObject.activeSelf) labelRoot.gameObject.SetActive(true);
            float uu = Mathf.Max(0.01f, u);
            float W = ui.Meta.W, H = ui.Meta.H;
            float edge = 8f * uu;
            float w = Mathf.Min(labelW, Mathf.Max(0f, W - edge * 2f));
            float h = Mathf.Min(labelH, Mathf.Max(0f, H - edge * 2f));
            Rect iconR = default(Rect);
            bool hasIcon = false;
            if (uid >= 0 && legacyTarget == null && ui.statusOverlay != null)
            {
                RectTransform irt;
                Vector2 ic;
                string icode;
                if (ui.statusOverlay.TryGetSlot(uid, out irt, out ic, out icode) && irt != null)
                    hasIcon = ui.RectSafe(irt, out iconR);
            }
            float gap = 4f * uu;
            float minX = edge + w * 0.5f;
            float maxX = Mathf.Max(minX, W - edge - w * 0.5f);
            float x = Mathf.Clamp(a.x, minX, maxX);
            float y = hasIcon ? Mathf.Max(a.y + gap, iconR.yMax + 3f * uu) : a.y + gap;
            float maxY = Mathf.Max(edge, H - edge - h);
            if (y > maxY)
            {
                float below = hasIcon ? iconR.yMin - 3f * uu - h : maxY;
                y = below >= edge ? Mathf.Min(maxY, below) : maxY;
            }
            y = Mathf.Clamp(y, edge, maxY);
            Rect prefer = new Rect(x - w * 0.5f, y, w, h);
            var obs = new List<Rect>();
            if (hasIcon) obs.Add(iconR);
            List<KeyValuePair<string, Rect>> all = ui.CollectLayoutBounds();
            if (all != null)
            {
                for (int i = 0; i < all.Count; i++)
                {
                    if (all[i].Key != null && all[i].Key.StartsWith("detail.")) continue;
                    obs.Add(all[i].Value);
                }
            }
            if (OverlapsAny(prefer, obs))
            {
                float m = 3f * uu;
                var cand = new List<Rect>();
                cand.Add(prefer);
                for (int i = 0; i < obs.Count; i++)
                {
                    Rect o = obs[i];
                    if (!prefer.Overlaps(o)) continue;
                    float lx = Mathf.Clamp(o.xMin - m - w * 0.5f, minX, maxX);
                    float rx = Mathf.Clamp(o.xMax + m + w * 0.5f, minX, maxX);
                    float ty = Mathf.Clamp(o.yMax + m, edge, maxY);
                    float by = Mathf.Clamp(o.yMin - m - h, edge, maxY);
                    cand.Add(new Rect(lx - w * 0.5f, y, w, h));
                    cand.Add(new Rect(rx - w * 0.5f, y, w, h));
                    cand.Add(new Rect(x - w * 0.5f, ty, w, h));
                    cand.Add(new Rect(x - w * 0.5f, by, w, h));
                    cand.Add(new Rect(lx - w * 0.5f, ty, w, h));
                    cand.Add(new Rect(rx - w * 0.5f, ty, w, h));
                    cand.Add(new Rect(lx - w * 0.5f, by, w, h));
                    cand.Add(new Rect(rx - w * 0.5f, by, w, h));
                }
                Rect best = prefer;
                float bestScore = float.MaxValue;
                for (int i = 0; i < cand.Count; i++)
                {
                    Rect c = cand[i];
                    if (OverlapsAny(c, obs)) continue;
                    float dx = c.center.x - prefer.center.x;
                    float dy = c.y - prefer.y;
                    float score = Mathf.Abs(dx) + Mathf.Abs(dy) * 1.25f;
                    if (score < bestScore) { bestScore = score; best = c; }
                }
                if (bestScore < float.MaxValue)
                {
                    x = best.center.x;
                    y = best.y;
                }
            }
            labelRoot.anchoredPosition = new Vector2(x, y);
            if (root != null && root.parent == ui.hudLayer && root.GetSiblingIndex() != ui.hudLayer.childCount - 1)
                root.SetAsLastSibling();
        }

        private static bool OverlapsAny(Rect r, List<Rect> obs)
        {
            for (int i = 0; i < obs.Count; i++)
            {
                Rect o = obs[i];
                Rect p = new Rect(o.xMin - 1f, o.yMin - 1f, o.width + 2f, o.height + 2f);
                if (r.Overlaps(p)) return true;
            }
            return false;
        }

        // ---------------- on-demand detail panel

        private void SnapDetailPanel(BuildingInstance inst = null)
        {
            if (panel == null) return;
            if (inst == null) inst = CurrentInstance();
            if (inst == null)
            {
                if (panel.gameObject.activeSelf) panel.gameObject.SetActive(false);
                return;
            }
            Camera cam = Camera.main;
            if (cam == null) return;
            Bounds vb;
            Vector3 top = R123ConstructionVisual.VisibleTopWorld(inst, out vb) + Vector3.up * 0.08f;
            Vector3 sp = cam.WorldToScreenPoint(top);
            if (sp.z <= 0.01f)
            {
                if (panel.gameObject.activeSelf) panel.gameObject.SetActive(false);
                return;
            }
            Vector2 local;
            if (!ui.ScreenToSafe(sp, out local)) return;
            if (!panel.gameObject.activeSelf) panel.gameObject.SetActive(true);
            float W = ui.Meta.W, H = ui.Meta.H;
            float uu = Mathf.Max(0.01f, u);
            float edge = 8f * uu;
            float w = Mathf.Min(panelW, Mathf.Max(0f, W - edge * 2f));
            float h = Mathf.Min(panelH, Mathf.Max(0f, H - edge * 2f));
            float x = Mathf.Clamp(local.x, edge + w * 0.5f, W - edge - w * 0.5f);
            float y = Mathf.Clamp(local.y + 4f * uu, edge, H - edge - h);
            panel.anchoredPosition = new Vector2(x, y);
        }

        private static bool IsMutedStatus(string s)
        {
            if (string.IsNullOrEmpty(s)) return true;
            return s.Contains("路网") || s.Contains("未接") || s.Contains("未连通") || s.Contains("施工") || s.Contains("道路未");
        }

        private void RefreshData(bool force, bool rebuild)
        {
            if (uid < 0 && legacyTarget == null) return;
            bool useLegacy = legacyTarget != null || !R5Data.R3;
            Dictionary<string, object> d = (!useLegacy && R5Data.R3) ? EconomyR3Api.BuildingDetail(uid) : null;
            BuildingData legacyBd = null;
            lastDetail = d;
            string bid = "";
            string status = "营业中";
            Color chipCol = R5Colors.Mint;
            Color chipInk = R5Colors.Hex("1E6B3A");
            string info = "";
            string buff = "";
            bool isGift = false, constructing = false, isFarm = false;
            string cropId = "";
            string cat = "";
            List<string> cropIdList = null;
            List<string> cropNameList = null;
            string selectedCrop = "";
            bool showCrops = false;
            Dictionary<string, object> manualState = null;
            bool manualMode = R5Data.Engine != null && R5Data.Engine.manual;

            if (d != null)
            {
                bid = J.Str(d, "bid");
                cat = J.Str(d, "cat");
                isGift = J.Bool(d, "is_gift");
                constructing = J.Int(d, "state", 1) != 1;
                cropId = J.Str(d, "crop", "");
                if (manualMode && uid >= 0) manualState = R5Data.Engine.ManualStateOf(uid);
                string effectText = J.Str(d, "effect_text", "");

                if (constructing) status = "";
                else if (cat == "commerce" && J.Bool(d, "stocked_out")) { status = "缺货"; chipCol = R5Colors.Coral; chipInk = Color.white; }
                else if (cat == "residence" && J.Bool(d, "shortage_active")) { status = "缺粮"; chipCol = R5Colors.Coral; chipInk = Color.white; }
                else if (isGift) status = "地标";
                else if (cat == "road") status = "";
                if (!constructing && status.Length > 0)
                {
                    string stText = J.Str(d, "status_text", "");
                    if (!string.IsNullOrEmpty(stText) && !IsMutedStatus(stText))
                    {
                        status = stText;
                        if (J.Bool(d, "status_problem", false)) { chipCol = R5Colors.Coral; chipInk = Color.white; }
                        else { chipCol = R5Colors.Mint; chipInk = R5Colors.Hex("1E6B3A"); }
                    }
                }
                if (!constructing && manualState != null)
                {
                    string ml = J.Str(manualState, "label", "");
                    if (!string.IsNullOrEmpty(ml) && !IsMutedStatus(ml))
                    {
                        status = ml;
                        if (J.Bool(manualState, "can_act")) { chipCol = R5Colors.Mint; chipInk = R5Colors.Hex("1E6B3A"); }
                        else if (ml.Contains("未") || ml.Contains("满") || ml.Contains("不足")) { chipCol = R5Colors.Coral; chipInk = Color.white; }
                        else { chipCol = R5Colors.PaperShade; chipInk = R5Colors.DeepInk; }
                    }
                }
                if (constructing) status = "";
                if (string.IsNullOrEmpty(effectText) && R5Data.R3)
                {
                    ER3BuildingDef def0 = R5Data.Engine.Def(bid);
                    if (def0 != null) effectText = EconomyR3Text.ListEffect(def0);
                }

                isFarm = bid == "farm";
                double eT = R5Data.Engine != null ? R5Data.Engine.t : 0;
                if (!constructing)
                {
                    if (manualState != null)
                    {
                        int mph = J.Int(manualState, "phase", 0);
                        if (cat == "residence")
                        {
                            double pend = J.Num(manualState, "pending_income");
                            if (J.Bool(manualState, "can_act") && status == "可收取")
                                status = "可收取 ¥" + R5Fmt.Num2(pend);
                            else if (pend > 0.001) info = "待收 ¥" + R5Fmt.Num2(pend);
                        }
                        else if (cat == "commerce")
                        {
                            double pend = J.Num(manualState, "pending_income");
                            double restock = J.Num(manualState, "restock");
                            if (mph == 1) info = "余货 " + R5LabelFormat.FormatRemaining(J.Num(manualState, "lot_goods", 0), restock);
                            if (mph == 0 && restock > 0.0005) info = "补货 -" + R5Fmt.Num2(restock) + " 库存";
                            if (pend > 0.001)
                            {
                                if (J.Bool(manualState, "can_act") && status == "可收取") status = "可收取 ¥" + R5Fmt.Num2(pend);
                                else info = (info.Length > 0 ? info + " · " : "") + "待收 ¥" + R5Fmt.Num2(pend);
                            }
                        }
                        else if (isFarm)
                        {
                            double yld = J.Num(manualState, "yield");
                            double mprog = J.Num(manualState, "progress");
                            double ripeAt = J.Num(manualState, "ripe_at");
                            double mrem = ripeAt > eT ? ripeAt - eT : 0;
                            if (mph == 2) info = "产量 " + R5Fmt.Num2(yld) + " 货";
                            else if (mph == 1) info = "生长 " + Mathf.RoundToInt((float)(mprog * 100.0)) + "% · 剩 " + Mathf.CeilToInt((float)mrem) + " 秒";
                        }
                        else if (cat == "production")
                        {
                            info = "周期 " + R5Fmt.Num2(J.Num(d, "cycle")) + " 秒 · 产 " + R5Fmt.Num2(J.Num(d, "yield")) + " 货";
                        }
                    }
                    else
                    {
                        double cycle = J.Num(d, "cycle");
                        double nextYield = J.Num(d, "next_yield", -1);
                        if (cat == "production")
                        {
                            double yld = J.Num(d, "yield");
                            double prog = nextYield >= 0 && cycle > 0.01 ? Mathf.Clamp01((float)(1.0 - (nextYield - eT) / cycle)) : 0;
                            double rem = nextYield >= 0 ? Mathf.Max(0f, (float)(nextYield - eT)) : -1;
                            info = isFarm && rem >= 0
                                ? "生长 " + Mathf.RoundToInt((float)(prog * 100)) + "% · 产 " + R5Fmt.Num2(yld) + " 货"
                                : "周期 " + R5Fmt.Num2(cycle) + " 秒 · 产 " + R5Fmt.Num2(yld) + " 货";
                        }
                        else if (cat == "residence")
                        {
                            info = "收入 " + R5Fmt.Num2(J.Num(d, "income_per_min")) + "/分 · 人口 " + R5Fmt.Int(J.Num(d, "pop"));
                        }
                        else if (cat == "commerce")
                        {
                            info = "收入 " + R5Fmt.Num2(J.Num(d, "income_per_min")) + "/分 · 售价 " + R5Fmt.Num2(J.Num(d, "price"));
                        }
                        else if (cat == "public" || cat == "scenery")
                        {
                            ER3BuildingDef defInfo = R5Data.Engine.Def(bid);
                            double radius = defInfo != null ? defInfo.radius : 0;
                            int benCount = R5Data.Beneficiaries(uid).Count;
                            info = "范围 " + R5Fmt.Num2(radius) + " 格" + (benCount > 0 ? " · 影响 " + benCount + " 栋" : "");
                        }
                    }
                }
                if (isFarm && !constructing)
                {
                    var crops = J.Arr(d, "crops");
                    if (crops != null && crops.Count > 0)
                    {
                        cropIdList = new List<string>();
                        cropNameList = new List<string>();
                        foreach (var co in crops)
                        {
                            var cd = co as Dictionary<string, object>;
                            if (cd == null) continue;
                            string cid = J.Str(cd, "id");
                            if (string.IsNullOrEmpty(cid)) continue;
                            cropIdList.Add(cid);
                            cropNameList.Add(J.Str(cd, "name", cid));
                        }
                        if (cropIdList.Count > 0)
                        {
                            showCrops = true;
                            selectedCrop = manualState != null ? J.Str(manualState, "crop", cropId) : cropId;
                        }
                    }
                }
                buff = BuildBuffText(d, bid, cat, effectText);
            }
            else
            {
                BuildingInstance inst = legacyTarget;
                if (inst == null && uid >= 0 && EconomyR3Runtime.Instance != null)
                    inst = EconomyR3Runtime.Instance.InstanceForUid(uid);
                if (inst != null) legacyBd = inst.GetBuildingData();
                status = "营业中";
                if (legacyBd != null)
                {
                    bid = legacyBd.name;
                    isGift = legacyBd == (BuildManager.Instance != null ? BuildManager.Instance.FountainBuildingData : null) || legacyBd.isSpecialReplacement;
                    if (isGift) status = "地标";
                    else if (legacyBd.buildingType == BuildingType.Road) status = "";
                    if (legacyBd.population > 0) info = "人口 " + legacyBd.population;
                    else if (legacyBd.rewards > 0) info = "产出 " + legacyBd.rewards + " 金";
                    buff = "占地 " + legacyBd.width + "×" + legacyBd.height + " · 造价 " + legacyBd.cost + " 金";
                    if (isGift) buff = "赠送建筑，不可拆除 · " + buff;
                }
                else
                {
                    status = "";
                    info = "";
                    buff = "";
                }
            }

            string name = d != null ? J.Str(d, "name", bid) : R5Data.UnlockName(bid);
            if (string.IsNullOrEmpty(name) || name == bid)
                name = legacyBd != null && !string.IsNullOrEmpty(legacyBd.buildingName) ? legacyBd.buildingName : R5Data.UnlockName(bid);
            string skinId = d != null && uid >= 0 && R5Data.R3 && EconomyR3Runtime.Instance != null
                ? EconomyR3Runtime.Instance.SkinIdForUid(uid) : null;
            if (!string.IsNullOrEmpty(skinId))
            {
                string skinName = R5Data.UnlockName(skinId);
                if (!string.IsNullOrEmpty(skinName)) name = skinName;
            }
            string titleStr = name ?? "";
            if (isFarm && !constructing && d != null && !string.IsNullOrEmpty(cropId))
            {
                bool occupied = manualState != null ? J.Int(manualState, "phase", 0) > 0 : J.Num(d, "next_yield", -1) >= 0;
                if (occupied)
                {
                    string cn = CropName(d, cropId);
                    if (!string.IsNullOrEmpty(cn) && cn != "—") titleStr = cn;
                }
            }

            var sigSb = new StringBuilder();
            sigSb.Append(titleStr).Append('|').Append(status).Append('|').Append(chipCol).Append('|').Append(chipInk).Append('|').Append(info).Append('|').Append(buff).Append('|').Append(showCrops ? '1' : '0').Append('|').Append(selectedCrop).Append('|');
            if (showCrops && cropIdList != null)
                for (int i = 0; i < cropIdList.Count; i++) sigSb.Append(cropIdList[i]).Append(':').Append(cropNameList[i]).Append(';');
            string sig = sigSb.ToString();
            if (rebuild || force || signature == null || sig != signature || panel == null)
            {
                signature = sig;
                RebuildDetail(titleStr, status, chipCol, chipInk, info, buff, cropIdList, cropNameList, selectedCrop, showCrops);
            }
        }

        private string BuildBuffText(Dictionary<string, object> d, string bid, string cat, string effectText)
        {
            var parts = new List<string>();
            ER3BuildingDef def = R5Data.R3 && R5Data.Engine != null ? R5Data.Engine.Def(bid) : null;
            string eff = cat == "public" && def != null ? EconomyR3Text.PublicEffect(def) : effectText;
            if (string.IsNullOrEmpty(eff) && def != null) eff = EconomyR3Text.ListEffect(def);
            if (!string.IsNullOrEmpty(eff)) parts.Add(eff);
            if (cat == "scenery" && R61DecorationEconomy.IsR61(bid))
                parts.Add("邻近加成：1–2 格内住宅/商铺 租金/售价 +1%/件，最多 +3%");
            string decor = J.Str(d, "decor_note", "");
            if (!string.IsNullOrEmpty(decor) && (cat == "residence" || cat == "commerce"))
            {
                double pct = 0;
                object bo;
                if (d.TryGetValue("breakdown", out bo))
                {
                    var dm = bo as Dictionary<string, double>;
                    if (dm != null) dm.TryGetValue("decor_pct", out pct);
                    else
                    {
                        var om = bo as Dictionary<string, object>;
                        if (om != null) pct = J.Num(om, "decor_pct", 0);
                    }
                }
                parts.Add((pct > 0.0005 ? "装饰 +" + R5Fmt.Pct(pct) : "装饰未生效") + " · 每件+1% 上限+3%");
            }
            var srcs = J.Arr(d, "source_names");
            if (srcs != null && srcs.Count > 0)
            {
                var sb = new StringBuilder();
                int n = 0;
                foreach (var so in srcs)
                {
                    var sd = so as Dictionary<string, object>;
                    if (sd == null) continue;
                    string nm = J.Str(sd, "name", "");
                    if (string.IsNullOrEmpty(nm)) continue;
                    double val = J.Num(sd, "value", 0);
                    if (n > 0) sb.Append("、");
                    sb.Append(nm);
                    if (Mathf.Abs((float)val) > 0.0005f)
                        sb.Append(Mathf.Abs((float)val) <= 2f ? " " + R5Fmt.Pct(val) : " +" + R5Fmt.Num2(val));
                    n++;
                    if (n >= 3) break;
                }
                if (n > 0)
                {
                    if (srcs.Count > n) sb.Append(" 等");
                    parts.Add("增益：" + sb);
                }
            }
            var combos = J.Arr(d, "combos_active");
            if (combos != null && combos.Count > 0)
            {
                var sb = new StringBuilder();
                int n = 0;
                foreach (var o in combos)
                {
                    var co = J.Obj(o);
                    if (co == null) continue;
                    if (n > 0) sb.Append("、");
                    sb.Append(J.Str(co, "name", J.Str(co, "id", "")));
                    n++;
                    if (n >= 2) break;
                }
                if (n > 0) parts.Add("组合：" + sb + (combos.Count > n ? " 等" : ""));
            }
            var opts = J.Arr(d, "combo_options");
            if (opts != null)
            {
                foreach (var o in opts)
                {
                    var co = J.Obj(o);
                    if (co == null || J.Bool(co, "active")) continue;
                    if (J.Int(co, "missing_count", 99) > 1) continue;
                    string nm = J.Str(co, "name", J.Str(co, "id", ""));
                    if (string.IsNullOrEmpty(nm)) continue;
                    string miss = "";
                    var ml = J.Arr(co, "missing");
                    if (ml != null && ml.Count > 0) miss = ml[0] as string ?? "";
                    parts.Add("可凑组合：" + nm + (string.IsNullOrEmpty(miss) ? "" : "（还差 " + miss + "）"));
                    break;
                }
            }
            return string.Join("\n", parts.ToArray());
        }

        private void OnCropClick(string cropId)
        {
            if (uid < 0 || legacyTarget != null || !R5Data.R3) return;
            EconomyR3Runtime rt = EconomyR3Runtime.Instance;
            if (rt == null) return;
            if (rt.engine != null && rt.engine.manual)
            {
                if (!rt.SetCrop(uid, cropId))
                {
                    AudioManager.PlaySfx("error", 0.5f);
                    ui.Toast("生长中无法改种");
                    return;
                }
                var res = rt.DoBuildingAction(uid, "plant");
                bool plantOk = res != null && J.Bool(res, "ok");
                if (plantOk)
                {
                    AudioManager.PlaySfx("harvest", 0.55f);
                    var cd = R5Data.Engine != null ? R5Data.Engine.config.cropById : null;
                    string nm = cd != null && cd.ContainsKey(cropId) ? cd[cropId].name : CropName(lastDetail, cropId);
                    ui.Toast("播种：" + nm, 2.4f);
                    // 播种后回到两行标注：作物名 / 距离成熟
                    Show(uid);
                }
                else
                {
                    AudioManager.PlaySfx("error", 0.5f);
                    string rr = res != null ? J.Str(res, "reason", "") : "";
                    ui.Toast(string.IsNullOrEmpty(rr) ? "当前无法播种" : rr, 2.4f);
                    dirty = true;
                    RefreshData(true, true);
                }
                return;
            }
            string beforeCrop = lastDetail != null ? J.Str(lastDetail, "crop") : null;
            if (beforeCrop == cropId)
            {
                ui.Toast("已经在种这种作物了");
                return;
            }
            bool ok = rt.SetCrop(uid, cropId);
            if (ok)
            {
                AudioManager.PlaySfx("harvest", 0.55f);
                ui.Toast("已改种：" + CropName(lastDetail, cropId) + "（成长进度按比例保留）");
                Show(uid);
            }
            else
            {
                AudioManager.PlaySfx("error", 0.5f);
                ui.Toast("当前无法改种");
            }
        }

        private void RebuildDetail(string titleStr, string statusStr, Color chipCol, Color chipInk, string infoStr, string buffStr,
            List<string> cropIdList, List<string> cropNameList, string selectedCrop, bool showCrops)
        {
            if (panel == null) return;
            for (int i = panel.childCount - 1; i >= 0; i--)
            {
                Transform ch = panel.GetChild(i);
                if (ch.name == "Shadow" || ch.name == "Fill" || ch.name == "Outline") continue;
                ch.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(ch.gameObject);
            }
            title = chipText = infoText = buffText = null;
            chipBg = null;
            chipRt = null;
            cropRow = null;
            cropBtns.Clear();

            float uu = Mathf.Max(0.01f, u);
            float W = ui.Meta.W;
            float maxW = Mathf.Min(460f * uu, Mathf.Max(120f * uu, W - 24f * uu));
            float padX = 20f * uu, padY = 14f * uu;
            float maxContent = Mathf.Max(80f, maxW - padX * 2f);

            title = R5UiKit.Text(panel, "Title", titleStr, 30f * uu, R5Colors.DeepInk, TextAlignmentOptions.Center, true, true);
            title.enableWordWrapping = false;
            float titlePref = title.GetPreferredValues(titleStr, 2000f, 1000f).x;

            float statusW = 0f;
            if (!string.IsNullOrEmpty(statusStr))
            {
                chipRt = R5UiKit.Rect(panel, "Chip");
                chipBg = R5UiKit.AddImage(chipRt, R5Glyphs.SoftRect(1f), chipCol, false);
                chipText = R5UiKit.Text(chipRt, "Text", statusStr, 23f * uu, chipInk, TextAlignmentOptions.Center, false, true);
                chipText.enableWordWrapping = false;
                float pref = chipText.GetPreferredValues(statusStr, 2000f, 1000f).x;
                statusW = Mathf.Clamp(pref + 30f * uu, 64f * uu, maxContent);
            }

            float contentW = Mathf.Max(titlePref + 4f * uu, statusW);
            if (showCrops && cropIdList != null && cropIdList.Count > 0)
                contentW = Mathf.Max(contentW, Mathf.Min(maxContent, 76f * uu * cropIdList.Count + 8f * uu * (cropIdList.Count - 1)));
            float textNeed = 0f;
            if (!string.IsNullOrEmpty(infoStr)) textNeed = Mathf.Max(textNeed, LabelTextWidth(infoStr, 22f * uu));
            if (!string.IsNullOrEmpty(buffStr))
            {
                string[] bl = buffStr.Split('\n');
                for (int i = 0; i < bl.Length; i++) textNeed = Mathf.Max(textNeed, LabelTextWidth(bl[i], 21f * uu));
            }
            if (textNeed > 0f) contentW = Mathf.Max(contentW, Mathf.Min(maxContent, textNeed * 1.08f));
            contentW = Mathf.Clamp(contentW, Mathf.Min(140f * uu, maxContent), maxContent);

            float curY = padY;
            R5UiKit.Place(title.rectTransform, R5UiKit.TopLeft, R5UiKit.TopLeft, padX, -curY, contentW, 42f * uu);
            title.enableAutoSizing = true;
            title.fontSizeMin = 18f * uu;
            title.fontSizeMax = 30f * uu;
            title.overflowMode = TextOverflowModes.Ellipsis;
            curY += 42f * uu;

            if (chipRt != null)
            {
                float chipH = 38f * uu;
                R5UiKit.Place(chipRt, R5UiKit.TopLeft, R5UiKit.TopLeft, padX + (contentW - statusW) * 0.5f, -curY, statusW, chipH);
                chipBg.type = Image.Type.Sliced;
                chipBg.pixelsPerUnitMultiplier = 1f / (0.8f * uu);
                RectTransform trt = chipText.rectTransform;
                trt.anchorMin = Vector2.zero;
                trt.anchorMax = Vector2.one;
                trt.offsetMin = new Vector2(8f * uu, 0f);
                trt.offsetMax = new Vector2(-8f * uu, 0f);
                chipText.enableAutoSizing = true;
                chipText.fontSizeMin = 14f * uu;
                chipText.fontSizeMax = 23f * uu;
                chipText.enableWordWrapping = false;
                chipText.overflowMode = TextOverflowModes.Ellipsis;
                curY += chipH + 6f * uu;
            }

            if (!string.IsNullOrEmpty(infoStr))
            {
                infoText = R5UiKit.Text(panel, "Info", infoStr, 22f * uu, R5Colors.InkSoft, TextAlignmentOptions.Center, false, false);
                R5UiKit.Place(infoText.rectTransform, R5UiKit.TopLeft, R5UiKit.TopLeft, padX, -curY, contentW, 30f * uu);
                infoText.enableAutoSizing = true;
                infoText.fontSizeMin = 15f * uu;
                infoText.fontSizeMax = 22f * uu;
                infoText.enableWordWrapping = false;
                infoText.overflowMode = TextOverflowModes.Ellipsis;
                curY += 30f * uu + 2f * uu;
            }

            if (!string.IsNullOrEmpty(buffStr))
            {
                buffText = R5UiKit.Text(panel, "Buff", buffStr, 21f * uu, R5Colors.InkSoft, TextAlignmentOptions.Top, false, false, true);
                float prefH = buffText.GetPreferredValues(buffStr, contentW, 1000f).y;
                float bh = Mathf.Clamp(prefH + 4f * uu, 28f * uu, 170f * uu);
                R5UiKit.Place(buffText.rectTransform, R5UiKit.TopLeft, R5UiKit.TopLeft, padX, -curY, contentW, bh);
                buffText.lineSpacing = 2f;
                buffText.overflowMode = TextOverflowModes.Ellipsis;
                curY += bh + 4f * uu;
            }

            if (showCrops && cropIdList != null && cropIdList.Count > 0)
            {
                int n = cropIdList.Count;
                float gap = 8f * uu, chipH = 42f * uu;
                float[] ws = new float[n];
                float total = 0f;
                for (int i = 0; i < n; i++)
                {
                    string nm = cropNameList[i] ?? "";
                    ws[i] = Mathf.Max(56f * uu, nm.Length * 21f * uu + 22f * uu);
                    total += ws[i];
                }
                float avail = Mathf.Max(40f, contentW - gap * (n - 1));
                if (total > avail && total > 0f)
                {
                    float sc = avail / total;
                    for (int i = 0; i < n; i++) ws[i] = Mathf.Max(30f * uu, ws[i] * sc);
                }
                cropRow = R5UiKit.Rect(panel, "Crops");
                R5UiKit.Place(cropRow, R5UiKit.TopLeft, R5UiKit.TopLeft, padX, -curY, contentW, chipH);
                float xCursor = 0f;
                for (int i = 0; i < n; i++)
                {
                    string cid = cropIdList[i];
                    RectTransform cr = R5UiKit.Rect(cropRow, "Crop_" + cid);
                    R5UiKit.Place(cr, R5UiKit.TopLeft, R5UiKit.TopLeft, xCursor, 0f, ws[i], chipH);
                    bool sel = cid == selectedCrop;
                    Image bg = R5UiKit.AddImage(cr, R5Glyphs.SoftRect(1f), sel ? R5Colors.Mint : R5Colors.A(R5Colors.PaperShade, 0.75f), false);
                    bg.type = Image.Type.Sliced;
                    bg.pixelsPerUnitMultiplier = 1f / (0.85f * uu);
                    string useCid = cid;
                    Button b = R5UiKit.MakeButton(cr, () => OnCropClick(useCid), "ui_click", 0.6f);
                    TextMeshProUGUI nm = R5UiKit.Text(cr, "Name", cropNameList[i], 21f * uu, R5Colors.DeepInk, TextAlignmentOptions.Center, false, true);
                    RectTransform nrt = nm.rectTransform;
                    nrt.anchorMin = Vector2.zero;
                    nrt.anchorMax = Vector2.one;
                    nrt.offsetMin = new Vector2(4f * uu, 0f);
                    nrt.offsetMax = new Vector2(-4f * uu, 0f);
                    nm.enableWordWrapping = false;
                    nm.enableAutoSizing = true;
                    nm.fontSizeMin = 13f * uu;
                    nm.fontSizeMax = 21f * uu;
                    nm.overflowMode = TextOverflowModes.Ellipsis;
                    if (sel)
                    {
                        RectTransform ring = R5UiKit.Rect(cr, "Ring");
                        ring.anchorMin = Vector2.zero;
                        ring.anchorMax = Vector2.one;
                        ring.offsetMin = Vector2.zero;
                        ring.offsetMax = Vector2.zero;
                        Image ringImg = R5UiKit.AddImage(ring, R5UiKit.OutlineRounded, R5Colors.Teal, false);
                        ringImg.type = Image.Type.Sliced;
                        ringImg.pixelsPerUnitMultiplier = 1f / (0.85f * uu);
                    }
                    cropBtns.Add(b);
                    xCursor += ws[i] + gap;
                }
                curY += chipH + 2f * uu;
            }

            panelW = contentW + padX * 2f;
            panelH = Mathf.Max(60f * uu, curY + padY - 4f * uu);
            panel.sizeDelta = new Vector2(panelW, panelH);
        }

        private static float LabelTextWidth(string s, float fontSize)
        {
            if (string.IsNullOrEmpty(s)) return 0f;
            float w = 0f;
            for (int i = 0; i < s.Length; i++) w += s[i] <= 0x7F ? 0.55f : 1f;
            return w * fontSize;
        }

        private static string CropName(Dictionary<string, object> d, string cropId)
        {
            var crops = d != null ? J.Arr(d, "crops") : null;
            if (crops != null)
            {
                foreach (var co in crops)
                {
                    var cd = co as Dictionary<string, object>;
                    if (cd != null && J.Str(cd, "id") == cropId) return J.Str(cd, "name", cropId);
                }
            }
            return string.IsNullOrEmpty(cropId) ? "—" : cropId;
        }

        public string ActionText { get { return ""; } }
        public string ActionCode { get { return ""; } }
        public bool ActionUsable { get { return false; } }

        public bool TryGetActionCenterSafe(out Vector2 c)
        {
            c = Vector2.zero;
            return false;
        }

        // automation accessor: crop chip center in safe-local coords
        public bool TryGetCropCenterSafe(int index, out Vector2 c, out string cropId)
        {
            c = Vector2.zero;
            cropId = null;
            if (cropRow == null || !cropRow.gameObject.activeInHierarchy) return false;
            int n = 0;
            for (int i = 0; i < cropRow.childCount; i++)
            {
                Transform t = cropRow.GetChild(i);
                if (!t.name.StartsWith("Crop_")) continue;
                if (n == index)
                {
                    cropId = t.name.Substring(5);
                    return ui.RectCenterSafe(t as RectTransform, out c);
                }
                n++;
            }
            return false;
        }

        public void CollectBounds(List<KeyValuePair<string, Rect>> outList, RectTransform space)
        {
            if (root == null || !root.gameObject.activeInHierarchy) return;
            if (detailMode)
            {
                if (panel == null || !panel.gameObject.activeInHierarchy) return;
                R5Catalog.AddBounds(outList, "detail.panel", panel, space);
                if (title != null) R5Catalog.AddBounds(outList, "detail.title", title.rectTransform, space);
                if (chipBg != null) R5Catalog.AddBounds(outList, "detail.chip", chipBg.rectTransform, space);
                return;
            }
            if (labelRoot == null || !labelRoot.gameObject.activeInHierarchy) return;
            R5Catalog.AddBounds(outList, "detail.panel", labelRoot, space);
            if (labelTitle != null) R5Catalog.AddBounds(outList, "detail.title", labelTitle.rectTransform, space);
            if (labelStatus != null) R5Catalog.AddBounds(outList, "detail.status", labelStatus.rectTransform, space);
        }
    }

    internal static class R5Ext
    {
        public static void Let<T>(this T self, Action<T> act) where T : class
        {
            if (self != null && act != null) act(self);
        }
    }
}
