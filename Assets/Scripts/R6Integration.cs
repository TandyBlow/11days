using UnityEngine;

// R6 player free-build defaults to the merged R53-R60 asset set without lab args.
public static class R6Integration
{
    public static bool DefaultFreeBuild
    {
        get
        {
            return !Application.isEditor && FreeBuildMode.Wanted
                && !R57LabRuntime.IsEnabled && !R58LabRuntime.IsEnabled
                && !R59LabRuntime.IsEnabled && !R60LabRuntime.IsEnabled;
        }
    }

    public static bool TownActive => WatercolorBuildingMap.Formal || DefaultFreeBuild;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void InjectDefaultFreeBuild()
    {
        if (DefaultFreeBuild)
        {
            R59LabRuntime.InjectBuildings();
            R61LabRuntime.InjectBuildings();
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void EnsureTownFx()
    {
        if (DefaultFreeBuild) R55TreeOcclusionDirector.EnsureExists();
    }
}
