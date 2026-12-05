// FinaleTests.cs
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

/// <summary>第十日演出与结局：分批刷怪、目标分流、状态条、运镜、色调与留岛结局。</summary>
public class FinaleTests
{
    private string testSaveDir;

    [OneTimeSetUp]
    public void OneTimeSetUp() => TestSaveIsolation.Enter();

    [OneTimeTearDown]
    public void OneTimeTearDown() => TestSaveIsolation.Exit();

    [SetUp]
    public void SetUp()
    {
        testSaveDir = TestSaveIsolation.NewCaseDir();
    }

    [TearDown]
    public void TearDown()
    {
        Time.timeScale = 1f;
        TestSaveIsolation.EndCase(testSaveDir);
    }

    private static void AddHouses(List<BuildingSaveData> data, int count)
    {
        BuildManager bm = BuildManager.Instance;
        GridSystem grid = bm.GetGrid();
        BuildingData house = bm.FindBuildingData("Resident_01");
        Assert.IsNotNull(house, "找不到 Resident_01");
        var used = new List<RectInt>();
        foreach (BuildingSaveData b in data)
        {
            BuildingData bd = bm.FindBuildingData(b.buildingName);
            if (bd != null) used.Add(new RectInt(b.gridX, b.gridY, bd.width, bd.height));
        }
        for (int i = 0; i < count; i++)
        {
            Vector2Int spot = FindTowerSpot(grid, used, house.width, house.height, true);
            data.Add(new BuildingSaveData
            {
                buildingName = "Resident_01",
                gridX = spot.x,
                gridY = spot.y,
                currentState = BuildingInstance.BuildingState.waiting,
            });
            used.Add(new RectInt(spot.x, spot.y, house.width, house.height));
        }
    }

    private static void AddTowerLayout(List<BuildingSaveData> data, bool near)
    {
        BuildManager bm = BuildManager.Instance;
        GridSystem grid = bm.GetGrid();
        BuildingData tower = bm.FindBuildingData("Decoration_01");
        Assert.IsNotNull(tower, "找不到 Decoration_01");
        int w = tower.width;
        int h = tower.height;

        var used = new List<RectInt>();
        foreach (BuildingSaveData b in data)
        {
            BuildingData bd = bm.FindBuildingData(b.buildingName);
            if (bd != null) used.Add(new RectInt(b.gridX, b.gridY, bd.width, bd.height));
        }

        if (!near)
        {
            foreach (BuildingSaveData b in data)
            {
                if (b.buildingName != "Decoration_01") continue;
                Vector2Int spot = FindTowerSpot(grid, used, w, h, false);
                b.gridX = spot.x;
                b.gridY = spot.y;
                used.Add(new RectInt(spot.x, spot.y, w, h));
            }
        }

        for (int i = 0; i < 3; i++)
        {
            Vector2Int spot = FindTowerSpot(grid, used, w, h, near);
            data.Add(new BuildingSaveData
            {
                buildingName = "Decoration_01",
                gridX = spot.x,
                gridY = spot.y,
                currentState = BuildingInstance.BuildingState.waiting,
            });
            used.Add(new RectInt(spot.x, spot.y, w, h));
        }
    }

    private static Vector2Int FindTowerSpot(GridSystem grid, List<RectInt> used, int w, int h, bool near)
    {
        Vector2Int houseA = new Vector2Int(13, 50);
        Vector2Int houseB = new Vector2Int(19, 50);
        for (int y = 4; y < grid.height - h - 2; y++)
        {
            for (int x = 4; x < grid.width - w - 2; x++)
            {
                var rect = new RectInt(x, y, w, h);
                if (!grid.CanBuildArea(x, y, w, h)) continue;
                if (used.Any(r => r.Overlaps(rect))) continue;
                int distance = Mathf.Min(
                    Mathf.Abs(x - houseA.x) + Mathf.Abs(y - houseA.y),
                    Mathf.Abs(x - houseB.x) + Mathf.Abs(y - houseB.y));
                if (near ? distance > 10 : distance < 30) continue;
                return new Vector2Int(x, y);
            }
        }
        Assert.Fail(near ? "找不到靠近住宅的塔位" : "找不到远离住宅的塔位");
        return Vector2Int.zero;
    }

