// MenuButtonFeedback.cs
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 主菜单按钮的悬停/按下反馈。Button 自带的 ColorTint 只能整块变色，
/// 这里额外做一点缩放，点击手感会更明确。
/// </summary>
[RequireComponent(typeof(Image))]
public class MenuButtonFeedback : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
{
    [SerializeField] private float hoverScale = 1.06f;
    [SerializeField] private float pressScale = 0.97f;
    [SerializeField] private float smoothTime = 0.09f;
    [SerializeField] private Color normalColor = new Color(1f, 1f, 1f, 0.9f);
    [SerializeField] private Color highlightColor = Color.white;

    private RectTransform rect;
    private Image image;
    private Selectable selectable;
    private Vector3 baseScale = Vector3.one;
    private float scaleAmount = 1f;
    private float scaleVelocity;
    private float tintAmount;
    private float targetScale = 1f;
    private float targetTint;

    public void Initialize(float hover, float press, Color normal, Color highlight)
    {
        hoverScale = hover;
        pressScale = press;
        normalColor = normal;
        highlightColor = highlight;
    }

    private void Awake()
    {
        rect = (RectTransform)transform;
        image = GetComponent<Image>();
        selectable = GetComponent<Selectable>();
        baseScale = rect.localScale;
    }

    private void OnDisable()
    {
        if (rect != null) rect.localScale = baseScale;
        scaleAmount = 1f;
        targetScale = 1f;
        scaleVelocity = 0f;
        tintAmount = 0f;
        targetTint = 0f;
        if (image != null) image.color = normalColor;
    }

    private void Update()
    {
        if (rect == null) return;

        // 不可点击时保持禁用配色，不吃悬停/按下反馈
        if (selectable != null && !selectable.IsInteractable())
        {
            targetScale = 1f;
            targetTint = 0f;
            scaleAmount = Mathf.SmoothDamp(scaleAmount, 1f, ref scaleVelocity, smoothTime);
            rect.localScale = baseScale * scaleAmount;
            return;
        }

        scaleAmount = Mathf.SmoothDamp(scaleAmount, targetScale, ref scaleVelocity, smoothTime);
        rect.localScale = baseScale * scaleAmount;

        if (image == null) return;

        tintAmount = Mathf.MoveTowards(tintAmount, targetTint, Time.unscaledDeltaTime * 5f);
        image.color = Color.Lerp(normalColor, highlightColor, tintAmount);
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (selectable != null && !selectable.IsInteractable()) return;
        if (image != null && !image.raycastTarget) return;
        targetScale = hoverScale;
        targetTint = 1f;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        targetScale = 1f;
        targetTint = 0f;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (selectable != null && !selectable.IsInteractable()) return;
        targetScale = pressScale;
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (selectable != null && !selectable.IsInteractable()) return;
        targetScale = hoverScale;
    }
}
