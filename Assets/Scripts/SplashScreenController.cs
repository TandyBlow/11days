// SplashScreenController.cs
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class SplashScreenController : MonoBehaviour
{
    // 与 ProjectSettings 里 Unity 启动画面背景色一致，避免灰→黑/蓝跳变
    public static readonly Color BackdropColor = new Color(0.13725491f, 0.12156863f, 0.1254902f, 1f);
    public static bool CameFromSplash;

    [SerializeField]
    private Image logoImage;

    [SerializeField]
    private string nextSceneName = "MainMenu_Waterline";

    [SerializeField]
    private float fadeInDuration = 0.6f;

    [SerializeField]
    private float fadeOutDuration = 0.6f;

    [SerializeField]
    private float holdDuration = 0.8f;

    private const float MaxDt = 0.05f;
    private const float SkipLock = 0.5f;
    private const float SkipAfterFull = 0.15f;
    private const float SkipFade = 0.18f;

    private struct Sample { public float t; public float alpha; public bool visible; }
    private struct EventRow { public float t; public string name; public float alpha; public bool visible; }

    private bool skipping;
    private float skipFromAlpha;
    private float sceneTime;
    private float logoAlpha;
    private float logoFullAt = -1f;
    private AsyncOperation preload;
    private readonly List<Sample> samples = new List<Sample>(600);
    private readonly List<EventRow> events = new List<EventRow>(16);
    private string timelinePath;
    private bool timelineResolved;
    private bool timelineWritten;

    void Awake()
    {
        Camera cam = Camera.main;
        if (cam != null)
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = BackdropColor;
        }
        EnsureBackdrop();
        SetLogoAlpha(0f);
        ResolveTimelinePath();
        // 预加载移到首帧后：首个场景 Awake 内 LoadSceneAsync 会立刻激活目标场景
    }

    void Start()
    {
        SetLogoAlpha(0f);
        LogEvent("scene_start");
        StartCoroutine(FadeSequence());
    }

    void Update()
    {
        float dt = Mathf.Min(Time.unscaledDeltaTime, MaxDt);
        sceneTime += dt;
        samples.Add(new Sample { t = sceneTime, alpha = logoAlpha, visible = logoAlpha > 0.01f });
        if (skipping) return;
        if (sceneTime < SkipLock || logoFullAt < 0f || sceneTime - logoFullAt < SkipAfterFull) return;
        bool skip = Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Space) ||
                    Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Escape);
        if (Input.touchCount > 0 && Input.GetTouch(0).phase == TouchPhase.Began) skip = true;
        if (!skip) return;
        skipping = true;
        skipFromAlpha = logoAlpha;
        LogEvent("skip");
    }

    private void OnDestroy()
    {
        WriteTimeline();
    }

    private void EnsureBackdrop()
    {
        Transform parent = logoImage != null ? logoImage.transform.parent : null;
        if (parent == null) return;
        var go = new GameObject("Backdrop", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        rt.SetAsFirstSibling();
        var img = go.GetComponent<Image>();
        img.color = BackdropColor;
        img.raycastTarget = false;
    }

    private string ResolveTarget()
    {
        string target = !string.IsNullOrEmpty(nextSceneName) ? nextSceneName : "MainMenu_Waterline";
        if (!Application.CanStreamedLevelBeLoaded(target)) target = "MainMenu_Waterline";
        return target;
    }

    private void PreloadNext()
    {
        string target = ResolveTarget();
        if (!Application.CanStreamedLevelBeLoaded(target)) return;
        preload = SceneManager.LoadSceneAsync(target);
        if (preload != null) preload.allowSceneActivation = false;
        Debug.Log("[Splash] preload target=" + target + " op=" + (preload != null) + " done=" + (preload != null && preload.isDone));
    }

    private void SetLogoAlpha(float a)
    {
        logoAlpha = Mathf.Clamp01(a);
        if (logoImage == null) return;
        var c = logoImage.color;
        c.a = logoAlpha;
        logoImage.color = c;
    }

    private void LogEvent(string name)
    {
        bool vis = logoAlpha > 0.01f;
        events.Add(new EventRow { t = sceneTime, name = name, alpha = logoAlpha, visible = vis });
        Debug.Log($"[Splash] {name} t={sceneTime:F3} alpha={logoAlpha:F3} visible={(vis ? 1 : 0)}");
    }

    private static void Mark(string name)
    {
        try { MobileUIR5.R123FrameRecorder.Mark(name); } catch { }
    }

    private IEnumerator FadeSequence()
    {
        yield return null;
        LogEvent("first_frame");
        Mark("splash_start");
        PreloadNext();

        LogEvent("fadein_start");
        yield return FadeAlpha(0f, 1f, fadeInDuration);
        SetLogoAlpha(1f);
        logoFullAt = sceneTime;
        LogEvent("logo_full");
        Mark("splash_logo_full");

        LogEvent("hold_start");
        float hold = 0f;
        while (hold < holdDuration && !skipping)
        {
            hold += Mathf.Min(Time.unscaledDeltaTime, MaxDt);
            yield return null;
        }

        LogEvent("fadeout_start");
        Mark("splash_fadeout_start");
        yield return FadeOutPhase();
        LogEvent("logo_zero");

        CameFromSplash = true;
        LogEvent("activate");
        Mark("splash_done");
        WriteTimeline();
        if (preload != null)
        {
            preload.allowSceneActivation = true;
            yield break;
        }
        string target = ResolveTarget();
        if (Application.CanStreamedLevelBeLoaded(target)) SceneManager.LoadScene(target);
    }

    private IEnumerator FadeAlpha(float fromAlpha, float toAlpha, float duration)
    {
        float timer = 0f;
        float dur = Mathf.Max(0.01f, duration);
        while (timer < dur)
        {
            timer += Mathf.Min(Time.unscaledDeltaTime, MaxDt);
            float k = Mathf.Clamp01(timer / dur);
            k = k * k * (3f - 2f * k);
            SetLogoAlpha(Mathf.Lerp(fromAlpha, toAlpha, k));
            yield return null;
        }
        SetLogoAlpha(toAlpha);
    }

    private IEnumerator FadeOutPhase()
    {
        float from = skipping ? skipFromAlpha : logoAlpha;
        float dur = Mathf.Max(0.01f, skipping ? SkipFade : fadeOutDuration);
        float timer = 0f;
        while (timer < dur)
        {
            if (skipping && dur > SkipFade + 0.0001f)
            {
                from = logoAlpha;
                dur = SkipFade;
                timer = 0f;
            }
            timer += Mathf.Min(Time.unscaledDeltaTime, MaxDt);
            float k = Mathf.Clamp01(timer / dur);
            k = k * k * (3f - 2f * k);
            SetLogoAlpha(Mathf.Lerp(from, 0f, k));
            yield return null;
        }
        SetLogoAlpha(0f);
    }

    private void ResolveTimelinePath()
    {
        if (timelineResolved) return;
        timelineResolved = true;
        try
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "-r123splashlog") { timelinePath = args[i + 1]; return; }
            }
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "-r123record") { timelinePath = Path.Combine(args[i + 1], "splash_timeline.csv"); return; }
            }
        }
        catch { timelinePath = null; }
    }

    private void WriteTimeline()
    {
        if (timelineWritten) return;
        ResolveTimelinePath();
        if (string.IsNullOrEmpty(timelinePath)) return;
        timelineWritten = true;
        try
        {
            string dir = Path.GetDirectoryName(timelinePath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
            var inv = CultureInfo.InvariantCulture;
            var sb = new StringBuilder();
            sb.Append("t_rel,event,alpha,logo_visible\n");
            int ei = 0;
            for (int i = 0; i < samples.Count; i++)
            {
                var s = samples[i];
                while (ei < events.Count && events[ei].t <= s.t)
                {
                    var ev = events[ei++];
                    sb.Append(ev.t.ToString("F3", inv)).Append(',').Append(ev.name).Append(',')
                      .Append(ev.alpha.ToString("F3", inv)).Append(',').Append(ev.visible ? '1' : '0').Append('\n');
                }
                sb.Append(s.t.ToString("F3", inv)).Append(",,")
                  .Append(s.alpha.ToString("F3", inv)).Append(',').Append(s.visible ? '1' : '0').Append('\n');
            }
            while (ei < events.Count)
            {
                var ev = events[ei++];
                sb.Append(ev.t.ToString("F3", inv)).Append(',').Append(ev.name).Append(',')
                  .Append(ev.alpha.ToString("F3", inv)).Append(',').Append(ev.visible ? '1' : '0').Append('\n');
            }
            File.WriteAllText(timelinePath, sb.ToString(), new UTF8Encoding(false));
        }
        catch { }
    }
}
