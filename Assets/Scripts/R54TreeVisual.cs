// R54TreeVisual.cs
using UnityEngine;

/// <summary>R54/R55 阔叶树与海岛树：变体、树冠局部风摆；淡出由指针遮挡导演控制。</summary>
public class R54TreeVisual : MonoBehaviour
{
    private static Material sharedMaterial;
    private SpriteRenderer sr;
    private BuildingFade fade;
    private BuildingInstance owner;
    private bool occluding;

    public bool IsOccludingFaded => occluding;
    public int Variant { get; private set; }
    public BuildingInstance Owner => owner;

    public void Initialize(BuildingData data)
    {
        owner = GetComponent<BuildingInstance>();
        sr = GetComponent<SpriteRenderer>();
        fade = GetComponent<BuildingFade>();
        string n = data != null ? WatercolorBuildingMap.TreeVisualName(data.name) : "";

        GridSystem grid = BuildManager.Instance != null ? BuildManager.Instance.GetGrid() : null;
        int x = 501, y = 337;
        if (grid != null) grid.GetXY(transform.position, out x, out y);
        Variant = (((x * 73856093) ^ (y * 19349663)) & 0x7fffffff) % 4;

        Sprite sp = LoadSprite(n);
        if (sp != null && sr != null) sr.sprite = sp;

        if (sr != null)
        {
            if (sharedMaterial == null)
            {
                Shader sh = Resources.Load<Shader>("Shaders/R54Tree");
                if (sh != null) sharedMaterial = new Material(sh) { name = "R54Tree", hideFlags = HideFlags.HideAndDontSave };
            }
            if (sharedMaterial != null) sr.sharedMaterial = sharedMaterial;
        }
    }

    private Sprite LoadSprite(string n)
    {
        if (n.StartsWith("r58_tree"))
            return Resources.Load<Sprite>("R58/TreeSprites/" + n);
        if (n.StartsWith("r55_tree"))
        {
            if (n.Contains("pine")) return Resources.Load<Sprite>("R55/TreeSprites/r55_tree_pine_2x2");
            if (n.Contains("orange")) return Resources.Load<Sprite>("R55/TreeSprites/r55_tree_orange_2x2");
            if (n.Contains("broadleaf_large"))
                return Resources.Load<Sprite>($"R55/TreeSprites/r55_tree_broadleaf_large_3x3_{Variant}")
                    ?? Resources.Load<Sprite>("R55/TreeSprites/r55_tree_broadleaf_large_3x3_0");
            return Resources.Load<Sprite>($"R55/TreeSprites/r55_tree_broadleaf_2x2_{Variant}")
                ?? Resources.Load<Sprite>("R55/TreeSprites/r55_tree_broadleaf_2x2_0");
        }
        string sizeKey = n.Contains("small") ? "small" : n.Contains("large") ? "large" : "medium";
        return Resources.Load<Sprite>($"R54/TreeSprites/r54_tree_{sizeKey}_{Variant}")
            ?? Resources.Load<Sprite>($"R54/TreeSprites/r54_tree_{sizeKey}_0");
    }

    public void SetOcclusionFaded(bool on)
    {
        if (occluding == on) return;
        occluding = on;
        if (fade != null) fade.SetTreeOccluding(occluding);
    }

    private void OnDisable()
    {
        if (fade != null) fade.SetTreeOccluding(false);
        occluding = false;
    }
}
