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
    public int SlotIndex { get; private set; }
    public bool BubbleVisible => bubbleMaterial != null && (grow > 0.01f || burst > 0.001f);
    public bool Engaged => !disabled && ((!blocked && (hovered || selected)) || enterHold);

    private WaterlineAudio audio;
    private TextMeshProUGUI label;
    private RectTransform textRect;
    private RectTransform bubbleRect;
    private Image bubbleImage;
    private Image ringImage;
    private Material bubbleMaterial;
    private CanvasGroup group;
    private readonly Image[] drops = new Image[6];
    private readonly Image[] rises = new Image[6];

    private Vector2 textHome;
    private Vector2 bubbleHome;
    private Color normalColor = new Color(0.90f, 0.97f, 1f, 0.94f);
    private Color hoverColor = new Color(0.99f, 1f, 1f, 1f);
    private Color disabledColor = new Color(0.66f, 0.80f, 0.92f, 0.38f);

    private float grow;
    private float growVelocity;
    private float burst;
    private float burstTimer = -1f;
    private float dropTimer = -1f;
    private bool dropBurst;
    private float riseTimer = -1f;
    private bool hovered;
    private bool selected;
    private bool disabled;
    private bool blocked;
    private bool enterHold;
    private float entranceDelay;
    private float entranceTimer;
    private float labelWidth;
    private float phase;
    private bool compact;
    private bool emphasized;
    private float padX;
    private Vector3[][] baseVerts;
    private bool vertsDirty = true;

    public void Initialize(Button button, TextMeshProUGUI text, Image bubble, RectTransform bubbleRt,
        Material material, Image ring, Sprite dotSprite, Sprite bubbleSprite, float phaseSeed, bool isCompact,
        WaterlineAudio wlAudio, int slotIndex)
    {
        Button = button;
        Rect = (RectTransform)transform;
        audio = wlAudio;
        SlotIndex = slotIndex;
        label = text;
        textRect = text.rectTransform;
        bubbleImage = bubble;
        bubbleRect = bubbleRt;
        bubbleMaterial = material;
        ringImage = ring;
        phase = phaseSeed;
        compact = isCompact;
        padX = compact ? 60f : 90f;
        textHome = textRect.anchoredPosition;
        bubbleHome = bubbleRect.anchoredPosition;
        group = gameObject.GetComponent<CanvasGroup>();
        if (group == null) group = gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;

        label.ForceMeshUpdate();
        labelWidth = label.preferredWidth;
        bubbleMaterial.SetFloat("_Seed", phaseSeed);
        bubbleMaterial.SetFloat("_Fill", compact ? 0.035f : 0.05f);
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
            drops[i] = MakeBubble(dotSprite, compact ? 7f : 10f, "Drop" + i, 0f);
            rises[i] = MakeBubble(bubbleSprite, compact ? 11f : 16f, "Rise" + i, 0f);
        }
    }

    private Image MakeBubble(Sprite sprite, float size, string name, float alpha)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(bubbleRect.parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(size, size);
        var img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.raycastTarget = false;
        img.color = new Color(0.86f, 0.97f, 1f, alpha);
        return img;
    }

    public void SetLabel(string value)
    {
        if (label == null) return;
        label.text = value;
        label.ForceMeshUpdate();
        labelWidth = label.preferredWidth;
        vertsDirty = true;
    }

    public void SetDisabled(bool value)
    {
        if (value && !disabled)
        {
            hovered = false;
            selected = false;
            audio?.Blur(this, "disabled");
        }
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
        if (value)
        {
            bool wasEngaged = hovered || selected || enterHold;
            hovered = false;
            selected = false;
            if (wasEngaged) audio?.Blur(this, "panel");
            if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == gameObject)
                EventSystem.current.SetSelectedGameObject(null);
        }
    }

    public void HoldForEnter()
    {
        enterHold = true;
        grow = Mathf.Max(grow, 0.92f);
    }

    public void ClearEnterHold()
    {
        enterHold = false;
    }

    public void BeginEntrance(float delay)
    {
        entranceDelay = delay;
        entranceTimer = 0f;
    }

    public void PlayBurst()
    {
        burstTimer = 0f;
        dropTimer = 0.0001f;
        dropBurst = true;
    }

    public void SimulateEnter() { OnPointerEnter(null); }
    public void SimulateExit() { OnPointerExit(null); }
    public void SimulateSelect(bool on) { if (on) OnSelect(null); else OnDeselect(null); }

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

        float target = Engaged ? 1f : 0f;
        grow = Mathf.SmoothDamp(grow, target, ref growVelocity, 0.085f, Mathf.Infinity, dt);

        if (burstTimer >= 0f)
        {
            burstTimer += dt;
            burst = Mathf.Clamp01(burstTimer / 0.55f);
            if (burstTimer >= 0.55f) burstTimer = -1f;
        }
        else
        {
            burst = 0f;
        }

        float bubbleW = labelWidth + padX * 2f;
        float bubbleH = compact ? 70f : 112f;
        bubbleRect.sizeDelta = new Vector2(bubbleW, bubbleH);
        if (bubbleMaterial != null)
        {
            bubbleMaterial.SetFloat("_Grow", grow);
            bubbleMaterial.SetFloat("_Burst", burst);
            bubbleMaterial.SetFloat("_Aspect", bubbleW / bubbleH);
        }

        // 整行平行浮动：同一波形同一相位；气泡随字，热区（按钮 Rect）固定
        float floatY = Mathf.Sin(t * 0.55f + 0.9f) * 4.0f;
        float floatX = Mathf.Sin(t * 0.23f + 1.1f) * 1.0f;
        float lift = (1f - grow) * (compact ? 5f : 9f);
        float rise = entranceTimer >= 0f ? -18f * (1f - group.alpha) : 0f;
        bubbleRect.anchoredPosition = bubbleHome + new Vector2(floatX, floatY + lift);
        textRect.anchoredPosition = textHome + new Vector2(floatX, floatY + rise);
        AnimateGlyphs(t);

        if (ringImage != null)
        {
            if (burst > 0f)
            {
                float s = Mathf.Lerp(0.55f, 2.6f, burst);
                ringImage.rectTransform.localScale = new Vector3(s, s, 1f);
                var c = ringImage.color;
                c.a = (1f - burst) * 0.42f;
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
                float dist = (dropBurst ? 78f : 30f) * d;
                float up = (dropBurst ? 24f : 52f) * d;
                drops[i].rectTransform.anchoredPosition =
                    new Vector2(Mathf.Cos(a) * dist, Mathf.Sin(a) * dist * 0.55f + up);
                var c = drops[i].color;
                c.a = (1f - d) * (dropBurst ? 0.5f : 0.34f);
                drops[i].color = c;
                float s = (compact ? 0.8f : 1f) * (1f + d * 0.7f);
                drops[i].rectTransform.localScale = new Vector3(s, s, 1f);
            }
            if (dropTimer >= 0.62f) dropTimer = -1f;
        }

        if (riseTimer >= 0f)
        {
            riseTimer += dt;
            float d = Mathf.Clamp01(riseTimer / 0.72f);
            float half = labelWidth * 0.5f + padX * 0.55f;
            for (int i = 0; i < rises.Length; i++)
            {
                float f = (i + 0.5f) / rises.Length;
                float x = Mathf.Lerp(-half, half, f) + Mathf.Sin(d * 4.2f + i) * 3f;
                float y = 8f + d * (36f + i * 3f);
                rises[i].rectTransform.anchoredPosition = new Vector2(x, y);
                var c = rises[i].color;
                c.a = Mathf.Sin(d * Mathf.PI) * 0.55f;
                rises[i].color = c;
                float s = (compact ? 0.8f : 1f) * (0.8f + d * 0.5f);
                rises[i].rectTransform.localScale = new Vector3(s, s, 1f);
            }
            if (riseTimer >= 0.72f) riseTimer = -1f;
        }

        Recolor();
    }

    private void AnimateGlyphs(float t)
    {
        if (label == null) return;
        var ti = label.textInfo;
        if (ti == null || ti.characterCount == 0 || ti.meshInfo == null) return;
        if (vertsDirty || baseVerts == null || baseVerts.Length != ti.meshInfo.Length)
        {
            baseVerts = new Vector3[ti.meshInfo.Length][];
            for (int m = 0; m < ti.meshInfo.Length; m++)
                baseVerts[m] = (Vector3[])ti.meshInfo[m].vertices.Clone();
            vertsDirty = false;
        }
        for (int i = 0; i < ti.characterCount; i++)
        {
            var ci = ti.characterInfo[i];
            if (!ci.isVisible) continue;
            int mi = ci.materialReferenceIndex;
            if (mi < 0 || mi >= baseVerts.Length) continue;
            var mesh = ti.meshInfo[mi];
            int vi = ci.vertexIndex;
            if (vi < 0 || vi + 3 >= mesh.vertices.Length || vi + 3 >= baseVerts[mi].Length) continue;
            float ph = i * 0.62f + phase;
            float dx = Mathf.Sin(t * 1.02f + ph) * 0.6f;
            float dy = Mathf.Sin(t * 0.78f + ph * 1.37f) * 0.35f;
            for (int k = 0; k < 4; k++)
            {
                var v = baseVerts[mi][vi + k];
                v.x += dx;
                v.y += dy;
                mesh.vertices[vi + k] = v;
            }
        }
        label.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices);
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
            float pulse = 0.10f + 0.07f * Mathf.Sin(Time.unscaledTime * 1.25f + phase);
            baseColor = Color.Lerp(baseColor, Color.white, pulse);
        }
        label.color = baseColor;
    }

    private void LogInput(string message)
    {
        Debug.Log($"[WaterlineInput] {System.DateTime.Now:HH:mm:ss.fff} u={Time.unscaledTime:F3} {name} {message}");
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (disabled || blocked || Button == null || !Button.IsInteractable()) return;
        if (hovered) return;
        hovered = true;
        LogInput("pointer-enter");
        if (!selected && !enterHold) audio?.Focus(this, "pointer");
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (!hovered) return;
        if (grow > 0.05f) riseTimer = 0.0001f;
        hovered = false;
        LogInput("pointer-exit");
        if (!selected && !enterHold) audio?.Blur(this, "pointer-exit");
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (disabled || blocked) return;
        LogInput("pointer-down");
        grow = Mathf.Min(grow, 0.92f);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (disabled || blocked) return;
    }

    public void OnSelect(BaseEventData eventData)
    {
        if (disabled || blocked || selected) return;
        selected = true;
        LogInput("select-" + (eventData is PointerEventData ? "pointer" : "keyboard"));
        if (!hovered && !enterHold) audio?.Focus(this, "keyboard");
    }

    public void OnDeselect(BaseEventData eventData)
    {
        if (!selected) return;
        if (grow > 0.05f) riseTimer = 0.0001f;
        selected = false;
        LogInput("deselect");
        if (!hovered && !enterHold) audio?.Blur(this, "keyboard-deselect");
    }

    private void OnDisable()
    {
        if (hovered || selected || enterHold) audio?.Blur(this, "disabled");
        hovered = false;
        selected = false;
        enterHold = false;
        grow = 0f;
        if (group != null) group.alpha = 0f;
    }
}
