using System;
using System.Collections.Generic;
using D10 = Day10;
using UnityEngine;

namespace Day10R7
{
    // Converts the live day-9 town (ER3 engine or legacy grid) into a day10-snapshot-1 fixture.
    // Fixtures under Resources/Day10R7/snapshots are only for quick-start tests, never for normal play.
    public static class R7TownSnapshotBuilder
    {
        public static string DecorationFamily(string id)
        {
            return D10.DefCatalog.DecorationFamily(id);
        }

        static List<object> Cells(Vector2Int[] cells)
        {
            var list = new List<object>();
            foreach (Vector2Int c in cells) list.Add(new List<object> { (double)c.x, (double)c.y });
            return list;
        }

        static Dictionary<string, object> BaseRoot(string id, string title, string note, string source, EconomyR3.ER3Map map)
        {
            var root = new Dictionary<string, object>
            {
                ["schema"] = "day10-snapshot-1", ["id"] = id, ["title"] = title, ["note"] = note, ["source"] = source,
                ["seed"] = 1, ["width"] = map != null ? map.w : 100, ["height"] = map != null ? map.h : 130,
                ["grid"] = new Dictionary<string, object>
                {
                    ["cellSize"] = 0.2, ["originX"] = -4.1, ["originY"] = -12.422, ["rotationDeg"] = 45.0, ["scaleY"] = 0.5
                },
                ["fountain"] = new Dictionary<string, object> { ["id"] = "fountain", ["x"] = 27, ["y"] = 52, ["w"] = 8, ["h"] = 8 },
                ["plaza"] = new Dictionary<string, object> { ["source"] = "fountain_zone_r11_3", ["cells"] = Cells(FountainZone.PlazaCells) },
                ["plazaKeepOut"] = new Dictionary<string, object> { ["cells"] = Cells(FountainZone.InteriorCells) },
                ["buildings"] = new List<object>()
            };
            if (map != null) root["terrain"] = new Dictionary<string, object> { ["rle"] = map.ToRle() };
            return root;
        }

        public static D10.Snapshot LoadLive(out string descriptor, out Dictionary<string, object> stats)
        {
            stats = new Dictionary<string, object>();
            descriptor = null;
            Dictionary<string, object> root = null;
            if (EconomyR3Mode.Enabled && EconomyR3.EconomyR3Runtime.Active)
                root = BuildFromEngine(stats);
            if (root == null) root = BuildFromLegacy(stats);
            if (root == null) return null;
            string json = D10.Json.Write(root, false);
            descriptor = root["source"] as string;
            return D10.Snapshot.Load(json);
        }

        public static D10.Snapshot LoadFixture(string name)
        {
            string dir = !string.IsNullOrEmpty(name) && name.StartsWith("test_", StringComparison.Ordinal)
                ? R7Day10Mode.TestSnapshotResourceDir : R7Day10Mode.SnapshotResourceDir;
            TextAsset ta = Resources.Load<TextAsset>(dir + name);
            if (ta == null) return null;
            return D10.Snapshot.Load(ta.text);
        }

        public static string[] ListFixtures()
        {
            TextAsset[] all = Resources.LoadAll<TextAsset>("Day10R7/snapshots");
            var names = new List<string>();
            if (all != null) foreach (TextAsset ta in all) if (ta != null) names.Add(ta.name);
            names.Sort(StringComparer.Ordinal);
            return names.ToArray();
        }

        static Dictionary<string, object> BuildFromEngine(Dictionary<string, object> stats)
        {
            var rt = EconomyR3.EconomyR3Runtime.Instance;
            var engine = rt != null ? rt.engine : null;
            var map = EconomyR3Mode.RealMap;
            if (engine == null) return null;
            engine.EnsureComputed();
            var root = BaseRoot("live_day10", "第十日 · 实时城镇", "直接读取第九日结束时的 ER3 引擎状态；未修改建筑/人口/布局。",
                "live_er3_engine", map);
            var list = (List<object>)root["buildings"];
            int pop = engine.TotalPop();
            root["populationTotal"] = pop;
            bool heartAlive = false;
            root["hasHeartOfSea"] = false;
            root["playthrough"] = engine.ng ? 2 : 1;
            int fountainUid = -1;
            foreach (EconomyR3.ER3Building b in engine.buildings)
            {
                string cat = b.d != null ? b.d.cat : "";
                if (b.bid == "fountain")
                {
                    fountainUid = b.uid;
                    root["fountain"] = new Dictionary<string, object>
                    {
                        ["id"] = "fountain", ["x"] = b.x, ["y"] = b.y, ["w"] = b.w, ["h"] = b.h
                    };
                    continue;
                }
                string skin = rt.SkinIdForUid(b.uid);
                string defId = string.IsNullOrEmpty(skin) ? b.bid : skin;
                string baseId = b.bid;
                string kind;
                if (b.is_road || cat == "road") kind = "road";
                else if (cat == "residence") kind = "residence";
                else if (cat == "commerce" || cat == "shop") kind = "shop";
                else if (cat == "scenery")
                {
                    if (b.bid == "heart_of_sea")
                    {
                        if (b.state == 1) { heartAlive = true; kind = "ocean_heart"; }
                        else kind = "other";
                    }
                    else kind = "decoration";
                }
                else kind = "other";
                int rotState = b.rot;
                BuildingInstance liveInst = rt.InstanceForUid(b.uid);
                R56Storefront liveStore = liveInst != null ? liveInst.GetComponent<R56Storefront>() : null;
                if (liveStore != null) rotState = liveStore.State;
                else if (kind != "road")
                {
                    R55Orientable liveOri = liveInst != null ? liveInst.GetComponent<R55Orientable>() : null;
                    if (liveOri != null) rotState = liveOri.State;
                }
                var d = new Dictionary<string, object>
                {
                    ["id"] = kind == "road" ? "road_" + b.uid : defId,
                    ["uid"] = b.uid, ["kind"] = kind, ["defId"] = kind == "road" ? "road" : defId,
                    ["baseId"] = kind == "road" ? "road" : baseId, ["styleId"] = kind == "road" ? "road" : defId,
                    ["name"] = kind == "road" ? "道路" : (b.d != null ? b.d.name : defId),
                    ["x"] = b.x, ["y"] = b.y, ["w"] = b.w, ["h"] = b.h, ["rot"] = rotState,
                    ["isTrue"] = b.is_true
                };
                if (kind == "residence")
                {
                    int cap = b.d != null ? b.d.pop : 0;
                    d["capacity"] = cap;
                    d["pop"] = (int)Math.Round(b.b.pop);
                }
                else if (kind == "decoration")
                {
                    d["family"] = DecorationFamily(defId);
                }
                list.Add(d);
            }
            root["hasHeartOfSea"] = heartAlive;
            stats["source"] = "live_er3_engine";
            stats["buildings"] = list.Count;
            stats["population"] = pop;
            stats["fountainUid"] = fountainUid;
            stats["hasHeartOfSea"] = root["hasHeartOfSea"];
            stats["playthrough"] = root["playthrough"];
            return root;
        }

