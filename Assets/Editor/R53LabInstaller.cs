#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>R53 experimental courtyard-house prefab/data installer (1200² canvas, anchor 600,1150).</summary>
public static class R53LabInstaller
{
    public const string SpriteDir = "Assets/Resources/R53/Sprites";
    public const string PrefabDir = "Assets/Resources/R53/Prefabs";
    public const string DataDir = "Assets/Resources/R53/Buildings";
    private const string TemplatePrefab = "Assets/Prefabs/TownArt/Town_Resident_03.prefab";
    private const float Ppu = 100f;
    private const float RootScale = 0.2f;
    private const float AnchorYTop = 1150f;
    private const float CanvasSize = 1200f;

    public static string Install(string tag, int cells, string displayName)
    {
        string pngRel = SpriteDir + "/" + tag + ".png";
        if (!File.Exists(pngRel)) return "missing " + pngRel;
        Directory.CreateDirectory(PrefabDir);
        Directory.CreateDirectory(DataDir);
        AssetDatabase.Refresh();
        ConfigureImporter(pngRel);
        Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(pngRel);
        if (sprite == null) return "sprite load failed " + pngRel;

        string prefabPath = PrefabDir + "/" + tag + ".prefab";
        GameObject root = PrefabUtility.LoadPrefabContents(TemplatePrefab);
        try
        {
            root.name = "Town_" + tag;
            root.transform.localScale = new Vector3(RootScale, RootScale, 1f);
            root.transform.rotation = Quaternion.identity;
            SpriteRenderer sr = root.GetComponent<SpriteRenderer>();
            if (sr == null) return "template missing SpriteRenderer";
            sr.sprite = sprite;

            float[] bbox = MeasureAlpha(pngRel);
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
                float bubbleWorldY = topLocal * RootScale + 0.42f;
                bubble.localPosition = new Vector3(bubble.localPosition.x, bubbleWorldY / RootScale, bubble.localPosition.z);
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
        data.buildingName = displayName;
        data.prefab = prefab;
        data.cost = 0;
        data.width = cells;
        data.height = cells;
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
        data.windowAnchors = new Vector2[0];
        EditorUtility.SetDirty(data);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        return "installed " + tag + " cells=" + cells + " prefab=" + prefabPath + " data=" + dataPath;
    }

    private static void ConfigureImporter(string path)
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
        ti.spritePixelsPerUnit = Ppu;
        ti.mipmapEnabled = true;
        ti.alphaIsTransparency = true;
        ti.isReadable = true;
        ti.filterMode = FilterMode.Trilinear;
        ti.wrapMode = TextureWrapMode.Clamp;
        ti.maxTextureSize = 2048;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        ti.npotScale = TextureImporterNPOTScale.None;
        s.textureType = TextureImporterType.Sprite;
        s.spriteMode = (int)SpriteImportMode.Single;
        s.spritePixelsPerUnit = Ppu;
        s.spriteAlignment = (int)SpriteAlignment.Custom;
        s.spritePivot = new Vector2(0.5f, (h - AnchorYTop) / h);
        s.spriteMeshType = SpriteMeshType.FullRect;
        s.spriteGenerateFallbackPhysicsShape = false;
        s.alphaIsTransparency = true;
        s.mipmapEnabled = true;
        s.readable = true;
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