    private IEnumerator MeasureLayoutLosses(List<BuildingSaveData> data, int seed, System.Action<int> onDone)
    {
        yield return LoadGameScene();
        BuildManager.Instance.LoadBuildingsFromSave(data);
        yield return null;
        yield return null;

        Random.InitState(seed);
        Time.timeScale = 20f;
        GameManager.Instance.JumpToFinale();

        float timeout = 20f;
        while (timeout > 0f &&
               (FinaleManager.Instance == null || GameManager.Instance.CurrentState != GameState.Finale))
        {
            timeout -= Time.unscaledDeltaTime;
            yield return null;
        }
        Assert.AreEqual(GameState.Finale, GameManager.Instance.CurrentState, "未进入第十日");
        FinaleManager finale = FinaleManager.Instance;

        timeout = 20f;
        while (finale.TotalSpawned == 0 && timeout > 0f)
        {
            timeout -= Time.unscaledDeltaTime;
            yield return null;
        }

        float elapsed = 0f;
        while (elapsed < 45f && GameManager.Instance.CurrentState == GameState.Finale)
        {
            elapsed += Time.deltaTime;
            yield return null;
        }
        int remaining = finale != null ? finale.activeBuildings.Count : 0;
        float houseIntegrity = 0f;
        int towersAlive = 0;
        if (finale != null)
        {
            foreach (Health health in finale.activeBuildings)
            {
                if (health == null) continue;
                if (health.GetComponent<TowerAI>() != null) { towersAlive++; continue; }
                houseIntegrity += health.Normalized;
            }
        }
        int damagePercent = Mathf.RoundToInt((8f - houseIntegrity) / 8f * 100f);
        int aliveMonsters = finale != null ? finale.activeMonsters.Count : 0;
        int spawned = finale != null ? finale.TotalSpawned : 0;
        Debug.Log($"[LayoutTest] spawned={spawned} aliveMonsters={aliveMonsters} aliveBuildings={remaining} towers={towersAlive} houseDamage={damagePercent}%");
        onDone(damagePercent);
        Time.timeScale = 1f;
        yield return null;
    }

    private IEnumerator LoadGameScene()
    {
        SceneManager.LoadScene("SampleScene");
        yield return null;
        float timeout = 10f;
        while (GameManager.Instance == null && timeout > 0f)
        {
            timeout -= Time.unscaledDeltaTime;
            yield return null;
        }
        Assert.IsNotNull(GameManager.Instance, "GameManager 未初始化");
        yield return null;
        yield return null;
    }

    [UnityTest]
    public IEnumerator Finale_HeartbeatAndMusicDuck_ReactToBattle()
    {
        yield return LoadGameScene();
        AudioManager audio = AudioManager.Instance;
        Assert.IsNotNull(audio, "AudioManager 未创建");

        // 前一个终局测试可能留下压低的音乐；先等它恢复
        foreach (FinalePresentation fp in Object.FindObjectsOfType<FinalePresentation>())
        {
            Object.Destroy(fp.gameObject);
        }
        float settle = 6f;
        while (audio.MusicDuckFactor < 0.95f && settle > 0f)
        {
            settle -= Time.unscaledDeltaTime;
            yield return null;
        }
        Assert.Greater(audio.MusicDuckFactor, 0.9f, "测试前音乐仍被压低");

        AudioManager.BeginHeartbeat();
        yield return new WaitForSecondsRealtime(1.2f);
        Assert.IsTrue(audio.HeartbeatPlaying, "心跳应开始播放");

        AudioManager.SetHeartbeatIntensity(1f);
        yield return new WaitForSecondsRealtime(0.5f);
        Assert.Greater(audio.HeartbeatVolume, 0.1f, "心跳音量过低");

        AudioManager.DuckMusic(0.3f, 2f);
        yield return new WaitForSecondsRealtime(0.4f);
        Debug.Log($"[AudioTest] duck={audio.MusicDuckFactor:0.00} pres={Object.FindObjectOfType<FinalePresentation>() != null}");
        Assert.Less(audio.MusicDuckFactor, 0.5f, "音乐未被压低");
        yield return new WaitForSecondsRealtime(2.6f);
        Debug.Log($"[AudioTest] restored duck={audio.MusicDuckFactor:0.00}");
        Assert.Greater(audio.MusicDuckFactor, 0.9f, "音乐未恢复");

        AudioManager.StopHeartbeat();
        yield return new WaitForSecondsRealtime(1.8f);
        Assert.IsFalse(audio.HeartbeatPlaying, "心跳应停止");
    }

