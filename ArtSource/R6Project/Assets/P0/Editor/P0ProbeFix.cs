// Fix: 2022 probe interpolation is invalid; use ambient for floating props.
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class P0ProbeFix
{
    public static void Run()
    {
        var scene = EditorSceneManager.OpenScene("Assets/P0/BoatAttack/Scenes/P0_BoatAttack.unity");
        var changed = new List<string>();
        foreach (var r in Object.FindObjectsOfType<Renderer>())
        {
            string p = PathOf(r.transform);
            if (p.Contains("Props_Floating/Arrows") || p.Contains("Props_Floating/Buoys"))
            {
                if (r.lightProbeUsage != LightProbeUsage.Off)
                {
                    r.lightProbeUsage = LightProbeUsage.Off;
                    changed.Add(p);
                }
            }
        }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        foreach (var p in changed) Debug.Log("[P0ProbeFix] " + p);
        Debug.Log("[P0ProbeFix] changed=" + changed.Count);
        EditorApplication.Exit(0);
    }

    static string PathOf(Transform t)
    {
        var parts = new List<string>();
        while (t != null) { parts.Add(t.name); t = t.parent; }
        parts.Reverse();
        return string.Join("/", parts.ToArray());
    }
}
