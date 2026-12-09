// R45 experiment setup: create a URP 14 3D pipeline asset, assign it, and build an empty lab scene.
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class R45Setup
{
    const string Root = "Assets/R45";
    const string SettingsDir = Root + "/Settings";
    const string ScenesDir = Root + "/Scenes";

    public static void SetupAll()
    {
        Directory.CreateDirectory(SettingsDir);
        Directory.CreateDirectory(ScenesDir);
        var urp = CreatePipeline();
        CreateScene();
        AssetDatabase.SaveAssets();
        Debug.Log("[R45Setup] done pipeline=" + (urp != null ? urp.name : "null"));
    }

    static UniversalRenderPipelineAsset CreatePipeline()
    {
        string rendererPath = SettingsDir + "/R45Renderer.asset";
        string pipelinePath = SettingsDir + "/R45URP.asset";
        var create = typeof(UniversalRenderPipelineAsset).GetMethod(
            "CreateRendererAsset", BindingFlags.NonPublic | BindingFlags.Static);
        if (create == null)
        {
            Debug.LogError("[R45Setup] CreateRendererAsset not found");
            return null;
        }
        var data = (ScriptableRendererData)create.Invoke(null, new object[]
        {
            rendererPath, RendererType.UniversalRenderer, false, "Renderer"
        });
        var urp = UniversalRenderPipelineAsset.Create(data);
        AssetDatabase.CreateAsset(urp, pipelinePath);
        GraphicsSettings.defaultRenderPipeline = urp;
        int old = QualitySettings.GetQualityLevel();
        for (int i = 0; i < QualitySettings.names.Length; i++)
        {
            QualitySettings.SetQualityLevel(i, false);
            QualitySettings.renderPipeline = urp;
        }
        QualitySettings.SetQualityLevel(old, false);
        Debug.Log("[R45Setup] renderer=" + rendererPath + " urp=" + pipelinePath);
        return urp;
    }

    static void CreateScene()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        var cam = camGo.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 12.5f;
        cam.transform.position = new Vector3(0f, 0f, -50f);
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.36f, 0.55f, 0.62f, 1f);
        camGo.AddComponent<UniversalAdditionalCameraData>();

        var lightGo = new GameObject("Sun");
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Directional;
        light.color = new Color(1f, 0.95f, 0.86f);
        light.intensity = 1.15f;
        light.shadows = LightShadows.Soft;
        lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

        EditorSceneManager.SaveScene(scene, ScenesDir + "/R45Lab.unity");
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenesDir + "/R45Lab.unity", true) };
    }
}
