using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using EconomyR3;
using UnityEngine;
using UnityEngine.UI;

namespace MobileUIR5
{
    // R12.2.2-B1: unified r1222b1-snapshot-1 export, action/UI timing logs, probe scenario.
    public partial class R5ScenarioRunner
    {
        public const string B1Schema = "r1222b1-snapshot-1";

        private class B1Op
        {
            public string id, type, bid, sub;
            public int x, y, rot, t0, day0;
            public float startS, injectS, responseS, waitS, endS;
            public int t1;
            public bool closed;
        }

        private string b1RunId = "", b1BuildSha = "", b1GitHead = "", b1SnapDir = "";
        private float b1T0;
        private int b1OpSeq;
        private readonly List<Dictionary<string, object>> b1ActionLog = new List<Dictionary<string, object>>();
        private readonly List<Dictionary<string, object>> b1UiOps = new List<Dictionary<string, object>>();
        private readonly Dictionary<string, int> b1DenyCounts = new Dictionary<string, int>();
        private readonly Dictionary<string, double> b1WaitFundsByDay = new Dictionary<string, double>();
        private double b1WaitFundsTotal;

        private void B1Init()
        {
            b1RunId = B1Arg("-r1222runid") ?? "run";
            b1BuildSha = B1Arg("-r1222buildsha") ?? "";
            b1GitHead = B1Arg("-r1222githead") ?? "";
            b1SnapDir = Path.Combine(outDir, "r1222b1");
            Directory.CreateDirectory(b1SnapDir);
            b1T0 = Time.unscaledTime;
            b1OpSeq = 0;
            b1ActionLog.Clear();
            b1UiOps.Clear();
            b1DenyCounts.Clear();
            b1WaitFundsByDay.Clear();
            b1WaitFundsTotal = 0;
            Debug.Log("[R1222B1] init run=" + b1RunId + " dir=" + b1SnapDir + " build=" + b1BuildSha + " git=" + b1GitHead);
        }

        private static string B1Arg(string key) { return ArgOf(Environment.GetCommandLineArgs(), key); }
        private float B1Now() { return Time.unscaledTime - b1T0; }
        private int B1Tick() { ER3Engine e = R5Data.Engine; return e != null ? e.t : -1; }
        private int B1Day() { ER3Engine e = R5Data.Engine; return e != null ? e.day : -1; }

        private B1Op B1StartOp(string type, string bid, int x, int y, int rot, string sub = null)
        {
            return new B1Op
            {
                id = "op_" + (++b1OpSeq).ToString("0000"), type = type, bid = bid, sub = sub,
                x = x, y = y, rot = rot, startS = B1Now(), t0 = B1Tick(), day0 = B1Day(),
            };
        }

        private static string B1ClassifyDeny(string why)
        {
            string w = why ?? "";
            if (w.Contains("wait-funds") || w.Contains("现金不足")) return "funds";
            if (w.Contains("未解锁") || w.Contains(" locked") || w.EndsWith("locked")) return "locked";
            if (w.Contains("engine deny")) return "engine_deny";
            if (w.Contains("preview mismatch") || w.Contains("preview invalid")) return "ui_preview_failed";
            if (w.Contains("catalog") || w.Contains("card")) return "catalog_or_card_failed";
            if (w.Contains("pan")) return "camera_pan_failed";
            if (w.Contains("plaza") || w.Contains("terrain") || w.Contains("occupied") || w.Contains("占地") || w.Contains("超出")) return "terrain_or_occupancy";
            return "driver_failed";
        }

        private void B1Action(string actor, string type, string bid, int uid, int x, int y, int rot,
            bool success, string denyReason, string denyLayer, B1Op op, string detail = null, int tOverride = -1)
        {
            int t = tOverride >= 0 ? tOverride : B1Tick();
            var rec = new Dictionary<string, object>
            {
                ["seq"] = b1ActionLog.Count + 1,
                ["real_t"] = Math.Round(B1Now(), 3),
                ["t"] = t, ["engine_t"] = t, ["day"] = B1Day(),
                ["actor"] = actor, ["action_type"] = type,
                ["bid"] = string.IsNullOrEmpty(bid) ? null : bid,
                ["uid"] = uid >= 0 ? (object)uid : null,
                ["x"] = x, ["y"] = y, ["rot"] = rot,
                ["success"] = success,
                ["deny_reason"] = string.IsNullOrEmpty(denyReason) ? null : denyReason,
                ["deny_layer"] = string.IsNullOrEmpty(denyLayer) ? null : denyLayer,
                ["ui_op_id"] = op != null ? op.id : null,
                ["ui_start_s"] = op != null ? (object)Math.Round(op.startS, 4) : null,
                ["ui_end_s"] = op != null && op.closed ? (object)Math.Round(op.endS, 4) : null,
                ["detail"] = detail,
            };
            b1ActionLog.Add(rec);
            if (!success)
            {
                string key = string.IsNullOrEmpty(denyLayer) ? "unknown" : denyLayer;
                b1DenyCounts.TryGetValue(key, out int c);
                b1DenyCounts[key] = c + 1;
            }
        }

