#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>R59 住宅资产安装：导入 16×2 朝向精灵与图标，生成预制体与 BuildingData。</summary>
public static class R59LabInstaller
{
    private const string TemplatePrefab = "Assets/Prefabs/TownArt/Town_Resident_03.prefab";
    private const float Ppu = 100f;
    private const float RootScale = 0.2f;
    private const float CanvasSize = 1200f;
    private const float AnchorYTop = 1150f;
    private const string SpriteDir = "Assets/Resources/R59/Sprites";
    private const string PrefabDir = "Assets/Resources/R59/Prefabs";
    private const string DataDir = "Assets/Resources/R59/Buildings";

    private struct Spec
    {
        public string tag, display;
        public int w, h;
        public bool entranceRight, swapFootprint;
    }

    [MenuItem("Tools/R59/Install All Assets")]
    public static void InstallAll()
    {
        AssetDatabase.Refresh();
        ConfigureSprites();
        Directory.CreateDirectory(PrefabDir);
        Directory.CreateDirectory(DataDir);
        var specs = new List<Spec>
        {
            SpecOf("r59_fisher_cottage", "渔夫小屋 3×3", 3, 3, true, false),
            SpecOf("r59_white_stone_cottage", "白石小屋 3×3", 3, 3, false, false),
            SpecOf("r59_flower_vine_cabin", "花藤木屋 4×4", 4, 4, true, false),
            SpecOf("r59_shell_cottage", "贝壳小屋 4×4", 4, 4, false, false),
            SpecOf("r59_lemon_courtyard", "柠檬庭院 6×6", 6, 6, true, false),
            SpecOf("r59_sunflower_farmhouse", "向日葵农舍 6×6", 6, 6, false, false),
            SpecOf("r59_hydrangea_house", "绣球花宅 5×5", 5, 5, true, false),
            SpecOf("r59_grape_courtyard", "葡萄藤小院 6×6", 6, 6, false, false),
            SpecOf("r59_duplex_house", "双拼住宅 6×6", 6, 6, true, false),
            SpecOf("r59_color_terrace", "彩色联排屋 6×4", 6, 4, true, true),
            SpecOf("r59_sea_breeze_apartment", "海风公寓 5×5", 5, 5, true, false),
            SpecOf("r59_corner_apartment", "转角公寓 5×5", 5, 5, false, false),
            SpecOf("r59_wisteria_villa", "紫藤别墅 7×7", 7, 7, false, false),
            SpecOf("r59_seaview_mansion", "海景洋房 8×8", 8, 8, false, false),
            SpecOf("r59_rose_manor", "玫瑰庄园 8×8", 8, 8, false, false),
            SpecOf("r59_knight_manor", "骑士宅邸 8×8", 8, 8, true, false),
        };
        foreach (Spec s in specs)
            Debug.Log("[R59Install] " + Install(s));
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }

    public static void InstallAndBuild()
    {
        InstallAll();
        BuildTool.BuildWindowsR59();
    }

    private static Spec SpecOf(string tag, string display, int w, int h, bool entranceRight, bool swapFootprint)
    {
        return new Spec { tag = tag, display = display, w = w, h = h, entranceRight = entranceRight, swapFootprint = swapFootprint };
    }

    private static void ConfigureSprites()
    {
        if (Directory.Exists(SpriteDir))
            foreach (string p in Directory.GetFiles(SpriteDir, "*.png"))
                ConfigureSprite(p.Replace('\\', '/'), Ppu, SpriteAlignment.Custom, new Vector2(0.5f, 50f / CanvasSize), true, true, 2048);
        if (Directory.Exists("Assets/Resources/TownIcons"))
            foreach (string p in Directory.GetFiles("Assets/Resources/TownIcons", "r59_*.png"))
                ConfigureSprite(p.Replace('\\', '/'), 100f, SpriteAlignment.Center, new Vector2(0.5f, 0.5f), false, false, 512);
    }

