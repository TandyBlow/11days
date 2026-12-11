// P0 Boat Attack setup: use the original URP pipeline assets so the water/skybox renderer features stay intact.
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class P0BoatAttackSetup
{
    const string UrpPath = "Assets/ThirdParty/BoatAttack/Data/UniversalRP/PipelineAsset_High.asset";

    public static void Setup()
    {
        var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(UrpPath);
        if (urp == null)
        {
            Debug.LogError("[P0BoatAttackSetup] missing " + UrpPath);
            return;
        }
        GraphicsSettings.defaultRenderPipeline = urp;
        PlayerSettings.colorSpace = ColorSpace.Linear;
        AssetDatabase.SaveAssets();
        Debug.Log("[P0BoatAttackSetup] default=" + urp.name +
                  " active=" + (QualitySettings.renderPipeline != null ? QualitySettings.renderPipeline.name : "null") +
                  " colorSpace=" + PlayerSettings.colorSpace +
                  " quality=" + QualitySettings.names[QualitySettings.GetQualityLevel()]);
    }

    public static void Report()
    {
        var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(UrpPath);
        Debug.Log("[P0BoatAttackSetup] loaded=" + (urp != null) +
                  " default=" + (GraphicsSettings.defaultRenderPipeline != null ? GraphicsSettings.defaultRenderPipeline.name : "null") +
                  " quality=" + QualitySettings.renderPipeline);
    }
}
