// WaterlineBackdrop.cs
using UnityEngine;

// 仅供气泡折射：把世界层单独渲染到 1/2 分辨率 RT，UI 与文字永不入内。
public class WaterlineBackdrop : MonoBehaviour
{
    public const int Layer = 8;

    public RenderTexture Texture => rt;

    private Camera cam;
    private RenderTexture rt;
    private bool active;

    private void Awake()
    {
        var main = Camera.main;
        var go = new GameObject("BackdropCamera");
        go.transform.SetParent(transform, false);
        cam = go.AddComponent<Camera>();
        cam.enabled = false;
        cam.orthographic = true;
        cam.orthographicSize = main != null ? main.orthographicSize : 5.4f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = main != null ? main.backgroundColor : new Color(0.55f, 0.76f, 0.92f);
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 100f;
        cam.allowHDR = false;
        cam.allowMSAA = false;
        cam.useOcclusionCulling = false;
        cam.cullingMask = 1 << Layer;

        rt = new RenderTexture(960, 540, 16, RenderTextureFormat.ARGB32)
        {
            name = "WLBackdrop",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        rt.Create();
        cam.targetTexture = rt;
        Shader.SetGlobalFloat("_WLReady", 0f);
    }

    public void SetActive(bool on)
    {
        active = on;
        if (!on) Shader.SetGlobalFloat("_WLReady", 0f);
    }

    private void LateUpdate()
    {
        if (!active || cam == null) return;
        var main = Camera.main;
        if (main == null) return;
        cam.orthographicSize = main.orthographicSize;
        cam.aspect = main.aspect;
        cam.transform.position = main.transform.position;
        cam.transform.rotation = main.transform.rotation;
        cam.backgroundColor = main.backgroundColor;
        cam.Render();
        Shader.SetGlobalTexture("_WLBackdrop", rt);
        Shader.SetGlobalFloat("_WLReady", 1f);
    }

    private void OnDestroy()
    {
        if (rt == null) return;
        rt.Release();
        Destroy(rt);
    }
}
