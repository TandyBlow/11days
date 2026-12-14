// WaterlineButton.cs
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class WaterlineButton : MonoBehaviour,
    IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler,
    ISelectHandler, IDeselectHandler
{
    public Button Button { get; private set; }
    public RectTransform Rect { get; private set; }

    private TextMeshProUGUI label;
    private RectTransform textRect;
    private RectTransform bubbleRect;
    private Image bubbleImage;
    private Image ringImage;
    private Material bubbleMaterial;
    private CanvasGroup group;
    private readonly Image[] drops = new Image[6];

    private Vector2 textHome;
    private Vector2 bubbleHome;
    private Color normalColor = new Color(0.90f, 0.97f, 1f, 0.92f);
    private Color hoverColor = new Color(0.99f, 1f, 1f, 1f);
    private Color disabledColor = new Color(0.66f, 0.80f, 0.92f, 0.38f);

    private float grow;
    private float growVelocity;
    private float burst;
    private float burstTimer = -1f;
    private float dropTimer = -1f;
    private bool dropBurst;
    private bool hovered;
    private bool selected;
    private bool disabled;
    private bool blocked;
    private float entranceDelay;
    private float entranceTimer;
    private float labelWidth;
    private float phase;
    private bool compact;
    private bool emphasized;

    public void Initialize(Button button, TextMeshProUGUI text, Image bubble, RectTransform bubbleRt,
        Material material, Image ring, Sprite dotSprite, float phaseSeed, bool isCompact)
    {
        Button = button;
        Rect = (RectTransform)transform;
        label = text;
        textRect = text.rectTransform;
        bubbleImage = bubble;
        bubbleRect = bubbleRt;
        bubbleMaterial = material;
        ringImage = ring;
        phase = phaseSeed;
        compact = isCompact;
        textHome = textRect.anchoredPosition;
        bubbleHome = bubbleRect.anchoredPosition;
        group = gameObject.GetComponent<CanvasGroup>();
        if (group == null) group = gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;

        label.ForceMeshUpdate();
        labelWidth = label.preferredWidth;
        bubbleMaterial.SetFloat("_Seed", phaseSeed);
        bubbleImage.raycastTarget = false;
        if (ringImage != null)
        {
            ringImage.raycastTarget = false;
            var c = ringImage.color;
            c.a = 0f;
            ringImage.color = c;
        }

        for (int i = 0; i < drops.Length; i++)
        {
            var go = new GameObject("Drop" + i, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(bubbleRect.parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(compact ? 7f : 10f, compact ? 7f : 10f);
            var img = go.GetComponent<Image>();
            img.sprite = dotSprite;
            img.raycastTarget = false;
            var col = new Color(0.85f, 0.97f, 1f, 0f);
            img.color = col;
            drops[i] = img;
        }
    }

    public void SetLabel(string value)
    {
        if (label == null) return;
        label.text = value;
        label.ForceMeshUpdate();
        labelWidth = label.preferredWidth;
    }

    public void SetDisabled(bool value)
    {
        disabled = value;
        if (Button != null) Button.interactable = !value;
        if (value) Recolor();
    }

    public void SetEmphasized(bool value)
    {
        emphasized = value;
    }

    public void SetBlocked(bool value)
    {
        blocked = value;
        if (value && EventSystem.current != null && EventSystem.current.currentSelectedGameObject == gameObject)
            EventSystem.current.SetSelectedGameObject(null);
    }

    public void BeginEntrance(float delay)
    {
        entranceDelay = delay;
        entranceTimer = 0f;
    }

    public void PlayBurst()
    {
        burstTimer = 0f;
    }

    public void SimulateEnter() { OnPointerEnter(null); }
    public void SimulateExit() { OnPointerExit(null); }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        float t = Time.unscaledTime;

        if (entranceTimer >= 0f)
        {
            entranceTimer += dt;
            float e = Mathf.Clamp01((entranceTimer - entranceDelay) / 0.45f);
            group.alpha = e;
            if (e >= 1f) entranceTimer = -1f;
        }
        else
        {
            group.alpha = 1f;
        }

        bool active = !disabled && !blocked && (hovered || selected);
        float target = active ? 1f : 0f;
        grow = Mathf.SmoothDamp(grow, target, ref growVelocity, 0.13f, Mathf.Infinity, dt);

        if (burstTimer >= 0f)
        {
            burstTimer += dt;
            burst = Mathf.Clamp01(burstTimer / 0.45f);
            if (burstTimer >= 0.45f) burstTimer = -1f;
        }
        else
        {
            burst = 0f;
        }

        float bubbleW = labelWidth + (compact ? 96f : 170f);
        float bubbleH = compact ? 70f : 108f;
        bubbleRect.sizeDelta = new Vector2(bubbleW, bubbleH);
        if (bubbleMaterial != null)
        {
            bubbleMaterial.SetFloat("_Grow", grow);
            bubbleMaterial.SetFloat("_Burst", burst);
            bubbleMaterial.SetFloat("_Aspect", bubbleW / bubbleH);
        }
        bubbleRect.anchoredPosition = bubbleHome + new Vector2(0f, (1f - grow) * (compact ? 6f : 12f));

        float amp = compact ? 3.5f : 5f;
        float floatY = Mathf.Sin(t * 0.55f + phase) * amp;
        float rise = entranceTimer >= 0f ? -18f * (1f - group.alpha) : 0f;
        textRect.anchoredPosition = textHome + new Vector2(0f, floatY + rise);

        if (ringImage != null)
        {
            if (burst > 0f)
            {
                float s = Mathf.Lerp(0.45f, 2.1f, burst);
                ringImage.rectTransform.localScale = new Vector3(s, s, 1f);
                var c = ringImage.color;
                c.a = (1f - burst) * 0.55f;
                ringImage.color = c;
            }
            else
            {
                var c = ringImage.color;
                c.a = 0f;
                ringImage.color = c;
            }
        }

        if (dropTimer >= 0f)
        {
            dropTimer += dt;
            float d = Mathf.Clamp01(dropTimer / 0.62f);
            for (int i = 0; i < drops.Length; i++)
            {
                float a = (i / (float)drops.Length) * Mathf.PI * 2f + phase + 0.6f;
                float dist = (dropBurst ? 72f : 30f) * d;
                float up = (dropBurst ? 22f : 52f) * d;
                drops[i].rectTransform.anchoredPosition =
                    new Vector2(Mathf.Cos(a) * dist, Mathf.Sin(a) * dist * 0.55f + up);
                var c = drops[i].color;
                c.a = (1f - d) * (dropBurst ? 0.55f : 0.38f);
                drops[i].color = c;
                float s = (compact ? 0.8f : 1f) * (1f + d * 0.6f);
                drops[i].rectTransform.localScale = new Vector3(s, s, 1f);
            }
            if (dropTimer >= 0.62f) dropTimer = -1f;
        }

        Recolor();
    }

    private void Recolor()
    {
        if (label == null) return;
        if (disabled)
        {
            label.color = disabledColor;
            return;
        }
        Color baseColor = Color.Lerp(normalColor, hoverColor, grow);
        if (emphasized && grow < 0.5f)
        {
            float pulse = 0.12f + 0.08f * Mathf.Sin(Time.unscaledTime * 1.25f + phase);
            baseColor = Color.Lerp(baseColor, Color.white, pulse);
        }
        label.color = baseColor;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (disabled || blocked || Button == null || !Button.IsInteractable()) return;
        hovered = true;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (hovered) dropTimer = dropBurst ? dropTimer : 0.0001f;
        hovered = false;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (disabled || blocked) return;
        grow = Mathf.Min(grow, 0.92f);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (disabled || blocked) return;
    }

    public void OnSelect(BaseEventData eventData)
    {
        if (disabled || blocked) return;
        selected = true;
        if (!hovered) AudioManager.PlaySfx("ui_hover", 0.35f);
    }

    public void OnDeselect(BaseEventData eventData)
    {
        if (selected) dropTimer = 0.0001f;
        selected = false;
    }

    private void OnDisable()
    {
        hovered = false;
        selected = false;
        grow = 0f;
        group.alpha = 0f;
    }
}
