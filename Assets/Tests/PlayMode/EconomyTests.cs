// EconomyTests.cs
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

/// <summary>批处理、晨间焦点、换作物与建造列表 ROI 的运行时回归。</summary>
public class EconomyTests
{
    private static readonly BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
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

    // ---------------------------------------------------------------- E3 晨间焦点

    [UnityTest]
    public IEnumerator DawnFocus_StartsOnDayTwo_AndHoldsTimer()
    {
        yield return LoadGameScene();
        GameManager gm = GameManager.Instance;
        var dayTimerField = typeof(GameManager).GetField("dayTimer", Private);
        Assert.IsNotNull(dayTimerField);
        Assert.IsFalse(gm.DawnChoicePending, "第一天先让玩家动手，不弹焦点卡");

        float running = (float)dayTimerField.GetValue(gm);
        yield return new WaitForSecondsRealtime(0.35f);
        Assert.Less((float)dayTimerField.GetValue(gm), running - 0.1f, "第一天日程应直接开始");

        int startDay = gm.day;
        gm.SkipCurrentDay();
        float timeout = 20f;
        while ((gm.day == startDay || gm.CurrentState == GameState.Transitioning) && timeout > 0f)
        {
            timeout -= Time.unscaledDeltaTime;
            yield return null;
        }
        Assert.AreEqual(startDay + 1, gm.day);
        Assert.IsTrue(gm.DawnChoicePending, "第二天应弹晨间焦点卡");

        float frozen = (float)dayTimerField.GetValue(gm);
        yield return new WaitForSecondsRealtime(0.35f);
        Assert.AreEqual(frozen, (float)dayTimerField.GetValue(gm), 0.001f, "未选择时日程应冻结");

        gm.ChooseFocus(DailyFocus.Shop);
        Assert.IsFalse(gm.DawnChoicePending);
        Assert.AreEqual(DailyFocus.Shop, gm.CurrentFocus);
        float afterChoice = (float)dayTimerField.GetValue(gm);
        yield return new WaitForSecondsRealtime(0.35f);
        Assert.Less((float)dayTimerField.GetValue(gm), afterChoice - 0.1f, "选择后日程应恢复");

        startDay = gm.day;
        gm.SkipCurrentDay();
        timeout = 20f;
        while ((gm.day == startDay || gm.CurrentState == GameState.Transitioning) && timeout > 0f)
        {
            timeout -= Time.unscaledDeltaTime;
            yield return null;
        }
        Assert.IsTrue(gm.DawnChoicePending, "新一天应再次弹卡");

        yield return new WaitForSecondsRealtime(GameManager.DawnChoiceSeconds + 0.6f);
        Assert.IsFalse(gm.DawnChoicePending, "超时后应自动跳过");
        Assert.AreEqual(DailyFocus.None, gm.CurrentFocus, "超时应回 None");
        float resumed = (float)dayTimerField.GetValue(gm);
        yield return new WaitForSecondsRealtime(0.3f);
        Assert.Less((float)dayTimerField.GetValue(gm), resumed - 0.05f, "超时后日程应恢复");
        yield return null;
    }

    [UnityTest]
    public IEnumerator DawnFocus_AppliesOnlyChosenCategoryAndExpiresNextDay()
    {
        yield return LoadGameScene();
        GameManager gm = GameManager.Instance;
        yield return SkipToNextDay();
        gm.ChooseFocus(DailyFocus.Farm);
        Assert.AreEqual(1.4f, gm.FarmSpeedMultiplier, 0.001f);
        Assert.AreEqual(0.75f, gm.ShopSpeedMultiplier, 0.001f);
        Assert.AreEqual(1f, gm.BuildCostMultiplier, 0.001f);

        BuildingInstance farm = FindFarm();
        Assert.IsNotNull(farm);
        farm.PlantCrop(0);
        var timerField = typeof(BuildingInstance).GetField("timer", Private);
        Assert.IsNotNull(timerField);
        timerField.SetValue(farm, 20f);

        float before = farm.StateTimer;
        float gameTimeBefore = Time.time;
        yield return new WaitForSeconds(0.8f);
        float elapsed = Time.time - gameTimeBefore;
        float sped = before - farm.StateTimer;
        Assert.Greater(sped, elapsed * 1.05f, "农田焦点应加快生长");
        Assert.Less(sped, elapsed * 1.45f, "农田焦点不应过度加速");

        int startDay = gm.day;
        gm.SkipCurrentDay();
        float timeout = 20f;
        while ((gm.day == startDay || gm.CurrentState == GameState.Transitioning) && timeout > 0f)
        {
            timeout -= Time.unscaledDeltaTime;
            yield return null;
        }
        Assert.AreEqual(startDay + 1, gm.day);
        Assert.AreEqual(DailyFocus.None, gm.CurrentFocus, "次日焦点应重置");
        Assert.AreEqual(1f, gm.FarmSpeedMultiplier, 0.001f);
        gm.ChooseFocus(DailyFocus.None);
        yield return null;
    }

