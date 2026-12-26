using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using EconomyR3;
using UnityEngine;

namespace MobileUIR5
{
    // R12.1.1 saves: generate high-density / combo seeds through the real save pipeline and verify each seed on launch.
    public partial class R5ScenarioRunner
    {
        private static bool R1211HasCombo(ER3Engine e, string comboid)
        {
            if (e == null || e.combo_instances == null) return false;
            foreach (var inst in e.combo_instances)
                if (inst != null && J.Str(inst, "combo") == comboid) return true;
            return false;
        }

        private IEnumerator RunR1211MakeSave()
        {
            Application.runInBackground = true;
            FlashbackR6.FlashbackR6Player.BackgroundPauseEnabled = false;
            yield return T7ContinueFromMenu();
            yield return WaitActive(30f);
            GameManager gm = GameManager.Instance;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            Check("make runtime", gm != null && r3 != null && r3.engine != null);
            if (gm == null || r3 == null || r3.engine == null) yield break;
            for (int i = 0; i < 20 && ui.dayIntro.Visible; i++) { ui.dayIntro.Skip(); yield return null; }
            yield return WaitReal(0.4f);
            Time.timeScale = 1f;
            string mode = ArgOf(Environment.GetCommandLineArgs(), "-r1211mode") ?? "highdensity";
            var e = r3.engine;
            var rep = new Dictionary<string, object>
            {
                ["schema"] = "r1211-make-save-1", ["mode"] = mode, ["day"] = e.day,
                ["buildings_before"] = e.buildings.Count, ["funds_before"] = Math.Round(e.funds, 2),
                ["pop_before"] = e.TotalPop(),
            };
            if (mode == "highdensity")
            {
                int start = e.buildings.Count;
                int added = 0;
                for (int y = 1; y + 2 <= e.h - 1 && added < 24 && e.funds >= 70; y += 2)
                    for (int x = 1; x + 2 <= e.w - 1 && added < 24 && e.funds >= 70; x += 2)
                    {
                        if (!CanPlace("stall", x, y)) continue;
                        int uid = TrySpawn("stall", x, y);
                        if (uid >= 0) added++;
                    }
                r3.SyncHud(); r3.SyncAllVisuals();
                rep["added"] = added;
                rep["add_bid"] = "stall";
                Check("make highdensity added=" + added, added >= 1);
            }
            else if (mode == "combos")
            {
                int rx = -1, ry = -1, ruid = -1;
                for (int y = 4; y < e.h - 4 && ruid < 0; y += 2)
                    for (int x = 4; x < e.w - 4 && ruid < 0; x += 2)
                    {
                        if (!e.CanPlace("road", x, y, -1, 0)) continue;
                        ruid = TrySpawn("road", x, y);
                        if (ruid >= 0) { rx = x; ry = y; }
                    }
                e.EnsureComputed();
                rep["road_added"] = new Dictionary<string, object> { ["uid"] = ruid, ["x"] = rx, ["y"] = ry };
                Check("make combos road added", ruid >= 0);
                Dictionary<string, object> recipe = null;
                int optCount = 0, optMissing1 = 0, cellCount = 0, adjCount = 0, placeOk = 0, comboHit = 0;
                foreach (var anchor in e.buildings)
                {
                    if (anchor.state != 1 || anchor.is_road || anchor.is_gift || anchor.bid == "fountain") continue;
                    foreach (var oo in e.ComboOptionsFor(anchor.uid))
                    {
                        optCount++;
                        var opt = J.Obj(oo);
                        if (opt == null || J.Bool(opt, "active")) continue;
                        if (J.Int(opt, "missing_count") == 1) optMissing1++;
                        if (J.Int(opt, "missing_count") != 1) continue;
                        string comboid = J.Str(opt, "id");
                        if (R1211HasCombo(e, comboid)) continue;
                        string missingBid = null;
                        var mem = J.Arr(opt, "members");
                        if (mem != null)
                            foreach (var m in mem)
                            {
                                var md = J.Obj(m);
                                if (md != null && J.Int(md, "count") == 0) missingBid = J.Str(md, "bid");
                            }
                        if (string.IsNullOrEmpty(missingBid)) continue;
                        BuildingData mdData = r3.DataFor(missingBid, false);
                        if (mdData == null || mdData.cost > e.funds - 10) continue;
                        Debug.Log("[R1211Make] try combo=" + comboid + " anchor=" + anchor.bid + "@" + anchor.x + "," + anchor.y + " missing=" + missingBid + " cost=" + mdData.cost);
                        var cand = new List<Vector2Int>();
                        for (int y = Math.Max(1, anchor.y - 40); y <= Math.Min(e.h - 7, anchor.y + 40); y++)
                            for (int x = Math.Max(1, anchor.x - 40); x <= Math.Min(e.w - 7, anchor.x + 40); x++)
                            {
                                if (!e.CanPlace(missingBid, x, y, -1, 0)) continue;
                                cellCount++;
                                if (!PlanAdjacentRoad(x, y, 6, 6)) continue;
                                adjCount++;
                                cand.Add(new Vector2Int(x, y));
                            }
                        cand.Sort((a, c) => Math.Abs(a.x - anchor.x) + Math.Abs(a.y - anchor.y) < Math.Abs(c.x - anchor.x) + Math.Abs(c.y - anchor.y) ? -1 : 1);
                        int tried = 0;
                        foreach (var cell in cand)
                        {
                            if (tried++ >= 120 || recipe != null) break;
                            var cl = e.CloneLight();
                            var nb = cl.Place(missingBid, cell.x, cell.y, free: false, quiet: true, active: true);
                            if (nb == null) continue;
                            placeOk++;
                            cl.EnsureComputed();
                            if (!R1211HasCombo(cl, comboid)) continue;
                            comboHit++;
                            Debug.Log("[R1211Make] hit combo=" + comboid + " at " + cell.x + "," + cell.y + " anchor=" + anchor.uid);
                            recipe = new Dictionary<string, object>
                            {
                                ["combo_id"] = comboid, ["combo_name"] = J.Str(opt, "name"),
                                ["anchor_uid"] = anchor.uid, ["anchor_bid"] = anchor.bid,
                                ["anchor_x"] = anchor.x, ["anchor_y"] = anchor.y,
                                ["missing_bid"] = missingBid, ["at_x"] = cell.x, ["at_y"] = cell.y,
                                ["cost"] = Math.Round(cl.by_uid[nb.uid].paid, 2),
                            };
                        }
                        if (recipe != null) break;
                    }
                    if (recipe != null) break;
                }
                rep["combo_recipe"] = recipe;
                rep["search"] = new Dictionary<string, object> { ["options"] = optCount, ["missing1"] = optMissing1, ["cells"] = cellCount, ["adjacent"] = adjCount, ["place_ok"] = placeOk, ["combo_hit"] = comboHit };
                Debug.Log("[R1211Make] search options=" + optCount + " missing1=" + optMissing1 + " cells=" + cellCount + " adj=" + adjCount + " placeOk=" + placeOk + " comboHit=" + comboHit);

                if (recipe == null)
                {
                    // fallback: legally clear a roadside lot in the seed so one build step triggers the combo
                    int triedLots = 0, hitLots = 0;
                    foreach (var anchor in e.buildings)
                    {
                        if (recipe != null) break;
                        if (anchor.state != 1 || anchor.is_road || anchor.is_gift || anchor.bid == "fountain") continue;
                        foreach (var oo in e.ComboOptionsFor(anchor.uid))
                        {
                            if (recipe != null) break;
                            var opt = J.Obj(oo);
                            if (opt == null || J.Bool(opt, "active") || J.Int(opt, "missing_count") != 1) continue;
                            string comboid = J.Str(opt, "id");
                            if (R1211HasCombo(e, comboid)) continue;
                            string missingBid = null;
                            var mem = J.Arr(opt, "members");
                            if (mem != null)
                                foreach (var m in mem)
                                {
                                    var md = J.Obj(m);
                                    if (md != null && J.Int(md, "count") == 0) missingBid = J.Str(md, "bid");
                                }
                            if (string.IsNullOrEmpty(missingBid)) continue;
                            BuildingData mdData = r3.DataFor(missingBid, false);
                            if (mdData == null || mdData.cost > e.funds + 800) continue;
                            ER3ComboDef cdef = e.r12 != null && e.r12.comboById.ContainsKey(comboid) ? e.r12.comboById[comboid] : null;
                            var lots = new List<Vector2Int>();
                            for (int y = Math.Max(1, anchor.y - 28); y <= Math.Min(e.h - 7, anchor.y + 28); y++)
                                for (int x = Math.Max(1, anchor.x - 28); x <= Math.Min(e.w - 7, anchor.x + 28); x++)
                                {
                                    int mw = (int)mdData.width, mh = (int)mdData.height;
                                    if (!PlanAdjacentRoad(x, y, mw, mh)) continue;
                                    lots.Add(new Vector2Int(x, y));
                                }
                            lots.Sort((a, c) => Math.Abs(a.x - anchor.x) + Math.Abs(a.y - anchor.y) < Math.Abs(c.x - anchor.x) + Math.Abs(c.y - anchor.y) ? -1 : 1);
                            foreach (var lot in lots)
                            {
                                if (triedLots++ >= 160 || recipe != null) break;
                                int mw = (int)mdData.width, mh = (int)mdData.height;
                                var rect = new RectInt(lot.x, lot.y, mw, mh);
                                var hits = new List<ER3Building>();
                                bool blocked = false;
                                foreach (var b in e.buildings)
                                {
                                    if (!rect.Overlaps(new RectInt(b.x, b.y, b.w, b.h))) continue;
                                    if (b.is_gift || b.is_road || b.bid == "fountain") { blocked = true; break; }
                                    if (cdef != null && Array.IndexOf(cdef.members, b.bid) >= 0) { blocked = true; break; }
                                    hits.Add(b);
                                }
                                if (blocked || hits.Count == 0 || hits.Count > 3) continue;
                                var cl = e.CloneLight();
                                foreach (var hb in hits) cl.Demolish(hb.uid, true);
                                cl.EnsureComputed();
                                if (!cl.CanPlace(missingBid, lot.x, lot.y, -1, 0)) continue;
                                var nb = cl.Place(missingBid, lot.x, lot.y, free: false, quiet: true, active: true);
                                if (nb == null) continue;
                                cl.EnsureComputed();
                                if (!R1211HasCombo(cl, comboid)) continue;
                                hitLots++;
                                var removed = new List<object>();
                                foreach (var hb in hits) removed.Add(new Dictionary<string, object> { ["uid"] = hb.uid, ["bid"] = hb.bid, ["x"] = hb.x, ["y"] = hb.y });
                                recipe = new Dictionary<string, object>
                                {
                                    ["combo_id"] = comboid, ["combo_name"] = J.Str(opt, "name"),
                                    ["anchor_uid"] = anchor.uid, ["anchor_bid"] = anchor.bid,
                                    ["anchor_x"] = anchor.x, ["anchor_y"] = anchor.y,
                                    ["missing_bid"] = missingBid, ["at_x"] = lot.x, ["at_y"] = lot.y,
                                    ["cost"] = Math.Round(cl.by_uid[nb.uid].paid, 2), ["removed"] = removed,
                                };
                                Debug.Log("[R1211Make] lot combo=" + comboid + " at " + lot.x + "," + lot.y + " removed=" + removed.Count);
                            }
                        }
                    }
                    rep["lot_search"] = new Dictionary<string, object> { ["tried"] = triedLots, ["hits"] = hitLots };
                    if (recipe != null)
                    {
                        var removedList = J.Arr(recipe, "removed");
                        if (removedList != null)
                            foreach (var ro in removedList)
                            {
                                var rd = J.Obj(ro);
                                int delUid = J.Int(rd, "uid");
                                e.Demolish(delUid, true);
                            }
                        e.EnsureComputed();
                    }
                    rep["combo_recipe"] = recipe;
                }
                Check("make combos recipe found", recipe != null);
            }
            else if (mode == "relocate")
            {
                // seed copied from the natural relocation town; no mutation here
                rep["note"] = "relocation seed verified by plan preview in verify_seed";
            }
            r3.SyncHud();
            yield return WaitReal(0.2f);
            GameManager.Instance.SaveGameState();
            yield return WaitReal(0.3f);
            string savePath = SaveManager.GetSaveFilePath();
            bool saved = File.Exists(savePath);
            Check("make save written " + savePath, saved);
            rep["save_path"] = savePath;
            rep["buildings_after"] = e.buildings.Count;
            rep["funds_after"] = Math.Round(e.funds, 2);
            rep["pop_after"] = e.TotalPop();
            rep["combos_active"] = e.combo_instances != null ? e.combo_instances.Count : 0;
            R6Write("r1211_made_" + mode + ".json", rep);
            Debug.Log("[R1211Make] mode=" + mode + " saved=" + saved + " buildings=" + e.buildings.Count + " funds=" + e.funds.ToString("0.##"));
        }

