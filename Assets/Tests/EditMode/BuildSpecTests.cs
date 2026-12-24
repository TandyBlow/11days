// BuildSpecTests.cs
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>建筑规格回归：正式目录的可视内容宽度/水平中心/地面锚点/碰撞盒必须与逻辑占地和 R114 配置一致。</summary>
public class BuildSpecTests
{
    private const float CellSize = 0.2f;
    private const float DiamondRatio = 1.41421356f;
    private const float CellWorldX = 0.070710678f; // 半格屏幕横向世界单位
    private const float CellWorldY = 0.035355339f; // 半格屏幕纵向世界单位
    private const float PxAlpha = 24f / 255f;
    private static readonly Dictionary<string, Vector4> alphaBoxCache = new Dictionary<string, Vector4>();

    private static Vector4 AlphaBox(Sprite sp)
    {
        string path = AssetDatabase.GetAssetPath(sp);
        Assert.IsFalse(string.IsNullOrEmpty(path), "精灵缺少资源路径: " + sp.name);
        Vector4 box;
        if (alphaBoxCache.TryGetValue(path, out box)) return box;
        byte[] bytes = File.ReadAllBytes(path);
        Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        Assert.IsTrue(tex.LoadImage(bytes), "无法读取贴图: " + path);
        Color32[] px = tex.GetPixels32();
        int w = tex.width, h = tex.height;
        int minX = w, maxX = -1, minY = h, maxY = -1;
        for (int y = 0; y < h; y++)
        {
            int row = y * w;
            for (int x = 0; x < w; x++)
            {
                if (px[row + x].a <= PxAlpha) continue;
                if (x < minX) minX = x;
                if (x > maxX) maxX = x;
                if (y < minY) minY = y;
                if (y > maxY) maxY = y;
            }
        }
        Object.DestroyImmediate(tex);
        Assert.Greater(maxX, minX, "贴图没有可见内容: " + path);
        box = new Vector4(minX, maxX, minY, maxY);
        alphaBoxCache[path] = box;
        return box;
    }

    private static Sprite SourceSprite(BuildingData data, int orient)
    {
        SpriteRenderer sr = data.prefab.GetComponent<SpriteRenderer>();
        R56Storefront store = data.prefab.GetComponent<R56Storefront>();
        if (store == null) return sr != null ? sr.sprite : null;
        string prefix = store.spritePrefix;
        if (store.r61Mode)
        {
            R61Decoration dec = data.prefab.GetComponent<R61Decoration>();
            if (dec != null && !string.IsNullOrEmpty(dec.spritePrefix)) prefix = dec.spritePrefix;
            string name;
            if (dec != null && dec.autotile)
                name = prefix + "_m0" + (orient == 1 ? "_y" : "");
            else
                name = prefix + (dec != null && dec.swapFootprint ? "_o" + orient : "_o0");
            return Resources.Load<Sprite>("R61/Sprites/" + name);
        }
        if (store.r59Mode || store.r60Mode)
            return Resources.Load<Sprite>((store.r59Mode ? "R59" : "R60") + "/Sprites/" + prefix + "_o" + orient);
        return Resources.Load<Sprite>("R56/Sprites/" + prefix + "_v0_o" + orient);
    }