    [UnityTest]
    public IEnumerator DawnFocus_BuildDiscountAppliesToListAndPlacement()
    {
        yield return LoadGameScene();
        GameManager gm = GameManager.Instance;
        yield return SkipToNextDay();
        gm.ChooseFocus(DailyFocus.Build);
        Assert.AreEqual(0.8f, gm.BuildCostMultiplier, 0.001f);

        BuildingData house = BuildManager.Instance.buildingDatabase.allBuildings.Find(b => b.name == "Resident_01");
        Assert.IsNotNull(house);
        int discounted = gm.GetBuildCost(house);
        Assert.AreEqual(160, discounted, "平房折后价应为 160");

        BuildMenuUI menu = Object.FindObjectOfType<BuildMenuUI>();
        Assert.IsNotNull(menu);
        menu.ToggleMenu();
        yield return new WaitForSecondsRealtime(0.45f);

        var content = (Transform)typeof(BuildMenuUI).GetField("contentParent", Private).GetValue(menu);
        Assert.IsNotNull(content);
        TMP_Text cardCost = null;
        foreach (BuildingListItemUI item in content.GetComponentsInChildren<BuildingListItemUI>(true))
        {
            var nameText = (TMP_Text)typeof(BuildingListItemUI).GetField("nameText", Private).GetValue(item);
            var costText = (TMP_Text)typeof(BuildingListItemUI).GetField("costText", Private).GetValue(item);
            if (nameText != null && costText != null && nameText.text.StartsWith(house.buildingName)) cardCost = costText;
        }
        Assert.IsNotNull(cardCost, "列表里找不到平房");
        StringAssert.Contains("160", cardCost.text, "列表价未应用建造焦点");
        menu.CloseMenuIfOpen();
        yield return null;

        gm.AddMoney(1000);
        int moneyBefore = gm.money;
        BuildManager bm = BuildManager.Instance;
        GridSystem grid = bm.GetGrid();
        int x = -1, y = -1;
        for (int gy = 2; gy <= grid.height - house.height && x < 0; gy++)
        {
            for (int gx = 2; gx <= grid.width - house.width && x < 0; gx++)
            {
                if (grid.CanBuildArea(gx, gy, house.width, house.height)) { x = gx; y = gy; }
            }
        }
        Assert.GreaterOrEqual(x, 0, "找不到空地");

        gm.RequestEnterBuildMode(house);
        var place = typeof(BuildManager).GetMethod("PlaceBuilding", Private);
        Assert.IsNotNull(place);
        place.Invoke(bm, new object[] { x, y });
        yield return null;
        Assert.AreEqual(moneyBefore - discounted, gm.money, "建造扣款未应用折扣");
        yield return null;
    }

    // ---------------------------------------------------------------- E2 批处理

    [UnityTest]
    public IEnumerator BatchHarvest_HarvestsAllMatureFarms()
    {
        yield return LoadGameScene();
        GameManager.Instance.ChooseFocus(DailyFocus.None);

        List<BuildingInstance> farms = Object.FindObjectsOfType<BuildingInstance>()
            .Where(b => b.GetBuildingData() != null && b.GetBuildingData().buildingType == BuildingType.Farmland)
            .Take(3).ToList();
        Assert.AreEqual(3, farms.Count, "初始布局应有至少 3 块农田");

        int expected = 0;
        foreach (BuildingInstance farm in farms)
        {
            ForceState(farm, BuildingInstance.BuildingState.rewardsRequired);
            expected += CropTable.Get(farm.CropIndex).Goods;
        }

        int goodsBefore = GameManager.Instance.goods;
        int gained = BuildManager.Instance.HarvestAll();

        Assert.AreEqual(expected, gained, "批量收获总量不对");
        Assert.AreEqual(goodsBefore + expected, GameManager.Instance.goods);
        foreach (BuildingInstance farm in farms)
            Assert.AreEqual(BuildingInstance.BuildingState.waiting, farm.CurrentState, "收获后应自动补种");
        yield return null;
    }

