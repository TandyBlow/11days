using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using EconomyR3;
using UnityEngine;

namespace MobileUIR5
{
    // R7 Day-9 town data generation: formal economy engine, bot actions are real Place/Tick only.
    public partial class R5ScenarioRunner
    {
        private class R7Item
        {
            public string bid;
            public int rot;
            public bool done;
        }

        private class R7Sim
        {
            public ER3Engine e;
            public string strategy;
            public List<R7Item> items = new List<R7Item>();
            public List<Vector2Int> roadCandidates = new List<Vector2Int>();
            public List<Vector2Int> backbone = new List<Vector2Int>();
            public int backboneIndex;
            public List<object> actionLog = new List<object>();
            public List<object> dayLog = new List<object>();
            public int placedRoads;
            public string mode = "near";
        }

        private static void R7Add(List<R7Item> list, string bid, int count, int rot = 0)
        {
            for (int i = 0; i < count; i++) list.Add(new R7Item { bid = bid, rot = rot });
        }

        private static int R7Dist(int x, int y, int w, int h, int fx, int fy)
        {
            int cx = fx + 4, cy = fy + 4;
            int bx = x + w / 2, by = y + h / 2;
            return Mathf.Abs(bx - cx) + Mathf.Abs(by - cy);
        }

        private static bool R7TouchesRootRoad(ER3Engine e, int x, int y, int w, int h)
        {
            int W = e.w, H = e.h;
            for (int xx = x; xx < x + w; xx++)
            {
                if (y - 1 >= 0) { int i = (y - 1) * W + xx; if (e.road_at[i] >= 0 && e.inRoot[i]) return true; }
                if (y + h < H) { int i = (y + h) * W + xx; if (e.road_at[i] >= 0 && e.inRoot[i]) return true; }
            }
            for (int yy = y; yy < y + h; yy++)
            {
                if (x - 1 >= 0) { int i = yy * W + x - 1; if (e.road_at[i] >= 0 && e.inRoot[i]) return true; }
                if (x + w < W) { int i = yy * W + x + w; if (e.road_at[i] >= 0 && e.inRoot[i]) return true; }
            }
            return false;
        }

        private static bool R7TouchesFountainRect(ER3Engine e, int x, int y)
        {
            ER3Building f = e.fountain;
            if (f == null) return false;
            for (int dy = 0; dy < 2; dy++)
                for (int dx = 0; dx < 2; dx++)
                {
                    int cx = x + dx, cy = y + dy;
                    if (cx >= f.x - 1 && cx <= f.x + f.w && cy >= f.y - 1 && cy <= f.y + f.h)
                    {
                        bool inX = cx >= f.x && cx < f.x + f.w;
                        bool inY = cy >= f.y && cy < f.y + f.h;
                        if (!inX || !inY)
                        {
                            int nx = Mathf.Clamp(cx, f.x, f.x + f.w - 1);
                            int ny = Mathf.Clamp(cy, f.y, f.y + f.h - 1);
                            if (Mathf.Abs(cx - nx) + Mathf.Abs(cy - ny) == 1) return true;
                        }
                    }
                }
            return false;
        }

        private static bool R7RoadConnected(ER3Engine e, int x, int y)
        {
            if (R7TouchesFountainRect(e, x, y)) return true;
            int W = e.w, H = e.h;
            for (int dy = 0; dy < 2; dy++)
                for (int dx = 0; dx < 2; dx++)
                {
                    int cx = x + dx, cy = y + dy;
                    for (int k = 0; k < 4; k++)
                    {
                        int nx = cx + (k == 0 ? 1 : k == 2 ? -1 : 0);
                        int ny = cy + (k == 1 ? 1 : k == 3 ? -1 : 0);
                        if (nx < 0 || ny < 0 || nx >= W || ny >= H) continue;
                        int i = ny * W + nx;
                        if (e.road_at[i] >= 0 && e.inRoot[i]) return true;
                    }
                }
            return false;
        }

