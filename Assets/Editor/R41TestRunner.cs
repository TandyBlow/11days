// Test runner entry for headless-ish editor runs; writes a compact result file.
using System.IO;
using System.Text;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

// ScriptableObject + DontDestroyOnLoad so the callbacks survive the play-mode domain reload
public class R41TestCallbacks : ScriptableObject, ICallbacks
{
    public int Passed, Failed, Skipped;
    private readonly StringBuilder Failures = new StringBuilder();

    public static void Trace(string m)
    {
        try { File.AppendAllText("Library/R41TestRun.log", System.DateTime.Now.ToString("HH:mm:ss.fff") + " " + m + "\n"); }
        catch { }
    }

    public void RunStarted(ITestAdaptor testsToRun) { Trace("run started"); }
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
        Trace("run finished");
        string text = "passed=" + Passed + " failed=" + Failed + " skipped=" + Skipped + "\n" + Failures;
        File.WriteAllText("Library/R41TestResults.txt", text);
        if (File.Exists(R41TestRunner.PendingPath)) File.Delete(R41TestRunner.PendingPath);
        Debug.Log("[R41Tests] " + text);
    }
}

// Play-mode entry reloads the domain and wipes CallbacksHolder; re-register after the reload
[UnityEditor.InitializeOnLoad]
public static class R41TestRunWatch
{
    static R41TestRunWatch()
    {
        R41TestCallbacks.Trace("domain reload, pending=" + File.Exists(R41TestRunner.PendingPath));
        if (!File.Exists(R41TestRunner.PendingPath)) return;
        var cb = ScriptableObject.CreateInstance<R41TestCallbacks>();
        Object.DontDestroyOnLoad(cb);
        var api = ScriptableObject.CreateInstance<TestRunnerApi>();
        Object.DontDestroyOnLoad(api);
        api.RegisterCallbacks(cb);
    }
}

public static class R41TestRunner
{
    public const string PendingPath = "Library/R41TestRunPending.txt";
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

    public static string StartPlayNames(string names)
    {
        api = ScriptableObject.CreateInstance<TestRunnerApi>();
        Object.DontDestroyOnLoad(api);
        callbacks = ScriptableObject.CreateInstance<R41TestCallbacks>();
        Object.DontDestroyOnLoad(callbacks);
        api.RegisterCallbacks(callbacks);
        var filter = new Filter { testMode = TestMode.PlayMode, testNames = names.Split(';') };
        var settings = new ExecutionSettings { filters = new[] { filter } };
        if (File.Exists("Library/R41TestResults.txt")) File.Delete("Library/R41TestResults.txt");
        File.WriteAllText(PendingPath, "PlayMode;names;" + names);
        R41TestCallbacks.Trace("start names " + names);
        return api.Execute(settings);
    }

    private static string Start(TestMode mode, string group)
    {
        api = ScriptableObject.CreateInstance<TestRunnerApi>();
        Object.DontDestroyOnLoad(api);
        callbacks = ScriptableObject.CreateInstance<R41TestCallbacks>();
        Object.DontDestroyOnLoad(callbacks);
        api.RegisterCallbacks(callbacks);
        var filter = new Filter { testMode = mode };
        if (!string.IsNullOrEmpty(group)) filter.groupNames = group.Split(';');
        var settings = new ExecutionSettings { filters = new[] { filter } };
        if (File.Exists("Library/R41TestResults.txt")) File.Delete("Library/R41TestResults.txt");
        File.WriteAllText(PendingPath, mode + ";" + group);
        R41TestCallbacks.Trace("start " + mode + " " + group);
        return api.Execute(settings);
    }
}
