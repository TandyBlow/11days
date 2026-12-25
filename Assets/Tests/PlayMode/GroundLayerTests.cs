// GroundLayerTests.cs
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

/// <summary>门前泥地土台与运行时草簇：生成、避让、随建筑销毁。</summary>
public class GroundLayerTests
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

    private static BuildingInstance FindResidential()
    {
        return Object.FindObjectsOfType<BuildingInstance>()
            .FirstOrDefault(b => b.isActiveAndEnabled && b.GetBuildingData() != null
                && b.GetBuildingData().buildingType == BuildingType.Residential);
    }

    [UnityTest]
    public IEnumerator DoorstepPath_ConnectsConnectedHouseToRoad()
    {
        yield return LoadGameScene();
        yield return new WaitForSecondsRealtime(2.5f);
        BuildingInstance house = Object.FindObjectsOfType<BuildingInstance>()
            .FirstOrDefault(b => b.isActiveAndEnabled && b.GetBuildingData() != null
                && b.GetBuildingData().buildingType == BuildingType.Residential && b.IsConnectedToRoad);
        Assert.IsNotNull(house, "初始布局没有连路的住宅");
        if (IslandStyleR52.Available)
        {
            Assert.IsNull(house.transform.Find("DoorstepPath"), "R52 岛面已停用旧门前小径");
            Assert.IsNull(Object.FindObjectOfType<DoorstepPaths>(), "R52 岛面不应生成 DoorstepPaths");
            Assert.IsNotNull(Object.FindObjectOfType<IslandStyleR52>(), "R52 岛面样式对象缺失");
            Assert.IsTrue(Object.FindObjectsOfType<SpriteRenderer>().Any(s => s.sprite != null && s.sprite.name == "island_r52_plate"),
                "R52 岛面板缺失");
            yield break;
        }
        Transform path = house.transform.Find("DoorstepPath");
        Assert.IsNotNull(path, "连路住宅没有门前小径");
        Assert.IsTrue(path.gameObject.activeSelf, "门前小径被隐藏");
        var sr = path.GetComponent<SpriteRenderer>();
        var bsr = house.GetComponent<SpriteRenderer>();
        Assert.IsNotNull(sr);
        Assert.Less(sr.sortingOrder, bsr.sortingOrder, "小径应在建筑下面");
    }

    [UnityTest]
    public IEnumerator GroundLayers_ResidenceHasEntranceApron()
    {
        yield return LoadGameScene();
        BuildingInstance house = FindResidential();
        Assert.IsNotNull(house, "初始布局没有住宅");
        if (IslandStyleR52.Available)
        {
            Assert.IsNull(house.transform.Find("EntranceApron"), "R52 岛面不应生成入口土台");
            Assert.IsNull(house.GetComponent<GroundShadow>(), "R52 岛面住宅不应挂 GroundShadow");
            Assert.IsNull(Object.FindObjectOfType<GroundShadow>(), "R52 岛面不应生成 GroundShadow");
            yield break;
        }
        Transform apron = house.transform.Find("EntranceApron");
        Assert.IsNotNull(apron, "住宅缺少门前土台");
        var sr = apron.GetComponent<SpriteRenderer>();
        Assert.IsNotNull(sr);
        Assert.GreaterOrEqual(sr.color.a, 0.8f, "门前土台盖不住草叶");
        var buildingSr = house.GetComponent<SpriteRenderer>();
        Assert.Less(sr.sortingOrder, buildingSr.sortingOrder, "土台应在建筑下面");
        yield return null;
    }

    [UnityTest]
    public IEnumerator GroundLayers_CoverOnlyOnFreeCells_AndAvoidsAprons()
    {
        yield return LoadGameScene();
        yield return new WaitForSecondsRealtime(2f);
        GroundCover cover = Object.FindObjectOfType<GroundCover>();
        Assert.IsNotNull(cover, "没有 GroundCover");
        int tufts = 0;
        GridSystem grid = BuildManager.Instance.GetGrid();
        var buildings = Object.FindObjectsOfType<BuildingInstance>()
            .Where(b => b.isActiveAndEnabled && b.GetBuildingData() != null).ToArray();
        foreach (Transform child in cover.transform)
        {
            if (child.name != "Tuft") continue;
            tufts++;
            grid.GetXY(child.position, out int x, out int y);
            Assert.IsTrue(grid.CanBuildArea(x, y, 1, 1), $"草簇长在已占用的格子 ({x},{y})");
            Assert.IsFalse(InApron(child.position, buildings), "草簇长在建筑入口土台上");
        }
        Assert.Greater(tufts, 20, "运行时草簇太少");
        yield return null;
    }

    [UnityTest]
    public IEnumerator GroundLayers_ApronFollowsDemolishAndBuild()
    {
        yield return LoadGameScene();
        BuildingInstance house = FindResidential();
        Assert.IsNotNull(house);

        var builder = BuildManager.Instance;
        builder.EnterDemolishMode();
        builder.HandleTapInDemolishMode(house.transform.position, house);
        builder.HandleTapInDemolishMode(house.transform.position, house);
        builder.ExitDemolishMode();
        yield return null;
        Assert.IsTrue(house == null, "住宅没有被拆除");

        // 原位重建一栋，土台应随实例生成
        GameManager.Instance.AddMoney(5000);
        BuildingData data = builder.buildingDatabase.allBuildings
            .First(d => d.name == "Resident_01");
        GameManager.Instance.RequestEnterBuildMode(data);
        float wait = 2f;
        while (GameManager.Instance.CurrentState != GameState.Building && wait > 0f)
        {
            wait -= Time.unscaledDeltaTime;
            yield return null;
        }
        Vector3 spot = FindFreeSpot(builder, data, out bool found);
        Assert.IsTrue(found, "找不到可建位置");
        typeof(BuildManager).GetMethod("PlaceBuilding", BindingFlags.NonPublic | BindingFlags.Instance)
            .Invoke(builder, new object[] { (int)spot.x, (int)spot.y });
        yield return null;
        yield return null;
        BuildingInstance built = Object.FindObjectsOfType<BuildingInstance>()
            .FirstOrDefault(b => b.isActiveAndEnabled && b.GetBuildingData() == data);
        Assert.IsNotNull(built, "新住宅没有落地");
        if (IslandStyleR52.Available)
        {
            Assert.IsNull(built.transform.Find("EntranceApron"), "R52 岛面重建住宅不应生成入口土台");
            Assert.IsNull(built.GetComponent<GroundShadow>(), "R52 岛面重建住宅不应挂 GroundShadow");
            yield break;
        }
        Assert.IsNotNull(built.transform.Find("EntranceApron"), "新住宅没有门前土台");
        yield return null;
    }

    private static Vector3 FindFreeSpot(BuildManager builder, BuildingData data, out bool found)
    {
        GridSystem grid = builder.GetGrid();
        for (int y = 0; y < builder.gridHeight; y++)
        for (int x = 0; x < builder.gridWidth; x++)
        {
            if (!grid.CanBuildArea(x, y, data.width, data.height)) continue;
            found = true;
            return new Vector3(x, y, 0f);
        }
        found = false;
        return Vector3.zero;
    }

    private static bool InApron(Vector3 p, BuildingInstance[] buildings)
    {
        foreach (BuildingInstance b in buildings)
        {
            BuildingData data = b.GetBuildingData();
            if (data == null) continue;
            if (data.buildingType != BuildingType.Residential && data.buildingType != BuildingType.Commercial) continue;
            var sr = b.GetComponent<SpriteRenderer>();
            float w = sr != null ? sr.bounds.size.x : 1.1f;
            float dx = (p.x - b.transform.position.x) / (0.44f * w);
            float dy = (p.y - (b.transform.position.y - 0.04f * w)) / (0.22f * w);
            if (dx * dx + dy * dy < 1f) return true;
        }
        return false;
    }
}
