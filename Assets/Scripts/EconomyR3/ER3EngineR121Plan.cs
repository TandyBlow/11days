using System;
using System.Collections.Generic;

namespace EconomyR3
{
    public class ER3PlanMove
    {
        public int uid, x, y, rot;
        public ER3PlanMove Clone() { return new ER3PlanMove { uid = uid, x = x, y = y, rot = rot }; }
    }

    public class ER3PlanAction
    {
        public string kind = "move";
        public List<ER3PlanMove> moves = new List<ER3PlanMove>();
    }

    // R12.1.1 draft: edits live only here until Commit; engine state stays frozen.
    public class ER3PlanDraft
    {
        public ER3Engine engine;
        public readonly List<ER3PlanAction> actions = new List<ER3PlanAction>();
        readonly Dictionary<int, ER3PlanMove> current = new Dictionary<int, ER3PlanMove>();

        public ER3PlanDraft(ER3Engine engine) { this.engine = engine; }

        public int ActionCount { get { return actions.Count; } }
        public bool HasActions { get { return actions.Count > 0; } }

        public bool TryPosOf(int uid, out ER3PlanMove pos)
        {
            if (current.TryGetValue(uid, out var p)) { pos = p.Clone(); return true; }
            if (engine != null && engine.by_uid.TryGetValue(uid, out var b))
            {
                pos = new ER3PlanMove { uid = uid, x = b.x, y = b.y, rot = b.rot };
                return true;
            }
            pos = null;
            return false;
        }

        public Dictionary<int, ER3PlanMove> SnapshotPositions()
        {
            var d = new Dictionary<int, ER3PlanMove>();
            foreach (var kv in current) d[kv.Key] = kv.Value.Clone();
            return d;
        }

        public bool AddMove(int uid, int x, int y, int rot = -1)
        {
            if (engine == null || !engine.by_uid.TryGetValue(uid, out var b) || b.is_gift) return false;
            int r = rot >= 0 ? (rot & 1) : b.rot;
            var m = new ER3PlanMove { uid = uid, x = x, y = y, rot = r };
            var act = new ER3PlanAction { kind = "move" };
            act.moves.Add(m);
            actions.Add(act);
            current[uid] = m;
            return true;
        }

        public bool AddSwap(int uidA, int uidB)
        {
            if (engine == null || uidA == uidB) return false;
            if (!engine.by_uid.TryGetValue(uidA, out var a) || !engine.by_uid.TryGetValue(uidB, out var c)) return false;
            if (a.is_gift || c.is_gift) return false;
            ER3PlanMove pa = new ER3PlanMove { uid = uidA, x = a.x, y = a.y, rot = a.rot };
            ER3PlanMove pb = new ER3PlanMove { uid = uidB, x = c.x, y = c.y, rot = c.rot };
            current.TryGetValue(uidA, out var ca);
            current.TryGetValue(uidB, out var cb);
            if (ca != null) pa = ca;
            if (cb != null) pb = cb;
            // Swap positions only; each building keeps its own orientation.
            var ma = new ER3PlanMove { uid = uidA, x = pb.x, y = pb.y, rot = pa.rot };
            var mb = new ER3PlanMove { uid = uidB, x = pa.x, y = pa.y, rot = pb.rot };
            var act = new ER3PlanAction { kind = "swap" };
            act.moves.Add(ma);
            act.moves.Add(mb);
            actions.Add(act);
            current[uidA] = ma;
            current[uidB] = mb;
            return true;
        }

        public int AddBatch(IList<int> uids, int dx, int dy)
        {
            if (engine == null || uids == null || (dx == 0 && dy == 0)) return 0;
            var seen = new HashSet<int>();
            var act = new ER3PlanAction { kind = "batch" };
            foreach (int uid in uids)
            {
                if (!seen.Add(uid)) continue;
                if (!engine.by_uid.TryGetValue(uid, out var b) || b.is_gift) continue;
                ER3PlanMove cur = null;
                current.TryGetValue(uid, out cur);
                int bx = cur != null ? cur.x : b.x, by = cur != null ? cur.y : b.y, br = cur != null ? cur.rot : b.rot;
                act.moves.Add(new ER3PlanMove { uid = uid, x = bx + dx, y = by + dy, rot = br });
            }
            if (act.moves.Count == 0) return 0;
            actions.Add(act);
            foreach (var m in act.moves) current[m.uid] = m;
            return act.moves.Count;
        }

        public bool Undo()
        {
            if (actions.Count == 0) return false;
            actions.RemoveAt(actions.Count - 1);
            Rebuild();
            return true;
        }

