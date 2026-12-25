// FountainZoneTests.cs
using System.Collections.Generic;
using EconomyR3;
using NUnit.Framework;
using UnityEngine;

/// <summary>喷泉广场统一网格与 R3 引擎占地/放置/移动/存读档回归。</summary>
public class FountainZoneTests
{
    private static ER3Engine NewEngine()
    {
        return new ER3Engine(EconomyR3Mode.RealMap, EconomyR3Mode.Config, playthrough: 1, ledger: false, init_fountain: true);
    }

    [Test]
    public void ZoneTable_MatchesVisibleEllipseAndIsUnique()
    {
        Assert.AreEqual(0, FountainZone.BoundaryCells.Length);
        Assert.Greater(FountainZone.PlazaCells.Length, 300);
        var seen = new HashSet<Vector2Int>();
        foreach (Vector2Int c in FountainZone.PlazaCells)
        {
            Assert.IsTrue(seen.Add(c), "重复广场格 " + c);
            Assert.IsTrue(FountainZone.IsPlazaCell(c.x, c.y), "广场格判定 " + c);
            Assert.IsTrue(FountainZone.HitsInterior(c.x, c.y, 1, 1), "广场 1x1 应禁建 " + c);
        }
        // 逐格核对：方形与圆盘(半径10)有面积交集才禁建
        for (int x = 18; x <= 44; x++)
            for (int y = 43; y <= 69; y++)
            {
                int dx = x > 31 ? x - 31 : (31 > x + 1 ? 31 - (x + 1) : 0);
                int dy = y > 56 ? y - 56 : (56 > y + 1 ? 56 - (y + 1) : 0);
                bool expect = dx * dx + dy * dy < 100;
                Assert.AreEqual(expect, FountainZone.IsPlazaCell(x, y), "椭圆覆盖判定不符 " + x + "," + y);
            }
        Assert.IsFalse(FountainZone.IsPlazaCell(41, 56), "仅角点相碰的格不拦截");
        Assert.IsTrue(FountainZone.IsAdjacentToPlaza(41, 56));
        Assert.IsFalse(FountainZone.IsAdjacentToPlaza(42, 56));
    }

    [Test]
    public void HitsPlaza_ChecksEveryFootprintCell()
    {
        Assert.IsFalse(FountainZone.HitsPlaza(19, 56, 2, 2), "广场外 2x2");
        Assert.IsTrue(FountainZone.HitsPlaza(20, 56, 2, 2), "2x2 伸入广场");
        Assert.IsTrue(FountainZone.HitsPlaza(29, 51, 2, 2), "旧池沿格现已禁建");
        Assert.IsTrue(FountainZone.HitsPlaza(26, 54, 4, 4), "旧边界建筑位置已禁建");
        Assert.IsFalse(FountainZone.HitsPlaza(40, 42, 4, 4), "广场外 4x4");
        Assert.IsTrue(FountainZone.HitsPlaza(30, 45, 4, 4), "4x4 从外跨入广场");
        Assert.IsTrue(FountainZone.HitsPlaza(24, 48, 6, 6), "6x6 跨入广场");
        Assert.IsFalse(FountainZone.HitsPlaza(19, 55, 1, 1));
    }

