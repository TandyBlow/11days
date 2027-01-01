using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using EconomyR3;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MobileUIR5
{
    // R12.3.6: direct building clicks, construction smoke/stage checks, status icon anchor matrix.
    public partial class R5ScenarioRunner
    {
        private static bool R1236HasChild(BuildingInstance inst, string name)
        {
            if (inst == null) return false;
            for (int i = 0; i < inst.transform.childCount; i++)
                if (inst.transform.GetChild(i).name == name) return true;
            return false;
        }

        private static string R1236VisualSprite(BuildingInstance inst)
        {
            if (inst == null) return "";
            Transform t = inst.transform.Find("[R123Construction]");
            if (t == null) return "none";
            SpriteRenderer sr = t.GetComponent<SpriteRenderer>();
            return sr != null && sr.sprite != null ? sr.sprite.name : (t.gameObject.activeSelf ? "noSprite" : "inactive");
        }

        private IEnumerator RunR1236Click(bool manual)
        {
            Application.runInBackground = true;
            f9Report.Clear(); f9Shots.Clear(); f9StepLog.Clear(); f9DayLog.Clear(); f9TransLog.Clear();
            CultureInfo inv = CultureInfo.InvariantCulture;
            yield return DriveEntryFlow(false);
            yield return WaitActive(20f);
            if (cam == null) cam = Camera.main;
            ui.touch.InjectMode = true;
            GameManager gm = GameManager.Instance;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            ER3Engine e = r3 != null ? r3.engine : null;
            Check("r1236 click entry ready", gm != null && r3 != null && e != null && e.manual && !PrologueBridge.TutorialActive,
                "manual=" + (e != null && e.manual) + " tutorial=" + PrologueBridge.TutorialActive);
            if (gm == null || r3 == null || e == null) yield break;
            e.EnsureComputed();
            ui = R5MobileUI.Instance;
            ER3Building house = null, stall = null;
            foreach (ER3Building b in e.buildings)
            {
                if (b.bid == "harbor_hut" && house == null) house = b;
                if (b.bid == "stall" && stall == null) stall = b;
            }
            Check("r1236 click base buildings", house != null && stall != null, "house=" + (house != null ? house.uid : -1) + " stall=" + (stall != null ? stall.uid : -1));
            if (house == null || stall == null) yield break;
            var rows = new List<string> { "case,uid,bid,stage_before,stage_after,state_before,state_after,ok,smoke_hold,visual_hold,visual_after,scaffold,note" };
            var stageRows = new List<string> { "click,uid,stage_before,stage_after,state_after,smoke_hold,visual_hold,visual_after,tap_to_swap_ms" };

            // A0) 新建一座渔屋，构造阶段从 0 开始才有点击可测
            ER3Building tutHouse = house;
            {
                BuildingData hutData = R5Data.DataFor("harbor_hut", false);
                int hx = -1, hy = -1;
                bool found = hutData != null && R123FindCell(hutData, 0, false, out hx, out hy);
                Check("r1236 click fresh cell found", found);
                if (found)
                {
                    yield return R123StartCard("harbor_hut");
                    yield return R123PanToCell(hx, hy, hutData.width, hutData.height,
                        () => ui.bm.HasPreview && ui.bm.PreviewCell.x == hx && ui.bm.PreviewCell.y == hy);
                    bool okPos = ui.bm.PreviewCanBuild && ui.placement.ConfirmInteractable;
                    int nBefore = CountBuildings("harbor_hut");
                    bool clicked = R123ClickAction("confirm");
                    yield return WaitReal(0.45f);
                    bool placedNow = CountBuildings("harbor_hut") == nBefore + 1;
                    Check("r1236 click fresh house placed", okPos && clicked && placedNow, "cell=" + hx + "," + hy + " okPos=" + okPos + " clicked=" + clicked + " placed=" + placedNow + " toast=" + ui.LastToast);
                    yield return R123CleanupPlacement();
                }
                ER3Building fresh = null;
                foreach (ER3Building b in e.buildings) if (b.bid == "harbor_hut" && b.uid != tutHouse.uid) fresh = b;
                Check("r1236 click fresh house stage0", fresh != null && fresh.state == 0, fresh != null ? "uid=" + fresh.uid + " state=" + fresh.state + " stage=" + fresh.build_stage + "/" + fresh.build_stages : "none");
                if (fresh != null) house = fresh;
            }

            // A0b) 双击确认：同一确认点连点两次只扣一次款、只放置一座
            {
                BuildingData dd = R5Data.DataFor("harbor_hut", false);
                int hx2 = -1, hy2 = -1;
                bool dcell = dd != null && R123FindCell(dd, 0, false, out hx2, out hy2);
                yield return R123StartCard("harbor_hut");
                if (dcell)
                    yield return R123PanToCell(hx2, hy2, dd.width, dd.height,
                        () => ui.bm.HasPreview && ui.bm.PreviewCell == new Vector2Int(hx2, hy2));
                Vector2 dc = Vector2.zero;
                bool dPos = dcell && ui.bm.PreviewCanBuild && ui.placement.ConfirmInteractable && ui.placement.TryGetActionCenterSafe("confirm", out dc);
                int n0 = CountBuildings("harbor_hut");
                double f0 = e.funds;
                float t0 = Time.unscaledTime;
                bool d1 = dPos && ClickSafe("r1236-dbl-confirm-1", dc);
                bool d2 = dPos && ClickSafe("r1236-dbl-confirm-2", dc);
                yield return WaitReal(0.45f);
                int n1 = CountBuildings("harbor_hut");
                double f1 = e.funds;
                double cost = dd != null ? R5Data.UnitCost(dd) : 0.0;
                double tol = FundsTol(Time.unscaledTime - t0) + 0.05;
                bool placeOnce = n1 == n0 + 1;
                bool chargeOnce = Mathf.Abs((float)((f0 - f1) - cost)) <= (float)tol;
                rows.Add("place_double_confirm," + (n1 > n0 ? "new" : "-") + ",harbor_hut,,,,,," + (placeOnce && chargeOnce) + ",,,,," + "clicked=" + d1 + "/" + d2 + " countΔ=" + (n1 - n0) + " fundsΔ=" + (f1 - f0).ToString("0.###", inv) + " cost=" + cost.ToString("0.###", inv));
                Check("r1236 click double confirm places once and charges once", dPos && d1 && placeOnce && chargeOnce,
                    "clicked=" + d1 + "/" + d2 + " count=" + n0 + "->" + n1 + " fundsΔ=" + (f1 - f0).ToString("0.###", inv) + " cost=" + cost.ToString("0.###", inv) + " tol=" + tol.ToString("0.###", inv));
                yield return R123CleanupPlacement();
            }

            // A) construction: first click raw-timed to observe smoke hold + blocked second click
            int uid = house.uid;
            BuildingInstance inst = r3.InstanceForUid(uid);
            Check("r1236 click house instance", inst != null);
            if (inst == null) yield break;
            int guard = 0;
            while (house.state == 0 && guard++ < 12)
            {
                yield return R123WaitCond(() => e.t >= house.stage_until && house.state == 0, 6f);
                int sb = house.build_stage;
                int stBefore = house.state;
                if (guard == 1)
                {
                    Vector2 p;
                    bool got = R123BodyPointFor(inst, house, out p);
                    Check("r1236 click body point", got, "point=" + p);
                    if (!got) break;
                    ui.touch.InjectMode = true;
                    bool scaffoldBefore = R1236HasChild(inst, "Scaffold");
                    string visBefore = R1236VisualSprite(inst);
                    float t0 = Time.unscaledTime;
                    ui.touch.InjectDown(95, p);
                    yield return null;
                    ui.touch.InjectUp(95, p);
                    yield return null;
                    int afterFirst = house.build_stage;
                    bool hold = R1236ConstructionSmoke.TryHold(inst, out int prevStage);
                    string visHold = R1236VisualSprite(inst);
                    {
                        var srs = UnityEngine.Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None);
                        int pn = 0; string pd = "";
                        foreach (var srr in srs)
                        {
                            if (srr == null || srr.gameObject.name != "Puff") continue;
                            if (pn < 3) pd += " p" + pn + "@" + srr.transform.position.ToString("0.00") + " sc=" + srr.transform.localScale.x.ToString("0.000") + " a=" + srr.color.a.ToString("0.00") + " ord=" + srr.sortingOrder + " layer=" + srr.sortingLayerID + " vis=" + srr.isVisible + " sp=" + (srr.sprite != null) + " en=" + srr.enabled;
                            pn++;
                        }
                        SpriteRenderer msr = inst.GetComponent<SpriteRenderer>();
                        Debug.Log("[R1236SmokeDiag] n=" + pn + " main=" + (msr != null ? ("ord=" + msr.sortingOrder + " layer=" + msr.sortingLayerID + " en=" + msr.enabled) : "null") + " instPos=" + inst.transform.position.ToString("0.00") + " camOrtho=" + cam.orthographicSize.ToString("0.00") + pd);
                    }
                    // R12.4.1: 施工连点每下推进一段，不再被 0.35s 去抖吞掉
                    ui.touch.InjectDown(95, p);
                    yield return null;
                    ui.touch.InjectUp(95, p);
                    int afterDouble = house.build_stage;
                    yield return WaitReal(0.12f);
                    {
                        int vp = 0; string pa = "";
                        foreach (var srr in UnityEngine.Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None))
                        {
                            if (srr == null || srr.gameObject.name != "Puff" || !srr.enabled || !srr.isVisible || srr.color.a < 0.2f) continue;
                            vp++;
                            if (vp <= 3) pa += " a=" + srr.color.a.ToString("0.00") + "@" + srr.transform.position.ToString("0.00") + " sc=" + srr.transform.localScale.x.ToString("0.00");
                        }
                        Check("r1236 click smoke puffs visible", vp >= 4, "visible_puffs=" + vp + pa);
                    }
                    yield return ShotWin("click_smoke_" + sb + ".png");
                    yield return WaitReal(0.3f);
                    string visAfter = R1236VisualSprite(inst);
                    bool scaffoldAfter = R1236HasChild(inst, "Scaffold");
                    float swapMs = (Time.unscaledTime - t0) * 1000f;
                    bool generic = visAfter.StartsWith("generic_s");
                    stageRows.Add((sb + 1) + "," + uid + "," + sb + "," + house.build_stage + "," + house.state + "," + (hold ? 1 : 0) + "," + CsvField(visHold) + "," + CsvField(visAfter) + "," + swapMs.ToString("0", inv));
                    int wantDouble = Mathf.Min(house.build_stages, sb + 2);
                    rows.Add("advance_first," + uid + ",harbor_hut," + sb + "," + house.build_stage + "," + stBefore + "," + house.state + "," + (afterFirst == sb + 1 && afterDouble == wantDouble) + "," + (hold ? 1 : 0) + "," + CsvField(visHold) + "," + CsvField(visAfter) + "," + (scaffoldBefore || scaffoldAfter) + ",doubleTapStages=" + afterDouble + " prevStage=" + prevStage);
                    Check("r1236 click advance stage " + sb + " via body with smoke hold", afterFirst == sb + 1 && hold && prevStage == sb, "stage=" + sb + "->" + afterFirst + " hold=" + hold + " prev=" + prevStage + " visHold=" + visHold + " visAfter=" + visAfter);
                    Check("r1236 click double tap advances one stage per tap", afterDouble == wantDouble, "afterDouble=" + afterDouble + " expect=" + wantDouble + " stages=" + house.build_stages);
                    Check("r1236 click no scaffold/generic overlay", !scaffoldBefore && !scaffoldAfter && !generic && visAfter != "none", "scaffoldBefore=" + scaffoldBefore + " scaffoldAfter=" + scaffoldAfter + " visAfter=" + visAfter + " generic=" + generic);
                }
                else
                {
                    yield return R123TapBody(uid, 6f);
                    yield return WaitReal(0.3f);
                    string visAfter = R1236VisualSprite(inst);
                    stageRows.Add((sb + 1) + "," + uid + "," + sb + "," + house.build_stage + "," + house.state + ",,," + CsvField(visAfter) + ",");
                    rows.Add("advance," + uid + ",harbor_hut," + sb + "," + house.build_stage + "," + stBefore + "," + house.state + "," + (house.build_stage == sb + 1 || house.state == 1) + ",,,," + CsvField(visAfter) + "," + r123TapWhy);
                    Check("r1236 click advance stage " + sb + " body", r123TapWhy == "body" && (house.build_stage == sb + 1 || house.state == 1), "stage=" + sb + "->" + house.build_stage + " state=" + house.state + " why=" + r123TapWhy);
                }
                if (house.state == 0) yield return WaitReal(0.15f);
            }
            Check("r1236 click house construction complete", house.state == 1, "state=" + house.state + " stage=" + house.build_stage + "/" + house.build_stages);
            yield return ShotWin("click_house_built.png");

            // B) residence collect via body (double tap safe) — tutorial house is income-ready first
            house = tutHouse;
            uid = house.uid;
            float w0 = Time.unscaledTime;
            yield return R123WaitCond(() => house.income_ready, 30f);
            Check("r1236 click residence ready", house.income_ready && house.pending_income > 0.01, "ready=" + house.income_ready + " pending=" + house.pending_income.ToString("0.###") + " wait=" + (Time.unscaledTime - w0).ToString("0.0"));
            if (house.income_ready)
            {
                double f0 = e.funds; double p0 = house.pending_income; double pf0 = e.PendingAmount("funds");
                yield return R123TapBody(uid, 8f, true);
                yield return WaitReal(0.25f);
                bool noInstant = Mathf.Abs((float)(e.funds - f0)) < 1e-6f && Mathf.Abs((float)(e.PendingAmount("funds") - pf0 - p0)) < 0.02f;
                yield return R124ClaimAllDrops(8f);
                double gain = e.funds - f0;
                rows.Add("collect_house," + uid + ",harbor_hut,,,,,," + (noInstant && r124LastClaimOk && Mathf.Abs((float)(gain - p0)) < 0.05f && !house.income_ready) + ",,,," + "gain=" + gain.ToString("0.###", inv) + " want=" + p0.ToString("0.###", inv) + " why=" + r123TapWhy);
                Check("r1236 click residence collect once (drop then click)", r123TapWhy == "body" && !house.income_ready && house.pending_income == 0 && noInstant && r124LastClaimOk && gain > p0 - 0.05f,
                    "noInstant=" + noInstant + " gain=" + gain.ToString("0.###") + " want=" + p0.ToString("0.###") + " ready=" + house.income_ready + " note=" + r124ClaimNote);
                if (ui.detail.IsOpen) { ui.detail.Close(); yield return WaitReal(0.15f); }
            }

            // C) long press opens detail without action; pause blocks action
            {
                Vector2 p; int sUid = stall.uid; BuildingInstance sInst = r3.InstanceForUid(sUid);
                if (sInst != null && R123BodyPointFor(sInst, stall, out p))
                {
                    if (ui.detail.IsOpen) { ui.detail.Close(); yield return WaitReal(0.2f); }
                    int ph0 = stall.shop_phase; double pend0 = stall.pending_income;
                    ui.touch.InjectMode = false;
                    ui.touch.InjectDown(95, p);
                    yield return WaitReal(0.75f);
                    ui.touch.InjectUp(95, p);
                    ui.touch.InjectMode = true;
                    yield return WaitReal(0.25f);
                    bool lpDetail = ui.detail.IsOpen && ui.detail.Uid == sUid;
                    rows.Add("long_press," + sUid + ",stall,,,,,,,," + lpDetail + ",," + "phase=" + ph0 + "->" + stall.shop_phase);
                    Check("r1236 click long press opens detail", lpDetail && stall.shop_phase == ph0, "detail=" + lpDetail + " phase=" + ph0 + "->" + stall.shop_phase);
                    if (ui.detail.IsOpen) { ui.detail.Close(); yield return WaitReal(0.2f); }
                }
                else Check("r1236 click stall body point", false);
            }

            // D) map drag starting on building body must not trigger action
            {
                Vector2 p; int uidD = stall.uid; BuildingInstance dInst = r3.InstanceForUid(uidD);
                if (dInst != null && R123BodyPointFor(dInst, stall, out p))
                {
                    int ph0 = stall.shop_phase; double pend0 = stall.pending_income;
                    Vector2 cam0 = ui.CameraCtrl.ExternalPosition;
                    ui.touch.InjectMode = true;
                    ui.touch.InjectDown(95, p);
                    yield return null;
                    for (int i = 1; i <= 5; i++) { ui.touch.InjectMove(95, p + new Vector2(-24f * i, 10f * i)); yield return null; }
                    ui.touch.InjectUp(95, p + new Vector2(-120f, 50f));
                    yield return WaitReal(0.3f);
                    bool camMoved = Vector2.Distance(ui.CameraCtrl.ExternalPosition, cam0) > 0.01f;
                    bool unchanged = stall.shop_phase == ph0 && Mathf.Abs((float)(stall.pending_income - pend0)) < 0.001f;
                    rows.Add("map_drag_on_body," + uidD + ",stall,,,,,,,," + (unchanged && !ui.detail.IsOpen) + ",," + "camMoved=" + camMoved);
                    Check("r1236 click map drag no action", unchanged && camMoved, "unchanged=" + unchanged + " camMoved=" + camMoved + " phase=" + stall.shop_phase);
                    if (ui.detail.IsOpen) { ui.detail.Close(); yield return WaitReal(0.15f); }
                }
            }

            // E) shop restock + collect via body taps
            {
                int sUid = stall.uid; BuildingInstance sInst = r3.InstanceForUid(sUid);
                if (!e.by_uid.TryGetValue(sUid, out stall)) yield break;
                if (stall.shop_phase != 0) { yield return R123TapBody(sUid, 6f); yield return WaitReal(0.3f); }
                int ph0 = stall.shop_phase; double stock0 = e.stock;
                yield return R123TapBody(sUid, 8f);
                yield return WaitReal(0.25f);
                bool restocked = stall.shop_phase == 1 && e.stock < stock0 - 0.01;
                rows.Add("restock_shop," + sUid + ",stall,,,,,,," + restocked + ",,,," + "phase=" + ph0 + "->" + stall.shop_phase + " stock=" + stock0.ToString("0.##", inv) + "->" + e.stock.ToString("0.##", inv) + " why=" + r123TapWhy);
                Check("r1236 click shop restock via body", r123TapWhy == "body" && restocked, "phase=" + stall.shop_phase + " stock=" + stock0.ToString("0.##") + "->" + e.stock.ToString("0.##") + " toast=" + ui.LastToast);
                if (ui.detail.IsOpen) { ui.detail.Close(); yield return WaitReal(0.15f); }
                float tw = Time.unscaledTime;
                while (stall.shop_phase == 1 && Time.unscaledTime - tw < 200f) yield return null;
                // 首批售罄可能撞上跨日转场，等回到可操作状态再收取
                float ws = Time.unscaledTime;
                while (Time.unscaledTime - ws < 12f && (gm.CurrentState != GameState.Normal || ui.dayIntro.Visible || !ui.HudVisible)) yield return null;
                yield return WaitReal(0.15f);
                bool openDone = stall.shop_phase == 2;
                if (openDone)
                {
                    double pS = stall.pending_income; double f1 = e.funds; double pf1 = e.PendingAmount("funds");
                    yield return R123TapBody(sUid, 8f);
                    yield return WaitReal(0.25f);
                    bool noInstantS = Mathf.Abs((float)(e.funds - f1)) < 1e-6f && Mathf.Abs((float)(e.PendingAmount("funds") - pf1 - pS)) < 0.05f;
                    yield return R124ClaimAllDrops(8f);
                    double gainS = e.funds - f1;
                    bool collected = stall.shop_phase == 0 && noInstantS && r124LastClaimOk && Mathf.Abs((float)(gainS - pS)) < 0.05f;
                    rows.Add("collect_shop," + sUid + ",stall,,,,,,," + collected + ",,,," + "phase=2->" + stall.shop_phase + " gain=" + gainS.ToString("0.###", inv) + " want=" + pS.ToString("0.###", inv) + " why=" + r123TapWhy);
                    Check("r1236 click shop collect via body (drop then click)", r123TapWhy == "body" && collected, "phase=" + stall.shop_phase + " noInstant=" + noInstantS + " gain=" + gainS.ToString("0.###") + " want=" + pS.ToString("0.###") + " note=" + r124ClaimNote);
                    if (ui.detail.IsOpen) { ui.detail.Close(); yield return WaitReal(0.15f); }
                }
                else
                {
                    rows.Add("collect_shop," + sUid + ",stall,,,,,,False,,,,phase=" + stall.shop_phase + " (open not finished in 50s)");
                    Check("r1236 click shop open finished", false, "shop_phase=" + stall.shop_phase);
                }
            }

            // F) pause blocks direct action (opens detail instead)
            {
                int uidF = stall.uid;
                ui.Pause();
                yield return WaitReal(0.35f);
                if (ui.detail.IsOpen) { ui.detail.Close(); yield return WaitReal(0.15f); }
                int ph0 = stall.shop_phase; double pend0 = stall.pending_income;
                yield return R123TapBody(uidF, 5f);
                yield return WaitReal(0.2f);
                bool noAct = stall.shop_phase == ph0 && Mathf.Abs((float)(stall.pending_income - pend0)) < 0.001f;
                bool detailPaused = ui.detail.IsOpen && ui.detail.Uid == uidF;
                rows.Add("paused_tap," + uidF + ",stall,,,,,,," + noAct + ",,,," + "detail=" + detailPaused + " phase=" + ph0 + "->" + stall.shop_phase);
                Check("r1236 click paused tap no action", noAct && ui.PausedNow, "noAct=" + noAct + " detail=" + detailPaused + " paused=" + ui.PausedNow);
                if (ui.detail.IsOpen) ui.detail.Close();
                ui.Resume();
                yield return WaitReal(0.35f);
                Check("r1236 click resume", !ui.PausedNow, "paused=" + ui.PausedNow);
            }

            try
            {
                File.WriteAllText(Path.Combine(outDir, "building_click_matrix.csv"), string.Join("\n", rows) + "\n", new UTF8Encoding(false));
                File.WriteAllText(Path.Combine(outDir, "construction_stages.csv"), string.Join("\n", stageRows) + "\n", new UTF8Encoding(false));
            }
            catch (Exception ex) { Check("r1236 click csv written", false, ex.Message); }
            Debug.Log("[R1236Click] done rows=" + rows.Count + " stages=" + stageRows.Count);
        }

        private IEnumerator RunR1236Icons()
        {
            Application.runInBackground = true;
            f9Report.Clear(); f9Shots.Clear(); f9StepLog.Clear();
            CultureInfo inv = CultureInfo.InvariantCulture;
            yield return DriveEntryFlow(false);
            yield return WaitActive(20f);
            if (cam == null) cam = Camera.main;
            ui.touch.InjectMode = true;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            ER3Engine e = r3 != null ? r3.engine : null;
            Check("r1236 icons entry ready", r3 != null && e != null && e.manual && ui.statusOverlay != null, "");
            if (r3 == null || e == null || ui.statusOverlay == null) yield break;
            var rows = new List<string> { "zoom_tag,ortho,u,uid,bid,code,icon_safe_x,icon_safe_y,icon_w,icon_h,top_safe_y,gap_safe,dup_count,rendered" };
            CameraController cc = ui.CameraCtrl;
            ER3Building tutHouse = null;
            foreach (ER3Building b in e.buildings) if (b.bid == "harbor_hut") { tutHouse = b; break; }
            if (tutHouse != null) yield return R123WaitCond(() => tutHouse.income_ready, 25f);
            float z0 = cc.MinZoomSize;
            float[] zooms = { z0, Mathf.Min(cc.MaxZoomSize, z0 + 1.6f), Mathf.Min(cc.MaxZoomSize, 4.4f) };
            string[] tags = { "near", "mid", "far" };
            for (int zi = 0; zi < zooms.Length; zi++)
            {
                if (cc != null) cc.ExternalZoom(zooms[zi], null);
                float zt = Time.unscaledTime;
                while (cc.ExternalOrthoSize > 0.01f && Mathf.Abs(cc.ExternalOrthoSize - zooms[zi]) > 0.02f && Time.unscaledTime - zt < 4f) yield return null;
                yield return WaitReal(1.8f);
                yield return null; yield return null;
                R5StatusOverlay ov = ui.statusOverlay;
                int n = ov.RenderedCount;
                var pts = new List<Vector2>();
                var dbg = new List<string>();
                for (int i = 0; i < n; i++)
                {
                    int uid = ov.RenderedUids[i];
                    string code = ov.RenderedCodes[i];
                    RectTransform ert; Vector2 sc; string got;
                    bool has = ov.TryGetSlot(uid, out ert, out sc, out got);
                    Rect er = default(Rect);
                    bool rectOk = has && ui.RectSafe(ert, out er);
                    ER3Building b; e.by_uid.TryGetValue(uid, out b);
                    BuildingInstance inst = r3.InstanceForUid(uid);
                    float topSafe = 0f;
                    if (inst != null)
                    {
                        Bounds vb;
                        Vector3 tw = R123ConstructionVisual.VisibleTopWorld(inst, out vb);
                        Vector3 sp = cam.WorldToScreenPoint(tw);
                        Vector2 sl;
                        if (ui.ScreenToSafe(sp, out sl)) topSafe = sl.y;
                    }
                    float gx = rectOk ? er.center.x : -1f, gy = rectOk ? er.center.y : -1f;
                    int dup = 0;
                    for (int j = 0; j < pts.Count; j++) if ((pts[j] - new Vector2(gx, gy)).magnitude < 6f) dup++;
                    pts.Add(new Vector2(gx, gy));
                    float gap = rectOk ? gy - topSafe : -999f;
                    rows.Add(tags[zi] + "," + cc.ExternalOrthoSize.ToString("0.00", inv) + "," + ui.Meta.u.ToString("0.000", inv) + "," + uid + "," + (b != null ? b.bid : "?") + "," + (has ? got : "?") + ","
                        + gx.ToString("0.0", inv) + "," + gy.ToString("0.0", inv) + "," + (rectOk ? er.width.ToString("0.0", inv) : "") + "," + (rectOk ? er.height.ToString("0.0", inv) : "") + ","
                        + topSafe.ToString("0.0", inv) + "," + gap.ToString("0.0", inv) + "," + dup + "," + n);
                    dbg.Add(got + "@" + uid + " gap=" + gap.ToString("0") + " sz=" + (rectOk ? er.width.ToString("0") : "?"));
                }
                string dbgS = string.Join(" ", dbg.ToArray());
                bool noBuild = !ov.RenderedCodes.Contains("build");
                bool noDup = true;
                for (int i = 0; i < pts.Count && noDup; i++) for (int j = i + 1; j < pts.Count; j++) if ((pts[i] - pts[j]).magnitude < 6f) noDup = false;
                bool gapsOk = true;
                for (int i = 0; i < n; i++)
                {
                    string[] parts = rows[rows.Count - n + i].Split(',');
                    float gap = float.Parse(parts[11], CultureInfo.InvariantCulture);
                    float sz = float.Parse(parts[8], CultureInfo.InvariantCulture);
                    float topY = float.Parse(parts[10], CultureInfo.InvariantCulture);
                    float gy = float.Parse(parts[7], CultureInfo.InvariantCulture);
                    if (topY <= ui.Meta.H - 4f)
                    {
                        if (gap < sz * 0.5f - 10f || gap > sz * 1.6f + 26f) gapsOk = false;
                    }
                    else if (gy < topY - 1f) gapsOk = false; // 顶部出屏时图标跟随建筑顶端，不贴屏幕上沿
                }
                int anchorsOn = 0;
                foreach (ER3Building eb in e.buildings)
                {
                    try
                    {
                        object ents = e.StatusEntriesOf(eb.uid);
                        bool any = false;
                        IEnumerable en = ents as IEnumerable;
                        if (en != null) foreach (object o in en) { var dd = o as Dictionary<string, object>; if (dd != null && J.Str(dd, "code") != "build") any = true; }
                        if (!any) continue;
                        BuildingInstance ei = r3.InstanceForUid(eb.uid);
                        if (ei == null) continue;
                        Bounds vb2; Vector3 tw2 = R123ConstructionVisual.VisibleTopWorld(ei, out vb2);
                        Vector3 sp2 = cam.WorldToScreenPoint(tw2 + Vector3.up * 0.07f);
                        Vector2 sl2;
                        if (!ui.ScreenToSafe(sp2, out sl2)) continue;
                        if (sl2.x > 0f && sl2.x < ui.Meta.W && sl2.y > 0f && sl2.y < ui.Meta.H) anchorsOn++;
                    }
                    catch { }
                }
                bool renderedOk = zi < 2 || n > 0; // 近/中景允许锚点出屏不渲染，远景仍须有图标
                Check("r1236 icons " + tags[zi] + " zoom ortho=" + cc.ExternalOrthoSize.ToString("0.00", inv) + " rendered=" + n + " anchorsOn=" + anchorsOn + " " + dbgS, renderedOk && noBuild && noDup && gapsOk, "ortho=" + cc.ExternalOrthoSize.ToString("0.00", inv) + " noBuild=" + noBuild + " noDup=" + noDup + " gapsOk=" + gapsOk + " anchorsOn=" + anchorsOn);
                yield return ShotWin("icons_" + tags[zi] + ".png");
                yield return WaitReal(1.2f);
            }
            try { File.WriteAllText(Path.Combine(outDir, "status_icon_alignment.csv"), string.Join("\n", rows) + "\n", new UTF8Encoding(false)); } catch { }
        }

        private bool R1236PickRoadEnd(EconomyR3Runtime r3, ER3Engine e, BuildingData road, Vector2Int sc, out Vector2Int ec, out int n)
        {
            ec = sc; n = 0;
            int rw = road.width, rh = road.height;
            int[][] dirs = { new[] { 1, 0 }, new[] { -1, 0 }, new[] { 0, 1 }, new[] { 0, -1 } };
            var tmp = new List<Vector2Int>();
            for (int li = 0; li < 2; li++)
            {
                int steps = li == 0 ? 3 : 2;
                for (int di = 0; di < dirs.Length; di++)
                {
                    int ex = sc.x + dirs[di][0] * rw * (steps - 1), ey = sc.y + dirs[di][1] * rh * (steps - 1);
                    if (ex < 0 || ey < 0 || ex + rw > e.w || ey + rh > e.h) continue;
                    Vector2Int ee = new Vector2Int(ex, ey);
                    BuildManager.ComputeRoadPathStraight(sc, ee, rw, rh, tmp);
                    if (tmp.Count != steps) continue;
                    bool ok = true;
                    for (int i = 0; ok && i < tmp.Count; i++)
                    {
                        Vector2Int c = tmp[i];
                        if (c.x < 0 || c.y < 0 || c.x + rw > e.w || c.y + rh > e.h || !r3.CanPlaceBuilding(road, c.x, c.y)) { ok = false; break; }
                        Vector2 p = CellPx(c.x, c.y);
                        if (p.x < 100f || p.y < 160f || p.x > Screen.width - 100f || p.y > Screen.height - 200f) ok = false;
                    }
                    if (!ok) continue;
                    ec = ee; n = steps; return true;
                }
            }
            return false;
        }

        // 真实菜单“继续”进入城镇后演示放置拖拽与道路两阶段流程，供正常速度录像
        private IEnumerator RunR1236Play()
        {
            Application.runInBackground = true;
            f9Report.Clear(); f9Shots.Clear();
            yield return F9Wait(() => SceneManager.GetActiveScene().name == "MainMenu_Waterline" && F9FindComp("WaterlineMenuController") != null, 40f);
            object ctrl = F9FindComp("WaterlineMenuController");
            Check("r1236 play reaches menu", ctrl != null);
            if (ctrl == null) yield break;
            yield return WaitReal(2.4f);
            R123FrameRecorder.Mark("menu_ready");
            yield return WaitReal(1.0f);
            object b0 = F9CallRet(ctrl, "ButtonRef", 0);
            Button cb = b0 != null ? F9Prop(b0, "Button") as Button : null;
            bool contVisible = F9BoolProp(ctrl, "ContinueVisible");
            bool clicked = contVisible && cb != null && F9ClickButton(cb, "play-continue");
            if (!clicked) F9Call(ctrl, "ClickButton", 0);
            Check("r1236 play continue clicked cont=" + contVisible + " px=" + clicked, contVisible);
            yield return F9Wait(() => SceneManager.GetActiveScene().name == "SampleScene", 45f);
            yield return WaitActive(20f);
            ui = R5MobileUI.Instance;
            GameManager gm = GameManager.Instance;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            ER3Engine e = r3 != null ? r3.engine : null;
            yield return F9Wait(() => gm != null && e != null && ui != null && ui.Active && !PrologueBridge.TutorialActive && gm.CurrentState == GameState.Normal, 30f);
            yield return WaitReal(2.0f);
            if (cam == null) cam = Camera.main;
            if (ui.dayIntro != null && ui.dayIntro.Visible) ui.dayIntro.HideImmediate();
            yield return WaitReal(0.8f);
            R123FrameRecorder.Mark("town_ready");
            Check("r1236 play town ready", gm != null && e != null && ui != null && ui.Active && !PrologueBridge.TutorialActive, "state=" + (gm != null ? gm.CurrentState.ToString() : "null"));
            if (gm == null || e == null || ui == null) yield break;
            ui.touch.InjectMode = true;
            CameraController cc = ui.CameraCtrl;

            // 1) 建筑卡片 → 居中预览 → 拖地图预览保持居中吸附 → 确认放置
            yield return R123StartCard("stall");
            yield return WaitReal(1.4f);
            R123FrameRecorder.Mark("place_card");
            Check("r1236 play place mode", ui.placement.CurrentMode == R5PlacementUi.Mode.Place && ui.bm.HasPreview, "mode=" + ui.placement.CurrentMode);
            Vector2 center = R123ViewportCenterPx();
            yield return R123InjectDrag(center, new Vector2(-150f, 64f), 77);
            yield return WaitReal(1.0f);
            Check("r1236 play drag keeps centered snap", ui.bm.HasPreview && ui.bm.PreviewCell == R123CenterCell(), "cell=" + ui.bm.PreviewCell.x + "," + ui.bm.PreviewCell.y);
            R123FrameRecorder.Mark("place_drag");
            yield return WaitReal(0.8f);
            if (!(ui.bm.PreviewCanBuild && ui.placement.ConfirmInteractable))
            {
                BuildingData sd = R5Data.DataFor("stall", false);
                int tx, ty;
                if (sd != null && R123FindCell(sd, 0, false, out tx, out ty))
                    yield return R123PanToCell(tx, ty, sd.width, sd.height,
                        () => ui.bm.HasPreview && ui.bm.PreviewCell.x == tx && ui.bm.PreviewCell.y == ty);
                yield return WaitReal(0.8f);
            }
            Check("r1236 play place valid", ui.bm.PreviewCanBuild && ui.placement.ConfirmInteractable, "reason=" + ui.bm.PreviewDenyReason);
            int n0 = CountBuildings("stall");
            bool conf = R123ClickAction("confirm");
            yield return WaitReal(1.6f);
            Check("r1236 play place confirm", conf && CountBuildings("stall") == n0 + 1, "conf=" + conf + " n=" + CountBuildings("stall"));
            R123FrameRecorder.Mark("place_done");
            yield return R123CleanupPlacement();
            yield return WaitReal(1.0f);

            // 2) 道路：居中起点 → 勾锁定 → 起点拖出直线 → 终点叉取消整次
            BuildingData road = R5Data.DataFor("road", false);
            Check("r1236 play road data", road != null);
            if (road == null) yield break;
            yield return R123StartCard("road");
            Vector2Int startC, endC, badEnd; List<Vector2Int> path;
            bool roadPlan = R123FindRoadPlan(road, out startC, out endC, out path, out badEnd);
            Check("r1236 play road plan", roadPlan && path.Count >= 2, "start=" + startC.x + "," + startC.y + " end=" + endC.x + "," + endC.y + " n=" + path.Count);
            if (roadPlan)
                yield return R123PanToCell(startC.x, startC.y, road.width, road.height,
                    () => ui.placement.RoadStartCell == startC && ui.placement.RoadPhase == R123RoadPhase.Start, 8f);
            yield return WaitReal(1.2f);
            Check("r1236 play road start", ui.placement.CurrentMode == R5PlacementUi.Mode.Road && ui.placement.RoadPhase == R123RoadPhase.Start && ui.placement.ConfirmInteractable, "phase=" + ui.placement.RoadPhase + " confirm=" + ui.placement.ConfirmInteractable + " cell=" + ui.placement.RoadStartCell.x + "," + ui.placement.RoadStartCell.y);
            R123FrameRecorder.Mark("road_start");
            yield return WaitReal(1.0f);
            R123ClickAction("confirm");
            yield return WaitReal(1.4f);
            R123FrameRecorder.Mark("road_locked");
            Check("r1236 play road locked", ui.placement.RoadPhase == R123RoadPhase.End && ui.placement.RoadHasStart && !ui.placement.MapDragPansCamera, "phase=" + ui.placement.RoadPhase);
            if (roadPlan)
            {
                int steps = path.Count;
                Vector2 sp = R123FootprintCenterPx(startC.x, startC.y, road.width, road.height);
                Vector2 ep = R123FootprintCenterPx(endC.x, endC.y, road.width, road.height);
                ui.touch.InjectMode = true;
                ui.touch.InjectDown(79, sp);
                yield return null;
                for (int i = 1; i <= 10; i++) { ui.touch.InjectMove(79, Vector2.Lerp(sp, ep, i / 10f)); yield return null; }
                R123FrameRecorder.Mark("road_dragging");
                yield return WaitReal(0.7f);
                ui.touch.InjectUp(79, ep);
                yield return WaitReal(1.4f);
                Check("r1236 play road end", ui.placement.RoadPhase == R123RoadPhase.End && ui.placement.RoadPathCount == steps && ui.placement.ConfirmInteractable, "phase=" + ui.placement.RoadPhase + " n=" + ui.placement.RoadPathCount + " want=" + steps + " confirm=" + ui.placement.ConfirmInteractable);
                R123FrameRecorder.Mark("road_end");
                yield return WaitReal(1.8f);
                int rBefore = CountRoads();
                R123ClickAction("cancel");
                yield return WaitReal(1.4f);
                Check("r1236 play road cancel exits", ui.placement.CurrentMode == R5PlacementUi.Mode.None && CountRoads() == rBefore, "mode=" + ui.placement.CurrentMode);
                R123FrameRecorder.Mark("road_cancel");
                yield return WaitReal(1.0f);
            }
            else yield return R123CleanupPlacement();

            // 3) 再铺一条：终点勾一次生成整条道路
            yield return R123StartCard("road");
            Vector2Int startC2, endC2, badEnd2; List<Vector2Int> path2;
            bool roadPlan2 = R123FindRoadPlan(road, out startC2, out endC2, out path2, out badEnd2);
            Check("r1236 play road2 plan", roadPlan2 && path2.Count >= 2, "start=" + startC2.x + "," + startC2.y + " end=" + endC2.x + "," + endC2.y);
            if (roadPlan2)
                yield return R123PanToCell(startC2.x, startC2.y, road.width, road.height,
                    () => ui.placement.RoadStartCell == startC2 && ui.placement.RoadPhase == R123RoadPhase.Start, 8f);
            yield return WaitReal(0.9f);
            R123ClickAction("confirm");
            yield return WaitReal(1.2f);
            if (roadPlan2)
            {
                int steps2 = path2.Count;
                Vector2 sp = R123FootprintCenterPx(startC2.x, startC2.y, road.width, road.height);
                Vector2 ep = R123FootprintCenterPx(endC2.x, endC2.y, road.width, road.height);
                ui.touch.InjectMode = true;
                ui.touch.InjectDown(80, sp);
                yield return null;
                for (int i = 1; i <= 10; i++) { ui.touch.InjectMove(80, Vector2.Lerp(sp, ep, i / 10f)); yield return null; }
                yield return WaitReal(0.6f);
                ui.touch.InjectUp(80, ep);
                yield return WaitReal(1.4f);
                R123FrameRecorder.Mark("road2_end");
                yield return WaitReal(1.0f);
                Check("r1236 play road2 end", ui.placement.RoadPhase == R123RoadPhase.End && ui.placement.RoadPathCount == steps2 && ui.placement.ConfirmInteractable, "phase=" + ui.placement.RoadPhase + " n=" + ui.placement.RoadPathCount + " want=" + steps2);
                int rBefore = CountRoads(); double fBefore = R5Data.Funds();
                R123ClickAction("confirm");
                yield return WaitReal(1.6f);
                Check("r1236 play road confirm places all", CountRoads() == rBefore + steps2 && ui.placement.CurrentMode == R5PlacementUi.Mode.None, "roads=" + (CountRoads() - rBefore) + " want=" + steps2 + " mode=" + ui.placement.CurrentMode + " fundsΔ=" + (R5Data.Funds() - fBefore).ToString("0.##"));
                R123FrameRecorder.Mark("road2_done");
                yield return WaitReal(1.4f);
            }
            else yield return R123CleanupPlacement();
            Debug.Log("[R1236Play] done");
        }
    }
}
