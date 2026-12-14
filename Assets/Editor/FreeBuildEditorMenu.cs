#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>编辑器入口：直接进入官方 SampleScene 的自由建造模式。</summary>
public static class FreeBuildEditorMenu
{
    [MenuItem("第十一日/自由建造模式（Play SampleScene）")]
    public static void EnterFreeBuild()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("[FreeBuild] 已在运行中，先停止 Play Mode。");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);
        SessionState.SetBool(FreeBuildMode.EditorIntentKey, true);
        FreeBuildMode.Pending = true;
        EditorApplication.isPlaying = true;
    }
}
#endif
