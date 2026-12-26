using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using EconomyR3;
using UnityEngine;

namespace MobileUIR5
{
    // R12.1.1 player scenario: plan entry, freeze, swap, multi batch drag, undo, conflict rollback, cancel, confirm, reload check.
    public partial class R5ScenarioRunner
    {
        private Vector2 PlanBuildingScreen(ER3Building b)
        {
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            BuildingInstance inst = r3 != null ? r3.InstanceForUid(b.uid) : null;
            GridSystem grid = ui.Grid;
            if (inst != null && grid != null)
            {
                Vector3 p0 = grid.GetWorldPosition(b.x, b.y);
                Vector3 ex = grid.GetWorldPosition(b.x + 1, b.y) - p0;
                Vector3 ey = grid.GetWorldPosition(b.x, b.y + 1) - p0;
                for (int yy = b.h - 1; yy >= 0; yy--)
                    for (int xx = 0; xx < b.w; xx++)
                        for (int k = 0; k < 3; k++)
                        {
                            float fy = yy + (k == 0 ? 0.5f : k == 1 ? 0.3f : 0.7f);
                            float fx = xx + 0.5f;
                            Vector3 sp = cam.WorldToScreenPoint(p0 + ex * fx + ey * fy);
                            Vector2 v = new Vector2(sp.x, sp.y);
                            if (!ui.touch.IsOverUi(v) && ui.bm.PickBuildingAtScreen(v) == inst) return v;
                        }
                SpriteRenderer sr = inst.GetComponent<SpriteRenderer>();
                if (sr != null) return cam.WorldToScreenPoint(sr.bounds.center);
                return cam.WorldToScreenPoint(inst.transform.position);
            }
            return CellPx(b.x + b.w / 2, b.y + b.h / 2);
        }

        private bool PlanPointerCell(Vector2 sp, out Vector2Int cell)
        {
            cell = Vector2Int.zero;
            GridSystem grid = ui.Grid;
            if (grid == null || !GroundPicker.TryScreenToGround(cam, sp, out Vector3 ground)) return false;
            grid.GetXY(ground, out int x, out int y);
            cell = new Vector2Int(x, y);
            return true;
        }

        private void PlanTapBuilding(ER3Building b, int pid)
        {
            Vector2 sp = PlanBuildingScreen(b);
            ui.touch.InjectDown(pid, sp);
            ui.touch.InjectUp(pid, sp);
        }

        private IEnumerator PlanDragBy(ER3Building b, int dx, int dy, int pid)
        {
            Vector2 start = PlanBuildingScreen(b);
            Vector2Int c0;
            if (!PlanPointerCell(start, out c0)) { Check("plan drag ground", false); yield break; }
            Vector2 end = CellPx(c0.x + dx, c0.y + dy);
            ui.touch.InjectDown(pid, start);
            yield return null;
            for (int i = 1; i <= 4; i++) { ui.touch.InjectMove(pid, Vector2.Lerp(start, end, i / 4f)); yield return null; }
            yield return null;
            ui.touch.InjectUp(pid, end);
            yield return WaitReal(0.25f);
        }

        private bool PlanAdjacentRoad(int x, int y, int w, int h)
        {
            ER3Engine e = R5Data.Engine;
            if (e == null) return false;
            for (int yy = y; yy < y + h; yy++)
                if (e.RoadRootAt(x - 1, yy) || e.RoadRootAt(x + w, yy)) return true;
            for (int xx = x; xx < x + w; xx++)
                if (e.RoadRootAt(xx, y - 1) || e.RoadRootAt(xx, y + h)) return true;
            return false;
        }

