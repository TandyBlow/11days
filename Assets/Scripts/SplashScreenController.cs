// SplashScreenController.cs
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using System.Collections;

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

    private bool skipping;
    private float startAt;
    private AsyncOperation preload;

    void Awake()
    {
        Camera cam = Camera.main;
        if (cam != null)
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = BackdropColor;
        }
        SetLogoAlpha(0f);
        PreloadNext();
    }

    void Start()
    {
        SetLogoAlpha(0f);
        StartCoroutine(FadeSequence());
    }

    void Update()
    {
        if (skipping || Time.unscaledTime - startAt < 0.12f) return;
        bool skip = Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Space) ||
                    Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Escape);
        if (Input.touchCount > 0 && Input.GetTouch(0).phase == TouchPhase.Began) skip = true;
        if (skip) skipping = true;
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
    }

    private void SetLogoAlpha(float a)
    {
        if (logoImage == null) return;
        var c = logoImage.color;
        c.a = a;
        logoImage.color = c;
    }

    private IEnumerator FadeSequence()
    {
        startAt = Time.unscaledTime;
        yield return FadeAlpha(0f, 1f, fadeInDuration);

        float hold = 0f;
        while (hold < holdDuration && !skipping)
        {
            hold += Time.unscaledDeltaTime;
            yield return null;
        }

        float outDur = skipping ? 0.18f : fadeOutDuration;
        yield return FadeAlpha(1f, 0f, outDur);

        CameFromSplash = true;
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
        while (timer < duration)
        {
            timer += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(timer / Mathf.Max(0.01f, duration));
            k = k * k * (3f - 2f * k);
            SetLogoAlpha(Mathf.Lerp(fromAlpha, toAlpha, k));
            yield return null;
        }
        SetLogoAlpha(toAlpha);
    }
}
