using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using EconomyR3;
using UnityEngine;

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
                    // second tap inside debounce window must not advance again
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
                    rows.Add("advance_first," + uid + ",harbor_hut," + sb + "," + house.build_stage + "," + stBefore + "," + house.state + "," + (house.build_stage == sb + 1 && afterDouble == sb + 1) + "," + (hold ? 1 : 0) + "," + CsvField(visHold) + "," + CsvField(visAfter) + "," + (scaffoldBefore || scaffoldAfter) + ",doubleTapStages=" + afterDouble + " prevStage=" + prevStage);
                    Check("r1236 click advance stage " + sb + " via body with smoke hold", house.build_stage == sb + 1 && hold && prevStage == sb, "stage=" + sb + "->" + house.build_stage + " hold=" + hold + " prev=" + prevStage + " visHold=" + visHold + " visAfter=" + visAfter);
                    Check("r1236 click double tap advances once", afterDouble == sb + 1, "afterDouble=" + afterDouble + " expect=" + (sb + 1));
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
                double f0 = e.funds; double p0 = house.pending_income;
                yield return R123TapBody(uid, 8f, true);
                double gain = e.funds - f0;
                rows.Add("collect_house," + uid + ",harbor_hut,,,,,," + (Mathf.Abs((float)(gain - p0)) < 0.02f && !house.income_ready) + ",,,," + "gain=" + gain.ToString("0.###", inv) + " want=" + p0.ToString("0.###", inv) + " why=" + r123TapWhy);
                Check("r1236 click residence collect once", r123TapWhy == "body" && !house.income_ready && house.pending_income == 0 && Mathf.Abs((float)(gain - p0)) < 0.02f, "gain=" + gain.ToString("0.###") + " want=" + p0.ToString("0.###") + " ready=" + house.income_ready);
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
                while (stall.shop_phase == 1 && Time.unscaledTime - tw < 50f) yield return null;
                bool openDone = stall.shop_phase == 2;
                if (openDone)
                {
                    double pS = stall.pending_income; double f1 = e.funds;
                    yield return R123TapBody(sUid, 8f);
                    yield return WaitReal(0.25f);
                    double gainS = e.funds - f1;
                    bool collected = stall.shop_phase == 0 && Mathf.Abs((float)(gainS - pS)) < 0.05f;
                    rows.Add("collect_shop," + sUid + ",stall,,,,,,," + collected + ",,,," + "phase=2->" + stall.shop_phase + " gain=" + gainS.ToString("0.###", inv) + " want=" + pS.ToString("0.###", inv) + " why=" + r123TapWhy);
                    Check("r1236 click shop collect via body", r123TapWhy == "body" && collected, "phase=" + stall.shop_phase + " gain=" + gainS.ToString("0.###") + " want=" + pS.ToString("0.###"));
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
                    else if (gy < ui.Meta.H - sz * 0.5f - 10f * ui.Meta.u) gapsOk = false; // 顶部出屏时图标贴屏幕上沿
                }
                Check("r1236 icons " + tags[zi] + " zoom ortho=" + cc.ExternalOrthoSize.ToString("0.00", inv) + " rendered=" + n + " " + dbgS, n > 0 && noBuild && noDup && gapsOk, "ortho=" + cc.ExternalOrthoSize.ToString("0.00", inv) + " noBuild=" + noBuild + " noDup=" + noDup + " gapsOk=" + gapsOk);
                yield return ShotWin("icons_" + tags[zi] + ".png");
                yield return WaitReal(1.2f);
            }
            try { File.WriteAllText(Path.Combine(outDir, "status_icon_alignment.csv"), string.Join("\n", rows) + "\n", new UTF8Encoding(false)); } catch { }
        }
    }
}