        private static void R7BuildRoadCandidates(R7Sim sim)
        {
            ER3Engine e = sim.e;
            var set = new HashSet<long>();
            var list = new List<Vector2Int>();
            int fx = e.fountain != null ? e.fountain.x + 4 : 31;
            int fy = e.fountain != null ? e.fountain.y + 4 : 56;
            Action<int, int> add = (x, y) =>
            {
                if (x < 0 || y < 0 || x + 2 > e.w || y + 2 > e.h || (x & 1) != 0 || (y & 1) != 0) return;
                long key = ((long)x << 32) ^ (uint)y;
                if (set.Add(key)) list.Add(new Vector2Int(x, y));
            };
            for (int y = 0; y <= e.h - 2; y += 2)
                for (int x = 0; x <= e.w - 2; x += 2) add(x, y);
            list.Sort((a, b) =>
            {
                int da = R7Dist(a.x, a.y, 2, 2, fx - 4, fy - 4);
                int db = R7Dist(b.x, b.y, 2, 2, fx - 4, fy - 4);
                if (da != db) return da.CompareTo(db);
                if (a.y != b.y) return a.y.CompareTo(b.y);
                return a.x.CompareTo(b.x);
            });
            sim.roadCandidates = list;
            var bb = new List<Vector2Int>();
            Action<int, int> addBb = (x, y) =>
            {
                if (x < 0 || y < 0 || x + 2 > e.w || y + 2 > e.h) return;
                var p = new Vector2Int(x, y);
                if (!bb.Contains(p)) bb.Add(p);
            };
            int[] xs = { 26, 28, 30, 32, 34, 36, 24, 22, 20, 18, 16, 38, 40, 42, 44, 46 };
            for (int i = 0; i < xs.Length; i++) addBb(xs[i], 50);
            int[] xs2 = { 26, 28, 30, 32, 34, 24, 22, 20, 18, 16, 36, 38, 40, 42, 44, 46 };
            for (int i = 0; i < xs2.Length; i++) addBb(xs2[i], 60);
            for (int y = 52; y <= 66; y += 2) { addBb(16, y); addBb(46, y); }
            sim.backbone = bb;
        }

        private static bool R7ExtendRoad(R7Sim sim)
        {
            ER3Engine e = sim.e;
            if (e.funds + ER3Engine.EPS < 5.0) return false;
            foreach (Vector2Int c in sim.roadCandidates)
            {
                if (!e.CanPlace("road", c.x, c.y)) continue;
                if (!R7RoadConnected(e, c.x, c.y)) continue;
                ER3Building b = e.Place("road", c.x, c.y);
                if (b == null) continue;
                e.EnsureComputed();
                sim.placedRoads++;
                sim.actionLog.Add(new Dictionary<string, object>
                {
                    ["t"] = e.t, ["day"] = e.day, ["bid"] = "road", ["x"] = c.x, ["y"] = c.y,
                    ["rot"] = 0, ["paid"] = b.paid, ["kind"] = "road",
                });
                return true;
            }
            return false;
        }

        private static bool R7TryPlaceItem(R7Sim sim, R7Item it, List<Vector2Int> cells)
        {
            ER3Engine e = sim.e;
            var def = e.Def(it.bid);
            if (def == null || !e.Unlocked(it.bid)) return false;
            double cost = e.UnitCost(it.bid, false) ?? 0.0;
            if (e.funds + ER3Engine.EPS < cost) return false;
            ER3Engine.Footprint(def, it.rot, out int w, out int h);
            bool needRoad = def.cat == "residence" || def.cat == "commerce";
            int fx = e.fountain != null ? e.fountain.x : 27;
            int fy = e.fountain != null ? e.fountain.y : 52;
            bool peripheral = sim.mode == "peripheral";
            int peripheralMin = peripheral && def.cat == "residence" ? 16 : 0;
            for (int i = 0; i < cells.Count; i++)
            {
                int x = cells[i].x, y = cells[i].y;
                if (x + w > e.w || y + h > e.h) continue;
                if (peripheralMin > 0 && R7Dist(x, y, w, h, fx, fy) < peripheralMin) continue;
                if (needRoad && !R7TouchesRootRoad(e, x, y, w, h)) continue;
                if (!e.CanPlace(it.bid, x, y, -1, it.rot)) continue;
                ER3Building b = e.Place(it.bid, x, y, rot: it.rot);
                if (b == null) continue;
                e.EnsureComputed();
                it.done = true;
                sim.actionLog.Add(new Dictionary<string, object>
                {
                    ["t"] = e.t, ["day"] = e.day, ["bid"] = it.bid, ["x"] = x, ["y"] = y,
                    ["rot"] = it.rot, ["paid"] = b.paid, ["kind"] = def.cat,
                });
                return true;
            }
            return false;
        }

