#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>R61 装饰安装：导入 32 款精灵/图标，生成预制体与 BuildingData。</summary>
public static class R61LabInstaller
{
    private const string TemplatePrefab = "Assets/Prefabs/TownArt/Town_Resident_03.prefab";
    private const float Ppu = 100f;
    private const float RootScale = 0.2f;
    private const float CanvasSize = 1200f;
    private const float AnchorYTop = 1150f;
    private const string SpriteDir = "Assets/Resources/R61/Sprites";
    private const string PrefabDir = "Assets/Resources/R61/Prefabs";
    private const string DataDir = "Assets/Resources/R61/Buildings";

    private enum Kind { Normal, Fence, Wall, Lamp, Anim }

    private struct Spec
    {
        public string tag, group;
        public int w, h;
        public Kind kind;
    }

    private static Spec S(string tag, string group, int w, int h, Kind kind = Kind.Normal)
    {
        return new Spec { tag = tag, group = group, w = w, h = h, kind = kind };
    }

    private static List<Spec> Specs()
    {
        return new List<Spec>
        {
            S("r61_rose_arch", "花园", 2, 1), S("r61_wisteria_trellis", "花园", 3, 2),
            S("r61_hydrangea_bush", "花园", 1, 1), S("r61_sunflower_bed", "花园", 2, 1),
            S("r61_lavender_field", "花园", 2, 2), S("r61_pot_plants", "花园", 1, 1),
            S("r61_fence_white", "花园", 1, 1, Kind.Fence), S("r61_lemon_pot", "花园", 1, 1),
            S("r61_red_mailbox", "街道", 1, 1), S("r61_wood_signpost", "街道", 1, 1),
            S("r61_notice_board", "街道", 2, 1), S("r61_drinking_fountain", "街道", 1, 1),
            S("r61_bike_rack", "街道", 2, 1), S("r61_street_lamp", "街道", 1, 1, Kind.Lamp),
            S("r61_news_kiosk", "街道", 2, 2), S("r61_stone_wall", "街道", 1, 1, Kind.Wall),
            S("r61_cafe_table", "生活", 2, 2), S("r61_clothesline", "生活", 2, 1, Kind.Anim),
            S("r61_picnic_mat", "生活", 2, 2), S("r61_wooden_swing", "生活", 2, 2, Kind.Anim),
            S("r61_kids_slide", "生活", 3, 2), S("r61_seesaw", "生活", 2, 1),
            S("r61_outdoor_easel", "生活", 1, 1), S("r61_garden_rocker", "生活", 1, 1),
            S("r61_octagon_gazebo", "庭院", 3, 3), S("r61_waterlily_pond", "庭院", 3, 3),
            S("r61_stone_well", "庭院", 2, 2), S("r61_angel_statue", "庭院", 2, 2),
            S("r61_sundial", "庭院", 1, 1), S("r61_windmill", "庭院", 2, 2, Kind.Anim),
            S("r61_birdbath", "庭院", 1, 1), S("r61_koi_pool", "庭院", 3, 2, Kind.Anim),
        };
    }

    [MenuItem("Tools/R61/Install All Assets")]
    public static void InstallAll()
    {
        AssetDatabase.Refresh();
        ConfigureSprites();
        Directory.CreateDirectory(PrefabDir);
        Directory.CreateDirectory(DataDir);
        foreach (Spec s in Specs())
            Debug.Log("[R61Install] " + Install(s));
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }

    public static void InstallAndBuild()
    {
        InstallAll();
        BuildTool.BuildWindowsR61();
    }

    public static void BuildOnly()
    {
        BuildTool.BuildWindowsR61();
    }

