using System.Collections.Generic;
using EconomyR3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MobileUIR5
{
    public class R5PlacementUi
    {
        public enum Mode { None, Place, Road, Move, Demolish }

        private class Chip
        {
            public RectTransform root;
            public Image bg;
            public TextMeshProUGUI label;
            public Button btn;
            public bool active;
            public float width;
        }

        private R5MobileUI ui;
        private R5PlacementLate lateDriver;
        private RectTransform root;
        private float u;
        private float lastU = -1f;

        // label bubble
        private RectTransform labelRt;
        private Image labelBg, labelTail;
        private TextMeshProUGUI labelName, labelCost, labelSize;
        private Image labelCoin, labelGrid;
        private RectTransform reasonRt;
        private Image reasonBg;
        private TextMeshProUGUI reasonText;
        private float reasonPulse;
        private TextMeshProUGUI labelInfo;
        private string tutorialHint = "";
        private string previewInfoKey = "";
        private string previewInfoCache = "";
        private float lastPreviewAt = -99f;
        private Dictionary<string, object> lastPv;
        private string lastPvScope = "";
        private static readonly Color GoldAccent = new Color(1f, 0.78f, 0.25f, 1f);
        public string PreviewInfoText { get { return previewInfoCache; } }

        // chips
        private RectTransform chipsRt;
        private readonly List<Chip> chips = new List<Chip>();
        private Chip chipContinuous, chipExit, chipRotate, chipVariant, chipHint;

        // cancel/confirm
        private RectTransform cancelRt, confirmRt, rotateRt;
        private CanvasGroup cancelGroup, confirmGroup, rotateGroup;
        private Button cancelBtn, confirmBtn, rotateBtn;
        private RectTransform cancelImgRt, confirmImgRt, rotateImgRt;
        private bool confirmInteractable;

        // road bottom action bar
        private RectTransform roadBarRt;
        private Image roadBarBg;
        private RectTransform roadLenIconRt, roadCostIconRt;
        private TextMeshProUGUI roadLenText, roadCostText, roadReasonText, roadTipText, roadHintText;
        private float roadBarBottom;
        private const float RoadBarW = R123PlacementConfig.RoadBarW;
        private const float RoadBarH = R123PlacementConfig.RoadBarH;
        private const float RoadBarPadR = R123PlacementConfig.RoadBarPadR;
        private const float RoadBarPadL = R123PlacementConfig.RoadBarPadL;

        // modal
        private RectTransform modalRt;
        private CanvasGroup modalGroup;
        private TextMeshProUGUI modalTitle, modalBody;
        private Button modalCancelBtn, modalOkBtn;
        private float modalAnim;

        // state
        private Mode mode = Mode.None;
        private Mode lastMode = Mode.None;
        private bool draggingFinger;
        private Vector2 lastPointer;
        private bool continuousOn;
        private float continuousPulse;
        private string lastLabelKey = "";
        private string labelTextCache = "";
        private string reasonCache = "";
        private bool roadMode;
        private bool roadHasStart;
        private bool roadDragging;
        private R123RoadPhase roadPhase = R123RoadPhase.Start;
        private Vector2Int roadLockedStart;
        private Vector2Int prevRoadCenter = new Vector2Int(int.MinValue, int.MinValue);
        private Vector2Int prevRoadFp = Vector2Int.zero;
        private Vector2Int roadStart;
        private Vector2Int roadEnd;
        private float roadDownGx, roadDownGy;
        private Vector2Int roadDownCell;
        private int roadDragEnd;
        private bool roadDownValid;
        private bool pointerTouch;
        private readonly List<Vector2Int> roadPath = new List<Vector2Int>();
        private readonly List<Vector2Int> roadInvalid = new List<Vector2Int>();
        private string roadReason = "";
        private double roadUnitCost;
        private int roadAffordable;
        private bool roadAllValid;
        private bool roadConnected;
        private bool modalOpen;
        private BuildingInstance demolishTarget;
        private int demolishUid = -1;
        private int demolishRefund;
        private string selectedKey = "";
        private bool prevPreviewValid;
        private Vector2Int prevPreviewCell;
        private string prevOverlayKey = "";
        private bool carrying;
        private bool overlayDirty = true;
        private int lastDemolishCount;
        private BuildingInstance lastCarryInstance;

        public const float FingerOffsetRatio = 0.085f;

        public Mode CurrentMode { get { return mode; } }
        // 道路锁定后禁止拖动地图，避免误触镜头
        public bool MapDragPansCamera
        {
            get
            {
                if (mode == Mode.Place || mode == Mode.Demolish) return true;
                return mode == Mode.Road && !(R123PlacementConfig.RoadTwoPhase && roadPhase == R123RoadPhase.End);
            }
        }
        public bool CapturesRawPointer { get { return mode == Mode.Road && R123PlacementConfig.RoadTwoPhase && roadPhase == R123RoadPhase.End; } }
        public bool MapTapIgnored { get { return mode == Mode.Place || mode == Mode.Road; } }
        public R123RoadPhase RoadPhase { get { return roadPhase; } }
        public Vector2Int RoadLockedStartCell { get { return roadLockedStart; } }
        public void SetTutorialHint(string text) { tutorialHint = text ?? ""; }
        public bool ModalOpen { get { return modalOpen; } }
        public bool Continuous { get { return continuousOn; } }
        public bool Dragging { get { return draggingFinger; } }
        public string LabelText { get { return labelTextCache; } }
        public string ReasonText { get { return reasonCache; } }
        public bool ConfirmInteractable { get { return confirmInteractable; } }
        public bool ConfirmVisible { get { return confirmRt != null && confirmRt.gameObject.activeSelf && root != null && root.gameObject.activeSelf; } }
        public bool CancelVisible { get { return cancelRt != null && cancelRt.gameObject.activeSelf && root != null && root.gameObject.activeSelf; } }
        public int RoadPathCount { get { return roadPath.Count; } }
        public IReadOnlyList<Vector2Int> RoadPathCells { get { return roadPath; } }
        public bool RoadAllCellsValid { get { return roadAllValid && roadAffordable >= roadPath.Count; } }
        public bool RoadHasStart { get { return roadHasStart && roadPhase == R123RoadPhase.End; } }
        public bool RoadDragging { get { return roadDragging; } }
        public bool RoadPathConnected { get { return roadConnected; } }
        public string RoadHintText { get { return roadHintText != null ? roadHintText.text : ""; } }
        public string RoadTipText { get { return roadTipText != null && roadTipText.gameObject.activeSelf ? roadTipText.text : ""; } }
        public string RoadReasonText { get { return roadReasonText != null && roadReasonText.gameObject.activeSelf ? roadReasonText.text : ""; } }
        public Vector2Int RoadStartCell { get { return roadStart; } }
        public Vector2Int RoadEndCell { get { return roadEnd; } }
        public double RoadPrice { get; private set; }
        public int RemainingAffordable { get; private set; }
        public bool IsVisible { get { return root != null && root.gameObject.activeInHierarchy; } }
        public int DemolishUid { get { return demolishUid; } }
        public int DemolishRefund { get { return demolishRefund; } }
        public RectTransform CancelRect { get { return cancelRt; } }
        public RectTransform ConfirmRect { get { return confirmRt; } }
        public RectTransform RotateRect { get { return rotateRt; } }
        public bool RotateVisible { get { return rotateRt != null && rotateRt.gameObject.activeSelf && root != null && root.gameObject.activeSelf; } }

        public R5PlacementUi(R5MobileUI owner)
        {
            ui = owner;
        }

        private void EnsureRoot()
        {
            if (root != null) return;
            root = R5UiKit.Stretch(ui.hudLayer, "R5Placement");
            root.gameObject.SetActive(false);
            if (lateDriver == null)
            {
                var go = new GameObject("[R5PlacementLate]");
                go.transform.SetParent(ui.root != null ? ui.root : root, false);
                lateDriver = go.AddComponent<R5PlacementLate>();
                lateDriver.owner = this;
            }
        }

        // 相机最终位置确定后同步吸附格/虚影/选框/锚点，消除一帧滞后
        internal void LateTick()
        {
            if (root == null || !root.gameObject.activeInHierarchy) return;
            if (!ui.HudVisible || ui.dayIntro.Visible) return;
            if ((mode == Mode.None && !modalOpen) || ui.bm == null) return;
            UpdateCenterPlacement();
            if (mode == Mode.Road && roadPath.Count > 0) RecomputeRoadPath();
            RefreshChips();
            RefreshActionButtons(0f);
            RefreshLabelAndReasons(0f);
            UpdateOverlayIfNeeded();
        }

        private static string CameraKey()
        {
            Camera cam = Camera.main;
            if (cam == null) return "nc";
            Vector3 p = cam.transform.position;
            return Mathf.RoundToInt(p.x * 1000f) + "," + Mathf.RoundToInt(p.y * 1000f) + ","
                + Mathf.RoundToInt(cam.orthographicSize * 1000f) + "," + Screen.width + "x" + Screen.height;
        }

        public void Layout(R5Metrics m)
        {
            EnsureRoot();
            u = m.u;
            lastU = u;
            for (int i = root.childCount - 1; i >= 0; i--)
            {
                Transform ch = root.GetChild(i);
                if (ch.name == "[R5PlacementLate]") continue;
                Object.Destroy(ch.gameObject);
            }
            chips.Clear();
            prevOverlayKey = "";

            // chips row under top HUD
            chipsRt = R5UiKit.Rect(root, "Chips");
            R5UiKit.Place(chipsRt, R5UiKit.TopCenter, R5UiKit.TopCenter, 0f, -(Mathf.Max(0.014f * m.H, 12f * u) + 108f * u + 20f * u), 900f * u, 60f * u);
            chipHint = MakeChip("hint", R5Colors.Paper, null, null);
            chipContinuous = MakeChip("continuous", R5Colors.Teal, () => { continuousOn = !continuousOn; AudioManager.PlaySfx("ui_click", 0.55f); }, "ui_click");
            chipExit = MakeChip("exit", R5Colors.Coral, () => CancelToCatalog(), "ui_click", 0.6f);
            chipRotate = MakeChip("rotate", R5Colors.Paper, () => { if (ui.bm != null) ui.bm.ExternalRotatePreview(); AudioManager.PlaySfx("ui_click", 0.55f); }, null);
            chipVariant = MakeChip("variant", R5Colors.Paper, () => { if (ui.bm != null) ui.bm.ExternalVariantPreview(); AudioManager.PlaySfx("ui_click", 0.55f); }, null);

            // label bubble
            labelRt = R5UiKit.Rect(root, "PlaceLabel");
            R5UiKit.Place(labelRt, R5UiKit.BottomLeft, R5UiKit.BottomLeft, 0f, 0f, 440f * u, 104f * u);
            labelBg = R5UiKit.Sliced(labelRt, "placement", 0.8f * u, Color.white, false);
            Sprite tailSp = R5Sprites.Get("placement_tail");
            if (tailSp != null)
            {
                RectTransform trt = R5UiKit.Rect(labelRt, "Tail");
                R5UiKit.Place(trt, R5UiKit.BottomCenter, R5UiKit.BottomCenter, 0f, 2f * u, 60f * 0.8f * u, 51f * 0.8f * u);
                labelTail = R5UiKit.AddImage(trt, tailSp, Color.white, false);
            }
            labelName = R5UiKit.Text(labelRt, "Name", "", 34f * u, R5Colors.DeepInk, TextAlignmentOptions.Left, true, true);
            labelName.enableWordWrapping = false;
            labelName.enableAutoSizing = true;
            labelName.fontSizeMin = 22f * u;
            labelName.fontSizeMax = 34f * u;
            labelCoin = R5UiKit.IconNamed(R5UiKit.Rect(labelRt, "Coin"), "coins", 30f * u, null);
            labelCost = R5UiKit.Text(labelRt, "Cost", "", 34f * u, R5Colors.DeepInk, TextAlignmentOptions.Left, true, true);
            labelCost.enableWordWrapping = false;
            labelCost.enableAutoSizing = true;
            labelCost.fontSizeMin = 22f * u;
            labelCost.fontSizeMax = 34f * u;
            labelGrid = R5UiKit.AddImage(R5UiKit.Rect(labelRt, "GridGlyph"), R5Glyphs.DiamondGrid(), R5Colors.DeepInk, false);
            labelSize = R5UiKit.Text(labelRt, "Size", "", 28f * u, R5Colors.InkSoft, TextAlignmentOptions.Left, false, false);
            labelSize.enableWordWrapping = false;
            // 预览收益并入同一张卡片第二行，不再单独放会截断的小气泡
            labelInfo = R5UiKit.Text(labelRt, "Info", "", 23f * u, R5Colors.InkSoft, TextAlignmentOptions.TopLeft, false, false, true);
            labelInfo.enableWordWrapping = true;
            labelInfo.overflowMode = TextOverflowModes.Overflow;
            labelInfo.enableAutoSizing = false;
            labelInfo.gameObject.SetActive(false);
            labelRt.gameObject.SetActive(false);

            // reason chip
            reasonRt = R5UiKit.Rect(root, "ReasonChip");
            R5UiKit.Place(reasonRt, R5UiKit.BottomLeft, R5UiKit.BottomLeft, 0f, 0f, 240f * u, 52f * u);
            reasonBg = R5UiKit.AddImage(reasonRt, R5Glyphs.SoftRect(1f), R5Colors.Coral, false);
            reasonBg.type = Image.Type.Sliced;
            reasonBg.pixelsPerUnitMultiplier = 1f / (0.9f * u);
            reasonText = R5UiKit.Text(reasonRt, "Text", "", 26f * u, Color.white, TextAlignmentOptions.Center, false, true);
            reasonText.rectTransform.anchorMin = Vector2.zero; reasonText.rectTransform.anchorMax = Vector2.one;
            reasonText.rectTransform.offsetMin = new Vector2(14f * u, 0f); reasonText.rectTransform.offsetMax = new Vector2(-14f * u, 0f);
            reasonText.enableWordWrapping = false;
            reasonText.enableAutoSizing = true;
            reasonText.fontSizeMin = 18f * u;
            reasonText.fontSizeMax = 26f * u;
            reasonRt.gameObject.SetActive(false);

            // road bottom action bar
            BuildRoadBar(m);

            // cancel / confirm circles
            cancelRt = MakeActionCircle("Cancel", "cancel", () => OnCancelClick(), out cancelImgRt);
            cancelGroup = cancelRt.GetComponent<CanvasGroup>();
            cancelBtn = cancelRt.GetComponent<Button>();
            confirmRt = MakeActionCircle("Confirm", "confirm", () => OnConfirmClick(), out confirmImgRt);
            confirmGroup = confirmRt.GetComponent<CanvasGroup>();
            confirmBtn = confirmRt.GetComponent<Button>();
            rotateRt = MakeRotateButton(R123PlacementConfig.RotateButtonRadius * 2f, out rotateImgRt);
            rotateGroup = rotateRt.GetComponent<CanvasGroup>();
            rotateBtn = rotateRt.GetComponent<Button>();

            // demolish modal
            modalRt = R5UiKit.Stretch(root, "DemolishModal");
            Image dim = modalRt.gameObject.AddComponent<Image>();
            dim.color = new Color(0.04f, 0.08f, 0.2f, 0.5f);
            dim.raycastTarget = true;
            modalGroup = R5UiKit.Group(modalRt);
            modalGroup.alpha = 0f;
            modalGroup.blocksRaycasts = false;
            modalRt.gameObject.SetActive(false);
            if (modalOpen)
            {
                BuildingInstance mt = demolishTarget; int mu = demolishUid; int mr = demolishRefund;
                modalOpen = false;
                OpenDemolishModal(mt, mu, mr);
                modalAnim = 1f; modalGroup.alpha = 1f; modalGroup.blocksRaycasts = true;
            }

            prevOverlayKey = "";
            selectedKey = "";
            lastLabelKey = "";
            previewInfoKey = "";
            previewInfoCache = "";
            lastPreviewAt = -99f;
            lastPv = null;
            lastPvScope = "";
            RefreshChips();
        }

        private Chip MakeChip(string name, Color bgColor, System.Action onClick, string sfx, float sfxVol = 0.7f, bool interactive = true)
        {
            var c = new Chip();
            c.root = R5UiKit.Rect(chipsRt, "Chip_" + name);
            R5UiKit.Place(c.root, R5UiKit.CenterLeft, R5UiKit.CenterLeft, 0f, 0f, 120f * u, 56f * u);
            c.bg = R5UiKit.AddImage(c.root, R5Glyphs.SoftRect(1f), bgColor, false);
            c.bg.type = Image.Type.Sliced;
            c.bg.pixelsPerUnitMultiplier = 1f / (0.85f * u);
            c.label = R5UiKit.Text(c.root, "Label", "", 25f * u, bgColor == R5Colors.Coral ? Color.white : R5Colors.DeepInk, TextAlignmentOptions.Center, false, true);
            c.label.rectTransform.anchorMin = Vector2.zero; c.label.rectTransform.anchorMax = Vector2.one;
            c.label.rectTransform.offsetMin = new Vector2(16f * u, 0f); c.label.rectTransform.offsetMax = new Vector2(-16f * u, 0f);
            c.label.enableWordWrapping = false;
            c.label.enableAutoSizing = true;
            c.label.fontSizeMin = 18f * u;
            c.label.fontSizeMax = 25f * u;
            if (onClick != null)
            {
                c.btn = R5UiKit.MakeButton(c.root, onClick, sfx, sfxVol);
                c.btn.targetGraphic = c.bg;
            }
            c.root.gameObject.SetActive(false);
            chips.Add(c);
            return c;
        }

        private RectTransform MakeActionCircle(string name, string spriteName, System.Action onClick, out RectTransform imgRt)
        {
            RectTransform hitRt = R5UiKit.Rect(root, name);
            // 小圆面 + 大热区：看起来不挡场景，手指也点得到
            float hit = R123PlacementConfig.ActionHitDiameter * u;
            hitRt.sizeDelta = new Vector2(hit, hit);
            Button b = R5UiKit.MakeButton(hitRt, onClick, "ui_click", 0.6f);
            RectTransform vis = R5UiKit.Stretch(hitRt, "Visual");
            imgRt = R5UiKit.Rect(vis, "Image");
            float visPx = R123PlacementConfig.ActionVisualDiameter * u;
            imgRt.sizeDelta = new Vector2(visPx, visPx);
            Image img = R5UiKit.AddImage(imgRt, R5Sprites.Get(spriteName), Color.white, false);
            img.preserveAspect = true;
            R5PressFx fx = hitRt.gameObject.AddComponent<R5PressFx>();
            fx.visual = vis;
            fx.button = b;
            fx.pressScale = 0.94f;
            R5UiKit.Group(hitRt).blocksRaycasts = true;
            hitRt.gameObject.SetActive(false);
            return hitRt;
        }

        private RectTransform MakeRotateButton(float visualPx, out RectTransform imgRt)
        {
            RectTransform hitRt = R5UiKit.Rect(root, "Rotate");
            float hit = visualPx * u;
            hitRt.sizeDelta = new Vector2(hit, hit);
            Button b = R5UiKit.MakeButton(hitRt, () => RotatePreview(), "ui_click", 0.6f);
            RectTransform vis = R5UiKit.Stretch(hitRt, "Visual");
            imgRt = R5UiKit.Rect(vis, "Image");
            imgRt.sizeDelta = new Vector2(hit, hit);
            Sprite sp = R5Sprites.Get("primary");
            Image img = R5UiKit.AddImage(imgRt, sp != null ? sp : R5Glyphs.SoftRect(1f), sp != null ? Color.white : R5Colors.Paper, false);
            if (sp == null) { img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = 1f / (0.85f * u); }
            img.preserveAspect = sp != null;
            TextMeshProUGUI t = R5UiKit.Text(hitRt, "Label", "转", 28f * u, R5Colors.DeepInk, TextAlignmentOptions.Center, true, true);
            t.rectTransform.anchorMin = Vector2.zero; t.rectTransform.anchorMax = Vector2.one;
            t.rectTransform.offsetMin = Vector2.zero; t.rectTransform.offsetMax = Vector2.zero;
            R5PressFx fx = hitRt.gameObject.AddComponent<R5PressFx>();
            fx.visual = vis;
            fx.button = b;
            fx.pressScale = 0.94f;
            R5UiKit.Group(hitRt).blocksRaycasts = true;
            hitRt.gameObject.SetActive(false);
            return hitRt;
        }

        public void RotatePreview()
        {
            if (mode != Mode.Place || ui.bm == null || !ui.bm.CanRotateSelected) return;
            ui.bm.ExternalRotatePreview();
            AudioManager.PlaySfx("ui_click", 0.55f);
            overlayDirty = true;
        }

        private void BuildRoadBar(R5Metrics m)
        {
            roadBarBottom = Mathf.Max(R123PlacementConfig.RoadBarBottomRatio * m.H, R123PlacementConfig.RoadBarBottomMin * u);
            roadBarRt = R5UiKit.Rect(root, "RoadBar");
            R5UiKit.Place(roadBarRt, R5UiKit.BottomCenter, R5UiKit.BottomCenter, 0f, roadBarBottom, RoadBarW * u, RoadBarH * u);
            // 纸面背景同时拦截点击，避免点操作栏落到下方网格
            roadBarBg = R5UiKit.Sliced(roadBarRt, "placement", 0.8f * u, Color.white, true);
            float contentW = (RoadBarW - RoadBarPadR - RoadBarPadL) * u;

            roadHintText = R5UiKit.Text(roadBarRt, "Hint", R123PlacementConfig.RoadStartHint, 24f * u, R5Colors.InkSoft, TextAlignmentOptions.Left, false, false);
            roadHintText.enableWordWrapping = false;
            roadHintText.enableAutoSizing = true;
            roadHintText.fontSizeMin = 20f * u;
            roadHintText.fontSizeMax = 24f * u;
            R5UiKit.Place(roadHintText.rectTransform, R5UiKit.CenterLeft, R5UiKit.CenterLeft, RoadBarPadL * u, 0f, contentW, 40f * u);

            roadLenIconRt = R5UiKit.Rect(roadBarRt, "LenIcon");
            R5UiKit.AddImage(roadLenIconRt, R5Glyphs.DiamondGrid(), R5Colors.DeepInk, false);
            roadLenText = R5UiKit.Text(roadBarRt, "Len", "", 26f * u, R5Colors.DeepInk, TextAlignmentOptions.Left, false, true);
            roadLenText.enableWordWrapping = false;

            roadCostIconRt = R5UiKit.Rect(roadBarRt, "CostIcon");
            Image coin = R5UiKit.IconNamed(roadCostIconRt, "coins", 30f * u, null);
            coin.preserveAspect = true;
            roadCostText = R5UiKit.Text(roadBarRt, "Cost", "", 26f * u, R5Colors.DeepInk, TextAlignmentOptions.Left, false, true);
            roadCostText.enableWordWrapping = false;

            roadTipText = R5UiKit.Text(roadBarRt, "Tip", "", 22f * u, R5Colors.InkSoft, TextAlignmentOptions.Left, false, false);
            roadTipText.enableWordWrapping = false;
            roadTipText.enableAutoSizing = true;
            roadTipText.fontSizeMin = 18f * u;
            roadTipText.fontSizeMax = 22f * u;
            R5UiKit.Place(roadTipText.rectTransform, R5UiKit.CenterLeft, R5UiKit.CenterLeft, RoadBarPadL * u, 0f, contentW, 40f * u);

            roadReasonText = R5UiKit.Text(roadBarRt, "Reason", "", 22f * u, R5Colors.Coral, TextAlignmentOptions.Left, false, true);
            roadReasonText.enableWordWrapping = false;
            roadReasonText.enableAutoSizing = true;
            roadReasonText.fontSizeMin = 18f * u;
            roadReasonText.fontSizeMax = 22f * u;
            R5UiKit.Place(roadReasonText.rectTransform, R5UiKit.CenterLeft, R5UiKit.CenterLeft, RoadBarPadL * u, 0f, contentW, 40f * u);

            roadBarRt.gameObject.SetActive(false);
        }

        public RectTransform RoadBarRect { get { return roadBarRt; } }

        public bool RoadBarVisible { get { return roadBarRt != null && roadBarRt.gameObject.activeSelf && root != null && root.gameObject.activeSelf; } }

        public RectTransform CancelVisualRect { get { return cancelImgRt; } }
        public RectTransform ConfirmVisualRect { get { return confirmImgRt; } }

        private static void SetActiveSafe(GameObject go, bool on)
        {
            if (go != null && go.activeSelf != on) go.SetActive(on);
        }

        private void RefreshRoadBar()
        {
            if (roadBarRt == null) return;
            float contentW = (RoadBarW - RoadBarPadL - RoadBarPadR) * u;
            bool startPhase = R123PlacementConfig.RoadTwoPhase && roadPhase == R123RoadPhase.Start;
            if (startPhase)
            {
                bool bad = roadPath.Count > 0 && (!roadAllValid || roadAffordable < roadPath.Count);
                string startReason = bad ? (string.IsNullOrEmpty(roadReason) ? "无法铺路" : roadReason) : "";
                string ht = bad ? startReason : R123PlacementConfig.RoadStartHint;
                SetActiveSafe(roadHintText.gameObject, true);
                SetActiveSafe(roadLenIconRt.gameObject, false);
                SetActiveSafe(roadLenText.gameObject, false);
                SetActiveSafe(roadCostIconRt.gameObject, false);
                SetActiveSafe(roadCostText.gameObject, false);
                SetActiveSafe(roadTipText.gameObject, false);
                SetActiveSafe(roadReasonText.gameObject, false);
                if (roadHintText.text != ht) roadHintText.text = ht;
                roadHintText.color = bad ? R5Colors.Coral : R5Colors.InkSoft;
                R5UiKit.Place(roadHintText.rectTransform, R5UiKit.CenterLeft, R5UiKit.CenterLeft, RoadBarPadL * u, 0f, contentW, 40f * u);
                labelTextCache = "";
                reasonCache = startReason;
                return;
            }
            bool has = roadHasStart && roadPath.Count > 0;
            bool invalid = has && (!roadAllValid || roadAffordable < roadPath.Count);
            string reason = invalid ? (roadReason ?? "") : "";
            SetActiveSafe(roadHintText.gameObject, !has);
            SetActiveSafe(roadLenIconRt.gameObject, has);
            SetActiveSafe(roadLenText.gameObject, has);
            SetActiveSafe(roadCostIconRt.gameObject, has);
            SetActiveSafe(roadCostText.gameObject, has);
            SetActiveSafe(roadTipText.gameObject, has && !invalid);
            SetActiveSafe(roadReasonText.gameObject, has && invalid);
            if (!has)
            {
                if (roadHintText.text != R123PlacementConfig.RoadLockHint) roadHintText.text = R123PlacementConfig.RoadLockHint;
                roadHintText.color = R5Colors.InkSoft;
                labelTextCache = "";
                reasonCache = "";
                return;
            }
            // 单行紧凑：长度 / 总费用 / 原因或提示
            float x = RoadBarPadL * u;
            string lenStr = "长度 " + roadPath.Count + " 格";
            if (roadLenText.text != lenStr) roadLenText.text = lenStr;
            R5UiKit.Place(roadLenIconRt, R5UiKit.CenterLeft, R5UiKit.CenterLeft, x, 0f, 26f * u, 26f * u);
            x += 32f * u;
            float lenW = roadLenText.GetPreferredValues(lenStr).x + 4f * u;
            R5UiKit.Place(roadLenText.rectTransform, R5UiKit.CenterLeft, R5UiKit.CenterLeft, x, 0f, lenW, 40f * u);
            x += lenW + 24f * u;
            string costStr = "总费用 " + R5Fmt.Num(RoadPrice);
            if (roadCostText.text != costStr) roadCostText.text = costStr;
            float coinW = roadCostIconRt.sizeDelta.x;
            R5UiKit.Place(roadCostIconRt, R5UiKit.CenterLeft, R5UiKit.CenterLeft, x, 0f, coinW, 30f * u);
            x += coinW + 4f * u;
            float costW = roadCostText.GetPreferredValues(costStr).x + 4f * u;
            R5UiKit.Place(roadCostText.rectTransform, R5UiKit.CenterLeft, R5UiKit.CenterLeft, x, 0f, costW, 40f * u);
            roadCostText.color = invalid ? R5Colors.Coral : R5Colors.DeepInk;
            x += costW + 20f * u;
            float tailW = Mathf.Max(60f * u, (RoadBarW - RoadBarPadR) * u - x);
            if (roadReasonText.gameObject.activeSelf)
            {
                if (roadReasonText.text != reason) roadReasonText.text = string.IsNullOrEmpty(reason) ? "无法铺路" : reason;
                R5UiKit.Place(roadReasonText.rectTransform, R5UiKit.CenterLeft, R5UiKit.CenterLeft, x, 0f, tailW, 40f * u);
                float pulse = reasonPulse > 0f ? 1f + 0.06f * Mathf.Sin((0.3f - reasonPulse) / 0.3f * Mathf.PI * 3f) : 1f;
                roadReasonText.rectTransform.localScale = new Vector3(pulse, pulse, 1f);
            }
            else if (roadTipText.gameObject.activeSelf)
            {
                string tip = R5Data.R3
                    ? (roadConnected ? "已接入喷泉路网" : "点 ✓ 铺路")
                    : "点 ✓ 铺路";
                if (roadTipText.text != tip) roadTipText.text = tip;
                roadTipText.color = R5Data.R3 && !roadConnected ? R5Colors.Amber : R5Colors.InkSoft;
                R5UiKit.Place(roadTipText.rectTransform, R5UiKit.CenterLeft, R5UiKit.CenterLeft, x, 0f, tailW, 40f * u);
            }
            labelTextCache = "道路 " + R5Fmt.Num(RoadPrice) + " " + roadPath.Count + " 格";
            reasonCache = invalid ? reason : "";
        }

        // ============ router entry points

        public bool AcceptsMapPointer()
        {
            return mode != Mode.None && !modalOpen;
        }

        public bool TryGetRoadStartSafeRect(out Rect r)
        {
            r = new Rect();
            GridSystem grid = ui.Grid;
            BuildingData data = ui.bm != null ? ui.bm.SelectedBuilding : null;
            if (grid == null || data == null || roadPath.Count == 0) return false;
            Vector2Int cell = roadPhase == R123RoadPhase.End ? roadLockedStart : roadStart;
            int w = Mathf.Max(1, data.width), h = Mathf.Max(1, data.height);
            Vector3 p0 = grid.GetWorldPosition(cell.x, cell.y);
            Vector3 ex = grid.GetWorldPosition(cell.x + 1, cell.y) - p0;
            Vector3 ey = grid.GetWorldPosition(cell.x, cell.y + 1) - p0;
            Vector3 c0 = p0, c1 = p0 + ex * w, c2 = p0 + ex * w + ey * h, c3 = p0 + ey * h;
            Vector2 l0, l1, l2, l3;
            if (!WorldToSafe(c0, out l0) || !WorldToSafe(c1, out l1) || !WorldToSafe(c2, out l2) || !WorldToSafe(c3, out l3)) return false;
            float minX = Mathf.Min(Mathf.Min(l0.x, l1.x), Mathf.Min(l2.x, l3.x));
            float maxX = Mathf.Max(Mathf.Max(l0.x, l1.x), Mathf.Max(l2.x, l3.x));
            float minY = Mathf.Min(Mathf.Min(l0.y, l1.y), Mathf.Min(l2.y, l3.y));
            float maxY = Mathf.Max(Mathf.Max(l0.y, l1.y), Mathf.Max(l2.y, l3.y));
            r = Rect.MinMaxRect(minX, minY, maxX, maxY);
            return true;
        }

        // 起点占地屏幕矩形（像素），供输入注入定位
        public bool TryGetRoadStartScreenRect(out Rect r)
        {
            r = new Rect();
            Rect safe;
            if (!TryGetRoadStartSafeRect(out safe)) return false;
            Vector2 a = ui.SafeToScreen(new Vector2(safe.xMin, safe.yMin));
            Vector2 b = ui.SafeToScreen(new Vector2(safe.xMax, safe.yMax));
            r = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
            return true;
        }

        public void OnMapDown(Vector2 screenPos)
        {
            lastPointer = screenPos;
            pointerTouch = ui.PointerIsTouch;
            if (mode == Mode.Road && CapturesRawPointer)
            {
                draggingFinger = true;
                roadDragging = false;
                Vector2 safe;
                Rect rr;
                if (!ui.ScreenToSafe(screenPos, out safe) || !TryGetRoadStartSafeRect(out rr)) return;
                float pad = R123PlacementConfig.RoadStartHitPad * u;
                rr.xMin -= pad; rr.xMax += pad; rr.yMin -= pad; rr.yMax += pad;
                // 空白处按下不拖终点也不动镜头
                if (!rr.Contains(safe)) return;
                GridSystem grid = ui.Grid;
                Camera cam = Camera.main;
                Vector3 ground;
                if (grid == null || cam == null || !GroundPicker.TryScreenToGround(cam, screenPos, out ground)) return;
                grid.WorldToCellUnits(ground, out roadDownGx, out roadDownGy);
                roadDragging = true;
                roadEnd = roadStart;
                BuildRoadPath();
                prevOverlayKey = "";
                overlayDirty = true;
            }
            else if (mode == Mode.Place || mode == Mode.Road)
            {
                draggingFinger = true;
            }
            else if (mode == Mode.Move)
            {
                draggingFinger = true;
                if (!carrying)
                {
                    if (ui.bm != null)
                    {
                        BuildingInstance hit = ui.bm.PickBuildingAtScreen(screenPos);
                        if (hit != null)
                        {
                            if (ui.bm.ExternalBeginCarry(hit, screenPos))
                            {
                                carrying = true;
                                lastCarryInstance = hit;
                                UpdateMovePreview(screenPos);
                            }
                        }
                    }
                }
                else
                {
                    UpdateMovePreview(screenPos);
                }
            }
        }

        public void OnMapDrag(Vector2 screenPos, Vector2 delta)
        {
            lastPointer = screenPos;
            if (mode == Mode.Road && CapturesRawPointer)
            {
                if (roadDragging) UpdateRoadDragEndpoint(screenPos);
                return;
            }
            if (mode == Mode.Place || mode == Mode.Road)
            {
                return;
            }
            else if (mode == Mode.Move && carrying)
            {
                UpdateMovePreview(screenPos);
            }
        }

        private void UpdateRoadDragEndpoint(Vector2 screenPos)
        {
            BuildingData data = ui.bm != null ? ui.bm.SelectedBuilding : null;
            GridSystem grid = ui.Grid;
            Camera cam = Camera.main;
            if (data == null || grid == null || cam == null) return;
            Vector3 ground;
            if (!GroundPicker.TryScreenToGround(cam, screenPos, out ground)) return;
            grid.WorldToCellUnits(ground, out float gx, out float gy);
            int w = Mathf.Max(1, data.width), h = Mathf.Max(1, data.height);
            Vector2Int start = roadLockedStart;
            float dx = gx - roadDownGx, dy = gy - roadDownGy;
            // 只取主轴，整条路沿一条网格轴直线延伸
            bool horizontal = Mathf.Abs(dx) >= Mathf.Abs(dy);
            Vector2Int endCell;
            if (horizontal)
            {
                int steps = Mathf.RoundToInt(dx / w);
                steps = Mathf.Clamp(steps, -(start.x / w), (grid.width - (start.x + w)) / w);
                endCell = new Vector2Int(start.x + steps * w, start.y);
            }
            else
            {
                int steps = Mathf.RoundToInt(dy / h);
                steps = Mathf.Clamp(steps, -(start.y / h), (grid.height - (start.y + h)) / h);
                endCell = new Vector2Int(start.x, start.y + steps * h);
            }
            if (endCell == roadEnd) return;
            roadEnd = endCell;
            BuildRoadPath();
            prevOverlayKey = "";
            overlayDirty = true;
        }

        public void OnMapUp(Vector2 screenPos)
        {
            lastPointer = screenPos;
            draggingFinger = false;
            if (mode == Mode.Road && CapturesRawPointer)
            {
                if (roadDragging)
                {
                    roadDragging = false;
                    overlayDirty = true;
                }
                return;
            }
            if (mode == Mode.Place || mode == Mode.Road)
            {
                overlayDirty = true;
            }
            else if (mode == Mode.Move && carrying)
            {
                UpdateMovePreview(screenPos);
            }
        }

        public void OnMapTap(Vector2 screenPos)
        {
            lastPointer = screenPos;
            pointerTouch = ui.PointerIsTouch;
            if (mode == Mode.Place || mode == Mode.Road)
            {
                draggingFinger = false;
                return;
            }
            else if (mode == Mode.Move)
            {
                draggingFinger = false;
                if (!carrying && ui.bm != null)
                {
                    BuildingInstance hit = ui.bm.PickBuildingAtScreen(screenPos);
                    if (hit != null && ui.bm.ExternalBeginCarry(hit, screenPos))
                    {
                        carrying = true;
                        lastCarryInstance = hit;
                        UpdateMovePreview(screenPos);
                    }
                }
            }
            else if (mode == Mode.Demolish)
            {
                HandleDemolishTap(screenPos);
            }
        }

        // ============ helpers

        private bool GroundCell(Vector2 screenPos, out Vector2Int cell)
        {
            cell = Vector2Int.zero;
            GridSystem grid = ui.Grid;
            Camera cam = Camera.main;
            if (grid == null || cam == null) return false;
            Vector3 ground;
            if (!GroundPicker.TryScreenToGround(cam, screenPos, out ground)) return false;
            grid.GetXY(ground, out int x, out int y);
            cell = new Vector2Int(x, y);
            return true;
        }

        private Vector2 PlacePointer(Vector2 finger, bool dragging)
        {
            // 鼠标不加偏移；触摸拖动保留防遮挡偏移；触摸轻点按指尖精调
            if (pointerTouch && dragging) return new Vector2(finger.x, finger.y + FingerOffsetRatio * Screen.height);
            return finger;
        }

        private void UpdateCenterPlacement()
        {
            if (ui.bm == null || ui.bm.SelectedBuilding == null) return;
            Vector2 center = ui.SafeViewportCenterScreen();
            if (mode == Mode.Place)
            {
                ui.bm.UpdateCenterPreviewFromViewport(center);
                overlayDirty = true;
                return;
            }
            if (mode != Mode.Road) return;
            Vector2Int fp = ui.bm.PreviewFootprint;
            bool endPhase = R123PlacementConfig.RoadTwoPhase && roadPhase == R123RoadPhase.End;
            if (!endPhase)
            {
                Vector2Int cell;
                if (!ui.bm.TryGetCenterPlacementCell(center, out cell)) return;
                if (cell != prevRoadCenter || fp != prevRoadFp)
                {
                    prevRoadCenter = cell;
                    prevRoadFp = fp;
                    roadStart = cell;
                    roadEnd = cell;
                    BuildRoadPath();
                    overlayDirty = true;
                    prevOverlayKey = "";
                }
                ui.bm.UpdateCenterPreviewFromViewport(center);
                return;
            }
            // 锁定后终点由起点拖出：虚影固定贴在终点格，不再读屏幕中心
            ui.bm.ExternalSetPreviewAt(FootprintCenterScreen(roadEnd, fp));
        }

        private Vector2 FootprintCenterScreen(Vector2Int cell, Vector2Int fp)
        {
            GridSystem grid = ui.Grid;
            Camera cam = Camera.main;
            if (grid == null || cam == null) return ui.SafeViewportCenterScreen();
            Vector3 p0 = grid.GetWorldPosition(cell.x, cell.y);
            Vector3 ex = grid.GetWorldPosition(cell.x + 1, cell.y) - p0;
            Vector3 ey = grid.GetWorldPosition(cell.x, cell.y + 1) - p0;
            Vector3 sp = cam.WorldToScreenPoint(p0 + ex * (fp.x * 0.5f) + ey * (fp.y * 0.5f));
            return new Vector2(sp.x, sp.y);
        }

        private void BuildRoadPath()
        {
            BuildingData data = ui.bm != null ? ui.bm.SelectedBuilding : null;
            if (data == null) return;
            int w = Mathf.Max(1, data.width), h = Mathf.Max(1, data.height);
            if (roadPhase == R123RoadPhase.Start || !R123PlacementConfig.RoadTwoPhase)
            {
                roadPath.Clear();
                roadPath.Add(roadStart);
            }
            else
            {
                BuildManager.ComputeRoadPathStraight(roadStart, roadEnd, w, h, roadPath);
            }
            RecomputeRoadPath();
        }

        private void RecomputeRoadPath()
        {
            roadInvalid.Clear();
            roadReason = "";
            roadAllValid = true;
            roadConnected = false;
            RoadPrice = 0;
            roadAffordable = 0;
            BuildingData data = ui.bm != null ? ui.bm.SelectedBuilding : null;
            if (data == null || roadPath.Count == 0) return;
            double cost = R5Data.UnitCost(data);
            roadUnitCost = cost;
            double funds = R5Data.Funds();
            EconomyR3Runtime rt = EconomyR3Runtime.Instance;
            bool r3 = R5Data.R3 && rt != null;
            string bid = r3 ? rt.BaseId(data) : null;
            double running = 0;
            for (int i = 0; i < roadPath.Count; i++)
            {
                Vector2Int c = roadPath[i];
                bool ok = true;
                string why = null;
                if (r3)
                {
                    if (!rt.engine.CanPlace(bid, c.x, c.y)) { ok = false; why = rt.DenyReason(data, c.x, c.y); }
                    else if (!FreeBuildMode.Active && funds + 1e-6 < running + cost) { ok = false; why = "现金不足"; }
                }
                else
                {
                    GridSystem g = ui.Grid;
                    if (g == null || c.x < 0 || c.y < 0 || c.x + data.width > g.width || c.y + data.height > g.height)
                    { ok = false; why = "这里无法铺路"; }
                    else if (FountainZone.HitsInterior(c.x, c.y, data.width, data.height))
                    { ok = false; why = FountainZone.DenyReason; }
                    else if (!g.CanBuildArea(c.x, c.y, data.width, data.height))
                    { ok = false; why = "这里无法铺路"; }
                    else if (!FreeBuildMode.Active && GameManager.Instance != null && GameManager.Instance.money < running + cost)
                    { ok = false; why = "现金不足"; }
                }
                if (ok)
                {
                    running += cost;
                    roadAffordable++;
                    RoadPrice += cost;
                }
                else
                {
                    roadAllValid = false;
                    roadInvalid.Add(c);
                    if (string.IsNullOrEmpty(roadReason)) roadReason = why ?? "无法铺路";
                }
            }
            // 整段价格：包含非法格（按整段计），便于玩家看到总额
            RoadPrice = roadPath.Count * cost;
            if (roadAllValid && r3) roadConnected = RoadPathReachesPlaza(roadPath, data.width, data.height);
        }

        private static bool RoadPathReachesPlaza(List<Vector2Int> path, int w, int h)
        {
            ER3Engine e = R5Data.Engine;
            if (e == null || path == null || path.Count == 0) return false;
            e.EnsureComputed();
            w = Mathf.Max(1, w); h = Mathf.Max(1, h);
            for (int i = 0; i < path.Count; i++)
            {
                Vector2Int c = path[i];
                for (int dx = 0; dx < w; dx++)
                    for (int dy = 0; dy < h; dy++)
                    {
                        int x = c.x + dx, y = c.y + dy;
                        if (FountainZone.IsPlazaCell(x, y)) continue;
                        if (FountainZone.IsAdjacentToPlaza(x, y)) return true;
                        if (e.RoadRootAt(x - 1, y) || e.RoadRootAt(x + 1, y) || e.RoadRootAt(x, y - 1) || e.RoadRootAt(x, y + 1)) return true;
                    }
            }
            return false;
        }

        private void UpdateMovePreview(Vector2 fingerScreen)
        {
            if (ui.bm == null) return;
            ui.bm.ExternalUpdateCarry(fingerScreen);
            overlayDirty = true;
        }

        private void HandleDemolishTap(Vector2 screenPos)
        {
            if (ui.bm == null) return;
            BuildingInstance hit = ui.bm.PickBuildingAtScreen(screenPos);
            if (hit == null) return;
            int refund = R5Data.RefundFor(hit);
            if (refund < 0)
            {
                AudioManager.PlaySfx("error", 0.6f);
                if (ui.bm != null) ui.bm.NoteR3Denied();
                ui.Toast("喷泉无法拆除");
                return;
            }
            int uid = R5Data.R3 && EconomyR3Runtime.Instance != null ? EconomyR3Runtime.Instance.UidFor(hit) : -1;
            OpenDemolishModal(hit, uid, refund);
        }

        public void OpenDemolishModal(BuildingInstance target, int uid, int refund)
        {
            demolishTarget = target;
            demolishUid = uid;
            demolishRefund = refund;
            modalOpen = true;
            modalAnim = 0f;
            if (modalRt == null) return;
            for (int i = modalRt.childCount - 1; i >= 0; i--) Object.Destroy(modalRt.GetChild(i).gameObject);
            modalRt.gameObject.SetActive(true);
            modalRt.SetAsLastSibling();
            float cardW = 560f * u, cardH = 300f * u;
            R5Card card = R5Card.Build(modalRt, "Card", 30f, u);
            R5UiKit.Place(card.root, R5UiKit.Center, R5UiKit.Center, 0f, 0f, cardW, cardH);
            string nm = "-";
            if (ui.bm != null && target != null && target.GetBuildingData() != null) nm = target.GetBuildingData().buildingName;
            else if (refund == 0 && target == null) nm = "";
            modalTitle = R5UiKit.Text(card.root, "Title", "拆除 " + nm + "？", 38f * u, R5Colors.DeepInk, TextAlignmentOptions.Center, true, true);
            R5UiKit.Place(modalTitle.rectTransform, R5UiKit.TopCenter, R5UiKit.TopCenter, 0f, -44f * u, cardW - 60f * u, 56f * u);
            modalTitle.enableWordWrapping = false;
            modalTitle.enableAutoSizing = true; modalTitle.fontSizeMin = 24f * u; modalTitle.fontSizeMax = 38f * u;
            modalBody = R5UiKit.Text(card.root, "Body", "预计返还 " + refund + " 金", 30f * u, R5Colors.InkSoft, TextAlignmentOptions.Center, false, false);
            R5UiKit.Place(modalBody.rectTransform, R5UiKit.TopCenter, R5UiKit.TopCenter, 0f, -116f * u, cardW - 60f * u, 44f * u);
            modalBody.enableWordWrapping = false;

            float bw = 200f * u, bh = 80f * u, gap = 28f * u;
            float totalW = bw * 2f + gap;
            RectTransform noRt = R5UiKit.Rect(card.root, "Cancel");
            R5UiKit.Place(noRt, R5UiKit.BottomCenter, R5UiKit.BottomCenter, -(bw + gap) * 0.5f, 42f * u, bw, bh);
            modalCancelBtn = R5UiKit.MakeButton(noRt, CloseDemolishModal, "ui_click", 0.6f);
            Image noBg = R5UiKit.AddImage(noRt, R5Glyphs.SoftRect(1f), R5Colors.PaperShade, true);
            noBg.type = Image.Type.Sliced; noBg.pixelsPerUnitMultiplier = 1f / (1.0f * u);
            TextMeshProUGUI noT = R5UiKit.Text(noRt, "T", "取消", 30f * u, R5Colors.DeepInk, TextAlignmentOptions.Center, false, true);
            noT.rectTransform.anchorMin = Vector2.zero; noT.rectTransform.anchorMax = Vector2.one; noT.rectTransform.offsetMin = Vector2.zero; noT.rectTransform.offsetMax = Vector2.zero;

            RectTransform okRt = R5UiKit.Rect(card.root, "Confirm");
            R5UiKit.Place(okRt, R5UiKit.BottomCenter, R5UiKit.BottomCenter, (bw + gap) * 0.5f, 42f * u, bw, bh);
            modalOkBtn = R5UiKit.MakeButton(okRt, ConfirmDemolish, "ui_click", 0.6f);
            Image okBg = R5UiKit.AddImage(okRt, R5Glyphs.SoftRect(1f), R5Colors.Coral, true);
            okBg.type = Image.Type.Sliced; okBg.pixelsPerUnitMultiplier = 1f / (1.0f * u);
            TextMeshProUGUI okT = R5UiKit.Text(okRt, "T", "确认拆除", 30f * u, Color.white, TextAlignmentOptions.Center, false, true);
            okT.rectTransform.anchorMin = Vector2.zero; okT.rectTransform.anchorMax = Vector2.one; okT.rectTransform.offsetMin = Vector2.zero; okT.rectTransform.offsetMax = Vector2.zero;

            if (uid >= 0 && ui.Grid != null) ui.overlay.ShowDemolishTarget(ui.Grid, uid);
            AudioManager.PlaySfx("ui_click", 0.5f);
        }

        public void CloseDemolishModal()
        {
            if (!modalOpen) return;
            modalOpen = false;
            demolishTarget = null;
            demolishUid = -1;
            if (ui != null && ui.overlay != null && !ui.detail.IsOpen) ui.overlay.ClearPulse();
        }

        private void ConfirmDemolish()
        {
            if (!modalOpen) return;
            BuildingInstance target = demolishTarget;
            int refund = demolishRefund;
            string nm = target != null && target.GetBuildingData() != null ? target.GetBuildingData().buildingName : "";
            bool ok = ui.bm != null && target != null && ui.bm.ExternalDemolishBuilding(target);
            modalOpen = false;
            demolishTarget = null;
            demolishUid = -1;
            if (ui.overlay != null) ui.overlay.ClearPulse();
            if (ok)
            {
                ui.Toast("已拆除 " + nm + "，返还 " + refund + " 金");
                overlayDirty = true;
            }
            else
            {
                AudioManager.PlaySfx("error", 0.6f);
                ui.Toast("无法拆除");
            }
        }

        // ============ mode transitions

        private void ResetRoad()
        {
            roadHasStart = false;
            roadDragging = false;
            roadPhase = R123RoadPhase.Start;
            roadLockedStart = Vector2Int.zero;
            prevRoadCenter = new Vector2Int(int.MinValue, int.MinValue);
            prevRoadFp = Vector2Int.zero;
            roadStart = Vector2Int.zero;
            roadEnd = Vector2Int.zero;
            roadUnitCost = 0;
            roadDownCell = Vector2Int.zero;
            roadDownGx = 0f;
            roadDownGy = 0f;
            roadDownValid = false;
            roadDragEnd = 0;
            roadPath.Clear();
            roadInvalid.Clear();
            roadReason = "";
            roadAllValid = true;
            roadConnected = false;
            RoadPrice = 0;
            roadAffordable = 0;
            prevOverlayKey = "";
            overlayDirty = true;
        }

        private void CancelToCatalog()
        {
            if (modalOpen) { CloseDemolishModal(); return; }
            if (mode == Mode.Move)
            {
                if (ui.bm != null) ui.bm.ExternalCancelCarry();
                carrying = false;
                return;
            }
            if (mode == Mode.Demolish)
            {
                if (ui.bm != null) ui.bm.ExitDemolishMode();
                if (ui.overlay != null) ui.overlay.ClearPulse();
                return;
            }
            if (mode == Mode.Place || mode == Mode.Road)
            {
                ResetRoad();
                ui.CancelPlacement();
            }
        }

        private void OnCancelClick()
        {
            if (modalOpen) { CloseDemolishModal(); return; }
            if (mode == Mode.Move)
            {
                if (ui.bm != null) ui.bm.ExternalCancelCarry();
                carrying = false;
                return;
            }
            if (mode == Mode.Demolish)
            {
                if (ui.bm != null) ui.bm.ExitDemolishMode();
                if (ui.overlay != null) ui.overlay.ClearPulse();
                return;
            }
            ResetRoad();
            ui.CancelPlacement();
        }

        private void LockRoadStart()
        {
            if (roadPath.Count == 0 || !roadAllValid || roadAffordable < roadPath.Count)
            {
                AudioManager.PlaySfx("error", 0.5f);
                reasonPulse = 0.3f;
                if (ui.bm != null) ui.bm.NoteR3Denied();
                if (!string.IsNullOrEmpty(roadReason)) ui.Toast(roadReason);
                return;
            }
            roadLockedStart = roadStart;
            roadPhase = R123RoadPhase.End;
            roadHasStart = true;
            roadDragging = false;
            roadEnd = roadLockedStart;
            prevRoadCenter = roadLockedStart;
            prevRoadFp = ui.bm != null ? ui.bm.PreviewFootprint : Vector2Int.one;
            BuildRoadPath();
            prevOverlayKey = "";
            overlayDirty = true;
            AudioManager.PlaySfx("ui_click", 0.6f);
        }

        private void OnConfirmClick()
        {
            if (modalOpen) return;
            if (ui.bm == null) return;
            if (mode == Mode.Place || mode == Mode.Road)
            {
                GameManager gmNow = GameManager.Instance;
                R5MobileUI owner = R5MobileUI.Instance;
                bool dayBlocked = (gmNow != null && (gmNow.CurrentState == GameState.Transitioning || gmNow.CurrentState == GameState.Finale))
                    || R5TimeControl.DayEndHold
                    || (owner != null && owner.dayIntro != null && owner.dayIntro.Visible);
                if (dayBlocked)
                {
                    AudioManager.PlaySfx("error", 0.5f);
                    ui.Toast("日结中，请稍后重试");
                    return;
                }
            }
            if (mode == Mode.Place)
            {
                if (!ui.bm.PreviewCanBuild || !ui.bm.HasPreview)
                {
                    reasonPulse = 0.3f;
                    AudioManager.PlaySfx("error", 0.5f);
                    if (!string.IsNullOrEmpty(ui.bm.PreviewDenyReason)) ui.Toast(ui.bm.PreviewDenyReason);
                    return;
                }
                bool ok = ui.bm.ExternalConfirmPlacement(false);
                if (!ok)
                {
                    reasonPulse = 0.3f;
                    AudioManager.PlaySfx("error", 0.5f);
                    if (!string.IsNullOrEmpty(ui.bm.PreviewDenyReason)) ui.Toast(ui.bm.PreviewDenyReason);
                }
                else
                {
                    overlayDirty = true;
                    prevOverlayKey = "clear";
                    if (ui.overlay != null) ui.overlay.ClearStatic();
                }
            }
            else if (mode == Mode.Road)
            {
                if (R123PlacementConfig.RoadTwoPhase && roadPhase == R123RoadPhase.Start)
                {
                    LockRoadStart();
                    return;
                }
                if (!roadHasStart || roadPath.Count == 0)
                {
                    AudioManager.PlaySfx("error", 0.4f);
                    return;
                }
                if (!roadAllValid || roadAffordable < roadPath.Count)
                {
                    AudioManager.PlaySfx("error", 0.5f);
                    reasonPulse = 0.3f;
                    ui.bm.NoteR3Denied();
                    if (!string.IsNullOrEmpty(roadReason)) ui.Toast(roadReason);
                    return;
                }
                string deny; int failed;
                var cells = new List<Vector2Int>(roadPath);
                bool connected = roadConnected;
                int placed = ui.bm.ExternalCommitRoadPath(cells, out deny, out failed);
                if (placed == cells.Count && failed < 0)
                {
                    AudioManager.PlaySfx("build", 0.85f);
                    ui.Toast("已铺 " + placed + " 格道路" + (connected ? " · 已接入喷泉路网" : " · 还没有连到喷泉广场"));
                    ResetRoad();
                    continuousOn = false;
                    ui.FinishPlacement();
                    Debug.Log("[R5Road] confirm placed=" + placed + " cleared");
                }
                else
                {
                    AudioManager.PlaySfx("error", 0.5f);
                    reasonPulse = 0.3f;
                    ui.Toast(string.IsNullOrEmpty(deny) ? "道路没有铺成" : deny);
                }
            }
            else if (mode == Mode.Move)
            {
                if (!carrying) return;
                if (!ui.bm.IsCarryingMoved)
                {
                    ui.Toast("拖动建筑到新位置");
                    return;
                }
                if (!ui.bm.PreviewCanBuild)
                {
                    AudioManager.PlaySfx("error", 0.5f);
                    reasonPulse = 0.3f;
                    ui.bm.NoteR3Denied();
                    return;
                }
                bool ok = ui.bm.ExternalCommitCarry();
                if (ok)
                {
                    ui.Toast("已移动");
                    lastCarryInstance = null;
                }
                else
                {
                    AudioManager.PlaySfx("error", 0.5f);
                }
                carrying = false;
                overlayDirty = true;
            }
        }

        public bool HandleBack()
        {
            if (modalOpen) { CloseDemolishModal(); return true; }
            if (mode == Mode.None) return false;
            if (mode == Mode.Move && carrying)
            {
                if (ui.bm != null) ui.bm.ExternalCancelCarry();
                carrying = false;
                return true;
            }
            CancelToCatalog();
            return true;
        }

        // ============ frame update

        public void Tick(float dt)
        {
            if (root == null) return;
            if (Mathf.Abs(lastU - ui.Meta.u) > 0.0001f) Layout(ui.Meta);
            GameManager gm = GameManager.Instance;
            BuildManager bm = ui.bm;
            Mode want = Mode.None;
            if (gm != null && bm != null && ui.Active)
            {
                if (gm.CurrentState == GameState.Building && bm.InBuildMode && bm.SelectedBuilding != null)
                {
                    bool isRoad = bm.SelectedBuilding.buildingType == BuildingType.Road;
                    want = isRoad ? Mode.Road : Mode.Place;
                }
                else if (gm.CurrentState == GameState.Normal && bm.IsInMoveMode)
                {
                    want = Mode.Move;
                }
                else if (gm.CurrentState == GameState.Normal && bm.IsInDemolishMode)
                {
                    want = Mode.Demolish;
                }
            }
            if (want != mode)
            {
                mode = want;
                draggingFinger = false;
                carrying = false;
                roadMode = want == Mode.Road;
                if (want == Mode.Road || lastMode == Mode.Road || (want != Mode.Place && want != Mode.Road)) ResetRoad();
                if (want == Mode.Place || want == Mode.Road || lastMode != want) continuousOn = false;
                if (want == Mode.None)
                {
                    if (bm != null && !bm.InBuildMode && ui.overlay != null) ui.overlay.ClearStatic();
                }
                overlayDirty = true;
                prevOverlayKey = "";
                lastLabelKey = "";
                lastMode = want;
            }
            UpdateEngineStatus();
            if (mode == Mode.Road && roadPath.Count > 0) roadMode = true;
            bool show = (mode != Mode.None || modalOpen) && ui.HudVisible && !ui.dayIntro.Visible;
            if (root.gameObject.activeSelf != show)
            {
                root.gameObject.SetActive(show);
                if (!show) return;
            }
            if (!show) return;

            // dragging flags from bm for move (detail-triggered move starts carrying externally)
            if (mode == Mode.Move && bm != null) carrying = bm.IsCarrying;
            UpdateCenterPlacement();
            // 资金/占用每帧复核，锁定后终点不动也能实时更新可确认状态
            if (mode == Mode.Road && roadPath.Count > 0) RecomputeRoadPath();
            if (mode == Mode.Place && !modalOpen && Input.GetKeyDown(KeyCode.R)) RotatePreview();

            RefreshChips();
            RefreshActionButtons(dt);
            RefreshLabelAndReasons(dt);
            UpdateOverlayIfNeeded();
            if (draggingFinger && MapDragPansCamera) AutoPan(dt);
            if (modalOpen)
            {
                modalAnim = Mathf.MoveTowards(modalAnim, 1f, dt / 0.16f);
                modalGroup.alpha = modalAnim;
                modalGroup.blocksRaycasts = true;
            }
            else if (modalRt != null && modalRt.gameObject.activeSelf)
            {
                modalAnim = Mathf.MoveTowards(modalAnim, 0f, dt / 0.12f);
                modalGroup.alpha = modalAnim;
                if (modalAnim <= 0f)
                {
                    modalGroup.blocksRaycasts = false;
                    modalRt.gameObject.SetActive(false);
                    for (int i = modalRt.childCount - 1; i >= 0; i--) Object.Destroy(modalRt.GetChild(i).gameObject);
                }
            }
            if (reasonPulse > 0f) reasonPulse -= dt;
        }

        // 节奏埋点：放置/移动/拆除界面内区分攒钱与观察，退出后恢复默认统计
        private void UpdateEngineStatus()
        {
            if (!R5Data.R3 || R5Data.Engine == null) return;
            string st = null;
            if (ui.Active && ui.bm != null && ui.bm.SelectedBuilding != null && (mode == Mode.Place || mode == Mode.Road))
            {
                double cost = R5Data.UnitCost(ui.bm.SelectedBuilding);
                st = R5Data.Funds() + 1e-6 < cost ? "saving" : "observing";
            }
            else if (ui.Active && (mode == Mode.Move || mode == Mode.Demolish))
            {
                st = "observing";
            }
            R5Data.Engine.SetStatus(st);
        }

        private void AutoPan(float dt)
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            var cc = cam.GetComponent<CameraController>();
            if (cc == null) return;
            float W = Screen.width, H = Screen.height;
            float edgeX = 0.055f * W, edgeY = 0.055f * H;
            Vector2 p = lastPointer;
            float vx = 0f, vy = 0f;
            if (p.x < edgeX) vx = 1f - Mathf.Clamp01(p.x / edgeX);
            else if (p.x > W - edgeX) vx = -(1f - Mathf.Clamp01((W - p.x) / edgeX));
            if (p.y < edgeY) vy = 1f - Mathf.Clamp01(p.y / edgeY);
            else if (p.y > H - edgeY) vy = -(1f - Mathf.Clamp01((H - p.y) / edgeY));
            if (vx == 0f && vy == 0f) return;
            float speed = 16f * (H / 1080f) * Mathf.Clamp01(dt * 60f);
            cc.ExternalPan(new Vector2(vx * speed, vy * speed));
            if (mode == Mode.Move && carrying) UpdateMovePreview(lastPointer);
        }

        private string TutorialOr(string fallback)
        {
            if (string.IsNullOrEmpty(tutorialHint)) return fallback;
            return tutorialHint;
        }

        private void RefreshChips()
        {
            if (chipsRt == null) return;
            foreach (Chip c in chips) { c.active = false; c.root.gameObject.SetActive(false); }
            BuildManager bm = ui.bm;
            if (mode == Mode.Place && bm != null && bm.SelectedBuilding != null)
            {
                BuildingData data = bm.SelectedBuilding;
                bool ng = R5Data.IsNgPlus();
                int unit = Mathf.RoundToInt((float)R5Data.UnitCost(data));
                double funds = R5Data.Funds();
                int remain = unit > 0 ? Mathf.FloorToInt((float)((funds + 1e-6) / unit)) : 0;
                RemainingAffordable = remain;
                // 默认拖动提示隐藏，只保留教程目标
                string tut = TutorialOr("");
                chipHint.active = !string.IsNullOrEmpty(tut);
                if (chipHint.active)
                {
                    chipHint.label.text = tut;
                    chipHint.bg.color = R5Colors.Paper;
                    chipHint.label.color = R5Colors.DeepInk;
                }
                R56Storefront tmpl = data.prefab != null ? R56Storefront.Of(data.prefab) : null;
                bool storefront = tmpl != null && tmpl.VariantCount > 1;
                chipVariant.active = storefront;
                chipVariant.label.text = "外观";
            }
            else if (mode == Mode.Road && bm != null)
            {
                RemainingAffordable = 0;
                string tut = TutorialOr("");
                chipHint.active = !string.IsNullOrEmpty(tut);
                if (chipHint.active)
                {
                    chipHint.label.text = tut;
                    chipHint.bg.color = R5Colors.Paper;
                    chipHint.label.color = R5Colors.DeepInk;
                }
            }
            else if (mode == Mode.Move)
            {
                chipHint.active = true;
                chipHint.label.text = carrying ? "拖动到新位置，松手后确认" : "移动模式：点击建筑";
                chipHint.bg.color = R5Colors.Paper;
                chipHint.label.color = R5Colors.DeepInk;
                chipExit.active = true;
                chipExit.label.text = "退出";
                chipContinuous.active = false; chipRotate.active = false; chipVariant.active = false;
            }
            else if (mode == Mode.Demolish)
            {
                chipHint.active = true;
                chipHint.label.text = modalOpen ? "确认拆除？" : "拆除模式：点击建筑";
                chipHint.bg.color = R5Colors.Paper;
                chipHint.label.color = R5Colors.DeepInk;
                chipExit.active = true;
                chipExit.label.text = "退出";
                chipContinuous.active = false; chipRotate.active = false; chipVariant.active = false;
            }

            float gap = 12f * u;
            float total = 0f;
            var active = new List<Chip>();
            foreach (Chip c in chips)
            {
                if (!c.active) continue;
                c.label.text = c.label.text ?? "";
                float prefW = c.label.GetPreferredValues(c.label.text).x + 40f * u;
                if (c == chipHint) prefW = Mathf.Min(prefW, ui.Meta.W - 60f * u);
                c.width = Mathf.Max(90f * u, prefW);
                active.Add(c);
                total += c.width;
            }
            if (active.Count > 1) total += gap * (active.Count - 1);
            float x = -total * 0.5f;
            foreach (Chip c in active)
            {
                if (!c.root.gameObject.activeSelf) c.root.gameObject.SetActive(true);
                R5UiKit.Place(c.root, R5UiKit.Center, R5UiKit.CenterLeft, x, 0f, c.width, 56f * u);
                x += c.width + gap;
            }
            if (chipExit.active)
            {
                // exit button is on the same chip (click handled by the shared handler)
            }
            // route click for chipExit: the chip click currently calls CancelToCatalog via MakeChip; for move/demolish exit use mode-aware exit
        }

        private void RefreshActionButtons(float dt)
        {
            bool roadModeNow = mode == Mode.Road;
            if (roadBarRt != null && roadBarRt.gameObject.activeSelf != roadModeNow)
                roadBarRt.gameObject.SetActive(roadModeNow);
            GridSystem grid = ui.Grid;
            if (roadModeNow)
            {
                RefreshRoadBar();
                BuildingData rdata = ui.bm != null ? ui.bm.SelectedBuilding : null;
                confirmInteractable = false;
                Vector2 rTop = Vector2.zero;
                bool rHas = false;
                if (grid != null && rdata != null && roadPath.Count > 0)
                {
                    Vector2Int cell = R123PlacementConfig.RoadTwoPhase && roadPhase == R123RoadPhase.End ? roadEnd : roadStart;
                    Vector2Int rfp = ui.bm != null ? ui.bm.PreviewFootprint : new Vector2Int(Mathf.Max(1, rdata.width), Mathf.Max(1, rdata.height));
                    rHas = FootprintAnchor(grid, cell.x, cell.y, rfp.x, rfp.y, true, out rTop);
                    // 终点按钮若会压住锁定起点，就整体上抬，保证还能按住起点重拖
                    if (rHas && R123PlacementConfig.RoadTwoPhase && roadPhase == R123RoadPhase.End)
                    {
                        Rect sr0;
                        if (TryGetRoadStartSafeRect(out sr0))
                        {
                            float hit0 = R123PlacementConfig.ActionHitDiameter * u;
                            float above0 = (R123PlacementConfig.ActionAboveGap + R123PlacementConfig.ActionHitDiameter * 0.5f) * u;
                            float spread0 = R123PlacementConfig.ActionSpread * u;
                            bool xOverlap = rTop.x + spread0 + hit0 * 0.5f > sr0.xMin - 4f * u && rTop.x - spread0 - hit0 * 0.5f < sr0.xMax + 4f * u;
                            float bottomY = rTop.y + above0 - hit0 * 0.5f;
                            if (xOverlap && bottomY < sr0.yMax + 6f * u)
                                rTop.y += (sr0.yMax + 6f * u) - bottomY;
                        }
                    }
                    confirmInteractable = roadAllValid && roadAffordable >= roadPath.Count;
                }
                if (!rHas)
                {
                    if (cancelRt.gameObject.activeSelf) cancelRt.gameObject.SetActive(false);
                    if (confirmRt.gameObject.activeSelf) confirmRt.gameObject.SetActive(false);
                    if (rotateRt.gameObject.activeSelf) rotateRt.gameObject.SetActive(false);
                    return;
                }
                ShowAboveButtons(rTop, true, confirmInteractable);
                if (rotateRt.gameObject.activeSelf) rotateRt.gameObject.SetActive(false);
                return;
            }

            bool showButtons = false;
            bool showConfirm = true;
            bool showRotate = false;
            Vector2 anchorTop = Vector2.zero;
            Vector2 rotateAnchor = Vector2.zero;
            bool hasAnchor = false;
            bool hasRotate = false;
            confirmInteractable = false;

            if (mode == Mode.Place)
            {
                BuildingData data = ui.bm != null ? ui.bm.SelectedBuilding : null;
                if (grid != null && data != null && ui.bm.HasPreview)
                {
                    Vector2Int cell = ui.bm.PreviewCell;
                    Vector2Int fp = ui.bm.PreviewFootprint;
                    hasAnchor = FootprintAnchor(grid, cell.x, cell.y, fp.x, fp.y, true, out anchorTop);
                    showButtons = hasAnchor;
                    hasRotate = ui.bm.CanRotateSelected && FootprintRightAnchor(grid, cell.x, cell.y, fp.x, fp.y, out rotateAnchor);
                    showRotate = hasRotate;
                    confirmInteractable = ui.bm.PreviewCanBuild;
                }
            }
            else if (mode == Mode.Move)
            {
                if (carrying)
                {
                    BuildingData data = ui.bm.CarriedData;
                    Vector2Int target = ui.bm.CarriedTarget;
                    Vector2Int fp = ui.bm.CarriedFootprint;
                    if (grid != null && data != null && FootprintAnchor(grid, target.x, target.y, fp.x, fp.y, false, out anchorTop))
                    {
                        hasAnchor = true;
                        showButtons = true;
                    }
                    showConfirm = !draggingFinger;
                    confirmInteractable = ui.bm.IsCarryingMoved && ui.bm.PreviewCanBuild;
                }
            }

            if (!showButtons || !hasAnchor)
            {
                if (cancelRt.gameObject.activeSelf) cancelRt.gameObject.SetActive(false);
                if (confirmRt.gameObject.activeSelf) confirmRt.gameObject.SetActive(false);
                if (rotateRt.gameObject.activeSelf) rotateRt.gameObject.SetActive(false);
                return;
            }
            ShowAboveButtons(anchorTop, showConfirm, confirmInteractable);
            if (showRotate && hasRotate)
            {
                float rHit = R123PlacementConfig.RotateButtonRadius * 2f * u;
                Vector2 rc = rotateAnchor + new Vector2((R123PlacementConfig.RotateSideGap + R123PlacementConfig.RotateButtonRadius) * u, 0f);
                PlaceRotateButton(rc, rHit);
            }
            else if (rotateRt.gameObject.activeSelf) rotateRt.gameObject.SetActive(false);
        }

        private void ShowAboveButtons(Vector2 anchorTop, bool showConfirm, bool confirmOn)
        {
            float hit = R123PlacementConfig.ActionHitDiameter * u;
            float vis = R123PlacementConfig.ActionVisualDiameter * u;
            float spread = R123PlacementConfig.ActionSpread * u;
            float above = (R123PlacementConfig.ActionAboveGap + R123PlacementConfig.ActionHitDiameter * 0.5f) * u;
            PlaceActionCircle(cancelRt, cancelGroup, cancelImgRt, anchorTop + new Vector2(-spread, above), hit, vis, true);
            if (showConfirm)
                PlaceActionCircle(confirmRt, confirmGroup, confirmImgRt, anchorTop + new Vector2(spread, above), hit, vis, confirmOn);
            else if (confirmRt.gameObject.activeSelf) confirmRt.gameObject.SetActive(false);
        }

        private void PlaceRotateButton(Vector2 local, float hit)
        {
            if (!rotateRt.gameObject.activeSelf) rotateRt.gameObject.SetActive(true);
            Vector2 p = ClampToBounds(local, hit);
            R5UiKit.Place(rotateRt, R5UiKit.BottomLeft, R5UiKit.BottomLeft, p.x - hit * 0.5f, p.y - hit * 0.5f, hit, hit);
            if (rotateImgRt != null) rotateImgRt.sizeDelta = new Vector2(hit, hit);
            rotateGroup.alpha = 1f;
            rotateGroup.blocksRaycasts = true;
            if (rotateBtn != null) rotateBtn.interactable = true;
        }

        private bool FootprintRightAnchor(GridSystem grid, int x, int y, int w, int h, out Vector2 local)
        {
            local = Vector2.zero;
            Vector3 p0 = grid.GetWorldPosition(x, y);
            Vector3 ex = grid.GetWorldPosition(x + 1, y) - p0;
            Vector3 ey = grid.GetWorldPosition(x, y + 1) - p0;
            Vector3 c0 = p0;
            Vector3 c1 = p0 + ex * w;
            Vector3 c2 = p0 + ex * w + ey * h;
            Vector3 c3 = p0 + ey * h;
            Vector2 l0, l1, l2, l3;
            if (!WorldToSafe(c0, out l0) || !WorldToSafe(c1, out l1) || !WorldToSafe(c2, out l2) || !WorldToSafe(c3, out l3)) return false;
            float meanY = (l0.y + l1.y + l2.y + l3.y) * 0.25f;
            float maxX = Mathf.Max(Mathf.Max(l0.x, l1.x), Mathf.Max(l2.x, l3.x));
            local = new Vector2(maxX, meanY);
            return true;
        }

        private void PlaceActionCircle(RectTransform rt, CanvasGroup cg, RectTransform imgRt, Vector2 local, float hit, float vis, bool enabled)
        {
            if (!rt.gameObject.activeSelf) rt.gameObject.SetActive(true);
            Vector2 p = ClampToBounds(local, hit);
            R5UiKit.Place(rt, R5UiKit.BottomLeft, R5UiKit.BottomLeft, p.x - hit * 0.5f, p.y - hit * 0.5f, hit, hit);
            if (imgRt != null) imgRt.sizeDelta = new Vector2(vis, vis);
            cg.alpha = enabled ? 1f : 0.5f;
            cg.blocksRaycasts = true;
            if (rt == confirmRt && confirmBtn != null) confirmBtn.interactable = enabled;
            else if (rt == cancelRt && cancelBtn != null) cancelBtn.interactable = true;
        }

        private Vector2 ClampToBounds(Vector2 p, float hit)
        {
            float half = hit * 0.5f;
            float margin = R123PlacementConfig.SafeClampMargin * u;
            float minX = half + margin, maxX = ui.Meta.W - half - margin;
            float minY = half + margin, maxY = ui.Meta.H - half - margin;
            return new Vector2(Mathf.Clamp(p.x, minX, maxX), Mathf.Clamp(p.y, minY, maxY));
        }

        // anchor: footprint top-center (top=true) or bottom-center (top=false) in safeRoot bottom-left coords
        private bool FootprintAnchor(GridSystem grid, int x, int y, int w, int h, bool top, out Vector2 local)
        {
            local = Vector2.zero;
            Vector3 p0 = grid.GetWorldPosition(x, y);
            Vector3 ex = grid.GetWorldPosition(x + 1, y) - p0;
            Vector3 ey = grid.GetWorldPosition(x, y + 1) - p0;
            Vector3 c0 = p0;
            Vector3 c1 = p0 + ex * w;
            Vector3 c2 = p0 + ex * w + ey * h;
            Vector3 c3 = p0 + ey * h;
            Vector2 l0, l1, l2, l3;
            if (!WorldToSafe(c0, out l0) || !WorldToSafe(c1, out l1) || !WorldToSafe(c2, out l2) || !WorldToSafe(c3, out l3)) return false;
            float meanX = (l0.x + l1.x + l2.x + l3.x) * 0.25f;
            float minY = Mathf.Min(Mathf.Min(l0.y, l1.y), Mathf.Min(l2.y, l3.y));
            float maxY = Mathf.Max(Mathf.Max(l0.y, l1.y), Mathf.Max(l2.y, l3.y));
            local = new Vector2(meanX, top ? maxY : minY);
            return true;
        }

        private bool WorldToSafe(Vector3 world, out Vector2 local)
        {
            local = Vector2.zero;
            Camera cam = Camera.main;
            if (cam == null) return false;
            Vector3 sp = cam.WorldToScreenPoint(world);
            if (sp.z < -1f) return false;
            return ui.ScreenToSafe(sp, out local);
        }

        private void RefreshLabelAndReasons(float dt)
        {
            bool showLabel = false;
            string name = "", cost = "", size = "", infoShown = "";
            bool invalid = false;
            string reason = "";
            Vector2 anchorTop = Vector2.zero;
            Vector2 anchorBottom = Vector2.zero;
            bool hasTop = false;
            bool hasBottom = false;
            Color costColor = R5Colors.DeepInk;

            if (mode == Mode.Place && ui.bm != null && ui.bm.SelectedBuilding != null)
            {
                BuildingData data = ui.bm.SelectedBuilding;
                GridSystem grid = ui.Grid;
                if (grid != null && ui.bm.HasPreview)
                {
                    Vector2Int cell = ui.bm.PreviewCell;
                    Vector2Int fp = ui.bm.PreviewFootprint;
                    if (FootprintAnchor(grid, cell.x, cell.y, fp.x, fp.y, true, out anchorTop))
                    {
                        hasBottom = FootprintAnchor(grid, cell.x, cell.y, fp.x, fp.y, false, out anchorBottom);
                        if (!hasBottom) anchorBottom = anchorTop;
                        hasTop = true;
                        showLabel = true;
                        name = data.buildingName;
                        int unit = Mathf.RoundToInt((float)R5Data.UnitCost(data));
                        cost = unit.ToString();
                        size = fp.x + "×" + fp.y;
                        invalid = !ui.bm.PreviewCanBuild;
                        reason = invalid ? (ui.bm.PreviewDenyReason ?? "无法建造") : "";
                        if (continuousOn && !invalid) reason = "";
                        if (!invalid && (data.buildingType == BuildingType.Residential || data.buildingType == BuildingType.Commercial))
                        {
                            string warn = RoadAccessWarning(cell, data, fp);
                            if (!string.IsNullOrEmpty(warn)) { reason = warn; }
                        }
                        if (invalid) costColor = R5Colors.Coral;
                        if (!invalid) infoShown = QueryPlaceInfo(data, cell);
                    }
                }
            }
            else if (mode == Mode.Road)
            {
                // 道路信息与无效原因统一显示在底部操作栏，避免浮标遮挡起点周边网格
                if (labelRt.gameObject.activeSelf) labelRt.gameObject.SetActive(false);
                if (reasonRt.gameObject.activeSelf) reasonRt.gameObject.SetActive(false);
                HidePreviewInfo();
                return;
            }
            else if (mode == Mode.Move && carrying && ui.bm != null)
            {
                BuildingData data = ui.bm.CarriedData;
                GridSystem grid = ui.Grid;
                Vector2Int target = ui.bm.CarriedTarget;
                Vector2Int fp = ui.bm.CarriedFootprint;
                if (grid != null && data != null && FootprintAnchor(grid, target.x, target.y, fp.x, fp.y, true, out anchorTop))
                {
                    hasBottom = FootprintAnchor(grid, target.x, target.y, fp.x, fp.y, false, out anchorBottom);
                    if (!hasBottom) anchorBottom = anchorTop;
                    hasTop = true;
                    showLabel = true;
                    name = data.buildingName;
                    cost = "";
                    size = fp.x + "×" + fp.y;
                    invalid = !ui.bm.PreviewCanBuild;
                    reason = invalid ? (ui.bm.PreviewDenyReason ?? "无法移动") : "";
                    if (invalid) costColor = R5Colors.Coral;
                    if (!invalid) infoShown = QueryMoveInfo();
                }
            }

            if (!showLabel || !hasTop)
            {
                if (labelRt.gameObject.activeSelf) labelRt.gameObject.SetActive(false);
                if (reasonRt.gameObject.activeSelf) reasonRt.gameObject.SetActive(false);
                HidePreviewInfo();
                return;
            }
            // 下方建筑说明隐藏，只保留缓存供测试
            if (labelRt.gameObject.activeSelf) labelRt.gameObject.SetActive(false);

            float padL = 40f * u, padR = 36f * u;
            float rowH = 44f * u, padTop = 14f * u, padBottom = 12f * u;
            float nameMaxW = 220f * u;
            if (labelName.text != name) labelName.text = name;
            Vector2 namePref = labelName.GetPreferredValues(name);
            float nameW = Mathf.Min(nameMaxW, Mathf.Max(40f * u, namePref.x + 4f * u));
            bool showCost = !string.IsNullOrEmpty(cost);
            float coinW = labelCoin.rectTransform.sizeDelta.x;
            float x = padL + nameW + 12f * u;
            float costW = 0f;
            if (showCost)
            {
                if (labelCost.text != cost) labelCost.text = cost;
                labelCost.color = costColor;
                costW = Mathf.Max(30f * u, labelCost.GetPreferredValues(cost).x + 6f * u);
                x += coinW + 2f * u + costW + 14f * u;
            }
            float glyphW = 26f * u;
            float sizeW = 0f;
            if (!string.IsNullOrEmpty(size))
            {
                if (labelSize.text != size) labelSize.text = size;
                sizeW = Mathf.Max(30f * u, labelSize.GetPreferredValues(size).x + 6f * u);
                x += glyphW + 4f * u + sizeW;
            }
            float labelW = Mathf.Clamp(x + padR, 300f * u, ui.Meta.W - 24f * u);
            float textW = Mathf.Max(80f * u, labelW - padL - padR);
            bool hasInfo = !string.IsNullOrEmpty(infoShown);
            float infoH = 0f;
            if (hasInfo)
            {
                if (labelInfo.text != infoShown) labelInfo.text = infoShown;
                labelInfo.fontSize = 23f * u;
                Vector2 ipref = labelInfo.GetPreferredValues(infoShown, textW, 4000f);
                infoH = Mathf.Max(30f * u, ipref.y + 2f * u);
            }
            float totalH = padTop + rowH + (hasInfo ? 6f * u + infoH : 0f) + padBottom;
            float rowCy = totalH * 0.5f - (padTop + rowH * 0.5f);

            if (!labelCoin.gameObject.activeSelf && showCost) labelCoin.gameObject.SetActive(true);
            if (!labelCost.gameObject.activeSelf && showCost) labelCost.gameObject.SetActive(true);
            if (!labelGrid.gameObject.activeSelf && !string.IsNullOrEmpty(size)) labelGrid.gameObject.SetActive(true);
            if (!labelSize.gameObject.activeSelf && !string.IsNullOrEmpty(size)) labelSize.gameObject.SetActive(true);

            labelName.rectTransform.sizeDelta = new Vector2(nameW, 48f * u);
            R5UiKit.Place(labelName.rectTransform, R5UiKit.CenterLeft, R5UiKit.CenterLeft, padL, rowCy, nameW, 48f * u);
            float rx = padL + nameW + 12f * u;
            if (showCost)
            {
                R5UiKit.Place(labelCoin.rectTransform, R5UiKit.CenterLeft, R5UiKit.CenterLeft, rx, rowCy, coinW, 30f * u);
                rx += coinW + 2f * u;
                R5UiKit.Place(labelCost.rectTransform, R5UiKit.CenterLeft, R5UiKit.CenterLeft, rx, rowCy, costW, 48f * u);
                rx += costW + 14f * u;
            }
            else
            {
                if (labelCoin.gameObject.activeSelf) labelCoin.gameObject.SetActive(false);
                if (labelCost.gameObject.activeSelf) labelCost.gameObject.SetActive(false);
            }
            if (!string.IsNullOrEmpty(size))
            {
                R5UiKit.Place((RectTransform)labelGrid.transform, R5UiKit.CenterLeft, R5UiKit.CenterLeft, rx, rowCy, glyphW, glyphW);
                rx += glyphW + 4f * u;
                R5UiKit.Place(labelSize.rectTransform, R5UiKit.CenterLeft, R5UiKit.CenterLeft, rx, rowCy, sizeW, 40f * u);
            }
            else
            {
                if (labelGrid.gameObject.activeSelf) labelGrid.gameObject.SetActive(false);
                if (labelSize.gameObject.activeSelf) labelSize.gameObject.SetActive(false);
            }
            if (labelInfo.gameObject.activeSelf != hasInfo) labelInfo.gameObject.SetActive(hasInfo);
            if (hasInfo)
            {
                R5UiKit.Place(labelInfo.rectTransform, R5UiKit.TopCenter, R5UiKit.TopCenter, 0f, -(padTop + rowH + 6f * u), textW, infoH);
                previewInfoCache = infoShown;
            }
            else HidePreviewInfo();

            labelTextCache = name + " " + cost + " " + size;
            labelRt.sizeDelta = new Vector2(labelW, totalH);
            // 按钮在上方，卡片放占地另一侧（下方），互不遮挡
            bool belowPreview = hasBottom;
            float anchorX = belowPreview ? anchorBottom.x : anchorTop.x;
            float lx = Mathf.Clamp(anchorX - labelW * 0.5f, 10f * u, ui.Meta.W - labelW - 10f * u);
            float ly = belowPreview
                ? Mathf.Clamp(anchorBottom.y - R123PlacementConfig.LabelBelowGap * u - totalH, 10f * u, ui.Meta.H - totalH - 10f * u)
                : Mathf.Clamp(anchorTop.y + 18f * u, 10f * u, ui.Meta.H - totalH - 10f * u);
            labelRt.anchoredPosition = new Vector2(lx, ly);

            // reason chip
            reasonCache = reason;
            if (!string.IsNullOrEmpty(reason))
            {
                // 原因条同样隐藏（含未接路网），缓存保留
                if (reasonRt.gameObject.activeSelf) reasonRt.gameObject.SetActive(false);
                if (reasonText.text != reason) reasonText.text = reason;
                float rw = Mathf.Min(ui.Meta.W - 40f * u, reasonText.GetPreferredValues(reason).x + 56f * u);
                reasonRt.sizeDelta = new Vector2(rw, 52f * u);
                float rcx = Mathf.Clamp(anchorX - rw * 0.5f, 10f * u, ui.Meta.W - rw - 10f * u);
                float ry;
                if (belowPreview) ry = Mathf.Clamp(ly - R123PlacementConfig.BubbleGap * u - 52f * u, 10f * u, ui.Meta.H - 60f * u);
                else ry = Mathf.Clamp(anchorTop.y - 54f * u, 10f * u, ui.Meta.H - 60f * u);
                reasonRt.anchoredPosition = new Vector2(rcx, ry);
                float pulse = reasonPulse > 0f ? 1f + 0.06f * Mathf.Sin((0.3f - reasonPulse) / 0.3f * Mathf.PI * 3f) : 1f;
                reasonRt.localScale = new Vector3(pulse, pulse, 1f);
                bool warnOnly = !invalid;
                reasonBg.color = warnOnly ? R5Colors.Amber : R5Colors.Coral;
                reasonText.color = warnOnly ? R5Colors.DeepInk : Color.white;
            }
            else if (reasonRt.gameObject.activeSelf)
            {
                reasonRt.gameObject.SetActive(false);
            }
        }

        private string QueryPlaceInfo(BuildingData pdata, Vector2Int pc)
        {
            if (!R5Data.R3 || ui.bm == null) return "";
            EconomyR3Runtime rt = EconomyR3Runtime.Instance;
            ER3Engine eng = R5Data.Engine;
            if (rt == null || eng == null) return "";
            Vector2Int pfp = ui.bm.PreviewFootprint;
            string stKey = eng.t + "," + Mathf.RoundToInt((float)(R5Data.Funds() * 100.0)) + "," + eng.buildings.Count + "," + eng.combo_instances.Count;
            int prot = (pdata.width == pfp.y && pdata.height == pfp.x && pdata.width != pdata.height) ? 1 : 0;
            string scope = "P|" + pdata.name + "|" + pc.x + "," + pc.y + "|" + pfp.x + "x" + pfp.y;
            string key = scope + "|" + (pdata.isTrueVersion ? 1 : 0) + "|" + stKey;
            return QueryPreviewInfo(key, draggingFinger, scope, () =>
            {
                var pv = EconomyR3Api.PreviewPlace(rt.BaseId(pdata), pc.x, pc.y, prot, pdata.isTrueVersion);
                lastPv = pv;
                lastPvScope = scope;
                return pv != null && J.Bool(pv, "ok") ? BuildPlaceInfoText(pv) : "";
            });
        }

        private string QueryMoveInfo()
        {
            if (!R5Data.R3 || ui.bm == null || lastCarryInstance == null) return "";
            EconomyR3Runtime rt = EconomyR3Runtime.Instance;
            ER3Engine eng = R5Data.Engine;
            if (rt == null || eng == null) return "";
            int muid = rt.UidFor(lastCarryInstance);
            Vector2Int mt = ui.bm.CarriedTarget, mfp = ui.bm.CarriedFootprint;
            BuildingData mdata = lastCarryInstance.GetBuildingData();
            if (muid < 0 || mdata == null) return "";
            string stKey = eng.t + "," + Mathf.RoundToInt((float)(R5Data.Funds() * 100.0)) + "," + eng.buildings.Count + "," + eng.combo_instances.Count;
            int mrot = (mdata.width == mfp.y && mdata.height == mfp.x && mdata.width != mdata.height) ? 1 : 0;
            string scope = "M|" + muid + "|" + mt.x + "," + mt.y + "|" + mfp.x + "x" + mfp.y;
            string key = scope + "|" + stKey;
            return QueryPreviewInfo(key, draggingFinger, scope, () =>
            {
                var pv = EconomyR3Api.PreviewMove(muid, mt.x, mt.y, mrot);
                lastPv = pv;
                lastPvScope = scope;
                return pv != null && J.Bool(pv, "ok") ? BuildMoveInfoText(pv) : "";
            });
        }

        private void HidePreviewInfo()
        {
            if (labelInfo != null && labelInfo.gameObject.activeSelf) labelInfo.gameObject.SetActive(false);
            previewInfoCache = "";
            lastPv = null;
            lastPvScope = "";
        }

        private string QueryPreviewInfo(string key, bool dragging, string scope, System.Func<string> run)
        {
            if (key == previewInfoKey) return previewInfoCache;
            if (dragging && previewInfoCache.Length > 0 && scope == lastPvScope && Time.unscaledTime - lastPreviewAt < 0.08f) return previewInfoCache;
            lastPreviewAt = Time.unscaledTime;
            previewInfoKey = key;
            previewInfoCache = run() ?? "";
            return previewInfoCache;
        }

        public void NoteCarryStart(BuildingInstance inst)
        {
            lastCarryInstance = inst;
        }

        private static List<int> ComboUids(Dictionary<string, object> pv)
        {
            var l = new List<int>();
            var nc = J.Arr(pv, "combos_new");
            if (nc == null) return l;
            foreach (var o in nc)
            {
                var us = J.Arr(J.Obj(o), "uids");
                if (us == null) continue;
                foreach (var u in us) l.Add((int)J.Num(u));
            }
            return l;
        }

        private static string Pct(double v) => (v * 100.0).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "%";

        private static void AppendCandidateSummary(System.Text.StringBuilder sb, Dictionary<string, object> pv)
        {
            sb.Append("：").Append(J.Str(pv, "status_text", "正常营业"));
            string det = J.Str(pv, "status_detail", "");
            if (!string.IsNullOrEmpty(det)) sb.Append("（").Append(det).Append("）");
            string cat = J.Str(pv, "cat", "");
            if (cat == "residence")
                sb.Append(" · 收入 ").Append(R5Fmt.Num2(J.Num(pv, "income_per_min"))).Append("/分 · 人口 ").Append(J.Int(pv, "pop")).Append(" · 商店 ").Append(J.Int(pv, "shops_count")).Append(" 家");
            else if (cat == "commerce")
                sb.Append(" · 收入 ").Append(R5Fmt.Num2(J.Num(pv, "income_per_min"))).Append("/分 · 售价 ").Append(R5Fmt.Num2(J.Num(pv, "price"))).Append(" · 顾客 ").Append(J.Int(pv, "customer_residences")).Append(" 户");
            else if (cat == "production")
                sb.Append(" · 产出 ").Append(R5Fmt.Num2(J.Num(pv, "output_per_min"))).Append("/分 · 周期 ").Append(R5Fmt.Num2(J.Num(pv, "cycle"))).Append(" 秒");
        }

        private static void AppendComboSummary(System.Text.StringBuilder sb, Dictionary<string, object> pv)
        {
            var nc = J.Arr(pv, "combos_new");
            if (nc != null && nc.Count > 0)
            {
                var c0 = J.Obj(nc[0]);
                sb.Append("\n新组合“").Append(J.Str(c0, "name", "")).Append("”：").Append(J.Str(c0, "effect", ""));
                if (nc.Count > 1) sb.Append(" 等 ").Append(nc.Count).Append(" 个");
                return;
            }
            var lost = J.Arr(pv, "combos_lost");
            if (lost != null && lost.Count > 0)
            {
                sb.Append("\n会失去“").Append(J.Str(J.Obj(lost[0]), "name", "")).Append("”");
                if (lost.Count > 1) sb.Append(" 等 ").Append(lost.Count).Append(" 个");
                return;
            }
            var hints = J.Arr(pv, "combo_hints");
            if (hints != null)
            {
                foreach (var ho in hints)
                {
                    var ho2 = J.Obj(ho);
                    if (ho2 == null || J.Int(ho2, "missing_count", 99) != 1) continue;
                    var ml = J.Arr(ho2, "missing");
                    string miss = ml != null && ml.Count > 0 ? ml[0] as string : "";
                    sb.Append("\n可凑“").Append(J.Str(ho2, "name", "")).Append("”：还差 ").Append(miss).Append(" · ").Append(J.Str(ho2, "effect", ""));
                    break;
                }
            }
        }

        private static string BuildPlaceInfoText(Dictionary<string, object> pv)
        {
            var sb = new System.Text.StringBuilder();
            sb.Append("建成后");
            AppendCandidateSummary(sb, pv);
            double capDelta = J.Num(pv, "cap_after") - J.Num(pv, "cap_before");
            if (capDelta > 0.5) sb.Append(" · 容量+").Append(capDelta.ToString("0", System.Globalization.CultureInfo.InvariantCulture));
            AppendComboSummary(sb, pv);
            return sb.ToString();
        }

        private static string BuildMoveInfoText(Dictionary<string, object> pv)
        {
            var sb = new System.Text.StringBuilder();
            sb.Append("搬迁后");
            AppendCandidateSummary(sb, pv);
            double fee = J.Num(pv, "fee");
            sb.Append("\n").Append(fee > 1e-9 ? "搬迁费 " + R5Fmt.Num2(fee) + " 金" : "今日首次免费");
            sb.Append(" · 今日剩余免费 ").Append(J.Int(pv, "free_moves_left_after")).Append(" 次");
            AppendComboSummary(sb, pv);
            var aff = J.Arr(pv, "affected");
            if (aff != null && aff.Count > 0)
            {
                var a0 = J.Obj(aff[0]);
                string kind = J.Str(a0, "kind", "income_per_min");
                sb.Append("\n").Append(J.Str(a0, "name", "")).Append(" ").Append(R5Fmt.Num2(J.Num(a0, "before"))).Append("→").Append(R5Fmt.Num2(J.Num(a0, "after"))).Append(kind == "output_per_min" ? " 产/分" : " 金/分");
                if (aff.Count > 1) sb.Append(" 等 ").Append(aff.Count).Append(" 栋受影响");
            }
            return sb.ToString();
        }

        private string RoadAccessWarning(Vector2Int cell, BuildingData data, Vector2Int fp)
        {
            if (!R5Data.R3) return "";
            ER3Engine e = R5Data.Engine;
            if (e == null) return "";
            int w = fp.x, h = fp.y;
            // 只认共享边的已连通道路格，斜角不算
            for (int x = cell.x; x < cell.x + w; x++)
                if (e.RoadRootAt(x, cell.y - 1) || e.RoadRootAt(x, cell.y + h)) return "";
            for (int y = cell.y; y < cell.y + h; y++)
                if (e.RoadRootAt(cell.x - 1, y) || e.RoadRootAt(cell.x + w, y)) return "";
            return "未接路网：建成后不会营业（仍可放置）";
        }

        private void UpdateOverlayIfNeeded()
        {
            if (ui.overlay == null) return;
            GridSystem grid = ui.Grid;
            if (mode == Mode.Place && ui.bm != null && ui.bm.SelectedBuilding != null && grid != null)
            {
                Vector2Int cell = ui.bm.PreviewCell;
                bool valid = ui.bm.PreviewCanBuild;
                bool has = ui.bm.HasPreview;
                Vector2Int fp = ui.bm.PreviewFootprint;
                string pscope = "P|" + ui.bm.SelectedBuilding.name + "|" + cell.x + "," + cell.y + "|" + fp.x + "x" + fp.y;
                bool hasPv = lastPv != null && lastPvScope == pscope;
                var pNew = hasPv ? J.Arr(lastPv, "combos_new") : null;
                bool pCombo = pNew != null && pNew.Count > 0;
                Color? pAccent = valid && hasPv ? (pCombo ? (Color?)GoldAccent : R5Colors.Teal) : null;
                List<int> pUids = pCombo ? ComboUids(lastPv) : null;
                string key = "p" + cell.x + "," + cell.y + "|" + fp.x + "x" + fp.y + "|" + valid + "|" + has
                    + "|" + (valid ? (pCombo ? "g" : "t") : "x") + "|" + (pUids != null ? string.Join(",", pUids) : "")
                    + "|" + CameraKey();
                if (key != prevOverlayKey)
                {
                    prevOverlayKey = key;
                    if (has) ui.overlay.ShowPlacementPreview(grid, ui.bm.SelectedBuilding, cell, valid, false, null, null, false, fp.x, fp.y, pAccent, pUids);
                    else ui.overlay.ClearStatic();
                }
            }
            else if (mode == Mode.Road && ui.bm != null && ui.bm.SelectedBuilding != null && grid != null)
            {
                if (roadHasStart && roadPath.Count > 0)
                {
                    string key = "r" + roadStart.x + "," + roadStart.y + "|" + roadEnd.x + "," + roadEnd.y + "|" + roadPath.Count + "|" + roadAllValid + "|" + roadDragging
                        + "|" + CameraKey();
                    if (key != prevOverlayKey)
                    {
                        prevOverlayKey = key;
                        ui.overlay.ShowPlacementPreview(grid, ui.bm.SelectedBuilding, roadStart, roadAllValid, true, roadPath, roadInvalid, false);
                    }
                }
                else
                {
                    int rw = Mathf.Max(1, ui.bm.SelectedBuilding.width), rh = Mathf.Max(1, ui.bm.SelectedBuilding.height);
                    ER3Engine eng = R5Data.Engine;
                    string key = "rh" + rw + "x" + rh + "|" + (eng != null ? eng.buildings.Count : 0) + "|" + CameraKey();
                    if (key != prevOverlayKey)
                    {
                        prevOverlayKey = key;
                        ui.overlay.ShowRoadHints(grid, rw, rh);
                    }
                }
            }
            else if (mode == Mode.Move && carrying && ui.bm != null && grid != null)
            {
                BuildingData data = ui.bm.CarriedData;
                if (data == null) return;
                Vector2Int t = ui.bm.CarriedTarget;
                bool valid = ui.bm.PreviewCanBuild;
                Vector2Int fp = ui.bm.CarriedFootprint;
                int muid = R5Data.R3 && EconomyR3Runtime.Instance != null && lastCarryInstance != null ? EconomyR3Runtime.Instance.UidFor(lastCarryInstance) : -1;
                string mscope = "M|" + muid + "|" + t.x + "," + t.y + "|" + fp.x + "x" + fp.y;
                bool hasPv = lastPv != null && lastPvScope == mscope;
                var mNew = hasPv ? J.Arr(lastPv, "combos_new") : null;
                bool mCombo = mNew != null && mNew.Count > 0;
                Color? mAccent = valid && hasPv ? (mCombo ? (Color?)GoldAccent : R5Colors.Teal) : null;
                List<int> mUids = mCombo ? ComboUids(lastPv) : null;
                string key = "m" + t.x + "," + t.y + "|" + fp.x + "x" + fp.y + "|" + valid
                    + "|" + (valid ? (mCombo ? "g" : "t") : "x") + "|" + (mUids != null ? string.Join(",", mUids) : "")
                    + "|" + CameraKey();
                if (key != prevOverlayKey)
                {
                    prevOverlayKey = key;
                    ui.overlay.ShowMoveTarget(grid, t.x, t.y, fp.x, fp.y, valid, mAccent, mUids);
                }
            }
            else if (mode == Mode.Move && !carrying && prevOverlayKey != "clear")
            {
                prevOverlayKey = "clear";
                ui.overlay.ClearStatic();
            }
            else if (mode == Mode.Demolish)
            {
                if (!modalOpen && prevOverlayKey != "clear") { prevOverlayKey = "clear"; ui.overlay.ClearStatic(); }
            }
            else if (mode == Mode.None && prevOverlayKey != "" && prevOverlayKey != "clear")
            {
                prevOverlayKey = "clear";
                ui.overlay.ClearStatic();
            }
        }

        // automation accessors (safe-local coordinates)
        public bool TryGetActionCenterSafe(string which, out Vector2 c)
        {
            RectTransform rt = which == "confirm" ? confirmRt : (which == "cancel" ? cancelRt : null);
            return ui.RectCenterSafe(rt, out c);
        }

        public bool TryGetRotateCenterSafe(out Vector2 c)
        {
            return ui.RectCenterSafe(rotateRt, out c);
        }

        public bool TryGetChipCenterSafe(string name, out Vector2 c)
        {
            c = Vector2.zero;
            for (int i = 0; i < chips.Count; i++)
            {
                if (chips[i].root != null && chips[i].root.name == "Chip_" + name && chips[i].root.gameObject.activeSelf)
                    return ui.RectCenterSafe(chips[i].root, out c);
            }
            return false;
        }

        public bool TryGetModalCenterSafe(bool confirm, out Vector2 c)
        {
            c = Vector2.zero;
            if (modalRt == null) return false;
            Transform card = modalRt.Find("Card");
            if (card == null) return false;
            Transform t = card.Find(confirm ? "Confirm" : "Cancel");
            return t != null && ui.RectCenterSafe(t as RectTransform, out c);
        }

        public void CollectBounds(List<KeyValuePair<string, Rect>> outList, RectTransform space)
        {
            if (root == null || !root.gameObject.activeInHierarchy) return;
            if (roadBarRt != null && roadBarRt.gameObject.activeSelf) R5Catalog.AddBounds(outList, "placement.roadbar", roadBarRt, space);
            if (labelRt != null && labelRt.gameObject.activeSelf) R5Catalog.AddBounds(outList, "placement.label", labelRt, space);
            if (reasonRt != null && reasonRt.gameObject.activeSelf) R5Catalog.AddBounds(outList, "placement.reason", reasonRt, space);
            if (cancelRt != null && cancelRt.gameObject.activeSelf) R5Catalog.AddBounds(outList, "placement.cancel", cancelRt, space);
            if (confirmRt != null && confirmRt.gameObject.activeSelf) R5Catalog.AddBounds(outList, "placement.confirm", confirmRt, space);
            if (rotateRt != null && rotateRt.gameObject.activeSelf) R5Catalog.AddBounds(outList, "placement.rotate", rotateRt, space);
            foreach (Chip c in chips) if (c.active && c.root.gameObject.activeSelf) R5Catalog.AddBounds(outList, "placement.chip." + c.root.name, c.root, space);
            if (modalRt != null && modalRt.gameObject.activeSelf)
            {
                Transform card = modalRt.Find("Card");
                if (card != null) R5Catalog.AddBounds(outList, "placement.modal", (RectTransform)card, space);
            }
        }
    }
}