        private bool PlanFindSetup(out int sx, out int sy)
        {
            sx = sy = -1;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            BuildingData data = r3 != null ? r3.DataFor("stall", false) : null;
            if (data == null) return false;
            for (int pass = 0; pass < 2; pass++)
                for (int y = 12; y <= 112; y++)
                    for (int x = 10; x <= 84; x++)
                    {
                        bool ok = true;
                        for (int i = 0; i < 3 && ok; i++)
                        {
                            if (!r3.CanPlaceBuilding(data, x + i * 2, y)) ok = false;
                            if (!r3.CanPlaceBuilding(data, x + i * 2, y + 6)) ok = false;
                        }
                        if (!ok) continue;
                        if (pass == 0 && (!PlanAdjacentRoad(x, y, 2, 2) || !PlanAdjacentRoad(x + 4, y, 2, 2))) continue;
                        sx = x; sy = y;
                        return true;
                    }
            return false;
        }

        private static string PlanInv(double v) => v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);

        private IEnumerator RunR1211Plan()
        {
            Application.runInBackground = true;
            FlashbackR6.FlashbackR6Player.BackgroundPauseEnabled = false;
            yield return T7ContinueFromMenu();
            yield return WaitActive(30f);
            if (cam == null) cam = Camera.main;
            GameManager gm = GameManager.Instance;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            Check("r1211 runtime", gm != null && r3 != null && r3.engine != null && ui != null);
            if (gm == null || r3 == null || r3.engine == null || ui == null) yield break;
            for (int i = 0; i < 20 && ui.dayIntro.Visible; i++) { ui.dayIntro.Skip(); yield return null; }
            yield return WaitReal(0.4f);
            Time.timeScale = 1f;
            ui.touch.InjectMode = true;

            if (r3.engine.day < 6 || r3.engine.buildings.Count < 20)
            {
                yield return StageTown();
                yield return WaitActive();
                for (int i = 0; i < 20 && ui.dayIntro.Visible; i++) { ui.dayIntro.Skip(); yield return null; }
                yield return WaitReal(0.4f);
            }
            if (r3.engine.funds < 600) { r3.engine.funds = 5200; r3.SyncHud(); }
            yield return BeginRt(Screen.width, Screen.height);

            // setup three stalls in a row with a free target row 6 cells above
            int sx, sy;
            bool found = PlanFindSetup(out sx, out sy);
            Check("plan setup cells found " + sx + "," + sy, found);
            if (!found) { ui.touch.InjectMode = false; yield return EndRt(); yield break; }
            int u1 = TrySpawn("stall", sx, sy);
            int u2 = TrySpawn("stall", sx + 2, sy);
            int u3 = TrySpawn("stall", sx + 4, sy);
            ER3Building b1, b2, b3;
            r3.engine.EnsureComputed();
            bool ok1 = r3.engine.by_uid.TryGetValue(u1, out b1);
            bool ok2 = r3.engine.by_uid.TryGetValue(u2, out b2);
            bool ok3 = r3.engine.by_uid.TryGetValue(u3, out b3);
            Check("plan setup stalls spawned", ok1 && ok2 && ok3);
            if (!ok1 || !ok2 || !ok3) { ui.touch.InjectMode = false; yield return EndRt(); yield break; }
            r3.SyncHud(); r3.SyncAllVisuals();
            T7ApplyCamera(sx + 3f, sy + 3f, 4.6f);
            yield return WaitReal(0.35f);
            Vector2 s1 = PlanBuildingScreen(b1), s2 = PlanBuildingScreen(b2), s3 = PlanBuildingScreen(b3);
            Debug.Log("[R1211Plan] setup sx=" + sx + " sy=" + sy + " uids=" + u1 + "," + u2 + "," + u3 + " screen=" + s1.ToString("0") + " " + s2.ToString("0") + " " + s3.ToString("0"));
            Check("setup buildings not under UI", !ui.touch.IsOverUi(s1) && !ui.touch.IsOverUi(s2) && !ui.touch.IsOverUi(s3));

            // 1) entry + freeze
            Vector2 entryC;
            Check("plan entry bounds", ui.planUi.TryGetButtonCenterSafe("entry", out entryC) || BoundsCenter("plan.entry", out entryC));
            yield return Grab("r1211_surface_entry.png");
            ClickSafe("plan-entry", entryC);
            yield return WaitReal(0.35f);
            Check("plan active", ui.planUi.Active && r3.PlanActive && EconomyR3Runtime.PlanFreeze);
            Check("plan bar visible", ui.planUi.BarVisible && ui.planUi.TryGetButtonCenterSafe("confirm", out _));
            float dayT0 = gm.DayTimeRemaining; int t0 = r3.engine.t; double funds0 = r3.engine.funds;
            yield return WaitReal(0.6f);
            Check("economy frozen while editing", Mathf.Abs(gm.DayTimeRemaining - dayT0) < 0.005f && r3.engine.t == t0);
            Check("plan initial preview", ui.planUi.SummaryText.Contains("尚无调整") && ui.planUi.SummaryText.Contains("免费搬迁剩 1"));
            SaveLayout("plan_mode_" + Screen.width + "x" + Screen.height);
            yield return Grab("r1211_plan_open.png");

            // 2) swap preview
            Vector2 swapC, undoC, cancelC, confirmC, multiC;
            Check("plan swap bounds", ui.planUi.TryGetButtonCenterSafe("swap", out swapC));
            Check("plan undo bounds", ui.planUi.TryGetButtonCenterSafe("undo", out undoC));
            Check("plan cancel bounds", ui.planUi.TryGetButtonCenterSafe("cancel", out cancelC));
            Check("plan confirm bounds", ui.planUi.TryGetButtonCenterSafe("confirm", out confirmC));
            Check("plan multi bounds", ui.planUi.TryGetButtonCenterSafe("multi", out multiC));
            Vector3 p1a = ui.Grid.GetWorldPosition(b1.x, b1.y), p2a = ui.Grid.GetWorldPosition(b2.x, b2.y);
            ClickSafe("plan-swap", swapC);
            yield return WaitReal(0.2f);
            Check("swap mode on", ui.planUi.SwapOn);
            PlanTapBuilding(b1, 60); yield return WaitReal(0.15f);
            Check("swap first selected", ui.planUi.SwapFirstUid == u1);
            PlanTapBuilding(b2, 61); yield return WaitReal(0.35f);
            Check("swap action drafted", r3.planDraft != null && r3.planDraft.ActionCount == 1 && r3.planDraft.ChangedMoves().Count == 2);
            Check("swap draft visuals moved", Vector3.Distance(r3.InstanceForUid(u1).transform.position, p2a) < 0.01f
                && Vector3.Distance(r3.InstanceForUid(u2).transform.position, p1a) < 0.01f);
            Check("swap engine untouched", r3.engine.by_uid[u1].x == sx && r3.engine.by_uid[u2].x == sx + 2 && Math.Abs(r3.engine.funds - funds0) < 1e-6);
            var pvSwap = ui.planUi.LastPreview;
            double feeSwap = pvSwap != null ? J.Num(pvSwap, "fee_total") : -1;
            double expSwap = 0.05 * r3.engine.by_uid[Math.Max(u1, u2)].d.cost;
            Check("swap fee preview " + PlanInv(feeSwap) + " exp=" + PlanInv(expSwap), Math.Abs(feeSwap - expSwap) < 0.011);
            Check("swap preview free used/left", pvSwap != null && J.Int(pvSwap, "free_moves_used") == 1 && J.Int(pvSwap, "free_moves_left_after") == 0);
            Check("swap preview text", ui.planUi.SummaryText.Contains("调整 2 栋") && ui.planUi.DetailText.Contains("服务预览"));
            Check("swap preview has service deltas", pvSwap != null && pvSwap.ContainsKey("summary_before") && pvSwap.ContainsKey("summary_delta") && pvSwap.ContainsKey("status_changes") && pvSwap.ContainsKey("affected"));
            yield return Grab("r1211_plan_swap_preview.png");

            // 3) undo restores positions, no quota used
            ClickSafe("plan-undo", undoC);
            yield return WaitReal(0.3f);
            Check("undo clears swap draft", r3.planDraft.ActionCount == 0 && r3.planDraft.ChangedMoves().Count == 0);
            Check("undo restores visuals", Vector3.Distance(r3.InstanceForUid(u1).transform.position, p1a) < 0.01f
                && Vector3.Distance(r3.InstanceForUid(u2).transform.position, p2a) < 0.01f);
            Check("undo keeps engine + quota", r3.engine.moves_today == 0 && Math.Abs(r3.engine.funds - funds0) < 1e-6);
            ClickSafe("plan-swap", swapC);
            yield return WaitReal(0.15f);
            Check("swap mode off", !ui.planUi.SwapOn);

            // 4) multi-select batch drag
            ClickSafe("plan-multi", multiC);
            yield return WaitReal(0.2f);
            Check("multi mode on", ui.planUi.MultiOn);
            PlanTapBuilding(b1, 62); yield return WaitReal(0.12f);
            PlanTapBuilding(b2, 63); yield return WaitReal(0.12f);
            PlanTapBuilding(b3, 64); yield return WaitReal(0.2f);
            Check("three selected " + ui.planUi.SelectedCount, ui.planUi.SelectedCount == 3);
            yield return Grab("r1211_plan_multi_selected.png");
            yield return PlanDragBy(b1, 0, 6, 65);
            Check("batch action drafted", r3.planDraft.ActionCount == 1 && r3.planDraft.ChangedMoves().Count == 3);
            Check("batch engine untouched", r3.engine.by_uid[u1].y == sy && r3.engine.by_uid[u2].y == sy && r3.engine.by_uid[u3].y == sy);
            Vector3 tgt1 = ui.Grid.GetWorldPosition(b1.x, b1.y + 6);
            Check("batch visuals at targets", Vector3.Distance(r3.InstanceForUid(u1).transform.position, tgt1) < 0.01f
                && Vector3.Distance(r3.InstanceForUid(u2).transform.position, ui.Grid.GetWorldPosition(b2.x, b2.y + 6)) < 0.01f
                && Vector3.Distance(r3.InstanceForUid(u3).transform.position, ui.Grid.GetWorldPosition(b3.x, b3.y + 6)) < 0.01f);
            var pvBatch = ui.planUi.LastPreview;
            double feeBatch = pvBatch != null ? J.Num(pvBatch, "fee_total") : -1;
            double expBatch = 2 * 0.05 * b1.d.cost;
            Check("batch fee dedup preview " + PlanInv(feeBatch), Math.Abs(feeBatch - expBatch) < 0.011 && J.Int(pvBatch, "moved_count") == 3);
            Check("batch preview service text", ui.planUi.SummaryText.Contains("调整 3 栋") && ui.planUi.DetailText.Contains("服务预览"));
            Check("batch preview matches direct plan preview", pvBatch != null && r3.PreviewPlan() != null && ER3Json.Write(pvBatch, false) == ER3Json.Write(r3.PreviewPlan(), false));
            yield return Grab("r1211_plan_batch_preview.png");

            // 5) conflict: undo batch, drag stall1 onto stall2 -> invalid preview, confirm fails, no charge/map change, draft kept
            ClickSafe("plan-undo", undoC);
            yield return WaitReal(0.25f);
            Check("undo clears batch", r3.planDraft.ActionCount == 0 && r3.planDraft.ChangedMoves().Count == 0);
            ClickSafe("plan-multi", multiC);
            yield return WaitReal(0.15f);
            Check("multi mode off", !ui.planUi.MultiOn && ui.planUi.SelectedCount == 0);
            double feeTotal0 = r3.engine.move_fee_total;
            yield return PlanDragBy(b1, 2, 0, 66);
            var pvConflict = ui.planUi.LastPreview;
            Check("conflict preview invalid", pvConflict != null && !J.Bool(pvConflict, "ok") && J.Str(pvConflict, "deny_reason", "").Contains("位置冲突") && J.Int(pvConflict, "conflict_count") >= 1);
            Check("conflict detail explains rollback", ui.planUi.DetailText.Contains("无法确认") && ui.planUi.DetailText.Contains("位置冲突"));
            yield return Grab("r1211_plan_conflict_preview.png");
            ClickSafe("plan-confirm", confirmC);
            yield return WaitReal(0.35f);
            Check("failed confirm keeps draft open", ui.planUi.Active && r3.PlanActive && r3.planDraft != null && r3.planDraft.ActionCount == 1);
            Check("failed confirm map unchanged", r3.engine.by_uid[u1].x == sx && r3.engine.by_uid[u1].y == sy && r3.engine.by_uid[u2].x == sx + 2);
            Check("failed confirm no charge/quota", Math.Abs(r3.engine.move_fee_total - feeTotal0) < 1e-9 && r3.engine.moves_today == 0 && r3.engine.moves_total == 0 && Math.Abs(r3.engine.funds - funds0) < 1e-6);
            Check("failed confirm toast", (ui.LastToast ?? "").Contains("无法确认"));
            yield return Grab("r1211_plan_failed_rollback.png");
            ClickSafe("plan-undo", undoC);
            yield return WaitReal(0.25f);
            Check("undo conflict restores", r3.planDraft.ActionCount == 0 && Vector3.Distance(r3.InstanceForUid(u1).transform.position, p1a) < 0.01f);

            // 6) cancel whole plan: quota-free, map unchanged, clock resumes
            yield return PlanDragBy(b1, 0, 6, 67);
            Check("cancel setup draft present", r3.planDraft.ChangedMoves().Count == 1);
            ClickSafe("plan-cancel", cancelC);
            yield return WaitReal(0.35f);
            Check("cancel closes plan", !ui.planUi.Active && !r3.PlanActive && !EconomyR3Runtime.PlanFreeze && !ui.planUi.BarVisible);
            Check("cancel leaves map/quota", r3.engine.by_uid[u1].y == sy && r3.engine.moves_today == 0 && r3.engine.moves_total == 0 && Math.Abs(r3.engine.move_fee_total - feeTotal0) < 1e-9 && Math.Abs(r3.engine.funds - funds0) <= FundsTol(1.2));
            Check("cancel restores visuals", Vector3.Distance(r3.InstanceForUid(u1).transform.position, p1a) < 0.01f);
            Check("entry visible again", ui.planUi.EntryVisible || ui.planUi.TryGetButtonCenterSafe("entry", out _));
            float dayT1 = gm.DayTimeRemaining; int t1 = r3.engine.t;
            yield return WaitReal(1.4f);
            Check("clock resumes after cancel", gm.DayTimeRemaining < dayT1 - 0.2f && r3.engine.t >= t1);
            yield return Grab("r1211_plan_cancelled.png");

            // 7) confirm swap, check fee/quota/positions/grid visuals, save file
            Vector2 entryC2;
            ui.planUi.TryGetButtonCenterSafe("entry", out entryC2);
            ClickSafe("plan-entry-2", entryC2);
            float reopenT = 0f;
            while (reopenT < 0.6f && !ui.planUi.BarVisible) { reopenT += Time.unscaledDeltaTime; yield return null; }
            yield return WaitReal(0.15f);
            Check("plan reopened", ui.planUi.Active && ui.planUi.BarVisible);
            ui.planUi.TryGetButtonCenterSafe("swap", out swapC);
            ClickSafe("plan-swap", swapC);
            yield return WaitReal(0.15f);
            PlanTapBuilding(b1, 68); yield return WaitReal(0.12f);
            PlanTapBuilding(b2, 69); yield return WaitReal(0.3f);
            var pvFinal = ui.planUi.LastPreview;
            double feeFinal = pvFinal != null ? J.Num(pvFinal, "fee_total") : -1;
            double fundsPreviewAfter = pvFinal != null ? J.Num(pvFinal, "funds_after") : -1;
            double feeTotalBefore = r3.engine.move_fee_total;
            int movesBefore = r3.engine.moves_total;
            float confirmT0 = Time.unscaledTime;
            ClickSafe("plan-confirm", confirmC);
            yield return WaitReal(0.4f);
            double elapsed = Time.unscaledTime - confirmT0;
            Check("confirm closes plan", !ui.planUi.Active && !r3.PlanActive && !EconomyR3Runtime.PlanFreeze && r3.planDraft == null);
            Check("confirm moved engine positions", r3.engine.by_uid[u1].x == sx + 2 && r3.engine.by_uid[u2].x == sx && r3.engine.by_uid[u1].uid == u1 && r3.engine.by_uid[u2].uid == u2);
            Check("confirm quota/fee applied", r3.engine.moves_today == 2 && r3.engine.moves_total == movesBefore + 2
                && Math.Abs((r3.engine.move_fee_total - feeTotalBefore) - feeExp(feeFinal)) < 0.011
                && Math.Abs(r3.engine.move_fee_total - feeTotalBefore - 0.05 * r3.engine.by_uid[Math.Max(u1, u2)].d.cost) < 0.011);
            Check("confirm funds match preview", Math.Abs(r3.engine.funds - fundsPreviewAfter) <= FundsTol(elapsed + 0.6) + 0.05);
            Check("confirm grid visuals relocated", Vector3.Distance(r3.InstanceForUid(u1).transform.position, ui.Grid.GetWorldPosition(sx + 2, sy)) < 0.01f
                && Vector3.Distance(r3.InstanceForUid(u2).transform.position, ui.Grid.GetWorldPosition(sx, sy)) < 0.01f);
            GridObject gNew = ui.Grid.GetGridObject(sx + 2, sy);
            Check("confirm grid cells registered", gNew != null && gNew.GetPlacedObject() != null && gNew.GetPlacedObject().GetInstance() == r3.InstanceForUid(u1));
            Check("confirm toast", (ui.LastToast ?? "").Contains("已确认方案"));
            Check("clock resumes after confirm", !EconomyR3Runtime.PlanFreeze);
            yield return Grab("r1211_plan_after_confirm.png");

            string savePath = SaveManager.GetSaveFilePath();
            bool saved = File.Exists(savePath);
            Check("save file written", saved);
            if (saved)
            {
                string raw = File.ReadAllText(savePath);
                Check("save contains r3 engine state", raw.IndexOf("economyR3State", StringComparison.Ordinal) >= 0);
                try
                {
                    var root = ER3Json.Parse(raw) as Dictionary<string, object>;
                    string st = root != null && root.ContainsKey("economyR3State") ? root["economyR3State"] as string : null;
                    var r3root = st != null ? ER3Json.Parse(st) as Dictionary<string, object> : null;
                    var eng = r3root != null ? J.Obj(r3root, "engine") : null;
                    bool found1 = false, found2 = false;
                    var blds = eng != null ? J.Arr(eng, "buildings") : null;
                    if (blds != null)
                        foreach (var o in blds)
                        {
                            var bd = J.Obj(o);
                            if (J.Int(bd, "uid") == u1) found1 = J.Int(bd, "x") == sx + 2 && J.Int(bd, "y") == sy;
                            if (J.Int(bd, "uid") == u2) found2 = J.Int(bd, "x") == sx && J.Int(bd, "y") == sy;
                        }
                    Check("save file has swapped coords", found1 && found2);
                    var r12 = eng != null ? J.Obj(eng, "r12") : null;
                    Check("save file has moves/fee", r12 != null && J.Int(r12, "moves_total") == movesBefore + 2 && Math.Abs(J.Num(r12, "move_fee_total") - r3.engine.move_fee_total) < 0.011);
                    // expected snapshot for the reload scenario
                    var exp = new Dictionary<string, object>
                    {
                        ["u1"] = u1, ["u2"] = u2, ["x1"] = sx + 2, ["y1"] = sy, ["x2"] = sx, ["y2"] = sy,
                        ["moves_total"] = r3.engine.moves_total, ["moves_today"] = r3.engine.moves_today,
                        ["move_fee_total"] = r3.engine.move_fee_total, ["day"] = r3.engine.day,
                    };
                    File.WriteAllText(Path.Combine(outDir, "r1211_expected.json"), ER3Json.Write(exp, true));
                }
                catch (Exception ex) { Check("save parse error " + ex.Message, false); }
            }
            ReportPlanPerf(r3, ui);
            ui.touch.InjectMode = false;
            yield return EndRt();
        }