    [UnityTest]
    public IEnumerator AutoHarvest_StartsOnDayFive()
    {
        yield return LoadGameScene();
        GameManager.Instance.ChooseFocus(DailyFocus.None);
        BuildingInstance farm = Object.FindObjectsOfType<BuildingInstance>()
            .FirstOrDefault(b => b.GetBuildingData() != null
                                 && b.GetBuildingData().buildingType == BuildingType.Farmland);
        Assert.IsNotNull(farm, "初始布局应有农田");

        GameManager.Instance.day = 4;
        ForceState(farm, BuildingInstance.BuildingState.rewardsRequired);
        int goodsBefore = GameManager.Instance.goods;
        yield return new WaitForSeconds(2.4f);
        Assert.AreEqual(goodsBefore, GameManager.Instance.goods, "第 4 天不应自动收割");

        GameManager.Instance.day = 5;
        ForceState(farm, BuildingInstance.BuildingState.rewardsRequired);
        yield return new WaitForSeconds(2.4f);
        Assert.Greater(GameManager.Instance.goods, goodsBefore, "第 5 天起应自动收割");
        Assert.AreEqual(BuildingInstance.BuildingState.waiting, farm.CurrentState, "自动收割后应补种");
    }

    [UnityTest]
    public IEnumerator AutoRestock_StartsOnDaySeven()
    {
        yield return LoadGameScene();
        GameManager.Instance.ChooseFocus(DailyFocus.None);
        List<BuildingInstance> shops = new List<BuildingInstance>();
        yield return BuildShops(1, shops);
        BuildingInstance shop = shops[0];
        GameManager.Instance.goods = 200;

        GameManager.Instance.day = 6;
        ForceState(shop, BuildingInstance.BuildingState.goodsRequired);
        yield return new WaitForSeconds(2.4f);
        Assert.AreEqual(BuildingInstance.BuildingState.goodsRequired, shop.CurrentState,
            "第 6 天不应自动补货");

        GameManager.Instance.day = 7;
        ForceState(shop, BuildingInstance.BuildingState.goodsRequired);
        yield return new WaitForSeconds(2.4f);
        Assert.AreEqual(BuildingInstance.BuildingState.waiting, shop.CurrentState,
            "第 7 天起应自动补货");
    }

    [UnityTest]
    public IEnumerator BatchRestock_StopsWhenGoodsRunOut()
    {
        yield return LoadGameScene();
        GameManager.Instance.ChooseFocus(DailyFocus.None);

        List<BuildingInstance> shops = new List<BuildingInstance>();
        yield return BuildShops(4, shops);
        Assert.AreEqual(4, shops.Count);
        foreach (BuildingInstance shop in shops)
            ForceState(shop, BuildingInstance.BuildingState.goodsRequired);

        GameManager.Instance.goods = 20; // 4 家各需 10，只够 2 家
        int restocked = BuildManager.Instance.RestockAll();

        Assert.AreEqual(2, restocked);
        Assert.AreEqual(0, GameManager.Instance.goods, "货物不应为负");
        Assert.AreEqual(2, shops.Count(s => s.CurrentState == BuildingInstance.BuildingState.waiting));
        Assert.AreEqual(2, shops.Count(s => s.CurrentState == BuildingInstance.BuildingState.goodsRequired));
        yield return null;
    }

