// TownInteractionTests.cs
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class TownInteractionTests
{
    private string caseDir;

    [OneTimeSetUp]
    public void OneTimeSetUp() => TestSaveIsolation.Enter();

    [OneTimeTearDown]
    public void OneTimeTearDown() => TestSaveIsolation.Exit();

    [SetUp]
    public void SetUp()
    {
        caseDir = TestSaveIsolation.NewCaseDir();
    }

    [TearDown]
    public void TearDown()
    {
        Time.timeScale = 1f;
        TestSaveIsolation.EndCase(caseDir);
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

    private static Vector2Int FindIsolatedCell(BuildManager bm, BuildingData data)
    {
        for (int y = 0; y < bm.gridHeight; y++)
        {
            for (int x = 0; x < bm.gridWidth; x++)
            {
                if (!bm.GetGrid().CanBuildArea(x, y, data.width, data.height)) continue;
                bool crowded = bm.GetGrid().GetAllPlacedObjects().Any(po =>
                    Mathf.Abs(po.GetOriginX() - x) < 12 && Mathf.Abs(po.GetOriginY() - y) < 12);
                if (!crowded) return new Vector2Int(x, y);
            }
        }
        return new Vector2Int(-1, -1);
    }

    private static BuildingInstance FindBuildingAt(Vector3 position, BuildingData data)
    {
        return Object.FindObjectsOfType<BuildingInstance>()
            .FirstOrDefault(b => b.GetBuildingData() == data && Vector3.Distance(b.transform.position, position) < 0.01f);
    }

    private static IEnumerator PlaceViaBuildMode(BuildManager bm, BuildingData data, Vector2Int cell)
    {
        GameManager.Instance.RequestEnterBuildMode(data);
        yield return null;
        Vector3 world = bm.GetGrid().GetWorldPosition(cell.x, cell.y);
        bm.HandleTapOnGrid(world);
        bm.HandleTapOnGrid(world);
        yield return null;
    }

    [UnityTest]
    public IEnumerator UndoRedo_RestoresPlacedBuildingAndMoney()
    {
        yield return LoadGameScene();
        BuildManager bm = BuildManager.Instance;
        GameManager gm = GameManager.Instance;
        gm.AddMoney(5000);
        BuildingData data = bm.buildingDatabase.allBuildings.Find(b => b.name == "Resident_01");
        Assert.IsNotNull(data);
        Vector2Int cell = FindIsolatedCell(bm, data);
        Assert.AreEqual(0, cell.x, "找不到空旷可建造格");
        Vector3 world = bm.GetGrid().GetWorldPosition(cell.x, cell.y);
        int moneyBefore = gm.money;
        int countBefore = Object.FindObjectsOfType<BuildingInstance>().Count(b => b.GetBuildingData() == data);

        yield return PlaceViaBuildMode(bm, data, cell);
        Assert.AreEqual(countBefore + 1, Object.FindObjectsOfType<BuildingInstance>().Count(b => b.GetBuildingData() == data), "建造后数量未增加");
        Assert.Less(gm.money, moneyBefore, "建造未扣款");
        int moneyAfterBuild = gm.money;
        Assert.IsTrue(bm.CanUndo, "建造后应可撤销");

        Assert.IsTrue(bm.Undo(), "撤销失败");
        yield return null;
        Assert.AreEqual(countBefore, Object.FindObjectsOfType<BuildingInstance>().Count(b => b.GetBuildingData() == data), "撤销后建筑未移除");
        Assert.AreEqual(moneyBefore, gm.money, "撤销后现金未恢复");
        Assert.IsTrue(bm.CanRedo, "撤销后应可重做");

        Assert.IsTrue(bm.Redo(), "重做失败");
        yield return null;
        Assert.AreEqual(countBefore + 1, Object.FindObjectsOfType<BuildingInstance>().Count(b => b.GetBuildingData() == data), "重做后建筑未恢复");
        Assert.AreEqual(moneyAfterBuild, gm.money, "重做后现金不对");
        Assert.IsNotNull(FindBuildingAt(world, data), "重做建筑位置不对");

        Assert.IsTrue(bm.Undo());
        yield return null;
    }

    [UnityTest]
    public IEnumerator PickDemolish_UndoRestores_AndMoveModeToggles()
    {
        yield return LoadGameScene();
        BuildManager bm = BuildManager.Instance;
        GameManager gm = GameManager.Instance;
        gm.AddMoney(5000);
        BuildingData data = bm.buildingDatabase.allBuildings.Find(b => b.name == "Resident_01");
        Assert.IsNotNull(data);
        Vector2Int cell = FindIsolatedCell(bm, data);
        Assert.AreEqual(0, cell.x, "找不到空旷可建造格");
        Vector3 world = bm.GetGrid().GetWorldPosition(cell.x, cell.y);
        yield return PlaceViaBuildMode(bm, data, cell);
        BuildingInstance placed = FindBuildingAt(world, data);
        Assert.IsNotNull(placed, "建筑未按预览格落点");

        Camera cam = Camera.main;
        Assert.IsNotNull(cam);
        Vector2 screen = cam.WorldToScreenPoint(world + Vector3.up * 0.02f);
        Assert.AreEqual(placed, bm.PickBuildingAtScreen(screen), "屏幕拾取未命中刚落地的建筑");
        Assert.IsNull(bm.PickBuildingAtScreen(new Vector2(2f, 2f)), "空屏幕角落不应拾取到建筑");

        Assert.IsFalse(bm.IsInMoveMode);
        bm.EnterMoveMode();
        Assert.IsTrue(bm.IsInMoveMode, "进入移动模式失败");
        bm.ExitMoveMode();
        Assert.IsFalse(bm.IsInMoveMode, "退出移动模式失败");

        bm.ToggleDemolishMode();
        Assert.IsTrue(bm.IsInDemolishMode);
        bm.HandleTapInDemolishMode(world, placed);
        Assert.IsNotNull(bm.GetGrid().GetGridObject(cell.x, cell.y)?.GetPlacedObject(), "第一次点击不应直接拆除");
        bm.HandleTapInDemolishMode(world, placed);
        yield return null;
        Assert.IsNull(bm.GetGrid().GetGridObject(cell.x, cell.y)?.GetPlacedObject(), "第二次点击应拆除建筑");
        Assert.AreEqual(placed == null, true, "建筑对象应已销毁");

        Assert.IsTrue(bm.Undo(), "拆除后撤销失败");
        yield return null;
        Assert.IsNotNull(bm.GetGrid().GetGridObject(cell.x, cell.y)?.GetPlacedObject(), "撤销未恢复被拆建筑");
        Assert.IsNotNull(FindBuildingAt(world, data), "撤销恢复的建筑不在原位");
        bm.ExitDemolishMode();
    }

    [UnityTest]
    public IEnumerator FreeBuildSaveSlot_SurvivesClearAndReloads()
    {
        yield return LoadGameScene();
        bool prevFree = FreeBuildMode.Active;
        FreeBuildMode.Active = true;
        try
        {
            BuildManager bm = BuildManager.Instance;
            GameManager gm = GameManager.Instance;
            BuildingData data = bm.buildingDatabase.allBuildings.Find(b => b.name == "Resident_01");
            Assert.IsNotNull(data);
            Vector2Int cell = FindIsolatedCell(bm, data);
            Assert.AreEqual(0, cell.x, "找不到空旷可建造格");
            Vector3 world = bm.GetGrid().GetWorldPosition(cell.x, cell.y);
            yield return PlaceViaBuildMode(bm, data, cell);
            gm.RequestEnterNormalMode();
            yield return null;
            BuildingInstance placed = FindBuildingAt(world, data);
            Assert.IsNotNull(placed, "自由建造放置失败");
            Assert.IsFalse(placed.IsUnderConstruction, "自由建造放置的住宅不应停在施工状态");
            BuildingData shop = bm.buildingDatabase.allBuildings.Find(b => b.name == "Commercial_02");
            Assert.IsNotNull(shop);
            Vector2Int cell2 = FindIsolatedCell(bm, shop);
            Assert.IsTrue(cell2.x >= 0, "找不到商铺可建造格");
            Vector3 world2 = bm.GetGrid().GetWorldPosition(cell2.x, cell2.y);
            yield return PlaceViaBuildMode(bm, shop, cell2);
            gm.RequestEnterNormalMode();
            yield return null;
            BuildingInstance shopPlaced = FindBuildingAt(world2, shop);
            Assert.IsNotNull(shopPlaced, "自由建造商铺放置失败");
            Assert.IsFalse(shopPlaced.IsUnderConstruction, "自由建造放置的商铺不应停在施工状态");

            bm.SaveLayoutNow();
            int savedCount = bm.GetPlacedBuildingsSaveData().Count;
            Assert.GreaterOrEqual(savedCount, 1);
            bm.ClearIsland();
            yield return null;
            yield return null;
            Assert.AreEqual(0, bm.GetPlacedBuildingsSaveData().Count, "清空后不应有建筑");

            bm.LoadSavedLayout();
            yield return null;
            yield return null;
            Assert.AreEqual(savedCount, bm.GetPlacedBuildingsSaveData().Count, "读取布局未恢复保存内容");
            BuildingInstance reloaded = FindBuildingAt(world, data);
            Assert.IsNotNull(reloaded, "读取布局恢复的建筑不在原位");
            Assert.IsFalse(reloaded.IsUnderConstruction, "读取自由建造布局后住宅仍是施工状态");
            BuildingInstance shopReloaded = FindBuildingAt(world2, shop);
            Assert.IsNotNull(shopReloaded, "读取布局未恢复商铺");
            Assert.IsFalse(shopReloaded.IsUnderConstruction, "读取自由建造布局后商铺仍是施工状态");
        }
        finally
        {
            FreeBuildMode.Active = prevFree;
        }
    }
}
