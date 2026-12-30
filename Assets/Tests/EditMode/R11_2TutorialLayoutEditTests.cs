using System.Collections.Generic;
using EconomyR3;
using MobileUIR5;
using NUnit.Framework;
using UnityEngine;

public class R11_2TutorialLayoutEditTests
{
    private static Rect ToRig(float ch, float k, float x, float yBottom, float w, float h)
    {
        return new Rect(x * k, ch - (yBottom + h) * k, w * k, h * k);
    }

    // 复刻 R5 主画布缩放与顶栏/菜单布局，转成教学立绘画布的左上原点坐标
    private static void LayoutFor(int W, int H, out float cw, out float ch, out List<Rect> obstacles, out Rect sheet)
    {
        float mainScale = Mathf.Sqrt((W / 1920f) * (H / 1080f));
        float rigScale = H / 1080f;
        float k = mainScale / rigScale;
        float Wl = W / mainScale, Hl = H / mainScale;
        float u = Mathf.Min(Hl / 1080f, Wl / 1920f);
        cw = W / rigScale;
        ch = H / rigScale;
        obstacles = new List<Rect>();
        float topY = Mathf.Max(0.014f * Hl, 12f * u);

        float dateH = 200f * u, dateW = dateH * 1.956f;
        float leftX = Mathf.Max(0.028f * Wl, 40f * u);
        obstacles.Add(ToRig(ch, k, leftX, Hl - topY - dateH, dateW, dateH));

        float groupW = Mathf.Min(1020f * u, 0.52f * Wl);
        obstacles.Add(ToRig(ch, k, (Wl - groupW) * 0.5f, Hl - topY - 108f * u, groupW, 108f * u));

        float rightX = Mathf.Max(0.040f * Wl, 56f * u);
        float rightW = (112f + 94f) * u;
        obstacles.Add(ToRig(ch, k, Wl - rightX - rightW, Hl - topY - 94f * u, rightW, 94f * u));

        float paperW = 0.897f * Wl, paperH = 418f * u, sheetH = paperH + 92f * u;
        float sheetX = (Wl - paperW) * 0.5f;
        sheet = ToRig(ch, k, sheetX, 4f * u, paperW, sheetH);
        obstacles.Add(sheet);

        float headerY = -(sheetH - ((paperH - 26f * u) + 46f * u));
        obstacles.Add(ToRig(ch, k, sheetX + paperW - 66f * u - 56f * u, 4f * u + sheetH + headerY - 56f * u, 112f * u, 112f * u));
        obstacles.Add(ToRig(ch, k, sheetX + paperW - 196f * u - 62f * u, 4f * u + sheetH + headerY - 28f * u, 124f * u, 56f * u));
    }