    [UnityTest]
    public IEnumerator BatchChips_HideInBuildAndDemolishModes()
    {
        yield return LoadGameScene();
        yield return null;
        HudDirector hud = Object.FindObjectOfType<HudDirector>();
        Assert.IsNotNull(hud);
        var harvest = (Button)typeof(HudDirector).GetField("harvestAllChip", Private).GetValue(hud);
        var restock = (Button)typeof(HudDirector).GetField("restockAllChip", Private).GetValue(hud);
        Assert.IsNotNull(harvest);
        Assert.IsNotNull(restock);
        Assert.IsTrue(harvest.gameObject.activeSelf, "Normal 下应显示批量按钮");

        GameManager.Instance.RequestEnterBuildMode(
            BuildManager.Instance.buildingDatabase.allBuildings.Find(b => b.name == "Road_01"));
        yield return null;
        Assert.IsFalse(harvest.gameObject.activeSelf, "建造模式应隐藏批量按钮");
        GameManager.Instance.RequestEnterNormalMode();
        yield return null;
        Assert.IsTrue(harvest.gameObject.activeSelf);

        BuildManager.Instance.EnterDemolishMode();
        yield return null;
        Assert.IsFalse(harvest.gameObject.activeSelf, "拆除模式应隐藏批量按钮");
        BuildManager.Instance.ExitDemolishMode();
        yield return null;
        Assert.IsTrue(harvest.gameObject.activeSelf);
        yield return null;
    }

    // ---------------------------------------------------------------- E2b 住户口粮

    [UnityTest]
    public IEnumerator HouseRent_ConsumesFoodAndHalvesWhenShort()
    {
        yield return LoadGameScene();
        GameManager gm = GameManager.Instance;
        BuildingInstance house = null;
        foreach (BuildingInstance candidate in Object.FindObjectsOfType<BuildingInstance>())
        {
            BuildingData data = candidate.GetBuildingData();
            if (data != null && data.buildingType == BuildingType.Residential && candidate.IsConnectedToRoad)
            {
                house = candidate;
                break;
            }
        }
        Assert.IsNotNull(house, "初始布局没有连路住宅");
        int food = house.GetBuildingData().population;
        int reward = house.GetBuildingData().rewards;

        gm.goods = 0;
        gm.money = 0;
        ForceState(house, BuildingInstance.BuildingState.rewardsRequired);
        house.HandleInteraction();
        Assert.AreEqual(reward / 2, gm.money, "缺粮时只应收到一半租金");

        gm.goods = food + 10;
        gm.money = 0;
        ForceState(house, BuildingInstance.BuildingState.rewardsRequired);
        house.HandleInteraction();
        Assert.AreEqual(reward, gm.money, "有粮时应收到全额租金");
        Assert.AreEqual(10, gm.goods, "应扣除住户口粮");
        yield return null;
    }

    // ---------------------------------------------------------------- E3 HUD 供需条

    [UnityTest]
    public IEnumerator HudSupplyStrip_MatchesEconomyMath()
    {
        yield return LoadGameScene();
        GameManager gm = GameManager.Instance;
        gm.ChooseFocus(DailyFocus.None);
        yield return new WaitForSecondsRealtime(0.6f);

        HudDirector hud = Object.FindObjectOfType<HudDirector>();
        Assert.IsNotNull(hud);
        var supply = (TMP_Text)typeof(HudDirector).GetField("supplyText", Private).GetValue(hud);
        var focus = (TMP_Text)typeof(HudDirector).GetField("focusText", Private).GetValue(hud);
        Assert.IsNotNull(supply);
        Assert.IsNotNull(focus);

        EconomyMath.TownFlow flow = EconomyMath.MeasureTown(gm.population,
            gm.FarmSpeedMultiplier, gm.ShopSpeedMultiplier);
        StringAssert.Contains($"货物 +{flow.GoodsPerMinute:0}/分", supply.text);
        StringAssert.Contains($"商铺 {SignedExpect(flow.DemandPerMinute)}", supply.text);
        StringAssert.Contains($"口粮 {SignedExpect(flow.FoodPerMinute)}", supply.text);
        StringAssert.DoesNotContain("-0", supply.text);
        StringAssert.Contains("焦点：无", focus.text);
        yield return null;
    }

    // 与 HudDirector.Signed 同规则：0 显示 0，正数显示 -N
    private static string SignedExpect(float value)
    {
        int rounded = Mathf.RoundToInt(value);
        return rounded > 0 ? "-" + rounded : "0";
    }

    // ---------------------------------------------------------------- E4 换作物

