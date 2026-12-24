// R114Catalog.cs
using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>R114 正式目录枚举：基础建筑 + R59/R60 外观 + R61 装饰 + NG+ 真版本。</summary>
public static class R114Catalog
{
    public class Item
    {
        public string id;
        public string kind;
        public string category;
        public string categoryLabel;
        public bool isTrue;
        public BuildingData data;
        public R114VisualFit.Entry entry;
    }

    private static BuildingDatabase database;
    private static Dictionary<string, BuildingData> byId;
    private static List<Item> items;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        database = null;
        byId = null;
        items = null;
    }

    public static BuildingDatabase Database
    {
        get
        {
            if (database != null) return database;
            BuildingDatabase src = Resources.Load<BuildingDatabase>("EconomyR3/BuildingDatabaseR3");
            database = WatercolorBuildingMap.ApplyDatabase(src);
            if (database == src)
            {
                var clone = ScriptableObject.CreateInstance<BuildingDatabase>();
                clone.name = src != null ? src.name + "_R114" : "EmptyDB";
                clone.hideFlags = HideFlags.HideAndDontSave;
                clone.allBuildings = new List<BuildingData>();
                if (src != null && src.allBuildings != null)
                    foreach (BuildingData d in src.allBuildings)
                        clone.allBuildings.Add(d != null ? UnityEngine.Object.Instantiate(d) : null);
                database = clone;
            }
            R61DecorationEconomy.ApplyToDatabase(database);
            byId = new Dictionary<string, BuildingData>();
            if (database != null && database.allBuildings != null)
                foreach (BuildingData d in database.allBuildings)
                    if (d != null && !string.IsNullOrEmpty(d.name)) byId[d.name] = d;
            return database;
        }
    }

    public static BuildingData BaseData(string id)
    {
        BuildingDatabase db = Database;
        BuildingData d;
        return byId != null && byId.TryGetValue(id, out d) ? d : null;
    }

    public static bool TrueEligible(string id, string kind)
    {
        if (kind == "r61" || string.IsNullOrEmpty(id)) return false;
        string baseId = id;
        string assigned;
        if (R6SkinCatalog.TryBaseId(id, out assigned)) baseId = assigned;
        try
        {
            EconomyR3.ER3Config cfg = EconomyR3Mode.Config;
            EconomyR3.ER3BuildingDef def;
            return cfg != null && cfg.byId.TryGetValue(baseId, out def) && def.true_eligible;
        }
        catch
        {
            return kind == "skin";
        }
    }

    public static BuildingData DataFor(Item it)
    {
        if (it == null) return null;
        if (it.data != null) return it.data;
        if (it.kind == "skin")
        {
            it.data = R6SkinCatalog.DataFor(it.id, it.isTrue, Database);
            return it.data;
        }
        if (it.kind == "base")
        {
            if (!it.isTrue) { it.data = BaseData(it.id); return it.data; }
            BuildingData b = BaseData(it.id);
            if (b != null)
            {
                BuildingData clone = UnityEngine.Object.Instantiate(b);
                clone.name = it.id + UnlockManager.TrueVersionSuffix;
                clone.isTrueVersion = true;
                clone.hideFlags = HideFlags.HideAndDontSave;
                it.data = clone;
            }
            return it.data;
        }
        it.data = BaseData(it.id);
        return it.data;
    }

    public static string CategoryLabel(string cat, string kind, bool isTrue)
    {
        if (isTrue) return "NG+";
        if (kind == "r61") return "装饰";
        switch (cat)
        {
            case "residence": return "住宅";
            case "commerce": return "商业";
            case "production": return "生产";
            case "public": return "公共";
            case "road": return "道路";
            case "scenery": return "装饰";
            default: return "其他";
        }
    }

    public static List<Item> All()
    {
        if (items != null) return items;
        items = new List<Item>();
        foreach (R114VisualFit.Entry e in R114VisualFit.AllEntries())
        {
            if (e == null) continue;
            var normal = new Item
            {
                id = e.id, kind = e.kind, category = e.category,
                categoryLabel = CategoryLabel(e.category, e.kind, false),
                isTrue = false, entry = e,
            };
            items.Add(normal);
            if (TrueEligible(e.id, e.kind))
            {
                items.Add(new Item
                {
                    id = e.id, kind = e.kind, category = e.category,
                    categoryLabel = "NG+", isTrue = true, entry = e,
                });
            }
        }
        return items;
    }

    public static string DisplayId(Item it)
    {
        return it == null ? "" : it.id + (it.isTrue ? UnlockManager.TrueVersionSuffix : "");
    }
}
