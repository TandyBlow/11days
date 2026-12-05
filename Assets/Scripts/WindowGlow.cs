// WindowGlow.cs
using UnityEngine;

/// 商铺窗口的暖光，缓慢呼吸，给夜晚/街景一点生活感。
public class WindowGlow : MonoBehaviour
{
    // DayLighting 按当天进度调总强度；没有时保持原亮度
    public static float GlobalStrength = 1f;

    private SpriteRenderer sr;
    private float baseAlpha;

    private void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        if (sr != null) baseAlpha = sr.color.a;
    }

    private void Update()
    {
        if (sr == null) return;
        Color c = sr.color;
        c.a = baseAlpha * GlobalStrength
            * (0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 2.1f + transform.position.x * 3f));
        sr.color = c;
    }
}
