// FinaleManager.cs
using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine.SceneManagement; 

public class FinaleManager : MonoBehaviour
{
    public static FinaleManager Instance { get; private set; }

    [Header("结局UI")]
    [SerializeField] private GameObject endScreenPanel;
    [SerializeField] private TextMeshProUGUI endScreenText;
    [SerializeField] private string mainMenuSceneName = "MainMenu";

    [Header("单位 Prefabs")]
    [SerializeField] private GameObject monsterPrefab;
    [SerializeField] private GameObject ruinPrefab; 

    [Header("防御塔设置")]
    [SerializeField] private Sprite towerSprite; 
    [SerializeField] public GameObject projectilePrefab;

    [Header("战斗数值 (基础值与动态加成)")]
    [Tooltip("怪物的初始基础血量")]
    [SerializeField] private float baseMonsterHealth = 30f;
    [Tooltip("怪物的初始基础伤害")]
    [SerializeField] private float baseMonsterDamage = 6f;
    [Tooltip("每存在一个建筑(非道路/农田)，怪物额外增加的血量")]
    [SerializeField] private float healthPerBuilding = 2.5f;
    [Tooltip("每存在一个建筑(非道路/农田)，怪物额外增加的伤害")]
    [SerializeField] private float damagePerBuilding = 0.15f;

    [Space(10)]
    [Tooltip("普通建筑的血量")]
    public float buildingHealth = 320f;
    [Tooltip("防御塔(装饰建筑)的血量")]
    public float towerHealth = 260f;
    [Tooltip("防御塔的伤害")]
    public float towerDamage = 22f;
    [Tooltip("防御塔的攻击速度(秒/次)")]
    public float towerAttackSpeed = 1f;
    [Tooltip("怪物的攻击速度(秒/次)")]
    public float monsterAttackSpeed = 1.5f;

    [Header("波次")]
    [Tooltip("有人口时至少生成这么多只，避免低人口局结束太快")]
    [SerializeField] private int minMonsterCount = 20;
    [Tooltip("怪物数量上限，高人口局不至于变成几分钟的幻灯片")]
    [SerializeField] private int maxMonsterCount = 100;
    [Tooltip("两波之间的间隔")]
    [SerializeField] private float waveInterval = 12f;
    [Tooltip("最多分几波")]
    [SerializeField] private int maxWaves = 3;
    
    [Header("其他设置")]
    [Tooltip("怪物在坏结局时走向的大海位置")]
    public Vector3 seaPosition = new Vector3(0, -20, 0); 
    
    public float currentMonsterHealth { get; private set; }
    public float currentMonsterDamage { get; private set; }

    private bool hasStarted = false;
    private bool isFinaleRunning = false;
    private bool spawning;
    private bool allWavesSpawned;
    private int totalMonsterCount;
    private int totalBuildingCount;
    private FinalePresentation presentation;
    
    public List<MonsterAI> activeMonsters = new List<MonsterAI>();
    public List<Health> activeBuildings = new List<Health>();
    public List<ResidentAI> activeResidents = new List<ResidentAI>();

    private bool hasHeartOfOcean = false;

    private void Awake()
    {
        if (Instance != null)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        gameObject.SetActive(false); 
    }

    public void StartFinale()
    {
        if (hasStarted)
        {
            Debug.LogWarning("StartFinale 被重复调用，已阻止！");
            return;
        }
        hasStarted = true;
        Debug.Log("FinaleManager.StartFinale() 被调用。");
    
        gameObject.SetActive(true);
        StartCoroutine(FinaleActivationCoroutine());
    }

