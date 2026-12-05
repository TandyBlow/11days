// MainMenuDirector.cs
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// 主菜单的动态表现层：背景缓慢推镜、漂浮光点、按钮入场与悬停反馈、点击淡出。
/// 项目没有动效/UI 素材，所以都是「现成的 CG + 程序化生成的贴图」组合出来的，
/// 不改任何美术资源。
/// </summary>
public class MainMenuDirector : MonoBehaviour
{
    private const float ReferenceWidth = 1920f;
    private const float ReferenceHeight = 1080f;

    [Header("引用")]
    [SerializeField] private Image background;
    [SerializeField] private Button continueButton;
    [SerializeField] private Button newGameButton;

    [Header("背景推镜")]
    [SerializeField] private float zoomFrom = 1.03f;
    [SerializeField] private float zoomTo = 1.11f;
    [SerializeField] private float zoomCycleSeconds = 28f;
    [SerializeField] private Vector2 driftPixels = new Vector2(16f, 10f);

    [Header("漂浮光点")]
    [SerializeField] private int moteCount = 24;
    [SerializeField] private Color moteColor = new Color(1f, 1f, 1f, 0.62f);
    [SerializeField] private float moteMinSize = 8f;
    [SerializeField] private float moteMaxSize = 30f;
    [SerializeField] private float moteMinSpeed = 8f;
    [SerializeField] private float moteMaxSpeed = 22f;

    [Header("昼夜色温")]
    [Tooltip("一次完整的水色循环多少秒")]
    [SerializeField] private float gradeCycleSeconds = 72f;
    [SerializeField] private Color gradeDay = new Color(1f, 1f, 1f, 0.02f);
    [SerializeField] private Color gradeDusk = new Color(1f, 0.62f, 0.36f, 0.18f);
    [SerializeField] private Color gradeNight = new Color(0.30f, 0.48f, 0.95f, 0.22f);
    [Tooltip("整张图亮度呼吸幅度")]
    [SerializeField, Range(0f, 0.12f)] private float breatheAmplitude = 0.035f;
    [SerializeField] private float breatheSpeed = 0.45f;

    [Header("水面波光")]
    [SerializeField] private int causticCount = 7;
    [SerializeField] private Color causticColor = new Color(0.85f, 0.97f, 1f, 0.5f);
    [SerializeField] private float causticMinHeight = 26f;
    [SerializeField] private float causticMaxHeight = 70f;
    [SerializeField] private float causticSwayPixels = 46f;

    [Header("按钮")]
    [SerializeField] private Vector2 buttonSize = new Vector2(360f, 92f);
    [SerializeField] private float buttonSpacing = 26f;
    [SerializeField] private float buttonBottomY = -352f;
    [SerializeField] private float hoverScale = 1.055f;
    [SerializeField] private float pressScale = 0.97f;
    [SerializeField] private Color buttonNormalColor = new Color(1f, 1f, 1f, 0.92f);
    [SerializeField] private Color buttonHighlightColor = Color.white;
    [SerializeField] private Color buttonDisabledColor = new Color(1f, 1f, 1f, 0.32f);
    [Tooltip("按钮底板贴图；留空则回落到程序化生成的半透明圆角矩形")]
    [SerializeField] private Sprite buttonPlate;
    [SerializeField] private Color buttonTextColor = new Color(0.29f, 0.23f, 0.16f, 1f);

    [Header("标题")]
    [Tooltip("带倒影的标题贴图，留空则不显示")]
    [SerializeField] private Image titleLogo;
    [Tooltip("标题背后那几摊金/蓝/紫的水迹，留空则不显示")]
    [SerializeField] private Image titlePuddles;
    [SerializeField] private float puddleScale = 1.0f;
    [SerializeField] private float titleFadeSeconds = 1.2f;
    [SerializeField] private float titleRise = 26f;
    [SerializeField] private float titleFloatAmplitude = 5f;
    [SerializeField] private float titleFloatSpeed = 0.32f;
    [Tooltip("标题贴图宽度占画面宽度的比例（横排）")]
    [SerializeField] private float titleWidthRatio = 0.27f;
    [Tooltip("标题贴图高度占画面高度的比例（竖排）")]
    [SerializeField] private float titleHeightRatio = 0.46f;

