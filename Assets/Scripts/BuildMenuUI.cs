// BuildMenuUI.cs (修改后)
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

public class BuildMenuUI : MonoBehaviour
{
    [Header("UI引用")]
    [SerializeField] private RectTransform buildButtonRect; // 主建设按钮的RectTransform
    [SerializeField] private RectTransform buildMenuPanelRect; // 菜单主面板的RectTransform
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private Transform contentParent; // 建筑列表的Content对象
    [SerializeField] private GameObject buildingListItemPrefab;
    [SerializeField] private List<TabButton> tabs;
    
    [SerializeField] private ScrollRect buildingListScrollRect; // 拖入包含建筑列表的ScrollRect组件

    [Header("数据和设置")]
    private BuildingDatabase buildingDatabase;
    [SerializeField] private float animationDuration = 0.3f;
    [Tooltip("面板左边缘：琪拉立绘约占屏幕左侧 650px，菜单从她右边开始")]
    [SerializeField] private float kiraSafeWidth = 672f;
    [Tooltip("面板右边缘与建造按钮之间的留白")]
    [SerializeField] private float buildButtonMargin = 24f;
    [Tooltip("菜单面板贴屏幕上下边的最小留白。建造按钮变小后直接对齐会把面板顶出屏幕外")]
    [SerializeField] private float panelScreenMargin = 24f;
    private float openX = -190f;

    private bool isMenuOpen = false;
    /// 菜单是否正开着。拆除按钮要据此让出右下角，故此用静态方便其他 UI 直接读。
    public static bool IsAnyMenuOpen { get; private set; }

    public RectTransform PanelRect => buildMenuPanelRect;
    public RectTransform BuildButtonRect => buildButtonRect;
    public ScrollRect ListScroll => buildingListScrollRect;
    public Transform ContentParent => contentParent;
    public List<TabButton> Tabs => tabs;
    public void SetOpenX(float value) => openX = value;

    private Coroutine animationCoroutine;
    private Canvas mainCanvas; // 缓存主Canvas
    private TextMeshProUGUI buildButtonLabel;