    private IEnumerator FinaleActivationCoroutine()
    {
        if (AudioManager.Instance != null) AudioManager.Instance.BeginFinale();
        EnsurePresentation();
        presentation.Begin();
        // HUD 先关再淡入，避免淡出过程中还露出经济数字
        if (UIManager.Instance != null) UIManager.Instance.HideGameUIForFinale();
        yield return StartCoroutine(UIManager.Instance.FadeScreen(false, 0.5f));

        isFinaleRunning = true;
        Debug.Log("--- 第十日审判开始 ---");
        if (KiraController.Instance != null) KiraController.Instance.gameObject.SetActive(false);

        StartCoroutine(FinaleCameraIntro());
        CalculateMonsterStats();

        InitializeBuildings();
        totalBuildingCount = activeBuildings.Count;
        HideEconomyResidue();

        spawning = true;
        allWavesSpawned = false;
        StartCoroutine(SpawnWavesCoroutine());
        StartCoroutine(CheckEndConditions());

        if (hasHeartOfOcean && presentation != null)
        {
            StartCoroutine(ShowHeartLineDelayed());
        }
    }

    private IEnumerator ShowHeartLineDelayed()
    {
        // 等开场两句字幕放完，否则会被“看，你把这里建得多好”当场顶掉
        yield return new WaitForSeconds(12.5f);
        if (isFinaleRunning) presentation.ShowHeartLine();
    }

    private void CalculateMonsterStats()
    {
        int buildingCount = BuildManager.Instance.GetGrid().GetAllPlacedObjects()
            .Count(obj =>
            {
                BuildingData data = obj.GetBuildingData();
                if (data == null) return false;
                if (data.buildingType == BuildingType.Road || data.buildingType == BuildingType.Farmland) return false;
                BuildingInstance instance = obj.GetInstance();
                return instance == null || !instance.IsUnderConstruction;
            });

        currentMonsterHealth = baseMonsterHealth + (buildingCount * healthPerBuilding);
        currentMonsterDamage = baseMonsterDamage + (buildingCount * damagePerBuilding);
        
        Debug.Log($"<color=orange>最终战动态难度计算: 场上建筑数量 {buildingCount}。" +
                  $"怪物最终血量: {currentMonsterHealth} (基础{baseMonsterHealth} + 加成{buildingCount * healthPerBuilding}), " +
                  $"怪物最终伤害: {currentMonsterDamage} (基础{baseMonsterDamage} + 加成{buildingCount * damagePerBuilding})</color>");
    }

    private void InitializeBuildings()
    {
        List<PlacedObject> allPlacedObjects = BuildManager.Instance.GetGrid().GetAllPlacedObjects();
        Debug.Log($"找到 {allPlacedObjects.Count} 个已放置的建筑对象进行最终战初始化。");

        foreach (var placedObject in allPlacedObjects)
        {
            BuildingInstance buildingInstance = placedObject.GetInstance();
            if (buildingInstance == null) continue;
            // 没盖完的房子不算数：没有血条，也不提供防御
            if (buildingInstance.IsUnderConstruction) continue;

            BuildingData data = placedObject.GetBuildingData();
            Health health;

            if (data.isSpecialReplacement)
            {
                health = buildingInstance.gameObject.AddComponent<Health>();
                health.Initialize(towerHealth * 5, ruinPrefab);
                buildingInstance.gameObject.AddComponent<PurificationAura>();
                activeBuildings.Add(health);
                hasHeartOfOcean = true;
                Debug.Log("<color=cyan>海洋之心已激活！</color>");
            }
            else if ((data.buildingType == BuildingType.Decoration || (GameManager.Instance.isNewGamePlus && data.isTrueVersion))
                     && !data.doesNotBecomeTower)
            {
                health = buildingInstance.gameObject.AddComponent<Health>();
                health.Initialize(towerHealth, null);
                buildingInstance.gameObject.AddComponent<TowerAI>();
                if (towerSprite != null) buildingInstance.GetComponent<SpriteRenderer>().sprite = towerSprite;
                activeBuildings.Add(health);
            }
            else if (data.buildingType == BuildingType.Residential || data.buildingType == BuildingType.Commercial)
            {
                health = buildingInstance.gameObject.AddComponent<Health>();
                health.Initialize(buildingHealth, ruinPrefab);
                activeBuildings.Add(health);
            }
        }
        Debug.Log($"初始化完成，可攻击的建筑/塔总数: {activeBuildings.Count}");
    }

