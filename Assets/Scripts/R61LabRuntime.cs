// R61LabRuntime.cs
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>R61 装饰运行时：-r61 注入 32 件装饰到自由建造目录，并启动邻接/街灯光照轮询。</summary>
public static class R61LabRuntime
{
    public static readonly string[] Tags =
    {
        "r61_rose_arch", "r61_wisteria_trellis", "r61_hydrangea_bush", "r61_sunflower_bed",
        "r61_lavender_field", "r61_pot_plants", "r61_fence_white", "r61_lemon_pot",
        "r61_red_mailbox", "r61_wood_signpost", "r61_notice_board", "r61_drinking_fountain",
        "r61_bike_rack", "r61_street_lamp", "r61_news_kiosk", "r61_stone_wall",
        "r61_cafe_table", "r61_clothesline", "r61_picnic_mat", "r61_wooden_swing",
        "r61_kids_slide", "r61_seesaw", "r61_outdoor_easel", "r61_garden_rocker",
        "r61_octagon_gazebo", "r61_waterlily_pond", "r61_stone_well", "r61_angel_statue",
        "r61_sundial", "r61_windmill", "r61_birdbath", "r61_koi_pool",
    };

    public static readonly string[] GroupNames = { "花园", "街道", "生活", "庭院" };

    private static bool enabled;
    private static int injectCount = -1;

    public static int InjectedCount => injectCount;

    public static bool IsEnabled
    {
        get
        {
            if (enabled) return true;
            foreach (string a in Environment.GetCommandLineArgs())
                if (string.Equals(a, "-r61", StringComparison.OrdinalIgnoreCase) ||
                    a.StartsWith("-r61", StringComparison.OrdinalIgnoreCase))
                { enabled = true; return true; }
            return enabled;
        }
    }

    public static string GroupOf(string tag)
    {
        int i = Array.IndexOf(Tags, tag);
        if (i < 0) return "";
        return GroupNames[i / 8];
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void AutoInject()
    {
        if (!IsEnabled) return;
        if (!R6Integration.DefaultFreeBuild) R59LabRuntime.InjectBuildings();
        InjectBuildings();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoStart()
    {
        if (!IsEnabled) return;
        R61DecorationDirector.Ensure();
        R55TreeOcclusionDirector.EnsureExists();
        R55LabQuiet.Ensure();
    }

    public static void InjectBuildings()
    {
        BuildingDatabase db = Resources.Load<BuildingDatabase>("BuildingDatabase");
        if (db == null) { Debug.LogWarning("[R61] BuildingDatabase missing"); return; }
        int added = 0;
        foreach (string tag in Tags)
        {
            BuildingData d = Resources.Load<BuildingData>("R61/Buildings/" + tag);
            if (d == null) continue;
            if (Add(db, d)) added++;
        }
        injectCount = added;
        Debug.Log("[R61] injected decorations=" + added + " total=" + db.allBuildings.Count);
    }

    private static bool Add(BuildingDatabase db, BuildingData d)
    {
        foreach (BuildingData b in db.allBuildings)
            if (b != null && b.name == d.name) return false;
        db.allBuildings.Add(d);
        return true;
    }
}
