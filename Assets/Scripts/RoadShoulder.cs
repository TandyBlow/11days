// RoadShoulder.cs
using UnityEngine;

/// <summary>每块路砖下铺 4×4 的 2:1 土肩，相邻路块自然并成一条土床。</summary>
public class RoadShoulder : MonoBehaviour
{
    private static Sprite dirtSprite;

    public static void Attach(BuildingInstance instance)
    {
        if (instance == null || instance.GetComponent<RoadShoulder>() != null) return;
        var road = instance.GetComponent<SpriteRenderer>();
        if (road == null || road.sprite == null) return;

        var go = new GameObject("RoadShoulder");
        go.transform.SetParent(instance.transform, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = GetSprite();
        // 与门前土台同一土色；靠羽化过渡而不是靠重色压出暗边
        sr.color = new Color(0.45f, 0.36f, 0.24f, 0.42f);
        sr.sortingLayerID = road.sortingLayerID;
        // 压在建筑土台/投影（-1002..-1000）下面，避免和建筑补丁叠色
        sr.sortingOrder = -1004;

        // 4×4 格菱形，中心在 2×2 路砖中心（锚点上方 0.707 本地单位）
        const float footprintW = 5.656854f;
        const float footprintH = 2.828427f;
        float unitW = Mathf.Max(0.001f, sr.sprite.bounds.size.x);
        float unitH = Mathf.Max(0.001f, sr.sprite.bounds.size.y);
        go.transform.localScale = new Vector3(footprintW / unitW, footprintH / unitH, 1f);
        go.transform.localPosition = new Vector3(0f, 0.7071068f, 0f);
    }

    private static Sprite GetSprite()
    {
        if (dirtSprite != null) return dirtSprite;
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
                // 纹理已 2:1，正方形菱形拉伸后正好是 4×4 格足迹
                float d = Mathf.Abs(dx) + Mathf.Abs(dy);
                float noise = Mathf.PerlinNoise(dx * 2.3f + 7.1f, dy * 2.3f + 3.7f);
                float edge = 1f + (noise - 0.5f) * 0.10f;
                float k = Mathf.Clamp01((d - (edge - 0.26f)) / 0.30f);
                float a = 1f - k * k * (3f - 2f * k);
                float mott = 0.75f + Mathf.PerlinNoise(dx * 6f + 1.3f, dy * 6f + 9.2f) * 0.25f;
                byte tone = (byte)(200f * mott);
                pixels[y * w + x] = new Color32(tone, tone, tone, (byte)(Mathf.Clamp01(a) * 255f));
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply(false, false);
        dirtSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0,
            SpriteMeshType.FullRect);
        dirtSprite.hideFlags = HideFlags.DontSave;
        return dirtSprite;
    }
}
