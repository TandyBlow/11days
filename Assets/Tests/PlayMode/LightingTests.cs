// LightingTests.cs
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

/// <summary>时段光与悬停透明的兼容性。</summary>
public class LightingTests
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
        DayLighting.ProgressOverride = -1f;
        WindowGlow.GlobalStrength = 1f;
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
    public IEnumerator DayLighting_WindowGlow_RampsTowardDusk()
    {
        yield return LoadGameScene();
        DayLighting.ProgressOverride = 0.1f;
        yield return null;
        yield return null;
        float day = WindowGlow.GlobalStrength;

        DayLighting.ProgressOverride = 0.95f;
        yield return null;
        yield return null;
        float dusk = WindowGlow.GlobalStrength;

        Assert.AreEqual(1f, Shader.GetGlobalFloat("_DayLightingOn"), "时段光未启用全局参数");
        Assert.Greater(dusk, day + 0.4f, "窗光没有随天色变暗增强");
    }

    [UnityTest]
    public IEnumerator DayLighting_RimDirection_MovesAcrossDay()
    {
        yield return LoadGameScene();
        DayLighting.ProgressOverride = 0.1f;
        yield return null;
        yield return null;
        Vector4 morning = Shader.GetGlobalVector("_DayLightDir");

        DayLighting.ProgressOverride = 0.8f;
        yield return null;
        yield return null;
        Vector4 evening = Shader.GetGlobalVector("_DayLightDir");

        Assert.Less(morning.x, 0f, "晨光应从左上打来");
        Assert.Greater(evening.x, 0.5f, "夕照应转到右侧");
    }

    [UnityTest]
    public IEnumerator WindowGlowOverlay_RendersAboveDayGrade()
    {
        yield return LoadGameScene();
        yield return new WaitForSecondsRealtime(3.5f);

        GameObject overlay = GameObject.Find("WindowGlowOverlay");
        GameObject grade = GameObject.Find("DayGrade");
        Assert.IsNotNull(overlay, "没有 WindowGlowOverlay");
        Assert.IsNotNull(grade, "没有 DayGrade");
        Assert.Greater(overlay.transform.GetSiblingIndex(), grade.transform.GetSiblingIndex(),
            "窗光层必须在日色层之后渲染");

        DayLighting.ProgressOverride = 1f;
        yield return new WaitForSecondsRealtime(0.5f);
        Assert.Greater(MaxGlowAlpha(overlay), 0.3f, "夜间窗光太暗");

        DayLighting.ProgressOverride = 0.3f;
        yield return new WaitForSecondsRealtime(0.5f);
        Assert.Less(MaxGlowAlpha(overlay), 0.12f, "白天窗光太亮");
    }

    [UnityTest]
    public IEnumerator DayGrade_Multiplies_InsteadOfAlphaVeil()
    {
        yield return LoadGameScene();
        yield return null;

        GameObject grade = GameObject.Find("DayGrade");
        Assert.IsNotNull(grade, "没有 DayGrade");
        var img = grade.GetComponent<UnityEngine.UI.Image>();
        Assert.IsNotNull(img, "DayGrade 不是 Image");
        Assert.IsNotNull(img.material, "DayGrade 没有材质");
        Assert.AreEqual("UI/DayGradeMultiply", img.material.shader.name,
            "夜景色罩退回了 alpha 蒙灰，夜景会像白天盖灰滤镜");
        yield return null;
    }

    [UnityTest]
    public IEnumerator WindowGlowOverlay_PlacesRoadLamps()
    {
        yield return LoadGameScene();
        yield return new WaitForSecondsRealtime(2.5f);

        var overlay = Object.FindObjectOfType<WindowGlowOverlay>();
        Assert.IsNotNull(overlay, "没有 WindowGlowOverlay");
        Assert.Greater(overlay.RoadLampCount, 0, "夜间街道没有暖光池");
        yield return null;
    }

    [UnityTest]
    public IEnumerator ShopLight_OpenIsWarm_ClosedIsCool()
    {
        Color open = WindowGlowOverlay.ShopLightColor(true, 0.2f);
        Color closed = WindowGlowOverlay.ShopLightColor(false, 0.2f);
        Assert.Greater(open.r, open.b + 0.2f, "营业光应偏暖");
        Assert.Greater(closed.b, closed.r + 0.05f, "打烊光应偏冷");
        yield return null;
    }

    [UnityTest]
    public IEnumerator StreetLanterns_PlacedAlongRoads()
    {
        yield return LoadGameScene();
        yield return new WaitForSecondsRealtime(2.5f);

        if (IslandStyleR52.Available)
        {
            Assert.IsNull(Object.FindObjectOfType<StreetLanterns>(), "R52 岛面已停用旧灯柱");
            var overlay = Object.FindObjectOfType<WindowGlowOverlay>();
            Assert.IsNotNull(overlay, "R52 应以 WindowGlowOverlay 路灯光池替代灯柱");
            Assert.Greater(overlay.RoadLampCount, 0, "R52 路灯光池未生成");
            yield return null;
            yield break;
        }
        var lanterns = Object.FindObjectOfType<StreetLanterns>();
        Assert.IsNotNull(lanterns, "没有 StreetLanterns");
        Assert.Greater(lanterns.LampCount, 0, "道路上没有灯柱");
        yield return null;
    }

    private static float MaxGlowAlpha(GameObject overlay)
    {
        float max = 0f;
        foreach (var img in overlay.GetComponentsInChildren<UnityEngine.UI.Image>())
            if (img.gameObject.activeSelf) max = Mathf.Max(max, img.color.a);
        return max;
    }

    [UnityTest]
    public IEnumerator DayLighting_NightTint_IsBlueGray()
    {
        yield return LoadGameScene();
        DayLighting.ProgressOverride = 1f;
        yield return null;
        yield return null;
        Color tint = Shader.GetGlobalColor("_DayLightTint");
        Assert.Greater(tint.b, tint.r + 0.05f, "夜间环境色不够冷");
        Assert.Greater(WindowGlow.GlobalStrength, 0.9f, "夜间窗光没有全开");
    }

    [UnityTest]
    public IEnumerator DayLighting_DoesNotOverride_BuildingFade()
    {
        yield return LoadGameScene();
        BuildingInstance house = Object.FindObjectsOfType<BuildingInstance>()
            .FirstOrDefault(b => b.GetBuildingData() != null
                && b.GetBuildingData().buildingType == BuildingType.Residential);
        Assert.IsNotNull(house, "初始布局没有住宅");
        var fade = house.GetComponent<BuildingFade>();
        Assert.IsNotNull(fade, "住宅缺少悬停淡出组件");

        fade.SetHovered(true);
        yield return null;
        var sr = house.GetComponent<SpriteRenderer>();
        var block = new MaterialPropertyBlock();
        sr.GetPropertyBlock(block);
        float before = block.GetColor("_Color").a;

        DayLighting.ProgressOverride = 0.95f;
        yield return null;
        yield return null;
        sr.GetPropertyBlock(block);
        float after = block.GetColor("_Color").a;

        Assert.AreEqual(0.62f, before, 0.01f, "悬停淡出没有生效");
        Assert.AreEqual(before, after, 0.01f, "DayLighting 覆盖了悬停透明");
        fade.SetHovered(false);
    }
}
