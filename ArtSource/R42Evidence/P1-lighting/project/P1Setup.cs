// P1 test project: create a URP 14 2D renderer asset and assign it to graphics/quality.
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class P1Setup
{
    [MenuItem("P1/Create URP 2D Assets")]
    public static void CreateAssets()
    {
        Directory.CreateDirectory("Assets/P1/Settings");
        var create = typeof(UniversalRenderPipelineAsset).GetMethod(
            "CreateRendererAsset", BindingFlags.NonPublic | BindingFlags.Static);
        var data = (Renderer2DData)create.Invoke(null, new object[]
        {
            "Assets/P1/Settings/P1Renderer2D.asset", RendererType._2DRenderer, false, "Renderer"
        });
        var urp = UniversalRenderPipelineAsset.Create(data);
        AssetDatabase.CreateAsset(urp, "Assets/P1/Settings/P1URP.asset");
        GraphicsSettings.defaultRenderPipeline = urp;
        int old = QualitySettings.GetQualityLevel();
        for (int i = 0; i < QualitySettings.names.Length; i++)
        {
            QualitySettings.SetQualityLevel(i, false);
            QualitySettings.renderPipeline = urp;
        }
        QualitySettings.SetQualityLevel(old, false);
        AssetDatabase.SaveAssets();
        CreateMaterials();
        Debug.Log("[P1Setup] URP 2D asset created");
    }

    public static void CreateMaterials()
    {
        Directory.CreateDirectory("Assets/P1/Resources/P1");
        foreach (var pair in new[]
        {
            ("Assets/P1/Resources/P1/P1Lit.mat", "Universal Render Pipeline/2D/Sprite-Lit-Default", "P1Lit"),
            ("Assets/P1/Resources/P1/P1Unlit.mat", "Universal Render Pipeline/2D/Sprite-Unlit-Default", "P1Unlit")
        })
        {
            var shader = Shader.Find(pair.Item2);
            if (shader == null)
            {
                Debug.LogError("[P1Setup] missing shader " + pair.Item2);
                continue;
            }
            if (AssetDatabase.LoadAssetAtPath<Material>(pair.Item1) != null)
                AssetDatabase.DeleteAsset(pair.Item1);
            var mat = new Material(shader) { name = pair.Item3 };
            AssetDatabase.CreateAsset(mat, pair.Item1);
        }
        AssetDatabase.SaveAssets();
    }
}
