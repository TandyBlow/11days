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
    public float towerDamage = 14f;
    [Tooltip("防御塔的攻击速度(秒/次)")]
    public float towerAttackSpeed = 1.4f;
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

    /// <summary>开战时参与审判的建筑/塔总数，结局统计的基数。</summary>
    public int TotalBuildings => totalBuildingCount;
    
    public List<MonsterAI> activeMonsters = new List<MonsterAI>();
    public List<Health> activeBuildings = new List<Health>();
    public List<ResidentAI> activeResidents = new List<ResidentAI>();

    public int CurrentWave { get; private set; }
    public int TotalWaves { get; private set; }
    public int TotalSpawned { get; private set; }
    public int FirstWaveCount { get; private set; }
    public bool CameraWidened { get; private set; }
    public float FinaleElapsed => hasStarted ? Time.time - finaleStartTime : 0f;
    public IReadOnlyList<Vector3> SpawnPoints => spawnPointsUsed;

    private readonly List<Vector3> spawnPointsUsed = new List<Vector3>();
    private float finaleStartTime;
    private bool hasHeartOfOcean = false;
    private bool lastStandCued;
    private float lastCameraNudgeTime = -999f;
    private readonly HashSet<Health> fireSpreadStarted = new HashSet<Health>();
    private int burningCount;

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
        finaleStartTime = Time.time;
        if (EconomyR3Mode.Enabled && EconomyR3.EconomyR3Runtime.Active)
            EconomyR3.EconomyR3Runtime.Instance.OnFinaleStart();
        CurrentWave = 0;
        TotalSpawned = 0;
        CameraWidened = false;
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
        if (GetComponent<FinaleEnvironment>() == null) gameObject.AddComponent<FinaleEnvironment>();
        Debug.Log("--- 第十日审判开始 ---");
        if (KiraController.Instance != null) KiraController.Instance.gameObject.SetActive(false);

        StartCoroutine(FinaleCameraStage());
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
                // 不可攻击的地标（喷泉）不增加怪物强度
                if (data.doesNotBecomeTower) return false;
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

            if (data.isSpecialReplacement || (EconomyR3Mode.Enabled && data.name == "heart_of_sea"))
            {
                health = buildingInstance.gameObject.AddComponent<Health>();
                health.Initialize(towerHealth * 5, ruinPrefab);
                WorldHealthBar.Attach(health);
                buildingInstance.gameObject.AddComponent<PurificationAura>();
                TowerRoleAura.AttachRing(buildingInstance.gameObject, 8f, new Color(0.55f, 1f, 0.75f, 0.10f), 0.3f);
                activeBuildings.Add(health);
                hasHeartOfOcean = true;
                Debug.Log("<color=cyan>海洋之心已激活！</color>");
            }
            else if (data.buildingType == BuildingType.Decoration
                     && data.doesNotBecomeTower && data.towerRole == TowerRole.Slow)
            {
                // 喷泉是不可拆的地标：只提供减速场，不进入可攻击列表，避免吸走怪物仇恨
                buildingInstance.gameObject.AddComponent<TowerAI>();
                TowerRoleAura.Attach(buildingInstance.gameObject, TowerRole.Slow, TowerRoles.SlowRange);
            }
            else if ((data.buildingType == BuildingType.Decoration || (GameManager.Instance.isNewGamePlus && data.isTrueVersion))
                     && !data.doesNotBecomeTower)
            {
                health = buildingInstance.gameObject.AddComponent<Health>();
                health.Initialize(TowerRoles.Health(data.towerRole, towerHealth), ruinPrefab);
                WorldHealthBar.Attach(health);
                buildingInstance.gameObject.AddComponent<TowerAI>();
                TowerRoleAura.Attach(buildingInstance.gameObject, data.towerRole, TowerRoles.Range(data.towerRole));
                // 只有树换成战斗炮塔图；瞭望塔本身已是塔图，喷泉/真建筑保留原貌
                if (towerSprite != null && data.buildingType == BuildingType.Decoration
                    && data.towerRole == TowerRole.Single)
                {
                    buildingInstance.GetComponent<SpriteRenderer>().sprite = towerSprite;
                }
                activeBuildings.Add(health);
            }
            else if (data.buildingType == BuildingType.Residential || data.buildingType == BuildingType.Commercial)
            {
                health = buildingInstance.gameObject.AddComponent<Health>();
                health.Initialize(buildingHealth, ruinPrefab);
                WorldHealthBar.Attach(health);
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
        spawnPointsUsed.Clear();
        spawnPointsUsed.AddRange(spawnPoints);
        int[] counts = SplitWaves(total, maxWaves);
        TotalWaves = counts.Length;
        FirstWaveCount = counts[0];

        // 让开场白说完“第十天，什么都不会发生”，再让第一波从房子里涌出来
        yield return new WaitForSeconds(9.5f);
        if (!isFinaleRunning) yield break;

        for (int wave = 0; wave < counts.Length; wave++)
        {
            if (!isFinaleRunning) yield break;
            CurrentWave = wave + 1;

            if (wave > 0)
            {
                presentation.ShowNextWaveHint(wave + 1, counts[wave]);
                yield return new WaitForSeconds(Mathf.Max(0.1f, waveInterval - 1.2f));
                if (!isFinaleRunning) yield break;
            }

            presentation.ShowWaveBanner(wave + 1, counts.Length, counts[wave]);
            if (wave == 0)
            {
                presentation.NotifyFirstWave();
                // 逆转 cut-in 5.2s；先让画面演完，再从门里涌出来
                yield return new WaitForSeconds(5.4f);
                if (!isFinaleRunning) yield break;
            }
            if (wave > 0)
            {
                AudioManager.PlaySfx("monster_spawn", 0.9f, 1f + wave * 0.12f);
                yield return new WaitForSeconds(1.2f);
                if (!isFinaleRunning) yield break;
            }
            else
            {
                AudioManager.PlaySfx("monster_spawn", 0.9f, 1f + wave * 0.12f);
            }

            // 最后一波起心跳；强度随后按剩余怪物比例上升
            if (wave == counts.Length - 1) AudioManager.BeginHeartbeat();

            FeedbackFx.Shake(0.05f, 0.4f);
            foreach (Vector3 spawn in spawnPoints)
            {
                FeedbackFx.Crystal(spawn + Vector3.up * 0.2f, new Color(0.45f, 0.2f, 0.45f, 0.9f), 8, 0.7f);
            }

            // 0.15-0.35s 错峰，每波约 3 秒刷完
            float interval = Mathf.Clamp(Random.Range(2.8f, 3.6f) / Mathf.Max(1, counts[wave]), 0.05f, 0.35f);
            List<(Health target, int slot)> targetRotation = BuildTargetRotation(counts[wave]);
            for (int i = 0; i < counts[wave]; i++)
            {
                if (!isFinaleRunning) yield break;
                Health target = null;
                int slot = i;
                if (targetRotation.Count > 0)
                {
                    var pick = targetRotation[i % targetRotation.Count];
                    target = pick.target;
                    slot = pick.slot;
                }
                StartCoroutine(SpawnConversion(spawnPoints[i % spawnPoints.Count], target, slot));
                yield return new WaitForSeconds(interval);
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

        // 最多 8 个门，超过就洗牌截断
        if (spawnPoints.Count > 8)
        {
            for (int i = spawnPoints.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (spawnPoints[i], spawnPoints[j]) = (spawnPoints[j], spawnPoints[i]);
            }
            spawnPoints.RemoveRange(8, spawnPoints.Count - 8);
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

    private void SpawnMonster(Vector3 basePos, Health target, int slot)
    {
        Vector3 finalPos = basePos + new Vector3(Random.Range(-1.2f, 1.2f), Random.Range(-0.6f, 0.6f), 0);
        SpawnMonsterAt(finalPos, target, slot);
    }

    // 先让一个居民身影在原地扭曲 0.75s，再变成怪物；没有居民贴图时退回晶体特效。
    private IEnumerator SpawnConversion(Vector3 basePos, Health target, int slot)
    {
        Vector3 finalPos = basePos + new Vector3(Random.Range(-1.2f, 1.2f), Random.Range(-0.6f, 0.6f), 0);
        Sprite villager = Resources.Load<Sprite>("Town/villager");
        if (villager != null)
        {
            var ghost = new GameObject("ResidentToMonster");
            ghost.transform.position = finalPos;
            var sr = ghost.AddComponent<SpriteRenderer>();
            sr.sprite = villager;
            sr.sortingLayerID = SortingLayer.NameToID("Building");
            var sorter = ghost.AddComponent<IsometricSorter>();
            sorter.Initialize(false);
            // 居民贴图本身很大，按目标身高 0.6 世界单位缩，不能直接用 1 倍缩放
            float targetHeight = 0.6f;
            float ghostScale = targetHeight / Mathf.Max(0.001f, villager.bounds.size.y);
            float timer = 0f;
            const float duration = 0.75f;
            while (timer < duration)
            {
                if (ghost == null) break;
                timer += Time.deltaTime;
                float k = Mathf.Clamp01(timer / duration);
                ghost.transform.localScale = Vector3.one * ghostScale * Mathf.Lerp(0.9f, 1.25f, k);
                float purple = 0.5f + 0.5f * Mathf.Sin(timer * 40f);
                sr.color = Color.Lerp(new Color(0.75f, 0.62f, 0.95f), new Color(0.55f, 0.2f, 0.7f), purple);
                yield return null;
            }
            FeedbackFx.Crystal(finalPos + Vector3.up * 0.15f, new Color(0.62f, 0.25f, 0.8f, 0.95f), 8, 0.55f);
            Destroy(ghost);
        }
        SpawnMonsterAt(finalPos, target, slot);
    }

    private void SpawnMonsterAt(Vector3 finalPos, Health target, int slot)
    {
        GameObject monsterGO = Instantiate(monsterPrefab, finalPos, Quaternion.identity);

        // 复用 Prefab 上已有的 Health，只有缺失时才补一个。
        // 不能无条件 AddComponent：Monster.prefab 自身已带 Health，再加一个会得到两个 Health，
        // 而伤害来源用 TryGetComponent<Health>() 取到的是靠前的那个未初始化组件。
        if (!monsterGO.TryGetComponent(out Health monsterHealth))
        {
            monsterHealth = monsterGO.AddComponent<Health>();
        }
        monsterHealth.Initialize(currentMonsterHealth, null);

        MonsterAI monsterAI = monsterGO.GetComponent<MonsterAI>();
        if (monsterAI != null)
        {
            monsterAI.SetTarget(target, slot);
            if (Random.value < 0.12f) monsterAI.MarkElite(); // 纯视觉精英，不加速度/血量
            activeMonsters.Add(monsterAI);
            TotalSpawned++;
        }

        Vector3 finalScale = monsterGO.transform.localScale * 0.68f; // 群体围攻时单体小一点，避免叠成一团黑块
        StartCoroutine(SpawnPop(monsterGO.transform, finalScale, 0.35f));
        FeedbackFx.Crystal(finalPos + Vector3.up * 0.1f, new Color(0.42f, 0.36f, 0.3f, 0.7f), 4, 0.45f);
    }

    private static IEnumerator SpawnPop(Transform target, Vector3 finalScale, float duration)
    {
        Vector3 start = finalScale * 0.1f;
        target.localScale = start;
        float timer = 0f;
        while (timer < duration)
        {
            if (target == null) yield break;
            timer += Time.deltaTime;
            target.localScale = Vector3.Lerp(start, finalScale, Mathf.SmoothStep(0f, 1f, timer / duration));
            yield return null;
        }
        if (target != null) target.localScale = finalScale;
    }

    // 60% 建筑 / 40% 炮塔轮转，单目标约 12 只；优先打没有炮塔覆盖的建筑
    private List<(Health target, int slot)> BuildTargetRotation(int count)
    {
        var buildings = new List<Health>();
        var towers = new List<Health>();
        foreach (Health health in activeBuildings)
        {
            if (health == null) continue;
            // 只有单体/范围塔算“塔”；护盾/强化建筑仍按普通建筑挨打
            TowerAI tower = health.GetComponent<TowerAI>();
            if (tower != null && tower.IsAttackTower) towers.Add(health);
            else buildings.Add(health);
        }
        Shuffle(buildings);
        Shuffle(towers);
        buildings = buildings
            .OrderBy(b => IsCoveredByTower(b.transform.position, b.transform) ? 1 : 0)
            .ToList();

        var result = new List<(Health, int)>(Mathf.Max(0, count));
        var perTarget = new Dictionary<Health, int>();
        var slots = new Dictionary<Health, int>();
        int buildingIndex = 0;
        int towerIndex = 0;
        for (int i = 0; i < count; i++)
        {
            bool wantBuilding = towers.Count == 0 || (buildings.Count > 0 && i % 5 < 3);
            Health picked = wantBuilding
                ? NextTarget(buildings, ref buildingIndex, perTarget)
                : NextTarget(towers, ref towerIndex, perTarget);
            if (picked == null)
            {
                picked = wantBuilding
                    ? NextTarget(towers, ref towerIndex, perTarget)
                    : NextTarget(buildings, ref buildingIndex, perTarget);
            }
            if (picked == null) break;
            slots.TryGetValue(picked, out int slot);
            result.Add((picked, slot));
            slots[picked] = slot + 1;
        }
        return result;
    }

    private static Health NextTarget(List<Health> list, ref int index, Dictionary<Health, int> perTarget)
    {
        for (int tries = 0; tries < list.Count; tries++)
        {
            Health candidate = list[index % list.Count];
            index++;
            perTarget.TryGetValue(candidate, out int assigned);
            if (assigned >= 5) continue;
            perTarget[candidate] = assigned + 1;
            return candidate;
        }
        return null;
    }

    private static void Shuffle<T>(List<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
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

            if (presentation != null)
            {
                presentation.NotifyBattleState(CurrentWave, TotalWaves, activeMonsters.Count,
                    totalMonsterCount, activeBuildings.Count, totalBuildingCount);
            }

            if (allWavesSpawned && totalMonsterCount > 0)
            {
                AudioManager.SetHeartbeatIntensity(1f - activeMonsters.Count / (float)totalMonsterCount);
            }

            if (spawning) continue;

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
        AudioManager.StopHeartbeat();
        AudioManager.PlayFinaleSting();
        Time.timeScale = 0.35f;
        FeedbackFx.Shake(0.05f, 0.4f);
        yield return new WaitForSecondsRealtime(0.45f);
        Time.timeScale = 1f;
        if (presentation != null) presentation.HideBattleHud();

        if (hasHeartOfOcean && activeResidents.Count > 0) StartCoroutine(ShowTrueEnd());
        else StartCoroutine(ShowGoodEnd());
    }

    #region 单位管理
    public void OnMonsterDefeated(MonsterAI monster)
    {
        if (activeMonsters.Contains(monster)) activeMonsters.Remove(monster);
        // 最后一只倒地时静音 0.4s，让最后一击与胜利音效之间留白
        if (activeMonsters.Count == 0)
        {
            AudioManager.DuckMusic(0f, 0.45f);
        }
        else if (activeMonsters.Count == 1 && !lastStandCued)
        {
            lastStandCued = true;
            AudioManager.DuckMusic(0.14f, 1.4f);
        }
    }

    // 只有会攻击的塔提供交叉火力；目标自身不算自己的覆盖
    public bool IsCoveredByTower(Vector3 position, Transform exclude = null)
    {
        for (int i = 0; i < activeBuildings.Count; i++)
        {
            Health health = activeBuildings[i];
            if (health == null) continue;
            TowerAI tower = health.GetComponent<TowerAI>();
            if (tower == null || !tower.IsAttackTower) continue;
            if (exclude != null && health.transform == exclude) continue;
            float sqr = tower.AttackRange * tower.AttackRange;
            if ((health.transform.position - position).sqrMagnitude <= sqr) return true;
        }
        return false;
    }

    // 真商铺的支援光环：范围内炮塔伤害 +30%，不叠加
    public float TowerDamageMultiplier(Vector3 towerPosition)
    {
        float sqr = TowerRoles.SupportRange * TowerRoles.SupportRange;
        for (int i = 0; i < activeBuildings.Count; i++)
        {
            Health health = activeBuildings[i];
            if (health == null) continue;
            BuildingData data = health.GetComponent<BuildingInstance>()?.GetBuildingData();
            if (data == null || data.towerRole != TowerRole.Support) continue;
            if ((health.transform.position - towerPosition).sqrMagnitude <= sqr)
                return TowerRoles.SupportDamageScale;
        }
        return 1f;
    }

    // 真住宅的护盾光环：范围内建筑受到的伤害 -30%，不叠加，也不保护自己
    public float DamageTakenMultiplier(Vector3 buildingPosition, Transform exclude = null)
    {
        float sqr = TowerRoles.ProtectRange * TowerRoles.ProtectRange;
        for (int i = 0; i < activeBuildings.Count; i++)
        {
            Health health = activeBuildings[i];
            if (health == null) continue;
            if (exclude != null && health.transform == exclude) continue;
            BuildingData data = health.GetComponent<BuildingInstance>()?.GetBuildingData();
            if (data == null || data.towerRole != TowerRole.Protect) continue;
            if ((health.transform.position - buildingPosition).sqrMagnitude <= sqr)
                return TowerRoles.ProtectionDamageScale;
        }
        return 1f;
    }

    public void OnBuildingDestroyed(Health building)
    {        if (activeBuildings.Contains(building)) activeBuildings.Remove(building);
        if (building == null) return;
        // 炮塔或海洋之心倒塌是重要战况：把镜头短暂带过去，5 秒内只触发一次
        bool important = building.GetComponent<TowerAI>() != null || building.GetComponent<PurificationAura>() != null;
        if (!important || Time.unscaledTime - lastCameraNudgeTime < 5f) return;
        lastCameraNudgeTime = Time.unscaledTime;
        Camera cam = Camera.main;
        if (cam != null)
        {
            var controller = cam.GetComponent<CameraController>();
            if (controller != null) controller.Nudge(building.transform.position, 0.5f, 0.5f);
        }
    }

    public void OnBuildingDamaged(Health building)
    {
        // 非终局/管理器未激活时只记录伤害，不启动火蔓延协程
        if (!isFinaleRunning || !isActiveAndEnabled) return;
        if (building == null || fireSpreadStarted.Contains(building)) return;
        fireSpreadStarted.Add(building);
        StartCoroutine(SpreadFire(building));
    }

    // 3 秒后火向 1.5 单位内的邻居蔓延，每 2 秒 25%，同时最多 6 处
    private IEnumerator SpreadFire(Health origin)
    {
        yield return new WaitForSeconds(3f);
        for (int tick = 0; tick < 4; tick++)
        {
            if (!isFinaleRunning || origin == null) yield break;
            Vector3 source = origin.transform.position;
            for (int i = 0; i < activeBuildings.Count && burningCount < 6; i++)
            {
                Health health = activeBuildings[i];
                if (health == null || health == origin) continue;
                var burn = health.GetComponent<BuildingBurnFlicker>();
                if (burn == null || burn.IsBurning) continue;
                if ((health.transform.position - source).sqrMagnitude > 2.25f) continue;
                if (Random.value < 0.25f)
                {
                    burn.SetBurning(true);
                    burn.SetDamage(health.Normalized);
                    burningCount++;
                }
            }
            yield return new WaitForSeconds(2f);
        }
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

    // 第十日运镜：按实际城镇取景，给 Kira 留出左侧空间；5s 后交还玩家。
    private IEnumerator FinaleCameraStage()
    {
        Camera cam = Camera.main;
        if (cam == null) yield break;
        var controller = cam.GetComponent<CameraController>();
        if (controller != null) controller.SetCinematic(true);

        Vector3 view;
        float size;
        ComputeBattleView(out view, out size);

        if (controller != null)
        {
            yield return controller.MoveToView(new Vector3(view.x, view.y, -10f), size, 2f);
            yield return new WaitForSeconds(3f);
            ComputeBattleView(out view, out size);
            yield return controller.MoveToView(new Vector3(view.x, view.y, -10f),
                Mathf.Min(size * 1.06f, 6.5f), 1.2f);
            controller.SetCinematic(false);
        }
        CameraWidened = true;
    }

    // 取所有存活建筑的包围盒，再向左下偏移，避开 Kira 和底部战斗条。
    private void ComputeBattleView(out Vector3 center, out float size)
    {
        Bounds bounds = default;
        bool hasBounds = false;
        for (int i = 0; i < activeBuildings.Count; i++)
        {
            Health health = activeBuildings[i];
            if (health == null) continue;
            Renderer renderer = health.GetComponent<Renderer>();
            if (renderer == null) continue;
            if (!hasBounds) { bounds = renderer.bounds; hasBounds = true; }
            else bounds.Encapsulate(renderer.bounds);
        }
        if (!hasBounds)
        {
            center = new Vector3(1.4f, -0.1f, -10f);
            size = 4.8f;
            return;
        }
        float aspect = Camera.main != null ? Camera.main.aspect : 16f / 9f;
        size = Mathf.Clamp(Mathf.Max(bounds.extents.y, bounds.extents.x / aspect) * 1.12f, 3.2f, 6.5f);
        center = new Vector3(bounds.center.x - 1.2f, bounds.center.y - 0.3f, -10f);
    }

    // 结局：叙事 → 建议结算 → 菜单，节奏交给玩家（点击后离开）
    private IEnumerator ShowGoodEnd()
    {
        Debug.Log("结局：好结局");
        if (AudioManager.Instance != null) AudioManager.Instance.PlayEndingSting("good");
        SaveManager.SetCompletionFlag();
        yield return new WaitForSeconds(1f);

        EnsurePresentation();
        presentation.PrepareForEndingTour();
        yield return EndingTour.Play("good");
        int lost = Mathf.Max(0, totalBuildingCount - activeBuildings.Count);
        string narrative = lost == 0
            ? "审判结束了。火没有碰你的岛。"
            : lost <= Mathf.Max(1, totalBuildingCount / 3)
                ? $"审判结束了。火带走了 {lost} 栋建筑，但大多数人还在。"
                : $"审判结束了。你守住了岛，代价是 {lost} 栋建筑。";
        yield return presentation.ShowEnding("good", narrative);

        Time.timeScale = 1f;
        SceneManager.LoadScene(ResolveMenuScene());
    }

    private string ResolveMenuScene()
    {
        if (!string.IsNullOrEmpty(mainMenuSceneName) && Application.CanStreamedLevelBeLoaded(mainMenuSceneName)) return mainMenuSceneName;
        if (Application.CanStreamedLevelBeLoaded(PrologueSwitch.MenuScene)) return PrologueSwitch.MenuScene;
        return mainMenuSceneName;
    }

    private IEnumerator ShowBadEnd()
    {
        Debug.Log("结局：坏结局");
        if (AudioManager.Instance != null) AudioManager.Instance.PlayEndingSting("bad");
        SaveManager.SetCompletionFlag();
        if (presentation != null) presentation.HideBattleHud();

        foreach (var monster in activeMonsters)
        {
            if(monster != null) monster.GoToSea();
        }

        yield return new WaitForSeconds(5f);

        EnsurePresentation();
        presentation.PrepareForEndingTour();
        yield return EndingTour.Play("bad");
        yield return presentation.ShowEnding("bad", "一切归于沉寂。\n沉寂。");

        Time.timeScale = 1f;
        SceneManager.LoadScene(ResolveMenuScene());
    }

    private IEnumerator ShowTrueEnd()
    {
        Debug.Log("结局：真结局");
        if (AudioManager.Instance != null) AudioManager.Instance.PlayEndingSting("true");
        SaveManager.DeleteCompletionFlag();
        SaveManager.DeleteSaveData();

        yield return new WaitForSeconds(2f);

        EnsurePresentation();
        presentation.PrepareForEndingTour();
        yield return EndingTour.Play("true");
        yield return presentation.ShowEnding("true", "你记起来了。\n火焰散尽，她终于得到解脱。\n岛屿迎来了真正的黎明。");

        Time.timeScale = 1f;
        SceneManager.LoadScene(ResolveMenuScene());
    }
    #endregion
}
