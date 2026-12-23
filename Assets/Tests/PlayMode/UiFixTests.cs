using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

public class UiFixTests
{
    private static readonly BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private string caseDir;

    [OneTimeSetUp]
    public void OneTimeSetUp() => TestSaveIsolation.Enter();

    [OneTimeTearDown]
    public void OneTimeTearDown() => TestSaveIsolation.Exit();

    [SetUp]
    public void SetUp()
    {
        caseDir = TestSaveIsolation.NewCaseDir();
    }

    [TearDown]
    public void TearDown()
    {
        Time.timeScale = 1f;
        OverlayPanels.HideAll();
        TestSaveIsolation.EndCase(caseDir);
    }

    private IEnumerator LoadGameScene()
    {
        SceneManager.LoadScene("SampleScene");
        yield return null;
        float timeout = 10f;
        while (GameManager.Instance == null && timeout > 0f)
        {
            timeout -= Time.unscaledDeltaTime;
            yield return null;
        }
        Assert.IsNotNull(GameManager.Instance, "GameManager 未初始化");
        yield return null;
        yield return null;
    }

    private static object GetPrivate(object target, string name)
    {
        return target.GetType().GetField(name, Private)?.GetValue(target);
    }

    private static void InvokePrivate(object target, string name, params object[] args)
    {
        target.GetType().GetMethod(name, Private)?.Invoke(target, args);
    }

    private static Button FindButton(GameObject root, string label)
    {
        foreach (Button button in root.GetComponentsInChildren<Button>(true))
        {
            TMP_Text text = button.GetComponentInChildren<TMP_Text>(true);
            if (text != null && text.text == label) return button;
        }
        return null;
    }

    private static void AssertTextInsideCard(TMP_Text text, RectTransform card, float tolerance)
    {
        text.ForceMeshUpdate();
        Bounds bounds = text.textBounds;
        Vector3 min = card.InverseTransformPoint(text.transform.TransformPoint(bounds.min));
        Vector3 max = card.InverseTransformPoint(text.transform.TransformPoint(bounds.max));
        Rect rect = card.rect;
        Assert.GreaterOrEqual(min.x, rect.xMin - tolerance, "文字左边超出卡片");
        Assert.LessOrEqual(max.x, rect.xMax + tolerance, "文字右边超出卡片");
        Assert.GreaterOrEqual(min.y, rect.yMin - tolerance, "文字下边超出卡片");
        Assert.LessOrEqual(max.y, rect.yMax + tolerance, "文字上边超出卡片");
    }

    [UnityTest]
    public IEnumerator ObjectiveCard_FitsAllStagesAndWrapsLongText()
    {
        yield return LoadGameScene();
        yield return new WaitForSeconds(2.25f);

        var hud = Object.FindObjectOfType<HudDirector>();
        Assert.IsNotNull(hud, "HudDirector 未找到");
        var card = (RectTransform)((GameObject)GetPrivate(hud, "objectiveCard")).transform;
        var text = (TextMeshProUGUI)GetPrivate(hud, "objectiveText");
        Assert.IsNotNull(text);

        GameManager gm = GameManager.Instance;
        gm.totalBuildingsPlaced = 0;
        gm.totalMoneyCollected = 0;
        gm.totalGoodsHarvested = 0;
        gm.commercialBuiltCount = 0;
        InvokePrivate(hud, "UpdateObjective", true);
        yield return null;
        AssertTextInsideCard(text, card, 1.5f);
        Assert.IsFalse(text.enableWordWrapping, "短文案不应换行");
        float shortWidth = card.rect.width;

        gm.totalBuildingsPlaced = 1;
        InvokePrivate(hud, "UpdateObjective", true);
        yield return null;
        AssertTextInsideCard(text, card, 1.5f);

        gm.totalMoneyCollected = 1;
        InvokePrivate(hud, "UpdateObjective", true);
        yield return null;
        AssertTextInsideCard(text, card, 1.5f);

        gm.totalGoodsHarvested = 1;
        InvokePrivate(hud, "UpdateObjective", true);
        yield return null;
        AssertTextInsideCard(text, card, 1.5f);
        Assert.Greater(card.rect.width, shortWidth + 100f, "长文案的卡片应更宽");

        text.text = string.Concat(Enumerable.Repeat("这段教程文本用来验证自动换行和面板高度自适应。", 6));
        InvokePrivate(hud, "FitObjectiveCard");
        yield return null;
        Assert.IsTrue(text.enableWordWrapping, "超长文案应自动换行");
        Assert.Greater(card.rect.height, 62f, "换行后卡片应加高");
        text.ForceMeshUpdate();
        Assert.Greater(text.textInfo.lineCount, 1, "超长文案应渲染为多行");
        AssertTextInsideCard(text, card, 1.5f);
    }

