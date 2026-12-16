#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>R57 道路街景资产安装：道路/叠加层精灵与遮罩、贴图、装饰资源、矮篱/花箱预制体与 BuildingData。</summary>
public static class R57LabInstaller
{
    private const string TemplatePrefab = "Assets/Prefabs/TownArt/Town_Resident_03.prefab";
    private const float Ppu = 100f;
    private const float RootScale = 0.2f;
    private const float CanvasSize = 1200f;
    private const float AnchorYTop = 1150f;

    private struct PropSpec
    {
        public string tag, display;
        public int w, h;
    }

    [MenuItem("Tools/R57/Install All Assets")]
    public static void InstallAll()
    {
        AssetDatabase.Refresh();
        ConfigureRoadAssets();
        ConfigureDecor();
        ConfigurePropSprites();

        var specs = new List<PropSpec>
        {
            new PropSpec { tag = "r57_hedge_x_4x1", display = "绣球矮篱·横 4×1", w = 4, h = 1 },
            new PropSpec { tag = "r57_hedge_y_1x4", display = "绣球矮篱·纵 1×4", w = 1, h = 4 },
            new PropSpec { tag = "r57_hedge_corner_2x2", display = "绣球矮篱·转角 2×2", w = 2, h = 2 },
            new PropSpec { tag = "r57_planter_1x1", display = "石雕花箱 1×1", w = 1, h = 1 },
        };
        foreach (PropSpec s in specs)
            Debug.Log("[R57Install] " + InstallProp(s));

        InstallRoute2("r57r2_flower_shop", "路线二·花店 5×5", 5, 5, BuildingType.Commercial);
        InstallRoute2("r57r2_fish_shop", "路线二·鱼店 4×4", 4, 4, BuildingType.Commercial);
        InstallRoute2("r57r2_cafe", "路线二·咖啡馆 4×4", 4, 4, BuildingType.Commercial);
        InstallRoute2("r57r2_blue_house_6x6", "路线二·蓝瓦庭院住宅 6×6", 6, 6, BuildingType.Residential);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }

    private static void InstallRoute2(string tag, string display, int w, int h, BuildingType type)
    {
        string bodyPath = "Assets/Resources/R57/Sprites/" + tag + ".png";
        string groundPath = "Assets/Resources/R57/Sprites/" + tag + "_ground.png";
        if (!File.Exists(bodyPath) || !File.Exists(groundPath)) { Debug.Log("[R57Install] route2 missing " + tag); return; }
        const string prefabDir = "Assets/Resources/R57/Prefabs";
        const string dataDir = "Assets/Resources/R57/Buildings";
        Sprite body = AssetDatabase.LoadAssetAtPath<Sprite>(bodyPath);
        Sprite ground = AssetDatabase.LoadAssetAtPath<Sprite>(groundPath);
        if (body == null || ground == null) { Debug.Log("[R57Install] route2 sprite load failed " + tag); return; }
        string prefabPath = prefabDir + "/" + tag + ".prefab";
        GameObject root = PrefabUtility.LoadPrefabContents(TemplatePrefab);
        try
        {
            root.name = "Town_" + tag;
            root.transform.localScale = new Vector3(RootScale, RootScale, 1f);
            root.transform.rotation = Quaternion.identity;
            SpriteRenderer sr = root.GetComponent<SpriteRenderer>();
            sr.sprite = body;
            R56Storefront store = root.GetComponent<R56Storefront>();
            if (store != null) Object.DestroyImmediate(store);
            Transform old = root.transform.Find("R57Ground");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var ggo = new GameObject("R57Ground");
            ggo.transform.SetParent(root.transform, false);
            ggo.transform.localPosition = Vector3.zero;
            ggo.transform.localRotation = Quaternion.identity;
            ggo.transform.localScale = Vector3.one;
            SpriteRenderer gsr = ggo.AddComponent<SpriteRenderer>();
            gsr.sprite = ground;
            gsr.sharedMaterial = sr.sharedMaterial;
            gsr.sortingLayerID = sr.sortingLayerID;
            gsr.sortingOrder = sr.sortingOrder - 1;
            FitCollider(root, bodyPath);
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        string dataPath = dataDir + "/" + tag + ".asset";
        BuildingData data = AssetDatabase.LoadAssetAtPath<BuildingData>(dataPath);
        if (data == null)
        {
            data = ScriptableObject.CreateInstance<BuildingData>();
            AssetDatabase.CreateAsset(data, dataPath);
        }
        data.buildingName = display;
        data.prefab = prefab;
        data.cost = 0;
        data.width = w;
        data.height = h;
        data.buildingType = type;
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
        Debug.Log("[R57Install] route2 installed " + tag + " " + w + "x" + h);
    }

    private static void ConfigureRoadAssets()
    {
        ConfigureDirSprites("Assets/Resources/R57/Road", "*.png", 200f, 72f / 427f, false, true, 1024);
        ConfigureDirSprites("Assets/Resources/R57/RoadChamfer", "*.png", 200f, 72f / 427f, false, true, 1024);
        ConfigureDirSprites("Assets/Resources/R57/Overlays", "*.png", 200f, 72f / 427f, false, true, 1024);
        foreach (string d in new[] { "Assets/Resources/R57/RoadMasks", "Assets/Resources/R57/RoadMasksChamfer", "Assets/Resources/R57/OverlayMasks" })
        {
            if (!Directory.Exists(d)) continue;
            foreach (string p in Directory.GetFiles(d, "*.png")) ConfigureMaskTexture(p.Replace('\\', '/'));
        }
        ConfigureSurfaceTexture("Assets/Resources/R57/Textures/road_ivory.png", 2048);
        ConfigureSurfaceTexture("Assets/Resources/R57/Textures/sidewalk_slab.png", 2048);
    }

    private static void ConfigureDecor()
    {
        ConfigureDirSprites("Assets/Resources/R57/RoadDecor", "*.png", 200f, 0.5f, false, true, 512, SpriteAlignment.Center, new Vector2(0.5f, 0.5f));
    }

    private static void ConfigurePropSprites()
    {
        if (Directory.Exists("Assets/Resources/R57/Sprites"))
        {
            foreach (string p in Directory.GetFiles("Assets/Resources/R57/Sprites", "*.png"))
                ConfigureSprite(p.Replace('\\', '/'), Ppu, 50f / CanvasSize, SpriteAlignment.Custom, new Vector2(0.5f, 50f / CanvasSize), true, true, 2048, false);
        }
        foreach (string p in Directory.GetFiles("Assets/Resources/TownIcons", "r57_*.png"))
            ConfigureSprite(p.Replace('\\', '/'), 100f, 0.5f, SpriteAlignment.Center, new Vector2(0.5f, 0.5f), false, false, 512, false);
    }

    private static void ConfigureDirSprites(string dir, string pattern, float ppu, float pivotYNormalized, bool readable, bool mipmaps, int maxSize,
        SpriteAlignment align = SpriteAlignment.Custom, Vector2? pivotOverride = null)
    {
        if (!Directory.Exists(dir)) return;
        Vector2 pivot = pivotOverride ?? new Vector2(0.5f, pivotYNormalized);
        foreach (string p in Directory.GetFiles(dir, pattern))
            ConfigureSprite(p.Replace('\\', '/'), ppu, pivotYNormalized, align, pivot, readable, mipmaps, maxSize, false);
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

    private static void ConfigureSurfaceTexture(string path, int maxSize)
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
        ti.maxTextureSize = maxSize;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        ti.npotScale = TextureImporterNPOTScale.None;
        ti.SaveAndReimport();
    }

    private static string InstallProp(PropSpec s)
    {
        string spritePath = "Assets/Resources/R57/Sprites/" + s.tag + ".png";
        if (!File.Exists(spritePath)) return "missing " + spritePath;
        const string prefabDir = "Assets/Resources/R57/Prefabs";
        const string dataDir = "Assets/Resources/R57/Buildings";
        Directory.CreateDirectory(prefabDir);
        Directory.CreateDirectory(dataDir);
        Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(spritePath);
        if (sprite == null) return "sprite load failed " + spritePath;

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
            bool flipOrient = s.tag == "r57_hedge_corner_2x2" || s.tag == "r57_planter_1x1";
            R55Orientable oldOrient = root.GetComponent<R55Orientable>();
            if (flipOrient && oldOrient == null) root.AddComponent<R55Orientable>();
            else if (!flipOrient && oldOrient != null) Object.DestroyImmediate(oldOrient);
            FitCollider(root, spritePath);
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
        data.buildingType = BuildingType.Decoration;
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
        return "installed " + s.tag + " " + s.w + "x" + s.h;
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
