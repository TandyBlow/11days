// R42: import the P2/P3 color sprites for the gated -r42sprites candidate route.
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public static class R42SpriteImport
{
    private static readonly Dictionary<string, Vector2> Pivots = new Dictionary<string, Vector2>
    {
        { "p2_bungalow", new Vector2(0.5f, 0.002525f) },
        { "p2_hut", new Vector2(0.5f, 0.005096f) },
        { "p2_shop", new Vector2(0.5f, 0.005801f) },
        { "p2_tower", new Vector2(0.5f, 0.000242f) },
        { "p3_Resident_03", new Vector2(0.5f, 0.001330f) },
        { "p3_Resident_04", new Vector2(0.5f, 0.001330f) },
        { "p3_Resident_05", new Vector2(0.5f, 0.001330f) },
        { "p3_Resident_06", new Vector2(0.5f, 0.001330f) },
        { "p3_Commercial_01", new Vector2(0.5f, 0.001330f) },
        { "p3_Commercial_02", new Vector2(0.5f, 0.001330f) },
        { "p3_Commercial_03", new Vector2(0.5f, 0.001330f) },
        { "p3_Commercial_05", new Vector2(0.5f, 0.001330f) },
        { "p3_Commercial_06", new Vector2(0.5f, 0.001330f) },
        { "p3_FarmLand_01", new Vector2(0.5f, 0.003098f) },
        { "p3_Decoration_01", new Vector2(0.5f, 0.001330f) },
    };

    [MenuItem("Game Tools (Game Tools)/Setup R42 Sprite Route")]
    public static void Setup()
    {
        AssetDatabase.Refresh();
        int n = 0;
        foreach (var kv in Pivots)
        {
            string path = "Assets/Resources/R42Sprites/" + kv.Key + ".png";
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null)
            {
                Debug.LogWarning("[R42Sprites] missing " + path);
                continue;
            }
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.spritePixelsPerUnit = 100f;
            ti.mipmapEnabled = false;
            ti.alphaIsTransparency = true;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.filterMode = FilterMode.Bilinear;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.maxTextureSize = 2048;
            var s = new TextureImporterSettings();
            ti.ReadTextureSettings(s);
            s.spriteMeshType = SpriteMeshType.FullRect;
            s.spriteAlignment = (int)SpriteAlignment.Custom;
            s.spritePivot = kv.Value;
            ti.SetTextureSettings(s);
            ti.SaveAndReimport();
            n++;
        }
        Debug.Log("[R42Sprites] imported " + n + " sprites at 100 PPU");
    }
}
