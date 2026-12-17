// FountainZoneTests.cs
using System.Collections.Generic;
using EconomyR3;
using NUnit.Framework;
using UnityEngine;

/// <summary>喷泉池沿格表与 R3 引擎占地/放置/移动/存读档回归。</summary>
public class FountainZoneTests
{
    private static ER3Engine NewEngine()
    {
        return new ER3Engine(EconomyR3Mode.RealMap, EconomyR3Mode.Config, playthrough: 1, ledger: false, init_fountain: true);
    }

    [Test]
    public void ZoneTable_BoundaryAndInteriorDisjoint()
    {
        Assert.AreEqual(29, FountainZone.BoundaryCells.Length);
        Assert.AreEqual(21, FountainZone.InteriorCells.Length);
        var seen = new HashSet<Vector2Int>();
        foreach (Vector2Int c in FountainZone.BoundaryCells)
        {
            Assert.IsTrue(seen.Add(c), "重复边界格 " + c);
            Assert.IsFalse(FountainZone.IsInteriorCell(c.x, c.y), "边界格不应是内圈 " + c);
            Assert.IsFalse(FountainZone.HitsInterior(c.x, c.y, 1, 1), "边界 1x1 应可建 " + c);
        }
        foreach (Vector2Int c in FountainZone.InteriorCells)
        {
            Assert.IsTrue(seen.Add(c), "重复内圈格 " + c);
            Assert.IsTrue(FountainZone.IsInteriorCell(c.x, c.y), "内圈格判定 " + c);
            Assert.IsTrue(FountainZone.HitsInterior(c.x, c.y, 1, 1), "内圈 1x1 应禁建 " + c);
        }
    }

    [Test]
    public void HitsInterior_ChecksEveryFootprintCell()
    {
        Assert.IsFalse(FountainZone.HitsInterior(29, 51, 2, 2), "纯边界 2x2");
        Assert.IsTrue(FountainZone.HitsInterior(30, 51, 2, 2), "边界锚点跨入内圈");
        Assert.IsTrue(FountainZone.HitsInterior(26, 53, 4, 4), "锚点在池外但占地跨入内圈");
        Assert.IsTrue(FountainZone.HitsInterior(28, 52, 4, 4), "向内一格即失败");
        Assert.IsFalse(FountainZone.HitsInterior(33, 53, 4, 4), "池外侧 4x4 不含内圈");
        Assert.IsTrue(FountainZone.HitsInterior(27, 54, 6, 4), "6x4 跨入内圈");
        Assert.IsTrue(FountainZone.HitsInterior(27, 50, 4, 4), "4x4 跨入内圈");
    }

    [Test]
    public void RotatedFootprint_CrossesInterior()
    {
        BuildingData terrace = Resources.Load<BuildingData>("R59/Buildings/r59_color_terrace");
        Assert.IsNotNull(terrace, "r59_color_terrace 资产缺失");
        Vector2Int fp0 = R56Storefront.Footprint(terrace, 0);
        Vector2Int fp1 = R56Storefront.Footprint(terrace, 1);
        Assert.AreEqual(new Vector2Int(6, 4), fp0);
        Assert.AreEqual(new Vector2Int(4, 6), fp1);
        // 锚点 (26,48)：未旋转 6x4 不碰内圈，旋转后 4x6 伸到 (29,53)
        Assert.IsFalse(FountainZone.HitsInterior(26, 48, fp0.x, fp0.y));
        Assert.IsTrue(FountainZone.HitsInterior(26, 48, fp1.x, fp1.y));
    }

    [Test]
    public void IsFountain_RecognizesLegacyAndFormalNames()
    {
        BuildingData legacy = ScriptableObject.CreateInstance<BuildingData>();
        legacy.name = "Decoration_02";
        BuildingData formal = ScriptableObject.CreateInstance<BuildingData>();
        formal.name = "fountain";
        BuildingData other = ScriptableObject.CreateInstance<BuildingData>();
        other.name = "r59_fisher_cottage";
        Assert.IsTrue(FountainZone.IsFountain(legacy));
        Assert.IsTrue(FountainZone.IsFountain(formal));
        Assert.IsFalse(FountainZone.IsFountain(other));
        Object.DestroyImmediate(legacy);
        Object.DestroyImmediate(formal);
        Object.DestroyImmediate(other);
    }

