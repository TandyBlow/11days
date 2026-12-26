// R11_3PlazaNetworkTests.cs
using System;
using System.Collections.Generic;
using EconomyR3;
using NUnit.Framework;
using UnityEngine;

/// <summary>R11.3 喷泉广场禁建、全方向接路、断连恢复、多入口寻路与真实经营回归。</summary>
public class R11_3PlazaNetworkTests
{
    private static ER3Engine NewEngine() =>
        new ER3Engine(EconomyR3Mode.RealMap, EconomyR3Mode.Config, playthrough: 1, ledger: false, init_fountain: true);

    private static bool FootprintLegal(int x, int y, int w, int h)
    {
        for (int dx = 0; dx < w; dx++)
            for (int dy = 0; dy < h; dy++)
                if (FountainZone.IsPlazaCell(x + dx, y + dy)) return false;
        return true;
    }

    private static bool FootprintTouchesPlaza(int x, int y, int w, int h)
    {
        for (int dx = 0; dx < w; dx++)
            for (int dy = 0; dy < h; dy++)
                if (FountainZone.IsAdjacentToPlaza(x + dx, y + dy)) return true;
        return false;
    }

    private static Vector2Int FindConnectable(int preferX, int preferY, int w = 2, int h = 2)
    {
        for (int d = 0; d < 40; d++)
            for (int x = 15; x <= 48; x++)
                for (int y = 40; y <= 72; y++)
                {
                    if (!FootprintLegal(x, y, w, h) || !FootprintTouchesPlaza(x, y, w, h)) continue;
                    if (Mathf.Abs(x - preferX) + Mathf.Abs(y - preferY) > d) continue;
                    return new Vector2Int(x, y);
                }
        Assert.Fail("找不到可接入广场的 " + w + "x" + h + " 起点");
        return Vector2Int.zero;
    }

    [Test]
    public void RoadConnection_AllDirections_2x2_AndWrongContacts()
    {
        foreach (var dir in new[] { new Vector2Int(-12, 0), new Vector2Int(12, 0), new Vector2Int(0, 12), new Vector2Int(0, -12) })
        {
            ER3Engine e = NewEngine();
            Vector2Int c = FindConnectable(31 + dir.x, 56 + dir.y);
            ER3Building road = e.Place("road", c.x, c.y);
            Assert.IsNotNull(road, "方向 " + dir + " 道路应可放 " + c);
            e.EnsureComputed();
            Assert.IsTrue(road.accessible, "方向 " + dir + " 道路应接入广场 network @" + c);
            Assert.IsTrue(e.inRoot[c.y * e.w + c.x], "方向 " + dir + " 道路应进入根网 @" + c);
        }

        // 只隔斜角接触广场：不算连通
        ER3Engine d = NewEngine();
        ER3Building diag = d.Place("road", 24, 44);
        Assert.IsNotNull(diag, "斜角外道路可放置");
        for (int dx = 0; dx < 2; dx++)
            for (int dy = 0; dy < 2; dy++)
                Assert.IsFalse(FountainZone.IsAdjacentToPlaza(24 + dx, 44 + dy), "该格只斜角碰广场");
        d.EnsureComputed();
        Assert.IsFalse(diag.accessible, "斜角接触不应接通路网");

        // 距广场还差一格：不算连通；补上连接格后连通，拆掉再断开
        ER3Engine f = NewEngine();
        ER3Building far = f.Place("road", 18, 58);
        Assert.IsNotNull(far);
        f.EnsureComputed();
        Assert.IsFalse(far.accessible, "差一格不能连通");
        ER3Building bridge = f.Place("road", 19, 56);
        Assert.IsNotNull(bridge, "桥接格可放");
        f.EnsureComputed();
        Assert.IsTrue(bridge.accessible && far.accessible, "补桥后同一路网");
        f.Demolish(bridge.uid);
        f.EnsureComputed();
        Assert.IsFalse(far.accessible, "拆桥后断开");
        Assert.IsNotNull(f.Place("road", 19, 56), "可重建桥接");
        f.EnsureComputed();
        Assert.IsTrue(f.by_uid[far.uid].accessible, "重建后恢复连通");
    }