        private void B1EndOp(B1Op op, bool success, string denyReason, string denyLayer, string detail = null)
        {
            if (op == null || op.closed) return;
            op.closed = true;
            op.endS = B1Now();
            op.t1 = B1Tick();
            var rec = new Dictionary<string, object>
            {
                ["ui_op_id"] = op.id, ["action_type"] = op.type, ["sub_type"] = op.sub, ["layer"] = "player",
                ["bid"] = string.IsNullOrEmpty(op.bid) ? null : op.bid,
                ["x"] = op.x, ["y"] = op.y, ["rot"] = op.rot,
                ["day"] = op.day0, ["t"] = op.t0, ["engine_t_start"] = op.t0, ["engine_t_end"] = op.t1,
                ["ui_start_s"] = Math.Round(op.startS, 4),
                ["inject_s"] = Math.Round(op.injectS, 4),
                ["ui_response_s"] = op.responseS >= 0f ? (object)Math.Round(op.responseS, 4) : null,
                ["driver_wait_s"] = Math.Round(Math.Max(0f, op.waitS), 4),
                ["ui_end_s"] = Math.Round(op.endS, 4),
                ["success"] = success,
                ["deny_reason"] = string.IsNullOrEmpty(denyReason) ? null : denyReason,
                ["deny_layer"] = string.IsNullOrEmpty(denyLayer) ? null : denyLayer,
                ["detail"] = detail,
            };
            b1UiOps.Add(rec);
            B1Action("player", op.type, op.bid, -1, op.x, op.y, op.rot, success, denyReason, denyLayer, op, detail);
        }

        private void B1FailUi(string type, string bid, int x, int y, int rot, string why, string layer, string detail = null)
        {
            B1Op op = B1StartOp(type, bid, x, y, rot);
            B1EndOp(op, false, why, layer, detail);
        }

        // Polls pred while waiting totalWait seconds; records when the predicate first became true.
        private IEnumerator B1WaitOp(B1Op op, Func<bool> pred, float totalWait)
        {
            float t0 = Time.unscaledTime;
            float hit = -1f;
            while (true)
            {
                if (hit < 0f && pred()) hit = Time.unscaledTime;
                if (Time.unscaledTime - t0 >= totalWait) break;
                yield return null;
            }
            if (hit < 0f && pred()) hit = Time.unscaledTime;
            if (op != null)
            {
                float resp = hit >= 0f ? Mathf.Max(0f, hit - t0) : -1f;
                if (op.responseS <= 0f || resp >= 0f) op.responseS = resp;
                op.waitS += (Time.unscaledTime - t0) - (resp >= 0f ? resp : 0f);
            }
            yield return null;
        }

        // ===== logs / wait funds

        private void B1CloseWaitFunds(F9Step step)
        {
            if (step == null || step.waitSince <= 0f) return;
            float d = Time.unscaledTime - step.waitSince;
            step.waitSince = -1f;
            if (d < 0f) return;
            b1WaitFundsTotal += d;
            string key = B1Day().ToString();
            b1WaitFundsByDay.TryGetValue(key, out double cur);
            b1WaitFundsByDay[key] = cur + d;
        }

        private void B1LogStepFail(F9Step step, string why)
        {
            string type = step != null && step.roadRun ? "road_path_drag" : "building_place";
            string bid = null; int x = -1, y = -1, rot = 0;
            if (step != null && step.items.Count > 0)
            {
                bid = step.items[0].bid; x = step.items[0].x; y = step.items[0].y; rot = step.items[0].rot;
            }
            string layer = B1ClassifyDeny(why);
            B1Action("strategy", type, bid, -1, x, y, rot, false, why, layer, null, "step failed: " + (step != null ? step.kind : ""));
        }

        // ===== snapshot

