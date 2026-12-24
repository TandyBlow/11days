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

    private static Vector2 ScreenAtFootprintCenter(int x, int y, int w, int h)
    {
        R5MobileUI ui = R5MobileUI.Instance;
        GridSystem grid = ui.Grid;
        Vector3 p0 = grid.GetWorldPosition(x, y);
        Vector3 ex = grid.GetWorldPosition(x + 1, y) - p0;
        Vector3 ey = grid.GetWorldPosition(x, y + 1) - p0;
        return Camera.main.WorldToScreenPoint(p0 + ex * (w * 0.5f) + ey * (h * 0.5f));
    }

    private static Vector2 ScreenAtCell(int x, int y) => ScreenAtFootprintCenter(x, y, 1, 1);

    private static void InjectTap(R5MobileUI ui, Vector2 screen)
    {
        ui.touch.InjectDown(1, screen);
        ui.touch.InjectUp(1, screen);
    }

    private static bool FindRoadSpot(ER3Engine e, bool wantConnected, out Vector2Int cell)
    {
        cell = Vector2Int.zero;
        R5MobileUI ui = R5MobileUI.Instance;
        for (int y = 42; y <= 70; y++)
            for (int x = 14; x <= 48; x++)
            {
                if (!e.CanPlace("road", x, y)) continue;
                bool touch = false;
                for (int dx = 0; dx < 2; dx++)
                    for (int dy = 0; dy < 2; dy++)
                        if (FountainZone.IsAdjacentToPlaza(x + dx, y + dy)) touch = true;
                if (touch != wantConnected) continue;
                Vector2 sc = ScreenAtCell(x, y);
                if (sc.x < 0.12f * Screen.width || sc.x > 0.88f * Screen.width) continue;
                if (sc.y < 0.2f * Screen.height || sc.y > 0.78f * Screen.height) continue;
                if (ui.touch.IsOverUi(sc)) continue;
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
        Vector2 plazaPoint = ScreenAtCell(30, 55);
        foreach (string bid in bids)
        {
            BuildingData data = rt.DataFor(bid, false);
            Assert.IsNotNull(data, "缺少建筑数据 " + bid);
            ui.BeginPlacement(data, null);
            yield return WaitReal(0.25f);
            ui.bm.ExternalSetPreviewAt(plazaPoint);
            yield return null; yield return null;
            Assert.IsFalse(ui.bm.PreviewCanBuild, bid + " 广场内预览应不可建");
            Assert.AreEqual(FountainZone.DenyReason, ui.bm.PreviewDenyReason, bid + " 拒绝文案应统一");
            Assert.IsFalse(ui.placement.ConfirmInteractable, bid + " 确认按钮应不可用");
            Vector2Int pc = ui.bm.PreviewCell;
            Vector2Int fp = ui.bm.PreviewFootprint;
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
                if (e.CanPlace("harbor_hut", x, y)) { legal = new Vector2Int(x, y); break; }
        Assert.GreaterOrEqual(legal.x, 0, "找不到广场外合法位置");
        ui.BeginPlacement(house, null);
        yield return WaitReal(0.25f);
        ui.bm.ExternalSetPreviewAt(ScreenAtFootprintCenter(legal.x, legal.y, house.width, house.height));
        yield return null; yield return null;
        Assert.IsTrue(ui.bm.PreviewCanBuild, "广场外草地应允许建造");
        Assert.IsTrue(ui.placement.ConfirmInteractable, "广场外确认应可用");
        ui.CancelPlacement();
        yield return WaitReal(0.2f);
        if (ui.catalog.IsOpen) ui.catalog.Close();
        ui.touch.InjectMode = false;
    }

    [UnityTest]
    public IEnumerator RoadMode_EdgeHints_BarStates_Intrusion_ExitClearsOverlay()
    {
        yield return LoadR5();
        R5MobileUI ui = R5MobileUI.Instance;
        ER3Engine e = R5Data.Engine;
        BuildingData road = EconomyR3Runtime.Instance.DataFor("road", false);
        Assert.IsNotNull(road);
        ui.BeginPlacement(road, null);
        yield return WaitReal(0.4f);
        Assert.AreEqual(R5PlacementUi.Mode.Road, ui.placement.CurrentMode);
        Assert.IsFalse(ui.placement.RoadHasStart, "进入道路模式不应自动出现起点");
        Assert.AreEqual("从喷泉广场边缘开始铺路吧", ui.placement.RoadHintText);
        Assert.IsTrue(ui.overlay.HasStatic, "道路模式应显示广场外缘接路提示");
        ui.touch.InjectMode = true;

        Vector2Int conn;
        Assert.IsTrue(FindRoadSpot(e, true, out conn), "找不到可接入广场的清晰道路格");
        InjectTap(ui, ScreenAtCell(conn.x, conn.y));
        yield return null; yield return null;
        Assert.AreEqual(conn, ui.placement.RoadStartCell);
        Assert.IsTrue(ui.placement.RoadPathConnected, "贴广场外缘应显示已接入");
        Assert.AreEqual("已接入喷泉路网", ui.placement.RoadTipText);
        Assert.IsTrue(ui.placement.ConfirmInteractable);

        Vector2Int iso;
        Assert.IsTrue(FindRoadSpot(e, false, out iso), "找不到未接入广场的清晰道路格");
        InjectTap(ui, ScreenAtCell(iso.x, iso.y));
        yield return null; yield return null;
        Assert.AreEqual(iso, ui.placement.RoadStartCell);
        Assert.IsFalse(ui.placement.RoadPathConnected, "孤立道路应显示未接入");
        Assert.AreEqual("这段路还没有连到喷泉广场", ui.placement.RoadTipText);

        Vector2 plazaPoint = ScreenAtCell(30, 55);
        Assert.IsFalse(ui.touch.IsOverUi(plazaPoint), "广场中心点击点不应被 UI 遮挡");
        InjectTap(ui, plazaPoint);
        yield return null; yield return null;
        Assert.AreEqual(new Vector2Int(30, 55), ui.placement.RoadStartCell);
        Assert.IsFalse(ui.placement.RoadPathCount == 0);
        Assert.IsFalse(ui.placement.ConfirmInteractable, "压入广场不可确认");
        Assert.AreEqual(FountainZone.DenyReason, ui.placement.ReasonText);
        Assert.AreEqual(FountainZone.DenyReason, ui.placement.RoadReasonText);
        Assert.IsTrue(FountainZone.HitsPlaza(ui.placement.RoadStartCell.x, ui.placement.RoadStartCell.y, 2, 2));

        // 取消退出：清理高亮/辅助叠加与操作栏
        Vector2 cancelSafe;
        Assert.IsTrue(ui.placement.TryGetActionCenterSafe("cancel", out cancelSafe));
        Assert.IsTrue(ClickScreen(ui.SafeToScreen(cancelSafe)));
        yield return WaitReal(0.5f);
        Assert.AreEqual(R5PlacementUi.Mode.None, ui.placement.CurrentMode);
        Assert.IsFalse(ui.placement.RoadBarVisible);
        Assert.IsFalse(ui.overlay.HasStatic, "退出道路模式后应清空辅助叠加");
        ui.touch.InjectMode = false;
    }
}
