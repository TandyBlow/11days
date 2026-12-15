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
    private bool occluder;
    private bool treeOccluding;
    private float treeBlend;
    private bool lastAppliedTree;
    private bool hasApplied;

    public void SetTreeOccluding(bool on)
    {
        treeOccluding = on;
    }

    private void LateUpdate()
    {
        if (!hasApplied && !treeOccluding) return;
        float target = treeOccluding ? 1f : 0f;
        if (Mathf.Approximately(treeBlend, target)) return;
        treeBlend = Mathf.MoveTowards(treeBlend, target, Time.unscaledDeltaTime / (target > treeBlend ? 0.16f : 0.24f));
        Apply();
    }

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

    public void SetOccluder(bool on)
    {
        if (occluder == on) return;
        occluder = on;
        Apply();
    }

    private void Apply()
    {
        bool strong = hovered || selected || occluder;
        float treeAlpha = Mathf.Lerp(1f, 0.72f, treeBlend);
        float alpha = strong ? FadedAlpha : treeAlpha;
        bool faded = strong || treeBlend > 0.001f;
        hasApplied = true;
        if (sr != null)
        {
            sr.GetPropertyBlock(block);
            block.SetColor(ColorId, faded
                ? new Color(1f, 1f, 1f, alpha)
                : Color.white);
            sr.SetPropertyBlock(block);
        }

        // the 3D visual shares paint materials across buildings, so fade per renderer
        var vis = GetComponent<R41ThreeDVisual>();
        if (vis != null && vis.renderers != null)
        {
            block.SetColor(ColorId, new Color(1f, 1f, 1f, alpha));
            foreach (Renderer r in vis.renderers)
                if (r != null) r.SetPropertyBlock(block);
        }
    }
}
