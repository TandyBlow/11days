// GroundShadow.cs
using UnityEngine;

/// <summary>
/// 给建筑脚下加两层影子，解决"建筑贴在草地上像漂浮"的问题：
///
/// 1. 地影（宽而软，画在建筑后面）——让建筑周围那片草地暗下去，
///    相当于环境遮蔽，影子会从建筑两侧和底部露出来。
/// 2. 接触影（窄而实，画在建筑前面）——横跨建筑和地面的交界线，
///    这是最关键的一层：物体和地面真正相接的地方必须有一道明显的暗部，
///    否则不管地影多大多黑，看起来都像悬空的贴纸。
///
/// 两张贴图都是运行时生成的渐变，不依赖任何美术素材。
/// </summary>
public class GroundShadow : MonoBehaviour
{
    private const int ShadowOrder = -1000;
    private const int GroundTextureWidth = 256;
    private const int GroundTextureHeight = 128;
    private const int ContactTextureWidth = 256;
    private const int ContactTextureHeight = 64;

    private static Sprite sharedGroundSprite;
    private static Sprite sharedContactSprite;

    private SpriteRenderer ownerRenderer;
    private SpriteRenderer groundRenderer;
    private SpriteRenderer contactRenderer;
    private Sprite lastSprite;

    /// <summary>挂在建筑实例上。道路不投影；农田只留一层薄地影。</summary>
    public static void Attach(BuildingInstance instance, BuildingType buildingType)
    {
        if (instance == null) return;
        if (instance.GetComponent<GroundShadow>() != null) return;

        var renderer = instance.GetComponent<SpriteRenderer>();
        if (renderer == null) return;

        if (buildingType == BuildingType.Road) return;

        var shadow = instance.gameObject.AddComponent<GroundShadow>();
        shadow.Init(renderer, buildingType == BuildingType.Farmland, false);
    }

    /// <summary>街景小道具的简化地影。</summary>
    public static void AttachProp(SpriteRenderer owner)
    {
        if (owner == null || owner.GetComponent<GroundShadow>() != null) return;
        var shadow = owner.gameObject.AddComponent<GroundShadow>();
        shadow.Init(owner, true, true);
    }

    private void Init(SpriteRenderer owner, bool softOnly, bool small)
    {
        ownerRenderer = owner;
        soft = softOnly;
        prop = small;

        groundRenderer = CreateChild("GroundShadow", GetSharedGroundSprite(),
            new Color(0.20f, 0.24f, 0.15f, prop ? 0.30f : soft ? 0.38f : 0.58f), ShadowOrder);

        if (!soft)
        {
            contactRenderer = CreateChild("ContactShadow", GetSharedContactSprite(),
                new Color(0.13f, 0.14f, 0.09f, 0.68f), ShadowOrder + 1);
        }

        RefreshShape();
    }

    private bool soft;
    private bool prop;