    [Test]
    public void RealEconomy_RentAndSales_StopOnDisconnect_RecoverOnReconnect()
    {
        ER3Engine e = NewEngine();
        double stock0 = e.stock;
        ER3Building road = e.Place("road", 19, 56);
        ER3Building house = e.Place("harbor_hut", 15, 54);
        ER3Building stall = e.Place("stall", 19, 54);
        Assert.IsNotNull(road);
        Assert.IsNotNull(house, "海滨渔屋应可建在广场外路边");
        Assert.IsNotNull(stall, "路边摊应可建在广场外路边");
        Assert.IsFalse(FountainZone.HitsPlaza(house.x, house.y, house.w, house.h));
        Assert.IsFalse(FountainZone.HitsPlaza(stall.x, stall.y, stall.w, stall.h));
        e.EnsureComputed();
        Assert.IsTrue(house.accessible && stall.accessible, "共享边接路建筑应连通");
        for (int i = 0; i < 45; i++) e.Tick();
        Assert.Greater(e.TotalPop(), 0, "住宅应有实际人口");
        double res = J.Num(e.day_stats, "gross_res");
        double shop = J.Num(e.day_stats, "gross_shop");
        Assert.Greater(res, 0.0, "住宅应产生真实租金");
        Assert.Greater(shop, 0.0, "商铺应产生真实销售");
        Assert.Less(e.stock, stock0, "销售应消耗库存");
        Assert.Greater(stall.income_total, 0.0);
        Assert.Greater(house.income_total, 0.0);
        Assert.IsTrue(e.routes.ContainsKey(house.uid), "住宅应有到商铺的购物路径");

        // 断开道路：两边停止经营
        e.Demolish(road.uid);
        e.EnsureComputed();
        Assert.IsFalse(e.by_uid[house.uid].accessible, "拆路后住宅断网");
        Assert.IsFalse(e.by_uid[stall.uid].accessible, "拆路后商铺断网");
        double resAt = J.Num(e.day_stats, "gross_res");
        double shopAt = J.Num(e.day_stats, "gross_shop");
        int stockAt = (int)Math.Round(e.stock);
        for (int i = 0; i < 12; i++) e.Tick();
        Assert.AreEqual(resAt, J.Num(e.day_stats, "gross_res"), 1e-6, "断网后不再产生租金");
        Assert.AreEqual(shopAt, J.Num(e.day_stats, "gross_shop"), 1e-6, "断网后不再产生销售");
        Assert.AreEqual(stockAt, (int)Math.Round(e.stock), "断网后库存不减少");
        Assert.IsFalse(e.routes.ContainsKey(house.uid), "断网后没有购物路径");

        // 接回道路：恢复经营
        Assert.IsNotNull(e.Place("road", 19, 56));
        e.EnsureComputed();
        Assert.IsTrue(e.by_uid[house.uid].accessible && e.by_uid[stall.uid].accessible, "接回后恢复连通");
        for (int i = 0; i < 12; i++) e.Tick();
        Assert.Greater(J.Num(e.day_stats, "gross_res"), resAt, "恢复后租金继续");
        Assert.Greater(J.Num(e.day_stats, "gross_shop"), shopAt, "恢复后销售继续");
        Assert.Less(e.stock, stockAt, "恢复后库存继续减少");

        // 存读档后连接与经济状态保留
        Dictionary<string, object> state = e.ExportState();
        ER3Engine loaded = ER3Engine.FromState(state, EconomyR3Mode.Config, EconomyR3Mode.RealMap);
        loaded.EnsureComputed();
        Assert.IsTrue(loaded.by_uid[house.uid].accessible, "读档后住宅仍连通");
        Assert.IsTrue(loaded.by_uid[stall.uid].accessible, "读档后商铺仍连通");
        Assert.IsTrue(loaded.routes.ContainsKey(house.uid), "读档后购物路径重建");
    }

    [Test]
    public void MultiEntrance_SameNetwork_ReasonableCrossPlazaDistance()
    {
        ER3Engine e = NewEngine();
        ER3Building west = e.Place("road", 19, 56);
        ER3Building east = e.Place("road", 41, 56);
        Assert.IsNotNull(west);
        Assert.IsNotNull(east);
        e.EnsureComputed();
        Assert.IsTrue(west.accessible && east.accessible, "两侧入口都接入同一广场路网");
        ER3Building grocery = e.Place("grocery", 15, 54, free: true, active: true);
        ER3Building house = e.Place("harbor_hut", 43, 54, free: true, active: true);
        Assert.IsNotNull(grocery);
        Assert.IsNotNull(house);
        e.EnsureComputed();
        Assert.IsTrue(house.accessible && grocery.accessible);
        // R12.1 M2-C：商店固定服务范围 20 格道路距离，跨广场到西侧杂货店实测 24 格，超出范围不再有路线。
        for (int i = 0; i < 10; i++) e.Tick();
        Assert.IsFalse(e.routes.ContainsKey(house.uid), "超出 20 格范围的跨广场店铺不应产生路线");
        // 同侧商铺仍沿同一路网服务，距离为真实道路步数
        var near = e.Place("stall", 41, 54, free: true, active: true);
        Assert.IsNotNull(near);
        e.EnsureComputed();
        Assert.IsTrue(e.routes.TryGetValue(house.uid, out var list) && list.Count > 0, "同侧商铺应有购物路径");
        int dist = -1;
        foreach (int[] p in list) if (p[1] == near.uid) dist = p[0];
        Assert.GreaterOrEqual(dist, 1, "购物路径应有真实道路距离，不能瞬移");
        Assert.LessOrEqual(dist, 20, "距离在固定服务范围内");
        Assert.IsFalse(list.Exists(p => p[1] == grocery.uid), "西侧杂货店超出 20 格不应出现在路线里");
        Assert.Greater(e.TotalPop(), 0);
    }

    [Test]
    public void PlazaBan_AllTypesAndRotations_DenyWithUnifiedReason()
    {
        ER3Engine e = NewEngine();
        foreach (string bid in new[] { "road", "harbor_hut", "stall", "farm", "big_tree", "lamp" })
        {
            Assert.IsFalse(e.CanPlace(bid, 28, 53), bid + " 广场内应拒绝");
            Assert.IsFalse(e.CanPlace(bid, 33, 53), bid + " 旧边界位置应拒绝");
            Assert.IsFalse(e.CanPlace(bid, 31, 48), bid + " 外缘半格压入应拒绝");
        }
        ER3Building placed = e.Place("harbor_hut", 33, 53);
        Assert.IsNull(placed, "广场内不产生实例");
        Assert.AreEqual(0, e.failed_actions);
        Assert.AreEqual("喷泉广场内不可建造", FountainZone.DenyReason);
        Assert.IsFalse(e.CanPlace("heart_of_sea", 27, 52), "海洋之心不能覆盖喷泉广场");
        ER3Engine ng = new ER3Engine(EconomyR3Mode.RealMap, EconomyR3Mode.Config, playthrough: 2, ledger: false, init_fountain: true);
        Assert.IsFalse(ng.CanPlace("heart_of_sea", 27, 52), "海洋之心也不能覆盖喷泉广场");
        Assert.IsTrue(ng.CanPlace("heart_of_sea", 12, 56), "广场外允许海洋之心");
    }
}