    private static void ConfigureSprite(string path, float ppu, SpriteAlignment align, Vector2 pivot,
        bool readable, bool mipmaps, int maxSize)
    {
        TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti == null) { AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate); ti = AssetImporter.GetAtPath(path) as TextureImporter; }
        if (ti == null) return;
        TextureImporterSettings s = new TextureImporterSettings();
        ti.ReadTextureSettings(s);
        ti.textureType = TextureImporterType.Sprite;
        ti.spriteImportMode = SpriteImportMode.Single;
        ti.spritePixelsPerUnit = ppu;
        ti.mipmapEnabled = mipmaps;
        ti.alphaIsTransparency = true;
        ti.isReadable = readable;
        ti.filterMode = mipmaps ? FilterMode.Trilinear : FilterMode.Bilinear;
        ti.wrapMode = TextureWrapMode.Clamp;
        ti.maxTextureSize = maxSize;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        ti.npotScale = TextureImporterNPOTScale.None;
        s.textureType = TextureImporterType.Sprite;
        s.spriteMode = (int)SpriteImportMode.Single;
        s.spritePixelsPerUnit = ppu;
        s.spriteAlignment = (int)align;
        s.spritePivot = pivot;
        s.spriteMeshType = SpriteMeshType.FullRect;
        s.spriteGenerateFallbackPhysicsShape = false;
        s.alphaIsTransparency = true;
        s.mipmapEnabled = mipmaps;
        s.readable = readable;
        ti.SetTextureSettings(s);
        ti.SaveAndReimport();
    }

    private static string Install(Spec s)
    {
        string sprite0Path = SpriteDir + "/" + s.tag + "_o0.png";
        string sprite1Path = SpriteDir + "/" + s.tag + "_o1.png";
        if (!File.Exists(sprite0Path)) return "missing " + sprite0Path;
        if (!File.Exists(sprite1Path)) return "missing " + sprite1Path;
        Sprite sprite0 = AssetDatabase.LoadAssetAtPath<Sprite>(sprite0Path);
        if (sprite0 == null) return "sprite load failed " + sprite0Path;

        string prefabPath = PrefabDir + "/" + s.tag + ".prefab";
        GameObject root = PrefabUtility.LoadPrefabContents(TemplatePrefab);
        try
        {
            root.name = "Town_" + s.tag;
            root.transform.localScale = new Vector3(RootScale, RootScale, 1f);
            root.transform.rotation = Quaternion.identity;
            SpriteRenderer sr = root.GetComponent<SpriteRenderer>();
            if (sr == null) return "template missing SpriteRenderer";
            sr.sprite = sprite0;
            sr.flipX = false;
            R56Storefront store = root.GetComponent<R56Storefront>();
            if (store != null) Object.DestroyImmediate(store);
            store = root.AddComponent<R56Storefront>();
            store.spritePrefix = s.tag;
            store.sourceEntranceRight = s.entranceRight;
            store.variantCount = 1;
            store.r59Mode = true;
            store.r59SwapFootprint = s.swapFootprint;

            FitOne(root, sprite0Path, out store.colliderCenter0, out store.colliderSize0, out store.bubbleY0);
            FitOne(root, sprite1Path, out store.colliderCenter1, out store.colliderSize1, out store.bubbleY1);
            BoxCollider box = root.GetComponent<BoxCollider>();
            if (box != null) { box.center = store.colliderCenter0; box.size = store.colliderSize0; }
            Transform bubble = root.transform.Find("InteractionBubble");
            if (bubble != null) bubble.localPosition = new Vector3(bubble.localPosition.x, store.bubbleY0, bubble.localPosition.z);
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        string dataPath = DataDir + "/" + s.tag + ".asset";
        BuildingData data = AssetDatabase.LoadAssetAtPath<BuildingData>(dataPath);
        if (data == null)
        {
            data = ScriptableObject.CreateInstance<BuildingData>();
            AssetDatabase.CreateAsset(data, dataPath);
        }
        data.buildingName = s.display;
        data.prefab = prefab;
        data.cost = 0;
        data.width = s.w;
        data.height = s.h;
        data.buildingType = BuildingType.Residential;
        data.rewards = 0;
        data.rewardsTime = 25;
        data.population = 0;
        data.goodsNeeded = 0;
        data.unlockDay = 1;
        data.isTrueVersion = false;
        data.isSpecialReplacement = false;
        data.newGamePlusOnly = false;
        data.doesNotBecomeTower = true;
        data.towerRole = TowerRole.Single;
        data.windowAnchors = new Vector2[0];
        EditorUtility.SetDirty(data);
        return "installed " + s.tag + " " + s.w + "x" + s.h + " house entrance=" + (s.entranceRight ? "right" : "left") + " swap=" + s.swapFootprint;
    }

    private static void FitOne(GameObject root, string spritePath, out Vector3 center, out Vector3 size, out float bubbleLocalY)
    {
        float[] bbox = MeasureAlpha(spritePath);
        float left = bbox[0], right = bbox[1], top = bbox[2], bottom = bbox[3];
        float w = CanvasSize, h = CanvasSize;
        float pivotFromBottom = h - AnchorYTop;
        float xMin = (left - w * 0.5f) / Ppu;
        float xMax = (right - w * 0.5f) / Ppu;
        float yMin = ((h - 1f - bottom) - pivotFromBottom) / Ppu;
        float yMax = ((h - 1f - top) - pivotFromBottom) / Ppu;
        size = new Vector3(Mathf.Max(0.1f, xMax - xMin), Mathf.Max(0.1f, yMax - yMin), 0.2f);
        center = new Vector3((xMin + xMax) * 0.5f, (yMin + yMax) * 0.5f, 0f);
        float topLocal = ((h - 1f - top) - pivotFromBottom) / Ppu;
        float bubbleLocal = Mathf.Min(topLocal, 9.5f) * RootScale + 0.42f;
        bubbleLocalY = bubbleLocal / RootScale;
        Transform bubble = root.transform.Find("InteractionBubble");
        if (bubble != null) bubble.localScale = new Vector3(2.5f, 2.5f, 1f);
    }

    private static float[] MeasureAlpha(string spritePath)
    {
        Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false, false);
        ImageConversion.LoadImage(tex, File.ReadAllBytes(spritePath));
        Color32[] px = tex.GetPixels32();
        int w = tex.width, h = tex.height;
        int left = w - 1, right = 0, top = h - 1, bottom = 0;
        for (int y = 0; y < h; y++)
        {
            int row = y * w;
            for (int x = 0; x < w; x++)
            {
                if (px[row + x].a <= 8) continue;
                if (x < left) left = x;
                if (x > right) right = x;
                int yTop = h - 1 - y;
                if (yTop < top) top = yTop;
                if (yTop > bottom) bottom = yTop;
            }
        }
        Object.DestroyImmediate(tex);
        return new float[] { left, right, top, bottom };
    }
}
#endif