    private static void ConfigureSprites()
    {
        if (Directory.Exists(SpriteDir))
            foreach (string p in Directory.GetFiles(SpriteDir, "*.png"))
                ConfigureSprite(p.Replace('\\', '/'), Ppu, SpriteAlignment.Custom, new Vector2(0.5f, 50f / CanvasSize), true, true, 2048);
        if (Directory.Exists("Assets/Resources/TownIcons"))
            foreach (string p in Directory.GetFiles("Assets/Resources/TownIcons", "r61_*.png"))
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
        string tag = s.tag;
        bool tile = s.kind == Kind.Fence || s.kind == Kind.Wall;
        bool swap = !tile && s.w != s.h;
        string firstSprite = tile ? SpriteDir + "/" + tag + "_m0.png" : SpriteDir + "/" + tag + "_o0.png";
        if (!File.Exists(firstSprite)) return "missing " + firstSprite;
        Sprite sp0 = AssetDatabase.LoadAssetAtPath<Sprite>(firstSprite);
        if (sp0 == null) return "sprite load failed " + firstSprite;
        Sprite sp1 = null;
        if (swap)
        {
            string p1 = SpriteDir + "/" + tag + "_o1.png";
            if (!File.Exists(p1)) return "missing " + p1;
            sp1 = AssetDatabase.LoadAssetAtPath<Sprite>(p1);
        }

        string prefabPath = PrefabDir + "/" + tag + ".prefab";
        GameObject root = PrefabUtility.LoadPrefabContents(TemplatePrefab);
        try
        {
            root.name = "Town_" + tag;
            root.transform.localScale = new Vector3(RootScale, RootScale, 1f);
            root.transform.rotation = Quaternion.identity;
            SpriteRenderer sr = root.GetComponent<SpriteRenderer>();
            if (sr == null) return "template missing SpriteRenderer";
            sr.sprite = sp0;
            sr.flipX = false;
            R56Storefront oldStore = root.GetComponent<R56Storefront>();
            if (oldStore != null) Object.DestroyImmediate(oldStore);
            R61Decoration oldDec = root.GetComponent<R61Decoration>();
            if (oldDec != null) Object.DestroyImmediate(oldDec);

            R61Decoration dec = root.AddComponent<R61Decoration>();
            dec.spritePrefix = tag;
            dec.groupCn = s.group;
            dec.kind = s.kind == Kind.Fence ? 1 : s.kind == Kind.Wall ? 2 : s.kind == Kind.Lamp ? 3 : s.kind == Kind.Anim ? 4 : 0;
            dec.swapFootprint = swap;
            dec.autotile = tile;
            dec.lamp = s.kind == Kind.Lamp;
            dec.layeredAnim = s.kind == Kind.Anim;
            dec.lampHeads = s.kind == Kind.Lamp ? new[] { 0.85f, 4.26f, -0.85f, 4.26f } : new float[0];
            if (s.kind == Kind.Anim)
            {
                R61LayerAnimator la = root.AddComponent<R61LayerAnimator>();
                la.layerPrefix = tag;
            }

            BoxCollider box = root.GetComponent<BoxCollider>();
            Transform bubble = root.transform.Find("InteractionBubble");
            if (tile)
            {
                UnionFit(tag, out Vector3 c, out Vector3 sz, out float bubbleY);
                R56Storefront store = root.AddComponent<R56Storefront>();
                store.spritePrefix = tag;
                store.variantCount = 1;
                store.r61Mode = true;
                store.r61Autotile = true;
                store.r59SwapFootprint = false;
                store.colliderCenter0 = store.colliderCenter1 = c;
                store.colliderSize0 = store.colliderSize1 = sz;
                store.bubbleY0 = store.bubbleY1 = bubbleY;
                if (box != null) { box.center = c; box.size = sz; }
                if (bubble != null) { bubble.localPosition = new Vector3(bubble.localPosition.x, bubbleY, bubble.localPosition.z); bubble.localScale = new Vector3(2.5f, 2.5f, 1f); }
            }
            else if (swap)
            {
                R56Storefront store = root.AddComponent<R56Storefront>();
                store.spritePrefix = tag;
                store.variantCount = 1;
                store.r61Mode = true;
                store.r61Autotile = false;
                store.r59SwapFootprint = true;
                FitOne(firstSprite, out store.colliderCenter0, out store.colliderSize0, out store.bubbleY0);
                FitOne(SpriteDir + "/" + tag + "_o1.png", out store.colliderCenter1, out store.colliderSize1, out store.bubbleY1);
                if (box != null) { box.center = store.colliderCenter0; box.size = store.colliderSize0; }
                if (bubble != null) { bubble.localPosition = new Vector3(bubble.localPosition.x, store.bubbleY0, bubble.localPosition.z); bubble.localScale = new Vector3(2.5f, 2.5f, 1f); }
            }
            else
            {
                FitOne(firstSprite, out Vector3 c, out Vector3 sz, out float bubbleY);
                if (box != null) { box.center = c; box.size = sz; }
                if (bubble != null) { bubble.localPosition = new Vector3(bubble.localPosition.x, bubbleY, bubble.localPosition.z); bubble.localScale = new Vector3(2.5f, 2.5f, 1f); }
            }
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        string dataPath = DataDir + "/" + tag + ".asset";
        BuildingData data = AssetDatabase.LoadAssetAtPath<BuildingData>(dataPath);
        if (data == null)
        {
            data = ScriptableObject.CreateInstance<BuildingData>();
            AssetDatabase.CreateAsset(data, dataPath);
        }
        data.buildingName = DisplayName(tag);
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
        return "installed " + tag + " " + s.w + "x" + s.h + " " + s.group + " tile=" + tile + " swap=" + swap + " kind=" + s.kind;
    }

    private static string DisplayName(string tag)
    {
        switch (tag)
        {
            case "r61_rose_arch": return "玫瑰拱门";
            case "r61_wisteria_trellis": return "紫藤花架";
            case "r61_hydrangea_bush": return "绣球花丛";
            case "r61_sunflower_bed": return "向日葵花圃";
            case "r61_lavender_field": return "薰衣草花田";
            case "r61_pot_plants": return "陶盆植物组";
            case "r61_fence_white": return "攀藤白栅栏";
            case "r61_lemon_pot": return "柠檬盆栽";
            case "r61_red_mailbox": return "红色邮筒";
            case "r61_wood_signpost": return "木制路牌";
            case "r61_notice_board": return "小镇公告栏";
            case "r61_drinking_fountain": return "公共饮水台";
            case "r61_bike_rack": return "自行车停放架";
            case "r61_street_lamp": return "双头街灯";
            case "r61_news_kiosk": return "街角报刊亭";
            case "r61_stone_wall": return "石砌矮墙";
            case "r61_cafe_table": return "户外咖啡桌";
            case "r61_clothesline": return "晾衣绳";
            case "r61_picnic_mat": return "野餐垫";
            case "r61_wooden_swing": return "木制秋千";
            case "r61_kids_slide": return "儿童滑梯";
            case "r61_seesaw": return "跷跷板";
            case "r61_outdoor_easel": return "露天画架";
            case "r61_garden_rocker": return "花园摇椅";
            case "r61_octagon_gazebo": return "八角凉亭";
            case "r61_waterlily_pond": return "睡莲池塘";
            case "r61_stone_well": return "石砌水井";
            case "r61_angel_statue": return "天使雕像";
            case "r61_sundial": return "日晷";
            case "r61_windmill": return "小型风车";
            case "r61_birdbath": return "花园鸟浴池";
            case "r61_koi_pool": return "锦鲤庭院水景";
            default: return tag;
        }
    }

    private static void FitOne(string spritePath, out Vector3 center, out Vector3 size, out float bubbleLocalY)
    {
        float[] bbox = MeasureAlpha(spritePath);
        FitBox(bbox[0], bbox[1], bbox[2], bbox[3], out center, out size, out bubbleLocalY);
    }

    private static void UnionFit(string tag, out Vector3 center, out Vector3 size, out float bubbleLocalY)
    {
        float left = 1e9f, right = -1e9f, top = 1e9f, bottom = -1e9f;
        for (int m = 0; m < 16; m++)
        {
            string p = SpriteDir + "/" + tag + "_m" + m + ".png";
            if (!File.Exists(p)) continue;
            float[] b = MeasureAlpha(p);
            if (b[0] < left) left = b[0];
            if (b[1] > right) right = b[1];
            if (b[2] < top) top = b[2];
            if (b[3] > bottom) bottom = b[3];
        }
        FitBox(left, right, top, bottom, out center, out size, out bubbleLocalY);
    }

    private static void FitBox(float left, float right, float top, float bottom, out Vector3 center, out Vector3 size, out float bubbleLocalY)
    {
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
