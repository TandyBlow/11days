// GameplayTests.cs
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

/// <summary>真实场景的冒烟测试：开局、换日、施工、作物、音频与存档状态。</summary>
public class GameplayTests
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
    public IEnumerator NewGame_StartsDayOne_WithAudio()
    {
        yield return LoadGameScene();
        Assert.AreEqual(1, GameManager.Instance.day);
        Assert.AreEqual(GameState.Normal, GameManager.Instance.CurrentState);
        Assert.IsNotNull(AudioManager.Instance, "AudioManager 未启动");
        Assert.Greater(GameManager.Instance.population, 0, "初始布局应该有住宅人口");
        yield return null;
    }

    [UnityTest]
    public IEnumerator DayTransition_AdvancesToDayTwo()
    {
        yield return LoadGameScene();
        int startDay = GameManager.Instance.day;
        GameManager.Instance.SkipCurrentDay();

        float timeout = 30f;
        while ((GameManager.Instance.day == startDay || GameManager.Instance.CurrentState == GameState.Transitioning)
               && timeout > 0f)
        {
            timeout -= Time.unscaledDeltaTime;
            yield return null;
        }
        Assert.AreEqual(startDay + 1, GameManager.Instance.day);
        Assert.AreEqual(GameState.Normal, GameManager.Instance.CurrentState);
    }

    [UnityTest]
    public IEnumerator Construction_CompletesAndStartsProduction()
    {
        yield return LoadGameScene();
        GameManager.Instance.AddMoney(5000);
        var bm = BuildManager.Instance;
        var data = bm.buildingDatabase.allBuildings.Find(b => b.name == "Resident_01");
        Assert.IsNotNull(data);

        int gx = -1, gy = -1;
        for (int y = 0; y < bm.gridHeight && gx < 0; y++)
        {
            for (int x = 0; x < bm.gridWidth && gx < 0; x++)
            {
                if (x > 6 && y > 8 && bm.GetGrid().CanBuildArea(x, y, data.width, data.height))
                {
                    gx = x;
                    gy = y;
                }
            }
        }
        Assert.GreaterOrEqual(gx, 0, "找不到空地");

        GameManager.Instance.RequestEnterBuildMode(data);
        yield return null;
        Vector3 wp = bm.GetGrid().GetWorldPosition(gx, gy);
        bm.HandleTapOnGrid(wp);
        bm.HandleTapOnGrid(wp);
        yield return null;

        BuildingInstance built = null;
        foreach (var candidate in Object.FindObjectsOfType<BuildingInstance>())
        {
            if (candidate.GetBuildingData() != null && candidate.GetBuildingData().name == "Resident_01")
            {
                if (Vector3.Distance(candidate.transform.position, wp) < 0.01f) built = candidate;
            }
        }
        Assert.IsNotNull(built, "建筑未落地");
        Assert.IsTrue(built.IsUnderConstruction, "新建筑应从工地开始");
        Assert.AreEqual(0, built.ConstructionStage);
        // 没盖完的住宅不应增加人口（否则会提前加速商店、也提前增加怪物）
        int popWhileBuilding = GameManager.Instance.population;

        int stage = built.ConstructionStage;
        built.HandleInteraction();
        Assert.AreEqual(stage + 1, built.ConstructionStage, "点击应推进施工");

        // 原始设计只能点击推进，等待不会自动施工
        Time.timeScale = 20f;
        yield return new WaitForSeconds(16f);
        Time.timeScale = 1f;
        Assert.AreEqual(stage + 1, built.ConstructionStage, "等待不应自动推进施工");

        int guard = 0;
        while (built.IsUnderConstruction && guard++ < 10)
        {
            built.HandleInteraction();
            yield return null;
        }
        Assert.IsFalse(built.IsUnderConstruction, "点击应能完成施工");
        Assert.AreEqual(popWhileBuilding + 5, GameManager.Instance.population, "完工后人口应增加 5");
    }

    [UnityTest]
    public IEnumerator Crop_PlantGrowHarvest()
    {
        yield return LoadGameScene();
        BuildingInstance farm = null;
        foreach (var b in Object.FindObjectsOfType<BuildingInstance>())
        {
            if (b.GetBuildingData() != null && b.GetBuildingData().buildingType == BuildingType.Farmland)
            {
                farm = b;
                break;
            }
        }
        Assert.IsNotNull(farm);
        int goodsBefore = GameManager.Instance.goods;

        farm.PlantCrop(2); // 南瓜
        Assert.AreEqual(BuildingInstance.BuildingState.waiting, farm.CurrentState);
        Assert.AreEqual("南瓜", farm.CropName);

        var timerField = typeof(BuildingInstance).GetField("timer", BindingFlags.NonPublic | BindingFlags.Instance);
        Assert.IsNotNull(timerField);
        timerField.SetValue(farm, 0.05f);
        yield return new WaitForSeconds(0.3f);

        Assert.AreEqual(BuildingInstance.BuildingState.rewardsRequired, farm.CurrentState, "作物应成熟");
        farm.HandleInteraction();
        Assert.AreEqual(goodsBefore + CropTable.Get(2).Goods, GameManager.Instance.goods, "收获数量不对");
        Assert.AreEqual(BuildingInstance.BuildingState.plantsRequired, farm.CurrentState, "收获后应回到闲置等待手动种植");
        farm.PlantCrop(2);
        Assert.AreEqual(BuildingInstance.BuildingState.waiting, farm.CurrentState, "手动种植应开始生长");
    }

    [UnityTest]
    public IEnumerator NewGamePlus_TrueBuildingBecomesTower()
    {
        yield return LoadGameScene();
        var gm = GameManager.Instance;
        var ngProp = typeof(GameManager).GetProperty("isNewGamePlus");
        ngProp.GetSetMethod(true).Invoke(gm, new object[] { true });
        gm.AddMoney(20000);
        UnlockManager.Instance.CheckForUnlocks(9);

        var trueData = UnlockManager.Instance.GetUnlockedTrueBuildingsForCategory(BuildingType.Residential).FirstOrDefault();
        Assert.IsNotNull(trueData, "二周目应生成真建筑");
        Assert.AreEqual(TowerRole.Protect, trueData.towerRole, "真住宅第十日应提供护盾光环");

        var trueShop = UnlockManager.Instance.GetUnlockedTrueBuildingsForCategory(BuildingType.Commercial).FirstOrDefault();
        Assert.IsNotNull(trueShop, "二周目应生成真商铺");
        Assert.AreEqual(TowerRole.Support, trueShop.towerRole, "真商铺第十日应提供强化光环");

        var bm = BuildManager.Instance;
        BuildingData original = bm.buildingDatabase.allBuildings
            .Find(b => b != null && b.name + UnlockManager.TrueVersionSuffix == trueData.name);
        Assert.IsNotNull(original, "找不到真建筑对应的原建筑");
        Assert.AreEqual(Mathf.RoundToInt(original.cost * 1.25f), trueData.cost,
            "真建筑应有 25% 的防御溢价");
        var grid = bm.GetGrid();
        int x = -1, y = -1;
        for (int yy = 20; yy < 100 && x < 0; yy++)
        {
            for (int xx = 20; xx < 80 && x < 0; xx++)
            {
                if (grid.CanBuildArea(xx, yy, trueData.width, trueData.height)) { x = xx; y = yy; }
            }
        }
        Assert.GreaterOrEqual(x, 0, "找不到空地放置真建筑");

        Vector3 position = grid.GetWorldPosition(x, y);
        gm.RequestEnterBuildMode(trueData);
        // 进建造模式会自动把虚影放到光标下；先清掉，否则光标格与本例目标格重叠时，
        // 第一次点击会确认那个虚影，落点跑到别处（测试对鼠标位置敏感）
        typeof(BuildManager).GetMethod("DestroyPreview", BindingFlags.NonPublic | BindingFlags.Instance)
            .Invoke(bm, null);
        bm.HandleTapOnGrid(position);
        bm.HandleTapOnGrid(position);
        yield return null;

        BuildingInstance placed = null;
        foreach (var instance in Object.FindObjectsOfType<BuildingInstance>())
        {
            if (instance.GetBuildingData() != null && instance.GetBuildingData().isTrueVersion
                && Vector3.Distance(instance.transform.position, position) < 0.01f)
            {
                placed = instance;
            }
        }
        Assert.IsNotNull(placed, "真建筑未落地");
        bm.CompleteAllConstruction();
        yield return null;

        Time.timeScale = 4f;
        gm.JumpToFinale();
        float timeout = 25f;
        while (timeout > 0f)
        {
            timeout -= Time.unscaledDeltaTime;
            if (FinaleManager.Instance != null && FinaleManager.Instance.activeBuildings.Count > 0) break;
            yield return null;
        }
        Time.timeScale = 1f;

        Assert.IsNotNull(placed, "真建筑在终局前被销毁");
        Assert.IsNotNull(placed.GetComponent<TowerAI>(), "二周目真建筑应在第十日变成炮塔");
        yield return null;
    }

    [UnityTest]
    public IEnumerator HighPopulation_UnpreparedTown_ReachesBadEnding()
    {
        yield return LoadGameScene();
        var gm = GameManager.Instance;
        // 初始装饰树在终局会变塔，先移除
        foreach (var instance in Object.FindObjectsOfType<BuildingInstance>())
        {
            var data = instance.GetBuildingData();
            if (data != null && data.buildingType == BuildingType.Decoration && !data.doesNotBecomeTower)
                Object.Destroy(instance.gameObject);
        }
        yield return null;
        gm.population = 100; // 高人口且不补装饰，按设计应被怪物推平

        Time.timeScale = 4f;
        gm.JumpToFinale();

        GameObject endingRoot = null;
        // 实测约 158 游戏秒；按游戏时间等待，避免编辑器掉帧/失焦拉长墙钟
        float gameBudget = 240f;
        float realCap = 180f;
        float wallStart = Time.realtimeSinceStartup;
        float realWatch = 0f;
        float gameWatch = 0f;
        int startFrame = Time.frameCount;
        // wall-clock cap: unscaledDeltaTime can stay 0 when the editor is paused/unfocused
        while (gameBudget > 0f && Time.realtimeSinceStartup - wallStart < realCap)
        {
            gameBudget -= Time.deltaTime;
            realWatch += Time.unscaledDeltaTime;
            gameWatch += Time.deltaTime;
            endingRoot = GameObject.Find("EndingRoot");
            if (endingRoot != null && endingRoot.activeSelf) break;
            yield return null;
        }
        int frames = Time.frameCount - startFrame;
        FinaleManager fm = FinaleManager.Instance;
        string metrics = $"[HighPop] real={realWatch:0.00}s game={gameWatch:0.00}s frames={frames} " +
                  $"avgFps={(realWatch > 0f ? frames / realWatch : 0f):0.0} " +
                  $"gamePerReal={(realWatch > 0f ? gameWatch / realWatch : 0f):0.00} " +
                  $"maxDt={Time.maximumDeltaTime:0.00} focused={Application.isFocused} " +
                  $"buildings={(fm != null ? fm.activeBuildings.Count : -1)} " +
                  $"monsters={(fm != null ? fm.activeMonsters.Count : -1)} " +
                  $"ending={(endingRoot != null)}";
        Debug.Log(metrics);
        try
        {
            System.IO.File.WriteAllText(
                System.IO.Path.Combine(Application.dataPath, "..", "Library", "HighPop-last.txt"), metrics);
        }
        catch (System.Exception e) { Debug.LogWarning("HighPop log write failed: " + e.Message); }
        Time.timeScale = 1f;

        Assert.IsNotNull(endingRoot, "结局面板未出现");
        var title = GameObject.Find("EndTitle")?.GetComponent<TMPro.TextMeshProUGUI>();
        Assert.IsNotNull(title, "找不到结局标题");
        Assert.AreEqual("坏结局", title.text, "高人口且无防御应进入坏结局");
        yield return null;
    }

    [UnityTest]
    public IEnumerator NewGamePlus_HeartPath_ReachesTrueEnding()
    {
        yield return LoadGameScene();
        var gm = GameManager.Instance;

        var ngProp = typeof(GameManager).GetProperty("isNewGamePlus");
        Assert.IsNotNull(ngProp);
        ngProp.GetSetMethod(true).Invoke(gm, new object[] { true });

        gm.day = 9;
        gm.AddMoney(20000);
        UnlockManager.Instance.CheckForUnlocks(9);

        var heart = BuildManager.Instance.buildingDatabase.allBuildings.Find(b => b.isSpecialReplacement);
        Assert.IsNotNull(heart, "找不到海洋之心数据");
        BuildManager.Instance.TrySpecialReplacement(heart);
        yield return null;
        Assert.IsTrue(gm.isNewGamePlus);

        Time.timeScale = 4f;
        gm.JumpToFinale();

        GameObject endingRoot = null;
        float timeout = 70f;
        while (timeout > 0f)
        {
            timeout -= Time.unscaledDeltaTime;

            // 自动测试用高净化率保证稳定走到“净化出居民”的分支；正式数值仍由场景决定
            var aura = Object.FindObjectOfType<PurificationAura>();
            if (aura != null)
            {
                aura.radius = 100f;
                aura.purificationRate = 100f;
            }

            endingRoot = GameObject.Find("EndingRoot");
            if (endingRoot != null && endingRoot.activeSelf) break;
            yield return null;
        }
        Time.timeScale = 1f;

        Assert.IsNotNull(endingRoot, "结局面板未出现");
        Assert.IsTrue(endingRoot.activeSelf, "结局面板未激活");

        var title = GameObject.Find("EndTitle")?.GetComponent<TMPro.TextMeshProUGUI>();
        Assert.IsNotNull(title, "找不到结局标题");
        Assert.AreEqual("真结局", title.text, "海洋之心 + 居民存活应进入真结局");
        Assert.IsFalse(SaveManager.HasCompletionFlag(), "真结局应清除通关标记");
        yield return null;
    }

    [UnityTest]
    public IEnumerator Day3_RentRequiresManualClick()
    {
        yield return LoadGameScene();
        int originalDay = GameManager.Instance.day;
        GameManager.Instance.day = 3;

        BuildingInstance house = null;
        foreach (var candidate in Object.FindObjectsOfType<BuildingInstance>())
        {
            var data = candidate.GetBuildingData();
            if (data != null && data.buildingType == BuildingType.Residential && candidate.IsConnectedToRoad)
            {
                house = candidate;
                break;
            }
        }
        Assert.IsNotNull(house, "初始布局里没有连路的住宅");

        var changeState = typeof(BuildingInstance).GetMethod("ChangeState", BindingFlags.NonPublic | BindingFlags.Instance);
        Assert.IsNotNull(changeState);
        changeState.Invoke(house, new object[] { BuildingInstance.BuildingState.rewardsRequired });

        int moneyBefore = GameManager.Instance.money;
        Time.timeScale = 20f;
        yield return new WaitForSeconds(16f);
        Time.timeScale = 1f;
        Assert.AreEqual(moneyBefore, GameManager.Instance.money, "租金应等待玩家点击收取");
        Assert.AreEqual(BuildingInstance.BuildingState.rewardsRequired, house.CurrentState);

        house.HandleInteraction();
        Assert.AreEqual(moneyBefore + house.GetBuildingData().rewards, GameManager.Instance.money, "点击后应收到全额租金");
        GameManager.Instance.day = originalDay;
        yield return null;
    }

    [UnityTest]
    public IEnumerator RoadAutotile_ReflectsNeighbour()
    {
        yield return LoadGameScene();
        GameManager.Instance.AddMoney(1000);
        var bm = BuildManager.Instance;
        var grid = bm.GetGrid();
        var road = bm.buildingDatabase.allBuildings.Find(b => b.name == "Road_01");
        Assert.IsNotNull(road);

        int x = -1, y = -1;
        for (int yy = 10; yy < 90 && x < 0; yy++)
        {
            for (int xx = 10; xx < 90 && x < 0; xx++)
            {
                if (grid.CanBuildArea(xx, yy, 4, 2)) { x = xx; y = yy; }
            }
        }
        Assert.GreaterOrEqual(x, 0, "找不到可并排放下两块道路的空地");

        Vector3 leftPos = grid.GetWorldPosition(x, y);
        Vector3 rightPos = grid.GetWorldPosition(x + 2, y);
        foreach (Vector3 pos in new[] { leftPos, rightPos })
        {
            GameManager.Instance.RequestEnterBuildMode(road);
            bm.HandleTapOnGrid(pos);
            bm.HandleTapOnGrid(pos);
        }
        yield return null;

        BuildingInstance left = null, right = null;
        foreach (var instance in Object.FindObjectsOfType<BuildingInstance>())
        {
            var data = instance.GetBuildingData();
            if (data == null || data.name != "Road_01") continue;
            if (Vector3.Distance(instance.transform.position, leftPos) < 0.01f) left = instance;
            if (Vector3.Distance(instance.transform.position, rightPos) < 0.01f) right = instance;
        }
        Assert.IsNotNull(left, "左侧道路未落地");
        Assert.IsNotNull(right, "右侧道路未落地");
        Assert.AreEqual("road_01", left.GetComponent<SpriteRenderer>().sprite.name, "左侧道路应只有 +x 邻接");
        Assert.AreEqual("road_04", right.GetComponent<SpriteRenderer>().sprite.name, "右侧道路应只有 -x 邻接");
        yield return null;
    }

    [UnityTest]
    public IEnumerator RoadPlacement_StaysInBuildModeForChaining()
    {
        yield return LoadGameScene();
        GameManager.Instance.AddMoney(1000);
        var bm = BuildManager.Instance;
        var grid = bm.GetGrid();
        var road = bm.buildingDatabase.allBuildings.Find(b => b.name == "Road_01");
        Assert.IsNotNull(road);

        int x = -1, y = -1;
        for (int yy = 10; yy < 80 && x < 0; yy++)
        {
            for (int xx = 10; xx < 80 && x < 0; xx++)
            {
                if (grid.CanBuildArea(xx, yy, 6, 2)) { x = xx; y = yy; }
            }
        }
        Assert.GreaterOrEqual(x, 0, "找不到连续铺路的空地");

        GameManager.Instance.RequestEnterBuildMode(road);
        bm.HandleTapOnGrid(grid.GetWorldPosition(x, y));
        bm.HandleTapOnGrid(grid.GetWorldPosition(x, y));
        Assert.AreEqual(GameState.Building, GameManager.Instance.CurrentState, "铺路后应留在建造模式");

        bm.HandleTapOnGrid(grid.GetWorldPosition(x + 2, y));
        bm.HandleTapOnGrid(grid.GetWorldPosition(x + 2, y));
        yield return null;

        int roads = 0;
        foreach (var instance in Object.FindObjectsOfType<BuildingInstance>())
        {
            var data = instance.GetBuildingData();
            if (data != null && data.name == "Road_01") roads++;
        }
        Assert.GreaterOrEqual(roads, 2, "连续铺路应放下第二块道路");
        GameManager.Instance.RequestEnterNormalMode();
    }

    [UnityTest]
    public IEnumerator SaveState_KeepsCropAndConstruction()
    {
        yield return LoadGameScene();
        var bm = BuildManager.Instance;
        var data = bm.buildingDatabase.allBuildings.Find(b => b.name == "Commercial_01");
        Assert.IsNotNull(data);

        GameObject go = Object.Instantiate(data.prefab);
        var instance = go.GetComponent<BuildingInstance>();
        Assert.IsNotNull(instance);
        instance.Initialize(data);
        instance.RestoreState(new BuildingSaveData
        {
            buildingName = data.name,
            gridX = 1,
            gridY = 1,
            currentState = BuildingInstance.BuildingState.waiting,
            timer = 12f,
            stockCounter = 3,
            cropType = 2,
            constructionStage = 1,
        });
        Assert.IsTrue(instance.IsUnderConstruction, "施工阶段未恢复");
        Assert.AreEqual(1, instance.ConstructionStage);
        yield return new WaitForSeconds(0.3f);
        Assert.AreEqual(1, instance.ConstructionStage, "施工只能点击推进，不应自动变化");

        var saved = instance.GetSaveData(1, 1);
        Assert.AreEqual(2, saved.cropType);
        Assert.AreEqual(1, saved.constructionStage);
        Assert.AreEqual(3, saved.stockCounter);
        Object.Destroy(go);
        yield return null;
    }

    // ---------------------------------------------------------------- E1

    [UnityTest]
    public IEnumerator Commercial_RequiresManualCheckoutAfterSelling()
    {
        yield return LoadGameScene();
        BuildingInstance shop = null;
        yield return BuildConnectedCommercial(b => shop = b);

        GameManager.Instance.goods = shop.GetBuildingData().goodsNeeded;
        ForceState(shop, BuildingInstance.BuildingState.goodsRequired);
        shop.HandleInteraction();
        Assert.AreEqual(BuildingInstance.BuildingState.waiting, shop.CurrentState, "补货后应开始营业");
        GameManager.Instance.population = 10000;
        GameManager.Instance.goods = GameManager.Instance.population + 100;
        Assert.Greater(EconomyMath.LocalCustomers(shop), 0.5f, "商铺没有道路连通的本地顾客");

        int moneyBefore = GameManager.Instance.money;
        Time.timeScale = 20f;
        yield return new WaitForSeconds(40f);
        Time.timeScale = 1f;

        Assert.AreEqual(moneyBefore, GameManager.Instance.money, "卖空后应等玩家点击结账");
        Assert.AreEqual(BuildingInstance.BuildingState.rewardsRequired, shop.CurrentState, "卖空后应进入结账状态");

        shop.HandleInteraction();
        Assert.AreEqual(moneyBefore + shop.GetBuildingData().rewards, GameManager.Instance.money, "点击结账应入账");
        Assert.AreEqual(BuildingInstance.BuildingState.goodsRequired, shop.CurrentState, "结账后应等待补货");
    }

    [UnityTest]
    public IEnumerator Farm_HarvestReturnsToIdleForManualReplant()
    {
        yield return LoadGameScene();
        BuildingInstance farm = FindFarm();
        Assert.IsNotNull(farm, "初始布局没有农田");

        farm.PlantCrop(2); // 南瓜
        var timerField = typeof(BuildingInstance).GetField("timer", BindingFlags.NonPublic | BindingFlags.Instance);
        Assert.IsNotNull(timerField);
        timerField.SetValue(farm, 0.05f);
        yield return new WaitForSeconds(0.3f);
        Assert.AreEqual(BuildingInstance.BuildingState.rewardsRequired, farm.CurrentState, "作物应成熟");

        int goodsBefore = GameManager.Instance.goods;
        farm.HandleInteraction();

        Assert.AreEqual(goodsBefore + CropTable.Get(2).Goods, GameManager.Instance.goods, "收获数量不对");
        Assert.AreEqual(BuildingInstance.BuildingState.plantsRequired, farm.CurrentState, "收获后应回到闲置，等待手动选种");
        Assert.AreEqual("南瓜", farm.CropName, "闲置时仍记住上一作物");
        farm.PlantCrop(2);
        Assert.AreEqual(BuildingInstance.BuildingState.waiting, farm.CurrentState, "重新种植应进入生长");
        Assert.AreEqual(CropTable.Get(2).Seconds, farm.StateTimer, 0.01f, "种植后应重置生长计时");
        yield return null;
    }

    // ---------------------------------------------------------------- F1

    [UnityTest]
    public IEnumerator Finale_NoEconomyBubbles()
    {
        yield return LoadGameScene();
        BuildingInstance shop = null;
        yield return BuildConnectedCommercial(b => shop = b);
        ForceState(shop, BuildingInstance.BuildingState.goodsRequired);
        yield return null;
        Assert.IsTrue(shop.InteractionBubbleActive, "进入终局前商铺应显示补货气泡");

        Time.timeScale = 20f;
        GameManager.Instance.JumpToFinale();

        float timeout = 15f;
        while (GameManager.Instance.CurrentState != GameState.Finale && timeout > 0f)
        {
            timeout -= Time.unscaledDeltaTime;
            yield return null;
        }
        Assert.AreEqual(GameState.Finale, GameManager.Instance.CurrentState, "未进入第十日");

        // 等淡入与 InitializeBuildings/HideEconomyResidue 跑完
        yield return new WaitForSecondsRealtime(1.5f);

        foreach (BuildingInstance instance in Object.FindObjectsOfType<BuildingInstance>())
        {
            Assert.IsFalse(instance.InteractionBubbleActive, "终局仍有气泡: " + instance.name);
        }
        Assert.IsFalse(UIManager.Instance.InGameUIParent.gameObject.activeSelf, "终局 HUD 未隐藏");

        ForceState(shop, BuildingInstance.BuildingState.waiting);
        BuildingInstance.BuildingState stateBefore = shop.CurrentState;
        yield return new WaitForSeconds(5f); // 20x 下为 5 个游戏秒
        Assert.AreEqual(stateBefore, shop.CurrentState, "终局经济状态不应推进");
        foreach (BuildingInstance instance in Object.FindObjectsOfType<BuildingInstance>())
        {
            Assert.IsFalse(instance.InteractionBubbleActive, "终局后仍有气泡: " + instance.name);
        }
    }

    // ---------------------------------------------------------------- F2

    [UnityTest]
    public IEnumerator Finale_WaveText_IsReadableWithBacking()
    {
        yield return LoadGameScene();
        FinalePresentation presentation = FinalePresentation.Create();
        yield return null;

        presentation.ShowNextWaveHint(2, 15);
        yield return null;
        Assert.GreaterOrEqual(presentation.WaveSubText.alpha, 0.85f, "下一波提示太淡");
        Assert.IsTrue(presentation.WaveSubBacking.gameObject.activeSelf, "下一波提示缺少底衬");
        Assert.Greater(presentation.WaveSubBacking.color.a, 0.2f, "底衬看不见");

        presentation.ShowWaveBanner(1, 3, 20);
        yield return new WaitForSecondsRealtime(0.7f);
        Assert.GreaterOrEqual(presentation.WaveTitleText.alpha, 0.85f, "波次标题太淡");
        Assert.GreaterOrEqual(presentation.WaveSubText.alpha, 0.85f, "波次副行太淡");
        Assert.IsTrue(presentation.WaveTitleBacking.gameObject.activeSelf, "波次标题缺少底衬");

        presentation.ShowSubtitle("琪拉：测试字幕", 1f);
        yield return new WaitForSecondsRealtime(0.45f);
        Assert.GreaterOrEqual(presentation.SubtitleText.alpha, 0.85f, "字幕太淡");
        Assert.AreEqual("测试字幕", presentation.SubtitleText.text, "字幕不应再重复说话人");
        Assert.IsTrue(presentation.SubtitleBacking.gameObject.activeSelf, "字幕缺少底衬");
        Assert.Greater(presentation.KiraNameTag.alpha, 0.5f, "琪拉名字牌未出现");

        Object.Destroy(presentation.gameObject);
        yield return null;
    }

    // ---------------------------------------------------------------- K1

    [UnityTest]
    public IEnumerator Kira_R3Portrait_SizeSpriteAndScaleUnchanged()
    {
        yield return LoadGameScene();
        KiraController kira = KiraController.Instance;
        Assert.IsNotNull(kira);
        Assert.IsNotNull(kira.NormalKiraVisual);
        Assert.IsNotNull(kira.SuggestionKiraVisual);

        var normalRect = (RectTransform)kira.NormalKiraVisual.transform;
        var suggestionRect = (RectTransform)kira.SuggestionKiraVisual.transform;
        Assert.AreEqual(649f, normalRect.sizeDelta.x, 0.01f);
        Assert.AreEqual(1009f, normalRect.sizeDelta.y, 0.01f);
        Assert.AreEqual(649f, suggestionRect.sizeDelta.x, 0.01f);
        Assert.AreEqual(1009f, suggestionRect.sizeDelta.y, 0.01f);
        Assert.AreEqual("Kira_01_final", kira.PortraitSprite.name);
        Assert.AreEqual("Kira_02_final", kira.SuggestionSprite.name);
        // Round 30：常态 0.56，对话时 KiraIdle 自动过渡到 0.75
        Assert.AreEqual(0.56f, KiraIdle.LayoutScale, 0.02f);
        Assert.IsNotNull(normalRect.GetComponent<KiraExpression>(), "普通立绘缺少表情层");
        Assert.IsNotNull(suggestionRect.GetComponent<KiraExpression>(), "举牌立绘缺少表情层");
    }

    [UnityTest]
    public IEnumerator Kira_ForceBlink_EyelidMovesAndReturns()
    {
        yield return LoadGameScene();
        var kira = KiraController.Instance;
        Assert.IsNotNull(kira);
        kira.ForceBlink(); // 两张立绘一起闪，晨间换牌时也测得到
        yield return null;

        var visual = kira.NormalKiraVisual.activeInHierarchy ? kira.NormalKiraVisual : kira.SuggestionKiraVisual;
        var expression = visual.GetComponent<KiraExpression>();
        Assert.IsNotNull(expression);
        Assert.IsTrue(visual.activeInHierarchy, "应检查当前可见的琪拉");
        Assert.Greater(expression.BlinkAmount, 0.5f, "强制眨眼后眼睑应闭合");

        yield return new WaitForSecondsRealtime(0.3f);
        visual = kira.NormalKiraVisual.activeInHierarchy ? kira.NormalKiraVisual : kira.SuggestionKiraVisual;
        expression = visual.GetComponent<KiraExpression>();
        Assert.Less(expression.BlinkAmount, 0.1f, "眨眼应在 0.3 秒内恢复");
    }

    [UnityTest]
    public IEnumerator Kira_TurnedAway_MirrorsWithoutMovingFootprint()
    {
        yield return LoadGameScene();
        var rect = (RectTransform)KiraController.Instance.NormalKiraVisual.transform;

        KiraIdle.Freeze = true;
        yield return null;

        var before = new Vector3[4];
        rect.GetWorldCorners(before);
        float centerBefore = (Mathf.Min(before[0].x, before[3].x) + Mathf.Max(before[0].x, before[3].x)) * 0.5f;
        float widthBefore = Mathf.Abs(before[3].x - before[0].x);

        KiraExpression.SetExpression(KiraExpression.State.TurnedAway);
        yield return null;

        var after = new Vector3[4];
        rect.GetWorldCorners(after);
        float minAfter = Mathf.Min(after[0].x, after[3].x);
        float maxAfter = Mathf.Max(after[0].x, after[3].x);
        Assert.Less(rect.localScale.x, 0f, "TurnedAway 应镜像立绘");
        Assert.AreEqual(centerBefore, (minAfter + maxAfter) * 0.5f, 1f, "镜像后脚底中心不应移动");
        Assert.AreEqual(widthBefore, maxAfter - minAfter, 1f, "镜像后宽度不应变化");

        KiraExpression.SetExpression(KiraExpression.State.Soft);
        KiraIdle.Freeze = false;
        yield return null;
    }

    [UnityTest]
    public IEnumerator Kira_TurnedAway_DoesNotMirrorSuggestionNote()
    {
        yield return LoadGameScene();
        var suggestion = KiraController.Instance.SuggestionKiraVisual;

        KiraExpression.SetExpression(KiraExpression.State.TurnedAway);
        yield return null;

        Assert.Greater(suggestion.transform.localScale.x, 0f, "举牌立绘不应镜像，否则便签文字会反");
        KiraExpression.SetExpression(KiraExpression.State.Soft);
        yield return null;
    }

    // ---------------------------------------------------------------- helpers

    private static BuildingInstance FindFarm()
    {
        foreach (BuildingInstance candidate in Object.FindObjectsOfType<BuildingInstance>())
        {
            BuildingData data = candidate.GetBuildingData();
            if (data != null && data.buildingType == BuildingType.Farmland) return candidate;
        }
        return null;
    }

    private static void ForceState(BuildingInstance building, BuildingInstance.BuildingState state)
    {
        var changeState = typeof(BuildingInstance).GetMethod("ChangeState",
            BindingFlags.NonPublic | BindingFlags.Instance);
        Assert.IsNotNull(changeState);
        changeState.Invoke(building, new object[] { state });
    }

    private static bool HasRoadNeighbor(GridSystem grid, int x, int y, int w, int h)
    {
        return grid.GetNeighborsOfArea(x, y, w, h).Any(p =>
        {
            BuildingData data = p != null ? p.GetBuildingData() : null;
            return data != null && data.buildingType == BuildingType.Road;
        });
    }

    private IEnumerator BuildConnectedCommercial(System.Action<BuildingInstance> onBuilt)
    {
        GameManager.Instance.AddMoney(1000);
        BuildManager bm = BuildManager.Instance;
        GridSystem grid = bm.GetGrid();
        BuildingData shopData = bm.buildingDatabase.allBuildings.Find(b => b.name == "Commercial_01");
        Assert.IsNotNull(shopData);

        // 选离初始住宅最近的空地，且直接挨着已有道路，保证本地客流能到
        int x = -1, y = -1;
        long bestDistance = long.MaxValue;
        for (int yy = 6; yy < grid.height - 6; yy++)
        {
            for (int xx = 6; xx < grid.width - 6; xx++)
            {
                if (!grid.CanBuildArea(xx, yy, 4, 4)) continue;
                if (!HasRoadNeighbor(grid, xx, yy, 4, 4)) continue;
                long dx = xx - 16, dy = yy - 50;
                long distance = dx * dx + dy * dy;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    x = xx; y = yy;
                }
            }
        }
        Assert.GreaterOrEqual(x, 0, "找不到挨着道路的商铺空地");
        Vector3 shopPos = grid.GetWorldPosition(x, y);

        GameManager.Instance.RequestEnterBuildMode(shopData);
        bm.HandleTapOnGrid(shopPos);
        bm.HandleTapOnGrid(shopPos);
        yield return null;

        BuildingInstance shop = null;
        foreach (BuildingInstance instance in Object.FindObjectsOfType<BuildingInstance>())
        {
            BuildingData data = instance.GetBuildingData();
            if (data != null && data.name == "Commercial_01"
                && Vector3.Distance(instance.transform.position, shopPos) < 0.01f)
            {
                shop = instance;
            }
        }
        Assert.IsNotNull(shop, "商铺未落地");
        shop.ApplyConstructionStage(-1);
        yield return null;
        Assert.IsTrue(shop.IsConnectedToRoad, "商铺未连接道路");
        onBuilt?.Invoke(shop);
    }
}
