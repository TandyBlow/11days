// WaterlineButton.cs
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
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
    public string LastBurstPreset => lastBurstPreset;

    public struct BurstSampleRow
    {
        public int burst, slot, count;
        public string trigger, preset;
        public float delay, x, y, size, vx, vy, life, alpha;
    }

    public static readonly List<BurstSampleRow> BurstSamples = new List<BurstSampleRow>(256);
    private static int nextBurstId;

    private const float MinPress = 0.12f;
    private const int MaxParticles = 32;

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
    private readonly float[] partDelay = new float[MaxParticles];
    private readonly float[] partDamp = new float[MaxParticles];
    private readonly float[] partGrav = new float[MaxParticles];
    private readonly float[] partFadeIn = new float[MaxParticles];
    private readonly float[] partFadeOut = new float[MaxParticles];
    private readonly float[] partSizeEnd = new float[MaxParticles];
    private Sprite particleDot;
    private Sprite particleBubble;
    private int particleCursor;
    private string lastBurstPreset = "";
    private bool ringStrong;
    private float ringScaleX = 1f, ringScaleY = 1f;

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
        particleDot = dotSprite;
        particleBubble = bubbleSprite;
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
        ringStrong = true;
        ringScaleX = UnityEngine.Random.Range(0.86f, 1.14f);
        ringScaleY = UnityEngine.Random.Range(0.86f, 1.14f);
        SpawnBurst("click", 1f, Vector2.zero);
    }

    public void CancelPress()
    {
        pressing = false;
        releasePending = false;
    }

    public void SimulateEnter() { OnPointerEnter(null); }
    public void SimulateExit() { OnPointerExit(null); }
    public void SimulateSelect(bool on) { if (on) OnSelect(null); else OnDeselect(null); }

    private static readonly string[] PresetNames = { "few_large", "many_fine", "one_side", "mixed", "subtle", "rise_fine", "sparse_pair" };
    private static readonly int[] ClickWeights = { 18, 20, 8, 22, 12, 14, 6 };
    private static readonly int[] ExitWeights = { 8, 14, 42, 16, 10, 10, 0 };
    private static readonly int[] DeselectWeights = { 8, 10, 10, 16, 38, 14, 4 };

    private struct BurstSpec
    {
        public int count;
        public float sizeMin, sizeMax;
        public float speedMin, speedMax;
        public float lifeMin, lifeMax;
        public float upMin, upMax;
        public float alphaMin, alphaMax;
        public float delayMax;
        public float dampMin, dampMax;
        public float gravMin, gravMax;
        public float cone;
        public bool rising;
        public bool alternateBig;
        public bool sparsePair;
    }

    private static int PickPreset(string trigger)
    {
        int[] w = trigger == "exit" ? ExitWeights : (trigger == "deselect" ? DeselectWeights : ClickWeights);
        int total = 0;
        for (int i = 0; i < w.Length; i++) total += w[i];
        int roll = UnityEngine.Random.Range(0, total);
        for (int i = 0; i < w.Length; i++)
        {
            roll -= w[i];
            if (roll < 0) return i;
        }
        return 0;
    }

    private static BurstSpec BuildSpec(int presetIdx)
    {
        var s = new BurstSpec();
        switch (presetIdx)
        {
            case 0:
                s.count = UnityEngine.Random.Range(2, 5);
                s.sizeMin = 1.5f; s.sizeMax = 2.4f;
                s.speedMin = 8f; s.speedMax = 18f;
                s.lifeMin = 0.7f; s.lifeMax = 1.1f;
                s.upMin = 8f; s.upMax = 22f;
                s.alphaMin = 0.26f; s.alphaMax = 0.46f;
                s.delayMax = 0.10f;
                s.dampMin = 0.9f; s.dampMax = 1.4f;
                s.gravMin = 1f; s.gravMax = 5f;
                break;
            case 1:
                s.count = UnityEngine.Random.Range(8, 15);
                s.sizeMin = 0.45f; s.sizeMax = 0.9f;
                s.speedMin = 24f; s.speedMax = 56f;
                s.lifeMin = 0.32f; s.lifeMax = 0.58f;
                s.upMin = 4f; s.upMax = 16f;
                s.alphaMin = 0.16f; s.alphaMax = 0.34f;
                s.delayMax = 0.18f;
                s.dampMin = 1.6f; s.dampMax = 2.4f;
                s.gravMin = -2f; s.gravMax = 4f;
                break;
            case 2:
                s.count = UnityEngine.Random.Range(5, 10);
                s.sizeMin = 0.75f; s.sizeMax = 1.45f;
                s.speedMin = 18f; s.speedMax = 38f;
                s.lifeMin = 0.42f; s.lifeMax = 0.8f;
                s.upMin = 2f; s.upMax = 12f;
                s.alphaMin = 0.22f; s.alphaMax = 0.44f;
                s.delayMax = 0.14f;
                s.dampMin = 1.2f; s.dampMax = 1.8f;
                s.gravMin = -1f; s.gravMax = 5f;
                s.cone = UnityEngine.Random.Range(0.55f, 1.1f);
                break;
            case 3:
                s.count = UnityEngine.Random.Range(5, 11);
                s.sizeMin = 0.55f; s.sizeMax = 1.5f;
                s.speedMin = 12f; s.speedMax = 38f;
                s.lifeMin = 0.45f; s.lifeMax = 0.9f;
                s.upMin = 4f; s.upMax = 18f;
                s.alphaMin = 0.20f; s.alphaMax = 0.44f;
                s.delayMax = 0.16f;
                s.dampMin = 1.1f; s.dampMax = 1.9f;
                s.gravMin = -2f; s.gravMax = 5f;
                s.alternateBig = true;
                break;
            case 4:
                s.count = UnityEngine.Random.Range(2, 5);
                s.sizeMin = 0.30f; s.sizeMax = 0.55f;
                s.speedMin = 4f; s.speedMax = 12f;
                s.lifeMin = 0.4f; s.lifeMax = 0.7f;
                s.upMin = 2f; s.upMax = 8f;
                s.alphaMin = 0.16f; s.alphaMax = 0.26f;
                s.delayMax = 0.10f;
                s.dampMin = 1.0f; s.dampMax = 1.5f;
                s.gravMin = 0f; s.gravMax = 3f;
                break;
            case 5:
                s.count = UnityEngine.Random.Range(5, 10);
                s.sizeMin = 0.6f; s.sizeMax = 1.1f;
                s.speedMin = 10f; s.speedMax = 24f;
                s.lifeMin = 0.55f; s.lifeMax = 0.95f;
                s.upMin = 10f; s.upMax = 24f;
                s.alphaMin = 0.20f; s.alphaMax = 0.38f;
                s.delayMax = 0.18f;
                s.dampMin = 1.0f; s.dampMax = 1.6f;
                s.gravMin = 3f; s.gravMax = 9f;
                s.rising = true;
                break;
            default:
                s.count = UnityEngine.Random.Range(3, 6);
                s.sizeMin = 0.5f; s.sizeMax = 0.8f;
                s.speedMin = 6f; s.speedMax = 16f;
                s.lifeMin = 0.65f; s.lifeMax = 1.0f;
                s.upMin = 4f; s.upMax = 14f;
                s.alphaMin = 0.24f; s.alphaMax = 0.44f;
                s.delayMax = 0.12f;
                s.dampMin = 0.9f; s.dampMax = 1.5f;
                s.gravMin = 0f; s.gravMax = 5f;
                s.sparsePair = true;
                break;
        }
        return s;
    }

    private int AcquireSlot()
    {
        for (int k = 0; k < MaxParticles; k++)
        {
            int i = (particleCursor + k) % MaxParticles;
            if (partLife[i] <= 0f) { particleCursor = (i + 1) % MaxParticles; return i; }
        }
        int oldest = particleCursor;
        float best = -1f;
        for (int i = 0; i < MaxParticles; i++)
        {
            float u = partLife[i] > 0f ? partAge[i] / partLife[i] : 2f;
            if (u > best) { best = u; oldest = i; }
        }
        particleCursor = (oldest + 1) % MaxParticles;
        return oldest;
    }

    private void SpawnBurst(string trigger, float strength, Vector2 exitDir)
    {
        bool hasDir = exitDir.sqrMagnitude > 1e-4f;
        if (hasDir) exitDir.Normalize();
        int presetIdx = PickPreset(trigger);
        string preset = PresetNames[presetIdx];
        lastBurstPreset = preset;
        BurstSpec spec = BuildSpec(presetIdx);
        int burstId = ++nextBurstId;
        float g = trigger == "click" ? Mathf.Max(grow, 0.9f) : Mathf.Clamp01(grow);
        float halfW = Mathf.Max(16f, labelWidth * 0.5f + padX * (0.25f + 0.55f * g));
        float halfH = (compact ? 35f : 56f) * (0.35f + 0.60f * g);
        float baseSize = compact ? 7f : 10f;
        float sideAngle = hasDir ? Mathf.Atan2(exitDir.y, exitDir.x) : UnityEngine.Random.Range(0f, Mathf.PI * 2f);
        float strengthLife = Mathf.Lerp(0.85f, 1f, Mathf.Clamp01(strength));
        float strengthSpd = Mathf.Lerp(0.8f, 1f, Mathf.Clamp01(strength));

        for (int n = 0; n < spec.count; n++)
        {
            int slot = AcquireSlot();
            float theta;
            if (spec.cone > 0f) theta = sideAngle + UnityEngine.Random.Range(-spec.cone, spec.cone);
            else if (spec.rising) theta = Mathf.PI * 0.5f + UnityEngine.Random.Range(-1.0f, 1.0f);
            else theta = UnityEngine.Random.Range(0f, Mathf.PI * 2f);

            float rj = UnityEngine.Random.Range(0.80f, 1.0f);
            Vector2 pos = new Vector2(Mathf.Cos(theta) * halfW * rj, Mathf.Sin(theta) * halfH * rj);
            Vector2 dir = new Vector2(Mathf.Cos(theta), Mathf.Sin(theta));
            if (spec.cone > 0f)
            {
                Vector2 side = new Vector2(Mathf.Cos(sideAngle), Mathf.Sin(sideAngle));
                dir = (dir * 0.6f + side * 0.4f).normalized;
            }
            float spd = UnityEngine.Random.Range(spec.speedMin, spec.speedMax) * strengthSpd;
            Vector2 vel = dir * spd + new Vector2(UnityEngine.Random.Range(-4f, 4f), UnityEngine.Random.Range(spec.upMin, spec.upMax) * strengthSpd);

            float sizeMul;
            if (spec.sparsePair) sizeMul = (n == 0 || n == 3) ? UnityEngine.Random.Range(1.6f, 2.1f) : UnityEngine.Random.Range(0.5f, 0.8f);
            else if (spec.alternateBig) sizeMul = (n % 2 == 0) ? UnityEngine.Random.Range(1.4f, 1.9f) : UnityEngine.Random.Range(0.5f, 0.9f);
            else sizeMul = UnityEngine.Random.Range(spec.sizeMin, spec.sizeMax);
            float size = Mathf.Clamp(baseSize * sizeMul, 3f, 20f);

            float life = UnityEngine.Random.Range(spec.lifeMin, spec.lifeMax) * strengthLife;
            float delay = UnityEngine.Random.Range(0f, spec.delayMax);
            float alpha = UnityEngine.Random.Range(spec.alphaMin, spec.alphaMax) * (compact ? 0.95f : 1f);
            float damp = UnityEngine.Random.Range(spec.dampMin, spec.dampMax);
            float grav = UnityEngine.Random.Range(spec.gravMin, spec.gravMax);
            float fadeIn = UnityEngine.Random.Range(0.03f, 0.16f);
            float fadeOut = UnityEngine.Random.Range(0.42f, 0.88f);
            if (fadeOut < fadeIn + 0.15f) fadeOut = fadeIn + 0.15f;
            float sizeEnd = UnityEngine.Random.value < 0.55f ? UnityEngine.Random.Range(1.1f, 1.45f) : UnityEngine.Random.Range(0.6f, 0.95f);

            partPos[slot] = pos;
            partVel[slot] = vel;
            partSize[slot] = size;
            partAge[slot] = 0f;
            partLife[slot] = life;
            partDelay[slot] = delay;
            partAlpha[slot] = alpha;
            partDamp[slot] = damp;
            partGrav[slot] = grav;
            partFadeIn[slot] = fadeIn;
            partFadeOut[slot] = fadeOut;
            partSizeEnd[slot] = sizeEnd;

            Image img = particles[slot];
            if (img != null)
            {
                if (particleBubble != null && UnityEngine.Random.value < 0.25f) img.sprite = particleBubble;
                else if (particleDot != null) img.sprite = particleDot;
                var rt = img.rectTransform;
                rt.anchoredPosition = pos;
                rt.sizeDelta = new Vector2(size, size);
                var c = img.color;
                c.a = 0f;
                img.color = c;
            }

            BurstSamples.Add(new BurstSampleRow
            {
                burst = burstId, trigger = trigger, slot = slot, preset = preset, count = spec.count,
                delay = delay, x = pos.x, y = pos.y, size = size, vx = vel.x, vy = vel.y, life = life, alpha = alpha
            });
        }
    }

    public static void ClearBurstSamples()
    {
        BurstSamples.Clear();
    }

    public static string DumpBurstSamples(string header = "burst,trigger,slot,preset,count,delay,x,y,size,vx,vy,life,alpha")
    {
        var inv = CultureInfo.InvariantCulture;
        var sb = new StringBuilder();
        sb.Append(header).Append('\n');
        for (int i = 0; i < BurstSamples.Count; i++)
        {
            var r = BurstSamples[i];
            sb.Append(r.burst.ToString(inv)).Append(',')
              .Append(r.trigger).Append(',')
              .Append(r.slot.ToString(inv)).Append(',')
              .Append(r.preset).Append(',')
              .Append(r.count.ToString(inv)).Append(',')
              .Append(r.delay.ToString("F3", inv)).Append(',')
              .Append(r.x.ToString("F2", inv)).Append(',')
              .Append(r.y.ToString("F2", inv)).Append(',')
              .Append(r.size.ToString("F2", inv)).Append(',')
              .Append(r.vx.ToString("F2", inv)).Append(',')
              .Append(r.vy.ToString("F2", inv)).Append(',')
              .Append(r.life.ToString("F3", inv)).Append(',')
              .Append(r.alpha.ToString("F3", inv)).Append('\n');
        }
        return sb.ToString();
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
            if (burstTimer >= 0.55f) { burstTimer = -1f; ringStrong = false; }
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
            if (burst > 0f && ringStrong)
            {
                float s = Mathf.Lerp(0.55f, 2.3f, burst);
                ringImage.rectTransform.localScale = new Vector3(s * ringScaleX, s * ringScaleY, 1f);
                var c = ringImage.color;
                float k = 1f - burst;
                c.a = k * k * 0.28f;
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
            if (partDelay[i] > 0f)
            {
                partDelay[i] -= dt;
                if (partDelay[i] > 0f) continue;
            }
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
            v *= Mathf.Max(0f, 1f - partDamp[i] * dt);
            v.y += partGrav[i] * dt;
            partVel[i] = v;
            var rt = img.rectTransform;
            rt.anchoredPosition = partPos[i];
            float growK = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u));
            float size = partSize[i] * Mathf.Lerp(1f, partSizeEnd[i], growK);
            rt.sizeDelta = new Vector2(size, size);
            float a;
            if (u < partFadeIn[i]) a = u / Mathf.Max(0.001f, partFadeIn[i]);
            else if (u < partFadeOut[i]) a = 1f;
            else a = 1f - (u - partFadeOut[i]) / Mathf.Max(0.001f, 1f - partFadeOut[i]);
            a = Mathf.Clamp01(a);
            a = a * a * (3f - 2f * a);
            var c = img.color;
            c.a = partAlpha[i] * a;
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

    private Vector2 ExitDirection(PointerEventData eventData)
    {
        if (eventData == null) return Vector2.zero;
        Canvas canvas = GetComponentInParent<Canvas>();
        Camera cam = (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay) ? canvas.worldCamera : null;
        Vector2 center = RectTransformUtility.WorldToScreenPoint(cam, Rect.position);
        Vector2 d = eventData.position - center;
        return d.sqrMagnitude > 1f ? d.normalized : Vector2.zero;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (!hovered && !pressing && !releasePending) return;
        if (grow > 0.05f && !blocked && !disabled) SpawnBurst("exit", 0.85f, ExitDirection(eventData));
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
        if (grow > 0.05f && !blocked && !disabled) SpawnBurst("deselect", 0.7f, Vector2.zero);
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