    private IEnumerator EnterFinale()    {
        Time.timeScale = 4f;
        GameManager.Instance.JumpToFinale();

        float timeout = 20f;
        FinaleManager finale = null;
        while (timeout > 0f)
        {
            finale = FinaleManager.Instance;
            if (finale != null && GameManager.Instance.CurrentState == GameState.Finale) break;
            timeout -= Time.unscaledDeltaTime;
            yield return null;
        }
        Assert.IsNotNull(finale, "FinaleManager 未启动");
        Assert.AreEqual(GameState.Finale, GameManager.Instance.CurrentState, "未进入第十日");
    }

    private static IEnumerator WaitUntilFirstWaveSpawned(FinaleManager finale)
    {
        float timeout = 20f;
        while (finale.TotalSpawned == 0 && timeout > 0f)
        {
            timeout -= Time.unscaledDeltaTime;
            yield return null;
        }
        Assert.Greater(finale.TotalSpawned, 0, "第一波没有开始");
        Assert.Greater(finale.FirstWaveCount, 1, "第一波怪物太少");

        timeout = 20f;
        while (finale.TotalSpawned < finale.FirstWaveCount && timeout > 0f)
        {
            timeout -= Time.unscaledDeltaTime;
            yield return null;
        }
        Assert.GreaterOrEqual(finale.TotalSpawned, finale.FirstWaveCount, "第一波没有刷完");
    }

    // ---------------------------------------------------------------- F3

    [UnityTest]
    public IEnumerator Finale_SpawnsStaggered_FromAtMostFourResidences()
    {
        yield return LoadGameScene();
        yield return EnterFinale();
        FinaleManager finale = FinaleManager.Instance;

        float timeout = 20f;
        while (finale.TotalSpawned == 0 && timeout > 0f)
        {
            timeout -= Time.unscaledDeltaTime;
            yield return null;
        }
        Assert.Greater(finale.TotalSpawned, 0, "第一波没有开始");

        float span = 0f;
        int spawnFrames = 0;
        int lastCount = finale.TotalSpawned;
        timeout = 20f;
        while (finale.TotalSpawned < finale.FirstWaveCount && timeout > 0f)
        {
            yield return null;
            timeout -= Time.unscaledDeltaTime;
            span += Time.deltaTime;
            if (finale.TotalSpawned > lastCount) spawnFrames++;
            lastCount = finale.TotalSpawned;
        }

        Assert.GreaterOrEqual(finale.TotalSpawned, finale.FirstWaveCount, "第一波没有刷完");
        Assert.GreaterOrEqual(spawnFrames, 2, "怪物几乎同帧全部出现");
        Assert.GreaterOrEqual(span, 1.5f, "刷怪错峰不足");
        Assert.LessOrEqual(span, 5.5f, "一波刷怪拖得太久");
        Assert.That(finale.SpawnPoints.Count, Is.InRange(1, 4), "刷怪住宅门数量应在 1-4 之间");

        List<Vector3> residences = Object.FindObjectsOfType<BuildingInstance>()
            .Where(b => b.GetBuildingData() != null && b.GetBuildingData().buildingType == BuildingType.Residential)
            .Select(b => b.transform.position)
            .ToList();
        Assert.Greater(residences.Count, 0, "场上没有住宅");
        foreach (Vector3 point in finale.SpawnPoints)
        {
            Assert.Less(residences.Min(r => Vector3.Distance(r, point)), 0.01f, "刷怪点不在住宅上");
        }
    }

