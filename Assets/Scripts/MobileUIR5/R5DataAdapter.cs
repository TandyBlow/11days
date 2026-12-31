using System;
using System.Collections.Generic;
using EconomyR3;
using UnityEngine;

namespace MobileUIR5
{
    public class R5CatalogItem
    {
        public string id, name, cat, lockReason, lockRule, effectText;
        public int w, h, unlockDay, cost, costTrue;
        public bool hasTrue, trueEligible, unlocked, ngOnly, affordable, trueAffordable;
    }

    public static class R5Data
    {
        public static readonly string[] Categories = { "residence", "commerce", "production", "public", "scenery", "road" };

        private static readonly Dictionary<string, Sprite> thumbCache = new Dictionary<string, Sprite>();

        public static bool R3
        {
            get
            {
                EconomyR3Runtime rt = EconomyR3Runtime.Instance;
                return EconomyR3Mode.Enabled && rt != null && rt.engine != null;
            }
        }

        public static ER3Engine Engine
        {
            get { return R3 ? EconomyR3Runtime.Instance.engine : null; }
        }

        public static Dictionary<string, object> Snapshot()
        {
            return R3 ? EconomyR3Api.Snapshot() : null;
        }

        public static bool IsNgPlus()
        {
            if (R3) return Engine.ng;
            GameManager gm = GameManager.Instance;
            return gm != null && gm.isNewGamePlus;
        }

        public static int CurrentDay()
        {
            GameManager gm = GameManager.Instance;
            return gm != null ? gm.day : 1;
        }

        public static float DaySeconds()
        {
            if (R3 && EconomyR3Api.Config != null) return (float)EconomyR3Api.Config.rules.day_seconds;
            GameManager gm = GameManager.Instance;
            return gm != null ? Mathf.Max(1f, gm.dayDuration) : 120f;
        }

        public static float NightSeconds()
        {
            if (R3 && EconomyR3Api.Config != null) return (float)EconomyR3Api.Config.rules.night_seconds;
            return 40f;
        }

