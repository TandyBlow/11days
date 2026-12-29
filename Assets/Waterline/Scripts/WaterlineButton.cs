// WaterlineButton.cs
using System;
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
    public Vector2 BasePosition => layoutHome;
    public bool BubbleVisible => bubbleMaterial != null && (grow > 0.01f || burst > 0.001f);
    public bool Engaged => !disabled && ((!blocked && (hovered || selected)) || enterHold || pressing || releasePending);
    public bool IsPointerEventClick => pointerUpFrame >= 0 && pointerUpFrame == Time.frameCount;

    private const float MinPress = 0.12f;
    private const int MaxParticles = 8;

    private WaterlineAudio audio;
    private TextMeshProUGUI label;
    private RectTransform textRect;
    private RectTransform bubbleRect;
    private Image bubbleImage;
    private Image ringImage;
    private Material bubbleMaterial;
    private CanvasGroup group;
    private readonly Image[] particles = new Image[MaxParticles];
    private readonly Vector2[] partPos = new Vector2[MaxParticles];
    private readonly Vector2[] partVel = new Vector2[MaxParticles];
    private readonly float[] partSize = new float[MaxParticles];
    private readonly float[] partAge = new float[MaxParticles];
    private readonly float[] partLife = new float[MaxParticles];
    private readonly float[] partAlpha = new float[MaxParticles];
    private int particleCursor;

    private Vector2 textHome;
    private Vector2 bubbleHome;
    private Vector2 layoutHome;
    private Color normalColor = new Color(0.90f, 0.97f, 1f, 0.94f);
    private Color hoverColor = new Color(0.99f, 1f, 1f, 1f);
    private Color disabledColor = new Color(0.66f, 0.80f, 0.92f, 0.38f);

    private float grow;
    private float growVelocity;
    private float burst;
    private float burstTimer = -1f;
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
    private Action onRelease;

    // 每个按钮独立的慢速漂浮与轻微倾斜参数（按新反馈收敛幅度）
    private float driftAmpX, driftAmpY, driftPeriodX, driftPeriodY, driftPhaseX, driftPhaseY;
    private float driftDirX, driftDirY, rotAmp, rotPeriod, rotPhase, rotDir;

    private bool pressing;
    private bool releasePending;
    private float pressStartAt;
    private int pointerUpFrame = -1;

    public void Initialize(Button button, TextMeshProUGUI text, Image bubble, RectTransform bubbleRt,
        Material material, Image ring, Sprite dotSprite, Sprite bubbleSprite, float phaseSeed, bool isCompact,
        WaterlineAudio wlAudio, int slotIndex)
    {
        Button = button;
        Rect = (RectTransform)transform;
        layoutHome = Rect.anchoredPosition;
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

        SeedMotion(phaseSeed);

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

        for (int i = 0; i < MaxParticles; i++)
        {
            particles[i] = MakeBubble(dotSprite, compact ? 7f : 10f, "Drop" + i);
            partLife[i] = 0f;
        }
    }

    private static float Hash(float seed, int k)
    {
        float v = Mathf.Sin(seed * (12.9898f + k * 3.137f) + k * 78.233f) * 43758.5453f;
        return v - Mathf.Floor(v);
    }

    private void SeedMotion(float seed)
    {
        // 上下 3–5px，周期 8–12s，旋转 ±1°，横向只留很小分量
        driftAmpX = 1.1f + Hash(seed, 1) * 0.9f;
        driftAmpY = 3.0f + Hash(seed, 2) * 2.0f;
        driftPeriodX = 9.0f + Hash(seed, 3) * 4.0f;
        driftPeriodY = 8.0f + Hash(seed, 4) * 4.0f;
        driftDirX = Hash(seed, 5) > 0.5f ? 1f : -1f;
        driftDirY = Hash(seed, 6) > 0.5f ? 1f : -1f;
        driftPhaseX = seed * 1.7f;
        driftPhaseY = seed * 2.3f + 0.8f;
        rotAmp = 0.8f + Hash(seed, 7) * 0.2f;
        rotPeriod = 8.0f + Hash(seed, 8) * 4.0f;
        rotDir = Hash(seed, 9) > 0.5f ? 1f : -1f;
        rotPhase = seed * 3.1f;
    }

    public void SetLayoutPosition(Vector2 pos)
    {
        layoutHome = pos;
        if (Rect != null) Rect.anchoredPosition = pos;
    }

    public void SetReleaseHandler(Action handler)
    {
        onRelease = handler;
    }

    private Image MakeBubble(Sprite sprite, float size, string name)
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
        img.color = new Color(0.86f, 0.97f, 1f, 0f);
        return img;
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
        if (value && !disabled)
        {
            CancelPress();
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
            if (pressing || releasePending) CancelPress();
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
        SpawnParticles(6 + UnityEngine.Random.Range(0, 3), 1f);
    }

    public void CancelPress()
    {
        pressing = false;
        releasePending = false;
    }

    public void SimulateEnter() { OnPointerEnter(null); }
    public void SimulateExit() { OnPointerExit(null); }
    public void SimulateSelect(bool on) { if (on) OnSelect(null); else OnDeselect(null); }

    // count 枚粒子在泡泡边缘随机落点，方向/速度/大小/寿命各不相同；槽位不够时复用最旧的
    private void SpawnParticles(int count, float burstScale)
    {
        float halfW = Mathf.Max(24f, labelWidth * 0.5f + padX * 0.62f);
        float halfH = (compact ? 35f : 56f) * 0.92f;
        for (int n = 0; n < count; n++)
        {
            int slot = -1;
            for (int k = 0; k < MaxParticles; k++)
            {
                int i = (particleCursor + k) % MaxParticles;
                if (partLife[i] <= 0f || partAge[i] >= partLife[i]) { slot = i; break; }
            }
            if (slot < 0)
            {
                slot = particleCursor;
                particleCursor = (particleCursor + 1) % MaxParticles;
            }
            float ang = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            float rx = Mathf.Cos(ang) * halfW * UnityEngine.Random.Range(0.72f, 0.98f);
            float ry = Mathf.Sin(ang) * halfH * UnityEngine.Random.Range(0.66f, 0.94f);
            partPos[slot] = new Vector2(rx, ry);
            float outSpd = UnityEngine.Random.Range(8f, 20f) * burstScale;
            partVel[slot] = new Vector2(Mathf.Cos(ang) * outSpd + UnityEngine.Random.Range(-4f, 4f),
                Mathf.Sin(ang) * outSpd * 0.6f + UnityEngine.Random.Range(14f, 34f) * burstScale);
            float baseSize = compact ? 5.5f : 7.5f;
            partSize[slot] = baseSize * UnityEngine.Random.Range(0.75f, 1.65f);
            partLife[slot] = UnityEngine.Random.Range(0.46f, 0.78f) + (burstScale > 1f ? 0.08f : 0f);
            partAge[slot] = 0f;
            partAlpha[slot] = UnityEngine.Random.Range(0.30f, 0.52f) * (compact ? 0.9f : 1f);
        }
    }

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

        // 按下至少持续 MinPress 再破裂，短按也能看清
        if (releasePending && !blocked && !disabled && t - pressStartAt >= MinPress)
        {
            releasePending = false;
            PlayBurst();
            var cb = onRelease;
            if (cb != null) cb();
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

        // 四边形四周留出透明边距，形状尺寸不变，防止描边与侧边水滴被裁切
        float bubbleW = labelWidth + padX * 2f;
        float bubbleH = compact ? 70f : 112f;
        float padQX = compact ? 24f : 44f;
        float padQY = compact ? 16f : 26f;
        bubbleRect.sizeDelta = new Vector2(bubbleW + padQX * 2f, bubbleH + padQY * 2f);
        if (bubbleMaterial != null)
        {
            bubbleMaterial.SetFloat("_Grow", grow);
            bubbleMaterial.SetFloat("_Burst", burst);
            bubbleMaterial.SetFloat("_Aspect", bubbleW / bubbleH);
            bubbleMaterial.SetFloat("_PadX", (bubbleW + padQX * 2f) / bubbleW);
            bubbleMaterial.SetFloat("_PadY", (bubbleH + padQY * 2f) / bubbleH);
        }

        // 缓慢漂浮 + 轻微倾斜；整个按钮（含点击热区）一起移动，热区与视觉始终一致
        float wobble = 1f - 0.85f * grow;
        float driftX = driftAmpX * Mathf.Sin(t * Mathf.PI * 2f / driftPeriodX * driftDirX + driftPhaseX) * wobble;
        float driftY = driftAmpY * Mathf.Sin(t * Mathf.PI * 2f / driftPeriodY * driftDirY + driftPhaseY) * wobble;
        float rot = rotAmp * Mathf.Sin(t * Mathf.PI * 2f / rotPeriod * rotDir + rotPhase) * wobble;
        float lift = (1f - grow) * (compact ? 5f : 9f);
        float rise = entranceTimer >= 0f ? -18f * (1f - group.alpha) : 0f;
        Rect.anchoredPosition = layoutHome + new Vector2(driftX, driftY + lift);
        Rect.localRotation = Quaternion.Euler(0f, 0f, rot);
        bubbleRect.anchoredPosition = bubbleHome;
        bubbleRect.localRotation = Quaternion.identity;
        textRect.anchoredPosition = textHome + new Vector2(0f, rise);
        textRect.localRotation = Quaternion.identity;

        if (ringImage != null)
        {
            if (burst > 0f)
            {
                float s = Mathf.Lerp(0.55f, 2.6f, burst);
                ringImage.rectTransform.localScale = new Vector3(s, s, 1f);
                var c = ringImage.color;
                c.a = (1f - burst) * 0.36f;
                ringImage.color = c;
            }
            else
            {
                var c = ringImage.color;
                c.a = 0f;
                ringImage.color = c;
            }
        }

        UpdateParticles(dt);
        Recolor();
    }

    private void UpdateParticles(float dt)
    {
        for (int i = 0; i < MaxParticles; i++)
        {
            Image img = particles[i];
            if (img == null) continue;
            if (partLife[i] <= 0f) continue;
            partAge[i] += dt;
            float life = partLife[i];
            float u = partAge[i] / life;
            if (u >= 1f)
            {
                partLife[i] = 0f;
                var off = img.color;
                off.a = 0f;
                img.color = off;
                continue;
            }
            Vector2 v = partVel[i];
            partPos[i] += v * dt;
            v *= Mathf.Max(0f, 1f - 1.5f * dt);
            v.y += 5f * dt;
            partVel[i] = v;
            var rt = img.rectTransform;
            rt.anchoredPosition = partPos[i];
            float size = partSize[i] * Mathf.Lerp(0.85f, 1.35f, u);
            rt.sizeDelta = new Vector2(size, size);
            var c = img.color;
            c.a = Mathf.Sin(Mathf.Clamp01(u) * Mathf.PI) * partAlpha[i] * (1f - 0.35f * u);
            img.color = c;
        }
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
        if (!hovered && !pressing && !releasePending) return;
        if (grow > 0.05f && !blocked && !disabled) SpawnParticles(UnityEngine.Random.Range(3, 6), 0.85f);
        hovered = false;
        if (pressing || releasePending)
        {
            CancelPress();
            LogInput("pointer-exit-cancel");
        }
        LogInput("pointer-exit");
        if (!selected && !enterHold) audio?.Blur(this, "pointer-exit");
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (disabled || blocked || Button == null || !Button.IsInteractable()) return;
        LogInput("pointer-down");
        hovered = true;
        pressing = true;
        releasePending = false;
        pressStartAt = Time.unscaledTime;
        grow = Mathf.Min(grow, 0.92f);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (disabled || blocked) { CancelPress(); return; }
        if (!pressing) return;
        pressing = false;
        if (!hovered) { CancelPress(); return; }
        releasePending = true;
        pointerUpFrame = Time.frameCount;
        LogInput("pointer-up");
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
        if (grow > 0.05f && !blocked && !disabled) SpawnParticles(UnityEngine.Random.Range(3, 5), 0.8f);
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
        pressing = false;
        releasePending = false;
        grow = 0f;
        if (group != null) group.alpha = 0f;
    }
}
