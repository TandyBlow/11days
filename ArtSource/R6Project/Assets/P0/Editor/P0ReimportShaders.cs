// P0 shader reimport test: force-regenerate ShaderGraph variants.
using UnityEditor;
using UnityEngine;

public static class P0ReimportShaders
{
    public static void Run()
    {
        string[] paths =
        {
            "Assets/ThirdParty/BoatAttack/Shaders/UtilityGraphs/RaceBoats.ShaderGraph",
            "Assets/ThirdParty/BoatAttack/Shaders/UtilityGraphs/RaceBoatLiveryMixer.shadersubgraph",
            "Assets/ThirdParty/BoatAttack/Shaders/UtilityGraphs/GetMainLight.shadersubgraph",
            "Assets/ThirdParty/BoatAttack/Shaders/UtilityGraphs/MixFog.shadersubgraph",
            "Assets/ThirdParty/BoatAttack/Shaders/CheckpointShader.shadergraph",
            "Assets/ThirdParty/BoatAttack/Objects/boats/Interceptor/Interceptor.mat",
            "Assets/ThirdParty/BoatAttack/Objects/boats/renegade/Renegade.mat"
        };
        foreach (var p in paths)
        {
            AssetDatabase.ImportAsset(p, ImportAssetOptions.ForceUpdate);
            Debug.Log("[P0Reimport] " + p);
        }
        AssetDatabase.Refresh();
        EditorApplication.Exit(0);
    }
}