    [UnityTest]
    public IEnumerator CropSwitch_OnGrowingFarm_ResetsTimer()
    {
        yield return LoadGameScene();
        GameManager.Instance.ChooseFocus(DailyFocus.None);
        BuildingInstance farm = FindFarm();
        Assert.IsNotNull(farm);
        farm.PlantCrop(0);
        var timerField = typeof(BuildingInstance).GetField("timer", Private);
        Assert.IsNotNull(timerField);
        timerField.SetValue(farm, 5f);
        int goodsBefore = GameManager.Instance.goods;

        farm.HandleInteraction(); // 生长中点击应打开换作物
        yield return null;
        Assert.IsTrue(CropPicker.IsOpen, "点击生长中的农田应打开作物选择器");
        CropPicker picker = Object.FindObjectOfType<CropPicker>();
        Assert.IsNotNull(picker);
        foreach (TMP_Text info in picker.GetComponentsInChildren<TMP_Text>(true))
        {
            if (info.name != "Info") continue;
            Assert.LessOrEqual(info.GetPreferredValues(info.text, 186f, 0f).y, 40f,
                "作物信息行溢出卡片: " + info.text);
        }
        var choose = typeof(CropPicker).GetMethod("Choose", Private);
        Assert.IsNotNull(choose);
        choose.Invoke(picker, new object[] { 2 });

        Assert.AreEqual("南瓜", farm.CropName);
        Assert.AreEqual(BuildingInstance.BuildingState.waiting, farm.CurrentState);
        Assert.AreEqual(CropTable.Get(2).Seconds, farm.StateTimer, 0.01f, "换作物应重置生长计时");
        Assert.AreEqual(goodsBefore, GameManager.Instance.goods, "换作物不应改变货物");
        Assert.IsFalse(CropPicker.IsOpen, "选择后选择器应关闭");
        yield return null;
    }

    [UnityTest]
    public IEnumerator Crop_AutoReplantUsesChosenCrop()
    {
        yield return LoadGameScene();
        GameManager.Instance.ChooseFocus(DailyFocus.None);
        BuildingInstance farm = FindFarm();
        Assert.IsNotNull(farm);
        farm.SwitchCrop(2); // 南瓜
        var timerField = typeof(BuildingInstance).GetField("timer", Private);
        Assert.IsNotNull(timerField);
        timerField.SetValue(farm, 0.05f);
        int goodsBefore = GameManager.Instance.goods;
        yield return new WaitForSeconds(0.3f);
        Assert.AreEqual(BuildingInstance.BuildingState.rewardsRequired, farm.CurrentState, "作物应成熟");

        farm.HandleInteraction();
        Assert.AreEqual(goodsBefore + CropTable.Get(2).Goods, GameManager.Instance.goods);
        Assert.AreEqual("南瓜", farm.CropName, "自动补种应沿用刚选的作物");
        Assert.AreEqual(BuildingInstance.BuildingState.waiting, farm.CurrentState);
        yield return null;
    }

    // ---------------------------------------------------------------- E5 建造列表 ROI

