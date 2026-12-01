// UiSound.cs
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>挂在所有 Button 上（AudioManager 自动添加），统一悬停/点击音。</summary>
public class UiSound : MonoBehaviour, IPointerEnterHandler, IPointerClickHandler
{
    private Selectable selectable;

    private void Awake()
    {
        selectable = GetComponent<Selectable>();
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (selectable != null && !selectable.IsInteractable()) return;
        AudioManager.PlaySfx("ui_hover", 0.45f);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (selectable != null && !selectable.IsInteractable()) return;
        AudioManager.PlaySfx("ui_click", 0.8f, Random.Range(0.97f, 1.03f));
    }
}
