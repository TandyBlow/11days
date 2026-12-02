using System.Collections;
using UnityEngine;

/// <summary>面板打开时短暂放大 + 淡入；不改布局。</summary>
public class UiPopIn : MonoBehaviour
{
    [SerializeField] private float duration = 0.18f;
    [SerializeField] private float startScale = 0.96f;

    private CanvasGroup group;
    private Vector3 baseScale;

    private void Awake()
    {
        baseScale = transform.localScale;
        group = GetComponent<CanvasGroup>();
        if (group == null) group = gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
    }

    private void OnEnable()
    {
        if (group == null) return;
        group.alpha = 0f;
        StartCoroutine(Play());
    }

    private IEnumerator Play()
    {
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / duration);
            float s = Mathf.LerpUnclamped(startScale, 1f, k) + Mathf.Sin(k * Mathf.PI) * 0.012f;
            transform.localScale = baseScale * s;
            group.alpha = k;
            yield return null;
        }
        transform.localScale = baseScale;
        group.alpha = 1f;
    }
}