    // 气泡是场景物体，HideGameUI 关不掉；工地也要一起清
    private void HideEconomyResidue()
    {
        foreach (PlacedObject placed in BuildManager.Instance.GetGrid().GetAllPlacedObjects())
        {
            BuildingInstance instance = placed.GetInstance();
            if (instance != null) instance.EnterFinalePresentation();
        }
        HudDirector.ClearFlights();
        FeedbackFx.ClearAll();
    }

    private IEnumerator SpawnWavesCoroutine()
    {
        int total = Mathf.Clamp(GameManager.Instance.population, 0, maxMonsterCount);
        if (total > 0) total = Mathf.Max(minMonsterCount, total);
        totalMonsterCount = total;
        Debug.Log($"总人口: {GameManager.Instance.population}, 生成怪物数量: {total}");

        if (total == 0)
        {
            allWavesSpawned = true;
            spawning = false;
            yield break;
        }

        List<Vector3> spawnPoints = CollectSpawnPoints();
        int[] counts = SplitWaves(total, maxWaves);

        // 让开场白说完“第十天，什么都不会发生”，再让第一波从房子里涌出来
        yield return new WaitForSeconds(9.5f);
        if (!isFinaleRunning) yield break;

        for (int wave = 0; wave < counts.Length; wave++)
        {
            if (!isFinaleRunning) yield break;

            if (wave > 0)
            {
                presentation.ShowNextWaveHint(wave + 1, counts[wave]);
                yield return new WaitForSeconds(Mathf.Max(0.1f, waveInterval - 1.2f));
                if (!isFinaleRunning) yield break;
            }

            presentation.ShowWaveBanner(wave + 1, counts.Length, counts[wave]);
            if (wave > 0)
            {
                AudioManager.PlaySfx("monster_spawn", 0.9f);
                yield return new WaitForSeconds(1.2f);
                if (!isFinaleRunning) yield break;
            }
            else
            {
                AudioManager.PlaySfx("monster_spawn", 0.9f);
            }

            FeedbackFx.Shake(0.05f, 0.4f);
            foreach (Vector3 spawn in spawnPoints)
            {
                FeedbackFx.Crystal(spawn + Vector3.up * 0.2f, new Color(0.45f, 0.2f, 0.45f, 0.9f), 8, 0.7f);
            }

            float interval = Mathf.Clamp(1.0f / Mathf.Max(1, counts[wave]), 0.01f, 0.07f);
            for (int i = 0; i < counts[wave]; i++)
            {
                if (!isFinaleRunning) yield break;
                SpawnMonster(spawnPoints[i % spawnPoints.Count]);
                if (i % 2 == 1) yield return new WaitForSeconds(interval * 2f);
            }
            yield return new WaitForSeconds(0.2f);
        }

        allWavesSpawned = true;
        spawning = false;
        presentation.ShowSubtitle("琪拉：……都醒了。现在，看看你建了什么。", 3f);
    }

    private List<Vector3> CollectSpawnPoints()
    {
        List<Vector3> spawnPoints = new List<Vector3>();
        foreach (var buildingHealth in activeBuildings)
        {
            if (buildingHealth != null && buildingHealth.TryGetComponent<BuildingInstance>(out var instance)
                && instance.GetBuildingData() != null
                && instance.GetBuildingData().buildingType == BuildingType.Residential)
            {
                spawnPoints.Add(buildingHealth.transform.position);
            }
        }

        if (spawnPoints.Count == 0)
        {
            if (activeBuildings.Count > 0)
            {
                spawnPoints.Add(activeBuildings[Random.Range(0, activeBuildings.Count)].transform.position);
                Debug.LogWarning("没有找到住宅作为生成点，已使用随机建筑位置替代。");
            }
            else
            {
                spawnPoints.Add(Vector3.zero);
                Debug.LogError("没有任何建筑可以作为怪物生成点！");
            }
        }
        return spawnPoints;
    }

