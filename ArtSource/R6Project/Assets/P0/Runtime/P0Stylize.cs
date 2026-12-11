// Screen-space stylization for capture cameras; off unless P0_STYLE_MODE is set.
using System;
using UnityEngine;
using UnityEngine.Rendering;

public static class P0Stylize
{
    static Material mat;
    static bool installed;
    public static int Mode;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void RuntimeBoot()
    {
        Mode = ReadMode();
        Install();
    }

    public static void EditorInstall()
    {
        Mode = ReadMode();
        Install();
    }

    static int ReadMode()
    {
        int v;
        int.TryParse(Environment.GetEnvironmentVariable("P0_STYLE_MODE"), out v);
        return Mathf.Clamp(v, 0, 4);
    }

    static void Install()
    {
        if (installed || Mode == 0) return;
        RenderPipelineManager.endCameraRendering += OnEnd;
        installed = true;
    }

    static void EnsureMat()
    {
        if (mat != null) return;
        var sh = Shader.Find("Hidden/P0Stylize");
        if (sh == null) return;
        mat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
    }

    static void OnEnd(ScriptableRenderContext ctx, Camera cam)
    {
        if (Mode == 0) return;
        EnsureMat();
        if (mat == null) return;
        string n = cam.name;
        if (!(cam == Camera.main || n.StartsWith("P0Capture") || n.StartsWith("P0Iso") || n.StartsWith("P0Video"))) return;

        int w = cam.targetTexture != null ? cam.targetTexture.width : cam.pixelWidth;
        int h = cam.targetTexture != null ? cam.targetTexture.height : cam.pixelHeight;
        if (w <= 0 || h <= 0) return;

        ApplyMode();
        var depth = Shader.GetGlobalTexture("_CameraDepthTexture");
        if (depth != null) mat.SetTexture("_CameraDepthTexture", depth);

        var desc = new RenderTextureDescriptor(w, h, RenderTextureFormat.ARGB32, 0);
        var tmp = RenderTexture.GetTemporary(desc);
        tmp.filterMode = FilterMode.Bilinear;
        var cmd = new CommandBuffer { name = "P0Stylize" };
        cmd.Blit(BuiltinRenderTextureType.CameraTarget, tmp, mat, 0);
        cmd.Blit(tmp, BuiltinRenderTextureType.CameraTarget);
        ctx.ExecuteCommandBuffer(cmd);
        cmd.Release();
        RenderTexture.ReleaseTemporary(tmp);
    }

    static void ApplyMode()
    {
        mat.SetFloat("_Mode", Mode);
        switch (Mode)
        {
            case 1:
                mat.SetFloat("_Outline", 0.65f);
                mat.SetFloat("_Paper", 0.15f);
                mat.SetFloat("_Posterize", 8f);
                mat.SetFloat("_Saturation", 1.10f);
                mat.SetFloat("_Warmth", 0.25f);
                break;
            case 2:
                mat.SetFloat("_Outline", 0.80f);
                mat.SetFloat("_Paper", 0.04f);
                mat.SetFloat("_Posterize", 5f);
                mat.SetFloat("_Saturation", 1.15f);
                mat.SetFloat("_Warmth", 0.1f);
                break;
            case 3:
                mat.SetFloat("_Outline", 1.0f);
                mat.SetFloat("_Paper", 0.12f);
                mat.SetFloat("_Posterize", 6f);
                mat.SetFloat("_Saturation", 1.05f);
                mat.SetFloat("_Warmth", 0.0f);
                break;
            case 4:
                mat.SetFloat("_Outline", 0.25f);
                mat.SetFloat("_Paper", 0.03f);
                mat.SetFloat("_Posterize", 8f);
                mat.SetFloat("_Saturation", 1.2f);
                mat.SetFloat("_Warmth", 0.4f);
                break;
        }
    }

}

#if UNITY_EDITOR
[UnityEditor.InitializeOnLoad]
static class P0StylizeEditorBoot
{
    static P0StylizeEditorBoot()
    {
        P0Stylize.EditorInstall();
    }
}
#endif
