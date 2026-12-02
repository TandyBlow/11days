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
    [SerializeField] private float baseMonsterHealth = 50f;
    [Tooltip("怪物的初始基础伤害")]
    [SerializeField] private float baseMonsterDamage = 10f;
    [Tooltip("每存在一个建筑(非道路/农田)，怪物额外增加的血量")]
    [SerializeField] private float healthPerBuilding = 5f;
    [Tooltip("每存在一个建筑(非道路/农田)，怪物额外增加的伤害")]
    [SerializeField] private float damagePerBuilding = 0.5f;

    [Space(10)]
    [Tooltip("普通建筑的血量")]
    public float buildingHealth = 200f;
    [Tooltip("防御塔(装饰建筑)的血量")]
    public float towerHealth = 150f;
    [Tooltip("防御塔的伤害")]
    public float towerDamage = 15f;
    [Tooltip("防御塔的攻击速度(秒/次)")]
    public float towerAttackSpeed = 1.2f; 
    [Tooltip("怪物的攻击速度(秒/次)")]
    public float monsterAttackSpeed = 1.5f;
    
    [Header("其他设置")]
    [Tooltip("怪物在坏结局时走向的大海位置")]
    public Vector3 seaPosition = new Vector3(0, -20, 0); 
    
    public float currentMonsterHealth { get; private set; }
    public float currentMonsterDamage { get; private set; }

    private bool hasStarted = false;
    private bool isFinaleRunning = false;
    private bool spawning;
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
        yield return StartCoroutine(UIManager.Instance.FadeScreen(false, 0.5f));
                                                                               
        isFinaleRunning = true;
        Debug.Log("--- 第十日审判开始 ---");
        if (UIManager.Instance != null)
        {
            UIManager.Instance.ShowOverlay();
            UIManager.Instance.HideGameUIForFinale();
        }
        if (KiraController.Instance != null) KiraController.Instance.gameObject.SetActive(false);

        StartCoroutine(FinaleCameraIntro());
        CalculateMonsterStats();

        InitializeBuildings();
        totalBuildingCount = activeBuildings.Count;
        totalMonsterCount = GameManager.Instance.population;
        yield return StartCoroutine(SpawnMonstersCoroutine());

        if (hasHeartOfOcean && presentation != null)
        {
            yield return new WaitForSeconds(1.5f);
            presentation.ShowHeartLine();
        }

        if (activeMonsters.Count == 0 && isFinaleRunning)
        {
            isFinaleRunning = false;
            if (hasHeartOfOcean && activeResidents.Count > 0)
            {
                StartCoroutine(ShowTrueEnd());
            }
            else
            {
                StartCoroutine(ShowGoodEnd());
            }
            yield break; 
        }
        if (activeBuildings.Count == 0 && isFinaleRunning)
        {
            isFinaleRunning = false;
            StartCoroutine(ShowBadEnd());
            yield break; 
        }
        
        StartCoroutine(CheckEndConditions());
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

    // 在 FinaleManager.cs 中

    private IEnumerator SpawnMonstersCoroutine()
    {
        int monsterCount = GameManager.Instance.population;
        Debug.Log($"总人口: {GameManager.Instance.population}, 生成怪物数量: {monsterCount}");
        if (monsterCount == 0) yield break;

        // 步骤1: 收集所有可能的生成点（住宅）
        List<Vector3> spawnPoints = new List<Vector3>();
        foreach (var buildingHealth in activeBuildings)
        {
            if (buildingHealth != null && buildingHealth.TryGetComponent<BuildingInstance>(out var instance) &&
                instance.GetBuildingData().buildingType == BuildingType.Residential)
            {
                spawnPoints.Add(buildingHealth.transform.position);
            }
        }

        // 步骤2: 处理没有住宅的边缘情况
        if (spawnPoints.Count == 0)
        {
            if (activeBuildings.Count > 0)
            {
                // 如果没有住宅但有其他建筑，随便找一个
                spawnPoints.Add(activeBuildings[Random.Range(0, activeBuildings.Count)].transform.position);
                Debug.LogWarning("没有找到住宅作为生成点，已使用随机建筑位置替代。");
            }
            else
            {
                // 连建筑都没有，只能在原点生成
                spawnPoints.Add(Vector3.zero);
                Debug.LogError("没有任何建筑可以作为怪物生成点！");
            }
        }

        AudioManager.PlaySfx("monster_spawn", 0.85f);
        FeedbackFx.Shake(0.06f, 0.6f);
        foreach (Vector3 spawn in spawnPoints)
        {
            FeedbackFx.Crystal(spawn + Vector3.up * 0.2f, new Color(0.45f, 0.2f, 0.45f, 0.9f), 12, 0.9f);
        }

        // 步骤3: 错开生成，避免一帧内实例化上百只怪物造成卡顿，也让怪物像潮水一样涌出来
        spawning = true;
        float interval = Mathf.Clamp(3.8f / Mathf.Max(1, monsterCount), 0.02f, 0.16f);
        for (int i = 0; i < monsterCount; i++)
        {
            // 使用 i % spawnPoints.Count 来确保索引不会越界，并且能在所有生成点之间循环
            // 例如：i=0, 索引=0; i=1, 索引=1; i=2, 索引=0; i=3, 索引=1 ...
            int spawnPointIndex = i % spawnPoints.Count;
            Vector3 basePos = spawnPoints[spawnPointIndex];

            // 在基础位置上增加一个小的随机偏移，防止怪物完全重叠
            Vector3 finalPos = basePos + new Vector3(Random.Range(-0.5f, 0.5f), Random.Range(-0.5f, 0.5f), 0);

            GameObject monsterGO = Instantiate(monsterPrefab, finalPos, Quaternion.identity);

            // 复用 Prefab 上已有的 Health，只有缺失时才补一个。
            // 不能无条件 AddComponent：Monster.prefab 自身已带 Health，再加一个会得到两个 Health，
            // 而所有伤害来源（TowerAI/ResidentAI/Projectile）用 TryGetComponent<Health>() 取到的是
            // 组件列表里靠前的那个（Prefab 上的、从未 Initialize、血量恒为 0），TakeDamage 会被直接 return，
            // 导致怪物无法被击杀。
            Health monsterHealth;
            if (!monsterGO.TryGetComponent(out monsterHealth))
            {
                monsterHealth = monsterGO.AddComponent<Health>();
            }
            monsterHealth.Initialize(currentMonsterHealth, null);

            MonsterAI monsterAI = monsterGO.GetComponent<MonsterAI>();
            activeMonsters.Add(monsterAI);

            if (i % 3 == 2)
            {
                yield return new WaitForSeconds(interval * 3f);
            }
        }
        spawning = false;
    }



    private IEnumerator CheckEndConditions()
    {
        while (isFinaleRunning)
        {
            yield return new WaitForSeconds(1f); 

            activeMonsters.RemoveAll(item => item == null);
            activeBuildings.RemoveAll(item => item == null);
            activeResidents.RemoveAll(item => item == null);

            // 怪物还没出齐时不判胜负，避免开场就触发结局
            if (spawning) continue;

            if (presentation != null)
            {
                presentation.NotifyBattleState(activeMonsters.Count, totalMonsterCount,
                    activeBuildings.Count, totalBuildingCount);
            }

            if (hasHeartOfOcean && activeMonsters.Count == 0 && activeResidents.Count > 0 && isFinaleRunning)
            {
                isFinaleRunning = false;
                StartCoroutine(ShowTrueEnd());
                yield break;
            }
            
            if (activeMonsters.Count == 0 && isFinaleRunning)
            {
                isFinaleRunning = false;
                StartCoroutine(ShowGoodEnd());
                yield break;
            }
            
            if (activeBuildings.Count == 0 && isFinaleRunning)
            {
                isFinaleRunning = false;
                StartCoroutine(ShowBadEnd());
                yield break;
            }
        }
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