    [UnityTest]
    public IEnumerator BuildMenu_HidesScrollbars_AndKeepsControls()
    {
        yield return LoadGameScene();
        yield return new WaitForSeconds(1f);

        var menu = Object.FindObjectOfType<BuildMenuUI>();
        Assert.IsNotNull(menu, "BuildMenuUI 未找到");
        menu.ToggleMenu();
        yield return new WaitForSeconds(0.45f);

        var panel = (RectTransform)GetPrivate(menu, "buildMenuPanelRect");
        var scroll = (ScrollRect)GetPrivate(menu, "buildingListScrollRect");
        Assert.IsNotNull(scroll, "ScrollRect 引用未补上");
        Assert.IsFalse(scroll.vertical, "列表不应允许竖向滚动");
        Assert.IsNull(scroll.verticalScrollbar, "竖向滚动条引用应已置空");
        Assert.IsNotNull(scroll.GetComponent<HorizontalWheelScroll>(), "滚轮组件未挂上");

        Transform vbar = panel.Find("BuildingScrollView/Scrollbar Vertical");
        Assert.IsNotNull(vbar, "找不到竖向滚动条");
        Assert.IsFalse(vbar.gameObject.activeSelf, "竖向滚动条仍可见");
        Transform hbar = panel.Find("BuildingScrollView/Scrollbar Horizontal");
        Assert.IsNotNull(hbar, "找不到横向滚动条");
        foreach (Image img in hbar.GetComponentsInChildren<Image>(true))
        {
            Assert.LessOrEqual(img.color.a, 0.001f, "横向滚动条仍有可见图像");
            Assert.IsFalse(img.raycastTarget, "横向滚动条仍拦截点击");
        }

        RectTransform content = scroll.content;
        for (int i = 0; i < 3; i++)
            Object.Instantiate(content.GetChild(0).gameObject, content, false);
        LayoutRebuilder.ForceRebuildLayoutImmediate(content);
        Canvas.ForceUpdateCanvases();
        yield return null;
        Assert.Greater(content.rect.width, scroll.viewport.rect.width + 1f, "内容未溢出，无法测试滚动");

        float beforeWheel = scroll.horizontalNormalizedPosition;
        var wheel = new PointerEventData(EventSystem.current) { scrollDelta = new Vector2(0f, -1f) };
        ExecuteEvents.Execute(scroll.gameObject, wheel, ExecuteEvents.scrollHandler);
        yield return null;
        Assert.Greater(scroll.horizontalNormalizedPosition, beforeWheel + 0.005f, "滚轮未横向滚动");

        float beforeDrag = scroll.horizontalNormalizedPosition;
        var drag = new PointerEventData(EventSystem.current)
        {
            button = PointerEventData.InputButton.Left,
            position = new Vector2(500f, 300f),
        };
        scroll.OnBeginDrag(drag);
        drag.position = new Vector2(200f, 300f);
        scroll.OnDrag(drag);
        scroll.OnEndDrag(drag);
        yield return null;
        Assert.AreNotEqual(beforeDrag, scroll.horizontalNormalizedPosition, "拖拽未横向滚动");
        Assert.IsFalse(vbar.gameObject.activeSelf, "滚动后竖向滚动条复活");
        foreach (Image img in hbar.GetComponentsInChildren<Image>(true))
            Assert.LessOrEqual(img.color.a, 0.001f, "滚动后横向滚动条可见");

        var tabs = (System.Collections.IList)GetPrivate(menu, "tabs");
        Assert.IsNotNull(tabs);
        Assert.AreEqual(5, tabs.Count, "分类数量不对");
        for (int i = 0; i < tabs.Count; i++)
        {
            object tab = tabs[i];
            var toggle = (Toggle)tab.GetType().GetField("Toggle").GetValue(tab);
            if (!toggle.isOn) toggle.isOn = true;
            yield return null;
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            Canvas.ForceUpdateCanvases();
            Assert.Greater(content.childCount, 0, "分类内容为空: " + i);
        }

        GameManager.Instance.AddMoney(10000);
        Button cardButton = content.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.interactable);
        Assert.IsNotNull(cardButton, "没有可点击的建筑卡");
        cardButton.onClick.Invoke();
        yield return null;
        Assert.AreEqual(GameState.Building, GameManager.Instance.CurrentState, "选卡后未进入建造状态");
        GameManager.Instance.RequestEnterNormalMode();
        yield return null;
    }

    [UnityTest]
    public IEnumerator PointerPath_BuildButtonMenuAndWorldHit()
    {
        yield return LoadGameScene();
        yield return new WaitForSeconds(1f);
        var menu = Object.FindObjectOfType<BuildMenuUI>();
        Assert.IsNotNull(menu);
        var rt = (RectTransform)GetPrivate(menu, "buildButtonRect");
        Assert.IsNotNull(rt);

        Vector2 point = RectTransformUtility.WorldToScreenPoint(null, rt.TransformPoint(rt.rect.center));
        var ped = new PointerEventData(EventSystem.current) { position = point };
        var hits = new System.Collections.Generic.List<RaycastResult>();
        EventSystem.current.RaycastAll(ped, hits);
        Assert.Greater(hits.Count, 0, "建造按钮没有可点击命中");
        Button buildButton = hits.Select(h => h.gameObject.GetComponentInParent<Button>())
            .FirstOrDefault(b => b != null);
        Assert.IsNotNull(buildButton, "命中里没有按钮");

        ExecuteEvents.Execute(buildButton.gameObject, ped, ExecuteEvents.pointerClickHandler);
        yield return new WaitForSeconds(0.4f);
        Assert.IsTrue(BuildMenuUI.IsAnyMenuOpen, "点击建造按钮未打开菜单");

        hits.Clear();
        EventSystem.current.RaycastAll(ped, hits);
        buildButton = hits.Select(h => h.gameObject.GetComponentInParent<Button>())
            .FirstOrDefault(b => b != null);
        Assert.IsNotNull(buildButton);
        ExecuteEvents.Execute(buildButton.gameObject, ped, ExecuteEvents.pointerClickHandler);
        yield return new WaitForSeconds(0.4f);
        Assert.IsFalse(BuildMenuUI.IsAnyMenuOpen, "再次点击建造按钮未关闭菜单");

        BuildingInstance house = Object.FindObjectsOfType<BuildingInstance>()
            .FirstOrDefault(b => b.GetBuildingData() != null
                                 && b.GetBuildingData().buildingType == BuildingType.Residential);
        Assert.IsNotNull(house, "没有住宅");
        Vector3 world = house.transform.position + Vector3.up * 0.3f;
        Vector3 screen = Camera.main.WorldToScreenPoint(world);
        Ray ray = Camera.main.ScreenPointToRay(screen);
        Assert.IsTrue(Physics.Raycast(ray, out RaycastHit hit, 50f), "住宅屏幕射线没有命中");
        Assert.IsNotNull(hit.collider.GetComponentInParent<BuildingInstance>(), "命中不是建筑");
    }

    [UnityTest]
    public IEnumerator KiraNote_HasNoRuledLines_AndStampIsInset()
    {
        string path = Path.Combine(Application.dataPath, "Resources", "UI", "suggestion_note.png");
        Assert.IsTrue(File.Exists(path), "缺少便签贴图");
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        Assert.IsTrue(ImageConversion.LoadImage(tex, File.ReadAllBytes(path)), "便签贴图无法读取");
        Assert.AreEqual(520, tex.width);
        Assert.AreEqual(340, tex.height);
        for (int i = 0; i < 18; i++)
        {
            int y = 26 + i * 16;
            float mean = 0f;
            for (int x = 100; x <= 350; x++)
                mean += tex.GetPixel(x, tex.height - 1 - y).r;
            mean /= 251f;
            Assert.Greater(mean, 0.88f, "便签仍有横线: y=" + y);
        }
        Object.Destroy(tex);

        yield return LoadGameScene();
        yield return new WaitForSeconds(2.25f);

        var kira = KiraController.Instance;
        Assert.IsNotNull(kira, "KiraController 未找到");
        kira.SuggestionKiraVisual.SetActive(true);
        kira.SuggestionText.text = "把岛建成你喜欢的样子吧。";
        yield return null;
        yield return null;

        Transform note = kira.SuggestionKiraVisual.transform.Find("SuggestionNote");
        Assert.IsNotNull(note, "找不到便签");
        var noteRect = (RectTransform)note;
        var noteImage = note.GetComponent<Image>();
        Assert.IsNotNull(noteImage.sprite);
        Assert.AreEqual("suggestion_note", noteImage.sprite.name);

        Transform stamp = note.Find("KiraStamp");
        Assert.IsNotNull(stamp, "琪拉签名未创建");
        var stampRect = (RectTransform)stamp;
        Vector3[] corners = new Vector3[4];
        stampRect.GetWorldCorners(corners);
        foreach (Vector3 corner in corners)
        {
            Vector3 local = noteRect.InverseTransformPoint(corner);
            Assert.GreaterOrEqual(local.x, noteRect.rect.xMin + 4f, "签名贴左边缘");
            Assert.LessOrEqual(local.x, noteRect.rect.xMax - 4f, "签名贴右边缘");
            Assert.GreaterOrEqual(local.y, noteRect.rect.yMin + 4f, "签名贴下边缘");
            Assert.LessOrEqual(local.y, noteRect.rect.yMax - 4f, "签名贴上边缘");
        }
        Assert.GreaterOrEqual(stamp.GetComponent<TMP_Text>().fontSize, 20f);

        var body = kira.SuggestionText;
        Assert.AreEqual(36f, body.fontSize, "正文未应用 36 号");
        Assert.AreEqual(8f, body.lineSpacing, "正文行距不是 8");

        var database = Resources.Load<SuggestionDatabase>("SuggestionDatabase");
        Assert.IsNotNull(database, "SuggestionDatabase 未加载");
        Assert.Greater(database.allSuggestions.Count, 0, "建议库为空");
        foreach (SuggestionData suggestion in database.allSuggestions)
        {
            if (suggestion == null) continue;
            body.text = suggestion.suggestionText;
            body.ForceMeshUpdate();
            Bounds bounds = body.textBounds;
            Vector3 min = noteRect.InverseTransformPoint(body.transform.TransformPoint(bounds.min));
            Vector3 max = noteRect.InverseTransformPoint(body.transform.TransformPoint(bounds.max));
            Assert.GreaterOrEqual(min.x, noteRect.rect.xMin - 1f, "正文左边超出便签: " + suggestion.suggestionText);
            Assert.LessOrEqual(max.x, noteRect.rect.xMax + 1f, "正文右边超出便签: " + suggestion.suggestionText);
            Assert.GreaterOrEqual(min.y, noteRect.rect.yMin - 1f, "正文下边超出便签: " + suggestion.suggestionText);
            Assert.LessOrEqual(max.y, noteRect.rect.yMax + 1f, "正文上边超出便签: " + suggestion.suggestionText);
        }
        body.text = "把岛建成你喜欢的样子吧。";
    }

    [UnityTest]
    public IEnumerator PauseSettings_FlowKeepsPausePanelHidden()
    {
        yield return LoadGameScene();
        yield return new WaitForSeconds(0.3f);

        var pause = Object.FindObjectOfType<PauseMenu>();
        Assert.IsNotNull(pause, "PauseMenu 未找到");
        float oldMaster = AudioManager.MasterVolume;

        for (int i = 0; i < 3; i++)
        {
            pause.TogglePause();
            yield return null;
            Assert.AreEqual(0f, Time.timeScale, "暂停后时间未停");
            var panelRoot = (GameObject)GetPrivate(pause, "panelRoot");
            Assert.IsTrue(panelRoot.activeSelf, "暂停面板未打开");

            // R11：四个音量滑块直接在暂停面板，整条轨道可点
            var sliders = panelRoot.GetComponentsInChildren<Slider>(true);
            Assert.AreEqual(4, sliders.Length, "暂停面板应有四个音量滑块");
            foreach (Slider slider in sliders)
            {
                Assert.IsTrue(slider.interactable, "滑块应可拖动");
                Image hit = slider.GetComponent<Image>();
                Assert.IsNotNull(hit, "滑块轨道缺少点击区域");
                Assert.IsTrue(hit.raycastTarget, "滑块轨道应可点击");
            }
            Slider master = sliders[0];
            master.value = 0.42f;
            yield return null;
            Assert.AreEqual(0.42f, AudioManager.MasterVolume, 0.01f, "总音量未实时生效");
            Assert.AreEqual(0.42f, PlayerPrefs.GetFloat("vol_master", -1f), 0.01f, "总音量未持久化");
            master.value = oldMaster;
            yield return null;

            Button helpButton = FindButton(panelRoot, "玩法说明");
            Assert.IsNotNull(helpButton, "找不到玩法说明按钮");
            helpButton.onClick.Invoke();
            yield return null;
            Assert.IsFalse(panelRoot.activeSelf, "说明打开时暂停面板仍可见");
            GameObject help = GameObject.Find("HelpOverlay");
            Assert.IsNotNull(help, "找不到 HelpOverlay");
            var indicator = help.GetComponentsInChildren<TextMeshProUGUI>(true)
                .FirstOrDefault(t => t.name == "Indicator");
            Assert.IsNotNull(indicator, "找不到页码指示");
            Assert.AreEqual("1 / " + GameHelpContent.Pages.Length, indicator.text, "首页页码错误");
            Button next = FindButton(help, "下一页");
            Assert.IsNotNull(next, "找不到下一页按钮");
            next.onClick.Invoke();
            yield return null;
            Assert.AreEqual("2 / " + GameHelpContent.Pages.Length, indicator.text, "翻页后页码错误");
            Assert.AreEqual(GameHelpContent.Pages[1].text, help.GetComponentsInChildren<TextMeshProUGUI>(true)
                .FirstOrDefault(t => t.name == "Body").text, "翻页正文不符");
            Button know = FindButton(help, "知道了");
            Assert.IsNotNull(know, "找不到知道了按钮");
            know.onClick.Invoke();
            yield return null;
            Assert.IsTrue(panelRoot.activeSelf, "关闭说明后暂停面板未恢复");
            Assert.AreEqual(0f, Time.timeScale, "关闭说明后仍应暂停");

            Button resume = FindButton(panelRoot, "继续游戏");
            Assert.IsNotNull(resume, "找不到继续游戏按钮");
            resume.onClick.Invoke();
            yield return null;
            Assert.AreEqual(1f, Time.timeScale, "继续游戏后时间未恢复");
            Assert.IsFalse(panelRoot.activeSelf, "继续游戏后面板仍显示");
        }
    }
}
