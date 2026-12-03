// FlashbackPresentation.cs
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 闪回专用叠层：暗角、颗粒、尘埃/花瓣/余烬。
/// 排序在 UI 画布之下（-1），所以换日用的黑屏仍然能盖住它。
/// </summary>
public class FlashbackPresentation : MonoBehaviour
{
    public static FlashbackPresentation Instance { get; private set; }

    private CanvasGroup group;
    private Image vignette;
    private Image grain;
    private Image flash;
    private TextMeshProUGUI caption;
    private readonly List<Image> motes = new List<Image>();
    private float moteRise;
    private Color moteColor;
    private float vignetteBaseAlpha;
    private bool showing;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        SceneManager.sceneLoaded += (scene, mode) =>
        {
            if (scene.name != "SampleScene") return;
            if (Instance == null) Create();
        };
        if (SceneManager.GetActiveScene().name == "SampleScene") Create();
    }

    private static void Create()
    {
        var go = new GameObject("[FlashbackPresentation]");
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = -1;
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        go.AddComponent<GraphicRaycaster>();
        go.AddComponent<FlashbackPresentation>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        group = gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.interactable = false;
        group.blocksRaycasts = false;

        var vignetteRT = UiKit.CreateRect("Vignette", transform);
        vignetteRT.anchorMin = Vector2.zero;
        vignetteRT.anchorMax = Vector2.one;
        vignetteRT.offsetMin = Vector2.zero;
        vignetteRT.offsetMax = Vector2.zero;
        vignette = UiKit.AddImage(vignetteRT, MakeVignetteSprite(), new Color(0f, 0f, 0f, 0.5f));
        vignette.raycastTarget = false;

        var grainRT = UiKit.CreateRect("Grain", transform);
        grainRT.sizeDelta = new Vector2(2100f, 1200f);
        grain = UiKit.AddImage(grainRT, MakeGrainSprite(), new Color(1f, 1f, 1f, 0.05f));
        grain.raycastTarget = false;

        for (int i = 0; i < 18; i++)
        {
            var rt = UiKit.CreateRect("Mote" + i, transform);
            rt.sizeDelta = Vector2.one * Random.Range(4f, 11f);
            var img = UiKit.AddImage(rt, UiKit.DotSprite, new Color(1f, 1f, 1f, 0f));
            img.raycastTarget = false;
            motes.Add(img);
        }

        var flashRT = UiKit.CreateRect("Flash", transform);
        flashRT.anchorMin = Vector2.zero;
        flashRT.anchorMax = Vector2.one;
        flashRT.offsetMin = Vector2.zero;
        flashRT.offsetMax = Vector2.zero;
        flash = UiKit.AddImage(flashRT, null, new Color(1f, 1f, 1f, 0f));
        flash.raycastTarget = false;

        caption = UiKit.CreateText(transform, "Caption", "", 27f, new Vector2(0f, -360f),
            new Vector2(1200f, 40f), new Color(0.95f, 0.9f, 0.8f));
        caption.enableWordWrapping = false;
    }

    public void Begin(int day)
    {
        if (Instance != this) return;
        showing = true;
        StopAllCoroutines();
        // 三个闪回各留一句关于木牌的线索，串到第十日的反转
        if (caption != null)
        {
            caption.text = day >= 8
                ? "她拦住你，不只是为了岛。"
                : day >= 6
                    ? "木牌上的字，是她一笔一笔写的。"
                    : "那天的风里，有木牌被吹动的声音。";
        }

        bool fire = day >= 8;
        moteColor = day >= 8 ? new Color(1f, 0.45f, 0.22f)
                  : day >= 6 ? new Color(0.68f, 0.76f, 0.7f)
                  : new Color(1f, 0.9f, 0.82f);
        moteRise = day >= 6 ? 1f : -1f;
        vignetteBaseAlpha = fire ? 0.62f : 0.5f;
        vignette.color = new Color(0f, 0f, 0f, vignetteBaseAlpha);
        grain.color = new Color(1f, 1f, 1f, fire ? 0.07f : 0.045f);

        for (int i = 0; i < motes.Count; i++)
        {
            var img = motes[i];
            img.color = new Color(moteColor.r, moteColor.g, moteColor.b, Random.Range(0.08f, 0.3f));
            img.rectTransform.sizeDelta = Vector2.one * Random.Range(4f, 12f);
            img.rectTransform.anchoredPosition = new Vector2(Random.Range(-960f, 960f), Random.Range(-540f, 540f));
        }

        StartCoroutine(FadeGroup(1f, 0.55f));
        StartCoroutine(FlashRoutine());
    }

    public void End()
    {
        if (!showing) return;
        showing = false;
        StopAllCoroutines();
        StartCoroutine(FadeOutRoutine());
    }

    private IEnumerator FadeOutRoutine()
    {
        yield return FadeGroup(0f, 0.45f);
        foreach (var mote in motes) mote.color = new Color(moteColor.r, moteColor.g, moteColor.b, 0f);
    }

    private IEnumerator FlashRoutine()
    {
        flash.color = new Color(1f, 0.97f, 0.9f, 0.32f);
        float t = 0f;
        while (t < 0.7f)
        {
            t += Time.unscaledDeltaTime;
            flash.color = new Color(1f, 0.97f, 0.9f, Mathf.Lerp(0.32f, 0f, Mathf.Clamp01(t / 0.7f)));
            yield return null;
        }
    }

    private IEnumerator FadeGroup(float target, float duration)
    {
        float start = group.alpha;
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            group.alpha = Mathf.Lerp(start, target, Mathf.Clamp01(t / duration));
            yield return null;
        }
        group.alpha = target;
    }

    private void Update()
    {
        if (!showing) return;
        float dt = Time.unscaledDeltaTime;

        // 颗粒逐帧抖动，不追求平滑
        grain.rectTransform.anchoredPosition = new Vector2(Random.Range(-8f, 8f), Random.Range(-8f, 8f));
        grain.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Random.Range(-0.35f, 0.35f));
        vignette.color = new Color(0f, 0f, 0f, vignetteBaseAlpha + Mathf.Sin(Time.unscaledTime * 0.8f) * 0.03f);

        for (int i = 0; i < motes.Count; i++)
        {
            RectTransform rt = motes[i].rectTransform;
            Vector2 p = rt.anchoredPosition;
            p.y += moteRise * (8f + (i % 5) * 4f) * dt;
            p.x += Mathf.Sin(Time.unscaledTime * 0.4f + i) * 10f * dt;
            if (p.y > 560f) { p.y = -560f; p.x = Random.Range(-960f, 960f); }
            if (p.y < -560f) { p.y = 560f; p.x = Random.Range(-960f, 960f); }
            rt.anchoredPosition = p;
        }
    }

    private static Sprite MakeVignetteSprite()
    {
        const int size = 256;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f;
                float dy = (y + 0.5f) / size * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx * 0.85f + dy * dy) / 1.25f;
                float a = Mathf.SmoothStep(0.28f, 1f, d);
                px[y * size + x] = new Color(0f, 0f, 0f, a);
            }
        }
        tex.SetPixels32(px);
        tex.Apply(false, false);
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    private static Sprite MakeGrainSprite()
    {
        const int size = 128;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[size * size];
        for (int i = 0; i < px.Length; i++)
        {
            byte v = (byte)Random.Range(90, 220);
            px[i] = new Color32(v, v, v, (byte)Random.Range(10, 34));
        }
        tex.SetPixels32(px);
        tex.Apply(false, false);
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }
}