        private Dictionary<string, object> B1BuildSnapshot(ER3Engine e)
        {
            var blds = new List<ER3Building>(e.buildings);
            blds.Sort((a, b) => a.uid.CompareTo(b.uid));
            var buildings = new List<object>();
            var roads = new List<object>();
            var constructing = new List<object>();
            var active = new List<object>();
            var queue = new List<object>();
            var byBid = new Dictionary<string, int>();
            var byCatAll = new Dictionary<string, int>();
            foreach (ER3Building b in blds)
            {
                buildings.Add(new Dictionary<string, object>
                {
                    ["uid"] = b.uid, ["bid"] = b.bid, ["rot"] = b.rot, ["x"] = b.x, ["y"] = b.y,
                    ["w"] = b.w, ["h"] = b.h, ["state"] = b.state, ["finish_at"] = b.finish_at,
                    ["paid"] = b.paid, ["accessible"] = b.accessible, ["income_total"] = b.income_total,
                    ["day_income"] = b.day_income, ["crop"] = b.crop,
                });
                if (b.state == 0) constructing.Add(b.uid); else active.Add(b.uid);
                if (b.state == 0 && !b.is_road) queue.Add(new Dictionary<string, object> { ["uid"] = b.uid, ["bid"] = b.bid, ["finish_at"] = b.finish_at });
                byBid.TryGetValue(b.bid ?? "?", out int bc); byBid[b.bid ?? "?"] = bc + 1;
                string cat = b.d != null && b.d.cat != null ? b.d.cat : "public";
                byCatAll.TryGetValue(cat, out int cc); byCatAll[cat] = cc + 1;
                if (b.is_road)
                {
                    var cells = new List<object>();
                    int rootCells = 0;
                    if (b.road_cells != null)
                    {
                        foreach (int i in b.road_cells)
                        {
                            cells.Add(i);
                            if (e.inRoot != null && i >= 0 && i < e.inRoot.Length && e.inRoot[i]) rootCells++;
                        }
                    }
                    roads.Add(new Dictionary<string, object>
                    {
                        ["uid"] = b.uid, ["x"] = b.x, ["y"] = b.y, ["w"] = b.w, ["h"] = b.h,
                        ["cells"] = cells, ["root_cells"] = rootCells, ["root_connected"] = rootCells > 0,
                    });
                }
            }
            queue.Sort((a, b) => J.Num(J.Obj(a), "finish_at").CompareTo(J.Num(J.Obj(b), "finish_at")));

            int legal = 0, occupied = 0;
            var catCounts = new Dictionary<string, int> { ["road"] = 0, ["residence"] = 0, ["commerce"] = 0, ["production"] = 0, ["public"] = 0, ["scenery"] = 0 };
            var cellOwner = new List<object>(e.w * e.h);
            for (int y = 0; y < e.h; y++)
            {
                for (int x = 0; x < e.w; x++)
                {
                    int i = y * e.w + x;
                    bool ok = e.cells[i] == ER3Map.LAND && !FountainZone.IsPlazaCell(x, y);
                    int owner = ok ? e.occ[i] : -1;
                    cellOwner.Add(owner);
                    if (!ok) continue;
                    legal++;
                    if (owner >= 0)
                    {
                        occupied++;
                        if (e.by_uid.TryGetValue(owner, out ER3Building ob) && ob != null && ob.d != null)
                        {
                            string cat = ob.d.cat ?? "public";
                            if (!catCounts.ContainsKey(cat)) cat = "public";
                            catCounts[cat] = catCounts[cat] + 1;
                        }
                    }
                }
            }

            var flow = e.flow ?? ER3Engine.NewFlow();
            var ds = e.day_stats;
            double GetD(string k) { return ds != null && ds.ContainsKey(k) ? Convert.ToDouble(ds[k]) : 0.0; }
            int GetI(string k) { return ds != null && ds.ContainsKey(k) ? Convert.ToInt32(ds[k]) : 0; }

            var engineByType = new Dictionary<string, int>();
            var playerByType = new Dictionary<string, int>();
            var strategyByType = new Dictionary<string, int>();
            int strategyFailures = 0, strategyTotal = 0;
            double Fv(string k) { return flow != null && flow.TryGetValue(k, out double v) ? v : 0.0; }
            foreach (var r in b1ActionLog)
            {
                string actor = J.Str(r, "actor", "");
                string type = J.Str(r, "action_type", "");
                var map = actor == "engine" ? engineByType : (actor == "player" ? playerByType : strategyByType);
                map.TryGetValue(type, out int c); map[type] = c + 1;
                if (actor == "strategy") { strategyTotal++; if (!J.Bool(r, "success", false)) strategyFailures++; }
            }
            var uiByType = new Dictionary<string, int>();
            foreach (var r in b1UiOps)
            {
                string type = J.Str(r, "action_type", "");
                uiByType.TryGetValue(type, out int c); uiByType[type] = c + 1;
            }
            var deny = new Dictionary<string, int>(b1DenyCounts);
            var waitFundsDay = new Dictionary<string, double>(b1WaitFundsByDay);

            return new Dictionary<string, object>
            {
                ["schema"] = B1Schema,
                ["source"] = "unity",
                ["generated_at"] = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss"),
                ["build_sha"] = string.IsNullOrEmpty(b1BuildSha) ? null : b1BuildSha,
                ["git_head"] = string.IsNullOrEmpty(b1GitHead) ? null : b1GitHead,
                ["run_id"] = b1RunId,
                ["day"] = e.day,
                ["t"] = e.t,
                ["money"] = Math.Round(e.funds, 6),
                ["stock"] = Math.Round(e.stock, 6),
                ["population"] = e.TotalPop(),
                ["buildings"] = buildings,
                ["roads"] = roads,
                ["occupancy"] = new Dictionary<string, object>
                {
                    ["legal_cells"] = legal, ["occupied"] = occupied, ["by_category"] = catCounts,
                    ["grid_w"] = e.w, ["grid_h"] = e.h, ["cells"] = cellOwner,
                    ["note"] = "cells[i] = building uid or -1 (y*grid_w+x); non-legal terrain/plaza cells are -1",
                },
                ["building_states"] = new Dictionary<string, object>
                {
                    ["constructing_uids"] = constructing, ["active_uids"] = active,
                    ["counts"] = new Dictionary<string, object>
                    {
                        ["total"] = blds.Count, ["active"] = active.Count, ["constructing"] = constructing.Count,
                        ["by_bid"] = byBid, ["by_category"] = byCatAll,
                    },
                },
                ["income"] = new Dictionary<string, object>
                {
                    ["cumulative"] = Math.Round(Fv("income_res") + Fv("income_shop"), 6),
                    ["res"] = Math.Round(Fv("income_res"), 6),
                    ["shop"] = Math.Round(Fv("income_shop"), 6),
                    ["day_income"] = Math.Round(GetD("gross_res") + GetD("gross_shop"), 6),
                    ["day_res"] = Math.Round(GetD("gross_res"), 6),
                    ["day_shop"] = Math.Round(GetD("gross_shop"), 6),
                    ["by_type"] = ds != null && ds.ContainsKey("income_by_type") ? ds["income_by_type"] : new Dictionary<string, double>(),
                },
                ["expenses"] = new Dictionary<string, object>
                {
                    ["cumulative_spend"] = Math.Round(Fv("spend"), 6),
                    ["cumulative_refund"] = Math.Round(Fv("refund"), 6),
                    ["day_spend"] = Math.Round(GetD("spend"), 6),
                    ["day_refund"] = Math.Round(GetD("refund"), 6),
                    ["by_type"] = ds != null && ds.ContainsKey("spend_by_type") ? ds["spend_by_type"] : new Dictionary<string, double>(),
                },
                ["construction_queue"] = queue,
                ["actions"] = new Dictionary<string, object>
                {
                    ["engine_total"] = e.actions, ["engine_failed"] = e.failed_actions,
                    ["engine_today"] = GetI("actions"),
                    ["engine_by_type"] = engineByType,
                    ["player_interactions"] = b1UiOps.Count,
                    ["player_by_type"] = playerByType,
                    ["strategy_calls"] = strategyTotal, ["strategy_failed"] = strategyFailures,
                    ["strategy_by_type"] = strategyByType,
                    ["note"] = "engine_total = ER3Engine.actions; player/strategy counts come from the driver action log up to this snapshot",
                },
                ["ui_interactions"] = new Dictionary<string, object>
                {
                    ["total"] = b1UiOps.Count, ["by_type"] = uiByType,
                    ["samples"] = new List<object>(b1UiOps),
                },
                ["deny_reasons"] = new Dictionary<string, object>
                {
                    ["counts"] = deny, ["total"] = CountDict(deny),
                    ["wait_funds_s_total"] = Math.Round(b1WaitFundsTotal, 3),
                    ["wait_funds_s_by_day"] = waitFundsDay,
                },
                ["action_log"] = new List<object>(b1ActionLog),
            };
        }