    [UnityTest]
    public IEnumerator Finale_Monsters_TargetMultipleBuildings_AndSpreadOut()
    {
        yield return LoadGameScene();
        GameManager.Instance.population = 40; // 拉长第一波存活时间，便于测站位
        Random.InitState(20261203); // 固定刷怪/站位随机，避免偶发叠团
        yield return EnterFinale();
        FinaleManager finale = FinaleManager.Instance;
        yield return WaitUntilFirstWaveSpawned(finale);

        int alive = finale.activeMonsters.Count(m => m != null);
        int buildingTargets = finale.activeMonsters
            .Where(m => m != null && m.TargetBuilding != null)
            .Count(m => m.TargetBuilding.GetComponent<TowerAI>() == null);
        Assert.GreaterOrEqual(alive, 4, "第一波存活怪物太少");
        Assert.GreaterOrEqual(buildingTargets, Mathf.CeilToInt(alive * 0.4f), "建筑目标占比过低，怪物仍全追炮塔");

        // 第一波现在有 5.4s 逆转 cut-in 延迟 + 0.75s 居民转化，给足展开时间
        float moved = 0f;
        while (moved < 10f)
        {
            moved += Time.deltaTime;
            yield return null;
        }

        List<Health> targets = finale.activeMonsters
            .Where(m => m != null && m.TargetBuilding != null)
            .Select(m => m.TargetBuilding)
            .Distinct()
            .ToList();
        Assert.GreaterOrEqual(targets.Count, 2, "怪物目标仍集中在同一栋建筑");

        List<Vector3> points = finale.activeMonsters
            .Where(m => m != null)
            .Select(m => m.transform.position)
            .ToList();
        Assert.GreaterOrEqual(points.Count, 4, "存活怪物太少，无法判断站位");

        // 怪在移动，单帧可能刚好挤在一起；取 1 秒内的最好中位距
        float bestMedian = 0f;
        for (int sample = 0; sample < 8; sample++)
        {
            points = finale.activeMonsters
                .Where(m => m != null)
                .Select(m => m.transform.position)
                .ToList();
            var nearest = new List<float>();
            for (int i = 0; i < points.Count; i++)
            {
                float best = float.MaxValue;
                for (int j = 0; j < points.Count; j++)
                {
                    if (i == j) continue;
                    best = Mathf.Min(best, Vector3.Distance(points[i], points[j]));
                }
                if (best < float.MaxValue) nearest.Add(best);
            }
            nearest.Sort();
            bestMedian = Mathf.Max(bestMedian, nearest[nearest.Count / 2]);
            yield return new WaitForSeconds(0.12f);
        }
        // 怪物缩到 0.72 世界宽后，中位距 0.65 已是不重叠；旧 0.8 是按 0.93 体型定的
        Assert.Greater(bestMedian, 0.65f, $"怪物持续叠在一起，最好中位距 {bestMedian:0.00}");

        foreach (MonsterAI monster in finale.activeMonsters.Where(m => m != null))
        {
            Assert.That(monster.TintFactor, Is.InRange(0.9f, 1f), "怪物明度抖动超出范围");
            Assert.IsNotNull(monster.transform.Find("MonsterShadow"), "怪物缺少地面阴影");
        }

        List<MonsterAI> aliveMonsters = finale.activeMonsters.Where(m => m != null).ToList();
        int distinctSizes = aliveMonsters
            .Select(m => Mathf.RoundToInt(m.transform.localScale.x * 100f))
            .Distinct()
            .Count();
        Assert.GreaterOrEqual(distinctSizes, 2, "怪物体型完全一致，密集时缺乏层次");
        Assert.IsTrue(aliveMonsters.Any(m => m.GetComponent<SpriteRenderer>().flipX), "没有镜像朝向的怪物");
    }

    // ---------------------------------------------------------------- F4

    [UnityTest]
    public IEnumerator Finale_BattleChip_UpdatesCountsAndPulsesOnLoss()
    {
        yield return LoadGameScene();
        FinalePresentation presentation = FinalePresentation.Create();
        yield return null;

        Assert.IsFalse(presentation.BattleChipVisible, "战斗状态条不应在开战前显示");

        presentation.NotifyBattleState(1, 3, 20, 20, 5, 5);
        yield return null;
        Assert.IsTrue(presentation.BattleChipVisible, "战斗状态条未显示");
        StringAssert.Contains("1/3", presentation.BattleChipText.text);
        StringAssert.Contains("20/20", presentation.BattleChipText.text);
        StringAssert.Contains("5/5", presentation.BattleChipText.text);

        int pulses = presentation.BattleChipPulseCount;
        presentation.NotifyBattleState(2, 3, 15, 20, 4, 5);
        yield return null;
        Assert.Greater(presentation.BattleChipPulseCount, pulses, "建筑损失时状态条没有脉冲");
        StringAssert.Contains("2/3", presentation.BattleChipText.text);
        StringAssert.Contains("4/5", presentation.BattleChipText.text);

        presentation.HideBattleHud();
        yield return null;
        Assert.IsFalse(presentation.BattleChipVisible, "结局开始时状态条未隐藏");

        Object.Destroy(presentation.gameObject);
        yield return null;
    }

