// TestKit.cs
using System.Text;
using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

/// <summary>从编辑器/命令行驱动的测试入口，结果直接打到 Console，便于自动化验收。</summary>
public static class TestKit
{
    private static readonly StringBuilder Report = new StringBuilder();
    private static Callbacks callbacks;
    private const string PendingKey = "TestKit.RunPending";

    private static string ReportPath => System.IO.Path.GetFullPath("Library/TestKit-last-run.txt");

    // PlayMode 测试会触发域重载，回调对象会丢；重载后按需重新挂上。
    [InitializeOnLoadMethod]
    private static void RehookAfterReload()
    {
        if (!EditorPrefs.GetBool(PendingKey, false)) return;
        var api = ScriptableObject.CreateInstance<TestRunnerApi>();
        callbacks = new Callbacks();
        api.RegisterCallbacks(callbacks);
    }

    private class Callbacks : ICallbacks
    {
        public void RunStarted(ITestAdaptor testsToRun)
        {
            Report.Clear();
            Report.AppendLine($"运行：{testsToRun.Name}");
            Debug.Log($"[TestKit] 开始：{testsToRun.Name}");
        }

        public void RunFinished(ITestResultAdaptor result)
        {
            EditorPrefs.DeleteKey(PendingKey);
            Report.AppendLine($"结束：通过 {result.PassCount} / 失败 {result.FailCount} / 跳过 {result.SkipCount} / 总时长 {result.Duration:0.0}s");
            Debug.Log("[TestKit] " + Report.ToString().TrimEnd());
            try { System.IO.File.WriteAllText(ReportPath, Report.ToString()); }
            catch (System.Exception e) { Debug.LogWarning("[TestKit] 报告写入失败：" + e.Message); }
        }

        public void TestStarted(ITestAdaptor test) { }

        public void TestFinished(ITestResultAdaptor result)
        {
            if (result.HasChildren) return;
            if (result.TestStatus == TestStatus.Failed)
            {
                Report.AppendLine($"FAIL {result.FullName}: {result.Message}");
                Debug.LogError($"[TestKit] FAIL {result.FullName}\n{result.Message}\n{result.StackTrace}");
            }
            else if (result.TestStatus == TestStatus.Passed)
            {
                Report.AppendLine($"PASS {result.FullName} ({result.Duration:0.0}s)");
                Debug.Log($"[TestKit] PASS {result.FullName}");
            }
        }
    }

    [MenuItem("游戏工具 (Game Tools)/运行 EditMode 测试")]
    public static void RunEditMode()
    {
        Run(TestMode.EditMode);
    }

    [MenuItem("游戏工具 (Game Tools)/运行 PlayMode 测试")]
    public static void RunPlayMode()
    {
        Run(TestMode.PlayMode);
    }

    public static void RunPlayModeFiltered(string testName)
    {
        Run(TestMode.PlayMode, new[] { testName });
    }

    public static void Run(TestMode mode, string[] testNames = null)
    {
        var api = ScriptableObject.CreateInstance<TestRunnerApi>();
        callbacks = new Callbacks();
        api.RegisterCallbacks(callbacks);
        EditorPrefs.SetBool(PendingKey, true);
        var filter = new Filter
        {
            testMode = mode,
            assemblyNames = new[] { mode == TestMode.EditMode ? "Tests.EditMode" : "Tests.PlayMode" },
            testNames = testNames,
        };
        api.Execute(new ExecutionSettings(filter));
        Debug.Log($"[TestKit] 已提交 {mode} 测试");
    }
}
