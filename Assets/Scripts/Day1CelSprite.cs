using UnityEngine;

/// <summary>Day 1 统一的 cel 化材质入口，仅作用于建筑/装饰主 Sprite。</summary>
public static class Day1CelSprite
{
    private static Material material;
    private static int profile;

    public static Material Material
    {
        get
        {
            if (material != null) return material;
            material = Resources.Load<Material>("Day1CelSprite");
            if (material == null)
            {
                Shader shader = Shader.Find("Day1/CelSprite");
                if (shader == null) return null;
                material = new Material(shader) { name = "Day1CelSprite (Runtime)" };
            }
            ApplyProfile(profile);
            return material;
        }
    }

    public static void Apply(BuildingInstance instance, BuildingData data)
    {
        if (instance == null || data == null) return;
        if (data.buildingType == BuildingType.Road || data.buildingType == BuildingType.Farmland) return;
        SpriteRenderer renderer = instance.GetComponent<SpriteRenderer>();
        if (renderer == null) return;
        Material mat = Material;
        if (mat == null) return;
        if (renderer.sharedMaterial == mat) return;
        renderer.sharedMaterial = mat;
    }

    public static void ApplyProfile(int index)
    {
        profile = Mathf.Clamp(index, 0, 2);
        if (material == null) return;
        // 0 晴日暖彩 / 1 绘本柔光 / 2 暮色青金
        if (index == 1)
        {
            material.SetColor("_OutlineColor", new Color(0.32f, 0.24f, 0.18f, 1f));
            material.SetFloat("_OutlineWidth", 1.4f);
            material.SetColor("_RimColor", new Color(1f, 0.94f, 0.78f, 1f));
            material.SetFloat("_RimStrength", 0.24f);
            material.SetColor("_ShadowTint", new Color(0.90f, 0.94f, 1.02f, 1f));
            material.SetColor("_HighlightTint", new Color(1.05f, 1.02f, 0.95f, 1f));
            material.SetFloat("_ToneMix", 0.28f);
        }
        else if (index == 2)
        {
            material.SetColor("_OutlineColor", new Color(0.14f, 0.10f, 0.14f, 1f));
            material.SetFloat("_OutlineWidth", 3.2f);
            material.SetColor("_RimColor", new Color(1f, 0.68f, 0.46f, 1f));
            material.SetFloat("_RimStrength", 0.48f);
            material.SetColor("_ShadowTint", new Color(0.72f, 0.78f, 1.08f, 1f));
            material.SetColor("_HighlightTint", new Color(1.10f, 1.00f, 0.86f, 1f));
            material.SetFloat("_ToneMix", 0.55f);
        }
        else
        {
            material.SetColor("_OutlineColor", new Color(0.20f, 0.13f, 0.10f, 1f));
            material.SetFloat("_OutlineWidth", 2.6f);
            material.SetColor("_RimColor", new Color(1f, 0.90f, 0.70f, 1f));
            material.SetFloat("_RimStrength", 0.36f);
            material.SetColor("_ShadowTint", new Color(0.84f, 0.91f, 1.05f, 1f));
            material.SetColor("_HighlightTint", new Color(1.08f, 1.02f, 0.92f, 1f));
            material.SetFloat("_ToneMix", 0.44f);
        }
    }
}
