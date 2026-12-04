// Round22ImportPass.cs
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>Round 22：给世界贴图开 mipmap + 三线性过滤，消除平移/缩放时的闪烁。</summary>
public static class Round22ImportPass
{
    private static readonly string[] Roots =
    {
        "Assets/Sprites",
        "Assets/Resources/Ground/Road",
        "Assets/Resources/Props",
        "Assets/Resources/Town",
        "Assets/Resources/IslandR21/island_hand.png",
        "Assets/Resources/IslandR21/island_cel.png",
        "Assets/Resources/IslandR21/island_book.png",
        "Assets/Resources/Ground/Water/ocean_hand_r22.png",
        "Assets/Resources/Ground/Water/ocean_cel.png",
        "Assets/Resources/Ground/Water/ocean_book.png",
    };

    [MenuItem("游戏工具 (Game Tools)/Round22 世界贴图导入设置")]
    public static void Apply()
    {
        var paths = new List<string>();
        foreach (var root in Roots)
        {
            if (root.EndsWith(".png")) paths.Add(root);
            else paths.AddRange(AssetDatabase.FindAssets("t:Texture2D", new[] { root }));
        }
        var seen = new HashSet<string>();
        int changed = 0;
        foreach (var p in paths)
        {
            string path = p.StartsWith("Assets/") ? p : AssetDatabase.GUIDToAssetPath(p);
            if (!seen.Add(path)) continue;
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) continue;
            bool dirty = false;
            if (!imp.mipmapEnabled) { imp.mipmapEnabled = true; dirty = true; }
            if (imp.filterMode != FilterMode.Trilinear) { imp.filterMode = FilterMode.Trilinear; dirty = true; }
            if (imp.anisoLevel < 4) { imp.anisoLevel = 4; dirty = true; }
            if (imp.alphaIsTransparency == false && HasAlpha(path)) { imp.alphaIsTransparency = true; dirty = true; }
            if (path.Contains("ocean_") && imp.textureCompression != TextureImporterCompression.Compressed)
            {
                imp.textureCompression = TextureImporterCompression.Compressed;
                dirty = true;
            }
            if (dirty) { imp.SaveAndReimport(); changed++; }
        }
        Debug.Log($"[Round22ImportPass] updated {changed} textures");
    }

    private static bool HasAlpha(string path)
    {
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        return tex != null && tex.format.ToString().Contains("A");
    }
}