    [Test]
    public void EveryBuildingWithPrefab_FollowsTheBuildSpec()
    {
        List<R114Catalog.Item> items = R114Catalog.All();
        int normal = 0, trueItems = 0;
        foreach (R114Catalog.Item it in items) { if (it.isTrue) trueItems++; else normal++; }
        Assert.AreEqual(96, normal, "正式目录去重建筑数");
        Assert.AreEqual(48, trueItems, "NG+ 真版本建筑数");
        Assert.AreEqual(144, items.Count, "正式目录总数（含真版本）");

        int checkedCount = 0, widthChecked = 0, fitCount = 0;
        foreach (R114Catalog.Item it in items)
        {
            BuildingData data = R114Catalog.DataFor(it);
            Assert.IsNotNull(data, it.id + " BuildingData 缺失");
            Assert.IsNotNull(data.prefab, it.id + " prefab 缺失");
            R114VisualFit.Entry e = R114VisualFit.TryEntry(data.name);
            Assert.IsNotNull(e, data.name + " 缺少 R114 视觉配置");

            string label = it.id + (it.isTrue ? "_True" : "");
            Assert.Greater(data.width, 0, label + " width");
            Assert.Greater(data.height, 0, label + " height");
            SpriteRenderer sr = data.prefab.GetComponent<SpriteRenderer>();
            Assert.IsNotNull(sr, label + " 根节点缺少 SpriteRenderer");
            BoxCollider box = data.prefab.GetComponent<BoxCollider>();
            Assert.IsNotNull(box, label + " 缺少 BoxCollider");
            if (e.status == "placeholder")
            {
                Assert.Greater(box.size.x, 0f, label + " 占位碰撞盒 X");
                Assert.Greater(box.size.y, 0f, label + " 占位碰撞盒 Y");
            }
            else
            {
                Assert.AreEqual(0.2f, box.size.z, 0.001f, label + " 碰撞盒厚度");
            }
            float rootScale = data.prefab.transform.localScale.x;
            Assert.Greater(rootScale, 0f, label + " 根缩放");
            Assert.IsFalse(R114VisualFit.FitDisabled, "测试必须开启 R114 对齐");

            for (int orient = 0; orient < 2; orient++)
            {
                Sprite src = SourceSprite(data, orient);
                Assert.IsNotNull(src, label + " 朝向" + orient + " 精灵缺失");
                float s = orient == 1 ? e.scale1 : e.scale;
                float dx = orient == 1 ? e.dx1 : e.dx;
                float dy = orient == 1 ? e.dy1 : e.dy;
                Vector2Int fp = R56Storefront.Footprint(data, orient);
                Assert.Greater(fp.x, 0, label + " 占地宽");
                Assert.Greater(fp.y, 0, label + " 占地高");
                Sprite fitted = R114VisualFit.FitSprite(src, data.name, orient, rootScale);
                Assert.IsNotNull(fitted, label + " 对齐后精灵为空");
                bool identity = Mathf.Abs(s - 1f) < 1e-6f && Mathf.Abs(dx) < 1e-6f && Mathf.Abs(dy) < 1e-6f;
                if (identity) Assert.AreSame(src, fitted, label + " 恒等配置不应重建精灵");
                else Assert.AreNotSame(src, fitted, label + " 非恒等配置未应用");

                // 原画锚点（pivot 像素）映射后应落在配置偏移处
                Vector2 srcPivotPx = src.pivot;
                Vector2 fitPivotPx = fitted.pivot;
                float fitPpu = fitted.pixelsPerUnit;
                Vector2 mapped = new Vector2((srcPivotPx.x - fitPivotPx.x) / fitPpu * rootScale,
                                             (srcPivotPx.y - fitPivotPx.y) / fitPpu * rootScale);
                Assert.AreEqual(dx, mapped.x, 0.004f, label + " 朝向" + orient + " 锚点 X 偏移");
                Assert.AreEqual(dy, mapped.y, 0.004f, label + " 朝向" + orient + " 锚点 Y 偏移");

                if (e.status == "placeholder")
                {
                    // 占位菱形必须移动到逻辑占地中心
                    Assert.AreEqual((fp.x - fp.y) * CellWorldX, dx, 0.004f, label + " 占位中心 X");
                    Assert.AreEqual((fp.x + fp.y) * CellWorldY, dy, 0.004f, label + " 占位中心 Y");
                    checkedCount++;
                    continue;
                }

                Vector4 ab = AlphaBox(src);
                float contentW = ab.y - ab.x + 1f;
                float footprintW = (fp.x + fp.y) * CellSize * DiamondRatio * 0.5f;
                bool decoration = it.kind == "r61" || data.buildingType == BuildingType.Decoration;
                if (!decoration)
                {
                    float worldW = contentW / fitPpu * rootScale;
                    Assert.AreEqual(footprintW, worldW, footprintW * 0.06f,
                        label + " 朝向" + orient + " 可视内容宽度与占地不符");
                    // 可视内容水平中心应对齐逻辑占地菱形中心
                    float alphaCenterPx = (ab.x + ab.y + 1f) * 0.5f;
                    float worldCenterX = (alphaCenterPx - fitPivotPx.x) / fitPpu * rootScale;
                    float logicalCenterX = (fp.x - fp.y) * CellWorldX;
                    Assert.AreEqual(logicalCenterX, worldCenterX, 0.11f,
                        label + " 朝向" + orient + " 可视中心偏离占地");
                    widthChecked++;
                }
                // 底部锚点：原画 pivot 应贴近画布下缘（占位除外）
                Assert.LessOrEqual(src.pivot.y / src.rect.height, 0.14f, label + " 贴图没有落在底部锚点上");
                if (!identity) fitCount++;
                checkedCount++;
            }
        }
        Assert.AreEqual(144 * 2, checkedCount, "检查条数");
        Assert.GreaterOrEqual(widthChecked, 180, "宽度检查条数");
        Assert.GreaterOrEqual(fitCount, 38, "实际需要视觉对齐的配置条数");
    }
}
