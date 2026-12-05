// GroundShadow.cs
using UnityEngine;

/// <summary>
/// 建筑接地三件套，解决"建筑贴在草地上像漂浮"的问题：
/// 1. 地表过渡（土/石/草斑，最底层）——让建筑落在自己的地表上，而不是空白草地。
/// 2. 投影（宽而软）——向右下偏移，和左上光照一致。
/// 3. 接触影（窄而硬）——压在地面交界线上，这道暗部决定物体是否"落地"。
/// 贴图全部运行时生成，不依赖美术素材。
/// </summary>
public class GroundShadow : MonoBehaviour
{
    private const int ShadowOrder = -1000;
    private const int PatchOrder = -1002;
    private const int GroundTextureWidth = 256;
    private const int GroundTextureHeight = 128;
    private const int ContactTextureWidth = 256;
    private const int ContactTextureHeight = 64;
    private const int PatchTextureWidth = 256;
    private const int PatchTextureHeight = 128;

    private static Sprite sharedGroundSprite;
    private static Sprite sharedContactSprite;
    private static Sprite sharedPatchSprite;

    private SpriteRenderer ownerRenderer;
    private SpriteRenderer groundRenderer;
    private SpriteRenderer contactRenderer;
    private SpriteRenderer patchRenderer;
    private Sprite lastSprite;

    /// <summary>挂在建筑实例上。道路不投影；农田用土色过渡，不加接触线。</summary>
    public static void Attach(BuildingInstance instance, BuildingType buildingType)
    {
        if (instance == null) return;
        if (instance.GetComponent<GroundShadow>() != null) return;

        var renderer = instance.GetComponent<SpriteRenderer>();
        if (renderer == null) return;

        if (buildingType == BuildingType.Road) return;

        var shadow = instance.gameObject.AddComponent<GroundShadow>();
        shadow.Init(renderer, buildingType, buildingType == BuildingType.Farmland, false);
    }

    /// <summary>街景小道具的简化地影。</summary>
    public static void AttachProp(SpriteRenderer owner)
    {
        if (owner == null || owner.GetComponent<GroundShadow>() != null) return;
        var shadow = owner.gameObject.AddComponent<GroundShadow>();
        shadow.Init(owner, BuildingType.Decoration, true, true);
    }

    private void Init(SpriteRenderer owner, BuildingType type, bool softOnly, bool small)
    {
        ownerRenderer = owner;
        soft = softOnly;
        prop = small;

        if (!prop)
        {
            patchRenderer = CreateChild("GroundPatch", GetSharedPatchSprite(),
                PatchColor(type), PatchOrder);
        }

        groundRenderer = CreateChild("GroundShadow", GetSharedGroundSprite(),
            new Color(0.22f, 0.20f, 0.14f, prop ? 0.28f : soft ? 0.34f : 0.52f), ShadowOrder);

        if (!soft)
        {
            contactRenderer = CreateChild("ContactShadow", GetSharedContactSprite(),
                new Color(0.10f, 0.08f, 0.05f, 0.85f), ShadowOrder + 1);
        }

        RefreshShape();
    }

    private static Color PatchColor(BuildingType type)
    {
        switch (type)
        {
            case BuildingType.Commercial:
                return new Color(0.52f, 0.50f, 0.44f, 0.40f);
            case BuildingType.Farmland:
                return new Color(0.36f, 0.28f, 0.17f, 0.50f);
            case BuildingType.Decoration:
                return new Color(0.33f, 0.38f, 0.22f, 0.34f);
            default:
                return new Color(0.45f, 0.37f, 0.24f, 0.42f);
        }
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
        if (patchRenderer != null && patchRenderer.sortingOrder != PatchOrder)
            patchRenderer.sortingOrder = PatchOrder;
    }

