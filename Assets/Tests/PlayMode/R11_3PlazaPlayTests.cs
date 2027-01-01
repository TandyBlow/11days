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
        // 锁定首日镜头构图，避免延迟重设
        Day1Composition comp = UnityEngine.Object.FindObjectOfType<Day1Composition>();
        if (comp != null) { comp.StopAllCoroutines(); comp.Apply(Day1Composition.Layout); }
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
    public IEnumerator RoadMode_TwoPhase_StraightDrag_EndCancelExits_StartCancelExits()
    {
        yield return LoadR5();
        R5MobileUI ui = R5MobileUI.Instance;
        ER3Engine e = R5Data.Engine;
        ui.touch.InjectMode = true;
        BuildingData road = EconomyR3Runtime.Instance.DataFor("road", false);
        Assert.IsNotNull(road);
        int rw = Mathf.Max(1, road.width), rh = Mathf.Max(1, road.height);
        ui.BeginPlacement(road, null);
        yield return WaitReal(0.4f);
        Assert.AreEqual(R5PlacementUi.Mode.Road, ui.placement.CurrentMode);
        Assert.AreEqual(R123RoadPhase.Start, ui.placement.RoadPhase, "进入道路模式应为起点阶段");
        Assert.IsFalse(ui.placement.RoadHasStart, "起点阶段不应有锁定起点");
        Assert.IsTrue(ui.placement.RoadBarVisible, "道路信息栏应显示");
        Assert.IsTrue(ui.placement.ConfirmVisible && ui.placement.CancelVisible, "起点阶段应显示 ✕/✓");
        Assert.IsFalse(ui.placement.RotateVisible, "道路模式不应显示旋转按钮");

        // 广场内起点显示拒绝原因
        Vector2Int plaza0 = FountainZone.InteriorCells[0];
        yield return PanFootprintToCenter(ui, plaza0.x, plaza0.y, rw, rh);
        Assert.AreEqual(plaza0, ui.placement.RoadStartCell, "广场内应吸附到中心格");
        Assert.IsFalse(ui.bm.PreviewCanBuild, "广场内起点应不可建");
        Assert.IsFalse(ui.placement.ConfirmInteractable, "广场内起点不可确认");
        Assert.AreEqual(FountainZone.DenyReason, ui.placement.RoadHintText, "广场内起点应显示拒绝原因");
        Assert.AreNotEqual(R123PlacementConfig.RoadStartHint, ui.placement.RoadHintText, "非法起点不应显示通用起点提示");

        // 合法起点恢复通用提示且可确认
        Vector2Int conn;
        Assert.IsTrue(FindRoadSpot(e, true, out conn), "找不到可接入广场的清晰道路格");
        yield return PanFootprintToCenter(ui, conn.x, conn.y, rw, rh);
        Assert.AreEqual(conn, ui.placement.RoadStartCell, "起点预览应吸附到中心格");
        Assert.IsTrue(ui.placement.RoadPathCount == 1, "起点阶段应为单格预览");
        Assert.IsTrue(ui.bm.PreviewCanBuild, "合法起点应可建");
        Assert.IsTrue(ui.placement.ConfirmInteractable, "合法起点应可锁定");
        Assert.AreEqual(R123PlacementConfig.RoadStartHint, ui.placement.RoadHintText, "合法起点应显示通用起点提示");
        Assert.AreNotEqual(FountainZone.DenyReason, ui.placement.RoadHintText, "合法起点不应显示拒绝原因");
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
        Assert.IsFalse(ui.placement.MapDragPansCamera, "锁定后不应再拖动镜头");
        int roadsAfterLock = 0;
        foreach (ER3Building b in e.buildings) if (b.is_road) roadsAfterLock++;
        Assert.AreEqual(roadsBeforeLock, roadsAfterLock, "锁定起点不应落路");
        Assert.LessOrEqual(R5Data.Funds(), fundsBeforeLock + 1e-6, "锁定起点不应扣费");

        Rect startRect;
        Assert.IsTrue(ui.placement.TryGetRoadStartSafeRect(out startRect), "缺少锁定起点热区");
        Vector2 startPx = ui.SafeToScreen(startRect.center);
        Vector2Int bad = FindIllegalRoadEnd(e, conn, rw, rh);
        Assert.GreaterOrEqual(bad.x, 0, "找不到邻近非法终点");
        Vector3 badSp = Camera.main.WorldToScreenPoint(FootprintCenterWorld(ui, bad.x, bad.y, rw, rh));
        yield return RoadDragPx(ui, startPx, new Vector2(badSp.x, badSp.y));
        yield return WaitReal(0.2f);
        Assert.AreEqual(bad, ui.placement.RoadEndCell, "终点应跟随拖拽位置");
        Assert.IsFalse(ui.placement.ConfirmInteractable, "非法终点不可确认");
        Assert.IsFalse(string.IsNullOrEmpty(ui.placement.RoadReasonText), "应显示非法原因");
        if (FountainZone.HitsInterior(bad.x, bad.y, rw, rh))
            Assert.AreEqual(FountainZone.DenyReason, ui.placement.RoadReasonText);
        double fundsBad = R5Data.Funds();
        int roadsBad = 0;
        foreach (ER3Building b in e.buildings) if (b.is_road) roadsBad++;
        ClickAction(ui, "confirm");
        yield return WaitReal(0.3f);
        int roadsBad2 = 0;
        foreach (ER3Building b in e.buildings) if (b.is_road) roadsBad2++;
        Assert.AreEqual(roadsBad, roadsBad2, "非法终点确认不应落路");
        Assert.LessOrEqual(R5Data.Funds(), fundsBad + 1e-6, "非法终点确认不应扣费");
        Assert.AreEqual(R123RoadPhase.End, ui.placement.RoadPhase, "非法确认不应退出终点阶段");

        // 终点 ✕：取消整条道路并退出
        Assert.IsTrue(ClickAction(ui, "cancel"), "终点取消按钮未响应");
        yield return WaitReal(0.45f);
        Assert.AreEqual(R5PlacementUi.Mode.None, ui.placement.CurrentMode, "终点 ✕ 应退出道路模式");
        Assert.AreEqual(GameState.Normal, GameManager.Instance.CurrentState, "终点 ✕ 应退出建造");
        Assert.IsFalse(ui.placement.RoadBarVisible);
        Assert.IsFalse(ui.overlay.HasStatic, "退出道路模式后应清空辅助叠加");
        Assert.AreEqual(R123RoadPhase.Start, ui.placement.RoadPhase, "退出后阶段应重置为起点");
        int roadsEnd = 0;
        foreach (ER3Building b in e.buildings) if (b.is_road) roadsEnd++;
        Assert.AreEqual(roadsBeforeLock, roadsEnd, "终点 ✕ 不应落路");
        Assert.LessOrEqual(R5Data.Funds(), fundsBeforeLock + 1e-6, "终点 ✕ 不应扣费");
        if (ui.catalog.IsOpen) ui.catalog.Close();
        yield return WaitReal(0.2f);
        ui.touch.InjectMode = false;
    }

    private static Vector2Int FindIllegalRoadEnd(ER3Engine e, Vector2Int start, int rw, int rh)
    {
        int[][] steps = { new[] { 1, 0 }, new[] { -1, 0 }, new[] { 0, 1 }, new[] { 0, -1 } };
        for (int n = 1; n <= 3; n++)
            for (int i = 0; i < steps.Length; i++)
            {
                int bx = start.x + steps[i][0] * rw * n, by = start.y + steps[i][1] * rh * n;
                if (bx < 0 || by < 0 || bx + rw > e.w || by + rh > e.h) continue;
                if (e.CanPlace("road", bx, by)) continue;
                return new Vector2Int(bx, by);
            }
        return new Vector2Int(-1, -1);
    }

    private static IEnumerator RoadDragPx(R5MobileUI ui, Vector2 from, Vector2 to)
    {
        ui.touch.InjectDown(1, from);
        yield return null;
        for (int i = 1; i <= 6; i++) { ui.touch.InjectMove(1, Vector2.Lerp(from, to, i / 6f)); yield return null; }
        ui.touch.InjectUp(1, to);
        yield return null;
        yield return null;
    }
}
