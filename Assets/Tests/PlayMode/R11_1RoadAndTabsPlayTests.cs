using System.Collections;
using System.Collections.Generic;
using EconomyR3;
using MobileUIR5;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class R11_1RoadAndTabsPlayTests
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
        GameManager.IsNewGamePlusPending = false;
    }

    [TearDown]
    public void TearDown()
    {
        Time.timeScale = 1f;
        R5MobileUI.ForceOn = false;
        GameManager.IsNewGamePlusPending = false;
        GameManager.ShouldLoadGame = false;
        OverlayPanels.HideAll();
        TestSaveIsolation.EndCase(caseDir);
    }

    private IEnumerator LoadR5(bool ngplus = false)
    {
        GameManager.IsNewGamePlusPending = ngplus;
        R5MobileUI.ForceOn = true;
        SceneManager.LoadScene("SampleScene");
        yield return null;
        float t = 15f;
        while (t > 0f)
        {
            R5MobileUI u = R5MobileUI.Instance;
            if (GameManager.Instance != null && u != null && u.Active && u.HudVisible) break;
            t -= Time.unscaledDeltaTime;
            yield return null;
        }
        R5MobileUI ui = R5MobileUI.Instance;
        Assert.IsNotNull(GameManager.Instance, "GameManager 未初始化");
        Assert.IsNotNull(ui, "R5MobileUI 未初始化");
        Assert.IsTrue(ui.Active, "R5 未接管 HUD");
        Assert.IsTrue(ui.HudVisible, "R5 HUD 不可见");
        if (ui.dayIntro.Visible) ui.dayIntro.HideImmediate();
        GameObject fade = GameObject.Find("FadeScreen");
        if (fade != null) fade.SetActive(false);
        yield return null;
        yield return null;
    }

    private static IEnumerator WaitReal(float seconds)
    {
        float t = 0f;
        while (t < seconds) { t += Time.unscaledDeltaTime; yield return null; }
    }

    private static bool ClickScreen(Vector2 pos)
    {
        if (EventSystem.current == null) return false;
        var ped = new PointerEventData(EventSystem.current) { position = pos, button = PointerEventData.InputButton.Left };
        var hits = new List<RaycastResult>();
        EventSystem.current.RaycastAll(ped, hits);
        if (hits.Count == 0) return false;
        ped.pointerCurrentRaycast = hits[0];
        ped.pointerPressRaycast = hits[0];
        GameObject h = ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, ped, ExecuteEvents.pointerClickHandler);
        return h != null;
    }

    private static Vector2 ScreenAtCell(int x, int y)
    {
        R5MobileUI ui = R5MobileUI.Instance;
        GridSystem grid = ui.Grid;
        Vector3 p0 = grid.GetWorldPosition(x, y);
        Vector3 ex = grid.GetWorldPosition(x + 1, y) - p0;
        Vector3 ey = grid.GetWorldPosition(x, y + 1) - p0;
        return Camera.main.WorldToScreenPoint(p0 + (ex + ey) * 0.5f);
    }

    private static Vector2Int CellAt(Vector2 screen)
    {
        R5MobileUI ui = R5MobileUI.Instance;
        Vector3 g;
        Assert.IsTrue(GroundPicker.TryScreenToGround(Camera.main, screen, out g), "地面拾取失败");
        ui.Grid.GetXY(g, out int x, out int y);
        return new Vector2Int(x, y);
    }

    private static void InjectTap(R5MobileUI ui, Vector2 screen, Vector2 jitter = default(Vector2))
    {
        ui.touch.InjectDown(1, screen);
        if (jitter != Vector2.zero) ui.touch.InjectMove(1, screen + jitter);
        ui.touch.InjectUp(1, screen + jitter);
    }

    private static void InjectDrag(R5MobileUI ui, Vector2 from, Vector2 to)
    {
        ui.touch.InjectDown(1, from);
        ui.touch.InjectMove(1, Vector2.Lerp(from, to, 0.5f));
        ui.touch.InjectMove(1, to);
        ui.touch.InjectUp(1, to);
    }

    private static bool RoadCellLegal(R5MobileUI ui, BuildingData road, int x, int y)
    {
        GridSystem g = ui.Grid;
        if (g == null) return false;
        int w = Mathf.Max(1, road.width), h = Mathf.Max(1, road.height);
        if (x < 0 || y < 0 || x + w > g.width || y + h > g.height) return false;
        EconomyR3Runtime rt = EconomyR3Runtime.Instance;
        if (R5Data.R3 && rt != null) return rt.engine.CanPlace(rt.BaseId(road), x, y);
        return g.CanBuildArea(x, y, w, h) && !FountainZone.HitsInterior(x, y, w, h);
    }

    private static bool OnClearScreen(Vector2 sc)
    {
        return sc.x >= 0.16f * Screen.width && sc.x <= 0.84f * Screen.width
            && sc.y >= 0.24f * Screen.height && sc.y <= 0.76f * Screen.height;
    }

    private static int RoadPathCount(Vector2Int start, Vector2Int end, BuildingData road)
    {
        int w = Mathf.Max(1, road.width), h = Mathf.Max(1, road.height);
        int dx = end.x - start.x, dy = end.y - start.y;
        int nx = Mathf.RoundToInt(dx / (float)w);
        int ny = Mathf.RoundToInt(dy / (float)h);
        if (Mathf.Abs(nx) >= Mathf.Abs(ny)) ny = 0; else nx = 0;
        return Mathf.Max(Mathf.Abs(nx), Mathf.Abs(ny)) + 1;
    }

    private static BuildingData OpenRoadCatalog(R5MobileUI ui)
    {
        ui.touch.InjectMode = true;
        ui.DebugOpenCatalog();
        ui.catalog.OpenAt(5, 0);
        BuildingData road = null;
        for (int i = 0; i < ui.catalog.CardCount && road == null; i++)
        {
            string id; bool unlocked; double cost;
            if (!ui.catalog.TryGetCardItem(i, out id, out unlocked, out cost)) continue;
            BuildingData d = R5Data.DataFor(id, false);
            if (d != null && d.buildingType == BuildingType.Road) road = d;
        }
        Assert.IsNotNull(road, "目录中缺少道路数据");
        return road;
    }

    // 起点格底部锚点（safeRoot 左下角坐标），与旧版跟随按钮的锚点算法一致
    private static Vector2 BottomAnchorSafe(R5MobileUI ui, int x, int y, BuildingData data)
    {
        GridSystem grid = ui.Grid;
        int w = Mathf.Max(1, data.width), h = Mathf.Max(1, data.height);
        Vector3 p0 = grid.GetWorldPosition(x, y);
        Vector3 ex = grid.GetWorldPosition(x + 1, y) - p0;
        Vector3 ey = grid.GetWorldPosition(x, y + 1) - p0;
        Vector3 c0 = p0, c1 = p0 + ex * w, c2 = p0 + ex * w + ey * h, c3 = p0 + ey * h;
        Vector3[] cs = { c0, c1, c2, c3 };
        float meanX = 0f, minY = float.MaxValue;
        for (int i = 0; i < 4; i++)
        {
            Vector2 l;
            Vector3 sp = Camera.main.WorldToScreenPoint(cs[i]);
            Assert.IsTrue(ui.ScreenToSafe(sp, out l), "ScreenToSafe 失败");
            meanX += l.x;
            if (l.y < minY) minY = l.y;
        }
        return new Vector2(meanX * 0.25f, minY);
    }

    private static Vector2 OldFollowScreen(R5MobileUI ui, Vector2 anchor, float dir)
    {
        float off = 90f * ui.Meta.u;
        return ui.SafeToScreen(anchor + new Vector2(dir * off, -off * 0.72f));
    }

    private static bool BarAtBottom(R5MobileUI ui)
    {
        Rect bar;
        if (!ui.placement.RoadBarVisible) return false;
        if (!ui.RectSafe(ui.placement.RoadBarRect, out bar)) return false;
        return bar.yMax <= ui.Meta.H * 0.22f && bar.yMin >= -1f;
    }

    [UnityTest]
    public IEnumerator Road_TapReselect_DragBatch_Endpoint_TapAfterBatch_Invalid_Confirm_Cancel()
    {
        yield return LoadR5();
        R5MobileUI ui = R5MobileUI.Instance;
        BuildingData road = OpenRoadCatalog(ui);
        double unit = R5Data.UnitCost(road);

        // 动态找合法格：A=(ax,ay)、B=(ax+6,ay)、C=(ax+6,ay+6)、L=(ax+10,ay)
        int ax = -1, ay = -1;
        for (int y = ui.Grid.height - 12; y >= 8 && ax < 0; y--)
        {
            for (int x = 6; x <= ui.Grid.width - 18; x++)
            {
                bool ok = RoadCellLegal(ui, road, x, y) && RoadCellLegal(ui, road, x + 6, y)
                    && RoadCellLegal(ui, road, x + 10, y) && RoadCellLegal(ui, road, x + 6, y + 6);
                if (!ok) continue;
                if (!OnClearScreen(ScreenAtCell(x, y)) || !OnClearScreen(ScreenAtCell(x + 6, y))
                    || !OnClearScreen(ScreenAtCell(x + 10, y)) || !OnClearScreen(ScreenAtCell(x + 6, y + 6))
                    || !OnClearScreen(ScreenAtCell(x + 6, y + 8))) continue;
                ax = x; ay = y; break;
            }
        }
        Assert.IsTrue(ax >= 0, "找不到可用于测试的合法道路格");
        float minSep = 205f * ui.Meta.u * ui.CanvasScale;
        Vector2 sA0 = ScreenAtCell(ax, ay), sC0 = ScreenAtCell(ax + 6, ay + 6);
        int badX = -1, badY = -1;
        float bestMin = -1f;
        int illegalSeen = 0;
        for (int y = 0; y < ui.Grid.height; y++)
        {
            for (int x = 0; x < ui.Grid.width; x++)
            {
                if (RoadCellLegal(ui, road, x, y)) continue;
                Vector2 sc = ScreenAtCell(x, y);
                if (sc.x < 0.10f * Screen.width || sc.x > 0.90f * Screen.width) continue;
                if (sc.y < 0.20f * Screen.height || sc.y > 0.80f * Screen.height) continue;
                illegalSeen++;
                float md = Mathf.Min(Vector2.Distance(sc, sA0), Vector2.Distance(sc, sC0));
                if (md > bestMin) { bestMin = md; badX = x; badY = y; }
            }
        }
        Assert.IsTrue(badX >= 0 && bestMin >= minSep,
            "找不到非法道路格 bad=" + badX + "," + badY + " bestMin=" + bestMin + " need=" + minSep
            + " seen=" + illegalSeen + " screen=" + Screen.width + "x" + Screen.height + " a=" + ax + "," + ay);

        Vector2 sA = sA0;
        Vector2Int cA = CellAt(sA);
        Vector2 sB = ScreenAtCell(ax + 6, ay);
        Vector2Int cB = CellAt(sB);
        Vector2 sC = sC0;
        Vector2Int cC = CellAt(sC);
        Vector2 sD = ScreenAtCell(ax + 6, ay + 8);
        Vector2Int cD = CellAt(sD);
        Vector2 sL = ScreenAtCell(ax + 10, ay);
        Vector2Int cL = CellAt(sL);
        Vector2 sBad = ScreenAtCell(badX, badY);
        Vector2Int cBad = CellAt(sBad);
        Assert.AreEqual(new Vector2Int(ax, ay), cA, "地面拾取与格坐标不一致");
        Assert.AreEqual(new Vector2Int(ax + 6, ay), cB, "地面拾取与格坐标不一致");
        Assert.AreEqual(new Vector2Int(ax + 6, ay + 6), cC, "地面拾取与格坐标不一致");
        Assert.AreEqual(new Vector2Int(ax + 10, ay), cL, "地面拾取与格坐标不一致");
        Assert.AreEqual(new Vector2Int(badX, badY), cBad, "地面拾取与格坐标不一致");

        ui.BeginPlacement(road, null);
        yield return WaitReal(0.4f);
        Assert.AreEqual(R5PlacementUi.Mode.Road, ui.placement.CurrentMode, "未进入道路模式");
        Assert.IsFalse(ui.placement.RoadHasStart, "进入道路模式不应自动出现起点");
        Assert.IsFalse(ui.bm.HasPreview, "进入道路模式不应有默认预览");
        // 底部固定操作栏：确认/取消始终可见，未选起点时不可确认
        Assert.IsTrue(ui.placement.ConfirmVisible, "道路模式应在底部操作栏显示确认");
        Assert.IsTrue(ui.placement.CancelVisible, "道路模式应在底部操作栏显示取消");
        Assert.IsFalse(ui.placement.ConfirmInteractable, "没有起点时确认应不可用");
        Assert.IsTrue(BarAtBottom(ui), "道路操作栏应固定在屏幕底部");
        Rect barRect, confirmRect, cancelRect;
        Assert.IsTrue(ui.RectSafe(ui.placement.RoadBarRect, out barRect), "缺少道路操作栏");
        Assert.IsTrue(ui.RectSafe(ui.placement.ConfirmRect, out confirmRect), "缺少确认按钮");
        Assert.IsTrue(ui.RectSafe(ui.placement.CancelRect, out cancelRect), "缺少取消按钮");
        Assert.IsTrue(barRect.Contains(confirmRect.center) && barRect.Contains(cancelRect.center), "确认/取消应在操作栏内");
        Assert.AreEqual(112f * ui.Meta.u, confirmRect.width, 0.6f, "操作栏确认热区大小不符");
        Assert.AreEqual(104f * ui.Meta.u, ui.placement.ConfirmVisualRect.sizeDelta.x, 0.6f, "操作栏确认图标大小不符");
        Assert.IsTrue(cancelRect.xMax <= confirmRect.xMin + 0.5f, "取消与确认不应重叠");

        // 单点 A -> A 处单格
        InjectTap(ui, sA);
        yield return null; yield return null;
        Assert.IsTrue(ui.placement.RoadHasStart, "单点后应出现起点");
        Assert.AreEqual(cA, ui.placement.RoadStartCell, "首次单点起点错误");
        Assert.AreEqual(1, ui.placement.RoadPathCount, "首次单点应为单格预览");
        Assert.AreEqual(unit, ui.placement.RoadPrice, 1e-6, "单格价格错误");
        Assert.IsTrue(ui.placement.ConfirmVisible && ui.placement.ConfirmInteractable,
            "合法单格应可确认 price=" + ui.placement.RoadPrice + " unit=" + unit + " funds=" + R5Data.Funds() + " cell=" + cA + " reason=" + ui.placement.ReasonText);
        // 操作栏固定在底部，远离起点格（旧版跟随按钮距离起点仅约 110u）
        Vector2 cSafe, sASafe;
        Assert.IsTrue(ui.placement.TryGetActionCenterSafe("confirm", out cSafe), "缺少确认按钮");
        ui.ScreenToSafe(sA, out sASafe);
        Assert.Greater(Vector2.Distance(cSafe, sASafe), 150f * ui.Meta.u, "确认按钮不应跟随起点格");

        // 轻微抖动仍算轻点，不触发批量
        InjectTap(ui, sA, new Vector2(3f, 2f));
        yield return null;
        Assert.AreEqual(1, ui.placement.RoadPathCount, "轻点抖动不应触发批量");
        Assert.AreEqual(cA, ui.placement.RoadStartCell, "轻点抖动不应移动起点");

        // 单点 B -> 预览移到 B 单格，不自动连 A-B
        InjectTap(ui, sB);
        yield return null; yield return null;
        Assert.AreEqual(cB, ui.placement.RoadStartCell, "第二次单点起点应为 B");
        Assert.AreEqual(1, ui.placement.RoadPathCount, "单点 B 不应自动连接 A-B");
        Assert.AreEqual(unit, ui.placement.RoadPrice, 1e-6);

        // 按住拖动（从当前预览格 B 按到 C）-> 按下位置为起点，拖动位置为终点，批量预览
        InjectDrag(ui, sB, sC);
        yield return null; yield return null;
        int expectBatch = RoadPathCount(cB, cC, road);
        Assert.GreaterOrEqual(expectBatch, 2, "测试点间距不足");
        Assert.AreEqual(cB, ui.placement.RoadStartCell, "拖动起点应为按下位置");
        Assert.AreEqual(cC, ui.placement.RoadEndCell, "拖动终点应为拖动位置");
        Assert.AreEqual(expectBatch, ui.placement.RoadPathCount, "批量格数不符");
        Assert.AreEqual(unit * expectBatch, ui.placement.RoadPrice, 1e-6, "批量价格不符");
        Assert.IsFalse(ui.placement.RoadDragging, "松手后应结束拖动状态");
        Assert.IsTrue(ui.placement.ConfirmVisible && ui.placement.ConfirmInteractable, "松手后应保留批量预览与可确认状态");

        // 拖终点调整：按在当前终点 C 拖到 D
        InjectDrag(ui, sC, sD);
        yield return null; yield return null;
        Assert.AreEqual(cB, ui.placement.RoadStartCell, "拖终点不应改起点");
        Assert.AreEqual(cD, ui.placement.RoadEndCell, "拖终点应更新终点");
        Assert.AreEqual(RoadPathCount(cB, cD, road), ui.placement.RoadPathCount, "拖终点后格数不符");

        // 拖起点调整：按在当前起点 B 拖到 L
        Assert.AreEqual(cB, CellAt(sB), "按下点应为当前起点");
        InjectDrag(ui, sB, sL);
        yield return null; yield return null;
        Assert.AreEqual(cL, ui.placement.RoadStartCell, "拖起点应更新起点");
        Assert.AreEqual(cD, ui.placement.RoadEndCell, "拖起点不应改终点");
        Assert.AreEqual(RoadPathCount(cL, cD, road), ui.placement.RoadPathCount, "拖起点后格数不符");

        // 批量预览存在时单点其它格 C -> 丢弃旧预览，变为 C 单格
        InjectTap(ui, sC);
        yield return null; yield return null;
        Assert.AreEqual(cC, ui.placement.RoadStartCell, "批量后单点应把起点改到 C");
        Assert.AreEqual(cC, ui.placement.RoadEndCell, "批量后单点应变为单格");
        Assert.AreEqual(1, ui.placement.RoadPathCount, "批量后单点应丢弃旧预览");
        Assert.AreEqual(unit, ui.placement.RoadPrice, 1e-6);

        // 非法位置（喷泉范围）：预览移到该格并在底部操作栏显示原因，不弹回旧起点
        InjectTap(ui, sBad);
        yield return null; yield return null;
        Assert.AreEqual(cBad, ui.placement.RoadStartCell, "非法位置也应移动起点");
        Assert.AreEqual(1, ui.placement.RoadPathCount, "非法位置仍应保留单格预览");
        Assert.IsFalse(ui.placement.ConfirmInteractable, "非法位置确认应不可用");
        Assert.IsFalse(string.IsNullOrEmpty(ui.placement.ReasonText), "非法位置应显示原因 cell=" + cBad + " reason=" + ui.placement.ReasonText);

        // 确认只建造并扣费一次；确认后清空起点/终点但操作栏保留
        InjectTap(ui, sA);
        yield return null; yield return null;
        Assert.IsTrue(ui.placement.ConfirmInteractable, "回到合法格应恢复可确认");
        int placedBefore = ui.Grid.GetAllPlacedObjects().Count;
        double fundsBefore = R5Data.Funds();
        Vector2 confirmSafe;
        Assert.IsTrue(ui.placement.TryGetActionCenterSafe("confirm", out confirmSafe), "缺少确认按钮");
        Assert.IsTrue(ClickScreen(ui.SafeToScreen(confirmSafe)), "确认按钮未响应");
        yield return WaitReal(0.6f);
        Assert.AreEqual(placedBefore + 1, ui.Grid.GetAllPlacedObjects().Count, "确认应只铺 1 格");
        Assert.LessOrEqual(R5Data.Funds(), fundsBefore - unit + 1e-6, "确认应扣费");
        Assert.IsFalse(ui.placement.RoadHasStart, "确认后应清空起点");
        Assert.AreEqual(0, ui.placement.RoadPathCount, "确认后应清空预览");
        Assert.IsTrue(ui.placement.ConfirmVisible, "确认后操作栏应保留");
        Assert.IsFalse(ui.placement.ConfirmInteractable, "确认后应清空起点且确认不可用");
        Assert.AreEqual(R5PlacementUi.Mode.Road, ui.placement.CurrentMode, "确认后应保持连续铺路模式");

        // 取消后重置并退出；重新选择道路不继承旧起点/默认预览
        // 放置后镜头可能完成初始缩放，按当前镜头重新换算屏幕点
        Vector2 sB2 = ScreenAtCell(ax + 6, ay);
        Vector2Int cB2 = CellAt(sB2);
        InjectTap(ui, sB2);
        yield return null; yield return null;
        Assert.AreEqual(cB2, ui.placement.RoadStartCell, "确认后再次单点应重新选起点 cell=" + cB2);
        Vector2 cancelSafe;
        Assert.IsTrue(ui.placement.TryGetActionCenterSafe("cancel", out cancelSafe), "缺少取消按钮");
        Assert.IsTrue(ClickScreen(ui.SafeToScreen(cancelSafe)), "取消按钮未响应");
        yield return WaitReal(0.6f);
        Assert.AreEqual(R5PlacementUi.Mode.None, ui.placement.CurrentMode, "取消后应退出道路模式");
        Assert.IsFalse(ui.placement.RoadHasStart, "取消后应重置起点");
        Assert.AreEqual(0, ui.placement.RoadPathCount, "取消后应清空预览");
        Assert.IsTrue(ui.catalog.IsOpen, "非教学取消后应回到建造菜单");
        Assert.IsFalse(ui.placement.ConfirmVisible, "退出道路模式后应隐藏确认");
        Assert.IsFalse(ui.placement.CancelVisible, "退出道路模式后应隐藏取消");
        Assert.IsFalse(ui.placement.RoadBarVisible, "退出道路模式后应隐藏操作栏");

        ui.BeginPlacement(road, null);
        yield return WaitReal(0.4f);
        Assert.AreEqual(R5PlacementUi.Mode.Road, ui.placement.CurrentMode, "重新进入道路模式失败");
        Assert.IsFalse(ui.placement.RoadHasStart, "重新进入不应继承旧起点");
        Assert.IsFalse(ui.bm.HasPreview, "重新进入不应有默认预览");
        Assert.IsTrue(ui.placement.ConfirmVisible && !ui.placement.ConfirmInteractable, "重新进入应显示禁用状态的确认");
        ui.touch.InjectMode = false;
    }

    // 相邻格（含斜向）重选、旧版跟随按钮遮挡位置重选、起点附近连点不误触
    [UnityTest]
    public IEnumerator Road_AdjacentCells_Reselect_OldButtonPositions_NoMisfire()
    {
        yield return LoadR5();
        R5MobileUI ui = R5MobileUI.Instance;
        BuildingData road = OpenRoadCatalog(ui);
        double unit = R5Data.UnitCost(road);
        ui.catalog.Close();
        yield return WaitReal(0.35f);
        int[] dxs = { -1, 1, 0, 0, -1, -1, 1, 1 };
        int[] dys = { 0, 0, -1, 1, -1, 1, -1, 1 };

        int ax = -1, ay = -1;
        Vector2 oldConfirm = Vector2.zero, oldCancel = Vector2.zero;
        Vector2Int oldConfirmCell = Vector2Int.zero, oldCancelCell = Vector2Int.zero;
        int seenLegal = 0, seenNeighbors = 0, seenOld = 0;
        string diag = "";
        for (int y = 56; y >= 34 && ax < 0; y--)
        {
            for (int x = 20; x <= 48; x++)
            {
                if (!RoadCellLegal(ui, road, x, y)) continue;
                seenLegal++;
                Vector2 center = ScreenAtCell(x, y);
                if (!OnClearScreen(center)) continue;
                bool ok = true;
                for (int k = 0; k < 8 && ok; k++)
                {
                    int nx = x + dxs[k], ny = y + dys[k];
                    if (!RoadCellLegal(ui, road, nx, ny)) { ok = false; break; }
                    Vector2 sc = ScreenAtCell(nx, ny);
                    if (!OnClearScreen(sc) || ui.touch.IsOverUi(sc)) ok = false;
                }
                if (!ok) continue;
                seenNeighbors++;
                Vector2 anchor = BottomAnchorSafe(ui, x, y, road);
                Vector2 oc = OldFollowScreen(ui, anchor, 1f);
                Vector2 ox = OldFollowScreen(ui, anchor, -1f);
                Vector2Int cc = CellAt(oc), xc = CellAt(ox);
                if (string.IsNullOrEmpty(diag))
                    diag = "sample A=(" + x + "," + y + ") center=" + center + " anchor=" + anchor + " oc=" + oc + " ox=" + ox
                        + " cc=" + cc + " xc=" + xc + " clear=" + OnClearScreen(oc) + "/" + OnClearScreen(ox)
                        + " overUi=" + ui.touch.IsOverUi(oc) + "/" + ui.touch.IsOverUi(ox);
                if (cc == new Vector2Int(x, y) || xc == new Vector2Int(x, y)) continue;
                if (cc.x < 0 || cc.y < 0 || cc.x >= ui.Grid.width || cc.y >= ui.Grid.height) continue;
                if (xc.x < 0 || xc.y < 0 || xc.x >= ui.Grid.width || xc.y >= ui.Grid.height) continue;
                if (!OnClearScreen(oc) || !OnClearScreen(ox)) continue;
                if (ui.touch.IsOverUi(oc) || ui.touch.IsOverUi(ox)) continue;
                seenOld++;
                ax = x; ay = y; oldConfirm = oc; oldCancel = ox; oldConfirmCell = cc; oldCancelCell = xc;
                break;
            }
        }
        Assert.IsTrue(ax >= 0, "找不到周边 8 格全合法的测试格 screen=" + Screen.width + "x" + Screen.height
            + " legal=" + seenLegal + " neighbors=" + seenNeighbors + " oldClear=" + seenOld
            + " u=" + ui.Meta.u + " grid=" + ui.Grid.width + "x" + ui.Grid.height + " | " + diag);
        Vector2Int cA = new Vector2Int(ax, ay);
        Assert.AreEqual(cA, CellAt(ScreenAtCell(ax, ay)), "地面拾取与格坐标不一致");

        int placed0 = ui.Grid.GetAllPlacedObjects().Count;
        double funds0 = R5Data.Funds();
        ui.BeginPlacement(road, null);
        yield return WaitReal(0.4f);
        Assert.AreEqual(R5PlacementUi.Mode.Road, ui.placement.CurrentMode, "未进入道路模式");

        // 旧版确认/取消圆覆盖的位置现在应可直接点中网格
        bool oldConfirmOverUi = ui.touch.IsOverUi(oldConfirm);
        bool oldCancelOverUi = ui.touch.IsOverUi(oldCancel);
        Assert.IsFalse(oldConfirmOverUi, "旧确认按钮位置不应再被 UI 遮挡 " + oldConfirm + " cell=" + oldConfirmCell);
        Assert.IsFalse(oldCancelOverUi, "旧取消按钮位置不应再被 UI 遮挡 " + oldCancel + " cell=" + oldCancelCell);

        InjectTap(ui, ScreenAtCell(ax, ay));
        yield return null; yield return null;
        Assert.AreEqual(cA, ui.placement.RoadStartCell, "初始起点错误");
        Assert.AreEqual(1, ui.placement.RoadPathCount);

        // 上下左右与斜向相邻格逐一点击：每次都必须把起点改到该格，且保持单格预览
        for (int k = 0; k < 8; k++)
        {
            int nx = ax + dxs[k], ny = ay + dys[k];
            Vector2 sc = ScreenAtCell(nx, ny);
            Vector2Int expect = new Vector2Int(nx, ny);
            Assert.IsFalse(ui.touch.IsOverUi(sc), "相邻格被 UI 遮挡 " + expect);
            Assert.AreEqual(expect, CellAt(sc), "相邻格屏幕点拾取错误 " + expect);
            InjectTap(ui, sc);
            yield return null; yield return null;
            Assert.AreEqual(expect, ui.placement.RoadStartCell, "相邻格点击未改变起点 " + expect + " now=" + ui.placement.RoadStartCell);
            Assert.AreEqual(expect, ui.placement.RoadEndCell, "相邻格点击应为单格 " + expect);
            Assert.AreEqual(1, ui.placement.RoadPathCount, "相邻格点击不应生成批量 " + expect);
            Assert.AreEqual(unit, ui.placement.RoadPrice, 1e-6, "相邻格单格价格不符 " + expect);
            Assert.IsFalse(ui.placement.RoadDragging, "相邻格点击不应进入拖动 " + expect);
            Assert.IsTrue(ui.placement.ConfirmInteractable, "相邻合法格应可确认 " + expect);
            // 相邻格对应的屏幕点也不应落在操作栏/确认/取消热区内
            Vector2 local;
            ui.ScreenToSafe(sc, out local);
            Rect bar, cr, xr;
            ui.RectSafe(ui.placement.RoadBarRect, out bar);
            ui.RectSafe(ui.placement.ConfirmRect, out cr);
            ui.RectSafe(ui.placement.CancelRect, out xr);
            Assert.IsFalse(bar.Contains(local) || cr.Contains(local) || xr.Contains(local), "相邻格与操作栏热区重叠 " + expect);
        }

        // 起点附近反复点击：不误触确认、不生成批量、不落建筑、不扣费
        int[] seqX = { ax, ax + 1, ax, ax - 1, ax, ax + 1, ax + 1, ax - 1, ax };
        int[] seqY = { ay, ay, ay + 1, ay, ay - 1, ay + 1, ay - 1, ay + 1, ay };
        for (int i = 0; i < seqX.Length; i++)
        {
            InjectTap(ui, ScreenAtCell(seqX[i], seqY[i]));
            yield return null;
        }
        yield return null;
        Assert.AreEqual(new Vector2Int(seqX[seqX.Length - 1], seqY[seqY.Length - 1]), ui.placement.RoadStartCell, "连点后起点应为最后一次点击格");
        Assert.AreEqual(1, ui.placement.RoadPathCount, "连点后应保持单格预览");
        Assert.AreEqual(placed0, ui.Grid.GetAllPlacedObjects().Count, "连点不应生成任何道路");
        Assert.AreEqual(funds0, R5Data.Funds(), 1e-6, "连点不应扣费");

        // 在旧版确认/取消圆所在位置重选起点
        InjectTap(ui, oldConfirm);
        yield return null; yield return null;
        Assert.AreEqual(oldConfirmCell, ui.placement.RoadStartCell, "旧确认按钮位置点击应重选为该格起点");
        Assert.AreEqual(1, ui.placement.RoadPathCount, "旧确认按钮位置点击不应确认铺路");
        Assert.AreEqual(placed0, ui.Grid.GetAllPlacedObjects().Count, "旧确认按钮位置点击不应铺路");
        InjectTap(ui, oldCancel);
        yield return null; yield return null;
        Assert.AreEqual(oldCancelCell, ui.placement.RoadStartCell, "旧取消按钮位置点击应重选为该格起点");
        Assert.AreEqual(R5PlacementUi.Mode.Road, ui.placement.CurrentMode, "旧取消按钮位置点击不应退出道路模式");
        Assert.AreEqual(placed0, ui.Grid.GetAllPlacedObjects().Count, "旧取消按钮位置点击不应铺路");

        // 点击底部操作栏空白处：被操作栏拦截，不应改起点，也不应落到下方网格
        Vector2 barCenterSafe;
        Assert.IsTrue(ui.RectCenterSafe(ui.placement.RoadBarRect, out barCenterSafe), "缺少操作栏");
        Vector2Int startBefore = ui.placement.RoadStartCell;
        InjectTap(ui, ui.SafeToScreen(barCenterSafe));
        yield return null; yield return null;
        Assert.AreEqual(startBefore, ui.placement.RoadStartCell, "点击操作栏不应改变起点");
        Assert.AreEqual(1, ui.placement.RoadPathCount, "点击操作栏不应改变预览");
        Assert.AreEqual(placed0, ui.Grid.GetAllPlacedObjects().Count, "点击操作栏不应铺路");

        ui.touch.InjectMode = false;
    }

    // 缩放等级、地图边缘自动平移、连续建造与操作栏布局
    [UnityTest]
    public IEnumerator Road_Zoom_EdgeAutoPan_ContinuousBuild()
    {
        yield return LoadR5();
        R5MobileUI ui = R5MobileUI.Instance;
        BuildingData road = OpenRoadCatalog(ui);
        double unit = R5Data.UnitCost(road);

        int ax = -1, ay = -1;
        Vector2 centerScr = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
        float bestD = float.MaxValue;
        for (int y = ui.Grid.height - 12; y >= 8; y--)
        {
            for (int x = 6; x <= ui.Grid.width - 8; x++)
            {
                if (!RoadCellLegal(ui, road, x, y)) continue;
                bool ok = true;
                for (int k = 0; k < 4 && ok; k++)
                {
                    int nx = x + (k == 0 ? 1 : k == 1 ? -1 : 0), ny = y + (k == 2 ? 1 : k == 3 ? -1 : 0);
                    if (!RoadCellLegal(ui, road, nx, ny)) ok = false;
                }
                if (!ok) continue;
                Vector2 sc = ScreenAtCell(x, y);
                if (sc.x < 0.32f * Screen.width || sc.x > 0.68f * Screen.width) continue;
                if (sc.y < 0.32f * Screen.height || sc.y > 0.68f * Screen.height) continue;
                if (ui.touch.IsOverUi(sc)) continue;
                float d = Vector2.Distance(sc, centerScr);
                if (d < bestD) { bestD = d; ax = x; ay = y; }
            }
        }
        Assert.IsTrue(ax >= 0, "找不到测试用合法格");

        ui.BeginPlacement(road, null);
        yield return WaitReal(0.4f);
        Assert.AreEqual(R5PlacementUi.Mode.Road, ui.placement.CurrentMode, "未进入道路模式");
        CameraController cc = ui.CameraCtrl;
        Assert.IsNotNull(cc, "缺少 CameraController");
        float baseOrtho = cc.ExternalOrthoSize;

        // 不同缩放等级下，相邻格仍可正常重选且操作栏保持底部固定
        float[] zooms = { 0.85f, 1.15f, 1.0f };
        for (int z = 0; z < zooms.Length; z++)
        {
            float sz = Mathf.Clamp(baseOrtho * zooms[z], cc.MinZoomSize + 0.05f, cc.MaxZoomSize - 0.05f);
            cc.ExternalZoom(sz, new Vector2(Screen.width * 0.5f, Screen.height * 0.5f));
            yield return null; yield return null;
            Assert.AreEqual(sz, cc.ExternalOrthoSize, 0.001f, "缩放未生效");
            Assert.IsTrue(BarAtBottom(ui), "缩放后操作栏应仍在底部");
            bool tapped = false;
            int[] nx = { 0, 1, -1, 0, 0 };
            int[] ny = { 0, 0, 0, 1, -1 };
            for (int k = 0; k < 5 && !tapped; k++)
            {
                int cx = ax + nx[k], cy = ay + ny[k];
                if (!RoadCellLegal(ui, road, cx, cy)) continue;
                Vector2 sc = ScreenAtCell(cx, cy);
                if (!OnClearScreen(sc) || ui.touch.IsOverUi(sc)) continue;
                if (CellAt(sc) != new Vector2Int(cx, cy)) continue;
                InjectTap(ui, sc);
                yield return null; yield return null;
                Assert.AreEqual(new Vector2Int(cx, cy), ui.placement.RoadStartCell, "缩放 " + sz.ToString("F2") + " 后点选起点失败");
                Assert.AreEqual(1, ui.placement.RoadPathCount, "缩放后应为单格预览");
                Assert.IsTrue(ui.placement.ConfirmInteractable, "缩放后合法格应可确认");
                tapped = true;
            }
            Assert.IsTrue(tapped, "缩放 " + sz.ToString("F2") + " 下找不到可点击的相邻合法格");
        }
        cc.ExternalZoom(baseOrtho, new Vector2(Screen.width * 0.5f, Screen.height * 0.5f));
        yield return null; yield return null;

        // 地图边缘自动平移：按住拖动到右侧边缘，镜头平移且终点随平移持续更新
        Vector2 edge = new Vector2(Screen.width * 0.965f, Screen.height * 0.52f);
        Assert.IsFalse(ui.touch.IsOverUi(edge), "右边缘测试点不应被 UI 遮挡");
        Vector2 camBefore = cc.ExternalPosition;
        Vector2Int downCell = CellAt(edge);
        ui.touch.InjectDown(1, edge);
        ui.touch.InjectMove(1, edge + new Vector2(26f, 0f));
        yield return WaitReal(0.8f);
        Vector2 camAfter = cc.ExternalPosition;
        ui.touch.InjectUp(1, edge + new Vector2(26f, 0f));
        yield return null; yield return null;
        Assert.Greater(Vector2.Distance(camBefore, camAfter), 0.02f, "拖到边缘应自动平移镜头");
        Assert.IsFalse(ui.placement.RoadDragging, "松手后应结束拖动");
        Assert.IsTrue(ui.placement.RoadHasStart, "边缘拖动后应保留起点");
        Assert.AreEqual(downCell, ui.placement.RoadStartCell, "边缘拖动起点应为按下格");

        // 连续建造：确认后保持道路模式、操作栏保留并等待下一次选点
        int placedBefore = ui.Grid.GetAllPlacedObjects().Count;
        Vector2Int cell1 = Vector2Int.zero;
        Vector2 sc1 = Vector2.zero;
        bool found1 = false;
        for (int y = ui.Grid.height - 3; y >= 3 && !found1; y--)
            for (int x = 3; x < ui.Grid.width - 3; x++)
            {
                if (!RoadCellLegal(ui, road, x, y)) continue;
                Vector2 sc = ScreenAtCell(x, y);
                if (!OnClearScreen(sc) || ui.touch.IsOverUi(sc) || CellAt(sc) != new Vector2Int(x, y)) continue;
                cell1 = new Vector2Int(x, y); sc1 = sc; found1 = true; break;
            }
        Assert.IsTrue(found1, "找不到连续建造测试格");
        InjectTap(ui, sc1);
        yield return null; yield return null;
        Assert.AreEqual(cell1, ui.placement.RoadStartCell, "连续建造第一格起点错误");
        double fundsBefore = R5Data.Funds();
        Vector2 confirmSafe;
        Assert.IsTrue(ui.placement.TryGetActionCenterSafe("confirm", out confirmSafe), "缺少确认按钮");
        Assert.IsTrue(ClickScreen(ui.SafeToScreen(confirmSafe)), "确认按钮未响应");
        yield return WaitReal(0.5f);
        Assert.AreEqual(placedBefore + 1, ui.Grid.GetAllPlacedObjects().Count, "第一次确认应铺 1 格");
        Assert.LessOrEqual(R5Data.Funds(), fundsBefore - unit + 1e-6, "第一次确认扣费不符");
        Assert.IsFalse(ui.placement.RoadHasStart, "确认后应清空起点");
        Assert.IsTrue(ui.placement.ConfirmVisible && !ui.placement.ConfirmInteractable, "确认后操作栏应保留且确认不可用");
        Assert.IsTrue(BarAtBottom(ui), "确认后操作栏应仍在底部");
        Assert.AreEqual(R5PlacementUi.Mode.Road, ui.placement.CurrentMode, "确认后应保持道路模式");

        // 第二次选另一格并确认
        Vector2Int cell2 = Vector2Int.zero;
        Vector2 sc2 = Vector2.zero;
        bool found2 = false;
        for (int y = ui.Grid.height - 3; y >= 3 && !found2; y--)
            for (int x = 3; x < ui.Grid.width - 3; x++)
            {
                if (new Vector2Int(x, y) == cell1 || !RoadCellLegal(ui, road, x, y)) continue;
                Vector2 sc = ScreenAtCell(x, y);
                if (!OnClearScreen(sc) || ui.touch.IsOverUi(sc) || CellAt(sc) != new Vector2Int(x, y)) continue;
                cell2 = new Vector2Int(x, y); sc2 = sc; found2 = true; break;
            }
        Assert.IsTrue(found2, "找不到连续建造第二格");
        InjectTap(ui, sc2);
        yield return null; yield return null;
        Assert.AreEqual(cell2, ui.placement.RoadStartCell, "连续建造第二格起点错误");
        Assert.IsTrue(ui.placement.ConfirmInteractable, "第二格应可确认");
        double funds2 = R5Data.Funds();
        Assert.IsTrue(ClickScreen(ui.SafeToScreen(confirmSafe)), "第二次确认按钮未响应");
        yield return WaitReal(0.5f);
        Assert.AreEqual(placedBefore + 2, ui.Grid.GetAllPlacedObjects().Count, "第二次确认应再铺 1 格");
        Assert.LessOrEqual(R5Data.Funds(), funds2 - unit + 1e-6, "第二次确认扣费不符");
        Assert.IsFalse(ui.placement.RoadHasStart, "第二次确认后应清空起点");

        // 底部操作栏取消：退出连续铺路
        Vector2 cancelSafe;
        Assert.IsTrue(ui.placement.TryGetActionCenterSafe("cancel", out cancelSafe), "缺少取消按钮");
        Assert.IsTrue(ClickScreen(ui.SafeToScreen(cancelSafe)), "取消按钮未响应");
        yield return WaitReal(0.5f);
        Assert.AreEqual(R5PlacementUi.Mode.None, ui.placement.CurrentMode, "取消后应退出道路模式");
        Assert.IsFalse(ui.placement.RoadHasStart, "取消后应清空起点");
        Assert.IsTrue(ui.catalog.IsOpen, "非教学取消后应回到建造菜单");
        ui.touch.InjectMode = false;
    }

    [UnityTest]
    public IEnumerator Catalog_Tabs_AllCategories_FitInsideArt_SingleLine()
    {
        yield return LoadR5();
        R5MobileUI ui = R5MobileUI.Instance;
        ui.DebugOpenCatalog();
        yield return WaitReal(0.5f);
        Assert.IsTrue(ui.catalog.IsOpen, "图鉴未打开");
        float u = ui.Meta.u;
        float font0 = -1f;
        for (int cat = 0; cat < 6; cat++)
        {
            ui.catalog.OpenAt(cat, 0);
            yield return null; yield return null;
            Assert.AreEqual(cat, ui.catalog.SelectedCat, "分类未选中");
            bool hasPrev = false;
            Rect prevLabel = new Rect();
            for (int i = 0; i < 6; i++)
            {
                Rect bg, label, icon;
                float fontPx, needW;
                Assert.IsTrue(ui.catalog.TryGetTabLayoutSafe(i, out bg, out label, out icon, out fontPx, out needW), "缺少标签布局 " + i);
                string title = R5Data.CategoryTitle(R5Data.Categories[i]);
                float inset = 70f * u;
                Assert.IsTrue(label.xMin >= bg.xMin + inset - 0.5f && label.xMax <= bg.xMax - inset + 0.5f,
                    "标签文字超出可见内框 " + title + " label=" + label + " bg=" + bg);
                Assert.IsTrue(icon.xMin >= bg.xMin + inset - 0.5f && icon.xMax <= bg.xMax - inset + 0.5f, "标签图标超出可见内框 " + title);
                Assert.IsTrue(icon.xMax <= label.xMin + 0.01f, "图标与文字重叠 " + title);
                Assert.IsTrue(label.yMin >= bg.yMin && label.yMax <= bg.yMax, "文字超出标签上下边 " + title);
                Assert.IsTrue(icon.yMin >= bg.yMin && icon.yMax <= bg.yMax, "图标超出标签上下边 " + title);
                if (hasPrev) Assert.IsTrue(label.xMin > prevLabel.xMax, "相邻标签文字重叠 " + title);
                prevLabel = label; hasPrev = true;
                if (font0 < 0f) font0 = fontPx;
                Assert.AreEqual(font0, fontPx, 0.01f, "各分类字号应一致 " + title);
                Assert.IsTrue(label.width >= needW - 0.5f, "文字框宽度不足，出现裁切/省略 " + title + " labelW=" + label.width + " need=" + needW);
                float groupRight = label.xMin + needW;
                Assert.AreEqual(bg.center.x, (icon.xMin + groupRight) * 0.5f, 2.5f, "图标+文字未居中 " + title);
                float padLeft = icon.xMin - (bg.xMin + inset);
                float padRight = (bg.xMax - inset) - groupRight;
                Assert.IsTrue(padLeft >= 8f * u - 0.5f && padRight >= 8f * u - 0.5f, "左右内边距过小 " + title);
            }
        }
        Assert.Greater(font0, 20f * u, "字号过小");
    }

    // NG+ 出现“真建筑”开关后，分类标签仍全部在拱形安全内框中且不与开关/关闭按钮重叠
    [UnityTest]
    public IEnumerator Catalog_Tabs_NgPlus_TrueToggle_FitInsideArt()
    {
        yield return LoadR5(true);
        R5MobileUI ui = R5MobileUI.Instance;
        Assert.IsTrue(R5Data.IsNgPlus(), "NG+ 状态未生效");
        ui.DebugOpenCatalog();
        yield return WaitReal(0.5f);
        Assert.IsTrue(ui.catalog.IsOpen, "图鉴未打开");
        Rect toggle = new Rect();
        bool hasToggle = false;
        List<KeyValuePair<string, Rect>> bounds = ui.CollectLayoutBounds();
        for (int i = 0; i < bounds.Count; i++)
            if (bounds[i].Key == "catalog.truetoggle") { toggle = bounds[i].Value; hasToggle = true; break; }
        Assert.IsTrue(hasToggle, "NG+ 应显示真建筑开关");
        Vector2 closeCenter;
        Assert.IsTrue(ui.catalog.TryGetCloseCenterSafe(out closeCenter), "缺少关闭按钮");
        float u = ui.Meta.u;
        for (int cat = 0; cat < 6; cat++)
        {
            ui.catalog.OpenAt(cat, 0);
            yield return null; yield return null;
            Assert.AreEqual(cat, ui.catalog.SelectedCat, "分类未选中");
            for (int i = 0; i < 6; i++)
            {
                Rect bg, label, icon;
                float fontPx, needW;
                Assert.IsTrue(ui.catalog.TryGetTabLayoutSafe(i, out bg, out label, out icon, out fontPx, out needW), "缺少标签布局 " + i);
                string title = R5Data.CategoryTitle(R5Data.Categories[i]);
                float inset = 70f * u;
                Assert.IsTrue(label.xMin >= bg.xMin + inset - 0.5f && label.xMax <= bg.xMax - inset + 0.5f, "NG+ 标签文字超出可见内框 " + title + " label=" + label + " bg=" + bg);
                Assert.IsTrue(icon.xMin >= bg.xMin + inset - 0.5f && icon.xMax <= bg.xMax - inset + 0.5f, "NG+ 标签图标超出可见内框 " + title);
                Assert.IsTrue(icon.xMax <= label.xMin + 0.01f, "NG+ 图标与文字重叠 " + title);
                Assert.IsTrue(label.width >= needW - 0.5f, "NG+ 文字框宽度不足 " + title);
                Assert.IsTrue(label.xMax <= toggle.xMin - 4f * u, "NG+ 标签文字压到真建筑开关 " + title + " label=" + label + " toggle=" + toggle);
                Assert.IsTrue(label.xMax < closeCenter.x - 56f * u, "NG+ 标签文字压到关闭按钮 " + title);
                Assert.Greater(fontPx, 20f * u, "NG+ 字号过小 " + title);
            }
        }
    }
}
