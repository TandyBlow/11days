// R56Paving.cs
using System.Collections.Generic;
using UnityEngine;

/// <summary>R56 商业街铺装：仅替换商铺附近道路的表面材质，不改道路规则、连通与占用。</summary>
public static class R56Paving
{
    public const int VariantCount = 3;
    public const float TileCells = 4f;
    public const int RadiusCells = 4;
    public static bool Enabled = true;

    private static Shader roadShader;
    private static Texture2D surface;
    private static readonly Dictionary<int, Material> mats = new Dictionary<int, Material>();

    public static void SetEnabled(bool on)
    {
        if (Enabled == on) return;
        Enabled = on;
        RefreshRoads();
    }

    public static void RefreshRoads()
    {
        R54RoadStyle.RefreshAllRoads();
    }

    public static bool ActiveFor(int x, int y)
    {
        if (!Enabled) return false;
        if (!(R56LabRuntime.IsEnabled || WatercolorBuildingMap.Formal
              || (R57LabRuntime.IsEnabled && R57RoadStyle.Enabled && R57RoadStyle.Scheme == "A"))) return false;
        BuildManager bm = BuildManager.Instance;
        GridSystem grid = bm != null ? bm.GetGrid() : null;
        if (grid == null) return false;
        // road tiles are 2x2: scan footprint plus RadiusCells around it
        for (int dx = -RadiusCells; dx <= 1 + RadiusCells; dx++)
        {
            for (int dy = -RadiusCells; dy <= 1 + RadiusCells; dy++)
            {
                GridObject cell = grid.GetGridObject(x + dx, y + dy);
                PlacedObject placed = cell != null ? cell.GetPlacedObject() : null;
                if (placed == null) continue;
                BuildingInstance inst = placed.GetInstance();
                if (inst != null && inst.GetComponent<R56Storefront>() != null) return true;
                BuildingData data = placed.GetBuildingData();
                if (WatercolorBuildingMap.IsR56Shop(data != null ? data.name : null)) return true;
            }
        }
        return false;
    }

    public static Material GetMaterial(int mask, int variant)
    {
        int key = mask * VariantCount + variant;
        if (mats.TryGetValue(key, out Material cached) && cached != null) return cached;
        if (roadShader == null) roadShader = Resources.Load<Shader>("Shaders/R54Road");
        if (roadShader == null) return null;
        if (surface == null) surface = Resources.Load<Texture2D>("R56/commercial_paving_surface");
        if (surface == null) return null;
        Material m = new Material(roadShader)
        {
            name = $"R56Paving_{mask:00}_{variant}",
            hideFlags = HideFlags.HideAndDontSave
        };
        m.SetTexture("_MaskTex", Resources.Load<Texture2D>($"R54/RoadMasks/road_{mask:00}_{variant}"));
        m.SetTexture("_SurfaceTex", surface);
        m.SetFloat("_TileU", TileCells);
        m.SetFloat("_TileV", TileCells);
        mats[key] = m;
        return m;
    }

    public static string DebugInfo()
    {
        return $"r56PavingOn={Enabled} radius={RadiusCells} tile={TileCells} surface={(surface != null ? surface.name : Resources.Load<Texture2D>("R56/commercial_paving_surface") != null ? "R56/commercial_paving_surface" : "null")} mats={mats.Count}";
    }
}