        public void Cancel()
        {
            actions.Clear();
            current.Clear();
        }

        public List<ER3PlanMove> ChangedMoves()
        {
            var list = new List<ER3PlanMove>();
            if (engine == null) return list;
            foreach (var kv in current)
            {
                if (!engine.by_uid.TryGetValue(kv.Key, out var b)) continue;
                var p = kv.Value;
                int r = p.rot & 1;
                if (b.x == p.x && b.y == p.y && b.rot == r) continue;
                list.Add(new ER3PlanMove { uid = p.uid, x = p.x, y = p.y, rot = r });
            }
            list.Sort((a, c) => a.uid.CompareTo(c.uid));
            return list;
        }

        void Rebuild()
        {
            current.Clear();
            foreach (var act in actions)
                foreach (var m in act.moves)
                    current[m.uid] = new ER3PlanMove { uid = m.uid, x = m.x, y = m.y, rot = m.rot & 1 };
        }

        // Copy actions into an independent draft (used for transient drag previews).
        public ER3PlanDraft Fork()
        {
            var d = new ER3PlanDraft(engine);
            foreach (var a in actions)
            {
                var na = new ER3PlanAction { kind = a.kind };
                foreach (var m in a.moves) na.moves.Add(m.Clone());
                d.actions.Add(na);
            }
            d.Rebuild();
            return d;
        }

        public Dictionary<string, object> Preview() { return engine != null ? engine.PreviewPlan(this) : null; }
        public Dictionary<string, object> Commit() { return engine != null ? engine.CommitPlan(this) : null; }
    }

    public partial class ER3Engine
    {
        // Terrain/plaza/bounds only; occupancy, unlock and cost are plan-level checks.
        string PlanTerrainReason(string bid, int x, int y, int rot)
        {
            var def = Def(bid);
            if (def == null) return "未知建筑";
            Footprint(def, rot, out int bw, out int bh);
            if (x < 0 || y < 0 || x + bw > w || y + bh > h) return "超出地图范围";
            if (bid != "fountain" && FountainZone.HitsPlaza(x, y, bw, bh)) return FountainZone.DenyReason;
            bool shallowBlocked = false, waterIssue = false;
            int waterN = 0, landN = 0, shallowN = 0;
            for (int yy = y; yy < y + bh; yy++)
                for (int xx = x; xx < x + bw; xx++)
                {
                    byte c = cells[yy * w + xx];
                    if (c == ER3Map.ROCK) return "岩石不可建造";
                    if (bid == "fishery")
                    {
                        if (c == ER3Map.SEA) waterN++;
                        else if (c == ER3Map.SHALLOW) { shallowN++; waterN++; }
                        else landN++;
                    }
                    else if (bid == "road") { if (c != ER3Map.LAND) return "道路只能建在草地"; }
                    else if (def.shallow_ok) { if (c == ER3Map.SEA) waterIssue = true; }
                    else if (c != ER3Map.LAND) { shallowBlocked = true; if (c == ER3Map.SHALLOW) waterIssue = true; }
                }
            if (bid == "fishery" && (waterN == 0 || (landN == 0 && shallowN == 0)))
                return waterN == 0 ? "渔场需要临水" : "渔场需要靠岸（不能全在水里）";
            if (waterIssue) return "深水区不可建造";
            if (shallowBlocked) return "需要平坦草地（浅滩仅高脚屋/渔场可用）";
            return null;
        }

