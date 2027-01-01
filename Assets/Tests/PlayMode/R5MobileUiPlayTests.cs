using System.Collections;
using System.Collections.Generic;
using MobileUIR5;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class R5MobileUiPlayTests
{
    private string caseDir;

    [OneTimeSetUp]
    public void OneTimeSetUp() => TestSaveIsolation.Enter();

    [OneTimeTearDown]
    public void OneTimeTearDown() => TestSaveIsolation.Exit();

    [SetUp]
    public void SetUp() => caseDir = TestSaveIsolation.NewCaseDir();

    [TearDown]
    public void TearDown()
    {
        Time.timeScale = 1f;
        R5MobileUI.ForceOn = false;
        OverlayPanels.HideAll();
        TestSaveIsolation.EndCase(caseDir);
    }

    private IEnumerator LoadR5()
    {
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
        // 直接加载场景时旧流程的过场黑幕不会被收起，测试里手动移除以避免挡住射线
        GameObject fade = GameObject.Find("FadeScreen");
        if (fade != null) fade.SetActive(false);
        // 等建造圆钮淡入完成，避免帧时序导致 bounds 尚未出现
        float bw = 0f;
        Vector2 bcWait;
        while (bw < 2f && !BoundCenter(ui, "action.build", out bcWait)) { bw += Time.unscaledDeltaTime; yield return null; }
        yield return null;
        yield return null;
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

    private static bool BoundCenter(R5MobileUI ui, string name, out Vector2 safeLocal)
    {
        safeLocal = Vector2.zero;
        List<KeyValuePair<string, Rect>> list = ui.CollectLayoutBounds();
        for (int i = 0; i < list.Count; i++)
            if (list[i].Key == name) { safeLocal = list[i].Value.center; return true; }
        return false;
    }

    private static IEnumerator DragSafe(R5MobileUI ui, Vector2 fromSafe, Vector2 toSafe, int steps)
    {
        if (EventSystem.current == null) yield break;
        Vector2 from = ui.SafeToScreen(fromSafe);
        Vector2 to = ui.SafeToScreen(toSafe);
        var ped = new PointerEventData(EventSystem.current) { position = from, pressPosition = from, button = PointerEventData.InputButton.Left, dragging = true };
        var hits = new List<RaycastResult>();
        EventSystem.current.RaycastAll(ped, hits);
        if (hits.Count == 0) yield break;
        GameObject go = hits[0].gameObject;
        ped.pointerDrag = go;
        ped.pointerCurrentRaycast = hits[0];
        ExecuteEvents.ExecuteHierarchy(go, ped, ExecuteEvents.beginDragHandler);
        Vector2 prev = from;
        for (int i = 1; i <= steps; i++)
        {
            Vector2 p = Vector2.Lerp(from, to, i / (float)steps);
            ped.position = p;
            ped.delta = p - prev;
            prev = p;
            ExecuteEvents.ExecuteHierarchy(go, ped, ExecuteEvents.dragHandler);
            yield return null;
        }
        ped.position = to;
        ExecuteEvents.ExecuteHierarchy(go, ped, ExecuteEvents.endDragHandler);
        yield return null;
    }

    private static IEnumerator WaitReal(float seconds)
    {
        float t = 0f;
        while (t < seconds) { t += Time.unscaledDeltaTime; yield return null; }
    }

    [UnityTest]
    public IEnumerator HudActive_LegacyHidden_PauseAndSpeed()
    {
        yield return LoadR5();
        R5MobileUI ui = R5MobileUI.Instance;
        Assert.IsFalse(ui.catalog.IsOpen, "初始不应打开图鉴");
        Assert.IsFalse(ui.detail.IsOpen, "初始不应打开详情");

        Transform mama = UIManager.Instance.InGameUIParent;
        int visible = 0;
        for (int i = 0; i < mama.childCount; i++)
        {
            Transform c = mama.GetChild(i);
            if (c.name == "R5Root" || c.name == "DayGrade") continue;
            if (!c.gameObject.activeSelf) continue;
            CanvasGroup cg = c.GetComponent<CanvasGroup>();
            if (cg != null && cg.alpha <= 0.01f) continue;
            visible++;
        }
        Assert.AreEqual(0, visible, "遗留 HUD 节点应被隐藏");

        int s0 = ui.SpeedIndex;
        ui.CycleSpeed();
        Assert.AreNotEqual(s0, ui.SpeedIndex, "速度按钮应切换倍率");
        Assert.AreEqual(R5MobileUI.SpeedValues[ui.SpeedIndex], R5TimeControl.Scale, 0.001f);
        ui.CycleSpeed();
        ui.CycleSpeed();
        Assert.AreEqual(s0, ui.SpeedIndex, "速度应循环回原倍率");
        Assert.AreEqual(1f, R5TimeControl.Scale, 0.001f);

        ui.TogglePause();
        Assert.IsTrue(ui.PausedNow, "暂停应生效");
        yield return null;
        Assert.AreEqual(0f, R5TimeControl.Scale, 0.001f);
        ui.Resume();
        Assert.IsFalse(ui.PausedNow, "恢复应生效");
        yield return null;
        Assert.AreEqual(1f, R5TimeControl.Scale, 0.001f);
    }

    [UnityTest]
    public IEnumerator Catalog_OpensByBuildButton_SwipesTabsAndCloses()
    {
        yield return LoadR5();
        R5MobileUI ui = R5MobileUI.Instance;
        Vector2 bc;
        Assert.IsTrue(BoundCenter(ui, "action.build", out bc), "缺少建造按钮");
        Assert.IsTrue(ClickScreen(ui.SafeToScreen(bc)), "建造按钮未响应点击");
        yield return WaitReal(0.5f);
        Assert.IsTrue(ui.catalog.IsOpen, "图鉴未打开");
        Assert.Greater(ui.catalog.CardCount, 0, "图鉴应有卡片");
        Assert.Greater(ui.catalog.PageCountForCurrentCat, 0);

        if (ui.catalog.PageCountForCurrentCat >= 2)
        {
            Rect vp;
            Assert.IsTrue(ui.catalog.TryGetViewportRectSafe(out vp), "缺少列表视口");
            Vector2 fromL = new Vector2(vp.xMax - vp.width * 0.10f, vp.center.y);
            Vector2 toL = new Vector2(vp.xMin + vp.width * 0.10f, vp.center.y);
            yield return DragSafe(ui, fromL, toL, 12);
            yield return WaitReal(0.7f);
            Assert.AreEqual(1, ui.catalog.SelectedPage, "左滑应翻到第 2 页");
            yield return DragSafe(ui, toL, fromL, 12);
            yield return WaitReal(0.7f);
            Assert.AreEqual(0, ui.catalog.SelectedPage, "右滑应翻回第 1 页");
        }

        Vector2 tc;
        Assert.IsTrue(ui.catalog.TryGetTabCenterSafe(1, out tc), "缺少分类页签");
        Assert.IsTrue(ClickScreen(ui.SafeToScreen(tc)), "页签未响应点击");
        yield return WaitReal(0.45f);
        Assert.AreEqual(1, ui.catalog.SelectedCat, "点击页签应切换分类");
        Assert.AreEqual(0, ui.catalog.SelectedPage, "切换分类应回到第 1 页");

        Assert.IsTrue(ui.HandleBack(), "返回键应被图鉴消费");
        yield return WaitReal(0.45f);
        Assert.IsFalse(ui.catalog.IsOpen, "返回键应关闭图鉴");

        ui.DebugOpenCatalog();
        yield return WaitReal(0.3f);
        Assert.IsTrue(ui.catalog.IsOpen);
        Vector2 cc;
        Assert.IsTrue(ui.catalog.TryGetCloseCenterSafe(out cc), "缺少关闭按钮");
        Assert.IsTrue(ClickScreen(ui.SafeToScreen(cc)), "关闭按钮未响应点击");
        yield return WaitReal(0.45f);
        Assert.IsFalse(ui.catalog.IsOpen, "关闭按钮应关闭图鉴");
    }

    [UnityTest]
    public IEnumerator Kira_AvatarHiddenWhileCatalogOpen()
    {
        yield return LoadR5();
        R5MobileUI ui = R5MobileUI.Instance;
        yield return null; yield return null;
        Vector2 dummy;
        Assert.IsTrue(BoundCenter(ui, "kira.avatar", out dummy), "默认 HUD 应显示琪拉头像");
        ui.DebugOpenCatalog();
        yield return WaitReal(0.35f);
        yield return null; yield return null;
        Assert.IsFalse(BoundCenter(ui, "kira.avatar", out dummy), "打开图鉴时琪拉头像应隐藏避免遮挡");
        ui.catalog.Close();
        yield return WaitReal(0.35f);
        yield return null; yield return null;
        Assert.IsTrue(BoundCenter(ui, "kira.avatar", out dummy), "关闭图鉴后琪拉头像应恢复");
    }
}