        private static double feeExp(double fee) { return fee; }

        private void ReportPlanPerf(EconomyR3Runtime r3, R5MobileUI ui)
        {
            // record layout bounds for the report
            try
            {
                var list = ui.CollectLayoutBounds();
                var rows = new List<object>();
                foreach (var kv in list)
                    rows.Add(new Dictionary<string, object>
                    {
                        ["name"] = kv.Key, ["x"] = Math.Round(kv.Value.x, 2), ["y"] = Math.Round(kv.Value.y, 2),
                        ["w"] = Math.Round(kv.Value.width, 2), ["h"] = Math.Round(kv.Value.height, 2),
                    });
                var rep = new Dictionary<string, object>
                {
                    ["schema"] = "r1211-plan-scenario-1", ["screen"] = Screen.width + "x" + Screen.height,
                    ["plan_active"] = ui.planUi.Active, ["bounds"] = rows,
                };
                File.WriteAllText(Path.Combine(outDir, "r1211_plan_report_" + Screen.width + "x" + Screen.height + ".json"), ER3Json.Write(rep, true));
            }
            catch { }
        }

        private IEnumerator RunR1211Reload()
        {
            Application.runInBackground = true;
            FlashbackR6.FlashbackR6Player.BackgroundPauseEnabled = false;
            yield return T7ContinueFromMenu();
            yield return WaitActive(30f);
            if (cam == null) cam = Camera.main;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            Check("reload runtime", r3 != null && r3.engine != null && ui != null);
            if (r3 == null || r3.engine == null || ui == null) yield break;
            string expPath = ArgOf(Environment.GetCommandLineArgs(), "-r1211expect");
            if (string.IsNullOrEmpty(expPath)) expPath = Path.Combine(outDir, "r1211_expected.json");
            Check("reload expected file exists " + expPath, File.Exists(expPath));
            if (!File.Exists(expPath)) yield break;
            var exp = J.Obj(ER3Json.Parse(File.ReadAllText(expPath)));
            int u1 = J.Int(exp, "u1"), u2 = J.Int(exp, "u2");
            Check("reload uid1 position", r3.engine.by_uid.TryGetValue(u1, out var b1) && b1.x == J.Int(exp, "x1") && b1.y == J.Int(exp, "y1"));
            Check("reload uid2 position", r3.engine.by_uid.TryGetValue(u2, out var b2) && b2.x == J.Int(exp, "x2") && b2.y == J.Int(exp, "y2"));
            Check("reload moves/fee", r3.engine.moves_total == J.Int(exp, "moves_total") && r3.engine.moves_today == J.Int(exp, "moves_today")
                && Math.Abs(r3.engine.move_fee_total - J.Num(exp, "move_fee_total")) < 0.02);
            Check("reload no draft", !r3.PlanActive && !EconomyR3Runtime.PlanFreeze && ui.planUi != null && !ui.planUi.Active);
            var inst1 = r3.InstanceForUid(u1);
            Check("reload visual position", inst1 != null && Vector3.Distance(inst1.transform.position, ui.Grid.GetWorldPosition(J.Int(exp, "x1"), J.Int(exp, "y1"))) < 0.01f);
            yield return BeginRt(Screen.width, Screen.height);
            yield return WaitFrames(3);
            yield return Grab("r1211_reload.png");
            yield return EndRt();
        }
    }
}
