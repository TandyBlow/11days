using System;
using UnityEngine;

// Global switch for the R2 economy in SampleScene. Editor keeps legacy by default so existing
// PlayMode tests and free-build labs stay untouched; standalone players run R3 unless -r3off.
public static class EconomyR3Mode
{
    public static bool EditorForceOn;
    private static int enabledCache = -1;
    private static EconomyR3.ER3Config config;
    private static BuildingDatabase database;
    private static EconomyR3.ER3Map realMap;

    public static bool Enabled
    {
        get
        {
            if (enabledCache >= 0) return enabledCache == 1;
            bool on;
            if (FreeBuildMode.Wanted) on = false;
            else if (HasArg("-r3off") || HasArg("-legacyEconomy")) on = false;
            else if (Application.isEditor) on = EditorForceOn || HasArg("-r3");
            else on = true;
            enabledCache = on ? 1 : 0;
            return on;
        }
    }

    public static bool HasArg(string key)
    {
        try
        {
            foreach (string a in Environment.GetCommandLineArgs())
                if (string.Equals(a, key, StringComparison.OrdinalIgnoreCase)) return true;
        }
        catch { }
        return false;
    }

    public static string ArgValue(string key)
    {
        try
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (string.Equals(args[i], key, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
        }
        catch { }
        return null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void ResetStatics()
    {
        EditorForceOn = false;
        enabledCache = -1;
        config = null;
        database = null;
        realMap = null;
        WatercolorBuildingMap.ResetCache();
    }

    public static EconomyR3.ER3Config Config
    {
        get
        {
            if (config != null) return config;
            var ta = Resources.Load<TextAsset>("EconomyR3/r2_rec_config");
            if (ta == null) throw new EconomyR3.ER3Exception("missing Resources/EconomyR3/r2_rec_config.json");
            config = EconomyR3.ER3Config.FromJson(ta.text);
            var errs = config.Validate();
            if (errs.Count > 0) throw new EconomyR3.ER3Exception("r2_rec config invalid: " + string.Join("; ", errs.ToArray()));
            return config;
        }
    }

    public static BuildingDatabase Database
    {
        get
        {
            if (database != null) return database;
            BuildingDatabase source = Resources.Load<BuildingDatabase>("EconomyR3/BuildingDatabaseR3");
            if (source == null) throw new EconomyR3.ER3Exception("missing Resources/EconomyR3/BuildingDatabaseR3.asset");
            database = WatercolorBuildingMap.ApplyDatabase(source);
            if (Enabled) R6SkinCatalog.AppendToDatabase(database);
            return database;
        }
    }

    public static EconomyR3.ER3Map RealMap
    {
        get
        {
            if (realMap != null) return realMap;
            var ta = Resources.Load<TextAsset>("EconomyR3/real_map_r55");
            if (ta == null) throw new EconomyR3.ER3Exception("missing Resources/EconomyR3/real_map_r55.json");
            realMap = EconomyR3.ER3Map.FromJson(EconomyR3.J.Obj(EconomyR3.ER3Json.Parse(ta.text)));
            return realMap;
        }
    }

    public static BuildingDatabase LoadDatabaseOrDefault()
    {
        return Enabled ? Database : Resources.Load<BuildingDatabase>("BuildingDatabase");
    }
}