    private static int[] SplitWaves(int total, int maxWaves)
    {
        int waves = total >= 8 ? Mathf.Clamp(maxWaves, 1, 3) : (total >= 3 ? 2 : 1);
        waves = Mathf.Min(waves, total);
        float[] weights = waves == 3 ? new[] { 0.4f, 0.32f, 0.28f }
                          : waves == 2 ? new[] { 0.55f, 0.45f }
                          : new[] { 1f };

        int[] counts = new int[waves];
        int assigned = 0;
        for (int i = 0; i < waves; i++)
        {
            counts[i] = i == waves - 1 ? total - assigned : Mathf.Max(1, Mathf.RoundToInt(total * weights[i]));
            assigned += counts[i];
        }
        return counts;
    }

    private void SpawnMonster(Vector3 basePos)
    {
        Vector3 finalPos = basePos + new Vector3(Random.Range(-0.5f, 0.5f), Random.Range(-0.5f, 0.5f), 0);
        GameObject monsterGO = Instantiate(monsterPrefab, finalPos, Quaternion.identity);
        monsterGO.transform.localScale *= 0.82f; // 群体围攻时单体小一点，避免叠成一团黑块

        // 复用 Prefab 上已有的 Health，只有缺失时才补一个。
        // 不能无条件 AddComponent：Monster.prefab 自身已带 Health，再加一个会得到两个 Health，
        // 而伤害来源用 TryGetComponent<Health>() 取到的是靠前的那个未初始化组件。
        if (!monsterGO.TryGetComponent(out Health monsterHealth))
        {
            monsterHealth = monsterGO.AddComponent<Health>();
        }
        monsterHealth.Initialize(currentMonsterHealth, null);

        MonsterAI monsterAI = monsterGO.GetComponent<MonsterAI>();
        if (monsterAI != null) activeMonsters.Add(monsterAI);
    }

    private IEnumerator CheckEndConditions()
    {
        while (isFinaleRunning)
        {
            yield return new WaitForSeconds(1f);

            activeMonsters.RemoveAll(item => item == null);
            activeBuildings.RemoveAll(item => item == null);
            activeResidents.RemoveAll(item => item == null);

            // 防御全灭优先判负，即使还在刷怪
            if (activeBuildings.Count == 0 && isFinaleRunning)
            {
                isFinaleRunning = false;
                StartCoroutine(ShowBadEnd());
                yield break;
            }

            if (spawning) continue;

            if (presentation != null)
            {
                presentation.NotifyBattleState(activeMonsters.Count, totalMonsterCount,
                    activeBuildings.Count, totalBuildingCount);
            }

            if (allWavesSpawned && activeMonsters.Count == 0 && isFinaleRunning)
            {
                isFinaleRunning = false;
                StartCoroutine(FinishVictory());
                yield break;
            }
        }
    }

    private IEnumerator FinishVictory()
    {
        Time.timeScale = 0.35f;
        FeedbackFx.Shake(0.05f, 0.4f);
        yield return new WaitForSecondsRealtime(0.45f);
        Time.timeScale = 1f;

        if (hasHeartOfOcean && activeResidents.Count > 0) StartCoroutine(ShowTrueEnd());
        else StartCoroutine(ShowGoodEnd());
    }

    #region 单位管理
    public void OnMonsterDefeated(MonsterAI monster)
    {
        if (activeMonsters.Contains(monster)) activeMonsters.Remove(monster);
    }

    public void OnBuildingDestroyed(Health building)
    {
        if (activeBuildings.Contains(building)) activeBuildings.Remove(building);
    }

    public void OnResidentCreated(ResidentAI resident)
    {
        if (!activeResidents.Contains(resident)) activeResidents.Add(resident);
    }

    public void OnResidentDestroyed(ResidentAI resident)
    {
        if (activeResidents.Contains(resident)) activeResidents.Remove(resident);
    }
    #endregion

    #region 结局协程
    
    // 结局收尾：叙事 → 建议结算 → 结局标题，三段各自淡入淡出。
    // 建议结算是设计文档 9.1 的“可回望记号”：玩家应该能指着它说“就是这句骗了我”。
    private IEnumerator AnimateEndingText(string narrativeText, string endTitle)
    {
        endScreenPanel.SetActive(true);
        endScreenText.gameObject.SetActive(true);

        yield return StartCoroutine(ShowEndingLine(narrativeText, 3f));

        string recap = SuggestionTracker.BuildEndingLine();
        if (!string.IsNullOrEmpty(recap))
        {
            yield return StartCoroutine(ShowEndingLine(recap, 4f));
        }

        yield return StartCoroutine(ShowEndingLine(endTitle, 3f));
    }