    [Test]
    public void Engine_FountainOccupiesOnlyInteriorCells()
    {
        ER3Engine e = NewEngine();
        Assert.IsNotNull(e.fountain);
        Assert.AreEqual(27, e.fountain.x);
        Assert.AreEqual(52, e.fountain.y);
        Assert.AreEqual(8, e.fountain.w);
        Assert.AreEqual(8, e.fountain.h);

        foreach (Vector2Int c in FountainZone.InteriorCells)
            Assert.IsNotNull(e.BuildingAt(c.x, c.y), "内圈应由喷泉占用 " + c);
        var old = new HashSet<Vector2Int>(FountainZone.InteriorCells);
        foreach (Vector2Int c in FountainZone.BoundaryCells) old.Add(c);
        for (int dx = 0; dx < 8; dx++)
            for (int dy = 0; dy < 8; dy++)
            {
                var c = new Vector2Int(27 + dx, 52 + dy);
                if (old.Contains(c)) continue;
                Assert.IsNull(e.BuildingAt(c.x, c.y), "旧矩形非内圈格应释放 " + c);
                Assert.IsTrue(e.CanPlace("lamp", c.x, c.y), "释放格应可建 1x1 " + c);
            }
        foreach (Vector2Int c in FountainZone.BoundaryCells)
            Assert.IsTrue(e.CanPlace("lamp", c.x, c.y), "边界格应可建 1x1 " + c);
        foreach (Vector2Int c in FountainZone.InteriorCells)
            Assert.IsFalse(e.CanPlace("lamp", c.x, c.y), "内圈格不可建 " + c);
        Assert.IsTrue(e.CanPlace("road", 29, 51), "纯边界 2x2 道路可建");
        Assert.IsFalse(e.CanPlace("road", 30, 51), "跨入内圈的 2x2 道路不可建");
        Assert.IsTrue(e.CanPlace("road", 26, 53), "锚点池外、只压边界/外侧的 2x2 道路可建");
    }

    [Test]
    public void Engine_PlaceMoveRejectInteriorAndKeepFunds()
    {
        ER3Engine e = NewEngine();
        double funds0 = e.funds;
        Assert.IsNull(e.Place("road", 30, 51), "跨内圈道路应拒绝");
        Assert.AreEqual(funds0, e.funds, 1e-9, "拒绝不扣钱");

        double roadCost = e.UnitCost("road").Value;
        ER3Building road = e.Place("road", 29, 51);
        Assert.IsNotNull(road, "边界道路应可放置");
        Assert.AreEqual(funds0 - roadCost, e.funds, 1e-9);
        e.EnsureComputed();
        Assert.IsTrue(road.accessible, "贴旧 8x8 喷泉矩形的边界道路应连通喷泉根");

        Assert.IsFalse(e.Move(road.uid, 30, 51), "移动进内圈应拒绝");
        Assert.AreEqual(29, road.x);
        Assert.AreEqual(51, road.y);
        Assert.IsTrue(e.Move(road.uid, 27, 51), "移动到相邻边界格应允许");
        Assert.AreEqual(27, road.x);
        Assert.AreEqual(51, road.y);
        Assert.IsFalse(e.Move(road.uid, 28, 53), "移动到内圈应拒绝");
        Assert.AreEqual(27, road.x);

        double beforeDemolish = e.funds;
        double refund = e.Demolish(road.uid);
        Assert.AreEqual(roadCost, refund, 1e-9, "道路全额返还");
        Assert.AreEqual(beforeDemolish + roadCost, e.funds, 1e-9);
        Assert.IsNotNull(e.Place("road", 29, 51), "拆除后可在边界重建");
    }

