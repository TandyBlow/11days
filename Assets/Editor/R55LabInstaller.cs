#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>R55 喷泉与广场资产安装：导入贴图/特效、生成预制体与 BuildingData。</summary>
public static class R55LabInstaller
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
    }

    [MenuItem("Tools/R55/Install All Assets")]
    public static void InstallAll()
    {
        AssetDatabase.Refresh();
        ConfigureAllSprites();

        var specs = new List<Spec>
        {
            SpecOf("r55_tree_pine_2x2", "Assets/Resources/R55/TreeSprites/r55_tree_pine_2x2.png", "海岸松 2×2", 2, 2),
            SpecOf("r55_tree_orange_2x2", "Assets/Resources/R55/TreeSprites/r55_tree_orange_2x2.png", "橙子树 2×2", 2, 2),
            SpecOf("r55_tree_broadleaf_2x2", "Assets/Resources/R55/TreeSprites/r55_tree_broadleaf_2x2_0.png", "海岛阔叶树·中 2×2", 2, 2),
            SpecOf("r55_tree_broadleaf_large_3x3", "Assets/Resources/R55/TreeSprites/r55_tree_broadleaf_large_3x3_0.png", "海岛阔叶树·大 3×3", 3, 3),
            SpecOf("r55_flowerbed_hydrangea_2x2", "Assets/Resources/R55/Sprites/r55_flowerbed_hydrangea_2x2.png", "绣球花坛 2×2", 2, 2),
            SpecOf("r55_flowerbed_tulip_2x2", "Assets/Resources/R55/Sprites/r55_flowerbed_tulip_2x2.png", "郁金香花坛 2×2", 2, 2),
            SpecOf("r55_flowerbed_daisy_2x2", "Assets/Resources/R55/Sprites/r55_flowerbed_daisy_2x2.png", "雏菊花坛 2×2", 2, 2),
            SpecOf("r55_bush_a_1x1", "Assets/Resources/R55/Sprites/r55_bush_a_1x1.png", "灌木·圆叶 1×1", 1, 1),
            SpecOf("r55_bush_b_1x1", "Assets/Resources/R55/Sprites/r55_bush_b_1x1.png", "灌木·粉花 1×1", 1, 1),
            SpecOf("r55_bush_c_1x1", "Assets/Resources/R55/Sprites/r55_bush_c_1x1.png", "灌木·白花 1×1", 1, 1),
            SpecOf("r55_bench_2x1", "Assets/Resources/R55/Sprites/r55_bench_2x1.png", "长椅 2×1", 2, 1),
            SpecOf("r55_lamp_1x1", "Assets/Resources/R55/Sprites/r55_lamp_1x1.png", "街灯 1×1", 1, 1),
        };
        foreach (Spec s in specs)
            Debug.Log("[R55Install] " + Install(s));

        Debug.Log("[R55Install] " + InstallFountain("Assets/Resources/R55/Fountain/r55_fountain_base.png"));
        Debug.Log("[R55Install] " + InstallBoardwalk());
        ConfigureWoodTexture();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }

    private static Spec SpecOf(string tag, string sprite, string display, int w, int h)
    {
        return new Spec { tag = tag, sprite = sprite, display = display, w = w, h = h };
    }

    private static void ConfigureAllSprites()
    {
        foreach (string p in Directory.GetFiles("Assets/Resources/R55/Fountain", "r55_fountain_*.png"))
            ConfigureSprite(p.Replace('\\', '/'), Ppu, 50f / CanvasSize, SpriteAlignment.Custom, new Vector2(0.5f, 50f / CanvasSize), true, true, 2048);
        foreach (string p in Directory.GetFiles("Assets/Resources/R55/Sprites", "*.png"))
            ConfigureSprite(p.Replace('\\', '/'), Ppu, 50f / CanvasSize, SpriteAlignment.Custom, new Vector2(0.5f, 50f / CanvasSize), true, true, 2048);
        foreach (string p in Directory.GetFiles("Assets/Resources/R55/TreeSprites", "*.png"))
            ConfigureSprite(p.Replace('\\', '/'), Ppu, 50f / CanvasSize, SpriteAlignment.Custom, new Vector2(0.5f, 50f / CanvasSize), true, true, 2048);
        foreach (string p in Directory.GetFiles("Assets/Resources/R55/Plaza", "*.png"))
            ConfigureSprite(p.Replace('\\', '/'), 500f, 0.5f, SpriteAlignment.Center, new Vector2(0.5f, 0.5f), false, true, 4096);

        foreach (string p in Directory.GetFiles("Assets/Resources/R55/FountainFx", "*.png"))
        {
            string path = p.Replace('\\', '/');
            string fn = Path.GetFileName(path);
            bool repeat = fn == "stream_strip.png" || fn == "veil_strip.png";
            bool anchorPivot = fn == "lamp_emissive.png";
            ConfigureSprite(path, Ppu, anchorPivot ? 50f / CanvasSize : 0.5f, anchorPivot ? SpriteAlignment.Custom : SpriteAlignment.Center,
                anchorPivot ? new Vector2(0.5f, 50f / CanvasSize) : new Vector2(0.5f, 0.5f), false, true, 1024, repeat);
        }

        foreach (string p in Directory.GetFiles("Assets/Resources/TownIcons", "r55_*.png"))
            ConfigureSprite(p.Replace('\\', '/'), 100f, 0.5f, SpriteAlignment.Center, new Vector2(0.5f, 0.5f), false, false, 512);
        string fi = "Assets/Resources/R55/TownIcons/Decoration_02.png";
        if (File.Exists(fi)) ConfigureSprite(fi, 100f, 0.5f, SpriteAlignment.Center, new Vector2(0.5f, 0.5f), false, false, 512);
    }

    private static void ConfigureSprite(string path, float ppu, float pivotYNormalized, SpriteAlignment align, Vector2 pivot,
        bool readable, bool mipmaps, int maxSize, bool repeat = false)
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

    private static string Install(Spec s)
    {
        if (!File.Exists(s.sprite)) return "missing " + s.sprite;
        string prefabDir = "Assets/Resources/R55/Prefabs";
        string dataDir = "Assets/Resources/R55/Buildings";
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
            FitCollider(root, s.sprite);
            if (s.tag == "r55_bench_2x1" && root.GetComponent<R55Orientable>() == null)
                root.AddComponent<R55Orientable>();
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

    private static string InstallFountain(string baseSpritePath)
    {
        Directory.CreateDirectory("Assets/Resources/R55/Prefabs");
        Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(baseSpritePath);
        if (sprite == null) return "fountain sprite missing";
        string prefabPath = "Assets/Resources/R55/Prefabs/r55_fountain_8x8.prefab";
        GameObject root = PrefabUtility.LoadPrefabContents(TemplatePrefab);
        try
        {
            root.name = "Town_r55_fountain_8x8";
            root.transform.localScale = new Vector3(RootScale, RootScale, 1f);
            root.transform.rotation = Quaternion.identity;
            SpriteRenderer sr = root.GetComponent<SpriteRenderer>();
            sr.sprite = sprite;
            FitCollider(root, baseSpritePath);
            Transform bubble = root.transform.Find("InteractionBubble");
            if (bubble != null) bubble.gameObject.SetActive(false);
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
        return "installed fountain prefab " + prefabPath;
    }

    private static void ConfigureWoodTexture()
    {
        string path = "Assets/Resources/R55/road_wood.png";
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
        ti.maxTextureSize = 2048;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        ti.npotScale = TextureImporterNPOTScale.None;
        ti.SaveAndReimport();
    }

    private static string InstallBoardwalk()
    {
        const string tag = "r55_boardwalk_2x2";
        Directory.CreateDirectory("Assets/Resources/R55/Prefabs");
        Directory.CreateDirectory("Assets/Resources/R55/Buildings");
        Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Resources/R54/Road/road_00_0.png");
        if (sprite == null) return "road sprite missing";
        string prefabPath = "Assets/Resources/R55/Prefabs/" + tag + ".prefab";
        GameObject root = PrefabUtility.LoadPrefabContents(TemplatePrefab);
        try
        {
            root.name = "Town_" + tag;
            root.transform.localScale = new Vector3(RootScale, RootScale, 1f);
            root.transform.rotation = Quaternion.identity;
            SpriteRenderer sr = root.GetComponent<SpriteRenderer>();
            sr.sprite = sprite;
            BoxCollider box = root.GetComponent<BoxCollider>();
            if (box != null)
            {
                box.size = new Vector3(2.2f, 2.2f, 0.2f);
                box.center = new Vector3(0f, 0.25f, 0f);
            }
            Transform bubble = root.transform.Find("InteractionBubble");
            if (bubble != null) bubble.gameObject.SetActive(false);
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        string dataPath = "Assets/Resources/R55/Buildings/" + tag + ".asset";
        BuildingData data = AssetDatabase.LoadAssetAtPath<BuildingData>(dataPath);
        if (data == null)
        {
            data = ScriptableObject.CreateInstance<BuildingData>();
            AssetDatabase.CreateAsset(data, dataPath);
        }
        data.buildingName = "海边木栈道 2×2";
        data.prefab = prefab;
        data.cost = 0;
        data.width = 2;
        data.height = 2;
        data.buildingType = BuildingType.Road;
        data.rewards = 0;
        data.rewardsTime = 0;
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
        return "installed boardwalk";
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