    [Test]
    public void DockPlan_FourResolutions_SitsTopRight_AvoidsTopBarMenuAndTabs()
    {
        int[,] res = { { 1600, 900 }, { 1920, 1080 }, { 1600, 720 }, { 1200, 900 } };
        for (int i = 0; i < res.GetLength(0); i++)
        {
            int W = res[i, 0], H = res[i, 1];
            float cw, ch;
            List<Rect> obs;
            Rect sheet;
            LayoutFor(W, H, out cw, out ch, out obs, out sheet);
            Rect dock;
            Assert.IsTrue(PrologueDockLayout.PlanDockRect(cw, ch, obs, PrologueDockLayout.DockMargin, PrologueDockLayout.DockGap, out dock),
                "找不到可放置立绘的区域 " + W + "x" + H);
            Assert.AreEqual(1024f / 1536f, dock.width / dock.height, 0.003f, "立绘比例被改变 " + W + "x" + H);
            Assert.Less(dock.width, 1024f * PrologueDockLayout.BaseScale - 1f, "菜单展开时立绘应缩小 " + W + "x" + H);
            Assert.GreaterOrEqual(dock.xMin, PrologueDockLayout.DockMargin - 0.01f);
            Assert.LessOrEqual(dock.xMax, cw - PrologueDockLayout.DockMargin + 0.01f);
            Assert.GreaterOrEqual(dock.yMin, PrologueDockLayout.DockMargin - 0.01f);
            Assert.LessOrEqual(dock.yMax, ch - PrologueDockLayout.DockMargin + 0.01f);
            Assert.AreEqual(cw - PrologueDockLayout.DockMargin, dock.xMax, 0.01f, "应贴右上空白区右缘 " + W + "x" + H);
            Assert.Greater(dock.xMin, cw * 0.5f, "应位于屏幕右侧 " + W + "x" + H);
            Assert.Less(dock.yMax, ch * 0.7f, "应位于屏幕上方的空白区 " + W + "x" + H);
            float gap = PrologueDockLayout.DockGap;
            for (int j = 0; j < obs.Count; j++)
            {
                Rect o = obs[j];
                Rect exp = Rect.MinMaxRect(o.xMin - gap + 0.01f, o.yMin - gap + 0.01f, o.xMax + gap - 0.01f, o.yMax + gap - 0.01f);
                Assert.IsFalse(dock.Overlaps(exp), "立绘压到界面 " + W + "x" + H + " dock=" + dock + " obstacle=" + o);
            }
            Assert.GreaterOrEqual(sheet.yMin - dock.yMax, gap - 0.01f, "裙摆与分类标签间距不足 " + W + "x" + H);
        }
    }

    [Test]
    public void DockText_FourResolutions_LegibleAndInsideSignCard()
    {
        int[,] res = { { 1600, 900 }, { 1920, 1080 }, { 1600, 720 }, { 1200, 900 } };
        const float tenCharPerPx = 10.4f;
        for (int i = 0; i < res.GetLength(0); i++)
        {
            int W = res[i, 0], H = res[i, 1];
            float cw, ch;
            List<Rect> obs;
            Rect sheet;
            LayoutFor(W, H, out cw, out ch, out obs, out sheet);
            Rect dock;
            Assert.IsTrue(PrologueDockLayout.PlanDockRect(cw, ch, obs, PrologueDockLayout.DockMargin, PrologueDockLayout.DockGap, out dock));
            float font;
            Rect l1, l2;
            PrologueDockLayout.PlanDockText(dock.width, dock.height, tenCharPerPx, out font, out l1, out l2);
            Assert.GreaterOrEqual(font, 20f, "收起后牌面字号过小 " + W + "x" + H + " font=" + font);
            Assert.LessOrEqual(font + 0.01f, 32f, "字号不应超过上限");
            float sx = dock.x, sy = dock.y;
            float cardL = sx + 58f / 1024f * dock.width, cardR = sx + 966f / 1024f * dock.width;
            float cardT = sy + 27f / 1536f * dock.height, cardB = sy + 325f / 1536f * dock.height;
            for (int li = 0; li < 2; li++)
            {
                Rect r = li == 0 ? l1 : l2;
                Assert.GreaterOrEqual(sx + r.x, cardL + 4f, "文字超出牌面左边 " + W + "x" + H);
                Assert.LessOrEqual(sx + r.x + r.width, cardR - 4f, "文字超出牌面右边 " + W + "x" + H);
                Assert.GreaterOrEqual(sy + r.y, cardT + 2f, "文字超出牌面上边 " + W + "x" + H);
                Assert.LessOrEqual(sy + r.y + r.height, cardB - 2f, "文字超出牌面下边 " + W + "x" + H);
            }
            Assert.AreEqual(l1.x, l2.x, 0.01f);
            Assert.AreEqual(l1.width, l2.width, 0.01f);
            Assert.GreaterOrEqual(l2.y, l1.y + l1.height - 0.01f, "两行不应重叠");
        }
    }

