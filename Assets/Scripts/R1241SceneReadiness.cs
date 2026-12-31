// R1241SceneReadiness.cs
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// R12.4.1 场景可见性门：#2 菜单转场与 #4 跳过序章共用，场景真正就绪才露画面
public static class R1241Readiness
{
    private static int islandAppliedScene = -1;
    public static bool SampleSceneReady;
    public static bool PrologueReady;
    public static int SampleReadyFrame;

    // 按场景实例句柄判定，避免探针与岛面回调顺序互相清旗
    public static bool IslandApplied
    {
        get { return islandAppliedScene != -1 && islandAppliedScene == SceneManager.GetActiveScene().handle; }
    }

    public static void MarkIslandApplied()
    {
        islandAppliedScene = SceneManager.GetActiveScene().handle;
    }

    public static void ResetForScene(string sceneName)
    {
        if (sceneName == "SampleScene")
        {
            SampleSceneReady = false;
            SampleReadyFrame = -1;
        }
        else if (sceneName == "Prologue")
        {
            PrologueReady = false;
        }
    }

    public static bool IsReady(string sceneName)
    {
        if (sceneName == "Prologue") return PrologueReady;
        if (sceneName == "SampleScene") return SampleSceneReady;
        return true;
    }

    public static void ResetAll()
    {
        islandAppliedScene = -1;
        SampleSceneReady = false;
        PrologueReady = false;
        SampleReadyFrame = -1;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void OnDomainLoad() { ResetAll(); }
}

// 跨场景黑幕：sortingOrder 高于 PrologueHost(5000)，场景激活与首帧全程不透明
public static class R1241Curtain
{
    private static Image cover;
    private static Canvas canvas;
    private static R1241CurtainHost host;

    public static bool Visible => cover != null && cover.gameObject.activeSelf && cover.color.a > 0.001f;
    public static float Alpha => cover != null ? cover.color.a : 0f;
    public static bool Blocking => cover != null && cover.gameObject.activeSelf && cover.raycastTarget;

    private static void Ensure()
    {
        if (cover != null) return;
        var go = new GameObject("[R1241Curtain]");
        Object.DontDestroyOnLoad(go);
        canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 6500;
        go.AddComponent<GraphicRaycaster>();
        var imgGo = new GameObject("Cover", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        imgGo.transform.SetParent(go.transform, false);
        var rt = (RectTransform)imgGo.transform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        cover = imgGo.GetComponent<Image>();
        cover.color = new Color(0f, 0f, 0f, 0f);
        cover.raycastTarget = false;
        host = go.AddComponent<R1241CurtainHost>();
    }

    public static void Show(float alpha, bool block)
    {
        Ensure();
        if (!cover.gameObject.activeSelf) cover.gameObject.SetActive(true);
        cover.color = new Color(0f, 0f, 0f, Mathf.Clamp01(alpha));
        cover.raycastTarget = block;
        host.StopFade();
    }

    public static void HideImmediate()
    {
        if (cover == null) return;
        if (host != null) host.StopFade();
        cover.color = new Color(0f, 0f, 0f, 0f);
        cover.raycastTarget = false;
        if (cover.gameObject.activeSelf) cover.gameObject.SetActive(false);
    }

    public static void FadeOut(float seconds)
    {
        Ensure();
        host.StartFade(Mathf.Max(0f, seconds));
    }

    // 等目标场景标记就绪再撤幕；timeout 仅作异常兜底
    public static void HoldUntilReady(string sceneName, float fadeSeconds, float timeout)
    {
        Ensure();
        host.StartHold(sceneName, Mathf.Max(0f, fadeSeconds), timeout);
    }

    internal static Image CoverImage => cover;
    internal static void ApplyAlpha(float a, bool block)
    {
        if (cover == null) return;
        if (a > 0.001f && !cover.gameObject.activeSelf) cover.gameObject.SetActive(true);
        cover.color = new Color(0f, 0f, 0f, Mathf.Clamp01(a));
        cover.raycastTarget = block;
        if (a <= 0.001f && cover.gameObject.activeSelf) cover.gameObject.SetActive(false);
    }
}

public class R1241CurtainHost : MonoBehaviour
{
    private Coroutine routine;
    private string waitScene;
    private float fadeDur;
    private float waitTimeout;

    public void StopFade()
    {
        if (routine != null) { StopCoroutine(routine); routine = null; }
        waitScene = null;
    }

    public void StartFade(float seconds)
    {
        StopFade();
        routine = StartCoroutine(FadeRoutine(seconds, 1f));
    }

    public void StartHold(string sceneName, float seconds, float timeout)
    {
        StopFade();
        waitScene = sceneName;
        fadeDur = seconds;
        waitTimeout = timeout;
        routine = StartCoroutine(HoldRoutine());
    }

    private IEnumerator HoldRoutine()
    {
        float t = 0f;
        while (!R1241Readiness.IsReady(waitScene) && t < waitTimeout)
        {
            t += Time.unscaledDeltaTime;
            yield return null;
        }
        if (!R1241Readiness.IsReady(waitScene))
            Debug.LogWarning("[R1241Curtain] ready timeout scene=" + waitScene + " after " + t.ToString("0.0") + "s");
        R1241Curtain.ApplyAlpha(1f, true);
        routine = null;
        yield return FadeRoutine(fadeDur, 1f);
    }

    private IEnumerator FadeRoutine(float seconds, float from)
    {
        float t = 0f;
        while (t < seconds)
        {
            t += Time.unscaledDeltaTime;
            float k = seconds <= 0f ? 1f : Mathf.Clamp01(t / seconds);
            k = k * k * (3f - 2f * k);
            R1241Curtain.ApplyAlpha(Mathf.Lerp(from, 0f, k), k < 0.98f);
            yield return null;
        }
        R1241Curtain.ApplyAlpha(0f, false);
    }
}

// SampleScene 就绪探针：R52 岛面已应用 + GameManager 已初始化 + 首帧渲染完成
public class R1241SampleSceneProbe : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        SceneManager.sceneLoaded += (scene, mode) =>
        {
            R1241Readiness.ResetForScene(scene.name);
            if (scene.name == "SampleScene" && FindObjectOfType<R1241SampleSceneProbe>() == null)
                new GameObject("[R1241SampleReadyProbe]").AddComponent<R1241SampleSceneProbe>();
        };
        if (SceneManager.GetActiveScene().name == "SampleScene" && FindObjectOfType<R1241SampleSceneProbe>() == null)
            new GameObject("[R1241SampleReadyProbe]").AddComponent<R1241SampleSceneProbe>();
    }

    private IEnumerator Start()
    {
        float t = 0f;
        while (t < 8f)
        {
            bool islandOk = !IslandStyleR52.Available || R1241Readiness.IslandApplied;
            if (islandOk && GameManager.Instance != null) break;
            t += Time.unscaledDeltaTime;
            yield return null;
        }
        yield return new WaitForEndOfFrame();
        R1241Readiness.SampleReadyFrame = Time.frameCount;
        R1241Readiness.SampleSceneReady = true;
        Debug.Log("[R1241Ready] sample ready frame=" + Time.frameCount + " island=" + R1241Readiness.IslandApplied + " wait=" + t.ToString("0.00"));
    }
}
