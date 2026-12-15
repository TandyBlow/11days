// PrologueBridge.cs
using System;
using UnityEngine;

// 序章开关：独立资源目录，可通过命令行 -noPrologue 关闭并回退到旧直进流程
public static class PrologueSwitch
{
    public const string SceneName = "Prologue";
    public const string MenuScene = "MainMenu_Waterline";
    private static int enabled = -1;

    public static bool Enabled
    {
        get
        {
            if (enabled >= 0) return enabled == 1;
            bool on = true;
            try
            {
                foreach (string a in Environment.GetCommandLineArgs())
                    if (string.Equals(a, "-noPrologue", StringComparison.OrdinalIgnoreCase)) on = false;
            }
            catch { }
            if (on)
            {
                if (Application.isEditor)
                    on = System.IO.File.Exists(System.IO.Path.Combine(Application.dataPath, "Scenes/" + SceneName + ".unity"));
                else
                    on = Application.CanStreamedLevelBeLoaded(SceneName);
            }
            enabled = on ? 1 : 0;
            return on;
        }
    }
}

// 跨场景会话状态：菜单 → 序章 → 游戏场景 → 铺路教学
public static class PrologueBridge
{
    public static bool MenuEnterPending;
    public static bool InPrologue;
    public static bool SessionActive;
    public static bool TailActive;
    public static bool TutorialActive;
    public static bool TutorialRoadTab;
    public static bool SkippedStory;

    public static void ResetAll()
    {
        MenuEnterPending = false;
        InPrologue = false;
        SessionActive = false;
        TailActive = false;
        TutorialActive = false;
        TutorialRoadTab = false;
        SkippedStory = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnDomainLoad() { ResetAll(); }
}