    /// 在同一个文本对象上顺序播放一行字，避免多段文字叠在一起溢出面板。
    private IEnumerator ShowEndingLine(string text, float holdSeconds)
    {
        if (string.IsNullOrEmpty(text)) yield break;

        endScreenText.text = text;
        // 只复用 RGB；alpha 每段从 0 开始，否则上一段淡出后的透明会带到下一段
        Color rgb = endScreenText.color;

        float timer = 0f;
        while (timer < 2f)
        {
            timer += Time.unscaledDeltaTime;
            endScreenText.color = new Color(rgb.r, rgb.g, rgb.b, Mathf.Lerp(0f, 1f, timer / 2f));
            yield return null;
        }

        yield return new WaitForSecondsRealtime(holdSeconds);

        timer = 0f;
        while (timer < 2f)
        {
            timer += Time.unscaledDeltaTime;
            endScreenText.color = new Color(rgb.r, rgb.g, rgb.b, Mathf.Lerp(1f, 0f, timer / 2f));
            yield return null;
        }

        endScreenText.color = new Color(rgb.r, rgb.g, rgb.b, 0f);
    }

    private void EnsurePresentation()
    {
        if (presentation == null) presentation = FinalePresentation.Create();
    }

    // 第十日开场：从闪回机位缓缓推到镇子上空，让玩家看清自己的岛
    private IEnumerator FinaleCameraIntro()
    {
        Camera cam = Camera.main;
        if (cam == null) yield break;
        var controller = cam.GetComponent<CameraController>();
        if (controller != null)
        {
            yield return controller.MoveToView(new Vector3(2.2f, 0.2f, -10f), 6.4f, 3.2f);
        }
    }

    // 结局：叙事 → 建议结算 → 菜单，节奏交给玩家（点击后离开）
    private IEnumerator ShowGoodEnd()
    {
        Debug.Log("结局：好结局");
        if (AudioManager.Instance != null) AudioManager.Instance.PlayEndingSting("good");
        SaveManager.SetCompletionFlag();
        yield return new WaitForSeconds(1f);
        yield return StartCoroutine(UIManager.Instance.FadeScreen(true, 1.5f));

        EnsurePresentation();
        yield return presentation.ShowEnding("good", "审判结束了。");

        Time.timeScale = 1f;
        SceneManager.LoadScene(mainMenuSceneName);
    }

    private IEnumerator ShowBadEnd()
    {
        Debug.Log("结局：坏结局");
        if (AudioManager.Instance != null) AudioManager.Instance.PlayEndingSting("bad");
        SaveManager.SetCompletionFlag();

        foreach (var monster in activeMonsters)
        {
            if(monster != null) monster.GoToSea();
        }

        yield return new WaitForSeconds(5f);
        yield return StartCoroutine(UIManager.Instance.FadeScreen(true, 1.5f));

        EnsurePresentation();
        yield return presentation.ShowEnding("bad", "一切归于沉寂。\n沉寂。");

        Time.timeScale = 1f;
        SceneManager.LoadScene(mainMenuSceneName);
    }

    private IEnumerator ShowTrueEnd()
    {
        Debug.Log("结局：真结局");
        if (AudioManager.Instance != null) AudioManager.Instance.PlayEndingSting("true");
        SaveManager.DeleteCompletionFlag();
        SaveManager.DeleteSaveData();

        yield return new WaitForSeconds(2f);
        yield return StartCoroutine(UIManager.Instance.FadeScreen(true, 2f));

        EnsurePresentation();
        yield return presentation.ShowEnding("true", "你记起来了。\n火焰散尽，她终于得到解脱。\n岛屿迎来了真正的黎明。");

        Time.timeScale = 1f;
        SceneManager.LoadScene(mainMenuSceneName);
    }
    #endregion
}
