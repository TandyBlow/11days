using System.IO;
using UnityEditor;
using UnityEngine;

public static class P2Setup
{
    private const string Dir = "Assets/P1/Resources/P1/Sprites";

    [MenuItem("P1/P2 Import Sprites")]
    public static void Import()
    {
        var list = JsonUtility.FromJson<P2List>(File.ReadAllText(Dir + "/anchors.json"));
        foreach (var item in list.items)
        {
            string color = $"{Dir}/{item.name}_color.png";
            string normal = $"{Dir}/{item.name}_normal.png";
            string shadow = $"{Dir}/{item.name}_shadow.png";
            float pivotY = item.pivot != null && item.pivot.Length > 1 ? item.pivot[1] : 0f;

            var ni = (TextureImporter)AssetImporter.GetAtPath(normal);
            ni.textureType = TextureImporterType.NormalMap;
            ni.sRGBTexture = false;
            ni.textureCompression = TextureImporterCompression.Uncompressed;
            ni.mipmapEnabled = false;
            ni.maxTextureSize = 2048;
            ni.SaveAndReimport();
            var normalTex = AssetDatabase.LoadAssetAtPath<Texture2D>(normal);

            var ci = (TextureImporter)AssetImporter.GetAtPath(color);
            ci.textureType = TextureImporterType.Sprite;
            ci.spriteImportMode = SpriteImportMode.Single;
            ci.spritePixelsPerUnit = 500f;
            ci.spritePivot = new Vector2(0.5f, pivotY);
            var cs = new TextureImporterSettings();
            ci.ReadTextureSettings(cs);
            cs.spriteMeshType = SpriteMeshType.FullRect;
            cs.spritePivot = new Vector2(0.5f, pivotY);
            cs.spritePixelsPerUnit = 500f;
            ci.SetTextureSettings(cs);
            ci.textureCompression = TextureImporterCompression.Uncompressed;
            ci.mipmapEnabled = false;
            ci.alphaIsTransparency = true;
            ci.maxTextureSize = 2048;
            ci.filterMode = FilterMode.Bilinear;
            ci.secondarySpriteTextures = new[]
            {
                new SecondarySpriteTexture { name = "_NormalMap", texture = normalTex }
            };
            ci.SaveAndReimport();

            var si = (TextureImporter)AssetImporter.GetAtPath(shadow);
            si.textureType = TextureImporterType.Sprite;
            si.spriteImportMode = SpriteImportMode.Single;
            si.spritePixelsPerUnit = 500f;
            si.spritePivot = new Vector2(0.5f, pivotY);
            var ss = new TextureImporterSettings();
            si.ReadTextureSettings(ss);
            ss.spriteMeshType = SpriteMeshType.FullRect;
            ss.spritePivot = new Vector2(0.5f, pivotY);
            ss.spritePixelsPerUnit = 500f;
            si.SetTextureSettings(ss);
            si.textureCompression = TextureImporterCompression.Uncompressed;
            si.mipmapEnabled = false;
            si.alphaIsTransparency = true;
            si.maxTextureSize = 2048;
            si.filterMode = FilterMode.Bilinear;
            si.SaveAndReimport();
        }
        AssetDatabase.SaveAssets();
        Debug.Log("[P2Setup] imported four sprite sets");
    }
}
