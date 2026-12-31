// PrologueTutorialShared.cs
// 教程引导文案与举牌立绘收起布局：放在 Game 程序集，序章脚本与测试共用
using System.Collections.Generic;
using UnityEngine;

public static class PrologueTutorialCopy
{
    public const string Step0Objective = "点右下角的建造按钮，打开建造菜单";
    public const string Step0Board1 = "先点右下角的建造按钮";
    public const string Step0Board2 = "打开菜单，选「道路」";
    public const string Step0RetryBoard1 = "还没铺路呢";
    public const string Step0RetryBoard2 = "再点一次建造按钮吧";
    public const string Step0IsolatedBoard1 = "这段路还没连到喷泉广场";
    public const string Step0IsolatedBoard2 = "再点建造按钮，选「道路」沿广场边重铺";
    public const string Step1Objective = "点一下「道路」卡片";
    public const string Step1Board1 = "先从喷泉广场旁边铺路吧！";
    public const string Step1Board2 = "点一下「道路」卡片。";
    public const string Step2ObjectivePick = "拖动地图，把起点对准喷泉广场旁亮起来的位置";
    public const string Step2ObjectiveConfirm = "按住起点，沿直线拖到终点，松手后点 ✓ 铺路";
    public const string Step2Isolated = "这段路还没有连到喷泉广场，再点建造按钮，沿广场边亮起来的位置重铺";
    public const string Step2LegacyPick = "在地面上点一下选点，再点确认按钮铺路（绿色格子可铺）";
    public const string Step2LegacyConfirm = "再点一下相同位置确认铺路（可连续铺路）";
    public const string Step3Objective = "已接入喷泉路网！";
    public const string Step3LegacyObjective = "已接入喷泉路网！再点右下角的取消按钮结束连续铺路";
    public const string Step4NeedRoad = "道路还没连到喷泉广场，先沿广场边把路接上";
    public const string Step4NeedHouseMenu = "菜单已打开：点「住宅」选海滨渔屋，建在路边";
    public const string Step4WaitHouse = "海滨渔屋建造中，稍等片刻就会有人入住";
    public const string Step4NeedHouse = "路通了！点右下角建造按钮，从「住宅」选海滨渔屋建在路边";
    public const string Step4NeedShopMenu = "有住宅了：点「商业」选路边摊，让货物变成现金";
    public const string Step4NeedShop = "有住宅了！再点建造按钮，从「商业」选路边摊，让货物变成现金";
    public const string Step4AllSet = "住宅和商铺都在营业啦，稍等片刻就有第一笔收入";

    // R12.3.4 手动经营教程：每一步只指向当前真实按钮
    public const string Step4BuildHouse = "点右下角「建造」，在路边空地盖一间海滨渔屋";
    public const string Step4HouseCat = "选「住宅」分类里的海滨渔屋";
    public const string Step4HouseCard = "点一下「海滨渔屋」卡片";
    public const string Step4HousePage = "左右翻页，找到「海滨渔屋」卡片";
    public const string Step4HousePlace = "拖动地图，把渔屋预览放到路边空地";
    public const string Step4HouseConfirm = "点 ✓ 确认放置渔屋";
    public const string Step4HouseCancelWrong = "先点 ✕ 退出当前预览，再点右下角「建造」选海滨渔屋";
    public const string Step4HouseConstruct = "点一下渔屋工地（{0}/{1}）";
    public const string Step4HouseBusy = "施工中，稍等片刻再点一下渔屋";
    public const string Step4HouseRoadFix = "渔屋没接上路：点「建造」→「道路」接到渔屋门口";
    public const string Step4ShopBuild = "点右下角「建造」，在路边空地盖一个路边摊";
    public const string Step4ShopCat = "选「商业」分类里的路边摊";
    public const string Step4ShopCard = "点一下「路边摊」卡片";
    public const string Step4ShopPage = "左右翻页，找到「路边摊」卡片";
    public const string Step4ShopPlace = "拖动地图，把路边摊预览放到路边空地";
    public const string Step4ShopConfirm = "点 ✓ 确认放置路边摊";
    public const string Step4ShopCancelWrong = "先点 ✕ 退出当前预览，再点右下角「建造」选路边摊";
    public const string Step4ShopConstruct = "点一下路边摊工地（{0}/{1}）";
    public const string Step4ShopBusy = "施工中，稍等片刻再点一下路边摊";
    public const string Step4ShopRoadFix = "路边摊没接上路：点「建造」→「道路」接到摊子门口";
    public const string Step4ShopRestock = "点一下路边摊补货";
    public const string Step4HouseCollect = "点一下渔屋，收下第一笔租金";
    public const string Step4ShopCollect = "点一下路边摊，收下营业款";
    public const string Step4ShopOpen = "路边摊营业中，稍等片刻再点一下路边摊收钱";
    public const string Step4ShopZero = "摊子没卖出去：点一下路边摊结束营业后再补货";
    public const string Step4ShopNoStock = "仓库库存不足，先补货或等农田收获";
    public const string Step4CollectDrop = "点一下掉落的资源，收进资源栏";
}