        private static int CountDict(Dictionary<string, int> d)
        {
            int n = 0;
            foreach (var kv in d) n += kv.Value;
            return n;
        }

        private void B1WriteSnapshot(ER3Engine e, string tag)
        {
            if (e == null || string.IsNullOrEmpty(b1SnapDir)) return;
            try
            {
                Directory.CreateDirectory(b1SnapDir);
                var snap = B1BuildSnapshot(e);
                File.WriteAllText(Path.Combine(b1SnapDir, "snapshot_" + tag + ".json"), ER3Json.Write(snap, false), new UTF8Encoding(false));
                Debug.Log("[R1222B1] snapshot " + tag + " day=" + e.day + " t=" + e.t + " funds=" + e.funds.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + " buildings=" + e.buildings.Count + " actions=" + b1ActionLog.Count);
            }
            catch (Exception ex) { Debug.LogError("[R1222B1] snapshot failed: " + ex); }
        }

        private void B1WriteLogs()
        {
            if (string.IsNullOrEmpty(b1SnapDir)) return;
            try
            {
                Directory.CreateDirectory(b1SnapDir);
                var summary = new Dictionary<string, object>
                {
                    ["schema"] = B1Schema + "-summary", ["run_id"] = b1RunId, ["build_sha"] = b1BuildSha,
                    ["git_head"] = b1GitHead, ["generated_at"] = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss"),
                    ["action_log"] = new List<object>(b1ActionLog),
                    ["ui_ops"] = new List<object>(b1UiOps),
                    ["deny_counts"] = new Dictionary<string, int>(b1DenyCounts),
                    ["wait_funds_s_total"] = Math.Round(b1WaitFundsTotal, 3),
                    ["wait_funds_s_by_day"] = new Dictionary<string, double>(b1WaitFundsByDay),
                    ["run_seconds_wall"] = Math.Round(B1Now(), 2),
                };
                File.WriteAllText(Path.Combine(b1SnapDir, "action_log.json"), ER3Json.Write(summary, false), new UTF8Encoding(false));
            }
            catch (Exception ex) { Debug.LogError("[R1222B1] log write failed: " + ex); }
        }

        // ===== driver geometry helpers

        // Screen point of the footprint center (grid units tx + fp.x/2, ty + fp.y/2).
        private Vector2 F9FootprintCenterPx(int tx, int ty, Vector2Int fp)
        {
            GridSystem g = ui.Grid;
            Vector3 p0 = g.GetWorldPosition(tx, ty);
            Vector3 ex = g.GetWorldPosition(tx + fp.x, ty) - p0;
            Vector3 ey = g.GetWorldPosition(tx, ty + fp.y) - p0;
            Vector3 w = p0 + (ex + ey) * 0.5f;
            Vector3 s = cam.WorldToScreenPoint(w);
            return new Vector2(s.x, s.y);
        }

