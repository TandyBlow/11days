using System;
using System.Collections.Generic;
using System.Collections;
using System.IO;
using System.Text;
using EconomyR3;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MobileUIR5
{
    // R12.3.4: nine-day manual economy through real R5 UI (status icons, detail, placement, speed button).
    public partial class R5ScenarioRunner
    {
        private Dictionary<string, object> R123Full9BuildingRow(ER3Building b)
        {
            return new Dictionary<string, object>
            {
                ["uid"] = b.uid, ["bid"] = b.bid, ["x"] = b.x, ["y"] = b.y, ["w"] = b.w, ["h"] = b.h,
                ["state"] = b.state, ["stage"] = b.build_stage, ["stages"] = b.build_stages,
                ["accessible"] = b.accessible, ["income_ready"] = b.income_ready, ["pending"] = Math.Round(b.pending_income, 3),
                ["next"] = b.next_income_at, ["shop_phase"] = b.shop_phase, ["lot"] = Math.Round(b.lot_goods, 3),
                ["crop"] = b.crop, ["crop_phase"] = b.crop_phase,
            };
        }

        private Dictionary<string, object> R123Full9Snap(ER3Engine e, GameManager gm, string tag)
        {
            int constructing = 0, pendingN = 0, roads = 0;
            var blist = new List<object>();
            foreach (ER3Building b in e.buildings)
            {
                if (b.is_road) roads++;
                if (b.state == 0 && !b.is_road) constructing++;
                if (b.income_ready || (b.shop_phase == 2 && b.pending_income > 0.001) || b.crop_phase == 2) pendingN++;
                blist.Add(R123Full9BuildingRow(b));
            }
            var ds = e.day_stats;
            return new Dictionary<string, object>
            {
                ["tag"] = tag, ["day"] = gm.day, ["engine_day"] = e.day, ["t"] = Math.Round((double)e.t, 2),
                ["real_day_left"] = Math.Round(gm.DayTimeRemaining, 1), ["time_scale"] = Time.timeScale, ["speed_index"] = ui != null ? ui.SpeedIndex : -1,
                ["funds"] = Math.Round(e.funds, 3), ["stock"] = Math.Round(e.stock, 3), ["pop"] = e.TotalPop(),
                ["buildings"] = e.buildings.Count, ["roads"] = roads, ["constructing"] = constructing, ["pending_ready"] = pendingN,
                ["gross_res"] = Math.Round(J.Num(ds, "gross_res", 0), 3), ["gross_shop"] = Math.Round(J.Num(ds, "gross_shop", 0), 3),
                ["spend"] = Math.Round(J.Num(ds, "spend", 0), 3), ["prod"] = Math.Round(J.Num(ds, "prod", 0), 3),
                ["sold"] = Math.Round(J.Num(ds, "sold", 0), 3), ["waste"] = Math.Round(J.Num(ds, "waste", 0), 3),
                ["life"] = Math.Round(J.Num(ds, "life", 0), 3), ["actions"] = J.Int(ds, "actions", 0),
                ["failed_actions"] = J.Int(ds, "failed_actions", 0), ["collects"] = J.Int(ds, "collects", 0),
                ["restocks"] = J.Int(ds, "restocks", 0), ["plants"] = J.Int(ds, "plants", 0), ["harvests"] = J.Int(ds, "harvests", 0),
                ["buildings_list"] = blist,
                ["last_daily"] = e.daily != null && e.daily.Count > 0 ? e.daily[e.daily.Count - 1] : null,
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

        private IEnumerator R123Full9ExtendRoad(List<string> logs, int day)
        {
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            ER3Engine e = r3 != null ? r3.engine : null;
            BuildingData road = R5Data.DataFor("road", false);
            if (e == null || road == null) yield break;
            int rw = Mathf.Max(1, road.width), rh = Mathf.Max(1, road.height);
            Vector2Int start = new Vector2Int(-1, -1), end = new Vector2Int(-1, -1);
            var path = new List<Vector2Int>();
            foreach (ER3Building b in e.buildings)
            {
                if (!b.is_road || !b.accessible) continue;
                int[][] dirs = { new[] { 0, 1 }, new[] { 1, 0 }, new[] { 0, -1 }, new[] { -1, 0 } };
                foreach (int[] dir in dirs)
                {
                    int sx = dir[0] > 0 ? b.x + b.w : (dir[0] < 0 ? b.x - rw : b.x);
                    int sy = dir[1] > 0 ? b.y + b.h : (dir[1] < 0 ? b.y - rh : b.y);
                    if (sx < 0 || sy < 0 || sx + rw > e.w || sy + rh > e.h) continue;
                    if (!r3.CanPlaceBuilding(road, sx, sy)) continue;
                    bool touch = R9Touches(new RectInt(sx, sy, rw, rh), new RectInt(b.x, b.y, b.w, b.h));
                    if (!touch) continue;
                    int ex = sx + dir[0] * rw, ey = sy + dir[1] * rh;
                    if (ex < 0 || ey < 0 || ex + rw > e.w || ey + rh > e.h || !r3.CanPlaceBuilding(road, ex, ey)) continue;
                    var tmp = new List<Vector2Int>();
                    BuildManager.ComputeRoadPath(new Vector2Int(sx, sy), new Vector2Int(ex, ey), rw, rh, tmp);
                    if (tmp.Count < 2 || tmp.Count > 4) continue;
                    double unit = R5Data.UnitCost(road);
                    if (e.funds + 1e-6 < tmp.Count * unit) continue;
                    bool ok = true;
                    foreach (Vector2Int c in tmp)
                        if (!r3.CanPlaceBuilding(road, c.x, c.y)) ok = false;
                    if (!ok) continue;
                    start = new Vector2Int(sx, sy); end = new Vector2Int(ex, ey); path = tmp; break;
                }
                if (start.x >= 0) break;
            }
            if (start.x < 0) { logs.Add("day=" + day + " road_extend none-needed-or-no-plan"); yield break; }
            float t0 = Time.unscaledTime;
            int roadsBefore = 0;
            foreach (ER3Building b in e.buildings) if (b.is_road) roadsBefore++;
            yield return R123StartCard("road");
            if (ui.placement.CurrentMode != R5PlacementUi.Mode.Road) { yield return R123CleanupPlacement(); logs.Add("day=" + day + " road_extend no-mode"); yield break; }
            yield return R123PanToCell(start.x, start.y, rw, rh,
                () => ui.placement.CurrentMode == R5PlacementUi.Mode.Road && ui.placement.RoadStartCell == start && ui.placement.RoadPhase == R123RoadPhase.Start, 7f);
            yield return null;
            if (ui.placement.RoadStartCell != start || !ui.placement.ConfirmInteractable)
            {
                logs.Add("day=" + day + " road_extend start-invalid");
                yield return R123CleanupPlacement();
                yield break;
            }
            R123ClickAction("confirm");
            yield return WaitReal(0.35f);
            if (ui.placement.RoadPhase != R123RoadPhase.End) { logs.Add("day=" + day + " road_extend no-end-phase"); yield return R123CleanupPlacement(); yield break; }
            yield return R123PanToCell(end.x, end.y, rw, rh,
                () => ui.placement.RoadEndCell == end && ui.placement.RoadPathCount == path.Count && ui.placement.RoadAllCellsValid, 7f);
            yield return null;
            if (ui.placement.RoadEndCell != end || !ui.placement.ConfirmInteractable)
            {
                logs.Add("day=" + day + " road_extend end-invalid got=" + ui.placement.RoadEndCell.x + "," + ui.placement.RoadEndCell.y
                    + " want=" + end.x + "," + end.y + " path=" + ui.placement.RoadPathCount + "/" + path.Count + " reason=" + ui.placement.RoadReasonText);
                yield return R123CleanupPlacement();
                yield break;
            }
            R123ClickAction("confirm");
            yield return WaitReal(0.55f);
            int roadsAfter = 0;
            foreach (ER3Building b in e.buildings) if (b.is_road) roadsAfter++;
            logs.Add("day=" + day + " road_extend " + start.x + "," + start.y + "->" + end.x + "," + end.y + " added=" + (roadsAfter - roadsBefore)
                + " want=" + path.Count + " real=" + (Time.unscaledTime - t0).ToString("0.0") + "s toast=" + ui.LastToast);
            if (gmCurrentStateBuilding() || ui.placement.CurrentMode != R5PlacementUi.Mode.None) yield return R123CleanupPlacement();
        }

        private static bool R9Touches(RectInt a, RectInt b)
        {
            bool xAdj = (a.xMax == b.xMin || b.xMax == a.xMin) && (Mathf.Min(a.yMax, b.yMax) > Mathf.Max(a.yMin, b.yMin));
            bool yAdj = (a.yMax == b.yMin || b.yMax == a.yMin) && (Mathf.Min(a.xMax, b.xMax) > Mathf.Max(a.xMin, b.xMin));
            return xAdj || yAdj;
        }

        private IEnumerator R123Full9ClickSlot(ER3Building b, string code, float timeout)
        {
            Vector2 sc; string got;
            bool zoomed = false;
            float oldOrtho = ui != null && ui.CameraCtrl != null ? ui.CameraCtrl.ExternalOrthoSize : 0f;
            if (b != null && ui != null && (ui.dayIntro == null || !ui.dayIntro.Visible) && ui.kira != null && !ui.kira.StoryBusy)
            {
                yield return R123PanToCell(b.x, b.y, b.w, b.h, null, 6f);
                bool phaseCode = code == "sow" || code == "harvest";
                if (ui.CameraCtrl != null && oldOrtho > 4.6f && (phaseCode || !R123SlotSafe(b.uid, code, out sc, out got)))
                {
                    ui.CameraCtrl.ExternalZoom(3.8f, new Vector2(Screen.width * 0.5f, Screen.height * 0.5f));
                    zoomed = true;
                }
                yield return WaitReal(0.25f);
            }
            yield return R123ClickSlotWait(b != null ? b.uid : -1, code, timeout);
            if (zoomed && ui != null && ui.CameraCtrl != null)
            {
                ui.CameraCtrl.ExternalZoom(oldOrtho, new Vector2(Screen.width * 0.5f, Screen.height * 0.5f));
                yield return WaitReal(0.1f);
            }
        }

        private bool r123Full9LastPlaceOk;

        private IEnumerator R123Full9PlaceOne(string bid, List<string> logs)
        {
            r123Full9LastPlaceOk = false;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            ER3Engine e = r3 != null ? r3.engine : null;
            BuildingData data = R5Data.DataFor(bid, false);
            if (e == null || data == null) { logs.Add("place " + bid + " no-data"); yield break; }
            int px = -1, py = -1;
            bool found = bid == "farm" ? R123FindCell(data, 0, false, out px, out py) : R123PickCellNearRoad(data, out px, out py);
            if (!found)
            {
                logs.Add("place " + bid + " no-cell");
                yield break;
            }
            float t0 = Time.unscaledTime;
            yield return R123StartCard(bid);
            if (ui.placement.CurrentMode != R5PlacementUi.Mode.Place || ui.bm.SelectedBuilding == null || ui.bm.SelectedBuilding.name != bid)
            {
                logs.Add("place " + bid + " card-failed mode=" + ui.placement.CurrentMode);
                yield return R123CleanupPlacement();
                yield break;
            }
            Vector2Int fp = ui.bm.PreviewFootprint;
            var target = new Vector2Int(px, py);
            yield return R123PanToCell(px, py, fp.x, fp.y, () => ui.bm.HasPreview && ui.bm.PreviewCell == target, 8f);
            yield return null;
            if (!ui.bm.PreviewCanBuild || !ui.placement.ConfirmInteractable)
            {
                logs.Add("place " + bid + "@" + px + "," + py + " preview-invalid reason=" + ui.bm.PreviewDenyReason);
                yield return R123CleanupPlacement();
                yield break;
            }
            int before = e.buildings.Count;
            R123ClickAction("confirm");
            yield return WaitReal(0.55f);
            ER3Building nb = e.buildings.Count > before ? e.buildings[before] : null;
            r123Full9LastPlaceOk = nb != null;
            logs.Add("place " + bid + (nb != null ? ("@" + px + "," + py + " uid=" + nb.uid + " cost=" + nb.paid.ToString("0")) : " failed")
                + " real=" + (Time.unscaledTime - t0).ToString("0.0") + "s toast=" + ui.LastToast);
            if (gmCurrentStateBuilding() || ui.placement.CurrentMode != R5PlacementUi.Mode.None) yield return R123CleanupPlacement();
        }

        private string R123Full9PickAction(ER3Engine e, string strategy, double dayLeft)
        {
            string best = ""; int bestScore = int.MaxValue;
            foreach (ER3Building b in e.buildings)
            {
                if (b.d == null || b.is_road) continue;
                string code = ""; int score = 999;
                if (b.state == 0 && (b.d.cat == "residence" || b.d.cat == "commerce") && b.build_stage < b.build_stages && e.t + 1e-6 >= b.stage_until)
                {
                    code = "build";
                    score = strategy == "residence" && b.d.cat == "residence" ? 1
                        : strategy == "commerce" && b.d.cat == "commerce" ? 1 : 3;
                }
                else if (b.state == 1 && b.d.cat == "residence" && b.income_ready && b.pending_income > 0.001)
                {
                    code = "collect"; score = strategy == "residence" ? 1 : 2;
                }
                else if (b.state == 1 && b.d.cat == "commerce")
                {
                    if (b.shop_phase == 2) { code = "collect"; score = strategy == "commerce" ? 1 : 2; }
                    else if (b.shop_phase == 0)
                    {
                        double need = e.ManualRules.RestockFor(b.bid);
                        if (e.stock + 1e-6 >= need && dayLeft > 36.0) { code = "restock"; score = strategy == "commerce" ? 2 : 4; }
                    }
                }
                else if (b.state == 1 && b.bid == "farm")
                {
                    if (b.crop_phase == 2 && e.stock + b.b.yield <= e.cap + 1e-6) { code = "harvest"; score = 3; }
                    else if (b.crop_phase == 0) { code = "sow"; score = 4; }
                }
                if (code == "" || score > bestScore) continue;
                bestScore = score; best = b.uid + ":" + code;
            }
            return best;
        }

        private IEnumerator RunR123Full9Manual()
        {
            Application.runInBackground = true;
            FlashbackR6.FlashbackR6Player.BackgroundPauseEnabled = false;
            string strategy = EconomyR3Mode.ArgValue("-r123strategy") ?? "balance";
            bool wantClips = (EconomyR3Mode.ArgValue("-r123clips") ?? "0") == "1";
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
            Check("r123 full9 manual economy on", manualOn && EconomyR3Mode.Enabled && WatercolorBuildMapOk(), "manual=" + manualOn + " strategy=" + strategy);
            yield return R123SetSpeed(2);
            float tsSpeed = Time.timeScale;
            Debug.Log("[R123Full9] strategy=" + strategy + " speedIndex=" + ui.SpeedIndex + " timeScale=" + tsSpeed + " clips=" + wantClips);

            var logs = new List<string>();
            var actLog = new List<Dictionary<string, object>>();
            var snap = new List<Dictionary<string, object>>();
            string keyDir = Path.Combine(outDir, "key_saves");
            string shotDirReady = outDir;
            var queues = strategy == "residence" ? new[] { "farm", "harbor_hut", "harbor_hut", "stilt_house" }
                : strategy == "commerce" ? new[] { "farm", "stall", "flower_shop", "grocery" }
                : new[] { "farm", "harbor_hut", "flower_shop", "garden_cabin" };
            int qIdx = 0;
            int roadTries = 0;
            float nextBuildTry = 0f, nextRoadTry = 0f;
            int uiActions = 0, actionFails = 0, totalFails = 0;
            int lastDay = 0;
            bool dayStarted = false;
            float dayChangedAt = Time.unscaledTime;
            bool clip5 = false, clip9 = false, clipActive = false;
            float clipStopAt = 0f;
            string clipDir = "";
            var dayPanoramas = new List<string>();
            float deadline = Time.unscaledTime + 780f;
            int day1IncomeActions = 0;

            while (Time.unscaledTime < deadline)
            {
                yield return null;
                if (gm == null || r3 == null || r3.engine == null) break;
                e = r3.engine;
                if (gm.CurrentState == GameState.Finale || gm.day >= 10) break;
                if (gm.day != lastDay)
                {
                    if (lastDay > 0)
                    {
                        snap.Add(R123Full9Snap(e, gm, "day" + lastDay.ToString("00") + "_end"));
                        R123Full9KeySave(gm, keyDir, "day" + lastDay.ToString("00") + "_end");
                    }
                    lastDay = gm.day;
                    dayStarted = false;
                    dayChangedAt = Time.unscaledTime;
                    f9DayLog.Add("day=" + gm.day + " start real=" + F9Rel(t0) + " t=" + e.t + " funds=" + e.funds.ToString("0.##") + " stock=" + e.stock.ToString("0.##") + " pop=" + e.TotalPop() + " b=" + e.buildings.Count);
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
                    snap.Add(R123Full9Snap(e, gm, "day" + gm.day.ToString("00") + "_start"));
                    R123Full9KeySave(gm, keyDir, "day" + gm.day.ToString("00") + "_start");
                    string pano = "full9_day" + gm.day.ToString("00") + "_town.png";
                    yield return ShotWin(pano);
                    dayPanoramas.Add(pano);
                }
                // normal-speed clips at Day5 and Day9 on the first run only
                if (wantClips && gm.day == 5 && !clip5 && dayStarted && gm.CurrentState == GameState.Normal)
                {
                    clip5 = true;
                    yield return R123SetSpeed(0);
                    clipDir = Path.Combine(outDir, "clip_day5");
                    R123FrameRecorder.Begin(clipDir, 40, 80, 16f);
                    R123FrameRecorder.Mark("day5_clip_start");
                    clipActive = true; clipStopAt = Time.unscaledTime + 13f;
                }
                if (wantClips && gm.day == 9 && !clip9 && dayStarted && gm.CurrentState == GameState.Normal)
                {
                    clip9 = true;
                    yield return R123SetSpeed(0);
                    clipDir = Path.Combine(outDir, "clip_day9");
                    R123FrameRecorder.Begin(clipDir, 40, 80, 16f);
                    R123FrameRecorder.Mark("day9_clip_start");
                    clipActive = true; clipStopAt = Time.unscaledTime + 13f;
                }
                if (clipActive && Time.unscaledTime >= clipStopAt)
                {
                    R123FrameRecorder.Mark("clip_end");
                    R123FrameRecorder.Stop();
                    clipActive = false;
                    yield return R123SetSpeed(2);
                }
                if (gm.CurrentState != GameState.Normal || Time.timeScale <= 0f || ui == null || !ui.Active || !ui.HudVisible) continue;
                if (F9FlashbackShowing()) continue;
                if (dayStarted && gm.day == 9 && e.day == 9 && gm.DayTimeRemaining < 3.0f && !f9Shots.Contains("full9_day09_town_end.png"))
                {
                    yield return ShotWin("full9_day09_town_end.png");
                }
                if (ui.detail != null && ui.detail.IsOpen) { ui.detail.Close(); yield return null; }

                // one manual icon action per loop
                string pick = R123Full9PickAction(e, strategy, gm.DayTimeRemaining);
                if (pick.Length > 0)
                {
                    int sep = pick.IndexOf(':');
                    int uid = int.Parse(pick.Substring(0, sep));
                    string code = pick.Substring(sep + 1);
                    ER3Building b0; e.by_uid.TryGetValue(uid, out b0);
                    if (b0 != null)
                    {
                        int st0 = b0.state, stage0 = b0.build_stage, phase0 = b0.shop_phase, crop0 = b0.crop_phase;
                        double funds0 = e.funds, stock0 = e.stock, inc0 = b0.income_total;
                        bool ok = false;
                        yield return R123Full9ClickSlot(b0, code, 11f);
                        uiActions++;
                        if (e.by_uid.TryGetValue(uid, out b0) && b0 != null)
                        {
                            if (code == "build") ok = b0.build_stage > stage0 || b0.state != st0;
                            else if (code == "collect") ok = e.funds > funds0 + 1e-6 || b0.shop_phase != phase0 || (!b0.income_ready && b0.pending_income <= 0.001);
                            else if (code == "restock") ok = b0.shop_phase == 1 && Math.Abs(stock0 - e.stock) > 1e-6;
                            else if (code == "sow") ok = b0.crop_phase == 1;
                            else if (code == "harvest") ok = b0.crop_phase == 0 && e.stock > stock0 + 1e-6;
                        }
                        if (!ok) actionFails++;
                        if (gm.day == 1) day1IncomeActions++;
                        actLog.Add(new Dictionary<string, object>
                        {
                            ["real_s"] = Math.Round((double)(Time.unscaledTime - t0), 2), ["day"] = gm.day, ["t"] = Math.Round((double)e.t, 2),
                            ["uid"] = uid, ["bid"] = b0 != null ? b0.bid : "?", ["code"] = code, ["ok"] = ok,
                            ["funds"] = Math.Round(e.funds, 3), ["stock"] = Math.Round(e.stock, 3), ["pop"] = e.TotalPop(),
                            ["toast"] = ui.LastToast, ["speed"] = ui.SpeedIndex,
                        });
                        yield return WaitReal(0.04f);
                        continue;
                    }
                }

                // road extensions early, then strategy build queue
                if (roadTries < 4 && dayStarted && e.t > 25 && Time.unscaledTime >= nextRoadTry && (clipActive || Time.timeScale > 0f))
                {
                    roadTries++;
                    nextRoadTry = Time.unscaledTime + 3f;
                    yield return R123Full9ExtendRoad(logs, gm.day);
                    continue;
                }
                if (qIdx < queues.Length && Time.unscaledTime >= nextBuildTry && dayStarted)
                {
                    string bid = queues[qIdx];
                    ER3BuildingDef def = e.Def(bid);
                    bool unlocked = def != null && e.Unlocked(bid);
                    BuildingData bd = R5Data.DataFor(bid, false);
                    double cost = bd != null ? R5Data.UnitCost(bd) : 1e9;
                    if (def != null && unlocked && e.funds + 1e-6 >= cost)
                    {
                        nextBuildTry = Time.unscaledTime + 1.4f;
                        yield return R123Full9PlaceOne(bid, logs);
                        if (r123Full9LastPlaceOk) qIdx++;
                        continue;
                    }
                    nextBuildTry = Time.unscaledTime + 0.6f;
                }
            }
            if (lastDay > 0 && e != null && gm != null)
            {
                snap.Add(R123Full9Snap(e, gm, "day" + lastDay.ToString("00") + "_final"));
                R123Full9KeySave(gm, keyDir, "day" + lastDay.ToString("00") + "_final");
            }
            if (clipActive) { R123FrameRecorder.Mark("clip_end"); R123FrameRecorder.Stop(); clipActive = false; }
            float elapsed = Time.unscaledTime - t0;
            bool reachedDay9 = lastDay >= 9 || gm.day >= 10;
            Check("r123 full9 reached day 9 with real UI actions", reachedDay9 && uiActions > 20 && day1IncomeActions > 0,
                "day=" + gm.day + " lastDay=" + lastDay + " actions=" + uiActions + " failedClicks=" + actionFails + " elapsed=" + elapsed.ToString("0.0"));
            Check("r123 full9 economy state valid", e != null && e.funds >= 0 && e.stock >= 0 && e.TotalPop() >= 0,
                "day=" + gm.day + " funds=" + (e != null ? e.funds.ToString("0.0") : "?") + " stock=" + (e != null ? e.stock.ToString("0.0") : "?") + " pop=" + (e != null ? e.TotalPop() : -1));
            var root = new Dictionary<string, object>
            {
                ["strategy"] = strategy, ["speed_index"] = ui.SpeedIndex, ["time_scale"] = tsSpeed,
                ["manual"] = manualOn, ["elapsed_s"] = Math.Round((double)elapsed, 1),
                ["ui_actions"] = uiActions, ["failed_clicks"] = actionFails,
                ["queued_builds"] = queues, ["queue_done"] = qIdx,
                ["logs"] = logs, ["actions"] = actLog, ["snapshots"] = snap, ["panoramas"] = dayPanoramas,
                ["daily"] = e != null ? e.daily : null, ["road_tries"] = roadTries, ["next_queue_bid"] = qIdx < queues.Length ? queues[qIdx] : "",
                ["day_log"] = new List<string>(f9DayLog), ["steps"] = new List<string>(f9StepLog),
                ["clips"] = new List<string> { wantClips ? "day5/day9" : "" },
                ["end_day"] = gm.day, ["end_funds"] = Math.Round(e.funds, 3), ["end_stock"] = Math.Round(e.stock, 3), ["end_pop"] = e.TotalPop(),
            };
            try { File.WriteAllText(Path.Combine(outDir, "full9_manual_report.json"), ER3Json.Write(root, true), new UTF8Encoding(false)); } catch { }
            var sb = new StringBuilder();
            sb.AppendLine("real_s,day,t,uid,bid,code,ok,funds,stock,pop,toast,speed");
            foreach (var a in actLog)
                sb.AppendLine(string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0},{1},{2},{3},{4},{5},{6},{7},{8},{9},\"{10}\",{11}",
                    a["real_s"], a["day"], a["t"], a["uid"], a["bid"], a["code"], a["ok"], a["funds"], a["stock"], a["pop"], (a["toast"] ?? "").ToString().Replace("\"", "\"\""), a["speed"]));
            try { File.WriteAllText(Path.Combine(outDir, "full9_actions.csv"), sb.ToString(), new UTF8Encoding(false)); } catch { }
            Debug.Log("[R123Full9] done strategy=" + strategy + " day=" + gm.day + " actions=" + uiActions + " failedClicks=" + actionFails
                + " elapsed=" + elapsed.ToString("0.0") + " funds=" + e.funds.ToString("0.0") + " stock=" + e.stock.ToString("0.0") + " pop=" + e.TotalPop());
        }

        private static bool WatercolorBuildMapOk()
        {
            return WatercolorBuildingMap.Formal;
        }
    }
}