    private void Awake()
    {
        buildingDatabase = Resources.Load<BuildingDatabase>("BuildingDatabase");
        if (buildingDatabase == null)
        {
            Debug.LogError("!!!!!!!!!! BUILD MENU UI 修复失败: 无法从 Resources 加载 BuildingDatabase! !!!!!!!!!!");
        }
        mainCanvas = GetComponentInParent<Canvas>();
        if (mainCanvas == null)
        {
            Debug.LogError("BuildMenuUI必须在一个Canvas下才能正常工作！");
            return;
        }
        IsAnyMenuOpen = false;

        // 场景里的引用是空的，自动补上；否则下面的滚动设置和滚轮组件都不会执行
        if (buildingListScrollRect == null)
            buildingListScrollRect = GetComponentInChildren<ScrollRect>(true);

        if (buildingListScrollRect != null)
        {
            buildingListScrollRect.vertical = false;
            buildingListScrollRect.horizontal = true;
            buildingListScrollRect.movementType = ScrollRect.MovementType.Clamped;
            if (buildingListScrollRect.GetComponent<HorizontalWheelScroll>() == null)
            {
                buildingListScrollRect.gameObject.AddComponent<HorizontalWheelScroll>();
            }
            // 置空并关闭，避免 ScrollRect.LateUpdate 每帧重新激活竖向滚动条
            if (buildingListScrollRect.verticalScrollbar != null)
            {
                buildingListScrollRect.verticalScrollbar.gameObject.SetActive(false);
                buildingListScrollRect.verticalScrollbar = null;
            }
            // 横向滚动条保留引用给视口扩展，只把视觉隐藏
            if (buildingListScrollRect.horizontalScrollbar != null)
            {
                foreach (var img in buildingListScrollRect.horizontalScrollbar.GetComponentsInChildren<Image>(true))
                {
                    var c = img.color; c.a = 0f; img.color = c;
                    img.raycastTarget = false;
                }
            }
        }

        // 旧场景把 Viewport 存成了 0 尺寸；运行时拉满，免得整套卡片被 Mask 裁空
        if (buildingListScrollRect != null && buildingListScrollRect.viewport != null)
        {
            RectTransform vp = buildingListScrollRect.viewport;
            vp.anchorMin = Vector2.zero;
            vp.anchorMax = Vector2.one;
            vp.offsetMin = Vector2.zero;
            vp.offsetMax = Vector2.zero;
        }
        if (contentParent == null && buildingListScrollRect != null)
        {
            contentParent = buildingListScrollRect.content;
        }

        // 6 张默认卡刚好收进面板；更多卡再横向滚动
        if (contentParent != null)
        {
            var layout = contentParent.GetComponent<HorizontalLayoutGroup>();
            if (layout != null) layout.spacing = 5f;
        }
        else
        {
            // 尝试自动查找，如果未在Inspector中指定
            buildingListScrollRect = GetComponentInChildren<ScrollRect>();
            if (buildingListScrollRect == null)
            {
                Debug.LogWarning("在BuildMenuUI中找不到ScrollRect组件，请在Inspector中手动指定。滑动行为可能不正确。");
            }
        }

        // 初始时将菜单完全移出屏幕右侧
        buildMenuPanelRect.anchoredPosition = new Vector2(2000f, 0);
        canvasGroup.alpha = 0;
        canvasGroup.interactable = false;
        canvasGroup.blocksRaycasts = false;

        // 建造模式里同一按钮是取消；把文字也改掉，别让玩家以为是开菜单
        if (buildButtonRect != null)
            buildButtonLabel = buildButtonRect.GetComponentInChildren<TextMeshProUGUI>(true);
        
        // 为每个选项卡按钮添加监听器
        foreach (var tab in tabs)
        {
            tab.Toggle.onValueChanged.AddListener((isSelected) =>
            {
                if (isSelected)
                {
                    OnTabSelected(tab);
                }
            });
        }
    }

    private void OnEnable()
    {
        GameManager.OnGameStateChanged += HandleGameStateChanged;
        RefreshBuildButtonLabel(GameManager.Existing != null ? GameManager.Existing.CurrentState : GameState.Normal);
    }

    private void OnDisable()
    {
        GameManager.OnGameStateChanged -= HandleGameStateChanged;
    }

    private void HandleGameStateChanged(GameState state)
    {
        RefreshBuildButtonLabel(state);
    }

    private void RefreshBuildButtonLabel(GameState state)
    {
        if (buildButtonLabel != null)
            buildButtonLabel.text = state == GameState.Building ? "取消" : "建造";
    }

    // 主建设按钮调用的方法
    public void ToggleMenu()
    {
        // 建造模式下点右下角“取消”直接退出，不再叠开菜单
        if (GameManager.Instance != null && GameManager.Instance.CurrentState == GameState.Building)
        {
            GameManager.Instance.RequestEnterNormalMode();
            return;
        }
        isMenuOpen = !isMenuOpen;
        IsAnyMenuOpen = isMenuOpen;
        if (isMenuOpen)
        {
            OpenMenu();
        }
        else
        {
            CloseMenu();
        }
    }