    [Header("场景光")]
    [Tooltip("左上太阳的暖光 + 右侧冷暗渐晕。标题不做底板，明暗交给整个画面")]
    [SerializeField] private bool useSceneLight = true;
    [SerializeField] private Color sunBloomColor = new Color(1f, 0.88f, 0.66f, 0.16f);
    [Tooltip("相对屏幕中心的位置（x 负=偏左，y 正=偏上）")]
    [SerializeField] private Vector2 sunBloomOffset = new Vector2(-0.17f, 0.25f);
    [SerializeField] private float sunBloomScale = 2.2f;
    [SerializeField] private Color sideShadeColor = new Color(0.06f, 0.10f, 0.20f, 0.22f);
    [SerializeField] private float sideShadeWidth = 0.34f;

    [Header("入场与转场")]
    [SerializeField] private float fadeInSeconds = 0.9f;
    [SerializeField] private float fadeOutSeconds = 0.55f;
    [SerializeField] private float buttonStagger = 0.12f;

    private Sprite buttonFrame;
    private Vector2 titleHomePosition;
    private Vector2 puddleHomePosition;
    private float titleAlpha;
    private Image fadeOverlay;
    private Image gradeOverlay;
    private readonly List<Mote> motes = new List<Mote>();
    private readonly List<Caustic> caustics = new List<Caustic>();
    private readonly Dictionary<Button, Vector2> buttonHomePositions = new Dictionary<Button, Vector2>();
    private bool exiting;
    // 「继续」是否真的有存档可读。入场动画会临时关掉所有按钮，恢复时靠它决定要不要重新开启。
    private bool continueAvailable;

    private class Mote
    {
        public RectTransform Rect;
        public Image Image;
        public float Speed;
        public float SwayAmplitude;
        public float SwayFrequency;
        public float Phase;
        public float BaseAlpha;
    }

    private class Caustic
    {
        public RectTransform Rect;
        public Image Image;
        public Vector2 BasePosition;
        public float SwayAmplitude;
        public float SwayFrequency;
        public float BobAmplitude;
        public float BobFrequency;
        public float Phase;
        public float BaseAlpha;
    }

    private void Awake()
    {
        buttonFrame = buttonPlate != null ? buttonPlate : MenuSpriteFactory.CreateRoundedRect(18, 3, 0.16f, 0.85f);

        if (background != null)
        {
            background.raycastTarget = false;
            background.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        }

        BuildCaustics();
        BuildGradeOverlay();
        BuildBottomShade();
        BuildMotes();

        LayoutButton(continueButton, 0);
        LayoutButton(newGameButton, 1);

        SetupTitleLogo();
        BuildSceneLight();
        BuildFadeOverlay();
        ApplyLayerOrder();
    }

    private void Start()
    {
        StartCoroutine(EntranceRoutine());
    }

    private void Update()
    {
        UpdateKenBurns();
        UpdateGrade();
        UpdateMotes();
        UpdateCaustics();
        UpdateTitleFloat();
    }

    // ---------------- 场景光 ----------------

