// FreeBuildMode.cs
using System;
using UnityEngine;

/// <summary>独立自由建造模式：-freebuild 启动，或编辑器菜单“第十一日/自由建造模式”。</summary>
public static class FreeBuildMode
{
    public const string Flag = "-freebuild";
    public const string EditorIntentKey = "11days.FreeBuildOnce";

    public static bool Pending;
    public static bool Active;
    public static string LayoutPathOverride;

    public static bool RequestedByArgs => Array.IndexOf(Environment.GetCommandLineArgs(), Flag) >= 0;
    public static bool Wanted => Pending || RequestedByArgs;

    public static string ArgValue(string key)
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
            if (string.Equals(args[i], key, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
        return null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void ResetStatics()
    {
        Active = false;
        Pending = false;
        LayoutPathOverride = null;
#if UNITY_EDITOR
        // 菜单只写一次意图，进入 Play 后消费掉，下一次普通 Play 不受影响
        if (UnityEditor.SessionState.GetBool(EditorIntentKey, false))
        {
            UnityEditor.SessionState.SetBool(EditorIntentKey, false);
            Pending = true;
        }
#endif
    }
}
