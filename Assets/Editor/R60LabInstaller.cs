#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>R60 商铺与摊位资产安装：导入 16×2 朝向精灵与图标，生成预制体与 BuildingData。</summary>
public static class R60LabInstaller
{
    private const string TemplatePrefab = "Assets/Prefabs/TownArt/Town_Resident_03.prefab";
    private const float Ppu = 100f;
    private const float RootScale = 0.2f;
    private const float CanvasSize = 1200f;
    private const float AnchorYTop = 1150f;
    private const string SpriteDir = "Assets/Resources/R60/Sprites";
    private const string PrefabDir = "Assets/Resources/R60/Prefabs";
    private const string DataDir = "Assets/Resources/R60/Buildings";

    private struct Spec
    {
        public string tag, display;
        public int w, h;
        public bool entranceRight, stall;
    }

    [MenuItem("Tools/R60/Install All Assets")]
    public static void InstallAll()
    {
        AssetDatabase.Refresh();
        ConfigureSprites();
        Directory.CreateDirectory(PrefabDir);
        Directory.CreateDirectory(DataDir);
        var specs = new List<Spec>
        {
            SpecOf("r60_seafood_restaurant", "海鲜餐厅 6×6", 6, 6, true, false),
            SpecOf("r60_ice_cream", "冰淇淋店 3×3", 3, 3, false, false),
            SpecOf("r60_wine_bar", "葡萄酒馆 5×5", 5, 5, true, false),
            SpecOf("r60_dessert_house", "甜品屋 4×4", 4, 4, true, false),
            SpecOf("r60_tailor", "裁缝铺 4×4", 4, 4, true, false),
            SpecOf("r60_barber", "理发店 3×3", 3, 3, true, false),
            SpecOf("r60_herbalist", "药草店 5×5", 5, 5, true, false),
            SpecOf("r60_clock_shop", "钟表店 4×4", 4, 4, true, false),
            SpecOf("r60_pottery", "陶器工坊 5×5", 5, 5, true, false),
            SpecOf("r60_carpenter", "木匠工坊 6×6", 6, 6, true, false),
            SpecOf("r60_instrument_shop", "乐器店 4×4", 4, 4, true, false),
            SpecOf("r60_shell_souvenir", "贝壳纪念品店 4×4", 4, 4, false, false),
            SpecOf("r60_lemonade_cart", "柠檬汽水车 2×2", 2, 2, true, true),
            SpecOf("r60_flower_cart", "鲜花推车 2×2", 2, 2, false, true),
            SpecOf("r60_fish_stall", "烤鱼摊 2×2", 2, 2, true, true),
            SpecOf("r60_vegetable_stall", "蔬菜摊 2×2", 2, 2, true, true),
        };
        foreach (Spec s in specs)
            Debug.Log("[R60Install] " + Install(s));
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }

    public static void InstallAndBuild()
    {
        InstallAll();
        BuildTool.BuildWindowsR60();
    }

    private static Spec SpecOf(string tag, string display, int w, int h, bool entranceRight, bool stall)
    {
        return new Spec { tag = tag, display = display, w = w, h = h, entranceRight = entranceRight, stall = stall };
    }

    private static void ConfigureSprites()
    {
        if (Directory.Exists(SpriteDir))
            foreach (string p in Directory.GetFiles(SpriteDir, "*.png"))
                ConfigureSprite(p.Replace('\\', '/'), Ppu, SpriteAlignment.Custom, new Vector2(0.5f, 50f / CanvasSize), true, true, 2048);
        if (Directory.Exists("Assets/Resources/TownIcons"))
            foreach (string p in Directory.GetFiles("Assets/Resources/TownIcons", "r60_*.png"))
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
            store.r60Mode = true;
            store.r60Stall = s.stall;

            FitOne(root, sprite0Path, out store.colliderCenter0, out store.colliderSize0, out store.bubbleY0);
            FitOne(root, sprite1Path, out store.colliderCenter1, out store.colliderSize1, out store.bubbleY1);
            // prefab 默认呈现朝 0 的碰撞与气泡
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
        data.buildingType = s.stall ? BuildingType.Decoration : BuildingType.Commercial;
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
        return "installed " + s.tag + " " + s.w + "x" + s.h + " " + (s.stall ? "stall" : "shop") + " entrance=" + (s.entranceRight ? "right" : "left");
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

    private static float[] MeasureAlpha(string path)
    {
        Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false, false);
        ImageConversion.LoadImage(tex, File.ReadAllBytes(path));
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