        private IEnumerator RunR1211VerifySeed()
        {
            Application.runInBackground = true;
            FlashbackR6.FlashbackR6Player.BackgroundPauseEnabled = false;
            yield return T7ContinueFromMenu();
            yield return WaitActive(30f);
            GameManager gm = GameManager.Instance;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            Check("verify runtime", gm != null && r3 != null && r3.engine != null && ui != null);
            if (gm == null || r3 == null || r3.engine == null || ui == null) yield break;
            for (int i = 0; i < 20 && ui.dayIntro.Visible; i++) { ui.dayIntro.Skip(); yield return null; }
            yield return WaitReal(0.4f);
            Time.timeScale = 1f;
            string mode = ArgOf(Environment.GetCommandLineArgs(), "-r1211mode") ?? "day9";
            var e = r3.engine;
            var rep = new Dictionary<string, object>
            {
                ["schema"] = "r1211-verify-seed-1", ["mode"] = mode, ["day"] = e.day, ["t"] = e.t,
                ["buildings"] = e.buildings.Count, ["funds"] = Math.Round(e.funds, 2), ["pop"] = e.TotalPop(),
                ["combos_active"] = e.combo_instances != null ? e.combo_instances.Count : 0,
                ["save_path"] = SaveManager.GetSaveFilePath(),
            };
            if (mode == "day9")
            {
                Check("verify day9 day=9", e.day == 9);
                Check("verify day9 buildings>=250 n=" + e.buildings.Count, e.buildings.Count >= 250);
            }
            else if (mode == "highdensity")
            {
                int minB = 315;
                int.TryParse(ArgOf(Environment.GetCommandLineArgs(), "-r1211minb") ?? "315", out minB);
                Check("verify highdensity day=9", e.day == 9);
                Check("verify highdensity buildings>=" + minB + " n=" + e.buildings.Count, e.buildings.Count >= minB);
            }
            else if (mode == "combos")
            {
                string comboid = ArgOf(Environment.GetCommandLineArgs(), "-r1211comboid") ?? "";
                string bid = ArgOf(Environment.GetCommandLineArgs(), "-r1211bid") ?? "";
                int px, py;
                int.TryParse(ArgOf(Environment.GetCommandLineArgs(), "-r1211x") ?? "-1", out px);
                int.TryParse(ArgOf(Environment.GetCommandLineArgs(), "-r1211y") ?? "-1", out py);
                bool before = R1211HasCombo(e, comboid);
                int nBefore = e.combo_instances != null ? e.combo_instances.Count : 0;
                double f0 = e.funds;
                int uid = -1;
                if (!string.IsNullOrEmpty(bid) && px >= 0 && py >= 0) uid = TrySpawn(bid, px, py);
                e.EnsureComputed();
                int ticks = 0;
                for (; ticks < 60 && uid >= 0; ticks++)
                {
                    ER3Building nb;
                    if (e.by_uid.TryGetValue(uid, out nb) && nb.state == 1) break;
                    e.Tick();
                    e.EnsureComputed();
                }
                e.EnsureComputed();
                bool after = R1211HasCombo(e, comboid);
                int nAfter = e.combo_instances != null ? e.combo_instances.Count : 0;
                ER3Building placedB;
                e.by_uid.TryGetValue(uid, out placedB);
                r3.SyncHud(); r3.SyncAllVisuals();
                rep["combo_id"] = comboid; rep["placed_bid"] = bid; rep["placed_uid"] = uid;
                rep["at"] = px + "," + py; rep["active_before"] = before; rep["active_after"] = after;
                rep["combos_before"] = nBefore; rep["combos_after"] = nAfter;
                rep["build_ticks"] = ticks;
                rep["placed_state"] = placedB != null ? placedB.state : -1;
                rep["placed_accessible"] = placedB != null && placedB.accessible;
                rep["funds_delta"] = Math.Round(e.funds - f0, 2);
                rep["cost"] = uid >= 0 ? Math.Round(e.funds < f0 ? f0 - e.funds : 0, 2) : 0;
                Check("verify combos not active before", !before);
                Check("verify combos placed step uid=" + uid, uid >= 0);
                Check("verify combos active after few steps combo=" + comboid, after && nAfter >= nBefore);
                yield return WaitReal(0.3f);
            }
            else if (mode == "relocation")
            {
                Dictionary<string, object> best = null;
                int movedUid = -1, tx = -1, ty = -1;
                var cands = new List<ER3Building>();
                foreach (var b in e.buildings)
                    if (b.state == 1 && !b.is_road && !b.is_gift && b.bid != "fountain") cands.Add(b);
                cands.Sort((a, c) => a.uid.CompareTo(c.uid));
                int tries = 0;
                foreach (var b in cands)
                {
                    int perB = 0;
                    for (int r = 2; r <= 14 && best == null && perB < 120 && tries < 1500; r++)
                        for (int dy = -r; dy <= r && best == null && perB < 120 && tries < 1500; dy++)
                            for (int dx = -r; dx <= r && best == null && perB < 120 && tries < 1500; dx++)
                            {
                                if (Math.Abs(dx) + Math.Abs(dy) != r) continue;
                                int nx = b.x + dx, ny = b.y + dy;
                                if (nx < 1 || ny < 1 || nx + b.w > e.w - 1 || ny + b.h > e.h - 1) continue;
                                if (!e.CanPlace(b.bid, nx, ny, b.uid, b.rot)) continue;
                                if (!PlanAdjacentRoad(nx, ny, b.w, b.h)) continue;
                                perB++; tries++;
                                var d = new ER3PlanDraft(e);
                                d.AddMove(b.uid, nx, ny, b.rot);
                                var pv = d.Preview();
                                if (pv == null || !J.Bool(pv, "ok")) continue;
                                var delta = J.Obj(pv, "summary_delta");
                                if (delta == null) continue;
                                double di = J.Num(delta, "income_per_min"), dou = J.Num(delta, "output_per_min");
                                double dc = J.Num(delta, "connected");
                                if (di + dou + dc <= 1e-6) continue;
                                pv.Remove("affected"); pv.Remove("moves"); pv.Remove("status_changes");
                                best = pv;
                                movedUid = b.uid; tx = nx; ty = ny;
                                rep["move"] = new Dictionary<string, object>
                                {
                                    ["uid"] = b.uid, ["bid"] = b.bid, ["name"] = b.d.name,
                                    ["from_x"] = b.x, ["from_y"] = b.y, ["to_x"] = nx, ["to_y"] = ny,
                                };
                            }
                    if (best != null) break;
                }
                rep["plan_preview"] = best;
                rep["tries"] = tries;
                Check("verify relocation preview found moved=" + movedUid + " to=" + tx + "," + ty, best != null);
                if (best != null)
                {
                    var delta = J.Obj(best, "summary_delta");
                    double di = J.Num(delta, "income_per_min"), dou = J.Num(delta, "output_per_min"), dc = J.Num(delta, "connected");
                    Check("verify relocation measurable delta income=" + PlanInv(di) + " output=" + PlanInv(dou) + " connected=" + PlanInv(dc),
                        Math.Abs(di) + Math.Abs(dou) + Math.Abs(dc) > 1e-6);
                }
                yield return WaitReal(0.2f);
            }
            R6Write("r1211_verify_" + mode + ".json", rep);
            Debug.Log("[R1211Verify] mode=" + mode + " day=" + e.day + " buildings=" + e.buildings.Count + " funds=" + e.funds.ToString("0.##"));
        }
    }
}
