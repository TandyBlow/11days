using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>两层次缓慢漂移的云影，压在世界之上、HUD 之下，给城镇和加一层统一的大气。</summary>
public class CloudShadows : MonoBehaviour
{
    private RawImage layerA;
    private RawImage layerB;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        SceneManager.sceneLoaded += (scene, mode) =>
        {
            if (scene.name != "SampleScene") return;
            new GameObject("[CloudShadows]").AddComponent<CloudShadows>();
        };
        if (SceneManager.GetActiveScene().name == "SampleScene")
            new GameObject("[CloudShadows]").AddComponent<CloudShadows>();
    }

    private void Start()
    {
        var tex = Resources.Load<Texture2D>("Ground/Clouds/cloud_shadow_r22");
        if (tex == null) return;

        var go = new GameObject("[CloudCanvas]", typeof(Canvas), typeof(CanvasScaler));
        go.transform.SetParent(transform, false);
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = -9;
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        layerA = MakeLayer(go.transform, tex, new Color(0.10f, 0.16f, 0.14f, 0.085f), new Vector2(1.35f, 1.35f));
        layerB = MakeLayer(go.transform, tex, new Color(0.12f, 0.18f, 0.17f, 0.055f), new Vector2(2.1f, 2.1f));
    }

    private static RawImage MakeLayer(Transform parent, Texture2D tex, Color color, Vector2 tile)
    {
        var go = new GameObject("CloudShadow", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        var img = go.GetComponent<RawImage>();
        img.texture = tex;
        img.color = color;
        img.raycastTarget = false;
        img.uvRect = new Rect(0f, 0f, tile.x, tile.y);
        return img;
    }

    private void Update()
    {
        if (layerA == null) return;
        float dt = Time.unscaledDeltaTime;
        Rect a = layerA.uvRect;
        a.x += dt * 0.0022f;
        a.y += dt * 0.0011f;
        layerA.uvRect = a;

        Rect b = layerB.uvRect;
        b.x -= dt * 0.0013f;
        b.y += dt * 0.0007f;
        layerB.uvRect = b;
    }
}
