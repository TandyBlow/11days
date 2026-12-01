// KiraIdle.cs
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>琪拉立绘的呼吸与轻微摆动，避免整块 UI 像贴纸。</summary>
public class KiraIdle : MonoBehaviour
{
    private RectTransform rect;
    private Vector2 basePosition;
    private Vector3 baseScale;
    private float phase;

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
        phase = Random.Range(0f, 10f);
    }

    private void Update()
    {
        if (rect == null) return;
        float t = Time.unscaledTime * 0.55f + phase;
        rect.anchoredPosition = basePosition + new Vector2(Mathf.Sin(t * 0.6f) * 2.2f, Mathf.Sin(t) * 4.5f);
        float breathe = 1f + Mathf.Sin(t) * 0.0035f;
        rect.localScale = new Vector3(baseScale.x, baseScale.y * breathe, baseScale.z);
    }
}
