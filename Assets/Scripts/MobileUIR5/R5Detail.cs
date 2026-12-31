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

    public class R5Detail
    {
        private R5MobileUI ui;
        private RectTransform root;
        private CanvasGroup group;
        private RectTransform panel;
        private float panelW, panelH, u;
        private float anim;
        private int uid = -1;
        private int displayUid = -1;
        private BuildingInstance legacyTarget;

        private TextMeshProUGUI title;
        private Image chipBg;
        private TextMeshProUGUI chipText;
        private Image trueBadge;
        private TextMeshProUGUI trueBadgeText;
        private Image thumb;
        private RectTransform viewport;
        private RectTransform content;
        private R5DragScroll scroll;
        private Button moveBtn, demolishBtn;
        private Button actionBtn;
        private Image actionBg;
        private TextMeshProUGUI actionText;
        private RectTransform actionRt;
        private string actionCode = "";
        private bool actionUsable;
        private int lastActionUid = -1;
        private float lastActionAt = -99f;
        private readonly HashSet<string> expanded = new HashSet<string>();
        private readonly List<R5RowSpec> specs = new List<R5RowSpec>();
        private readonly List<R5RowRef> rowRefs = new List<R5RowRef>();
        private string signature = "";
        private string noteText = "";
        private float refreshTimer;
        private bool dirty;
        private float contentH;
        private Dictionary<string, object> lastDetail;
        private float lastU = -1f;
        private int cropBlockCount;
        private int hintNotifiedUid = -1;
        private readonly List<int> related = new List<int>();
        private readonly Dictionary<string, string> comboRowActions = new Dictionary<string, string>();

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
            group.blocksRaycasts = false;
            root.gameObject.SetActive(false);
        }

        public void Layout(R5Metrics m)
        {
            EnsureRoot();
            u = m.u;
            lastU = u;
            for (int i = root.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(root.GetChild(i).gameObject);
            rowRefs.Clear();
            signature = "";
            panelW = 0.29f * m.W;
            panelH = 0.785f * m.H;
            float rightGap = Mathf.Max(0.045f * m.W, 48f * u);
            float topGap = Mathf.Max(0.115f * m.H, 70f * u);
            panel = R5UiKit.Rect(root, "Panel");
            R5UiKit.Place(panel, R5UiKit.TopRight, R5UiKit.TopRight, -rightGap, -topGap, panelW, panelH);
            RectTransform bg = R5UiKit.Rect(panel, "Bg");
            R5UiKit.Place(bg, R5UiKit.BottomLeft, R5UiKit.BottomLeft, 0f, 0f, panelW, panelH);
            R5UiKit.Sliced(bg, "detail", 1.42f * u, Color.white, true);
            Sprite pearl = R5Sprites.Get("pearl_detail");
            if (pearl != null)
            {
                RectTransform prt = R5UiKit.Rect(panel, "Pearl");
                R5UiKit.Place(prt, R5UiKit.BottomCenter, R5UiKit.BottomCenter, 0f, 6f * u, 52f * 1.42f * u, 49f * 1.42f * u);
                R5UiKit.AddImage(prt, pearl, Color.white, false);
            }

            float padX = 42f * u;
            title = R5UiKit.Text(panel, "Title", "", 48f * u, R5Colors.DeepInk, TextAlignmentOptions.Left, true, true);
            R5UiKit.Place(title.rectTransform, R5UiKit.TopLeft, R5UiKit.TopLeft, padX, -44f * u, panelW - padX * 2f - 120f * u, 64f * u);
            title.enableAutoSizing = true;
            title.fontSizeMin = 26f * u;
            title.fontSizeMax = 48f * u;
            title.enableWordWrapping = false;
            title.overflowMode = TextOverflowModes.Ellipsis;

            RectTransform chipRt = R5UiKit.Rect(panel, "Chip");
            chipRt.anchorMin = chipRt.anchorMax = R5UiKit.TopRight;
            chipRt.pivot = R5UiKit.TopRight;
            chipRt.sizeDelta = new Vector2(132f * u, 44f * u);
            chipRt.anchoredPosition = new Vector2(-padX + 8f * u, -52f * u);
            Image chipImg = R5UiKit.AddImage(chipRt, R5Glyphs.SoftRect(1f), R5Colors.Mint, false);
            chipImg.type = Image.Type.Sliced;
            chipImg.pixelsPerUnitMultiplier = 1f / (0.8f * u);
            chipBg = chipImg;
            chipText = R5UiKit.Text(chipRt, "Text", "", 24f * u, R5Colors.Hex("1E6B3A"), TextAlignmentOptions.Center, false, true);
            chipText.rectTransform.anchorMin = Vector2.zero; chipText.rectTransform.anchorMax = Vector2.one;
            chipText.rectTransform.offsetMin = new Vector2(8f * u, 0f); chipText.rectTransform.offsetMax = new Vector2(-8f * u, 0f);
            chipText.enableWordWrapping = false;

            RectTransform tb = R5UiKit.Rect(panel, "TrueBadge");
            tb.anchorMin = tb.anchorMax = R5UiKit.TopRight;
            tb.pivot = R5UiKit.TopRight;
            tb.sizeDelta = new Vector2(40f * u, 36f * u);
            tb.anchoredPosition = new Vector2(-padX + 8f * u - 136f * u, -56f * u);
            trueBadge = R5UiKit.AddImage(tb, R5Glyphs.SoftRect(1f), R5Colors.Teal, false);
            trueBadge.type = Image.Type.Sliced;
            trueBadge.pixelsPerUnitMultiplier = 1f / (0.7f * u);
            trueBadgeText = R5UiKit.Text(tb, "T", "真", 22f * u, Color.white, TextAlignmentOptions.Center, false, true);
            trueBadgeText.rectTransform.anchorMin = Vector2.zero; trueBadgeText.rectTransform.anchorMax = Vector2.one;
            trueBadgeText.rectTransform.offsetMin = Vector2.zero; trueBadgeText.rectTransform.offsetMax = Vector2.zero;
            tb.gameObject.SetActive(false);

            RectTransform thumbRt = R5UiKit.Rect(panel, "Thumb");
            R5UiKit.Place(thumbRt, R5UiKit.TopCenter, R5UiKit.TopCenter, 0f, -112f * u, panelW - padX * 2f, 150f * u);
            thumb = R5UiKit.AddImage(thumbRt, null, Color.white, false);
            thumb.preserveAspect = true;
            thumb.type = Image.Type.Simple;

            // rows viewport
            bool manualNow = R5Data.Engine != null && R5Data.Engine.manual;
            float buttonsTopFromBottom = 34f * u + 88f * u + 18f * u + (manualNow ? 98f * u : 0f);
            float viewTop = 276f * u;
            float viewH = panelH - viewTop - buttonsTopFromBottom;
            viewport = R5UiKit.Rect(panel, "Viewport");
            R5UiKit.Place(viewport, R5UiKit.TopLeft, R5UiKit.TopLeft, padX - 8f * u, -viewTop, panelW - padX * 2f + 16f * u, viewH);
            Image vpImg = viewport.gameObject.AddComponent<Image>();
            vpImg.color = new Color(0f, 0f, 0f, 0f);
            vpImg.raycastTarget = true;
            viewport.gameObject.AddComponent<RectMask2D>();
            scroll = viewport.gameObject.AddComponent<R5DragScroll>();
            scroll.viewH = viewH;
            scroll.canvasScale = ui.CanvasScale;
            content = R5UiKit.Rect(viewport, "Content");
            R5UiKit.Place(content, R5UiKit.TopLeft, R5UiKit.TopLeft, 0f, 0f, panelW - padX * 2f + 16f * u, 10f);
            scroll.content = content;

            // bottom buttons
            float btnW = Mathf.Min(236f * u, (panelW - 56f * u - 22f * u) * 0.5f);
            float btnH = 88f * u;
            float gap = 22f * u;
            float startX = (panelW - (btnW * 2f + gap)) * 0.5f;
            RectTransform moveRt = R5UiKit.Rect(panel, "MoveButton");
            R5UiKit.Place(moveRt, R5UiKit.BottomLeft, R5UiKit.BottomLeft, startX, 34f * u, btnW, btnH);
            moveBtn = R5UiKit.MakeButton(moveRt, OnMoveClick, "ui_click", 0.7f);
            RectTransform mv = R5UiKit.Stretch(moveRt, "Visual");
            Image mBg = R5UiKit.Sliced(mv, "primary", 0.62f * u, Color.white, false);
            RectTransform mIconRt = R5UiKit.Rect(mv, "Icon");
            R5UiKit.IconNamed(mIconRt, "move", 38f * u, Color.white);
            R5UiKit.Place(mIconRt, R5UiKit.Center, R5UiKit.Center, -btnW * 0.18f, 0f, 38f * u, 38f * u);
            TextMeshProUGUI mText = R5UiKit.Text(mv, "Text", "移动", 32f * u, Color.white, TextAlignmentOptions.Left, false, true);
            R5UiKit.Place(mText.rectTransform, R5UiKit.Center, R5UiKit.CenterLeft, -btnW * 0.06f, 0f, btnW * 0.4f, 44f * u);
            R5PressFx mFx = moveRt.gameObject.AddComponent<R5PressFx>();
            mFx.visual = mv;
            mFx.button = moveBtn;

            RectTransform demRt = R5UiKit.Rect(panel, "DemolishButton");
            R5UiKit.Place(demRt, R5UiKit.BottomLeft, R5UiKit.BottomLeft, startX + btnW + gap, 34f * u, btnW, btnH);
            demolishBtn = R5UiKit.MakeButton(demRt, OnDemolishClick, "ui_click", 0.7f);
            RectTransform dv = R5UiKit.Stretch(demRt, "Visual");
            Image dBg = R5UiKit.SlicedSprite(dv, R5Glyphs.SoftRect(1f), 1.0f * u, R5Colors.PaperShade, false);
            RectTransform dIconRt = R5UiKit.Rect(dv, "Icon");
            R5UiKit.IconNamed(dIconRt, "demolish", 44f * u, null);
            R5UiKit.Place(dIconRt, R5UiKit.Center, R5UiKit.Center, -btnW * 0.18f, 0f, 44f * u, 44f * u);
            TextMeshProUGUI dText = R5UiKit.Text(dv, "Text", "拆除", 32f * u, R5Colors.DeepInk, TextAlignmentOptions.Left, false, true);
            R5UiKit.Place(dText.rectTransform, R5UiKit.Center, R5UiKit.CenterLeft, -btnW * 0.05f, 0f, btnW * 0.4f, 44f * u);
            R5PressFx dFx = demRt.gameObject.AddComponent<R5PressFx>();
            dFx.visual = dv;
            dFx.button = demolishBtn;

            // 手动经营主操作按钮（施工/种植/收获/补货/收取）
            actionRt = R5UiKit.Rect(panel, "ActionButton");
            R5UiKit.Place(actionRt, R5UiKit.BottomLeft, R5UiKit.BottomLeft, startX, 34f * u + btnH + 14f * u, btnW * 2f + gap, 84f * u);
            actionBtn = R5UiKit.MakeButton(actionRt, OnActionClick, "ui_click", 0.7f);
            RectTransform actVisual = R5UiKit.Stretch(actionRt, "Visual");
            actionBg = R5UiKit.Sliced(actVisual, "primary", 0.62f * u, Color.white, false);
            actionText = R5UiKit.Text(actVisual, "Text", "", 30f * u, Color.white, TextAlignmentOptions.Center, false, true);
            actionText.rectTransform.anchorMin = Vector2.zero; actionText.rectTransform.anchorMax = Vector2.one;
            actionText.rectTransform.offsetMin = new Vector2(10f * u, 0f); actionText.rectTransform.offsetMax = new Vector2(-10f * u, 0f);
            actionText.enableAutoSizing = true; actionText.fontSizeMin = 20f * u; actionText.fontSizeMax = 30f * u;
            R5PressFx aFx = actionRt.gameObject.AddComponent<R5PressFx>();
            aFx.visual = actVisual;
            aFx.button = actionBtn;
            actionRt.gameObject.SetActive(false);

            // close button overlapping top-right corner
            Button closeBtn = R5UiKit.IconButton(panel, "Close", "close", 70f, 110f, () => Close(), u, "ui_click", 0.7f);
            R5UiKit.Place((RectTransform)closeBtn.transform, R5UiKit.TopRight, R5UiKit.Center, -14f * u, -14f * u, 110f * u, 110f * u);

            anim = IsOpen ? 1f : 0f;
            ApplyAnim();
            if (IsOpen) RefreshData(true, true);
        }

        public void Show(int targetUid)
        {
            if (targetUid < 0) { Close(); return; }
            EnsureRoot();
            bool wasClosed = (uid < 0 && legacyTarget == null) || anim <= 0f;
            bool targetChanged = uid != targetUid || legacyTarget != null;
            legacyTarget = null;
            uid = targetUid;
            displayUid = targetUid;
            if (wasClosed || targetChanged)
            {
                expanded.Clear();
                expanded.Add("status_entries");
                hintNotifiedUid = -1;
                signature = "";
                if (scroll != null) scroll.scrollY = 0f;
            }
            root.gameObject.SetActive(true);
            if (lastU < 0f || Mathf.Abs(lastU - ui.Meta.u) > 0.0001f) Layout(ui.Meta);
            else RefreshData(true, true);
            dirty = true;
            EconomyR3Api.RaiseSelection(uid);
            UpdateOverlay();
            if (wasClosed) NudgeCameraIfCovered();
        }

        // 空闲农田直点：打开详情并把作物选择滚到最上方
        public void ShowCrops(int targetUid)
        {
            if (targetUid < 0) return;
            if (uid != targetUid || legacyTarget != null) Show(targetUid);
            if (scroll != null)
            {
                scroll.scrollY = 0f;
                scroll.ClampAndApply();
            }
            dirty = true;
            RefreshData(true, true);
        }

        public void ShowLegacy(BuildingInstance inst)
        {
            if (inst == null) { Close(); return; }
            EnsureRoot();
            bool wasClosed = (uid < 0 && legacyTarget == null) || anim <= 0f;
            legacyTarget = inst;
            uid = -1;
            displayUid = -1;
            if (wasClosed)
            {
                expanded.Clear();
                signature = "";
                if (scroll != null) scroll.scrollY = 0f;
            }
            root.gameObject.SetActive(true);
            if (lastU < 0f || Mathf.Abs(lastU - ui.Meta.u) > 0.0001f) Layout(ui.Meta);
            else RefreshData(true, true);
            dirty = true;
            UpdateOverlay();
        }

        public void Close()
        {
            if (uid < 0 && legacyTarget == null && anim <= 0f) return;
            bool wasLegacy = legacyTarget != null;
            uid = -1;
            displayUid = -1;
            legacyTarget = null;
            if (root != null && root.gameObject.activeInHierarchy)
            {
                if (!wasLegacy && R5Data.R3) EconomyR3Api.RaiseSelection(-1);
                ui.overlay.ClearPulse();
            }
            ui.OnDetailClosed();
        }

        public void ForceCloseImmediate()
        {
            uid = -1;
            displayUid = -1;
            legacyTarget = null;
            anim = 0f;
            if (group != null) { group.alpha = 0f; group.blocksRaycasts = false; }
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

        private void NudgeCameraIfCovered()
        {
            if (uid < 0) return;
            ER3Engine e = R5Data.Engine;
            GridSystem grid = ui.Grid;
            Camera cam = Camera.main;
            if (e == null || grid == null || cam == null || panel == null) return;
            ER3Building b;
            if (!e.by_uid.TryGetValue(uid, out b)) return;
            Vector3 p0 = grid.GetWorldPosition(b.x, b.y);
            Vector3 ex = grid.GetWorldPosition(b.x + 1, b.y) - p0;
            Vector3 ey = grid.GetWorldPosition(b.x, b.y + 1) - p0;
            Vector3 center = p0 + (ex * b.w + ey * b.h) * 0.5f;
            Vector3 sp = cam.WorldToScreenPoint(center);
            if (sp.z < 0) return;
            Vector3[] corners = new Vector3[4];
            panel.GetWorldCorners(corners);
            float panelLeftWorld = Mathf.Min(corners[0].x, corners[1].x);
            float panelLeftScreen = RectTransformUtility.WorldToScreenPoint(null, new Vector3(panelLeftWorld, corners[0].y, 0f)).x;
            float margin = 0.06f * Screen.width;
            float limit = panelLeftScreen - margin;
            if (sp.x > limit - 0.04f * Screen.width)
            {
                float shift = Mathf.Min(sp.x - (limit - 0.09f * Screen.width), 0.2f * Screen.width);
                if (shift > 8f) ui.NudgeCamera(new Vector2(-shift, 0f));
            }
        }

        public void Tick(float dt)
        {
            if (root == null) return;
            if (IsOpen && Mathf.Abs(lastU - ui.Meta.u) > 0.0001f) Layout(ui.Meta);
            anim = Mathf.MoveTowards(anim, IsOpen ? 1f : 0f, dt / (IsOpen ? 0.22f : 0.15f));
            ApplyAnim();
            if (!IsOpen && anim <= 0f)
            {
                if (root.gameObject.activeSelf) root.gameObject.SetActive(false);
                return;
            }
            if (IsOpen)
            {
                refreshTimer -= dt;
                if (dirty || refreshTimer <= 0f)
                {
                    refreshTimer = 0.25f;
                    RefreshData(false, dirty);
                    dirty = false;
                }
            }
        }

        private void ApplyAnim()
        {
            if (panel == null) return;
            float e = 1f - (1f - anim) * (1f - anim);
            float rightGap = Mathf.Max(0.045f * ui.Meta.W, 48f * u);
            float topGap = Mathf.Max(0.115f * ui.Meta.H, 70f * u);
            panel.anchoredPosition = new Vector2(-rightGap + (1f - e) * 56f * u, -topGap);
            if (group != null)
            {
                group.alpha = e;
                group.blocksRaycasts = IsOpen;
            }
        }

        private void OnMoveClick()
        {
            BuildingInstance inst = CurrentInstance();
            if (inst == null) { ui.Toast("找不到该建筑"); return; }
            if (legacyTarget == null && R5Data.R3 && EconomyR3Runtime.Instance != null && EconomyR3Runtime.Instance.IsGift(inst))
            {
                AudioManager.PlaySfx("error", 0.5f);
                ui.Toast("这座建筑不能移动");
                return;
            }
            ui.BeginMoveFromDetail(inst);
        }

        private void OnDemolishClick()
        {
            BuildingInstance inst = CurrentInstance();
            if (inst == null) { ui.Toast("找不到该建筑"); return; }
            ui.BeginDemolishFromDetail(inst);
        }

        private void OnActionClick()
        {
            if (uid < 0 || legacyTarget != null) return;
            if (uid == lastActionUid && Time.unscaledTime - lastActionAt < 0.35f) return;
            lastActionUid = uid;
            lastActionAt = Time.unscaledTime;
            EconomyR3Runtime rt = EconomyR3Runtime.Instance;
            if (rt == null || rt.engine == null || !rt.engine.manual) return;
            if (!actionUsable)
            {
                ui.Toast(string.IsNullOrEmpty(actionCode) ? "暂无可执行操作" : actionText.text, 2.2f);
                return;
            }
            var res = rt.DoBuildingAction(uid, string.IsNullOrEmpty(actionCode) ? null : actionCode);
            if (res != null)
            {
                bool ok = J.Bool(res, "ok");
                string lab = J.Str(res, "label", "");
                string reason = J.Str(res, "reason", "");
                if (ok) AudioManager.PlaySfx("ui_click", 0.45f);
                else AudioManager.PlaySfx("error", 0.5f);
                ui.Toast(ok ? (string.IsNullOrEmpty(lab) ? "完成" : lab) : (string.IsNullOrEmpty(reason) ? "当前无法操作" : reason), 2.4f);
            }
            dirty = true;
            RefreshData(true, true);
        }

        // 手动经营：详情内显示当前状态并驱动唯一主操作按钮
        private void ApplyManualAction(Dictionary<string, object> ms)
        {
            if (actionRt == null) return;
            if (ms == null)
            {
                actionRt.gameObject.SetActive(false);
                actionCode = "";
                actionUsable = false;
                return;
            }
            string act = J.Str(ms, "action", "none");
            bool can = J.Bool(ms, "can_act");
            string label = J.Str(ms, "label", "");
            string reason = J.Str(ms, "reason", "");
            string txt = "";
            switch (act)
            {
                case "advance":
                    txt = can ? ("继续施工 " + J.Int(ms, "stage") + "/" + J.Int(ms, "stages")) : "施工中…";
                    break;
                case "plant":
                    txt = "播种" + (string.IsNullOrEmpty(J.Str(ms, "crop")) ? "" : "（" + CropName(lastDetail, J.Str(ms, "crop")) + "）");
                    break;
                case "harvest":
                    txt = can ? ("收获 +" + J.Num(ms, "yield").ToString("0.#")) : "收获（仓库已满）";
                    break;
                case "restock":
                    txt = can ? ("补货（−" + J.Num(ms, "restock").ToString("0.#") + " 库存）") : "补货（" + (string.IsNullOrEmpty(reason) ? "库存不足" : reason) + "）";
                    break;
                case "collect":
                    txt = "收取 +¥" + J.Num(ms, "amount").ToString("0.##");
                    break;
            }
            if (string.IsNullOrEmpty(txt))
            {
                actionRt.gameObject.SetActive(false);
                actionCode = "";
                actionUsable = false;
                return;
            }
            actionCode = act;
            actionUsable = can;
            actionText.text = txt;
            actionBg.color = can ? Color.white : new Color(0.78f, 0.76f, 0.72f, 1f);
            actionRt.gameObject.SetActive(true);
        }

        private void OnCropClick(string cropId)
        {
            if (uid < 0 || legacyTarget != null || !R5Data.R3) return;
            EconomyR3Runtime rt = EconomyR3Runtime.Instance;
            if (rt == null) return;
            if (rt.engine != null && rt.engine.manual)
            {
                // 手动经营：选作物即播种，空闲/成熟后可操作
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
                    string nm = cd != null && cd.ContainsKey(cropId) ? cd[cropId].name : cropId;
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
                string cropName = cropId;
                if (lastDetail != null)
                {
                    var crops = J.Arr(lastDetail, "crops");
                    if (crops != null)
                    {
                        foreach (var co in crops)
                        {
                            var cd = co as Dictionary<string, object>;
                            if (cd != null && J.Str(cd, "id") == cropId) { cropName = J.Str(cd, "name", cropId); break; }
                        }
                    }
                }
                ui.Toast("已改种：" + cropName + "（成长进度按比例保留）");
                expanded.Remove("__none__");
                dirty = true;
                RefreshData(true, true);
            }
            else
            {
                AudioManager.PlaySfx("error", 0.5f);
                ui.Toast("当前无法改种");
            }
        }

        private void ToggleExpand(string key)
        {
            if (expanded.Contains(key)) expanded.Remove(key);
            else expanded.Add(key);
            if (comboRowActions.TryGetValue(key, out string action)) LocateCombo(action);
            dirty = true;
            RefreshData(true, true);
        }

        private void LocateCombo(string action)
        {
            ER3Engine e = R5Data.Engine;
            if (e == null || ui.overlay == null || ui.Grid == null) return;
            e.EnsureComputed();
            var uids = new List<int>();
            if (action == "active")
            {
                foreach (var inst in e.combo_instances)
                    if (((List<int>)inst["uids"]).Contains(uid)) AddUnique(uids, (List<int>)inst["uids"]);
            }
            else if (action == "hints")
            {
                foreach (var o in e.ComboOptionsFor(uid))
                {
                    var od = J.Obj(o);
                    if (od == null || J.Bool(od, "active") || J.Int(od, "missing_count", 99) > 1) continue;
                    string cid = J.Str(od, "id");
                    if (e.r12 == null || !e.r12.comboById.TryGetValue(cid, out var def)) continue;
                    foreach (var b in e.buildings)
                        if (b.state == 1 && System.Array.IndexOf(def.members, b.bid) >= 0) uids.Add(b.uid);
                }
            }
            if (uids.Count == 0) return;
            var roadUids = new HashSet<int>();
            foreach (int u in uids)
            {
                List<int> adj;
                if (e.adj_road != null && e.adj_road.TryGetValue(u, out adj) && adj != null)
                    foreach (int cell in adj)
                        if (cell >= 0 && cell < e.road_at.Length && e.road_at[cell] >= 0) roadUids.Add(e.road_at[cell]);
            }
            var relatedUids = new List<int>();
            foreach (int u in uids) if (u != uids[0]) relatedUids.Add(u);
            foreach (int ru in roadUids) if (ru != uids[0] && !relatedUids.Contains(ru)) relatedUids.Add(ru);
            ui.overlay.ShowSelection(ui.Grid, uids[0], relatedUids);
            FocusWorldUid(uids[0]);
            ui.Toast("已定位组合相关建筑与道路");
        }

        private static void AddUnique(List<int> list, List<int> add)
        {
            if (add == null) return;
            foreach (int u in add) if (!list.Contains(u)) list.Add(u);
        }

        private void FocusWorldUid(int targetUid)
        {
            ER3Engine e = R5Data.Engine;
            GridSystem grid = ui.Grid;
            Camera cam = Camera.main;
            if (e == null || grid == null || cam == null || !e.by_uid.TryGetValue(targetUid, out var b)) return;
            Vector3 p = grid.GetWorldPosition(b.x, b.y);
            Vector3 sp = cam.WorldToScreenPoint(p + Vector3.up * 0.5f);
            if (sp.z < 0) return;
            float targetX = Screen.width * 0.36f, targetY = Screen.height * 0.52f;
            float dx = sp.x - targetX, dy = sp.y - targetY;
            if (Mathf.Abs(dx) > Screen.width * 0.12f || Mathf.Abs(dy) > Screen.height * 0.16f)
                ui.NudgeCamera(new Vector2(-dx, -dy));
        }

        private static string FLine(string label, string text)
        {
            return string.IsNullOrEmpty(text) ? label : label + "  " + text;
        }

        private static void AddInspectLines(List<string> lines, string label, List<object> items, ref int issues)
        {
            if (items == null || items.Count == 0) return;
            issues += items.Count;
            var sb = new StringBuilder(label + " " + items.Count + " 处：");
            int n = Mathf.Min(items.Count, 5);
            for (int i = 0; i < n; i++)
            {
                var it = J.Obj(items[i]);
                if (it == null) continue;
                if (i > 0) sb.Append("、");
                string nm = J.Str(it, "name", "");
                if (string.IsNullOrEmpty(nm) && it.ContainsKey("x")) nm = "道路(" + J.Int(it, "x") + "," + J.Int(it, "y") + ")";
                if (string.IsNullOrEmpty(nm)) nm = J.Str(it, "bid", "建筑");
                string dt = J.Str(it, "detail", "");
                if (!string.IsNullOrEmpty(dt)) nm += "（" + dt + "）";
                sb.Append(nm);
            }
            if (items.Count > n) sb.Append(" 等");
            lines.Add(sb.ToString());
        }

        private void RefreshData(bool force, bool rebuild)
        {
            if (uid < 0 && legacyTarget == null) return;
            bool useLegacy = legacyTarget != null || !R5Data.R3;
            Dictionary<string, object> d = (!useLegacy && R5Data.R3) ? EconomyR3Api.BuildingDetail(uid) : null;
            BuildingData legacyBd = null;
            lastDetail = d;
            Color chipCol = R5Colors.Mint;
            Color chipInk = R5Colors.Hex("1E6B3A");
            string status;
            string bid = "";
            bool isGift = false, isTrue = false, isFarm = false, constructing = false;
            string cropId = "";
            string effectText = "";
            string statusText = "", statusDetail = "", statusCode = "";
            bool statusProblem = false;
            noteText = "";
            specs.Clear();
            comboRowActions.Clear();
            int currentDay = R5Data.CurrentDay();

            Dictionary<string, object> manualState = null;
            bool manualMode = R5Data.Engine != null && R5Data.Engine.manual;
            if (d != null)
            {
                bid = J.Str(d, "bid");
                if (manualMode && uid >= 0) manualState = R5Data.Engine.ManualStateOf(uid);
                isGift = J.Bool(d, "is_gift");
                isTrue = J.Bool(d, "is_true");
                int state = J.Int(d, "state", 1);
                constructing = state != 1;
                effectText = J.Str(d, "effect_text", "");
                string cat = J.Str(d, "cat");
                bool accessible = J.Bool(d, "accessible");
                statusText = J.Str(d, "status_text", "");
                statusDetail = J.Str(d, "status_detail", "");
                statusCode = J.Str(d, "status_code", "");
                statusProblem = J.Bool(d, "status_problem", false);
                if (constructing)
                {
                    status = "施工中";
                    chipCol = R5Colors.PaperShade;
                    chipInk = R5Colors.DeepInk;
                }
                else if (cat == "commerce" && J.Bool(d, "stocked_out"))
                {
                    status = "缺货";
                    chipCol = R5Colors.Coral;
                    chipInk = Color.white;
                }
                else if (cat == "residence" && J.Bool(d, "shortage_active"))
                {
                    status = "缺粮";
                    chipCol = R5Colors.Coral;
                    chipInk = Color.white;
                }
                else if ((cat == "residence" || cat == "commerce") && !accessible)
                {
                    status = "未接路网";
                    chipCol = R5Colors.Coral;
                    chipInk = Color.white;
                }
                else if (isGift)
                {
                    status = "地标";
                    chipCol = R5Colors.Mint;
                    chipInk = R5Colors.Hex("1E6B3A");
                }
                else
                {
                    status = "营业中";
                    chipCol = R5Colors.Mint;
                    chipInk = R5Colors.Hex("1E6B3A");
                }
                if (R5Data.R3 && !string.IsNullOrEmpty(statusText) && !(isGift && !constructing))
                {
                    status = statusText;
                    if (constructing) { chipCol = R5Colors.PaperShade; chipInk = R5Colors.DeepInk; }
                    else if (statusProblem) { chipCol = R5Colors.Coral; chipInk = Color.white; }
                    else { chipCol = R5Colors.Mint; chipInk = R5Colors.Hex("1E6B3A"); }
                }
                if (manualState != null)
                {
                    string ml = J.Str(manualState, "label", "");
                    if (!string.IsNullOrEmpty(ml))
                    {
                        status = ml;
                        if (J.Bool(manualState, "can_act")) { chipCol = R5Colors.Mint; chipInk = R5Colors.Hex("1E6B3A"); }
                        else if (ml.Contains("未") || ml.Contains("满") || ml.Contains("不足")) { chipCol = R5Colors.Coral; chipInk = Color.white; }
                        else { chipCol = R5Colors.PaperShade; chipInk = R5Colors.DeepInk; }
                    }
                }
                if (string.IsNullOrEmpty(effectText) && R5Data.R3)
                {
                    ER3BuildingDef def0 = R5Data.Engine.Def(bid);
                    if (def0 != null) effectText = EconomyR3Text.ListEffect(def0);
                }

                if (constructing)
                {
                    if (manualState != null && J.Str(manualState, "mode") == "construction")
                    {
                        int mStage = J.Int(manualState, "stage");
                        int mStages = Mathf.Max(1, J.Int(manualState, "stages"));
                        string mLabel = J.Str(manualState, "label", "施工中");
                        AddRow("state", "施工进度", mStage + " / " + mStages + " 阶段", false, null, false, R5Colors.DeepInk);
                        AddRow("m_state", "当前状态", mLabel, false, null, false, R5Colors.DeepInk);
                        AddRow("note", "操作", "点击下方按钮推进一阶段施工", false, null, false, R5Colors.InkSoft);
                    }
                    else
                    {
                        double remain = J.Num(d, "remaining_construct");
                        AddRow("state", "状态", "施工中", false, null, false, R5Colors.DeepInk);
                        AddRow("remain", "剩余时间", Mathf.CeilToInt((float)remain) + " 秒", false, null, false, R5Colors.DeepInk);
                        AddRow("note", "提示", "完工后开始生效", false, null, false, R5Colors.InkSoft);
                    }
                }
                else if (cat == "residence")
                {
                    double dayIncome = J.Num(d, "day_income");
                    double total = J.Num(d, "income_total");
                    double perMin = J.Num(d, "income_per_min");
                    double baseInc = J.Num(d, "base_income_per_min");
                    double mult = J.Num(d, "mult", 1);
                    var incChildren = new List<string>();
                    incChildren.Add(FLine("累计收入", R5Fmt.Num2(total)));
                    incChildren.Add(FLine("每分钟收入", R5Fmt.Num2(perMin)));
                    incChildren.Add(FLine("基础收入", R5Fmt.Num2(baseInc) + " /分"));
                    incChildren.Add(FLine("综合倍率", "×" + mult.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)));
                    AppendTerms(incChildren, d, "terms", "per_min");
                    AddRow("day_income", "今日收入", R5Fmt.Num2(dayIncome), true, incChildren, false, R5Colors.DeepInk);
                    AddRow("pop", "人口", R5Fmt.Int(J.Num(d, "pop")), false, null, false, R5Colors.DeepInk);
                    AddRow("life", "生活消耗", R5Fmt.Num2(J.Num(d, "life_per_min")) + " /分", false, null, false, R5Colors.DeepInk);
                    AddRow("demand", "购物需求", R5Fmt.Num2(J.Num(d, "demand_per_min")) + " /分", false, null, false, R5Colors.DeepInk);
                    AddRow("scenery", "景观评分", R5Fmt.Num2(J.Num(d, "scenery")), false, null, false, R5Colors.DeepInk);
                    AppendDecorRow(d);
                    if (J.Bool(d, "shortage_active"))
                        AddRow("warn_short", "状态", "缺粮减收中", false, null, false, R5Colors.CoralDark);
                    if (!accessible)
                        AddRow("warn_road", "状态", "未接入喷泉路网", false, null, false, R5Colors.CoralDark);
                    if (manualState != null)
                    {
                        double pend = J.Num(manualState, "pending_income");
                        bool ready = J.Bool(manualState, "can_act") || pend > 0.001;
                        string incTxt = pend > 0.001 ? "¥" + R5Fmt.Num2(pend) + (ready ? "（待收取）" : "") : "计时中";
                        AddRow("m_income", "待收收益", incTxt, false, null, false, pend > 0.001 ? R5Colors.DeepInk : R5Colors.InkSoft);
                        if (R5Data.Engine != null && R5Data.Engine.config != null && R5Data.Engine.config.manual != null)
                            AddRow("m_cycle", "收益周期", R5Fmt.Num2(R5Data.Engine.config.manual.residence_cycle_sec) + " 秒", false, null, false, R5Colors.DeepInk);
                    }
                }
                else if (cat == "commerce")
                {
                    double dayIncome = J.Num(d, "day_income");
                    double total = J.Num(d, "income_total");
                    double perMin = J.Num(d, "income_per_min");
                    double actualSales = J.Num(d, "actual_sales_per_min");
                    double potSales = J.Num(d, "potential_sales_per_min");
                    var incChildren = new List<string>();
                    incChildren.Add(FLine("累计收入", R5Fmt.Num2(total)));
                    incChildren.Add(FLine("每分钟收入", R5Fmt.Num2(perMin)));
                    incChildren.Add(FLine("实际销量", R5Fmt.Num2(actualSales) + " /分"));
                    incChildren.Add(FLine("潜力销量", R5Fmt.Num2(potSales) + " /分"));
                    AddRow("day_income", "今日收入", R5Fmt.Num2(dayIncome), true, incChildren, false, R5Colors.DeepInk);
                    int custRes = J.Int(d, "customer_residences");
                    int custPop = J.Int(d, "customer_population");
                    AddRow("customers", "顾客", custRes + " 户 / " + custPop + " 人", false, null, false, R5Colors.DeepInk);
                    AddRow("sales", "销售能力", R5Fmt.Num2(J.Num(d, "sales_per_min")) + " /分", false, null, false, R5Colors.DeepInk);
                    bool stockOut = J.Bool(d, "stocked_out");
                    AddRow("supply", "商品供应", stockOut ? "补货中" : "充足", false, null, false, stockOut ? R5Colors.CoralDark : R5Colors.DeepInk);
                    double price = J.Num(d, "price");
                    double basePrice = J.Num(d, "base_price");
                    var priceChildren = new List<string>();
                    priceChildren.Add(FLine("基础售价", R5Fmt.Num2(basePrice)));
                    priceChildren.Add(FLine("实际售价", R5Fmt.Num2(price)));
                    AppendTerms(priceChildren, d, "terms", "price");
                    AppendSalesTerms(priceChildren, d, "sales_terms");
                    AddRow("price", "当前售价", R5Fmt.Num2(price), true, priceChildren, true, R5Colors.DeepInk);
                    AppendDecorRow(d);
                    if (stockOut) AddRow("warn_stock", "状态", "缺货等待补货", false, null, false, R5Colors.CoralDark);
                    if (!accessible) AddRow("warn_road", "状态", "未接入喷泉路网", false, null, false, R5Colors.CoralDark);
                    if (manualState != null)
                    {
                        string mLabel = J.Str(manualState, "label", "");
                        AddRow("m_phase", "经营状态", mLabel, false, null, false, R5Colors.DeepInk);
                        AddRow("m_restock", "每次补货", R5Fmt.Num2(J.Num(manualState, "restock")) + " 库存", false, null, false, R5Colors.DeepInk);
                        double pend = J.Num(manualState, "pending_income");
                        if (pend > 0.001 || J.Int(manualState, "phase") == 2)
                            AddRow("m_pending", "待收收入", "¥" + R5Fmt.Num2(pend), false, null, false, R5Colors.DeepInk);
                    }
                }
                else if (cat == "production")
                {
                    isFarm = bid == "farm";
                    cropId = J.Str(d, "crop", "");
                    if (isFarm)
                    {
                        AddRow("crop", "当前作物", CropName(d, cropId), false, null, false, R5Colors.DeepInk);
                    }
                    else
                    {
                        AddRow("output", "当前产物", "货物", false, null, false, R5Colors.DeepInk);
                    }
                    double cycle = J.Num(d, "cycle");
                    double yield = J.Num(d, "yield");
                    double nextYield = J.Num(d, "next_yield", -1);
                    double firstCycle = J.Num(d, "first_cycle");
                    double eT = R5Data.Engine != null ? R5Data.Engine.t : 0;
                    double remainS = nextYield >= 0 ? Mathf.Max(0f, (float)(nextYield - eT)) : -1;
                    double progress = nextYield >= 0 && cycle > 0.01 ? Mathf.Clamp01((float)(1.0 - (nextYield - eT) / cycle)) : 0;
                    string period = R5Fmt.Num2(cycle) + " 秒";
                    if (firstCycle > 0) period += " · 首次 " + R5Fmt.Num2(firstCycle) + " 秒";
                    AddRow("cycle", "生产周期", period, false, null, false, R5Colors.DeepInk);
                    string progTxt = remainS >= 0 ? Mathf.RoundToInt((float)(progress * 100)) + "% · 剩余 " + Mathf.CeilToInt((float)remainS) + " 秒" : "—";
                    if (isFarm && manualState != null)
                    {
                        int mph = J.Int(manualState, "phase");
                        double mprog = J.Num(manualState, "progress");
                        double ripeAt = J.Num(manualState, "ripe_at");
                        double mrem = ripeAt > eT ? ripeAt - eT : 0;
                        progTxt = mph == 2 ? "已成熟，等待收获" : mph == 1 ? Mathf.RoundToInt((float)(mprog * 100)) + "% · 剩余 " + Mathf.CeilToInt((float)mrem) + " 秒" : "空闲，等待播种";
                        AddRow("m_farm", "农田状态", J.Str(manualState, "label", ""), false, null, false, R5Colors.DeepInk);
                    }
                    AddRow("progress", "生长进度", progTxt, false, null, false, R5Colors.DeepInk);
                    AddRow("yield", "下次产量", R5Fmt.Num2(yield) + " 货", false, null, false, R5Colors.DeepInk);
                    AddRow("permin", "每分钟产量", R5Fmt.Num2(J.Num(d, "output_per_min")) + " /分", false, null, false, R5Colors.DeepInk);
                    var srcChildren = new List<string>();
                    AppendSourceLines(srcChildren, d);
                    if (srcChildren.Count > 0)
                        AddRow("sources", "增益来源", srcChildren.Count + " 项", true, srcChildren, false, R5Colors.DeepInk);
                }
                else if (cat == "public")
                {
                    ER3BuildingDef def = R5Data.Engine.Def(bid);
                    double radius = def != null ? def.radius : 0;
                    var ben = R5Data.Beneficiaries(uid);
                    AddRow("radius", "作用范围", R5Fmt.Num2(radius) + " 格", false, null, false, R5Colors.DeepInk);
                    var bl = new List<string>();
                    foreach (var kv in ben) bl.Add(kv.Key.d.name);
                    if (bl.Count > 8) bl.RemoveRange(8, bl.Count - 8);
                    AddRow("beneficiaries", "受影响建筑", ben.Count + " 栋", ben.Count > 0, bl, false, R5Colors.DeepInk);
                    string pub = def != null ? EconomyR3Text.PublicEffect(def) : effectText;
                    AddRow("effect", "实际增益", pub, false, null, false, R5Colors.DeepInk);
                    noteText = effectText;
                }
                else if (cat == "scenery" && R61DecorationEconomy.IsR61(bid))
                {
                    R61DecorationEconomy.Entry entry;
                    string group = R61DecorationEconomy.TryGet(bid, out entry) && !string.IsNullOrEmpty(entry.group) ? entry.group : "";
                    AddRow("decor", "类型", group + "装饰", false, null, false, R5Colors.DeepInk);
                    AddRow("decor_rule", "邻近加成", "1–2 格内住宅/商铺 租金/售价 +1%/件，最多 +3%（可叠加）", false, null, false, R5Colors.DeepInk);
                    var dben = R5Data.Beneficiaries(uid);
                    var dbl = new List<string>();
                    foreach (var kv in dben) dbl.Add(kv.Key.d.name);
                    if (dbl.Count > 8) dbl.RemoveRange(8, dbl.Count - 8);
                    AddRow("beneficiaries", "受益建筑", dben.Count + " 栋", dben.Count > 0, dbl, false, R5Colors.DeepInk);
                    noteText = effectText;
                }
                else if (cat == "scenery")
                {
                    ER3BuildingDef def = R5Data.Engine.Def(bid);
                    double sv = def != null ? def.scenery_value : 0;
                    double radius = def != null ? def.radius : 0;
                    var ben = R5Data.Beneficiaries(uid);
                    AddRow("scenery", "景观点数", R5Fmt.Num2(sv), false, null, false, R5Colors.DeepInk);
                    AddRow("radius", "影响范围", R5Fmt.Num2(radius) + " 格", false, null, false, R5Colors.DeepInk);
                    var bl = new List<string>();
                    foreach (var kv in ben) bl.Add(kv.Key.d.name);
                    if (bl.Count > 8) bl.RemoveRange(8, bl.Count - 8);
                    AddRow("beneficiaries", "受益建筑", ben.Count + " 栋", ben.Count > 0, bl, false, R5Colors.DeepInk);
                    if (R5Data.R3 && EconomyR3Api.Config != null)
                    {
                        double[] curve = EconomyR3Api.Config.rules.scenery_curve;
                        var sb = new StringBuilder();
                        for (int i = 0; i < curve.Length; i++)
                        {
                            if (i > 0) sb.Append(" / ");
                            sb.Append(curve[i].ToString("0.##", System.Globalization.CultureInfo.InvariantCulture));
                        }
                        AddRow("diminish", "同类递减", sb.ToString(), false, null, false, R5Colors.DeepInk);
                    }
                    if (def != null)
                    {
                        string special = ScenerySpecial(def);
                        if (!string.IsNullOrEmpty(special)) AddRow("special", "特殊效果", special, false, null, false, R5Colors.DeepInk);
                    }
                    noteText = effectText;
                }
                else if (cat == "road")
                {
                    AddRow("connected", "连通状态", accessible ? "已连通喷泉" : "未连通喷泉", false, null, false, accessible ? R5Colors.DeepInk : R5Colors.CoralDark);
                    AddRow("anomaly", "异常", accessible ? "无" : "未连通喷泉路网", false, null, false, accessible ? R5Colors.DeepInk : R5Colors.CoralDark);
                    ER3Engine engRoad = R5Data.Engine;
                    if (engRoad != null)
                    {
                        var insp = engRoad.RoadInspection();
                        var il = new List<string>();
                        int issues = 0;
                        AddInspectLines(il, "未接入路网", J.Arr(insp, "unconnected"), ref issues);
                        AddInspectLines(il, "未连通道路", J.Arr(insp, "road_cuts"), ref issues);
                        AddInspectLines(il, "附近无商店", J.Arr(insp, "no_shops"), ref issues);
                        AddInspectLines(il, "附近无住宅", J.Arr(insp, "no_residences"), ref issues);
                        AddInspectLines(il, "距离过远", J.Arr(insp, "too_far"), ref issues);
                        AddInspectLines(il, "商店客满", J.Arr(insp, "shops_full"), ref issues);
                        AddInspectLines(il, "客流偏低", J.Arr(insp, "low_traffic"), ref issues);
                        if (il.Count == 0) il.Add("路网与服务正常");
                        AddRow("road_inspect", "路网诊断", issues > 0 ? issues + " 处待处理" : "正常", true, il, false, issues > 0 ? R5Colors.CoralDark : R5Colors.DeepInk);
                    }
                }
                if (R5Data.R3)
                {
                    var activeCombos = J.Arr(d, "combos_active") ?? J.Arr(d, "combos");
                    if (activeCombos != null && activeCombos.Count > 0)
                    {
                        var cl = new List<string>();
                        var activeBadges = new List<string>();
                        foreach (var o in activeCombos)
                        {
                            var co = J.Obj(o);
                            if (co == null) continue;
                            string cid = J.Str(co, "id", "");
                            if (!string.IsNullOrEmpty(cid)) activeBadges.Add(cid);
                            string line = J.Str(co, "name", cid);
                            string eff = J.Str(co, "effect", "");
                            if (!string.IsNullOrEmpty(eff)) line += "：" + eff;
                            cl.Add(line);
                        }
                        AddRow("combos_active", "已成型组合", activeCombos.Count + " 个", true, cl, false, R5Colors.Teal);
                        specs[specs.Count - 1].badgeIds.AddRange(activeBadges);
                        comboRowActions["combos_active"] = "active";
                    }
                    var opts = J.Arr(d, "combo_options");
                    if (opts != null)
                    {
                        var hl = new List<string>();
                        var hintBadges = new List<string>();
                        foreach (var o in opts)
                        {
                            var co = J.Obj(o);
                            if (co == null || J.Bool(co, "active")) continue;
                            int miss = J.Int(co, "missing_count", 99);
                            if (miss > 1) continue;
                            string names = "";
                            var ml = J.Arr(co, "missing");
                            if (ml != null && ml.Count > 0) names = ml[0] as string ?? "";
                            string line = J.Str(co, "name", J.Str(co, "id", "")) + "：";
                            if (miss == 1) line += "还差 " + names;
                            else line += "条件未满足";
                            string eff = J.Str(co, "effect", "");
                            if (!string.IsNullOrEmpty(eff)) line += " · " + eff;
                            hl.Add(line);
                            string hid = J.Str(co, "id", "");
                            if (!string.IsNullOrEmpty(hid)) hintBadges.Add(hid);
                            if (hl.Count >= 3) break;
                        }
                        if (hl.Count > 0)
                        {
                            AddRow("combo_hints", "可凑组合", hl.Count + " 个", true, hl, false, R5Colors.Hex("8A5A12"));
                            specs[specs.Count - 1].badgeIds.AddRange(hintBadges);
                            comboRowActions["combo_hints"] = "hints";
                        }
                    }
                    if (!isGift)
                    {
                        int freeLeft = J.Int(d, "free_moves_left");
                        double nextFee = J.Num(d, "move_fee_next");
                        string moveTxt = freeLeft > 0 ? "今日首次免费（剩 " + freeLeft + " 次）" : "下次 " + R5Fmt.Num2(nextFee) + " 金（5% 造价）";
                        AddRow("move_fee", "搬迁", moveTxt, false, null, false, R5Colors.InkSoft);
                    }
                    if (statusProblem && !string.IsNullOrEmpty(statusDetail))
                        AddRow("status_detail", "状态说明", statusDetail, false, null, false, R5Colors.CoralDark);
                    ER3Engine se = R5Data.Engine;
                    var stEntries = se != null ? se.StatusEntriesOf(uid) : null;
                    if (stEntries != null && stEntries.Count > 0)
                    {
                        var sl = new List<string>();
                        var sIcons = new List<string>();
                        int topSev = 0;
                        foreach (var o in stEntries)
                        {
                            var so = o as Dictionary<string, object>;
                            if (so == null) continue;
                            int sev = J.Int(so, "severity");
                            if (sev > topSev) topSev = sev;
                            sIcons.Add(J.Str(so, "icon", ""));
                            sl.Add(J.Str(so, "label", "") + "：" + J.Str(so, "reason", "") + " 建议：" + J.Str(so, "solution", ""));
                        }
                        if (sl.Count > 0)
                        {
                            AddRow("status_entries", "当前状态提示", sl.Count + " 项", true, sl, true, topSev >= 90 ? R5Colors.CoralDark : R5Colors.Hex("8A5A12"));
                            specs[specs.Count - 1].statusIcons.AddRange(sIcons);
                        }
                    }
                    var svc = J.Arr(d, "service_list");
                    if (svc != null && (cat == "residence" || cat == "commerce"))
                    {
                        var sl = new List<string>();
                        for (int i = 0; i < svc.Count && i < 8; i++)
                        {
                            var so = J.Obj(svc[i]);
                            if (so == null) continue;
                            string ln = J.Str(so, "name", J.Str(so, "bid", ""));
                            if (J.Bool(so, "pop") || J.Has(so, "pop")) ln += " · " + J.Int(so, "pop") + " 人";
                            ln += " · " + J.Int(so, "dist") + " 格";
                            sl.Add(ln);
                        }
                        if (svc.Count > 8) sl.Add("… 共 " + svc.Count + " 处");
                        string sTitle = cat == "residence" ? "服务商店" : "顾客住宅";
                        AddRow("service_list", sTitle, svc.Count + " 处", svc.Count > 0, sl, false, R5Colors.DeepInk);
                    }
                }
            }
            else
            {
                // legacy / free-build fallback from BuildingData
                BuildingData bd = null;
                BuildingInstance inst = legacyTarget;
                if (inst == null && uid >= 0 && EconomyR3Runtime.Instance != null)
                    inst = EconomyR3Runtime.Instance.InstanceForUid(uid);
                if (inst == null && uid >= 0)
                {
                    GridSystem g = ui.Grid;
                    if (g != null)
                    {
                        foreach (PlacedObject po in g.GetAllPlacedObjects())
                        {
                            var i2 = po.GetInstance();
                            if (i2 != null && i2.Er3Uid == uid) { inst = i2; break; }
                        }
                    }
                }
                if (inst != null) bd = inst.GetBuildingData();
                legacyBd = bd;
                status = "营业中";
                chipCol = R5Colors.Mint;
                chipInk = R5Colors.Hex("1E6B3A");
                if (bd != null)
                {
                    bid = bd.name;
                    isGift = bd == (BuildManager.Instance != null ? BuildManager.Instance.FountainBuildingData : null) || bd.isSpecialReplacement;
                    isTrue = bd.isTrueVersion;
                    AddRow("type", "类型", R5Data.CategoryTitle(LegacyCatOf(bd.buildingType)), false, null, false, R5Colors.DeepInk);
                    AddRow("size", "占地", bd.width + "×" + bd.height, false, null, false, R5Colors.DeepInk);
                    AddRow("cost", "造价", bd.cost + " 金", false, null, false, R5Colors.DeepInk);
                    if (bd.population > 0) AddRow("pop", "人口", bd.population.ToString(), false, null, false, R5Colors.DeepInk);
                    if (bd.rewards > 0) AddRow("reward", "产出", bd.rewards + " 金", false, null, false, R5Colors.DeepInk);
                    if (isGift) { status = "地标"; AddRow("gift", "提示", "赠送建筑，不可移动或拆除", false, null, false, R5Colors.InkSoft); }
                }
                else
                {
                    AddRow("none", "状态", "暂无数据", false, null, false, R5Colors.InkSoft);
                }
            }

            ApplyManualAction(manualState);

            // header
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
            Sprite thumbSp = R5Data.Thumbnail(bid);
            if (title != null)
            {
                title.text = name ?? "";
            }
            if (chipText != null)
            {
                chipText.text = status;
                chipBg.color = chipCol;
                chipText.color = chipInk;
                float chipW = Mathf.Max(96f * u, chipText.GetPreferredValues(status, 1000f, 1000f).x + 36f * u);
                chipBg.rectTransform.sizeDelta = new Vector2(chipW, 44f * u);
                if (title != null)
                {
                    float padX = 42f * u;
                    title.rectTransform.sizeDelta = new Vector2(Mathf.Max(60f, panelW - padX * 2f - chipW - 16f * u - (isTrue ? 50f * u : 0f)), 64f * u);
                }
            }
            if (trueBadge != null)
            {
                trueBadge.gameObject.SetActive(isTrue);
                trueBadge.rectTransform.anchoredPosition = new Vector2(-42f * u + 8f * u - chipBg.rectTransform.sizeDelta.x - 6f * u, -56f * u);
            }
            if (thumb != null)
            {
                thumb.sprite = thumbSp;
                thumb.enabled = thumbSp != null;
            }
            if (moveBtn != null)
            {
                bool blockMove = isGift;
                moveBtn.interactable = !blockMove;
                if (demolishBtn != null) demolishBtn.interactable = !isGift;
                Transform mv = moveBtn.transform.Find("Visual");
                if (mv != null)
                {
                    CanvasGroup mvg = mv.GetComponent<CanvasGroup>();
                    if (mvg == null) mvg = mv.gameObject.AddComponent<CanvasGroup>();
                    mvg.alpha = blockMove ? 0.45f : 1f;
                }
            }

            // signature
            var sigSb = new StringBuilder();
            sigSb.Append(isFarm ? "farm:" + cropId : "").Append('|').Append(status).Append('|').Append(isTrue).Append('|').Append(isGift).Append('|').Append(noteText).Append('|');
            foreach (R5RowSpec s in specs)
            {
                sigSb.Append(s.key).Append(':').Append(s.label).Append(':').Append(s.expanded ? '1' : '0').Append(':').Append(s.childLines.Count).Append(':').Append(s.highlight ? '1' : '0').Append(':').Append(s.badgeIds.Count).Append(':').Append(s.statusIcons.Count).Append(';');
            }
            string sig = sigSb.ToString();
            if (rebuild || force || sig != signature || rowRefs.Count == 0)
            {
                signature = sig;
                RebuildRows(d, isFarm, cropId);
            }
            else
            {
                UpdateRowValues();
            }
        }

        private static string LegacyCatOf(BuildingType t)
        {
            switch (t)
            {
                case BuildingType.Residential: return "residence";
                case BuildingType.Commercial: return "commerce";
                case BuildingType.Farmland: return "production";
                case BuildingType.Road: return "road";
                default: return "scenery";
            }
        }

        private static string CropName(Dictionary<string, object> d, string cropId)
        {
            var crops = J.Arr(d, "crops");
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

        private static string ScenerySpecial(ER3BuildingDef def)
        {
            switch (def.id)
            {
                case "fountain": return "库存上限 +" + R5Fmt.Num2(def.cap_bonus);
                case "heart_of_sea": return "全岛收入 " + R5Fmt.Pct(def.island_income_bonus);
                case "big_tree": return "相邻住宅收入 " + R5Fmt.Pct(def.adj_res_income);
                case "flowerbed": return "相邻咖啡/花店售价 " + R5Fmt.Pct(def.adj_shop_price);
                case "bench": return "购物需求 " + R5Fmt.Pct(def.bench_demand_bonus);
                case "lamp": return "夜间销量 " + R5Fmt.Pct(def.lamp_night_sales);
                default: return "";
            }
        }

        private void AppendDecorRow(Dictionary<string, object> d)
        {
            string note = J.Str(d, "decor_note", "");
            if (string.IsNullOrEmpty(note)) return;
            double pct = 0;
            object bo;
            if (d != null && d.TryGetValue("breakdown", out bo))
            {
                var dm = bo as Dictionary<string, double>;
                if (dm != null) dm.TryGetValue("decor_pct", out pct);
                else
                {
                    var om = bo as Dictionary<string, object>;
                    if (om != null) pct = J.Num(om, "decor_pct", 0);
                }
            }
            string txt = (pct > 0.0005 ? "当前" + R5Fmt.Pct(pct) : "未生效") + " · 每件+1% 上限+3%";
            AddRow("decor_note", "邻近装饰", txt, false, null, false, pct > 0.0005 ? R5Colors.DeepInk : R5Colors.InkSoft);
        }

        private void AppendTerms(List<string> lines, Dictionary<string, object> d, string key, string baseField)
        {
            var terms = J.Arr(d, key);
            if (terms == null) return;
            foreach (var o in terms)
            {
                var t = o as Dictionary<string, object>;
                if (t == null) continue;
                double pct = J.Num(t, "pct", 0);
                bool isBase = t.ContainsKey(baseField);
                if (isBase) continue;
                if (Mathf.Abs((float)pct) < 0.0005 && Mathf.Abs((float)J.Num(t, "per_min", J.Num(t, "price", 0))) < 0.0005) continue;
                string line = J.Str(t, "label", "") + "  " + R5Fmt.Pct(pct);
                var uids = J.Arr(t, "source_uids");
                var names = new List<string>();
                if (uids != null && uids.Count > 0)
                {
                    var srcNames = J.Arr(d, "source_names");
                    if (srcNames != null)
                    {
                        foreach (object uo in uids)
                        {
                            int su = (int)Math.Round(J.Num(uo, 0));
                            foreach (var so in srcNames)
                            {
                                var sd = so as Dictionary<string, object>;
                                if (sd != null && J.Int(sd, "uid") == su)
                                {
                                    string nm = J.Str(sd, "name", "");
                                    if (!string.IsNullOrEmpty(nm) && !names.Contains(nm)) names.Add(nm);
                                }
                            }
                        }
                    }
                }
                if (names.Count > 0) line += "（" + string.Join("、", names.ToArray()) + "）";
                if (key == "terms" && baseField == "per_min") line += "  ≈ +" + R5Fmt.Num2(J.Num(t, "per_min")) + "/分";
                lines.Add(line);
            }
        }

        private void AppendSalesTerms(List<string> lines, Dictionary<string, object> d, string key)
        {
            var terms = J.Arr(d, key);
            if (terms == null) return;
            foreach (var o in terms)
            {
                var t = o as Dictionary<string, object>;
                if (t == null) continue;
                double pct = J.Num(t, "pct", 0);
                double bonus = J.Num(t, "bonus", 0);
                if (Mathf.Abs((float)pct) < 0.0005 && Mathf.Abs((float)bonus) < 0.0005) continue;
                string line = J.Str(t, "label", "") + "  " + (Mathf.Abs((float)pct) > 0.0005f ? R5Fmt.Pct(pct) : "+" + R5Fmt.Num2(bonus));
                lines.Add(line);
            }
        }

        private void AppendSourceLines(List<string> lines, Dictionary<string, object> d)
        {
            var srcNames = J.Arr(d, "source_names");
            if (srcNames != null)
            {
                foreach (var so in srcNames)
                {
                    var sd = so as Dictionary<string, object>;
                    if (sd == null) continue;
                    string nm = J.Str(sd, "name", "");
                    double val = J.Num(sd, "value", 0);
                    if (Mathf.Abs((float)val) > 0.0005f) lines.Add(nm + "  " + (Mathf.Abs((float)val) <= 2f ? R5Fmt.Pct(val) : "+" + R5Fmt.Num2(val)));
                    else lines.Add(nm);
                }
            }
            var effs = J.Arr(d, "effects");
            if (effs != null)
            {
                foreach (var eo in effs)
                {
                    string es = eo as string;
                    if (!string.IsNullOrEmpty(es)) lines.Add("效果：" + es);
                }
            }
        }

        private void AddRow(string key, string label, string value, bool expandable, List<string> children, bool highlight, Color valueColor)
        {
            var s = new R5RowSpec
            {
                key = key, label = label, value = value, expandable = expandable,
                expanded = expandable && expanded.Contains(key), highlight = highlight, valueColor = valueColor
            };
            if (expanded.Contains(key) && children != null) s.childLines.AddRange(children);
            specs.Add(s);
        }

        private float RowHeight(R5RowSpec s, float contentW)
        {
            return 64f * u;
        }

        private float ChildLineHeight(string line, float width)
        {
            float avail = Mathf.Max(60f, width - 52f * u);
            float perLine = Mathf.Max(7f, avail / (23f * u));
            int lines = Mathf.Max(1, Mathf.CeilToInt((line != null ? line.Length : 0) / perLine));
            return Mathf.Max(34f * u, lines * 32f * u + 6f * u);
        }

        private void RebuildRows(Dictionary<string, object> d, bool isFarm, string cropId)
        {
            for (int i = content.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(content.GetChild(i).gameObject);
            rowRefs.Clear();
            float contentW = content.sizeDelta.x;
            float y = 0f;
            float baseH = 64f * u;

            if (isFarm && d != null)
            {
                var crops = J.Arr(d, "crops");
                if (crops != null && crops.Count > 0)
                {
                    float gap = 8f * u;
                    float cellW = (contentW - 4f * u - gap * (crops.Count - 1)) / crops.Count;
                    float cellH = 88f * u;
                    for (int i = 0; i < crops.Count; i++)
                    {
                        var cd = crops[i] as Dictionary<string, object>;
                        if (cd == null) continue;
                        string cid = J.Str(cd, "id");
                        bool sel = cid == cropId;
                        RectTransform cr = R5UiKit.Rect(content, "Crop_" + cid);
                        R5UiKit.Place(cr, R5UiKit.TopLeft, R5UiKit.TopLeft, 2f * u + i * (cellW + gap), -(y + 4f * u), cellW, cellH);
                        Image bg = R5UiKit.AddImage(cr, R5Glyphs.SoftRect(1f), sel ? R5Colors.Mint : R5Colors.A(R5Colors.PaperShade, 0.65f), false);
                        bg.type = Image.Type.Sliced;
                        bg.pixelsPerUnitMultiplier = 1f / (0.85f * u);
                        string cap = R5Fmt.Num2(J.Num(cd, "cycle")) + "s · " + R5Fmt.Num2(J.Num(cd, "yield")) + " 货";
                        string useCid = cid;
                        Button b = R5UiKit.MakeButton(cr, () => OnCropClick(useCid), null);
                        TextMeshProUGUI nm = R5UiKit.Text(cr, "Name", J.Str(cd, "name", cid), 26f * u, R5Colors.DeepInk, TextAlignmentOptions.Center, false, true);
                        R5UiKit.Place(nm.rectTransform, R5UiKit.TopCenter, R5UiKit.TopCenter, 0f, -10f * u, cellW - 6f * u, 34f * u);
                        nm.enableWordWrapping = false;
                        nm.enableAutoSizing = true; nm.fontSizeMin = 18f * u; nm.fontSizeMax = 26f * u;
                        TextMeshProUGUI ct = R5UiKit.Text(cr, "Cap", cap, 19f * u, R5Colors.InkSoft, TextAlignmentOptions.Center, false, false);
                        R5UiKit.Place(ct.rectTransform, R5UiKit.TopCenter, R5UiKit.TopCenter, 0f, -46f * u, cellW - 4f * u, 28f * u);
                        ct.enableWordWrapping = false;
                        ct.enableAutoSizing = true; ct.fontSizeMin = 14f * u; ct.fontSizeMax = 19f * u;
                        if (sel)
                        {
                            RectTransform ring = R5UiKit.Rect(cr, "Ring");
                            ring.anchorMin = Vector2.zero; ring.anchorMax = Vector2.one;
                            ring.offsetMin = Vector2.zero; ring.offsetMax = Vector2.zero;
                            Image ringImg = R5UiKit.AddImage(ring, R5UiKit.OutlineRounded, R5Colors.Teal, false);
                            ringImg.type = Image.Type.Sliced;
                            ringImg.pixelsPerUnitMultiplier = 1f / (0.85f * u);
                        }
                    }
                    y += cellH + 10f * u;
                    double nextYield = J.Num(d, "next_yield", -1);
                    double eT = R5Data.Engine != null ? R5Data.Engine.t : 0;
                    string hint = nextYield >= 0
                        ? "改种其它作物将按比例保留成长进度（当前 " + Mathf.RoundToInt(Mathf.Clamp01((float)(1.0 - (nextYield - eT) / Mathf.Max(0.01f, (float)J.Num(d, "cycle")))) * 100f) + "%）"
                        : "当前无生长进度，改种后按新作物周期计时";
                    TextMeshProUGUI ht = R5UiKit.Text(content, "CropHint", hint, 21f * u, R5Colors.InkSoft, TextAlignmentOptions.TopLeft, false, false, true);
                    float hintH = 32f * u;
                    R5UiKit.Place(ht.rectTransform, R5UiKit.TopLeft, R5UiKit.TopLeft, 4f * u, -(y + 2f * u), contentW - 10f * u, hintH);
                    ht.enableWordWrapping = false;
                    ht.enableAutoSizing = true; ht.fontSizeMin = 15f * u; ht.fontSizeMax = 21f * u;
                    y += hintH + 8f * u;
                }
            }

            for (int i = 0; i < specs.Count; i++)
            {
                R5RowSpec s = specs[i];
                var rr = new R5RowRef { spec = s };
                float h = RowHeight(s, contentW);
                RectTransform rowRt = R5UiKit.Rect(content, "Row_" + s.key);
                R5UiKit.Place(rowRt, R5UiKit.TopLeft, R5UiKit.TopLeft, 4f * u, -y, contentW - 8f * u, h);
                if (s.highlight)
                {
                    RectTransform bgRt = R5UiKit.Rect(rowRt, "Bg");
                    bgRt.anchorMin = Vector2.zero; bgRt.anchorMax = Vector2.one;
                    bgRt.offsetMin = new Vector2(0f, 3f * u); bgRt.offsetMax = new Vector2(0f, -3f * u);
                    rr.bg = R5UiKit.AddImage(bgRt, R5Glyphs.SoftRect(1f), R5Colors.Mint, false);
                    rr.bg.type = Image.Type.Sliced;
                    rr.bg.pixelsPerUnitMultiplier = 1f / (0.7f * u);
                }
                float valueRightPad = s.expandable ? 42f * u : 10f * u;
                if (s.expandable)
                {
                    string key = s.key;
                    Button rb = R5UiKit.MakeButton(rowRt, () => ToggleExpand(key), null);
                    RectTransform chevRt = R5UiKit.Rect(rowRt, "Chevron");
                    R5UiKit.Place(chevRt, R5UiKit.CenterRight, R5UiKit.CenterRight, -4f * u, 0f, 32f * u, 32f * u);
                    Image cbg = R5UiKit.AddImage(chevRt, R5Glyphs.Circle(), R5Colors.A(R5Colors.PaperShade, 0.95f), false);
                    RectTransform chRt = R5UiKit.Rect(chevRt, "Glyph");
                    chRt.sizeDelta = new Vector2(20f * u, 20f * u);
                    rr.chevron = R5UiKit.AddImage(chRt, R5Glyphs.Chevron(s.expanded ? 3 : 2), R5Colors.InkSoft, false);
                }
                bool hasBadges = (s.badgeIds != null && s.badgeIds.Count > 0) || (s.statusIcons != null && s.statusIcons.Count > 0);
                float labelW = contentW * (hasBadges ? 0.28f : 0.42f);
                TextMeshProUGUI lab = R5UiKit.Text(rowRt, "Label", s.label, 28f * u, R5Colors.InkSoft, TextAlignmentOptions.Left, false, false);
                R5UiKit.Place(lab.rectTransform, R5UiKit.CenterLeft, R5UiKit.CenterLeft, 12f * u, 0f, labelW, 44f * u);
                lab.enableWordWrapping = false;
                lab.overflowMode = TextOverflowModes.Ellipsis;
                if (hasBadges)
                {
                    float bx = 12f * u + labelW + 2f * u;
                    int shown = 0;
                    if (s.badgeIds != null)
                        foreach (string bid in s.badgeIds)
                        {
                            if (shown >= 3) break;
                            RectTransform brt = R5UiKit.Rect(rowRt, "Badge_" + bid);
                            R5UiKit.Place(brt, R5UiKit.CenterLeft, R5UiKit.CenterLeft, bx, 0f, 30f * u, 30f * u);
                            Image bimg = R5UiKit.AddImage(brt, R5TownArt.ComboBadge(bid), Color.white, false);
                            bimg.preserveAspect = true;
                            bx += 32f * u;
                            shown++;
                        }
                    if (s.statusIcons != null)
                        foreach (string sid in s.statusIcons)
                        {
                            if (shown >= 4) break;
                            if (string.IsNullOrEmpty(sid)) continue;
                            RectTransform brt = R5UiKit.Rect(rowRt, "St_" + sid);
                            R5UiKit.Place(brt, R5UiKit.CenterLeft, R5UiKit.CenterLeft, bx, 0f, 30f * u, 30f * u);
                            Image bimg = R5UiKit.AddImage(brt, R5TownArt.StatusIcon(sid), Color.white, false);
                            bimg.preserveAspect = true;
                            bx += 32f * u;
                            shown++;
                        }
                }
                rr.value = R5UiKit.Text(rowRt, "Value", s.value, 32f * u, s.valueColor, TextAlignmentOptions.Right, true, true);
                R5UiKit.Place(rr.value.rectTransform, R5UiKit.CenterRight, R5UiKit.CenterRight, -valueRightPad, 0f, contentW * (hasBadges ? 0.40f : 0.54f), 48f * u);
                rr.value.enableWordWrapping = false;
                rr.value.enableAutoSizing = true;
                rr.value.fontSizeMin = 19f * u;
                rr.value.fontSizeMax = 32f * u;
                rr.value.overflowMode = TextOverflowModes.Ellipsis;
                // separator
                RectTransform sep = R5UiKit.Rect(rowRt, "Sep");
                R5UiKit.Place(sep, R5UiKit.BottomCenter, R5UiKit.BottomCenter, 0f, 0f, contentW - 20f * u, 1.5f * u);
                R5UiKit.AddImage(sep, null, R5Colors.A(R5Colors.DeepInk, 0.10f), false);
                y += h;

                if (s.expanded && s.childLines.Count > 0)
                {
                    foreach (string line in s.childLines)
                    {
                        float ch = ChildLineHeight(line, contentW);
                        TextMeshProUGUI ct = R5UiKit.Text(content, "Child", line, 24f * u, R5Colors.InkSoft, TextAlignmentOptions.TopLeft, false, false, true);
                        R5UiKit.Place(ct.rectTransform, R5UiKit.TopLeft, R5UiKit.TopLeft, 26f * u, -y, contentW - 44f * u, ch - 2f * u);
                        ct.lineSpacing = 4f;
                        ct.enableAutoSizing = true;
                        ct.fontSizeMin = 17f * u;
                        ct.fontSizeMax = 24f * u;
                        rr.children.Add(ct);
                        y += ch;
                    }
                    y += 4f * u;
                }
                rowRefs.Add(rr);
            }

            if (!string.IsNullOrEmpty(noteText))
            {
                TextMeshProUGUI note = R5UiKit.Text(content, "Note", noteText, 23f * u, R5Colors.InkSoft, TextAlignmentOptions.TopLeft, false, false, true);
                float nh = Mathf.Max(34f * u, note.GetPreferredValues(noteText, contentW - 26f * u, 1000f).y + 6f * u);
                R5UiKit.Place(note.rectTransform, R5UiKit.TopLeft, R5UiKit.TopLeft, 12f * u, -(y + 8f * u), contentW - 24f * u, nh);
                note.lineSpacing = 4f;
                y += nh + 12f * u;
            }

            contentH = y + 8f * u;
            content.sizeDelta = new Vector2(contentW, contentH);
            scroll.contentH = contentH;
            scroll.canvasScale = ui.CanvasScale;
            scroll.ClampAndApply();
        }

        private void UpdateRowValues()
        {
            float contentW = content.sizeDelta.x;
            float y = 0f;
            // estimate farm block height to keep scroll consistent; structure unchanged so just update texts
            if (scroll != null) scroll.canvasScale = ui.CanvasScale;
            for (int i = 0; i < rowRefs.Count && i < specs.Count; i++)
            {
                R5RowRef r = rowRefs[i];
                R5RowSpec s = specs[i];
                if (r.value != null && r.value.text != s.value) r.value.text = s.value;
                if (r.value != null && r.value.color != s.valueColor) r.value.color = s.valueColor;
                if (r.chevron != null)
                {
                    Sprite sp = R5Glyphs.Chevron(s.expanded ? 3 : 2);
                    if (r.chevron.sprite != sp) r.chevron.sprite = sp;
                }
            }
        }

        public string ActionText { get { return actionText != null ? actionText.text : ""; } }
        public string ActionCode { get { return actionCode; } }
        public bool ActionUsable { get { return actionUsable; } }

        public bool TryGetActionCenterSafe(out Vector2 c)
        {
            c = Vector2.zero;
            if (actionRt == null || !actionRt.gameObject.activeInHierarchy || !IsOpen) return false;
            return ui.RectCenterSafe(actionRt, out c);
        }

        // automation accessor: crop cell center in safe-local coords
        public bool TryGetCropCenterSafe(int index, out Vector2 c, out string cropId)
        {
            c = Vector2.zero;
            cropId = null;
            if (content == null) return false;
            int n = 0;
            for (int i = 0; i < content.childCount; i++)
            {
                Transform t = content.GetChild(i);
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
            R5Catalog.AddBounds(outList, "detail.panel", panel, space);
            if (title != null) R5Catalog.AddBounds(outList, "detail.title", title.rectTransform, space);
            if (moveBtn != null) R5Catalog.AddBounds(outList, "detail.move", (RectTransform)moveBtn.transform, space);
            if (demolishBtn != null) R5Catalog.AddBounds(outList, "detail.demolish", (RectTransform)demolishBtn.transform, space);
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
