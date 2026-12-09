// ArtReviewPanel.cs
// R44 美术评审面板：F10 开关，正式发行包不编译。
#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 运行时美术评审：岛屿/建筑候选、昼夜、Cel/ColorGrade、HUD/居民/网格显隐。
/// 只改当前运行实例，不写存档。C1 与 C3 都保留，不自动淘汰。
/// </summary>
public class ArtReviewPanel : MonoBehaviour
{
    public enum IslandVariant { Original, A2, A3, B1 }
    public enum BuildingVariant { Original, C1, C3 }

    public static ArtReviewPanel Instance { get; private set; }

    private static readonly Dictionary<string, string> KeyByChineseName = new Dictionary<string, string>
    {
        { "平房", "bungalow" }, { "高脚屋", "hut" }, { "鱼店", "shop" }, { "瞭望塔", "tower" }
    };
    private static readonly string[] Keys = { "bungalow", "hut", "shop", "tower" };
    private static readonly string[] ChineseNames = { "平房", "高脚屋", "鱼店", "瞭望塔" };

    private Canvas canvas;
    private GameObject panelRoot;
    private Slider timeSlider;
    private TextMeshProUGUI timeValue;
    private TextMeshProUGUI islandNote;
    private TextMeshProUGUI buildingNote;
    private bool open;

    private IslandVariant island = IslandVariant.Original;
    private readonly Dictionary<string, BuildingVariant> buildings = new Dictionary<string, BuildingVariant>
    {
        { "bungalow", BuildingVariant.Original }, { "hut", BuildingVariant.Original },
        { "shop", BuildingVariant.Original }, { "tower", BuildingVariant.Original }
    };
    private readonly Dictionary<string, Sprite> candidateSprites = new Dictionary<string, Sprite>();
    private readonly Dictionary<IslandVariant, Sprite> islandSprites = new Dictionary<IslandVariant, Sprite>();
    private readonly Dictionary<SpriteRenderer, Sprite> originalSprites = new Dictionary<SpriteRenderer, Sprite>();
    private Sprite originalIsland;

    private bool celOn = true;
    private bool gradeOn = true;
    private readonly Dictionary<SpriteRenderer, Material> celSwapped = new Dictionary<SpriteRenderer, Material>();
    private Material defaultSpriteMaterial;

    private bool hudHidden;
    private bool residentsHidden;
    private bool gridHidden;
    private readonly List<GameObject> hiddenResidents = new List<GameObject>();

    private bool timeFrozen;
    private float reviewProgress = 0.25f;
    private bool timeInitialized;
    private static readonly FieldInfo DayTimerField =
        typeof(GameManager).GetField("dayTimer", BindingFlags.Instance | BindingFlags.NonPublic);

    private readonly List<Option> options = new List<Option>();
    private float nextScan;
    private float nextUiRefresh;
    private bool variantsDirty;

    private class Option
    {
        public Image image;
        public Button button;
        public Func<bool> selected;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        SceneManager.sceneLoaded += (scene, mode) =>
        {
            if (scene.name == "SampleScene") Create();
        };
        if (SceneManager.GetActiveScene().name == "SampleScene") Create();
    }

