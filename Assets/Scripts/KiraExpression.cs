// KiraExpression.cs
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>在立绘上叠加程序化五官层：不读 PNG 像素，不换美术。</summary>
public class KiraExpression : MonoBehaviour
{
    public enum State { Soft, Warm, Worried, Grieving, Cold, Hollow, TurnedAway, Tearful, Confused, Concealing, Relieved }

    public static State Current { get; private set; } = State.Soft;
    private static readonly List<KiraExpression> Instances = new List<KiraExpression>();

    private static readonly Color Skin = new Color(0.874f, 0.784f, 0.702f);
    private static readonly Color Lash = new Color(0.235f, 0.255f, 0.278f);
    private static readonly Color MouthColor = new Color(0.396f, 0.247f, 0.231f);
    private static readonly Color TearColor = new Color(0.749f, 0.89f, 0.949f);
    private static readonly Color BlushColor = new Color(0.93f, 0.62f, 0.6f);

    private RectTransform rect;
    private Image leftLid, rightLid, leftBrow, rightBrow;
    private Image mouthMask, mouth, smileL, smileR, leftTear, rightTear, leftBlush, rightBlush;
    private Image[] overlays;
    private Color[] baseColors;
    private Color tint = Color.white;
    private State currentState;
    private float eyelidBaseAlpha;
    private float blinkUntil;
    private float nextBlink;
    private bool mirrored;

    public State Expression => currentState;
    public float BlinkAmount { get; private set; }
    public bool IsMirrored => mirrored;

    private void Awake()
    {
        rect = transform as RectTransform;
        if (rect != null && rect.pivot.x < 0.5f)
        {
            // 改成脚底中心，镜像时左右边界才不漂
            rect.anchoredPosition += new Vector2(rect.rect.width * (0.5f - rect.pivot.x), 0f);
            rect.pivot = new Vector2(0.5f, rect.pivot.y);
        }

        leftLid = Overlay("KiraLidL", new Vector2(0.416f, 0.858f), new Vector2(44f, 22f), Skin);
        rightLid = Overlay("KiraLidR", new Vector2(0.558f, 0.862f), new Vector2(44f, 22f), Skin);
        leftBrow = Overlay("KiraBrowL", new Vector2(0.419f, 0.872f), new Vector2(40f, 7f), Lash);
        rightBrow = Overlay("KiraBrowR", new Vector2(0.558f, 0.876f), new Vector2(40f, 7f), Lash);
        mouthMask = Overlay("KiraMouthMask", new Vector2(0.462f, 0.8296f), new Vector2(44f, 22f), Skin);
        mouth = Overlay("KiraMouth", new Vector2(0.462f, 0.8296f), new Vector2(22f, 6f), MouthColor);
        smileL = Overlay("KiraSmileL", new Vector2(0.4435f, 0.833f), new Vector2(10f, 4.5f), MouthColor);
        smileR = Overlay("KiraSmileR", new Vector2(0.4805f, 0.833f), new Vector2(10f, 4.5f), MouthColor);
        smileL.rectTransform.localEulerAngles = new Vector3(0f, 0f, -25f);
        smileR.rectTransform.localEulerAngles = new Vector3(0f, 0f, 25f);
        leftTear = Overlay("KiraTearL", new Vector2(0.414f, 0.835f), new Vector2(8f, 22f), TearColor);
        rightTear = Overlay("KiraTearR", new Vector2(0.560f, 0.837f), new Vector2(8f, 22f), TearColor);
        leftBlush = Overlay("KiraBlushL", new Vector2(0.365f, 0.812f), new Vector2(34f, 16f), BlushColor);
        rightBlush = Overlay("KiraBlushR", new Vector2(0.605f, 0.814f), new Vector2(34f, 16f), BlushColor);
        overlays = new[]
        {
            leftLid, rightLid, leftBrow, rightBrow, mouthMask,
            mouth, smileL, smileR, leftTear, rightTear, leftBlush, rightBlush,
        };
        baseColors = new Color[overlays.Length];

        Instances.Add(this);
        ApplyState(Current);
    }

