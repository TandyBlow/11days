using System;
using System.Collections.Generic;
using UnityEngine;

// R6 formal catalog: R59/R60 visuals inherit an existing R3 economy type.
public static class R6SkinCatalog
{
    public struct Def
    {
        public string id;
        public string baseId;
        public Def(string id, string baseId) { this.id = id; this.baseId = baseId; }
    }

    public static readonly Def[] Defs =
    {
        new Def("r59_fisher_cottage", "harbor_hut"),
        new Def("r59_shell_cottage", "harbor_hut"),
        new Def("r59_flower_vine_cabin", "garden_cabin"),
        new Def("r59_hydrangea_house", "garden_cabin"),
        new Def("r59_color_terrace", "garden_cabin"),
        new Def("r59_white_stone_cottage", "stone_house"),
        new Def("r59_duplex_house", "courtyard_house"),
        new Def("r59_lemon_courtyard", "courtyard_house"),
        new Def("r59_grape_courtyard", "courtyard_house"),
        new Def("r59_sunflower_farmhouse", "courtyard_house"),
        new Def("r59_wisteria_villa", "villa"),
        new Def("r59_knight_manor", "villa"),
        new Def("r59_rose_manor", "villa"),
        new Def("r59_seaview_mansion", "villa"),
        new Def("r59_corner_apartment", "apartment"),
        new Def("r59_sea_breeze_apartment", "apartment"),
        new Def("r60_fish_stall", "stall"),
        new Def("r60_flower_cart", "stall"),
        new Def("r60_lemonade_cart", "stall"),
        new Def("r60_vegetable_stall", "stall"),
        new Def("r60_ice_cream", "bakery"),
        new Def("r60_dessert_house", "bakery"),
        new Def("r60_barber", "grocery"),
        new Def("r60_shell_souvenir", "grocery"),
        new Def("r60_tailor", "grocery"),
        new Def("r60_clock_shop", "pottery_shop"),
        new Def("r60_instrument_shop", "pottery_shop"),
        new Def("r60_herbalist", "cafe"),
        new Def("r60_pottery", "cafe"),
        new Def("r60_wine_bar", "cafe"),
        new Def("r60_carpenter", "cafe"),
        new Def("r60_seafood_restaurant", "coastal_restaurant"),
    };

    private static Dictionary<string, string> baseById;
    private static BuildingDatabase runtimeBase;
    private static Dictionary<string, BuildingData> skins;
    private static Dictionary<string, BuildingData> trueSkins;

    public static void ResetStatics()
    {
        runtimeBase = null;
        skins = null;
        trueSkins = null;
    }

    private static void EnsureTable()
    {
        if (baseById != null) return;
        baseById = new Dictionary<string, string>();
        foreach (Def d in Defs) baseById[d.id] = d.baseId;
    }

    public static bool TryBaseId(string id, out string baseId)
    {
        EnsureTable();
        if (string.IsNullOrEmpty(id)) { baseId = null; return false; }
        return baseById.TryGetValue(id, out baseId);
    }

    public static bool IsSkin(string name)
    {
        string unused;
        return TryBaseId(name, out unused);
    }

    public static string SkinIdOf(string buildingName)
    {
        if (string.IsNullOrEmpty(buildingName)) return null;
        string id = buildingName.EndsWith(UnlockManager.TrueVersionSuffix, StringComparison.Ordinal)
            ? buildingName.Substring(0, buildingName.Length - UnlockManager.TrueVersionSuffix.Length)
            : buildingName;
        return IsSkin(id) ? id : null;
    }

    private static string CleanName(string raw, string fallback)
    {
        if (string.IsNullOrEmpty(raw)) return fallback;
        string s = raw.Trim();
        int cut = s.LastIndexOf(' ');
        if (cut > 0 && s.IndexOf('×', cut + 1) >= 0) s = s.Substring(0, cut).Trim();
        return string.IsNullOrEmpty(s) ? fallback : s;
    }

    private static void EnsureRuntime(BuildingDatabase db)
    {
        if (db == null) return;
        if (runtimeBase == db && skins != null) return;
        ResetStatics();
        runtimeBase = db;
        skins = new Dictionary<string, BuildingData>();
        trueSkins = new Dictionary<string, BuildingData>();
        EnsureTable();
        foreach (Def def in Defs)
        {
            BuildingData baseData = null;
            if (db.allBuildings != null)
            {
                for (int i = 0; i < db.allBuildings.Count; i++)
                {
                    BuildingData b = db.allBuildings[i];
                    if (b != null && b.name == def.baseId) { baseData = b; break; }
                }
            }
            if (baseData == null)
            {
                Debug.LogWarning("[R6Skin] base missing for " + def.id + ": " + def.baseId);
                continue;
            }
            string dir = def.id.StartsWith("r59_", StringComparison.Ordinal) ? "R59" : "R60";
            BuildingData src = Resources.Load<BuildingData>(dir + "/Buildings/" + def.id);
            if (src == null || src.prefab == null)
            {
                Debug.LogError("[R6Skin] asset missing for " + def.id);
                continue;
            }
            BuildingData clone = UnityEngine.Object.Instantiate(baseData);
            clone.name = def.id;
            clone.buildingName = CleanName(src.buildingName, def.id);
            clone.prefab = src.prefab;
            clone.isTrueVersion = false;
            clone.isSpecialReplacement = false;
            clone.hideFlags = HideFlags.HideAndDontSave;
            skins[def.id] = clone;
        }
    }

    private static int TrueCost(string skinId, BuildingData baseSkin)
    {
        string baseId;
        if (EconomyR3Mode.Enabled && TryBaseId(skinId, out baseId))
        {
            EconomyR3.ER3Config cfg = EconomyR3Mode.Config;
            EconomyR3.ER3BuildingDef def;
            if (cfg != null && cfg.byId.TryGetValue(baseId, out def))
                return (int)Math.Floor(def.cost * cfg.rules.ng_mult + 0.5);
        }
        return Mathf.RoundToInt(baseSkin.cost * 1.25f);
    }

    public static BuildingData DataFor(string id, bool isTrue, BuildingDatabase db)
    {
        if (string.IsNullOrEmpty(id)) return null;
        string raw = id.EndsWith(UnlockManager.TrueVersionSuffix, StringComparison.Ordinal)
            ? id.Substring(0, id.Length - UnlockManager.TrueVersionSuffix.Length)
            : id;
        EnsureRuntime(db);
        if (skins == null) return null;
        BuildingData baseSkin;
        if (!skins.TryGetValue(raw, out baseSkin) || baseSkin == null) return null;
        if (!isTrue) return baseSkin;
        BuildingData trueSkin;
        if (trueSkins.TryGetValue(raw, out trueSkin) && trueSkin != null) return trueSkin;
        trueSkin = UnityEngine.Object.Instantiate(baseSkin);
        trueSkin.name = raw + UnlockManager.TrueVersionSuffix;
        trueSkin.isTrueVersion = true;
        trueSkin.cost = TrueCost(raw, baseSkin);
        trueSkin.towerRole = baseSkin.buildingType == BuildingType.Residential ? TowerRole.Protect : TowerRole.Support;
        trueSkin.hideFlags = HideFlags.HideAndDontSave;
        trueSkins[raw] = trueSkin;
        return trueSkin;
    }
}
