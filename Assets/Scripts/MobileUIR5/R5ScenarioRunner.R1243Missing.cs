using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using EconomyR3;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MobileUIR5
{
    public partial class R5ScenarioRunner
    {
        private IEnumerator R1243ForceNextDay(GameManager gm)
        {
            if (gm == null) yield break;
            int dayBefore = gm.day;
            try
            {
                FieldInfo evf = typeof(GameManager).GetField("OnDayEnd", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
                Action<int> ev = evf != null ? evf.GetValue(null) as Action<int> : null;
                if (ev != null) ev(dayBefore);
                MethodInfo mit = typeof(GameManager).GetMethod("DayTransitionCoroutine", BindingFlags.Instance | BindingFlags.NonPublic);
                IEnumerator co = mit != null ? mit.Invoke(gm, null) as IEnumerator : null;
                if (co != null) gm.StartCoroutine(co);
            }
            catch (Exception ex) { Debug.LogWarning("[R1243Missing] day transition failed " + ex.Message); }
            float tw = Time.unscaledTime;
            while (Time.unscaledTime - tw < 35f && !(gm.day == dayBefore + 1 && gm.CurrentState == GameState.Normal)) yield return null;
            yield return WaitReal(0.45f);
            ui = R5MobileUI.Instance;
            if (ui != null) yield return R1237SkipIntro(ui);
            yield return WaitReal(0.35f);
            ui = R5MobileUI.Instance;
            if (ui != null) ui.touch.InjectMode = true;
        }

        private IEnumerator RunR1243Missing()
        {
            Application.runInBackground = true;
            string cse = R1243Arg("-r1243case", "F06");
            Debug.Log("[R1243Missing] case=" + cse);
            switch (cse)
            {
                case "F06": yield return R1243MissingF06(); break;
                case "F09": yield return R1243MissingF09(); break;
                case "F10": yield return R1243MissingF10(); break;
                case "F11": yield return R1243MissingF11(); break;
                case "F12": yield return R1243MissingF12(); break;
                case "F15": yield return R1243MissingF15(); break;
                case "F17": yield return R1243MissingF17(); break;
                case "F20": yield return R1243MissingF20(); break;
                case "F23": yield return R1243MissingF23(); break;
                default: Check("r1243 missing known case", false, cse); break;
            }
        }

        private static string R1243ProgSig(List<Dictionary<string, object>> list)
        {
            if (list == null) return "";
            var parts = new List<string>();
            foreach (var o in list)
            {
                if (o == null) { parts.Add("null"); continue; }
                object id, done, prog;
                o.TryGetValue("id", out id); o.TryGetValue("done", out done); o.TryGetValue("progress_text", out prog);
                parts.Add((id ?? "?") + ":" + (done ?? "?") + ":" + (prog ?? ""));
            }
            return string.Join(";", parts.ToArray());
        }

        private IEnumerator R1243SeedShopTown()
        {
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            ER3Engine e = r3 != null ? r3.engine : null;
            if (e == null) yield break;
            e.free_mode = true;
            ER3Building f = e.fountain;
            if (f == null) foreach (ER3Building b in e.buildings) if (b != null && b.bid == "fountain") { f = b; break; }
            BuildingData roadData = r3.DataFor("road", false);
            if (f == null || roadData == null) yield break;
            int rw = roadData.width, rh = roadData.height;
            var roads = new List<RectInt>();
            int rx = -1, ry = -1;
            for (int y = 2; y < e.h - rh && rx < 0; y++)
                for (int x = 2; x < e.w - rw; x++)
                {
                    if (!FountainZone.IsAdjacentToPlaza(x, y)) continue;
                    if (!e.CanPlace("road", x, y, -1, 0)) continue;
                    rx = x; ry = y; break;
                }
            if (rx < 0) { Debug.LogWarning("[R1243Missing] no road cell near plaza"); yield break; }
            ER3Building rb = R61SpawnFreeRoad(e, rx, ry);
            if (rb != null) roads.Add(new RectInt(rx, ry, rw, rh));
            int[] dx = { 1, 0, -1, 0 }, dy = { 0, 1, 0, -1 };
            for (int step = 0; step < 6 && roads.Count > 0; step++)
            {
                RectInt last = roads[roads.Count - 1];
                bool placed = false;
                for (int d = 0; d < 4 && !placed; d++)
                {
                    int nx = last.x + dx[d] * rw;
                    int ny = last.y + dy[d] * rh;
                    if (!e.CanPlace("road", nx, ny, -1, 0)) continue;
                    if (R61SpawnFreeRoad(e, nx, ny) != null) { roads.Add(new RectInt(nx, ny, rw, rh)); placed = true; }
                }
                if (!placed) break;
            }
            string[] bids = { "cafe", "grocery", "flower_shop", "bakery", "courtyard_house", "harbor_hut", "stall" };
            foreach (string bid in bids)
            {
                BuildingData bd = r3.DataFor(bid, false);
                if (bd == null) continue;
                int bw = bd.width, bh = bd.height;
                for (int ri = 0; ri < roads.Count; ri++)
                {
                    RectInt rr = roads[ri];
                    bool done = false;
                    for (int y = rr.y - bh; y <= rr.yMax && !done; y++)
                        for (int x = rr.x - bw; x <= rr.xMax && !done; x++)
                        {
                            bool touch = (Mathf.Min(x + bw, rr.xMax) > Mathf.Max(x, rr.x) && (y + bh == rr.y || y == rr.yMax))
                                || (Mathf.Min(y + bh, rr.yMax) > Mathf.Max(y, rr.y) && (x + bw == rr.x || x == rr.xMax));
                            if (!touch || !e.CanPlace(bid, x, y, -1, 0)) continue;
                            ER3Building nb = e.Place(bid, x, y, free: true, quiet: true, active: true, rot: 0);
                            if (nb == null) continue;
                            e.EnsureComputed();
                            R61SpawnVisual(nb);
                            done = true;
                        }
                    if (done) break;
                }
            }
            e.EnsureComputed();
            R61SpawnFreeRoadsFinalize(e);
            r3.SyncAllVisuals();
            r3.SyncHud();
            yield return null;
            yield return null;
        }

        private ER3Building R61SpawnFreeRoad(ER3Engine e, int x, int y)
        {
            ER3Building rb = e.Place("road", x, y, free: true, quiet: true, active: true, rot: 0);
            if (rb == null) return null;
            e.EnsureComputed();
            R61SpawnVisual(rb);
            R57RoadStyle.RefreshAllRoads();
            return rb;
        }

        private void R61SpawnFreeRoadsFinalize(ER3Engine e)
        {
            if (e == null) return;
            e.EnsureComputed();
            R123PlazaConnectors.RefreshAll();
        }

        private IEnumerator R1243EnterFresh()
        {
            yield return WaitActive(30f);
            ui = R5MobileUI.Instance;
            if (cam == null) cam = Camera.main;
            UIManager umFade = UIManager.Instance;
            float tf = Time.unscaledTime;
            while (umFade != null && umFade.fadeScreen != null && umFade.fadeScreen.raycastTarget && Time.unscaledTime - tf < 4f) yield return null;
            yield return PrepareDay(1);
            ui = R5MobileUI.Instance;
            if (cam == null) cam = Camera.main;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            if (r3 != null && r3.engine != null) r3.engine.free_mode = true;
            yield return R1237SkipIntro(ui);
            yield return WaitReal(0.25f);
            ui = R5MobileUI.Instance;
            if (ui != null) ui.touch.InjectMode = true;
        }

        private IEnumerator R1243MissingF06()
        {
            yield return R1243EnterFresh();
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            ER3Engine e = r3 != null ? r3.engine : null;
            GameManager gm = GameManager.Instance;
            BuildingData road = R5Data.DataFor("road", false);
            Check("f06 road setup", ui != null && gm != null && e != null && road != null && gm.CurrentState == GameState.Normal, "");
            if (ui == null || gm == null || e == null || road == null) yield break;
            R6SetFunds(e, 400000); r3.SyncHud();
            R1241BuildSpeed(1);
            var rows = new List<string> { "case,step,roads,mode,phase,path,funds,toast" };
            var inv = CultureInfo.InvariantCulture;
            yield return R123StartCard("road");
            Vector2Int startC, endC, badEnd; List<Vector2Int> path;
            bool plan = R123FindRoadPlan(road, out startC, out endC, out path, out badEnd);
            Check("f06 road plan", plan && path.Count >= 2, plan ? (startC.x + "," + startC.y + "->" + endC.x + "," + endC.y + " n=" + path.Count) : "no plan");
            if (!plan) yield break;
            yield return R123PanToCell(startC.x, startC.y, road.width, road.height, () => ui.placement.RoadStartCell == startC && ui.placement.RoadPhase == R123RoadPhase.Start);
            yield return null; yield return new WaitForEndOfFrame();
            bool lock1 = R123ClickAction("confirm");
            yield return null; yield return null;
            Vector2 sp = R123RoadStartPx(startC, road.width, road.height);
            Vector2 ep = R123FootprintCenterPx(endC.x, endC.y, road.width, road.height);
            yield return R123InjectRoadDrag(sp, ep - sp, 78);
            yield return WaitReal(0.25f);
            int roads0 = CountRoads(); double f0 = e.funds;
            bool roadPreview = lock1 && ui.placement.RoadPhase == R123RoadPhase.End && ui.placement.RoadPathCount > 0;
            bool cancelClick = R123ClickAction("cancel");
            yield return WaitReal(0.35f);
            bool cancelOk = cancelClick && CountRoads() == roads0 && Math.Abs(e.funds - f0) < 1e-6 && ui.placement.CurrentMode == R5PlacementUi.Mode.None;
            rows.Add("cancel,after_cancel," + CountRoads() + "," + ui.placement.CurrentMode + "," + ui.placement.RoadPhase + "," + ui.placement.RoadPathCount + "," + e.funds.ToString("0.00", inv) + "," + CsvField(ui.LastToast ?? ""));
            Check("f06 road cancel leaves map and funds unchanged", roadPreview && cancelOk, "preview=" + roadPreview + " click=" + cancelClick + " mode=" + ui.placement.CurrentMode + " roads=" + CountRoads() + " fundsΔ=" + (e.funds - f0).ToString("0.###", inv));
            yield return ShotWin("f06_road_cancel.png");
            // double-click confirm
            yield return R123CleanupPlacement();
            yield return R123StartCard("road");
            yield return R123PanToCell(startC.x, startC.y, road.width, road.height, () => ui.placement.RoadStartCell == startC && ui.placement.RoadPhase == R123RoadPhase.Start);
            yield return null; yield return new WaitForEndOfFrame();
            R123ClickAction("confirm");
            yield return null; yield return null;
            yield return R123InjectRoadDrag(sp, ep - sp, 78);
            yield return WaitReal(0.25f);
            int steps = ui.placement.RoadPathCount;
            int roads1 = CountRoads(); double f1 = e.funds;
            Button cb = R1236Field(ui.placement, "confirmBtn") as Button;
            RectTransform crt = ui.placement.ConfirmRect;
            Rect cr = default(Rect);
            bool hasCr = ui.RectSafe(crt, out cr);
            Vector2 cp = hasCr ? ui.SafeToScreen(cr.center) : Vector2.zero;
            bool c1 = hasCr && ClickPx("f06-road-confirm-1", cp);
            bool c2 = ClickPx("f06-road-confirm-2", cp);
            yield return WaitReal(0.5f);
            int deltaRoads = CountRoads() - roads1;
            double cost = -1;
            if (e.buildings != null && deltaRoads > 0)
            {
                foreach (ER3Building b in e.buildings) if (b.is_road && b.paid > 0 && Mathf.Abs((float)(f1 - e.funds - b.paid)) < 0.05) cost = b.paid;
            }
            bool dblOk = c1 && deltaRoads == steps && ui.placement.CurrentMode == R5PlacementUi.Mode.None && (cost < 0 || Mathf.Abs((float)(f1 - e.funds) - (float)cost * steps) < 0.2);
            rows.Add("doubleclick,after_confirm," + CountRoads() + "," + ui.placement.CurrentMode + "," + ui.placement.RoadPhase + ",path=" + steps + "," + e.funds.ToString("0.00", inv) + "," + CsvField(ui.LastToast ?? ""));
            Check("f06 road double confirm places once charges once", dblOk && deltaRoads + roads1 > 0, "clicks=" + c1 + "/" + c2 + " placed=" + deltaRoads + " want=" + steps + " fundsΔ=" + (e.funds - f1).ToString("0.##", inv) + " mode=" + ui.placement.CurrentMode);
            yield return ShotWin("f06_road_double.png");
            // cross-day pending road start
            yield return R123CleanupPlacement();
            yield return R123StartCard("road");
            yield return R123PanToCell(startC.x, startC.y, road.width, road.height, () => ui.placement.RoadStartCell == startC && ui.placement.RoadPhase == R123RoadPhase.Start);
            yield return null; yield return new WaitForEndOfFrame();
            R123ClickAction("confirm");
            yield return null; yield return null;
            yield return R123InjectRoadDrag(sp, ep - sp, 78);
            yield return WaitReal(0.2f);
            int roads2 = CountRoads();
            bool crossPreview = ui.placement.CurrentMode == R5PlacementUi.Mode.Road && ui.placement.RoadPathCount > 0;
            yield return R1243ForceNextDay(gm);
            ui = R5MobileUI.Instance;
            yield return WaitReal(0.3f);
            bool crossOk = gm.CurrentState == GameState.Normal && ui != null && ui.placement.CurrentMode == R5PlacementUi.Mode.None && CountRoads() == roads2;
            rows.Add("crossday,after_day," + CountRoads() + "," + (ui != null ? ui.placement.CurrentMode.ToString() : "null") + "," + (ui != null ? ui.placement.RoadPhase.ToString() : "null") + ",day=" + gm.day + "," + e.funds.ToString("0.00", inv) + "," + CsvField(ui != null ? ui.LastToast ?? "" : ""));
            Check("f06 road cross-day clears pending preview no auto place", crossPreview && crossOk, "preview=" + crossPreview + " day=" + gm.day + " state=" + gm.CurrentState + " mode=" + (ui != null ? ui.placement.CurrentMode.ToString() : "null") + " roads=" + CountRoads() + " was=" + roads2);
            yield return ShotWin("f06_road_crossday.png");
            R1243WriteCsv("f06_road.csv", rows);
        }

        private IEnumerator R1243MissingF09()
        {
            yield return R1243EnterFresh();
            yield return R1243SeedShopTown();
            yield return WaitReal(0.3f);
            ui = R5MobileUI.Instance;
            if (cam == null) cam = Camera.main;
            if (ui != null) ui.touch.InjectMode = true;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            ER3Engine e = r3 != null ? r3.engine : null;
            Check("f09 ready", ui != null && e != null && e.manual, "");
            if (ui == null || e == null) yield break;
            e.EnsureComputed();
            ER3Building house = null;
            foreach (ER3Building b in e.buildings) if (b.d != null && b.d.cat == "residence" && b.state == 1 && b.accessible) { house = b; break; }
            Check("f09 residence found", house != null, "");
            if (house == null) yield break;
            R1241BuildSpeed(2);
            var rows = new List<string> { "step,pending_cycles,income_ready,pending_income,funds,pending_funds,why" };
            var inv = CultureInfo.InvariantCulture;
            house.pending_cycles = 0; house.pending_income = 0; house.income_ready = false;
            house.next_income_at = e.t + 1.6;
            yield return WaitFrames(2);
            double pf0 = e.PendingAmount("funds"); double f0 = e.funds;
            yield return R123TapBody(house.uid, 6f);
            yield return WaitReal(0.25f);
            bool reject = house.pending_cycles == 0 && !house.income_ready && Math.Abs((float)(e.PendingAmount("funds") - pf0)) < 1e-6 && Math.Abs((float)(e.funds - f0)) < 1e-6;
            rows.Add("below_floor," + house.pending_cycles + "," + (house.income_ready ? 1 : 0) + "," + house.pending_income.ToString("0.###", inv) + "," + e.funds.ToString("0.##", inv) + "," + e.PendingAmount("funds").ToString("0.##", inv) + "," + r123TapWhy);
            Check("f09 click below rent threshold rejected no drop", reject, "cycles=" + house.pending_cycles + " ready=" + house.income_ready + " pendingΔ=" + (e.PendingAmount("funds") - pf0).ToString("0.###", inv) + " why=" + r123TapWhy + " remain=" + (house.next_income_at - e.t).ToString("0.00", inv));
            yield return ShotWin("f09_below_floor.png");
            // two cycles accumulate via engine manual tick
            house.next_income_at = e.t + 0.05;
            for (int k = 0; k < 20; k++) e.Tick();
            e.EnsureComputed();
            yield return null;
            yield return null;
            bool ready2 = house.pending_cycles >= 2 && house.income_ready && house.pending_income > 0.01;
            rows.Add("two_cycles," + house.pending_cycles + "," + (house.income_ready ? 1 : 0) + "," + house.pending_income.ToString("0.###", inv) + "," + e.funds.ToString("0.##", inv) + "," + e.PendingAmount("funds").ToString("0.##", inv) + "");
            double pf1 = e.PendingAmount("funds");
            yield return R123TapBody(house.uid, 8f, true);
            yield return WaitReal(0.3f);
            bool collected = !house.income_ready && house.pending_cycles == 0 && Math.Abs((float)(e.PendingAmount("funds") - pf1)) > 0.01;
            rows.Add("collect," + house.pending_cycles + "," + (house.income_ready ? 1 : 0) + "," + house.pending_income.ToString("0.###", inv) + "," + e.funds.ToString("0.##", inv) + "," + e.PendingAmount("funds").ToString("0.##", inv) + "," + r123TapWhy);
            double pf2 = e.PendingAmount("funds");
            yield return R123TapBody(house.uid, 4f);
            yield return WaitReal(0.25f);
            if (ui.detail.IsOpen) { ui.detail.Close(); yield return WaitReal(0.2f); }
            bool repeatSafe = Math.Abs((float)(e.PendingAmount("funds") - pf2)) < 1e-6;
            rows.Add("repeat," + house.pending_cycles + "," + (house.income_ready ? 1 : 0) + "," + house.pending_income.ToString("0.###", inv) + "," + e.funds.ToString("0.##", inv) + "," + e.PendingAmount("funds").ToString("0.##", inv) + "," + r123TapWhy);
            Check("f09 ready after two cycles collect drop", ready2 && collected, "cycles=" + house.pending_cycles + " pendingΔ=" + (e.PendingAmount("funds") - pf1).ToString("0.###", inv) + " why=" + r123TapWhy);
            Check("f09 repeat click adds no new drops", repeatSafe, "pendingΔ=" + (e.PendingAmount("funds") - pf2).ToString("0.###", inv) + " why=" + r123TapWhy);
            R1243WriteCsv("f09_rent.csv", rows);
        }

        private IEnumerator R1243MissingF10()
        {
            yield return R1243EnterFresh();
            GameManager gm = GameManager.Instance;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            ER3Engine e = r3 != null ? r3.engine : null;
            Check("f10 ready", ui != null && gm != null && e != null && e.manual, "");
            if (ui == null || gm == null || e == null) yield break;
            yield return PrepareDay(2);
            yield return WaitReal(0.35f); ui = R5MobileUI.Instance; yield return R1237SkipIntro(ui);
            yield return R1243ForceNextDay(gm);
            r3 = EconomyR3Runtime.Instance; e = r3 != null ? r3.engine : null; ui = R5MobileUI.Instance;
            if (e == null || ui == null) { Check("f10 day transition", false, ""); yield break; }
            int dayNext = gm.day;
            e.EnsureComputed();
            double fundsDayStart = e.funds;
            // next-day action: build a real harbor hut through UI
            yield return R1241BuildPlace("harbor_hut");
            int placedUid = r1241BuildPlacedUid;
            yield return R123CleanupPlacement();
            bool acted = placedUid > 0 && e.buildings.Count > 0;
            double fundsAfterAction = e.funds;
            rowsTagF10 = "day=" + dayNext + " acted=" + acted + " fundsStart=" + fundsDayStart.ToString("0.##") + " fundsAfter=" + fundsAfterAction.ToString("0.##");
            // settings -> back -> cancel keeps -> confirm returns menu without mid-day save
            string savePath = SaveManager.GetSaveFilePath();
            string hashBefore = R1237Sha(savePath);
            bool existedBefore = File.Exists(savePath);
            ui.OpenSettings();
            yield return WaitReal(0.4f);
            GameObject root = GameObject.Find("SettingsOverlay");
            Check("f10 settings open", root != null && OverlayPanels.SettingsVisible, "");
            if (root == null) yield break;
            Button backBtn = R1237ButtonByText(root, "回到主菜单");
            Check("f10 back to menu button", backBtn != null);
            if (backBtn == null) yield break;
            backBtn.onClick.Invoke();
            yield return WaitReal(0.25f);
            string confirmTexts = R1237JoinTexts(root);
            Button cancelBtn = R1237ButtonByText(root, "取消");
            Button okBtn = R1237ButtonByText(root, "确认返回");
            Check("f10 confirm text and buttons", confirmTexts.Contains("您当天的经营将会回退。") && cancelBtn != null && okBtn != null, confirmTexts.Substring(0, Mathf.Min(140, confirmTexts.Length)));
            if (cancelBtn != null)
            {
                cancelBtn.onClick.Invoke();
                yield return WaitReal(0.25f);
                Check("f10 cancel keeps game and settings", OverlayPanels.SettingsVisible && gm.CurrentState == GameState.Normal && e.buildings.Count > 0,
                    "vis=" + OverlayPanels.SettingsVisible + " state=" + gm.CurrentState);
                backBtn = R1237ButtonByText(root, "回到主菜单");
                backBtn.onClick.Invoke();
                yield return WaitReal(0.25f);
            }
            okBtn = R1237ButtonByText(root, "确认返回");
            bool okClicked = okBtn != null;
            if (okBtn != null)
            {
                okBtn.onClick.Invoke();
                float tw = Time.unscaledTime;
                while (SceneManager.GetActiveScene().name != "MainMenu_Waterline" && Time.unscaledTime - tw < 12f) yield return null;
            }
            Check("f10 confirm returns main menu", okClicked && SceneManager.GetActiveScene().name == "MainMenu_Waterline", SceneManager.GetActiveScene().name);
            string hashAfter = R1237Sha(savePath);
            Check("f10 confirm writes no mid-day save", existedBefore == File.Exists(savePath) && hashBefore == hashAfter, "existed=" + existedBefore + "->" + File.Exists(savePath) + " hash=" + hashBefore + "->" + hashAfter);
            yield return F9Wait(() => SceneManager.GetActiveScene().name == "MainMenu_Waterline" && F9FindComp("WaterlineMenuController") != null, 15f);
            yield return WaitReal(1.0f);
            object mc = F9FindComp("WaterlineMenuController");
            bool contVis = mc != null && F9BoolProp(mc, "ContinueVisible");
            bool contClick = mc != null && BClickContinue(mc, "f10-continue");
            yield return F9Wait(() => SceneManager.GetActiveScene().name == "SampleScene" && GameManager.Instance != null && EconomyR3Runtime.Instance != null
                && EconomyR3Runtime.Instance.engine != null && GameManager.Instance.CurrentState == GameState.Normal, 30f);
            yield return WaitActive(15f);
            cam = Camera.main; ui = R5MobileUI.Instance;
            if (ui != null) { ui.touch.InjectMode = true; yield return R1237SkipIntro(ui); }
            yield return WaitReal(0.4f);
            GameManager gm2 = GameManager.Instance;
            EconomyR3Runtime r32 = EconomyR3Runtime.Instance;
            ER3Engine e2 = r32 != null ? r32.engine : null;
            bool contOk = contVis && contClick && gm2 != null && gm2.CurrentState == GameState.Normal && gm2.day == dayNext && e2 != null;
            double fundsRestored = e2 != null ? e2.funds : -1;
            float nearStart = e2 != null ? Mathf.Abs((float)(e2.funds - fundsDayStart)) : 999f;
            Check("f10 continue restores same-day checkpoint and can continue", contOk && nearStart < 50f && (Mathf.Abs((float)(fundsAfterAction - fundsDayStart)) < 1e-6 || Mathf.Abs((float)(e2.funds - fundsAfterAction)) > 0.01f),
                "day=" + (gm2 != null ? gm2.day : -1) + " want=" + dayNext + " state=" + (gm2 != null ? gm2.CurrentState.ToString() : "null") + " funds=" + fundsRestored.ToString("0.##", CultureInfo.InvariantCulture) + " start=" + fundsDayStart.ToString("0.##", CultureInfo.InvariantCulture) + " afterAction=" + fundsAfterAction.ToString("0.##", CultureInfo.InvariantCulture) + " " + rowsTagF10);
            // next-day action after continue
            ui = R5MobileUI.Instance;
            if (ui != null) ui.touch.InjectMode = true;
            yield return WaitReal(1.2f);
            yield return R123CleanupPlacement();
            yield return WaitReal(0.3f);
            yield return R1241BuildPlace("harbor_hut");
            string f10Again = r1241BuildPlaceDiag;
            yield return R123CleanupPlacement();
            Check("f10 after continue next-day action works", r1241BuildPlacedUid > 0, f10Again);
            yield return ShotWin("f10_continue_day.png");
            R1243WriteCsv("f10_day.csv", new List<string> { "field,value", "day," + dayNext, "funds_start," + fundsDayStart.ToString("0.##", CultureInfo.InvariantCulture), "funds_after_action," + fundsAfterAction.ToString("0.##", CultureInfo.InvariantCulture), "funds_continue," + fundsRestored.ToString("0.##", CultureInfo.InvariantCulture), "continue_ok," + contOk });
        }
        private string rowsTagF10 = "";

        private IEnumerator R1243MissingF11()
        {
            yield return R1243EnterFresh();
            Check("f11 ready", ui != null && ui.Active && ui.HudVisible, "");
            if (ui == null) yield break;
            ui.OpenSettings();
            yield return WaitReal(0.45f);
            GameObject root = GameObject.Find("SettingsOverlay");
            Check("f11 settings open", root != null && OverlayPanels.SettingsVisible, "");
            if (root == null) yield break;
            R1237VolumeRow[] rows = root.GetComponentsInChildren<R1237VolumeRow>(true);
            Check("f11 volume rows", rows.Length >= 1, "rows=" + rows.Length);
            if (rows.Length == 0) yield break;
            Array.Sort(rows, (a, b) => a.channel.CompareTo(b.channel));
            R1237VolumeRow row = rows[0];
            Transform trough = row.transform.Find("Trough");
            RectTransform trackRt = trough != null && trough.Find("Track") != null ? trough.Find("Track") as RectTransform : null;
            RectTransform hitRt = trough != null && trough.Find("Hit") != null ? trough.Find("Hit") as RectTransform : null;
            Image trackImg = trackRt != null ? trackRt.GetComponent<Image>() : null;
            Rect trS = default(Rect), hitS = default(Rect);
            bool hasTr = ui.RectSafe(trackRt, out trS), hasHit = ui.RectSafe(hitRt, out hitS);
            float u0 = 0, v0 = 0, u1 = 1, v1 = 1;
            bool hasUv = trackImg != null && trackImg.sprite != null && R123ConstructionVisual.OpaqueUvRect(trackImg.sprite, out u0, out v0, out u1, out v1);
            Rect opaqueS = trS;
            if (hasUv)
            {
                opaqueS = new Rect(trS.x + trS.width * u0, trS.y + trS.height * v0, trS.width * (u1 - u0), trS.height * (v1 - v0));
            }
            float marginL = hasHit && hasTr ? trS.xMin - hitS.xMin : -1f;
            float marginR = hasHit && hasTr ? hitS.xMax - trS.xMax : -1f;
            bool coversTrack = hasTr && hasHit && hitS.xMin <= trS.xMin + 0.5f && hitS.xMax >= trS.xMax - 0.5f && hitS.yMin <= trS.yMin + 0.5f && hitS.yMax >= trS.yMax - 0.5f;
            bool coversOpaque = hasHit && hitS.xMin <= opaqueS.xMin + 0.5f && hitS.xMax >= opaqueS.xMax - 0.5f && hitS.yMin <= opaqueS.yMin + 0.5f && hitS.yMax >= opaqueS.yMax - 0.5f;
            float alphaBorderPx = hasTr ? Mathf.Max(0f, opaqueS.xMin - trS.xMin) : -1f;
            var rws = new List<string> { "case,frac,ray_hit_hit,ray_hit_row,volume_after,margin_l,margin_r,opaque_alpha_border_px" };
            float KeepVol = AudioManager.GetChannelVolume(0);
            float[] fractions = { 0f, 0.06f, 0.5f, 0.94f, 1f };
            bool endsOk = true, marginOk = true;
            foreach (float frac in fractions)
            {
                Vector2 p = R1237TroughPoint(row, frac);
                PointerEventData pd = R1237Ped(p);
                var hits = new List<RaycastResult>();
                EventSystem.current.RaycastAll(pd, hits);
                bool hitHit = false, hitRow = false;
                foreach (RaycastResult h in hits)
                {
                    if (h.gameObject == null) continue;
                    if (h.gameObject.name == "Hit") hitHit = true;
                    if (h.gameObject.GetComponentInParent<R1237VolumeRow>() == row) hitRow = true;
                }
                row.OnPointerDown(R1237Ped(p));
                row.OnPointerUp(R1237Ped(p));
                yield return WaitReal(0.06f);
                float vol = AudioManager.GetChannelVolume(0);
                if ((frac <= 0.001f && vol > 0.04f) || (frac >= 0.999f && vol < 0.96f)) endsOk = false;
                rws.Add("visible," + frac.ToString("0.00", CultureInfo.InvariantCulture) + "," + (hitHit ? 1 : 0) + "," + (hitRow ? 1 : 0) + "," + vol.ToString("0.000", CultureInfo.InvariantCulture) + ","
                    + marginL.ToString("0.0", CultureInfo.InvariantCulture) + "," + marginR.ToString("0.0", CultureInfo.InvariantCulture) + "," + alphaBorderPx.ToString("0.0", CultureInfo.InvariantCulture));
            }
            // transparent outer hit margin points (between Hit edge and Track edge)
            if (hasHit && hasTr && marginL > 1f)
            {
                Vector2 m = ui.SafeToScreen(new Vector2(hitS.xMin + 2f, hitS.center.y));
                PointerEventData pd = R1237Ped(m);
                var hits = new List<RaycastResult>();
                EventSystem.current.RaycastAll(pd, hits);
                bool hitHit = false;
                foreach (RaycastResult h in hits) if (h.gameObject != null && h.gameObject.transform.IsChildOf(row.transform)) hitHit = true;
                row.OnPointerDown(R1237Ped(m)); row.OnPointerUp(R1237Ped(m));
                yield return WaitReal(0.2f);
                float vol = AudioManager.GetChannelVolume(0);
                rws.Add("outer_margin,-," + (hitHit ? 1 : 0) + ",0," + vol.ToString("0.000", CultureInfo.InvariantCulture) + "," + marginL.ToString("0.0", CultureInfo.InvariantCulture) + "," + marginR.ToString("0.0", CultureInfo.InvariantCulture) + "," + alphaBorderPx.ToString("0.0", CultureInfo.InvariantCulture));
                marginOk = hitHit && vol <= 0.06f;
            }
            // outside hit: no change
            Vector2 outP = hasHit ? ui.SafeToScreen(new Vector2(hitS.xMin - 12f, hitS.center.y)) : Vector2.zero;
            float beforeOut = AudioManager.GetChannelVolume(0);
            PointerEventData opd = R1237Ped(outP);
            var ohits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(opd, ohits);
            bool outRow = false;
            foreach (RaycastResult h in ohits) if (h.gameObject != null && h.gameObject.GetComponentInParent<R1237VolumeRow>() == row) outRow = true;
            rws.Add("outside,-,0," + (outRow ? 1 : 0) + "," + beforeOut.ToString("0.000", CultureInfo.InvariantCulture) + "," + marginL.ToString("0.0", CultureInfo.InvariantCulture) + "," + marginR.ToString("0.0", CultureInfo.InvariantCulture) + "," + alphaBorderPx.ToString("0.0", CultureInfo.InvariantCulture));
            // restore volume
            row.OnPointerDown(R1237Ped(R1237TroughPoint(row, KeepVol))); row.OnPointerUp(R1237Ped(R1237TroughPoint(row, KeepVol)));
            yield return WaitReal(0.1f);
            ui.HandleBack();
            yield return WaitReal(0.25f);
            Check("f11 hit area covers visible track and transparent alpha borders", hasTr && coversTrack && coversOpaque && endsOk && marginOk && !outRow,
                "coversTrack=" + coversTrack + " coversOpaque=" + coversOpaque + " ends=" + endsOk + " margin=" + marginOk + " outRow=" + outRow + " hit=" + hitS + " track=" + trS + " opaque=" + opaqueS + " uvOk=" + hasUv);
            R1243WriteCsv("f11_volume.csv", rws);
        }

        private IEnumerator R1243MissingF12()
        {
            yield return R1243EnterFresh();
            GameManager gm = GameManager.Instance;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            ER3Engine e = r3 != null ? r3.engine : null;
            Check("f12 ready", ui != null && gm != null && e != null && e.manual, "");
            if (ui == null || gm == null || e == null) yield break;
            e.free_mode = false;
            R6SetFunds(e, 400000); r3.SyncHud();
            R1241BuildSpeed(1);
            e.EnsureComputed();
            double xp0 = R1241BuildXpTotal(e); int lv0 = e.Level;
            var unlocked0 = new List<string>(e.UnlockedTypes());
            string summary0 = R1243ProgSig(e.ProgressionSummary());
            double wantDelta = e.Prog != null ? e.Prog.xp_build_complete : 5;
            int built = 0;
            double xpAfterFirst = xp0;
            string[] bids = { "harbor_hut", "stall" };
            for (int bi = 0; bi < bids.Length; bi++)
            {
                yield return R1241BuildPlace(bids[bi]);
                int uid = r1241BuildPlacedUid;
                yield return R123CleanupPlacement();
                ER3Building nb = null;
                if (uid > 0) e.by_uid.TryGetValue(uid, out nb);
                if (nb == null) continue;
                for (int k = 0; k < 20 && nb.state == 0; k++)
                {
                    yield return R123TapBody(nb.uid, 5f + bi);
                    yield return WaitReal(0.22f);
                }
                if (nb.state == 1 && nb.build_stage == nb.build_stages) built++;
                if (bi == 0) xpAfterFirst = R1241BuildXpTotal(e);
            }
            double xp1 = R1241BuildXpTotal(e);
            bool xpEach = Mathf.Abs((float)(xpAfterFirst - xp0 - wantDelta)) < 0.01f && Mathf.Abs((float)(xp1 - xp0 - 2.0 * wantDelta)) < 0.01f;
            Check("f12 real builds grant xp once each", built >= 2 && xpEach && e.Prog != null,
                "built=" + built + " xp=" + xp0.ToString("0.##", CultureInfo.InvariantCulture) + "->" + xpAfterFirst.ToString("0.##", CultureInfo.InvariantCulture) + "->" + xp1.ToString("0.##", CultureInfo.InvariantCulture)
                + " want=" + wantDelta.ToString("0.###", CultureInfo.InvariantCulture) + " summary=" + summary0);
            var unlockedBuilt = new List<string>(e.UnlockedTypes());
            string summaryBuilt = R1243ProgSig(e.ProgressionSummary());
            yield return R1243ForceNextDay(gm);
            yield return WaitReal(0.3f);
            gm = GameManager.Instance; r3 = EconomyR3Runtime.Instance; e = r3 != null ? r3.engine : null; ui = R5MobileUI.Instance;
            double xpSaved = e != null ? R1241BuildXpTotal(e) : -1;
            int lvSaved = e != null ? e.Level : -1;
            var unlockedAfter = e != null ? new List<string>(e.UnlockedTypes()) : new List<string>();
            string summaryAfter = e != null ? R1243ProgSig(e.ProgressionSummary()) : "";
            yield return R123SaveReload("f1243");
            yield return WaitReal(0.35f);
            GameManager gm2 = GameManager.Instance;
            EconomyR3Runtime r32 = EconomyR3Runtime.Instance;
            ER3Engine e2 = r32 != null ? r32.engine : null;
            Check("f12 reload ok", r123ReloadOk && gm2 != null && e2 != null, "ok=" + r123ReloadOk);
            if (e2 != null)
            {
                e2.EnsureComputed();
                var unlocked2 = new List<string>(e2.UnlockedTypes());
                double xp2 = R1241BuildXpTotal(e2);
                bool sameXp = Mathf.Abs((float)(xp2 - xpSaved)) < 0.01f;
                bool sameLv = e2.Level == lvSaved;
                bool sameUnlock = unlockedAfter.Count == unlocked2.Count;
                foreach (string u in unlockedAfter) if (!unlocked2.Contains(u)) sameUnlock = false;
                string summary2 = R1243ProgSig(e2.ProgressionSummary());
                Check("f12 reload no duplicate xp tasks unlocks stable", sameXp && sameLv && sameUnlock && summary2 == summaryAfter,
                    "xp=" + xp2.ToString("0.###", CultureInfo.InvariantCulture) + " was=" + xpSaved.ToString("0.###", CultureInfo.InvariantCulture) + " lv=" + e2.Level + "/" + lvSaved + " unlock=" + unlocked2.Count + "/" + unlockedAfter.Count + " tasks=" + summary2);
                R1243WriteCsv("f12_xp.csv", new List<string> { "step,xp,level,unlocked,tasks", "start," + xp0.ToString("0.##", CultureInfo.InvariantCulture) + "," + lv0 + "," + unlocked0.Count + "," + CsvField(summary0), "after_real_builds," + xp1.ToString("0.##", CultureInfo.InvariantCulture) + "," + e.Level + "," + unlockedBuilt.Count + "," + CsvField(summaryBuilt), "saved," + xpSaved.ToString("0.##", CultureInfo.InvariantCulture) + "," + lvSaved + "," + unlockedAfter.Count + "," + CsvField(summaryAfter), "after_reload," + xp2.ToString("0.##", CultureInfo.InvariantCulture) + "," + e2.Level + "," + unlocked2.Count + "," + CsvField(summary2) });
            }
            yield return ShotWin("f12_unlock_day.png");
        }


        private IEnumerator R1243MissingF15()
        {
            yield return R1243EnterFresh();
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            ER3Engine e = r3 != null ? r3.engine : null;
            if (ui == null || e == null) { Check("f15 ready", false); yield break; }
            yield return R1243SeedShopTown();
            yield return WaitReal(0.35f); ui = R5MobileUI.Instance; ui.touch.InjectMode = true;
            r3 = EconomyR3Runtime.Instance; e = r3 != null ? r3.engine : null;
            Check("f15 town ready", e != null && e.manual, "");
            if (e == null) yield break;
            e.EnsureComputed();
            r3.SyncHud();
            var shops = new List<ER3Building>();
            foreach (ER3Building b in e.buildings) if (b.d != null && b.d.cat == "commerce" && b.state == 1 && b.accessible) shops.Add(b);
            Check("f15 two accessible shops", shops.Count >= 2, "count=" + shops.Count);
            if (shops.Count < 2) yield break;
            ER3Building a = shops[0], b2 = shops[1];
            a.down_until = 0; b2.down_until = 0;
            var rows = new List<string> { "step,shop,shop_phase,lot_goods,pending_income,stock,pending_funds,why" };
            var inv = CultureInfo.InvariantCulture;
            if (R5TimeControl.SpeedIndex != 2) yield return R123SetSpeed(2);
            yield return R123TapBody(a.uid, 6f);
            yield return WaitReal(0.35f);
            bool aRestock = a.shop_phase == 1 && a.lot_goods > 0.01;
            rows.Add("restock," + a.bid + "," + a.shop_phase + "," + a.lot_goods.ToString("0.##", inv) + "," + a.pending_income.ToString("0.##", inv) + "," + e.stock.ToString("0.##", inv) + "," + e.PendingAmount("funds").ToString("0.##", inv) + "," + r123TapWhy);
            yield return WaitReal(0.9f);
            yield return R123TapBody(b2.uid, 6f);
            yield return WaitReal(0.35f);
            bool bRestock = b2.shop_phase == 1 && b2.lot_goods > 0.01 && Math.Abs((float)(a.open_at - b2.open_at)) > 0.2f;
            rows.Add("restock," + b2.bid + "," + b2.shop_phase + "," + b2.lot_goods.ToString("0.##", inv) + "," + b2.pending_income.ToString("0.##", inv) + "," + e.stock.ToString("0.##", inv) + "," + e.PendingAmount("funds").ToString("0.##", inv) + "," + r123TapWhy);
            Check("f15 two shops stagger restock independently", aRestock && bRestock, "a=" + aRestock + " b=" + bRestock + " openAt=" + (a.open_at - b2.open_at).ToString("0.00", inv));
            ER3Building first = null, second = null;
            for (int k = 0; k < 240 && !((a.shop_phase == 2) != (b2.shop_phase == 2)); k++)
            {
                e.Tick();
                e.EnsureComputed();
            }
            yield return null;
            first = a.shop_phase == 2 ? a : (b2.shop_phase == 2 ? b2 : null);
            second = first == a ? b2 : a;
            bool oneSold = first != null && second.shop_phase == 1 && second.lot_goods > 0.001;
            rows.Add("soldout," + (first != null ? first.bid : "none") + "," + (first != null ? first.shop_phase : -1) + "," + (first != null ? first.lot_goods.ToString("0.##", inv) : "0") + "," + (first != null ? first.pending_income.ToString("0.##", inv) : "0") + "," + e.stock.ToString("0.##", inv) + "," + e.PendingAmount("funds").ToString("0.##", inv) + "");
            Check("f15 sellout while other shop still selling", oneSold, "first=" + (first != null ? first.bid : "none") + " otherPhase=" + second.shop_phase + " otherLot=" + second.lot_goods.ToString("0.##", inv));
            if (first != null)
            {
                double pf0 = e.PendingAmount("funds");
                double amt = first.pending_income;
                yield return R123TapBody(first.uid, 6f);
                yield return WaitReal(0.3f);
                bool got = first.shop_phase == 0 && Mathf.Abs((float)(e.PendingAmount("funds") - pf0 - amt)) < 0.05f;
                rows.Add("collect," + first.bid + "," + first.shop_phase + ",0,0," + e.stock.ToString("0.##", inv) + "," + e.PendingAmount("funds").ToString("0.##", inv) + "," + r123TapWhy);
                for (int k = 0; k < 240 && second.shop_phase != 2; k++)
                {
                    e.Tick();
                    e.EnsureComputed();
                }
                yield return null;
                double pf1 = e.PendingAmount("funds");
                double amt2 = second.pending_income;
                yield return R123TapBody(second.uid, 6f);
                yield return WaitReal(0.3f);
                bool got2 = second.shop_phase == 0 && Mathf.Abs((float)(e.PendingAmount("funds") - pf1 - amt2)) < 0.05f;
                rows.Add("collect," + second.bid + "," + second.shop_phase + ",0,0," + e.stock.ToString("0.##", inv) + "," + e.PendingAmount("funds").ToString("0.##", inv) + "," + r123TapWhy);
                Check("f15 both shops collect soldout income once", got && got2, "first=" + got + " second=" + got2 + " amt1=" + amt.ToString("0.##", inv) + " amt2=" + amt2.ToString("0.##", inv));
                double pf2 = e.PendingAmount("funds");
                yield return R123TapBody(first.uid, 4f);
                yield return WaitReal(0.25f);
                if (ui.detail.IsOpen) { ui.detail.Close(); yield return WaitReal(0.2f); }
                Check("f15 repeat collect adds no double income", Mathf.Abs((float)(e.PendingAmount("funds") - pf2)) < 1e-6, "pendingΔ=" + (e.PendingAmount("funds") - pf2).ToString("0.###", inv));
            }
            R1243WriteCsv("f15_shops.csv", rows);
        }

        private IEnumerator R1243MissingF17()
        {
            yield return R1243EnterFresh();
            yield return StageTown();
            yield return WaitActive(20f);
            yield return PrepareDay(6);
            yield return WaitReal(0.5f);
            ui = R5MobileUI.Instance; if (cam == null) cam = Camera.main;
            if (ui != null) yield return R1237SkipIntro(ui);
            yield return WaitReal(1.2f);
            ui = R5MobileUI.Instance;
            GameObject island = GameObject.Find("island_draw_1");
            SpriteRenderer sr = island != null ? island.GetComponent<SpriteRenderer>() : null;
            string shaderName = sr != null && sr.sharedMaterial != null && sr.sharedMaterial.shader != null ? sr.sharedMaterial.shader.name : "none";
            bool oceanOk = sr != null && shaderName.Contains("IslandSea") && GameObject.Find("OceanBackdropR52") != null;
            Check("f17 ocean shader and backdrop", oceanOk, shaderName);
            if (ui == null || cam == null) yield break;
            // fixed camera near coastline: pan to map edge
            if (ui.CameraCtrl != null) ui.CameraCtrl.ExternalPanByWorld(new Vector3(8f, 5f, 0f));
            yield return WaitReal(0.4f);
            yield return R123SetSpeed(0);
            Check("f17 at 0x", R5TimeControl.SpeedIndex == 0 && R5TimeControl.Scale == 0f, "idx=" + R5TimeControl.SpeedIndex);
            Vector2 camA = ui.CameraCtrl != null ? ui.CameraCtrl.ExternalPosition : Vector2.zero;
            yield return R61CaptureRaw("f17_ocean_0x_t0.png", 960, 540);
            yield return WaitReal(3.0f);
            yield return R61CaptureRaw("f17_ocean_0x_t3.png", 960, 540);
            Texture2D a0 = R1241LoadPng(Path.Combine(outDir, "f17_ocean_0x_t0.png"));
            Texture2D a1 = R1241LoadPng(Path.Combine(outDir, "f17_ocean_0x_t3.png"));
            float diff0 = 0f;
            if (a0 != null && a1 != null && a0.width == a1.width && a0.height == a1.height)
            {
                Color32[] pa = a0.GetPixels32(), pb = a1.GetPixels32();
                int w = a0.width, h = a0.height;
                Rect band = new Rect(0, h * 0.62f, w, h * 0.38f);
                diff0 = R1241RegionDiff(pa, pb, w, h, band)[0];
            }
            Check("f17 fixed camera coastline at 0x remains animated", diff0 > 0.05f, "meanDiff=" + diff0.ToString("0.0000", CultureInfo.InvariantCulture));
            yield return R123SetSpeed(1);
            yield return WaitReal(0.5f);
            Vector2 camB = ui.CameraCtrl != null ? ui.CameraCtrl.ExternalPosition : Vector2.zero;
            yield return R61CaptureRaw("f17_ocean_1x_t0.png", 960, 540);
            yield return WaitReal(2.0f);
            yield return R61CaptureRaw("f17_ocean_1x_t2.png", 960, 540);
            Texture2D b0 = R1241LoadPng(Path.Combine(outDir, "f17_ocean_1x_t0.png"));
            Texture2D b1 = R1241LoadPng(Path.Combine(outDir, "f17_ocean_1x_t2.png"));
            float diff1 = 0f;
            if (b0 != null && b1 != null && b0.width == b1.width && b0.height == b1.height)
            {
                Rect band = new Rect(0, b0.height * 0.62f, b0.width, b0.height * 0.38f);
                diff1 = R1241RegionDiff(b0.GetPixels32(), b1.GetPixels32(), b0.width, b0.height, band)[0];
            }
            bool camFixed = Vector2.Distance(camA, camB) < 0.01f;
            Check("f17 fixed camera 1x coastline keeps animating independent of camera", diff1 > 0.05f && camFixed, "meanDiff=" + diff1.ToString("0.0000", CultureInfo.InvariantCulture) + " camMove=" + Vector2.Distance(camA, camB).ToString("0.0000", CultureInfo.InvariantCulture));
            if (ui.CameraCtrl != null) ui.CameraCtrl.ExternalPanByWorld(new Vector3(-8f, -5f, 0f));
            yield return WaitReal(0.4f);
            yield return R61CaptureRaw("f17_ocean_pan.png", 960, 540);
            R1243WriteCsv("f17_ocean.csv", new List<string> { "case,mean_diff,cam_x,cam_y,speed", "0x_fixed," + diff0.ToString("0.0000", CultureInfo.InvariantCulture) + "," + camA.x.ToString("0.000", CultureInfo.InvariantCulture) + "," + camA.y.ToString("0.000", CultureInfo.InvariantCulture) + ",0", "1x_fixed," + diff1.ToString("0.0000", CultureInfo.InvariantCulture) + "," + camB.x.ToString("0.000", CultureInfo.InvariantCulture) + "," + camB.y.ToString("0.000", CultureInfo.InvariantCulture) + ",1" });
        }

        private IEnumerator R1243MissingF20()
        {
            yield return R1243EnterFresh();
            Check("f20 kira ready", ui != null && ui.kira != null, "");
            if (ui == null || ui.kira == null) yield break;
            var bounds = ui.CollectLayoutBounds();
            Rect av = default(Rect); bool hasAv = false;
            foreach (var kv in bounds) if (kv.Key == "kira.avatar") { av = kv.Value; hasAv = true; break; }
            Vector2 avc;
            bool hasCenter = BoundsCenter("kira.avatar", out avc);
            int beforePanels = GameObject.FindObjectsOfType<CanvasGroup>().Length;
            bool clicked = hasCenter && ClickSafe("f20-kira-avatar", avc);
            yield return WaitReal(0.45f);
            bool noPanel = !ui.kira.PanelOpen && GameObject.Find("KiraPanel") == null;
            bool bubble = ui.kira.BubbleVisible && !string.IsNullOrEmpty(ui.kira.BubbleText);
            var bounds2 = ui.CollectLayoutBounds();
            Rect bb = default(Rect), av2 = default(Rect); bool hasB = false, hasA2 = false;
            foreach (var kv in bounds2)
            {
                if (kv.Key == "kira.bubble") { bb = kv.Value; hasB = true; }
                if (kv.Key == "kira.avatar") { av2 = kv.Value; hasA2 = true; }
            }
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            ER3Engine e = r3 != null ? r3.engine : null;
            float targetX = -1f, targetY = -1f;
            if (e != null && cam != null)
            {
                foreach (ER3Building b in e.buildings)
                {
                    if (b == null || b.is_road || b.state != 1) continue;
                    BuildingInstance inst = r3.InstanceForUid(b.uid);
                    if (inst == null) continue;
                    Vector3 sp = cam.WorldToScreenPoint(inst.transform.position + Vector3.up * 0.4f);
                    Vector2 safe;
                    if (ui.ScreenToSafe(sp, out safe)) { targetX = safe.x; targetY = safe.y; break; }
                }
            }
            bool rightOfAvatar = hasB && hasA2 && bb.xMin >= av2.xMax - 0.5f && !bb.Overlaps(av2);
            bool towardTarget = targetX < 0f || bb.xMin <= targetX + 2f;
            Check("f20 click Kira avatar no panel shows bubble beside avatar toward build", clicked && noPanel && bubble && rightOfAvatar && towardTarget,
                "click=" + clicked + " panel=" + ui.kira.PanelOpen + " bubble=" + (bubble ? ui.kira.BubbleText : "none") + " av=" + (hasAv ? av2.ToString() : "?") + " bubbleRect=" + (hasB ? bb.ToString() : "?") + " target=" + targetX.ToString("0") + "," + targetY.ToString("0"));
            yield return ShotWin("f20_kira_click.png");
            R1243WriteCsv("f20_kira.csv", new List<string> { "clicked,panel_open,bubble_visible,avatar_x,avatar_y,bubble_x,bubble_y,target_x,target_y", clicked + "," + (ui.kira.PanelOpen ? 1 : 0) + "," + (bubble ? 1 : 0) + "," + av2.x.ToString("0.0", CultureInfo.InvariantCulture) + "," + av2.y.ToString("0.0", CultureInfo.InvariantCulture) + "," + bb.x.ToString("0.0", CultureInfo.InvariantCulture) + "," + bb.y.ToString("0.0", CultureInfo.InvariantCulture) + "," + targetX.ToString("0.0", CultureInfo.InvariantCulture) + "," + targetY.ToString("0.0", CultureInfo.InvariantCulture) });
        }

        private IEnumerator R1243MissingF23()
        {
            yield return R1243EnterFresh();
            yield return PrepareDay(9);
            yield return WaitReal(0.35f);
            ui = R5MobileUI.Instance; if (cam == null) cam = Camera.main;
            if (ui != null) yield return R1237SkipIntro(ui);
            Check("f23 ready", ui != null && cam != null && ui.CameraCtrl != null, "");
            if (ui == null || cam == null || ui.CameraCtrl == null) yield break;
            yield return R123SetSpeed(0);
            yield return WaitReal(0.35f);
            CameraController cc = ui.CameraCtrl;
            CloudShadows cs = FindObjectOfType<CloudShadows>();
            Check("f23 clouds present", cs != null && cs.LayerCount >= 1 && cs.IsWorldAnchored, cs != null ? "layers=" + cs.LayerCount : "null");
            if (cs == null) yield break;
            var rows = new List<string> { "case,speed,cam_x,cam_y,ortho,cloud_world_x,cloud_world_y,cloud_off_x,cloud_off_y,cloud_scr_x,cloud_scr_y,land_scr_x,land_scr_y,tree_world_x,tree_world_y" };
            var inv = CultureInfo.InvariantCulture;
            GameManager gm = GameManager.Instance;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            ER3Engine e = r3 != null ? r3.engine : null;
            Vector3 landWorld = new Vector3(2.92f, 0.69f, 0f);
            if (e != null && e.fountain != null && r3.InstanceForUid(e.fountain.uid) != null) landWorld = r3.InstanceForUid(e.fountain.uid).transform.position;
            ER3Building treeB = null;
            BuildingInstance treeInst = null;
            SpriteRenderer treeSr = null;
            if (r3 != null && e != null)
            {
                string[] tids = { "r58_tree_round_2x2", "big_tree" };
                foreach (string tid in tids)
                {
                    BuildingData td = r3.DataFor(tid, false);
                    if (td == null) continue;
                    for (int y = 40; y <= 75 && treeB == null; y++)
                        for (int x = 20; x <= 60; x++)
                        {
                            if (!e.CanPlace(tid, x, y, -1, 0)) continue;
                            ER3Building tb = e.Place(tid, x, y, free: true, quiet: true, active: true, rot: 0);
                            if (tb != null) { treeB = tb; break; }
                        }
                    if (treeB != null) { e.EnsureComputed(); R61SpawnVisual(treeB); break; }
                }
                r3.SyncAllVisuals();
                yield return WaitFrames(2);
                treeInst = treeB != null ? r3.InstanceForUid(treeB.uid) : null;
                treeSr = treeInst != null ? treeInst.GetComponent<SpriteRenderer>() : null;
            }
            Check("f23 tree present with world visual", treeInst != null && treeSr != null && treeSr.enabled && treeSr.sprite != null,
                treeInst != null ? "bid=" + treeB.bid + " cell=" + treeB.x + "," + treeB.y + " sprite=" + (treeSr.sprite != null ? treeSr.sprite.name : "null") : "none");
            Vector3 treePos = treeInst != null ? treeInst.transform.position : Vector3.zero;
            Vector3 treeBounds0 = treeSr != null ? treeSr.bounds.center : Vector3.zero;
            Action<string> addRow = (label) =>
            {
                Vector3 wp = cs.LayerWorldPos(0); Vector2 off = cs.LayerOffset(0);
                Vector3 sl = cam.WorldToScreenPoint(wp), sd = cam.WorldToScreenPoint(landWorld);
                rows.Add(label + "," + R5TimeControl.SpeedIndex + "," + cc.ExternalPosition.x.ToString("0.000", inv) + "," + cc.ExternalPosition.y.ToString("0.000", inv) + "," + cc.ExternalOrthoSize.ToString("0.000", inv)
                    + "," + wp.x.ToString("0.000", inv) + "," + wp.y.ToString("0.000", inv) + "," + off.x.ToString("0.00000", inv) + "," + off.y.ToString("0.00000", inv)
                    + "," + sl.x.ToString("0.00", inv) + "," + sl.y.ToString("0.00", inv) + "," + sd.x.ToString("0.00", inv) + "," + sd.y.ToString("0.00", inv)
                    + "," + treePos.x.ToString("0.000", inv) + "," + treePos.y.ToString("0.000", inv));
            };
            addRow("t0_fixed");
            Vector3 cw0 = cs.LayerWorldPos(0); Vector2 co0 = cs.LayerOffset(0);
            double et0 = e != null ? e.t : 0;
            yield return R124ShotPng("f23_fixed_t0.png", 1280, 720);
            cc.ExternalPanByWorld(new Vector3(1.6f, 0.9f, 0f));
            yield return WaitFrames(3);
            Vector3 cw1 = cs.LayerWorldPos(0); Vector2 co1 = cs.LayerOffset(0);
            addRow("t0_pan");
            yield return R124ShotPng("f23_fixed_pan.png", 1280, 720);
            double et1 = e != null ? e.t : 0;
            Check("f23 fixed time pan keeps cloud shadow world anchored", Vector3.Distance(cw0, cw1) < 0.002f && Vector2.Distance(cc.ExternalPosition, new Vector2(0, 0)) >= 0f && Mathf.Abs((float)(et1 - et0)) < 1e-4f,
                "worldΔ=" + Vector3.Distance(cw0, cw1).ToString("0.0000", inv) + " simΔ=" + Math.Abs(et1 - et0).ToString("0.000000", inv));
            yield return R123SetSpeed(1);
            yield return WaitReal(0.25f);
            addRow("t1_start");
            Vector2 co2 = cs.LayerOffset(0);
            yield return WaitReal(2.2f);
            Vector2 co3 = cs.LayerOffset(0);
            addRow("t1_end");
            Vector3 cw3 = cs.LayerWorldPos(0);
            float offDelta = Vector2.Distance(co2, co3);
            bool cloudDrift = offDelta > 0.0015f && Vector3.Distance(cw1, cw3) < 0.002f;
            bool tInst = treeInst != null, tSr = treeSr != null;
            float dPos = tInst ? Vector3.Distance(treeInst.transform.position, treePos) : -1f;
            float dB = tSr ? Vector3.Distance(treeSr.bounds.center, treeBounds0) : -1f;
            bool treeOk = tInst && tSr && treeSr.sprite != null && treeInst.gameObject.activeInHierarchy && dPos < 0.002f && dB < 0.15f;
            Check("f23 release time clouds drift and tree shadow stays anchored", cloudDrift && treeOk,
                "cloudOffsetΔ=" + offDelta.ToString("0.0000", inv) + " anchorΔ=" + Vector3.Distance(cw1, cw3).ToString("0.0000", inv) + " tree=" + (tInst ? treeOk.ToString() : "missing")
                + " inst=" + tInst + " sr=" + tSr + " en=" + (tSr && treeSr.enabled) + " act=" + (tInst && treeInst.gameObject.activeInHierarchy)
                + " sp=" + (tSr && treeSr.sprite != null) + " dPos=" + dPos.ToString("0.0000", inv) + " sway=" + dB.ToString("0.0000", inv) + " treePos=" + treePos.ToString("0.00"));
            yield return R124ShotPng("f23_t1_end.png", 1280, 720);
            R1243WriteCsv("f23_shadows.csv", rows);
        }
    }
}