    private void OnEnable()
    {
        // 眨眼频率独立于表情/对白；重新显示时重新排程，避免隐藏期间计时到点立刻眨
        blinkUntil = 0f;
        BlinkAmount = 0f;
        if (CanBlink(currentState)) nextBlink = Time.unscaledTime + FirstBlinkDelay(currentState);
    }

    private void OnDisable()
    {
        blinkUntil = 0f;
        BlinkAmount = 0f;
    }

    private void OnDestroy()
    {
        Instances.Remove(this);
    }

    private Image Overlay(string name, Vector2 anchor, Vector2 size, Color color)
    {
        var rt = UiKit.CreateRect(name, transform);
        rt.anchorMin = rt.anchorMax = anchor;
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = size;
        var image = rt.gameObject.AddComponent<Image>();
        image.sprite = UiKit.DotSprite;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    /// <summary>供终局与调试切换；两张立绘共用同一状态。</summary>
    public static void SetExpression(State state)
    {
        Current = state;
        for (int i = 0; i < Instances.Count; i++)
        {
            if (Instances[i] != null) Instances[i].ApplyState(state);
        }
    }

    public static void ForceBlinkAll()
    {
        for (int i = 0; i < Instances.Count; i++)
        {
            if (Instances[i] != null) Instances[i].ForceBlink();
        }
    }

    public void ForceBlink()
    {
        blinkUntil = Time.unscaledTime + 0.18f;
        // 强制眨眼后重置自动眨眼，避免测试/连续眨眼被立刻续上
        nextBlink = blinkUntil + RandomBlinkDelay(currentState);
        BlinkAmount = 1f;
        RefreshEyelids();
    }

    public void SetTint(Color dayTint)
    {
        tint = dayTint;
        RefreshColors();
    }

    private void ApplyState(State state)
    {
        currentState = state;

        bool tears = state == State.Grieving || state == State.Tearful;
        bool raisedBrow = state == State.Worried || state == State.Grieving || state == State.Tearful;
        bool loweredBrow = state == State.Cold || state == State.Hollow || state == State.TurnedAway;
        float tilt = raisedBrow ? 9f : loweredBrow ? -7f : 0f;
        leftBrow.rectTransform.localEulerAngles = new Vector3(0f, 0f, tilt);
        rightBrow.rectTransform.localEulerAngles = new Vector3(0f, 0f, -tilt);
        if (state == State.Confused)
        {
            // 一边挑眉一边压眉，读作困惑
            leftBrow.rectTransform.localEulerAngles = new Vector3(0f, 0f, 10f);
            rightBrow.rectTransform.localEulerAngles = new Vector3(0f, 0f, 4f);
        }

        eyelidBaseAlpha = state == State.TurnedAway ? 1f
                        : state == State.Hollow ? 0.9f
                        : state == State.Relieved ? 0.55f
                        : state == State.Cold ? 0.45f
                        : state == State.Concealing ? 0.35f
                        : state == State.Grieving ? 0.3f
                        : state == State.Worried || state == State.Tearful ? 0.15f
                        : 0f;

        mouth.rectTransform.sizeDelta = state == State.Cold || state == State.Hollow || state == State.TurnedAway
            ? new Vector2(24f, 4f)
            : state == State.Warm ? new Vector2(28f, 9f)
            : state == State.Grieving || state == State.Tearful ? new Vector2(23f, 6f)
            : state == State.Concealing ? new Vector2(20f, 5f)
            : state == State.Confused ? new Vector2(12f, 12f)
            : new Vector2(24f, 7f);

        float blushAlpha = state == State.Tearful ? 0.35f
                         : state == State.Warm ? 0.32f
                         : state == State.Concealing ? 0.22f
                         : state == State.Relieved ? 0.14f
                         : state == State.Soft ? 0.10f
                         : 0f;
        float smileAlpha = state == State.Warm ? 0.55f
                         : state == State.Relieved ? 0.45f
                         : state == State.Tearful ? 0.35f
                         : state == State.Concealing ? 0.28f
                         : 0f;

        baseColors[0] = Skin;
        baseColors[1] = Skin;
        baseColors[2] = new Color(Lash.r, Lash.g, Lash.b, loweredBrow ? 0.6f : 0.5f);
        baseColors[3] = new Color(Lash.r, Lash.g, Lash.b, loweredBrow ? 0.6f : 0.5f);
        baseColors[4] = new Color(Skin.r, Skin.g, Skin.b, 0.95f);
        baseColors[5] = new Color(MouthColor.r, MouthColor.g, MouthColor.b, 0.8f);
        baseColors[6] = new Color(MouthColor.r, MouthColor.g, MouthColor.b, smileAlpha);
        baseColors[7] = new Color(MouthColor.r, MouthColor.g, MouthColor.b, smileAlpha);
        baseColors[8] = new Color(TearColor.r, TearColor.g, TearColor.b, tears ? 0.9f : 0f);
        baseColors[9] = new Color(TearColor.r, TearColor.g, TearColor.b, tears ? 0.9f : 0f);
        baseColors[10] = new Color(BlushColor.r, BlushColor.g, BlushColor.b, blushAlpha);
        baseColors[11] = new Color(BlushColor.r, BlushColor.g, BlushColor.b, blushAlpha);

        ApplyMirror(state == State.TurnedAway && !IsSuggestionPortrait);
        RefreshColors();
        // 不在这里重置 nextBlink：对白/情绪变化不应推迟或重启眨眼
    }

    private void Update()
    {
        float now = Time.unscaledTime;
        if (CanBlink(currentState) && now >= nextBlink)
        {
            blinkUntil = now + 0.18f;
            nextBlink = now + RandomBlinkDelay(currentState);
        }

        float remaining = blinkUntil - now;
        BlinkAmount = remaining <= 0f ? 0f : remaining > 0.07f ? 1f : remaining / 0.07f;
        RefreshEyelids();
    }

    private void LateUpdate()
    {
        // PopIn 会重置 localScale，镜像要在它之后每帧补回
        if (!mirrored) return;
        Vector3 scale = transform.localScale;
        transform.localScale = new Vector3(-Mathf.Abs(scale.x), scale.y, scale.z);
    }

    private static bool CanBlink(State state)
    {
        return state != State.Hollow && state != State.TurnedAway;
    }

    private static float RandomBlinkDelay(State state)
    {
        return state == State.Grieving ? Random.Range(5f, 8f) : Random.Range(2.8f, 5.0f);
    }

    private static float FirstBlinkDelay(State state)
    {
        return state == State.Grieving ? Random.Range(4f, 5f) : Random.Range(2.8f, 4.8f);
    }

    // 举牌立绘含便签文字，整块镜像会把字翻过来
    private bool IsSuggestionPortrait
    {
        get
        {
            var image = GetComponent<Image>();
            return image != null && image.sprite != null && image.sprite.name == "Kira_02_final";
        }
    }

    private void ApplyMirror(bool mirror)
    {
        mirrored = mirror;
        Vector3 scale = transform.localScale;
        transform.localScale = new Vector3(mirror ? -Mathf.Abs(scale.x) : Mathf.Abs(scale.x), scale.y, scale.z);
    }

    private void RefreshColors()
    {
        for (int i = 0; i < overlays.Length; i++)
        {
            Color color = baseColors[i];
            overlays[i].color = new Color(color.r * tint.r, color.g * tint.g, color.b * tint.b, color.a * tint.a);
        }
        RefreshEyelids();
    }

    private void RefreshEyelids()
    {
        float alpha = 0.95f * tint.a * Mathf.Max(eyelidBaseAlpha, Mathf.Clamp01(BlinkAmount));
        Color lid = new Color(Skin.r * tint.r, Skin.g * tint.g, Skin.b * tint.b, alpha);
        leftLid.color = lid;
        rightLid.color = lid;
    }
}