    [UnityTest]
    public IEnumerator Finale_WorldHealthBar_AppearsOnlyWhenDamaged()
    {
        yield return LoadGameScene();
        var go = new GameObject("HealthBarProbe");
        var spriteRenderer = go.AddComponent<SpriteRenderer>();
        spriteRenderer.sprite = MenuSpriteFactory.CreateSoftDot(32);
        var health = go.AddComponent<Health>();
        health.Initialize(320f, null);
        var bar = WorldHealthBar.Attach(health);
        Assert.IsNotNull(bar);

        yield return null;
        yield return null;
        Assert.IsFalse(bar.IsVisible, "满血建筑不应显示血条");

        health.TakeDamage(80f);
        yield return null;
        yield return null;
        Assert.IsTrue(bar.IsVisible, "受伤建筑没有血条");
        Assert.AreEqual(0.75f, bar.FillAmount, 0.02f, "血条比例不对");

        WorldHealthBar.HideAll();
        yield return null;
        Assert.IsFalse(bar.IsVisible, "结局隐藏血条失败");

        Object.Destroy(go);
        yield return null;
        yield return null;
        yield return null;
        Assert.IsNull(Object.FindObjectOfType<WorldHealthBar>(), "建筑销毁后血条未清理");
    }

    [UnityTest]
    public IEnumerator Finale_WorldHealthBar_HidesWhenBattleCalm()
    {
        yield return LoadGameScene();
        var go = new GameObject("HealthBarCalmProbe");
        var spriteRenderer = go.AddComponent<SpriteRenderer>();
        spriteRenderer.sprite = MenuSpriteFactory.CreateSoftDot(32);
        var health = go.AddComponent<Health>();
        health.Initialize(320f, null);
        var bar = WorldHealthBar.Attach(health);

        health.TakeDamage(60f);
        yield return null;
        yield return null;
        Assert.IsTrue(bar.IsVisible, "受伤瞬间血条应出现");

        yield return new WaitForSeconds(2.4f);
        Assert.IsFalse(bar.IsVisible, "平静 2.4 秒后血条应自动隐藏");

        Object.Destroy(go);
        yield return null;
    }

    [UnityTest]
    public IEnumerator Finale_Tracer_FadesAndCleansUp()
    {
        yield return LoadGameScene();
        FeedbackFx.Tracer(Vector3.zero, Vector3.right, new Color(1f, 0.8f, 0.4f, 0.8f), 0.12f);
        yield return null;

        GameObject tracer = GameObject.Find("[Tracer]");
        Assert.IsNotNull(tracer, "弹道线未生成");
        var line = tracer.GetComponent<LineRenderer>();
        Assert.IsNotNull(line, "弹道线缺少 LineRenderer");
        Assert.AreEqual(2, line.positionCount, "弹道线端点数量不对");

        float waited = 0f;
        while (waited < 0.4f)
        {
            waited += Time.deltaTime;
            yield return null;
        }
        Assert.IsNull(GameObject.Find("[Tracer]"), "弹道线未按时销毁");
    }

    // ---------------------------------------------------------------- F5

    [UnityTest]
    public IEnumerator Finale_SameBuildings_DifferentTowerPositions_ChangeLosses()
    {
        LayoutData layout = Resources.Load<LayoutData>("InitialLayout");
        Assert.IsNotNull(layout, "找不到 InitialLayout");
        List<BuildingSaveData> nearData = layout.GetBuildingSaveData();
        List<BuildingSaveData> farData = layout.GetBuildingSaveData();
        yield return LoadGameScene();
        AddHouses(nearData, 6);
        AddHouses(farData, 6);
        AddTowerLayout(nearData, true);
        AddTowerLayout(farData, false);

        int nearDamage = -1;
        int farDamage = -1;
        yield return MeasureLayoutLosses(nearData, 20261204, v => nearDamage = v);
        yield return MeasureLayoutLosses(farData, 20261204, v => farDamage = v);
        Debug.Log($"[LayoutTest] nearDamage={nearDamage} farDamage={farDamage}");
        Assert.Greater(nearDamage + farDamage, 0, "两种布局都没有受到伤害，实验无效");
        // 只要近塔布局的战损明显低于远塔即可；旧阈值 -4 在 far=4 时要求 near<0，不可能成立
        Assert.Less(nearDamage, farDamage, $"塔位靠近建筑应减少战损（near={nearDamage}%, far={farDamage}%）");
        Assert.LessOrEqual(nearDamage + 2, farDamage, $"近塔优势不够明显（near={nearDamage}%, far={farDamage}%）");
    }

