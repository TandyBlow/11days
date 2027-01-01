using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using EconomyR3;
using MobileUIR5;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class R11_2TutorialLayoutPlayTests
{
    private string caseDir;

    // PrologueHandoff / PrologueOnboardingRig 在默认程序集，测试程序集用反射读取运行时状态
    private static Type handoffType;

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

    private static Type FindType(string name)
    {
        foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
        {
            Type t = a.GetType(name, false);
            if (t != null) return t;
        }
        return null;
    }

    private static Component Handoff
    {
        get
        {
            if (handoffType == null) handoffType = FindType("PrologueHandoff");
            return handoffType != null ? UnityEngine.Object.FindFirstObjectByType(handoffType) as Component : null;
        }
    }

    private static T Prop<T>(object o, string name)
    {
        Assert.IsNotNull(o, "对象为空: " + name);
        PropertyInfo p = o.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
        Assert.IsNotNull(p, "缺少属性 " + name);
        return (T)p.GetValue(o);
    }

    private static object Field(object o, string name)
    {
        Assert.IsNotNull(o, "对象为空: " + name);
        FieldInfo f = o.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);
        Assert.IsNotNull(f, "缺少字段 " + name);
        return f.GetValue(o);
    }

    private static T Call<T>(object o, string name, params object[] args)
    {
        Assert.IsNotNull(o, "对象为空: " + name);
        MethodInfo m = o.GetType().GetMethod(name, BindingFlags.Public | BindingFlags.Instance);
        Assert.IsNotNull(m, "缺少方法 " + name);
        return (T)m.Invoke(o, args);
    }

    private static object Rig => Field(Handoff, "rig");
    private static Rect RigRect() => Call<Rect>(Handoff, "RigRectScreen", true);
    private static bool BoardLineFits(int i) => Call<bool>(Handoff, "RigBoardLineFits", i);
    private static Vector4 BoardLineNorm(int i) => Call<Vector4>(Handoff, "RigBoardLineNormRect", i);
    private static float BoardFontPx()
    {
        object rig = Rig;
        if (rig == null) return 0f;
        TextMeshProUGUI t = (TextMeshProUGUI)rig.GetType().GetProperty("BoardLine1").GetValue(rig);
        return t != null ? t.fontSize : 0f;
    }

    private static bool TryGlow(out Rect r)
    {
        r = new Rect();
        object h = Handoff;
        if (h == null) return false;
        MethodInfo m = h.GetType().GetMethod("TryGetGlowScreenRect", BindingFlags.Public | BindingFlags.Instance);
        object[] a = { null };
        bool ok = (bool)m.Invoke(h, a);
        r = (Rect)a[0];
        return ok;
    }

    private static IEnumerator WaitReal(float seconds)
    {
        float t = 0f;
        while (t < seconds) { t += Time.unscaledDeltaTime; yield return null; }
    }

    private IEnumerator LoadTutorial(bool ngplus)
    {
        // 先清掉上一用例的序章宿主，等 Destroy 生效再进场，避免拿到已被销毁的 PrologueHost
        Component old = Handoff;
        if (old != null) UnityEngine.Object.Destroy(old.gameObject);
        yield return null;
        yield return null;
        EconomyR3Mode.ResetStatics();
        EconomyR3Mode.EditorForceOn = true;
        GameManager.IsNewGamePlusPending = ngplus;
        GameManager.ShouldLoadGame = false;
        PrologueBridge.ResetAll();
        PrologueBridge.TailActive = true;
        PrologueBridge.SessionActive = true;
        PrologueBridge.TutorialActive = true;
        PrologueBridge.TutorialRoadTab = true;
        PrologueBridge.SkippedStory = true;
        R5MobileUI.ForceOn = true;
        SceneManager.LoadScene("SampleScene");
        yield return null;
        float t = 20f;
        while (t > 0f)
        {
            Component h = Handoff;
            R5MobileUI u = R5MobileUI.Instance;
            if (h != null && Prop<bool>(h, "TutorialStarted") && u != null && u.Active && u.HudVisible) break;
            t -= Time.unscaledDeltaTime;
            yield return null;
        }
        Component hand = Handoff;
        Assert.IsNotNull(hand, "PrologueHandoff 未创建");
        Assert.IsTrue(Prop<bool>(hand, "TutorialStarted"), "教程未开始");
        R5MobileUI ui = R5MobileUI.Instance;
        Assert.IsNotNull(ui, "R5 未创建");
        // 锁定首日镜头构图，避免延迟重设
        Day1Composition comp = UnityEngine.Object.FindObjectOfType<Day1Composition>();
        if (comp != null) { comp.StopAllCoroutines(); comp.Apply(Day1Composition.Layout); }
        if (ui.dayIntro.Visible) ui.dayIntro.HideImmediate();
        GameObject fade = GameObject.Find("FadeScreen");
        if (fade != null) fade.SetActive(false);
        yield return WaitReal(0.7f);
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

    private static Rect ScreenRect(RectTransform rt)
    {
        Vector3[] c = new Vector3[4];
        rt.GetWorldCorners(c);
        Vector2 mn = new Vector2(float.MaxValue, float.MaxValue), mx = new Vector2(float.MinValue, float.MinValue);
        for (int i = 0; i < 4; i++)
        {
            Vector2 sp = RectTransformUtility.WorldToScreenPoint(null, c[i]);
            mn = Vector2.Min(mn, sp);
            mx = Vector2.Max(mx, sp);
        }
        return Rect.MinMaxRect(mn.x, mn.y, mx.x, mx.y);
    }

    private static Rect SafeRectToScreen(R5MobileUI ui, Rect r)
    {
        Vector2 a = ui.SafeToScreen(new Vector2(r.xMin, r.yMin));
        Vector2 b = ui.SafeToScreen(new Vector2(r.xMax, r.yMax));
        return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
    }

    private static bool TryBound(R5MobileUI ui, string key, out Rect screen)
    {
        screen = new Rect();
        List<KeyValuePair<string, Rect>> b = ui.CollectLayoutBounds();
        for (int i = 0; i < b.Count; i++)
            if (b[i].Key == key) { screen = SafeRectToScreen(ui, b[i].Value); return true; }
        return false;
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

    private static void InjectTap(R5MobileUI ui, Vector2 screen)
    {
        ui.touch.InjectDown(1, screen);
        ui.touch.InjectUp(1, screen);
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

    private static float CanvasScale() => Screen.height / 1080f;

    // 检查当前帧：举牌立绘不压任何实际渲染的界面，牌面文字可读且在牌内
    private static void AssertDockedBoardClear(Component hand, R5MobileUI ui, string tag)
    {
        Rect board = RigRect();
        Assert.Greater(board.width, 20f, tag + " 立绘不可见");
        float cs = CanvasScale();
        Assert.GreaterOrEqual(board.xMin, -1f, tag + " 立绘出左框");
        Assert.LessOrEqual(board.xMax, Screen.width + 1f, tag + " 立绘出右框");
        Assert.GreaterOrEqual(board.yMin, -1f, tag + " 立绘出下框");
        Assert.LessOrEqual(board.yMax, Screen.height + 1f, tag + " 立绘出上框");
        Assert.Greater(board.xMin, Screen.width * 0.52f, tag + " 立绘应在屏幕右侧");
        Assert.IsTrue(Prop<bool>(hand, "RigDockPlanned"), tag + " 未规划收起位置");
        Assert.Greater(Prop<float>(hand, "RigDockT"), 0.95f, tag + " 未完成收起过渡");

        // 顶部资源栏 / 时间控制
        Rect r;
        foreach (string key in new[] { "topbar.date", "topbar.resources", "topbar.buttons" })
        {
            Assert.IsTrue(TryBound(ui, key, out r), tag + " 缺少 " + key);
            Assert.IsFalse(board.Overlaps(r), tag + " 立绘压到 " + key + " board=" + board + " ui=" + r);
        }
        // 菜单纸面（含标签/关闭/开关/卡片）
        Rect sheet;
        Assert.IsTrue(ui.catalog.TryGetRestSheetScreenRect(out sheet), tag + " 菜单未展开");
        Assert.IsFalse(board.Overlaps(sheet), tag + " 立绘压到建造菜单 board=" + board + " sheet=" + sheet);
        Assert.GreaterOrEqual(board.yMin - sheet.yMax, PrologueDockLayout.DockGap * cs * 0.9f, tag + " 裙摆与分类标签间距不足");
        // 逐个分类标签
        for (int i = 0; i < 6; i++)
        {
            Rect bg, label, icon; float fp, need;
            Assert.IsTrue(ui.catalog.TryGetTabLayoutSafe(i, out bg, out label, out icon, out fp, out need), tag + " 缺少标签 " + i);
            Assert.IsFalse(board.Overlaps(SafeRectToScreen(ui, bg)), tag + " 立绘压到分类标签 " + i);
        }
        // 建筑卡片视口 / 关闭按钮 / NG+ 开关
        Rect vp;
        Assert.IsTrue(ui.catalog.TryGetViewportRectSafe(out vp), tag + " 缺少卡片视口");
        Assert.IsFalse(board.Overlaps(SafeRectToScreen(ui, vp)), tag + " 立绘压到建筑卡片");
        if (TryBound(ui, "catalog.close", out r)) Assert.IsFalse(board.Overlaps(r), tag + " 立绘压到关闭按钮");
        if (TryBound(ui, "catalog.truetoggle", out r)) Assert.IsFalse(board.Overlaps(r), tag + " 立绘压到真建筑开关");
        // 当前教程操作目标（高亮框）
        Rect glow;
        if (Prop<bool>(hand, "GlowActive") && TryGlow(out glow))
            Assert.IsFalse(board.Overlaps(glow), tag + " 立绘压到当前教程目标 " + Prop<string>(hand, "GlowTargetName"));

        // 牌面文字：字号可读、不出白纸、不裁切
        Assert.GreaterOrEqual(BoardFontPx(), 20f, tag + " 牌面字号过小 " + BoardFontPx());
        for (int i = 0; i < 2; i++)
        {
            Vector4 n = BoardLineNorm(i);
            Assert.GreaterOrEqual(n.x + 0.0001f, 58f / 1024f, tag + " 文字超出牌面左边 " + i);
            Assert.LessOrEqual(n.x + n.z - 0.0001f, 966f / 1024f, tag + " 文字超出牌面右边 " + i);
            Assert.GreaterOrEqual(n.y + 0.0001f, 27f / 1536f, tag + " 文字超出牌面上边 " + i);
            Assert.LessOrEqual(n.y + n.w - 0.0001f, 325f / 1536f, tag + " 文字超出牌面下边 " + i);
            Assert.IsTrue(BoardLineFits(i), tag + " 牌面文字被裁切 " + i);
        }
    }

    [UnityTest]
    public IEnumerator Tutorial_Step1_CatalogDock_AvoidsMenu_NoRaycastBlock_RestoresOnClose()
    {
        yield return LoadTutorial(false);
        Component hand = Handoff;
        R5MobileUI ui = R5MobileUI.Instance;
        Assert.AreEqual(0, Prop<int>(hand, "TutorialStep"), "应处于步骤 0");
        Assert.IsTrue(Prop<bool>(hand, "BoardVisible"), "步骤 0 应显示举牌立绘");
        Assert.AreEqual(PrologueTutorialCopy.Step0Board1, Prop<string>(hand, "BoardLine1"));
        Assert.AreEqual(PrologueTutorialCopy.Step0Board2, Prop<string>(hand, "BoardLine2"));
        float cs = CanvasScale();
        Rect baseRect = RigRect();
        Assert.Less(Prop<float>(hand, "RigDockT"), 0.02f, "菜单未开时应在原位");
        for (int i = 0; i < 2; i++) Assert.IsTrue(BoardLineFits(i), "原位牌面文字被裁切");
        // 原位不得压住顶栏
        Rect dateR, resR, btnR;
        Assert.IsTrue(TryBound(ui, "topbar.date", out dateR));
        Assert.IsTrue(TryBound(ui, "topbar.resources", out resR));
        Assert.IsTrue(TryBound(ui, "topbar.buttons", out btnR));
        Assert.IsFalse(baseRect.Overlaps(dateR) || baseRect.Overlaps(resR) || baseRect.Overlaps(btnR), "原位立绘压住顶栏");

        // 真实点击右下角建造按钮打开菜单
        Vector2 bc;
        Assert.IsTrue(ui.RectCenterSafe(ui.actionBar.BuildButtonRect, out bc), "缺少建造按钮");
        Assert.IsTrue(ClickScreen(ui.SafeToScreen(bc)), "建造按钮未响应");
        // 逐帧采样：平滑过渡，不瞬移
        float elapsed = 0f;
        float maxStep = 0f;
        Vector2 prevPos = baseRect.center;
        while (elapsed < 0.9f)
        {
            elapsed += Time.unscaledDeltaTime;
            yield return null;
            if (Prop<float>(hand, "RigDockT") >= 1f) continue;
            Rect cur = RigRect();
            if (cur.width < 1f) continue;
            float step = Vector2.Distance(prevPos, cur.center);
            maxStep = Mathf.Max(maxStep, step);
            prevPos = cur.center;
        }
        Assert.AreEqual(1, Prop<int>(hand, "TutorialStep"), "打开菜单后应进入步骤 1");
        Assert.IsTrue(ui.catalog.IsOpen, "建造菜单未打开");
        Assert.AreEqual(5, ui.catalog.SelectedCat, "教程默认应选中道路分类");
        Assert.AreEqual(PrologueTutorialCopy.Step1Board1, Prop<string>(hand, "BoardLine1"));
        Assert.AreEqual(PrologueTutorialCopy.Step1Board2, Prop<string>(hand, "BoardLine2"));
        Assert.IsFalse(Prop<string>(hand, "BoardLine2").Contains("右边"), "卡片在左侧，文案不应再说右边");
        Rect dockRect = RigRect();
        Assert.Less(dockRect.width, baseRect.width * 0.8f, "菜单展开时立绘应明显缩小");
        Assert.Greater(dockRect.yMin, baseRect.yMin, "菜单展开时立绘应上移");
        float travel = Vector2.Distance(baseRect.center, dockRect.center);
        Assert.Greater(travel, 40f);
        Assert.Less(maxStep, travel * 0.30f, "立绘位置过渡应平滑，单帧位移过大 maxStep=" + maxStep + " travel=" + travel);
        AssertDockedBoardClear(hand, ui, "步骤1");

        // 卡片确实在立绘左侧（文案点「道路」卡片）
        Rect card = ScreenRect(ui.catalog.RoadCardRect());
        Assert.Less(card.xMax, dockRect.xMin + 1f, "道路卡片应在立绘左侧");
        // 立绘不拦截点击：其范围内没有来自教学/序章画布的射线命中
        Transform rigRoot = GameObject.Find("PrologueOnboardingCanvas")?.transform;
        Transform hostRoot = GameObject.Find("[PrologueHost]")?.transform;
        Vector2[] probePts =
        {
            dockRect.center, new Vector2(dockRect.xMin + dockRect.width * 0.25f, dockRect.yMin + dockRect.height * 0.25f),
            new Vector2(dockRect.xMax - 10f * cs, dockRect.yMin + dockRect.height * 0.8f),
        };
        foreach (Vector2 pt in probePts)
        {
            var ped = new PointerEventData(EventSystem.current) { position = pt };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(ped, hits);
            for (int i = 0; i < hits.Count; i++)
            {
                Transform t = hits[i].gameObject.transform;
                Assert.IsFalse(rigRoot != null && t.IsChildOf(rigRoot), "立绘拦截了点击 " + pt);
                Assert.IsFalse(hostRoot != null && t.IsChildOf(hostRoot), "序章装饰拦截了点击 " + pt);
            }
        }
        Assert.IsFalse(ui.touch.IsOverUi(dockRect.center), "立绘区域不应命中 UI");

        // 点击立绘所在的地图空白处：穿透到地图 → 关闭菜单 → 回到步骤 0 并恢复原布局
        InjectTap(ui, dockRect.center);
        yield return null; yield return null;
        Assert.IsFalse(ui.catalog.IsOpen, "点击地图空白应关闭建造菜单");
        yield return WaitReal(0.8f);
        Assert.AreEqual(0, Prop<int>(hand, "TutorialStep"), "关闭菜单后应回到步骤 0");
        Assert.AreEqual(PrologueTutorialCopy.Step0Board1, Prop<string>(hand, "BoardLine1"));
        Assert.Less(Prop<float>(hand, "RigDockT"), 0.02f, "菜单收起后应恢复原位布局");
        Rect restored = RigRect();
        Assert.AreEqual(baseRect.xMin, restored.xMin, 2.5f, "恢复后位置应回到原位");
        Assert.AreEqual(baseRect.yMin, restored.yMin, 2.5f, "恢复后位置应回到原位");
        Assert.AreEqual(baseRect.width, restored.width, 2.5f, "恢复后大小应回到原位");
        Assert.GreaterOrEqual(BoardFontPx(), 30f, "原位牌面应恢复原字号");
    }

    [UnityTest]
    public IEnumerator Tutorial_NgPlus_DockClearsTrueToggleAndTabs_CloseButtonRestores()
    {
        yield return LoadTutorial(true);
        Component hand = Handoff;
        R5MobileUI ui = R5MobileUI.Instance;
        Assert.IsTrue(R5Data.IsNgPlus(), "NG+ 状态未生效");
        Vector2 bc;
        Assert.IsTrue(ui.RectCenterSafe(ui.actionBar.BuildButtonRect, out bc), "缺少建造按钮");
        Assert.IsTrue(ClickScreen(ui.SafeToScreen(bc)), "建造按钮未响应");
        yield return WaitReal(0.7f);
        Assert.AreEqual(1, Prop<int>(hand, "TutorialStep"), "应进入步骤 1");
        Assert.IsTrue(ui.catalog.IsOpen, "建造菜单未打开");
        Rect toggle;
        Assert.IsTrue(TryBound(ui, "catalog.truetoggle", out toggle), "NG+ 应显示真建筑开关");
        Rect dock = RigRect();
        Assert.IsFalse(dock.Overlaps(toggle), "立绘压到 NG+ 真建筑开关 dock=" + dock + " toggle=" + toggle);
        AssertDockedBoardClear(hand, ui, "NG+步骤1");

        // 真实点击关闭按钮：菜单收起、恢复原位、步骤回到 0
        Vector2 closeC;
        Assert.IsTrue(ui.catalog.TryGetCloseCenterSafe(out closeC), "缺少关闭按钮");
        Assert.IsTrue(ClickScreen(ui.SafeToScreen(closeC)), "关闭按钮未响应");
        yield return WaitReal(0.8f);
        Assert.IsFalse(ui.catalog.IsOpen, "关闭按钮应关闭菜单");
        Assert.AreEqual(0, Prop<int>(hand, "TutorialStep"), "关闭菜单后应回到步骤 0");
        Assert.Less(Prop<float>(hand, "RigDockT"), 0.02f, "关闭后应恢复原位");
        Rect baseExpected = RigRect();
        Assert.Greater(baseExpected.xMin, 0f);
        Assert.GreaterOrEqual(BoardFontPx(), 30f, "原位牌面应恢复原字号");
    }

    private static IEnumerator PanFootprintToCenter(R5MobileUI ui, int x, int y, int w, int h)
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

    [UnityTest]
    public IEnumerator Tutorial_IsolatedRoad_DoesNotAdvance_AndPromptsConnect()
    {
        yield return LoadTutorial(false);
        Component hand = Handoff;
        R5MobileUI ui = R5MobileUI.Instance;
        Vector2 bc;
        Assert.IsTrue(ui.RectCenterSafe(ui.actionBar.BuildButtonRect, out bc));
        Assert.IsTrue(ClickScreen(ui.SafeToScreen(bc)));
        yield return WaitReal(0.7f);
        Assert.AreEqual(1, Prop<int>(hand, "TutorialStep"));
        RectTransform cardRt = ui.catalog.RoadCardRect();
        Vector2 cardC;
        Assert.IsTrue(ui.RectCenterSafe(cardRt, out cardC));
        Assert.IsTrue(ClickScreen(ui.SafeToScreen(cardC)));
        yield return WaitReal(0.7f);
        Assert.AreEqual(2, Prop<int>(hand, "TutorialStep"));
        BuildingData road = ui.bm.SelectedBuilding;
        int rw = Mathf.Max(1, road.width), rh = Mathf.Max(1, road.height);
        int ax = -1, ay = -1;
        for (int y = 34; y <= 90 && ax < 0; y++)
            for (int x = 6; x <= 80; x++)
            {
                if (!RoadCellLegal(ui, road, x, y)) continue;
                bool touches = false;
                for (int dx = 0; dx < rw; dx++)
                    for (int dy = 0; dy < rh; dy++)
                        if (FountainZone.IsAdjacentToPlaza(x + dx, y + dy) || FountainZone.IsPlazaCell(x + dx, y + dy)) touches = true;
                if (touches) continue;
                ax = x; ay = y; break;
            }
        Assert.IsTrue(ax >= 0, "找不到孤立道路测试格");
        yield return PanFootprintToCenter(ui, ax, ay, rw, rh);
        Assert.AreEqual(new Vector2Int(ax, ay), ui.placement.RoadStartCell, "起点应吸附中心格");
        Assert.AreEqual(R123RoadPhase.Start, ui.placement.RoadPhase);
        Assert.AreEqual(PrologueTutorialCopy.Step2ObjectivePick, ui.TutorialObjectiveText);
        Assert.IsTrue(ClickAction(ui, "confirm"), "起点确认未响应");
        yield return WaitReal(0.35f);
        Assert.AreEqual(R123RoadPhase.End, ui.placement.RoadPhase, "应进入终点阶段");
        Assert.AreEqual(PrologueTutorialCopy.Step2ObjectiveConfirm, ui.TutorialObjectiveText, "锁定起点后应提示确认铺路");
        Assert.IsFalse(ui.placement.RoadPathConnected, "孤立路不应显示已接入");
        // 未接入时终点阶段提示可确认，铺完由 Toast 提示未接入
        Assert.AreEqual("点 ✓ 铺路", ui.placement.RoadTipText, "孤立路终点阶段应显示可确认提示");
        Assert.AreNotEqual("已接入喷泉路网", ui.placement.RoadTipText, "孤立路不应显示已接入");
        Assert.IsTrue(ClickAction(ui, "confirm"), "终点确认未响应");
        yield return WaitReal(0.8f);
        Assert.IsTrue(ui.LastToast.Contains("还没有连到喷泉广场"), "铺完孤立道路应提示未接入广场，实际=" + ui.LastToast);
        // 现行教程：孤立路回到步骤 0 举牌提示沿广场边重铺
        Assert.AreEqual(0, Prop<int>(hand, "TutorialStep"), "孤立道路不应推进到步骤 3");
        Assert.AreEqual(PrologueTutorialCopy.Step0IsolatedBoard1, Prop<string>(hand, "BoardLine1"));
        Assert.AreEqual(PrologueTutorialCopy.Step0IsolatedBoard2, Prop<string>(hand, "BoardLine2"));
        Assert.AreNotEqual(PrologueTutorialCopy.Step0RetryBoard1, Prop<string>(hand, "BoardLine1"), "孤立路不应显示未铺路重试提示");
        Assert.IsTrue(Prop<bool>(hand, "BoardVisible"), "回到步骤 0 应恢复举牌");
        Assert.AreEqual(PrologueTutorialCopy.Step0Objective, Prop<string>(hand, "ObjectiveText"));
        Assert.AreEqual("", ui.TutorialObjectiveText, "步骤 0 不显示顶部目标条");
        Assert.AreEqual(GameState.Normal, GameManager.Instance.CurrentState);
    }

    [UnityTest]
    public IEnumerator Tutorial_Texts_FollowRealR11_1Flow_FromMenuToPostRoad()
    {
        yield return LoadTutorial(false);
        Component hand = Handoff;
        R5MobileUI ui = R5MobileUI.Instance;
        Assert.IsTrue(R5Data.R3, "真实玩家流程应为 R3 经济");
        Assert.AreEqual(PrologueTutorialCopy.Step0Board1, Prop<string>(hand, "BoardLine1"));
        Assert.AreEqual(PrologueTutorialCopy.Step0Board2, Prop<string>(hand, "BoardLine2"));

        // 步骤 0 → 1：真实点击建造按钮
        Vector2 bc;
        Assert.IsTrue(ui.RectCenterSafe(ui.actionBar.BuildButtonRect, out bc), "缺少建造按钮");
        Assert.IsTrue(ClickScreen(ui.SafeToScreen(bc)), "建造按钮未响应");
        yield return WaitReal(0.7f);
        Assert.AreEqual(1, Prop<int>(hand, "TutorialStep"));
        Assert.AreEqual(PrologueTutorialCopy.Step1Board1, Prop<string>(hand, "BoardLine1"));
        Assert.AreEqual(PrologueTutorialCopy.Step1Board2, Prop<string>(hand, "BoardLine2"));
        Assert.AreEqual(PrologueTutorialCopy.Step1Objective, Prop<string>(hand, "ObjectiveText"));

        // 步骤 1 → 2：真实点击道路卡片
        RectTransform cardRt = ui.catalog.RoadCardRect();
        Assert.IsNotNull(cardRt, "道路分类里缺少道路卡片");
        Vector2 cardC;
        Assert.IsTrue(ui.RectCenterSafe(cardRt, out cardC), "缺少道路卡片中心");
        Assert.IsTrue(ClickScreen(ui.SafeToScreen(cardC)), "道路卡片未响应");
        yield return WaitReal(0.7f);
        Assert.AreEqual(2, Prop<int>(hand, "TutorialStep"), "点道路卡片后应进入步骤 2");
        Assert.AreEqual(R5PlacementUi.Mode.Road, ui.placement.CurrentMode, "应进入道路模式");
        Assert.IsTrue(ui.placement.RoadBarVisible, "应显示底部道路信息栏");
        Assert.AreEqual(R123RoadPhase.Start, ui.placement.RoadPhase, "应处于起点阶段");
        Assert.AreEqual(PrologueTutorialCopy.Step2ObjectivePick, Prop<string>(hand, "ObjectiveText"));
        Assert.AreEqual(PrologueTutorialCopy.Step2ObjectivePick, ui.TutorialObjectiveText, "顶部教程提示应与目标一致");
        yield return WaitReal(0.6f);
        Assert.IsFalse(Prop<bool>(hand, "BoardVisible"), "步骤 2 举牌应收回");
        Assert.LessOrEqual(RigRect().width, 0.5f, "步骤 2 举牌不应再显示在界面上");

        // 拖地图把起点对准喷泉广场旁合法格
        BuildingData road = ui.bm != null ? ui.bm.SelectedBuilding : null;
        Assert.IsNotNull(road, "缺少道路数据");
        int rw = Mathf.Max(1, road.width), rh = Mathf.Max(1, road.height);
        int ax = -1, ay = -1;
        for (int y = 56; y >= 34 && ax < 0; y--)
        {
            for (int x = 20; x <= 50; x++)
            {
                if (!RoadCellLegal(ui, road, x, y)) continue;
                bool touchesPlaza = false;
                for (int dx = 0; dx < rw; dx++)
                    for (int dy = 0; dy < rh; dy++)
                        if (FountainZone.IsAdjacentToPlaza(x + dx, y + dy)) touchesPlaza = true;
                if (!touchesPlaza) continue;
                ax = x; ay = y; break;
            }
        }
        Assert.IsTrue(ax >= 0, "找不到可用于教程测试的合法道路格");
        yield return PanFootprintToCenter(ui, ax, ay, rw, rh);
        Assert.AreEqual(new Vector2Int(ax, ay), ui.placement.RoadStartCell, "起点应吸附中心格");
        Assert.AreEqual(1, ui.placement.RoadPathCount, "起点应为单格预览");
        Assert.AreEqual(PrologueTutorialCopy.Step2ObjectivePick, Prop<string>(hand, "ObjectiveText"));

        // 起点 ✓ 锁定 → 提示终点确认
        Assert.IsTrue(ClickAction(ui, "confirm"), "起点确认未响应");
        yield return WaitReal(0.35f);
        Assert.AreEqual(R123RoadPhase.End, ui.placement.RoadPhase, "起点 ✓ 后应进入终点阶段");
        Assert.IsTrue(ui.placement.RoadHasStart, "起点应被锁定");
        Assert.AreEqual(PrologueTutorialCopy.Step2ObjectiveConfirm, Prop<string>(hand, "ObjectiveText"), "锁定起点后应提示确认按钮");
        Assert.AreEqual(PrologueTutorialCopy.Step2ObjectiveConfirm, ui.TutorialObjectiveText);

        // 终点 ✓ 一次铺路并退出 → 步骤 4 经营引导
        Assert.IsTrue(ClickAction(ui, "confirm"), "终点确认未响应");
        float waitT = 0f;
        while (waitT < 5f && Prop<int>(hand, "TutorialStep") < 4)
        {
            waitT += Time.unscaledDeltaTime;
            yield return null;
        }
        Assert.AreEqual(4, Prop<int>(hand, "TutorialStep"), "铺路确认后应进入步骤 4");
        yield return WaitReal(0.3f);
        Assert.AreEqual(PrologueTutorialCopy.Step4BuildHouse, Prop<string>(hand, "ObjectiveText"), "经营引导应使用现行步骤 4 文案");
        Assert.IsTrue(Prop<string>(hand, "ObjectiveText").Contains("海滨渔屋"), "经营引导应指向海滨渔屋");
        Assert.AreNotEqual(PrologueTutorialCopy.Step4NeedHouse, Prop<string>(hand, "ObjectiveText"), "不应回退到旧版步骤 4 文案");
        Assert.AreEqual(PrologueTutorialCopy.Step4BuildHouse, ui.TutorialObjectiveText);
        Assert.IsFalse(Prop<string>(hand, "ObjectiveText").Contains("港口小屋"), "旧建筑名不应出现");
        Assert.IsTrue(ui.TutorialObjectiveVisible, "经营引导条应显示");
        Assert.IsFalse(Prop<bool>(hand, "BoardVisible"), "步骤 4 举牌不应遮挡顶部引导条");
        Assert.AreEqual(GameState.Normal, GameManager.Instance.CurrentState);
        Rect objRect;
        if (TryBound(ui, "tutorial.objective", out objRect))
            Assert.IsFalse(RigRect().width > 0.5f && RigRect().Overlaps(objRect), "举牌遮挡顶部引导条");
    }
}
