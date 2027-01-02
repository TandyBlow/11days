// PrologueHost.cs
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 跨场景常驻层：云幕遮罩、尾段标题/路牌/字幕、教学高亮与序章音源
public class PrologueHost : MonoBehaviour
{
    public static PrologueHost Instance;

    public PrologueAudio Audio { get; private set; }
    public RectTransform CanvasRect { get; private set; }
    public RectTransform SkipRect { get; private set; }
    public bool GlowActive => glowActive && !overlayHidden;
    public RectTransform GlowRect => glowActive && !overlayHidden && !glowPointMode ? glowTarget : null;

    private Canvas canvas;
    private RawImage veil;
    private Material veilMat;

    private RawImage glow;
    private Material glowMat;
    private RectTransform glowTarget;
    private bool glowActive;
    private bool overlayHidden;
    private Vector2 glowPadding;
    private Color glowColor;
    private float glowRadius;
    private bool glowPointMode;
    private Vector2 glowPointScreen;
    private float glowPointSize;
    private bool glowWorldMode;
    private BuildingInstance glowWorldTarget;
    public Vector2 LastGlowScreenCenter { get; private set; }
    public float LastGlowScreenSize { get; private set; }
    public bool LastGlowWorldFrameValid { get; private set; }

    private RectTransform titleRoot;
    private CanvasGroup titleGroup;
    private PrologueSkipView skipView;
    private bool skipVisible;

    private RectTransform signRoot;
    private CanvasGroup signGroup;
    private bool signVisibleRequested;
    private Vector2 signAnchorScreen;
    private bool signAnchorValid;
    private float signPhase;

    private RectTransform roadRoot;
    private CanvasGroup roadGroup;
    private TextMeshProUGUI roadText;
    private Material roadMat;
    private float[] roadTimes;
    private string roadFull = "";
    private float roadT;
    private bool roadTyping;
    private bool roadVisible;
    private float roadFade;

    public bool RoadLineFullyShown => roadVisible && !roadTyping;
    public bool RoadLineVisible => roadVisible;
    private const float RoadCharInterval = 0.058f;

    public static PrologueHost Create()
    {
        if (Instance != null) return Instance;
        var go = new GameObject("[PrologueHost]");
        DontDestroyOnLoad(go);
        go.AddComponent<PrologueAudio>();
        go.AddComponent<PrologueHost>();
        return Instance;
    }

    public static PrologueAudio EnsureAudio()
    {
        var h = Create();
        return h != null ? h.Audio : null;
    }

    public static void DestroyExisting()
    {
        if (Instance != null) Destroy(Instance.gameObject);
        Instance = null;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        Audio = GetComponent<PrologueAudio>();
        if (Audio == null) Audio = gameObject.AddComponent<PrologueAudio>();
        BuildCanvas();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (veilMat != null) Destroy(veilMat);
        if (glowMat != null) Destroy(glowMat);
        if (roadMat != null) Destroy(roadMat);
    }

    private static TMP_FontAsset Serif
    {
        get
        {
            var f = WaterlineFonts.MenuFont;
            return f != null ? f : UiKit.Font;
        }
    }

