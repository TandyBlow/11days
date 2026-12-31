using System;
using System.Collections.Generic;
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

    // R12.4.1 世界锚定建筑标注：标题 + 状态 + 增益 + 可点作物条
    public class R5Detail
    {
        private R5MobileUI ui;
        private RectTransform root;
        private CanvasGroup group;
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
        public string TitleText { get { return title != null ? title.text : ""; } }
        public float PanelAnim { get { return anim; } }
        public Dictionary<string, object> LastDetail { get { return lastDetail; } }
        public RectTransform Panel { get { return panel; } }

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
            if (panel != null)
            {
                panel.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(panel.gameObject);
            }
            cropBtns.Clear();
            title = chipText = infoText = buffText = null;
            chipBg = null;
            chipRt = null;
            cropRow = null;
            card = R5Card.Build(root, "Label", 22f, u);
            card.fill.raycastTarget = false;
            panel = card.root;
            panel.anchorMin = panel.anchorMax = R5UiKit.BottomLeft;
            panel.pivot = R5UiKit.BottomCenter;
            panel.anchoredPosition = new Vector2(m.W * 0.5f, m.H * 0.5f);
            panelW = Mathf.Min(320f * u, m.W - 24f * u);
            panelH = 80f * u;
            panel.sizeDelta = new Vector2(panelW, panelH);
            signature = null;
            panel.gameObject.SetActive(IsOpen);
            if (IsOpen)
            {
                RefreshData(true, true);
                SnapToTarget();
            }
        }

        public void Show(int targetUid)
        {
            if (targetUid < 0) { Close(); return; }
            EnsureRoot();
            bool changed = uid != targetUid || legacyTarget != null;
            legacyTarget = null;
            uid = targetUid;
            displayUid = targetUid;
            if (changed) signature = null;
            root.gameObject.SetActive(true);
            anim = 1f;
            if (group != null) { group.alpha = 1f; group.blocksRaycasts = true; }
            bool relaid = false;
            if (panel == null || lastU < 0f || Mathf.Abs(lastU - ui.Meta.u) > 0.0001f)
            {
                Layout(ui.Meta);
                relaid = true;
            }
            if (!relaid)
            {
                RefreshData(true, true);
                SnapToTarget();
            }
            dirty = true;
            if (R5Data.R3) EconomyR3Api.RaiseSelection(uid);
            UpdateOverlay();
        }

        // 空闲农田直点：标注内作物条始终可见
        public void ShowCrops(int targetUid)
        {
            if (targetUid < 0) return;
            if (uid != targetUid || legacyTarget != null) Show(targetUid);
            dirty = true;
            RefreshData(true, true);
            SnapToTarget();
        }

        public void ShowLegacy(BuildingInstance inst)
        {
            if (inst == null) { Close(); return; }
            EnsureRoot();
            bool changed = legacyTarget != inst || uid >= 0;
            legacyTarget = inst;
            uid = -1;
            displayUid = -1;
            if (changed) signature = null;
            root.gameObject.SetActive(true);
            anim = 1f;
            if (group != null) { group.alpha = 1f; group.blocksRaycasts = true; }
            bool relaid = false;
            if (panel == null || lastU < 0f || Mathf.Abs(lastU - ui.Meta.u) > 0.0001f)
            {
                Layout(ui.Meta);
                relaid = true;
            }
            if (!relaid)
            {
                RefreshData(true, true);
                SnapToTarget();
            }
            dirty = true;
            UpdateOverlay();
        }

        public void Close()
        {
            bool wasOpen = uid >= 0 || legacyTarget != null;
            bool wasLegacy = legacyTarget != null;
            uid = -1;
            displayUid = -1;
            legacyTarget = null;
            anim = 0f;
            if (group != null) { group.alpha = 1f; group.blocksRaycasts = false; }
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
            anim = 0f;
            if (group != null) { group.alpha = 1f; group.blocksRaycasts = false; }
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
            if (group != null) { group.alpha = 1f; group.blocksRaycasts = true; }
            anim = 1f;
            refreshTimer -= dt;
            if (dirty || refreshTimer <= 0f)
            {
                refreshTimer = 0.25f;
                RefreshData(false, dirty);
                dirty = false;
            }
            SnapToTarget(inst);
        }

        private void SnapToTarget(BuildingInstance inst = null)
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
                                status = pend > 0.001 ? "可收取 ¥" + R5Fmt.Num2(pend) : "可收取";
                            else if (pend > 0.001) info = "待收 ¥" + R5Fmt.Num2(pend);
                        }
                        else if (cat == "commerce")
                        {
                            double pend = J.Num(manualState, "pending_income");
                            double restock = J.Num(manualState, "restock");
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
                RebuildLabel(titleStr, status, chipCol, chipInk, info, buff, cropIdList, cropNameList, selectedCrop, showCrops);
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
                }
                else
                {
                    AudioManager.PlaySfx("error", 0.5f);
                    string rr = res != null ? J.Str(res, "reason", "") : "";
                    ui.Toast(string.IsNullOrEmpty(rr) ? "当前无法播种" : rr, 2.4f);
                }
                dirty = true;
                RefreshData(true, true);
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
                dirty = true;
                RefreshData(true, true);
            }
            else
            {
                AudioManager.PlaySfx("error", 0.5f);
                ui.Toast("当前无法改种");
            }
        }

        private void RebuildLabel(string titleStr, string statusStr, Color chipCol, Color chipInk, string infoStr, string buffStr,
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
            if (panel == null || !panel.gameObject.activeInHierarchy) return;
            R5Catalog.AddBounds(outList, "detail.panel", panel, space);
            if (title != null) R5Catalog.AddBounds(outList, "detail.title", title.rectTransform, space);
            if (chipBg != null) R5Catalog.AddBounds(outList, "detail.chip", chipBg.rectTransform, space);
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
