// BuildManager.cs
using UnityEngine;
using UnityEngine.EventSystems;
using TMPro;
using System.Collections.Generic;
using System.Linq;
using System.Collections;

public class BuildManager : MonoBehaviour
{
    public static BuildManager Instance { get; private set; }

    [Header("网格设置")]
    [SerializeField] public int gridWidth = 45;
    [SerializeField] public int gridHeight = 25;
    [SerializeField] public float cellSize = 1f;
    [SerializeField] public Vector3 gridOrigin;

    [Header("可建造区域")]
    [Tooltip("挂载了BuildableArea脚本的对象，用于定义可建造区域")]
    [SerializeField] private BuildableArea buildableArea;

    [Header("视觉表现")]
    [SerializeField] private Transform gridVisualParent;
    [SerializeField] private GameObject gridCellVisualPrefab;

    [Header("数据")]
    public BuildingDatabase buildingDatabase;
    [SerializeField] public Transform buildingParent;

    [SerializeField] private BuildingData fountainBuildingData;
    [Tooltip("喷泉不能拆，UI 需要知道这一点才能正确置灰拆除按钮")]
    public BuildingData FountainBuildingData => fountainBuildingData;
    public LayerMask groundLayer;
    private GridSystem grid;
    private bool isInBuildMode = false;
    private BuildingData selectedBuilding;
    public bool InBuildMode => isInBuildMode;
    public bool IsInMoveMode => isInMoveMode;
    public bool InteractionActive => isInBuildMode || isInDemolishMode || isInMoveMode || carried != null;
    public bool PrimaryPointerCaptured => InteractionActive;
    public BuildingData SelectedBuilding => selectedBuilding;
    public bool HasPreview => previewObject != null;
    public static event System.Action RoadPlaced;
    public bool PreviewCanBuild { get; private set; }
    public string PreviewDenyReason { get; private set; }
    public Vector2Int PreviewCell => previewPosition;
    public bool CanUndo => undoStack.Count > 0;
    public bool CanRedo => redoStack.Count > 0;
    public bool CanClearIsland => grid != null && grid.GetAllPlacedObjects().Count > 0;
    public bool IsCarrying => carried != null;
    public int PreviewOrientation => previewOrientation;
    private int PreviewState => previewOrientation + 2 * previewVariant;
    public bool CanRotateSelected => selectedBuilding != null && (SelectedIsOrientable() || SelectedIsStorefront());
    public Vector2Int PreviewFootprint => selectedBuilding != null ? R56Storefront.Footprint(selectedBuilding, PreviewState) : Vector2Int.one;
    public Vector2Int CarriedFootprint => carried != null && carried.instance != null
        ? R56Storefront.FootprintOfInstance(carried.instance, carried.instance.GetBuildingData())
        : Vector2Int.one;
    private static int InstanceStoreState(BuildingInstance inst, BuildingData data)
    {
        if (inst == null) return 0;
        R56Storefront store = inst.GetComponent<R56Storefront>();
        if (store != null) return store.State;
        R55Orientable orient = inst.GetComponent<R55Orientable>();
        return orient != null ? orient.State : 0;
    }

    private GameObject previewObject; // 用于存放半透明的预览建筑
    private Vector2Int previewPosition; // 预览建筑所在的网格坐标
    private SpriteRenderer previewRenderer; // 预览建筑的SpriteRenderer，方便修改颜色
    private float denyFlash;

    private const int UndoLimit = 30;
    private readonly List<LayoutSnapshot> undoStack = new List<LayoutSnapshot>();
    private readonly List<LayoutSnapshot> redoStack = new List<LayoutSnapshot>();

    private bool isDraggingRoad;
    private bool roadDragUndoPushed;
    private bool roadDragChanged;

    private bool isInMoveMode;
    private CarriedBuilding carried;
    private bool demolishPointerDown;
    private Vector2 demolishPointerDownPos;
    private BuildingInstance lastDraggedDemolish;
    private readonly HashSet<BuildingInstance> occluders = new HashSet<BuildingInstance>();
    private RectTransform hintRoot;
    private TextMeshProUGUI hintText;

    private class CarriedBuilding
    {
        public BuildingInstance instance;
        public PlacedObject placed;
        public int originX;
        public int originY;
        public Vector2Int grabCell;
        public Vector2Int targetCell;
        public LayoutSnapshot before;
        public Color rendererColor;
        public int sortingOrder;
        public int originState;
        public int originOrientState;
        public int originW;
        public int originH;
        public Collider[] colliders;
        public bool[] colliderEnabled;
        public BuildingBurnFlicker flicker;
    }

    private struct LayoutSnapshot
    {
        public List<BuildingSaveData> buildings;
        public int money;
        public int goods;
    }


    private GameObject[,] gridVisualArray;
    private List<Vector2Int> highlightedCells;
    // 格子贴图是空心方框；暖墨色在亮草地上才读得清
    private Color defaultGridColor = new Color(0.22f, 0.16f, 0.10f, 0.42f);
    private BuildingInstance fountainInstance;

    [Header("拆除")]
    [Tooltip("拆除返还造价的比例")]
    [SerializeField, Range(0f, 1f)] private float demolishRefundRatio = 0.5f;
    [Tooltip("选中待拆除建筑时的颜色")]
    [SerializeField] private Color demolishHighlightColor = new Color(1f, 0.35f, 0.3f, 1f);

    private bool isInDemolishMode;
    private PlacedObject demolishCandidate;
    private BuildingBurnFlicker demolishCandidateFlicker;
    private Color demolishCandidateBaseColor = Color.white;
    private static bool roadChainHintShown;

    public bool IsInDemolishMode => isInDemolishMode;

    // R53 交互录制：非空时替代鼠标位置；默认 null，与原输入一致
    public static Vector2? r53PointerOverride;
    // R5 触控驱动：外部控制器写入指针并调用 External* 接口；规则不变，仅绕过旧键鼠读取
    public static bool ExternalInputActive;
    public static bool ExternalCenterPointer;
    public static Vector2 ExternalPointerScreen;
    private static bool R53OverUi => r53PointerOverride.HasValue ? false : (ExternalInputActive ? false : GroundPicker.IsPointerOverUi());
    private static Vector2 PointerScreen => r53PointerOverride ?? (ExternalInputActive ? ExternalPointerScreen : (Vector2)Input.mousePosition);

    private void Awake()
    {
        if (Instance != null)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        buildingDatabase = EconomyR3Mode.LoadDatabaseOrDefault();
        if (buildingDatabase == null)
        {
            Debug.LogError("!!!!!!!!!! BUILD MANAGER FIX FAILED: Cannot load BuildingDatabase from Resources! Check name/location! !!!!!!!!!!");
        }
        InitializeGrid();
        gridVisualArray = new GameObject[gridWidth, gridHeight];
        highlightedCells = new List<Vector2Int>();
        CreateGridVisuals();
    }
    
    public void TrySpecialReplacement(BuildingData replacementData)
    {
        if (fountainInstance == null)
        {
            Debug.LogError("无法执行替换：喷泉引用丢失。");
            return;
        }
        int replacementCost = GameManager.Instance.GetBuildCost(replacementData);
        if (GameManager.Instance.money < replacementCost)
        {
            AudioManager.PlaySfx("error", 0.8f);
            FeedbackFx.Popup(fountainInstance.transform.position + Vector3.up * 0.8f, "现金不足", new Color(1f, 0.55f, 0.45f), 1.2f);
            return;
        }

        PushUndoSnapshot();
        GameManager.Instance.AddMoney(-replacementCost);
        GameManager.Instance.totalBuildSpend += replacementCost;

        // 喷泉的模型与“海洋之心”完全不同：必须换实例，不能只换数据，
        // 否则买下最贵的建筑后画面上还是喷泉。
        BuildingInstance oldFountain = fountainInstance;
        Vector3 position = oldFountain.transform.position;
        grid.GetXY(position, out int x, out int y);

        GameObject heartGO = Instantiate(replacementData.prefab, position, Quaternion.identity, buildingParent);
        BuildingInstance heartInstance = heartGO.GetComponent<BuildingInstance>();
        if (heartInstance != null) heartInstance.Initialize(replacementData);

        PlacedObject oldPlaced = ResolvePlacedObject(oldFountain);
        FountainZone.ClearFromGrid(grid, oldFountain.GetBuildingData(), x, y, oldFountain.GetBuildingData().width, oldFountain.GetBuildingData().height, oldPlaced);
        grid.PlaceObjectOnArea(x, y, replacementData.width, replacementData.height,
            new PlacedObject(replacementData, x, y, heartInstance));

        Destroy(oldFountain.gameObject);
        fountainInstance = heartInstance;

        AudioManager.PlaySfx("build", 1f);
        AudioManager.PlaySfx("unlock", 0.7f);
        FeedbackFx.Crystal(position + Vector3.up * 0.6f, new Color(0.65f, 0.9f, 1f, 0.95f), 16, 1.4f);
        FeedbackFx.Popup(position + Vector3.up * 1.1f, "海洋之心", new Color(0.75f, 0.95f, 1f), 1.3f);
        FeedbackFx.Shake(0.07f, 0.35f);

        GameManager.Instance.RequestEnterNormalMode();
        SaveCurrentStateNow();
    }


    private void OnEnable()
    {
        GameManager.OnGameStateChanged += HandleGameStateChange;
    }

    private void OnDisable()
    {
        GameManager.OnGameStateChanged -= HandleGameStateChange;
    }

    private Vector2Int roadDragStartCell;
    private Vector2Int roadDragTargetCell;
    private BuildingInstance moveHover;

    private void Update()
    {
        if (denyFlash > 0f) denyFlash -= Time.deltaTime;
        if (ExternalInputActive)
        {
            UpdateHintFollow();
            return;
        }
        HandleUndoRedoKeys();
        if (isInBuildMode) UpdateBuildModeInput();
        else if (isInDemolishMode) UpdateDemolishInput();
        else if (isInMoveMode) UpdateMoveInput();
        UpdateHintFollow();
    }

