#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>R54 街区资产安装：导入贴图/道路遮罩/图标，生成预制体与 BuildingData。</summary>
public static class R54LabInstaller
{
    private const string TemplatePrefab = "Assets/Prefabs/TownArt/Town_Resident_03.prefab";
    private const float Ppu = 100f;
    private const float RootScale = 0.2f;
    private const float CanvasSize = 1200f;
    private const float AnchorYTop = 1150f;

    private struct Spec
    {
        public string tag, sprite, display;
        public int cells;
        public BuildingType type;
        public string dataDir, prefabDir;
        public int unlockDay;
    }

    [MenuItem("Tools/R54/Install All Assets")]
    public static void InstallAll()
    {
        AssetDatabase.Refresh();
        ConfigureRoadAssets();
        ConfigureTreeSprites();
        ConfigureIcons();

        var specs = new System.Collections.Generic.List<Spec>
        {
            NewSpec("r54_blue_house_6x6", "Assets/Resources/R54/Sprites/r54_blue_house_6x6.png", "蓝瓦海风住宅 6×6", 6, BuildingType.Residential, "Assets/Resources/R54/Buildings", "Assets/Resources/R54/Prefabs", 1),
            NewSpec("r54_green_house_6x6", "Assets/Resources/R54/Sprites/r54_green_house_6x6.png", "绿瓦木廊住宅 6×6", 6, BuildingType.Residential, "Assets/Resources/R54/Buildings", "Assets/Resources/R54/Prefabs", 1),
            NewSpec("r54_garden_house_8x8", "Assets/Resources/R54/Sprites/r54_garden_house_8x8.png", "双山墙花园洋房 8×8", 8, BuildingType.Residential, "Assets/Resources/R54/Buildings", "Assets/Resources/R54/Prefabs", 1),
            NewSpec("r54_bakery_6x6", "Assets/Resources/R54/Sprites/r54_bakery_6x6.png", "街角面包店 6×6", 6, BuildingType.Commercial, "Assets/Resources/R54/Buildings", "Assets/Resources/R54/Prefabs", 1),
            NewSpec("r54_tree_small_1x1", "Assets/Resources/R54/TreeSprites/r54_tree_small_0.png", "海岛阔叶树·小 1×1", 1, BuildingType.Decoration, "Assets/Resources/R54/Buildings", "Assets/Resources/R54/Prefabs", 1),
            NewSpec("r54_tree_medium_2x2", "Assets/Resources/R54/TreeSprites/r54_tree_medium_0.png", "海岛阔叶树·中 2×2", 2, BuildingType.Decoration, "Assets/Resources/R54/Buildings", "Assets/Resources/R54/Prefabs", 1),
            NewSpec("r54_tree_large_3x3", "Assets/Resources/R54/TreeSprites/r54_tree_large_0.png", "海岛阔叶树·大 3×3", 3, BuildingType.Decoration, "Assets/Resources/R54/Buildings", "Assets/Resources/R54/Prefabs", 1),
            NewSpec("r54_raw_blue_house_6x6", "Assets/Resources/R54Baseline/Sprites/raw_r54_blue_house_6x6.png", "原图直入·蓝瓦海风住宅 6×6", 6, BuildingType.Residential, "Assets/Resources/R54Baseline/Buildings", "Assets/Resources/R54Baseline/Prefabs", 10),
            NewSpec("r54_raw_green_house_6x6", "Assets/Resources/R54Baseline/Sprites/raw_r54_green_house_6x6.png", "原图直入·绿瓦木廊住宅 6×6", 6, BuildingType.Residential, "Assets/Resources/R54Baseline/Buildings", "Assets/Resources/R54Baseline/Prefabs", 10),
            NewSpec("r54_raw_garden_house_8x8", "Assets/Resources/R54Baseline/Sprites/raw_r54_garden_house_8x8.png", "原图直入·双山墙花园洋房 8×8", 8, BuildingType.Residential, "Assets/Resources/R54Baseline/Buildings", "Assets/Resources/R54Baseline/Prefabs", 10),
            NewSpec("r54_raw_bakery_6x6", "Assets/Resources/R54Baseline/Sprites/raw_r54_bakery_6x6.png", "原图直入·街角面包店 6×6", 6, BuildingType.Commercial, "Assets/Resources/R54Baseline/Buildings", "Assets/Resources/R54Baseline/Prefabs", 10),
        };

        foreach (Spec s in specs)
            Debug.Log("[R54Install] " + Install(s));
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }

    private static Spec NewSpec(string tag, string sprite, string display, int cells, BuildingType type, string dataDir, string prefabDir, int unlockDay)
    {
        return new Spec { tag = tag, sprite = sprite, display = display, cells = cells, type = type, dataDir = dataDir, prefabDir = prefabDir, unlockDay = unlockDay };
    }

    private static void ConfigureRoadAssets()
    {
        string[] roads = Directory.GetFiles("Assets/Resources/R54/Road", "*.png");
        foreach (string p in roads)
            ConfigureSprite(p.Replace('\\', '/'), 200f, 72f / 427f, false, true, true, 1024);

        foreach (string p in Directory.GetFiles("Assets/Resources/R54/RoadMasks", "*.png"))
            ConfigureMaskTexture(p.Replace('\\', '/'));

        ConfigureSurfaceTexture("Assets/Resources/R54/road_surface.png");
    }

    private static void ConfigureTreeSprites()
    {
        foreach (string p in Directory.GetFiles("Assets/Resources/R54/TreeSprites", "r54_tree_*.png"))
            ConfigureSprite(p.Replace('\\', '/'), Ppu, 50f / CanvasSize, true, true, true, 2048);
    }

    private static void ConfigureIcons()
    {
        foreach (string p in Directory.GetFiles("Assets/Resources/TownIcons", "r54_*.png"))
            ConfigureIcon(p.Replace('\\', '/'));
        foreach (string p in Directory.GetFiles("Assets/Resources/TownIcons", "r53_*.png"))
            ConfigureIcon(p.Replace('\\', '/'));
        string roadIcon = "Assets/Resources/R54/TownIcons/Road_01.png";
        if (File.Exists(roadIcon)) ConfigureIcon(roadIcon);
    }

