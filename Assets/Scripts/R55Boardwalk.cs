// R55Boardwalk.cs
using System.Collections.Generic;
using UnityEngine;

/// <summary>R55 海边木栈道：复用 R54 道路遮罩，表面换成木板水彩贴图。</summary>
public static class R55Boardwalk
{
    private const int VariantCount = 3;
    private static Shader roadShader;
    private static Texture2D wood;
    private static readonly Dictionary<int, Material> mats = new Dictionary<int, Material>();

    public static bool IsBoardwalk(BuildingData d)
    {
        return d != null && d.name == "r55_boardwalk_2x2";
    }

    public static Material GetMaterial(int mask, int variant)
    {
        int key = mask * VariantCount + variant;
        if (mats.TryGetValue(key, out Material cached) && cached != null) return cached;
        if (roadShader == null) roadShader = Resources.Load<Shader>("Shaders/R54Road");
        if (roadShader == null) return null;
        if (wood == null) wood = Resources.Load<Texture2D>("R55/road_wood");
        Material m = new Material(roadShader)
        {
            name = $"R55Boardwalk_{mask:00}_{variant}",
            hideFlags = HideFlags.HideAndDontSave
        };
        m.SetTexture("_MaskTex", Resources.Load<Texture2D>($"R54/RoadMasks/road_{mask:00}_{variant}"));
        m.SetTexture("_SurfaceTex", wood);
        mats[key] = m;
        return m;
    }

    public static void ApplyTo(SpriteRenderer sr, int mask, int x, int y)
    {
        if (sr == null) return;
        int variant = R54RoadStyle.VariantFor(x, y);
        Sprite sp = R54RoadStyle.LoadSprite(mask, variant);
        Material m = GetMaterial(mask, variant);
        if (sp != null) sr.sprite = sp;
        if (m != null) sr.sharedMaterial = m;
    }

    public static void ConfigurePreview(SpriteRenderer sr)
    {
        ApplyTo(sr, 0, 0, 0);
    }
}
