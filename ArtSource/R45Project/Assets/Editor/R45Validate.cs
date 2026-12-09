// R45: report shader compile state and the active render pipeline.
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class R45Validate
{
    public static void Run()
    {
        var sh = Shader.Find("R45/LayeredLit");
        if (sh == null)
        {
            Debug.LogError("[R45] shader missing");
        }
        else
        {
            Debug.Log("[R45] shader=" + sh.name + " hasError=" + ShaderUtil.ShaderHasError(sh));
            foreach (var m in ShaderUtil.GetShaderMessages(sh))
                Debug.Log("[R45] " + m.severity + " " + m.message + " @" + m.file + ":" + m.line);
        }
        var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/R45/Settings/R45URP.asset");
        Debug.Log("[R45] urp=" + (urp != null) + " active=" +
            (GraphicsSettings.defaultRenderPipeline != null ? GraphicsSettings.defaultRenderPipeline.name : "null"));
        var scene = AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/R45/Scenes/R45Lab.unity");
        Debug.Log("[R45] scene=" + (scene != null));
    }
}