        // Compact UI gating snapshot for action.build / placement failures.
        private string B1UiDiag()
        {
            if (ui == null) return "diag(ui=null)";
            string det = ui.detail == null ? "na" : (ui.detail.IsOpen ? "1#" + ui.detail.Uid : "0");
            string plan = ui.planUi == null ? "na" : (ui.planUi.Active ? "1" : "0");
            string cat = ui.catalog == null ? "na" : (ui.catalog.IsOpen ? "1" : "0");
            string intro = ui.dayIntro == null ? "na" : (ui.dayIntro.Visible ? "1" : "0");
            string cb = ui.comboBook == null ? "na" : (ui.comboBook.IsOpen ? "1" : "0");
            string cer = ui.comboCeremony == null ? "na" : (ui.comboCeremony.Active ? "1" : "0");
            string kira = ui.kira == null ? "na" : (ui.kira.PanelOpen ? "1" : "0");
            string bm = ui.bm == null ? "na" : ((ui.bm.InBuildMode ? "B" : "-") + (ui.bm.IsInMoveMode ? "M" : "-") + (ui.bm.IsInDemolishMode ? "D" : "-"));
            return "diag(act=" + ui.Active + " hud=" + ui.HudVisible + " intro=" + intro + " cat=" + cat + " det=" + det
                + " mode=" + ui.placement.CurrentMode + " modal=" + ui.placement.ModalOpen + " plan=" + plan
                + " combo=" + cb + " cer=" + cer + " kira=" + kira + " bm=" + bm
                + " pb=" + PrologueBridge.TailActive + "/" + PrologueBridge.SessionActive + "/" + PrologueBridge.TutorialActive + ")";
        }

        private readonly List<Rect> f9BlockRectsPx = new List<Rect>();

        // Remember screen rects of live HUD items that covered a failed tap point.
        private void F9CaptureBlockUi(Vector2 hitPx)
        {
            if (ui == null) return;
            foreach (KeyValuePair<string, Rect> kv in ui.CollectLayoutBounds())
            {
                Vector2 a = ui.SafeToScreen(new Vector2(kv.Value.xMin, kv.Value.yMin));
                Vector2 b = ui.SafeToScreen(new Vector2(kv.Value.xMax, kv.Value.yMax));
                Rect pr = Rect.MinMaxRect(Mathf.Min(a.x, b.x) - 12f, Mathf.Min(a.y, b.y) - 12f,
                                          Mathf.Max(a.x, b.x) + 12f, Mathf.Max(a.y, b.y) + 12f);
                if (pr.Contains(hitPx))
                {
                    f9BlockRectsPx.Add(pr);
                    Debug.Log("[R5Full9] block rect " + kv.Key + " " + pr.xMin.ToString("0") + "," + pr.yMin.ToString("0") + ".." + pr.xMax.ToString("0") + "," + pr.yMax.ToString("0"));
                }
            }
            if (f9BlockRectsPx.Count > 12) f9BlockRectsPx.RemoveRange(0, f9BlockRectsPx.Count - 12);
        }

        private bool F9BlockedUi(Vector2 p)
        {
            for (int i = 0; i < f9BlockRectsPx.Count; i++) if (f9BlockRectsPx[i].Contains(p)) return true;
            return false;
        }

        private IEnumerator F9PanUntil(Func<bool> ok, Func<Vector2> pxOf, int maxIter, Vector2? target = null)
        {
            Vector2 tn = target ?? new Vector2(0.47f, 0.50f);
            Vector2 center = new Vector2(Screen.width * tn.x, Screen.height * tn.y);
            for (int i = 0; i < maxIter; i++)
            {
                if (ok()) yield break;
                Vector2 cur = pxOf();
                Vector2 delta = center - cur;
                float maxD = 0.30f * Screen.width;
                if (delta.magnitude > maxD) delta = delta.normalized * maxD;
                yield return F9PanDrag(cur, delta, center);
            }
        }

        // Clickable road point: inside map region and outside HUD/default-button boxes.
        private bool F9RoadPointOk(Vector2 p)
        {
            return F9PointInRegion(p) && !ui.touch.IsOverUi(p) && !F9PointInDefaultButtons(p);
        }

        private bool F9ChunkRoadOk(List<F9Item> chunk, out F9Item bad)
        {
            foreach (F9Item it in chunk) if (!F9RoadCellOk(it.x, it.y)) { bad = it; return false; }
            bad = null;
            return true;
        }

