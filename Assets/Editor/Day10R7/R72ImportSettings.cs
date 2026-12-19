using UnityEditor;
using UnityEngine;

namespace Day10R7.EditorTools
{
    // R7.2 atlases and turn textures need native RGBA, no compression, no mipmaps, clamp.
    public class R72ImportSettings : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.Replace('\\', '/').Contains("Resources/Day10R7/R72/")) return;
            TextureImporter ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Default;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.mipmapEnabled = false;
            ti.alphaIsTransparency = true;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.maxTextureSize = 4096;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.filterMode = FilterMode.Bilinear;
            ti.sRGBTexture = true;
            ti.isReadable = false;
            ti.allowAlphaSplitting = false;
        }
    }
}
