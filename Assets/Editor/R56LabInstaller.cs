#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>R56 商业街资产安装：导入 36 张商铺精灵/图标/铺装贴图，生成预制体与 BuildingData。</summary>
public static class R56LabInstaller
{
    private const string TemplatePrefab = "Assets/Prefabs/TownArt/Town_Resident_03.prefab";
    private const float Ppu = 100f;
    private const float RootScale = 0.2f;
    private const float CanvasSize = 1200f;
    private const float AnchorYTop = 1150f;

    private struct Spec
    {
        public string tag, sprite, display;
        public int w, h;
        public bool entranceRight;
    }

    [MenuItem("Tools/R56/Install All Assets")]
    public static void InstallAll()
    {
        AssetDatabase.Refresh();
        ConfigureAllSprites();

        var specs = new List<Spec>
        {
            SpecOf("r56_flower_shop", "花店 5×5", 5, 5, true),
            SpecOf("r56_cafe", "咖啡馆 4×4", 4, 4, false),
            SpecOf("r56_fish_shop", "鱼店 4×4", 4, 4, false),
            SpecOf("r56_fruit_shop", "水果店 4×4", 4, 4, true),
            SpecOf("r56_grocery", "杂货铺 4×4", 4, 4, true),
            SpecOf("r56_bookstore", "书店 4×4", 4, 4, true),
        };
        foreach (Spec s in specs)
            Debug.Log("[R56Install] " + Install(s));
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }

    private static Spec SpecOf(string tag, string display, int w, int h, bool entranceRight)
    {
        return new Spec { tag = tag, sprite = "Assets/Resources/R56/Sprites/" + tag + "_v0_o0.png", display = display, w = w, h = h, entranceRight = entranceRight };
    }

    private static void ConfigureAllSprites()
    {
        foreach (string p in Directory.GetFiles("Assets/Resources/R56/Sprites", "*.png"))
            ConfigureSprite(p.Replace('\\', '/'), Ppu, 50f / CanvasSize, SpriteAlignment.Custom, new Vector2(0.5f, 50f / CanvasSize), true, true, 2048, false);
        foreach (string p in Directory.GetFiles("Assets/Resources/TownIcons", "r56_*.png"))
            ConfigureSprite(p.Replace('\\', '/'), 100f, 0.5f, SpriteAlignment.Center, new Vector2(0.5f, 0.5f), false, false, 512, false);
        ConfigurePavingTexture("Assets/Resources/R56/commercial_paving_surface.png");
    }

    private static void ConfigureSprite(string path, float ppu, float pivotYNormalized, SpriteAlignment align, Vector2 pivot,
        bool readable, bool mipmaps, int maxSize, bool repeat)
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
        ti.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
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

    private static void ConfigurePavingTexture(string path)
    {
        if (!File.Exists(path)) return;
        TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti == null) { AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate); ti = AssetImporter.GetAtPath(path) as TextureImporter; }
        if (ti == null) return;
        ti.textureType = TextureImporterType.Default;
        ti.sRGBTexture = true;
        ti.alphaSource = TextureImporterAlphaSource.None;
        ti.mipmapEnabled = true;
        ti.isReadable = false;
        ti.filterMode = FilterMode.Trilinear;
        ti.anisoLevel = 4;
        ti.wrapMode = TextureWrapMode.Repeat;
        ti.maxTextureSize = 1024;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        ti.npotScale = TextureImporterNPOTScale.None;
        ti.SaveAndReimport();
    }

    private static string Install(Spec s)
    {
        if (!File.Exists(s.sprite)) return "missing " + s.sprite;
        const string prefabDir = "Assets/Resources/R56/Prefabs";
        const string dataDir = "Assets/Resources/R56/Buildings";
        Directory.CreateDirectory(prefabDir);
        Directory.CreateDirectory(dataDir);
        Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(s.sprite);
        if (sprite == null) return "sprite load failed " + s.sprite;

        string prefabPath = prefabDir + "/" + s.tag + ".prefab";
        GameObject root = PrefabUtility.LoadPrefabContents(TemplatePrefab);
        try
        {
            root.name = "Town_" + s.tag;
            root.transform.localScale = new Vector3(RootScale, RootScale, 1f);
            root.transform.rotation = Quaternion.identity;
            SpriteRenderer sr = root.GetComponent<SpriteRenderer>();
            if (sr == null) return "template missing SpriteRenderer";
            sr.sprite = sprite;
            R56Storefront store = root.GetComponent<R56Storefront>();
            if (store == null) store = root.AddComponent<R56Storefront>();
            store.spritePrefix = s.tag;
            store.sourceEntranceRight = s.entranceRight;
            store.variantCount = 3;
            FitCollider(root, s.sprite);
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        string dataPath = dataDir + "/" + s.tag + ".asset";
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
        data.buildingType = BuildingType.Commercial;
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
        return "installed " + s.tag + " " + s.w + "x" + s.h + " entrance=" + (s.entranceRight ? "right" : "left");
    }

    private static void FitCollider(GameObject root, string spritePath)
    {
        float[] bbox = MeasureAlpha(spritePath);
        float left = bbox[0], right = bbox[1], top = bbox[2], bottom = bbox[3];
        float w = CanvasSize, h = CanvasSize;
        float pivotFromBottom = h - AnchorYTop;
        BoxCollider box = root.GetComponent<BoxCollider>();
        if (box != null)
        {
            float xMin = (left - w * 0.5f) / Ppu;
            float xMax = (right - w * 0.5f) / Ppu;
            float yMin = ((h - 1f - bottom) - pivotFromBottom) / Ppu;
            float yMax = ((h - 1f - top) - pivotFromBottom) / Ppu;
            box.size = new Vector3(Mathf.Max(0.1f, xMax - xMin), Mathf.Max(0.1f, yMax - yMin), 0.2f);
            box.center = new Vector3((xMin + xMax) * 0.5f, (yMin + yMax) * 0.5f, 0f);
        }
        Transform bubble = root.transform.Find("InteractionBubble");
        if (bubble != null)
        {
            bubble.localScale = new Vector3(2.5f, 2.5f, 1f);
            float topLocal = ((h - 1f - top) - pivotFromBottom) / Ppu;
            float bubbleLocalY = Mathf.Min(topLocal, 9.5f) * RootScale + 0.42f;
            bubble.localPosition = new Vector3(bubble.localPosition.x, bubbleLocalY / RootScale, bubble.localPosition.z);
        }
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