        // Whole-plan check: returns false with first blocking reason; conflicts list every overlap.
        bool PlanValidate(List<ER3PlanMove> changed, out string reason, out double feeTotal, out int freeUsed,
            out List<object> conflicts, out string[] reasons, out double[] fees)
        {
            reason = null; feeTotal = 0; freeUsed = 0; conflicts = new List<object>();
            reasons = new string[changed.Count]; fees = new double[changed.Count];
            if (!R12) { reason = "未启用经营规则"; return false; }
            if (changed.Count == 0) { reason = "没有可确认的调整"; return false; }
            var movedSet = new HashSet<int>();
            foreach (var m in changed) movedSet.Add(m.uid);
            int failIdx = -1;
            for (int i = 0; i < changed.Count; i++)
            {
                var m = changed[i];
                if (!by_uid.TryGetValue(m.uid, out var b)) { reasons[i] = "建筑不存在"; if (failIdx < 0) failIdx = i; continue; }
                if (b.is_gift) { reasons[i] = "不能移动这栋建筑"; if (failIdx < 0) failIdx = i; continue; }
                reasons[i] = PlanTerrainReason(b.bid, m.x, m.y, m.rot);
                if (reasons[i] != null && failIdx < 0) failIdx = i;
            }
            // Occupancy against unmoved buildings and among moved buildings.
            int n = w * h;
            var tmp = new int[n];
            for (int i = 0; i < n; i++) tmp[i] = -1;
            foreach (var b in buildings)
            {
                if (movedSet.Contains(b.uid)) continue;
                for (int yy = b.y; yy < b.y + b.h; yy++)
                {
                    int bas = yy * w;
                    for (int xx = b.x; xx < b.x + b.w; xx++) { int k = bas + xx; if (k >= 0 && k < n) tmp[k] = b.uid; }
                }
            }
            var conflictPairs = new HashSet<string>();
            for (int i = 0; i < changed.Count; i++)
            {
                var m = changed[i];
                if (!by_uid.TryGetValue(m.uid, out var b)) continue;
                Footprint(b.d, m.rot, out int bw, out int bh);
                for (int yy = m.y; yy < m.y + bh; yy++)
                {
                    if (yy < 0 || yy >= h) continue;
                    for (int xx = m.x; xx < m.x + bw; xx++)
                    {
                        if (xx < 0 || xx >= w) continue;
                        int k = yy * w + xx;
                        int other = tmp[k];
                        if (other >= 0 && other != m.uid)
                        {
                            int a = Math.Min(other, m.uid), c = Math.Max(other, m.uid);
                            string key = a + ":" + c;
                            if (conflictPairs.Add(key))
                            {
                                by_uid.TryGetValue(other, out var ob);
                                conflicts.Add(new Dictionary<string, object>
                                {
                                    ["uid_a"] = a, ["uid_b"] = c,
                                    ["name_a"] = ob != null ? ob.d.name : other.ToString(),
                                    ["name_b"] = b.d.name,
                                });
                            }
                            if (reasons[i] == null) reasons[i] = "位置冲突";
                            if (failIdx < 0) failIdx = i;
                        }
                        tmp[k] = m.uid;
                    }
                }
            }
            // Fee by uid order: daily free quota first, then 5% of base cost.
            int freeLeft = Math.Max(0, r12.m4_free_per_day - moves_today);
            for (int i = 0; i < changed.Count; i++)
            {
                var m = changed[i];
                if (!by_uid.TryGetValue(m.uid, out var b)) continue;
                double fee = freeLeft > 0 ? 0.0 : r12.m4_fee * b.d.cost;
                if (freeLeft > 0) { freeLeft--; freeUsed++; }
                fees[i] = fee;
                feeTotal += fee;
            }
            if (failIdx >= 0)
            {
                reason = reasons[failIdx];
                if (conflicts.Count > 0 && reason == "位置冲突") reason = "位置冲突（" + conflicts.Count + " 处）";
                return false;
            }
            if (feeTotal > 0 && funds + EPS < feeTotal)
            {
                reason = "现金不足（搬迁费 " + feeTotal.ToString("0.##") + "）";
                return false;
            }
            return true;
        }

        void PlanApplyRaw(List<ER3PlanMove> changed, bool charge, double[] fees)
        {
            bool roadChanged = false;
            for (int i = 0; i < changed.Count; i++)
            {
                var m = changed[i];
                if (!by_uid.TryGetValue(m.uid, out var b)) continue;
                int newRot = m.rot & 1;
                Footprint(b.d, newRot, out int nw, out int nh);
                if (b.is_road || b.bid == "fountain") roadChanged = true;
                if (b.is_road) UnregisterRoad(b);
                ClearCells(b);
                b.x = m.x; b.y = m.y; b.rot = newRot; b.w = nw; b.h = nh;
                SetCells(b, b.uid);
                if (b.is_road) RegisterRoad(b, b.uid);
                else if (b.d.cat == "commerce")
                {
                    if (b.d.move_no_downtime) b.down_until = -1.0;
                    else b.down_until = Math.Max(b.down_until, t + rules.move_downtime);
                }
                b.moved_at = t;
                EventCount("move");
                if (charge)
                {
                    double fee = fees != null ? fees[i] : 0.0;
                    if (fee > 0)
                    {
                        funds -= fee;
                        DsAdd("spend", fee);
                        DsMapAdd("spend_by_type", "move", fee);
                        LedgerAdd("move", -fee, 0, b.bid);
                        r12_flow["move_fee"] += fee;
                        move_fee_total += fee;
                    }
                    moves_today++;
                    moves_total++;
                    last_move_fee = fee;
                    actions++;
                    DsInc("actions");
                }
            }
            if (roadChanged) BumpRoadVersion();
            dirty = true;
            dirty_routes = true;
        }