    private void BuildCanvas()
    {
        var cgo = new GameObject("HostCanvas", typeof(RectTransform));
        cgo.transform.SetParent(transform, false);
        canvas = cgo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 5000;
        var scaler = cgo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 1f;
        CanvasRect = (RectTransform)cgo.transform;
        CanvasRect.anchorMin = Vector2.zero;
        CanvasRect.anchorMax = Vector2.one;
        CanvasRect.offsetMin = Vector2.zero;
        CanvasRect.offsetMax = Vector2.zero;

        // 云幕遮罩：独立全屏白色 RawImage + 默认 UV + 材质实例
        var vgo = new GameObject("CloudVeil", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
        vgo.transform.SetParent(CanvasRect, false);
        var vrt = (RectTransform)vgo.transform;
        vrt.anchorMin = Vector2.zero;
        vrt.anchorMax = Vector2.one;
        vrt.offsetMin = Vector2.zero;
        vrt.offsetMax = Vector2.zero;
        veil = vgo.GetComponent<RawImage>();
        veil.texture = Texture2D.whiteTexture;
        veil.uvRect = new Rect(0f, 0f, 1f, 1f);
        veil.raycastTarget = false;
        veilMat = new Material(Resources.Load<Shader>("Prologue/Shaders/PrologueVeil")) { hideFlags = HideFlags.DontSave };
        veilMat.SetFloat("_Mode", 1f);
        veilMat.SetFloat("_Progress", 1f);
        veilMat.SetFloat("_Aspect", 1.77778f);
        veil.material = veilMat;
        veil.color = Color.white;
        vgo.SetActive(false);
    }

    // ------------------------------------------------------------------ veil

    public void ShowVeil(float progress)
    {
        if (veil == null) return;
        if (!veil.gameObject.activeSelf) veil.gameObject.SetActive(true);
        veilMat.SetFloat("_Progress", Mathf.Clamp01(progress));
        veil.raycastTarget = progress > 0.98f;
    }

    public void HideVeil()
    {
        if (veil == null) return;
        veil.raycastTarget = false;
        if (veil.gameObject.activeSelf) veil.gameObject.SetActive(false);
    }

    // ------------------------------------------------------------------ glow

    public void ShowGlow(RectTransform target, Vector2 padding, Color color, float radius)
    {
        EnsureGlow();
        glowActive = target != null;
        glowTarget = target;
        glowPointMode = false;
        glowWorldMode = false;
        glowWorldTarget = null;
        glowPadding = padding;
        glowColor = color;
        glowRadius = radius;
    }

    public void ShowGlowPoint(Vector2 screenPos, float size, Color color)
    {
        EnsureGlow();
        glowActive = true;
        glowPointMode = true;
        glowWorldMode = false;
        glowWorldTarget = null;
        glowTarget = null;
        glowPointScreen = screenPos;
        glowPointSize = size;
        glowColor = color;
        glowRadius = size * 0.5f;
        glowPadding = Vector2.zero;
    }

    public void ShowGlowWorld(BuildingInstance target, Color color)
    {
        EnsureGlow();
        glowActive = target != null;
        glowWorldTarget = target;
        glowWorldMode = true;
        glowPointMode = false;
        glowTarget = null;
        glowColor = color;
        glowPadding = Vector2.zero;
        LastGlowWorldFrameValid = false;
    }

    public bool TryGetGlowScreenCenter(out Vector2 screen)
    {
        screen = Vector2.zero;
        if (glow == null || !glow.gameObject.activeInHierarchy) return false;
        RectTransform rt = glow.rectTransform;
        Vector3 world = rt.TransformPoint(rt.rect.center);
        Camera cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
        screen = RectTransformUtility.WorldToScreenPoint(cam, world);
        return true;
    }

    public void HideGlow()
    {
        glowActive = false;
        glowWorldMode = false;
        glowWorldTarget = null;
        glowTarget = null;
        LastGlowWorldFrameValid = false;
        if (glow != null && glow.gameObject.activeSelf) glow.gameObject.SetActive(false);
    }

    // 暂停/设置/0× 时隐藏高亮，状态保留，恢复后按原目标继续显示
    public void SetOverlayHidden(bool hidden)
    {
        overlayHidden = hidden;
        if (hidden && glow != null && glow.gameObject.activeSelf) glow.gameObject.SetActive(false);
    }

    private void EnsureGlow()
    {
        if (glow != null) return;
        var ggo = new GameObject("HighlightGlow", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
        ggo.transform.SetParent(CanvasRect, false);
        var rt = (RectTransform)ggo.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        glow = ggo.GetComponent<RawImage>();
        glow.texture = Texture2D.whiteTexture;
        glow.raycastTarget = false;
        glowMat = new Material(Resources.Load<Shader>("Prologue/Shaders/PrologueGlow")) { hideFlags = HideFlags.DontSave };
        glowMat.SetFloat("_Core", 0.10f);
        glow.material = glowMat;
        ggo.SetActive(false);
    }

    // ------------------------------------------------------------------ skip button

    public void SetSkipVisible(bool visible)
    {
        if (visible && skipView == null) BuildSkip();
        skipVisible = visible;
        if (skipView != null) skipView.SetVisible(visible);
    }

    private void BuildSkip()
    {
        skipView = PrologueSkipView.Create(CanvasRect);
        SkipRect = skipView.Root;
    }

    public PrologueSkipView SkipView => skipView;

    public bool SkipContains(Vector2 screenPos)
    {
        return skipVisible && SkipRect != null && SkipRect.gameObject.activeInHierarchy &&
               RectTransformUtility.RectangleContainsScreenPoint(SkipRect, screenPos, null);
    }

    // ------------------------------------------------------------------ title

    public void ShowTitle(float alpha, float scale, float lift)
    {
        if (titleRoot == null) BuildTitle();
        if (titleGroup == null) return;
        titleGroup.alpha = Mathf.Clamp01(alpha);
        titleRoot.localScale = new Vector3(scale, scale, 1f);
        titleRoot.anchoredPosition = new Vector2(0f, 74f + lift);
        bool on = alpha > 0.002f;
        if (titleRoot.gameObject.activeSelf != on) titleRoot.gameObject.SetActive(on);
    }

    private void BuildTitle()
    {
        titleRoot = new GameObject("DayTitle", typeof(RectTransform), typeof(CanvasGroup)).GetComponent<RectTransform>();
        titleRoot.SetParent(CanvasRect, false);
        titleRoot.anchorMin = titleRoot.anchorMax = new Vector2(0.5f, 0.5f);
        titleRoot.pivot = new Vector2(0.5f, 0.5f);
        titleRoot.anchoredPosition = new Vector2(0f, 74f);
        titleRoot.sizeDelta = new Vector2(900f, 320f);
        titleGroup = titleRoot.GetComponent<CanvasGroup>();
        titleGroup.alpha = 0f;
        titleGroup.blocksRaycasts = false;
        titleGroup.interactable = false;

        var halo = UiKit.CreateRect("Halo", titleRoot);
        halo.sizeDelta = new Vector2(1080f, 330f);
        var haloImg = UiKit.AddImage(halo, UiKit.DotSprite, new Color(0.98f, 0.94f, 0.82f, 0.26f));
        haloImg.raycastTarget = false;

        var text = UiKit.CreateText(titleRoot, "Title", "第一日", 138f, new Vector2(0f, 10f),
            new Vector2(880f, 190f), new Color(0.998f, 0.975f, 0.92f, 1f));
        text.font = Serif;
        text.enableWordWrapping = false;
        text.characterSpacing = 26f;
        text.lineSpacing = 0f;
        text.outlineWidth = 0.16f;
        text.outlineColor = new Color(0.10f, 0.16f, 0.26f, 0.55f);
        text.raycastTarget = false;

        var rule = UiKit.CreateRect("Rule", titleRoot);
        rule.anchoredPosition = new Vector2(0f, -86f);
        rule.sizeDelta = new Vector2(360f, 2f);
        UiKit.AddImage(rule, null, new Color(0.98f, 0.93f, 0.82f, 0.62f)).raycastTarget = false;
        var dot = UiKit.CreateRect("Gem", titleRoot);
        dot.anchoredPosition = new Vector2(0f, -86f);
        dot.sizeDelta = new Vector2(14f, 14f);
        var dotImg = UiKit.AddImage(dot, UiKit.DotSprite, new Color(1f, 0.93f, 0.78f, 0.9f));
        dotImg.raycastTarget = false;
        titleRoot.gameObject.SetActive(false);
    }

    // ------------------------------------------------------------------ sign

    public void SetSignVisible(bool visible, bool instant = false)
    {
        if (visible && signRoot == null) BuildSign();
        signVisibleRequested = visible;
        if (signRoot == null) return;
        if (visible)
        {
            signAnchorValid = false;
            signPhase = 0f;
            if (!signRoot.gameObject.activeSelf) signRoot.gameObject.SetActive(true);
            if (signGroup != null) signGroup.alpha = instant ? 1f : 0f;
        }
        else
        {
            signAnchorValid = false;
            if (instant && signRoot.gameObject.activeSelf) signRoot.gameObject.SetActive(false);
        }
    }

    public bool SignVisible => signRoot != null && signRoot.gameObject.activeSelf;

    private Vector2 signOffsetLocal;

    public void PlaceSignScreen(Vector2 screenPos, Vector2 localOffset)
    {
        signAnchorScreen = screenPos;
        signOffsetLocal = localOffset;
        signAnchorValid = true;
    }

    private void BuildSign()
    {
        signRoot = new GameObject("KiraSign", typeof(RectTransform), typeof(CanvasGroup)).GetComponent<RectTransform>();
        signRoot.SetParent(CanvasRect, false);
        signRoot.anchorMin = signRoot.anchorMax = new Vector2(0.5f, 0.5f);
        signRoot.pivot = new Vector2(0.5f, 0.5f);
        signRoot.sizeDelta = new Vector2(220f, 240f);
        signGroup = signRoot.GetComponent<CanvasGroup>();
        signGroup.alpha = 0f;
        signGroup.blocksRaycasts = false;

        var pole = UiKit.CreateRect("Pole", signRoot);
        pole.anchoredPosition = new Vector2(4f, -92f);
        pole.sizeDelta = new Vector2(16f, 96f);
        var poleImg = UiKit.AddImage(pole, MenuSpriteFactory.CreateRoundedRect(6, 1, 1f, 1f), new Color(0.56f, 0.38f, 0.22f, 1f));
        poleImg.type = Image.Type.Sliced;
        poleImg.raycastTarget = false;

        var board = UiKit.CreateRect("Board", signRoot);
        board.anchoredPosition = new Vector2(0f, 10f);
        board.sizeDelta = new Vector2(196f, 148f);
        board.localRotation = Quaternion.Euler(0f, 0f, -6f);
        var boardImg = UiKit.AddImage(board, MenuSpriteFactory.CreateRoundedRect(26, 3, 1f, 1f), new Color(0.80f, 0.57f, 0.33f, 1f));
        boardImg.type = Image.Type.Sliced;
        boardImg.raycastTarget = false;

        var inset = UiKit.CreateRect("Inset", board);
        inset.sizeDelta = new Vector2(172f, 124f);
        var insetImg = UiKit.AddImage(inset, MenuSpriteFactory.CreateRoundedRect(20, 2, 0.25f, 0.45f), new Color(1f, 0.93f, 0.78f, 0.42f));
        insetImg.type = Image.Type.Sliced;
        insetImg.raycastTarget = false;

        var ch = UiKit.CreateText(board, "Word", "路", 92f, new Vector2(0f, -2f), new Vector2(160f, 120f),
            new Color(0.24f, 0.14f, 0.08f, 0.96f));
        ch.enableWordWrapping = false;
        ch.fontStyle = FontStyles.Bold;
        ch.raycastTarget = false;

        signRoot.gameObject.SetActive(false);
    }

    // ------------------------------------------------------------------ road subtitle

    public void BeginRoadLine(string text)
    {
        if (roadRoot == null) BuildRoadPanel();
        roadFull = text ?? "";
        roadTimes = BuildTimes(roadFull);
        roadT = 0f;
        roadTyping = roadFull.Length > 0;
        roadVisible = true;
        roadFade = 0f;
        if (roadGroup != null) roadGroup.alpha = 0f;
        if (roadText != null)
        {
            roadText.text = roadFull;
            roadText.maxVisibleCharacters = 0;
            roadText.ForceMeshUpdate();
        }
        if (roadRoot != null && !roadRoot.gameObject.activeSelf) roadRoot.gameObject.SetActive(true);
    }

    public void HideRoadLine()
    {
        roadVisible = false;
        roadTyping = false;
    }

    private void BuildRoadPanel()
    {
        roadRoot = new GameObject("RoadLine", typeof(RectTransform), typeof(CanvasGroup)).GetComponent<RectTransform>();
        roadRoot.SetParent(CanvasRect, false);
        roadRoot.anchorMin = roadRoot.anchorMax = new Vector2(0.5f, 0f);
        roadRoot.pivot = new Vector2(0.5f, 0f);
        roadRoot.anchoredPosition = new Vector2(0f, 62f);
        roadRoot.sizeDelta = new Vector2(860f, 186f);
        roadGroup = roadRoot.GetComponent<CanvasGroup>();
        roadGroup.alpha = 0f;
        roadGroup.blocksRaycasts = false;

        var bg = new GameObject("Panel", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage)).GetComponent<RectTransform>();
        bg.SetParent(roadRoot, false);
        bg.anchorMin = Vector2.zero;
        bg.anchorMax = Vector2.one;
        bg.offsetMin = Vector2.zero;
        bg.offsetMax = Vector2.zero;
        var img = bg.GetComponent<RawImage>();
        img.texture = Texture2D.whiteTexture;
        img.raycastTarget = false;
        roadMat = new Material(Resources.Load<Shader>("Prologue/Shaders/ProloguePanel")) { hideFlags = HideFlags.DontSave };
        roadMat.SetVector("_Size", new Vector4(860f, 186f, 0f, 0f));
        roadMat.SetFloat("_Radius", 28f);
        roadMat.SetColor("_Color", new Color(0.035f, 0.065f, 0.115f, 0.80f));
        roadMat.SetColor("_RimColor", new Color(1f, 0.92f, 0.78f, 0.45f));
        img.material = roadMat;
        img.color = Color.white;

        var tag = UiKit.CreateText(roadRoot, "Tag", "琪拉", 24f, new Vector2(-330f, 58f), new Vector2(140f, 36f),
            new Color(1f, 0.88f, 0.66f, 0.95f), TextAlignmentOptions.Left);
        tag.font = Serif;
        tag.enableWordWrapping = false;
        tag.characterSpacing = 6f;

        roadText = UiKit.CreateText(roadRoot, "Text", "", 34f, new Vector2(0f, -12f), new Vector2(772f, 120f),
            new Color(0.99f, 0.97f, 0.92f, 1f), TextAlignmentOptions.TopLeft);
        roadText.font = Serif;
        roadText.enableWordWrapping = true;
        roadText.lineSpacing = 14f;
        roadText.overflowMode = TextOverflowModes.Overflow;
        roadText.raycastTarget = false;
        roadRoot.gameObject.SetActive(false);
    }

    private static float[] BuildTimes(string text)
    {
        int n = text != null ? text.Length : 0;
        var times = new float[n];
        float t = 0.04f;
        for (int i = 0; i < n; i++)
        {
            times[i] = t;
            char c = text[i];
            t += RoadCharInterval;
            if (c == '…') t += 0.07f;
            else t += PrologueData.PauseAfter(c) * 0.8f;
        }
        return times;
    }

    // ------------------------------------------------------------------ update

    private void LateUpdate()
    {
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
        float now = Time.unscaledTime;

        if (veil != null && veil.gameObject.activeSelf)
            veilMat.SetFloat("_Aspect", Screen.height > 0 ? (float)Screen.width / Screen.height : 1.77778f);

        // 高亮跟随
        if (overlayHidden)
        {
            if (glow != null && glow.gameObject.activeSelf) glow.gameObject.SetActive(false);
        }
        else if (glowActive && glow != null && glowMat != null)
        {
            Vector2 center = Vector2.zero;
            Vector2 size = Vector2.zero;
            bool ok = false;
            if (glowWorldMode)
            {
                LastGlowWorldFrameValid = false;
                Camera cam = Camera.main;
                if (cam != null && glowWorldTarget != null && glowWorldTarget.gameObject.activeInHierarchy)
                {
                    Bounds vb;
                    R123ConstructionVisual.VisibleTopWorld(glowWorldTarget, out vb);
                    if (vb.size.x < 0.001f || vb.size.y < 0.001f)
                    {
                        Renderer rr = glowWorldTarget.GetComponentInChildren<Renderer>();
                        vb = rr != null ? rr.bounds : new Bounds(glowWorldTarget.transform.position, new Vector3(0.6f, 0.6f, 0f));
                    }
                    Vector3 sc = cam.WorldToScreenPoint(vb.center);
                    Vector3 c0 = cam.WorldToScreenPoint(new Vector3(vb.min.x, vb.min.y, vb.center.z));
                    Vector3 c1 = cam.WorldToScreenPoint(new Vector3(vb.max.x, vb.max.y, vb.center.z));
                    if (sc.z >= 0f)
                    {
                        float sizePx = Mathf.Clamp(Mathf.Max(Mathf.Abs(c1.x - c0.x), Mathf.Abs(c1.y - c0.y)) * 1.1f, 120f, 260f);
                        float toCanvas = CanvasRect != null && CanvasRect.rect.height > 0.01f && Screen.height > 0
                            ? CanvasRect.rect.height / Screen.height : 1f;
                        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(CanvasRect, sc, null, out center))
                        {
                            size = new Vector2(sizePx * toCanvas, sizePx * toCanvas);
                            glowRadius = size.x * 0.5f;
                            LastGlowScreenCenter = new Vector2(sc.x, sc.y);
                            LastGlowScreenSize = sizePx;
                            LastGlowWorldFrameValid = true;
                            ok = true;
                        }
                    }
                }
            }
            else if (glowPointMode)
            {
                Vector2 screen = glowPointScreen;
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(CanvasRect, screen, null, out center))
                {
                    size = new Vector2(glowPointSize, glowPointSize);
                    ok = true;
                }
                else size = Vector2.zero;
            }
            else
            {
                if (glowTarget != null && glowTarget.gameObject.activeInHierarchy)
                {
                    Vector3[] corners = new Vector3[4];
                    glowTarget.GetWorldCorners(corners);
                    Vector2 sMin = new Vector2(float.MaxValue, float.MaxValue);
                    Vector2 sMax = new Vector2(float.MinValue, float.MinValue);
                    for (int i = 0; i < 4; i++)
                    {
                        Vector2 sp = RectTransformUtility.WorldToScreenPoint(null, corners[i]);
                        sMin = Vector2.Min(sMin, sp);
                        sMax = Vector2.Max(sMax, sp);
                    }
                    if (RectTransformUtility.ScreenPointToLocalPointInRectangle(CanvasRect, sMin, null, out Vector2 lMin) &&
                        RectTransformUtility.ScreenPointToLocalPointInRectangle(CanvasRect, sMax, null, out Vector2 lMax))
                    {
                        center = (lMin + lMax) * 0.5f;
                        size = new Vector2(Mathf.Abs(lMax.x - lMin.x), Mathf.Abs(lMax.y - lMin.y));
                        ok = true;
                    }
                    else size = Vector2.zero;
                }
                else
                {
                    glowActive = false;
                    center = Vector2.zero;
                    size = Vector2.zero;
                }
            }
            if (ok)
            {
                Vector2 full = size + glowPadding * 2f;
                var rt = (RectTransform)glow.transform;
                if (!glow.gameObject.activeSelf) glow.gameObject.SetActive(true);
                rt.anchoredPosition = center;
                rt.sizeDelta = full;
                glowMat.SetVector("_Size", new Vector4(Mathf.Max(2f, full.x), Mathf.Max(2f, full.y), 0f, 0f));
                glowMat.SetFloat("_Radius", Mathf.Max(4f, glowRadius));
                glowMat.SetFloat("_Pulse", 0.5f + 0.5f * Mathf.Sin(now * 3.4f));
                glowMat.SetColor("_Color", glowColor);
                glow.color = Color.white;
            }
            else if (glow.gameObject.activeSelf)
            {
                glow.gameObject.SetActive(false);
            }
        }

