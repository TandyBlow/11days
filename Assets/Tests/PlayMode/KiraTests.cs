// KiraTests.cs
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

/// <summary>K2/K3/F7 的运行时验收：行为情绪、气泡台词、终局立绘与反转。</summary>
public class KiraTests
{
    private string testSaveDir;

    [OneTimeSetUp]
    public void OneTimeSetUp() => TestSaveIsolation.Enter();

    [OneTimeTearDown]
    public void OneTimeTearDown() => TestSaveIsolation.Exit();

    [SetUp]
    public void SetUp()
    {
        testSaveDir = TestSaveIsolation.NewCaseDir();
        KiraMood.Reset();
    }

    [TearDown]
    public void TearDown()
    {
        Time.timeScale = 1f;
        KiraIdle.IgnorePointerForTest = false;
        KiraExpression.SetExpression(KiraExpression.State.Soft);
        KiraMood.Reset();
        TestSaveIsolation.EndCase(testSaveDir);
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

    private static BuildingInstance FindTree()
    {
        return Object.FindObjectsOfType<BuildingInstance>()
            .FirstOrDefault(b => b.GetBuildingData() != null && b.GetBuildingData().name == "Decoration_01");
    }

    private static void Demolish(BuildingInstance building)
    {
        BuildManager manager = BuildManager.Instance;
        manager.EnterDemolishMode();
        manager.HandleTapInDemolishMode(building.transform.position, building);
        manager.HandleTapInDemolishMode(building.transform.position, building);
        manager.ExitDemolishMode();
    }

    private static IEnumerator WaitUntilKiraIdle(KiraController kira)
    {
        float timeout = 15f;
        while (kira.IsSpeaking && timeout > 0f)
        {
            timeout -= Time.unscaledDeltaTime;
            yield return null;
        }
        Assert.IsFalse(kira.IsSpeaking, "琪拉一直在说话，测试无法开始");
    }

    [UnityTest]
    public IEnumerator Kira_BuildMode_CollapsesImmediately()
    {
        yield return LoadGameScene();
        KiraController kira = KiraController.Instance;
        yield return WaitUntilKiraIdle(kira);

        KiraIdle idle = GameObject.Find("Kira").GetComponent<KiraIdle>();
        var hold = typeof(KiraIdle).GetField("holdUntil", BindingFlags.NonPublic | BindingFlags.Instance);
        hold.SetValue(idle, Time.unscaledTime + 2f);
        float wait = 2f;
        while (KiraIdle.LayoutScale < 0.55f && wait > 0f)
        {
            wait -= Time.unscaledDeltaTime;
            yield return null;
        }
        hold.SetValue(idle, 0f);
        Assert.GreaterOrEqual(KiraIdle.LayoutScale, 0.55f, "琪拉没有先展开");

        BuildingData data = BuildManager.Instance.buildingDatabase.allBuildings
            .First(d => d.buildingType == BuildingType.Residential && !d.doesNotBecomeTower);
        GameManager.Instance.RequestEnterBuildMode(data);
        float collapse = 0f;
        while (KiraIdle.LayoutScale > 0.35f && collapse < 1f)
        {
            collapse += Time.unscaledDeltaTime;
            yield return null;
        }
        Assert.AreEqual(GameState.Building, GameManager.Instance.CurrentState);
        Assert.LessOrEqual(KiraIdle.LayoutScale, 0.35f, "进入建造模式后琪拉没有立即收起");
        GameManager.Instance.RequestEnterNormalMode();
        yield return null;
    }

    [UnityTest]
    public IEnumerator Kira_Collapsed_ShowsAvatarBookmark_AndExpandsOnClick()
    {
        yield return LoadGameScene();
        KiraIdle.IgnorePointerForTest = true;
        KiraController kira = KiraController.Instance;
        yield return WaitUntilKiraIdle(kira);

        float wait = 25f;
        while (KiraIdle.LayoutScale > 0.35f && wait > 0f)
        {
            wait -= Time.unscaledDeltaTime;
            yield return null;
        }
        Assert.LessOrEqual(KiraIdle.LayoutScale, 0.35f,
            $"琪拉没有收起 bubble={kira.SpeechBubbleVisible} suggestion={(kira.SuggestionKiraVisual != null && kira.SuggestionKiraVisual.activeSelf)}");
        yield return null;

        GameObject badge = GameObject.Find("KiraBookmark");
        Assert.IsNotNull(badge, "收起后没有头像书签");
        Assert.IsTrue(badge.activeInHierarchy, "头像书签没有显示");

        var portrait = (RectTransform)kira.NormalKiraVisual.transform;
        var corners = new Vector3[4];
        portrait.GetWorldCorners(corners);
        float maxX = Mathf.Max(corners[2].x, corners[3].x);
        Assert.Less(maxX, 10f, "收起后立绘仍露出屏幕");

        badge.GetComponent<Button>().onClick.Invoke();
        wait = 3f;
        while (KiraIdle.LayoutScale < 0.5f && wait > 0f)
        {
            wait -= Time.unscaledDeltaTime;
            yield return null;
        }
        Assert.Greater(KiraIdle.LayoutScale, 0.5f, "点击书签没有展开");
        Assert.IsFalse(badge.activeSelf, "展开后书签还在");
    }

    // ---------------------------------------------------------------- K2

    [UnityTest]
    public IEnumerator TreeCut_ThroughDemolish_UpdatesMood()
    {
        yield return LoadGameScene();
        BuildingInstance tree = FindTree();
        Assert.IsNotNull(tree, "初始布局没有树");

        float dreadBefore = KiraMood.Dread;
        float resentmentBefore = KiraMood.Resentment;
        Demolish(tree);
        yield return null;

        Assert.IsTrue(tree == null, "树没有被拆除");
        Assert.AreEqual(KiraSignal.TreeCut, KiraMood.LastSignal, "拆树没有记成 TreeCut");
        Assert.Greater(KiraMood.Dread, dreadBefore, "砍树后恐惧没上升");
        Assert.Greater(KiraMood.Resentment, resentmentBefore, "砍树后怨恨没上升");
    }

    [UnityTest]
    public IEnumerator LoadGame_RecomputesMoodFromWorldWithoutSaveFields()
    {
        yield return LoadGameScene();
        for (int i = 0; i < 20; i++) KiraMood.Notify(KiraSignal.TreeCut);
        Assert.Greater(KiraMood.Resentment, 0.6f, "测试前情绪没有拉高");

        var buildSave = typeof(GameManager).GetMethod("BuildSaveData", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(buildSave, "BuildSaveData missing");
        SaveData checkpoint = (SaveData)buildSave.Invoke(GameManager.Instance, new object[] { 1, 2 });
        Assert.IsTrue(SaveManager.SaveGame(checkpoint, "checkpoint"), "checkpoint save failed");
        GameManager.Instance.LoadGameState();
        yield return null;

        Assert.Less(KiraMood.Resentment, 0.2f, "读档后仍携带上一局情绪");
        Assert.Less(KiraMood.Dread, 0.2f, "读档后恐惧没有按世界重算");
        Assert.AreEqual(KiraExpression.State.Soft, KiraMood.Expression, "读档后表情没有回到世界状态");

        var moodFields = typeof(SaveData)
            .GetFields(BindingFlags.Public | BindingFlags.Instance)
            .Where(f =>
            {
                string name = f.Name.ToLowerInvariant();
                return name.Contains("mood") || name.Contains("warmth")
                       || name.Contains("dread") || name.Contains("resent");
            })
            .ToList();
        Assert.IsEmpty(moodFields, "SaveData 不应新增情绪字段");
    }

    // ---------------------------------------------------------------- K3

    [UnityTest]
    public IEnumerator Kira_Reaction_UsesSpeechBubble_NotSignPortrait()
    {
        yield return LoadGameScene();
        KiraController kira = KiraController.Instance;
        Assert.IsNotNull(kira);
        yield return WaitUntilKiraIdle(kira);

        Assert.IsTrue(kira.ShowLine(KiraLineEvent.TreeCut), "TreeCut 台词没有选中");
        float wait = 12f;
        while (kira.LastLineEvent != KiraLineEvent.TreeCut && wait > 0f)
        {
            wait -= Time.unscaledDeltaTime;
            yield return null;
        }
        Assert.AreEqual(KiraLineEvent.TreeCut, kira.LastLineEvent, "TreeCut 台词一直没有播放");

        Assert.IsTrue(kira.SpeechBubbleVisible, "行为台词没有走气泡");
        Assert.IsTrue(kira.NormalKiraVisual.activeSelf, "气泡应显示 Kira_01");
        Assert.IsFalse(kira.SuggestionKiraVisual.activeSelf, "气泡不应切到举牌 Kira_02");
        Assert.IsNotNull(kira.SpeechBubbleText, "气泡缺少文本");
        Assert.AreEqual(440f, kira.SpeechBubbleRect.sizeDelta.x, 0.01f, "气泡宽度不是 440");
        float bubbleHeight = kira.SpeechBubbleRect.sizeDelta.y;
        Assert.IsTrue(bubbleHeight >= 96f && bubbleHeight <= 180f, "气泡高度越界: " + bubbleHeight);

        string shown = kira.SpeechBubbleText.text;
        Assert.IsTrue(KiraLineBank.GetLines(KiraLineEvent.TreeCut).Any(l => l.Text == shown),
            "气泡文本不属于 TreeCut: " + shown);
        Assert.AreEqual(KiraLineEvent.TreeCut, kira.LastLineEvent);
    }

    [UnityTest]
    public IEnumerator Kira_Day8Doubt_PlaysOnce()
    {
        yield return LoadGameScene();
        KiraController kira = KiraController.Instance;
        GameManager.Instance.day = 8;
        yield return WaitUntilKiraIdle(kira);

        Assert.IsTrue(kira.ShowLine(KiraLineEvent.DayEightDoubt), "第 8 天疑虑没有出现");
        float timeout = 12f;
        while (!kira.HasPlayedLine(KiraLineEvent.DayEightDoubt) && timeout > 0f)
        {
            timeout -= Time.unscaledDeltaTime;
            yield return null;
        }
        Assert.IsTrue(kira.HasPlayedLine(KiraLineEvent.DayEightDoubt), "一次性标记没有落下");
        Assert.IsFalse(kira.ShowLine(KiraLineEvent.DayEightDoubt), "DayEightDoubt 不应重复");
    }

    [UnityTest]
    public IEnumerator Kira_Suggestion_StillUsesNoteAndSign()
    {
        yield return LoadGameScene();
        KiraController kira = KiraController.Instance;
        GameManager gm = GameManager.Instance;

        // 第一天首建前先让教学卡说话，琪拉不插话
        Assert.IsFalse(kira.TryShowSuggestion(SuggestionTrigger.General), "第一天首建前不应出建议");
        gm.totalBuildingsPlaced = 1;

        bool shown = kira.TryShowSuggestion(SuggestionTrigger.General);
        float timeout = 45f;
        while (!shown && timeout > 0f)
        {
            timeout -= Time.unscaledDeltaTime;
            yield return null;
            if (kira.CanShowSuggestion) shown = kira.TryShowSuggestion(SuggestionTrigger.General);
        }
        Assert.IsTrue(shown, "第 1 天没有可用建议");
        yield return null;

        Assert.IsTrue(kira.SuggestionKiraVisual.activeSelf, "建议没有使用举牌立绘");
        Assert.IsFalse(kira.NormalKiraVisual.activeSelf, "举牌时不应同时显示普通立绘");
        Assert.IsFalse(string.IsNullOrEmpty(kira.SuggestionText.text), "建议文本为空");
        Assert.IsFalse(kira.SpeechBubbleVisible, "建议不应走气泡");
    }

    // ---------------------------------------------------------------- F7

    private IEnumerator EnterFinale()
    {
        Time.timeScale = 4f;
        GameManager.Instance.JumpToFinale();

        float timeout = 20f;
        while (timeout > 0f)
        {
            if (FinaleManager.Instance != null && GameManager.Instance.CurrentState == GameState.Finale) break;
            timeout -= Time.unscaledDeltaTime;
            yield return null;
        }
        Assert.IsNotNull(FinaleManager.Instance, "FinaleManager 未启动");
        Assert.AreEqual(GameState.Finale, GameManager.Instance.CurrentState, "未进入第十日");
    }

    private static IEnumerator WaitForFirstWave(FinaleManager finale, FinalePresentation presentation)
    {
        float timeout = 20f;
        while (presentation == null && timeout > 0f)
        {
            presentation = Object.FindObjectOfType<FinalePresentation>();
            timeout -= Time.unscaledDeltaTime;
            yield return null;
        }
        Assert.IsNotNull(presentation, "终局演出层未创建");

        timeout = 20f;
        while (finale.TotalSpawned == 0 && timeout > 0f)
        {
            timeout -= Time.unscaledDeltaTime;
            yield return null;
        }
        Assert.Greater(finale.TotalSpawned, 0, "第一波没有开始");
    }

    [UnityTest]
    public IEnumerator Finale_KiraVisible_BeforeAndAfterFirstWave()
    {
        yield return LoadGameScene();
        yield return EnterFinale();
        FinaleManager finale = FinaleManager.Instance;

        FinalePresentation presentation = null;
        float timeout = 3f;
        while (presentation == null && timeout > 0f)
        {
            presentation = Object.FindObjectOfType<FinalePresentation>();
            timeout -= Time.unscaledDeltaTime;
            yield return null;
        }
        Assert.IsNotNull(presentation, "3 秒内没有终局演出层");
        Assert.IsTrue(presentation.KiraVisible, "终局开场琪拉不可见");

        yield return WaitForFirstWave(finale, presentation);
        Assert.IsTrue(presentation.KiraVisible, "第一波后琪拉从战场消失");
    }

    [UnityTest]
    public IEnumerator Finale_FirstWave_TriggersReversal()
    {
        yield return LoadGameScene();
        yield return EnterFinale();
        FinaleManager finale = FinaleManager.Instance;
        FinalePresentation presentation = null;
        yield return WaitForFirstWave(finale, presentation);
        presentation = Object.FindObjectOfType<FinalePresentation>();

        Assert.IsTrue(presentation.ReversalShown, "第一波没有触发反转");
        Assert.AreEqual(KiraExpression.State.Hollow, presentation.CurrentExpression, "反转表情不是 Hollow");
        Assert.AreEqual(KiraLineEvent.FirstWave, presentation.LastKiraLine, "反转台词不是 FirstWave");
        Assert.AreEqual("FirstWave", presentation.LastKiraLineId);
    }

    [Test]
    public void Finale_ReversalLine_ChangesWithBehavior()
    {
        string resentful = KiraLineBank.ReversalText(0.8f, 0);
        string neutral = KiraLineBank.ReversalText(0.2f, 0);
        string misled = KiraLineBank.ReversalText(0.2f, 5);
        Assert.AreNotEqual(resentful, neutral, "高怨恨没有换台词");
        Assert.AreNotEqual(misled, neutral, "被骗多次没有换台词");
        Assert.AreNotEqual(resentful, misled);
    }

    [UnityTest]
    public IEnumerator Finale_Kira_NotRegisteredAsResident()
    {
        yield return LoadGameScene();
        yield return EnterFinale();
        FinaleManager finale = FinaleManager.Instance;
        FinalePresentation presentation = null;
        yield return WaitForFirstWave(finale, presentation);

        Assert.IsNull(KiraController.Instance.GetComponent<ResidentAI>(), "琪拉被挂上了 ResidentAI");
        Assert.IsFalse(finale.activeResidents.Any(r => r != null && r.GetComponent<KiraController>() != null),
            "琪拉被加入 activeResidents");
    }

    [UnityTest]
    public IEnumerator Ending_HidesFinaleKira()
    {
        yield return LoadGameScene();
        FinalePresentation presentation = FinalePresentation.Create();
        presentation.Begin();
        yield return null;
        Assert.IsTrue(presentation.KiraVisible, "演示层开场琪拉不可见");

        presentation.StartCoroutine(presentation.ShowEnding("good", "测试结局。"));
        yield return new WaitForSecondsRealtime(0.2f);
        Assert.IsFalse(presentation.KiraVisible, "结局时战场琪拉未隐藏");

        Object.Destroy(presentation.gameObject);
        yield return null;
    }
}