    private void OpenMenu()
    {
        // 1. 先按琪拉立绘和建造按钮之间可用的宽度收窄面板
        buildMenuPanelRect.gameObject.SetActive(true);
        ApplyAvailableWidth();

        // 2. 设置菜单的高度并与建设按钮对齐，再把左边缘对齐到琪拉右侧
        SetPanelPositionAndHeight();
        AlignRightOfKira();
        BuildMenuSkin19.Apply(this);

        // 3. 默认选中并显示第一个选项卡的内容；第一天先推商业页，配合首个商铺目标
        if (tabs.Count > 0)
        {
            int defaultTab;
            if (PrologueBridge.TutorialRoadTab)
            {
                defaultTab = 0;
                for (int i = 0; i < tabs.Count; i++)
                    if (tabs[i].Category == BuildingType.Road) { defaultTab = i; break; }
            }
            else defaultTab = GameManager.Instance != null && GameManager.Instance.day == 1
                             && GameManager.Instance.commercialBuiltCount == 0 && tabs.Count > 2
                ? 2
                : 0;
            // 场景刚加载时监听器可能还没注册，isOn=true 不会触发 onValueChanged；
            // 这里主动刷新一次，保证第一次打开菜单就有建筑卡
            tabs[defaultTab].Toggle.isOn = true;
            OnTabSelected(tabs[defaultTab]);
        }

        // 3.5 列表填充后高度可能变化；按实际世界坐标再夹一次，低分辨率下也别切底
        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(buildMenuPanelRect);
        ClampPanelToScreen();

        // 4. 从屏幕外滑入
        if (animationCoroutine != null) StopCoroutine(animationCoroutine);
        float hiddenX = openX + HiddenOffset();
        buildMenuPanelRect.anchoredPosition = new Vector2(hiddenX, buildMenuPanelRect.anchoredPosition.y);
        animationCoroutine = StartCoroutine(AnimatePanel(hiddenX, openX, true));
    }

    /// <summary>CanvasScaler 会把参考像素放大/缩小；安全区常量要跟着换算。</summary>
    private float CanvasScaleFactor()
    {
        Canvas canvas = buildMenuPanelRect != null ? buildMenuPanelRect.GetComponentInParent<Canvas>() : null;
        return canvas != null ? Mathf.Max(0.0001f, canvas.scaleFactor) : 1f;
    }

    /// <summary>面板宽度 = 立绘右缘到建造按钮左缘之间的距离。</summary>
    private void ApplyAvailableWidth()
    {
        if (buildButtonRect == null) return;
        float scale = Mathf.Max(0.0001f, buildMenuPanelRect.lossyScale.x);
        float canvasScale = CanvasScaleFactor();
        Vector3[] corners = new Vector3[4];
        buildButtonRect.GetWorldCorners(corners);
        float desiredWidth = Mathf.Max(640f * canvasScale,
            corners[0].x - buildButtonMargin * canvasScale - kiraSafeWidth * canvasScale);
        // rect.width = 锚点撑开的宽度 + sizeDelta；直接写 sizeDelta 会多出一截，面板右缘跑出屏幕
        float anchorWidth = buildMenuPanelRect.rect.width - buildMenuPanelRect.sizeDelta.x;
        float desiredLocal = desiredWidth / scale - anchorWidth;
        if (Mathf.Abs(buildMenuPanelRect.sizeDelta.x - desiredLocal) > 0.5f)
        {
            buildMenuPanelRect.sizeDelta = new Vector2(desiredLocal, buildMenuPanelRect.sizeDelta.y);
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(buildMenuPanelRect);
        }
    }

    /// <summary>把面板左边缘挪到立绘右侧，并记下打开状态的 anchoredPosition。</summary>
    private void AlignRightOfKira()
    {
        Canvas.ForceUpdateCanvases();
        Vector3[] corners = new Vector3[4];
        buildMenuPanelRect.GetWorldCorners(corners);
        float shift = kiraSafeWidth * CanvasScaleFactor() - corners[0].x;
        buildMenuPanelRect.position += new Vector3(shift, 0f, 0f);
        openX = buildMenuPanelRect.anchoredPosition.x;
    }

    /// <summary>从打开位置再往右移动多少本地单位才能完全出屏。</summary>
    private float HiddenOffset()
    {
        float scale = Mathf.Max(0.0001f, buildMenuPanelRect.lossyScale.x);
        return (Screen.width + 80f - kiraSafeWidth * CanvasScaleFactor()) / scale;
    }

    /// <summary>选中建筑/打开别的面板时把菜单收起来，避免两层 UI 叠在一起。</summary>
    public void CloseMenuIfOpen()
    {
        if (!isMenuOpen) return;
        isMenuOpen = false;
        IsAnyMenuOpen = false;
        CloseMenu();
    }

