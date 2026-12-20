using UnityEngine;
using Day10R7;

/// <summary>Day 1 屏幕调色：柔和高光、冷阴影、微降绿色饱和度与暗角。</summary>
[RequireComponent(typeof(Camera))]
public class Day1ColorGrade : MonoBehaviour
{
    private Material material;
    private bool ownsMaterial;
    private int profile;

    private void Awake()
    {
        // 必须用实例：直接改 Resources 里的材质会把测试/结局的 profile 写进资源
        Material source = Resources.Load<Material>("Day1ColorGrade");
        if (source != null)
        {
            material = new Material(source) { name = "Day1ColorGrade (Instance)", hideFlags = HideFlags.DontSave };
            ownsMaterial = true;
        }
        else
        {
            Shader shader = Shader.Find("Hidden/Day1/ColorGrade");
            if (shader != null)
            {
                material = new Material(shader) { name = "Day1ColorGrade (Runtime)" };
                ownsMaterial = true;
            }
        }
        if (material != null) SetProfile(profile);
        else enabled = false;
    }

    public void SetProfile(int index)
    {
        profile = Mathf.Clamp(index, 0, 2);
        if (material == null) return;
        if (index == 1)
        {
            material.SetFloat("_Saturation", 0.98f);
            material.SetFloat("_Contrast", 0.98f);
            material.SetFloat("_Lift", 0.030f);
            material.SetFloat("_Gain", 1.035f);
            material.SetFloat("_GreenScale", 0.93f);
            material.SetColor("_ShadowTint", new Color(0.96f, 0.97f, 1.03f, 1f));
            material.SetColor("_HighlightTint", new Color(1.06f, 1.02f, 0.94f, 1f));
            material.SetFloat("_Vignette", 0.14f);
        }
        else if (index == 2)
        {
            material.SetFloat("_Saturation", 0.90f);
            material.SetFloat("_Contrast", 1.07f);
            material.SetFloat("_Lift", 0.005f);
            material.SetFloat("_Gain", 0.96f);
            material.SetFloat("_GreenScale", 1.00f);
            material.SetColor("_ShadowTint", new Color(0.82f, 0.86f, 1.12f, 1f));
            material.SetColor("_HighlightTint", new Color(1.10f, 0.98f, 0.86f, 1f));
            material.SetFloat("_Vignette", 0.34f);
        }
        else
        {
            material.SetFloat("_Saturation", 1.00f);
            material.SetFloat("_Contrast", 0.995f);
            material.SetFloat("_Lift", 0.035f);
            material.SetFloat("_Gain", 1.045f);
            material.SetFloat("_GreenScale", 0.93f);
            material.SetColor("_ShadowTint", new Color(0.95f, 0.97f, 1.04f, 1f));
            material.SetColor("_HighlightTint", new Color(1.06f, 1.02f, 0.93f, 1f));
            material.SetFloat("_Vignette", 0.10f);
        }
    }

    // R7.1 第十日开场：从暖色 profile 0 插值到冷蓝夜色
    public void SetCold(float k)
    {
        k = Mathf.Clamp01(k);
        if (material == null) return;
        material.SetFloat("_Saturation", Mathf.Lerp(1.00f, 0.86f, k));
        material.SetFloat("_Contrast", Mathf.Lerp(0.995f, 1.13f, k));
        material.SetFloat("_Lift", Mathf.Lerp(0.035f, 0f, k));
        material.SetFloat("_Gain", Mathf.Lerp(1.045f, 0.84f, k));
        material.SetFloat("_GreenScale", Mathf.Lerp(0.93f, 0.95f, k));
        material.SetColor("_ShadowTint", Color.Lerp(new Color(0.95f, 0.97f, 1.04f, 1f), new Color(0.62f, 0.76f, 1.18f, 1f), k));
        material.SetColor("_HighlightTint", Color.Lerp(new Color(1.06f, 1.02f, 0.93f, 1f), new Color(0.84f, 0.93f, 1.15f, 1f), k));
        material.SetFloat("_Vignette", Mathf.Lerp(0.10f, 0.42f, k));
    }

    // R9 夜晚战斗：打包/混合调色参数（sat,contrast,lift,gain,green,vignette,shadowRGB,highlightRGB）
    public float[] ReadParams()
    {
        if (material == null) return new float[12];
        Color sh = material.GetColor("_ShadowTint"), hi = material.GetColor("_HighlightTint");
        return new[]
        {
            material.GetFloat("_Saturation"), material.GetFloat("_Contrast"), material.GetFloat("_Lift"),
            material.GetFloat("_Gain"), material.GetFloat("_GreenScale"), material.GetFloat("_Vignette"),
            sh.r, sh.g, sh.b, hi.r, hi.g, hi.b,
        };
    }

    public static float[] ParamsFrom(R9BattleLighting.Preset p)
    {
        return new[]
        {
            p.saturation, p.contrast, p.lift, p.gain, p.greenScale, p.vignette,
            p.shadowTint.r, p.shadowTint.g, p.shadowTint.b, p.highlightTint.r, p.highlightTint.g, p.highlightTint.b,
        };
    }

    public void BlendParams(float[] a, float[] b, float k)
    {
        if (material == null || a == null || b == null) return;
        k = Mathf.Clamp01(k);
        float L(int i) { return Mathf.Lerp(a[i], b[i], k); }
        material.SetFloat("_Saturation", L(0));
        material.SetFloat("_Contrast", L(1));
        material.SetFloat("_Lift", L(2));
        material.SetFloat("_Gain", L(3));
        material.SetFloat("_GreenScale", L(4));
        material.SetFloat("_Vignette", L(5));
        material.SetColor("_ShadowTint", new Color(L(6), L(7), L(8), 1f));
        material.SetColor("_HighlightTint", new Color(L(9), L(10), L(11), 1f));
    }

    private void OnRenderImage(RenderTexture source, RenderTexture destination)
    {
        if (material == null)
        {
            Graphics.Blit(source, destination);
            return;
        }
        Graphics.Blit(source, destination, material);
    }

    private void OnDestroy()
    {
        if (ownsMaterial && material != null) Destroy(material);
    }
}
