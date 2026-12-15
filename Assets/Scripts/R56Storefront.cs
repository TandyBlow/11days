// R56Storefront.cs
using UnityEngine;

/// <summary>R56 商铺外观：朝向(0/1) + 外观变体(0..2)，状态编码 state = orientation + 2*variant，写入存档 rotation。</summary>
public class R56Storefront : MonoBehaviour
{
    public string spritePrefix;
    public bool sourceEntranceRight = true;
    public int variantCount = 3;
    private SpriteRenderer sr;

    public int State { get; private set; }
    public int Orientation => State & 1;
    public int Variant => State >> 1;
    public int VariantCount => Mathf.Max(1, variantCount);
    public bool SourceEntranceRight => sourceEntranceRight;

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
        // 直接换预生成精灵，不翻转二维平面
        Sprite sp = Resources.Load<Sprite>($"R56/Sprites/{spritePrefix}_v{Variant}_o{Orientation}");
        if (sp != null) sr.sprite = sp;
        sr.flipX = false;
    }
}