        private static bool R7BotStep(R7Sim sim, List<Vector2Int> cells)
        {
            ER3Engine e = sim.e;
            e.EnsureComputed();
            if (sim.backboneIndex < sim.backbone.Count && e.funds + ER3Engine.EPS >= 5.0)
            {
                while (sim.backboneIndex < sim.backbone.Count)
                {
                    Vector2Int c = sim.backbone[sim.backboneIndex++];
                    if (!e.CanPlace("road", c.x, c.y)) continue;
                    if (!R7RoadConnected(e, c.x, c.y)) continue;
                    ER3Building rb = e.Place("road", c.x, c.y);
                    if (rb == null) continue;
                    e.EnsureComputed();
                    sim.placedRoads++;
                    sim.actionLog.Add(new Dictionary<string, object>
                    {
                        ["t"] = e.t, ["day"] = e.day, ["bid"] = "road", ["x"] = c.x, ["y"] = c.y,
                        ["rot"] = 0, ["paid"] = rb.paid, ["kind"] = "road",
                    });
                    return true;
                }
            }
            for (int i = 0; i < sim.items.Count; i++)
            {
                R7Item it = sim.items[i];
                if (it.done) continue;
                var def = e.Def(it.bid);
                if (def == null || !e.Unlocked(it.bid)) return false;
                double cost = e.UnitCost(it.bid, false) ?? 0.0;
                if (e.funds + ER3Engine.EPS < cost) return false;
                if (R7TryPlaceItem(sim, it, cells)) return true;
                return R7ExtendRoad(sim);
            }
            return false;
        }

        private static List<Vector2Int> R7CellOrder(ER3Engine e, string mode)
        {
            int fx = e.fountain != null ? e.fountain.x : 27;
            int fy = e.fountain != null ? e.fountain.y : 52;
            var list = new List<Vector2Int>(e.w * e.h);
            for (int y = 0; y < e.h; y++)
                for (int x = 0; x < e.w; x++) list.Add(new Vector2Int(x, y));
            list.Sort((a, b) =>
            {
                int da = R7Dist(a.x, a.y, 1, 1, fx, fy);
                int db = R7Dist(b.x, b.y, 1, 1, fx, fy);
                if (da != db) return mode == "peripheral" ? db.CompareTo(da) : da.CompareTo(db);
                if (a.y != b.y) return a.y.CompareTo(b.y);
                return a.x.CompareTo(b.x);
            });
            return list;
        }

