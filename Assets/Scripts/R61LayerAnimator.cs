// R61LayerAnimator.cs
using UnityEngine;

/// <summary>R61 分层动画接口占位：18 晾衣绳 / 20 秋千 / 30 风车 / 32 锦鲤池，当前静态。</summary>
public class R61LayerAnimator : MonoBehaviour
{
    public string layerPrefix;
    public float speed = 1f;
    public float amplitude = 0f;   // 0=静态；后续只改子层 Transform
    public bool Animated => amplitude > 0f && enabled;

    public void OnVisualChanged() { }

    public void Advance(float time)
    {
        if (!Animated) return;
    }
}
