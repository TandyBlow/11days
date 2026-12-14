// WaterlineFonts.cs
using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

public static class WaterlineFonts
{
    private static TMP_FontAsset menuFont;

    public static TMP_FontAsset MenuFont
    {
        get
        {
            if (menuFont != null) return menuFont;
            var font = Resources.Load<Font>("Waterline/Fonts/NotoSerifCJKsc-Light");
            if (font != null)
            {
                menuFont = TMP_FontAsset.CreateFontAsset(font, 96, 8, GlyphRenderMode.SDFAA,
                    2048, 2048, AtlasPopulationMode.Dynamic, true);
                if (menuFont != null) menuFont.name = "NotoSerifCJKsc-Light SDF";
            }
            if (menuFont == null) menuFont = UiKit.Font;
            return menuFont;
        }
    }
}