    [UnityTest]
    public IEnumerator BuildList_ShowsRoiMetrics()
    {
        yield return LoadGameScene();
        GameManager gm = GameManager.Instance;
        gm.ChooseFocus(DailyFocus.None);
        gm.day = 9;
        UnlockManager.Instance.CheckForUnlocks(9);
        gm.AddMoney(20000);
        yield return null;

        BuildMenuUI menu = Object.FindObjectOfType<BuildMenuUI>();
        Assert.IsNotNull(menu);
        menu.ToggleMenu();
        yield return new WaitForSecondsRealtime(0.45f);

        var tabs = (System.Collections.IList)typeof(BuildMenuUI).GetField("tabs", Private).GetValue(menu);
        Toggle commercialTab = null;
        foreach (object tab in tabs)
        {
            var category = (BuildingType)tab.GetType().GetField("Category").GetValue(tab);
            if (category == BuildingType.Commercial)
                commercialTab = (Toggle)tab.GetType().GetField("Toggle").GetValue(tab);
        }
        Assert.IsNotNull(commercialTab);
        commercialTab.isOn = true;
        yield return null;
        yield return new WaitForSecondsRealtime(0.1f);

        var content = (Transform)typeof(BuildMenuUI).GetField("contentParent", Private).GetValue(menu);
        Assert.IsNotNull(content);
        int withMetrics = 0;
        foreach (BuildingListItemUI item in content.GetComponentsInChildren<BuildingListItemUI>(true))
        {
            var costText = (TMP_Text)typeof(BuildingListItemUI).GetField("costText", Private).GetValue(item);
            Transform effect = item.transform.Find("Effect");
            if (effect == null || !effect.gameObject.activeSelf) continue;
            var effectText = effect.GetComponent<TMP_Text>();
            Assert.IsNotNull(effectText);
            StringAssert.Contains("/分", effectText.text, "缺少每分钟数值");
            StringAssert.Contains("回本", effectText.text, "缺少回本时间");
            var effectRect = (RectTransform)effect;
            var costRect = (RectTransform)costText.transform;
            Assert.LessOrEqual(effectText.GetPreferredValues(effectText.text, effectRect.rect.width, 0f).y,
                effectRect.rect.height + 1f, "ROI 文本溢出卡片: " + effectText.text);
            Assert.LessOrEqual(costText.GetPreferredValues(costText.text, costRect.rect.width, 0f).x,
                costRect.rect.width + 1f, "价格文本溢出卡片: " + costText.text);
            StringAssert.Contains(gm.GetBuildCost(
                (BuildingData)typeof(BuildingListItemUI).GetField("buildingData", Private).GetValue(item)).ToString(),
                costText.text, "列表价与扣款来源不一致");
            withMetrics++;
        }
        Assert.GreaterOrEqual(withMetrics, 6, "商业 1-6 级都应显示 ROI");

        gm.money = 0;
        yield return null;
        foreach (BuildingListItemUI item in content.GetComponentsInChildren<BuildingListItemUI>(true))
        {
            Transform effect = item.transform.Find("Effect");
            if (effect == null || !effect.gameObject.activeSelf) continue;
            Assert.IsFalse(item.GetComponent<Button>().interactable, "钱不够时应灰显");
        }

        gm.AddMoney(30000);
        yield return null;
        foreach (BuildingListItemUI item in content.GetComponentsInChildren<BuildingListItemUI>(true))
        {
            Transform effect = item.transform.Find("Effect");
            if (effect == null || !effect.gameObject.activeSelf) continue;
            Assert.IsTrue(item.GetComponent<Button>().interactable, "钱够时应恢复可点");
        }
        menu.CloseMenuIfOpen();
        yield return null;
    }

    // ---------------------------------------------------------------- 经济结算完整性

    [UnityTest]
    public IEnumerator Commercial_CompletionRequiresRestock_NoFreeStock()
    {
        yield return LoadGameScene();
        GameManager gm = GameManager.Instance;
        gm.ChooseFocus(DailyFocus.None);

        List<BuildingInstance> shops = new List<BuildingInstance>();
        yield return BuildShops(1, shops);
        BuildingInstance shop = shops[0];

        // 走完整的工地流程，专门验证 CompleteConstruction 不会赠送库存
        shop.ApplyConstructionStage(0);
        int guard = 0;
        while (shop.IsUnderConstruction && guard++ < 10)
        {
            shop.HandleInteraction();
            yield return null;
        }
        Assert.IsFalse(shop.IsUnderConstruction, "施工没有完成");
        Assert.AreEqual(BuildingInstance.BuildingState.goodsRequired, shop.CurrentState,
            "商铺完工后应等待补货，而不是直接持有一批免费库存");

        var stockField = typeof(BuildingInstance).GetField("stockCounter", Private);
        Assert.IsNotNull(stockField);
        Assert.AreEqual(0, (int)stockField.GetValue(shop), "完工时库存应为 0");

        int need = shop.GetBuildingData().goodsNeeded;
        gm.goods = need + 10;
        int moneyBefore = gm.money;
        shop.HandleInteraction();
        Assert.AreEqual(BuildingInstance.BuildingState.waiting, shop.CurrentState);
        Assert.AreEqual(need, (int)stockField.GetValue(shop), "补货后库存应等于本批货量");
        Assert.AreEqual(10, gm.goods, "补货应消耗货物");
        Assert.AreEqual(moneyBefore, gm.money, "补货不应产生现金");
        yield return null;
    }