        private static void R7SetupItems(R7Sim sim)
        {
            List<R7Item> q = sim.items;
            switch (sim.strategy)
            {
                case "natural_management":
                    R7Add(q, "harbor_hut", 4); R7Add(q, "stall", 4); R7Add(q, "farm", 4);
                    R7Add(q, "garden_cabin", 3); R7Add(q, "bakery", 1); R7Add(q, "grocery", 1);
                    R7Add(q, "stone_house", 2); R7Add(q, "fish_shop", 1); R7Add(q, "flower_shop", 1);
                    R7Add(q, "big_tree", 4); R7Add(q, "flowerbed", 2); R7Add(q, "bench", 2);
                    R7Add(q, "lamp", 2); R7Add(q, "well", 1); R7Add(q, "orchard", 1);
                    R7Add(q, "clinic", 1); R7Add(q, "market", 1);
                    break;
                case "residential_dense":
                    R7Add(q, "harbor_hut", 6); R7Add(q, "stall", 4); R7Add(q, "farm", 2);
                    R7Add(q, "garden_cabin", 4); R7Add(q, "stone_house", 4); R7Add(q, "stilt_house", 4);
                    R7Add(q, "courtyard_house", 4); R7Add(q, "row_house", 3); R7Add(q, "villa", 2);
                    R7Add(q, "apartment", 2); R7Add(q, "grocery", 1); R7Add(q, "well", 1);
                    R7Add(q, "clinic", 1); R7Add(q, "big_tree", 3);
                    break;
                case "commerce_first":
                    R7Add(q, "harbor_hut", 4); R7Add(q, "stall", 6); R7Add(q, "farm", 3);
                    R7Add(q, "bakery", 2); R7Add(q, "grocery", 3); R7Add(q, "garden_cabin", 2);
                    R7Add(q, "fish_shop", 3); R7Add(q, "flower_shop", 2); R7Add(q, "cafe", 2);
                    R7Add(q, "pottery_shop", 2); R7Add(q, "coastal_restaurant", 1);
                    R7Add(q, "big_tree", 2); R7Add(q, "lamp", 2);
                    break;
                case "decoration_beautify":
                    R7Add(q, "harbor_hut", 4); R7Add(q, "stall", 4); R7Add(q, "farm", 3);
                    R7Add(q, "garden_cabin", 4); R7Add(q, "stone_house", 3); R7Add(q, "bakery", 1);
                    R7Add(q, "grocery", 1); R7Add(q, "well", 1);
                    var decor = new List<R61DecorationEconomy.Entry>(R61DecorationEconomy.Entries.Values);
                    decor.Sort((a, b) =>
                    {
                        int c = a.unlock_day.CompareTo(b.unlock_day);
                        if (c != 0) return c;
                        c = a.price.CompareTo(b.price);
                        if (c != 0) return c;
                        return string.CompareOrdinal(a.id, b.id);
                    });
                    foreach (var d in decor)
                    {
                        int rot = 0;
                        if (d.swap_footprint && (d.id == "r61_koi_pool" || d.id == "r61_rose_arch")) rot = 1;
                        q.Add(new R7Item { bid = d.id, rot = rot });
                    }
                    break;
                case "peripheral_residential":
                    R7Add(q, "harbor_hut", 4); R7Add(q, "stall", 4); R7Add(q, "farm", 2);
                    R7Add(q, "garden_cabin", 3); R7Add(q, "stone_house", 4); R7Add(q, "stilt_house", 3);
                    R7Add(q, "courtyard_house", 3); R7Add(q, "row_house", 2); R7Add(q, "villa", 2);
                    R7Add(q, "apartment", 1); R7Add(q, "grocery", 2); R7Add(q, "clinic", 1);
                    R7Add(q, "well", 1); R7Add(q, "big_tree", 4);
                    sim.mode = "peripheral";
                    break;
            }
        }

        private static Dictionary<string, object> R7Summary(ER3Engine e, string strategy)
        {
            double incomeRes = e.flow != null && e.flow.ContainsKey("income_res") ? e.flow["income_res"] : 0;
            double incomeShop = e.flow != null && e.flow.ContainsKey("income_shop") ? e.flow["income_shop"] : 0;
            double spend = e.flow != null && e.flow.ContainsKey("spend") ? e.flow["spend"] : 0;
            double refund = e.flow != null && e.flow.ContainsKey("refund") ? e.flow["refund"] : 0;
            int decor = 0;
            double decorSpend = 0;
            int roadCells = 0;
            int roadBuildings = 0;
            int nonRoad = 0;
            var counts = new Dictionary<string, int>();
            foreach (ER3Building b in e.buildings)
            {
                counts.TryGetValue(b.bid, out int c); counts[b.bid] = c + 1;
                if (b.is_road) { roadBuildings++; if (b.road_cells != null) roadCells += b.road_cells.Count; }
                else nonRoad++;
                if (b.bid != null && b.bid.StartsWith("r61_", StringComparison.Ordinal))
                {
                    decor++;
                    decorSpend += b.paid;
                }
            }
            return new Dictionary<string, object>
            {
                ["strategy"] = strategy, ["day_completed"] = 9, ["engine_day_after"] = e.day, ["t"] = e.t,
                ["funds"] = e.funds, ["stock"] = e.stock, ["population"] = e.TotalPop(),
                ["building_count"] = e.buildings.Count, ["non_road_buildings"] = nonRoad,
                ["road_buildings"] = roadBuildings, ["road_cells"] = roadCells,
                ["decoration_count"] = decor, ["decoration_spend"] = decorSpend,
                ["cumulative_income"] = incomeRes + incomeShop, ["cumulative_income_res"] = incomeRes,
                ["cumulative_income_shop"] = incomeShop, ["cumulative_spend"] = spend, ["cumulative_refund"] = refund,
                ["actions_paid"] = e.actions, ["failed_actions"] = e.failed_actions,
                ["counts"] = counts,
            };
        }

