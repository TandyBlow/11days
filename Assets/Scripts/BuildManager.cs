// BuildManager.cs
using UnityEngine;
using UnityEngine.EventSystems;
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
    public bool InteractionActive => isInBuildMode || isInDemolishMode;
    public BuildingData SelectedBuilding => selectedBuilding;
    public bool HasPreview => previewObject != null;

    private GameObject previewObject; // 用于存放半透明的预览建筑
    private Vector2Int previewPosition; // 预览建筑所在的网格坐标
    private SpriteRenderer previewRenderer; // 预览建筑的SpriteRenderer，方便修改颜色
    private float denyFlash;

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
    private float autoHarvestTimer;
    private static bool roadChainHintShown;

    public bool IsInDemolishMode => isInDemolishMode;

    private void Awake()
    {
        if (Instance != null)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        buildingDatabase = Resources.Load<BuildingDatabase>("BuildingDatabase"); // <-- USE YOUR FILENAME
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
        GameManager.Instance.SaveGameState();
    }


    private void OnEnable()
    {
        GameManager.OnGameStateChanged += HandleGameStateChange;
    }

    private void OnDisable()
    {
        GameManager.OnGameStateChanged -= HandleGameStateChange;
    }

    private void Update()
    {
        if (denyFlash > 0f) denyFlash -= Time.deltaTime;
        TickAutoTownwork();
        if (!isInBuildMode) return;

        // 桌面：虚影一直跟着光标，点一下就能落地
        if (Input.mousePresent)
        {
            UpdatePreviewFollowPointer();
        }
    }

    // 第 5 天自动收割、第 7 天自动补货；建造/升级/布局仍由玩家决定
    private void TickAutoTownwork()
    {
        if (grid == null || GameManager.Instance == null) return;
        if (GameManager.Instance.CurrentState != GameState.Normal) return;
        int day = GameManager.Instance.day;
        if (day < 5) return;
        autoHarvestTimer -= Time.deltaTime;
        if (autoHarvestTimer > 0f) return;
        autoHarvestTimer = 1.2f;
        foreach (PlacedObject placed in grid.GetAllPlacedObjects())
        {
            BuildingInstance instance = placed.GetInstance();
            if (instance != null) instance.TryHarvest();
        }
        if (day >= 7) RestockAll(true);
    }
    
    // 从BuildableArea初始化网格系统
    private void InitializeGrid()
    {
        bool[,] buildableMap = new bool[gridWidth, gridHeight];
        var tempGrid = new GridSystem(gridWidth, gridHeight, cellSize, gridOrigin, transform, null);
        // 格子中心要走完整变换（45°旋转 + 2:1 的 Y 向压缩），不能只乘旋转
        Vector3 halfCell = transform.TransformVector(new Vector3(cellSize, cellSize, 0)) * 0.5f;
        for (int x = 0; x < gridWidth; x++)
        {
            for (int y = 0; y < gridHeight; y++)
            {
                Vector3 cellCenter = tempGrid.GetWorldPosition(x, y) + halfCell;
                // 判断该点是否在边界内
                buildableMap[x, y] = buildableArea.IsWorldPointInside(cellCenter);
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

        bool canBuild = grid.CanBuildArea(x, y, selectedBuilding.width, selectedBuilding.height);
        if (!canBuild)
        {
            // 只闪红不够：告诉玩家是越界还是已经占了
            FeedbackFx.Popup(grid.GetWorldPosition(x, y) + Vector3.up * 0.35f,
                BuildDenyReason(x, y), new Color(1f, 0.62f, 0.45f));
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
        bool insidePreview = x >= previewPosition.x && x < previewPosition.x + selectedBuilding.width &&
                             y >= previewPosition.y && y < previewPosition.y + selectedBuilding.height;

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
    private void PlaceBuilding(int startX, int startY)
    {
        if (selectedBuilding == null) return;

        // 先存一份：RequestEnterNormalMode() 会触发状态变化，
        // BuildManager 自己的 HandleGameStateChange 会把 selectedBuilding 置空。
        // 以前直接在“置空之后”读 selectedBuilding，每次建造都会抛 NullReferenceException。
        BuildingData placingBuilding = selectedBuilding;

        // 这个点就是 (startX, startY) 格子的左下角顶点
        Vector3 placementPosition = grid.GetWorldPosition(startX, startY);

        // 建造前校验余额。以前是直接 AddMoney(-cost) 再由 GameManager 把负数夹到 0，
        // 相当于钱不够也能白拿建筑。
        bool freeBuild = FreeBuildMode.Active;
        int buildCost = GameManager.Instance.GetBuildCost(selectedBuilding);
        if (!freeBuild && GameManager.Instance.money < buildCost)
        {
            Debug.LogWarning($"金钱不足，无法建造 {selectedBuilding.name}：需要 {buildCost}，当前 {GameManager.Instance.money}。");
            AudioManager.PlaySfx("error", 0.8f);
            FeedbackFx.Popup(placementPosition + Vector3.up * 0.5f, "现金不足", new Color(1f, 0.55f, 0.45f));
            ExitBuildMode();
            GameManager.Instance.RequestEnterNormalMode();
            return;
        }
        // 实例化建筑，它的Pivot(底部中心)会被精确地放置在 placementPosition 上
        GameObject buildingGO = Instantiate(selectedBuilding.prefab, placementPosition, Quaternion.identity, buildingParent);

        BuildingInstance buildingInstance = buildingGO.GetComponent<BuildingInstance>();
        if (buildingInstance != null)
        {
            buildingInstance.Initialize(selectedBuilding);
            // 住宅/商铺从工地开始；道路、农田、装饰立即完工
            buildingInstance.BeginConstruction();
            buildingInstance.PlayPlacementPop();
        }
        else
        {
            Debug.LogError($"放置的建筑 {selectedBuilding.name} 的Prefab上没有找到 BuildingInstance 脚本！");
        }
        if (!freeBuild)
        {
            GameManager.Instance.AddMoney(-buildCost);
            GameManager.Instance.totalBuildSpend += buildCost;
        }
        AudioManager.PlaySfx("build", 0.9f);
        FeedbackFx.Crystal(placementPosition + Vector3.up * 0.2f, new Color(0.9f, 0.82f, 0.64f, 0.9f), 9, 0.9f);
        FeedbackFx.Shake(0.022f, 0.12f);
        grid.PlaceObjectOnArea(startX, startY, selectedBuilding.width, selectedBuilding.height,
                new PlacedObject(selectedBuilding, startX, startY, buildingInstance));
        if (buildingInstance != null)
        {
            buildingInstance.UpdateRoadConnectionStatus();
            if (selectedBuilding.buildingType == BuildingType.Road) buildingInstance.RefreshRoadSprite();
            // 住宅/商铺离路太远不会营业，落地就说明，别让玩家等半天
            if (!buildingInstance.IsConnectedToRoad
                && (selectedBuilding.buildingType == BuildingType.Residential
                    || selectedBuilding.buildingType == BuildingType.Commercial))
            {
                FeedbackFx.Popup(placementPosition + Vector3.up * 0.6f, "没挨着路，没法营业",
                    new Color(1f, 0.62f, 0.45f));
                AudioManager.PlaySfx("error", 0.7f);
            }
            if (selectedBuilding.buildingType == BuildingType.Commercial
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
            NotifyNeighborsOfRoadPlacement(startX, startY, selectedBuilding.width, selectedBuilding.height);
        }
        EconomyMath.InvalidateLocalDemand();
        Debug.Log($"在 ({startX},{startY}) 放置了建筑 {selectedBuilding.name}。");

        // 道路连续铺设：留在建造模式，下一帧虚影会跟着光标重新出现
        bool chainRoad = placingBuilding.buildingType == BuildingType.Road;
        if (freeBuild)
        {
            // 自由建造保持当前建筑选中，连续放置，直到右键/ESC
        }
        else if (chainRoad)
        {
            if (!roadChainHintShown)
            {
                roadChainHintShown = true;
                HudDirector.Toast("连续铺路：继续点击 · 再点“建造”退出");
            }
        }
        else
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

        // 放下/拆掉建筑就落一次盘，避免中途退出丢掉整天的布置
        GameManager.Instance.SaveGameState();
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

        if (isInBuildMode)
        {
            // 丢掉上一栋的预览，并把网格重新显示出来
            if (previewObject != null)
            {
                Destroy(previewObject);
                previewObject = null;
            }
            ShowGridVisual();
        }
    }

    private void HandleGameStateChange(GameState state)
    {
        // 离开 Normal（进入建造、换日、最终战）时一律退出拆除模式
        if (state != GameState.Normal) ExitDemolishMode();

        if (state == GameState.Building)
        {
            selectedBuilding = GameManager.Instance.RequestedBuilding;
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
        ShowGridVisual();

        // 桌面设备一进建造模式就把虚影放到光标下，避免“先盲点一次才看得到预览”
        if (Input.mousePresent && selectedBuilding != null)
        {
            UpdatePreviewFollowPointer();
        }

        // 光标没落在地图上（或触屏根本没有悬停）时也要给出虚影，否则玩家仍然在盲点
        if (previewObject == null)
        {
            CreatePreviewNearCamera();
        }

        Debug.Log("进入建造模式");
    }

    private void ExitBuildMode()
    {
        if (!isInBuildMode) return;
        DestroyPreview();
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
        Debug.Log("进入拆除模式：第一次点击选中，再点同一栋确认拆除。");
    }

    public void ExitDemolishMode()
    {
        ClearDemolishCandidate();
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
        return buildingDatabase.allBuildings
            .Where(b => b != null && b.buildingType == data.buildingType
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
        GameManager.Instance.SaveGameState();
        return true;
    }

    private void Demolish(PlacedObject placedObject)    {
        BuildingData data = placedObject.GetBuildingData();
        if (data == null) return;

        int originX = placedObject.GetOriginX();
        int originY = placedObject.GetOriginY();
        BuildingInstance instance = placedObject.GetInstance();
        Vector3 popupPosition = instance != null ? instance.transform.position + Vector3.up * 0.45f : Vector3.zero;

        // 正式游戏中喷泉是“海洋之心”的替换锚点；自由建造允许清空一切
        bool freeBuild = FreeBuildMode.Active;
        if (!freeBuild && ((fountainBuildingData != null && data == fountainBuildingData) || data.isSpecialReplacement))
        {
            AudioManager.PlaySfx("error", 0.7f);
            FeedbackFx.Popup(popupPosition, data.isSpecialReplacement ? "海洋之心无法拆除" : "喷泉无法拆除", new Color(1f, 0.62f, 0.5f));
            ClearDemolishCandidate();
            return;
        }

        // 第一天全额返还：让新玩家敢拆敢试；自由建造不结算金钱
        float refundRatio = GameManager.Instance.day == 1 ? 1f : demolishRefundRatio;
        int refund = freeBuild ? 0 : Mathf.RoundToInt(data.cost * refundRatio);

        ClearDemolishCandidate();

        grid.ClearObjectArea(originX, originY, data.width, data.height);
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
        NotifyNeighborsOfRoadPlacement(originX, originY, data.width, data.height);
        EconomyMath.InvalidateLocalDemand();

        Debug.Log($"拆除了 {data.buildingName}，返还 {refund}。");
        GameManager.Instance.SaveGameState();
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
        if (selectedBuilding == null) return;
        if (Camera.main == null) return;

        Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
        if (!Physics.Raycast(ray, out RaycastHit hit, 100f) || !TryGetTargetCell(hit.point, out int x, out int y))
        {
            ClearHighlights();
            SetPreviewVisible(false);
            return;
        }

        SetPreviewVisible(true);
        bool canBuild = grid.CanBuildArea(x, y, selectedBuilding.width, selectedBuilding.height);

        if (previewObject == null)
        {
            if (canBuild) CreatePreview(x, y);
        }
        else
        {
            previewObject.transform.position = grid.GetWorldPosition(x, y);
            previewPosition = new Vector2Int(x, y);
        }

        TintPreview(canBuild);
        Color cellColor = canBuild
            ? new Color(0.15f, 1f, 0.2f, 0.75f)
            : (denyFlash > 0f ? new Color(1f, 0.1f, 0.05f, 1f) : new Color(1f, 0.15f, 0.1f, 0.75f));
        UpdateAreaHighlight(x, y, selectedBuilding.width, selectedBuilding.height, cellColor);
    }

    private bool TryGetTargetCell(Vector3 worldPosition, out int x, out int y)
    {
        grid.GetXY(worldPosition, out x, out y);
        return x >= 0 && y >= 0 && x < gridWidth && y < gridHeight;
    }

    private string BuildDenyReason(int x, int y)
    {
        BuildingData data = selectedBuilding;
        if (data == null) return "无法建造";
        for (int dx = 0; dx < data.width; dx++)
        {
            for (int dy = 0; dy < data.height; dy++)
            {
                GridObject cell = grid.GetGridObject(x + dx, y + dy);
                if (cell == null || !cell.isBuildable) return "超出可建造区域";
            }
        }
        return "这里已经有建筑";
    }

    private void CreatePreview(int x, int y)
    {
        if (selectedBuilding == null) return;

        Vector3 placementPosition = grid.GetWorldPosition(x, y);
        previewObject = Instantiate(selectedBuilding.prefab, placementPosition, Quaternion.identity, buildingParent);
        previewPosition = new Vector2Int(x, y);

        // 虚影不跑逻辑
        if (previewObject.TryGetComponent<BuildingInstance>(out var instance)) instance.enabled = false;

        // 虚影自带的碰撞体会被射线打到，导致虚影自己骗自己的位置
        foreach (Collider collider in previewObject.GetComponentsInChildren<Collider>()) collider.enabled = false;

        previewRenderer = previewObject.GetComponent<SpriteRenderer>();
        TintPreview(true);
    }

    private void SetPreviewVisible(bool visible)
    {
        if (previewRenderer != null) previewRenderer.enabled = visible;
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

        if (Camera.main != null &&
            TryGetTargetCell(Camera.main.transform.position, out int cameraX, out int cameraY) &&
            grid.CanBuildArea(cameraX, cameraY, selectedBuilding.width, selectedBuilding.height))
        {
            CreatePreview(cameraX, cameraY);
            return;
        }

        // 镜头中心也被占时，退而求其次找第一块空地
        for (int y = 0; y < gridHeight; y++)
        {
            for (int x = 0; x < gridWidth; x++)
            {
                if (!grid.CanBuildArea(x, y, selectedBuilding.width, selectedBuilding.height)) continue;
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
        for (int x = 0; x < gridWidth; x++)
        {
            for (int y = 0; y < gridHeight; y++)
            {
                PlacedObject placedObject = grid.GetGridObject(x, y)?.GetPlacedObject();
                if (placedObject != null && placedObject.IsOrigin(x, y))
                {
                    BuildingSaveData data = placedObject.GetSaveData();
                    if (data != null)
                    {
                        buildingsData.Add(data);
                    }
                }
            }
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
        LoadBuildingsFromSave(layoutData.GetBuildingSaveData());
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
        List<BuildingInstance> allLoadedInstances = new List<BuildingInstance>();
        foreach (var data in buildingsData)
        {
            BuildingData buildingData = FindBuildingData(data.buildingName);
            if (buildingData == null)
            {
                Debug.LogError($"无法从存档加载建筑，找不到名为 '{data.buildingName}' 的BuildingData！");
                continue;
            }

            // 越界坐标以前会被静默忽略：对象实例化了却没登记到网格上，于是看不见、不能修路，
            // 下次存档还会被丢掉。这里直接跳过并报警，避免出现“幽灵建筑”。
            if (data.gridX < 0 || data.gridY < 0 ||
                data.gridX + buildingData.width > gridWidth || data.gridY + buildingData.height > gridHeight)
            {
                Debug.LogWarning($"存档中的建筑 '{data.buildingName}' 坐标 ({data.gridX},{data.gridY}) " +
                                 $"超出 {gridWidth}x{gridHeight} 网格范围，已跳过。");
                continue;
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
                allLoadedInstances.Add(buildingInstance);
                if (fountainBuildingData != null && buildingData == fountainBuildingData)
                {
                    this.fountainInstance = buildingInstance;
                    Debug.Log("<color=green>喷泉实例已在加载时成功重新链接！</color>");
                }
            }

            grid.PlaceObjectOnArea(data.gridX, data.gridY, buildingData.width, buildingData.height,
                new PlacedObject(buildingData, data.gridX, data.gridY, buildingInstance));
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
    }
}
