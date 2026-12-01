// MenuSpriteFactory.cs
using UnityEngine;

/// <summary>
/// 主菜单用的程序化贴图。项目没有 UI 面板素材，与其拿建造菜单的木牌图标凑，
/// 不如在运行时生成干净的圆角矩形和柔光点。
/// </summary>
public static class MenuSpriteFactory
{
    /// 圆角矩形：中间半透明、边缘更实，做成九宫格后可以任意拉伸。
    public static Sprite CreateRoundedRect(int radius, int borderThickness, float fillAlpha, float borderAlpha)
    {
        int size = radius * 2 + 4;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.DontSave
        };

        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float distance = RoundedRectSignedDistance(x + 0.5f, y + 0.5f, size, radius);

                // 外边缘抗锯齿
                float coverage = Mathf.Clamp01(0.5f - distance);
                // 距离边缘多近算边框
                bool isBorder = distance > -borderThickness;
                float alpha = coverage * (isBorder ? borderAlpha : fillAlpha);

                pixels[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha));
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply(false, false);

        var border = new Vector4(radius, radius, radius, radius);
        return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
            SpriteMeshType.FullRect, border);
    }

    /// 柔和光点，用来做漂浮的光尘
    public static Sprite CreateSoftDot(int size)
    {
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.DontSave
        };

        var pixels = new Color32[size * size];
        float half = size * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f - half) / half;
                float dy = (y + 0.5f - half) / half;
                float distance = Mathf.Sqrt(dx * dx + dy * dy);

                float alpha = Mathf.Clamp01(1f - distance);
                alpha *= alpha; // 中心更亮，边缘快速衰减
                pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply(false, false);
        return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    /// 竖直渐变，用来在按钮区域压一层暗色保证可读性
    public static Sprite CreateVerticalGradient(int height, float topAlpha, float bottomAlpha)
    {
        var texture = new Texture2D(1, height, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.DontSave
        };

        var pixels = new Color32[height];
        for (int y = 0; y < height; y++)
        {
            float t = y / Mathf.Max(1f, height - 1f);
            pixels[y] = new Color(1f, 1f, 1f, Mathf.Lerp(bottomAlpha, topAlpha, t));
        }

        texture.SetPixels32(pixels);
        texture.Apply(false, false);
        return Sprite.Create(texture, new Rect(0, 0, 1, height), new Vector2(0.5f, 0.5f), 100f);
    }

    /// 横向光束 / 波纹条：上下边缘柔化，适合横向拉伸后当水面波光
    public static Sprite CreateSoftBand(int height)
    {
        var texture = new Texture2D(1, height, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.DontSave
        };

        var pixels = new Color32[height];
        for (int y = 0; y < height; y++)
        {
            float centered = Mathf.Abs((y + 0.5f) / height - 0.5f) * 2f;
            float alpha = Mathf.Pow(Mathf.Clamp01(1f - centered), 2f);
            pixels[y] = new Color(1f, 1f, 1f, alpha);
        }

        texture.SetPixels32(pixels);
        texture.Apply(false, false);
        return Sprite.Create(texture, new Rect(0, 0, 1, height), new Vector2(0.5f, 0.5f), 100f);
    }

    private static float RoundedRectSignedDistance(float x, float y, int size, int radius)
    {
        float half = size * 0.5f;
        float inner = half - radius;

        float qx = Mathf.Abs(x - half) - inner;
        float qy = Mathf.Abs(y - half) - inner;

        float outsideX = Mathf.Max(qx, 0f);
        float outsideY = Mathf.Max(qy, 0f);
        float outside = Mathf.Sqrt(outsideX * outsideX + outsideY * outsideY);
        float inside = Mathf.Min(Mathf.Max(qx, qy), 0f);

        return outside + inside - radius;
    }
}