    [Test]
    public void TutorialCopy_MatchesR11_1Controls_AndR3Names()
    {
        Assert.AreEqual("点一下「道路」卡片", PrologueTutorialCopy.Step1Objective);
        Assert.AreEqual("先从喷泉广场旁边铺路吧！", PrologueTutorialCopy.Step1Board1);
        Assert.AreEqual("点一下「道路」卡片。", PrologueTutorialCopy.Step1Board2);
        Assert.IsFalse(PrologueTutorialCopy.Step1Board2.Contains("右边"), "卡片在左侧，不应再说右边");
        Assert.IsFalse(PrologueTutorialCopy.Step1Objective.Contains("右边"));
        StringAssert.Contains("右下角的建造", PrologueTutorialCopy.Step0Board1);
        StringAssert.Contains("「道路」", PrologueTutorialCopy.Step0Board2);
        StringAssert.Contains("喷泉广场", PrologueTutorialCopy.Step2ObjectivePick);
        StringAssert.Contains("亮起来", PrologueTutorialCopy.Step2ObjectivePick);
        StringAssert.Contains("拖动地图", PrologueTutorialCopy.Step2ObjectivePick);
        StringAssert.Contains("起点", PrologueTutorialCopy.Step2ObjectiveConfirm);
        StringAssert.Contains("直线", PrologueTutorialCopy.Step2ObjectiveConfirm);
        StringAssert.Contains("拖到终点", PrologueTutorialCopy.Step2ObjectiveConfirm);
        Assert.IsFalse(PrologueTutorialCopy.Step2ObjectiveConfirm.Contains("确认按钮"));
        Assert.IsFalse(PrologueTutorialCopy.Step2ObjectiveConfirm.Contains("喷泉广场"));
        StringAssert.Contains("没有连到喷泉广场", PrologueTutorialCopy.Step2Isolated);
        StringAssert.Contains("喷泉路网", PrologueTutorialCopy.Step3Objective);
        StringAssert.Contains("海滨渔屋", PrologueTutorialCopy.Step4NeedHouse);
        StringAssert.Contains("「住宅」", PrologueTutorialCopy.Step4NeedHouse);
        StringAssert.Contains("海滨渔屋", PrologueTutorialCopy.Step4NeedHouseMenu);
        StringAssert.Contains("「住宅」", PrologueTutorialCopy.Step4NeedHouseMenu);
        StringAssert.Contains("路边摊", PrologueTutorialCopy.Step4NeedShop);
        StringAssert.Contains("「商业」", PrologueTutorialCopy.Step4NeedShop);
        StringAssert.Contains("路边摊", PrologueTutorialCopy.Step4NeedShopMenu);
        StringAssert.Contains("「商业」", PrologueTutorialCopy.Step4NeedShopMenu);
        Assert.IsFalse(PrologueTutorialCopy.Step4NeedHouse.Contains("港口小屋"), "旧建筑名应移除");

        string[] all =
        {
            PrologueTutorialCopy.Step0Objective, PrologueTutorialCopy.Step0Board1, PrologueTutorialCopy.Step0Board2,
            PrologueTutorialCopy.Step0RetryBoard1, PrologueTutorialCopy.Step0RetryBoard2,
            PrologueTutorialCopy.Step1Objective, PrologueTutorialCopy.Step1Board1, PrologueTutorialCopy.Step1Board2,
            PrologueTutorialCopy.Step2ObjectivePick, PrologueTutorialCopy.Step2ObjectiveConfirm, PrologueTutorialCopy.Step2Isolated,
            PrologueTutorialCopy.Step3Objective, PrologueTutorialCopy.Step4NeedRoad,
            PrologueTutorialCopy.Step4NeedHouse, PrologueTutorialCopy.Step4NeedHouseMenu,
            PrologueTutorialCopy.Step4NeedShop, PrologueTutorialCopy.Step4NeedShopMenu,
            PrologueTutorialCopy.Step4AllSet,
        };
        foreach (string s in all)
        {
            Assert.IsFalse(string.IsNullOrEmpty(s));
            Assert.IsFalse(s.Contains("右边的道路"), "残留旧方向描述: " + s);
            Assert.IsFalse(s.Contains("放下路"), "残留旧操作描述: " + s);
            Assert.IsFalse(s.Contains("右键") || s.Contains("滚轮"), "电脑专属操作不应出现在教程: " + s);
        }

        string[] manual =
        {
            PrologueTutorialCopy.Step4HouseConstruct, PrologueTutorialCopy.Step4HouseBusy,
            PrologueTutorialCopy.Step4ShopConstruct, PrologueTutorialCopy.Step4ShopBusy,
            PrologueTutorialCopy.Step4ShopRestock, PrologueTutorialCopy.Step4HouseCollect,
            PrologueTutorialCopy.Step4ShopCollect, PrologueTutorialCopy.Step4ShopOpen,
            PrologueTutorialCopy.Step4ShopZero,
        };
        foreach (string s in manual)
        {
            Assert.IsFalse(string.IsNullOrEmpty(s));
            Assert.IsFalse(s.Contains("图标"), "手动教程应点建筑本体: " + s);
            Assert.IsFalse(s.Contains("小锤"), "手动教程不应提小锤: " + s);
        }
        StringAssert.Contains("渔屋", PrologueTutorialCopy.Step4HouseConstruct);
        StringAssert.Contains("{0}/{1}", PrologueTutorialCopy.Step4HouseConstruct);
        StringAssert.Contains("渔屋", PrologueTutorialCopy.Step4HouseBusy);
        StringAssert.Contains("路边摊", PrologueTutorialCopy.Step4ShopConstruct);
        StringAssert.Contains("{0}/{1}", PrologueTutorialCopy.Step4ShopConstruct);
        StringAssert.Contains("路边摊", PrologueTutorialCopy.Step4ShopBusy);
        StringAssert.Contains("点一下", PrologueTutorialCopy.Step4ShopRestock);
        StringAssert.Contains("点一下", PrologueTutorialCopy.Step4HouseCollect);
        StringAssert.Contains("点一下", PrologueTutorialCopy.Step4ShopCollect);
        StringAssert.Contains("点一下", PrologueTutorialCopy.Step4ShopOpen);
        StringAssert.Contains("点一下", PrologueTutorialCopy.Step4ShopZero);
    }