        // 路牌淡入与轻摆
        if (signRoot != null && signRoot.gameObject.activeSelf)
        {
            if (signVisibleRequested && signGroup != null && signGroup.alpha < 1f) signGroup.alpha = Mathf.MoveTowards(signGroup.alpha, 1f, dt * 2.2f);
            signPhase += dt;
            if (signAnchorValid)
            {
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(CanvasRect, signAnchorScreen, null, out Vector2 local))
                {
                    float bob = Mathf.Sin(signPhase * 1.7f) * 7f;
                    float sway = Mathf.Sin(signPhase * 1.25f) * 2.2f;
                    signRoot.anchoredPosition = local + signOffsetLocal + new Vector2(0f, bob);
                    signRoot.localRotation = Quaternion.Euler(0f, 0f, sway);
                }
            }
            if (!signVisibleRequested)
            {
                if (signGroup != null) signGroup.alpha = Mathf.MoveTowards(signGroup.alpha, 0f, dt * 2.8f);
                if (signGroup != null && signGroup.alpha <= 0.001f) signRoot.gameObject.SetActive(false);
            }
        }

        // 跳过悬停
        if (skipVisible && skipView != null)
        {
            bool hover = SkipContains(Input.mousePosition);
            skipView.UpdateVisual(dt, hover);
        }

        // 尾句字幕打字与淡出
        if (roadRoot != null && roadRoot.gameObject.activeSelf)
        {
            if (roadTyping && roadText != null && roadTimes != null)
            {
                roadT += dt;
                int visible = 0;
                for (int i = 0; i < roadTimes.Length; i++)
                {
                    if (roadT >= roadTimes[i]) visible = i + 1;
                    else break;
                }
                roadText.maxVisibleCharacters = visible;
                if (visible >= roadTimes.Length) roadTyping = false;
            }
            float target = roadVisible ? 1f : 0f;
            roadFade = Mathf.MoveTowards(roadFade, target, dt * (roadVisible ? 2.6f : 3.2f));
            if (roadGroup != null) roadGroup.alpha = roadFade;
            if (!roadVisible && roadFade <= 0.001f) roadRoot.gameObject.SetActive(false);
            if (roadMat != null) roadMat.SetColor("_Color", new Color(0.035f, 0.065f, 0.115f, 0.80f));
        }
    }

}
