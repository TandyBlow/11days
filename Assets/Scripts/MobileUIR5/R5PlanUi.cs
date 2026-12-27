using System.Collections.Generic;
using EconomyR3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MobileUIR5
{
    // R12.1.1 town plan mode: swap, multi-select batch drag, undo, cancel, fee/service preview, atomic confirm.
    public class R5PlanUi
    {
        private readonly R5MobileUI ui;
        private RectTransform root;
        private float u;
        private float lastU = -1f;

        private RectTransform entryRt;
        private TextMeshProUGUI entryLabel;
        private RectTransform barRt;
        private Image barBg;
        private TextMeshProUGUI summaryText, detailText, hintText;
        private RectTransform detailPanelRt;
        private TextMeshProUGUI detailPanelText;
        private bool detailOn;
        private bool compareOriginal;
        private readonly Dictionary<string, RectTransform> buttons = new Dictionary<string, RectTransform>();
        private readonly Dictionary<string, Image> buttonBg = new Dictionary<string, Image>();
        private readonly Dictionary<string, TextMeshProUGUI> buttonLabel = new Dictionary<string, TextMeshProUGUI>();

        public bool Active => rt != null && rt.PlanActive;
        public bool MultiOn { get; private set; }
        public bool SwapOn { get; private set; }
        public int SelectedCount => selected.Count;
        public int SwapFirstUid => swapFirstUid;
        public string SummaryText => summaryText != null ? summaryText.text : "";
        public string DetailText => detailText != null ? detailText.text : "";
        public string HintText => hintText != null ? hintText.text : "";
        public bool Dragging { get; private set; }
        public bool Pressing { get; private set; }
        public Dictionary<string, object> LastPreview { get; private set; }
        public bool EntryVisible => entryRt != null && entryRt.gameObject.activeInHierarchy;
        public bool BarVisible => barRt != null && barRt.gameObject.activeInHierarchy;
        public bool IsVisible => root != null && root.gameObject.activeInHierarchy;
        public bool DetailExpanded => detailOn && detailPanelRt != null && detailPanelRt.gameObject.activeSelf;
        public bool CompareOriginal => compareOriginal;
        public string ExpandedDetailText => detailPanelText != null ? detailPanelText.text : "";

        private readonly HashSet<int> selected = new HashSet<int>();
        private int swapFirstUid = -1;
        private bool pressing;
        private bool pressedWasSelected;
        private int pressUid = -1;
        private bool dragging;
        private Vector2 downScreen;
        private Vector2Int downCell;
        private int grabDx, grabDy;
        private readonly List<int> dragUids = new List<int>();
        private readonly Dictionary<int, ER3PlanMove> dragBase = new Dictionary<int, ER3PlanMove>();
        private int dragDdx, dragDdy;
        private Vector2Int dragPrimary;
        private int lastPvFrame = -1;
        private bool previewDirty = true;
        private string summaryCache = "", detailCache = "", hintCache = "";

        // Perf telemetry read by the R12.1.1 player scenario.
        public static readonly List<double> PreviewTimes = new List<double>();
        public static int PreviewVersion;
        public static void ResetTelemetry() { PreviewTimes.Clear(); PreviewVersion = 0; }

        private static EconomyR3Runtime rt => EconomyR3Runtime.Instance;

        public R5PlanUi(R5MobileUI owner)
        {
            ui = owner;
        }

        private void EnsureRoot()
        {
            if (root != null) return;
            root = R5UiKit.Stretch(ui.hudLayer, "R5Plan");
            root.gameObject.SetActive(false);
        }

        public void Layout(R5Metrics m)
        {
            EnsureRoot();
            u = m.u;
            lastU = u;
            for (int i = root.childCount - 1; i >= 0; i--) Object.Destroy(root.GetChild(i).gameObject);
            buttons.Clear(); buttonBg.Clear(); buttonLabel.Clear();

            float topY = Mathf.Max(0.014f * m.H, 12f * u);
            entryRt = R5UiKit.Rect(root, "PlanEntry");
            R5UiKit.Place(entryRt, R5UiKit.TopLeft, R5UiKit.TopLeft, 24f * u, -(topY + 108f * u + 20f * u), 190f * u, 56f * u);
            Image ebg = R5UiKit.AddImage(entryRt, R5Glyphs.SoftRect(1f), R5Colors.Paper, true);
            ebg.type = Image.Type.Sliced;
            ebg.pixelsPerUnitMultiplier = 1f / (0.85f * u);
            R5UiKit.MakeButton(entryRt, OpenPlan, "ui_click", 0.6f).targetGraphic = ebg;
            entryLabel = R5UiKit.Text(entryRt, "Label", "城镇规划", 25f * u, R5Colors.DeepInk, TextAlignmentOptions.Center, false, true);
            entryLabel.rectTransform.anchorMin = Vector2.zero; entryLabel.rectTransform.anchorMax = Vector2.one;
            entryLabel.rectTransform.offsetMin = new Vector2(12f * u, 0f); entryLabel.rectTransform.offsetMax = new Vector2(-12f * u, 0f);
            entryLabel.enableWordWrapping = false;
            entryRt.gameObject.SetActive(false);

            float barW = Mathf.Min(m.W - 40f * u, 1160f * u);
            float barH = 172f * u;
            float bottom = Mathf.Max(0.022f * m.H, 14f * u);
            barRt = R5UiKit.Rect(root, "PlanBar");
            R5UiKit.Place(barRt, R5UiKit.BottomCenter, R5UiKit.BottomCenter, 0f, bottom, barW, barH);
            barBg = R5UiKit.Sliced(barRt, "placement", 0.8f * u, Color.white, true);
            float pad = 22f * u;
            summaryText = R5UiKit.Text(barRt, "Summary", "", 28f * u, R5Colors.DeepInk, TextAlignmentOptions.Left, true, true);
            R5UiKit.Place(summaryText.rectTransform, R5UiKit.TopLeft, R5UiKit.TopLeft, pad, -10f * u, barW - pad * 2f, 40f * u);
            summaryText.enableWordWrapping = false;
            summaryText.enableAutoSizing = true; summaryText.fontSizeMin = 17f * u; summaryText.fontSizeMax = 28f * u;
            detailText = R5UiKit.Text(barRt, "Detail", "", 22f * u, R5Colors.InkSoft, TextAlignmentOptions.Left, false, false);
            R5UiKit.Place(detailText.rectTransform, R5UiKit.TopLeft, R5UiKit.TopLeft, pad, -50f * u, barW - pad * 2f, 34f * u);
            detailText.enableWordWrapping = false;
            detailText.enableAutoSizing = true; detailText.fontSizeMin = 15f * u; detailText.fontSizeMax = 22f * u;
            hintText = R5UiKit.Text(barRt, "Hint", "", 20f * u, R5Colors.InkSoft, TextAlignmentOptions.Left, false, false);
            R5UiKit.Place(hintText.rectTransform, R5UiKit.TopLeft, R5UiKit.TopLeft, pad, -86f * u, barW - pad * 2f, 30f * u);
            hintText.enableWordWrapping = false;
            hintText.enableAutoSizing = true; hintText.fontSizeMin = 14f * u; hintText.fontSizeMax = 20f * u;

            detailPanelRt = R5UiKit.Rect(root, "PlanDetail");
            R5UiKit.Place(detailPanelRt, R5UiKit.BottomCenter, R5UiKit.BottomCenter, 0f, bottom + barH + 8f * u, barW, 260f * u);
            R5UiKit.Sliced(detailPanelRt, "placement", 0.8f * u, Color.white, true);
            detailPanelText = R5UiKit.Text(detailPanelRt, "Text", "", 19f * u, R5Colors.DeepInk, TextAlignmentOptions.TopLeft, false, false);
            detailPanelText.rectTransform.anchorMin = Vector2.zero; detailPanelText.rectTransform.anchorMax = Vector2.one;
            detailPanelText.rectTransform.offsetMin = new Vector2(pad, 10f * u); detailPanelText.rectTransform.offsetMax = new Vector2(-pad, -10f * u);
            detailPanelText.enableWordWrapping = true;
            detailPanelText.overflowMode = TextOverflowModes.Ellipsis;
            detailPanelText.enableAutoSizing = true; detailPanelText.fontSizeMin = 12f * u; detailPanelText.fontSizeMax = 19f * u;
            detailPanelRt.gameObject.SetActive(false);

            string[] keys = { "multi", "swap", "undo", "detail", "compare", "cancel", "confirm" };
            string[] labels = { "多选", "交换", "撤销", "详情", "原布局", "取消", "确认" };
            float gap = 10f * u;
            float bw = (barW - pad * 2f - gap * (keys.Length - 1)) / keys.Length;
            float bh = 56f * u;
            for (int i = 0; i < keys.Length; i++)
            {
                string key = keys[i];
                RectTransform brt = R5UiKit.Rect(barRt, "Btn_" + key);
                R5UiKit.Place(brt, R5UiKit.BottomLeft, R5UiKit.BottomLeft, pad + i * (bw + gap), 12f * u, bw, bh);
                Color col = key == "confirm" ? R5Colors.Teal : (key == "cancel" ? R5Colors.Coral : R5Colors.PaperShade);
                Image bg = R5UiKit.AddImage(brt, R5Glyphs.SoftRect(1f), col, true);
                bg.type = Image.Type.Sliced;
                bg.pixelsPerUnitMultiplier = 1f / (0.85f * u);
                R5UiKit.MakeButton(brt, () => OnButton(key), "ui_click", 0.6f).targetGraphic = bg;
                TextMeshProUGUI lb = R5UiKit.Text(brt, "L", labels[i], 26f * u,
                    (key == "confirm" || key == "cancel") ? Color.white : R5Colors.DeepInk, TextAlignmentOptions.Center, false, true);
                lb.rectTransform.anchorMin = Vector2.zero; lb.rectTransform.anchorMax = Vector2.one;
                lb.rectTransform.offsetMin = new Vector2(8f * u, 0f); lb.rectTransform.offsetMax = new Vector2(-8f * u, 0f);
                lb.enableWordWrapping = false;
                lb.enableAutoSizing = true; lb.fontSizeMin = 16f * u; lb.fontSizeMax = 26f * u;
                buttons[key] = brt; buttonBg[key] = bg; buttonLabel[key] = lb;
            }
            barRt.gameObject.SetActive(false);
            detailOn = false;
            compareOriginal = false;
            summaryCache = detailCache = hintCache = "";
            previewDirty = true;
            lastPvFrame = -1;
        }

        private Button FindButton(string key)
        {
            return buttons.TryGetValue(key, out var b) ? b.GetComponent<Button>() : null;
        }

        public void OpenPlan()
        {
            if (rt == null || Active) return;
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.CurrentState != GameState.Normal) return;
            if (ui.catalog != null && ui.catalog.IsOpen) ui.catalog.Close();
            if (ui.detail != null && ui.detail.IsOpen) ui.detail.Close();
            if (ui.bm != null && (ui.bm.InBuildMode || ui.bm.IsInMoveMode || ui.bm.IsInDemolishMode)) return;
            if (!rt.BeginPlan()) return;
            MultiOn = SwapOn = false;
            detailOn = false;
            compareOriginal = false;
            if (detailPanelRt != null) detailPanelRt.gameObject.SetActive(false);
            selected.Clear();
            swapFirstUid = -1;
            pressing = dragging = false;
            pressUid = -1;
            RefreshDraftVisuals();
            RefreshPreview(true);
            if (ui.overlay != null) ui.overlay.ClearStatic();
            ui.Toast("城镇规划：拖动建筑调整，可多选批量移动或两栋交换");
            ui.NotifyKiraThink("plan");
        }

        public void OnCancel()
        {
            if (!Active)
            {
                ForceClose();
                return;
            }
            if (rt != null) { rt.CancelPlan(); RestoreDraftVisuals(); }
            CleanupUi();
            ui.Toast("已取消整套方案");
        }

        public void ForceClose()
        {
            if (rt != null && rt.PlanActive) rt.CancelPlan();
            if (rt != null) RestoreDraftVisuals();
            CleanupUi();
        }

        private void CleanupUi()
        {
            pressing = dragging = false;
            pressedWasSelected = false;
            pressUid = -1;
            MultiOn = SwapOn = false;
            detailOn = false;
            compareOriginal = false;
            if (detailPanelRt != null) detailPanelRt.gameObject.SetActive(false);
            selected.Clear();
            swapFirstUid = -1;
            dragUids.Clear(); dragBase.Clear(); dragDdx = dragDdy = 0;
            if (ui.overlay != null) ui.overlay.ClearStatic();
            if (root != null) root.gameObject.SetActive(false);
            if (entryRt != null) entryRt.gameObject.SetActive(false);
            if (barRt != null) barRt.gameObject.SetActive(false);
        }

        private void OnButton(string key)
        {
            if (!Active) return;
            if (key == "multi")
            {
                MultiOn = !MultiOn;
                if (MultiOn) { SwapOn = false; swapFirstUid = -1; }
                else selected.Clear();
                RefreshDraftVisuals();
                RefreshPreview(true);
            }
            else if (key == "swap")
            {
                SwapOn = !SwapOn;
                if (SwapOn) { MultiOn = false; selected.Clear(); }
                swapFirstUid = -1;
                RefreshDraftVisuals();
                RefreshPreview(true);
            }
            else if (key == "undo")
            {
                if (rt.PlanUndo())
                {
                    swapFirstUid = -1;
                    RefreshDraftVisuals();
                    RefreshPreview(true);
                    ui.Toast("已撤销上一步");
                    ui.NotifyKiraThink("reconsider");
                }
            }
            else if (key == "detail")
            {
                detailOn = !detailOn;
                if (detailPanelRt != null) detailPanelRt.gameObject.SetActive(detailOn);
                UpdateDetailPanel();
            }
            else if (key == "compare")
            {
                compareOriginal = !compareOriginal;
                if (compareOriginal) RestoreDraftVisuals();
                else RefreshDraftVisuals();
                if (ui.overlay != null) ui.overlay.ClearStatic();
                RefreshPreview(true);
                ui.Toast(compareOriginal ? "正在查看调整前布局（仅预览，未改动存档）" : "已回到调整后布局");
            }
            else if (key == "cancel") OnCancel();
            else if (key == "confirm") OnConfirm();
        }

        private void OnConfirm()
        {
            if (!Active) return;
            var res = rt.CommitPlan();
            if (res != null && J.Bool(res, "committed"))
            {
                int moved = J.Int(res, "moved_count");
                double fee = J.Num(res, "fee_total");
                CleanupUi();
                ui.Toast("已确认方案：调整 " + moved + " 栋 · 花费 " + R5Fmt.Num2(fee) + " 金");
            }
            else
            {
                LastPreview = res;
                AudioManager.PlaySfx("error", 0.5f);
                string why = res != null ? J.Str(res, "deny_reason", "无法确认") : "无法确认";
                ui.Toast("无法确认：" + why + "（方案已保留，可修改）");
                if (compareOriginal) { compareOriginal = false; RefreshDraftVisuals(); }
                RefreshPreview(true);
            }
        }

        private void RefreshDraftVisuals()
        {
            RestoreDraftVisuals();
            if (compareOriginal) return;
            var d = rt != null ? rt.planDraft : null;
            if (d == null || ui.Grid == null || ui.bm == null) return;
            foreach (var b in rt.engine.buildings)
            {
                ER3PlanMove p;
                if (!d.TryPosOf(b.uid, out p)) continue;
                if (p.x == b.x && p.y == b.y) continue;
                var inst = rt.InstanceForUid(b.uid);
                if (inst == null) continue;
                inst.transform.position = ui.Grid.GetWorldPosition(p.x, p.y);
            }
        }

        private void RestoreDraftVisuals()
        {
            if (rt == null || rt.engine == null || ui.Grid == null) return;
            foreach (var b in rt.engine.buildings)
            {
                var inst = rt.InstanceForUid(b.uid);
                if (inst == null) continue;
                inst.transform.position = ui.Grid.GetWorldPosition(b.x, b.y);
            }
        }

        // ============ input

        public bool AcceptsMapPointer() => Active;

        private bool GroundCell(Vector2 screenPos, out Vector2Int cell)
        {
            cell = Vector2Int.zero;
            GridSystem grid = ui.Grid;
            Camera cam = Camera.main;
            if (grid == null || cam == null) return false;
            if (!GroundPicker.TryScreenToGround(cam, screenPos, out Vector3 ground)) return false;
            grid.GetXY(ground, out int x, out int y);
            cell = new Vector2Int(x, y);
            return true;
        }

        private int PickUid(Vector2 screenPos)
        {
            if (ui.bm == null || rt == null || rt.engine == null) return -1;
            BuildingInstance hit = ui.bm.PickBuildingAtScreen(screenPos);
            if (hit == null) return -1;
            int uid = rt.UidFor(hit);
            if (uid < 0 || !rt.engine.by_uid.TryGetValue(uid, out var b) || b.is_gift || b.bid == "fountain") return -1;
            return uid;
        }

        public bool OnMapDown(Vector2 pos)
        {
            if (!Active) return false;
            if (compareOriginal)
            {
                compareOriginal = false;
                RefreshDraftVisuals();
                RefreshPreview(true);
            }
            pressing = false; dragging = false; pressUid = -1;
            Vector2Int cell;
            bool hasCell = GroundCell(pos, out cell);
            int uid = PickUid(pos);
            if (uid < 0 || SwapOn || !hasCell) return true;
            ER3PlanMove p0;
            if (rt.planDraft == null || !rt.planDraft.TryPosOf(uid, out p0)) return true;
            pressedWasSelected = false;
            if (MultiOn)
            {
                pressedWasSelected = selected.Contains(uid);
                if (!pressedWasSelected) selected.Add(uid);
            }
            dragUids.Clear(); dragBase.Clear();
            if (MultiOn)
            {
                var list = new List<int>(selected);
                list.Sort();
                foreach (int su in list)
                {
                    ER3PlanMove sp;
                    if (!rt.planDraft.TryPosOf(su, out sp)) continue;
                    dragUids.Add(su);
                    dragBase[su] = sp;
                }
            }
            else
            {
                dragUids.Add(uid);
                dragBase[uid] = p0;
            }
            pressing = true; Pressing = true;
            pressUid = uid;
            downScreen = pos; downCell = cell;
            dragDdx = dragDdy = 0;
            dragPrimary = new Vector2Int(p0.x, p0.y);
            grabDx = cell.x - p0.x; grabDy = cell.y - p0.y;
            return true;
        }

        public bool OnMapDrag(Vector2 pos, Vector2 delta)
        {
            if (!Active || !pressing || pressUid < 0) return false;
            if (!dragging)
            {
                float slop = Mathf.Max(8f, Screen.height * 0.008f);
                if ((pos - downScreen).sqrMagnitude < slop * slop) return true;
                dragging = true; Dragging = true;
            }
            Vector2Int cell;
            if (!GroundCell(pos, out cell)) return true;
            Vector2Int p0 = new Vector2Int(dragBase[pressUid].x, dragBase[pressUid].y);
            int tx, ty;
            if (MultiOn)
            {
                dragDdx = cell.x - downCell.x;
                dragDdy = cell.y - downCell.y;
                tx = p0.x + dragDdx; ty = p0.y + dragDdy;
            }
            else
            {
                tx = cell.x - grabDx; ty = cell.y - grabDy;
                dragDdx = tx - p0.x; dragDdy = ty - p0.y;
            }
            dragPrimary = new Vector2Int(tx, ty);
            ApplyDragVisuals();
            ShowDragOverlay();
            previewDirty = true;
            RefreshPreview(false);
            return true;
        }

        private void ApplyDragVisuals()
        {
            if (ui.Grid == null) return;
            foreach (int du in dragUids)
            {
                ER3PlanMove basePos;
                if (!dragBase.TryGetValue(du, out basePos)) continue;
                var inst = rt.InstanceForUid(du);
                if (inst == null) continue;
                inst.transform.position = ui.Grid.GetWorldPosition(basePos.x + dragDdx, basePos.y + dragDdy);
            }
        }

        private void ShowDragOverlay()
        {
            if (ui.overlay == null || ui.Grid == null) return;
            ER3PlanMove bp;
            if (!dragBase.TryGetValue(pressUid, out bp)) return;
            rt.engine.by_uid.TryGetValue(pressUid, out var b);
            int w = b != null ? b.w : 2, h = b != null ? b.h : 2;
            bool ok = LastPreview == null || J.Bool(LastPreview, "ok");
            Color accent = ok ? R5Colors.Teal : R5Colors.Coral;
            ui.overlay.ShowMoveTarget(ui.Grid, dragPrimary.x, dragPrimary.y, w, h, ok, accent, null);
        }

        public void OnMapUp(Vector2 pos)
        {
            if (!Active) { pressing = false; Pressing = false; dragging = false; Dragging = false; return; }
            if (!pressing || pressUid < 0) return;
            bool wasDragging = dragging;
            if (wasDragging)
            {
                Vector2Int cell;
                if (GroundCell(pos, out cell))
                {
                    ER3PlanMove p0 = dragBase[pressUid];
                    int ddx, ddy;
                    if (MultiOn) { ddx = cell.x - downCell.x; ddy = cell.y - downCell.y; }
                    else { ddx = (cell.x - grabDx) - p0.x; ddy = (cell.y - grabDy) - p0.y; }
                    if (ddx != 0 || ddy != 0)
                    {
                        if (MultiOn)
                        {
                            var list = new List<int>(selected);
                            list.Sort();
                            rt.planDraft.AddBatch(list, ddx, ddy);
                        }
                        else
                        {
                            rt.planDraft.AddMove(pressUid, p0.x + ddx, p0.y + ddy, p0.rot);
                        }
                        AudioManager.PlaySfx("ui_click", 0.5f);
                    }
                }
            }
            pressing = false; Pressing = false;
            dragging = false; Dragging = false;
            pressedWasSelected = false;
            pressUid = -1;
            dragUids.Clear(); dragBase.Clear(); dragDdx = dragDdy = 0;
            if (ui.overlay != null) ui.overlay.ClearStatic();
            RefreshDraftVisuals();
            RefreshPreview(true);
        }

        public void OnMapTap(Vector2 pos)
        {
            if (!Active) return;
            int uid = PickUid(pos);
            if (uid < 0) return;
            if (SwapOn)
            {
                if (swapFirstUid < 0)
                {
                    swapFirstUid = uid;
                    rt.engine.by_uid.TryGetValue(uid, out var b);
                    if (b != null && ui.overlay != null && ui.Grid != null)
                        ui.overlay.ShowMoveTarget(ui.Grid, b.x, b.y, b.w, b.h, true, R5Colors.Amber, null);
                    AudioManager.PlaySfx("ui_click", 0.5f);
                    RefreshPreview(true);
                }
                else if (uid == swapFirstUid)
                {
                    swapFirstUid = -1;
                    if (ui.overlay != null) ui.overlay.ClearStatic();
                    RefreshPreview(true);
                }
                else
                {
                    if (rt.planDraft != null && rt.planDraft.AddSwap(swapFirstUid, uid))
                    {
                        AudioManager.PlaySfx("ui_click", 0.5f);
                    }
                    swapFirstUid = -1;
                    if (ui.overlay != null) ui.overlay.ClearStatic();
                    RefreshDraftVisuals();
                    RefreshPreview(true);
                }
            }
            else if (MultiOn)
            {
                if (pressedWasSelected) selected.Remove(uid);
                pressedWasSelected = false;
                AudioManager.PlaySfx("ui_click", 0.4f);
                RefreshPreview(true);
            }
        }

        // ============ frame update

        public void Tick(float dt)
        {
            if (root == null) return;
            if (Mathf.Abs(lastU - ui.Meta.u) > 0.0001f) Layout(ui.Meta);
            bool rtActive = rt != null && rt.PlanActive;
            bool hud = ui.Active && ui.HudVisible && !ui.dayIntro.Visible;
            bool canEnter = hud && !rtActive && ui.placement.CurrentMode == R5PlacementUi.Mode.None
                && ui.catalog != null && !ui.catalog.IsOpen && ui.detail != null && !ui.detail.IsOpen
                && !ui.placement.ModalOpen;
            bool show = hud && (rtActive || canEnter);
            if (root.gameObject.activeSelf != show) root.gameObject.SetActive(show);
            if (!show) return;
            if (entryRt.gameObject.activeSelf != canEnter) entryRt.gameObject.SetActive(canEnter);
            if (barRt.gameObject.activeSelf != rtActive) barRt.gameObject.SetActive(rtActive);
            if (!rtActive) return;

            RefreshPreview(false);
            string hint = BuildHint();
            if (hint != hintCache && hintText != null) { hintText.text = hint; hintCache = hint; }
            if (buttonBg.TryGetValue("multi", out var mbg))
            {
                bool on = MultiOn;
                mbg.color = on ? R5Colors.Teal : R5Colors.PaperShade;
                if (buttonLabel.TryGetValue("multi", out var mlb)) mlb.color = on ? Color.white : R5Colors.DeepInk;
            }
            if (buttonBg.TryGetValue("swap", out var sbg))
            {
                bool on = SwapOn;
                sbg.color = on ? R5Colors.Teal : R5Colors.PaperShade;
                if (buttonLabel.TryGetValue("swap", out var slb)) slb.color = on ? Color.white : R5Colors.DeepInk;
            }
            if (buttonBg.TryGetValue("undo", out var ubg))
            {
                bool canUndo = rt.planDraft != null && rt.planDraft.HasActions;
                ubg.color = canUndo ? R5Colors.PaperShade : new Color(0.86f, 0.83f, 0.76f, 1f);
            }
            if (buttonBg.TryGetValue("detail", out var dbg))
            {
                dbg.color = detailOn ? R5Colors.Teal : R5Colors.PaperShade;
                if (buttonLabel.TryGetValue("detail", out var dlb)) dlb.color = detailOn ? Color.white : R5Colors.DeepInk;
            }
            if (buttonBg.TryGetValue("compare", out var cbg))
            {
                cbg.color = compareOriginal ? R5Colors.Amber : R5Colors.PaperShade;
                if (buttonLabel.TryGetValue("compare", out var clb)) clb.color = compareOriginal ? R5Colors.DeepInk : R5Colors.DeepInk;
            }
            if (detailOn) UpdateDetailPanel();
        }

        private string BuildHint()
        {
            if (dragging)
                return MultiOn ? "松开确认批量移动（" + selected.Count + " 栋）" : "松开确认落点，可拖到临时冲突位置后再调整";
            if (SwapOn)
                return swapFirstUid < 0 ? "交换：点选第一栋建筑" : "交换：点选第二栋建筑（两栋互换位置，各自保留朝向）";
            if (MultiOn)
                return "多选：点建筑选中/取消（已选 " + selected.Count + " 栋），拖动任一所选建筑一起移动";
            return "拖动建筑到新位置；点“多选”批量移动，点“交换”两栋互换";
        }

        private ER3PlanDraft TransientDraft()
        {
            var baseDraft = rt != null ? rt.planDraft : null;
            if (baseDraft == null) return null;
            if (!dragging || pressUid < 0) return baseDraft;
            var tmp = baseDraft.Fork();
            if (MultiOn)
            {
                if (dragDdx != 0 || dragDdy != 0)
                {
                    var list = new List<int>(selected);
                    list.Sort();
                    tmp.AddBatch(list, dragDdx, dragDdy);
                }
            }
            else if (dragBase.TryGetValue(pressUid, out var bp) && (dragDdx != 0 || dragDdy != 0))
            {
                tmp.AddMove(pressUid, bp.x + dragDdx, bp.y + dragDdy, bp.rot);
            }
            return tmp;
        }

        private void RefreshPreview(bool force)
        {
            if (rt == null || rt.planDraft == null) return;
            if (!force && (!previewDirty || Time.frameCount == lastPvFrame)) return;
            lastPvFrame = Time.frameCount;
            previewDirty = false;
            var d = TransientDraft();
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var pv = d != null ? d.Preview() : null;
            sw.Stop();
            if (dragging || (rt.planDraft != null && rt.planDraft.HasActions))
                PreviewTimes.Add(sw.Elapsed.TotalMilliseconds);
            PreviewVersion++;
            LastPreview = pv;
            string s, det;
            BuildSummary(pv, out s, out det);
            if (s != summaryCache && summaryText != null) { summaryText.text = s; summaryCache = s; }
            if (det != detailCache && detailText != null) { detailText.text = det; detailCache = det; }
            if (detailText != null)
                detailText.color = pv != null && !J.Bool(pv, "ok") ? R5Colors.Coral : R5Colors.InkSoft;
            if (detailOn) UpdateDetailPanel();
        }

        private void UpdateDetailPanel()
        {
            if (detailPanelText == null) return;
            string txt = BuildExpandedDetail(LastPreview);
            if (detailPanelText.text != txt) detailPanelText.text = txt;
        }

        private string BuildExpandedDetail(Dictionary<string, object> pv)
        {
            if (pv == null) return "尚无调整。拖动建筑后，这里会显示服务、组合、路网和每栋建筑的变化。";
            var sb = new System.Text.StringBuilder();
            int moved = J.Int(pv, "moved_count");
            int actions = J.Int(pv, "action_count");
            double fee = J.Num(pv, "fee_total");
            int freeUsed = J.Int(pv, "free_moves_used");
            if (moved == 0 && actions == 0)
            {
                sb.Append("尚无调整。今日免费搬迁剩 ").Append(rt != null && rt.engine != null ? rt.engine.FreeMovesLeft : 0).Append(" 次。");
                return sb.ToString();
            }
            if (!J.Bool(pv, "ok"))
                sb.Append("当前方案无法确认：").Append(J.Str(pv, "deny_reason", "未知原因")).Append('\n');
            var sb0 = J.Obj(pv, "summary_before");
            var sa = J.Obj(pv, "summary_after");
            var d = J.Obj(pv, "summary_delta");
            if (sb0 != null && sa != null)
            {
                sb.Append("收入 ").Append(R5Fmt.Num2(J.Num(sb0, "income_per_min"))).Append("→").Append(R5Fmt.Num2(J.Num(sa, "income_per_min"))).Append("/分");
                sb.Append(" · 产出 ").Append(R5Fmt.Num2(J.Num(sb0, "output_per_min"))).Append("→").Append(R5Fmt.Num2(J.Num(sa, "output_per_min"))).Append("/分");
                sb.Append(" · 人口 ").Append(J.Int(sb0, "pop")).Append("→").Append(J.Int(sa, "pop"));
                sb.Append(" · 连通 ").Append(J.Int(sb0, "connected")).Append("→").Append(J.Int(sa, "connected")).Append('\n');
            }
            else if (d != null)
            {
                sb.Append("收入 ").Append(Signed(J.Num(d, "income_per_min"))).Append("/分 · 产出 ").Append(Signed(J.Num(d, "output_per_min")))
                    .Append("/分 · 人口 ").Append(Signed(J.Num(d, "pop"))).Append(" · 连通 ").Append(Signed(J.Num(d, "connected"))).Append('\n');
            }
            AppendNameList(sb, "新组合", J.Arr(pv, "combos_new"), true);
            AppendNameList(sb, "失去组合", J.Arr(pv, "combos_lost"), true);
            AppendNameList(sb, "接通路网", J.Arr(pv, "road_newly_connected"), false);
            AppendNameList(sb, "断开道路", J.Arr(pv, "road_disconnected"), false);
            var aff = J.Arr(pv, "affected");
            if (aff != null && aff.Count > 0)
            {
                sb.Append("受影响建筑 ").Append(aff.Count).Append(" 栋：");
                for (int i = 0; i < aff.Count && i < 8; i++)
                {
                    var a = J.Obj(aff[i]);
                    if (i > 0) sb.Append("；");
                    string kind = J.Str(a, "kind", "income_per_min");
                    sb.Append(J.Str(a, "name", "")).Append(' ').Append(R5Fmt.Num2(J.Num(a, "before"))).Append("→").Append(R5Fmt.Num2(J.Num(a, "after")))
                        .Append(kind == "output_per_min" ? " 产/分" : " 金/分");
                }
                if (aff.Count > 8) sb.Append(" 等");
                sb.Append('\n');
            }
            var sc = J.Arr(pv, "status_changes");
            if (sc != null && sc.Count > 0)
            {
                sb.Append("状态变化 ").Append(sc.Count).Append(" 处：");
                for (int i = 0; i < sc.Count && i < 6; i++)
                {
                    var s = J.Obj(sc[i]);
                    if (i > 0) sb.Append("；");
                    sb.Append(J.Str(s, "name", "")).Append(' ').Append(J.Str(s, "before_text", "")).Append("→").Append(J.Str(s, "after_text", ""));
                }
                if (sc.Count > 6) sb.Append(" 等");
                sb.Append('\n');
            }
            var moves = J.Arr(pv, "moves");
            if (moves != null && moves.Count > 0)
            {
                sb.Append("搬迁 ").Append(moves.Count).Append(" 栋（免费 ").Append(freeUsed).Append(" 次 / 收费 ").Append(Mathf.Max(0, moves.Count - freeUsed)).Append(" 栋，共 ").Append(R5Fmt.Num2(fee)).Append(" 金）：");
                for (int i = 0; i < moves.Count && i < 8; i++)
                {
                    var m = J.Obj(moves[i]);
                    if (i > 0) sb.Append("；");
                    sb.Append(J.Str(m, "name", "")).Append(" (").Append(J.Int(m, "from_x")).Append(',').Append(J.Int(m, "from_y")).Append(")→(")
                        .Append(J.Int(m, "to_x")).Append(',').Append(J.Int(m, "to_y")).Append(')');
                    double mf = J.Num(m, "fee");
                    sb.Append(mf > 1e-9 ? " 费" + R5Fmt.Num2(mf) : " 免费");
                    string err = J.Str(m, "error", "");
                    if (!string.IsNullOrEmpty(err)) sb.Append(" [").Append(err).Append(']');
                }
                if (moves.Count > 8) sb.Append(" 等");
                sb.Append('\n');
            }
            var conf = J.Arr(pv, "conflicts");
            if (conf != null && conf.Count > 0)
            {
                sb.Append("冲突 ").Append(conf.Count).Append(" 处：");
                for (int i = 0; i < conf.Count && i < 4; i++)
                {
                    var c = J.Obj(conf[i]);
                    if (i > 0) sb.Append("；");
                    sb.Append(J.Str(c, "name_a", "")).Append(" × ").Append(J.Str(c, "name_b", ""));
                }
                sb.Append('\n');
            }
            sb.Append("确认后资金 ").Append(R5Fmt.Num2(J.Num(pv, "funds_after"))).Append(" 金 · 今日免费搬迁剩 ").Append(J.Int(pv, "free_moves_left_after")).Append(" 次");
            return sb.ToString();
        }

        private static void AppendNameList(System.Text.StringBuilder sb, string label, List<object> list, bool withEffect)
        {
            if (list == null || list.Count == 0) return;
            sb.Append(label).Append(" ").Append(list.Count).Append(" 个：");
            for (int i = 0; i < list.Count && i < 6; i++)
            {
                var o = J.Obj(list[i]);
                if (i > 0) sb.Append("；");
                sb.Append(J.Str(o, "name", ""));
                if (withEffect)
                {
                    string eff = J.Str(o, "effect", "");
                    if (!string.IsNullOrEmpty(eff)) sb.Append("（").Append(eff).Append("）");
                }
            }
            if (list.Count > 6) sb.Append(" 等");
            sb.Append('\n');
        }

        private void BuildSummary(Dictionary<string, object> pv, out string summary, out string detail)
        {
            var e = rt.engine;
            int freeNow = e != null ? e.FreeMovesLeft : 0;
            if (pv == null)
            {
                summary = "方案：尚无调整 · 今日免费搬迁剩 " + freeNow + " 次";
                detail = "";
                return;
            }
            int moved = J.Int(pv, "moved_count");
            int actions = J.Int(pv, "action_count");
            double fee = J.Num(pv, "fee_total");
            double fundsAfter = J.Num(pv, "funds_after");
            int freeAfter = J.Int(pv, "free_moves_left_after");
            if (moved == 0 && actions == 0)
            {
                summary = "方案：尚无调整 · 今日免费搬迁剩 " + freeNow + " 次";
                detail = "每日首次搬迁免费，之后每栋按基础造价 5% 计费";
                return;
            }
            int freeUsed = J.Int(pv, "free_moves_used");
            summary = "方案：调整 " + moved + " 栋（" + actions + " 步）· 费用 " + R5Fmt.Num2(fee) + " 金（免费 " + freeUsed
                + " 次 / 收费 " + Mathf.Max(0, moved - freeUsed) + " 栋）· 确认后资金 "
                + R5Fmt.Num2(fundsAfter) + " · 今日免费剩 " + freeAfter + " 次";
            if (!J.Bool(pv, "ok"))
            {
                detail = "无法确认：" + J.Str(pv, "deny_reason", "未知原因") + " · 不扣款不改地图，草稿保留";
                return;
            }
            var sb = new System.Text.StringBuilder();
            sb.Append("服务预览：");
            var d = pv.ContainsKey("summary_delta") ? pv["summary_delta"] as Dictionary<string, object> : null;
            if (d != null)
            {
                sb.Append("收入 ").Append(Signed(J.Num(d, "income_per_min"))).Append("/分");
                sb.Append(" · 产出 ").Append(Signed(J.Num(d, "output_per_min"))).Append("/分");
                sb.Append(" · 人口 ").Append(Signed(J.Num(d, "pop")));
                sb.Append(" · 连通 ").Append(Signed(J.Num(d, "connected")));
            }
            var cn = J.Arr(pv, "combos_new");
            var cl = J.Arr(pv, "combos_lost");
            if ((cn != null && cn.Count > 0) || (cl != null && cl.Count > 0))
                sb.Append(" · 组合 新").Append(cn != null ? cn.Count : 0).Append("/失").Append(cl != null ? cl.Count : 0);
            var aff = J.Arr(pv, "affected");
            var sc = J.Arr(pv, "status_changes");
            if (aff != null && aff.Count > 0) sb.Append(" · 受影响建筑 ").Append(aff.Count).Append(" 栋");
            if (sc != null && sc.Count > 0) sb.Append(" · 状态变化 ").Append(sc.Count).Append(" 处");
            double rebate = J.Num(pv, "combo_rebate_after");
            if (rebate > 0.0001) sb.Append(" · 组合返利 +").Append(R5Fmt.Num2(rebate));
            detail = sb.ToString();
        }

        private static string Signed(double v)
        {
            if (System.Math.Abs(v) < 0.005) return "0";
            return (v > 0 ? "+" : "") + v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        }

        // ============ automation accessors

        public bool TryGetButtonCenterSafe(string key, out Vector2 c)
        {
            c = Vector2.zero;
            if (key == "entry") return entryRt != null && entryRt.gameObject.activeSelf && ui.RectCenterSafe(entryRt, out c);
            return buttons.TryGetValue(key, out var b) && b != null && b.gameObject.activeSelf && ui.RectCenterSafe(b, out c);
        }

        public bool TryPressButton(string key)
        {
            var btn = key == "entry" ? (entryRt != null ? entryRt.GetComponent<Button>() : null) : FindButton(key);
            if (btn == null || !btn.interactable) return false;
            btn.onClick.Invoke();
            return true;
        }

        public void CollectBounds(List<KeyValuePair<string, Rect>> outList, RectTransform space)
        {
            if (root == null || !root.gameObject.activeInHierarchy) return;
            if (entryRt != null && entryRt.gameObject.activeSelf) R5Catalog.AddBounds(outList, "plan.entry", entryRt, space);
            if (barRt != null && barRt.gameObject.activeSelf) R5Catalog.AddBounds(outList, "plan.bar", barRt, space);
            if (detailPanelRt != null && detailPanelRt.gameObject.activeSelf) R5Catalog.AddBounds(outList, "plan.detail", detailPanelRt, space);
            foreach (var kv in buttons)
                if (kv.Value != null && kv.Value.gameObject.activeSelf)
                    R5Catalog.AddBounds(outList, "plan." + kv.Key, kv.Value, space);
        }
    }
}