    [UnityTest]
    public IEnumerator Commercial_NoStock_DoesNotBank()
    {
        yield return LoadGameScene();
        GameManager gm = GameManager.Instance;
        gm.ChooseFocus(DailyFocus.None);

        List<BuildingInstance> shops = new List<BuildingInstance>();
        yield return BuildShops(1, shops);
        BuildingInstance shop = shops[0];
        var stockField = typeof(BuildingInstance).GetField("stockCounter", Private);
        var timerField = typeof(BuildingInstance).GetField("timer", Private);
        stockField.SetValue(shop, 0);
        ForceState(shop, BuildingInstance.BuildingState.waiting);
        timerField.SetValue(shop, 0.01f);

        int moneyBefore = gm.money;
        yield return new WaitForSeconds(0.2f);
        Assert.AreEqual(moneyBefore, gm.money, "零库存商铺不应凭空入账");
        Assert.AreEqual(BuildingInstance.BuildingState.goodsRequired, shop.CurrentState,
            "零库存商铺应回到补货状态");
    }

    [UnityTest]
    public IEnumerator Economy_PausesOutsideNormal_TransitionAndBuildMode()
    {
        yield return LoadGameScene();
        GameManager gm = GameManager.Instance;
        gm.ChooseFocus(DailyFocus.None);

        List<BuildingInstance> shops = new List<BuildingInstance>();
        yield return BuildShops(1, shops);
        BuildingInstance shop = shops[0];
        var stockField = typeof(BuildingInstance).GetField("stockCounter", Private);
        var timerField = typeof(BuildingInstance).GetField("timer", Private);
        ForceState(shop, BuildingInstance.BuildingState.waiting);
        stockField.SetValue(shop, 3);
        timerField.SetValue(shop, 0.01f);

        var updateState = typeof(GameManager).GetMethod("UpdateGameState", Private);
        Assert.IsNotNull(updateState);
        updateState.Invoke(gm, new object[] { GameState.Transitioning });
        yield return new WaitForSeconds(0.6f);
        Assert.AreEqual(3, (int)stockField.GetValue(shop), "换日期间不应成交");
        Assert.AreEqual(0.01f, (float)timerField.GetValue(shop), 0.001f, "换日期间不应走售卖计时");

        gm.RequestEnterNormalMode();
        yield return null;
        Assert.AreEqual(GameState.Normal, gm.CurrentState);
        yield return new WaitForSeconds(0.2f);
        Assert.Greater((float)timerField.GetValue(shop), 0.5f, "回到 Normal 后售卖计时应继续");
    }

    [UnityTest]
    public IEnumerator Trade_SellSurplusKeepsReserve()
    {
        yield return LoadGameScene();
        GameManager gm = GameManager.Instance;
        gm.ChooseFocus(DailyFocus.None);

        gm.population = 10;
        gm.goods = 200;
        gm.day = 2;
        int moneyBefore = gm.money;
        int expected = TradeManager.Quote(200, 10, 2);
        Assert.AreEqual(144, expected, "总价应为 120 余货 × 1.2");
        Assert.AreEqual(expected, TradeManager.SellSurplus(), "外销入账不对");
        Assert.AreEqual(80, gm.goods, "必须保留口粮储备");
        Assert.AreEqual(moneyBefore + expected, gm.money);
        Assert.AreEqual(0, TradeManager.SellSurplus(), "储备以下不应再卖");

        gm.day = 3;
        gm.goods = 100;
        Assert.AreEqual(36, TradeManager.Quote(100, 10, 3), "集市日应按 1.8 金/货");
        Assert.AreEqual(36, TradeManager.SellSurplus(), "次日应能再下一单");
        Assert.AreEqual(80, gm.goods, "集市日也只卖储备以上的 20 货");
        Assert.AreEqual(0, TradeManager.SellSurplus(), "同一天只能下一单");
        yield return null;
    }

    // ---------------------------------------------------------------- helpers