        private static Dictionary<string, object> R7RawSnapshot(R7Sim sim, string sourceKind, Dictionary<string, object> extraMeta = null)
        {
            ER3Engine e = sim.e;
            Dictionary<string, object> state = e.ExportState();
            var meta = new Dictionary<string, object>
            {
                ["method"] = sourceKind == "formal_ui_full_run"
                    ? "real formal UI flow via R5 scenario full9; engine state exported at day 9 settlement"
                    : "formal ER3Engine config + RealMap; every action is a real Place/Tick with normal cost/unlock/route rules",
                ["no_direct_edits"] = true, ["playthrough"] = 1,
                ["rules"] = new Dictionary<string, object>
                {
                    ["initial_funds"] = e.rules.initial_funds, ["initial_goods"] = e.rules.initial_goods,
                    ["day_seconds"] = e.rules.day_seconds, ["days"] = e.rules.days,
                },
                ["config_version"] = e.config.version, ["map_hash"] = e.map.terrainHash,
                ["decoration_config"] = R61DecorationEconomy.Schema,
            };
            if (extraMeta != null) foreach (var kv in extraMeta) meta[kv.Key] = kv.Value;
            return new Dictionary<string, object>
            {
                ["schema"] = "r7-day9-raw-1", ["strategy"] = sim.strategy, ["source_kind"] = sourceKind,
                ["day"] = 9, ["engine_day"] = e.day, ["t"] = e.t,
                ["summary"] = R7Summary(e, sim.strategy),
                ["engine"] = state,
                ["daily"] = e.daily,
                ["flow"] = e.flow,
                ["actions_log"] = sim.actionLog,
                ["day_log"] = sim.dayLog,
                ["meta"] = meta,
            };
        }

        private static void R7WriteRaw(string outDir, string fileName, Dictionary<string, object> raw)
        {
            Directory.CreateDirectory(outDir);
            File.WriteAllText(Path.Combine(outDir, fileName), ER3Json.Write(raw, true), new UTF8Encoding(false));
        }

        // Called from RunFull9 when the real UI run reaches day 10 finale (day 9 settled).
        private void R7ExportFull9(ER3Engine e)
        {
            try
            {
                var sim = new R7Sim { e = e, strategy = "natural_management_full9" };
                var raw = R7RawSnapshot(sim, "formal_ui_full_run", new Dictionary<string, object>
                {
                    ["steps_done"] = f9Report.ContainsKey("steps_done") ? f9Report["steps_done"] : 0,
                    ["steps_failed"] = f9Report.ContainsKey("steps_failed") ? f9Report["steps_failed"] : 0,
                    ["day_log_text"] = new List<object>(f9DayLog.ToArray()),
                });
                R7WriteRaw(outDir, "r7_raw_natural_full9.json", raw);
                Debug.Log("[R7] full9 raw snapshot written");
            }
            catch (Exception ex) { Debug.LogError("[R7] full9 raw snapshot failed: " + ex.Message); }
        }

