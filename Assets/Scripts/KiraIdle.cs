// KiraIdle.cs
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>琪拉立绘的呼吸与轻微摆动；空闲时收成屏边书签。</summary>
public class KiraIdle : MonoBehaviour
{
    private RectTransform rect;
    public static float LayoutScale = 0.56f;
    public static Vector2 LayoutOffset = Vector2.zero;
    public static float SwayScale = 1f;
    public static bool Freeze;

    private const float ExpandedScale = 0.56f;
    private const float TalkingScale = 0.75f;
    private const float CollapsedScale = 0.34f;
    private const float CollapseDelay = 3f;
    private const float PoseSpeed = 0.9f;
    private const float ClickHoldSeconds = 4f;
    // 静默 3 秒后收成书签；左移与缩放同步
    private static readonly Vector2 CollapseShift = new Vector2(-150f, 0f);

    private enum Pose { Expanded, Collapsing, Collapsed, Expanding }
    private Pose pose;
    private float quietTime;
    private float holdUntil;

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
    }

    private void Update()
    {
        if (rect == null) return;

        if (Freeze)
        {
            rect.anchoredPosition = basePosition + LayoutOffset + CollapseShift * CollapseAmount();
            rect.localScale = baseScale * LayoutScale;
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
    }

    private void UpdatePose()
    {
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
        KiraController kira = KiraController.Instance;
        GameManager gm = GameManager.Instance;
        bool finale = gm != null && gm.CurrentState == GameState.Finale;
        bool building = (gm != null && gm.CurrentState == GameState.Building)
            || (BuildManager.Instance != null && BuildManager.Instance.IsInDemolishMode);
        // Build 状态气泡会被强制隐藏，看两个可见性
        bool talking = !finale && kira != null
            && (kira.SpeechBubbleVisible
                || (kira.SuggestionKiraVisual != null && kira.SuggestionKiraVisual.activeSelf));
        bool hover = !finale && !building && Application.isFocused && IsPointerOverKira(kira);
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

    // 0=常态，1=收起；偏移与缩放同步
    private static float CollapseAmount()
    {
        return Mathf.Clamp01(Mathf.InverseLerp(ExpandedScale, CollapsedScale, LayoutScale));
    }

    // Overlay 画布：camera 传 null
    private static bool IsPointerOverKira(KiraController kira)
    {
        if (kira == null) return false;
        Vector2 pointer = Input.mousePosition;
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