    [Test]
    public void RotatedFootprint_CrossesPlaza()
    {
        R114Catalog.Item item = null;
        foreach (R114Catalog.Item it in R114Catalog.All())
            if (!it.isTrue && it.id == "r59_white_stone_cottage") { item = it; break; }
        Assert.IsNotNull(item, "r59_white_stone_cottage 目录条目缺失");
        BuildingData cottage = R114Catalog.DataFor(item);
        Vector2Int fp0 = R56Storefront.Footprint(cottage, 0);
        Vector2Int fp1 = R56Storefront.Footprint(cottage, 1);
        Assert.AreEqual(new Vector2Int(4, 6), fp0);
        Assert.AreEqual(new Vector2Int(6, 4), fp1);
        // (17,51)处未旋转 4x6 在广场外，旋转后 6x4 触及广场
        Assert.IsFalse(FountainZone.HitsPlaza(17, 51, fp0.x, fp0.y));
        Assert.IsTrue(FountainZone.HitsPlaza(17, 51, fp1.x, fp1.y));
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
    public void Engine_FountainOccupiesWholePlazaAndBlocksAllBuildingTypes()
    {
        ER3Engine e = NewEngine();
        Assert.IsNotNull(e.fountain);
        Assert.AreEqual(27, e.fountain.x);
        Assert.AreEqual(52, e.fountain.y);
        foreach (Vector2Int c in FountainZone.PlazaCells)
        {
            Assert.IsNotNull(e.BuildingAt(c.x, c.y), "广场格应由喷泉占用 " + c);
            foreach (string bid in new[] { "lamp", "road", "harbor_hut", "stall", "farm", "big_tree" })
                Assert.IsFalse(e.CanPlace(bid, c.x, c.y), bid + " 不可建在广场 " + c);
        }
        Assert.IsTrue(e.CanPlace("lamp", 18, 56), "广场外草地可建");
        Assert.IsTrue(e.CanPlace("road", 19, 56), "广场外缘 2x2 道路可建");
    }

    [Test]
    public void Engine_PlaceMoveRejectPlazaAndKeepFunds()
    {
        ER3Engine e = NewEngine();
        double funds0 = e.funds;
        Assert.IsNull(e.Place("road", 20, 56), "伸入广场的道路应拒绝");
        Assert.IsNull(e.Place("road", 29, 51), "旧池沿位置道路应拒绝");
        Assert.IsNull(e.Place("harbor_hut", 33, 53), "旧边界位置住宅应拒绝");
        Assert.AreEqual(funds0, e.funds, 1e-9, "拒绝不扣钱");

        double roadCost = e.UnitCost("road").Value;
        ER3Building road = e.Place("road", 19, 56);
        Assert.IsNotNull(road, "广场外缘道路应可放置");
        Assert.AreEqual(funds0 - roadCost, e.funds, 1e-9);
        e.EnsureComputed();
        Assert.IsTrue(road.accessible, "与广场共享边的道路应接入路网");

        Assert.IsFalse(e.Move(road.uid, 20, 56), "移动进广场应拒绝");
        Assert.AreEqual(19, road.x);
        Assert.AreEqual(56, road.y);
        Assert.IsTrue(e.Move(road.uid, 19, 55), "沿广场外缘移动应允许");
        Assert.AreEqual(19, road.x);
        Assert.AreEqual(55, road.y);
        Assert.IsFalse(e.Move(road.uid, 29, 56), "移动到广场应拒绝");
        Assert.AreEqual(19, road.x);

        double beforeDemolish = e.funds;
        double refund = e.Demolish(road.uid);
        Assert.AreEqual(roadCost, refund, 1e-9, "道路全额返还");
        Assert.AreEqual(beforeDemolish + roadCost, e.funds, 1e-9);
        Assert.IsNotNull(e.Place("road", 19, 55), "拆除后可重建");
    }

    [Test]
    public void Engine_OldSaveWithPlazaOccupantsKeepsThemAcrossLoads()
    {
        ER3Engine e = NewEngine();
        ER3Building road = e.Place("road", 24, 44);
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
        buildings.Add(new Dictionary<string, object>
        {
            ["uid"] = 998, ["bid"] = "road", ["x"] = 29, ["y"] = 51,
            ["state"] = 1, ["finish_at"] = 0.0, ["paid"] = 5.0,
            ["down_until"] = -1.0, ["crop"] = null, ["next_yield"] = null,
            ["stocked_out"] = false, ["restock_at"] = -1.0, ["shortage_t"] = 0.0,
            ["shortage_active"] = false, ["moved_at"] = 0.0,
            ["is_gift"] = false, ["is_true"] = false,
            ["income_total"] = 0.0, ["day_income"] = 0.0,
        });

        ER3Engine loaded = ER3Engine.FromState(state, EconomyR3Mode.Config, EconomyR3Mode.RealMap);
        Assert.IsTrue(loaded.by_uid.TryGetValue(999, out var oldBuilding), "旧存档广场内建筑应保留");
        Assert.AreEqual(28, oldBuilding.x);
        Assert.IsTrue(loaded.by_uid.TryGetValue(998, out var oldRoad), "旧存档广场内道路应保留");
        Assert.IsTrue(oldRoad.accessible, "旧存档广场内道路并入广场路网");
        Assert.IsNotNull(loaded.fountain, "喷泉保留");
        Assert.IsFalse(loaded.CanPlace("lamp", 27, 55), "新放置仍拒绝广场");
        Assert.IsFalse(loaded.Move(oldRoad.uid, 30, 52), "新移动仍拒绝广场");

        Dictionary<string, object> state2 = loaded.ExportState();
        ER3Engine reloaded = ER3Engine.FromState(state2, EconomyR3Mode.Config, EconomyR3Mode.RealMap);
        Assert.IsTrue(reloaded.by_uid.TryGetValue(999, out var again), "重复读档仍保留");
        Assert.AreEqual(28, again.x);
        Assert.IsTrue(reloaded.by_uid.ContainsKey(oldRoad.uid), "旧道路保留");

        Assert.IsTrue(reloaded.Move(999, 20, 40), "允许把广场内旧建筑移出");
        double refund = reloaded.Demolish(999);
        Assert.AreEqual(0.0, refund, 1e-9);
        Assert.IsFalse(reloaded.by_uid.ContainsKey(999), "允许拆除");
        Assert.IsNull(reloaded.Place("well", 28, 53, free: true, active: true), "拆除后仍不能在广场重建");
    }

    [Test]
    public void Grid_FountainRegistrationMasksFullPlaza()
    {
        var grid = new GridSystem(100, 130, 0.2f, Vector3.zero, null, null);
        BuildingData data = ScriptableObject.CreateInstance<BuildingData>();
        data.name = "Decoration_02";
        data.width = 8;
        data.height = 8;
        FountainZone.RegisterOnGrid(grid, data, 27, 52, 8, 8, null);

        foreach (Vector2Int c in FountainZone.PlazaCells)
            Assert.IsNotNull(grid.GetGridObject(c.x, c.y).GetPlacedObject(), "广场应有喷泉占地 " + c);
        Assert.IsTrue(grid.CanBuildArea(19, 56, 2, 2), "广场外 2x2 可建");
        Assert.IsFalse(grid.CanBuildArea(29, 51, 2, 2), "旧池沿 2x2 不可建");

        PlacedObject fountain = grid.GetGridObject(31, 52).GetPlacedObject();
        PlacedObject edge = new PlacedObject(data, 19, 56, null);
        grid.PlaceObjectOnArea(19, 56, 2, 2, edge);
        FountainZone.ClearFromGrid(grid, data, 27, 52, 8, 8, fountain);
        foreach (Vector2Int c in FountainZone.PlazaCells)
            Assert.IsNull(grid.GetGridObject(c.x, c.y).GetPlacedObject(), "拆除喷泉应清空广场 " + c);
        Assert.AreSame(edge, grid.GetGridObject(19, 56).GetPlacedObject(), "广场外建筑不被清掉");

        // 旧存档：广场内已有建筑时喷泉登记不覆盖建筑
        var grid2 = new GridSystem(100, 130, 0.2f, Vector3.zero, null, null);
        PlacedObject oldB = new PlacedObject(data, 33, 53, null);
        grid2.PlaceObjectOnArea(33, 53, 2, 2, oldB);
        FountainZone.RegisterOnGrid(grid2, data, 27, 52, 8, 8, null);
        Assert.AreSame(oldB, grid2.GetGridObject(33, 53).GetPlacedObject(), "旧存档建筑保留");
        Assert.IsNotNull(grid2.GetGridObject(27, 55).GetPlacedObject(), "其余广场仍登记喷泉");
        Object.DestroyImmediate(data);
    }
}