        private IEnumerator RunR7Day9Export()
        {
            yield return WaitActive(30f);
            GameManager gm = GameManager.Instance;
            EconomyR3Runtime rt = EconomyR3Runtime.Instance;
            Check("r7 isolated", SaveManager.IsIsolated, SaveManager.GetSaveFilePath());
            Check("r7 formal mode", EconomyR3Mode.Enabled && WatercolorBuildingMap.Formal,
                "enabled=" + EconomyR3Mode.Enabled + " formal=" + WatercolorBuildingMap.Formal);
            ER3Engine live = rt != null ? rt.engine : null;
            Check("r7 config decorations 32", EconomyR3Mode.Config.buildings.Count == 32 && EconomyR3Mode.Config.decorations.Count == 32,
                "base=" + EconomyR3Mode.Config.buildings.Count + " decor=" + EconomyR3Mode.Config.decorations.Count);
            Check("r7 real map", EconomyR3Mode.RealMap.w == 100 && EconomyR3Mode.RealMap.h == 130 && EconomyR3Mode.RealMap.terrainHash == "0ea767c63fd0",
                "map=" + EconomyR3Mode.RealMap.terrainHash);
            string[] strategies = { "natural_management", "residential_dense", "commerce_first", "decoration_beautify", "peripheral_residential" };
            var reports = new List<object>();
            int checksOk = 0;
            foreach (string strategy in strategies)
            {
                var sim = new R7Sim { e = new ER3Engine(EconomyR3Mode.RealMap, EconomyR3Mode.Config, playthrough: 1, init_fountain: true), strategy = strategy };
                R7SetupItems(sim);
                R7BuildRoadCandidates(sim);
                sim.e.EnsureComputed();
                List<Vector2Int> cells = R7CellOrder(sim.e, sim.mode);
                int lastDay = 1;
                float t0 = Time.realtimeSinceStartup;
                int totalTicks = 9 * (int)sim.e.rules.day_seconds;
                for (int k = 0; k < totalTicks; k++)
                {
                    if (sim.e.day <= 9) R7BotStep(sim, cells);
                    sim.e.Tick();
                    if (sim.e.day != lastDay)
                    {
                        lastDay = sim.e.day;
                        if (sim.e.daily.Count > 0)
                        {
                            var row = sim.e.daily[sim.e.daily.Count - 1];
                            sim.dayLog.Add(new Dictionary<string, object>
                            {
                                ["day"] = J.Int(row, "day"), ["t"] = sim.e.t, ["buildings"] = sim.e.buildings.Count,
                                ["pop"] = sim.e.TotalPop(), ["funds"] = Math.Round(sim.e.funds, 3),
                                ["stock"] = Math.Round(sim.e.stock, 3),
                                ["daily_funds"] = J.Num(row, "funds"), ["gross_income"] = J.Num(row, "gross_income"),
                                ["spend"] = J.Num(row, "spend"),
                            });
                        }
                    }
                }
                sim.e.EnsureComputed();
                var sum = R7Summary(sim.e, strategy);
                var raw = R7RawSnapshot(sim, "formal_engine_simulation");
                string fn = "r7_raw_" + strategy + ".json";
                R7WriteRaw(outDir, fn, raw);
                bool ok = J.Int(sum, "building_count") > 1 && J.Int(sum, "population") > 0 && J.Int(sum, "road_cells") > 0
                    && J.Num(sum, "cumulative_income") > 0 && J.Int(sum, "actions_paid") > 0;
                Check("r7 strategy " + strategy, ok,
                    "b=" + J.Int(sum, "building_count") + " pop=" + J.Int(sum, "population")
                    + " roads=" + J.Int(sum, "road_cells") + " income=" + Math.Round(J.Num(sum, "cumulative_income"), 1)
                    + " decor=" + J.Int(sum, "decoration_count") + " decorSpend=" + Math.Round(J.Num(sum, "decoration_spend"), 1)
                    + " funds=" + Math.Round(J.Num(sum, "funds"), 1) + " sec=" + Math.Round(Time.realtimeSinceStartup - t0, 2));
                if (ok) checksOk++;
                if (strategy == "decoration_beautify")
                {
                    Check("r7 decoration all32", J.Int(sum, "decoration_count") == 32 && J.Num(sum, "decoration_spend") > 0,
                        "count=" + J.Int(sum, "decoration_count") + " spend=" + J.Num(sum, "decoration_spend"));
                    if (J.Int(sum, "decoration_count") == 32) checksOk++;
                }
                var report = new Dictionary<string, object>
                {
                    ["strategy"] = strategy, ["file"] = fn, ["summary"] = sum,
                    ["day_log_count"] = sim.dayLog.Count, ["action_count"] = sim.actionLog.Count,
                    ["seconds"] = Math.Round(Time.realtimeSinceStartup - t0, 2),
                };
                reports.Add(report);
            }
            R6Write("r7_day9_raw_report.json", new Dictionary<string, object>
            {
                ["schema"] = "r7-day9-raw-report-1", ["checksOk"] = checksOk, ["strategies"] = reports,
                ["liveEngineBuildings"] = live != null ? live.buildings.Count : -1,
                ["note"] = "raw engine snapshots; standardized export via Tools/r7/export_day9_town.py",
            });
            Check("r7 five strategies ok", checksOk >= 5, "ok=" + checksOk);
        }
    }
}
