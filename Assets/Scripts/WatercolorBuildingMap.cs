using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class WatercolorMapEntry
{
    public string id;
    public string prefab;
    public string icon;
    public string source;
    public string visualName;
    public int visualWidth;
    public int visualHeight;
    public string note;
}

[Serializable]
public class WatercolorMapConfig
{
    public string schema;
    public WatercolorMapEntry[] entries;
}

// R4 formal-mode visual mapping: R3 economy IDs -> watercolor prefabs. Economy data stays untouched.
public static class WatercolorBuildingMap
{
    public const string ResourcePath = "EconomyR3/watercolor_building_map";
    private static WatercolorMapConfig config;
    private static bool loaded;
    private static Dictionary<string, WatercolorMapEntry> byId;

    public static bool Formal => EconomyR3Mode.Enabled;

    private static void EnsureLoaded()
    {
        if (loaded) return;
        loaded = true;
        var ta = Resources.Load<TextAsset>(ResourcePath);
        if (ta == null)
        {
            Debug.LogWarning("[R4Map] missing " + ResourcePath);
            return;
        }
        config = JsonUtility.FromJson<WatercolorMapConfig>(ta.text);
        byId = new Dictionary<string, WatercolorMapEntry>();
        if (config != null && config.entries != null)
        {
            foreach (var e in config.entries)
                if (e != null && !string.IsNullOrEmpty(e.id)) byId[e.id] = e;
        }
    }

    public static void ResetCache()
    {
        loaded = false;
        config = null;
        byId = null;
    }

    public static string BaseId(string name)
    {
        if (string.IsNullOrEmpty(name)) return name;
        return name.EndsWith(UnlockManager.TrueVersionSuffix, StringComparison.Ordinal)
            ? name.Substring(0, name.Length - UnlockManager.TrueVersionSuffix.Length)
            : name;
    }

    public static WatercolorMapEntry EntryFor(string name)
    {
        EnsureLoaded();
        string id = BaseId(name);
        if (byId != null && byId.TryGetValue(id, out var e)) return e;
        return null;
    }

    public static int CountEntries => config != null && config.entries != null ? config.entries.Length : 0;

    // Clone mapped entries so shared ScriptableObject assets are never mutated.
    public static BuildingDatabase ApplyDatabase(BuildingDatabase source)
    {
        if (source == null) return null;
        EnsureLoaded();
        if (byId == null || byId.Count == 0) return source;
        var runtime = ScriptableObject.CreateInstance<BuildingDatabase>();
        runtime.name = source.name + "_R4Runtime";
        runtime.hideFlags = HideFlags.HideAndDontSave;
        runtime.allBuildings = new List<BuildingData>(source.allBuildings.Count);
        foreach (var d in source.allBuildings)
        {
            if (d == null) { runtime.allBuildings.Add(null); continue; }
            BuildingData clone = UnityEngine.Object.Instantiate(d);
            clone.name = d.name;
            clone.hideFlags = HideFlags.HideAndDontSave;
            if (byId.TryGetValue(BaseId(d.name), out var e) && !string.IsNullOrEmpty(e.prefab))
            {
                GameObject prefab = Resources.Load<GameObject>(e.prefab);
                if (prefab != null) clone.prefab = prefab;
                else Debug.LogError("[R4Map] prefab missing for " + d.name + ": " + e.prefab);
            }
            ApplyCompatDefense(clone, BaseId(d.name));
            runtime.allBuildings.Add(clone);
        }
        return runtime;
    }

    // Compatible legacy day-10 roles for R3 public/scenery buildings whose own skills stay pending.
    private static void ApplyCompatDefense(BuildingData bd, string id)
    {
        switch (id)
        {
            case "well":
            case "clinic":
            case "bench":
                bd.towerRole = TowerRole.Protect; bd.doesNotBecomeTower = false; break;
            case "market":
            case "flowerbed":
            case "lamp":
                bd.towerRole = TowerRole.Support; bd.doesNotBecomeTower = false; break;
            case "clock_tower":
                bd.towerRole = TowerRole.Slow; bd.doesNotBecomeTower = false; break;
        }
    }

    public static string IconFor(string name)
    {
        var e = EntryFor(name);
        return e != null ? e.icon : null;
    }

    public static bool IsFountain(string name)
    {
        if (string.IsNullOrEmpty(name)) return false;
        if (name == "Decoration_02" || BaseId(name) == "fountain") return true;
        return false;
    }

    public static bool IsLamp(string name)
    {
        if (string.IsNullOrEmpty(name)) return false;
        return name.StartsWith("r55_lamp") || BaseId(name) == "lamp";
    }

    public static bool IsBench(string name)
    {
        if (string.IsNullOrEmpty(name)) return false;
        return name.StartsWith("r55_bench") || BaseId(name) == "bench";
    }

    public static bool IsTree(string name)
    {
        if (string.IsNullOrEmpty(name)) return false;
        return name.StartsWith("r54_tree") || name.StartsWith("r55_tree") || name.StartsWith("r58_tree") || BaseId(name) == "big_tree";
    }

    public static string TreeVisualName(string name)
    {
        if (BaseId(name) == "big_tree") return "r55_tree_broadleaf_2x2";
        return name;
    }

    public static bool IsR56Shop(string name)
    {
        if (string.IsNullOrEmpty(name)) return false;
        if (name.StartsWith("r56_")) return true;
        var e = EntryFor(name);
        return e != null && e.source == "R56";
    }

    // Road/paving must be refreshed when a shop or fountain changes.
    public static bool NeedsRoadRefresh(BuildingData data)
    {
        if (data == null || string.IsNullOrEmpty(data.name)) return false;
        if (data.name == "Decoration_02" || data.name.StartsWith("r56_")) return true;
        if (IsFountain(data.name)) return true;
        return IsR56Shop(data.name);
    }

    public static bool TryVisualFootprint(string name, out int w, out int h)
    {
        w = 0; h = 0;
        var e = EntryFor(name);
        if (e == null || e.visualWidth <= 0 || e.visualHeight <= 0) return false;
        w = e.visualWidth; h = e.visualHeight;
        return true;
    }

    public static string Describe(string name)
    {
        var e = EntryFor(name);
        if (e == null) return "legacy_art";
        return e.source + ":" + e.visualName;
    }
}