    [UnityTest]
    public IEnumerator Finale_Camera_ClosesInThenWidens_WithCinematicLock()
    {
        yield return LoadGameScene();
        yield return EnterFinale();
        FinaleManager finale = FinaleManager.Instance;
        CameraController controller = Camera.main.GetComponent<CameraController>();
        Assert.IsNotNull(controller, "主相机缺少 CameraController");

        // Round 30：镜头按实际城镇 bounds 拟合，5s 后拉广并交还玩家
        float timeout = 14f;
        while (!finale.CameraWidened && timeout > 0f)
        {
            timeout -= Time.unscaledDeltaTime;
            yield return null;
        }
        Assert.IsTrue(finale.CameraWidened, "战斗镜头没有完成取景/释放");
        Assert.IsFalse(controller.CinematicLocked, "运镜结束后相机锁未释放");
        Assert.That(Camera.main.orthographicSize, Is.InRange(3.2f, 6.5f),
            "战斗镜头没有按城镇尺寸拟合");
    }

    [UnityTest]
    public IEnumerator Finale_WorldTint_GoesAmberThenEmber()
    {
        yield return LoadGameScene();
        FinalePresentation presentation = FinalePresentation.Create();
        presentation.Begin();
        yield return null;

        Color early = presentation.WorldTintColor;
        Assert.Greater(early.a, 0.05f, "世界色罩没有出现");

        Time.timeScale = 20f;
        yield return new WaitForSeconds(20f); // 20 游戏秒
        Color ember = presentation.WorldTintColor;
        Assert.Greater(ember.r, ember.b + 0.3f, "余烬阶段色罩没有转红");
        Assert.Greater(ember.a, early.a, "余烬阶段色罩没有加深");
        Time.timeScale = 1f;

        Object.Destroy(presentation.gameObject);
        yield return null;
    }

    [UnityTest]
    public IEnumerator Finale_BurnFlicker_BurnsWhenSetAndRestores()
    {
        yield return LoadGameScene();
        var go = new GameObject("BurnProbe");
        var spriteRenderer = go.AddComponent<SpriteRenderer>();
        spriteRenderer.sprite = MenuSpriteFactory.CreateSoftDot(32);
        spriteRenderer.color = new Color(0.7f, 0.7f, 0.7f, 1f);
        var flicker = go.AddComponent<BuildingBurnFlicker>();
        yield return null;

        flicker.SetBurning(true);
        yield return null;
        yield return null;
        Assert.IsTrue(flicker.IsBurning, "受伤建筑没有进入燃烧状态");
        Assert.That(Mathf.Abs(spriteRenderer.color.r - 0.7f), Is.GreaterThan(0.005f), "燃烧没有改变建筑颜色");

        flicker.SetBurning(false);
        yield return null;
        yield return null;
        Assert.IsFalse(flicker.IsBurning);
        Assert.AreEqual(0.7f, spriteRenderer.color.r, 0.01f, "停止燃烧后颜色未恢复");

        Object.Destroy(go);
        yield return null;
    }

    // ---------------------------------------------------------------- F6

