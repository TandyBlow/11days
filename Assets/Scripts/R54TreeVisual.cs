// R54TreeVisual.cs
using UnityEngine;

/// <summary>R54 阔叶树：4 变体、树冠局部风摆；树冠挡住后方建筑时半透明反馈。</summary>
public class R54TreeVisual : MonoBehaviour
{
    private static Material sharedMaterial;
    private SpriteRenderer sr;
    private BuildingFade fade;
    private BuildingInstance owner;
    private string sizeKey = "medium";
    private bool occluding;
    private float nextCheck;

    public bool IsOccludingFaded => occluding;
    public int Variant { get; private set; }

    public void Initialize(BuildingData data)
    {
        owner = GetComponent<BuildingInstance>();
        sr = GetComponent<SpriteRenderer>();
        fade = GetComponent<BuildingFade>();
        string n = data != null ? data.name : "";
        if (n.Contains("small")) sizeKey = "small";
        else if (n.Contains("large")) sizeKey = "large";
        else sizeKey = "medium";

        GridSystem grid = BuildManager.Instance != null ? BuildManager.Instance.GetGrid() : null;
        int x = 0, y = 0;
        if (grid != null) grid.GetXY(transform.position, out x, out y);
        Variant = (((x * 73856093) ^ (y * 19349663)) & 0x7fffffff) % 4;
        Sprite sp = Resources.Load<Sprite>($"R54/TreeSprites/r54_tree_{sizeKey}_{Variant}");
        if (sp == null) sp = Resources.Load<Sprite>($"R54/TreeSprites/r54_tree_{sizeKey}_0");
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

    private void OnDisable()
    {
        if (fade != null) fade.SetTreeOccluding(false);
        occluding = false;
    }

    private void LateUpdate()
    {
        if (sr == null || Time.unscaledTime < nextCheck) return;
        nextCheck = Time.unscaledTime + 0.2f;
        CheckOcclusion();
    }

    private void CheckOcclusion()
    {
        BuildManager bm = BuildManager.Instance;
        GridSystem grid = bm != null ? bm.GetGrid() : null;
        if (grid == null) return;

        BoxCollider box = GetComponent<BoxCollider>();
        Bounds tree = box != null ? box.bounds : sr.bounds;
        bool hit = false;
        foreach (PlacedObject placed in grid.GetAllPlacedObjects())
        {
            BuildingInstance bi = placed != null ? placed.GetInstance() : null;
            if (bi == null || bi == owner) continue;
            BuildingData d = bi.GetBuildingData();
            if (d == null) continue;
            if (d.buildingType != BuildingType.Residential && d.buildingType != BuildingType.Commercial) continue;
            SpriteRenderer bsr = bi.GetComponent<SpriteRenderer>();
            if (bsr == null || bsr.sortingOrder >= sr.sortingOrder) continue;
            BoxCollider bb = bi.GetComponent<BoxCollider>();
            Bounds b = bb != null ? bb.bounds : bsr.bounds;
            float ox = Mathf.Min(tree.max.x, b.max.x) - Mathf.Max(tree.min.x, b.min.x);
            float oy = Mathf.Min(tree.max.y, b.max.y) - Mathf.Max(tree.min.y, b.min.y);
            if (ox <= 0f || oy <= 0f) continue;
            if (ox > 0.16f * b.size.x && oy > 0.10f * b.size.y && ox * oy > 0.07f * b.size.x * b.size.y)
            {
                hit = true;
                break;
            }
        }
        if (hit == occluding) return;
        occluding = hit;
        if (fade != null) fade.SetTreeOccluding(occluding);
    }
}
