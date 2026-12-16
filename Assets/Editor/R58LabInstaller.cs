#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>R58 树木资产安装：导入八种树精灵与图标，生成预制体与 BuildingData。</summary>
public static class R58LabInstaller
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

    [MenuItem("Tools/R58/Install All Assets")]
    public static void InstallAll()
    {
        AssetDatabase.Refresh();
        ConfigureSprites();

        var specs = new List<Spec>
        {
            SpecOf("r58_tree_round_2x2", "圆冠阔叶树 2×2", 2, 2),
            SpecOf("r58_tree_lemon_2x2", "柠檬树 2×2", 2, 2),
            SpecOf("r58_tree_jacaranda_2x2", "蓝花楹 2×2", 2, 2),
            SpecOf("r58_tree_cypress_1x1", "意大利柏树 1×1", 1, 1),
            SpecOf("r58_tree_palm_2x2", "海滨棕榈 2×2", 2, 2),
            SpecOf("r58_tree_pink_2x2", "粉花乔木 2×2", 2, 2),
            SpecOf("r58_tree_oak_3x3", "遮阴橡树 3×3", 3, 3),
            SpecOf("r58_tree_maple_1x1", "庭院红枫 1×1", 1, 1),
        };
        foreach (Spec s in specs)
            Debug.Log("[R58Install] " + Install(s));
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }

    public static void InstallAndBuild()
    {
        InstallAll();
        BuildTool.BuildWindowsR58();
    }

    private static Spec SpecOf(string tag, string display, int w, int h)
    {
        return new Spec
        {
            tag = tag,
            sprite = "Assets/Resources/R58/TreeSprites/" + tag + ".png",
            display = display,
            w = w,
            h = h,
        };
    }

    private static void ConfigureSprites()
    {
        if (Directory.Exists("Assets/Resources/R58/TreeSprites"))
        {
            foreach (string p in Directory.GetFiles("Assets/Resources/R58/TreeSprites", "*.png"))
                ConfigureSprite(p.Replace('\\', '/'), Ppu, SpriteAlignment.Custom, new Vector2(0.5f, 50f / CanvasSize), true, true, 2048);
        }
        foreach (string p in Directory.GetFiles("Assets/Resources/TownIcons", "r58_*.png"))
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
        if (!File.Exists(s.sprite)) return "missing " + s.sprite;
        const string prefabDir = "Assets/Resources/R58/Prefabs";
        const string dataDir = "Assets/Resources/R58/Buildings";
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
            if (store != null) Object.DestroyImmediate(store);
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