        static List<object> PlanDelta(ER3Engine orig, ER3Engine after)
        {
            var affected = new List<object>();
            foreach (var b in after.buildings)
            {
                if (b.state != 1) continue;
                AddDelta(affected, orig, after, b);
            }
            return affected;
        }

        static Dictionary<string, object> PlanTotals(ER3Engine e)
        {
            double inc = 0, output = 0;
            foreach (var b in e.active_res) inc += b.b.income_ps * 60.0;
            foreach (var b in e.active_prod) if (b.b.cycle > 0) output += b.b.yield / b.b.cycle * 60.0;
            foreach (var b in e.active_shop) inc += b.b.sales_ps * b.b.price * 60.0;
            int connected = 0, routesCount = 0;
            foreach (var b in e.buildings)
            {
                if (b.state != 1 || b.is_road) continue;
                if ((b.d.cat == "residence" || b.d.cat == "commerce") && b.accessible) connected++;
            }
            if (e.routes != null) routesCount = e.routes.Count;
            return new Dictionary<string, object>
            {
                ["income_per_min"] = Math.Round(inc, 3), ["output_per_min"] = Math.Round(output, 3),
                ["connected"] = connected, ["routes_count"] = routesCount,
                ["pop"] = e.TotalPop(), ["cap"] = e.cap,
            };
        }

        public Dictionary<string, object> PreviewPlan(ER3PlanDraft draft)
        {
            EnsureComputed();
            var res = new Dictionary<string, object>();
            if (draft == null || draft.engine != this) { res["ok"] = false; res["deny_reason"] = "方案不存在"; return res; }
            var changed = draft.ChangedMoves();
            bool ok = PlanValidate(changed, out string reason, out double feeTotal, out int freeUsed,
                out var conflicts, out var reasons, out var fees);
            res["ok"] = ok;
            res["deny_reason"] = reason;
            res["moved_count"] = changed.Count;
            res["action_count"] = draft.ActionCount;
            res["fee_total"] = Math.Round(feeTotal, 4);
            res["free_moves_used"] = freeUsed;
            res["free_moves_left_after"] = Math.Max(0, r12 != null ? Math.Max(0, r12.m4_free_per_day - moves_today) - freeUsed : 0);
            res["moves_today_after"] = moves_today + changed.Count;
            res["funds_before"] = Math.Round(funds, 2);
            res["funds_after"] = Math.Round(funds - feeTotal, 2);
            res["conflicts"] = conflicts;
            res["conflict_count"] = conflicts.Count;
            var moveRows = new List<object>();
            var uids = new List<object>();
            for (int i = 0; i < changed.Count; i++)
            {
                var m = changed[i];
                by_uid.TryGetValue(m.uid, out var b);
                uids.Add(m.uid);
                if (b == null) continue;
                moveRows.Add(new Dictionary<string, object>
                {
                    ["uid"] = m.uid, ["bid"] = b.bid, ["name"] = b.d.name, ["cat"] = b.d.cat,
                    ["from_x"] = b.x, ["from_y"] = b.y, ["from_rot"] = b.rot,
                    ["to_x"] = m.x, ["to_y"] = m.y, ["to_rot"] = m.rot,
                    ["fee"] = Math.Round(fees[i], 4), ["error"] = reasons[i],
                    ["state"] = b.state, ["is_true"] = b.is_true, ["is_road"] = b.is_road,
                });
            }
            res["moved_uids"] = uids;
            res["moves"] = moveRows;
            if (!ok) return res;

            bool pt = PreviewTimingEnabled;
            long t0 = pt ? PtNow() : 0;
            var clone = CloneLight(false);
            long t1 = pt ? PtNow() : 0;
            if (pt) PtCloneMs += PtMs(t0, t1);
            clone.PlanApplyRaw(changed, false, null);
            long t2 = pt ? PtNow() : 0;
            if (pt) PtMutateMs += PtMs(t1, t2);
            clone.dirty = true; clone.dirty_routes = true;
            PtPhasesOn = pt;
            clone.Recompute();
            PtPhasesOn = false;
            long t3 = pt ? PtNow() : 0;
            double rebate = clone.combo_rebate_total - combo_rebate_total;
            if (rebate < 0) rebate = 0;
            res["combo_rebate_after"] = Math.Round(rebate, 4);
            res["funds_after"] = Math.Round(funds - feeTotal + rebate, 2);
            res["moved_count"] = changed.Count;
            res["affected"] = PlanDelta(this, clone);
            res["status_changes"] = PlanStatusChanges(changed, clone);
            res["combos_new"] = PlanComboDiff(combo_instances, clone.combo_instances, clone);
            res["combos_lost"] = PlanComboDiff(clone.combo_instances, combo_instances, this);
            res["summary_before"] = PlanTotals(this);
            res["summary_after"] = PlanTotals(clone);
            var sb = (Dictionary<string, object>)res["summary_before"];
            var sa = (Dictionary<string, object>)res["summary_after"];
            var delta = new Dictionary<string, object>();
            foreach (var kv in sa)
            {
                double bv = J.Num(sb, kv.Key), av = J.Num(kv.Value);
                delta[kv.Key] = Math.Round(av - bv, 3);
            }
            res["summary_delta"] = delta;
            var newly = new List<object>();
            var lost = new List<object>();
            foreach (var b in clone.buildings)
            {
                if (b.state != 1 || b.is_road) continue;
                by_uid.TryGetValue(b.uid, out var ob);
                if (ob == null) continue;
                if (ob.accessible != b.accessible)
                {
                    var row = new Dictionary<string, object> { ["uid"] = b.uid, ["name"] = b.d.name, ["bid"] = b.bid, ["connected_after"] = b.accessible };
                    if (b.accessible) newly.Add(row); else lost.Add(row);
                }
            }
            res["road_newly_connected"] = newly;
            res["road_disconnected"] = lost;
            if (pt)
            {
                PtFillMs += PtMs(t3, PtNow());
                PtTotalMs += PtMs(t0, PtNow());
                PtSamples++;
            }
            return res;
        }

