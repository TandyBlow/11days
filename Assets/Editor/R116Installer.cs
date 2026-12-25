#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// R11.6 正式美术安装：导入设置、8 个 D 类新预制体、按新原画 alpha 重算碰撞盒与气泡。
public static class R116Installer
{
    private const string TemplatePrefab = "Assets/Prefabs/TownArt/Town_Resident_03.prefab";
    private const float Ppu = 100f;
    private const float RootScale = 0.2f;
    private const float CanvasSize = 1200f;
    private const float AnchorYTop = 1150f;
    private const string DSpriteDir = "Assets/Resources/R116/Sprites";
    private const string DPrefabDir = "Assets/Resources/R116/Prefabs";

    private static readonly string[] DIds = { "well", "apartment", "clock_tower", "ranch", "orchard", "fishery", "clinic", "market" };

    private struct SkinSpec { public string id; public bool swap; }

    [MenuItem("Tools/R116/Install Formal Art")]
    public static void InstallAll()
    {
        AssetDatabase.Refresh();
        ConfigureTextures();
        BuildDPrefabs();
        RefitR59();
        RefitR60();
        RefitR56();
        RefitBench();
        RefitTownArt();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[R116Install] done");
    }

    private static void ConfigureTextures()
    {
        foreach (string id in DIds)
            ConfigureSprite(DSpriteDir + "/" + id + ".png", Ppu, SpriteAlignment.Custom, new Vector2(0.5f, 50f / CanvasSize), true, true, 2048, FilterMode.Trilinear);
        string manifest = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "_r116", "import_result.json"));
        if (!File.Exists(manifest)) return;
        foreach (string line in File.ReadAllLines(manifest))
        {
            int cut = line.IndexOf("\"target\": \"Assets/Resources/", System.StringComparison.Ordinal);
            if (cut < 0) continue;
            int a = cut + 11;
            int b = line.IndexOf('"', a);
            if (b < 0) continue;
            string target = line.Substring(a, b - a);
            if (target.StartsWith("Assets/Resources/TownIcons/", System.StringComparison.Ordinal) || target.StartsWith("Assets/Resources/MobileUIR5/Thumbs/", System.StringComparison.Ordinal))
                ConfigureSprite(target, 100f, SpriteAlignment.Center, new Vector2(0.5f, 0.5f), false, false, 2048, FilterMode.Bilinear);
        }
    }

    private static void ConfigureSprite(string path, float ppu, SpriteAlignment align, Vector2 pivot, bool readable, bool mipmaps, int maxSize, FilterMode filter)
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
        ti.filterMode = filter;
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

    private static void FitOne(string spritePath, out Vector3 center, out Vector3 size, out float bubbleLocalY)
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
        bubbleLocalY = (Mathf.Min(topLocal, 9.5f) * RootScale + 0.42f) / RootScale;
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

    private static void ApplyStaticBox(GameObject root, string spritePath)
    {
        Vector3 c, s; float bub;
        FitOne(spritePath, out c, out s, out bub);
        BoxCollider box = root.GetComponent<BoxCollider>();
        if (box != null) { box.center = c; box.size = s; }
        Transform bubble = root.transform.Find("InteractionBubble");
        if (bubble != null)
        {
            bubble.localScale = new Vector3(2.5f, 2.5f, 1f);
            Vector3 lp = bubble.localPosition;
            bubble.localPosition = new Vector3(lp.x, bub, lp.z);
        }
    }

    private static void BuildDPrefabs()
    {
        Directory.CreateDirectory(DPrefabDir);
        foreach (string id in DIds)
        {
            string spritePath = DSpriteDir + "/" + id + ".png";
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(spritePath);
            if (sprite == null) { Debug.LogError("[R116Install] missing sprite " + spritePath); continue; }
            string prefabPath = DPrefabDir + "/" + id + ".prefab";
            GameObject root = PrefabUtility.LoadPrefabContents(TemplatePrefab);
            try
            {
                root.name = "Town_r116_" + id;
                root.transform.localScale = new Vector3(RootScale, RootScale, 1f);
                root.transform.rotation = Quaternion.identity;
                SpriteRenderer sr = root.GetComponent<SpriteRenderer>();
                if (sr == null) continue;
                sr.sprite = sprite;
                sr.flipX = false;
                ApplyStaticBox(root, spritePath);
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }

    private static void RefitR59()
    {
        var specs = new List<SkinSpec>
        {
            new SkinSpec { id = "r59_flower_vine_cabin", swap = false },
            new SkinSpec { id = "r59_color_terrace", swap = false },
            new SkinSpec { id = "r59_white_stone_cottage", swap = true },
        };
        foreach (SkinSpec sp in specs)
        {
            string prefabPath = "Assets/Resources/R59/Prefabs/" + sp.id + ".prefab";
            GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                R56Storefront store = root.GetComponent<R56Storefront>();
                if (store == null) { Debug.LogError("[R116Install] missing store " + prefabPath); continue; }
                store.r59SwapFootprint = sp.swap;
                FitSkin(store, "Assets/Resources/R59/Sprites/" + sp.id + "_o0.png", "Assets/Resources/R59/Sprites/" + sp.id + "_o1.png");
                Sprite s0 = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Resources/R59/Sprites/" + sp.id + "_o0.png");
                SpriteRenderer sr = root.GetComponent<SpriteRenderer>();
                if (sr != null && s0 != null) sr.sprite = s0;
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }

    private static void FitSkin(R56Storefront store, string p0, string p1)
    {
        Vector3 c, s; float bub;
        FitOne(p0, out c, out s, out bub);
        store.colliderCenter0 = c; store.colliderSize0 = s; store.bubbleY0 = bub;
        FitOne(p1, out c, out s, out bub);
        store.colliderCenter1 = c; store.colliderSize1 = s; store.bubbleY1 = bub;
        BoxCollider box = store.GetComponent<BoxCollider>();
        if (box != null) { box.center = store.colliderCenter0; box.size = store.colliderSize0; }
        Transform bubble = store.transform.Find("InteractionBubble");
        if (bubble != null)
        {
            bubble.localScale = new Vector3(2.5f, 2.5f, 1f);
            Vector3 lp = bubble.localPosition;
            bubble.localPosition = new Vector3(lp.x, store.bubbleY0, lp.z);
        }
    }

    private static void RefitR60()
    {
        string[] ids = { "r60_flower_cart", "r60_vegetable_stall", "r60_ice_cream", "r60_dessert_house", "r60_clock_shop", "r60_instrument_shop", "r60_wine_bar", "r60_seafood_restaurant" };
        foreach (string id in ids)
        {
            string prefabPath = "Assets/Resources/R60/Prefabs/" + id + ".prefab";
            GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                R56Storefront store = root.GetComponent<R56Storefront>();
                if (store == null) { Debug.LogError("[R116Install] missing store " + prefabPath); continue; }
                FitSkin(store, "Assets/Resources/R60/Sprites/" + id + "_o0.png", "Assets/Resources/R60/Sprites/" + id + "_o1.png");
                Sprite s0 = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Resources/R60/Sprites/" + id + "_o0.png");
                SpriteRenderer sr = root.GetComponent<SpriteRenderer>();
                if (sr != null && s0 != null) sr.sprite = s0;
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }

    private static void RefitR56()
    {
        string[] ids = { "fish_shop", "flower_shop", "cafe" };
        foreach (string id in ids)
        {
            string prefabPath = "Assets/Resources/R56/Prefabs/r56_" + id + ".prefab";
            string spritePath = "Assets/Resources/R56/Sprites/r56_" + id + "_v0_o0.png";
            GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                Sprite s0 = AssetDatabase.LoadAssetAtPath<Sprite>(spritePath);
                SpriteRenderer sr = root.GetComponent<SpriteRenderer>();
                if (sr != null && s0 != null) sr.sprite = s0;
                ApplyStaticBox(root, spritePath);
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }

    private static void RefitBench()
    {
        string prefabPath = "Assets/Resources/R55/Prefabs/r55_bench_2x1.prefab";
        GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
        try
        {
            ApplyStaticBox(root, "Assets/Resources/R55/Sprites/r55_bench_2x1.png");
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    private static void RefitTownArt()
    {
        var map = new Dictionary<string, string>
        {
            { "Town_Resident_03", "Assets/Art/TownArt/Sprite_Resident_03_01.png" },
            { "Town_Resident_04", "Assets/Art/TownArt/Sprite_Resident_04_01.png" },
            { "Town_Commercial_05", "Assets/Art/TownArt/Sprite_Commercial_05_01.png" },
            { "Town_Commercial_06", "Assets/Art/TownArt/Sprite_Commercial_06_01.png" },
        };
        foreach (var kv in map)
        {
            string prefabPath = "Assets/Prefabs/TownArt/" + kv.Key + ".prefab";
            GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                Sprite s0 = AssetDatabase.LoadAssetAtPath<Sprite>(kv.Value);
                SpriteRenderer sr = root.GetComponent<SpriteRenderer>();
                if (sr != null && s0 != null) sr.sprite = s0;
                ApplyStaticBox(root, kv.Value);
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }
}
#endif
