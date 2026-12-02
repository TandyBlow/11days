// GameplayTests.cs
using System.Collections;
using System.IO;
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

    [SetUp]
    public void SetUp()
    {
        testSaveDir = Path.Combine(Application.temporaryCachePath, "GameplayTests");
        if (Directory.Exists(testSaveDir)) Directory.Delete(testSaveDir, true);
        Directory.CreateDirectory(testSaveDir);
        SaveManager.DirectoryOverride = testSaveDir;
    }

    [TearDown]
    public void TearDown()
    {
        SaveManager.DirectoryOverride = null;
        if (Directory.Exists(testSaveDir)) Directory.Delete(testSaveDir, true);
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

        // WaitForSeconds 走的是缩放后的游戏时间，所以这里等 16 个“游戏秒”
        Time.timeScale = 20f;
        yield return new WaitForSeconds(16f);
        Time.timeScale = 1f;
        Assert.IsFalse(built.IsUnderConstruction, "施工应自动推进完成");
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
        Assert.AreEqual(BuildingInstance.BuildingState.plantsRequired, farm.CurrentState);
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

        var bm = BuildManager.Instance;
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
        gm.population = 100; // 高人口且不补装饰，按设计应被怪物推平

        Time.timeScale = 4f;
        gm.JumpToFinale();

        GameObject endingRoot = null;
        float timeout = 45f;
        while (timeout > 0f)
        {
            timeout -= Time.unscaledDeltaTime;
            endingRoot = GameObject.Find("EndingRoot");
            if (endingRoot != null && endingRoot.activeSelf) break;
            yield return null;
        }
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
    public IEnumerator Day3_RentAutoCollectsWithoutClick()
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
        // WaitForSeconds 走缩放时间：16 个游戏秒足够覆盖 12 秒的代收延迟
        yield return new WaitForSeconds(16f);
        Time.timeScale = 1f;

        Assert.Greater(GameManager.Instance.money, moneyBefore, "第 3 天起租金应自动收取");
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
        var constructionTimer = typeof(BuildingInstance).GetField("constructionTimer", BindingFlags.NonPublic | BindingFlags.Instance);
        Assert.IsNotNull(constructionTimer);
        Assert.Greater((float)constructionTimer.GetValue(instance), 0f, "读档后施工计时器应重新武装");

        var saved = instance.GetSaveData(1, 1);
        Assert.AreEqual(2, saved.cropType);
        Assert.AreEqual(1, saved.constructionStage);
        Assert.AreEqual(3, saved.stockCounter);
        Object.Destroy(go);
        yield return null;
    }
}