    private void HandleUndoRedoKeys()
    {
        if (EconomyR3Mode.Enabled) return;
        if (Time.timeScale <= 0f || GameManager.Instance == null) return;
        if (!(Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)
              || Input.GetKey(KeyCode.LeftCommand) || Input.GetKey(KeyCode.RightCommand))) return;
        if (Input.GetKeyDown(KeyCode.Z))
        {
            if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) Redo();
            else Undo();
        }
        else if (Input.GetKeyDown(KeyCode.Y))
        {
            Redo();
        }
    }

    private static bool ShiftHeld => Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);

    private int previewOrientation;
    private int previewVariant;
    private bool previewManualOrientation;
    private Vector2Int previewAutoCell = new Vector2Int(-99999, -99999);

    private bool SelectedIsOrientable()
    {
        return selectedBuilding != null && (R55Orientable.Has(selectedBuilding.prefab) || R56Storefront.Has(selectedBuilding.prefab));
    }

    private bool SelectedIsStorefront()
    {
        return selectedBuilding != null && R56Storefront.Has(selectedBuilding.prefab);
    }

    private static bool IsR57Hedge(BuildingData d)
    {
        return d != null && (d.name == "r57_hedge_x_4x1" || d.name == "r57_hedge_y_1x4");
    }

    private bool SwitchR57HedgeAxis()
    {
        if (!IsR57Hedge(selectedBuilding) || buildingDatabase == null) return false;
        string other = selectedBuilding.name == "r57_hedge_x_4x1" ? "r57_hedge_y_1x4" : "r57_hedge_x_4x1";
        BuildingData od = buildingDatabase.allBuildings.FirstOrDefault(b => b != null && b.name == other);
        if (od == null) return false;
        SetSelectedBuilding(od);
        HudDirector.Toast("矮篱方向：" + od.buildingName);
        return true;
    }

    private R56Storefront SelectedStorefrontTemplate()
    {
        return selectedBuilding != null ? R56Storefront.Of(selectedBuilding.prefab) : null;
    }

    private void ResetPreviewOptions()
    {
        previewOrientation = 0;
        previewVariant = 0;
        previewManualOrientation = false;
        previewAutoCell = new Vector2Int(-99999, -99999);
    }

    private void ApplyR56PreviewState()
    {
        if (previewObject == null) return;
        R56Storefront store = previewObject.GetComponent<R56Storefront>();
        if (store != null) store.SetState(previewOrientation + 2 * previewVariant);
    }

    private string R56PreviewHint()
    {
        R56Storefront tmpl = SelectedStorefrontTemplate();
        if (tmpl != null && tmpl.R60Mode)
        {
            bool right = previewOrientation == 0 ? tmpl.SourceEntranceRight : !tmpl.SourceEntranceRight;
            string side = right ? "右" : "左";
            return tmpl.R60Stall ? "R 朝向 · 服务面：" + side : "R 朝向 · 入口：" + side;
        }
        if (tmpl != null && tmpl.R59Mode)
        {
            bool right = previewOrientation == 0 ? tmpl.SourceEntranceRight : !tmpl.SourceEntranceRight;
            return "R 朝向 · 入口：" + (right ? "右" : "左");
        }
        if (tmpl != null && tmpl.r61Mode)
            return tmpl.r61Autotile ? "R 切换孤立段方向（横/纵）" : "R 切换朝向/切轴";
        string prefix = tmpl != null ? tmpl.spritePrefix : "";
        string label = R56Storefront.VariantLabel(prefix, previewVariant);
        return "R 朝向 · V 外观（" + label + "）";
    }

    private int RecommendR56Orientation(int x, int y)
    {
        R56Storefront tmpl = SelectedStorefrontTemplate();
        if (tmpl == null || grid == null || selectedBuilding == null) return -1;
        int w = selectedBuilding.width;
        int h = selectedBuilding.height;
        float left = FaceRoadScore(x - 1, y, 0, 1, h, -1, 0);
        float right = FaceRoadScore(x, y - 1, 1, 0, w, 0, -1);
        if (Mathf.Abs(left - right) < 0.25f) return -1;
        bool wantRight = right > left;
        return wantRight == tmpl.SourceEntranceRight ? 0 : 1;
    }

    private float FaceRoadScore(int sx, int sy, int dx, int dy, int count, int outX, int outY)
    {
        float score = 0f;
        for (int i = 0; i < count; i++)
        {
            int cx = sx + dx * i;
            int cy = sy + dy * i;
            if (IsRoadCell(cx, cy)) score += 1f;
            if (IsRoadCell(cx + outX, cy + outY)) score += 0.35f;
            if (IsRoadCell(cx + outX * 2, cy + outY * 2)) score += 0.12f;
        }
        return score;
    }

    private bool IsRoadCell(int x, int y)
    {
        GridObject cell = grid != null ? grid.GetGridObject(x, y) : null;
        PlacedObject placed = cell != null ? cell.GetPlacedObject() : null;
        BuildingData data = placed != null ? placed.GetBuildingData() : null;
        return data != null && data.buildingType == BuildingType.Road;
    }

    private void UpdateBuildModeInput()
    {
        if (selectedBuilding == null) return;
        if (Input.GetKeyDown(KeyCode.Escape) || Input.GetMouseButtonDown(1))
        {
            CancelBuildInteraction();
            return;
        }
        if (Input.GetKeyDown(KeyCode.R))
        {
            if (SwitchR57HedgeAxis())
            {
            }
            else if (SelectedIsOrientable())
            {
                previewOrientation ^= 1;
                if (SelectedIsStorefront()) previewManualOrientation = true;
                if (previewObject != null)
                {
                    R55Orientable po = previewObject.GetComponent<R55Orientable>();
                    if (po != null) po.SetState(previewOrientation);
                }
                ApplyR56PreviewState();
            }
        }
        if (Input.GetKeyDown(KeyCode.V) && SelectedIsStorefront())
        {
            R56Storefront tmpl = SelectedStorefrontTemplate();
            if (tmpl != null && tmpl.VariantCount > 1 && !tmpl.R60Mode)
            {
                previewVariant = (previewVariant + 1) % tmpl.VariantCount;
                ApplyR56PreviewState();
            }
        }
        if (!isDraggingRoad) UpdateBuildPreview();
        if (R53OverUi)
        {
            if (isDraggingRoad) EndRoadDrag();
            return;
        }
        if (!isDraggingRoad && Input.GetMouseButtonDown(0))
        {
            if (selectedBuilding.buildingType == BuildingType.Road) BeginRoadDrag();
            else ConfirmPreviewPlacement(ShiftHeld);
        }
        else if (isDraggingRoad)
        {
            if (Input.GetMouseButtonUp(0)) EndRoadDrag();
            else if (Input.GetMouseButton(0)) ContinueRoadDrag();
        }
    }

    private void CancelBuildInteraction()
    {
        if (isDraggingRoad) EndRoadDrag();
        GameManager.Instance?.RequestEnterNormalMode();
    }

    private void UpdateBuildPreview()
    {
        if (selectedBuilding == null) return;
        Camera cam = Camera.main;
        Vector3 ground = Vector3.zero;
        if (cam == null || R53OverUi
            || !GroundPicker.TryScreenToGround(cam, PointerScreen, out ground))
        {
            HidePreviewAndHint();
            return;
        }

        grid.GetXY(ground, out int x, out int y);
        Vector2Int fp = PreviewFootprint;
        bool centered = ExternalCenterPointer && ExternalInputActive && !r53PointerOverride.HasValue;
        if (centered) CenterExternalCell(grid, ground, fp, ref x, ref y);
        previewPosition = new Vector2Int(x, y);
        bool inside = InsideGrid(x, y, fp.x, fp.y);
        if (inside && SelectedIsStorefront() && !previewManualOrientation && previewPosition != previewAutoCell)
        {
            previewAutoCell = previewPosition;
            int rec = RecommendR56Orientation(x, y);
            if (rec >= 0)
            {
                previewOrientation = rec;
                fp = PreviewFootprint;
                if (centered) CenterExternalCell(grid, ground, fp, ref x, ref y);
                previewPosition = new Vector2Int(x, y);
            }
            inside = InsideGrid(x, y, fp.x, fp.y);
        }
        if (previewObject == null) CreatePreview(x, y);
        else
        {
            previewObject.transform.position = grid.GetWorldPosition(x, y);
            ApplyR56PreviewState();
        }
        SetPreviewVisible(inside);

        if (!inside)
        {
            ClearHighlights();
            ClearOccluders();
            PreviewCanBuild = false;
            PreviewDenyReason = "超出地图范围";
            TintPreview(false);
            ShowHint(PreviewDenyReason, true);
            return;
        }

        bool canBuild = CanBuildSelectedAt(x, y);
        PreviewCanBuild = canBuild;
        PreviewDenyReason = canBuild ? null : DenyReasonForSelected(x, y);
        TintPreview(canBuild);
        if (!ExternalInputActive) UpdatePlacementHighlight(x, y, fp.x, fp.y);
        else ClearHighlights();
        UpdateOccludersAt(x, y, fp.x, fp.y, null);
        if (canBuild)
        {
            if (SelectedIsStorefront()) ShowHint(R56PreviewHint(), false);
            else if (IsR57Hedge(selectedBuilding)) ShowHint("按 R 切换横/纵", false);
            else if (SelectedIsOrientable()) ShowHint("按 R 切换朝向", false);
            else HideHint();
        }
        else ShowHint(PreviewDenyReason, true);
    }

    private bool CanBuildSelectedAt(int x, int y)
    {
        if (selectedBuilding == null) return false;
        Vector2Int fp = PreviewFootprint;
        if (!InsideGrid(x, y, fp.x, fp.y)) return false;
        if (EconomyR3Mode.Enabled && EconomyR3.EconomyR3Runtime.Instance != null)
            return EconomyR3.EconomyR3Runtime.Instance.CanPlaceBuildingRot(selectedBuilding, x, y, PreviewState);
        if (FountainZone.HitsInterior(x, y, fp.x, fp.y)) return false;
        if (!grid.CanBuildArea(x, y, fp.x, fp.y)) return false;
        if (FreeBuildMode.Active) return true;
        return GameManager.Instance != null && GameManager.Instance.money >= GameManager.Instance.GetBuildCost(selectedBuilding);
    }

    private bool InsideGrid(int x, int y, int w, int h)
    {
        return x >= 0 && y >= 0 && x + w <= gridWidth && y + h <= gridHeight;
    }

    // 外部指针定位：以实际占地中心对准指针（奇偶尺寸统一处理）
    private static void CenterExternalCell(GridSystem g, Vector3 ground, Vector2Int fp, ref int x, ref int y)
    {
        g.WorldToCellUnits(ground, out float gx, out float gy);
        x = Mathf.FloorToInt(gx - fp.x * 0.5f + 0.5f);
        y = Mathf.FloorToInt(gy - fp.y * 0.5f + 0.5f);
    }

    private void ConfirmPreviewPlacement(bool continuous)
    {
        if (selectedBuilding == null) { return; }
        if (!PreviewCanBuild || previewObject == null)
        {
            DenyAtPreview();
            return;
        }
        Vector2Int at = previewPosition;
        PlaceBuildingInternal(at.x, at.y, continuous, true, true);
    }

    private static void NoteR3Deny()
    {
        if (EconomyR3Mode.Enabled && EconomyR3.EconomyR3Runtime.Instance != null
            && EconomyR3.EconomyR3Runtime.Instance.engine != null)
            EconomyR3.EconomyR3Runtime.Instance.engine.NoteFailed();
    }

    private void DenyAtPreview()
    {
        Vector3 at = grid != null ? grid.GetWorldPosition(previewPosition.x, previewPosition.y) : Vector3.zero;
        string reason = string.IsNullOrEmpty(PreviewDenyReason) ? DenyReasonForSelected(previewPosition.x, previewPosition.y) : PreviewDenyReason;
        FeedbackFx.Popup(at + Vector3.up * 0.35f, reason, new Color(1f, 0.62f, 0.45f));
        ShowHint(reason, true);
        NoteR3Deny();
        DenyBuild();
    }

    private void HidePreviewAndHint()
    {
        SetPreviewVisible(false);
        ClearHighlights();
        ClearOccluders();
        HideHint();
    }

    private void UpdatePlacementHighlight(int startX, int startY, int width, int height)
    {
        ClearHighlights();
        Color legal = new Color(0.15f, 0.95f, 0.45f, 0.8f);
        Color illegal = denyFlash > 0f ? new Color(1f, 0.1f, 0.05f, 1f) : new Color(1f, 0.16f, 0.1f, 0.8f);
        for (int dx = 0; dx < width; dx++)
        {
            for (int dy = 0; dy < height; dy++)
            {
                int cx = startX + dx;
                int cy = startY + dy;
                if (cx < 0 || cy < 0 || cx >= gridWidth || cy >= gridHeight) continue;
                GameObject visual = gridVisualArray != null ? gridVisualArray[cx, cy] : null;
                if (visual == null) continue;
                GridObject cell = grid.GetGridObject(cx, cy);
                bool ok = cell != null && cell.CanBuild() && !FountainZone.IsInteriorCell(cx, cy);
                SpriteRenderer sr = visual.GetComponent<SpriteRenderer>();
                if (sr != null) sr.color = ok ? legal : illegal;
                highlightedCells.Add(new Vector2Int(cx, cy));
            }
        }
    }

    private void UpdateOccludersAt(int startX, int startY, int width, int height, BuildingInstance exclude)
    {
        var wanted = new HashSet<BuildingInstance>();
        if (grid != null && InsideGrid(startX, startY, width, height))
        {
            Vector3 p0 = grid.GetWorldPosition(startX, startY);
            Vector3 p1 = grid.GetWorldPosition(startX + width, startY);
            Vector3 p2 = grid.GetWorldPosition(startX + width, startY + height);
            Vector3 p3 = grid.GetWorldPosition(startX, startY + height);
            Vector3 center = (p0 + p1 + p2 + p3) * 0.25f;
            foreach (PlacedObject placed in grid.GetAllPlacedObjects())
            {
                BuildingInstance inst = placed != null ? placed.GetInstance() : null;
                if (inst == null || inst == exclude) continue;
                SpriteRenderer sr = inst.GetComponent<SpriteRenderer>();
                if (sr == null || sr.sprite == null) continue;
                Bounds b = sr.bounds;
                if (OverlapsPoint(b, center) || OverlapsPoint(b, p0) || OverlapsPoint(b, p1)
                    || OverlapsPoint(b, p2) || OverlapsPoint(b, p3))
                    wanted.Add(inst);
            }
        }
        if (occluders.Count > 0)
        {
            var remove = new List<BuildingInstance>();
            foreach (BuildingInstance inst in occluders) if (!wanted.Contains(inst)) remove.Add(inst);
            foreach (BuildingInstance inst in remove)
            {
                if (inst != null && inst.TryGetComponent(out BuildingFade fade)) fade.SetOccluder(false);
                occluders.Remove(inst);
            }
        }
        foreach (BuildingInstance inst in wanted)
        {
            if (occluders.Contains(inst)) continue;
            if (inst.TryGetComponent(out BuildingFade fade)) fade.SetOccluder(true);
            occluders.Add(inst);
        }
    }

    private static bool OverlapsPoint(Bounds b, Vector3 p)
    {
        return p.x >= b.min.x && p.x <= b.max.x && p.y >= b.min.y && p.y <= b.max.y;
    }

    private void ClearOccluders()
    {
        foreach (BuildingInstance inst in occluders)
            if (inst != null && inst.TryGetComponent(out BuildingFade fade)) fade.SetOccluder(false);
        occluders.Clear();
    }

    private void BeginRoadDrag()
    {
        if (selectedBuilding == null) return;
        if (!PreviewCanBuild) { DenyAtPreview(); return; }
        isDraggingRoad = true;
        roadDragUndoPushed = false;
        roadDragChanged = false;
        roadDragStartCell = previewPosition;
        roadDragTargetCell = previewPosition;
        SetPreviewVisible(false);
        TryPlaceRoadAt(previewPosition.x, previewPosition.y);
    }

    private void ContinueRoadDrag()
    {
        if (selectedBuilding == null || selectedBuilding.buildingType != BuildingType.Road) return;
        Camera cam = Camera.main;
        Vector3 ground = Vector3.zero;
        if (cam == null || GroundPicker.IsPointerOverUi()
            || !GroundPicker.TryScreenToGround(cam, Input.mousePosition, out ground)) return;
        grid.GetXY(ground, out int cx, out int cy);
        int w = Mathf.Max(1, selectedBuilding.width);
        int h = Mathf.Max(1, selectedBuilding.height);
        int nx = Mathf.RoundToInt((cx - roadDragStartCell.x) / (float)w);
        int ny = Mathf.RoundToInt((cy - roadDragStartCell.y) / (float)h);
        if (Mathf.Abs(nx) >= Mathf.Abs(ny)) ny = 0;
        else nx = 0;
        Vector2Int target = new Vector2Int(roadDragStartCell.x + nx * w, roadDragStartCell.y + ny * h);
        if (target == roadDragTargetCell) return;
        roadDragTargetCell = target;
        int steps = Mathf.Max(Mathf.Abs(nx), Mathf.Abs(ny));
        for (int i = 1; i <= steps; i++)
        {
            int tx = roadDragStartCell.x + Mathf.RoundToInt(nx * i / (float)steps) * w;
            int ty = roadDragStartCell.y + Mathf.RoundToInt(ny * i / (float)steps) * h;
            TryPlaceRoadAt(tx, ty);
        }
    }

    private bool TryPlaceRoadAt(int x, int y)
    {
        if (selectedBuilding == null) return false;
        int w = selectedBuilding.width;
        int h = selectedBuilding.height;
        bool r3 = EconomyR3Mode.Enabled && EconomyR3.EconomyR3Runtime.Instance != null;
        bool areaOk = r3 ? EconomyR3.EconomyR3Runtime.Instance.CanPlaceBuildingRot(selectedBuilding, x, y, 0)
                         : (grid.CanBuildArea(x, y, w, h) && !FountainZone.HitsInterior(x, y, w, h));
        if (!InsideGrid(x, y, w, h) || !areaOk) return false;
        if (!FreeBuildMode.Active && !r3 && GameManager.Instance.money < GameManager.Instance.GetBuildCost(selectedBuilding)) return false;
        if (!roadDragUndoPushed)
        {
            PushUndoSnapshot();
            roadDragUndoPushed = true;
        }
        if (!PlaceBuildingInternal(x, y, true, false, false)) return false;
        roadDragChanged = true;
        return true;
    }

    private void EndRoadDrag()
    {
        if (!isDraggingRoad) return;
        isDraggingRoad = false;
        if (roadDragChanged) SaveCurrentStateNow();
        roadDragChanged = false;
        roadDragUndoPushed = false;
        if (isInBuildMode && selectedBuilding != null && previewObject != null)
            UpdateBuildPreview();
    }

    private void UpdateDemolishInput()
    {
        if (Input.GetKeyDown(KeyCode.Escape) || Input.GetMouseButtonDown(1))
        {
            ExitDemolishMode();
            return;
        }
        if (GameManager.Instance == null || GameManager.Instance.CurrentState != GameState.Normal)
        {
            ExitDemolishMode();
            return;
        }
        bool overUi = R53OverUi;
        BuildingInstance hover = overUi ? null : PickBuildingAtScreen(PointerScreen);
        if (Input.GetMouseButtonDown(0) && !overUi)
        {
            demolishPointerDown = true;
            demolishPointerDownPos = Input.mousePosition;
            lastDraggedDemolish = null;
            Vector3 ground = Vector3.zero;
            if (hover != null && GroundPicker.TryScreenToGround(Camera.main, Input.mousePosition, out ground))
                HandleTapInDemolishMode(ground, hover);
        }
        if (demolishPointerDown && Input.GetMouseButton(0) && hover != null
            && ((Vector2)Input.mousePosition - demolishPointerDownPos).sqrMagnitude > 64f
            && hover != lastDraggedDemolish)
        {
            PlacedObject po = ResolvePlacedObject(hover);
            if (po != null && po != demolishCandidate)
            {
                ClearDemolishCandidate();
                Demolish(po);
                lastDraggedDemolish = hover;
            }
        }
        if (Input.GetMouseButtonUp(0))
        {
            demolishPointerDown = false;
            lastDraggedDemolish = null;
        }
    }

    public void ToggleMoveMode()
    {
        if (isInMoveMode) ExitMoveMode();
        else EnterMoveMode();
    }

    public void EnterMoveMode()
    {
        if (GameManager.Instance == null) return;
        if (GameManager.Instance.CurrentState == GameState.Building)
            GameManager.Instance.RequestEnterNormalMode();
        if (GameManager.Instance.CurrentState != GameState.Normal) return;
        if (isInDemolishMode) ExitDemolishMode();
        DestroyPreview();
        isInMoveMode = true;
        if (!ExternalInputActive) ShowGridVisual();
        HudDirector.Toast("移动模式：拖动建筑到新位置 · 右键/ESC 退出");
    }

    public void ExitMoveMode()
    {
        if (carried != null) CancelCarryInternal(true);
        if (moveHover != null && moveHover.TryGetComponent(out BuildingFade hoverFade)) hoverFade.SetHovered(false);
        moveHover = null;
        bool wasMove = isInMoveMode;
        isInMoveMode = false;
        ClearHighlights();
        ClearOccluders();
        HideHint();
        if (wasMove && !isInBuildMode) HideGridVisual();
    }

    private void UpdateMoveInput()
    {
        if (GameManager.Instance == null || GameManager.Instance.CurrentState != GameState.Normal)
        {
            ExitMoveMode();
            return;
        }
        if (carried == null)
        {
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetMouseButtonDown(1))
            {
                ExitMoveMode();
                return;
            }
            bool overUi = R53OverUi;
            BuildingInstance hover = overUi ? null : PickBuildingAtScreen(PointerScreen);
            if (hover != moveHover)
            {
                if (moveHover != null && moveHover.TryGetComponent(out BuildingFade oldFade)) oldFade.SetHovered(false);
                moveHover = hover;
                if (moveHover != null && moveHover.TryGetComponent(out BuildingFade newFade)) newFade.SetHovered(true);
            }
            if (Input.GetMouseButtonDown(0) && !overUi && hover != null) BeginCarry(hover);
            return;
        }

        if (Input.GetKeyDown(KeyCode.Escape) || Input.GetMouseButtonDown(1))
        {
            CancelCarryInternal(true);
            ExitMoveMode();
            return;
        }
        if (Input.GetKeyDown(KeyCode.R))
        {
            R56Storefront cs = carried.instance.GetComponent<R56Storefront>();
            if (cs != null) cs.ToggleOrientation();
            else
            {
                R55Orientable co = carried.instance.GetComponent<R55Orientable>();
                if (co != null) co.Toggle();
            }
        }
        UpdateCarryPreview();
        if (Input.GetMouseButtonUp(0))
        {
            bool moved = carried.targetCell.x != carried.originX || carried.targetCell.y != carried.originY;
            if (moved && PreviewCanBuild) CommitCarry();
            else
            {
                CancelCarryInternal(true);
                ExitMoveMode();
            }
        }
    }

    private void BeginCarry(BuildingInstance instance)
    {
        if (instance == null || grid == null) return;
        BuildingData data = instance.GetBuildingData();
        PlacedObject placed = ResolvePlacedObject(instance);
        if (data == null || placed == null) return;
        bool freeBuild = FreeBuildMode.Active;
        if (!freeBuild && ((fountainBuildingData != null && data == fountainBuildingData) || data.isSpecialReplacement
            || (EconomyR3Mode.Enabled && EconomyR3.EconomyR3Runtime.Instance != null && EconomyR3.EconomyR3Runtime.Instance.IsGift(instance))))
        {
            AudioManager.PlaySfx("error", 0.7f);
            FeedbackFx.Popup(instance.transform.position + Vector3.up * 0.4f, "不能移动这栋建筑", new Color(1f, 0.62f, 0.5f));
            NoteR3Deny();
            return;
        }
        Vector3 ground = Vector3.zero;
        if (Camera.main == null || !GroundPicker.TryScreenToGround(Camera.main, PointerScreen, out ground)) return;
        grid.GetXY(ground, out int cx, out int cy);
        if (moveHover != null && moveHover.TryGetComponent(out BuildingFade hoverFade)) hoverFade.SetHovered(false);
        moveHover = null;

        R56Storefront carryStore = instance.GetComponent<R56Storefront>();
        Vector2Int originFp = R56Storefront.FootprintOfInstance(instance, data);
        CarriedBuilding c = new CarriedBuilding
        {
            instance = instance,
            placed = placed,
            originX = placed.GetOriginX(),
            originY = placed.GetOriginY(),
            originState = carryStore != null ? carryStore.State : 0,
            originOrientState = instance.GetComponent<R55Orientable>() != null ? instance.GetComponent<R55Orientable>().State : 0,
            originW = originFp.x,
            originH = originFp.y,
            grabCell = new Vector2Int(cx, cy),
            targetCell = new Vector2Int(placed.GetOriginX(), placed.GetOriginY()),
            before = CaptureSnapshot()
        };
        SpriteRenderer sr = instance.GetComponent<SpriteRenderer>();
        if (sr != null)
        {
            c.rendererColor = sr.color;
            c.sortingOrder = sr.sortingOrder;
        }
        c.colliders = instance.GetComponentsInChildren<Collider>(true);
        c.colliderEnabled = new bool[c.colliders.Length];
        for (int i = 0; i < c.colliders.Length; i++)
        {
            c.colliderEnabled[i] = c.colliders[i].enabled;
            c.colliders[i].enabled = false;
        }
        c.flicker = instance.GetComponent<BuildingBurnFlicker>();
        if (c.flicker != null) c.flicker.enabled = false;
        FountainZone.ClearFromGrid(grid, data, c.originX, c.originY, c.originW, c.originH, placed);
        carried = c;
        UpdateCarryPreview();
    }

    private void UpdateCarryPreview()
    {
        if (carried == null) return;
        BuildingData data = carried.instance.GetBuildingData();
        Camera cam = Camera.main;
        Vector3 ground = Vector3.zero;
        if (cam == null || R53OverUi
            || !GroundPicker.TryScreenToGround(cam, PointerScreen, out ground))
        {
            PreviewCanBuild = false;
            PreviewDenyReason = "移动光标到地面";
            ApplyCarryTint(false);
            HideHint();
            return;
        }
        grid.GetXY(ground, out int cx, out int cy);
        int tx = cx + (carried.originX - carried.grabCell.x);
        int ty = cy + (carried.originY - carried.grabCell.y);
        carried.targetCell = new Vector2Int(tx, ty);
        carried.instance.transform.position = grid.GetWorldPosition(tx, ty);
        SpriteRenderer sr = carried.instance.GetComponent<SpriteRenderer>();
        if (sr != null) sr.sortingOrder = 60000;

        Vector2Int fp = R56Storefront.FootprintOfInstance(carried.instance, data);
        bool r3 = EconomyR3Mode.Enabled && EconomyR3.EconomyR3Runtime.Instance != null;
        bool valid = InsideGrid(tx, ty, fp.x, fp.y)
                     && (r3 ? EconomyR3.EconomyR3Runtime.Instance.CanMoveTo(carried.instance, tx, ty)
                            : (grid.CanBuildArea(tx, ty, fp.x, fp.y) && !FountainZone.HitsInterior(tx, ty, fp.x, fp.y)));
        PreviewCanBuild = valid;
        PreviewDenyReason = valid ? null : (r3
            ? EconomyR3.EconomyR3Runtime.Instance.MoveDenyReason(carried.instance, tx, ty)
            : BuildDenyReasonFor(tx, ty, fp.x, fp.y));
        ApplyCarryTint(valid);
        if (!ExternalInputActive) UpdatePlacementHighlight(tx, ty, fp.x, fp.y);
        else ClearHighlights();
        UpdateOccludersAt(tx, ty, fp.x, fp.y, carried.instance);
        if (valid) HideHint();
        else ShowHint(PreviewDenyReason, true);
    }

    private void ApplyCarryTint(bool valid)
    {
        if (carried == null) return;
        SpriteRenderer sr = carried.instance.GetComponent<SpriteRenderer>();
        if (sr == null) return;
        sr.color = valid ? new Color(1f, 1f, 1f, 0.8f) : new Color(1f, 0.55f, 0.5f, 0.68f);
    }

    private void RestoreCarriedVisual(CarriedBuilding c)
    {
        if (c == null || c.instance == null) return;
        SpriteRenderer sr = c.instance.GetComponent<SpriteRenderer>();
        if (sr != null)
        {
            sr.color = c.rendererColor;
            sr.sortingOrder = c.sortingOrder;
        }
        if (c.colliders != null)
        {
            for (int i = 0; i < c.colliders.Length; i++)
                if (c.colliders[i] != null) c.colliders[i].enabled = c.colliderEnabled[i];
        }
        if (c.flicker != null) c.flicker.enabled = true;
    }

    private bool CommitCarry()
    {
        if (carried == null) return false;
        CarriedBuilding c = carried;
        BuildingData data = c.instance.GetBuildingData();
        Vector2Int target = c.targetCell;
        if (EconomyR3Mode.Enabled && EconomyR3.EconomyR3Runtime.Instance != null
            && !EconomyR3.EconomyR3Runtime.Instance.EngineMove(c.instance, target.x, target.y))
        {
            Debug.LogWarning("[R3] move rejected by engine: " + data.name + " -> " + target);
            NoteR3Deny();
            CancelCarryInternal(true);
            ExitMoveMode();
            return false;
        }
        carried = null;
        PushExistingUndoSnapshot(c.before);
        Vector2Int fp = R56Storefront.FootprintOfInstance(c.instance, data);
        c.instance.transform.position = grid.GetWorldPosition(target.x, target.y);
        c.instance.transform.rotation = Quaternion.identity;
        FountainZone.RegisterOnGrid(grid, data, target.x, target.y, fp.x, fp.y, c.instance);
        RestoreCarriedVisual(c);
        RefreshSortOrder(c.instance);
        c.instance.UpdateRoadConnectionStatus();
        if (data.buildingType == BuildingType.Road) c.instance.RefreshRoadSprite();
        NotifyNeighborsOfRoadPlacement(target.x, target.y, fp.x, fp.y);
        NotifyNeighborsOfRoadPlacement(c.originX, c.originY, c.originW, c.originH);
        RefreshRoadStyleFor(data);
        R57RoadStyle.RefreshAroundRect(grid, target.x, target.y, fp.x, fp.y);
        R57RoadStyle.RefreshAroundRect(grid, c.originX, c.originY, c.originW, c.originH);
        EconomyMath.InvalidateLocalDemand();
        GameManager.Instance?.RecalculatePopulation();
        AudioManager.PlaySfx("build", 0.8f, 1.02f);
        FeedbackFx.Crystal(c.instance.transform.position + Vector3.up * 0.25f,
            new Color(0.82f, 0.95f, 0.9f, 0.9f), 7, 0.6f);
        SaveCurrentStateNow();
        ClearHighlights();
        HideHint();
        ClearOccluders();
        isInMoveMode = false;
        HideGridVisual();
        return true;
    }

    private void CancelCarryInternal(bool restore)
    {
        if (carried == null) return;
        CarriedBuilding c = carried;
        BuildingData data = c.instance.GetBuildingData();
        carried = null;
        if (restore && data != null && grid != null)
        {
            R56Storefront store = c.instance.GetComponent<R56Storefront>();
            if (store != null) store.SetState(c.originState);
            R55Orientable po = c.instance.GetComponent<R55Orientable>();
            if (po != null) po.SetState(c.originOrientState);
            c.instance.transform.position = grid.GetWorldPosition(c.originX, c.originY);
            c.instance.transform.rotation = Quaternion.identity;
            FountainZone.RegisterOnGrid(grid, data, c.originX, c.originY, c.originW, c.originH, c.instance);
            RestoreCarriedVisual(c);
            RefreshSortOrder(c.instance);
            c.instance.UpdateRoadConnectionStatus();
            if (data.buildingType == BuildingType.Road) c.instance.RefreshRoadSprite();
            NotifyNeighborsOfRoadPlacement(c.originX, c.originY, c.originW, c.originH);
            RefreshRoadStyleFor(data);
            R57RoadStyle.RefreshAroundRect(grid, c.originX, c.originY, c.originW, c.originH);
            EconomyMath.InvalidateLocalDemand();
            GameManager.Instance?.RecalculatePopulation();
        }
        ClearHighlights();
        HideHint();
        ClearOccluders();
    }

    private static void RefreshSortOrder(BuildingInstance inst)
    {
        if (inst != null && inst.TryGetComponent(out IsometricSorter sorter)) sorter.UpdateSortOrder();
    }

    private static readonly Dictionary<Sprite, byte[]> alphaMasks = new Dictionary<Sprite, byte[]>();

    // 逐像素透明判定：避免被前排建筑贴图的透明角落挡掉点击
    public static bool SpriteAlphaHit(SpriteRenderer sr, Vector3 world)
    {
        Sprite sp = sr.sprite;
        Texture2D tex = sp.texture;
        if (tex == null || !tex.isReadable) return true;
        if (!alphaMasks.TryGetValue(sp, out byte[] mask))
        {
            Color32[] px = tex.GetPixels32();
            mask = new byte[px.Length];
            for (int i = 0; i < px.Length; i++) mask[i] = px[i].a;
            alphaMasks[sp] = mask;
        }
        Vector3 local = sr.transform.InverseTransformPoint(world);
        Bounds lb = sp.bounds;
        float u = (local.x - lb.min.x) / lb.size.x;
        float v = (local.y - lb.min.y) / lb.size.y;
        if (u < 0f || u > 1f || v < 0f || v > 1f) return false;
        Rect tr = sp.textureRect;
        int pxX = Mathf.Clamp((int)(tr.x + u * tr.width), 0, tex.width - 1);
        int pxY = Mathf.Clamp((int)(tr.y + v * tr.height), 0, tex.height - 1);
        return mask[pxY * tex.width + pxX] > 24;
    }

    private static void TryArtHit(SpriteRenderer sr, Vector3 ground, ref bool hit, ref int order)
    {
        if (sr == null || sr.sprite == null) return;
        Bounds b = sr.bounds;
        if (ground.x < b.min.x || ground.x > b.max.x || ground.y < b.min.y || ground.y > b.max.y) return;
        if (!SpriteAlphaHit(sr, ground)) return;
        hit = true;
        if (sr.sortingOrder > order) order = sr.sortingOrder;
    }

    public void PickPointerTargets(Vector2 screenPosition, out BuildingInstance top, out BuildingInstance solid)
    {
        top = null;
        solid = null;
        if (grid == null || Camera.main == null) return;
        if (!GroundPicker.TryScreenToGround(Camera.main, screenPosition, out Vector3 ground)) return;
        grid.WorldToCellUnits(ground, out float tapX, out float tapY);
        BuildingInstance best = null;
        int bestOrder = int.MinValue;
        bool bestOwns = false;
        BuildingInstance bestSolid = null;
        int bestSolidOrder = int.MinValue;
        bool bestSolidOwns = false;
        foreach (PlacedObject placed in grid.GetAllPlacedObjects())
        {
            BuildingInstance inst = placed != null ? placed.GetInstance() : null;
            if (inst == null || (carried != null && inst == carried.instance)) continue;
            // 命中优先级：占地格归属 > 排序层；避免邻栋屋檐抢走中心点击
            bool owns = false;
            BuildingData data = inst.GetBuildingData();
            if (data != null)
            {
                Vector2Int fp = R56Storefront.FootprintOfInstance(inst, data);
                grid.WorldToCellUnits(inst.transform.position, out float ix, out float iy);
                int ax = Mathf.RoundToInt(ix), ay = Mathf.RoundToInt(iy);
                owns = tapX >= ax && tapX < ax + fp.x && tapY >= ay && tapY < ay + fp.y;
            }
            SpriteRenderer main = inst.GetComponent<SpriteRenderer>();
            int hitOrder = int.MinValue;
            bool artHit = false;
            // 施工中主图被禁用，命中可见的施工/脚手架/气泡子图
            if (main != null && main.enabled) TryArtHit(main, ground, ref artHit, ref hitOrder);
            for (int ci = 0; ci < inst.transform.childCount; ci++)
            {
                Transform ch = inst.transform.GetChild(ci);
                string cn = ch.name;
                if (cn != "[R123Construction]" && cn != "Scaffold" && cn.IndexOf("Bubble", System.StringComparison.OrdinalIgnoreCase) < 0) continue;
                SpriteRenderer csr = ch.GetComponent<SpriteRenderer>();
                if (csr != null && csr.enabled && csr.gameObject.activeInHierarchy) TryArtHit(csr, ground, ref artHit, ref hitOrder);
            }
            // 点在建筑占地上也算命中，避免透明边缘/屋顶处点不到
            if (!artHit && !owns) continue;
            if (hitOrder == int.MinValue) hitOrder = main != null ? main.sortingOrder : 0;
            if (owns)
            {
                if (!bestOwns || hitOrder > bestOrder) { best = inst; bestOrder = hitOrder; bestOwns = true; }
                if (inst.GetComponent<R54TreeVisual>() == null && (!bestSolidOwns || hitOrder > bestSolidOrder))
                { bestSolid = inst; bestSolidOrder = hitOrder; bestSolidOwns = true; }
            }
            else
            {
                if (!bestOwns && hitOrder > bestOrder) { best = inst; bestOrder = hitOrder; }
                if (!bestSolidOwns && hitOrder > bestSolidOrder && inst.GetComponent<R54TreeVisual>() == null)
                { bestSolid = inst; bestSolidOrder = hitOrder; }
            }
        }
        top = best;
        solid = bestSolid;
    }

    public BuildingInstance PickBuildingAtScreen(Vector2 screenPosition)
    {
        BuildingInstance best, bestSolid;
        PickPointerTargets(screenPosition, out best, out bestSolid);
        if (best != null)
        {
            R54TreeVisual tree = best.GetComponent<R54TreeVisual>();
            if (tree != null && bestSolid != null && bestSolid != best)
            {
                int bestOrder = best.GetComponent<SpriteRenderer>() != null ? best.GetComponent<SpriteRenderer>().sortingOrder : 0;
                int solidOrder = bestSolid.GetComponent<SpriteRenderer>() != null ? bestSolid.GetComponent<SpriteRenderer>().sortingOrder : 0;
                if (solidOrder < bestOrder)
                {
                    tree.SetOcclusionFaded(true);
                    return bestSolid;
                }
            }
        }
        return best;
    }

    private LayoutSnapshot CaptureSnapshot()
    {
        LayoutSnapshot snap = new LayoutSnapshot
        {
            buildings = new List<BuildingSaveData>(),
            money = GameManager.Instance != null ? GameManager.Instance.money : 0,
            goods = GameManager.Instance != null ? GameManager.Instance.goods : 0
        };
        if (grid != null)
        {
            foreach (BuildingSaveData data in GetPlacedBuildingsSaveData())
                if (data != null) snap.buildings.Add(CloneSaveData(data));
        }
        return snap;
    }

    private static BuildingSaveData CloneSaveData(BuildingSaveData s)
    {
        return new BuildingSaveData
        {
            buildingName = s.buildingName,
            gridX = s.gridX,
            gridY = s.gridY,
            currentState = s.currentState,
            timer = s.timer,
            stockCounter = s.stockCounter,
            cropType = s.cropType,
            constructionStage = s.constructionStage,
            rotation = s.rotation
        };
    }

    private void PushUndoSnapshot()
    {
        if (grid == null) return;
        PushExistingUndoSnapshot(CaptureSnapshot());
    }

    private void PushExistingUndoSnapshot(LayoutSnapshot snapshot)
    {
        undoStack.Add(snapshot);
        if (undoStack.Count > UndoLimit) undoStack.RemoveAt(0);
        redoStack.Clear();
    }

    public bool Undo()
    {
        if (EconomyR3Mode.Enabled) return false;
        if (undoStack.Count == 0 || GameManager.Instance == null) return false;
        if (isDraggingRoad) EndRoadDrag();
        LayoutSnapshot current = CaptureSnapshot();
        LayoutSnapshot prev = undoStack[undoStack.Count - 1];
        undoStack.RemoveAt(undoStack.Count - 1);
        redoStack.Add(current);
        ApplySnapshot(prev);
        SaveCurrentStateNow();
        HudDirector.Toast("已撤销");
        return true;
    }

    public bool Redo()
    {
        if (EconomyR3Mode.Enabled) return false;
        if (redoStack.Count == 0 || GameManager.Instance == null) return false;
        if (isDraggingRoad) EndRoadDrag();
        LayoutSnapshot current = CaptureSnapshot();
        LayoutSnapshot next = redoStack[redoStack.Count - 1];
        redoStack.RemoveAt(redoStack.Count - 1);
        undoStack.Add(current);
        ApplySnapshot(next);
        SaveCurrentStateNow();
        HudDirector.Toast("已重做");
        return true;
    }

    private void ExitInteractionModesForLoad()
    {
        if (carried != null) CancelCarryInternal(true);
        ExitMoveMode();
        ExitDemolishMode();
        ExitBuildMode();
        DestroyPreview();
        if (GameManager.Instance != null && GameManager.Instance.CurrentState != GameState.Normal)
            GameManager.Instance.RequestEnterNormalMode();
    }

    private void ApplySnapshot(LayoutSnapshot snap)
    {
        ExitInteractionModesForLoad();
        ClearDemolishCandidate();
        ClearOccluders();
        ClearHighlights();
        HideHint();
        List<BuildingSaveData> buildings = snap.buildings != null
            ? snap.buildings.Select(CloneSaveData).ToList()
            : new List<BuildingSaveData>();
        LoadBuildingsFromSave(buildings);
        GameManager.Instance.money = snap.money;
        GameManager.Instance.goods = snap.goods;
        if (GameManager.Instance.uiManager != null)
            GameManager.Instance.uiManager.UpdateAllDisplays(snap.money, snap.goods);
    }

    public void ClearIsland()
    {
        if (!FreeBuildMode.Active || !CanClearIsland) return;
        PushUndoSnapshot();
        DestroyPreview();
        LoadBuildingsFromSave(new List<BuildingSaveData>());
        SaveCurrentStateNow();
        HudDirector.Toast("已清空岛屿 · Ctrl+Z 可撤销");
    }

    public void SaveLayoutNow()
    {
        if (!FreeBuildMode.Active)
        {
            SaveCurrentStateNow();
            HudDirector.Toast("进度已保存");
            return;
        }
        FreeBuildLayout layout = new FreeBuildLayout { buildings = GetPlacedBuildingsSaveData() };
        SaveManager.SaveFreeBuildSlot(layout);
        SaveCurrentStateNow();
        HudDirector.Toast("自由建造布局已保存");
    }

    public void LoadSavedLayout()
    {
        if (!FreeBuildMode.Active || grid == null) return;
        FreeBuildLayout layout = SaveManager.LoadFreeBuildSlot();
        if (layout == null)
        {
            HudDirector.Toast("没有已保存的布局");
            return;
        }
        PushUndoSnapshot();
        ExitInteractionModesForLoad();
        BuildMenuUI menu = FindObjectOfType<BuildMenuUI>();
        if (menu != null) menu.CloseMenuIfOpen();
        LoadBuildingsFromSave(layout.buildings ?? new List<BuildingSaveData>());
        SaveCurrentStateNow();
        HudDirector.Toast("已读取保存的布局");
    }

    public bool LoadLayoutPreset(string path)
    {
        if (string.IsNullOrEmpty(path) || !System.IO.File.Exists(path)) return false;
        FreeBuildLayout layout = SaveManager.LoadFreeBuildLayoutFromFile(path);
        if (layout == null) return false;
        PushUndoSnapshot();
        ExitInteractionModesForLoad();
        BuildMenuUI menu = FindObjectOfType<BuildMenuUI>();
        if (menu != null) menu.CloseMenuIfOpen();
        // R58：测试布局/导入沿用同一地形判定，非法条目拒绝而不是绕过
        r58StrictLoad = true;
        try { LoadBuildingsFromSave(layout.buildings ?? new List<BuildingSaveData>()); }
        finally { r58StrictLoad = false; }
        SaveCurrentStateNow();
        return true;
    }

    public int R58LastRejected { get; private set; }
    private bool r58StrictLoad;

    private void SaveCurrentStateNow()
    {
        if (GameManager.Instance == null || grid == null) return;
        if (FreeBuildMode.Active)
        {
            FreeBuildLayout layout = new FreeBuildLayout { buildings = GetPlacedBuildingsSaveData() };
            SaveManager.SaveFreeBuildLayout(layout);
        }
        else
        {
            GameManager.Instance.SaveGameState();
        }
    }

    private void OnApplicationQuit()
    {
        if (FreeBuildMode.Active && !IsCarrying && grid != null) SaveCurrentStateNow();
    }

    private void EnsureHint()
    {
        if (hintRoot != null) return;
        UIManager ui = UIManager.Instance;
        Canvas canvas = ui != null && ui.MainCanvas != null ? ui.MainCanvas : FindObjectOfType<Canvas>();
        if (canvas == null) return;
        Transform parent = ui != null && ui.InGameUIParent != null ? ui.InGameUIParent : canvas.transform;
        hintRoot = UiKit.CreateRect("PlacementHint", parent);
        hintRoot.sizeDelta = new Vector2(360f, 44f);
        UnityEngine.UI.Image bg = UiKit.AddImage(hintRoot, TownSkin.Pill, Color.white, true);
        bg.type = UnityEngine.UI.Image.Type.Sliced;
        hintText = TownSkin.MakeText(hintRoot, "Text", "", 22f, Vector2.zero,
            new Vector2(340f, 36f), new Color(1f, 0.92f, 0.82f), TextAlignmentOptions.Center);
        hintText.enableWordWrapping = false;
        hintRoot.gameObject.SetActive(false);
    }

    private void ShowHint(string text, bool danger)
    {
        if (string.IsNullOrEmpty(text)) { HideHint(); return; }
        EnsureHint();
        if (hintRoot == null || hintText == null) return;
        if (!hintRoot.gameObject.activeSelf) hintRoot.gameObject.SetActive(true);
        hintText.text = text;
        hintText.color = danger ? new Color(1f, 0.78f, 0.66f) : new Color(0.8f, 1f, 0.92f);
    }

    private void HideHint()
    {
        if (hintRoot != null && hintRoot.gameObject.activeSelf) hintRoot.gameObject.SetActive(false);
    }

    private void UpdateHintFollow()
    {
        if (hintRoot == null || !hintRoot.gameObject.activeSelf) return;
        RectTransform parentRect = hintRoot.parent as RectTransform;
        if (parentRect == null) return;
        Canvas canvas = hintRoot.GetComponentInParent<Canvas>();
        Camera uiCam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parentRect, Input.mousePosition, uiCam, out Vector2 local)) return;
        local += new Vector2(0f, -34f);
        float halfW = hintRoot.sizeDelta.x * 0.5f;
        float halfH = hintRoot.sizeDelta.y * 0.5f;
        Rect pr = parentRect.rect;
        local.x = Mathf.Clamp(local.x, pr.xMin + halfW + 8f, pr.xMax - halfW - 8f);
        local.y = Mathf.Clamp(local.y, pr.yMin + halfH + 8f, pr.yMax - halfH - 8f);
        hintRoot.anchoredPosition = local;
    }
    
    // 从BuildableArea初始化网格系统
    private void InitializeGrid()
    {
        bool[,] buildableMap = new bool[gridWidth, gridHeight];
        var tempGrid = new GridSystem(gridWidth, gridHeight, cellSize, gridOrigin, transform, null);
        // R58：按完整占地菱形落在 flat_grass 内判定；其余模式保持旧的中心点判定
        bool r58 = R58LabRuntime.IsEnabled;
        if (r58) R58Zoning.EnsureLoaded();
        Vector3 halfCell = transform.TransformVector(new Vector3(cellSize, cellSize, 0)) * 0.5f;
        for (int x = 0; x < gridWidth; x++)
        {
            for (int y = 0; y < gridHeight; y++)
            {
                if (r58)
                {
                    buildableMap[x, y] = R58Zoning.CellOk(tempGrid, x, y);
                }
                else
                {
                    Vector3 cellCenter = tempGrid.GetWorldPosition(x, y) + halfCell;
                    buildableMap[x, y] = buildableArea.IsWorldPointInside(cellCenter);
                }
            }
        }
        grid = new GridSystem(gridWidth, gridHeight, cellSize, gridOrigin, transform, buildableMap);
    }

    // 处理来自CameraController的点击事件，在建造模式下尝试放置建筑
    public void HandleTapOnGrid(Vector3 worldPosition)
    {
        if (!isInBuildMode || selectedBuilding == null) return;
        if (!TryGetTargetCell(worldPosition, out int x, out int y))
        {
            FeedbackFx.Popup(worldPosition + Vector3.up * 0.3f, "超出地图范围",
                new Color(1f, 0.62f, 0.45f));
            DenyBuild();
            return;
        }

        Vector2Int tapFp = PreviewFootprint;
        bool canBuild = EconomyR3Mode.Enabled && EconomyR3.EconomyR3Runtime.Instance != null
            ? EconomyR3.EconomyR3Runtime.Instance.CanPlaceBuildingRot(selectedBuilding, x, y, PreviewState)
            : (grid.CanBuildArea(x, y, tapFp.x, tapFp.y) && !FountainZone.HitsInterior(x, y, tapFp.x, tapFp.y));
        if (!canBuild)
        {
            // 只闪红不够：告诉玩家是越界还是已经占了
            FeedbackFx.Popup(grid.GetWorldPosition(x, y) + Vector3.up * 0.35f,
                BuildDenyReason(x, y), new Color(1f, 0.62f, 0.45f));
            NoteR3Deny();
            DenyBuild();
            return;
        }

        // 还没有虚影（触屏第一次点）：先把它放下来，不直接建造
        if (previewObject == null)
        {
            CreatePreview(x, y);
            HideGridVisual();
            return;
        }

        // 已经有虚影：点在虚影范围内就是确认建造，点别处只是把它挪过去
        bool insidePreview = x >= previewPosition.x && x < previewPosition.x + tapFp.x &&
                             y >= previewPosition.y && y < previewPosition.y + tapFp.y;

        if (insidePreview)
        {
            Vector2Int placeAt = previewPosition;
            DestroyPreview();
            PlaceBuilding(placeAt.x, placeAt.y);
            return;
        }

        previewObject.transform.position = grid.GetWorldPosition(x, y);
        previewPosition = new Vector2Int(x, y);
    }

    // 在指定网格坐标放置建筑
    public void NoteR3Denied() { NoteR3Deny(); }

    private void PlaceBuilding(int startX, int startY)
    {
        PlaceBuildingInternal(startX, startY, false, true, true);
    }

    private bool PlaceBuildingInternal(int startX, int startY, bool forceContinuous, bool saveNow, bool pushUndo)
    {
        if (selectedBuilding == null) return false;

        // 先存一份：RequestEnterNormalMode() 会触发状态变化，
        // BuildManager 自己的 HandleGameStateChange 会把 selectedBuilding 置空。
        BuildingData placingBuilding = selectedBuilding;

        // 这个点就是 (startX, startY) 格子的左下角顶点
        Vector3 placementPosition = grid.GetWorldPosition(startX, startY);

        Vector2Int zoneFp = R56Storefront.Footprint(placingBuilding, PreviewState);
        if (FountainZone.HitsInterior(startX, startY, zoneFp.x, zoneFp.y))
        {
            AudioManager.PlaySfx("error", 0.8f);
            FeedbackFx.Popup(placementPosition + Vector3.up * 0.5f, FountainZone.DenyReason, new Color(1f, 0.55f, 0.45f));
            NoteR3Deny();
            return false;
        }

        bool freeBuild = FreeBuildMode.Active;
        bool r3 = EconomyR3Mode.Enabled && EconomyR3.EconomyR3Runtime.Instance != null;
        int buildCost = GameManager.Instance.GetBuildCost(selectedBuilding);
        // R3 模式由引擎校验余额，HUD 现金可能滞后一个同步周期
        if (!freeBuild && !r3 && GameManager.Instance.money < buildCost)
        {
            Debug.LogWarning($"金钱不足，无法建造 {selectedBuilding.name}：需要 {buildCost}，当前 {GameManager.Instance.money}。");
            AudioManager.PlaySfx("error", 0.8f);
            FeedbackFx.Popup(placementPosition + Vector3.up * 0.5f, "现金不足", new Color(1f, 0.55f, 0.45f));
            ExitBuildMode();
            GameManager.Instance.RequestEnterNormalMode();
            return false;
        }
        int r3Uid = -1;
        if (r3)
        {
            r3Uid = EconomyR3.EconomyR3Runtime.Instance.EnginePlace(placingBuilding, startX, startY, PreviewState);
            if (r3Uid < 0)
            {
                AudioManager.PlaySfx("error", 0.8f);
                FeedbackFx.Popup(placementPosition + Vector3.up * 0.5f,
                    EconomyR3.EconomyR3Runtime.Instance.DenyReasonRot(placingBuilding, startX, startY, PreviewState),
                    new Color(1f, 0.55f, 0.45f));
                NoteR3Deny();
                ExitBuildMode();
                GameManager.Instance.RequestEnterNormalMode();
                return false;
            }
        }
        if (pushUndo) PushUndoSnapshot();

        // 实例化建筑，它的Pivot(底部中心)会被精确地放置在 placementPosition 上
        GameObject buildingGO = Instantiate(selectedBuilding.prefab, placementPosition, Quaternion.identity, buildingParent);
        R55Orientable placedOrient = buildingGO.GetComponent<R55Orientable>();
        if (placedOrient != null && placingBuilding == selectedBuilding) placedOrient.SetState(previewOrientation);
        R56Storefront placedStore = buildingGO.GetComponent<R56Storefront>();
        if (placedStore != null && placingBuilding == selectedBuilding)
            placedStore.SetState(previewOrientation + 2 * previewVariant);

        BuildingInstance buildingInstance = buildingGO.GetComponent<BuildingInstance>();
        if (buildingInstance != null)
        {
            if (r3)
            {
                EconomyR3.EconomyR3Runtime.Instance.BindPlaced(buildingInstance, placingBuilding, r3Uid);
                buildingInstance.PlayPlacementPop();
            }
            else
            {
                buildingInstance.Initialize(selectedBuilding);
                // 自由建造时间暂停，跳过工地直接成景
                if (freeBuild) buildingInstance.ApplyConstructionStage(-1);
                else buildingInstance.BeginConstruction();
                buildingInstance.PlayPlacementPop();
            }
        }
        else
        {
            Debug.LogError($"放置的建筑 {selectedBuilding.name} 的Prefab上没有找到 BuildingInstance 脚本！");
        }
        if (!freeBuild && !r3)
        {
            GameManager.Instance.AddMoney(-buildCost);
            GameManager.Instance.totalBuildSpend += buildCost;
        }
        AudioManager.PlaySfx("build", 0.9f);
        FeedbackFx.Crystal(placementPosition + Vector3.up * 0.2f, new Color(0.9f, 0.82f, 0.64f, 0.9f), 9, 0.9f);
        FeedbackFx.Shake(0.022f, 0.12f);
        Vector2Int placeFp = R56Storefront.Footprint(placingBuilding, PreviewState);
        FountainZone.RegisterOnGrid(grid, placingBuilding, startX, startY, placeFp.x, placeFp.y, buildingInstance);
        if (buildingInstance != null)
        {
            buildingInstance.UpdateRoadConnectionStatus();
            if (selectedBuilding.buildingType == BuildingType.Road) buildingInstance.RefreshRoadSprite();
            // 住宅/商铺离路太远不会营业，落地就说明，别让玩家等半天
            if (!r3 && !buildingInstance.IsConnectedToRoad
                && (selectedBuilding.buildingType == BuildingType.Residential
                    || selectedBuilding.buildingType == BuildingType.Commercial))
            {
                FeedbackFx.Popup(placementPosition + Vector3.up * 0.6f, "没挨着路，没法营业",
                    new Color(1f, 0.62f, 0.45f));
                AudioManager.PlaySfx("error", 0.7f);
            }
            if (!r3 && selectedBuilding.buildingType == BuildingType.Commercial
                && buildingInstance.IsConnectedToRoad)
            {
                EconomyMath.InvalidateLocalDemand();
                float customers = EconomyMath.LocalCustomers(buildingInstance);
                if (customers < 0.5f)
                {
                    FeedbackFx.Popup(placementPosition + Vector3.up * 0.6f, "附近没有连通住宅",
                        new Color(1f, 0.62f, 0.45f));
                }
                else
                {
                    FeedbackFx.Popup(placementPosition + Vector3.up * 0.6f, $"连通顾客 {customers:0}",
                        new Color(0.55f, 0.75f, 0.62f));
                }
            }
        }
        // 新建筑可能改变人口（住宅），统一按网格重算
        GameManager.Instance.RecalculatePopulation();
        GameManager.Instance.totalBuildingsPlaced++;
        if (selectedBuilding.buildingType == BuildingType.Commercial)
        {
            GameManager.Instance.commercialBuiltCount++;
        }
        // 2. 如果新放置的是道路，则通知其所有邻居更新状态
        if (selectedBuilding.buildingType == BuildingType.Road)
        {
            NotifyNeighborsOfRoadPlacement(startX, startY, placeFp.x, placeFp.y);
        }
        RefreshRoadStyleFor(placingBuilding);
        R57RoadStyle.RefreshAroundRect(grid, startX, startY, placeFp.x, placeFp.y);
        EconomyMath.InvalidateLocalDemand();
        if (placingBuilding.buildingType == BuildingType.Road) RoadPlaced?.Invoke();
        Debug.Log($"在 ({startX},{startY}) 放置了建筑 {selectedBuilding.name}。");

        bool chainRoad = placingBuilding.buildingType == BuildingType.Road;
        bool stayInBuildMode = forceContinuous || freeBuild || chainRoad || ShiftHeld;
        if (!string.IsNullOrEmpty(placingBuilding.name) && placingBuilding.name.StartsWith("r56_"))
        {
            if (!R57RoadStyle.RuntimeActive || R57RoadStyle.Scheme == "A") R54RoadStyle.RefreshAllRoads();
            if (stayInBuildMode && selectedBuilding == placingBuilding)
            {
                R56Storefront tmpl = SelectedStorefrontTemplate();
                int vc = tmpl != null ? tmpl.VariantCount : 3;
                previewVariant = (previewVariant + 1) % Mathf.Max(1, vc);
                previewAutoCell = new Vector2Int(-99999, -99999);
                ApplyR56PreviewState();
            }
        }
        if (!stayInBuildMode)
        {
            GameManager.Instance.RequestEnterNormalMode();

            // 行为台词走气泡；真建筑那句“这是什么？”是唯一线索，不能省。
            bool moodSignal = KiraMood.NotifyPlaced(placingBuilding);
            if (KiraController.Instance != null)
            {
                bool lineShown = false;
                // 第一次建造只留一句，不抢教学的注意力
                if (GameManager.Instance.totalBuildingsPlaced == 1 && !placingBuilding.isTrueVersion)
                {
                    KiraController.Instance.ShowComment("第一栋建筑，落成了。", 3.6f);
                    lineShown = true;
                }
                if (!lineShown && !placingBuilding.isTrueVersion)
                {
                    if (moodSignal && placingBuilding.buildingType == BuildingType.Residential
                        && KiraMood.HousingBuiltCount >= 2)
                        lineShown = KiraController.Instance.ShowLine(KiraLineEvent.HousingBoom);
                    else if (moodSignal && placingBuilding.buildingType == BuildingType.Decoration)
                        lineShown = KiraController.Instance.ShowLine(KiraLineEvent.DefenseBuilt);
                }
                if (!lineShown) KiraController.Instance.ShowComment(
                    placingBuilding.isTrueVersion ? "这是什么？" : PlacementComment(placingBuilding),
                    placingBuilding.isTrueVersion ? 4f : 3.4f);
            }
        }
        else if (!freeBuild && chainRoad && !roadChainHintShown)
        {
            roadChainHintShown = true;
            HudDirector.Toast("连续铺路：按住拖动可连铺 · 右键/ESC 退出");
        }

        if (saveNow) SaveCurrentStateNow();
        return true;
    }

    private static string PlacementComment(BuildingData data)
    {
        int day = GameManager.Instance != null ? GameManager.Instance.day : 1;
        switch (data.buildingType)
        {
            case BuildingType.Residential:
                return day >= 5 ? "又多了几盏灯。热闹一点，也很好。" : "住得舒服，人才会留下来。";
            case BuildingType.Commercial:
                return day >= 6 ? "钱流动起来，岛就不会停下来。" : "路通了，钱就会来。";
            case BuildingType.Farmland:
                return "土地不会骗人。种下去，就会长出来。";
            case BuildingType.Road:
                return "先把路铺好，总没错。";
            default:
                return "摆在这里很好看。真的。";
        }
    }
    
    private static void RefreshRoadStyleFor(BuildingData data)
    {
        if (data == null) return;
        if (data.name == "Decoration_02")
        {
            R54RoadStyle.RefreshAllRoads();
            return;
        }
        if (WatercolorBuildingMap.NeedsRoadRefresh(data)
            && (!R57RoadStyle.RuntimeActive || R57RoadStyle.Scheme == "A"))
            R54RoadStyle.RefreshAllRoads();
    }

    private void NotifyNeighborsOfRoadPlacement(int roadX, int roadY, int roadWidth, int roadHeight)
    {
        var neighbors = grid.GetNeighborsOfArea(roadX, roadY, roadWidth, roadHeight);
        foreach (var neighborObject in neighbors)
        {
            // 获取邻居建筑的实例
            BuildingInstance neighborInstance = neighborObject.GetInstance(); // 你需要在PlacedObject中添加一个GetInstance()方法
            if (neighborInstance != null)
            {
                // 通知邻居更新其道路连接状态
                neighborInstance.UpdateRoadConnectionStatus();
                // 相邻道路要重选拼接贴图（新铺或拆除都会改变边缘）
                neighborInstance.RefreshRoadSprite();
            }
        }
    }

    // 在建造模式中换选建筑（GameManager 在已经处于建造模式时会调用）
    public void SetSelectedBuilding(BuildingData buildingData)
    {
        if (buildingData == null) return;

        this.selectedBuilding = buildingData;
        Debug.Log($"换选建筑: {selectedBuilding.name}");

        ResetPreviewOptions();
        if (isInBuildMode)
        {
            DestroyPreview();
            ClearHighlights();
            HideHint();
            if (!ExternalInputActive) ShowGridVisual();
            UpdateBuildPreview();
        }
    }

    private void HandleGameStateChange(GameState state)
    {
        // 离开 Normal（进入建造、换日、最终战）时一律退出拆除/移动模式
        if (state != GameState.Normal)
        {
            ExitDemolishMode();
            ExitMoveMode();
        }

        if (state == GameState.Building)
        {
            selectedBuilding = GameManager.Instance.RequestedBuilding;
            ResetPreviewOptions();
            if (selectedBuilding != null)
            {
                EnterBuildMode();
            }
            else
            {
                Debug.LogError("进入建造模式失败：没有提供建筑数据。");
                GameManager.Instance.RequestEnterNormalMode();
            }
        }
        else
        {
            ExitBuildMode();
        }
    }

    private void EnterBuildMode()
    {
        isInBuildMode = true;
        isInMoveMode = false;
        // R5 自带局部网格叠加，不再显示整张可建网格
        if (!ExternalInputActive) ShowGridVisual();

        UpdateBuildPreview();
        // 触屏没有悬停位置时也要给出虚影，否则玩家仍然在盲点
        if (!Input.mousePresent && previewObject == null && !ExternalInputActive)
        {
            CreatePreviewNearCamera();
        }

        Debug.Log("进入建造模式");
    }

    private void ExitBuildMode()
    {
        if (!isInBuildMode)
        {
            DestroyPreview();
            ClearHighlights();
            ClearOccluders();
            HideHint();
            return;
        }
        isDraggingRoad = false;
        roadDragUndoPushed = false;
        roadDragChanged = false;
        DestroyPreview();
        ClearHighlights();
        ClearOccluders();
        HideHint();
        isInBuildMode = false;
        selectedBuilding = null;
        HideGridVisual();
        Debug.Log("退出建造模式");
    }

    #region 拆除

    public void ToggleDemolishMode()
    {
        if (isInDemolishMode) ExitDemolishMode();
        else EnterDemolishMode();
    }

    public void EnterDemolishMode()
    {
        if (GameManager.Instance == null || GameManager.Instance.CurrentState != GameState.Normal)
        {
            return;
        }

        // 建造和拆除不能同时开
        if (isInBuildMode)
        {
            ExitBuildMode();
            GameManager.Instance.RequestEnterNormalMode();
        }

        isInDemolishMode = true;
        demolishPointerDown = false;
        lastDraggedDemolish = null;
        HudDirector.Toast("拆除模式：点一次选中、再点确认；按住拖动可连续拆除");
        Debug.Log("进入拆除模式：第一次点击选中，再点同一栋确认拆除。");
    }

    public void ExitDemolishMode()
    {
        ClearDemolishCandidate();
        demolishPointerDown = false;
        lastDraggedDemolish = null;
        if (!isInDemolishMode) return;
        isInDemolishMode = false;
        Debug.Log("退出拆除模式");
    }

    /// 拆除模式下的点击：第一次选中，第二次确认。中途点空地则取消选中。
    /// hitInstance 是射线打中的建筑（可选）：建筑的 pivot 在区域左下角，
    /// 只用点坐标反查网格会落到相邻空格，所以优先用实例定位。
    public void HandleTapInDemolishMode(Vector3 worldPosition, BuildingInstance hitInstance = null)
    {
        if (!isInDemolishMode) return;

        PlacedObject placedObject = ResolvePlacedObject(hitInstance);
        if (placedObject == null)
        {
            GridObject gridObject = grid.GetGridObject(worldPosition);
            placedObject = gridObject != null ? gridObject.GetPlacedObject() : null;
        }

        if (placedObject == null)
        {
            ClearDemolishCandidate();
            return;
        }

        if (placedObject == demolishCandidate)
        {
            Demolish(placedObject);
            return;
        }

        SetDemolishCandidate(placedObject);
    }

    private PlacedObject ResolvePlacedObject(BuildingInstance instance)
    {
        if (instance == null) return null;

        foreach (PlacedObject placed in grid.GetAllPlacedObjects())
        {
            if (placed.GetInstance() == instance) return placed;
        }
        return null;
    }

    /// <summary>同类型里下一档；没有更高档或未解锁时返回 null。</summary>
    public BuildingData NextUpgrade(BuildingData data)
    {
        if (data == null || buildingDatabase == null) return null;
        if (data.buildingType != BuildingType.Residential && data.buildingType != BuildingType.Commercial) return null;
        if (!string.IsNullOrEmpty(data.name) && data.name.StartsWith("r59_")) return null;
        return buildingDatabase.allBuildings
            .Where(b => b != null && b.buildingType == data.buildingType
                        && (string.IsNullOrEmpty(b.name) || !b.name.StartsWith("r59_"))
                        && b.cost > data.cost && b.width == data.width && b.height == data.height
                        && UnlockManager.Instance.IsUnlocked(b.name))
            .OrderBy(b => b.cost)
            .FirstOrDefault();
    }

    /// <summary>升级价 = 新档价格 - 旧档折价，避免拆了重建的重复支出。</summary>
    public int UpgradeCost(BuildingData data, BuildingData next)
    {
        if (data == null || next == null) return int.MaxValue;
        return Mathf.Max(0, next.cost - Mathf.RoundToInt(data.cost * demolishRefundRatio));
    }

    /// <summary>原地升级：换 Prefab、保留地块，重置状态。</summary>
    public bool TryUpgrade(BuildingInstance instance)
    {
        if (EconomyR3Mode.Enabled) return false;
        if (instance == null || grid == null) return false;
        if (GameManager.Instance == null || GameManager.Instance.CurrentState != GameState.Normal) return false;
        BuildingData data = instance.GetBuildingData();
        if (data == null || instance.IsUnderConstruction) return false;

        BuildingData next = NextUpgrade(data);
        if (next == null) return false;
        int cost = UpgradeCost(data, next);
        if (GameManager.Instance.money < cost)
        {
            AudioManager.PlaySfx("error", 0.8f);
            FeedbackFx.Popup(instance.transform.position + Vector3.up * 0.5f, "现金不足",
                new Color(1f, 0.55f, 0.45f));
            return false;
        }

        PlacedObject target = grid.GetAllPlacedObjects().FirstOrDefault(po => po.GetInstance() == instance);
        if (target == null) return false;
        int originX = target.GetOriginX();
        int originY = target.GetOriginY();
        Vector3 position = instance.transform.position;
        Quaternion rotation = instance.transform.rotation;

        grid.ClearObjectArea(originX, originY, data.width, data.height);
        Destroy(instance.gameObject);

        GameObject upgradedGO = Instantiate(next.prefab, position, rotation, buildingParent);
        BuildingInstance upgraded = upgradedGO.GetComponent<BuildingInstance>();
        if (upgraded == null)
        {
            Debug.LogError($"升级后的 {next.name} 没有 BuildingInstance");
            return false;
        }
        upgraded.Initialize(next);
        upgraded.PlayPlacementPop();
        grid.PlaceObjectOnArea(originX, originY, next.width, next.height,
            new PlacedObject(next, originX, originY, upgraded));
        upgraded.UpdateRoadConnectionStatus();
        R57RoadStyle.RefreshAroundRect(grid, originX, originY, next.width, next.height);
        EconomyMath.InvalidateLocalDemand();

        GameManager.Instance.AddMoney(-cost);
        GameManager.Instance.totalBuildSpend += cost;
        GameManager.Instance.RecalculatePopulation();
        KiraMood.NotifyPlaced(next);
        if (KiraController.Instance != null)
        {
            KiraController.Instance.ShowComment("翻新好了。比原来亮堂。", 3f);
        }
        AudioManager.PlaySfx("build", 0.9f, 1.05f);
        FeedbackFx.Crystal(position + Vector3.up * 0.3f, new Color(1f, 0.9f, 0.7f, 0.9f), 10, 0.9f);
        SaveCurrentStateNow();
        return true;
    }

    private bool Demolish(PlacedObject placedObject)    {
        BuildingData data = placedObject.GetBuildingData();
        if (data == null) return false;

        int originX = placedObject.GetOriginX();
        int originY = placedObject.GetOriginY();
        BuildingInstance instance = placedObject.GetInstance();
        Vector2Int demolishFp = instance != null
            ? R56Storefront.FootprintOfInstance(instance, data)
            : new Vector2Int(data.width, data.height);
        Vector3 popupPosition = instance != null ? instance.transform.position + Vector3.up * 0.45f : Vector3.zero;

        if (EconomyR3Mode.Enabled && EconomyR3.EconomyR3Runtime.Instance != null)
        {
            double r3Refund = EconomyR3.EconomyR3Runtime.Instance.EngineDemolish(instance);
            if (r3Refund < 0)
            {
                AudioManager.PlaySfx("error", 0.7f);
                FeedbackFx.Popup(popupPosition, "无法拆除（喷泉/赠送建筑）", new Color(1f, 0.62f, 0.5f));
                NoteR3Deny();
                ClearDemolishCandidate();
                return false;
            }
            PushUndoSnapshot();
            ClearDemolishCandidate();
            FountainZone.ClearFromGrid(grid, data, originX, originY, demolishFp.x, demolishFp.y, placedObject);
            if (instance != null) Destroy(instance.gameObject);
            AudioManager.PlaySfx("building_destroy", 0.7f);
            FeedbackFx.Crystal(popupPosition, new Color(0.72f, 0.66f, 0.55f, 0.9f), 10, 0.8f);
            FeedbackFx.Shake(0.04f, 0.2f);
            GameManager.Instance.RecalculatePopulation();
            bool r3Free = FreeBuildMode.Active;
            bool r3Mood = !r3Free && KiraMood.NotifyDemolished(data);
            if (!r3Free && KiraController.Instance != null)
            {
                if (data.buildingType == BuildingType.Residential) KiraController.Instance.ShowLine(KiraLineEvent.HouseDemolished);
                else if (r3Mood) KiraController.Instance.ShowLine(KiraLineEvent.TreeCut);
            }
            NotifyNeighborsOfRoadPlacement(originX, originY, demolishFp.x, demolishFp.y);
            RefreshRoadStyleFor(data);
            R57RoadStyle.RefreshAroundRect(grid, originX, originY, demolishFp.x, demolishFp.y);
            EconomyR3.EconomyR3Runtime.Instance.SyncAllVisuals();
            EconomyR3.EconomyR3Runtime.Instance.RefreshRoadSprites();
            Debug.Log($"拆除了 {data.buildingName}，返还 {r3Refund:0.##}。");
            SaveCurrentStateNow();
            return true;
        }

        // 正式游戏中喷泉是“海洋之心”的替换锚点；自由建造允许清空一切
        bool freeBuild = FreeBuildMode.Active;
        if (!freeBuild && ((fountainBuildingData != null && data == fountainBuildingData) || data.isSpecialReplacement))
        {
            AudioManager.PlaySfx("error", 0.7f);
            FeedbackFx.Popup(popupPosition, data.isSpecialReplacement ? "海洋之心无法拆除" : "喷泉无法拆除", new Color(1f, 0.62f, 0.5f));
            ClearDemolishCandidate();
            return false;
        }

        // 第一天全额返还：让新玩家敢拆敢试；自由建造不结算金钱
        float refundRatio = GameManager.Instance.day == 1 ? 1f : demolishRefundRatio;
        int refund = freeBuild ? 0 : Mathf.RoundToInt(data.cost * refundRatio);

        PushUndoSnapshot();
        ClearDemolishCandidate();

        FountainZone.ClearFromGrid(grid, data, originX, originY, demolishFp.x, demolishFp.y, placedObject);
        if (instance != null) Destroy(instance.gameObject);

        if (refund > 0) GameManager.Instance.AddMoney(refund);

        AudioManager.PlaySfx("building_destroy", 0.7f);
        FeedbackFx.Crystal(popupPosition, new Color(0.72f, 0.66f, 0.55f, 0.9f), 10, 0.8f);
        FeedbackFx.Shake(0.04f, 0.2f);

        // 人口由场上的住宅推导，拆掉住宅后必须重算
        GameManager.Instance.RecalculatePopulation();

        // 拆除是砍树/拆房的即时来源；台词走气泡（自由建造没有剧情）
        bool moodSignal = !freeBuild && KiraMood.NotifyDemolished(data);
        if (!freeBuild && KiraController.Instance != null)
        {
            if (data.buildingType == BuildingType.Residential)
                KiraController.Instance.ShowLine(KiraLineEvent.HouseDemolished);
            else if (moodSignal)
                KiraController.Instance.ShowLine(KiraLineEvent.TreeCut);
        }

        // 拆掉的可能是一条路，相邻建筑的道路连接要重新判定
        NotifyNeighborsOfRoadPlacement(originX, originY, demolishFp.x, demolishFp.y);
        RefreshRoadStyleFor(data);
        R57RoadStyle.RefreshAroundRect(grid, originX, originY, demolishFp.x, demolishFp.y);
        EconomyMath.InvalidateLocalDemand();

        Debug.Log($"拆除了 {data.buildingName}，返还 {refund}。");
        SaveCurrentStateNow();
        return true;
    }

    private void SetDemolishCandidate(PlacedObject placedObject)
    {
        ClearDemolishCandidate();
        demolishCandidate = placedObject;

        BuildingInstance instance = placedObject.GetInstance();
        if (instance == null) return;
        if (instance.TryGetComponent(out BuildingFade fade)) fade.SetSelected(true);

        // 燃烧征兆也会改颜色，选中期间先停掉，避免两者抢颜色
        demolishCandidateFlicker = instance.GetComponent<BuildingBurnFlicker>();
        if (demolishCandidateFlicker != null) demolishCandidateFlicker.enabled = false;

        SpriteRenderer renderer = instance.GetComponent<SpriteRenderer>();
        if (renderer != null)
        {
            demolishCandidateBaseColor = renderer.color;
            renderer.color = demolishHighlightColor;
        }

        BuildingData data = placedObject.GetBuildingData();
        if (EconomyR3Mode.Enabled && EconomyR3.EconomyR3Runtime.Instance != null)
        {
            double refund = MobileUIR5.R5Data.RefundFor(instance);
            if (refund < 0)
            {
                HudDirector.Toast("喷泉无法拆除");
                return;
            }
            HudDirector.Toast($"再点一次确认拆除 · 返还 {Mathf.RoundToInt((float)refund)} 金");
            return;
        }
        if (data != null && data != fountainBuildingData && !data.isSpecialReplacement)
        {
            float ratio = GameManager.Instance.day == 1 ? 1f : demolishRefundRatio;
            HudDirector.Toast($"再点一次确认拆除 · 返还 {Mathf.RoundToInt(data.cost * ratio)} 金");
        }
    }

    private void ClearDemolishCandidate()
    {
        if (demolishCandidate != null)
        {
            BuildingInstance instance = demolishCandidate.GetInstance();
            if (instance != null)
            {
                if (instance.TryGetComponent(out BuildingFade fade)) fade.SetSelected(false);
                SpriteRenderer renderer = instance.GetComponent<SpriteRenderer>();
                if (renderer != null) renderer.color = demolishCandidateBaseColor;
            }
            if (demolishCandidateFlicker != null) demolishCandidateFlicker.enabled = true;
        }

        demolishCandidate = null;
        demolishCandidateFlicker = null;
        demolishCandidateBaseColor = Color.white;
    }

    #endregion

    #region 视觉表现逻辑

    /// <summary>
    /// 只为可建造的格子创建视觉元素
    /// </summary>
    private void CreateGridVisuals()
    {
        Quaternion gridRotation = transform.rotation;
        Vector3 halfCell = transform.TransformVector(new Vector3(cellSize, cellSize, 0)) * 0.5f;
        for (int x = 0; x < gridWidth; x++)
        {
            for (int y = 0; y < gridHeight; y++)
            {
                if (grid.GetGridObject(x, y).isBuildable)
                {
                    Vector3 pos = grid.GetWorldPosition(x, y) + halfCell;
                    // gridVisualParent 带 Y=0.5 的压缩，所以先挂父级再显式写世界位置
                    GameObject cellVisual = Instantiate(gridCellVisualPrefab, gridVisualParent);
                    cellVisual.transform.position = pos;
                    cellVisual.transform.rotation = gridRotation;
                    cellVisual.transform.localScale = Vector3.one * cellSize;
                    if (cellVisual.TryGetComponent<SpriteRenderer>(out var renderer))
                    {
                        renderer.color = defaultGridColor;
                        // 压在道路/建筑下面，只浮在地面之上
                        renderer.sortingOrder = -3000;
                    }
                    gridVisualArray[x, y] = cellVisual;
                }
            }
        }
        gridVisualParent.gameObject.SetActive(false);
    }

    private void ShowGridVisual()
    {
        gridVisualParent.gameObject.SetActive(true);
    }

    private void HideGridVisual()
    {
        ClearHighlights();
        gridVisualParent.gameObject.SetActive(false);
    }

    private void UpdateAreaHighlight(int startX, int startY, int width, int height, Color color)
    {
        ClearHighlights();

        for (int x = 0; x < width; x++)
        {
            for (int y = 0; y < height; y++)
            {
                int currentX = startX + x;
                int currentY = startY + y;
                if (currentX >= 0 && currentY >= 0 && currentX < gridWidth && currentY < gridHeight)
                {
                    if (gridVisualArray[currentX, currentY] != null)
                    {
                        gridVisualArray[currentX, currentY].GetComponent<SpriteRenderer>().color = color;
                        highlightedCells.Add(new Vector2Int(currentX, currentY));
                    }
                }
            }
        }
    }
    
    private void ClearHighlights()
    {
        foreach (var cellPos in highlightedCells)
        {
            if (gridVisualArray[cellPos.x, cellPos.y] != null)
            {
                gridVisualArray[cellPos.x, cellPos.y].GetComponent<SpriteRenderer>().color = defaultGridColor;
            }
        }
        highlightedCells.Clear();
    }

    /// 桌面端：让虚影跟着光标，并实时提示能不能建。
    private void UpdatePreviewFollowPointer()
    {
        UpdateBuildPreview();
    }

    private bool TryGetTargetCell(Vector3 worldPosition, out int x, out int y)
    {
        grid.GetXY(worldPosition, out x, out y);
        return x >= 0 && y >= 0 && x < gridWidth && y < gridHeight;
    }

    private string DenyReasonForSelected(int x, int y)
    {
        BuildingData data = selectedBuilding;
        if (data == null) return "无法建造";
        if (EconomyR3Mode.Enabled && EconomyR3.EconomyR3Runtime.Instance != null)
            return EconomyR3.EconomyR3Runtime.Instance.DenyReasonRot(data, x, y, PreviewState);
        Vector2Int fp = PreviewFootprint;
        return BuildDenyReasonFor(x, y, fp.x, fp.y);
    }

    private string BuildDenyReason(int x, int y)
    {
        BuildingData data = selectedBuilding;
        if (data == null) return "无法建造";
        if (EconomyR3Mode.Enabled && EconomyR3.EconomyR3Runtime.Instance != null)
            return EconomyR3.EconomyR3Runtime.Instance.DenyReasonRot(data, x, y, PreviewState);
        Vector2Int fp = PreviewFootprint;
        return BuildDenyReasonFor(x, y, fp.x, fp.y);
    }

    private string BuildDenyReasonFor(int x, int y, int width, int height)
    {
        if (!InsideGrid(x, y, width, height)) return "超出地图范围";
        if (FountainZone.HitsPlaza(x, y, width, height)) return FountainZone.DenyReason;
        bool occupied = false;
        for (int dx = 0; dx < width; dx++)
        {
            for (int dy = 0; dy < height; dy++)
            {
                GridObject cell = grid.GetGridObject(x + dx, y + dy);
                if (cell == null || !cell.isBuildable) return "超出可建造区域";
                if (!cell.CanBuild()) occupied = true;
            }
        }
        if (occupied) return "这里已经有建筑";
        if (selectedBuilding != null && !FreeBuildMode.Active && GameManager.Instance != null
            && GameManager.Instance.money < GameManager.Instance.GetBuildCost(selectedBuilding))
            return "现金不足";
        return "无法建造";
    }

    private void CreatePreview(int x, int y)
    {
        if (selectedBuilding == null) return;
        if (previewObject != null)
        {
            previewObject.SetActive(false);
            DestroyPreview();
        }

        Vector3 placementPosition = grid.GetWorldPosition(x, y);
        previewObject = Instantiate(selectedBuilding.prefab, placementPosition, Quaternion.identity, buildingParent);
        previewPosition = new Vector2Int(x, y);

        // 虚影不跑逻辑
        if (previewObject.TryGetComponent<BuildingInstance>(out var instance))
        {
            instance.enabled = false;
            // 与落地建筑同一块柔和落地底板，避免虚影悬空
            R54SoftShadow.Attach(instance, selectedBuilding);
        }
        if (previewObject.TryGetComponent<IsometricSorter>(out var sorter)) sorter.enabled = false;

        // 虚影自带的碰撞体会被射线打到，导致虚影自己骗自己的位置
        foreach (Collider collider in previewObject.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
        foreach (SpriteRenderer sr in previewObject.GetComponentsInChildren<SpriteRenderer>(true))
            sr.sortingOrder = 60000;

        previewRenderer = previewObject.GetComponent<SpriteRenderer>();
        R55Orientable po = previewObject.GetComponent<R55Orientable>();
        if (po != null) po.SetState(previewOrientation);
        R56Storefront rs = previewObject.GetComponent<R56Storefront>();
        if (rs != null) rs.SetState(previewOrientation + 2 * previewVariant);
        R114VisualFit.Ensure(previewObject, selectedBuilding);
        if (selectedBuilding.buildingType == BuildingType.Road && R54RoadStyle.Active)
        {
            R54RoadStyle.ConfigurePreview(previewRenderer);
            if (R55Boardwalk.IsBoardwalk(selectedBuilding)) R55Boardwalk.ConfigurePreview(previewRenderer);
        }
        TintPreview(true);
    }

    private void SetPreviewVisible(bool visible)
    {
        if (previewRenderer != null) previewRenderer.enabled = visible;
        if (previewObject != null)
        {
            Transform sh = previewObject.transform.Find("R54SoftShadow");
            if (sh != null)
            {
                SpriteRenderer ssr = sh.GetComponent<SpriteRenderer>();
                if (ssr != null && ssr.enabled != visible) ssr.enabled = visible;
            }
        }
    }

    private void DestroyPreview()
    {
        if (previewObject != null) Destroy(previewObject);
        previewObject = null;
        previewRenderer = null;
    }

    /// 没有有效光标位置时的兜底：把虚影放到镜头中心附近，保证屏幕上看得到。
    private void CreatePreviewNearCamera()
    {
        if (selectedBuilding == null) return;

        Vector2Int fp = PreviewFootprint;
        Vector3 groundCenter;
        // 兜底也必须走中心吸附，不能按镜头 Transform 落格
        if (Camera.main != null
            && GroundPicker.TryScreenToGround(Camera.main, new Vector2(Screen.width * 0.5f, Screen.height * 0.5f), out groundCenter))
        {
            grid.GetXY(groundCenter, out int cameraX, out int cameraY);
            CenterExternalCell(grid, groundCenter, fp, ref cameraX, ref cameraY);
            if (InsideGrid(cameraX, cameraY, fp.x, fp.y) && grid.CanBuildArea(cameraX, cameraY, fp.x, fp.y)
                && !FountainZone.HitsInterior(cameraX, cameraY, fp.x, fp.y))
            {
                CreatePreview(cameraX, cameraY);
                return;
            }
        }

        // 镜头中心也被占时，退而求其次找第一块空地
        for (int y = 0; y < gridHeight; y++)
        {
            for (int x = 0; x < gridWidth; x++)
            {
                if (!grid.CanBuildArea(x, y, fp.x, fp.y) || FountainZone.HitsInterior(x, y, fp.x, fp.y)) continue;
                CreatePreview(x, y);
                return;
            }
        }
    }

    private void TintPreview(bool canBuild)
    {
        if (previewRenderer == null) return;

        // 只靠 alpha 在草地上很难看出是“虚影”，加一点颜色区分：可建造偏青，不可建偏红
        float pulse = 0.5f + 0.04f * Mathf.Sin(Time.time * 5f);
        previewRenderer.color = canBuild
            ? new Color(0.72f, 1f, 0.95f, pulse)
            : new Color(1f, 0.42f, 0.38f, denyFlash > 0f ? 0.8f : 0.55f);
    }

    private void DenyBuild()
    {
        denyFlash = 0.2f;
        AudioManager.PlaySfx("error", 0.25f);
    }

    #endregion

    #region 存档与读档

    public List<BuildingSaveData> GetPlacedBuildingsSaveData()
    {
        List<BuildingSaveData> buildingsData = new List<BuildingSaveData>();
        if (grid == null) return buildingsData;
        foreach (PlacedObject placedObject in grid.GetAllPlacedObjects())
        {
            if (placedObject == null) continue;
            BuildingSaveData data = placedObject.GetSaveData();
            if (data != null) buildingsData.Add(data);
        }
        // 喷泉原点格 (27,52) 不在内圈；内圈若被旧存档建筑占满仍保留喷泉存档
        if (fountainInstance != null && ResolvePlacedObject(fountainInstance) == null)
        {
            grid.GetXY(fountainInstance.transform.position, out int fx, out int fy);
            BuildingSaveData fd = fountainInstance.GetSaveData(fx, fy);
            if (fd != null) buildingsData.Add(fd);
        }
        return buildingsData;
    }

    public void LoadLayout(LayoutData layoutData)
    {
        if (layoutData == null)
        {
            Debug.LogWarning("提供的 LayoutData 为空，无法加载布局。");
            return;
        }
        // 调用现有的加载逻辑，传入布局中的建筑列表
        r58StrictLoad = true;
        try { LoadBuildingsFromSave(layoutData.GetBuildingSaveData()); }
        finally { r58StrictLoad = false; }
        Debug.Log($"成功从 LayoutData '{layoutData.name}' 获取到 {layoutData.GetBuildingSaveData().Count} 个建筑数据并开始加载。");
    }


    public void LoadBuildingsFromSave(List<BuildingSaveData> buildingsData)
    {
        if (buildingsData == null)
        {
            Debug.LogWarning("读档数据为空，跳过建筑加载。");
            ClearAllBuildings();
            return;
        }

        ClearAllBuildings();
        bool r58Check = R58LabRuntime.IsEnabled && R58Zoning.Loaded;
        bool r58Strict = r58Check && r58StrictLoad;
        if (r58Strict) R58LastRejected = 0;
        List<BuildingInstance> allLoadedInstances = new List<BuildingInstance>();
        foreach (var data in buildingsData)
        {
            BuildingData buildingData = FindBuildingData(data.buildingName);
            if (buildingData == null)
            {
                Debug.LogError($"无法从存档加载建筑，找不到名为 '{data.buildingName}' 的BuildingData！");
                continue;
            }

            Vector2Int loadFp = R56Storefront.Footprint(buildingData, data.rotation);
            // 越界坐标以前会被静默忽略：对象实例化了却没登记到网格上，于是看不见、不能修路，
            // 下次存档还会被丢掉。这里直接跳过并报警，避免出现“幽灵建筑”。
            if (data.gridX < 0 || data.gridY < 0 ||
                data.gridX + loadFp.x > gridWidth || data.gridY + loadFp.y > gridHeight)
            {
                Debug.LogWarning($"存档中的建筑 '{data.buildingName}' 坐标 ({data.gridX},{data.gridY}) " +
                                 $"超出 {gridWidth}x{gridHeight} 网格范围，已跳过。");
                continue;
            }

            if (r58Check)
            {
                bool terrainOk = R58Zoning.FootprintOk(grid, data.gridX, data.gridY, loadFp.x, loadFp.y);
                bool overlap = false;
                for (int ox = 0; ox < loadFp.x && !overlap; ox++)
                    for (int oy = 0; oy < loadFp.y && !overlap; oy++)
                    {
                        GridObject cell = grid.GetGridObject(data.gridX + ox, data.gridY + oy);
                        if (cell != null && cell.GetPlacedObject() != null) overlap = true;
                    }
                if (!terrainOk || overlap)
                {
                    if (r58Strict)
                    {
                        R58LastRejected++;
                        Debug.LogError($"[R58] 拒绝导入非法条目 '{data.buildingName}' ({data.gridX},{data.gridY}) terrainOk={terrainOk} overlap={overlap}");
                        continue;
                    }
                    // 旧存档保留原位，不静默搬移或删除
                    Debug.LogWarning($"[R58] 旧存档保留越界/重叠条目 '{data.buildingName}' ({data.gridX},{data.gridY}) terrainOk={terrainOk} overlap={overlap}");
                }
            }

            // Vector3 localCenterOffset = new Vector3(buildingData.width * cellSize * 0.5f, buildingData.height * cellSize * 0.5f, 0f);
            // Vector3 worldCenterOffset = transform.rotation * localCenterOffset;
            // Vector3 buildingPosition = grid.GetWorldPosition(data.gridX, data.gridY) + worldCenterOffset;
            Vector3 buildingPosition = grid.GetWorldPosition(data.gridX, data.gridY);

            GameObject buildingGO = Instantiate(buildingData.prefab, buildingPosition, Quaternion.identity, buildingParent);
            BuildingInstance buildingInstance = buildingGO.GetComponent<BuildingInstance>();
            if (buildingInstance != null)
            {
                buildingInstance.Initialize(buildingData);
                buildingInstance.RestoreState(data);
                if (FreeBuildMode.Active) buildingInstance.ApplyConstructionStage(-1);
                allLoadedInstances.Add(buildingInstance);
                if (fountainBuildingData != null && buildingData == fountainBuildingData)
                {
                    this.fountainInstance = buildingInstance;
                    Debug.Log("<color=green>喷泉实例已在加载时成功重新链接！</color>");
                }
            }

            FountainZone.RegisterOnGrid(grid, buildingData, data.gridX, data.gridY, loadFp.x, loadFp.y, buildingInstance);
        }
        // 先按网格上的住宅重算人口，再更新道路连接
        GameManager.Instance.RecalculatePopulation();
        EconomyMath.InvalidateLocalDemand();
        StartCoroutine(UpdateAllConnectionsAfterLoad(allLoadedInstances));
    }

    /// <summary>
    /// 按存档里的名字找 BuildingData。
    /// 二周目的“真建筑”是运行时 Instantiate 出来的克隆（名字形如 "&lt;原名&gt;_True"），
    /// 并不在 buildingDatabase 里，需要向 UnlockManager 索取。
    /// </summary>
    public BuildingData FindBuildingData(string buildingName)
    {
        if (string.IsNullOrEmpty(buildingName)) return null;

        // R58 旧 ID 兼容：r55_tree_pine_2x2 按原位置与原 2×2 占地显示圆冠阔叶树
        if (R58LabRuntime.IsEnabled && buildingName == R58LabRuntime.PineCompatId && buildingDatabase != null)
        {
            BuildingData repl = buildingDatabase.allBuildings.FirstOrDefault(b => b != null && b.name == R58LabRuntime.PineCompatReplacement);
            if (repl != null) return repl;
        }
        if (buildingDatabase != null)
        {
            BuildingData direct = buildingDatabase.allBuildings.FirstOrDefault(b => b != null && b.name == buildingName);
            if (direct != null) return direct;
        }

        return UnlockManager.Instance != null ? UnlockManager.Instance.GetTrueVersionByName(buildingName) : null;
    }

    private void ClearAllBuildings()
    {
        EconomyMath.InvalidateLocalDemand();
        fountainInstance = null;
        foreach (Transform child in buildingParent)
        {
            Destroy(child.gameObject);
        }
        // 重新初始化网格，以确保网格数据被清空
        InitializeGrid();
    }

    #endregion

    private void OnDrawGizmos()
    {
        if (grid != null)
        {
            for (int x = 0; x < gridWidth; x++)
            {
                for (int y = 0; y < gridHeight; y++)
                {
                    // 只为可建造的格子绘制Gizmos，让场景更清晰
                    if (grid.GetGridObject(x, y).isBuildable)
                    {
                        Gizmos.color = new Color(0, 1, 0, 0.2f); // 绿色半透明
                        Vector3 halfCell = transform.TransformVector(new Vector3(cellSize, cellSize, 0)) * 0.5f;
                        Vector3 center = grid.GetWorldPosition(x, y) + halfCell;
                        Gizmos.DrawCube(center, transform.TransformVector(new Vector3(cellSize, cellSize, 0.1f)));
                    }
                }
            }
        }
    }

    public GridSystem GetGrid()
    {
        return grid;
    }

    // 按类型/资产名数建筑；KiraMood 读档重建用
    public int CountBuildings(BuildingType type, string assetName = null)
    {
        if (grid == null) return 0;
        int count = 0;
        foreach (PlacedObject placed in grid.GetAllPlacedObjects())
        {
            BuildingData data = placed != null ? placed.GetBuildingData() : null;
            if (data == null || data.buildingType != type) continue;
            if (assetName != null && data.name != assetName) continue;
            count++;
        }
        return count;
    }

    // ------------------------------------------------------------------ 批处理
    public bool HasHarvestTargets()
    {
        if (grid == null) return false;
        foreach (PlacedObject placed in grid.GetAllPlacedObjects())
        {
            BuildingInstance instance = placed.GetInstance();
            if (instance != null && instance.CurrentState == BuildingInstance.BuildingState.rewardsRequired
                && instance.GetBuildingData() != null
                && instance.GetBuildingData().buildingType == BuildingType.Farmland) return true;
        }
        return false;
    }

    public bool HasRestockTargets()
    {
        if (grid == null || GameManager.Instance == null) return false;
        foreach (PlacedObject placed in grid.GetAllPlacedObjects())
        {
            BuildingInstance instance = placed.GetInstance();
            BuildingData data = instance != null ? instance.GetBuildingData() : null;
            if (data == null || data.buildingType != BuildingType.Commercial) continue;
            if (!instance.IsConnectedToRoad || instance.IsUnderConstruction) continue;
            if (instance.CurrentState == BuildingInstance.BuildingState.goodsRequired
                && GameManager.Instance.goods >= data.goodsNeeded) return true;
        }
        return false;
    }

    /// <summary>一键收获所有成熟农田；只发一次反馈。返回货物总量。</summary>
    public int HarvestAll()
    {
        if (grid == null || GameManager.Instance == null
            || GameManager.Instance.CurrentState != GameState.Normal) return 0;

        int total = 0;
        int count = 0;
        Vector3 firstPosition = Vector3.zero;
        foreach (PlacedObject placed in grid.GetAllPlacedObjects())
        {
            BuildingInstance instance = placed.GetInstance();
            if (instance == null) continue;
            int harvested = instance.TryHarvest();
            if (harvested <= 0) continue;
            if (count == 0) firstPosition = instance.transform.position;
            count++;
            total += harvested;
        }

        if (count > 0)
        {
            HudDirector.FlyResource(firstPosition + Vector3.up * 0.45f, false, total);
            AudioManager.PlaySfx("harvest", 0.85f);
            HudDirector.Toast($"收获 {total} 货物（{count} 块田）");
        }
        return total;
    }

    /// <summary>按每货收入从高到低补货，货不够就停。返回补货家数。</summary>
    public int RestockAll(bool silent = false)
    {
        if (grid == null || GameManager.Instance == null
            || GameManager.Instance.CurrentState != GameState.Normal) return 0;

        List<BuildingInstance> candidates = new List<BuildingInstance>();
        foreach (PlacedObject placed in grid.GetAllPlacedObjects())
        {
            BuildingInstance instance = placed.GetInstance();
            BuildingData data = instance != null ? instance.GetBuildingData() : null;
            if (data == null || data.buildingType != BuildingType.Commercial) continue;
            if (!instance.IsConnectedToRoad || instance.IsUnderConstruction) continue;
            if (instance.CurrentState == BuildingInstance.BuildingState.goodsRequired) candidates.Add(instance);
        }

        candidates.Sort((a, b) =>
        {
            float ratioA = a.GetBuildingData().rewards / (float)Mathf.Max(1, a.GetBuildingData().goodsNeeded);
            float ratioB = b.GetBuildingData().rewards / (float)Mathf.Max(1, b.GetBuildingData().goodsNeeded);
            return ratioB.CompareTo(ratioA);
        });

        int count = 0;
        int spent = 0;
        foreach (BuildingInstance instance in candidates)
        {
            if (GameManager.Instance.goods <= 0) break;
            int used = instance.TryRestock();
            if (used <= 0) continue;
            count++;
            spent += used;
        }

        if (count > 0 && !silent)
        {
            AudioManager.PlaySfx("restock", 0.85f);
            HudDirector.Toast($"补货 {count} 家 · -{spent} 货物");
        }
        return count;
    }

    /// <summary>初始布局与旧存档迁移：把所有建筑视为已完工。</summary>
    public void CompleteAllConstruction()
    {
        foreach (PlacedObject placed in grid.GetAllPlacedObjects())
        {
            BuildingInstance instance = placed != null ? placed.GetInstance() : null;
            if (instance != null) instance.ApplyConstructionStage(-1);
        }
    }

    private IEnumerator UpdateAllConnectionsAfterLoad(List<BuildingInstance> instances)
    {
        yield return null; // 等待下一帧
        Debug.Log("正在为所有已加载的建筑更新道路连接...");
        foreach (var instance in instances)
        {
            if(instance != null) // 确保对象没有在加载过程中被销毁
            {
                instance.UpdateRoadConnectionStatus();
                instance.RefreshRoadSprite();
            }
        }
        R57RoadStyle.RefreshAllRoads();
    }

    #region R5 外部触控驱动（复用既有放置/移动/拆除逻辑）

    public void ExternalSetPreviewAt(Vector2 screenPos)
    {
        ExternalPointerScreen = screenPos;
        if (isInBuildMode && !isDraggingRoad) UpdateBuildPreview();
    }

    public void BeginCenterPlacement(Vector2 screenCenter)
    {
        if (!isInBuildMode || selectedBuilding == null) return;
        ExternalPointerScreen = screenCenter;
        ExternalCenterPointer = true;
        ExternalInputActive = true;
        r53PointerOverride = null;
        UpdateBuildPreview();
    }

    public void UpdateCenterPreviewFromViewport(Vector2 screenCenter)
    {
        if (!isInBuildMode || selectedBuilding == null) return;
        ExternalPointerScreen = screenCenter;
        ExternalCenterPointer = true;
        UpdateBuildPreview();
    }

    public bool TryGetCenterPlacementCell(Vector2 screenCenter, out Vector2Int cell)
    {
        cell = Vector2Int.zero;
        if (selectedBuilding == null || grid == null) return false;
        Camera cam = Camera.main;
        Vector3 ground;
        if (cam == null || !GroundPicker.TryScreenToGround(cam, screenCenter, out ground)) return false;
        grid.GetXY(ground, out int x, out int y);
        Vector2Int fp = PreviewFootprint;
        CenterExternalCell(grid, ground, fp, ref x, ref y);
        cell = new Vector2Int(x, y);
        return true;
    }

    public bool TryGetPreviewWorldCenter(out Vector3 world)
    {
        world = Vector3.zero;
        if (selectedBuilding == null || grid == null) return false;
        Vector2Int fp = PreviewFootprint;
        Vector3 p0 = grid.GetWorldPosition(previewPosition.x, previewPosition.y);
        Vector3 ex = grid.GetWorldPosition(previewPosition.x + 1, previewPosition.y) - p0;
        Vector3 ey = grid.GetWorldPosition(previewPosition.x, previewPosition.y + 1) - p0;
        world = p0 + ex * (fp.x * 0.5f) + ey * (fp.y * 0.5f);
        return true;
    }

    // 终点按起点与道路占地对齐，避免 2x2 路块错位重叠
    public static Vector2Int SnapRoadEnd(Vector2Int start, Vector2Int end, int w, int h)
    {
        w = Mathf.Max(1, w);
        h = Mathf.Max(1, h);
        int nx = Mathf.RoundToInt((end.x - start.x) / (float)w);
        int ny = Mathf.RoundToInt((end.y - start.y) / (float)h);
        return new Vector2Int(start.x + nx * w, start.y + ny * h);
    }

    // L 形道路路径：主轴先走，再走次轴；按道路占地步进
    public static void ComputeRoadPath(Vector2Int start, Vector2Int end, int w, int h, List<Vector2Int> outPath)
    {
        if (outPath == null) return;
        outPath.Clear();
        outPath.Add(start);
        w = Mathf.Max(1, w);
        h = Mathf.Max(1, h);
        end = SnapRoadEnd(start, end, w, h);
        if (start == end) return;
        int nx = (end.x - start.x) / w;
        int ny = (end.y - start.y) / h;
        int sx = nx == 0 ? 0 : (nx > 0 ? 1 : -1);
        int sy = ny == 0 ? 0 : (ny > 0 ? 1 : -1);
        Vector2Int cur = start;
        if (Mathf.Abs(nx) >= Mathf.Abs(ny))
        {
            for (int i = 0; i < Mathf.Abs(nx); i++) { cur.x += sx * w; outPath.Add(cur); }
            for (int i = 0; i < Mathf.Abs(ny); i++) { cur.y += sy * h; outPath.Add(cur); }
        }
        else
        {
            for (int i = 0; i < Mathf.Abs(ny); i++) { cur.y += sy * h; outPath.Add(cur); }
            for (int i = 0; i < Mathf.Abs(nx); i++) { cur.x += sx * w; outPath.Add(cur); }
        }
    }

    // 直线道路路径：只沿一条网格轴按占地步进，斜向输入取主轴（R12.3 #07）
    public static void ComputeRoadPathStraight(Vector2Int start, Vector2Int end, int w, int h, List<Vector2Int> outPath)
    {
        if (outPath == null) return;
        outPath.Clear();
        outPath.Add(start);
        w = Mathf.Max(1, w);
        h = Mathf.Max(1, h);
        int dx = end.x - start.x;
        int dy = end.y - start.y;
        if (dx == 0 && dy == 0) return;
        if (Mathf.Abs(dx) >= Mathf.Abs(dy))
        {
            int n = Mathf.RoundToInt(dx / (float)w);
            int s = n > 0 ? 1 : -1;
            for (int i = 1; i <= Mathf.Abs(n); i++) outPath.Add(new Vector2Int(start.x + s * i * w, start.y));
        }
        else
        {
            int n = Mathf.RoundToInt(dy / (float)h);
            int s = n > 0 ? 1 : -1;
            for (int i = 1; i <= Mathf.Abs(n); i++) outPath.Add(new Vector2Int(start.x, start.y + s * i * h));
        }
    }

    public void ExternalClearPreview()
    {
        DestroyPreview();
        ClearHighlights();
        ClearOccluders();
        HideHint();
        PreviewCanBuild = false;
        PreviewDenyReason = null;
    }

    public void ExternalRotatePreview()
    {
        if (selectedBuilding == null) return;
        if (!SelectedIsOrientable() && !SelectedIsStorefront()) return;
        previewOrientation ^= 1;
        if (SelectedIsStorefront()) previewManualOrientation = true;
        if (previewObject != null)
        {
            R55Orientable po = previewObject.GetComponent<R55Orientable>();
            if (po != null) po.SetState(previewOrientation);
        }
        ApplyR56PreviewState();
        UpdateBuildPreview();
    }

    public void ExternalVariantPreview()
    {
        if (selectedBuilding == null || !SelectedIsStorefront()) return;
        R56Storefront tmpl = SelectedStorefrontTemplate();
        if (tmpl == null || tmpl.VariantCount <= 1) return;
        previewVariant = (previewVariant + 1) % tmpl.VariantCount;
        ApplyR56PreviewState();
    }

    public bool ExternalConfirmPlacement(bool continuous)
    {
        if (selectedBuilding == null || !isInBuildMode) return false;
        // 换日转场中拒绝确认：不扣款、可稍后重试
        GameManager gm = GameManager.Instance;
        if (gm != null && gm.CurrentState == GameState.Transitioning) return false;
        if (!PreviewCanBuild || previewObject == null)
        {
            DenyAtPreview();
            return false;
        }
        Vector2Int at = previewPosition;
        return PlaceBuildingInternal(at.x, at.y, continuous, true, true);
    }

    public void ExternalCancelBuild()
    {
        if (isDraggingRoad) EndRoadDrag();
        if (GameManager.Instance != null) GameManager.Instance.RequestEnterNormalMode();
    }

    // 整段道路一次结算：去重、逐格复用 TryPlaceRoadAt、只存档一次
    public int ExternalCommitRoadPath(IReadOnlyList<Vector2Int> cells, out string denyReason, out int failedIndex)
    {
        denyReason = null;
        failedIndex = -1;
        if (selectedBuilding == null || !isInBuildMode || cells == null) return 0;
        var seen = new HashSet<Vector2Int>();
        var unique = new List<Vector2Int>();
        foreach (Vector2Int c in cells) if (seen.Add(c)) unique.Add(c);
        // 先整段校验，任何一格非法或余额不足都不部分提交
        bool r3 = EconomyR3Mode.Enabled && EconomyR3.EconomyR3Runtime.Instance != null;
        int rw = selectedBuilding.width, rh = selectedBuilding.height;
        double totalCost = 0;
        for (int i = 0; i < unique.Count; i++)
        {
            Vector2Int c = unique[i];
            bool areaOk = r3
                ? EconomyR3.EconomyR3Runtime.Instance.CanPlaceBuildingRot(selectedBuilding, c.x, c.y, 0)
                : (grid != null && grid.CanBuildArea(c.x, c.y, rw, rh) && !FountainZone.HitsInterior(c.x, c.y, rw, rh));
            if (!InsideGrid(c.x, c.y, rw, rh) || !areaOk)
            {
                failedIndex = i;
                denyReason = r3
                    ? EconomyR3.EconomyR3Runtime.Instance.DenyReason(selectedBuilding, c.x, c.y)
                    : BuildDenyReasonFor(c.x, c.y, rw, rh);
                if (r3) NoteR3Deny();
                return 0;
            }
            if (!FreeBuildMode.Active) totalCost += MobileUIR5.R5Data.UnitCost(selectedBuilding);
        }
        if (!FreeBuildMode.Active && MobileUIR5.R5Data.Funds() + 1e-6 < totalCost)
        {
            failedIndex = unique.Count - 1;
            denyReason = "现金不足";
            if (r3) NoteR3Deny();
            return 0;
        }
        int placed = 0;
        bool oldDrag = isDraggingRoad;
        isDraggingRoad = false;
        roadDragUndoPushed = false;
        roadDragChanged = false;
        for (int i = 0; i < unique.Count; i++)
        {
            Vector2Int c = unique[i];
            if (TryPlaceRoadAt(c.x, c.y)) { placed++; continue; }
            failedIndex = i;
            denyReason = EconomyR3Mode.Enabled && EconomyR3.EconomyR3Runtime.Instance != null
                ? EconomyR3.EconomyR3Runtime.Instance.DenyReason(selectedBuilding, c.x, c.y)
                : BuildDenyReasonFor(c.x, c.y, selectedBuilding.width, selectedBuilding.height);
            if (r3) NoteR3Deny();
            break;
        }
        if (roadDragChanged) SaveCurrentStateNow();
        roadDragChanged = false;
        roadDragUndoPushed = false;
        isDraggingRoad = oldDrag;
        if (isInBuildMode && selectedBuilding != null && previewObject != null) UpdateBuildPreview();
        return placed;
    }

    public bool IsCarryingMoved => carried != null && (carried.targetCell.x != carried.originX || carried.targetCell.y != carried.originY);
    public BuildingData CarriedData => carried != null && carried.instance != null ? carried.instance.GetBuildingData() : null;
    public Vector2Int CarriedTarget => carried != null ? carried.targetCell : Vector2Int.zero;
    public Vector2Int CarriedOrigin => carried != null ? new Vector2Int(carried.originX, carried.originY) : Vector2Int.zero;

    public bool ExternalBeginCarry(BuildingInstance instance, Vector2 grabScreenPos)
    {
        if (!isInMoveMode || instance == null) return false;
        if (moveHover != null && moveHover.TryGetComponent(out BuildingFade hoverFade)) hoverFade.SetHovered(false);
        moveHover = null;
        ExternalPointerScreen = grabScreenPos;
        BeginCarry(instance);
        return carried != null;
    }

    public void ExternalUpdateCarry(Vector2 screenPos)
    {
        ExternalPointerScreen = screenPos;
        if (carried != null) UpdateCarryPreview();
    }

    public bool ExternalCommitCarry()
    {
        if (carried == null) return false;
        CarriedBuilding c = carried;
        bool moved = c.targetCell.x != c.originX || c.targetCell.y != c.originY;
        if (!moved || !PreviewCanBuild) return false;
        return CommitCarry();
    }

    public void ExternalCancelCarry()
    {
        if (carried != null) CancelCarryInternal(true);
        ExitMoveMode();
    }

    public bool ExternalDemolishBuilding(BuildingInstance instance)
    {
        if (instance == null || grid == null) return false;
        PlacedObject po = ResolvePlacedObject(instance);
        if (po == null) return false;
        if (EconomyR3Mode.Enabled && EconomyR3.EconomyR3Runtime.Instance != null
            && EconomyR3.EconomyR3Runtime.Instance.IsGift(instance))
        {
            AudioManager.PlaySfx("error", 0.6f);
            FeedbackFx.Popup(instance.transform.position + Vector3.up * 0.45f, "喷泉无法拆除", new Color(1f, 0.62f, 0.5f));
            NoteR3Deny();
            return false;
        }
        return Demolish(po);
    }

    #endregion
}
