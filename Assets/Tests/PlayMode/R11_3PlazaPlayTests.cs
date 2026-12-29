using System.Collections;
using System.Collections.Generic;
using EconomyR3;
using MobileUIR5;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class R11_3PlazaPlayTests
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
        Time.timeScale = 1f;
        PrologueBridge.ResetAll();
        GameManager.IsNewGamePlusPending = false;
        GameManager.ShouldLoadGame = false;
        EconomyR3Mode.ResetStatics();
        OverlayPanels.HideAll();
        HudDirector.SetHintOverride(null);
    }

    [TearDown]
    public void TearDown()
    {
        Time.timeScale = 1f;
        PrologueBridge.ResetAll();
        GameManager.IsNewGamePlusPending = false;
        GameManager.ShouldLoadGame = false;
        R5MobileUI.ForceOn = false;
        EconomyR3Mode.EditorForceOn = false;
        EconomyR3Mode.ResetStatics();
        OverlayPanels.HideAll();
        HudDirector.SetHintOverride(null);
        TestSaveIsolation.EndCase(caseDir);
    }

    private IEnumerator LoadR5()
    {
        EconomyR3Mode.ResetStatics();
        EconomyR3Mode.EditorForceOn = true;
        GameManager.IsNewGamePlusPending = false;
        R5MobileUI.ForceOn = true;
        SceneManager.LoadScene("SampleScene");
        yield return null;
        float t = 20f;
        while (t > 0f)
        {
            R5MobileUI u = R5MobileUI.Instance;
            if (GameManager.Instance != null && u != null && u.Active && u.HudVisible && R5Data.R3) break;
            t -= Time.unscaledDeltaTime;
            yield return null;
        }
        R5MobileUI ui = R5MobileUI.Instance;
        Assert.IsNotNull(ui, "R5 未初始化");
        Assert.IsTrue(ui.Active && ui.HudVisible, "R5 HUD 不可见");
        Assert.IsTrue(R5Data.R3 && R5Data.Engine != null, "R3 引擎未启动");
        Assert.IsNotNull(R5Data.Engine.fountain, "喷泉缺失");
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

    private static Vector3 FootprintCenterWorld(R5MobileUI ui, int x, int y, int w, int h)
    {
        GridSystem grid = ui.Grid;
        Vector3 p0 = grid.GetWorldPosition(x, y);
        Vector3 ex = grid.GetWorldPosition(x + 1, y) - p0;
        Vector3 ey = grid.GetWorldPosition(x, y + 1) - p0;
        return p0 + ex * (w * 0.5f) + ey * (h * 0.5f);
    }

    private static IEnumerator PanFootprintToCenter(R5MobileUI ui, int x, int y, int w, int h)
    {
        Vector2 centerScr = ui.SafeToScreen(new Vector2(ui.Meta.W * 0.5f, ui.Meta.H * 0.5f));
        Vector3 centerWorld;
        Assert.IsTrue(GroundPicker.TryScreenToGround(Camera.main, centerScr, out centerWorld), "中心地面拾取失败");
        Vector3 target = FootprintCenterWorld(ui, x, y, w, h);
        Assert.IsNotNull(ui.CameraCtrl, "缺少 CameraController");
        ui.CameraCtrl.ExternalPanByWorld(new Vector3(target.x - centerWorld.x, target.y - centerWorld.y, 0f));
        yield return null;
        yield return null;
    }

    private static bool ClickAction(R5MobileUI ui, string which)
    {
        Vector2 c;
        if (!ui.placement.TryGetActionCenterSafe(which, out c)) return false;
        return ClickScreen(ui.SafeToScreen(c));
    }

    private static bool FindRoadSpot(ER3Engine e, bool wantConnected, out Vector2Int cell)
    {
        cell = Vector2Int.zero;
        for (int y = 42; y <= 70; y++)
            for (int x = 14; x <= 48; x++)
            {
                if (!e.CanPlace("road", x, y)) continue;
                bool touch = false;
                for (int dx = 0; dx < 2; dx++)
                    for (int dy = 0; dy < 2; dy++)
                        if (FountainZone.IsAdjacentToPlaza(x + dx, y + dy)) touch = true;
                if (touch != wantConnected) continue;
                cell = new Vector2Int(x, y);
                return true;
            }
        return false;
    }

    [UnityTest]
    public IEnumerator PlazaBan_PreviewDenied_AllTypes_OutsideAllowed()
    {
        yield return LoadR5();
        R5MobileUI ui = R5MobileUI.Instance;
        EconomyR3Runtime rt = EconomyR3Runtime.Instance;
        ER3Engine e = rt.engine;
        string[] bids = { "harbor_hut", "stall", "farm", "lamp", "big_tree", "road" };
        Vector2Int plaza = FountainZone.InteriorCells[0];
        foreach (string bid in bids)
        {
            BuildingData data = rt.DataFor(bid, false);
            Assert.IsNotNull(data, "缺少建筑数据 " + bid);
            ui.BeginPlacement(data, null);
            yield return WaitReal(0.25f);
            Vector2Int fp0 = ui.bm.PreviewFootprint;
            yield return PanFootprintToCenter(ui, plaza.x, plaza.y, fp0.x, fp0.y);
            Assert.IsFalse(ui.bm.PreviewCanBuild, bid + " 广场内预览应不可建");
            Assert.AreEqual(FountainZone.DenyReason, ui.bm.PreviewDenyReason, bid + " 拒绝文案应统一");
            Assert.IsFalse(ui.placement.ConfirmInteractable, bid + " 确认按钮应不可用");
            Vector2Int pc = ui.bm.PreviewCell;
            Vector2Int fp = ui.bm.PreviewFootprint;
            Assert.AreEqual(plaza, pc, bid + " 预览应吸附在中心最近格");
            Assert.IsTrue(FountainZone.HitsPlaza(pc.x, pc.y, fp.x, fp.y), bid + " 预览占地应压入广场");
            Assert.IsFalse(e.CanPlace(bid, pc.x, pc.y, -1, 0), bid + " 引擎应拒绝");
            ui.CancelPlacement();
            yield return WaitReal(0.2f);
            if (ui.catalog.IsOpen) ui.catalog.Close();
            yield return null;
        }

        // 广场外草地：同尺寸建筑可正常预览
        BuildingData house = rt.DataFor("harbor_hut", false);
        Vector2Int legal = new Vector2Int(-1, -1);
        for (int y = 40; y < 90 && legal.x < 0; y++)
            for (int x = 4; x < 60; x++)
                if (e.CanPlace("harbor_hut", x, y) && rt.CanPlaceBuildingRot(house, x, y, 0)) { legal = new Vector2Int(x, y); break; }
        Assert.GreaterOrEqual(legal.x, 0, "找不到广场外合法位置");
        ui.BeginPlacement(house, null);
        yield return WaitReal(0.25f);
        Vector2Int hfp = ui.bm.PreviewFootprint;
        yield return PanFootprintToCenter(ui, legal.x, legal.y, hfp.x, hfp.y);
        Assert.AreEqual(legal, ui.bm.PreviewCell, "预览应吸附到目标格");
        Assert.IsTrue(ui.bm.PreviewCanBuild, "广场外草地应允许建造");
        Assert.IsTrue(ui.placement.ConfirmInteractable, "广场外确认应可用");
        ui.CancelPlacement();
        yield return WaitReal(0.2f);
        if (ui.catalog.IsOpen) ui.catalog.Close();
    }

    [UnityTest]
    public IEnumerator RoadMode_TwoPhase_StartLock_PathStates_ReturnStart_ExitClearsOverlay()
    {
        yield return LoadR5();
        R5MobileUI ui = R5MobileUI.Instance;
        ER3Engine e = R5Data.Engine;
        BuildingData road = EconomyR3Runtime.Instance.DataFor("road", false);
        Assert.IsNotNull(road);
        int rw = Mathf.Max(1, road.width), rh = Mathf.Max(1, road.height);
        ui.BeginPlacement(road, null);
        yield return WaitReal(0.4f);
        Assert.AreEqual(R5PlacementUi.Mode.Road, ui.placement.CurrentMode);
        Assert.AreEqual(R123RoadPhase.Start, ui.placement.RoadPhase, "进入道路模式应为起点阶段");
        Assert.IsFalse(ui.placement.RoadHasStart, "起点阶段不应有锁定起点");
        Assert.AreEqual(R123PlacementConfig.RoadStartHint, ui.placement.RoadHintText);
        Assert.IsTrue(ui.placement.RoadBarVisible, "道路信息栏应显示");
        Assert.IsTrue(ui.overlay.HasStatic, "起点阶段应显示接路提示");
        Assert.IsTrue(ui.placement.ConfirmVisible && ui.placement.CancelVisible, "起点阶段应显示 ✕/✓");
        Assert.IsFalse(ui.placement.RotateVisible, "道路模式不应显示旋转按钮");

        Vector2Int conn;
        Assert.IsTrue(FindRoadSpot(e, true, out conn), "找不到可接入广场的清晰道路格");
        yield return PanFootprintToCenter(ui, conn.x, conn.y, rw, rh);
        Assert.AreEqual(conn, ui.placement.RoadStartCell, "起点预览应吸附到中心格");
        Assert.IsTrue(ui.placement.RoadPathCount == 1, "起点阶段应为单格预览");
        Assert.IsTrue(ui.placement.ConfirmInteractable, "合法起点应可锁定");
        double fundsBeforeLock = R5Data.Funds();
        int roadsBeforeLock = 0;
        foreach (ER3Building b in e.buildings) if (b.is_road) roadsBeforeLock++;
        Assert.IsTrue(ClickAction(ui, "confirm"), "起点确认按钮未响应");
        yield return WaitReal(0.35f);
        Assert.AreEqual(R123RoadPhase.End, ui.placement.RoadPhase, "点 ✓ 后应进入终点阶段");
        Assert.IsTrue(ui.placement.RoadHasStart, "起点应已锁定");
        Assert.AreEqual(conn, ui.placement.RoadStartCell, "锁定起点格不变");
        Assert.IsTrue(ui.placement.RoadPathConnected, "贴广场外缘应显示已接入");
        Assert.AreEqual("已接入喷泉路网", ui.placement.RoadTipText);
        Assert.IsTrue(ui.placement.ConfirmInteractable, "单格合法路径应可确认");
        int roadsAfterLock = 0;
        foreach (ER3Building b in e.buildings) if (b.is_road) roadsAfterLock++;
        Assert.AreEqual(roadsBeforeLock, roadsAfterLock, "锁定起点不应落路");
        Assert.LessOrEqual(R5Data.Funds(), fundsBeforeLock + 1e-6, "锁定起点不应扣费");

        Vector2Int plaza = FountainZone.InteriorCells[0];
        yield return PanFootprintToCenter(ui, plaza.x, plaza.y, rw, rh);
        Assert.AreEqual(plaza, ui.placement.RoadEndCell, "终点应跟随视口中心格");
        Assert.IsFalse(ui.placement.ConfirmInteractable, "压入广场的路径不可确认");
        Assert.AreEqual(FountainZone.DenyReason, ui.placement.ReasonText);
        Assert.AreEqual(FountainZone.DenyReason, ui.placement.RoadReasonText);

        // 终点 ✕ 回起点阶段并保留原起点格
        Assert.IsTrue(ClickAction(ui, "cancel"), "终点取消按钮未响应");
        yield return WaitReal(0.4f);
        Assert.AreEqual(R123RoadPhase.Start, ui.placement.RoadPhase, "终点 ✕ 应返回起点阶段");
        Assert.IsFalse(ui.placement.RoadHasStart);
        Assert.AreEqual(conn, ui.placement.RoadStartCell, "返回起点阶段应保留原起点格");
        Assert.IsTrue(ui.placement.ConfirmVisible && ui.placement.CancelVisible, "应重新显示起点 ✕/✓");

        // 起点 ✕ 退出并清理
        Assert.IsTrue(ClickAction(ui, "cancel"), "起点取消按钮未响应");
        yield return WaitReal(0.5f);
        Assert.AreEqual(R5PlacementUi.Mode.None, ui.placement.CurrentMode);
        Assert.IsFalse(ui.placement.RoadBarVisible);
        Assert.IsFalse(ui.overlay.HasStatic, "退出道路模式后应清空辅助叠加");
        Assert.IsTrue(ui.placement.RoadPhase == R123RoadPhase.Start, "退出后阶段应重置为起点");
    }
}
