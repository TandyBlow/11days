using UnityEngine;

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
