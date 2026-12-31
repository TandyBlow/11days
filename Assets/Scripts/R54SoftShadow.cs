// R54SoftShadow.cs
using UnityEngine;

/// <summary>柔和地面接触阴影：左上光源，阴影向屏幕右下偏移（世界锚定随建筑）。</summary>
public class R54SoftShadow : MonoBehaviour
{
    private const int ShadowOrder = -1003;
    private static Sprite sharedSprite;
    private SpriteRenderer ownerRenderer;

    public static void Attach(BuildingInstance instance, BuildingData data)
    {
        if (instance == null || data == null) return;
        if (data.buildingType == BuildingType.Road || data.buildingType == BuildingType.Farmland) return;
        // 喷泉广场不加地面接触阴影（R12.3 #09）
        if (WatercolorBuildingMap.IsFountain(data.name)) return;
        if (instance.GetComponent<R54SoftShadow>() != null) return;
        SpriteRenderer owner = instance.GetComponent<SpriteRenderer>();
        if (owner == null) return;
        R54SoftShadow shadow = instance.gameObject.AddComponent<R54SoftShadow>();
        shadow.Init(owner, data);
    }

    private void Init(SpriteRenderer owner, BuildingData data)
    {
        ownerRenderer = owner;
        bool tree = data.buildingType == BuildingType.Decoration;
        int vw, vh;
        R114VisualFit.ShadowFootprint(data, out vw, out vh);
        float fp = (vw + vh) * 0.70710678f;
        float width, height, ox, oy, alpha;
        if (tree)
        {
            width = Mathf.Max(1.1f, fp * 0.92f);
            height = width * 0.40f;
            // 左上光源 → 屏幕右下偏移（建筑本地轴与世界轴一致）
            ox = width * 0.08f;
            oy = -height * 0.45f;
            alpha = 0.24f;
        }
        else
        {
            width = fp * 0.98f;
            height = width * 0.40f;
            ox = width * 0.12f;
            oy = -height * 0.42f;
            alpha = 0.20f;
        }

        GameObject go = new GameObject("R54SoftShadow");
        go.transform.SetParent(transform, false);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = GetSprite();
        sr.color = new Color(0.20f, 0.22f, 0.16f, alpha);
        sr.sortingLayerID = owner.sortingLayerID;
        sr.sortingOrder = ShadowOrder;
        float unitW = Mathf.Max(0.001f, sr.sprite.bounds.size.x);
        float unitH = Mathf.Max(0.001f, sr.sprite.bounds.size.y);
        go.transform.localScale = new Vector3(width / unitW, height / unitH, 1f);
        go.transform.localPosition = new Vector3(ox, oy, 0f);
    }

    private void LateUpdate()
    {
        if (ownerRenderer == null) return;
        Transform child = transform.Find("R54SoftShadow");
        if (child == null) return;
        SpriteRenderer sr = child.GetComponent<SpriteRenderer>();
        if (sr != null && sr.sortingOrder != ShadowOrder) sr.sortingOrder = ShadowOrder;
    }

    private static Sprite GetSprite()
    {
        if (sharedSprite != null) return sharedSprite;
        const int w = 128, h = 64;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.DontSave
        };
        Color32[] px = new Color32[w * h];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float dx = (x + 0.5f - w * 0.5f) / (w * 0.5f);
                float dy = (y + 0.5f - h * 0.5f) / (h * 0.5f);
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = 1f - Mathf.SmoothStep(0.15f, 1f, d);
                px[y * w + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255f));
            }
        }
        tex.SetPixels32(px);
        tex.Apply(false, false);
        sharedSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        sharedSprite.hideFlags = HideFlags.DontSave;
        return sharedSprite;
    }
}
