using System;
using System.Collections.Generic;
using UnityEngine;

// R61 TEMP economy layer: separate data, never overwrites base R2/R3 balance.
public static class R61DecorationEconomy
{
    public const string ResourcePath = "R61/r61_decoration_economy";
    public const string Schema = "r61-decoration-economy-temp-1";

    public class Entry
    {
        public string id, name, group;
        public int price, unlock_day, w, h;
        public bool swap_footprint, autotile;
    }

    private static Dictionary<string, Entry> entries;
    private static List<Entry> ordered;
    private static bool loaded;

    public static Dictionary<string, Entry> Entries
    {
        get { EnsureLoaded(); return entries; }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void ResetStatics()
    {
        loaded = false;
        entries = null;
        ordered = null;
    }

    private static void EnsureLoaded()
    {
        if (loaded) return;
        loaded = true;
        entries = new Dictionary<string, Entry>();
        ordered = new List<Entry>();
        TextAsset ta = Resources.Load<TextAsset>(ResourcePath);
        if (ta == null)
        {
            Debug.LogError("[R61Econ] missing Resources/" + ResourcePath + ".json");
            return;
        }
        Dictionary<string, object> root = EconomyR3.J.Obj(EconomyR3.ER3Json.Parse(ta.text));
        List<object> arr = EconomyR3.J.Arr(root, "entries");
        if (arr == null) return;
        foreach (object o in arr)
        {
            Dictionary<string, object> d = EconomyR3.J.Obj(o);
            if (d == null) continue;
            Entry e = new Entry
            {
                id = EconomyR3.J.Str(d, "id"),
                name = EconomyR3.J.Str(d, "name"),
                group = EconomyR3.J.Str(d, "group"),
                price = EconomyR3.J.Int(d, "price"),
                unlock_day = EconomyR3.J.Int(d, "unlock_day", 1),
                w = EconomyR3.J.Int(d, "w", 1),
                h = EconomyR3.J.Int(d, "h", 1),
                swap_footprint = EconomyR3.J.Bool(d, "swap_footprint"),
                autotile = EconomyR3.J.Bool(d, "autotile"),
            };
            if (!string.IsNullOrEmpty(e.id) && !entries.ContainsKey(e.id)) { entries[e.id] = e; ordered.Add(e); }
        }
    }

    public static bool TryGet(string id, out Entry entry)
    {
        EnsureLoaded();
        return entries.TryGetValue(id, out entry);
    }

    public static bool IsR61(string id)
    {
        return !string.IsNullOrEmpty(id) && id.StartsWith("r61_", StringComparison.Ordinal);
    }

    public static string EffectText(string id)
    {
        Entry e;
        if (!TryGet(id, out e)) return "装饰 · 临时配置";
        return (string.IsNullOrEmpty(e.group) ? "" : e.group) + "装饰 · 邻近住宅/商铺 +1%/件（间隔1–2格，上限+3%） · 临时配置";
    }

    public static void ApplyToConfig(EconomyR3.ER3Config config)
    {
        if (config == null) return;
        EnsureLoaded();
        foreach (Entry e in ordered)
        {
            if (config.byId.ContainsKey(e.id)) continue;
            var d = new EconomyR3.ER3BuildingDef
            {
                id = e.id, name = string.IsNullOrEmpty(e.name) ? e.id : e.name,
                cat = "scenery", day = Math.Max(1, e.unlock_day),
                w = e.w, h = e.h, cost = e.price, cost_ng = e.price,
                true_eligible = false, swap_footprint = e.swap_footprint,
                no_tower = true, radius = 0, scenery_value = 0,
            };
            config.decorations.Add(d);
            config.byId[d.id] = d;
        }
    }

    public static void ApplyToDatabase(BuildingDatabase db)
    {
        if (db == null) return;
        EnsureLoaded();
        foreach (Entry e in ordered)
        {
            BuildingData raw = Resources.Load<BuildingData>("R61/Buildings/" + e.id);
            if (raw == null)
            {
                Debug.LogError("[R61Econ] missing BuildingData R61/Buildings/" + e.id);
                continue;
            }
            BuildingData existing = null;
            foreach (BuildingData b in db.allBuildings)
            {
                if (b != null && b.name == e.id) { existing = b; break; }
            }
            if (existing != null)
            {
                // raw freebuild assets must stay cost 0 / day 1; only runtime clones get TEMP values
                if (existing.cost == 0 && existing.unlockDay == 1 && !existing.hideFlags.HasFlag(HideFlags.HideAndDontSave))
                {
                    BuildingData rep = UnityEngine.Object.Instantiate(raw);
                    rep.name = raw.name;
                    rep.hideFlags = HideFlags.HideAndDontSave;
                    rep.cost = e.price;
                    rep.unlockDay = Math.Max(1, e.unlock_day);
                    rep.doesNotBecomeTower = true;
                    int idx = db.allBuildings.IndexOf(existing);
                    db.allBuildings[idx] = rep;
                }
                else if (existing.hideFlags.HasFlag(HideFlags.HideAndDontSave))
                {
                    existing.cost = e.price;
                    existing.unlockDay = Math.Max(1, e.unlock_day);
                    existing.doesNotBecomeTower = true;
                }
                continue;
            }
            BuildingData clone = UnityEngine.Object.Instantiate(raw);
            clone.name = raw.name;
            clone.hideFlags = HideFlags.HideAndDontSave;
            clone.cost = e.price;
            clone.unlockDay = Math.Max(1, e.unlock_day);
            clone.buildingName = string.IsNullOrEmpty(raw.buildingName) && !string.IsNullOrEmpty(e.name) ? e.name : raw.buildingName;
            clone.doesNotBecomeTower = true;
            db.allBuildings.Add(clone);
        }
    }
}
