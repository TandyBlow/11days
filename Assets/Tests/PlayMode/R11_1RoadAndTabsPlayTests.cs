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
        // 锁定首日镜头构图，避免延迟重设
        Day1Composition comp = UnityEngine.Object.FindObjectOfType<Day1Composition>();
        if (comp != null) { comp.StopAllCoroutines(); comp.Apply(Day1Composition.Layout); }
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

    private static IEnumerator PanRoadFootprint(R5MobileUI ui, int x, int y, int w, int h)
    {
        Vector2 centerScr = ui.SafeToScreen(new Vector2(ui.Meta.W * 0.5f, ui.Meta.H * 0.5f));
        Vector3 cw;
        Assert.IsTrue(GroundPicker.TryScreenToGround(Camera.main, centerScr, out cw), "中心地面拾取失败");
        GridSystem grid = ui.Grid;
        Vector3 p0 = grid.GetWorldPosition(x, y);
        Vector3 ex = grid.GetWorldPosition(x + 1, y) - p0;
        Vector3 ey = grid.GetWorldPosition(x, y + 1) - p0;
        Vector3 target = p0 + ex * (w * 0.5f) + ey * (h * 0.5f);
        Assert.IsNotNull(ui.CameraCtrl, "缺少 CameraController");
        ui.CameraCtrl.ExternalPanByWorld(new Vector3(target.x - cw.x, target.y - cw.y, 0f));
        yield return null;
        yield return null;
    }

    private static bool ClickAction(R5MobileUI ui, string which)
    {
        Vector2 c;
        if (!ui.placement.TryGetActionCenterSafe(which, out c)) return false;
        return ClickScreen(ui.SafeToScreen(c));
    }

    private static int CountRoadBuildings(R5MobileUI ui)
    {
        ER3Engine e = R5Data.Engine;
        int n = 0;
        if (e != null)
        {
            foreach (ER3Building b in e.buildings) if (b.is_road) n++;
            return n;
        }
        GridSystem g = ui.Grid;
        if (g != null)
            foreach (PlacedObject po in g.GetAllPlacedObjects())
            {
                BuildingData d = po != null ? po.GetBuildingData() : null;
                if (d != null && d.buildingType == BuildingType.Road) n++;
            }
        return n;
    }

    [UnityTest]
    public IEnumerator Road_StraightDrag_StartLock_Confirm_Charge_Exit()
    {
        yield return LoadR5();
        R5MobileUI ui = R5MobileUI.Instance;
        BuildingData road = OpenRoadCatalog(ui);
        double unit = R5Data.UnitCost(road);
        int rw = Mathf.Max(1, road.width), rh = Mathf.Max(1, road.height);
        Vector2Int start = new Vector2Int(-1, -1), end = new Vector2Int(-1, -1), badEnd = new Vector2Int(-1, -1);
        var expected = new List<Vector2Int>();
        var tmp = new List<Vector2Int>();
        int[][] dirs = { new[] { 1, 0 }, new[] { -1, 0 }, new[] { 0, 1 }, new[] { 0, -1 } };
        for (int y = 20; y <= ui.Grid.height - 12 && start.x < 0; y++)
            for (int x = 8; x <= ui.Grid.width - 16 && start.x < 0; x++)
            {
                if (!RoadCellLegal(ui, road, x, y)) continue;
                for (int di = 0; di < dirs.Length && start.x < 0; di++)
                {
                    int dx = dirs[di][0], dy = dirs[di][1];
                    Vector2Int s = new Vector2Int(x, y), e = new Vector2Int(x + dx * 2 * rw, y + dy * 2 * rh);
                    if (!RoadCellLegal(ui, road, e.x, e.y)) continue;
                    BuildManager.ComputeRoadPathStraight(s, e, rw, rh, tmp);
                    bool ok = tmp.Count == 3;
                    for (int i = 0; ok && i < tmp.Count; i++) ok = RoadCellLegal(ui, road, tmp[i].x, tmp[i].y);
                    if (!ok || R5Data.Funds() + 1e-6 < tmp.Count * unit) continue;
                    Vector2Int b = new Vector2Int(e.x + dx * rw, e.y + dy * rh);
                    if (b.x < 0 || b.y < 0 || b.x + rw > ui.Grid.width || b.y + rh > ui.Grid.height) continue;
                    if (RoadCellLegal(ui, road, b.x, b.y)) continue;
                    start = s; end = e; badEnd = b; expected = new List<Vector2Int>(tmp);
                }
            }
        Assert.GreaterOrEqual(start.x, 0, "找不到合法直线道路起终点");
        Assert.AreEqual(3, expected.Count);

        ui.BeginPlacement(road, null);
        yield return WaitReal(0.4f);
        Assert.AreEqual(R5PlacementUi.Mode.Road, ui.placement.CurrentMode, "未进入道路模式");
        Assert.AreEqual(R123RoadPhase.Start, ui.placement.RoadPhase, "应处于起点阶段");
        Assert.IsFalse(ui.placement.RoadHasStart, "起点阶段不应有锁定起点");
        Assert.IsFalse(ui.placement.RotateVisible, "道路不应显示旋转按钮");
        Assert.IsTrue(ui.placement.ConfirmVisible && ui.placement.CancelVisible, "应显示 ✕/✓");
        Assert.IsTrue(BarAtBottom(ui), "道路信息栏应位于底部");
        Rect barRect, confirmRect;
        Assert.IsTrue(ui.RectSafe(ui.placement.RoadBarRect, out barRect), "缺少道路信息栏");
        Assert.IsTrue(ui.RectSafe(ui.placement.ConfirmRect, out confirmRect), "缺少确认按钮");
        Assert.IsFalse(barRect.Contains(confirmRect.center), "确认按钮应跟随预览上方而非信息栏内");

        yield return PanRoadFootprint(ui, start.x, start.y, rw, rh);
        Assert.AreEqual(start, ui.placement.RoadStartCell, "起点应吸附中心格");
        Assert.AreEqual(1, ui.placement.RoadPathCount, "起点阶段应为单格预览");
        Assert.IsTrue(ui.placement.ConfirmVisible && ui.placement.ConfirmInteractable, "合法起点应可确认");

        double funds0 = R5Data.Funds();
        // 反例：旧统计只看 R3 引擎，legacy 下恒为 0；新统计按网格计数
        Assert.IsNull(R5Data.Engine, "Editor PlayMode 默认 legacy，应无 R3 引擎");
        int roads0 = CountRoadBuildings(ui);
        Assert.IsTrue(ClickAction(ui, "confirm"), "起点确认未响应");
        yield return WaitReal(0.35f);
        Assert.AreEqual(R123RoadPhase.End, ui.placement.RoadPhase, "起点确认后应进入终点阶段");
        Assert.IsTrue(ui.placement.RoadHasStart);
        Assert.AreEqual(start, ui.placement.RoadStartCell, "锁定起点不应改变");
        Assert.AreEqual(roads0, CountRoadBuildings(ui), "锁定起点不应落路");
        Assert.LessOrEqual(R5Data.Funds(), funds0 + 1e-6, "锁定起点不应扣费");
        Assert.IsFalse(ui.placement.MapDragPansCamera, "锁定后不能拖动地图");
        Assert.AreEqual(1, ui.placement.RoadPathCount, "锁定后先回单格预览");

        // 锁定后空白拖动：镜头不动、终点不变（先等镜头停稳）
        float camWait = 0f, camStill = 0f;
        Vector2 camPrev = ui.CameraCtrl.ExternalPosition;
        while (camWait < 3f && camStill < 0.15f)
        {
            yield return null;
            float cdt = Time.unscaledDeltaTime;
            camWait += cdt;
            Vector2 cp = ui.CameraCtrl.ExternalPosition;
            camStill = Vector2.Distance(cp, camPrev) < 0.0005f ? camStill + cdt : 0f;
            camPrev = cp;
        }
        Vector2 camLock = ui.CameraCtrl.ExternalPosition;
        Vector2 blank = FootprintCenterPx(ui, start.x, Mathf.Min(ui.Grid.height - 1, start.y + 5 * rh), 1, 1);
        yield return RoadDragPx(ui, blank, blank + new Vector2(-130f, 70f));
        yield return WaitReal(0.15f);
        Assert.Less(Vector2.Distance(ui.CameraCtrl.ExternalPosition, camLock), 0.001f,
            "锁定后空白拖动不应移动镜头 camLock=" + camLock + " now=" + ui.CameraCtrl.ExternalPosition);
        Assert.AreEqual(start, ui.placement.RoadEndCell, "锁定后空白拖动不应改终点");
        Assert.AreEqual(1, ui.placement.RoadPathCount);

        // 按住起点拖到终点
        Rect sr;
        Assert.IsTrue(ui.placement.TryGetRoadStartSafeRect(out sr), "缺少锁定起点热区");
        Vector2 startPx = ui.SafeToScreen(sr.center);
        Vector2 endPx = FootprintCenterPx(ui, end.x, end.y, rw, rh);
        yield return RoadDragPx(ui, startPx, endPx);
        yield return WaitReal(0.2f);
        Assert.AreEqual(end, ui.placement.RoadEndCell, "终点应吸附拖拽落点格");
        Assert.AreEqual(expected.Count, ui.placement.RoadPathCount, "直线路径格数不符");
        Assert.AreEqual(unit * expected.Count, ui.placement.RoadPrice, 1e-6, "路径总价不符");
        for (int i = 0; i < expected.Count; i++)
            Assert.AreEqual(expected[i], ui.placement.RoadPathCells[i], "路径第 " + i + " 格不符");
        Assert.IsTrue(ui.placement.ConfirmVisible && ui.placement.ConfirmInteractable, "合法终点应可确认");
        Assert.Less(Vector2.Distance(ui.CameraCtrl.ExternalPosition, camLock), 0.001f,
            "拖拽铺路不应移动镜头 camLock=" + camLock + " now=" + ui.CameraCtrl.ExternalPosition);

        // 终点 ✕ 取消整段并退出
        Assert.IsTrue(ClickAction(ui, "cancel"), "终点取消未响应");
        yield return WaitReal(0.45f);
        Assert.AreEqual(R5PlacementUi.Mode.None, ui.placement.CurrentMode, "终点 ✕ 应退出道路模式");
        Assert.AreEqual(GameState.Normal, GameManager.Instance.CurrentState, "终点 ✕ 应退出建造");
        Assert.AreEqual(roads0, CountRoadBuildings(ui), "终点 ✕ 不应落路");
        Assert.LessOrEqual(R5Data.Funds(), funds0 + 1e-6, "终点 ✕ 不应扣费");
        Assert.IsFalse(ui.placement.RoadBarVisible);
        if (ui.catalog.IsOpen) { ui.catalog.Close(); yield return WaitReal(0.25f); }

        // 再进：锁起点 → 非法终点禁用 → 合法终点一次铺完
        ui.BeginPlacement(road, null);
        yield return WaitReal(0.4f);
        yield return PanRoadFootprint(ui, start.x, start.y, rw, rh);
        Assert.AreEqual(start, ui.placement.RoadStartCell);
        Assert.IsTrue(ClickAction(ui, "confirm"), "起点确认未响应");
        yield return WaitReal(0.3f);
        Assert.AreEqual(R123RoadPhase.End, ui.placement.RoadPhase, "二次起点确认应进入终点阶段");
        Assert.IsTrue(ui.placement.TryGetRoadStartSafeRect(out sr));
        startPx = ui.SafeToScreen(sr.center);
        Vector2 badPx = FootprintCenterPx(ui, badEnd.x, badEnd.y, rw, rh);
        yield return RoadDragPx(ui, startPx, badPx);
        yield return WaitReal(0.2f);
        Assert.AreEqual(badEnd, ui.placement.RoadEndCell, "非法终点应跟随拖拽落点");
        Assert.IsFalse(ui.placement.ConfirmInteractable, "非法终点不可确认");
        Assert.IsFalse(string.IsNullOrEmpty(ui.placement.RoadReasonText), "应显示非法原因");
        ClickAction(ui, "confirm");
        yield return WaitReal(0.3f);
        Assert.AreEqual(roads0, CountRoadBuildings(ui), "非法确认不应落路");
        Assert.LessOrEqual(R5Data.Funds(), funds0 + 1e-6, "非法确认不应扣费");
        Assert.AreEqual(R123RoadPhase.End, ui.placement.RoadPhase, "非法确认不应退出终点阶段");

        yield return RoadDragPx(ui, startPx, endPx);
        yield return WaitReal(0.2f);
        Assert.AreEqual(expected.Count, ui.placement.RoadPathCount);
        Assert.IsTrue(ui.placement.ConfirmInteractable);
        Assert.IsTrue(ClickAction(ui, "confirm"), "终点确认未响应");
        yield return WaitReal(0.6f);
        Assert.AreEqual(roads0 + expected.Count, CountRoadBuildings(ui), "应一次铺完整条路");
        double spent = funds0 - R5Data.Funds();
        Assert.LessOrEqual(Mathf.Abs((float)(spent - expected.Count * unit)), (float)(System.Math.Max(0.05, 0.05 + 0.02 * expected.Count)) + 0.12f, "整段只应扣费一次");
        Assert.AreEqual(GameState.Normal, GameManager.Instance.CurrentState, "确认后应退出建造");
        Assert.AreEqual(R5PlacementUi.Mode.None, ui.placement.CurrentMode, "确认后应退出道路模式");
        Assert.IsFalse(ui.bm.InBuildMode, "确认后不应留在建造模式");
        Assert.IsFalse(ui.catalog.IsOpen, "确认后不应自动回到菜单（不连续建造）");
        Assert.IsFalse(ui.placement.RoadBarVisible, "退出后信息栏应隐藏");
        Assert.IsFalse(ui.overlay.HasStatic, "退出后应清空辅助叠加");

        // 重新进入：阶段重置、仍为中心单格预览；起点 ✕ 退出
        ui.BeginPlacement(road, null);
        yield return WaitReal(0.4f);
        Assert.AreEqual(R123RoadPhase.Start, ui.placement.RoadPhase, "重新进入应为起点阶段");
        Assert.IsFalse(ui.placement.RoadHasStart, "重新进入不应继承旧起点");
        Vector2Int centerCell;
        Assert.IsTrue(ui.bm.TryGetCenterPlacementCell(ui.SafeViewportCenterScreen(), out centerCell));
        Assert.AreEqual(centerCell, ui.placement.RoadStartCell, "重新进入起点预览应固定在中心");
        Assert.AreEqual(1, ui.placement.RoadPathCount, "重新进入应为单格中心预览");
        Assert.IsTrue(ClickAction(ui, "cancel"), "起点取消未响应");
        yield return WaitReal(0.5f);
        Assert.AreEqual(R5PlacementUi.Mode.None, ui.placement.CurrentMode, "起点 ✕ 应退出道路模式");
        Assert.AreEqual(GameState.Normal, GameManager.Instance.CurrentState);
        Assert.IsTrue(ui.catalog.IsOpen, "非教学起点 ✕ 应回到菜单");
        ui.touch.InjectMode = false;
    }

    private static Vector2 FootprintCenterPx(R5MobileUI ui, int x, int y, int w, int h)
    {
        GridSystem grid = ui.Grid;
        Vector3 p0 = grid.GetWorldPosition(x, y);
        Vector3 ex = grid.GetWorldPosition(x + 1, y) - p0;
        Vector3 ey = grid.GetWorldPosition(x, y + 1) - p0;
        return Camera.main.WorldToScreenPoint(p0 + ex * (w * 0.5f) + ey * (h * 0.5f));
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

    [UnityTest]
    public IEnumerator Road_Zoom_DragPan_KeepsCenterPreview_AndRotateIgnored()
    {
        yield return LoadR5();
        R5MobileUI ui = R5MobileUI.Instance;
        BuildingData road = OpenRoadCatalog(ui);
        ui.BeginPlacement(road, null);
        yield return WaitReal(0.4f);
        Assert.AreEqual(R5PlacementUi.Mode.Road, ui.placement.CurrentMode);
        CameraController cc = ui.CameraCtrl;
        Assert.IsNotNull(cc, "缺少 CameraController");
        float baseOrtho = cc.ExternalOrthoSize;
        ui.touch.InjectMode = true;

        float[] zooms = { 0.85f, 1.15f, 1.0f };
        for (int z = 0; z < zooms.Length; z++)
        {
            float sz = Mathf.Clamp(baseOrtho * zooms[z], cc.MinZoomSize + 0.05f, cc.MaxZoomSize - 0.05f);
            cc.ExternalZoom(sz, new Vector2(Screen.width * 0.5f, Screen.height * 0.5f));
            yield return null;
            yield return null;
            // ExternalZoom 即时生效，忽略缩放时两条断言都会失败
            Assert.AreEqual(sz, cc.ExternalOrthoSize, 0.001f, "缩放到目标尺寸应生效");
            if (z < 2)
                Assert.Greater(Mathf.Abs(cc.ExternalOrthoSize - baseOrtho), 0.01f, "非 1 倍缩放应改变视野大小");
            Vector2Int centerCell;
            Assert.IsTrue(ui.bm.TryGetCenterPlacementCell(ui.SafeViewportCenterScreen(), out centerCell));
            Assert.AreEqual(centerCell, ui.placement.RoadStartCell, "缩放后起点预览仍应对准中心格");
            Assert.IsTrue(ui.placement.ConfirmVisible, "缩放后按钮应可见");
            Assert.IsFalse(ui.placement.RotateVisible, "道路不显示旋转按钮");
        }
        cc.ExternalZoom(baseOrtho, new Vector2(Screen.width * 0.5f, Screen.height * 0.5f));
        yield return null; yield return null;

        // 单指拖动地图=平移镜头，预览仍停在视口中心
        Vector2 centerScr = ui.SafeToScreen(new Vector2(ui.Meta.W * 0.5f, ui.Meta.H * 0.5f));
        Vector2 camBefore = cc.ExternalPosition;
        ui.touch.InjectDown(1, centerScr);
        yield return null;
        for (int i = 1; i <= 6; i++) { ui.touch.InjectMove(1, centerScr + new Vector2(-18f * i, 7f * i)); yield return null; }
        ui.touch.InjectUp(1, centerScr + new Vector2(-108f, 42f));
        yield return WaitReal(0.15f);
        Assert.Greater(Vector2.Distance(cc.ExternalPosition, camBefore), 0.01f, "拖动应平移镜头");
        Assert.AreEqual(R5PlacementUi.Mode.Road, ui.placement.CurrentMode, "拖动不应退出道路模式");
        Assert.IsFalse(ui.detail.IsOpen, "放置期间拖动/点击空白不应打开详情");
        Vector2Int newCenter;
        Assert.IsTrue(ui.bm.TryGetCenterPlacementCell(ui.SafeViewportCenterScreen(), out newCenter));
        Assert.AreEqual(newCenter, ui.placement.RoadStartCell, "拖动后起点预览仍对准视口中心格");
        Assert.AreEqual(0, ui.touch.PointerCount, "触摸状态应清空");

        // 旋转对道路无效
        int rotBefore = ui.bm.PreviewOrientation & 1;
        ui.placement.RotatePreview();
        yield return null;
        Assert.AreEqual(rotBefore, ui.bm.PreviewOrientation & 1, "道路旋转应无效");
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
