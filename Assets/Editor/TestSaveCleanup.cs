using UnityEditor;

[InitializeOnLoad]
internal static class TestSaveCleanup
{
    // 域重载时清掉上一次测试会话的兜底目录
    static TestSaveCleanup()
    {
        SaveManager.TestSessionRoot = null;
    }
}
