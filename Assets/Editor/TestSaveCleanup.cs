using System.IO;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
internal static class TestSaveCleanup
{
    // 域重载时清理上一次测试会话；Play Mode 中必须重新挂上隔离，绝不落回真实存档
    static TestSaveCleanup()
    {
        if (EditorApplication.isPlaying)
        {
            if (SaveManager.IsolationRequired && !SaveManager.IsIsolated)
            {
                string root = Path.Combine(Application.temporaryCachePath, "EditorSaveSession",
                    "reload_" + System.Guid.NewGuid().ToString("N").Substring(0, 8));
                if (!SaveManager.BeginIsolation(root, true))
                    Debug.LogError("[TestSaveCleanup] 域重载后隔离恢复失败，游戏入口将终止。");
            }
            return;
        }
        SaveManager.TestSessionRoot = null;
    }
}
