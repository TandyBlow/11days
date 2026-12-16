using System;
using System.Collections.Generic;
using System.IO;
using EconomyR3;
using MobileUIR5;
using UnityEditor;
using UnityEngine;

// R5 asset setup: sprite import settings, runtime sprite catalog, building thumbnails.
public static class R5AssetTools
{
    public const string SpriteDir = "Assets/Art/MobileUIR5/Sprites";
    public const string ImportJson = "Assets/Art/MobileUIR5/r5_sprite_import.json";
    public const string ResDir = "Assets/Resources/MobileUIR5";
    public const string CatalogPath = ResDir + "/R5SpriteCatalog.asset";
    public const string ThumbDir = ResDir + "/Thumbs";
    const string ConfigJson = "Assets/Resources/EconomyR3/r2_rec_config.json";

    [MenuItem("Tools/R5/Setup All Assets")]
    public static void SetupAll()
    {
        ApplySpriteImports();
        BuildThumbs();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[R5AssetTools] setup done");
    }

    public static void SetupAllBatch()
    {
        int code = 0;
        try
        {
            SetupAll();
        }
        catch (Exception e)
        {
            code = 1;
            Debug.LogError("[R5AssetTools] " + e);
        }
        if (Application.isBatchMode) EditorApplication.Exit(code);
    }

    [MenuItem("Tools/R5/Apply Sprite Imports")]
    public static void ApplySpriteImports()
    {
        Dictionary<string, object> root = J.Obj(ER3Json.Parse(File.ReadAllText(ImportJson)));
        if (root == null) throw new Exception("bad import json");
        int count = 0;
        string resSprites = ResDir + "/Sprites";
        Directory.CreateDirectory(resSprites);
        foreach (var kv in root)
        {
            Dictionary<string, object> e = J.Obj(kv.Value);
            if (e == null) continue;
            string file = J.Str(e, "file");
            if (string.IsNullOrEmpty(file) || !File.Exists(file)) continue;
            List<object> b = J.Arr(e, "border");
            Vector4 border = Vector4.zero;
            if (b != null && b.Count >= 4)
                border = new Vector4((float)J.Num(b[0]), (float)J.Num(b[1]), (float)J.Num(b[2]), (float)J.Num(b[3]));
            bool sliced = J.Bool(e, "sliced");
            Vector4 useBorder = sliced ? border : Vector4.zero;
            ApplySpriteImporter(file, useBorder);
            string dst = resSprites + "/" + kv.Key + ".png";
            File.Copy(file, dst, true);
            AssetDatabase.ImportAsset(dst, ImportAssetOptions.ForceUpdate);
            ApplySpriteImporter(dst, useBorder);
            count++;
        }
        Debug.Log("[R5AssetTools] sprite imports applied: " + count);
    }

    public static void ApplySpriteImporter(string path, Vector4 border)
    {
        TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti == null)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            ti = AssetImporter.GetAtPath(path) as TextureImporter;
        }
        if (ti == null) throw new Exception("no TextureImporter for " + path);
        ti.textureType = TextureImporterType.Sprite;
        ti.spriteImportMode = SpriteImportMode.Single;
        ti.spritePixelsPerUnit = 100f;
        ti.mipmapEnabled = false;
        ti.alphaIsTransparency = true;
        ti.isReadable = false;
        ti.filterMode = FilterMode.Bilinear;
        ti.wrapMode = TextureWrapMode.Clamp;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        ti.maxTextureSize = 2048;
        ti.sRGBTexture = true;
        TextureImporterSettings s = new TextureImporterSettings();
        ti.ReadTextureSettings(s);
        s.spriteMeshType = SpriteMeshType.FullRect;
        s.spriteBorder = border;
        s.spriteGenerateFallbackPhysicsShape = false;
        s.spriteAlignment = (int)SpriteAlignment.Center;
        ti.SetTextureSettings(s);
        ti.SaveAndReimport();
    }

    [MenuItem("Tools/R5/Build Thumbnails")]
    public static void BuildThumbs()
    {
        Directory.CreateDirectory(ThumbDir);
        Dictionary<string, string> catById = LoadCats();
        int made = 0;
        foreach (var kv in catById)
        {
            string id = kv.Key;
            string dst = ThumbDir + "/" + id + ".png";
            string src = null;
            string prefab;
            if (EconomyR3Tools.ExistingArt.TryGetValue(id, out prefab) && prefab.StartsWith("Town_"))
            {
                string icon = prefab.Substring("Town_".Length);
                string p = "Assets/Resources/TownIcons/" + icon + ".png";
                if (File.Exists(p)) src = p;
            }
            if (src == null)
            {
                string p = "Assets/Prefabs/EconomyR3/Placeholder/Art/r3_placeholder_" + kv.Value + ".png";
                if (File.Exists(p)) src = p;
            }
            if (src == null) continue;
            if (!File.Exists(dst) || File.GetLastWriteTimeUtc(dst) < File.GetLastWriteTimeUtc(src))
            {
                File.Copy(src, dst, true);
                AssetDatabase.ImportAsset(dst, ImportAssetOptions.ForceUpdate);
                ApplySpriteImporter(dst, Vector4.zero);
                made++;
            }
        }
        AssetDatabase.Refresh();
        Debug.Log("[R5AssetTools] thumbs built/updated: " + made + " / " + catById.Count);
    }

    static Dictionary<string, string> LoadCats()
    {
        var map = new Dictionary<string, string>();
        Dictionary<string, object> root = J.Obj(ER3Json.Parse(File.ReadAllText(ConfigJson)));
        List<object> bs = J.Arr(root, "buildings");
        if (bs != null)
        {
            foreach (object o in bs)
            {
                Dictionary<string, object> b = J.Obj(o);
                if (b == null) continue;
                string id = J.Str(b, "id");
                string cat = J.Str(b, "cat");
                if (!string.IsNullOrEmpty(id)) map[id] = cat;
            }
        }
        return map;
    }

    public static void LogSpriteInfo()
    {
        Dictionary<string, object> root = J.Obj(ER3Json.Parse(File.ReadAllText(ImportJson)));
        foreach (var kv in root)
        {
            Dictionary<string, object> e = J.Obj(kv.Value);
            string file = J.Str(e, "file");
            Texture2D t = AssetDatabase.LoadAssetAtPath<Texture2D>(file);
            Sprite sp = AssetDatabase.LoadAssetAtPath<Sprite>(file);
            Debug.Log("[R5Sprites] " + kv.Key + " tex=" + (t != null ? t.width + "x" + t.height : "null") + " sprite=" + (sp != null ? sp.border.ToString() : "null"));
        }
    }
}