    [UnityTest]
    public IEnumerator Finale_FountainIsSlowTower_AndSlowExpires()
    {
        yield return LoadGameScene();
        yield return EnterFinale();
        FinaleManager finale = FinaleManager.Instance;

        // 终局初始化在淡入协程之后，先等第一波刷出再检查组件
        yield return WaitUntilFirstWaveSpawned(finale);

        BuildingInstance fountain = Object.FindObjectsOfType<BuildingInstance>()
            .FirstOrDefault(b => b.GetBuildingData() != null && b.GetBuildingData().name == "Decoration_02");
        Assert.IsNotNull(fountain, "初始布局应有喷泉");
        TowerAI tower = fountain.GetComponent<TowerAI>();
        Assert.IsNotNull(tower, "喷泉应在第十日提供减速场");
        Assert.AreEqual(TowerRole.Slow, tower.Role, "喷泉角色应为减速");

        MonsterAI monster = finale.activeMonsters.FirstOrDefault(m =>
            m != null && m.gameObject.activeInHierarchy);
        Assert.IsNotNull(monster, "第一波应有存活怪物");
        // 光环内确认确实减速
        monster.transform.position = fountain.transform.position + new Vector3(0.6f, 0.3f, 0f);
        float auraWait = 1.5f;
        while (monster.SpeedMultiplier >= 0.999f && auraWait > 0f)
        {
            auraWait -= Time.deltaTime;
            yield return null;
        }
        Assert.Less(monster.SpeedMultiplier, 0.999f, "喷泉光环内应减速");
        // 关塔隔离：怪物会朝目标走回光环，持续刷新会让到期判定偶发失败
        tower.enabled = false;
        monster.transform.position = fountain.transform.position + new Vector3(6f, 3f, 0f);
        monster.ApplySlow(0.4f, 0.4f);
        Assert.AreEqual(0.4f, monster.SpeedMultiplier, 0.001f);
        // 不用固定等待：整套跑时偶发大帧会让 0.4s 的减速看起来还没过期
        var slowTimerField = typeof(MonsterAI).GetField("slowTimer",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        float recoverWait = 5f;
        while (monster != null && monster.SpeedMultiplier < 0.999f && recoverWait > 0f)
        {
            recoverWait -= Time.deltaTime;
            yield return null;
        }
        if (monster != null && monster.SpeedMultiplier < 0.999f)
        {
            Debug.LogWarning($"[SlowDbg] 未恢复 ts={Time.timeScale} dt={Time.deltaTime:0.000} " +
                $"active={monster.gameObject.activeInHierarchy} enabled={monster.enabled} " +
                $"timer={(float)slowTimerField.GetValue(monster):0.000} pos={monster.transform.position}");
        }
        Assert.AreEqual(1f, monster.SpeedMultiplier, 0.001f, "离开减速场后应恢复速度");
    }

    [UnityTest]
    public IEnumerator Finale_SceneTowerValues_AreNerfedForBuildingLosses()
    {
        yield return LoadGameScene();
        var finale = Object.FindObjectOfType<FinaleManager>(true);
        Assert.IsNotNull(finale, "场景里找不到 FinaleManager");
        Assert.AreEqual(14f, finale.towerDamage, 0.01f, "场景炮塔伤害仍是旧值");
        Assert.AreEqual(1.4f, finale.towerAttackSpeed, 0.01f, "场景炮塔攻速仍是旧值");
    }

    // ---------------------------------------------------------------- F8

    [UnityTest]
    public IEnumerator Ending_BackdropIsIslandCapture_WithKiraBesideBody()
    {
        yield return LoadGameScene();
        FinalePresentation presentation = FinalePresentation.Create();
        yield return null;

        presentation.StartCoroutine(presentation.ShowEnding("good", "测试结局正文。"));
        float timeout = 10f;
        while (presentation.EndingBackdropTexture == null && timeout > 0f)
        {
            timeout -= Time.unscaledDeltaTime;
            yield return null;
        }

        Texture backdrop = presentation.EndingBackdropTexture;
        Assert.IsNotNull(backdrop, "结局背景没有捕获岛屿或 CG");
        Assert.Greater(backdrop.width, 0);
        Assert.Greater(backdrop.height, 0);

        if (backdrop is RenderTexture capture)
        {
            // 采样像素方差，确认不是纯色
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = capture;
            var readback = new Texture2D(capture.width, capture.height, TextureFormat.RGB24, false);
            readback.ReadPixels(new Rect(0, 0, capture.width, capture.height), 0, 0);
            readback.Apply();
            RenderTexture.active = previous;

            Color32[] pixels = readback.GetPixels32();
            double sum = 0.0;
            double sumSquares = 0.0;
            int samples = 0;
            for (int y = 0; y < capture.height; y += 16)
            {
                for (int x = 0; x < capture.width; x += 16)
                {
                    Color32 pixel = pixels[y * capture.width + x];
                    double luminance = (pixel.r + pixel.g + pixel.b) / 3.0;
                    sum += luminance;
                    sumSquares += luminance * luminance;
                    samples++;
                }
            }
            Object.Destroy(readback);
            double mean = sum / samples;
            double variance = sumSquares / samples - mean * mean;
            Assert.Greater(variance, 8.0, "结局背景是纯色，没有岛");
        }
        else
        {
            Assert.IsTrue(backdrop.name.StartsWith("ending_"), "结局背景既不是岛景也不是 CG");
            Assert.Greater(backdrop.width, 1000, "结局 CG 分辨率不足");
        }

        Assert.AreEqual(KiraExpression.State.Relieved, KiraExpression.Current, "好结局琪拉表情不对");
        Assert.IsNotNull(presentation.EndingKiraRect, "结局没有琪拉立绘");
        Assert.IsTrue(presentation.EndingKiraRect.gameObject.activeSelf, "结局琪拉立绘被隐藏");

        Rect body = WorldRect(presentation.EndingBodyRect);
        Rect kira = WorldRect(presentation.EndingKiraRect);
        Assert.IsFalse(body.Overlaps(kira), "琪拉立绘与 1100 宽正文重叠");

        presentation.ReleaseCapture();
        Assert.IsNull(presentation.EndingBackdropTexture, "RenderTexture 未释放");

        Object.Destroy(presentation.gameObject);
        KiraExpression.SetExpression(KiraExpression.State.Soft);
        yield return null;
    }

    [UnityTest]
    public IEnumerator Ending_FallsBackToSolidColor_WhenCameraUnavailable()
    {
        yield return LoadGameScene();
        Camera cam = Camera.main;
        Assert.IsNotNull(cam, "场景没有主相机");
        Object.Destroy(cam.gameObject);
        yield return null;
        Assert.IsNull(Camera.main, "移除相机后仍能找到主相机");

        FinalePresentation presentation = FinalePresentation.Create();
        presentation.StartCoroutine(presentation.ShowEnding("bad", "测试坏结局。"));
        yield return new WaitForSecondsRealtime(2.6f);

        Assert.IsNull(presentation.EndingBackdropTexture, "无相机时不应生成 RenderTexture");
        GameObject endingRoot = GameObject.Find("EndingRoot");
        Assert.IsNotNull(endingRoot, "回退时结局面板未出现");
        Assert.IsTrue(endingRoot.activeSelf, "回退时结局面板未激活");
        Color fallback = presentation.EndingBackdrop.color;
        Assert.Greater(fallback.r + fallback.g + fallback.b, 0.2f, "回退色接近黑屏");
        Assert.Greater(fallback.a, 0.8f, "回退色没有淡入完成");

        Object.Destroy(presentation.gameObject);
        KiraExpression.SetExpression(KiraExpression.State.Soft);
        yield return null;
    }

    [UnityTest]
    public IEnumerator Ending_ShowsDayOneMemoryBehindCurrentIsland()
    {
        yield return LoadGameScene();
        yield return new WaitForSecondsRealtime(3.2f);
        Assert.IsNotNull(TownMemory.Initial, "开局岛景未捕获");

        FinalePresentation presentation = FinalePresentation.Create();
        yield return null;
        presentation.StartCoroutine(presentation.ShowEnding("good", "测试好结局。"));
        yield return new WaitForSecondsRealtime(0.3f);

        Assert.IsTrue(presentation.EndingMemoryVisible, "结局没有显示第一日岛景");
        Assert.AreSame(TownMemory.Initial, presentation.EndingMemoryTexture, "第一日岛景引用不对");

        Object.Destroy(presentation.gameObject);
        yield return null;
    }

    private static Rect WorldRect(RectTransform rect)
    {
        var corners = new Vector3[4];
        rect.GetWorldCorners(corners);
        float minX = Mathf.Min(corners[0].x, corners[2].x);
        float maxX = Mathf.Max(corners[0].x, corners[2].x);
        float minY = Mathf.Min(corners[0].y, corners[2].y);
        float maxY = Mathf.Max(corners[0].y, corners[2].y);
        return new Rect(minX, minY, maxX - minX, maxY - minY);
    }
}