        public static float DayElapsed()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null) return 0f;
            return Mathf.Clamp(gm.dayDuration - gm.DayTimeRemaining, 0f, gm.dayDuration);
        }

        public static double Funds()
        {
            if (R3) return Engine.funds;
            GameManager gm = GameManager.Instance;
            return gm != null ? gm.money : 0;
        }

        public static int FundsInt()
        {
            return Mathf.FloorToInt((float)Funds() + 1e-4f);
        }

        public static string CategoryTitle(string cat)
        {
            switch (cat)
            {
                case "residence": return "住宅";
                case "commerce": return "商业";
                case "production": return "生产";
                case "public": return "公共设施";
                case "scenery": return "景观";
                case "road": return "道路";
                default: return cat;
            }
        }

        public static string CategoryIcon(string cat)
        {
            switch (cat)
            {
                case "residence": return "cat_home";
                case "commerce": return "cat_shop";
                case "production": return "cat_production";
                case "public": return "cat_public";
                case "scenery": return "cat_garden";
                case "road": return "cat_road";
                default: return "cat_home";
            }
        }

        public static Sprite Thumbnail(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            Sprite sp;
            if (thumbCache.TryGetValue(id, out sp)) return sp;
            string icon = WatercolorBuildingMap.IconFor(id);
            if (!string.IsNullOrEmpty(icon)) sp = Resources.Load<Sprite>(icon);
            if (sp == null) sp = Resources.Load<Sprite>("MobileUIR5/Thumbs/" + id);
            if (sp == null) sp = Resources.Load<Sprite>("TownIcons/" + id);
            thumbCache[id] = sp;
            return sp;
        }

        public static void ResetCaches()
        {
            thumbCache.Clear();
        }

        public static BuildingData DataFor(string id, bool isTrue)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (R3) return EconomyR3Runtime.Instance.DataFor(id, isTrue);
            BuildingDatabase db = EconomyR3Mode.LoadDatabaseOrDefault();
            if (db == null) return null;
            string name = isTrue ? id + UnlockManager.TrueVersionSuffix : id;
            foreach (BuildingData d in db.allBuildings)
                if (d != null && d.name == name) return d;
            return null;
        }

        public static double UnitCost(BuildingData data)
        {
            if (data == null) return 0;
            if (R3)
            {
                string bid = EconomyR3Runtime.Instance.BaseId(data);
                double? c = Engine.UnitCost(bid, data.isTrueVersion);
                if (c.HasValue) return c.Value;
            }
            return data.cost;
        }

        public static int RefundFor(BuildingInstance inst)
        {
            EconomyR3Runtime rt = EconomyR3Runtime.Instance;
            if (R3 && rt != null)
            {
                int uid = rt.UidFor(inst);
                ER3Building b;
                if (uid < 0 || !Engine.by_uid.TryGetValue(uid, out b) || b.is_gift) return -1;
                double ratio = b.is_road ? EconomyR3Api.Config.rules.road_refund : EconomyR3Api.Config.rules.refund;
                return Mathf.RoundToInt((float)(b.paid * ratio));
            }
            BuildingData data = inst != null ? inst.GetBuildingData() : null;
            if (data == null || FreeBuildMode.Active) return 0;
            GameManager gm = GameManager.Instance;
            float ratio2 = gm != null && gm.day == 1 ? 1f : 0.5f;
            return Mathf.RoundToInt(data.cost * ratio2);
        }

        public static string UnlockName(string id)
        {
            if (R3 && R6SkinCatalog.IsSkin(id))
            {
                BuildingData skin = DataFor(id, false);
                if (skin != null && !string.IsNullOrEmpty(skin.buildingName)) return skin.buildingName;
            }
            if (R3 && EconomyR3Api.Config != null && EconomyR3Api.Config.byId.ContainsKey(id))
                return EconomyR3Api.Config.byId[id].name;
            ER3BuildingDef def = R3 ? Engine.Def(id) : null;
            return def != null ? def.name : id;
        }

        public static List<R5CatalogItem> CatalogItems(string cat, bool r3, bool ngPlus)
        {
            var list = new List<R5CatalogItem>();
            if (r3)
            {
                var baseItems = new Dictionary<string, R5CatalogItem>();
                List<object> src = EconomyR3Api.BuildableList();
                foreach (object o in src)
                {
                    var d = o as Dictionary<string, object>;
                    if (d == null) continue;
                    if (J.Str(d, "cat") != cat) continue;
                    var it = new R5CatalogItem
                    {
                        id = J.Str(d, "id"),
                        name = J.Str(d, "name"),
                        cat = cat,
                        w = J.Int(d, "w"),
                        h = J.Int(d, "h"),
                        cost = (int)Math.Round(J.Num(d, "cost")),
                        unlockDay = J.Int(d, "unlock_day"),
                        ngOnly = J.Bool(d, "ng_only"),
                        unlocked = J.Bool(d, "unlocked"),
                        lockReason = J.Str(d, "lock_reason"),
                        lockRule = J.Str(d, "unlock_rule"),
                        affordable = J.Bool(d, "affordable"),
                        trueEligible = J.Bool(d, "true_eligible"),
                        effectText = J.Str(d, "effect_text"),
                    };
                    if (it.ngOnly && !ngPlus) continue;
                    if (it.trueEligible && ngPlus && d.ContainsKey("cost_true") && d["cost_true"] != null)
                    {
                        it.hasTrue = true;
                        it.costTrue = (int)Math.Round(J.Num(d, "cost_true"));
                        it.trueAffordable = J.Bool(d, "true_affordable");
                    }
                    list.Add(it);
                    baseItems[it.id] = it;
                }
                foreach (R6SkinCatalog.Def def in R6SkinCatalog.Defs)
                {
                    R5CatalogItem srcItem;
                    if (!baseItems.TryGetValue(def.baseId, out srcItem)) continue;
                    BuildingData skin = DataFor(def.id, false);
                    string displayName = skin != null && !string.IsNullOrEmpty(skin.buildingName) ? skin.buildingName : def.id;
                    string variantNote = "外观变体 · 沿用「" + srcItem.name + "」经营规则";
                    list.Add(new R5CatalogItem
                    {
                        id = def.id,
                        name = displayName,
                        cat = cat,
                        w = srcItem.w,
                        h = srcItem.h,
                        cost = srcItem.cost,
                        costTrue = srcItem.costTrue,
                        unlockDay = srcItem.unlockDay,
                        ngOnly = srcItem.ngOnly,
                        unlocked = srcItem.unlocked,
                        lockReason = srcItem.lockReason,
                        lockRule = srcItem.lockRule,
                        affordable = srcItem.affordable,
                        hasTrue = srcItem.hasTrue,
                        trueEligible = srcItem.trueEligible,
                        trueAffordable = srcItem.trueAffordable,
                        effectText = string.IsNullOrEmpty(srcItem.effectText) ? variantNote : variantNote + "；" + srcItem.effectText,
                    });
                }
                return list;
            }

            BuildingDatabase db = EconomyR3Mode.LoadDatabaseOrDefault();
            if (db == null) return list;
            bool free = FreeBuildMode.Active;
            foreach (BuildingData d in db.allBuildings)
            {
                if (d == null || d.isTrueVersion || d.isSpecialReplacement) continue;
                if (d.name == "fountain" || d.name == "Decoration_02" || d.name == "heart_of_sea") continue;
                string c = LegacyCat(d.buildingType);
                if (c != cat) continue;
                if (d.newGamePlusOnly && !ngPlus) continue;
                string effect = "";
                if (d.name.StartsWith("r61_") && d.prefab != null)
                {
                    R61Decoration dec = d.prefab.GetComponent<R61Decoration>();
                    if (dec != null)
                        effect = "装饰 · " + dec.groupCn + (dec.autotile ? " · 相邻同类自动拼接" : dec.swapFootprint ? " · R 切轴" : " · 自由摆放");
                }
                bool unlocked = free || (UnlockManager.Instance != null && UnlockManager.Instance.IsUnlocked(d.name));
                var it = new R5CatalogItem
                {
                    id = d.name,
                    name = string.IsNullOrEmpty(d.buildingName) ? d.name : d.buildingName,
                    cat = cat,
                    w = d.width,
                    h = d.height,
                    cost = d.cost,
                    unlockDay = d.unlockDay,
                    ngOnly = d.newGamePlusOnly,
                    unlocked = unlocked,
                    lockReason = unlocked ? null : ("第 " + d.unlockDay + " 日解锁"),
                    affordable = unlocked && (free || GameManager.Instance == null || GameManager.Instance.money >= d.cost),
                    trueEligible = false,
                    effectText = effect,
                };
                list.Add(it);
            }
            return list;
        }

        private static string LegacyCat(BuildingType t)
        {
            switch (t)
            {
                case BuildingType.Residential: return "residence";
                case BuildingType.Commercial: return "commerce";
                case BuildingType.Farmland: return "production";
                case BuildingType.Decoration: return "scenery";
                case BuildingType.Road: return "road";
                default: return "scenery";
            }
        }

        public static List<int> RelatedUids(int uid)
        {
            var list = new List<int>();
            ER3Engine e = Engine;
            if (e == null) return list;
            ER3Building self;
            if (!e.by_uid.TryGetValue(uid, out self)) return list;
            foreach (ER3EffectSource s in self.sources)
                if (s.uid > 0 && s.uid != uid && !list.Contains(s.uid)) list.Add(s.uid);
            if (self.d != null)
            {
                if (self.d.cat == "commerce" && e.routes != null)
                {
                    foreach (var kv in e.routes)
                    {
                        if (kv.Value == null) continue;
                        foreach (int[] pair in kv.Value)
                        {
                            if (pair[1] == uid && kv.Key != uid && !list.Contains(kv.Key)) list.Add(kv.Key);
                        }
                    }
                }
                else if (self.d.cat == "residence" && e.routes != null)
                {
                    List<int[]> shops;
                    if (e.routes.TryGetValue(uid, out shops) && shops != null)
                    {
                        foreach (int[] pair in shops)
                            if (pair[1] != uid && !list.Contains(pair[1])) list.Add(pair[1]);
                    }
                }
            }
            foreach (ER3Building b in e.buildings)
            {
                if (b.uid == uid || b.state != 1) continue;
                foreach (ER3EffectSource s in b.sources)
                {
                    if (s.uid == uid && !list.Contains(b.uid)) { list.Add(b.uid); break; }
                }
            }
            return list;
        }

        // Reverse lookup: active buildings whose sources reference uid
        public static List<KeyValuePair<ER3Building, double>> Beneficiaries(int uid)
        {
            var list = new List<KeyValuePair<ER3Building, double>>();
            ER3Engine e = Engine;
            if (e == null) return list;
            foreach (ER3Building b in e.buildings)
            {
                if (b.uid == uid || b.state != 1) continue;
                foreach (ER3EffectSource s in b.sources)
                {
                    if (s.uid == uid) { list.Add(new KeyValuePair<ER3Building, double>(b, s.value)); break; }
                }
            }
            return list;
        }
    }
}