    [Test]
    public void HelpRoadPage_MatchesStraightDragFlow()
    {
        string road = GameHelpContent.Pages[2].text;
        StringAssert.Contains("起点", road);
        StringAssert.Contains("按住起点", road);
        StringAssert.Contains("直线", road);
        StringAssert.Contains("取消整段", road);
        StringAssert.Contains("喷泉", road);
        Assert.IsFalse(road.Contains("返回起点"), "旧的中心拖动两段式说明应移除");
        Assert.IsFalse(road.Contains("连续铺路"), "连续铺路说明应移除");
        Assert.IsFalse(road.Contains("按住拖动"), "旧的拖拽铺路说明应移除");
        StringAssert.Contains("右下角", GameHelpContent.Pages[1].text);
        StringAssert.Contains("拖动地图", GameHelpContent.Pages[1].text);
    }

    [Test]
    public void EconomyConfig_TutorialBuildingNames_Exist()
    {
        EconomyR3Mode.ResetStatics();
        try
        {
            ER3Config cfg = EconomyR3Mode.Config;
            ER3BuildingDef hut, stall;
            Assert.IsTrue(cfg.byId.TryGetValue("harbor_hut", out hut), "缺少 harbor_hut");
            Assert.IsTrue(cfg.byId.TryGetValue("stall", out stall), "缺少 stall");
            Assert.AreEqual("海滨渔屋", hut.name);
            Assert.AreEqual("路边摊", stall.name);
            Assert.AreEqual("residence", hut.cat);
            Assert.AreEqual("commerce", stall.cat);
            StringAssert.Contains(hut.name, PrologueTutorialCopy.Step4NeedHouse);
            StringAssert.Contains(stall.name, PrologueTutorialCopy.Step4NeedShop);
        }
        finally
        {
            EconomyR3Mode.ResetStatics();
        }
    }
}