    private SpriteRenderer CreateChild(string childName, Sprite sprite, Color color, int sortingOrder)
    {
        var go = new GameObject(childName);
        go.transform.SetParent(transform, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = color;
        sr.sortingLayerID = ownerRenderer.sortingLayerID;
        sr.sortingOrder = sortingOrder;
        return sr;
    }

    private void LateUpdate()
    {
        if (ownerRenderer == null || groundRenderer == null) return;

        if (ownerRenderer.sprite != lastSprite) RefreshShape();

        if (groundRenderer.sortingOrder != ShadowOrder) groundRenderer.sortingOrder = ShadowOrder;
        if (contactRenderer != null && contactRenderer.sortingOrder != ShadowOrder + 1)
            contactRenderer.sortingOrder = ShadowOrder + 1;
    }

    private void RefreshShape()
    {
        var sprite = ownerRenderer.sprite;
        lastSprite = sprite;
        if (sprite == null) return;

        // 这些建筑 prefab 的根节点带 0.2 的缩放，所以尺寸和位移都要用 sprite 的本地尺寸，
        // 不能拿渲染器的世界 bounds 再除一次，否则影子会小到几乎看不见。
        float width = sprite.bounds.size.x;
        if (width <= 0.01f) return;

        // ---- 地影：比建筑宽一圈，向下、向右偏，和左上光照一致 ----
        float groundWidth = width * (prop ? 0.62f : 1.12f);
        float groundHeight = groundWidth * (prop ? 0.20f : soft ? 0.28f : 0.42f);
        Place(groundRenderer, groundWidth, groundHeight,
            width * (prop ? 0.06f : soft ? 0.08f : 0.10f), -groundHeight * (prop ? 0.18f : 0.26f));

        if (contactRenderer != null)
        {
            // ---- 接触影：横向几乎等于建筑宽度，纵向很薄，压在基线上 ----
            float contactWidth = width * 1.02f;
            float contactHeight = width * 0.20f;
            Place(contactRenderer, contactWidth, contactHeight, width * 0.04f, 0f);
        }
    }

    private void Place(SpriteRenderer sr, float targetWidth, float targetHeight, float offsetX, float offsetY)
    {
        // 贴图不是正方形，横竖要分别用各自的原始尺寸换算，
        // 否则纵向会被压扁——影子会变成一条贴地细缝，反而更显悬浮。
        float unitW = sr.sprite.bounds.size.x;
        float unitH = sr.sprite.bounds.size.y;
        if (unitW <= 0.001f || unitH <= 0.001f) return;

        var t = sr.transform;
        t.localPosition = new Vector3(offsetX, offsetY, 0f);
        t.localScale = new Vector3(targetWidth / unitW, targetHeight / unitH, 1f);
    }

    private static Sprite GetSharedGroundSprite()
    {
        if (sharedGroundSprite != null) return sharedGroundSprite;

        var texture = NewTexture(GroundTextureWidth, GroundTextureHeight);
        var pixels = new Color32[GroundTextureWidth * GroundTextureHeight];
        float halfW = GroundTextureWidth * 0.5f;
        float halfH = GroundTextureHeight * 0.5f;
        for (int y = 0; y < GroundTextureHeight; y++)
        {
            for (int x = 0; x < GroundTextureWidth; x++)
            {
                float dx = (x + 0.5f - halfW) / halfW;
                float dy = (y + 0.5f - halfH) / halfH;
                float d = Mathf.Sqrt(dx * dx + dy * dy);

                // 内圈保持实、只在外圈柔和淡出
                float a = 1f - Mathf.SmoothStep(0.50f, 1f, d);

                // 上边（贴图上方=靠近建筑的一侧）实，往下逐渐放开
                float vertical = Mathf.Lerp(1f, 0.60f, Mathf.Clamp01((dy + 1f) * 0.5f));
                a *= vertical;

                pixels[y * GroundTextureWidth + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255f));
            }
        }
        return CreateSprite(texture, pixels, GroundTextureWidth, GroundTextureHeight, ref sharedGroundSprite);
    }

    private static Sprite GetSharedContactSprite()
    {
        if (sharedContactSprite != null) return sharedContactSprite;

        var texture = NewTexture(ContactTextureWidth, ContactTextureHeight);
        var pixels = new Color32[ContactTextureWidth * ContactTextureHeight];
        float halfW = ContactTextureWidth * 0.5f;
        float halfH = ContactTextureHeight * 0.5f;
        for (int y = 0; y < ContactTextureHeight; y++)
        {
            for (int x = 0; x < ContactTextureWidth; x++)
            {
                float dx = (x + 0.5f - halfW) / halfW;

                // 横向：中间实、两头圆滑收口（用四次方让它更快收到两侧）
                float horizontal = Mathf.Clamp01(1f - dx * dx);
                horizontal = horizontal * horizontal;

                // 纵向：中线最实，向上下两侧一起淡出，避免出现一条生硬的横线
                float dy = (y + 0.5f - halfH) / halfH;
                float vertical = Mathf.Clamp01(1f - dy * dy);
                vertical = vertical * vertical;

                float a = horizontal * vertical;
                pixels[y * ContactTextureWidth + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255f));
            }
        }
        return CreateSprite(texture, pixels, ContactTextureWidth, ContactTextureHeight, ref sharedContactSprite);
    }

    private static Texture2D NewTexture(int w, int h)
    {
        return new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.DontSave
        };
    }

    private static Sprite CreateSprite(Texture2D texture, Color32[] pixels, int w, int h, ref Sprite cache)
    {
        texture.SetPixels32(pixels);
        texture.Apply(false, false);
        cache = Sprite.Create(texture, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        cache.hideFlags = HideFlags.DontSave;
        return cache;
    }
}
