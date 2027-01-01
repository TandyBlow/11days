using System;
using System.Collections.Generic;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Text;
using EconomyR3;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MobileUIR5
{
    // R12.3.5: nine-day manual economy decided from visible state; no fixed build queue.
    public partial class R5ScenarioRunner
    {
        private const double R1235PlaceCost = 2.6757;
        private const double R1235RoadCost = 1.998;
        private const double R1235CollectCost = 0.892;
        private const double R1235AdvanceCost = 0.892;
        private const double R1235RestockCost = 0.892;
        private const double R1235HarvestCost = 0.892;
        private const double R1235PlantCost = 1.5583;

        private bool r1235TrackClicks;
        private int r1235Clicks, r1235Pans;
        private readonly Dictionary<int, int> r1235ClicksByDay = new Dictionary<int, int>();
        private readonly Dictionary<int, int> r1235PansByDay = new Dictionary<int, int>();
        private System.Random r1235Rng;
        private string r1235ConfigLabel = "A";
        private string r1235Strategy = "balanced";
        private int r1235Interval = 3, r1235Seed;
        private int r1235Seq, r1235Retries, r1235Failures;
        private bool r1235LastPlaceOk;
        private string r1235LastPlaceWhy = "";
        private int r1235LastPlaceUid, r1235LastPlaceX, r1235LastPlaceY;

        private string r124Route = "balanced", r124ClaimMode = "immediate";
        private int r124StopDay = 9;
        private readonly List<double[]> r124SimReal = new List<double[]>();
        private string r1235PlanKind = "none", r1235PlanReason = "", r1235PlanBid = "";
        private int r1235PlanX = -1, r1235PlanY = -1, r1235PlanBlocks;
        private Vector2Int r1235PlanStart, r1235PlanEnd;
        private List<Vector2Int> r1235PlanPath;

        private string r1235SegReason;
        private double r1235SegStart, r1235SegFunds, r1235SegMinCost;
        private int r1235SegDay;
        private readonly List<Dictionary<string, object>> r1235Segments = new List<Dictionary<string, object>>();
        private readonly Dictionary<int, double> r1235ReadySince = new Dictionary<int, double>();
        private double r1235LastExpansionT;

        private void R1235NoteClick()
        {
            if (!r1235TrackClicks) return;
            r1235Clicks++;
            GameManager g = GameManager.Instance;
            int d = g != null ? g.day : 0;
            r1235ClicksByDay.TryGetValue(d, out int c);
            r1235ClicksByDay[d] = c + 1;
        }

        private void R1235NotePan()
        {
            if (!r1235TrackClicks) return;
            r1235Pans++;
            GameManager g = GameManager.Instance;
            int d = g != null ? g.day : 0;
            r1235PansByDay.TryGetValue(d, out int c);
            r1235PansByDay[d] = c + 1;
        }

        private static string R1235StrategyCode(string s)
        {
            switch (s)
            {
                case "balanced": return "bal";
                case "residence_first": return "res";
                case "commerce_first": return "com";
                case "casual_planning": return "cas";
                case "planting_first": return "grw";
                default: return "x";
            }
        }

        private static string R1235NormStrategy(string s)
        {
            if (string.IsNullOrEmpty(s)) return "balanced";
            s = s.Trim().ToLowerInvariant();
            if (s == "balance" || s == "均衡") return "balanced";
            if (s == "residence" || s == "residence-first") return "residence_first";
            if (s == "commerce" || s == "commerce-first") return "commerce_first";
            if (s == "casual" || s == "casual-planning" || s == "休闲规划") return "casual_planning";
            if (s == "planting" || s == "planting-first" || s == "planting_first") return "planting_first";
            return s;
        }

        private static string R1235Category(ER3Building b, ER3Engine e)
        {
            if (b.is_road) return "road";
            if ((e.fountain != null && b.uid == e.fountain.uid) || b.bid == "fountain") return "fountain";
            if (b.bid == "farm") return "farm";
            if (b.d == null) return "other";
            if (b.d.cat == "residence") return "residence";
            if (b.d.cat == "commerce") return "commerce";
            if (b.d.cat == "scenery" || b.d.cat == "public") return "decoration";
            return "other";
        }

        private Dictionary<string, object> R1235Snap(ER3Engine e, GameManager gm, string tag, float realS, int landCells)
        {
            int nonroad = 0, completed = 0, roadBlocks = 0, roadCells = 0, fountain = 0, farm = 0;
            int residential = 0, commercial = 0, decoration = 0, other = 0, constructing = 0, pendingN = 0;
            int resShopOpen = 0, resShopAcc = 0;
            double pendingSum = 0, area = 0;
            foreach (ER3Building b in e.buildings)
            {
                string cat = R1235Category(b, e);
                if (b.is_road)
                {
                    roadBlocks++;
                    roadCells += b.road_cells != null ? b.road_cells.Count : b.w * b.h;
                    continue;
                }
                nonroad++;
                if (b.state == 1) completed++;
                if (b.state == 0) constructing++;
                if (b.income_ready || (b.shop_phase == 2 && b.pending_income > 0.001) || b.crop_phase == 2) pendingN++;
                pendingSum += b.pending_income;
                area += b.w * b.h;
                if (cat == "fountain") fountain++;
                else if (cat == "farm") farm++;
                else if (cat == "residence") residential++;
                else if (cat == "commerce") commercial++;
                else if (cat == "decoration") decoration++;
                else other++;
                if (b.d != null && (b.d.cat == "residence" || b.d.cat == "commerce") && b.state == 1)
                {
                    resShopOpen++;
                    if (b.accessible) resShopAcc++;
                }
            }
            var ds = e.day_stats;
            return new Dictionary<string, object>
            {
                ["tag"] = tag, ["day"] = gm.day, ["engine_day"] = e.day, ["t"] = e.t,
                ["remaining_game_s"] = Math.Round(Math.Max(0.0, e.rules.days * e.rules.day_seconds - e.t), 2),
                ["real_s"] = Math.Round((double)realS, 2), ["game_day_left"] = Math.Round(gm.DayTimeRemaining, 2),
                ["time_scale"] = Math.Round((double)Time.timeScale, 2), ["speed_index"] = ui != null ? ui.SpeedIndex : -1,
                ["funds"] = Math.Round(e.funds, 3), ["stock"] = Math.Round(e.stock, 3), ["cap"] = Math.Round(e.cap, 2), ["pop"] = e.TotalPop(),
                ["xp"] = Math.Round(e.xp, 2), ["level"] = e.Level,
                ["pending_drops"] = e.pending_drops.Count, ["pending_funds"] = Math.Round(e.PendingAmount("funds"), 3),
                ["pending_goods"] = Math.Round(e.PendingAmount("goods"), 3), ["pending_xp"] = Math.Round(e.PendingAmount("xp"), 3),
                ["buildings"] = e.buildings.Count, ["nonroad_placed"] = nonroad, ["nonroad_completed"] = completed,
                ["road_blocks"] = roadBlocks, ["road_cells"] = roadCells, ["fountain"] = fountain, ["farm"] = farm,
                ["residential"] = residential, ["commercial"] = commercial, ["decoration"] = decoration, ["other"] = other,
                ["constructing"] = constructing, ["pending_ready"] = pendingN, ["pending_end"] = Math.Round(pendingSum, 3),
                ["accessible_rate"] = resShopOpen > 0 ? Math.Round((double)resShopAcc / resShopOpen, 4) : 1.0,
                ["land_coverage"] = landCells > 0 ? Math.Round(area / landCells, 4) : 0.0,
                ["gross_res"] = Math.Round(J.Num(ds, "gross_res", 0), 3), ["gross_shop"] = Math.Round(J.Num(ds, "gross_shop", 0), 3),
                ["spend"] = Math.Round(J.Num(ds, "spend", 0), 3), ["prod"] = Math.Round(J.Num(ds, "prod", 0), 3),
                ["sold"] = Math.Round(J.Num(ds, "sold", 0), 3), ["waste"] = Math.Round(J.Num(ds, "waste", 0), 3),
                ["life"] = Math.Round(J.Num(ds, "life", 0), 3), ["day_actions_engine"] = J.Int(ds, "actions", 0),
                ["failed_actions_engine"] = J.Int(ds, "failed_actions", 0), ["collects_engine"] = J.Int(ds, "collects", 0),
                ["restocks_engine"] = J.Int(ds, "restocks", 0), ["plants_engine"] = J.Int(ds, "plants", 0), ["harvests_engine"] = J.Int(ds, "harvests", 0),
                ["daily_rows"] = e.daily != null ? e.daily.Count : 0,
            };
        }

        private void R123Full9KeySave(GameManager gm, string dir, string tag)
        {
            try
            {
                Directory.CreateDirectory(dir);
                gm.SaveGameState();
                string savedir = EconomyR3Mode.ArgValue("-savedir");
                string src = !string.IsNullOrEmpty(savedir) ? Path.Combine(savedir, "savegame.json") : Path.Combine(Application.persistentDataPath, "savegame.json");
                if (File.Exists(src)) File.Copy(src, Path.Combine(dir, tag + ".json"), true);
            }
            catch (Exception ex) { Debug.LogWarning("[R123Full9] key save failed " + tag + ": " + ex.Message); }
        }

        private static bool R9Touches(RectInt a, RectInt b)
        {
            bool xAdj = (a.xMax == b.xMin || b.xMax == a.xMin) && (Mathf.Min(a.yMax, b.yMax) > Mathf.Max(a.yMin, b.yMin));
            bool yAdj = (a.yMax == b.yMin || b.yMax == a.yMin) && (Mathf.Min(a.xMax, b.xMax) > Mathf.Max(a.xMin, b.xMin));
            return xAdj || yAdj;
        }

        private static bool R1235Overlap(RectInt a, RectInt b)
        {
            return a.xMin < b.xMax && b.xMin < a.xMax && a.yMin < b.yMax && b.yMin < a.yMax;
        }

        private bool R1235FindCellNearRoad(EconomyR3Runtime r3, ER3Engine e, BuildingData data, out int px, out int py)
        {
            px = py = -1;
            if (e == null || data == null) return false;
            Vector2Int fp = R56Storefront.Footprint(data, 0);
            float fcx = e.map.fountainX + 5f, fcy = e.map.fountainY + 5f;
            float best = 1e9f;
            foreach (ER3Building road in e.buildings)
            {
                if (!road.is_road || !road.accessible) continue;
                R1235TryLotEdges(r3, e, data, fp, new RectInt(road.x, road.y, road.w, road.h), null, fcx, fcy, ref best, ref px, ref py);
            }
            return px >= 0;
        }

        private void R1235TryLotEdges(EconomyR3Runtime r3, ER3Engine e, BuildingData data, Vector2Int fp, RectInt rect,
            List<RectInt> avoid, float fcx, float fcy, ref float best, ref int px, ref int py)
        {
            int x0 = rect.x - fp.x, x1 = rect.x + rect.width;
            int y0 = rect.y - fp.y, y1 = rect.y + rect.height;
            int ys = rect.y - fp.y + 1, ye = rect.y + rect.height - 1;
            int xs = rect.x - fp.x + 1, xe = rect.x + rect.width - 1;
            for (int y = ys; y <= ye; y++) { R1235TryLot(r3, e, data, fp, x0, y, avoid, fcx, fcy, ref best, ref px, ref py); R1235TryLot(r3, e, data, fp, x1, y, avoid, fcx, fcy, ref best, ref px, ref py); }
            for (int x = xs; x <= xe; x++) { R1235TryLot(r3, e, data, fp, x, y0, avoid, fcx, fcy, ref best, ref px, ref py); R1235TryLot(r3, e, data, fp, x, y1, avoid, fcx, fcy, ref best, ref px, ref py); }
        }

        private void R1235TryLot(EconomyR3Runtime r3, ER3Engine e, BuildingData data, Vector2Int fp, int x, int y,
            List<RectInt> avoid, float fcx, float fcy, ref float best, ref int px, ref int py)
        {
            if (x < 0 || y < 0 || x + fp.x > e.w || y + fp.y > e.h) return;
            var cell = new RectInt(x, y, fp.x, fp.y);
            if (avoid != null)
                foreach (RectInt a in avoid) if (R1235Overlap(cell, a)) return;
            float score = Mathf.Abs(x + fp.x * 0.5f - fcx) + Mathf.Abs(y + fp.y * 0.5f - fcy);
            if (score >= best) return;
            if (!r3.CanPlaceBuildingRot(data, x, y, 0)) return;
            best = score; px = x; py = y;
        }

        private bool R1235FindLotNearBlocks(EconomyR3Runtime r3, ER3Engine e, BuildingData data, List<RectInt> blocks, out int px, out int py)
        {
            px = py = -1;
            if (e == null || data == null) return false;
            Vector2Int fp = R56Storefront.Footprint(data, 0);
            float fcx = e.map.fountainX + 5f, fcy = e.map.fountainY + 5f;
            float best = 1e9f;
            foreach (RectInt rect in blocks)
                R1235TryLotEdges(r3, e, data, fp, rect, blocks, fcx, fcy, ref best, ref px, ref py);
            return px >= 0;
        }

        private bool R1235RoadCandidate(EconomyR3Runtime r3, ER3Engine e, BuildingData road, BuildingData want, out Vector2Int start, out Vector2Int end, out List<Vector2Int> path)
        {
            start = end = Vector2Int.zero;
            path = new List<Vector2Int>();
            if (e == null || road == null || want == null) return false;
            int rw = Mathf.Max(1, road.width), rh = Mathf.Max(1, road.height);
            float fcx = e.map.fountainX + 4f, fcy = e.map.fountainY + 4f;
            var tmp = new List<Vector2Int>();
            int[][] dirs = { new[] { 0, 1 }, new[] { 1, 0 }, new[] { 0, -1 }, new[] { -1, 0 } };
            for (int bi = e.buildings.Count - 1; bi >= 0; bi--)
            {
                ER3Building b = e.buildings[bi];
                if (!b.is_road || !b.accessible) continue;
                float bx = b.x + b.w * 0.5f, by = b.y + b.h * 0.5f;
                float dx = bx - fcx, dy = by - fcy;
                // outward directions first so roads grow toward open land
                var order = new int[4];
                var dots = new float[4];
                for (int k = 0; k < 4; k++) { order[k] = k; dots[k] = dirs[k][0] * dx + dirs[k][1] * dy; }
                for (int i = 0; i < 4; i++)
                    for (int j = i + 1; j < 4; j++)
                        if (dots[order[j]] > dots[order[i]]) { int t = order[i]; order[i] = order[j]; order[j] = t; }
                foreach (int oi in order)
                {
                    int[] dir = dirs[oi];
                    int sx = dir[0] > 0 ? b.x + b.w : (dir[0] < 0 ? b.x - rw : b.x);
                    int sy = dir[1] > 0 ? b.y + b.h : (dir[1] < 0 ? b.y - rh : b.y);
                    if (sx < 0 || sy < 0 || sx + rw > e.w || sy + rh > e.h) continue;
                    if (!r3.CanPlaceBuilding(road, sx, sy)) continue;
                    if (!R9Touches(new RectInt(sx, sy, rw, rh), new RectInt(b.x, b.y, b.w, b.h))) continue;
                    int ex = sx + dir[0] * rw, ey = sy + dir[1] * rh;
                    if (ex < 0 || ey < 0 || ex + rw > e.w || ey + rh > e.h || !r3.CanPlaceBuilding(road, ex, ey)) continue;
                    tmp.Clear();
                    BuildManager.ComputeRoadPathStraight(new Vector2Int(sx, sy), new Vector2Int(ex, ey), rw, rh, tmp);
                    if (tmp.Count < 2 || tmp.Count > 4) continue;
                    bool ok = true;
                    var blocks = new List<RectInt>();
                    foreach (Vector2Int c in tmp)
                    {
                        if (!r3.CanPlaceBuilding(road, c.x, c.y)) { ok = false; break; }
                        blocks.Add(new RectInt(c.x, c.y, rw, rh));
                    }
                    if (!ok) continue;
                    int lx, ly;
                    if (!R1235FindLotNearBlocks(r3, e, want, blocks, out lx, out ly)) continue;
                    start = new Vector2Int(sx, sy); end = new Vector2Int(ex, ey);
                    path = new List<Vector2Int>(tmp);
                    return true;
                }
            }
            return false;
        }

        private double R1235UnitCost(BuildingData data)
        {
            return R5Data.UnitCost(data);
        }

        private double R1235MinEntry(ER3Engine e)
        {
            double best = 1e9;
            foreach (var kv in e.config.byId)
            {
                ER3BuildingDef def = kv.Value;
                if (def == null || def.gift) continue;
                if (!e.Unlocked(kv.Key)) continue;
                if (def.cost > 1e-9 && def.cost < best) best = def.cost;
            }
            return best;
        }

        private class R1235Lists
        {
            public readonly List<ER3Building> collectRes = new List<ER3Building>();
            public readonly List<ER3Building> collectShop = new List<ER3Building>();
            public readonly List<ER3Building> advanceRes = new List<ER3Building>();
            public readonly List<ER3Building> advanceShop = new List<ER3Building>();
            public readonly List<ER3Building> harvest = new List<ER3Building>();
            public readonly List<ER3Building> plant = new List<ER3Building>();
            public readonly List<ER3Building> restock = new List<ER3Building>();
        }

        private R1235Lists R1235GetLists(ER3Engine e, GameManager gm)
        {
            var L = new R1235Lists();
            double remaining = e.rules.days * e.rules.day_seconds - e.t;
            var readyNow = new HashSet<int>();
            foreach (ER3Building b in e.buildings)
            {
                if (b.d == null || b.is_road) continue;
                if (b.d.cat == "residence")
                {
                    int stages = b.build_stages > 0 ? b.build_stages : e.ManualRules.StagesFor(b.bid, b.w * b.h);
                    if (b.state == 1 && b.income_ready)
                    {
                        L.collectRes.Add(b); readyNow.Add(b.uid);
                        if (!r1235ReadySince.ContainsKey(b.uid)) r1235ReadySince[b.uid] = e.t;
                    }
                    else if (b.state == 0 && b.build_stage < stages && e.t + 1e-6 >= b.stage_until) L.advanceRes.Add(b);
                }
                else if (b.d.cat == "commerce")
                {
                    int stages = b.build_stages > 0 ? b.build_stages : e.ManualRules.StagesFor(b.bid, b.w * b.h);
                    if (b.state == 0 && b.build_stage < stages && e.t + 1e-6 >= b.stage_until) L.advanceShop.Add(b);
                    else if (b.state == 1)
                    {
                        if (b.shop_phase == 2) L.collectShop.Add(b);
                        else if (b.shop_phase == 0 && remaining > 15.0 && e.t + 1e-6 >= b.down_until && e.stock + 1e-6 >= e.ManualRules.RestockFor(b.bid)) L.restock.Add(b);
                    }
                }
                else if (b.bid == "farm" && b.state == 1)
                {
                    if (b.crop_phase == 2 && e.stock + e.PendingAmount("goods") + b.b.yield <= e.cap + 1e-6) L.harvest.Add(b);
                    else if (b.crop_phase == 0) L.plant.Add(b);
                }
            }
            var stale = new List<int>();
            foreach (int uid in r1235ReadySince.Keys) if (!readyNow.Contains(uid)) stale.Add(uid);
            foreach (int uid in stale) r1235ReadySince.Remove(uid);
            L.collectRes.Sort((a, b) => b.pending_income.CompareTo(a.pending_income));
            L.collectShop.Sort((a, b) => b.pending_income.CompareTo(a.pending_income));
            L.restock.Sort((a, b) => { int c = b.b.sales_ps.CompareTo(a.b.sales_ps); return c != 0 ? c : a.uid.CompareTo(b.uid); });
            L.advanceRes.Sort((a, b) => a.uid.CompareTo(b.uid));
            L.advanceShop.Sort((a, b) => a.uid.CompareTo(b.uid));
            L.harvest.Sort((a, b) => a.uid.CompareTo(b.uid));
            L.plant.Sort((a, b) => a.uid.CompareTo(b.uid));
            return L;
        }

        private List<string> R1235BuildPriority(ER3Engine e, string strategy)
        {
            int res = 0, shops = 0, farms = 0;
            foreach (ER3Building b in e.buildings)
            {
                if (b.d == null) continue;
                if (b.d.cat == "residence") res++;
                else if (b.d.cat == "commerce" && !b.is_road) shops++;
                if (b.bid == "farm") farms++;
            }
            double pop = e.TotalPop();
            string[] resC = { "garden_cabin", "harbor_hut", "stone_house", "courtyard_house", "stilt_house", "villa", "row_house", "apartment" };
            string[] shopC = { "stall", "bakery", "grocery", "fish_shop", "flower_shop", "cafe", "pottery_shop", "coastal_restaurant" };
            var outL = new List<string>();
            var resU = new List<string>();
            var shopU = new List<string>();
            foreach (string s in resC) if (e.Unlocked(s)) resU.Add(s);
            foreach (string s in shopC) if (e.Unlocked(s)) shopU.Add(s);
            if (strategy == "residence_first")
            {
                if (farms == 0 && res >= 1 && e.stock < 90) { outL.Add("farm"); return outL; }
                if (farms < Math.Max(1, (int)Math.Ceiling(pop / 60.0)) && res >= 1 && e.stock < 120) { outL.Add("farm"); return outL; }
                outL.AddRange(resU); outL.Add("farm"); return outL;
            }
            if (strategy == "commerce_first")
            {
                if (res == 0) { outL.Add("garden_cabin"); outL.Add("harbor_hut"); return outL; }
                if ((farms == 0 && e.stock < 90) || (farms < (int)Math.Ceiling(shops / 2.0) && e.stock < 100)) { outL.Add("farm"); return outL; }
                if (res <= shops) { foreach (string s in resC) if (e.Unlocked(s)) outL.Add(s); return outL; }
                outL.AddRange(shopU); outL.AddRange(resU); outL.Add("farm"); return outL;
            }
            if (strategy == "balanced")
            {
                if (res == 0) { outL.Add("garden_cabin"); outL.Add("harbor_hut"); return outL; }
                if (shops == 0) { outL.Add("stall"); outL.Add("bakery"); outL.Add("grocery"); return outL; }
                if (farms == 0) { outL.Add("farm"); return outL; }
                double rr = res / 2.0, ss = shops, ff = farms;
                if (rr <= ss && rr <= ff) outL.AddRange(resU);
                else if (ss <= ff) { outL.AddRange(shopU); outL.Add("farm"); }
                else outL.Add("farm");
                return outL;
            }
            if (strategy == "planting_first")
            {
                if (res == 0) { outL.Add("harbor_hut"); outL.Add("garden_cabin"); return outL; }
                if (farms == 0) { outL.Add("farm"); return outL; }
                if (e.stock + e.PendingAmount("goods") < 90 && farms < 4) { outL.Add("farm"); return outL; }
                if (shops == 0) { outL.Add("stall"); outL.Add("bakery"); return outL; }
                if (farms < 3) { outL.Add("farm"); return outL; }
                outL.AddRange(resU); outL.AddRange(shopU); outL.Add("farm");
                return outL;
            }
            if (res == 0) { outL.Add("harbor_hut"); outL.Add("garden_cabin"); return outL; }
            int targetFarm = Math.Max(1, (int)Math.Ceiling(pop / 50.0));
            int targetShop = Math.Max(1, (int)Math.Ceiling(pop / 30.0));
            if (e.stock < 70 && farms < targetFarm + 1) { outL.Add("farm"); return outL; }
            if (shops == 0 && pop >= 6) { outL.Add("stall"); outL.Add("bakery"); return outL; }
            if (res <= shops * 2 + 1) { outL.AddRange(resU); outL.Add("farm"); return outL; }
            if (shops < targetShop) { outL.AddRange(shopU); outL.AddRange(resU); return outL; }
            if (e.stock < 120 && farms < targetFarm) { outL.Add("farm"); return outL; }
            outL.AddRange(resU); outL.AddRange(shopU); return outL;
        }

        private double R1235TimeHorizon(ER3Engine e, string bid, ER3BuildingDef d)
        {
            if (d.cat == "residence") return e.ManualRules.residence_cycle_sec + R1235CollectCost;
            if (bid == "farm") return 30.0 + R1235HarvestCost;
            if (d.cat == "commerce") return Math.Min(e.ManualRules.shop_open_max_sec, 30.0) + R1235RestockCost + R1235CollectCost;
            return 20.0;
        }

        private bool R1235PlanBuild(EconomyR3Runtime r3, ER3Engine e, string strategy)
        {
            r1235PlanKind = "none"; r1235PlanReason = ""; r1235PlanBid = ""; r1235PlanPath = null;
            List<string> bids = R1235BuildPriority(e, strategy);
            double funds = e.funds;
            double remaining = e.rules.days * e.rules.day_seconds - e.t;
            bool sawUnlocked = false, sawAffordable = false, sawLot = false, sawRoadShort = false, sawTimeShort = false;
            BuildingData roadData = R5Data.DataFor("road", false);
            double roadUnit = roadData != null ? R1235UnitCost(roadData) : 5.0;
            foreach (string bid in bids)
            {
                ER3BuildingDef def = e.Def(bid);
                if (def == null || def.gift || !e.Unlocked(bid)) continue;
                BuildingData data = R5Data.DataFor(bid, false);
                if (data == null) continue;
                double cost = R1235UnitCost(data);
                sawUnlocked = true;
                if (funds + 1e-6 < cost) continue;
                sawAffordable = true;
                int stages = e.ManualRules.StagesFor(bid, def.w * def.h);
                double baseTime = R1235PlaceCost + stages * R1235AdvanceCost + R1235TimeHorizon(e, bid, def);
                int px = -1, py = -1;
                bool found;
                if (bid == "farm") found = R123FindCell(data, 0, false, out px, out py);
                else found = R1235FindCellNearRoad(r3, e, data, out px, out py);
                if (found)
                {
                    sawLot = true;
                    if (remaining + 1e-6 < baseTime) { sawTimeShort = true; continue; }
                    r1235PlanKind = "place"; r1235PlanBid = bid; r1235PlanX = px; r1235PlanY = py;
                    return true;
                }
                if (bid == "farm") continue;
                Vector2Int start, end; List<Vector2Int> path;
                if (!R1235RoadCandidate(r3, e, roadData, data, out start, out end, out path)) continue;
                sawLot = true;
                double total = cost + path.Count * roadUnit;
                if (funds + 1e-6 < total) { sawRoadShort = true; continue; }
                double need = baseTime + R1235RoadCost * path.Count;
                if (remaining + 1e-6 < need) { sawTimeShort = true; continue; }
                r1235PlanKind = "road"; r1235PlanBid = bid; r1235PlanStart = start; r1235PlanEnd = end; r1235PlanPath = path; r1235PlanBlocks = path.Count;
                return true;
            }
            if (!sawUnlocked) r1235PlanReason = "all_locked";
            else if (!sawAffordable) r1235PlanReason = "insufficient_funds";
            else if (sawTimeShort && !sawRoadShort) r1235PlanReason = "time_insufficient";
            else if (sawRoadShort) r1235PlanReason = "road_unaffordable";
            else if (!sawLot) r1235PlanReason = "no_legal_lot";
            else r1235PlanReason = "no_plan";
            return false;
        }

        private void R1235CloseSegment(double t, string reason)
        {
            if (r1235SegReason != null && t > r1235SegStart)
            {
                bool vol = r1235SegReason == "maintenance_first" || r1235SegReason == "casual_inattention_skip" || r1235SegReason == "hold_cash";
                r1235Segments.Add(new Dictionary<string, object>
                {
                    ["run_id"] = r1235ConfigLabel + "_" + r1235Interval + "_" + r1235Strategy + "_" + r1235Seed.ToString("00"),
                    ["config"] = r1235ConfigLabel, ["strategy"] = r1235Strategy, ["interval"] = r1235Interval, ["seed"] = r1235Seed,
                    ["start_t"] = Math.Round(r1235SegStart, 2), ["end_t"] = Math.Round(t, 2), ["duration_s"] = Math.Round(t - r1235SegStart, 2),
                    ["day"] = r1235SegDay, ["reason"] = r1235SegReason, ["voluntary"] = vol,
                    ["funds"] = Math.Round(r1235SegFunds, 2), ["min_cost"] = Math.Round(r1235SegMinCost, 2),
                });
            }
            r1235SegReason = reason;
            if (reason != null)
            {
                r1235SegStart = t;
                r1235SegFunds = 0; r1235SegMinCost = 0; r1235SegDay = 0;
            }
        }

        private void R1235NoteNoBuild(ER3Engine e, double t, string reason)
        {
            if (r1235SegReason == reason) return;
            R1235CloseSegment(t, reason);
            if (reason != null)
            {
                r1235SegFunds = e.funds; r1235SegMinCost = R1235MinEntry(e); r1235SegDay = e.day;
            }
        }

        private void R1235NoteBuildStarted(double t)
        {
            R1235CloseSegment(t, null);
            r1235LastExpansionT = t;
        }

        private string R1235ActionId(int seq)
        {
            return r1235ConfigLabel + "_" + r1235Interval.ToString("00") + "_" + R1235StrategyCode(r1235Strategy) + "_" + r1235Seed.ToString("00") + "_" + seq.ToString("000000");
        }

        private Dictionary<string, object> R1235Rec(string actionId, int seq, string command, string uiCode, int uid, string bid, int x, int y,
            bool ok, bool failed, string code, ER3Engine e, double f0, double s0, int popA, int c0, int p0, int retries, int dayBefore, int dayAfter,
            float rs, float re, double gain, double sdelta, string toast, float timeScale)
        {
            return new Dictionary<string, object>
            {
                ["action_id"] = actionId, ["run_id"] = r1235ConfigLabel + "_" + r1235Interval + "_" + r1235Strategy + "_" + r1235Seed.ToString("00"),
                ["config"] = r1235ConfigLabel, ["strategy"] = r1235Strategy, ["interval"] = r1235Interval, ["seed"] = r1235Seed,
                ["seq"] = seq, ["day"] = dayBefore, ["day_after"] = dayAfter, ["boundary"] = dayBefore != dayAfter,
                ["real_start_s"] = Math.Round((double)rs, 2), ["real_end_s"] = Math.Round((double)re, 2), ["duration_s"] = Math.Round((double)(re - rs), 2),
                ["real_s"] = Math.Round((double)re, 2), ["t"] = e.t,
                ["command"] = command, ["code"] = uiCode, ["uid"] = uid, ["bid"] = bid, ["x"] = x, ["y"] = y,
                ["ok"] = ok, ["failed"] = failed, ["reason"] = code,
                ["funds_before"] = Math.Round(f0, 3), ["funds_after"] = Math.Round(e.funds, 3),
                ["stock_before"] = Math.Round(s0, 3), ["stock_after"] = Math.Round(e.stock, 3),
                ["funds_gain"] = Math.Round(gain, 3), ["stock_delta"] = Math.Round(sdelta, 3), ["pop_after"] = popA,
                ["clicks"] = r1235Clicks - c0, ["pans"] = r1235Pans - p0, ["drags"] = r1235Pans - p0,
                ["retries"] = retries, ["toast"] = toast ?? "", ["time_scale"] = Math.Round((double)timeScale, 2),
            };
        }

        private IEnumerator R1235SlotAction(ER3Engine e, GameManager gm, int uid, string command, string code, float t0)
        {
            ER3Building b0;
            if (!e.by_uid.TryGetValue(uid, out b0) || b0 == null) yield break;
            double f0 = e.funds, s0 = e.stock, pg0 = e.PendingAmount("goods");
            int stage0 = b0.build_stage, st0 = b0.state, phase0 = b0.shop_phase, crop0 = b0.crop_phase;
            bool isRes = b0.d != null && b0.d.cat == "residence";
            int seq = ++r1235Seq; string aid = R1235ActionId(seq);
            int c0 = r1235Clicks, p0 = r1235Pans, day0 = gm.day, retries = 0;
            float rs = Time.unscaledTime - t0;
            string toast = "";
            bool ok = false;
            for (int attempt = 0; attempt < 2; attempt++)
            {
                if (attempt > 0) retries++;
                if (code == "sow") yield return R1235BodyPlant(uid, 11f);
                else yield return R123TapBody(uid, 11f);
                ER3Building b1 = null; e.by_uid.TryGetValue(uid, out b1);
                if (b1 != null)
                {
                    if (code == "build") ok = b1.build_stage > stage0 || b1.state != st0;
                    else if (code == "collect")
                    {
                        if (isRes) ok = e.funds > f0 + 1e-6 || !b1.income_ready || b1.pending_income <= 0.001;
                        else ok = e.funds > f0 + 1e-6 || b1.shop_phase != phase0 || b1.pending_income <= 0.001;
                    }
                    else if (code == "restock") ok = b1.shop_phase == 1 && Math.Abs(s0 - e.stock) > 1e-6;
                    else if (code == "sow") ok = b1.crop_phase != crop0;
                    else if (code == "harvest") ok = b1.crop_phase != crop0 && (e.stock > s0 + 1e-6 || e.PendingAmount("goods") > pg0 + 1e-6);
                }
                if (!ok && code != "sow")
                {
                    // 本体点击被忽略时走详情主操作按钮，仍为真实 UI 点击
                    yield return R123TapUid(uid);
                    if (ui != null && ui.detail != null && ui.detail.IsOpen && ui.detail.Uid == uid)
                    {
                        R123DetailActionClick();
                        yield return WaitReal(0.35f);
                    }
                    ER3Building b2x = null; e.by_uid.TryGetValue(uid, out b2x);
                    if (b2x != null)
                    {
                        if (code == "build") ok = b2x.build_stage > stage0 || b2x.state != st0;
                        else if (code == "collect")
                        {
                            if (isRes) ok = e.funds > f0 + 1e-6 || !b2x.income_ready || b2x.pending_income <= 0.001;
                            else ok = e.funds > f0 + 1e-6 || b2x.shop_phase != phase0 || b2x.pending_income <= 0.001;
                        }
                        else if (code == "restock") ok = b2x.shop_phase == 1 && Math.Abs(s0 - e.stock) > 1e-6;
                        else if (code == "harvest") ok = b2x.crop_phase != crop0 && (e.stock > s0 + 1e-6 || e.PendingAmount("goods") > pg0 + 1e-6);
                    }
                    if (ui != null && ui.detail != null && ui.detail.IsOpen) { ui.detail.Close(); yield return WaitReal(0.1f); }
                }
                if (ok) break;
            }
            toast = ui != null ? ui.LastToast : "";
            if (!ok) r1235Failures++;
            ER3Building b2 = null; e.by_uid.TryGetValue(uid, out b2);
            var rec = R1235Rec(aid, seq, command, code, uid, b2 != null ? b2.bid : "?", b2 != null ? b2.x : -1, b2 != null ? b2.y : -1,
                ok, !ok, ok ? "" : "no_state_change", e, f0, s0, e.TotalPop(), c0, p0, retries, day0, gm.day,
                rs, Time.unscaledTime - t0, e.funds - f0, e.stock - s0, toast, Time.timeScale);
            r1235ActionRows.Add(rec);
            Debug.Log("[R123Full9] " + aid + " " + command + " uid=" + uid + " ok=" + ok + " retries=" + retries + " funds=" + e.funds.ToString("0.#"));
            yield return WaitReal(0.04f);
        }

        private IEnumerator R1235PlaceAction(ER3Engine e, GameManager gm, string bid, float t0)
        {
            double f0 = e.funds, s0 = e.stock;
            int seq = ++r1235Seq; string aid = R1235ActionId(seq);
            int c0 = r1235Clicks, p0 = r1235Pans, day0 = gm.day, before = e.buildings.Count, retries = 0;
            float rs = Time.unscaledTime - t0;
            bool ok = false;
            for (int attempt = 0; attempt < 2; attempt++)
            {
                if (attempt > 0) retries++;
                yield return R1235PlaceOne(bid);
                ok = r1235LastPlaceOk;
                if (ok) break;
                if (r1235LastPlaceWhy == "no_cell") break;
            }
            string toast = ui != null ? ui.LastToast : "";
            ER3Building nb = ok ? e.buildings[e.buildings.Count - 1] : null;
            if (!ok) r1235Failures++;
            var rec = R1235Rec(aid, seq, "place", "", nb != null ? nb.uid : -1, bid, nb != null ? nb.x : r1235LastPlaceX, nb != null ? nb.y : r1235LastPlaceY,
                ok, !ok, ok ? "" : r1235LastPlaceWhy, e, f0, s0, e.TotalPop(), c0, p0, retries, day0, gm.day,
                rs, Time.unscaledTime - t0, e.funds - f0, e.stock - s0, toast, Time.timeScale);
            r1235ActionRows.Add(rec);
            Debug.Log("[R123Full9] " + aid + " place " + bid + " ok=" + ok + " why=" + r1235LastPlaceWhy + " funds=" + e.funds.ToString("0.#"));
        }

        private IEnumerator R1235PlaceOne(string bid)
        {
            r1235LastPlaceOk = false; r1235LastPlaceWhy = ""; r1235LastPlaceUid = -1;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            ER3Engine e = r3 != null ? r3.engine : null;
            BuildingData data = R5Data.DataFor(bid, false);
            if (e == null || data == null) { r1235LastPlaceWhy = "no_data"; yield break; }
            int px = -1, py = -1;
            bool found = bid == "farm" ? R123FindCell(data, 0, false, out px, out py) : R1235FindCellNearRoad(r3, e, data, out px, out py);
            r1235LastPlaceX = px; r1235LastPlaceY = py;
            if (!found) { r1235LastPlaceWhy = "no_cell"; yield break; }
            yield return R123StartCard(bid);
            if (ui.placement.CurrentMode != R5PlacementUi.Mode.Place || ui.bm.SelectedBuilding == null || ui.bm.SelectedBuilding.name != bid)
            {
                r1235LastPlaceWhy = "card_failed";
                yield return R123CleanupPlacement();
                yield break;
            }
            Vector2Int fp = ui.bm.PreviewFootprint;
            var target = new Vector2Int(px, py);
            yield return R123PanToCell(px, py, fp.x, fp.y, () => ui.bm.HasPreview && ui.bm.PreviewCell == target, 8f);
            yield return null;
            if (!ui.bm.PreviewCanBuild || !ui.placement.ConfirmInteractable)
            {
                r1235LastPlaceWhy = "preview_invalid:" + ui.bm.PreviewDenyReason;
                yield return R123CleanupPlacement();
                yield break;
            }
            int before = e.buildings.Count;
            R123ClickAction("confirm");
            yield return WaitReal(0.55f);
            if (e.buildings.Count > before)
            {
                ER3Building nb = e.buildings[e.buildings.Count - 1];
                r1235LastPlaceOk = true; r1235LastPlaceUid = nb.uid; r1235LastPlaceX = nb.x; r1235LastPlaceY = nb.y;
            }
            else r1235LastPlaceWhy = "confirm_no_building";
            if (gmCurrentStateBuilding() || ui.placement.CurrentMode != R5PlacementUi.Mode.None) yield return R123CleanupPlacement();
        }

        private IEnumerator R1235RoadAction(ER3Engine e, GameManager gm, Vector2Int start, Vector2Int end, List<Vector2Int> path, float t0)
        {
            double f0 = e.funds, s0 = e.stock;
            int seq = ++r1235Seq; string aid = R1235ActionId(seq);
            int c0 = r1235Clicks, p0 = r1235Pans, day0 = gm.day;
            float rs = Time.unscaledTime - t0;
            BuildingData road = R5Data.DataFor("road", false);
            bool ok = false, done = false; int added = 0, retries = 0; string why = "";
            if (road == null || path == null || path.Count == 0) { why = "no_path"; done = true; }
            for (int attempt = 0; attempt < 2 && !done; attempt++)
            {
                if (attempt > 0) retries++;
                int rb = 0; foreach (ER3Building b in e.buildings) if (b.is_road) rb++;
                yield return R123StartCard("road");
                if (ui.placement.CurrentMode != R5PlacementUi.Mode.Road)
                {
                    yield return R123CleanupPlacement();
                    why = "no_road_mode";
                    continue;
                }
                yield return R123PanToCell(start.x, start.y, road.width, road.height,
                    () => ui.placement.CurrentMode == R5PlacementUi.Mode.Road && ui.placement.RoadStartCell == start && ui.placement.RoadPhase == R123RoadPhase.Start, 7f);
                yield return null;
                if (ui.placement.RoadStartCell != start || !ui.placement.ConfirmInteractable)
                {
                    why = "start_invalid";
                    yield return R123CleanupPlacement();
                    continue;
                }
                R123ClickAction("confirm");
                yield return WaitReal(0.35f);
                if (ui.placement.RoadPhase != R123RoadPhase.End)
                {
                    why = "no_end_phase";
                    yield return R123CleanupPlacement();
                    continue;
                }
                int rw = Mathf.Max(1, road.width), rh = Mathf.Max(1, road.height);
                Vector2 roadStartPx = R123RoadStartPx(start, rw, rh);
                Vector2 roadEndPx = R123FootprintCenterPx(end.x, end.y, rw, rh);
                yield return R123InjectRoadDrag(roadStartPx, roadEndPx - roadStartPx, 81);
                yield return WaitReal(0.25f);
                if (ui.placement.RoadEndCell != end || ui.placement.RoadPathCount != path.Count || !ui.placement.RoadAllCellsValid || !ui.placement.ConfirmInteractable)
                {
                    why = "end_invalid";
                    yield return R123CleanupPlacement();
                    continue;
                }
                R123ClickAction("confirm");
                yield return WaitReal(0.55f);
                int ra = 0; foreach (ER3Building b in e.buildings) if (b.is_road) ra++;
                added = ra - rb;
                done = true;
                ok = added > 0;
                if (ok && added != path.Count) why = "partial";
                else if (!ok) why = "not_added";
                if (gmCurrentStateBuilding() || ui.placement.CurrentMode != R5PlacementUi.Mode.None) yield return R123CleanupPlacement();
            }
            string toast = ui != null ? ui.LastToast : "";
            if (!ok) r1235Failures++;
            if (ok && added != path.Count) r1235LastRoadPartial = true;
            var rec = R1235Rec(aid, seq, "road_extend", "", -1, "road", start.x, start.y,
                ok, !ok, why, e, f0, s0, e.TotalPop(), c0, p0, retries, day0, gm.day,
                rs, Time.unscaledTime - t0, e.funds - f0, e.stock - s0, toast, Time.timeScale);
            rec["result_added"] = added; rec["result_want"] = path.Count;
            r1235ActionRows.Add(rec);
            Debug.Log("[R123Full9] " + aid + " road " + start.x + "," + start.y + "->" + end.x + "," + end.y + " ok=" + ok + " added=" + added + "/" + path.Count + " why=" + why);
            yield return WaitReal(0.04f);
        }

        private bool r1235LastRoadPartial;

        private readonly List<Dictionary<string, object>> r1235ActionRows = new List<Dictionary<string, object>>();

        // 空闲农田点本体弹出作物选择，再点第一格完成播种
        private IEnumerator R1235BodyPlant(int uid, float timeout)
        {
            yield return R123TapBody(uid, timeout);
            if (r123TapWhy != "body") yield break;
            float w0 = Time.unscaledTime;
            while (Time.unscaledTime - w0 < 1f)
            {
                R5MobileUI u = R5MobileUI.Instance;
                Vector2 cc; string cid;
                if (u != null && u.detail != null && u.detail.IsOpen && u.detail.Uid == uid
                    && u.detail.TryGetCropCenterSafe(0, out cc, out cid))
                {
                    ClickSafe("r123-full9-crop-" + cid, cc);
                    yield return WaitReal(0.35f);
                    if (u.detail.IsOpen) u.detail.Close();
                    yield break;
                }
                yield return null;
            }
        }

        private static string R1235Csv(object v)
        {
            string s = v == null ? "" : Convert.ToString(v, CultureInfo.InvariantCulture);
            if (s.IndexOfAny(new[] { ',', '"', '\n', '\r' }) < 0) return s;
            return "\"" + s.Replace("\"", "\"\"") + "\"";
        }

        private static string R1235RowCsv(List<string> cols, Dictionary<string, object> row)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < cols.Count; i++)
            {
                if (i > 0) sb.Append(',');
                object v = row.ContainsKey(cols[i]) ? row[cols[i]] : "";
                if (v is double dv) sb.Append(dv.ToString("0.####", CultureInfo.InvariantCulture));
                else if (v is float fv) sb.Append(fv.ToString("0.####", CultureInfo.InvariantCulture));
                else if (v is bool bv) sb.Append(bv ? "true" : "false");
                else sb.Append(R1235Csv(v));
            }
            return sb.ToString();
        }

        private double R124RealAt(double simT)
        {
            if (r124SimReal.Count == 0) return 0.0;
            if (simT <= r124SimReal[0][0]) return r124SimReal[0][1];
            for (int i = 1; i < r124SimReal.Count; i++)
            {
                double t1 = r124SimReal[i][0];
                if (t1 < simT) continue;
                double t0 = r124SimReal[i - 1][0], r0 = r124SimReal[i - 1][1], r1 = r124SimReal[i][1];
                double k = t1 > t0 ? (simT - t0) / (t1 - t0) : 1.0;
                return r0 + (r1 - r0) * Math.Max(0.0, Math.Min(1.0, k));
            }
            return r124SimReal[r124SimReal.Count - 1][1];
        }

        private Dictionary<string, object> R124FirstFromEvents(ER3Engine e, List<object> unlocksOut)
        {
            var first = new Dictionary<string, object>();
            if (e == null) return first;
            foreach (var ev in e.r124_events)
            {
                string kind = J.Str(ev, "kind");
                double t = J.Num(ev, "t"); int day = J.Int(ev, "day");
                string key = null;
                if (kind == "create")
                {
                    string src = J.Str(ev, "src");
                    if (src == "build") key = "first_build_complete";
                    else if (src == "residence") key = "first_rent_collect";
                    else if (src == "shop") key = "first_sellout_collect";
                    else if (src == "harvest") key = "first_harvest";
                }
                else if (kind == "level_up") key = "first_level_up";
                else if (kind == "unlock")
                {
                    if (unlocksOut != null)
                        unlocksOut.Add(new Dictionary<string, object> { ["id"] = J.Str(ev, "id"), ["day"] = day, ["sim_t"] = t, ["real_s"] = R124EventReal(ev) });
                    key = "first_new_unlock";
                }
                if (key == null || first.ContainsKey(key)) continue;
                first[key] = new Dictionary<string, object>
                {
                    ["day"] = day, ["sim_t"] = t, ["real_s"] = R124EventReal(ev),
                    ["res"] = J.Str(ev, "res", ""), ["amount"] = J.Num(ev, "amount"),
                    ["src_bid"] = J.Str(ev, "src_bid", ""), ["id"] = J.Str(ev, "id", ""), ["value"] = J.Num(ev, "value"),
                };
            }
            return first;
        }

        private void R1235WriteCsv(string path, List<string> cols, List<Dictionary<string, object>> rows)
        {
            var sb = new StringBuilder();
            sb.AppendLine(string.Join(",", cols));
            foreach (var r in rows) sb.AppendLine(R1235RowCsv(cols, r));
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
        }

        private IEnumerator RunR123Full9Manual()
        {
            Application.runInBackground = true;
            FlashbackR6.FlashbackR6Player.BackgroundPauseEnabled = false;
            string strategy = R1235NormStrategy(EconomyR3Mode.ArgValue("-r123strategy") ?? "balanced");
            bool wantClips = (EconomyR3Mode.ArgValue("-r123clips") ?? "0") == "1";
            string cfgArg = EconomyR3Mode.ArgValue("-r123config");
            string cfgPath = EconomyR3Mode.ArgValue("-r3config");
            string cfgLabel = !string.IsNullOrEmpty(cfgArg) ? cfgArg.ToUpperInvariant() : (!string.IsNullOrEmpty(cfgPath) ? Path.GetFileNameWithoutExtension(cfgPath) : "A");
            int interval = 3;
            int.TryParse(EconomyR3Mode.ArgValue("-r123interval") ?? "3", out interval);
            if (interval < 1) interval = 1;
            int seed = 0;
            int.TryParse(EconomyR3Mode.ArgValue("-r123seed") ?? "0", out seed);
            int speedIdx = 2;
            int.TryParse(EconomyR3Mode.ArgValue("-r123speed") ?? "2", out speedIdx);
            speedIdx = Mathf.Clamp(speedIdx, 0, 2);
            r124ClaimMode = (EconomyR3Mode.ArgValue("-r124claim") ?? "immediate").Trim().ToLowerInvariant();
            r124StopDay = 9;
            int.TryParse(EconomyR3Mode.ArgValue("-r124stopday") ?? "9", out r124StopDay);
            r124StopDay = Mathf.Clamp(r124StopDay, 1, 9);
            r124Route = EconomyR3Mode.ArgValue("-r124route") ?? strategy;
            r124SimReal.Clear();
            r124Orig = Time.unscaledTimeAsDouble;
            r1235ConfigLabel = cfgLabel; r1235Strategy = strategy; r1235Interval = interval; r1235Seed = seed;
            int sh = 0;
            foreach (char ch in strategy) sh = unchecked(sh * 31 + ch);
            r1235Rng = new System.Random(unchecked((seed * 7919) ^ (interval * 104729) ^ sh));
            r1235TrackClicks = true; r1235Clicks = 0; r1235Pans = 0; r1235Failures = 0; r1235Retries = 0; r1235Seq = 0;
            r1235ClicksByDay.Clear(); r1235PansByDay.Clear(); r1235ActionRows.Clear(); r1235Segments.Clear(); r1235ReadySince.Clear();
            r1235SegReason = null; r1235LastExpansionT = 0; r1235LastRoadPartial = false;
            float t0 = Time.unscaledTime;
            f9Report.Clear(); f9Shots.Clear(); f9StepLog.Clear(); f9DayLog.Clear(); f9TransLog.Clear();
            yield return DriveEntryFlow(false);
            GameManager gm = GameManager.Instance;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            if (gm == null || r3 == null || r3.engine == null) { Check("r123 full9 engine ready", false); yield break; }
            ER3Engine e = r3.engine;
            ui = R5MobileUI.Instance;
            yield return WaitActive(20f);
            if (ui != null) ui.touch.InjectMode = true;
            if (cam == null) cam = Camera.main;
            bool manualOn = e.manual;
            Check("r123 full9 manual economy on", manualOn && EconomyR3Mode.Enabled && WatercolorBuildMapOk(), "manual=" + manualOn + " strategy=" + strategy + " config=" + cfgLabel);
            yield return R123SetSpeed(speedIdx);
            float tsSpeed = Time.timeScale;
            Debug.Log("[R123Full9] config=" + cfgLabel + " strategy=" + strategy + " interval=" + interval + " seed=" + seed + " speedIndex=" + ui.SpeedIndex + " timeScale=" + tsSpeed + " clips=" + wantClips + " r3config=" + (cfgPath ?? ""));

            var logs = new List<string>();
            var snaps = new List<Dictionary<string, object>>();
            var preSnapByDay = new Dictionary<int, Dictionary<string, object>>();
            var dayPanoramas = new List<string>();
            var preCaptured = new HashSet<int>();
            var dayStartReal = new Dictionary<int, float>();
            var dayEndReal = new Dictionary<int, float>();
            int landCells = 0;
            if (e.cells != null) foreach (byte c in e.cells) if (c == 0) landCells++;
            string keyDir = Path.Combine(outDir, "key_saves");
            int lastDay = 0;
            bool dayStarted = false;
            bool day10Captured = false;
            var clipDaysDone = new HashSet<int>();
            bool clipActive = false; int clipDay = 0; float clipStopAt = 0f;
            float deadlineSec = r124StopDay >= 9 ? (speedIdx == 0 ? 1700f : (speedIdx == 1 ? 1500f : 1500f)) : 720f;
            float deadline = Time.unscaledTime + deadlineSec;
            float lastDecisionAt = -1e9f;
            float nextDecisionAt = 0f;
            var stallReasons = new Dictionary<string, int>();
            int decisions = 0, actsDone = 0;

            while (Time.unscaledTime < deadline)
            {
                yield return null;
                if (gm == null || r3 == null || r3.engine == null) break;
                e = r3.engine;
                if (r124SimReal.Count == 0 || Math.Abs(r124SimReal[r124SimReal.Count - 1][0] - e.t) > 0.001
                    || Time.unscaledTime - (float)r124SimReal[r124SimReal.Count - 1][1] > 0.5f)
                    r124SimReal.Add(new double[] { e.t, Time.unscaledTime - t0 });
                if (r124StopDay < 9 && gm.day > r124StopDay)
                {
                    if (lastDay > 0 && lastDay <= r124StopDay && !preCaptured.Contains(lastDay))
                        logs.Add("day" + lastDay + " pre_end threshold missed");
                    dayEndReal[lastDay] = Time.unscaledTime - t0;
                    break;
                }
                if (gm.CurrentState == GameState.Finale || gm.day >= 10)
                {
                    if (!day10Captured)
                    {
                        day10Captured = true;
                        dayEndReal[lastDay] = Time.unscaledTime - t0;
                        var s10 = R1235Snap(e, gm, "day10_enter", Time.unscaledTime - t0, landCells);
                        snaps.Add(s10);
                        R123Full9KeySave(gm, keyDir, "day10_enter");
                        yield return ShotWin("full9_day10_enter.png");
                        logs.Add("day10_enter day=" + gm.day + " engine_day=" + e.day + " dailyRows=" + (e.daily != null ? e.daily.Count : 0) + " funds=" + e.funds.ToString("0.##"));
                    }
                    break;
                }
                if (gm.day != lastDay)
                {
                    if (lastDay > 0 && lastDay <= 9 && !preCaptured.Contains(lastDay))
                        logs.Add("day" + lastDay + " pre_end threshold missed");
                    lastDay = gm.day;
                    dayStarted = false;
                    if (!dayStartReal.ContainsKey(gm.day)) dayStartReal[gm.day] = Time.unscaledTime - t0;
                    f9DayLog.Add("day=" + gm.day + " start real=" + F9Rel(t0) + " t=" + e.t + " funds=" + e.funds.ToString("0.##") + " stock=" + e.stock.ToString("0.##") + " pop=" + e.TotalPop() + " b=" + e.buildings.Count);
                    r1235ReadySince.Clear();
                }
                if (ui != null && ui.dayIntro.Visible)
                {
                    if (ui.dayIntro.Elapsed > 0.35f) ClickPx("r123f9-intro", new Vector2(Screen.width * 0.5f, Screen.height * 0.5f));
                    continue;
                }
                if (!dayStarted && gm.CurrentState == GameState.Normal)
                {
                    dayStarted = true;
                    float ws = Time.unscaledTime;
                    while (Time.unscaledTime - ws < 1.1f) yield return null;
                    if (ui != null && ui.dayIntro != null && ui.dayIntro.Visible)
                    {
                        ui.dayIntro.Skip();
                        yield return WaitReal(0.5f);
                    }
                    yield return WaitReal(0.4f);
                    dayStartReal[gm.day] = Time.unscaledTime - t0;
                    var s = R1235Snap(e, gm, "day" + gm.day.ToString("00") + "_start", Time.unscaledTime - t0, landCells);
                    snaps.Add(s);
                    R123Full9KeySave(gm, keyDir, "day" + gm.day.ToString("00") + "_start");
                    string pano = "full9_day" + gm.day.ToString("00") + "_town.png";
                    yield return ShotWin(pano);
                    dayPanoramas.Add(pano);
                    lastDecisionAt = -1e9f; nextDecisionAt = Time.unscaledTime;
                }
                if (dayStarted && gm.day >= 1 && gm.day <= 9 && gm.CurrentState == GameState.Normal && gm.DayTimeRemaining <= 8.0f && !preCaptured.Contains(gm.day))
                {
                    preCaptured.Add(gm.day);
                    dayEndReal[gm.day] = Time.unscaledTime - t0;
                    var sp = R1235Snap(e, gm, gm.day == 9 ? "day09_pre_end" : "day" + gm.day.ToString("00") + "_pre_end", Time.unscaledTime - t0, landCells);
                    snaps.Add(sp); preSnapByDay[gm.day] = sp;
                    R123Full9KeySave(gm, keyDir, "day" + gm.day.ToString("00") + "_end");
                    if (gm.day == 9) yield return ShotWin("full9_day09_town_end.png");
                }
                if (wantClips && dayStarted && gm.CurrentState == GameState.Normal && (gm.day == 1 || gm.day == 5 || gm.day == 9) && !clipDaysDone.Contains(gm.day) && !clipActive)
                {
                    clipDaysDone.Add(gm.day); clipActive = true; clipDay = gm.day;
                    yield return R123SetSpeed(0);
                    string clipDir = Path.Combine(outDir, "clip_day" + gm.day);
                    R123FrameRecorder.Begin(clipDir, 40, 80, 16f);
                    R123FrameRecorder.Mark("day" + gm.day + "_clip_start");
                    clipStopAt = Time.unscaledTime + 13f;
                    logs.Add("clip_start day=" + gm.day + " real=" + F9Rel(t0) + " speed=1x");
                }
                if (clipActive && Time.unscaledTime >= clipStopAt)
                {
                    R123FrameRecorder.Mark("clip_end");
                    R123FrameRecorder.Stop();
                    clipActive = false;
                    logs.Add("clip_end day=" + clipDay + " real=" + F9Rel(t0));
                    yield return R123SetSpeed(speedIdx);
                    lastDecisionAt = -1e9f; nextDecisionAt = Time.unscaledTime;
                }
                if (gm.CurrentState != GameState.Normal || Time.timeScale <= 0f || ui == null || !ui.Active || !ui.HudVisible) continue;
                if (F9FlashbackShowing()) continue;
                if (ui.detail != null && ui.detail.IsOpen) { ui.detail.Close(); yield return null; }
                bool claimWanted = r124ClaimMode == "immediate" ? true : (gm.day >= 2);
                if (claimWanted && e.HasPendingDrops && ui.dropLayer != null)
                {
                    if (ui.dropLayer.FlightActive) { yield return null; continue; }
                    bool clicked = false;
                    if (ui.dropLayer.VisibleDropCount > 0)
                    {
                        RectTransform vr = ui.dropLayer.VisRoot(0);
                        Vector2 vc = Vector2.zero;
                        if (vr != null && ui.RectCenterSafe(vr, out vc)) clicked = ClickSafe("r124-claim", vc);
                        if (!clicked && vr != null)
                        {
                            Canvas dcv = vr.GetComponentInParent<Canvas>();
                            Camera uic = (dcv != null && dcv.renderMode != RenderMode.ScreenSpaceOverlay) ? dcv.worldCamera : null;
                            Vector2 wsp = RectTransformUtility.WorldToScreenPoint(uic, vr.position);
                            clicked = ClickPx("r124-claim-world", wsp);
                            if (Time.unscaledTime - r124LastMissLog > 1.5f)
                            {
                                r124LastMissLog = Time.unscaledTime;
                                Rect sr; ui.RectSafe(vr, out sr);
                                Debug.Log("[R124Claim] miss vc=" + vc + " ws=" + wsp + " world=" + vr.position + " safeRect=" + sr + " mode=" + (dcv != null ? dcv.renderMode.ToString() : "null")
                                    + " topActive=" + (ui.dropTopLayer != null && ui.dropTopLayer.gameObject.activeInHierarchy) + " rootPos=" + ui.dropTopLayer.anchoredPosition + " W=" + ui.Meta.W + " H=" + ui.Meta.H + " vis=" + ui.dropLayer.VisibleDropCount + " pend=" + e.PendingDropCount);
                            }
                        }
                    }
                    else if (ui.dropLayer.ChipVisible)
                    {
                        Vector2 chipC;
                        if (ui.RectCenterSafe(ui.dropLayer.ChipRoot, out chipC)) { ClickSafe("r124-chip", chipC); yield return WaitReal(0.45f); }
                    }
                    if (clicked)
                    {
                        float fw = Time.unscaledTime;
                        while (ui.dropLayer.FlightActive && Time.unscaledTime - fw < 1.5f) yield return null;
                    }
                    else yield return null;
                    continue;
                }
                if (ui.dropLayer != null && ui.dropLayer.FlightActive) { yield return null; continue; }
                float now = Time.unscaledTime;
                if (now < nextDecisionAt) continue;

                lastDecisionAt = now;
                decisions++;
                float gapReal = interval / Mathf.Max(0.01f, Time.timeScale);
                double remaining = e.rules.days * e.rules.day_seconds - e.t;
                R1235Lists L = R1235GetLists(e, gm);
                minEntry = R1235MinEntry(e);
                bool acted = false;
                bool didBuild = false;
                if (dayStarted && gm.day >= 1 && gm.day <= 9 && gm.CurrentState == GameState.Normal && gm.DayTimeRemaining <= 30.0f && !preCaptured.Contains(gm.day))
                {
                    preCaptured.Add(gm.day);
                    dayEndReal[gm.day] = Time.unscaledTime - t0;
                    var spA = R1235Snap(e, gm, gm.day == 9 ? "day09_pre_end" : "day" + gm.day.ToString("00") + "_pre_end", Time.unscaledTime - t0, landCells);
                    snaps.Add(spA); preSnapByDay[gm.day] = spA;
                    R123Full9KeySave(gm, keyDir, "day" + gm.day.ToString("00") + "_end");
                }

                if (strategy == "casual_planning")
                {
                    if (r1235Rng.NextDouble() < 0.08)
                    {
                        R1235NoteNoBuild(e, e.t, "casual_inattention_skip");
                        stallReasons["casual_inattention_skip"] = stallReasons.TryGetValue("casual_inattention_skip", out int v0) ? v0 + 1 : 1;
                    }
                    else
                    {
                        if (remaining <= 15.0)
                        {
                            var fa = R1235FlushPick(L);
                            if (fa != null)
                            {
                                R1235NoteNoBuild(e, e.t, "maintenance_first");
                                yield return R1235ExecMaintenance(e, gm, fa, t0);
                                acted = true;
                            }
                        }
                        if (!acted)
                        {
                            if (R1235PlanBuild(r3, e, strategy))
                            {
                                if (r1235PlanKind == "road") yield return R1235RoadAction(e, gm, r1235PlanStart, r1235PlanEnd, r1235PlanPath, t0);
                                else yield return R1235PlaceAction(e, gm, r1235PlanBid, t0);
                                bool built = r1235PlanKind == "road" ? (r1235ActionRows[r1235ActionRows.Count - 1]["ok"] is bool bb && bb) : (r1235ActionRows[r1235ActionRows.Count - 1]["ok"] is bool bb2 && bb2);
                                if (built) { R1235NoteBuildStarted(e.t); didBuild = true; }
                                else R1235NoteNoBuild(e, e.t, "ui_action_failed");
                                acted = true;
                            }
                            else
                            {
                                R1235NoteNoBuild(e, e.t, r1235PlanReason);
                                stallReasons[r1235PlanReason] = stallReasons.TryGetValue(r1235PlanReason, out int vr) ? vr + 1 : 1;
                            }
                        }
                        if (!acted)
                        {
                            var ha = R1235FirstOf(L.harvest, "harvest", -1);
                            if (ha == null) ha = R1235FirstOf(L.plant, "plant", -1);
                            if (ha == null) ha = R1235FirstOf(L.advanceRes, "advance", -1);
                            if (ha == null) ha = R1235FirstOf(L.advanceShop, "advance", -1);
                            if (ha == null) ha = R1235FirstOf(L.collectShop, "collect", -1);
                            if (ha == null) ha = R1235FirstOf(L.restock, "restock", -1);
                            if (ha != null)
                            {
                                R1235NoteNoBuild(e, e.t, r1235SegReason ?? "maintenance_first");
                                yield return R1235ExecMaintenance(e, gm, ha, t0);
                                acted = true;
                            }
                        }
                        if (!acted && L.collectRes.Count > 0)
                        {
                            double cyc = e.ManualRules.residence_cycle_sec;
                            double psum = 0; bool acc = false, waited = false; double nowT = e.t;
                            foreach (ER3Building b in L.collectRes)
                            {
                                psum += b.pending_income;
                                if (b.b != null && b.b.income_ps > 0 && b.pending_income >= 1.8 * b.b.income_ps * cyc) acc = true;
                                double rs0;
                                if (r1235ReadySince.TryGetValue(b.uid, out rs0) && nowT - rs0 >= cyc) waited = true;
                            }
                            bool batch = L.collectRes.Count >= 2 || psum >= 30.0 || acc || waited || remaining < 40.0
                                || (e.funds + 1e-6 < minEntry + 5.0 && psum > 0.0);
                            if (batch)
                            {
                                R1235NoteNoBuild(e, e.t, r1235SegReason ?? "maintenance_first");
                                yield return R1235ExecMaintenance(e, gm, R1235FirstOf(L.collectRes, "collect", -1), t0);
                                acted = true;
                            }
                        }
                    }
                }
                else
                {
                    string[] order = strategy == "residence_first"
                        ? new[] { "advance_res", "collect_res", "__build__", "advance_shop", "collect_shop", "harvest", "restock", "plant" }
                        : strategy == "planting_first"
                        ? new[] { "harvest", "plant", "collect_res", "advance_res", "collect_shop", "restock", "advance_shop", "__build__" }
                        : strategy == "commerce_first"
                        ? new[] { "collect_shop", "restock", "advance_shop", "harvest", "plant", "collect_res", "advance_res", "__build__" }
                        : new[] { "collect_shop", "collect_res", "advance_res", "advance_shop", "harvest", "restock", "plant", "__build__" };
                    foreach (string key in order)
                    {
                        if (key == "__build__")
                        {
                            if (R1235PlanBuild(r3, e, strategy))
                            {
                                if (r1235PlanKind == "road") yield return R1235RoadAction(e, gm, r1235PlanStart, r1235PlanEnd, r1235PlanPath, t0);
                                else yield return R1235PlaceAction(e, gm, r1235PlanBid, t0);
                                bool built = r1235ActionRows[r1235ActionRows.Count - 1]["ok"] is bool bb && bb;
                                if (built) { R1235NoteBuildStarted(e.t); didBuild = true; }
                                else R1235NoteNoBuild(e, e.t, "ui_action_failed");
                                acted = true;
                                break;
                            }
                            R1235NoteNoBuild(e, e.t, r1235PlanReason);
                            stallReasons[r1235PlanReason] = stallReasons.TryGetValue(r1235PlanReason, out int vr2) ? vr2 + 1 : 1;
                            continue;
                        }
                        List<ER3Building> lst = key == "advance_res" ? L.advanceRes : key == "collect_res" ? L.collectRes : key == "advance_shop" ? L.advanceShop
                            : key == "collect_shop" ? L.collectShop : key == "harvest" ? L.harvest : key == "restock" ? L.restock : L.plant;
                        if (lst.Count == 0) continue;
                        string typ = key.StartsWith("collect") ? "collect" : key.StartsWith("advance") ? "advance" : key == "plant" ? "plant" : key;
                        R1235NoteNoBuild(e, e.t, e.funds + 1e-6 >= minEntry + 5.0 ? "maintenance_first" : "insufficient_funds");
                        yield return R1235ExecMaintenance(e, gm, R1235FirstOf(lst, typ, -1), t0);
                        acted = true;
                        break;
                    }
                }
                if (acted)
                {
                    actsDone++;
                    float after = Time.unscaledTime;
                    nextDecisionAt = Mathf.Max(after + 0.02f, lastDecisionAt + gapReal);
                }
                else nextDecisionAt = lastDecisionAt + gapReal;
            }
            double finalT = e != null ? e.rules.days * e.rules.day_seconds : 1080.0;
            R1235CloseSegment(finalT, null);
            if (clipActive) { R123FrameRecorder.Mark("clip_end"); R123FrameRecorder.Stop(); clipActive = false; }
            float elapsed = Time.unscaledTime - t0;
            bool reachedDay9 = lastDay >= 9 || (gm != null && gm.day >= 10);
            bool hasPre9 = preSnapByDay.ContainsKey(9);
            bool hasDay10 = false;
            foreach (var s in snaps) if ((s["tag"] as string) == "day10_enter") hasDay10 = true;
            bool stopEarly = r124StopDay < 9;
            bool reachedTarget = stopEarly ? (gm != null && gm.day > r124StopDay && preSnapByDay.ContainsKey(r124StopDay)) : reachedDay9;
            bool targetSnapOk = stopEarly ? preSnapByDay.ContainsKey(r124StopDay) : (hasPre9 && hasDay10);
            var ids = new HashSet<string>();
            int dupIds = 0, failedStateChanged = 0, boundaryActs = 0;
            foreach (var a in r1235ActionRows)
            {
                string id = a["action_id"] as string;
                if (!ids.Add(id)) dupIds++;
                if (a["failed"] is bool fb && fb)
                {
                    double fa0 = Convert.ToDouble(a["funds_before"]), fa1 = Convert.ToDouble(a["funds_after"]);
                    double sa0 = Convert.ToDouble(a["stock_before"]), sa1 = Convert.ToDouble(a["stock_after"]);
                    // 失败动作只容忍居民消耗造成的库存小幅被动下降
                    if (Math.Abs(fa1 - fa0) > 1e-4 || sa1 - sa0 > 1e-4 || sa0 - sa1 > 0.5) failedStateChanged++;
                }
                if (a["boundary"] is bool bd && bd) boundaryActs++;
            }
            if (r1235LastRoadPartial) failedStateChanged += 0;
            int totalClicks = r1235Clicks, totalPans = r1235Pans;
            Check("r124 " + r124Route + " reached target day with UI actions", reachedTarget && r1235ActionRows.Count > 0 && r1235Clicks > 0,
                "stopDay=" + r124StopDay + " day=" + (gm != null ? gm.day : -1) + " lastDay=" + lastDay + " actions=" + r1235ActionRows.Count + " clicks=" + r1235Clicks + " failures=" + r1235Failures + " elapsed=" + elapsed.ToString("0.0"));
            Check("r124 " + r124Route + " economy state valid", e != null && e.funds >= 0 && e.stock >= 0 && e.TotalPop() >= 0,
                "funds=" + (e != null ? e.funds.ToString("0.0") : "?") + " stock=" + (e != null ? e.stock.ToString("0.0") : "?") + " pop=" + (e != null ? e.TotalPop() : -1));
            Check("r124 " + r124Route + " target snapshots", targetSnapOk, "stopDay=" + r124StopDay + " pre9=" + hasPre9 + " day10=" + hasDay10 + " preStop=" + preSnapByDay.ContainsKey(r124StopDay));
            Check("r124 " + r124Route + " unique action ids", dupIds == 0, "rows=" + r1235ActionRows.Count + " dups=" + dupIds);
            Check("r124 " + r124Route + " failed actions did not move state", failedStateChanged == 0, "failed_state_changed=" + failedStateChanged);

            // daily alignment: engine daily rows + UI action log by day
            var dailyOut = new List<Dictionary<string, object>>();
            var logByDay = new Dictionary<int, List<Dictionary<string, object>>>();
            foreach (var a in r1235ActionRows)
            {
                int d = Convert.ToInt32(a["day"]);
                if (!logByDay.ContainsKey(d)) logByDay[d] = new List<Dictionary<string, object>>();
                logByDay[d].Add(a);
            }
            int dailyLogMismatch = 0;
            if (e != null && e.daily != null)
            {
                foreach (var row in e.daily)
                {
                    int day = J.Int(row, "day", 0);
                    Dictionary<string, object> ps; preSnapByDay.TryGetValue(day, out ps);
                    List<Dictionary<string, object>> la; logByDay.TryGetValue(day, out la);
                    int nActs = la != null ? la.Count : 0, okActs = 0, failActs = 0, retries = 0, cmdClicks = 0, cmdsPans = 0;
                    if (la != null) foreach (var a in la)
                    {
                        if (a["ok"] is bool ok && ok) okActs++;
                        if (a["failed"] is bool fl && fl) failActs++;
                        retries += Convert.ToInt32(a["retries"]);
                        cmdClicks += Convert.ToInt32(a["clicks"]);
                        cmdsPans += Convert.ToInt32(a["pans"]);
                    }
                    int clicksDay = r1235ClicksByDay.ContainsKey(day) ? r1235ClicksByDay[day] : 0;
                    int pansDay = r1235PansByDay.ContainsKey(day) ? r1235PansByDay[day] : 0;
                    float ds = dayStartReal.ContainsKey(day) ? dayStartReal[day] : 0f;
                    float de = dayEndReal.ContainsKey(day) ? dayEndReal[day] : elapsed;
                    double busy = 0;
                    if (la != null) foreach (var a in la) busy += Convert.ToDouble(a["duration_s"]);
                    var drow = new Dictionary<string, object>(row);
                    drow["strategy"] = strategy; drow["config"] = cfgLabel; drow["interval"] = interval; drow["seed"] = seed;
                    drow["engine_actions"] = J.Int(row, "actions", 0);
                    drow["commands"] = nActs; drow["commands_ok"] = okActs; drow["commands_failed"] = failActs;
                    drow["clicks"] = clicksDay; drow["command_clicks"] = cmdClicks; drow["aux_clicks"] = Math.Max(0, clicksDay - cmdClicks);
                    drow["pans"] = pansDay; drow["drags"] = pansDay; drow["retries"] = retries;
                    drow["day_real_s"] = Math.Round((double)Math.Max(0f, de - ds), 2);
                    drow["busy_s"] = Math.Round(busy, 2);
                    drow["planning_s"] = Math.Round(Math.Max(0.0, (de - ds) - busy), 2);
                    if (ps != null)
                    {
                        foreach (string k in new[] { "nonroad_placed", "nonroad_completed", "road_blocks", "road_cells", "fountain", "residential", "commercial", "farm", "decoration", "other", "accessible_rate", "land_coverage", "pending_end", "constructing", "pending_ready" })
                            drow[k] = ps[k];
                    }
                    dailyOut.Add(drow);
                    // engine row actions counts only place/road_path; UI commands count all manual actions
                    if (nActs > 0 && J.Int(row, "actions", 0) == 0 && J.Int(row, "collects", 0) == 0) dailyLogMismatch++;
                }
            }
            int totalDailyCommands = 0;
            foreach (var drow in dailyOut) totalDailyCommands += Convert.ToInt32(drow["commands"]);
            Check("r123 full9 daily commands align with action log", totalDailyCommands == r1235ActionRows.Count, "daily=" + totalDailyCommands + " log=" + r1235ActionRows.Count);

            var r124UnlockList = new List<object>();
            var r124First = R124FirstFromEvents(e, r124UnlockList);
            var r124Prog = e != null ? new Dictionary<string, object>
            {
                ["level"] = e.Level, ["xp"] = Math.Round(e.xp, 3), ["max_level"] = e.MaxLevel,
                ["rent_collects"] = e.rent_collects, ["shop_batches"] = e.shop_batches, ["harvests"] = e.harvests,
                ["pending_drops"] = e.pending_drops.Count,
                ["pending_funds"] = Math.Round(e.PendingAmount("funds"), 3),
                ["pending_goods"] = Math.Round(e.PendingAmount("goods"), 3),
                ["pending_xp"] = Math.Round(e.PendingAmount("xp"), 3),
                ["quests"] = e.ProgressionSummary(),
            } : new Dictionary<string, object>();
            var root = new Dictionary<string, object>
            {
                ["schema"] = "r1235-full9-manual-report-1",
                ["route"] = r124Route, ["claim_mode"] = r124ClaimMode, ["stop_day"] = r124StopDay,
                ["first_events"] = r124First, ["unlocks_opened"] = r124UnlockList, ["progression"] = r124Prog,
                ["r124_events"] = e != null ? e.r124_events.Count : 0,
                ["config"] = cfgLabel, ["config_path"] = cfgPath ?? "", ["strategy"] = strategy, ["interval"] = interval, ["interval_unit"] = "game_seconds",
                ["seed"] = seed, ["speed_index"] = speedIdx, ["time_scale"] = tsSpeed, ["manual"] = manualOn,
                ["elapsed_s"] = Math.Round((double)elapsed, 1), ["deadline_s"] = deadlineSec,
                ["end_day"] = gm != null ? gm.day : -1, ["end_funds"] = e != null ? Math.Round(e.funds, 3) : 0, ["end_stock"] = e != null ? Math.Round(e.stock, 3) : 0, ["end_pop"] = e != null ? e.TotalPop() : -1,
                ["ui_commands"] = r1235ActionRows.Count, ["commands_ok"] = CountOk(r1235ActionRows), ["failed_commands"] = r1235Failures, ["retries"] = r1235Retries,
                ["clicks"] = totalClicks, ["pans"] = totalPans, ["drags"] = totalPans, ["aux_clicks"] = totalClicks - SumField(r1235ActionRows, "clicks"),
                ["decisions"] = decisions, ["actions_done"] = actsDone, ["stall_reasons"] = stallReasons,
                ["run_id"] = cfgLabel + "_" + interval + "_" + strategy + "_" + seed.ToString("00"),
                ["actions"] = r1235ActionRows, ["snapshots"] = snaps, ["daily"] = dailyOut, ["stall_segments"] = r1235Segments,
                ["logs"] = logs, ["panoramas"] = dayPanoramas, ["clips"] = wantClips ? "day1/day5/day9" : "",
                ["day_log"] = new List<string>(f9DayLog), ["steps"] = new List<string>(f9StepLog),
                ["last_expansion_t"] = r1235LastExpansionT,
            };
            try
            {
                File.WriteAllText(Path.Combine(outDir, "full9_manual_report.json"), ER3Json.Write(root, true), new UTF8Encoding(false));
                R1235WriteCsv(Path.Combine(outDir, "full9_actions.csv"),
                    new List<string> { "action_id", "run_id", "config", "strategy", "interval", "seed", "seq", "day", "day_after", "boundary", "real_start_s", "real_end_s", "duration_s", "real_s", "t", "command", "code", "uid", "bid", "x", "y", "ok", "failed", "reason", "funds_before", "funds_after", "funds_gain", "stock_before", "stock_after", "stock_delta", "pop_after", "clicks", "pans", "drags", "retries", "toast", "time_scale", "result_added", "result_want" }, r1235ActionRows);
                var dailyCols = new List<string> { "day", "config", "strategy", "interval", "seed", "funds", "gross_income", "gross_res", "gross_shop", "spend", "refund", "net_cash", "pop", "stock", "cap", "prod", "life", "sold", "waste", "unsold", "shortage_seconds", "building_count", "actions", "failed_actions", "engine_actions", "commands", "commands_ok", "commands_failed", "clicks", "command_clicks", "aux_clicks", "pans", "drags", "retries", "day_real_s", "busy_s", "planning_s", "nonroad_placed", "nonroad_completed", "road_blocks", "road_cells", "fountain", "residential", "commercial", "farm", "decoration", "other", "accessible_rate", "land_coverage", "pending_end", "constructing", "pending_ready" };
                R1235WriteCsv(Path.Combine(outDir, "daily.csv"), dailyCols, dailyOut);
                var snapCols = new List<string> { "tag", "day", "engine_day", "t", "remaining_game_s", "real_s", "game_day_left", "time_scale", "speed_index", "funds", "stock", "cap", "pop", "xp", "level", "pending_drops", "pending_funds", "pending_goods", "pending_xp", "buildings", "nonroad_placed", "nonroad_completed", "road_blocks", "road_cells", "fountain", "farm", "residential", "commercial", "decoration", "other", "constructing", "pending_ready", "pending_end", "accessible_rate", "land_coverage", "gross_res", "gross_shop", "spend", "prod", "sold", "waste", "life", "day_actions_engine", "failed_actions_engine", "collects_engine", "restocks_engine", "plants_engine", "harvests_engine", "daily_rows" };
                R1235WriteCsv(Path.Combine(outDir, "snapshots.csv"), snapCols, snaps);
                var segCols = new List<string> { "run_id", "config", "strategy", "interval", "seed", "day", "start_t", "end_t", "duration_s", "reason", "voluntary", "funds", "min_cost" };
                R1235WriteCsv(Path.Combine(outDir, "stall_reasons.csv"), segCols, r1235Segments);
                if (e != null)
                {
                    var evRows = new List<Dictionary<string, object>>();
                    foreach (var ev in e.r124_events)
                    {
                        var row = new Dictionary<string, object>(ev);
                        row["real_s"] = R124EventReal(ev);
                        evRows.Add(row);
                    }
                    R1235WriteCsv(Path.Combine(outDir, "transactions.csv"),
                        new List<string> { "day", "t", "real_s", "kind", "res", "amount", "src", "src_bid", "uid", "drop_id", "quest", "id", "value", "funds", "stock", "xp", "level" }, evRows);
                }
            }
            catch (Exception ex) { Debug.LogWarning("[R123Full9] write failed " + ex.Message); }
            Debug.Log("[R123Full9] done config=" + cfgLabel + " strategy=" + strategy + " interval=" + interval + " day=" + (gm != null ? gm.day : -1) + " actions=" + r1235ActionRows.Count + " failures=" + r1235Failures + " elapsed=" + elapsed.ToString("0.0") + " funds=" + (e != null ? e.funds.ToString("0.0") : "?") + " stock=" + (e != null ? e.stock.ToString("0.0") : "?") + " pop=" + (e != null ? e.TotalPop() : -1));
        }

        private double minEntry;

        private Dictionary<string, object> R1235FirstOf(List<ER3Building> lst, string typ, int crop)
        {
            if (lst == null || lst.Count == 0) return null;
            return new Dictionary<string, object> { ["uid"] = lst[0].uid, ["type"] = typ };
        }

        private Dictionary<string, object> R1235FlushPick(R1235Lists L)
        {
            var a = R1235FirstOf(L.collectRes, "collect", -1);
            if (a == null) a = R1235FirstOf(L.collectShop, "collect", -1);
            if (a == null) a = R1235FirstOf(L.harvest, "harvest", -1);
            if (a == null) a = R1235FirstOf(L.advanceRes, "advance", -1);
            if (a == null) a = R1235FirstOf(L.advanceShop, "advance", -1);
            if (a == null) a = R1235FirstOf(L.plant, "plant", -1);
            if (a == null) a = R1235FirstOf(L.restock, "restock", -1);
            return a;
        }

        private IEnumerator R1235ExecMaintenance(ER3Engine e, GameManager gm, Dictionary<string, object> act, float t0)
        {
            if (act == null) yield break;
            int uid = Convert.ToInt32(act["uid"]);
            string typ = act["type"] as string ?? "";
            string code = typ == "advance" ? "build" : typ == "plant" ? "sow" : typ;
            ER3Building b;
            if (!e.by_uid.TryGetValue(uid, out b) || b == null) yield break;
            yield return R1235SlotAction(e, gm, uid, typ, code, t0);
        }

        private static int CountOk(List<Dictionary<string, object>> rows)
        {
            int n = 0;
            foreach (var r in rows) if (r["ok"] is bool ok && ok) n++;
            return n;
        }

        private static int SumField(List<Dictionary<string, object>> rows, string key)
        {
            int n = 0;
            foreach (var r in rows) n += Convert.ToInt32(r[key]);
            return n;
        }

        private static bool WatercolorBuildMapOk()
        {
            return WatercolorBuildingMap.Formal;
        }
    }
}