    private static void Create()
    {
        if (Instance != null) return;
        var go = new GameObject("[ArtReviewPanel]");
        Instance = go.AddComponent<ArtReviewPanel>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        foreach (string key in Keys) buildings[key] = BuildingVariant.Original;
        BuildUi();
        panelRoot.SetActive(false);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        foreach (var sp in candidateSprites.Values) if (sp != null) Destroy(sp);
        foreach (var sp in islandSprites.Values) if (sp != null) Destroy(sp);
        candidateSprites.Clear();
        islandSprites.Clear();
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.F10)) Toggle();

        if (Time.unscaledTime >= nextScan)
        {
            nextScan = Time.unscaledTime + 0.5f;
            // 全原版时不再每帧回写，避免干扰升级/测试对同一批 SpriteRenderer 的换图
            if (variantsDirty || HasCandidates()) ApplyBuildingVariants();
            if (!celOn) EnforceCelOff();
            if (!gradeOn) EnforceGradeOff();
            if (residentsHidden) EnforceResidentsHidden();
            if (gridHidden) EnforceGridHidden();
        }

        if (open && Time.unscaledTime >= nextUiRefresh)
        {
            nextUiRefresh = Time.unscaledTime + 0.2f;
            RefreshUi();
        }
    }

    private void LateUpdate()
    {
        if (timeFrozen) ApplyTime(reviewProgress);
    }

    private void Toggle()
    {
        SetOpen(!open);
    }

    public void SetOpen(bool value)
    {
        open = value;
        panelRoot.SetActive(open);
        if (!open) return;

        GameManager gm = GameManager.Existing;
        if (gm != null)
        {
            if (gm.CurrentState == GameState.Building) gm.RequestEnterNormalMode();
            if (gm.DawnChoicePending) gm.ChooseFocus(DailyFocus.None);
        }
        if (!timeInitialized)
        {
            reviewProgress = CurrentProgress();
            timeInitialized = true;
        }
        // 用 .value 让滑块自带百分比标签同步，SetValueWithoutNotify 会留下旧数字
        if (timeSlider != null) timeSlider.value = reviewProgress;
        RefreshUi();
        Debug.Log("<color=yellow>[ArtReviewPanel] F10 打开评审面板</color>");
    }

    // ---------------------------------------------------------------- 岛屿 / 建筑

    public void SetIsland(IslandVariant variant)
    {
        island = variant;
        GameObject go = GameObject.Find("island_draw_1");
        SpriteRenderer sr = go != null ? go.GetComponent<SpriteRenderer>() : null;
        if (sr == null)
        {
            Debug.LogWarning("[ArtReviewPanel] 找不到 island_draw_1");
            return;
        }
        if (originalIsland == null) originalIsland = sr.sprite;

        if (variant == IslandVariant.Original)
        {
            if (originalIsland != null) sr.sprite = originalIsland;
        }
        else
        {
            Sprite sprite = IslandSprite(variant);
            if (sprite != null) sr.sprite = sprite;
        }
        RefreshUi();
    }

    private Sprite IslandSprite(IslandVariant variant)
    {
        if (islandSprites.TryGetValue(variant, out var cached)) return cached;
        string textureName = variant == IslandVariant.A2 ? "IslandHd/island_A2_lanczos_2x"
            : variant == IslandVariant.A3 ? "IslandHd/island_A3_x4plus_2x"
            : "IslandReview/island_B1_rebuild";
        var tex = Resources.Load<Texture2D>(textureName);
        if (tex == null)
        {
            Debug.LogWarning("[ArtReviewPanel] 缺少岛屿候选：" + textureName);
            return null;
        }
        var sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f),
            tex.width / 27.38f, 0, SpriteMeshType.FullRect);
        islandSprites[variant] = sprite;
        return sprite;
    }

    public void SetAllBuildings(BuildingVariant variant)
    {
        foreach (string key in Keys) buildings[key] = variant;
        variantsDirty = true;
        ApplyBuildingVariants();
        RefreshUi();
    }

    public void SetBuilding(string key, BuildingVariant variant)
    {
        if (!buildings.ContainsKey(key)) return;
        buildings[key] = variant;
        variantsDirty = true;
        ApplyBuildingVariants();
        RefreshUi();
    }

    private bool HasCandidates()
    {
        foreach (string key in Keys) if (buildings[key] != BuildingVariant.Original) return true;
        return false;
    }

    private void ApplyBuildingVariants()
    {
        foreach (var bi in FindObjectsOfType<BuildingInstance>())
        {
            BuildingData data = bi.GetBuildingData();
            if (data == null || !KeyByChineseName.TryGetValue(data.buildingName, out string key)) continue;
            SpriteRenderer sr = MainRenderer(bi.gameObject);
            if (sr == null) continue;
            if (!originalSprites.ContainsKey(sr)) originalSprites[sr] = sr.sprite;

            BuildingVariant variant = buildings[key];
            Sprite desired = variant == BuildingVariant.Original
                ? originalSprites[sr]
                : CandidateSprite(key, variant);
            if (desired != null && sr.sprite != desired) sr.sprite = desired;
        }
        variantsDirty = false;
    }

    // 新开局只有平房（InitialLayout 两栋 Resident_01），其余三栋补放到空地供即时评审
    private void SpawnMissingBuildings()
    {
        var bm = BuildManager.Instance;
        var grid = bm != null ? bm.GetGrid() : null;
        if (bm == null || grid == null || bm.buildingDatabase == null)
        {
            Debug.LogWarning("[ArtReviewPanel] BuildManager 未就绪，无法放置评审建筑");
            return;
        }
        int spawned = 0;
        for (int k = 0; k < Keys.Length; k++)
        {
            string display = ChineseNames[k];
            if (FindInstance(display) != null) continue;
            BuildingData data = bm.buildingDatabase.allBuildings
                .FirstOrDefault(b => b != null && b.buildingName == display);
            if (data == null || data.prefab == null || !TryFindFreeArea(grid, data.width, data.height, out int x, out int y))
            {
                Debug.LogWarning("[ArtReviewPanel] 无法放置评审建筑：" + display);
                continue;
            }
            GameObject go = Instantiate(data.prefab, grid.GetWorldPosition(x, y), Quaternion.identity, bm.buildingParent);
            var bi = go.GetComponent<BuildingInstance>();
            if (bi == null) { Destroy(go); continue; }
            bi.Initialize(data);
            bi.ApplyConstructionStage(-1);
            grid.PlaceObjectOnArea(x, y, data.width, data.height, new PlacedObject(data, x, y, bi));
            bi.UpdateRoadConnectionStatus();
            spawned++;
        }
        variantsDirty = true;
        ApplyBuildingVariants();
        Debug.Log($"[ArtReviewPanel] 放置评审建筑 {spawned} 栋");
    }

    private static BuildingInstance FindInstance(string displayName)
    {
        foreach (var bi in FindObjectsOfType<BuildingInstance>())
        {
            BuildingData data = bi.GetBuildingData();
            if (data != null && data.buildingName == displayName) return bi;
        }
        return null;
    }

    private static bool TryFindFreeArea(GridSystem grid, int w, int h, out int x, out int y)
    {
        // 先找挨着路的空地，建筑才能亮灯营业；没有就退回任意空地
        for (int pass = 0; pass < 2; pass++)
        {
            for (y = 0; y <= grid.height - h; y++)
            {
                for (x = 0; x <= grid.width - w; x++)
                {
                    if (!grid.CanBuildArea(x, y, w, h)) continue;
                    if (pass == 0 && !grid.GetNeighborsOfArea(x, y, w, h)
                            .Any(p => p.GetBuildingData() != null &&
                                      p.GetBuildingData().buildingType == BuildingType.Road)) continue;
                    return true;
                }
            }
        }
        x = y = 0;
        return false;
    }

    private static SpriteRenderer MainRenderer(GameObject go)
    {
        // 建筑主图不一定在根节点；排除气泡/阴影/地台后取面积最大的精灵
        SpriteRenderer best = null;
        float bestArea = 0f;
        foreach (var sr in go.GetComponentsInChildren<SpriteRenderer>(true))
        {
            if (sr.sprite == null) continue;
            string n = sr.gameObject.name;
            if (n == "InteractionBubble" || n.Contains("Shadow") || n.Contains("GroundPatch") ||
                n.Contains("EntranceApron") || n.Contains("DoorstepPath") || n.Contains("Scaffold")) continue;
            float area = sr.sprite.rect.width * sr.sprite.rect.height * sr.transform.lossyScale.x * sr.transform.lossyScale.y;
            if (area > bestArea) { bestArea = area; best = sr; }
        }
        return best != null ? best : go.GetComponent<SpriteRenderer>();
    }

    private Sprite CandidateSprite(string key, BuildingVariant variant)
    {
        string prefix = variant == BuildingVariant.C1 ? "c1" : "c3";
        string cacheKey = prefix + "_" + key;
        if (candidateSprites.TryGetValue(cacheKey, out var cached)) return cached;
        var tex = Resources.Load<Texture2D>("R43P3/" + cacheKey);
        if (tex == null)
        {
            Debug.LogWarning("[ArtReviewPanel] 缺建筑候选：R43P3/" + cacheKey);
            return null;
        }
        var sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.0025f),
            100f, 0, SpriteMeshType.FullRect);
        candidateSprites[cacheKey] = sprite;
        return sprite;
    }

    // ---------------------------------------------------------------- 画面

    public void SetCel(bool on)
    {
        celOn = on;
        var celMat = Day1CelSprite.Material;
        if (celMat == null) return;
        if (!on)
        {
            if (defaultSpriteMaterial == null)
            {
                var tmp = new GameObject("R44DefaultSpriteMat");
                defaultSpriteMaterial = tmp.AddComponent<SpriteRenderer>().sharedMaterial;
                Destroy(tmp);
            }
            foreach (var sr in FindObjectsOfType<SpriteRenderer>())
            {
                if (sr.sharedMaterial != celMat) continue;
                celSwapped[sr] = celMat;
                sr.sharedMaterial = defaultSpriteMaterial;
            }
        }
        else
        {
            foreach (var kv in celSwapped) if (kv.Key != null) kv.Key.sharedMaterial = kv.Value;
            celSwapped.Clear();
            foreach (var bi in FindObjectsOfType<BuildingInstance>())
                Day1CelSprite.Apply(bi, bi.GetBuildingData());
        }
        RefreshUi();
    }

    private void EnforceCelOff()
    {
        var celMat = Day1CelSprite.Material;
        if (celMat == null) return;
        if (defaultSpriteMaterial == null)
        {
            var tmp = new GameObject("R44DefaultSpriteMat");
            defaultSpriteMaterial = tmp.AddComponent<SpriteRenderer>().sharedMaterial;
            Destroy(tmp);
        }
        foreach (var sr in FindObjectsOfType<SpriteRenderer>())
        {
            if (sr.sharedMaterial != celMat) continue;
            celSwapped[sr] = celMat;
            sr.sharedMaterial = defaultSpriteMaterial;
        }
    }

    public void SetGrade(bool on)
    {
        gradeOn = on;
        Camera cam = Camera.main;
        if (cam != null)
        {
            var grade = cam.GetComponent<Day1ColorGrade>();
            if (grade != null) grade.enabled = on;
        }
        RefreshUi();
    }

    private void EnforceGradeOff()
    {
        Camera cam = Camera.main;
        if (cam == null) return;
        var grade = cam.GetComponent<Day1ColorGrade>();
        if (grade != null && grade.enabled) grade.enabled = false;
    }

    // ---------------------------------------------------------------- 显示

    public void SetHudHidden(bool hidden)
    {
        hudHidden = hidden;
        UIManager ui = UIManager.Instance;
        if (ui != null)
        {
            if (hidden) ui.HideInGameUI();
            else ui.ShowInGameUI();
        }
        var dawn = FindObjectOfType<DawnFocusCard>();
        if (dawn != null) dawn.gameObject.SetActive(!hidden);
        RefreshUi();
    }

    public void SetResidentsHidden(bool hidden)
    {
        residentsHidden = hidden;
        if (hidden)
        {
            CollectResidents();
            foreach (var go in hiddenResidents) if (go != null) go.SetActive(false);
        }
        else
        {
            foreach (var go in hiddenResidents) if (go != null) go.SetActive(true);
            hiddenResidents.Clear();
        }
        RefreshUi();
    }

    private void EnforceResidentsHidden()
    {
        CollectResidents();
        foreach (var go in hiddenResidents)
            if (go != null && go.activeSelf) go.SetActive(false);
    }

    private void CollectResidents()
    {
        foreach (var w in FindObjectsOfType<TownWalker>(true)) AddHidden(w.gameObject);
        foreach (var r in FindObjectsOfType<ResidentAI>(true)) AddHidden(r.gameObject);
        foreach (var m in FindObjectsOfType<MonsterAI>(true)) AddHidden(m.gameObject);
    }

    private void AddHidden(GameObject go)
    {
        if (go == null || !go.activeSelf || hiddenResidents.Contains(go)) return;
        hiddenResidents.Add(go);
    }

    public void SetGridHidden(bool hidden)
    {
        gridHidden = hidden;
        Transform grid = GridVisual;
        if (grid != null) grid.gameObject.SetActive(!hidden);
        RefreshUi();
    }

    private void EnforceGridHidden()
    {
        Transform grid = GridVisual;
        if (grid != null && grid.gameObject.activeSelf) grid.gameObject.SetActive(false);
    }

    private Transform gridVisual;
    private Transform GridVisual
    {
        get
        {
            if (gridVisual != null) return gridVisual;
            // 建造网格平时是 inactive，GameObject.Find 找不到，必须带 includeInactive
            foreach (var t in FindObjectsOfType<Transform>(true))
                if (t.name == "GridVisual") { gridVisual = t; break; }
            return gridVisual;
        }
    }

    // ---------------------------------------------------------------- 时间

    private static float CurrentProgress()
    {
        GameManager gm = GameManager.Existing;
        if (gm == null || gm.dayDuration <= 0.0001f) return 0.25f;
        var timer = DayTimerField != null ? (float)DayTimerField.GetValue(gm) : gm.dayDuration;
        return Mathf.Clamp(1f - timer / gm.dayDuration, 0f, 0.98f);
    }

    private static void ApplyTime(float progress)
    {
        GameManager gm = GameManager.Existing;
        if (gm == null || DayTimerField == null) return;
        DayTimerField.SetValue(gm, gm.dayDuration * (1f - Mathf.Clamp(progress, 0f, 0.98f)));
    }

    private void OnTimeSlider(float value)
    {
        reviewProgress = Mathf.Clamp(value, 0f, 0.98f);
        timeInitialized = true;
        GameManager gm = GameManager.Existing;
        if (gm != null && gm.CurrentState == GameState.Building) gm.RequestEnterNormalMode();
        ApplyTime(reviewProgress);
        RefreshUi();
    }

    /// <summary>评审/取证入口：直接设一天进度（0=清晨，0.98=夜间）。</summary>
    public void SetTimeProgress(float progress)
    {
        if (timeSlider != null) timeSlider.value = Mathf.Clamp(progress, 0f, 0.98f);
        else OnTimeSlider(progress);
    }

    public string StateSummary()
    {
        return $"island={island} cel={celOn} grade={gradeOn} hudHidden={hudHidden} " +
               $"residentsHidden={residentsHidden} gridHidden={gridHidden} frozen={timeFrozen} " +
               $"progress={reviewProgress:F2} buildings={buildings["bungalow"]}/{buildings["hut"]}/" +
               $"{buildings["shop"]}/{buildings["tower"]}";
    }

    public void SetTimeFrozen(bool frozen)
    {
        timeFrozen = frozen;
        if (frozen) reviewProgress = CurrentProgress();
        if (timeSlider != null) timeSlider.value = reviewProgress;
        RefreshUi();
    }

    // ---------------------------------------------------------------- 恢复默认

    /// <summary>评审构建里直接进建筑陈列；Editor 未把陈列加入 Build Settings 时走菜单。</summary>
    public void OpenGalleryScene()
    {
        if (Application.CanStreamedLevelBeLoaded("ArtReviewGallery"))
        {
            SceneManager.LoadScene("ArtReviewGallery");
            return;
        }
        Debug.Log("<color=yellow>[ArtReviewPanel] Editor：请用 游戏工具/美术评审/打开建筑陈列场景</color>");
    }

    public void RestoreDefaults()
    {
        SetIsland(IslandVariant.Original);
        SetAllBuildings(BuildingVariant.Original);
        SetCel(true);
        SetGrade(true);
        SetHudHidden(false);
        SetResidentsHidden(false);
        SetGridHidden(false);
        timeFrozen = false;
        RefreshUi();
        Debug.Log("<color=yellow>[ArtReviewPanel] 已恢复默认显示</color>");
    }

    // ---------------------------------------------------------------- UI

    private void BuildUi()
    {
        canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 5000;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();

        RectTransform panel = UiKit.CreatePanel(canvas.transform, "ArtReviewPanel", new Vector2(600, 980));
        panel.anchorMin = panel.anchorMax = new Vector2(0f, 0.5f);
        panel.pivot = new Vector2(0f, 0.5f);
        panel.anchoredPosition = new Vector2(20f, 0f);
        panelRoot = panel.gameObject;

        // UiKit 的阴影是画布中心的兄弟节点；面板改到左侧后要同步，否则会留一块黑矩形
        var shadow = canvas.transform.Find("ArtReviewPanel_Shadow") as RectTransform;
        if (shadow != null)
        {
            shadow.anchorMin = shadow.anchorMax = new Vector2(0f, 0.5f);
            shadow.pivot = new Vector2(0f, 0.5f);
            shadow.anchoredPosition = new Vector2(20f, -7f);
        }

        UiKit.CreateText(panel, "Title", "美术评审  R44", 34f, new Vector2(-120f, 440f),
            new Vector2(320f, 48f), UiKit.Ink, TextAlignmentOptions.Left);
        UiKit.CreateText(panel, "Hint", "F10 关闭 · 只改当前画面，不写存档", 20f, new Vector2(-70f, 408f),
            new Vector2(420f, 30f), new Color(0.38f, 0.32f, 0.26f, 0.8f), TextAlignmentOptions.Left);
        UiKit.CreateButton(panel, "建筑陈列", new Vector2(104f, 40f), new Vector2(86f, 440f), OpenGalleryScene, 19f);
        UiKit.CreateButton(panel, "关闭", new Vector2(92f, 44f), new Vector2(236f, 440f), () => SetOpen(false), 22f);

        RectTransform scrollRt = UiKit.CreateRect("Scroll", panel);
        scrollRt.sizeDelta = new Vector2(560f, 840f);
        scrollRt.anchoredPosition = new Vector2(0f, -36f);
        var scroll = scrollRt.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.scrollSensitivity = 36f;
        scroll.movementType = ScrollRect.MovementType.Clamped;

        RectTransform viewport = UiKit.CreateRect("Viewport", scrollRt);
        viewport.anchorMin = Vector2.zero;
        viewport.anchorMax = Vector2.one;
        viewport.offsetMin = Vector2.zero;
        viewport.offsetMax = Vector2.zero;
        viewport.gameObject.AddComponent<RectMask2D>();
        var viewportImage = viewport.gameObject.AddComponent<Image>();
        viewportImage.color = new Color(0f, 0f, 0f, 0.001f);
        scroll.viewport = viewport;

        RectTransform content = UiKit.CreateRect("Content", viewport);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = Vector2.zero;
        content.sizeDelta = new Vector2(0f, 1300f);
        scroll.content = content;

        RectTransform bar = UiKit.CreateRect("Scrollbar", scrollRt);
        bar.anchorMin = new Vector2(1f, 0f);
        bar.anchorMax = new Vector2(1f, 1f);
        bar.pivot = new Vector2(1f, 0.5f);
        bar.sizeDelta = new Vector2(10f, -12f);
        bar.anchoredPosition = new Vector2(-2f, 0f);
        UiKit.AddImage(bar, UiKit.DotSprite, new Color(0.24f, 0.19f, 0.14f, 0.18f));
        RectTransform sliding = UiKit.CreateRect("Sliding Area", bar);
        sliding.anchorMin = Vector2.zero;
        sliding.anchorMax = Vector2.one;
        sliding.offsetMin = Vector2.zero;
        sliding.offsetMax = Vector2.zero;
        RectTransform handle = UiKit.CreateRect("Handle", sliding);
        handle.anchorMin = Vector2.zero;
        handle.anchorMax = Vector2.one;
        handle.offsetMin = Vector2.zero;
        handle.offsetMax = Vector2.zero;
        var handleImage = UiKit.AddImage(handle, UiKit.DotSprite, new Color(0.22f, 0.46f, 0.42f, 0.85f), true);
        var scrollbar = bar.gameObject.AddComponent<Scrollbar>();
        scrollbar.handleRect = handle;
        scrollbar.targetGraphic = handleImage;
        scrollbar.direction = Scrollbar.Direction.BottomToTop;
        scroll.verticalScrollbar = scrollbar;
        scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;

        float y = 1300f * 0.5f - 26f;
        Section(content, ref y, "岛屿");
        OptionRow(content, ref y, new[] { "原版", "A2", "A3", "B1" }, 124f,
            i => island == (IslandVariant)i, i => SetIsland((IslandVariant)i));
        islandNote = Note(content, ref y, "");

        Section(content, ref y, "建筑 · 四栋一起");
        OptionRow(content, ref y, new[] { "原版", "C1", "C3" }, 166f,
            i => AllBuildingsAre((BuildingVariant)i), i => SetAllBuildings((BuildingVariant)i));
        buildingNote = Note(content, ref y, "");

        Section(content, ref y, "单栋建筑");
        for (int k = 0; k < Keys.Length; k++)
        {
            string key = Keys[k];
            UiKit.CreateText(content, "Name_" + key, ChineseNames[k], 23f,
                new Vector2(-215f, y), new Vector2(110f, 40f), UiKit.Ink, TextAlignmentOptions.Left);
            float startX = -92f;
            for (int i = 0; i < 3; i++)
            {
                var variant = (BuildingVariant)i;
                AddOption(content, VariantLabel(variant), new Vector2(startX + i * 112f, y),
                    new Vector2(104f, 40f), () => SetBuilding(key, variant),
                    () => buildings[key] == variant);
            }
            y -= 48f;
        }
        UiKit.CreateButton(content, "放置缺失的评审建筑", new Vector2(280f, 44f), new Vector2(0f, y),
            SpawnMissingBuildings, 22f);
        y -= 60f;

        Section(content, ref y, "昼夜");
        timeSlider = UiKit.CreateSlider(content, "一天进度", reviewProgress, new Vector2(0f, y - 18f), OnTimeSlider, 460f);
        timeValue = UiKit.CreateText(content, "TimeValue", "", 21f, new Vector2(0f, y - 64f),
            new Vector2(500f, 28f), new Color(0.38f, 0.32f, 0.26f, 0.85f));
        y -= 102f;
        AddOption(content, "冻结时间", new Vector2(-92f, y), new Vector2(200f, 42f),
            () => SetTimeFrozen(!timeFrozen), () => timeFrozen);
        AddOption(content, "恢复流动", new Vector2(122f, y), new Vector2(200f, 42f),
            () => SetTimeFrozen(false), () => !timeFrozen);
        y -= 58f;

        Section(content, ref y, "画面");
        AddOption(content, "Cel Shader", new Vector2(-92f, y), new Vector2(200f, 42f),
            () => SetCel(!celOn), () => celOn);
        AddOption(content, "ColorGrade", new Vector2(122f, y), new Vector2(200f, 42f),
            () => SetGrade(!gradeOn), () => gradeOn);
        y -= 58f;

        Section(content, ref y, "显示");
        AddOption(content, "隐藏 HUD", new Vector2(-92f, y), new Vector2(200f, 42f),
            () => SetHudHidden(!hudHidden), () => hudHidden);
        AddOption(content, "隐藏居民", new Vector2(122f, y), new Vector2(200f, 42f),
            () => SetResidentsHidden(!residentsHidden), () => residentsHidden);
        y -= 52f;
        AddOption(content, "隐藏建造网格", new Vector2(15f, y), new Vector2(220f, 42f),
            () => SetGridHidden(!gridHidden), () => gridHidden);
        y -= 62f;

        UiKit.CreateButton(content, "恢复默认显示配置", new Vector2(360f, 52f), new Vector2(0f, y),
            RestoreDefaults, 24f);
        y -= 62f;
        UiKit.CreateText(content, "Footer", "C1 / C3 均保留候选，不按个人审美淘汰", 20f,
            new Vector2(0f, y), new Vector2(520f, 30f), new Color(0.38f, 0.32f, 0.26f, 0.75f));

        RefreshUi();
    }

    private void Section(Transform parent, ref float y, string title)
    {
        UiKit.CreateText(parent, "Section_" + title, title, 26f, new Vector2(-150f, y),
            new Vector2(260f, 40f), new Color(0.13f, 0.36f, 0.34f, 1f), TextAlignmentOptions.Left);
        y -= 46f;
    }

    private TextMeshProUGUI Note(Transform parent, ref float y, string text)
    {
        var note = UiKit.CreateText(parent, "Note", text, 20f, new Vector2(0f, y),
            new Vector2(520f, 30f), new Color(0.38f, 0.32f, 0.26f, 0.82f));
        y -= 36f;
        return note;
    }

    private void OptionRow(Transform parent, ref float y, string[] labels, float width,
        Func<int, bool> isSelected, Action<int> onClick)
    {
        float gap = 8f;
        float total = labels.Length * width + (labels.Length - 1) * gap;
        float x0 = -total * 0.5f + width * 0.5f;
        for (int i = 0; i < labels.Length; i++)
        {
            int index = i;
            AddOption(parent, labels[i], new Vector2(x0 + i * (width + gap), y),
                new Vector2(width, 46f), () => onClick(index), () => isSelected(index));
        }
        y -= 58f;
    }

    private void AddOption(Transform parent, string label, Vector2 position, Vector2 size,
        Action onClick, Func<bool> selected)
    {
        Button button = UiKit.CreateButton(parent, label, size, position, onClick, 22f);
        options.Add(new Option { image = button.targetGraphic as Image, button = button, selected = selected });
    }

    private bool AllBuildingsAre(BuildingVariant variant)
    {
        foreach (string key in Keys) if (buildings[key] != variant) return false;
        return true;
    }

    private static string VariantLabel(BuildingVariant variant)
    {
        return variant == BuildingVariant.Original ? "原版" : variant == BuildingVariant.C1 ? "C1" : "C3";
    }

    private void RefreshUi()
    {
        foreach (var option in options)
        {
            if (option.image == null) continue;
            bool on = option.selected != null && option.selected();
            // MenuButtonFeedback 每帧写 Image.color，选中色只能走 Button 的 normalColor
            Color tint = on ? new Color(0.42f, 0.80f, 0.72f, 1f) : Color.white;
            if (option.button != null)
            {
                var colors = option.button.colors;
                colors.normalColor = tint;
                colors.highlightedColor = on ? new Color(0.55f, 0.88f, 0.81f, 1f) : new Color(1f, 0.98f, 0.9f, 1f);
                option.button.colors = colors;
            }
            option.image.canvasRenderer.SetColor(tint);
        }
        if (islandNote != null)
        {
            islandNote.text = island == IslandVariant.Original ? "原版：游戏内置岛屿"
                : island == IslandVariant.A2 ? "A2：Lanczos 双三次放大 2×（不增加细节）"
                : island == IslandVariant.A3 ? "A3：Real-ESRGAN 4× 后降到 2×，细节最多"
                : "B1：反投影 3D 几何的渲染图（轮廓 IoU 0.988）";
        }
        if (buildingNote != null)
        {
            buildingNote.text = AllBuildingsAre(BuildingVariant.Original) ? "原版：游戏内置四栋"
                : AllBuildingsAre(BuildingVariant.C1) ? "C1：Blender 模型 + FLUX 重绘 + 水彩合成"
                : AllBuildingsAre(BuildingVariant.C3) ? "C3：SDXL ControlNet 重绘 + 投影回模型"
                : "当前为逐栋混合选择";
        }
        if (timeValue != null)
        {
            int percent = Mathf.RoundToInt(reviewProgress * 100f);
            timeValue.text = timeFrozen ? $"冻结在 {percent}% (夜晚约 85% 以后)"
                : $"一天进度 {percent}% (拖动后可从该时刻继续)";
        }
    }
}
#endif
