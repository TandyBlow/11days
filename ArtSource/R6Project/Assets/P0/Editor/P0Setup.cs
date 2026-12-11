// P0 setup: neutral URP 14 3D pipeline and an empty base scene for the scene-ingest lab.
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class P0Setup
{
    const string Root = "Assets/P0";
    const string SettingsDir = Root + "/Settings";
    const string ScenesDir = Root + "/Scenes";

    public static void SetupAll()
    {
        Directory.CreateDirectory(SettingsDir);
        Directory.CreateDirectory(ScenesDir);
        PlayerSettings.colorSpace = ColorSpace.Linear;
        var urp = CreatePipeline();
        CreateScene();
        AssetDatabase.SaveAssets();
        Debug.Log("[P0Setup] done pipeline=" + (urp != null ? urp.name : "null"));
    }

    static UniversalRenderPipelineAsset CreatePipeline()
    {
        string rendererPath = SettingsDir + "/P0BaseRenderer.asset";
        string pipelinePath = SettingsDir + "/P0BaseURP.asset";
        var create = typeof(UniversalRenderPipelineAsset).GetMethod(
            "CreateRendererAsset", BindingFlags.NonPublic | BindingFlags.Static);
        if (create == null)
        {
            Debug.LogError("[P0Setup] CreateRendererAsset not found");
            return null;
        }
        var data = (ScriptableRendererData)create.Invoke(null, new object[]
        {
            rendererPath, RendererType.UniversalRenderer, false, "P0BaseRenderer"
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
        Debug.Log("[P0Setup] renderer=" + rendererPath + " urp=" + pipelinePath);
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

        EditorSceneManager.SaveScene(scene, ScenesDir + "/P0_Base.unity");
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenesDir + "/P0_Base.unity", true) };
    }
}
