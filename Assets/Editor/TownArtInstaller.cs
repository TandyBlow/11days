// TownArtInstaller.cs
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>把 1200px 统一相机渲染的建筑贴图装成独立 Prefab，并切换 BuildingData 引用。</summary>
public static class TownArtInstaller
{
    private const string ArtDir = "Assets/Art/TownArt";
    private const string PrefabDir = "Assets/Prefabs/TownArt";
    private const float Ppu = 100f;
    private const float RootScale = 0.2f;
    private const float AnchorYTop = 1150f;

    private static readonly string[][] Map =
    {
        new[] { "FarmLand_01", "FarmLand_01_01" },
        new[] { "Resident_01", "Resident_01_01" },
        new[] { "Resident_02", "Resident_02_01" },
        new[] { "Resident_03", "Resident_03_01" },
        new[] { "Resident_04", "Resident_04_01" },
        new[] { "Resident_05", "Resident_05_01" },
        new[] { "Resident_06", "Resident_06_01" },
        new[] { "Road_01", "Road_01_01" },
        new[] { "Commercial_01", "Commercial_01_01" },
        new[] { "Commercial_02", "Commercial_02_01" },
        new[] { "Commercial_03", "Commercial_03_01" },
        new[] { "Commercial_04", "Commercial_04_01" },
        new[] { "Commercial_05", "Commercial_05_01" },
        new[] { "Commercial_06", "Commercial_06_01" },
        new[] { "Decoration_01", "Decoration_01_01" },
        new[] { "Decoration_02", "Decoration_02_01" },
        new[] { "Decoration_03", "Decoration_03_01" },
        new[] { "Decoration_04", "Decoration_04_01" },
    };

    [MenuItem("游戏工具 (Game Tools)/安装城镇美术原型")]
    public static void Install()
    {
        Directory.CreateDirectory(PrefabDir);
        AssetDatabase.Refresh();
        int installed = 0;
        foreach (string[] row in Map)
        {
            string png = ArtDir + "/Sprite_" + row[1] + ".png";
            if (!File.Exists(png)) continue;
            if (InstallOne(row[0], png)) installed++;
        }
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[TownArt] installed " + installed + " buildings");
    }

    private static bool InstallOne(string buildingKey, string pngPath)
    {
        string spritePath = pngPath.Replace('\\', '/');
        ConfigureImporter(spritePath);
        Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(spritePath);
        if (sprite == null) { Debug.LogWarning("[TownArt] sprite load failed: " + spritePath); return false; }

        string dataPath = "Assets/Data/" + buildingKey + ".asset";
        BuildingData data = AssetDatabase.LoadAssetAtPath<BuildingData>(dataPath);
        if (data == null) { Debug.LogWarning("[TownArt] missing data: " + dataPath); return false; }
        if (data.prefab == null) { Debug.LogWarning("[TownArt] missing source prefab: " + buildingKey); return false; }

        GameObject go = UnityEngine.Object.Instantiate(data.prefab);
        go.name = "Town_" + buildingKey;
        go.transform.localScale = new Vector3(RootScale, RootScale, 1f);
        go.transform.rotation = Quaternion.identity;

        SpriteRenderer sr = go.GetComponent<SpriteRenderer>();
        if (sr == null) { UnityEngine.Object.DestroyImmediate(go); return false; }
        sr.sprite = sprite;

        float[] bbox = MeasureAlpha(pngPath);
        float left = bbox[0], right = bbox[1], top = bbox[2], bottom = bbox[3];
        float w = sprite.texture.width;
        float h = sprite.texture.height;
        float pivotFromBottom = h - AnchorYTop;

        BoxCollider box = go.GetComponent<BoxCollider>();
        if (box != null)
        {
            float xMin = (left - w * 0.5f) / Ppu;
            float xMax = (right - w * 0.5f) / Ppu;
            float yMin = ((h - 1f - bottom) - pivotFromBottom) / Ppu;
            float yMax = ((h - 1f - top) - pivotFromBottom) / Ppu;
            box.size = new Vector3(Mathf.Max(0.1f, xMax - xMin), Mathf.Max(0.1f, yMax - yMin), 0.2f);
            box.center = new Vector3((xMin + xMax) * 0.5f, (yMin + yMax) * 0.5f, 0f);
        }

        Transform bubble = go.transform.Find("InteractionBubble");
        if (bubble != null)
        {
            bubble.localScale = new Vector3(2.5f, 2.5f, 1f);
            float topLocal = ((h - 1f - top) - pivotFromBottom) / Ppu;
            float worldTop = topLocal * RootScale;
            float bubbleWorldY = worldTop + 0.42f;
            bubble.localPosition = new Vector3(bubble.localPosition.x, bubbleWorldY / RootScale, bubble.localPosition.z);
        }

        if (buildingKey == "FarmLand_01")
        {
            BuildingInstance bi = go.GetComponent<BuildingInstance>();
            if (bi != null)
            {
                SerializedObject so = new SerializedObject(bi);
                SetSprite(so, "plantableSprite", sprite);
                SetSprite(so, "growingSprite", sprite);
                SetSprite(so, "harvestableSprite", sprite);
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        string prefabPath = PrefabDir + "/Town_" + buildingKey + ".prefab";
        GameObject saved = PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
        UnityEngine.Object.DestroyImmediate(go);
        if (saved == null) return false;

        SerializedObject dso = new SerializedObject(data);
        SerializedProperty pp = dso.FindProperty("prefab");
        if (pp == null) return false;
        pp.objectReferenceValue = saved;
        dso.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(data);
        Debug.Log("[TownArt] " + buildingKey + " <- " + Path.GetFileName(pngPath));
        return true;
    }

    private static void SetSprite(SerializedObject so, string name, Sprite sprite)
    {
        SerializedProperty p = so.FindProperty(name);
        if (p != null) p.objectReferenceValue = sprite;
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
        float h = 1200f;
        Texture2D tmp = new Texture2D(2, 2, TextureFormat.RGBA32, false, false);
        if (ImageConversion.LoadImage(tmp, File.ReadAllBytes(path))) h = tmp.height;
        UnityEngine.Object.DestroyImmediate(tmp);

        ti.textureType = TextureImporterType.Sprite;
        ti.spriteImportMode = SpriteImportMode.Single;
        ti.spritePixelsPerUnit = Ppu;
        ti.mipmapEnabled = false;
        ti.alphaIsTransparency = true;
        ti.isReadable = false;
        ti.filterMode = FilterMode.Bilinear;
        ti.wrapMode = TextureWrapMode.Clamp;
        ti.maxTextureSize = 2048;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        s.textureType = TextureImporterType.Sprite;
        s.spriteMode = (int)SpriteImportMode.Single;
        s.spritePixelsPerUnit = Ppu;
        s.spriteAlignment = (int)SpriteAlignment.Custom;
        s.spritePivot = new Vector2(0.5f, (h - AnchorYTop) / h);
        s.spriteMeshType = SpriteMeshType.FullRect;
        s.spriteGenerateFallbackPhysicsShape = false;
        s.alphaIsTransparency = true;
        s.mipmapEnabled = false;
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
        UnityEngine.Object.DestroyImmediate(tex);
        return new float[] { left, right, top, bottom };
    }
}