        static Dictionary<string, object> BuildFromLegacy(Dictionary<string, object> stats)
        {
            BuildManager bm = BuildManager.Instance;
            if (bm == null || bm.GetGrid() == null) return null;
            var map = EconomyR3Mode.RealMap;
            var root = BaseRoot("live_day10_legacy", "第十日 · 实时城镇（旧网格）", "非 R3 模式的后备读取路径。",
                "live_build_manager", map);
            var list = (List<object>)root["buildings"];
            int nextUid = 1, popSum = 0;
            bool hasHeart = false;
            foreach (PlacedObject po in bm.GetGrid().GetAllPlacedObjects())
            {
                BuildingData data = po != null ? po.GetBuildingData() : null;
                BuildingInstance inst = po != null ? po.GetInstance() : null;
                if (data == null || inst == null) continue;
                bool isTrue = data.isTrueVersion;
                string rawName = data.name ?? "";
                const string suffix = "_True";
                if (rawName.EndsWith(suffix, StringComparison.Ordinal)) rawName = rawName.Substring(0, rawName.Length - suffix.Length);
                string defId = R6SkinCatalog.SkinIdOf(rawName);
                if (string.IsNullOrEmpty(defId)) defId = rawName;
                int x = po.GetOriginX(), y = po.GetOriginY(), w = data.width, h = data.height;
                bool isFountain = data == bm.FountainBuildingData || WatercolorBuildingMap.IsFountain(data.name);
                if (isFountain)
                {
                    root["fountain"] = new Dictionary<string, object> { ["id"] = "fountain", ["x"] = x, ["y"] = y, ["w"] = w, ["h"] = h };
                    continue;
                }
                string kind;
                if (data.buildingType == BuildingType.Road) kind = "road";
                else if (data.buildingType == BuildingType.Residential) kind = "residence";
                else if (data.buildingType == BuildingType.Commercial) kind = "shop";
                else if (data.buildingType == BuildingType.Decoration)
                {
                    kind = defId == "heart_of_sea" ? "ocean_heart" : "decoration";
                    if (defId == "heart_of_sea") hasHeart = true;
                }
                else kind = "other";
                int uid = nextUid++;
                int rotState = 0;
                R56Storefront liveStore = inst.GetComponent<R56Storefront>();
                if (liveStore != null) rotState = liveStore.State;
                else
                {
                    R55Orientable liveOri = inst.GetComponent<R55Orientable>();
                    if (liveOri != null) rotState = liveOri.State;
                }
                var d = new Dictionary<string, object>
                {
                    ["id"] = kind == "road" ? "road_" + uid : defId, ["uid"] = uid, ["kind"] = kind,
                    ["defId"] = kind == "road" ? "road" : defId, ["baseId"] = kind == "road" ? "road" : rawName,
                    ["styleId"] = kind == "road" ? "road" : defId, ["name"] = kind == "road" ? "道路" : (data.buildingName ?? defId),
                    ["x"] = x, ["y"] = y, ["w"] = w, ["h"] = h, ["rot"] = rotState, ["isTrue"] = isTrue
                };
                if (kind == "residence")
                {
                    int cap = Math.Max(0, data.population);
                    d["capacity"] = cap;
                    d["pop"] = cap;
                    popSum += cap;
                }
                else if (kind == "decoration") d["family"] = DecorationFamily(defId);
                list.Add(d);
            }
            GameManager gm = GameManager.Existing;
            root["populationTotal"] = gm != null && gm.population > 0 ? gm.population : popSum;
            root["hasHeartOfSea"] = hasHeart;
            root["playthrough"] = gm != null && gm.isNewGamePlus ? 2 : 1;
            stats["source"] = "live_build_manager";
            stats["buildings"] = list.Count;
            stats["population"] = root["populationTotal"];
            return root;
        }
    }
}