    private static void ConfigureIcon(string path)
    {
        TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti == null) { AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate); ti = AssetImporter.GetAtPath(path) as TextureImporter; }
        if (ti == null) return;
        ti.textureType = TextureImporterType.Sprite;
        ti.spriteImportMode = SpriteImportMode.Single;
        ti.spritePixelsPerUnit = 100f;
        ti.mipmapEnabled = false;
        ti.alphaIsTransparency = true;
        ti.isReadable = false;
        ti.filterMode = FilterMode.Bilinear;
        ti.wrapMode = TextureWrapMode.Clamp;
        ti.maxTextureSize = 512;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        ti.npotScale = TextureImporterNPOTScale.None;
        TextureImporterSettings s = new TextureImporterSettings();
        ti.ReadTextureSettings(s);
        s.textureType = TextureImporterType.Sprite;
        s.spriteMode = (int)SpriteImportMode.Single;
        s.spritePixelsPerUnit = 100f;
        s.spriteAlignment = (int)SpriteAlignment.Center;
        s.spriteMeshType = SpriteMeshType.FullRect;
        s.spriteGenerateFallbackPhysicsShape = false;
        s.alphaIsTransparency = true;
        ti.SetTextureSettings(s);
        ti.SaveAndReimport();
    }

    private static void ConfigureMaskTexture(string path)
    {
        TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti == null) { AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate); ti = AssetImporter.GetAtPath(path) as TextureImporter; }
        if (ti == null) return;
        ti.textureType = TextureImporterType.Default;
        ti.sRGBTexture = false;
        ti.alphaSource = TextureImporterAlphaSource.None;
        ti.mipmapEnabled = true;
        ti.isReadable = false;
        ti.filterMode = FilterMode.Trilinear;
        ti.wrapMode = TextureWrapMode.Clamp;
        ti.maxTextureSize = 1024;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        ti.npotScale = TextureImporterNPOTScale.None;
        ti.SaveAndReimport();
    }

    private static void ConfigureSurfaceTexture(string path)
    {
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
        ti.maxTextureSize = 2048;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        ti.npotScale = TextureImporterNPOTScale.None;
        ti.SaveAndReimport();
    }

    private static string Install(Spec s)
    {
        if (!File.Exists(s.sprite)) return "missing " + s.sprite;
        Directory.CreateDirectory(s.prefabDir);
        Directory.CreateDirectory(s.dataDir);
        ConfigureSprite(s.sprite, Ppu, 50f / CanvasSize, true, true, true, 2048);
        Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(s.sprite);
        if (sprite == null) return "sprite load failed " + s.sprite;

        string prefabPath = s.prefabDir + "/" + s.tag + ".prefab";
        GameObject root = PrefabUtility.LoadPrefabContents(TemplatePrefab);
        try
        {
            root.name = "Town_" + s.tag;
            root.transform.localScale = new Vector3(RootScale, RootScale, 1f);
            root.transform.rotation = Quaternion.identity;
            SpriteRenderer sr = root.GetComponent<SpriteRenderer>();
            if (sr == null) return "template missing SpriteRenderer";
            sr.sprite = sprite;

            float[] bbox = MeasureAlpha(s.sprite);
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
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        string dataPath = s.dataDir + "/" + s.tag + ".asset";
        BuildingData data = AssetDatabase.LoadAssetAtPath<BuildingData>(dataPath);
        if (data == null)
        {
            data = ScriptableObject.CreateInstance<BuildingData>();
            AssetDatabase.CreateAsset(data, dataPath);
        }
        data.buildingName = s.display;
        data.prefab = prefab;
        data.cost = 0;
        data.width = s.cells;
        data.height = s.cells;
        data.buildingType = s.type;
        data.rewards = 0;
        data.rewardsTime = s.type == BuildingType.Road ? 0 : 25;
        data.population = 0;
        data.goodsNeeded = 0;
        data.unlockDay = s.unlockDay;
        data.isTrueVersion = false;
        data.isSpecialReplacement = false;
        data.newGamePlusOnly = false;
        data.doesNotBecomeTower = true;
        data.towerRole = TowerRole.Single;
        data.windowAnchors = new Vector2[0];
        EditorUtility.SetDirty(data);
        AssetDatabase.SaveAssets();
        return "installed " + s.tag + " cells=" + s.cells;
    }

    private static void ConfigureSprite(string path, float ppu, float pivotYNormalized, bool readable, bool mipmaps, bool uncompressed, int maxSize)
    {
        TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti == null)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            ti = AssetImporter.GetAtPath(path) as TextureImporter;
        }
        if (ti == null) return;
        TextureImporterSettings s = new TextureImporterSettings();
        ti.ReadTextureSettings(s);
        float h = CanvasSize;
        Texture2D tmp = new Texture2D(2, 2, TextureFormat.RGBA32, false, false);
        if (ImageConversion.LoadImage(tmp, File.ReadAllBytes(path))) h = tmp.height;
        Object.DestroyImmediate(tmp);

        ti.textureType = TextureImporterType.Sprite;
        ti.spriteImportMode = SpriteImportMode.Single;
        ti.spritePixelsPerUnit = ppu;
        ti.mipmapEnabled = mipmaps;
        ti.alphaIsTransparency = true;
        ti.isReadable = readable;
        ti.filterMode = FilterMode.Trilinear;
        ti.wrapMode = TextureWrapMode.Clamp;
        ti.maxTextureSize = maxSize;
        ti.textureCompression = uncompressed ? TextureImporterCompression.Uncompressed : TextureImporterCompression.Compressed;
        ti.npotScale = TextureImporterNPOTScale.None;
        s.textureType = TextureImporterType.Sprite;
        s.spriteMode = (int)SpriteImportMode.Single;
        s.spritePixelsPerUnit = ppu;
        s.spriteAlignment = (int)SpriteAlignment.Custom;
        s.spritePivot = new Vector2(0.5f, pivotYNormalized);
        s.spriteMeshType = SpriteMeshType.FullRect;
        s.spriteGenerateFallbackPhysicsShape = false;
        s.alphaIsTransparency = true;
        s.mipmapEnabled = mipmaps;
        s.readable = readable;
        ti.SetTextureSettings(s);
        ti.SaveAndReimport();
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
