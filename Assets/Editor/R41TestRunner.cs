// Test runner entry for headless-ish editor runs; writes a compact result file.
using System.IO;
using System.Text;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

public class R41TestCallbacks : ICallbacks
{
    public static bool Finished;
    public static int Passed, Failed, Skipped;
    private static readonly StringBuilder Failures = new StringBuilder();

    public void RunStarted(ITestAdaptor testsToRun) { }
    public void TestStarted(ITestAdaptor test) { }

    public void TestFinished(ITestResultAdaptor result)
    {
        if (result == null || result.HasChildren) return;
        if (result.TestStatus == TestStatus.Passed) Passed++;
        else if (result.TestStatus == TestStatus.Failed)
        {
            Failed++;
            Failures.AppendLine(result.FullName + " :: " + result.Message);
        }
        else Skipped++;
    }

    public void RunFinished(ITestResultAdaptor result)
    {
        Finished = true;
        string text = "passed=" + Passed + " failed=" + Failed + " skipped=" + Skipped + "\n" + Failures;
        File.WriteAllText("Library/R41TestResults.txt", text);
        Debug.Log("[R41Tests] " + text);
    }
}

public static class R41TestRunner
{
    private static TestRunnerApi api;
    private static R41TestCallbacks callbacks;

    public static string StartEdit(string group)
    {
        return Start(TestMode.EditMode, group);
    }

    public static string StartPlay(string group)
    {
        return Start(TestMode.PlayMode, group);
    }

    private static string Start(TestMode mode, string group)
    {
        api = ScriptableObject.CreateInstance<TestRunnerApi>();
        UnityEngine.Object.DontDestroyOnLoad(api);
        callbacks = new R41TestCallbacks();
        api.RegisterCallbacks(callbacks);
        var filter = new Filter { testMode = mode };
        if (!string.IsNullOrEmpty(group)) filter.groupNames = group.Split(';');
        var settings = new ExecutionSettings { filters = new[] { filter } };
        R41TestCallbacks.Finished = false;
        if (File.Exists("Library/R41TestResults.txt")) File.Delete("Library/R41TestResults.txt");
        return api.Execute(settings);
    }
}
