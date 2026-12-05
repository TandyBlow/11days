// TowerRoleAura.cs
using UnityEngine;

/// <summary>第十日防御角色的地面光环：减速/护盾/强化/净化一眼可辨。</summary>
public class TowerRoleAura : MonoBehaviour
{
    private static Sprite ringSprite;

    private SpriteRenderer ring;
    private Color baseColor;
    private float pulseHz;
    private float phase;
    private Vector3 baseScale;

    /// <summary>结局运镜里不再显示战斗光环。</summary>
    public void SetVisible(bool visible)
    {
        if (ring != null) ring.enabled = visible;
    }

    public static void Attach(GameObject host, TowerRole role, float range)
    {
        switch (role)
        {
            case TowerRole.Slow:
                AttachRing(host, range, new Color(0.35f, 0.9f, 1f, 0.24f), 0.5f);
                break;
            case TowerRole.Protect:
                AttachRing(host, range, new Color(0.45f, 0.7f, 1f, 0.24f), 0.35f);
                break;
            case TowerRole.Support:
                AttachRing(host, range, new Color(1f, 0.82f, 0.4f, 0.24f), 0.35f);
                break;
        }
    }

    public static void AttachRing(GameObject host, float range, Color color, float pulseHz)
    {
        if (host == null || host.GetComponent<TowerRoleAura>() != null) return;
        var sr = host.GetComponent<SpriteRenderer>();
        if (sr == null || sr.sprite == null) return;

        var aura = host.AddComponent<TowerRoleAura>();
        aura.Init(sr, range, color, pulseHz);
    }

    private void Init(SpriteRenderer owner, float range, Color color, float pulse)
    {
        baseColor = color;
        pulseHz = pulse;
        phase = Random.Range(0f, Mathf.PI * 2f);

        if (ringSprite == null) ringSprite = CreateRingSprite();
        var go = new GameObject("RoleAura");
        go.transform.SetParent(transform, false);
        ring = go.AddComponent<SpriteRenderer>();
        ring.sprite = ringSprite;
        ring.color = color;
        ring.sortingLayerID = owner.sortingLayerID;
        // 地面光环要压过道路和建筑才能被看见；半透明，不至于糊住单位
        ring.sortingOrder = 25000;

        float scale = Mathf.Max(0.001f, transform.lossyScale.x);
        float unit = Mathf.Max(0.001f, ringSprite.bounds.size.x);
        float diameter = range * 2f;
        float s = diameter / (unit * scale);
        baseScale = new Vector3(s, s, 1f);
        go.transform.localScale = baseScale;

        // 光环中心放在足迹菱形中心，而不是贴图锚点。
        float centerY = 0f;
        var instance = GetComponent<BuildingInstance>();
        if (instance != null && instance.GetBuildingData() != null)
        {
            BuildingData data = instance.GetBuildingData();
            centerY = (data.width + data.height) * 0.035355f / scale;
        }
        else
        {
            centerY = owner.sprite.bounds.size.x * 0.25f;
        }
        go.transform.localPosition = new Vector3(0f, centerY, 0f);
    }

    private void Update()
    {
        if (ring == null) return;
        float wave = 0.5f + 0.5f * Mathf.Sin(Time.time * pulseHz * Mathf.PI * 2f + phase);
        ring.color = new Color(baseColor.r, baseColor.g, baseColor.b, baseColor.a * (0.7f + 0.3f * wave));
        ring.transform.localScale = baseScale * (1f + 0.015f * wave);
    }

    private static Sprite CreateRingSprite()
    {
        const int w = 256, h = 128;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.DontSave
        };
        var pixels = new Color32[w * h];
        float halfW = w * 0.5f, halfH = h * 0.5f;
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float dx = (x + 0.5f - halfW) / halfW;
                float dy = (y + 0.5f - halfH) / halfH;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float band = Mathf.Abs(d - 0.86f);
                float x01 = Mathf.Clamp01((band - 0.02f) / 0.10f);
                float a = 1f - x01 * x01 * (3f - 2f * x01);
                pixels[y * w + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply(false, false);
        var sprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        sprite.hideFlags = HideFlags.DontSave;
        return sprite;
    }
}
