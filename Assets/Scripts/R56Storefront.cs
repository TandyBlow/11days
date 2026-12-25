// R56Storefront.cs
using UnityEngine;

/// <summary>R56 商铺外观：朝向(0/1) + 外观变体(0..2)，状态编码 state = orientation + 2*variant，写入存档 rotation。</summary>
public class R56Storefront : MonoBehaviour
{
    public string spritePrefix;
    public bool sourceEntranceRight = true;
    public int variantCount = 3;
    private SpriteRenderer sr;

    [Header("R60 单图商铺/摊位")]
    public bool r60Mode;
    public bool r60Stall;
    public Vector3 colliderCenter0 = Vector3.zero;
    public Vector3 colliderSize0 = new Vector3(1f, 1f, 0.2f);
    public Vector3 colliderCenter1 = Vector3.zero;
    public Vector3 colliderSize1 = new Vector3(1f, 1f, 0.2f);
    public float bubbleY0 = 1f;
    public float bubbleY1 = 1f;

    [Header("R59 住宅")]
    public bool r59Mode;
    public bool r59SwapFootprint;

    [Header("R61 装饰")]
    public bool r61Mode;
    public bool r61Autotile;

    public int State { get; private set; }
    public int Orientation => State & 1;
    public int Variant => State >> 1;
    public int VariantCount => Mathf.Max(1, variantCount);
    public bool SourceEntranceRight => sourceEntranceRight;
    public bool R60Mode => r60Mode;
    public bool R60Stall => r60Stall;
    public bool R59Mode => r59Mode;
    public bool R59SwapFootprint => r59SwapFootprint;

    public static Vector2Int Footprint(BuildingData data, int state)
    {
        if (data == null) return Vector2Int.one;
        R56Storefront tmpl = Of(data.prefab);
        bool swap = tmpl != null ? ((tmpl.r59Mode || tmpl.r61Mode) && tmpl.r59SwapFootprint) : R55Orientable.Has(data.prefab);
        if (swap && (state & 1) == 1)
            return new Vector2Int(data.height, data.width);
        return new Vector2Int(data.width, data.height);
    }

    public static Vector2Int FootprintOfInstance(BuildingInstance inst, BuildingData data)
    {
        R56Storefront store = inst != null ? inst.GetComponent<R56Storefront>() : null;
        if (store != null) return Footprint(data, store.State);
        R55Orientable ori = inst != null ? inst.GetComponent<R55Orientable>() : null;
        return Footprint(data, ori != null ? ori.State : 0);
    }

    public static bool Has(GameObject go)
    {
        return go != null && go.GetComponent<R56Storefront>() != null;
    }

    public static R56Storefront Of(GameObject go)
    {
        return go != null ? go.GetComponent<R56Storefront>() : null;
    }

    private void Awake()
    {
        Apply();
    }

    public void SetState(int state)
    {
        int n = VariantCount * 2;
        State = ((state % n) + n) % n;
        Apply();
    }

    public void SetOrientation(int orientation)
    {
        SetState((orientation & 1) + 2 * Variant);
    }

    public void SetVariant(int variant)
    {
        int vc = VariantCount;
        SetState(Orientation + 2 * (((variant % vc) + vc) % vc));
    }

    public void ToggleOrientation()
    {
        SetOrientation(Orientation ^ 1);
    }

    public void CycleVariant()
    {
        SetVariant((Variant + 1) % VariantCount);
    }

    public void RefreshSprite()
    {
        sr = GetComponent<SpriteRenderer>();
        Apply();
    }

    private static bool R60StallNoPad
    {
        get
        {
            if (R59LabRuntime.IsEnabled && !R60LabRuntime.IsEnabled) return R59LabRuntime.StallNoPad;
            if (R60LabRuntime.IsEnabled) return R60LabRuntime.StallNoPad;
            return true;
        }
    }

    public static string VariantLabel(string prefix, int variant)
    {
        switch (prefix)
        {
            case "r56_flower_shop": return variant == 0 ? "基础原画" : variant == 1 ? "蓝紫花系" : "暖红花系";
            case "r56_cafe": return variant == 0 ? "基础原画" : variant == 1 ? "青绿条纹" : "靛蓝条纹";
            case "r56_fish_shop": return variant == 0 ? "基础原画" : variant == 1 ? "翡翠暖帘" : "茜色暖帘";
            case "r56_fruit_shop": return variant == 0 ? "基础原画" : variant == 1 ? "青绿条纹" : "莓红条纹";
            case "r56_grocery": return variant == 0 ? "基础原画" : variant == 1 ? "赤陶窗板" : "橄榄窗板";
            case "r56_bookstore": return variant == 0 ? "基础原画" : variant == 1 ? "玫瑰紫藤" : "天蓝紫藤";
            default: return variant == 0 ? "原画" : "变体" + variant;
        }
    }

    private void Apply()
    {
        if (sr == null) sr = GetComponent<SpriteRenderer>();
        if (sr == null) return;
        if (r61Mode)
        {
            R61Decoration dec = GetComponent<R61Decoration>();
            if (dec != null) dec.ApplyState(Orientation);
            sr.flipX = false;
            BoxCollider box = GetComponent<BoxCollider>();
            if (box != null)
            {
                box.center = Orientation == 0 ? colliderCenter0 : colliderCenter1;
                box.size = Orientation == 0 ? colliderSize0 : colliderSize1;
            }
            IsometricSorter sorter61 = GetComponent<IsometricSorter>();
            if (sorter61 != null) sorter61.UpdateSortOrder();
            return;
        }
        if (r60Mode || r59Mode)
        {
            bool np = r60Mode && r60Stall && R60StallNoPad;
            string basePath = r60Mode
                ? $"R60/Sprites/{spritePrefix}_o{Orientation}"
                : $"R59/Sprites/{spritePrefix}_o{Orientation}";
            Sprite sp = Resources.Load<Sprite>(np ? basePath + "_np" : basePath);
            if (sp == null && np) sp = Resources.Load<Sprite>(basePath);
            if (sp != null) sr.sprite = sp;
            sr.flipX = false;
            BoxCollider box = GetComponent<BoxCollider>();
            if (box != null)
            {
                box.center = Orientation == 0 ? colliderCenter0 : colliderCenter1;
                box.size = Orientation == 0 ? colliderSize0 : colliderSize1;
            }
            Transform bubble = transform.Find("InteractionBubble");
            if (bubble != null)
            {
                Vector3 lp = bubble.localPosition;
                lp.y = Orientation == 0 ? bubbleY0 : bubbleY1;
                bubble.localPosition = lp;
            }
            IsometricSorter sorter = GetComponent<IsometricSorter>();
            if (sorter != null) sorter.UpdateSortOrder();
            return;
        }
        // 直接换预生成精灵，不翻转二维平面
        Sprite sp2 = Resources.Load<Sprite>($"R56/Sprites/{spritePrefix}_v{Variant}_o{Orientation}");
        if (sp2 != null) sr.sprite = sp2;
        sr.flipX = false;
        IsometricSorter sorter56 = GetComponent<IsometricSorter>();
        if (sorter56 != null) sorter56.UpdateSortOrder();
    }
}