        // Pan target fraction where every chunk cell stays clickable after panning the mid cell there.
        private Vector2 F9FindChunkPanTarget(List<F9Item> chunk, out bool fits)
        {
            int mid = chunk.Count / 2;
            Vector2 midP = CellPx(chunk[mid].x, chunk[mid].y);
            float[] xs = { 0.50f, 0.47f, 0.53f, 0.30f, 0.26f, 0.34f, 0.42f, 0.56f, 0.70f, 0.74f, 0.22f, 0.38f, 0.60f, 0.66f };
            float[] ys = { 0.66f, 0.66f, 0.66f, 0.44f, 0.44f, 0.44f, 0.40f, 0.38f, 0.44f, 0.44f, 0.46f, 0.60f, 0.62f, 0.62f };
            for (int i = 0; i < xs.Length; i++)
            {
                Vector2 p = new Vector2(Screen.width * xs[i], Screen.height * ys[i]);
                Vector2 d = p - midP;
                bool ok = true;
                foreach (F9Item it in chunk)
                {
                    if (!F9RoadPointOk(CellPx(it.x, it.y) + d)) { ok = false; break; }
                }
                if (ok) { fits = true; return new Vector2(xs[i], ys[i]); }
            }
            fits = false;
            return new Vector2(0.50f, 0.66f);
        }

        // ===== R12.2.2-B1 probe scenario: preview anchor regression, road pan regression, move/demolish timing

        private IEnumerator B1ProbeWaitDay(GameManager gm, int wantDay, float timeout)
        {
            float t0 = Time.unscaledTime;
            while (Time.unscaledTime - t0 < timeout)
            {
                yield return null;
                if (gm == null) break;
                if (gm.day >= wantDay && gm.CurrentState == GameState.Normal && ui != null && ui.HudVisible) yield break;
                if (ui != null && ui.dayIntro.Visible && ui.dayIntro.Elapsed > 0.4f)
                {
                    ClickPx("intro", new Vector2(Screen.width * 0.5f, Screen.height * 0.5f));
                }
                if (gm.day >= 10 || gm.CurrentState == GameState.Finale) yield break;
            }
            yield return WaitReal(0.6f);
        }

        private IEnumerator B1ProbePlace(string bid, int rot, bool useAutoSlot = false)
        {
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            ER3Engine e = r3.engine;
            ER3BuildingDef def = e.Def(bid);
            BuildingData data = R5Data.DataFor(bid, false);
            if (def == null || data == null) { F9Check("b1probe " + bid + " r" + rot + " data", false); yield break; }
            if (!e.Unlocked(bid)) { Debug.Log("[R1222B1] probe skip locked " + bid); yield break; }
            double cost = e.UnitCost(bid).GetValueOrDefault(0.0);
            if (e.funds + 1e-6 < cost) { Debug.Log("[R1222B1] probe skip funds " + bid); yield break; }
            Vector2Int fp0 = R56Storefront.Footprint(data, rot);
            int tx = -1, ty = -1; float best = float.MaxValue;
            for (int y = 6; y <= e.h - fp0.y - 6; y++)
            {
                for (int x = 6; x <= e.w - fp0.x - 6; x++)
                {
                    if (!r3.CanPlaceBuildingRot(data, x, y, rot)) continue;
                    Vector2 pc = F9FootprintCenterPx(x, y, fp0);
                    if (!F9PointInRegion(pc) && !useAutoSlot) continue;
                    float d = Mathf.Abs(x + fp0.x * 0.5f - (e.map.fountainX + 4f)) + Mathf.Abs(y + fp0.y * 0.5f - (e.map.fountainY + 4f));
                    if (d < best) { best = d; tx = x; ty = y; }
                }
            }
            if (tx < 0) { Debug.Log("[R1222B1] probe skip no valid cell " + bid + " r" + rot); yield break; }
            var step = new F9Step { actT = 0, minDay = 1, kind = bid };
            step.items.Add(new F9Item { actT = 0, bid = bid, x = tx, y = ty, rot = rot, autoSlot = useAutoSlot });
            int guard = 0;
            while (!step.done && !step.failed && guard++ < 30)
            {
                yield return F9PlaceBuildStep(step);
                if (!step.done && !step.failed)
                {
                    step.nextTryAt = 0f;
                    yield return WaitReal(0.2f);
                }
            }
            Debug.Log("[R1222B1] probe placed=" + step.done + " failed=" + step.failed + " " + bid + " rot=" + rot + " at " + tx + "," + ty + " fp=" + fp0.x + "x" + fp0.y);
        }

        private IEnumerator B1ProbeRoadSpan(int x0, int y0, int blocks)
        {
            var step = new F9Step { actT = 0, minDay = 1, roadRun = true, kind = "road" };
            for (int k = 0; k < blocks; k++)
                step.items.Add(new F9Item { actT = 0, bid = "road", x = x0 + k * 2, y = y0, road = true });
            int guard = 0;
            while (!step.done && !step.failed && guard++ < 60)
            {
                yield return F9PlaceRoadStep(step);
                if (!step.done && !step.failed)
                {
                    step.nextTryAt = 0f;
                    yield return WaitReal(0.2f);
                }
            }
            bool reached = true;
            foreach (F9Item it in step.items) if (!it.done) reached = false;
            F9Check("b1probe road span x" + x0 + ".." + (x0 + blocks * 2 - 1) + " y=" + y0, reached && step.done,
                "done=" + step.done + " failed=" + step.failed + " panTries=" + step.panTries + " guard=" + guard);
        }

