// KiraIdle.cs
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>琪拉立绘的呼吸与轻微摆动；空闲时收成屏边书签。</summary>
public class KiraIdle : MonoBehaviour
{
    private RectTransform rect;
    public static float LayoutScale = 0.56f;
    public static Vector2 LayoutOffset = Vector2.zero;
    public static float SwayScale = 1f;
    public static bool Freeze;
    /// <summary>测试用：忽略真实鼠标位置，避免测试机光标停在立绘上。</summary>
    public static bool IgnorePointerForTest;

    private const float ExpandedScale = 0.56f;
    private const float TalkingScale = 0.75f;
    private const float CollapsedScale = 0.34f;
    private const float CollapseDelay = 3f;
    private const float PoseSpeed = 0.9f;
    private const float ClickHoldSeconds = 4f;
    // 静默 3 秒后整块移出屏幕，只留屏边头像书签
    private static readonly Vector2 CollapseShift = new Vector2(-240f, 0f);

    private enum Pose { Expanded, Collapsing, Collapsed, Expanding }
    private Pose pose;
    private float quietTime;
    private float holdUntil;

    private RectTransform bookmark;
    private Image bookmarkHead;
    private static Sprite headSprite;

    private Vector2 basePosition;
    private Vector3 baseScale;
    private float phase;
    private float nextGlitch;
    private float glitchEnd;
    private Vector2 glitchOffset;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        SceneManager.sceneLoaded += (scene, mode) =>
        {
            if (scene.name != "SampleScene") return;
            Attach();
        };
        if (SceneManager.GetActiveScene().name == "SampleScene") Attach();
    }

    private static void Attach()
    {
        var kira = GameObject.Find("Kira");
        if (kira == null) return;
        var rt = kira.transform as RectTransform;
        if (rt != null && kira.GetComponent<KiraIdle>() == null) kira.AddComponent<KiraIdle>();
    }

    private void Start()
    {
        rect = transform as RectTransform;
        if (rect == null) return;
        basePosition = rect.anchoredPosition;
        baseScale = rect.localScale;
        baseScale.x = Mathf.Abs(baseScale.x);
        phase = Random.Range(0f, 10f);
        Freeze = false;
        SwayScale = 1f;
        LayoutScale = ExpandedScale; // 测试与布局依赖 0.56
        pose = Pose.Expanded;
        quietTime = 0f;
        holdUntil = 0f;
        BuildBookmark();
    }

    private void OnDisable()
    {
        if (bookmark != null) bookmark.gameObject.SetActive(false);
    }

    private void Update()
    {
        if (rect == null) return;

        if (Freeze)
        {
            rect.anchoredPosition = basePosition + LayoutOffset + CollapseShift * CollapseAmount();
            rect.localScale = baseScale * LayoutScale;
            UpdateBookmark();
            return;
        }

        UpdatePose();
        Vector2 collapse = CollapseShift * CollapseAmount();

        float t = Time.unscaledTime * 0.55f + phase;
        Vector2 position = basePosition
            + new Vector2(Mathf.Sin(t * 0.6f) * 2.2f, Mathf.Sin(t) * 4.5f) * SwayScale;

        // 第 5 天起，立绘会有极短暂的错位；频率随天数变高，台词不改
        GameManager gm = GameManager.Instance;
        if (gm != null && gm.day >= 5)
        {
            float now = Time.unscaledTime;
            if (now >= nextGlitch)
            {
                glitchEnd = now + Random.Range(0.05f, 0.14f);
                glitchOffset = new Vector2(Random.Range(-2.6f, 2.6f), Random.Range(-1.4f, 1.4f));
                float gap = Mathf.Max(3.5f, 10f - (gm.day - 5) * 1.4f);
                nextGlitch = now + Random.Range(gap * 0.7f, gap * 1.3f);
            }
            if (now < glitchEnd) position += glitchOffset;
        }

        rect.anchoredPosition = position + LayoutOffset + collapse;
        float breathe = 1f + Mathf.Sin(t) * 0.0035f * SwayScale;
        rect.localScale = new Vector3(baseScale.x * LayoutScale, baseScale.y * breathe * LayoutScale, baseScale.z * LayoutScale);
        UpdateBookmark();
    }

    private void UpdatePose()
    {
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
        KiraController kira = KiraController.Instance;
        GameManager gm = GameManager.Instance;
        bool finale = gm != null && gm.CurrentState == GameState.Finale;
        bool building = (gm != null && gm.CurrentState == GameState.Building)
            || BuildMenuUI.IsAnyMenuOpen
            || (BuildManager.Instance != null && (BuildManager.Instance.IsInDemolishMode || BuildManager.Instance.IsInMoveMode));
        // Build 状态气泡会被强制隐藏，看两个可见性
        bool talking = !finale && kira != null
            && (kira.SpeechBubbleVisible
                || (kira.SuggestionKiraVisual != null && kira.SuggestionKiraVisual.activeSelf));
        bool hover = !IgnorePointerForTest && !finale && !building
            && Application.isFocused && IsPointerOverKira(kira);
        if (hover && Input.GetMouseButtonDown(0))
            holdUntil = Time.unscaledTime + ClickHoldSeconds;
        // 建造/拆除时强制收起，避免挡住左侧格子
        bool wantExpanded = !building
            && (talking || hover || (!finale && Time.unscaledTime < holdUntil));

        switch (pose)
        {
            case Pose.Expanded:
                LayoutScale = Mathf.MoveTowards(LayoutScale,
                    talking ? TalkingScale : ExpandedScale, dt * PoseSpeed);
                quietTime = wantExpanded ? 0f : quietTime + dt;
                if (quietTime >= (building ? 0f : CollapseDelay))
                {
                    pose = Pose.Collapsing;
                    quietTime = 0f;
                }
                break;
            case Pose.Collapsing:
                LayoutScale = Mathf.MoveTowards(LayoutScale, CollapsedScale,
                    dt * (building ? PoseSpeed * 4f : PoseSpeed));
                if (wantExpanded) pose = Pose.Expanding;
                else if (LayoutScale <= CollapsedScale + 0.001f) pose = Pose.Collapsed;
                break;
            case Pose.Collapsed:
                LayoutScale = CollapsedScale;
                if (wantExpanded) pose = Pose.Expanding;
                break;
            case Pose.Expanding:
            {
                if (building) { pose = Pose.Collapsing; break; }
                float target = talking ? TalkingScale : ExpandedScale;
                LayoutScale = Mathf.MoveTowards(LayoutScale, target, dt * PoseSpeed);
                if (Mathf.Abs(LayoutScale - target) <= 0.001f)
                {
                    pose = Pose.Expanded;
                    quietTime = 0f;
                }
                break;
            }
        }
    }

    private void UpdateBookmark()
    {
        if (bookmark == null) BuildBookmark();
        if (bookmark == null) return;
        // 跟随 Day1Composition 的布局偏移，保持和头部同高
        bookmark.anchoredPosition = new Vector2(58f + LayoutOffset.x, 292f + LayoutOffset.y);
        KiraController kira = KiraController.Instance;
        if (bookmarkHead != null && kira != null) bookmarkHead.color = kira.CurrentTint;
        bool finale = GameManager.Instance != null && GameManager.Instance.CurrentState == GameState.Finale;
        bool show = !finale && LayoutScale <= 0.35f;
        if (bookmark.gameObject.activeSelf != show) bookmark.gameObject.SetActive(show);
    }

    // 收起态只露这枚完整头像书签；点击或悬停再展开
    private void BuildBookmark()
    {
        if (bookmark != null) return;
        KiraController kira = KiraController.Instance;
        Sprite portrait = kira != null ? kira.PortraitSprite : null;
        if (portrait == null) return;
        if (headSprite == null) headSprite = CreateHeadSprite(portrait);

        Transform parent = UIManager.Instance != null ? UIManager.Instance.InGameUIParent : rect.parent;
        var root = UiKit.CreateRect("KiraBookmark", parent);
        root.anchorMin = root.anchorMax = new Vector2(0f, 0f);
        root.pivot = new Vector2(0.5f, 0.5f);
        root.anchoredPosition = new Vector2(58f, 292f);
        root.sizeDelta = new Vector2(104f, 128f);
        var bg = UiKit.AddImage(root, UiKit.PanelSprite, UiKit.Cream, true);
        bg.type = Image.Type.Sliced;

        var border = UiKit.CreateRect("Border", root);
        border.sizeDelta = new Vector2(94f, 118f);
        UiKit.AddImage(border, UiKit.InsetSprite, new Color(1f, 1f, 1f, 0.35f));

        var headRt = UiKit.CreateRect("Head", root);
        headRt.sizeDelta = new Vector2(92f, 92f);
        headRt.anchoredPosition = new Vector2(0f, 12f);
        var head = headRt.gameObject.AddComponent<Image>();
        head.sprite = headSprite;
        head.preserveAspect = true;
        head.raycastTarget = false;
        bookmarkHead = head;

        UiKit.CreateText(root, "Label", "琪拉", 15f, new Vector2(0f, -50f),
            new Vector2(80f, 22f), UiKit.Ink);

        var btn = root.gameObject.AddComponent<Button>();
        btn.targetGraphic = bg;
        btn.onClick.AddListener(() => { holdUntil = Time.unscaledTime + ClickHoldSeconds; });

        bookmark = root;
        root.SetAsLastSibling();
        root.gameObject.SetActive(false);
    }

    // 立绘 649x1009 的头部像素框 (182,729,270,270)，按比例换算，完整保留头发
    private static Sprite CreateHeadSprite(Sprite portrait)
    {
        Rect tr = portrait.textureRect;
        float px = tr.x + tr.width * (182f / 649f);
        float py = tr.y + tr.height * (729f / 1009f);
        float size = tr.width * (270f / 649f);
        var r = new Rect(px, py, size, size);
        r.x = Mathf.Clamp(r.x, 0f, Mathf.Max(0f, portrait.texture.width - r.width));
        r.y = Mathf.Clamp(r.y, 0f, Mathf.Max(0f, portrait.texture.height - r.height));
        Sprite sprite = Sprite.Create(portrait.texture, r, new Vector2(0.5f, 0.5f), 100f, 0,
            SpriteMeshType.FullRect);
        sprite.hideFlags = HideFlags.DontSave;
        return sprite;
    }

    // 0=常态，1=收起；偏移与缩放同步
    private static float CollapseAmount()
    {
        return Mathf.Clamp01(Mathf.InverseLerp(ExpandedScale, CollapsedScale, LayoutScale));
    }

    // Overlay 画布：camera 传 null；收起时书签也算琪拉本体
    private bool IsPointerOverKira(KiraController kira)
    {
        if (kira == null) return false;
        Vector2 pointer = Input.mousePosition;
        if (bookmark != null && bookmark.gameObject.activeInHierarchy
            && RectTransformUtility.RectangleContainsScreenPoint(bookmark, pointer, null))
            return true;
        return ScreenContains(kira.NormalKiraVisual, pointer)
            || ScreenContains(kira.SuggestionKiraVisual, pointer);
    }

    private static bool ScreenContains(GameObject visual, Vector2 screenPoint)
    {
        if (visual == null || !visual.activeInHierarchy) return false;
        return RectTransformUtility.RectangleContainsScreenPoint(
            (RectTransform)visual.transform, screenPoint, null);
    }
}
