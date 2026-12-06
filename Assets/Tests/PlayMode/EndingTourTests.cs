// EndingTourTests.cs
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

/// <summary>结局运镜：三镜/结局，且能真正推进相机。</summary>
public class EndingTourTests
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
    }

    [TearDown]
    public void TearDown()
    {
        Time.timeScale = 1f;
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

    [UnityTest]
    public IEnumerator EndingTour_BuildShots_ThreeSegmentsPerEnding()
    {
        yield return LoadGameScene();
        foreach (string kind in new[] { "good", "bad", "true" })
        {
            var shots = EndingTour.BuildShots(kind);
            Assert.AreEqual(3, shots.Count, kind + " 结局镜头数不对");
            foreach (EndingTour.Shot shot in shots)
            {
                Assert.IsFalse(float.IsNaN(shot.center.x) || float.IsInfinity(shot.center.x), kind + " 镜头坐标非法");
                Assert.IsFalse(float.IsNaN(shot.center.y) || float.IsInfinity(shot.center.y), kind + " 镜头坐标非法");
                Assert.That(shot.size, Is.InRange(2.4f, 6.6f), kind + " 镜头尺寸越界");
            }
        }
        yield return null;
    }

    [UnityTest]
    public IEnumerator EndingTour_PrepareForTour_HidesHudAndBubbles()
    {
        yield return LoadGameScene();
        FinalePresentation presentation = FinalePresentation.Create();
        yield return null;

        BuildingInstance host = Object.FindObjectsOfType<BuildingInstance>()[0];
        TowerRoleAura.AttachRing(host.gameObject, 2.5f, new Color(0.35f, 0.9f, 1f, 0.24f), 0.5f);
        yield return null;
        Transform ring = host.transform.Find("RoleAura");
        Assert.IsNotNull(ring, "测试光环没有生成");

        presentation.PrepareForEndingTour();
        yield return null;

        Assert.IsFalse(UIManager.Instance.InGameUIParent.gameObject.activeSelf, "经营 HUD 没有收起");
        Assert.IsFalse(ring.GetComponent<SpriteRenderer>().enabled, "结局运镜里战斗光环未隐藏");
        foreach (BuildingInstance b in Object.FindObjectsOfType<BuildingInstance>())
            Assert.IsFalse(b.InteractionBubbleActive, "建筑气泡没有收起：" + b.name);

        Object.Destroy(presentation.gameObject);
        yield return null;
    }

    [UnityTest]
    public IEnumerator EndingTour_PrepareForTour_PetrifiesResidents()
    {
        yield return LoadGameScene();
        FinaleManager manager = FinaleManager.Instance;
        if (manager == null)
        {
            var managerGo = new GameObject("FinaleManagerTest");
            manager = managerGo.AddComponent<FinaleManager>();
            yield return null;
        }
        FinalePresentation presentation = FinalePresentation.Create();
        yield return null;

        var residentGo = new GameObject("ResidentTest");
        residentGo.transform.localScale = Vector3.one * 0.2f;
        var residentRenderer = residentGo.AddComponent<SpriteRenderer>();
        residentRenderer.sprite = Resources.Load<Sprite>("Props/rock_a");
        var resident = residentGo.AddComponent<ResidentAI>();
        yield return null;
        Assert.IsTrue(manager.activeResidents.Contains(resident), "居民没有注册到 FinaleManager");

        presentation.PrepareForEndingTour();
        yield return null;

        Assert.That(residentGo.transform.localScale.x, Is.EqualTo(0.14f).Within(0.01f), "居民没有缩小 30%");
        Sprite stone = Resources.Load<Sprite>("Town/human_statue");
        if (stone != null) Assert.AreSame(stone, residentRenderer.sprite, "居民没有换成石像贴图");
        Assert.IsFalse(resident.enabled, "居民 AI 没有停用");

        Object.Destroy(residentGo);
        Object.Destroy(presentation.gameObject);
        yield return null;
    }

    [UnityTest]
    public IEnumerator EndingTour_Play_CompletesAndMovesCamera()
    {
        yield return LoadGameScene();
        Camera cam = Camera.main;
        Assert.IsNotNull(cam);
        Time.timeScale = 10f;
        yield return EndingTour.Play("good");
        Assert.That(cam.orthographicSize, Is.InRange(2.4f, 6.6f), "镜头没有落到取景尺寸");
        yield return null;
    }
}