    private void BuildSceneLight()
    {
        if (!useSceneLight || background == null) return;

        Transform parent = background.transform.parent;

        var sun = new GameObject("MenuSunBloom", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        sun.transform.SetParent(parent, false);
        var sunRect = (RectTransform)sun.transform;
        sunRect.anchorMin = new Vector2(0.5f, 0.5f);
        sunRect.anchorMax = new Vector2(0.5f, 0.5f);
        sunRect.pivot = new Vector2(0.5f, 0.5f);
        sunRect.sizeDelta = new Vector2(ReferenceWidth * sunBloomScale, ReferenceHeight * sunBloomScale);
        sunRect.anchoredPosition = new Vector2(ReferenceWidth * sunBloomOffset.x, ReferenceHeight * sunBloomOffset.y);
        var sunImage = sun.GetComponent<Image>();
        sunImage.sprite = RadialSprite(128, 1.9f);
        sunImage.color = sunBloomColor;
        sunImage.raycastTarget = false;

        var shade = new GameObject("MenuRightShade", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        shade.transform.SetParent(parent, false);
        var shadeRect = (RectTransform)shade.transform;
        shadeRect.anchorMin = new Vector2(1f, 0f);
        shadeRect.anchorMax = new Vector2(1f, 1f);
        shadeRect.pivot = new Vector2(1f, 0.5f);
        shadeRect.sizeDelta = new Vector2(ReferenceWidth * sideShadeWidth, 0f);
        shadeRect.anchoredPosition = Vector2.zero;
        var shadeImage = shade.GetComponent<Image>();
        shadeImage.sprite = GradientSprite(192, 1.5f);
        shadeImage.color = sideShadeColor;
        shadeImage.raycastTarget = false;
    }

    // 一张 128x128 的径向渐变，用 Sprite 拉大后就是柔和的光晕
    private static Sprite RadialSprite(int size, float power)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        float half = size * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(half, half)) / half;
                float a = Mathf.Clamp01(1f - d);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Pow(a, power)));
            }
        }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f));
    }

    // 从左到右 0 → 1 的横向渐变，用于右边缘的冷暗渐晕
    private static Sprite GradientSprite(int width, float power)
    {
        var tex = new Texture2D(width, 2, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        for (int y = 0; y < 2; y++)
        {
            for (int x = 0; x < width; x++)
            {
                float t = Mathf.Clamp01((float)x / (width - 1));
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Pow(t, power)));
            }
        }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0f, 0f, width, 2), new Vector2(0.5f, 0.5f));
    }

    // ---------------- 标题 ----------------

    private void SetupTitleLogo()
    {
        if (titleLogo == null) return;

        titleLogo.raycastTarget = false;
        titleLogo.preserveAspect = true;
        var rect = titleLogo.rectTransform;
        rect.anchorMin = new Vector2(1f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(1f, 1f);

        float width = ReferenceWidth * titleWidthRatio;
        float aspect = titleLogo.sprite != null && titleLogo.sprite.rect.width > 0f
            ? titleLogo.sprite.rect.height / titleLogo.sprite.rect.width
            : 0.44f;

        // 竖排标题按高度定尺寸，横排按宽度定；否则竖排会被拉得很短
        if (aspect > 1f)
        {
            float h = ReferenceHeight * titleHeightRatio;
            rect.sizeDelta = new Vector2(h / aspect, h);
        }
        else
        {
            rect.sizeDelta = new Vector2(width, width * aspect);
        }

        rect.anchoredPosition = new Vector2(-ReferenceWidth * 0.025f, -ReferenceHeight * 0.02f);

        titleHomePosition = rect.anchoredPosition;
        titleLogo.color = new Color(1f, 1f, 1f, 0f);

        if (titlePuddles != null)
        {
            // 水迹跟着标题同比例缩放，且比标题大一圈（水是漫出去的）
            titlePuddles.raycastTarget = false;
            titlePuddles.preserveAspect = true;
            var pr = titlePuddles.rectTransform;
            pr.anchorMin = new Vector2(1f, 1f);
            pr.anchorMax = new Vector2(1f, 1f);
            pr.pivot = new Vector2(1f, 1f);
            pr.sizeDelta = rect.sizeDelta * (puddleScale * 1.06f);
            pr.anchoredPosition = rect.anchoredPosition + new Vector2(0f, 0f);
            puddleHomePosition = pr.anchoredPosition;
            titlePuddles.color = new Color(1f, 1f, 1f, 0f);
        }
    }

    private void UpdateTitleFloat()
    {
        if (titleLogo == null || titleAlpha <= 0.001f) return;

        float bob = Mathf.Sin(Time.time * titleFloatSpeed * Mathf.PI * 2f) * titleFloatAmplitude;
        if (titlePuddles != null)
        {
            float pbob = Mathf.Sin(Time.time * titleFloatSpeed * Mathf.PI * 2f) * titleFloatAmplitude;
            titlePuddles.rectTransform.anchoredPosition = puddleHomePosition + new Vector2(0f, pbob);
        }
        titleLogo.rectTransform.anchoredPosition = titleHomePosition + new Vector2(0f, bob);
    }

    // ---------------- 背景推镜 ----------------

    private void UpdateKenBurns()
    {
        if (background == null) return;

        float t = Mathf.PingPong(Time.time / Mathf.Max(1f, zoomCycleSeconds), 1f);
        float eased = Mathf.SmoothStep(0f, 1f, t);
        float zoom = Mathf.Lerp(zoomFrom, zoomTo, eased);

        background.rectTransform.localScale = new Vector3(zoom, zoom, 1f);
        background.rectTransform.anchoredPosition = new Vector2(
            Mathf.Sin(Time.time * 0.11f) * driftPixels.x,
            Mathf.Cos(Time.time * 0.09f) * driftPixels.y);
    }

    // ---------------- 光点 ----------------

    private void BuildBottomShade()
    {
        var go = new GameObject("MenuBottomShade", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(background != null ? background.transform.parent : transform, false);

        var rect = (RectTransform)go.transform;
        rect.anchorMin = new Vector2(0f, 0f);
        rect.anchorMax = new Vector2(1f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.sizeDelta = new Vector2(0f, 520f);
        rect.anchoredPosition = Vector2.zero;

        var image = go.GetComponent<Image>();
        image.sprite = MenuSpriteFactory.CreateVerticalGradient(128, 0f, 0.55f);
        image.type = Image.Type.Simple;
        image.raycastTarget = false;
        image.color = new Color(0.05f, 0.12f, 0.18f, 1f);

        go.transform.SetSiblingIndex(1);
    }

    private void BuildMotes()
    {
        if (background == null) return;

        var container = new GameObject("MenuMotes", typeof(RectTransform));
        container.transform.SetParent(background.transform.parent, false);

        var containerRect = (RectTransform)container.transform;
        containerRect.anchorMin = Vector2.zero;
        containerRect.anchorMax = Vector2.one;
        containerRect.offsetMin = Vector2.zero;
        containerRect.offsetMax = Vector2.zero;
        container.transform.SetSiblingIndex(2);

        Sprite dot = MenuSpriteFactory.CreateSoftDot(64);

        for (int i = 0; i < moteCount; i++)
        {
            var go = new GameObject($"Mote_{i}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(container.transform, false);

            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);

            float size = Random.Range(moteMinSize, moteMaxSize);
            rect.sizeDelta = new Vector2(size, size);
            rect.anchoredPosition = new Vector2(
                Random.Range(-ReferenceWidth * 0.5f, ReferenceWidth * 0.5f),
                Random.Range(-ReferenceHeight * 0.5f, ReferenceHeight * 0.5f));

            var image = go.GetComponent<Image>();
            image.sprite = dot;
            image.raycastTarget = false;

            float alpha = Random.Range(0.25f, 0.8f);
            image.color = new Color(moteColor.r, moteColor.g, moteColor.b, alpha);

            motes.Add(new Mote
            {
                Rect = rect,
                Image = image,
                Speed = Random.Range(moteMinSpeed, moteMaxSpeed),
                SwayAmplitude = Random.Range(6f, 22f),
                SwayFrequency = Random.Range(0.2f, 0.6f),
                Phase = Random.Range(0f, Mathf.PI * 2f),
                BaseAlpha = alpha
            });
        }
    }

    private void UpdateMotes()
    {
        if (motes.Count == 0) return;

        float top = ReferenceHeight * 0.5f + 40f;
        float bottom = -ReferenceHeight * 0.5f - 40f;

        float dt = Time.deltaTime;
        for (int i = 0; i < motes.Count; i++)
        {
            Mote mote = motes[i];
            if (mote.Rect == null) continue;

            Vector2 position = mote.Rect.anchoredPosition;
            position.y += mote.Speed * dt;
            position.x += Mathf.Sin(Time.time * mote.SwayFrequency + mote.Phase) * mote.SwayAmplitude * dt;

            if (position.y > top)
            {
                position.y = bottom;
                position.x = Random.Range(-ReferenceWidth * 0.5f, ReferenceWidth * 0.5f);
            }

            mote.Rect.anchoredPosition = position;

            // 靠近上下边缘时淡出，避免生硬地跳走
            float edgeFade = Mathf.Clamp01(Mathf.Min(top - position.y, position.y - bottom) / 140f);
            float twinkle = 0.75f + 0.25f * Mathf.Sin(Time.time * 1.7f + mote.Phase);
            if (mote.Image != null)
            {
                Color color = mote.Image.color;
                color.a = mote.BaseAlpha * edgeFade * twinkle;
                mote.Image.color = color;
            }
        }
    }

    // ---------------- 昼夜色温与波光 ----------------

    private void BuildGradeOverlay()
    {
        if (background == null) return;

        var go = new GameObject("MenuGrade", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(background.transform.parent, false);

        var rect = (RectTransform)go.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        gradeOverlay = go.GetComponent<Image>();
        gradeOverlay.sprite = null; // 无 sprite 的 Image 就是一块纯色，正好当滤色层
        gradeOverlay.raycastTarget = false;
        gradeOverlay.color = gradeDay;
    }

    private void UpdateGrade()
    {
        if (gradeOverlay == null) return;

        float cycle = Mathf.Max(1f, gradeCycleSeconds);
        float t = Mathf.Repeat(Time.time / cycle, 1f);

        // 白天 → 黄昏 → 夜晚 → 白天
        Color color;
        if (t < 0.35f) color = Color.Lerp(gradeDay, gradeDusk, t / 0.35f);
        else if (t < 0.7f) color = Color.Lerp(gradeDusk, gradeNight, (t - 0.35f) / 0.35f);
        else color = Color.Lerp(gradeNight, gradeDay, (t - 0.7f) / 0.3f);
        gradeOverlay.color = color;

        // 极慢的亮度呼吸，像云影飘过
        if (background != null)
        {
            float breathe = 1f + breatheAmplitude * Mathf.Sin(Time.time * breatheSpeed);
            background.color = new Color(breathe, breathe, breathe, 1f);
        }
    }

    private void BuildCaustics()
    {
        if (background == null) return;

        var container = new GameObject("MenuCaustics", typeof(RectTransform));
        container.transform.SetParent(background.transform.parent, false);

        var containerRect = (RectTransform)container.transform;
        containerRect.anchorMin = Vector2.zero;
        containerRect.anchorMax = Vector2.one;
        containerRect.offsetMin = Vector2.zero;
        containerRect.offsetMax = Vector2.zero;

        Sprite band = MenuSpriteFactory.CreateSoftBand(64);

        for (int i = 0; i < causticCount; i++)
        {
            var go = new GameObject($"Caustic_{i}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(container.transform, false);

            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);

            float height = Random.Range(causticMinHeight, causticMaxHeight);
            float width = Random.Range(ReferenceWidth * 0.7f, ReferenceWidth * 1.5f);
            rect.sizeDelta = new Vector2(width, height);

            // 只落在画面下半部分的水域
            Vector2 basePosition = new Vector2(
                Random.Range(-ReferenceWidth * 0.45f, ReferenceWidth * 0.45f),
                Random.Range(-ReferenceHeight * 0.5f + 30f, -20f));
            rect.anchoredPosition = basePosition;

            var image = go.GetComponent<Image>();
            image.sprite = band;
            image.raycastTarget = false;

            float alpha = Random.Range(0.3f, 0.85f) * causticColor.a;
            image.color = new Color(causticColor.r, causticColor.g, causticColor.b, alpha);

            caustics.Add(new Caustic
            {
                Rect = rect,
                Image = image,
                BasePosition = basePosition,
                SwayAmplitude = Random.Range(causticSwayPixels * 0.4f, causticSwayPixels),
                SwayFrequency = Random.Range(0.08f, 0.26f),
                BobAmplitude = Random.Range(3f, 12f),
                BobFrequency = Random.Range(0.2f, 0.5f),
                Phase = Random.Range(0f, Mathf.PI * 2f),
                BaseAlpha = alpha
            });
        }
    }

    private void UpdateCaustics()
    {
        if (caustics.Count == 0) return;

        for (int i = 0; i < caustics.Count; i++)
        {
            Caustic caustic = caustics[i];
            if (caustic.Rect == null) continue;

            float sway = Mathf.Sin(Time.time * caustic.SwayFrequency + caustic.Phase) * caustic.SwayAmplitude;
            float bob = Mathf.Sin(Time.time * caustic.BobFrequency + caustic.Phase * 1.7f) * caustic.BobAmplitude;
            caustic.Rect.anchoredPosition = caustic.BasePosition + new Vector2(sway, bob);

            if (caustic.Image != null)
            {
                float shimmer = 0.55f + 0.45f * Mathf.Sin(Time.time * 0.9f + caustic.Phase * 2.1f);
                Color color = caustic.Image.color;
                color.a = caustic.BaseAlpha * shimmer;
                caustic.Image.color = color;
            }
        }
    }

    /// 把新加的几个叠层固定到正确的前后顺序，避免依赖构建代码的调用次序
    private void ApplyLayerOrder()
    {
        Transform parent = background != null ? background.transform.parent : transform;
        MoveToSiblingIndex(parent, "MenuSunBloom", 1);
        MoveToSiblingIndex(parent, "MenuRightShade", 2);
        MoveToSiblingIndex(parent, "MenuCaustics", 3);
        MoveToSiblingIndex(parent, "MenuGrade", 4);
        MoveToSiblingIndex(parent, "MenuBottomShade", 5);
        MoveToSiblingIndex(parent, "MenuMotes", 6);
        if (titlePuddles != null) titlePuddles.transform.SetSiblingIndex(6);
        if (titleLogo != null) titleLogo.transform.SetSiblingIndex(7);
    }

    private static void MoveToSiblingIndex(Transform parent, string childName, int index)
    {
        Transform child = parent.Find(childName);
        if (child != null) child.SetSiblingIndex(index);
    }

    // ---------------- 按钮 ----------------

    private void LayoutButton(Button button, int index)
    {
        if (button == null) return;

        var rect = (RectTransform)button.transform;
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = buttonSize;
        rect.anchoredPosition = new Vector2(0f, buttonBottomY + index * (buttonSize.y + buttonSpacing));
        rect.localScale = Vector3.one;

        buttonHomePositions[button] = rect.anchoredPosition;

        // 视觉全部交给代码，关掉 Button 自带的变色效果以免打架
        button.transition = Selectable.Transition.None;

        var image = button.GetComponent<Image>();
        if (image != null)
        {
            image.sprite = buttonFrame;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 1f;
            image.raycastTarget = true;
            image.color = buttonNormalColor;
        }

        var text = button.GetComponentInChildren<TextMeshProUGUI>(true);
        if (text != null)
        {
            var textRect = text.rectTransform;
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = Vector2.zero;
            textRect.offsetMax = Vector2.zero;
            text.alignment = TextAlignmentOptions.Center;
            text.fontSize = 40f;
            text.characterSpacing = 5f;
            text.color = buttonTextColor;
            text.raycastTarget = false;
        }

        var feedback = button.GetComponent<MenuButtonFeedback>();
        if (feedback == null) feedback = button.gameObject.AddComponent<MenuButtonFeedback>();
        feedback.Initialize(hoverScale, pressScale, buttonNormalColor, buttonHighlightColor);
    }

    private void StyleDisabledButton(Button button)
    {
        if (button == null) return;

        var image = button.GetComponent<Image>();
        if (image != null) image.color = buttonDisabledColor;

        var text = button.GetComponentInChildren<TextMeshProUGUI>(true);
        if (text != null) text.color = new Color(buttonTextColor.r, buttonTextColor.g, buttonTextColor.b, 0.35f);
    }

    /// 让 MainMenuUI 告诉本组件「继续」可用与否，好统一视觉。
    /// 这里必须把状态记下来：入场动画会先 SetInteractable(false)，
    /// 结束时再用这个字段恢复，否则「继续」一旦被动画关过就永远开不回来了。
    public void SetContinueAvailable(bool available)
    {
        continueAvailable = available;
        if (continueButton == null) return;

        continueButton.interactable = available;
        if (!available) StyleDisabledButton(continueButton);
    }

    // ---------------- 入场与转场 ----------------

    private void BuildFadeOverlay()
    {
        var go = new GameObject("MenuFade", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(background != null ? background.transform.parent : transform, false);

        var rect = (RectTransform)go.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        fadeOverlay = go.GetComponent<Image>();
        fadeOverlay.color = Color.black;
        fadeOverlay.raycastTarget = true;

        go.transform.SetAsLastSibling();
    }

    private IEnumerator EntranceRoutine()
    {
        SetInteractable(false);

        if (fadeOverlay != null)
        {
            float timer = 0f;
            while (timer < fadeInSeconds)
            {
                timer += Time.unscaledDeltaTime;
                fadeOverlay.color = new Color(0f, 0f, 0f, 1f - Mathf.Clamp01(timer / fadeInSeconds));
                yield return null;
            }
            fadeOverlay.color = new Color(0f, 0f, 0f, 0f);
            fadeOverlay.raycastTarget = false;
        }

        StartCoroutine(TitleIntro());
        StartCoroutine(SlideInButton(continueButton, 0f));
        StartCoroutine(SlideInButton(newGameButton, buttonStagger));

        yield return new WaitForSecondsRealtime(0.5f);
        SetInteractable(true);
        // 入场期间按钮配色会被重刷，结束补一次禁用态，避免“继续”无存档时看着可点
        if (!continueAvailable) StyleDisabledButton(continueButton);
    }

    private IEnumerator TitleIntro()
    {
        if (titleLogo == null) yield break;

        var rect = titleLogo.rectTransform;
        float timer = 0f;
        while (timer < titleFadeSeconds)
        {
            timer += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(timer / titleFadeSeconds);
            float eased = 1f - Mathf.Pow(1f - t, 3f);
            titleAlpha = eased;
            rect.anchoredPosition = titleHomePosition + new Vector2(0f, titleRise * (1f - eased));
            titleLogo.color = new Color(1f, 1f, 1f, eased * 0.96f);
            if (titlePuddles != null)
            {
                titlePuddles.color = new Color(1f, 1f, 1f, eased * 0.92f);
                titlePuddles.rectTransform.anchoredPosition = puddleHomePosition + new Vector2(0f, titleRise * (1f - eased));
            }
            yield return null;
        }

        titleAlpha = 1f;
        rect.anchoredPosition = titleHomePosition;
        titleLogo.color = new Color(1f, 1f, 1f, 0.96f);
        if (titlePuddles != null)
        {
            titlePuddles.color = new Color(1f, 1f, 1f, 0.92f);
            titlePuddles.rectTransform.anchoredPosition = puddleHomePosition;
        }
    }

    private IEnumerator SlideInButton(Button button, float delay)
    {
        if (button == null) yield break;

        var rect = (RectTransform)button.transform;
        Vector2 home = buttonHomePositions.TryGetValue(button, out Vector2 stored) ? stored : rect.anchoredPosition;

        CanvasGroup group = button.GetComponent<CanvasGroup>();
        if (group == null) group = button.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;

        rect.anchoredPosition = home + new Vector2(0f, -36f);

        if (delay > 0f) yield return new WaitForSecondsRealtime(delay);

        const float duration = 0.45f;
        float timer = 0f;
        while (timer < duration)
        {
            timer += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(timer / duration);
            float eased = 1f - Mathf.Pow(1f - t, 3f);
            group.alpha = eased;
            rect.anchoredPosition = Vector2.LerpUnclamped(home + new Vector2(0f, -36f), home, eased);
            yield return null;
        }

        group.alpha = 1f;
        rect.anchoredPosition = home;
    }

    private void SetInteractable(bool value)
    {
        if (continueButton != null) continueButton.interactable = value && continueAvailable;
        if (newGameButton != null) newGameButton.interactable = value;
    }

    /// 点击后先淡出，再执行真正的场景跳转。
    public void PlayExit(UnityAction onComplete)
    {
        if (exiting) return;
        exiting = true;
        StartCoroutine(ExitRoutine(onComplete));
    }

    private IEnumerator ExitRoutine(UnityAction onComplete)
    {
        if (continueButton != null) continueButton.interactable = false;
        if (newGameButton != null) newGameButton.interactable = false;

        if (fadeOverlay != null)
        {
            fadeOverlay.raycastTarget = true;
            float timer = 0f;
            while (timer < fadeOutSeconds)
            {
                timer += Time.unscaledDeltaTime;
                fadeOverlay.color = new Color(0f, 0f, 0f, Mathf.Clamp01(timer / fadeOutSeconds));
                yield return null;
            }
            fadeOverlay.color = Color.black;
        }

        onComplete?.Invoke();
    }
}
