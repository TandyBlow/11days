using UnityEngine;

/// 悬停/拆除选中淡出；只改 MPB 的 _Color.a。
public class BuildingFade : MonoBehaviour
{
    private const float FadedAlpha = 0.62f;
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    private SpriteRenderer sr;
    private MaterialPropertyBlock block;
    private bool hovered;
    private bool selected;

    private void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        block = new MaterialPropertyBlock();
    }

    public void SetHovered(bool on)
    {
        if (hovered == on) return;
        hovered = on;
        Apply();
    }

    public void SetSelected(bool on)
    {
        if (selected == on) return;
        selected = on;
        Apply();
    }

    private void Apply()
    {
        if (sr == null) return;
        sr.GetPropertyBlock(block);
        block.SetColor(ColorId, hovered || selected
            ? new Color(1f, 1f, 1f, FadedAlpha)
            : Color.white);
        sr.SetPropertyBlock(block);
    }
}
