// SplashScreenController.cs
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using System.Collections;

public class SplashScreenController : MonoBehaviour
{
    [SerializeField]
    private Image logoImage;

    [SerializeField]
    private string nextSceneName = "MainMenu_Waterline";

    [SerializeField]
    private float fadeInDuration = 0.5f;

    [SerializeField]
    private float fadeOutDuration = 0.35f;

    [SerializeField]
    private float holdDuration = 0.85f;

    private static readonly Color SeaColor = new Color(0.55f, 0.76f, 0.92f, 1f);
    private bool skipping;
    private float startAt;

    void Start()
    {
        if (logoImage != null)
        {
            var c = logoImage.color;
            c.a = 0f;
            logoImage.color = c;
        }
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

    private IEnumerator FadeSequence()
    {
        startAt = Time.unscaledTime;
        yield return Fade(logoImage, 0f, 1f, fadeInDuration);

        float hold = 0f;
        while (hold < holdDuration && !skipping)
        {
            hold += Time.unscaledDeltaTime;
            yield return null;
        }

        float outDur = skipping ? 0.18f : fadeOutDuration;
        yield return Fade(logoImage, 1f, 0f, outDur, true);
        string target = !string.IsNullOrEmpty(nextSceneName) && Application.CanStreamedLevelBeLoaded(nextSceneName)
            ? nextSceneName : "MainMenu_Waterline";
        if (!Application.CanStreamedLevelBeLoaded(target)) target = "MainMenu_Waterline";
        SceneManager.LoadScene(target);
    }

    private IEnumerator Fade(Image image, float fromAlpha, float toAlpha, float duration, bool seaIn = false)
    {
        Camera cam = Camera.main;
        Color camStart = cam != null ? cam.backgroundColor : Color.black;
        float timer = 0f;
        while (timer < duration)
        {
            timer += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(timer / duration);
            if (image != null)
            {
                var c = image.color;
                c.a = Mathf.Lerp(fromAlpha, toAlpha, k);
                image.color = c;
            }
            if (seaIn && cam != null) cam.backgroundColor = Color.Lerp(camStart, SeaColor, k * k);
            yield return null;
        }
        if (image != null)
        {
            var c = image.color;
            c.a = toAlpha;
            image.color = c;
        }
    }
}