    private void RefreshShape()
    {
        var sprite = ownerRenderer.sprite;
        lastSprite = sprite;
        if (sprite == null) return;

        // prefab 根节点带 0.2 缩放，尺寸和位移都用 sprite 本地尺寸，避免二次缩放。
        float width = sprite.bounds.size.x;
        if (width <= 0.01f) return;

        if (patchRenderer != null)
        {
            // 地表过渡：略宽于基座，压在草地/道路边缘上。
            float patchWidth = width * 1.30f;
            float patchHeight = width * 0.54f;
            Place(patchRenderer, patchWidth, patchHeight, width * 0.02f, -patchHeight * 0.10f);
        }

        // ---- 投影：偏右下，和左上光照一致 ----
        float groundWidth = width * (prop ? 0.62f : 1.16f);
        float groundHeight = groundWidth * (prop ? 0.20f : soft ? 0.30f : 0.46f);
        Place(groundRenderer, groundWidth, groundHeight,
            width * (prop ? 0.06f : 0.12f), -groundHeight * (prop ? 0.18f : 0.30f));

        if (contactRenderer != null)
        {
            // 接触影：窄而硬，中心压在基线上，下半部分露在建筑外。
            float contactWidth = width * 0.96f;
            float contactHeight = width * 0.18f;
            Place(contactRenderer, contactWidth, contactHeight, width * 0.03f, 0f);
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
                float a = 1f - Smooth01(0.50f, 1f, d);

                // 上边（贴图上方=靠近建筑的一侧）实，往下逐渐放开
                float vertical = Mathf.Lerp(1f, 0.60f, Mathf.Clamp01((dy + 1f) * 0.5f));
                a *= vertical;

                pixels[y * GroundTextureWidth + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255f));
            }
        }
        return CreateSprite(texture, pixels, GroundTextureWidth, GroundTextureHeight, ref sharedGroundSprite);
    }

    private static Sprite GetSharedPatchSprite()
    {
        if (sharedPatchSprite != null) return sharedPatchSprite;

        var texture = NewTexture(PatchTextureWidth, PatchTextureHeight);
        var pixels = new Color32[PatchTextureWidth * PatchTextureHeight];
        float halfW = PatchTextureWidth * 0.5f;
        float halfH = PatchTextureHeight * 0.5f;
        for (int y = 0; y < PatchTextureHeight; y++)
        {
            for (int x = 0; x < PatchTextureWidth; x++)
            {
                float dx = (x + 0.5f - halfW) / halfW;
                float dy = (y + 0.5f - halfH) / halfH;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float angle = Mathf.Atan2(dy, dx);

                // 不规则边缘：低频噪声 + 几个花瓣状起伏，避免规则椭圆像贴纸。
                float noise = Mathf.PerlinNoise(dx * 1.7f + 11.3f, dy * 1.7f + 4.7f);
                float lobes = Mathf.Sin(angle * 5f + 1.7f) * 0.05f;
                float edge = 0.68f + lobes + (noise - 0.5f) * 0.20f;
                float a = 1f - Smooth01(edge - 0.14f, edge + 0.12f, d);

                // 土面颗粒：轻微明暗斑驳，给地表一点笔触感。
                float mottle = Mathf.PerlinNoise(dx * 5.1f + 2.1f, dy * 5.1f + 8.4f);
                byte tone = (byte)(196f + mottle * 59f);
                pixels[y * PatchTextureWidth + x] = new Color32(tone, tone, tone, (byte)(Mathf.Clamp01(a) * 255f));
            }
        }
        return CreateSprite(texture, pixels, PatchTextureWidth, PatchTextureHeight, ref sharedPatchSprite);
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

                // 横向：中间一条实带，两端快速收口。
                float horizontal = 1f - Smooth01(0.55f, 1f, Mathf.Abs(dx));

                // 纵向：窄高斯，只在基线附近实，避免变成大片灰雾。
                float dy = (y + 0.5f - halfH) / halfH;
                float vertical = Mathf.Exp(-(dy * dy) / (2f * 0.35f * 0.35f));

                float a = horizontal * vertical;
                pixels[y * ContactTextureWidth + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255f));
            }
        }
        return CreateSprite(texture, pixels, ContactTextureWidth, ContactTextureHeight, ref sharedContactSprite);
    }

    private static float Smooth01(float from, float to, float t)
    {
        float x = Mathf.Clamp01((t - from) / (to - from));
        return x * x * (3f - 2f * x);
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