        private IEnumerator B1ProbeMove()
        {
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            ER3Engine e = r3.engine;
            ER3Building target = null;
            foreach (ER3Building b in e.buildings) if (b.bid == "big_tree" && !b.is_road && !b.is_gift) { target = b; break; }
            if (target == null) { Debug.Log("[R1222B1] probe move skip: no big_tree"); yield break; }
            Vector2 mv;
            if (!BoundsCenter("action.move", out mv)) { Debug.Log("[R1222B1] probe move skip: no move button"); yield break; }
            B1Op op = B1StartOp("move", target.bid, target.x, target.y, target.rot);
            float ti0 = Time.unscaledTime;
            ClickSafe("action-move", mv);
            op.injectS += Time.unscaledTime - ti0;
            yield return B1WaitOp(op, () => ui.placement.CurrentMode == R5PlacementUi.Mode.Move, 0.45f);
            if (ui.placement.CurrentMode != R5PlacementUi.Mode.Move)
            {
                B1EndOp(op, false, "move mode not entered", "driver_failed", "action.move click");
                yield break;
            }
            int newX = -1, newY = -1; float best = float.MaxValue;
            for (int y = 8; y <= e.h - 8; y++)
            {
                for (int x = 8; x <= e.w - 8; x++)
                {
                    if (!r3.CanMoveTo(r3.InstanceForUid(target.uid), x, y)) continue;
                    if (Mathf.Abs(x - target.x) + Mathf.Abs(y - target.y) < 2) continue;
                    Vector2 pc = F9FootprintCenterPx(x, y, new Vector2Int(target.w, target.h));
                    if (!F9TapOk(pc)) continue;
                    float d = Mathf.Abs(x - target.x) + Mathf.Abs(y - target.y);
                    if (d < best) { best = d; newX = x; newY = y; }
                }
            }
            if (newX < 0)
            {
                ui.HandleBack();
                B1EndOp(op, false, "no move target cell", "driver_failed", "move target search");
                yield break;
            }
            Vector2 from = F9FootprintCenterPx(target.x, target.y, new Vector2Int(target.w, target.h));
            Vector2 to = F9FootprintCenterPx(newX, newY, new Vector2Int(target.w, target.h));
            float ti1 = Time.unscaledTime;
            ui.touch.InjectDown(64, from);
            yield return null;
            for (int k = 1; k <= 8; k++) { ui.touch.InjectMove(64, Vector2.Lerp(from, to, k / 8f)); yield return null; }
            ui.touch.InjectUp(64, to);
            op.injectS += Time.unscaledTime - ti1;
            yield return B1WaitOp(op, () => ui.bm != null && ui.bm.IsCarryingMoved && ui.bm.PreviewCanBuild, 0.4f);
            if (!(ui.bm != null && ui.bm.IsCarryingMoved && ui.bm.PreviewCanBuild))
            {
                ui.HandleBack();
                B1EndOp(op, false, "carry not moved previewCan=" + (ui.bm != null && ui.bm.PreviewCanBuild), "ui_preview_failed", "drag to " + newX + "," + newY);
                yield break;
            }
            Vector2 conf;
            if (!BoundsCenter("placement.confirm", out conf))
            {
                ui.HandleBack();
                B1EndOp(op, false, "no confirm bounds", "driver_failed", "move confirm");
                yield break;
            }
            float ti2 = Time.unscaledTime;
            ClickSafe("confirm-move", conf);
            int tMove = B1Tick();
            op.injectS += Time.unscaledTime - ti2;
            yield return B1WaitOp(op, () => { return e.by_uid.TryGetValue(target.uid, out ER3Building nb) && nb.x == newX && nb.y == newY; }, 0.55f);
            bool ok = e.by_uid.TryGetValue(target.uid, out ER3Building ab) && ab.x == newX && ab.y == newY;
            B1EndOp(op, ok, ok ? null : "move no effect", ok ? null : "driver_failed", "from " + target.x + "," + target.y + " to " + newX + "," + newY);
            if (ok) B1Action("engine", "move", ab.bid, ab.uid, ab.x, ab.y, ab.rot, true, null, null, op, "moved from " + target.x + "," + target.y, tMove);
            else if (ui.placement.CurrentMode == R5PlacementUi.Mode.Move) ui.HandleBack();
        }

