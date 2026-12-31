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
    // 手动教程阶段4放开经营状态图标，并允许读档续接教学
    public static bool TutorialAllowOverlay;
    // 设置/帮助打开时隐藏教程叠层，零倍速保留
    public static bool TutorialOverlaysHidden
    {
        get
        {
            return OverlayPanels.SettingsVisible || OverlayPanels.HelpVisible || MobileUIR5.R5TimeControl.SettingsOpen;
        }
    }
    public static bool ResumeTutorial;
    public static int ResumeTutorialStep;
    public static int TutorialSaveStep;
    public static Action<int> ResumeTutorialHandler;
    public static bool SkippedStory;

    // 由序章程序集注册；Game.asmdef 不直接引用 PrologueHandoff
    public static void RequestTutorialResume(int step)
    {
        ResumeTutorial = true;
        ResumeTutorialStep = Mathf.Max(0, step);
        SessionActive = true;
        TutorialActive = true;
        if (ResumeTutorialHandler != null) ResumeTutorialHandler(step);
    }

    public static void ResetAll()
    {
        MenuEnterPending = false;
        InPrologue = false;
        SessionActive = false;
        TailActive = false;
        TutorialActive = false;
        TutorialRoadTab = false;
        TutorialAllowOverlay = false;
        ResumeTutorial = false;
        ResumeTutorialStep = 0;
        TutorialSaveStep = 0;
        SkippedStory = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnDomainLoad() { ResetAll(); }
}