    [Test]
    public void Engine_OldSaveWithInteriorBuildingKeepsItAcrossRepeatedLoad()
    {
        ER3Engine e = NewEngine();
        ER3Building road = e.Place("road", 29, 51);
        Assert.IsNotNull(road);
        Dictionary<string, object> state = e.ExportState();
        var buildings = state["buildings"] as List<object>;
        Assert.IsNotNull(buildings);
        buildings.Add(new Dictionary<string, object>
        {
            ["uid"] = 999, ["bid"] = "well", ["x"] = 28, ["y"] = 53,
            ["state"] = 1, ["finish_at"] = 0.0, ["paid"] = 0.0,
            ["down_until"] = -1.0, ["crop"] = null, ["next_yield"] = null,
            ["stocked_out"] = false, ["restock_at"] = -1.0, ["shortage_t"] = 0.0,
            ["shortage_active"] = false, ["moved_at"] = 0.0,
            ["is_gift"] = false, ["is_true"] = false,
            ["income_total"] = 0.0, ["day_income"] = 0.0,
        });

        ER3Engine loaded = ER3Engine.FromState(state, EconomyR3Mode.Config, EconomyR3Mode.RealMap);
        ER3Building oldBuilding;
        Assert.IsTrue(loaded.by_uid.TryGetValue(999, out oldBuilding), "旧存档内圈建筑应保留");
        Assert.AreEqual(28, oldBuilding.x);
        Assert.AreEqual(53, oldBuilding.y);
        Assert.IsNotNull(loaded.fountain, "喷泉保留");
        Assert.IsFalse(loaded.CanPlace("lamp", 27, 55), "新放置仍拒绝内圈");
        Assert.IsFalse(loaded.Move(road.uid, 30, 51), "新移动仍拒绝内圈");

        Dictionary<string, object> state2 = loaded.ExportState();
        ER3Engine reloaded = ER3Engine.FromState(state2, EconomyR3Mode.Config, EconomyR3Mode.RealMap);
        ER3Building again;
        Assert.IsTrue(reloaded.by_uid.TryGetValue(999, out again), "重复读档仍保留");
        Assert.AreEqual(28, again.x);
        Assert.AreEqual(53, again.y);
        Assert.IsNotNull(reloaded.by_uid[road.uid], "道路保留");

        Assert.IsTrue(reloaded.Move(999, 20, 40), "允许把内圈旧建筑移出");
        Assert.AreEqual(20, again.x);
        Assert.AreEqual(40, again.y);
        double refund = reloaded.Demolish(999);
        Assert.AreEqual(0.0, refund, 1e-9);
        Assert.IsFalse(reloaded.by_uid.ContainsKey(999), "允许拆除");
        Assert.IsTrue(reloaded.Place("well", 28, 53, free: true, active: true) == null, "拆除后仍不能在内圈重建");
    }

    [Test]
    public void Grid_FountainRegistrationMasksInteriorOnly()
    {
        var grid = new GridSystem(100, 130, 0.2f, Vector3.zero, null, null);
        BuildingData data = ScriptableObject.CreateInstance<BuildingData>();
        data.name = "Decoration_02";
        data.width = 8;
        data.height = 8;
        FountainZone.RegisterOnGrid(grid, data, 27, 52, 8, 8, null);

        foreach (Vector2Int c in FountainZone.InteriorCells)
            Assert.IsNotNull(grid.GetGridObject(c.x, c.y).GetPlacedObject(), "内圈应有喷泉占地 " + c);
        foreach (Vector2Int c in FountainZone.BoundaryCells)
            Assert.IsNull(grid.GetGridObject(c.x, c.y).GetPlacedObject(), "边界格应空闲 " + c);
        Assert.IsTrue(grid.CanBuildArea(29, 51, 2, 2), "边界 2x2 可建");
        Assert.IsFalse(grid.CanBuildArea(28, 52, 2, 2), "跨内圈 2x2 不可建");

        PlacedObject fountain = grid.GetGridObject(31, 52).GetPlacedObject();
        PlacedObject edge = new PlacedObject(data, 29, 51, null);
        grid.PlaceObjectOnArea(29, 51, 2, 2, edge);
        FountainZone.ClearFromGrid(grid, data, 27, 52, 8, 8, fountain);
        foreach (Vector2Int c in FountainZone.InteriorCells)
            Assert.IsNull(grid.GetGridObject(c.x, c.y).GetPlacedObject(), "拆除喷泉应清空内圈 " + c);
        Assert.AreSame(edge, grid.GetGridObject(29, 51).GetPlacedObject(), "边界建筑不被喷泉拆除清掉");

        // 旧存档：内圈已有建筑时喷泉登记不覆盖建筑
        var grid2 = new GridSystem(100, 130, 0.2f, Vector3.zero, null, null);
        PlacedObject oldB = new PlacedObject(data, 28, 53, null);
        grid2.PlaceObjectOnArea(28, 53, 2, 2, oldB);
        FountainZone.RegisterOnGrid(grid2, data, 27, 52, 8, 8, null);
        Assert.AreSame(oldB, grid2.GetGridObject(28, 53).GetPlacedObject(), "旧存档建筑保留");
        Assert.IsNotNull(grid2.GetGridObject(27, 55).GetPlacedObject(), "其余内圈仍登记喷泉");
        Object.DestroyImmediate(data);
    }
}