        private IEnumerator B1ProbeDemolish()
        {
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            ER3Engine e = r3.engine;
            ER3Building target = null;
            foreach (ER3Building b in e.buildings) if (b.bid == "big_tree" && !b.is_road && !b.is_gift) { target = b; break; }
            if (target == null) { Debug.Log("[R1222B1] probe demolish skip: no big_tree"); yield break; }
            Vector2 dm;
            if (!BoundsCenter("action.demolish", out dm)) { Debug.Log("[R1222B1] probe demolish skip: no demolish button"); yield break; }
            B1Op op = B1StartOp("demolish", target.bid, target.x, target.y, target.rot);
            float ti0 = Time.unscaledTime;
            ClickSafe("action-demolish", dm);
            op.injectS += Time.unscaledTime - ti0;
            yield return B1WaitOp(op, () => ui.placement.CurrentMode == R5PlacementUi.Mode.Demolish, 0.45f);
            if (ui.placement.CurrentMode != R5PlacementUi.Mode.Demolish)
            {
                B1EndOp(op, false, "demolish mode not entered", "driver_failed", "action.demolish click");
                yield break;
            }
            Vector2 p = F9FootprintCenterPx(target.x, target.y, new Vector2Int(target.w, target.h));
            float ti1 = Time.unscaledTime;
            ui.touch.InjectDown(66, p); yield return null; yield return null;
            ui.touch.InjectUp(66, p);
            op.injectS += Time.unscaledTime - ti1;
            yield return B1WaitOp(op, () => ui.placement.ModalOpen, 0.45f);
            if (!ui.placement.ModalOpen)
            {
                ui.HandleBack();
                B1EndOp(op, false, "demolish modal not opened", "driver_failed", "tap " + target.x + "," + target.y);
                yield break;
            }
            Button okBtn = F9FindButtonByText("确认拆除");
            if (okBtn == null)
            {
                ui.HandleBack();
                B1EndOp(op, false, "demolish confirm button missing", "driver_failed", "modal");
                yield break;
            }
            float ti2 = Time.unscaledTime;
            F9ClickButton(okBtn, "demolish-confirm");
            int tDem = B1Tick();
            op.injectS += Time.unscaledTime - ti2;
            int uid = target.uid; string bid = target.bid;
            yield return B1WaitOp(op, () => !e.by_uid.ContainsKey(uid), 0.55f);
            bool ok = !e.by_uid.ContainsKey(uid);
            B1EndOp(op, ok, ok ? null : "demolish no effect", ok ? null : "driver_failed", "uid " + uid);
            if (ok) B1Action("engine", "demolish", bid, uid, target.x, target.y, target.rot, true, null, null, op, "demolished", tDem);
        }

        private IEnumerator RunR1222B1Probe()
        {
            Application.runInBackground = true;
            FlashbackR6.FlashbackR6Player.BackgroundPauseEnabled = false;
            f9Report.Clear(); f9Shots.Clear(); f9StepLog.Clear(); f9DayLog.Clear(); f9TransLog.Clear();
            B1Init();
            yield return DriveEntryFlow(false);
            GameManager gm = GameManager.Instance;
            EconomyR3Runtime r3 = EconomyR3Runtime.Instance;
            if (gm == null || r3 == null || r3.engine == null) { F9Check("b1probe engine ready", false); yield break; }
            ER3Engine e = r3.engine;
            yield return WaitActive(30f);
            if (cam == null) cam = Camera.main;
            yield return WaitReal(0.8f);
            B1WriteSnapshot(e, "day01_start");

            // Road pan regression first: x=29..39 at y=44 (6 blocks)
            yield return B1ProbeRoadSpan(29, 44, 6);
            B1WriteSnapshot(e, "day01_after_road");

            // Day 1 sizes: 2x2, 4x4, 6x6; rot 0/1 (budget ~615 after road)
            foreach (string s in new[] { "stall:0", "stall:1", "harbor_hut:0", "garden_cabin:0", "garden_cabin:1", "big_tree:0" })
                yield return B1ProbePlace(s.Split(':')[0], int.Parse(s.Split(':')[1]));

            // Move + demolish timing
            yield return B1ProbeMove();
            yield return B1ProbeDemolish();

            // Day 2: odd/swap footprints (bench 2x1, stone_house 4x6) + 2x2 / 4x4 / 6x6
            yield return B1ProbeWaitDay(gm, 2, 200f);
            if (e.day >= 2)
            {
                foreach (string s in new[] { "bench:0", "bench:1", "flowerbed:0", "flowerbed:1", "well:0", "well:1",
                                             "farm:0", "farm:1", "orchard:0", "orchard:1", "stone_house:0", "stone_house:1" })
                    yield return B1ProbePlace(s.Split(':')[0], int.Parse(s.Split(':')[1]));
            }
            // Day 3: lamp 1x1
            yield return B1ProbeWaitDay(gm, 3, 200f);
            if (e.day >= 3)
            {
                foreach (string s in new[] { "lamp:0", "lamp:1" })
                    yield return B1ProbePlace(s.Split(':')[0], int.Parse(s.Split(':')[1]));
            }
            yield return F9CropSwitch();
            B1WriteSnapshot(e, "final");
            B1WriteLogs();
            var report = new Dictionary<string, object>
            {
                ["scenario"] = "r1222b1_probe", ["day"] = e.day, ["t"] = e.t, ["funds"] = e.funds,
                ["buildings"] = e.buildings.Count, ["actions"] = b1ActionLog.Count, ["ui_ops"] = b1UiOps.Count,
                ["checks_pass"] = pass, ["checks_fail"] = fail,
            };
            try { File.WriteAllText(Path.Combine(outDir, "r1222b1_probe_report.json"), ER3Json.Write(report, true), new UTF8Encoding(false)); } catch { }
            Debug.Log("[R1222B1] probe done day=" + e.day + " buildings=" + e.buildings.Count + " ops=" + b1UiOps.Count + " pass=" + pass + " fail=" + fail);
        }
    }
}