public static class PrologueDockLayout
{
    public const float BaseScale = 0.62f;
    public const float DockMargin = 14f, DockGap = 16f;
    public const float DockDur = 0.24f;

    public const float ImgW = 1024f, ImgH = 1536f;
    public const float BaseLineX = 120f, BaseLineY = 66f, BaseLineW = 784f, BaseLineStep = 78f, BaseFont = 52f;
    // 牌面白纸在原画中的范围
    public const float SignLeft = 58f, SignRight = 966f, SignTop = 27f, SignBottom = 325f;
    // 收起时文字用更宽的安全区与独立字号，避免立绘缩小后字太小
    public const float DockTextX = 86f, DockTextW = 852f, DockTextCenterY = 144f;
    public const float DockTextTopPad = 40f, DockTextBottomPad = 295f, DockLineMul = 1.22f, DockFontMax = 32f;

    // 菜单展开时：把立绘放进顶部与菜单之间的右上空白，裙摆与标签留 gap
    public static bool PlanDockRect(float canvasW, float canvasH, IList<Rect> obstaclesTopDown, float margin, float gap, out Rect dock)
    {
        dock = new Rect();
        float right = canvasW - margin;
        for (float s = BaseScale; s >= 0.10f; s -= 0.002f)
        {
            float w = ImgW * s, h = ImgH * s;
            float left = right - w;
            if (left < margin) continue;
            float top = margin;
            for (int i = 0; i < obstaclesTopDown.Count; i++)
            {
                Rect o = obstaclesTopDown[i];
                if (left < o.xMax + gap && right > o.xMin - gap && o.yMin < canvasH * 0.4f)
                    top = Mathf.Max(top, o.yMax + gap);
            }
            if (top + h > canvasH - margin) continue;
            bool hit = false;
            for (int i = 0; i < obstaclesTopDown.Count; i++)
            {
                Rect o = obstaclesTopDown[i];
                if (left < o.xMax + gap && right > o.xMin - gap && top < o.yMax + gap && top + h > o.yMin - gap)
                { hit = true; break; }
            }
            if (hit) continue;
            dock = new Rect(left, top, w, h);
            return true;
        }
        return false;
    }

    // maxLineWidthPerPx：文字每 1 号字宽的像素数（按当前字体实测）
    public static void PlanDockText(float dockW, float dockH, float maxLineWidthPerPx, out float font, out Rect line1, out Rect line2)
    {
        float x = DockTextX / ImgW * dockW;
        float availW = DockTextW / ImgW * dockW;
        float centerY = DockTextCenterY / ImgH * dockH;
        float topLimit = DockTextTopPad / ImgH * dockH;
        float bottomLimit = DockTextBottomPad / ImgH * dockH;
        float f = DockFontMax;
        if (maxLineWidthPerPx > 0.0001f) f = Mathf.Min(f, availW * 0.98f / maxLineWidthPerPx);
        if (centerY - f * DockLineMul < topLimit) f = (centerY - topLimit) / DockLineMul;
        if (centerY + f * DockLineMul > bottomLimit) f = (bottomLimit - centerY) / DockLineMul;
        f = Mathf.Max(10f, f);
        float step = f * DockLineMul;
        font = f;
        line1 = new Rect(x, centerY - step, availW, step);
        line2 = new Rect(x, centerY, availW, step);
    }

    public static Rect LerpRect(Rect a, Rect b, float t)
    {
        return new Rect(Mathf.Lerp(a.x, b.x, t), Mathf.Lerp(a.y, b.y, t),
            Mathf.Lerp(a.width, b.width, t), Mathf.Lerp(a.height, b.height, t));
    }
}