    private void CloseMenu()
    {
        if (GameManager.Instance.CurrentState == GameState.Building)
        {
            GameManager.Instance.RequestEnterNormalMode();
        }
        
        // 执行滑出动画
        if (animationCoroutine != null) StopCoroutine(animationCoroutine);
        float hiddenX = openX + HiddenOffset();
        animationCoroutine = StartCoroutine(AnimatePanel(buildMenuPanelRect.anchoredPosition.x, hiddenX, false));
    }

    /// <summary>以实际世界坐标为准，保证面板四边都在屏幕内。</summary>
    private void ClampPanelToScreen()
    {
        if (buildMenuPanelRect == null) return;
        float margin = panelScreenMargin * CanvasScaleFactor();
        Vector3[] corners = new Vector3[4];
        buildMenuPanelRect.GetWorldCorners(corners);
        float bottom = corners[0].y;
        float top = corners[1].y;
        float shift = 0f;
        if (bottom < margin) shift = margin - bottom;
        else if (top > Screen.height - margin) shift = (Screen.height - margin) - top;
        if (Mathf.Abs(shift) > 0.01f)
            buildMenuPanelRect.position += new Vector3(0f, shift, 0f);
    }

    private void SetPanelPositionAndHeight()
    {

        // 1. 确保两个RectTransform都在同一个Canvas下，这样它们的坐标系才有可比性
        if (buildButtonRect.root != buildMenuPanelRect.root)
        {
            Debug.LogError("建设按钮和菜单面板不在同一个Canvas下，无法直接对齐！");
            return;
        }

        // 2. 获取建设按钮的中心点在其父RectTransform中的本地坐标
        Vector2 buttonCenterLocalPos = buildButtonRect.anchoredPosition;

        // 3. 将这个本地坐标转换成菜单面板的父RectTransform中的坐标
        //    这步是关键，它处理了两个UI元素可能不在同一个直接父级下的情况。
        Vector3 buttonWorldPos = buildButtonRect.TransformPoint(buildButtonRect.rect.center);
        Vector2 targetLocalPos = ((RectTransform)buildMenuPanelRect.parent).InverseTransformPoint(buttonWorldPos);

        // 4. 设置菜单面板的位置
        //    我们只需要设置Y轴，X轴由滑入/滑出动画控制
        //    面板以“高度中心 = 按钮中心”对齐，但按钮现在小且靠下，
        //    直接套用会让面板下半截跑到屏幕外（列表卡片被切掉），所以要夹到屏幕内
        float panelCenterY = targetLocalPos.y;
        Rect parentRect = ((RectTransform)buildMenuPanelRect.parent).rect;
        float halfHeight = buildMenuPanelRect.rect.height * 0.5f;
        float minY = parentRect.yMin + halfHeight + panelScreenMargin;
        float maxY = parentRect.yMax - halfHeight - panelScreenMargin;
        if (minY > maxY) minY = maxY = (parentRect.yMin + parentRect.yMax) * 0.5f;
        panelCenterY = Mathf.Clamp(panelCenterY, minY, maxY);

        // pivot 不在垂直中心时 anchoredPosition 不等于中心点，这里按 pivot 反算一次
        panelCenterY -= (buildMenuPanelRect.pivot.y - 0.5f) * buildMenuPanelRect.rect.height;

        buildMenuPanelRect.anchoredPosition = new Vector2(buildMenuPanelRect.anchoredPosition.x, panelCenterY);

        // （可选）如果你还想让菜单面板的高度和按钮一样
        // float buttonHeight = buildButtonRect.rect.height;
        // buildMenuPanelRect.sizeDelta = new Vector2(buildMenuPanelRect.sizeDelta.x, buttonHeight);
    }



