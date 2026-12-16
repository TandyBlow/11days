// R54RoadStyle.cs
using System.Collections.Generic;
using UnityEngine;

/// <summary>R54 道路外观：世界坐标连续石面 + 16 态 × 3 变体边缘；-r54oldroad 回到旧路。</summary>
public static class R54RoadStyle
{
    public const int VariantCount = 3;
    private static int oldRoad = -1;
    private static Shader roadShader;
    private static Material defaultSpriteMaterial;
    private static bool defaultMatLoaded;
    private static readonly Dictionary<int, Material> mats = new Dictionary<int, Material>();

    public static bool UseOldRoads
    {
        get
        {
            if (oldRoad < 0)
            {
                oldRoad = 0;
                foreach (string a in System.Environment.GetCommandLineArgs())
                    if (string.Equals(a, "-r54oldroad", System.StringComparison.OrdinalIgnoreCase)) oldRoad = 1;
#if UNITY_EDITOR
                if (UnityEditor.SessionState.GetBool("R54.OldRoads", false)) oldRoad = 1;
#endif
            }
            return oldRoad == 1;
        }
    }

    public static void SetOldRoads(bool on) { oldRoad = on ? 1 : 0; }

    public static bool Active => (R54LabRuntime.IsEnabled || R55LabRuntime.IsEnabled || R56LabRuntime.IsEnabled || R57LabRuntime.IsEnabled || R6Integration.TownActive) && !UseOldRoads;

    public static int VariantFor(int x, int y)
    {
        return (((x * 73856093) ^ (y * 19349663)) & 0x7fffffff) % VariantCount;
    }

    public static Sprite LoadSprite(int mask, int variant)
    {
        return Resources.Load<Sprite>($"R54/Road/road_{mask:00}_{variant}");
    }

    public static Material GetMaterial(int mask, int variant)
    {
        int key = mask * VariantCount + variant;
        if (mats.TryGetValue(key, out Material cached) && cached != null) return cached;
        if (roadShader == null) roadShader = Resources.Load<Shader>("Shaders/R54Road");
        if (roadShader == null) return null;
        Material m = new Material(roadShader)
        {
            name = $"R54Road_{mask:00}_{variant}",
            hideFlags = HideFlags.HideAndDontSave
        };
        m.SetTexture("_MaskTex", Resources.Load<Texture2D>($"R54/RoadMasks/road_{mask:00}_{variant}"));
        m.SetTexture("_SurfaceTex", Resources.Load<Texture2D>("R54/road_surface"));
        mats[key] = m;
        return m;
    }

    public static Material DefaultSpriteMaterial
    {
        get
        {
            if (!defaultMatLoaded)
            {
                defaultMatLoaded = true;
                Shader spriteShader = Shader.Find("Sprites/Default");
                if (spriteShader != null)
                    defaultSpriteMaterial = new Material(spriteShader) { name = "R54SpriteDefault", hideFlags = HideFlags.HideAndDontSave };
            }
            return defaultSpriteMaterial;
        }
    }

    public static void ApplyTo(SpriteRenderer sr, int mask, int x, int y)
    {
        if (sr == null) return;
        if (R57RoadStyle.RuntimeActive) { R57RoadStyle.ApplyTo(sr, mask, x, y); return; }
        int variant = VariantFor(x, y);
        Sprite sp = LoadSprite(mask, variant);
        Material m = R56Paving.ActiveFor(x, y) ? R56Paving.GetMaterial(mask, variant) : null;
        if (m == null) m = GetMaterial(mask, variant);
        if (sp != null) sr.sprite = sp;
        if (m != null) sr.sharedMaterial = m;
    }

    public static void ConfigurePreview(SpriteRenderer sr)
    {
        if (!Active || sr == null) return;
        if (R57RoadStyle.RuntimeActive && R57RoadStyle.ConfigurePreview(sr)) return;
        Sprite sp = LoadSprite(0, 0);
        Material m = GetMaterial(0, 0);
        if (sp != null) sr.sprite = sp;
        if (m != null) sr.sharedMaterial = m;
    }

    public static void RemoveShoulder(Transform root)
    {
        if (root == null) return;
        Transform child = root.Find("RoadShoulder");
        if (child != null) Object.Destroy(child.gameObject);
    }

    public static string DebugInfo()
    {
        Sprite sp = LoadSprite(10, 0);
        Material m = GetMaterial(10, 0);
        Texture mask = m != null ? m.GetTexture("_MaskTex") : null;
        Texture surface = m != null ? m.GetTexture("_SurfaceTex") : null;
        Shader sh = Resources.Load<Shader>("Shaders/R54Road");
        return $"active={Active} old={UseOldRoads} r54en={R54LabRuntime.IsEnabled} r55en={R55LabRuntime.IsEnabled} r56en={R56LabRuntime.IsEnabled} r57en={R57LabRuntime.IsEnabled} shader={(sh != null ? sh.name : "null")} sprite={(sp != null ? sp.name : "null")} mat={(m != null ? m.name : "null")} mask={(mask != null ? mask.name : "null")} surface={(surface != null ? surface.name : "null")} | {R56Paving.DebugInfo()}" + (R57LabRuntime.IsEnabled ? " | " + R57RoadStyle.DebugInfo() : "");
    }

    public static void RefreshAllRoads()
    {
        BuildManager bm = BuildManager.Instance;
        if (bm == null || bm.buildingParent == null) return;
        foreach (BuildingInstance bi in bm.buildingParent.GetComponentsInChildren<BuildingInstance>(true))
        {
            if (bi == null) continue;
            BuildingData d = bi.GetBuildingData();
            if (d != null && d.buildingType == BuildingType.Road) bi.RefreshRoadSprite();
        }
    }
}