        List<object> PlanStatusChanges(List<ER3PlanMove> changed, ER3Engine after)
        {
            var l = new List<object>();
            foreach (var m in changed)
            {
                if (!by_uid.TryGetValue(m.uid, out var b) || !after.by_uid.ContainsKey(m.uid)) continue;
                var before = StatusOf(m.uid);
                var aft = after.StatusOf(m.uid);
                if (J.Str(before, "code") == J.Str(aft, "code") && J.Str(before, "detail") == J.Str(aft, "detail")) continue;
                l.Add(new Dictionary<string, object>
                {
                    ["uid"] = m.uid, ["bid"] = b.bid, ["name"] = b.d.name,
                    ["before_code"] = before["code"], ["before_text"] = before["label"], ["before_detail"] = before["detail"],
                    ["after_code"] = aft["code"], ["after_text"] = aft["label"], ["after_detail"] = aft["detail"],
                });
            }
            return l;
        }

        static List<object> PlanComboDiff(List<Dictionary<string, object>> from, List<Dictionary<string, object>> to, ER3Engine owner)
        {
            var fromKeys = new HashSet<string>();
            foreach (var inst in from) fromKeys.Add(inst["combo"] + ":" + string.Join(",", (List<int>)inst["uids"]));
            var l = new List<object>();
            foreach (var inst in to)
            {
                string key = inst["combo"] + ":" + string.Join(",", (List<int>)inst["uids"]);
                if (fromKeys.Contains(key)) continue;
                l.Add(ComboBrief(owner, inst));
            }
            return l;
        }

        public Dictionary<string, object> CommitPlan(ER3PlanDraft draft)
        {
            EnsureComputed();
            var pv = PreviewPlan(draft);
            bool ok = J.Bool(pv, "ok");
            pv["committed"] = false;
            if (!ok) return pv;
            var changed = draft.ChangedMoves();
            bool valid = PlanValidate(changed, out string reason, out double feeTotal, out int freeUsed,
                out var conflicts, out var reasons, out var fees);
            if (!valid)
            {
                pv["ok"] = false; pv["deny_reason"] = reason; pv["conflicts"] = conflicts; pv["conflict_count"] = conflicts.Count;
                return pv;
            }
            int b0 = buildings.Count;
            PlanApplyRaw(changed, true, fees);
            Recompute();
            pv["ok"] = true;
            pv["committed"] = true;
            pv["funds_after"] = Math.Round(funds, 2);
            pv["moves_today_after"] = moves_today;
            pv["free_moves_left_after"] = FreeMovesLeft;
            pv["buildings_after"] = buildings.Count;
            pv["buildings_before"] = b0;
            draft.Cancel();
            return pv;
        }
    }
}
