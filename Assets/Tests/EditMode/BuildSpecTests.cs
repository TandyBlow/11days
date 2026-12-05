// BuildSpecTests.cs
using NUnit.Framework;
using UnityEngine;

/// <summary>建筑规格回归：贴图宽度对占地、底部锚点、碰撞盒必须与贴图一致。</summary>
public class BuildSpecTests
{
    private const float CellSize = 0.2f;
    private const float DiamondRatio = 1.41421356f;

    private static BuildingDatabase Database => Resources.Load<BuildingDatabase>("BuildingDatabase");

    [Test]
    public void EveryBuildingWithPrefab_FollowsTheBuildSpec()
    {
        Assert.IsNotNull(Database, "BuildingDatabase 缺失");
        int checkedCount = 0;

        foreach (BuildingData data in Database.allBuildings)
        {
            if (data == null || data.prefab == null) continue;
            checkedCount++;
            string label = data.name;

            Assert.Greater(data.width, 0, label + " width");
            Assert.Greater(data.height, 0, label + " height");

            SpriteRenderer sr = data.prefab.GetComponent<SpriteRenderer>();
            Assert.IsNotNull(sr, label + " 根节点缺少 SpriteRenderer");
            Assert.IsNotNull(sr.sprite, label + " 根节点没有 Sprite");

            Bounds sprite = sr.sprite.bounds;
            float scaleX = data.prefab.transform.localScale.x;
            float worldWidth = sprite.size.x * scaleX;
            float footprintWidth = data.width * CellSize * DiamondRatio;

            // 地面类建筑必须正好盖住占地菱形；装饰允许树冠这类合理外扩
            if (data.buildingType != BuildingType.Decoration)
            {
                Assert.AreEqual(footprintWidth, worldWidth, footprintWidth * 0.06f,
                    label + " 贴图宽度与占地不符");
            }

            Vector2 pivot = new Vector2(-sprite.min.x / sprite.size.x, -sprite.min.y / sprite.size.y);
            Assert.AreEqual(0.5f, pivot.x, 0.02f, label + " 水平 pivot 不在中心");
            // 树带烘焙地面阴影，pivot 需上移 0.134 才能让树干落地
            float pivotLimit = data.buildingType == BuildingType.Decoration ? 0.14f : 0.02f;
            Assert.LessOrEqual(pivot.y, pivotLimit, label + " 贴图没有落在底部锚点上");

            BoxCollider collider = data.prefab.GetComponent<BoxCollider>();
            Assert.IsNotNull(collider, label + " 缺少 BoxCollider");
            Assert.AreEqual(sprite.size.x, collider.size.x, 0.02f, label + " 碰撞盒宽与贴图不符");
            Assert.AreEqual(sprite.size.y, collider.size.y, 0.02f, label + " 碰撞盒高与贴图不符");
            Assert.AreEqual(sprite.center.x, collider.center.x, 0.02f, label + " 碰撞盒中心 X 偏移");
            Assert.AreEqual(sprite.center.y, collider.center.y, 0.02f, label + " 碰撞盒中心 Y 偏移");
            Assert.AreEqual(0.2f, collider.size.z, 0.001f, label + " 碰撞盒厚度");
        }

        Assert.GreaterOrEqual(checkedCount, 13, "带 prefab 的建筑数量少于预期");
    }
}