    private IEnumerator AnimatePanel(float startX, float targetX, bool isOpening)
    {
        float time = 0f;
        canvasGroup.interactable = false;
        canvasGroup.blocksRaycasts = false;
        
        if(isOpening) canvasGroup.alpha = 1;

        while (time < animationDuration)
        {
            time += Time.deltaTime;
            float progress = time / animationDuration;
            float newX = Mathf.Lerp(startX, targetX, progress);
            buildMenuPanelRect.anchoredPosition = new Vector2(newX, buildMenuPanelRect.anchoredPosition.y);
            yield return null;
        }

        buildMenuPanelRect.anchoredPosition = new Vector2(targetX, buildMenuPanelRect.anchoredPosition.y);
        
        if (isOpening)
        {
            canvasGroup.interactable = true;
            canvasGroup.blocksRaycasts = true;
        }
        else
        {
            canvasGroup.alpha = 0;
            buildMenuPanelRect.gameObject.SetActive(false);
        }
    }

    private bool listPopulated;
    private int lastPopulateDay = -1;
    private BuildingType lastPopulateCategory;

    private void OnTabSelected(TabButton selectedTab)
    {
        foreach (var tab in tabs)
        {
            tab.SetSelected(tab == selectedTab);
        }

        // 同一天、同一分类重复打开时列表内容不变；卡片自己会刷新可购买状态
        int day = GameManager.Instance != null ? GameManager.Instance.day : -1;
        if (listPopulated && lastPopulateCategory == selectedTab.Category && lastPopulateDay == day)
        {
            return;
        }
        listPopulated = true;
        lastPopulateCategory = selectedTab.Category;
        lastPopulateDay = day;
        PopulateBuildingList(selectedTab.Category);
    }

    private void PopulateBuildingList(BuildingType category)
    {
        // 先把旧项收集出来再处理：SetParent 会改变正在遍历的子节点集合，
        // 直接在 foreach 里 SetParent 会跳过元素，导致旧项没被销毁、列表越堆越多。
        List<Transform> oldItems = new List<Transform>();
        foreach (Transform child in contentParent) oldItems.Add(child);

        foreach (Transform child in oldItems)
        {
            // 先脱离父级再销毁：Destroy 要到帧末才生效，
            // 否则 LayoutGroup 会在本帧把“已删除的旧项 + 新项”一起排版，出现一帧错位。
            child.SetParent(null, false);
            Destroy(child.gameObject);
        }
        // 1. 同类建筑全部展示：未到解锁日的也放进去，玩家能看到接下来的目标
        List<BuildingData> buildingsToShow = buildingDatabase.GetBuildingsByType(category)
            .Where(b => b != null && !b.isTrueVersion)
            .Where(b => !b.newGamePlusOnly || GameManager.Instance.isNewGamePlus)
            .Where(b => b.unlockDay <= 9)
            .OrderBy(b => b.unlockDay)
            .ThenBy(b => b.cost)
            .ToList();
        // 2. If in NG+, get the runtime-generated true buildings（仍然只在解锁后出现）
        if (GameManager.Instance.isNewGamePlus)
        {
            List<BuildingData> trueBuildings = UnlockManager.Instance.GetUnlockedTrueBuildingsForCategory(category);
            buildingsToShow.AddRange(trueBuildings);
        }

        // 3. Instantiate UI items for the combined list
        foreach (BuildingData data in buildingsToShow)
        {
            GameObject itemGO = Instantiate(buildingListItemPrefab, contentParent);
            BuildingListItemUI itemUI = itemGO.GetComponent<BuildingListItemUI>();
            if (itemUI != null)
            {
                itemUI.Setup(data, UnlockManager.Instance.IsUnlocked(data.name));
            }
        }
    }

    
    // 你的TabButton辅助类 (保持不变)
    [System.Serializable]
    public class TabButton
    {
        public BuildingType Category;
        public Toggle Toggle;
        public Image BackgroundImage;
        public Color SelectedColor = Color.white;
        public Color DeselectedColor = Color.gray;

        public void SetSelected(bool isSelected)
        {
            if (BackgroundImage != null)
            {
                BackgroundImage.color = isSelected ? SelectedColor : DeselectedColor;
            }
        }
    }
}
