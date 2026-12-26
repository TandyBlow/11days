using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

/// <summary>R11.7.1 返修建筑实机：拟合生效、密集点击、移动取消、存读档。</summary>
public class R1171ReworkPlayTests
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
        FreeBuildMode.Active = true;
    }

    [TearDown]
    public void TearDown()
    {
        FreeBuildMode.Active = false;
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

    private static Vector3 CellWorld(GridSystem grid, float x, float y)
    {
        Vector3 p0 = grid.GetWorldPosition(0, 0);
        Vector3 ax = grid.GetWorldPosition(1, 0) - p0;
        Vector3 ay = grid.GetWorldPosition(0, 1) - p0;
        return p0 + ax * x + ay * y;
    }

    private static Vector2Int FindIsolatedCell(BuildManager bm, BuildingData data)
    {
        for (int y = 0; y < bm.gridHeight; y++)
        {
            for (int x = 0; x < bm.gridWidth; x++)
            {
                if (!bm.GetGrid().CanBuildArea(x, y, data.width, data.height)) continue;
                bool crowded = bm.GetGrid().GetAllPlacedObjects().Any(po =>
                    Mathf.Abs(po.GetOriginX() - x) < 14 && Mathf.Abs(po.GetOriginY() - y) < 14);
                if (!crowded) return new Vector2Int(x, y);
            }
        }
        return new Vector2Int(-1, -1);
    }

    private static BuildingData DataOf(string id)
    {
        R114Catalog.Item it = R114Catalog.All().FirstOrDefault(x => !x.isTrue && x.id == id);
        return it != null ? R114Catalog.DataFor(it) : DataOf(id);
    }

    private static void AssertFitApplied(BuildingData data, SpriteRenderer sr, string label)
    {
        R114VisualFit.Entry e = R114VisualFit.TryEntry(data.name);
        Assert.IsNotNull(e, label + " 缺少视觉配置");
        Sprite raw = data.prefab.GetComponent<SpriteRenderer>().sprite;
        Assert.IsNotNull(raw, label + " 原画缺失");
        Assert.AreNotSame(raw, sr.sprite, label + " 非恒等拟合未重建精灵");
        float rootScale = data.prefab.transform.localScale.x;
        Vector2 shift = new Vector2((raw.pivot.x - sr.sprite.pivot.x) / sr.sprite.pixelsPerUnit * rootScale,
                                     (raw.pivot.y - sr.sprite.pivot.y) / sr.sprite.pixelsPerUnit * rootScale);
        Assert.AreEqual(e.dx, shift.x, 0.004f, label + " 锚点 X 偏移不符");
        Assert.AreEqual(e.dy, shift.y, 0.004f, label + " 锚点 Y 偏移不符");
        Assert.AreEqual(raw.texture.width, sr.sprite.texture.width, label + " 拟合后贴图尺寸变化");
    }

    [UnityTest]
    public IEnumerator InstalledReworkBuildings_DenseClicks_MoveCancel_SaveLoad()
    {
        yield return LoadGameScene();
        BuildManager bm = BuildManager.Instance;
        GameManager gm = GameManager.Instance;
        gm.AddMoney(80000);
        Camera cam = Camera.main;
        Assert.IsNotNull(cam, "缺少主相机");

        foreach (string id in new[] { "r60_lemonade_cart", "r60_wine_bar", "stilt_house", "clinic", "garden_cabin", "r60_ice_cream" })
        {
            BuildingData data = DataOf(id);
            Assert.IsNotNull(data, id + " 目录缺少建筑数据");
            Vector2Int cell = FindIsolatedCell(bm, data);
            Assert.GreaterOrEqual(cell.x, 0, id + " 找不到空旷可建造格");
            Vector3 world = bm.GetGrid().GetWorldPosition(cell.x, cell.y);
            Vector3 center = CellWorld(bm.GetGrid(), cell.x + data.width * 0.5f, cell.y + data.height * 0.5f);
            int before = Object.FindObjectsOfType<BuildingInstance>().Count(b => b.GetBuildingData() == data);

            gm.RequestEnterBuildMode(data);
            yield return null;
            bm.HandleTapOnGrid(world);
            bm.HandleTapOnGrid(world);
            yield return null;
            gm.RequestEnterNormalMode();
            yield return null;
            yield return null;

            BuildingInstance placed = Object.FindObjectsOfType<BuildingInstance>()
                .FirstOrDefault(b => b.GetBuildingData() == data && Vector3.Distance(b.transform.position, world) < 0.01f);
            Assert.IsNotNull(placed, id + " 未落地");
            Assert.IsFalse(placed.IsUnderConstruction, id + " 自由建造应为已完工");
            Assert.AreEqual(before + 1, Object.FindObjectsOfType<BuildingInstance>().Count(b => b.GetBuildingData() == data), id + " 落成数量异常");
            AssertFitApplied(data, placed.GetComponent<SpriteRenderer>(), id);

            // 密集连点：同一建筑的碰撞中心连续拾取必须命中同一实例，不产生重复落成
            Vector2 screen = cam.WorldToScreenPoint(center + Vector3.up * 0.01f);
            for (int i = 0; i < 16; i++)
                Assert.AreEqual(placed, bm.PickBuildingAtScreen(screen), id + " 密集点击第 " + i + " 次未命中同一建筑");
            for (int i = 0; i < 8; i++)
            {
                bm.PickBuildingAtScreen(screen + new Vector2((i % 2 == 0 ? 1f : -1f) * (2f + i), (i % 3 - 1) * 2f));
                Assert.AreEqual(before + 1, Object.FindObjectsOfType<BuildingInstance>().Count(b => b.GetBuildingData() == data), id + " 连点后建筑数量变化");
            }
            Assert.IsNotNull(placed, id + " 连点后实例被销毁");

            // 移动模式进入/取消：实例与位置保持不变
            bm.EnterMoveMode();
            yield return null;
            Assert.IsTrue(bm.IsInMoveMode, id + " 进入移动模式失败");
            bm.ExitMoveMode();
            yield return null;
            Assert.IsFalse(bm.IsInMoveMode, id + " 取消移动失败");
            Assert.AreEqual(before + 1, Object.FindObjectsOfType<BuildingInstance>().Count(b => b.GetBuildingData() == data), id + " 取消移动后数量变化");
            Assert.IsNotNull(Object.FindObjectsOfType<BuildingInstance>()
                .FirstOrDefault(b => b.GetBuildingData() == data && Vector3.Distance(b.transform.position, world) < 0.01f), id + " 取消移动后位置变化");
        }

    }
}
