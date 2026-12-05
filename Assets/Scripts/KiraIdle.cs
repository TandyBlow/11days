// KiraIdle.cs
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>琪拉立绘的呼吸与轻微摆动，避免整块 UI 像贴纸。</summary>
public class KiraIdle : MonoBehaviour
{
    private RectTransform rect;
    public static float LayoutScale = 0.56f;
    public static Vector2 LayoutOffset = Vector2.zero;
    public static float SwayScale = 1f;
    public static bool Freeze;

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
    }

    private void Update()
    {
        if (rect == null) return;

        // 常态 0.56；说话/建议时回到 0.75，别再一直占满左半屏
        KiraController kira = KiraController.Instance;
        bool talking = kira != null && (kira.SpeechBubbleVisible || kira.IsSpeaking);
        LayoutScale = Mathf.MoveTowards(LayoutScale, talking ? 0.75f : 0.56f, Time.unscaledDeltaTime * 0.9f);
        if (Freeze)
        {
            rect.anchoredPosition = basePosition + LayoutOffset;
            rect.localScale = baseScale * LayoutScale;
            return;
        }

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

        rect.anchoredPosition = position + LayoutOffset;
        float breathe = 1f + Mathf.Sin(t) * 0.0035f * SwayScale;
        rect.localScale = new Vector3(baseScale.x * LayoutScale, baseScale.y * breathe * LayoutScale, baseScale.z * LayoutScale);
    }
}
