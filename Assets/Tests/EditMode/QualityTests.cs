// QualityTests.cs
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>资产/数据层的回归检查：预制体接线、数据库完整、存档字段、资源存在。</summary>
public class QualityTests
{
    [Test]
    public void BuildingPrefabs_HaveSpritesAndBubbleIcons()
    {
        string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs/Buildings" });
        Assert.GreaterOrEqual(guids.Length, 16, "建筑预制体数量异常");

        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var sr = root.GetComponent<SpriteRenderer>();
                Assert.IsNotNull(sr, path + " 缺少 SpriteRenderer");
                Assert.IsNotNull(sr.sprite, path + " 缺少 Sprite");

                var bubble = root.transform.Find("InteractionBubble");
                if (bubble != null)
                {
                    var bsr = bubble.GetComponent<SpriteRenderer>();
                    Assert.IsNotNull(bsr, path + " 的泡泡缺少 SpriteRenderer");
                    Assert.AreEqual("Building", bsr.sortingLayerName, path + " 泡泡不在 Building 排序层");

                    var bi = root.GetComponent<BuildingInstance>();
                    if (bi != null)
                    {
                        var so = new SerializedObject(bi);
                        Assert.IsNotNull(so.FindProperty("goodsBubbleSprite").objectReferenceValue,
                            path + " 未配置补货图标");
                        Assert.IsNotNull(so.FindProperty("cashBubbleSprite").objectReferenceValue,
                            path + " 未配置收钱图标");
                    }
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
    }

    [Test]
    public void Databases_AreComplete()
    {
        var buildings = Resources.Load<BuildingDatabase>("BuildingDatabase");
        Assert.IsNotNull(buildings, "BuildingDatabase 缺失");
        Assert.GreaterOrEqual(buildings.allBuildings.Count, 17);
        foreach (var b in buildings.allBuildings)
        {
            Assert.IsNotNull(b, "BuildingDatabase 有空项");
            Assert.IsNotNull(b.prefab, b.name + " 没有 prefab");
            Assert.GreaterOrEqual(b.cost, 0);
        }

        var suggestions = Resources.Load<SuggestionDatabase>("SuggestionDatabase");
        Assert.IsNotNull(suggestions, "SuggestionDatabase 缺失");
        Assert.GreaterOrEqual(suggestions.allSuggestions.Count, 20);
        int misleading = 0;
        foreach (var s in suggestions.allSuggestions)
        {
            Assert.IsNotNull(s);
            Assert.IsFalse(string.IsNullOrWhiteSpace(s.suggestionText), s.name + " 文案为空");
            if (s.isMisleading) misleading++;
        }
        Assert.GreaterOrEqual(misleading, 6, "伪建议数量不足，无法支撑逐日反转");
    }

    [Test]
    public void SaveData_RoundtripKeepsNewFields()
    {
        var data = new SaveData
        {
            day = 7,
            money = 1234,
            goods = 56,
            isNewGamePlus = true,
            suggestionCount = 12,
            misleadingSuggestionCount = 3,
        };
        data.placedBuildings.Add(new BuildingSaveData
        {
            buildingName = "Resident_01",
            gridX = 3,
            gridY = 9,
            currentState = BuildingInstance.BuildingState.waiting,
            timer = 12.5f,
            stockCounter = 4,
            cropType = 2,
            constructionStage = 1,
        });

        string json = JsonUtility.ToJson(data);
        SaveData back = JsonUtility.FromJson<SaveData>(json);
        Assert.IsTrue(back.isNewGamePlus);
        Assert.AreEqual(7, back.day);
        Assert.AreEqual(12, back.suggestionCount);
        Assert.AreEqual(1, back.placedBuildings.Count);
        Assert.AreEqual(2, back.placedBuildings[0].cropType);
        Assert.AreEqual(1, back.placedBuildings[0].constructionStage);
        Assert.AreEqual(4, back.placedBuildings[0].stockCounter);
        Assert.GreaterOrEqual(SaveData.CurrentVersion, 4);
    }

    [Test]
    public void CropTable_HasDistinctTradeoffs()
    {
        Assert.AreEqual(3, CropTable.All.Length);
        var fast = CropTable.Get(0);
        var slow = CropTable.Get(2);
        Assert.Less(fast.Seconds, slow.Seconds);
        Assert.Less(fast.Goods, slow.Goods);
        foreach (var crop in CropTable.All)
        {
            Assert.Greater(crop.Seconds, 0f);
            Assert.Greater(crop.Goods, 0);
            Assert.IsFalse(string.IsNullOrEmpty(crop.Name));
            Assert.IsNotNull(Resources.Load<Sprite>(crop.Icon), crop.Name + " 图标缺失");
        }
    }

    [Test]
    public void RequiredResources_Exist()
    {
        Assert.IsNotNull(Resources.Load<TMPro.TMP_FontAsset>("MaoKenZhuYuanTi-MaokenZhuyuanTi-2 SDF"),
            "字体资源缺失");

        foreach (string sprite in new[]
                 {
                     "UI/ui_button", "UI/ui_icon_pop", "UI/suggestion_note", "UI/bubble_build",
                     "UI/Scaffold", "UI/crop_radish", "UI/crop_wheat", "UI/crop_pumpkin"
                 })
        {
            Assert.IsNotNull(Resources.Load<Sprite>(sprite), "缺少精灵 " + sprite);
        }

        foreach (string clip in new[]
                 {
                     "Audio/Music/music_day", "Audio/Music/music_unease", "Audio/Music/music_finale",
                     "Audio/Music/music_menu", "Audio/Sfx/coin", "Audio/Sfx/build", "Audio/Sfx/kira",
                     "Audio/Sfx/monster_spawn", "Audio/Sfx/building_destroy"
                 })
        {
            Assert.IsNotNull(Resources.Load<AudioClip>(clip), "缺少音频 " + clip);
        }
    }

    [Test]
    public void BuildSettings_ContainsPlayableScenes()
    {
        var scenes = new List<string>();
        foreach (var scene in EditorBuildSettings.scenes)
        {
            if (scene.enabled) scenes.Add(scene.path);
        }
        CollectionAssert.Contains(scenes, "Assets/Scenes/SampleScene.unity");
        CollectionAssert.Contains(scenes, "Assets/Scenes/MainMenu.unity");
        CollectionAssert.DoesNotContain(scenes, "Assets/Scenes/GameScene.unity",
            "废弃的 GameScene 不应进入构建");
    }

    [Test]
    public void RoadAndWaterSprites_MatchIslandScale()
    {
        for (int i = 0; i < 16; i++)
        {
            var road = Resources.Load<Sprite>($"Ground/Road/road_{i:00}");
            Assert.IsNotNull(road, "缺少道路拼接贴图 " + i);
            Assert.AreEqual(0f, road.pivot.y, 0.6f, $"road_{i:00} 的 pivot 应在底部中心");
        }

        var island = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Resources/IslandR21/island_hand.png");
        Assert.IsNotNull(island);
        foreach (string name in new[] { "island_foam_r22", "island_water_shadow_r22" })
        {
            var water = Resources.Load<Sprite>("Ground/Water/" + name);
            Assert.IsNotNull(water, "缺少水面贴图 " + name);
            Assert.AreEqual(island.bounds.size.x, water.bounds.size.x, 0.1f, name + " 与岛屿宽度不一致");
            Assert.AreEqual(island.bounds.size.y, water.bounds.size.y, 0.1f, name + " 与岛屿高度不一致");
        }
    }

    [Test]
    public void PlayerSettings_HasProductName()
    {
        Assert.AreEqual("第十一日", PlayerSettings.productName);
        Assert.GreaterOrEqual(PlayerSettings.defaultScreenWidth, 1280);
    }
}
