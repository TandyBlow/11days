// HorizontalWheelScroll.cs
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>鼠标滚轮横向滚动建造列表；相机缩放在指针悬停 UI 时已被屏蔽。</summary>
public class HorizontalWheelScroll : MonoBehaviour, IScrollHandler
{
    [SerializeField] private float sensitivity = 0.09f;
    private ScrollRect scroll;

    private void Awake()
    {
        scroll = GetComponent<ScrollRect>();
    }

    public void OnScroll(PointerEventData eventData)
    {
        if (scroll == null || !scroll.horizontal) return;
        scroll.horizontalNormalizedPosition = Mathf.Clamp01(
            scroll.horizontalNormalizedPosition - eventData.scrollDelta.y * sensitivity);
    }
}