    [UnityTest]
    public IEnumerator Upgrade_Commercial_InPlaceKeepsPositionAndChargesTradeIn()
    {
        yield return LoadGameScene();
        GameManager gm = GameManager.Instance;
        if (gm.DawnChoicePending) gm.ChooseFocus(DailyFocus.None);

        var shops = new List<BuildingInstance>();
        yield return BuildShops(1, shops);
        BuildingInstance shop = shops[0];
        Vector3 position = shop.transform.position;
        BuildManager bm = BuildManager.Instance;
        BuildingData data = shop.GetBuildingData();
        BuildingData next = bm.NextUpgrade(data);
        Assert.IsNotNull(next, "Commercial_01 应有下一档");
        int cost = bm.UpgradeCost(data, next);
        gm.AddMoney(cost + 1000);
        int before = gm.money;

        Assert.IsTrue(bm.TryUpgrade(shop), "升级失败");
        yield return null;

        BuildingInstance upgraded = Object.FindObjectsOfType<BuildingInstance>()
            .FirstOrDefault(b => b.GetBuildingData() != null && b.GetBuildingData().name == next.name);
        Assert.IsNotNull(upgraded, "升级后没有新档建筑");
        Assert.AreEqual(next.name, upgraded.GetBuildingData().name);
        Assert.AreEqual(position.x, upgraded.transform.position.x, 0.001f, "升级不应移动位置");
        Assert.AreEqual(position.y, upgraded.transform.position.y, 0.001f, "升级不应移动位置");
        Assert.AreEqual(before - cost, gm.money, "升级应按折价扣款");
    }

    private static BuildingInstance FindFarm()
    {
        foreach (BuildingInstance candidate in Object.FindObjectsOfType<BuildingInstance>())
        {
            BuildingData data = candidate.GetBuildingData();
            if (data != null && data.buildingType == BuildingType.Farmland) return candidate;
        }
        return null;
    }

    private IEnumerator SkipToNextDay()
    {
        GameManager gm = GameManager.Instance;
        int startDay = gm.day;
        gm.SkipCurrentDay();
        float timeout = 20f;
        while ((gm.day == startDay || gm.CurrentState == GameState.Transitioning) && timeout > 0f)
        {
            timeout -= Time.unscaledDeltaTime;
            yield return null;
        }
        Assert.AreEqual(startDay + 1, gm.day, "跳日失败");
    }

    private static void ForceState(BuildingInstance building, BuildingInstance.BuildingState state)
    {
        var changeState = typeof(BuildingInstance).GetMethod("ChangeState", Private);
        Assert.IsNotNull(changeState);
        changeState.Invoke(building, new object[] { state });
    }

    private IEnumerator BuildShops(int count, List<BuildingInstance> shops)
    {
        BuildManager bm = BuildManager.Instance;
        GameManager gm = GameManager.Instance;
        GridSystem grid = bm.GetGrid();
        BuildingData shopData = bm.buildingDatabase.allBuildings.Find(b => b.name == "Commercial_01");
        Assert.IsNotNull(shopData);
        gm.AddMoney(shopData.cost * count + 1000);

        for (int i = 0; i < count; i++)
        {
            int x = -1, y = -1;
            for (int gy = 2; gy <= grid.height - shopData.height && x < 0; gy++)
            {
                for (int gx = 2; gx <= grid.width - shopData.width && x < 0; gx++)
                {
                    if (!grid.CanBuildArea(gx, gy, shopData.width, shopData.height)) continue;
                    if (!HasRoadAdjacent(grid, gx, gy, shopData.width, shopData.height)) continue;
                    x = gx;
                    y = gy;
                }
            }
            Assert.GreaterOrEqual(x, 0, "找不到放商铺的空地");

            gm.RequestEnterBuildMode(shopData);
            var place = typeof(BuildManager).GetMethod("PlaceBuilding", Private);
            Assert.IsNotNull(place);
            place.Invoke(bm, new object[] { x, y });
            yield return null;

            PlacedObject placed = grid.GetGridObject(x, y)?.GetPlacedObject();
            BuildingInstance shop = placed != null ? placed.GetInstance() : null;
            Assert.IsNotNull(shop, "商铺未落地");
            shop.ApplyConstructionStage(-1);
            shop.UpdateRoadConnectionStatus();
            Assert.IsTrue(shop.IsConnectedToRoad, "商铺未连接道路");
            shops.Add(shop);
            yield return null;
        }
    }

    private static bool HasRoadAdjacent(GridSystem grid, int x, int y, int width, int height)
    {
        return grid.GetNeighborsOfArea(x, y, width, height).Any(p =>
        {
            BuildingData data = p != null ? p.GetBuildingData() : null;
            return data != null && data.buildingType == BuildingType.Road;
        });
    }
}
