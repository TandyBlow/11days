using System;
using System.Collections.Generic;

namespace EconomyR3
{
    public class ER3QuestDef
    {
        public string id, name, desc, reward;
        public Dictionary<string, double> need = new Dictionary<string, double>();
        public List<string> needKeys = new List<string>();
    }

    public class ER3UnlockReq
    {
        public int level = 1;
        public List<string> quests = new List<string>();
    }

    // R12.4 town progression: cumulative XP levels + permanent quest accounting gate regular buildings.
    public class ER3ProgressionConfig
    {
        public const int NeededKeys = 4; // connected_residences, rent_collects, shop_batches, harvests
        public string schema = "", version = "";
        public double[] levels = { 0, 10, 25, 45, 70, 100 };
        public double xp_build_complete = 5, xp_farm_harvest = 5;
        public double decor_per = 0.01, decor_cap = 0.03;
        public int decor_dist_min = 1, decor_dist_max = 2;
        public List<ER3QuestDef> quests = new List<ER3QuestDef>();
        public Dictionary<string, ER3UnlockReq> unlocks = new Dictionary<string, ER3UnlockReq>();

        public static ER3ProgressionConfig FromJson(Dictionary<string, object> root)
        {
            var c = new ER3ProgressionConfig();
            if (root == null) return c;
            c.schema = J.Str(root, "schema", "");
            c.version = J.Str(root, "version", "");
            var lv = J.Arr(root, "levels");
            if (lv != null && lv.Count > 0)
            {
                c.levels = new double[lv.Count];
                for (int i = 0; i < lv.Count; i++) c.levels[i] = J.Num(lv[i]);
            }
            var xp = J.Obj(root, "xp");
            if (xp != null)
            {
                c.xp_build_complete = J.Num(xp, "build_complete", c.xp_build_complete);
                c.xp_farm_harvest = J.Num(xp, "farm_harvest", c.xp_farm_harvest);
            }
            var dec = J.Obj(root, "decoration");
            if (dec != null)
            {
                c.decor_per = J.Num(dec, "per", c.decor_per);
                c.decor_cap = J.Num(dec, "cap", c.decor_cap);
                c.decor_dist_min = J.Int(dec, "dist_min", c.decor_dist_min);
                c.decor_dist_max = J.Int(dec, "dist_max", c.decor_dist_max);
            }
            var qs = J.Arr(root, "quests");
            if (qs != null)
            {
                foreach (var o in qs)
                {
                    var d = J.Obj(o);
                    if (d == null) continue;
                    var q = new ER3QuestDef
                    {
                        id = J.Str(d, "id"), name = J.Str(d, "name", J.Str(d, "id")),
                        desc = J.Str(d, "desc", ""), reward = J.Str(d, "reward", ""),
                    };
                    var need = J.Obj(d, "need");
                    if (need != null)
                    {
                        foreach (var kv in need)
                        {
                            q.need[kv.Key] = J.Num(kv.Value);
                            q.needKeys.Add(kv.Key);
                        }
                    }
                    c.quests.Add(q);
                }
            }
            var un = J.Obj(root, "unlocks");
            if (un != null)
            {
                foreach (var kv in un)
                {
                    var d = J.Obj(kv.Value);
                    var r = new ER3UnlockReq { level = J.Int(d, "level", 1) };
                    var l = J.Arr(d, "quests");
                    if (l != null) foreach (var q in l) if (q is string s) r.quests.Add(s);
                    c.unlocks[kv.Key] = r;
                }
            }
            return c;
        }

        public List<string> Validate(ER3Config cfg)
        {
            var errs = new List<string>();
            if (levels.Length < 2) errs.Add("progression: levels too short");
            for (int i = 1; i < levels.Length; i++)
                if (levels[i] <= levels[i - 1]) errs.Add("progression: levels must be strictly increasing");
            if (levels.Length > 0 && Math.Abs(levels[0]) > 1e-9) errs.Add("progression: level 1 threshold must be 0");
            var ids = new HashSet<string>();
            foreach (var q in quests)
            {
                if (string.IsNullOrEmpty(q.id)) errs.Add("progression: quest id missing");
                else if (!ids.Add(q.id)) errs.Add("progression: duplicate quest " + q.id);
                if (q.need.Count == 0) errs.Add("progression: quest " + q.id + " has no need");
                foreach (var k in q.needKeys)
                {
                    if (k != "connected_residences" && k != "rent_collects" && k != "shop_batches" && k != "harvests")
                        errs.Add("progression: unknown need " + k + " on " + q.id);
                }
            }
            if (cfg != null)
            {
                foreach (var b in cfg.buildings)
                {
                    if (b == null || b.gift) continue;
                    if (!unlocks.ContainsKey(b.id)) errs.Add("progression: missing unlock for " + b.id);
                }
                foreach (var b in cfg.decorations)
                {
                    if (b == null || b.gift) continue;
                    if (!unlocks.ContainsKey(b.id)) errs.Add("progression: missing unlock for " + b.id);
                }
            }
            var idsAll = new HashSet<string>();
            if (cfg != null) { foreach (var b in cfg.buildings) if (b != null) idsAll.Add(b.id); foreach (var b in cfg.decorations) if (b != null) idsAll.Add(b.id); }
            foreach (var kv in unlocks)
            {
                if (kv.Value.level < 1 || kv.Value.level > levels.Length) errs.Add("progression: bad level for " + kv.Key);
                foreach (var q in kv.Value.quests)
                    if (!ids.Contains(q)) errs.Add("progression: unknown quest " + q + " for " + kv.Key);
                if (idsAll.Count > 0 && !idsAll.Contains(kv.Key)) errs.Add("progression: unlock for unknown id " + kv.Key);
            }
            // Dependencies: no unlock may require a quest whose need cannot be met with the base set;
            // quest order is fixed and counters only grow, so cycles are impossible by construction.
            return errs;
        }

        public ER3QuestDef Quest(string id)
        {
            foreach (var q in quests) if (q.id == id) return q;
            return null;
        }

        public ER3UnlockReq UnlockFor(string bid)
        {
            if (string.IsNullOrEmpty(bid)) return null;
            ER3UnlockReq r;
            if (unlocks.TryGetValue(bid, out r)) return r;
            string baseId;
            if (R6SkinCatalog.TryBaseId(bid, out baseId) && unlocks.TryGetValue(baseId, out r)) return r;
            return null;
        }
    }

    // Entity drop: funds / goods / xp moved from a source into a claimable pending state.
    public class ER3Drop
    {
        public int id;
        public string res;      // funds | goods | xp
        public double amount;
        public int srcUid;
        public string srcBid;
        public string src;      // residence | shop | harvest | build
        public string quest;    // associated quest id
        public int x, y;        // source anchor cell at creation
        public int day, t;
        public bool isTrue;
        public int state;       // 0 pending, 1 flying(claimed), 2 credited (removed)

        public ER3Drop Clone()
        {
            return new ER3Drop
            {
                id = id, res = res, amount = amount, srcUid = srcUid, srcBid = srcBid, src = src,
                quest = quest, x = x, y = y, day = day, t = t, isTrue = isTrue, state = state,
            };
        }
    }

    public partial class ER3Engine
    {
        public double xp;
        public HashSet<string> quests_done = new HashSet<string>();
        public Dictionary<string, int> quest_done_day = new Dictionary<string, int>();
        public int rent_collects, shop_batches, harvests;
        public HashSet<int> xp_awarded_uids = new HashSet<int>();
        public HashSet<string> completed_plots = new HashSet<string>();
        public HashSet<string> legacy_unlocked = new HashSet<string>();
        public bool progression_legacy_migrated;
        public List<ER3Drop> pending_drops = new List<ER3Drop>();
        public int next_drop_id = 1;
        public int progression_version;
        public int last_quest_completed_version;
        public string last_quest_completed_id;
        // 运行期证据日志（不存档）：掉落生成/入账、任务、升级、新解锁。
        public readonly List<Dictionary<string, object>> r124_events = new List<Dictionary<string, object>>();
        private HashSet<string> r124_seen_unlocked;

        private Dictionary<string, object> R124Event(string kind, ER3Drop d = null, string id = "", double value = 0)
        {
            var ev = new Dictionary<string, object> { ["kind"] = kind, ["day"] = day, ["t"] = t, ["real"] = UnityEngine.Time.unscaledTimeAsDouble };
            if (d != null)
            {
                ev["res"] = d.res; ev["amount"] = d.amount; ev["src"] = d.src; ev["src_bid"] = d.srcBid;
                ev["uid"] = d.srcUid; ev["drop_id"] = d.id; ev["quest"] = d.quest;
            }
            if (!string.IsNullOrEmpty(id)) ev["id"] = id;
            if (value != 0) ev["value"] = value;
            r124_events.Add(ev);
            return ev;
        }

        private void R124RecordUnlocks()
        {
            if (config == null) return;
            if (r124_seen_unlocked == null)
            {
                r124_seen_unlocked = new HashSet<string>();
                foreach (var d in config.buildings) if (d != null && !d.gift && Unlocked(d.id)) r124_seen_unlocked.Add(d.id);
                foreach (var d in config.decorations) if (d != null && !d.gift && Unlocked(d.id)) r124_seen_unlocked.Add(d.id);
                return;
            }
            bool changed = false;
            foreach (var d in config.buildings)
            {
                if (d == null || d.gift || r124_seen_unlocked.Contains(d.id) || !Unlocked(d.id)) continue;
                r124_seen_unlocked.Add(d.id);
                R124Event("unlock", null, d.id);
                changed = true;
            }
            foreach (var d in config.decorations)
            {
                if (d == null || d.gift || r124_seen_unlocked.Contains(d.id) || !Unlocked(d.id)) continue;
                r124_seen_unlocked.Add(d.id);
                R124Event("unlock", null, d.id);
                changed = true;
            }
            if (changed) progression_version++;
        }

        public ER3ProgressionConfig Prog => config != null ? config.prog : null;

        public int MaxLevel => Prog != null ? Prog.levels.Length : 1;

        public int Level => LevelForXp(xp);

        public int LevelForXp(double value)
        {
            var p = Prog;
            if (p == null || p.levels.Length == 0) return 1;
            int lv = 1;
            for (int i = 1; i < p.levels.Length; i++)
            {
                if (value + 1e-9 >= p.levels[i]) lv = i + 1;
                else break;
            }
            return lv;
        }

        public double XpForLevel(int lvl)
        {
            var p = Prog;
            if (p == null || p.levels.Length == 0) return 0;
            int i = Math.Max(0, Math.Min(p.levels.Length - 1, lvl - 1));
            return p.levels[i];
        }

        private bool ProgressionUnlocked(string bid)
        {
            if (legacy_unlocked.Contains(bid)) return true;
            var req = Prog != null ? Prog.UnlockFor(bid) : null;
            if (req == null) return true; // no progression config entry: not gated here
            if (Level < req.level) return false;
            foreach (var q in req.quests) if (!quests_done.Contains(q)) return false;
            return true;
        }

        public bool QuestDone(string qid) => quests_done.Contains(qid);

        public int ConnectedResidences() { EnsureComputed(); return ConnectedResidenceCount(); }

        private int ConnectedResidenceCount()
        {
            int n = 0;
            foreach (var b in buildings)
                if (b.state == 1 && b.d.cat == "residence" && b.accessible) n++;
            return n;
        }

        private double NeedValue(string key, int connected)
        {
            switch (key)
            {
                case "connected_residences": return connected;
                case "rent_collects": return rent_collects;
                case "shop_batches": return shop_batches;
                case "harvests": return harvests;
                default: return 0;
            }
        }

        // Evaluates permanent quest accounting; call after actions and ticks.
        public void UpdateProgression()
        {
            if (Prog == null) return;
            if (dirty) EnsureComputed();
            int connected = ConnectedResidenceCount();
            foreach (var q in Prog.quests)
            {
                if (quests_done.Contains(q.id)) continue;
                bool ok = q.need.Count > 0;
                foreach (var kv in q.need)
                {
                    if (NeedValue(kv.Key, connected) + 1e-9 < kv.Value) { ok = false; break; }
                }
                if (!ok) continue;
                quests_done.Add(q.id);
                quest_done_day[q.id] = day;
                last_quest_completed_id = q.id;
                last_quest_completed_version = ++progression_version;
                R124Event("quest", null, q.id);
            }
            R124RecordUnlocks();
        }

        public Dictionary<string, double> QuestProgress(ER3QuestDef q)
        {
            var d = new Dictionary<string, double>();
            if (q == null) return d;
            int connected = ConnectedResidenceCount();
            foreach (var kv in q.need)
                d[kv.Key] = Math.Min(NeedValue(kv.Key, connected), kv.Value);
            return d;
        }

        public string NeedLabel(string key)
        {
            switch (key)
            {
                case "connected_residences": return "通路住宅";
                case "rent_collects": return "累计收租";
                case "shop_batches": return "售罄领款";
                case "harvests": return "累计收获";
                default: return key;
            }
        }

        public string QuestProgressText(string qid)
        {
            var q = Prog != null ? Prog.Quest(qid) : null;
            if (q == null) return "";
            int connected = ConnectedResidenceCount();
            var parts = new List<string>();
            foreach (var kv in q.need)
                parts.Add(NeedLabel(kv.Key) + " " + FmtNum(Math.Min(NeedValue(kv.Key, connected), kv.Value)) + "/" + FmtNum(kv.Value));
            return string.Join(" · ", parts.ToArray());
        }

        static string FmtNum(double v)
        {
            if (Math.Abs(v - Math.Round(v)) < 1e-6) return ((int)Math.Round(v)).ToString();
            return v.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
        }

        public string LockReason(ER3BuildingDef d)
        {
            if (d == null) return "未知建筑";
            if (d.gift) return "赠送，不可建造";
            if (d.ng_only && !ng) return "尚未解锁";
            if (Prog == null) return Unlocked(d.id) ? null : "第 " + d.day + " 日解锁";
            if (Unlocked(d.id)) return null;
            int connected = ConnectedResidenceCount();
            var parts = new List<string>();
            var req = Prog.UnlockFor(d.id);
            if (req != null)
            {
                if (Level < req.level)
                {
                    double needXp = XpForLevel(req.level);
                    parts.Add("需 Lv" + req.level + "（当前 Lv" + Level + "，经验 " + FmtNum(xp) + "/" + FmtNum(needXp) + "）");
                }
                foreach (var qid in req.quests)
                {
                    if (quests_done.Contains(qid)) continue;
                    var q = Prog.Quest(qid);
                    string qn = q != null ? q.name : qid;
                    parts.Add("任务「" + qn + "」未完成（" + QuestProgressText(qid) + "）");
                }
            }
            return "未解锁：" + string.Join(" · ", parts.ToArray());
        }

        public string RequirementText(string bid)
        {
            if (Prog == null) return "";
            var req = Prog.UnlockFor(bid);
            if (req == null) return "";
            var parts = new List<string>();
            if (req.level > 1) parts.Add("Lv" + req.level);
            else parts.Add("Lv1");
            foreach (var qid in req.quests)
            {
                var q = Prog.Quest(qid);
                parts.Add("「" + (q != null ? q.name : qid) + "」");
            }
            return string.Join(" + ", parts.ToArray());
        }

        // Full quest view for UI/tests.
        public List<Dictionary<string, object>> ProgressionSummary()
        {
            UpdateProgression();
            var list = new List<Dictionary<string, object>>();
            if (Prog == null) return list;
            int connected = ConnectedResidenceCount();
            foreach (var q in Prog.quests)
            {
                var need = new List<object>();
                foreach (var kv in q.need)
                    need.Add(new Dictionary<string, object>
                    {
                        ["key"] = kv.Key, ["label"] = NeedLabel(kv.Key),
                        ["have"] = Math.Min(NeedValue(kv.Key, connected), kv.Value), ["need"] = kv.Value,
                    });
                var rewards = new List<object>();
                foreach (var kv in Prog.unlocks)
                    if (kv.Value.quests.Contains(q.id)) rewards.Add(kv.Key);
                list.Add(new Dictionary<string, object>
                {
                    ["id"] = q.id, ["name"] = q.name, ["desc"] = q.desc, ["reward"] = q.reward,
                    ["done"] = quests_done.Contains(q.id), ["progress_text"] = QuestProgressText(q.id),
                    ["need"] = need, ["unlock_ids"] = rewards,
                });
            }
            return list;
        }

        // ---------- drops ----------

        public double PendingAmount(string res)
        {
            double s = 0.0;
            for (int i = 0; i < pending_drops.Count; i++)
                if (pending_drops[i].res == res) s += pending_drops[i].amount;
            return s;
        }

        public int PendingDropCount => pending_drops.Count;
        public bool HasPendingDrops => pending_drops.Count > 0;

        public ER3Drop FindDrop(int id)
        {
            for (int i = 0; i < pending_drops.Count; i++)
                if (pending_drops[i].id == id) return pending_drops[i];
            return null;
        }

        public ER3Drop CreateDrop(string res, double amount, int srcUid, string srcBid, string src, string quest, int x, int y, bool isTrue = false)
        {
            if (amount <= 0.0) return null;
            var d = new ER3Drop
            {
                id = next_drop_id++, res = res, amount = amount, srcUid = srcUid, srcBid = srcBid,
                src = src, quest = quest, x = x, y = y, day = day, t = t, isTrue = isTrue, state = 0,
            };
            pending_drops.Add(d);
            R124Event("create", d);
            return d;
        }

        // Pending -> flying. Repeated clicks or unknown ids return null.
        public ER3Drop ClaimDrop(int id)
        {
            var d = FindDrop(id);
            if (d == null || d.state != 0) return null;
            d.state = 1;
            return d;
        }

        // Flying -> credited. Adds the resource once and removes the drop.
        public ER3Drop CreditDrop(int id)
        {
            int idx = -1;
            for (int i = 0; i < pending_drops.Count; i++)
                if (pending_drops[i].id == id) { idx = i; break; }
            if (idx < 0) return null;
            var d = pending_drops[idx];
            if (d.state != 1) return null;
            pending_drops.RemoveAt(idx);
            d.state = 2;
            int lv0 = Level;
            ApplyDrop(d);
            var cev = R124Event("credit", d);
            cev["funds"] = funds; cev["stock"] = stock; cev["xp"] = xp; cev["level"] = Level;
            if (Level != lv0) R124Event("level_up", null, "", Level);
            UpdateProgression();
            return d;
        }

        public bool ReleaseClaim(int id)
        {
            var d = FindDrop(id);
            if (d == null || d.state != 1) return false;
            d.state = 0;
            return true;
        }

        // Stabilizes clicked transactions before day settlement: flying drops are credited (never lost).
        public void StabilizeDropsBeforeDayEnd()
        {
            for (int i = pending_drops.Count - 1; i >= 0; i--)
            {
                var d = pending_drops[i];
                if (d.state != 1) continue;
                pending_drops.RemoveAt(i);
                d.state = 2;
                ApplyDrop(d);
            }
            UpdateProgression();
        }

        public void ResetDropClaims()
        {
            for (int i = 0; i < pending_drops.Count; i++)
                if (pending_drops[i].state == 1) pending_drops[i].state = 0;
        }

        // 终局结算：未领掉落直接入账，不遗留到第十日战斗。
        public void CreditAllPendingDrops()
        {
            for (int i = pending_drops.Count - 1; i >= 0; i--)
            {
                var d = pending_drops[i];
                pending_drops.RemoveAt(i);
                d.state = 2;
                ApplyDrop(d);
            }
            UpdateProgression();
        }

        private void ApplyDrop(ER3Drop d)
        {
            if (d.res == "funds")
            {
                funds += d.amount;
                if (ledger != null) LedgerAdd("credit", d.amount, 0, d.srcBid);
            }
            else if (d.res == "goods")
            {
                stock += d.amount;
            }
            else if (d.res == "xp")
            {
                xp += d.amount;
            }
        }

        // Creates an income drop and books the revenue as recognized (pending funds on the RHS).
        private ER3Drop CreateIncomeDrop(ER3Building b, double amt)
        {
            if (b == null || amt <= 0.0) return null;
            bool shop = b.d.cat == "commerce";
            string src = shop ? "shop" : "residence";
            string quest = shop ? "open_shop" : "neighbors";
            if (shop)
            {
                flow["income_shop"] += amt;
                DsAdd("gross_shop", amt);
                DsMapAdd("income_by_type", b.bid, amt);
            }
            else
            {
                flow["income_res"] += amt;
                DsAdd("gross_res", amt);
                DsMapAdd("income_by_type", b.bid, amt);
            }
            b.income_total += amt;
            b.day_income += amt;
            return CreateDrop("funds", amt, b.uid, b.bid, src, quest, b.x, b.y, b.is_true);
        }

        // +XP on first completion of a non-road, non-decoration building on a plot.
        public void OnBuildingCompleted(ER3Building b)
        {
            if (b == null || b.is_road || b.is_gift || b.d == null) return;
            if (b.d.cat == "road" || b.d.cat == "scenery") return;
            var prog = Prog;
            if (prog == null) return;
            string plot = b.bid + "@" + b.x + "," + b.y;
            if (xp_awarded_uids.Contains(b.uid) || completed_plots.Contains(plot)) return;
            xp_awarded_uids.Add(b.uid);
            completed_plots.Add(plot);
            CreateDrop("xp", prog.xp_build_complete, b.uid, b.bid, "build", "settle", b.x, b.y, b.is_true);
        }

        // Compatibility grant for saves without history fields: old-day catalog + existing buildings.
        public void MigrateLegacyProgression()
        {
            var prog = Prog;
            legacy_unlocked.Clear();
            if (prog == null) return;
            foreach (var d in config.buildings)
            {
                if (d == null || d.gift) continue;
                if (d.ng_only && !ng) continue;
                if (d.day <= day) legacy_unlocked.Add(d.id);
            }
            foreach (var d in config.decorations)
            {
                if (d == null || d.gift) continue;
                if (d.day <= day) legacy_unlocked.Add(d.id);
            }
            foreach (var b in buildings)
            {
                if (b == null || b.is_road || b.is_gift || b.d.cat == "scenery") continue;
                legacy_unlocked.Add(b.bid);
                if (b.state == 1 && xp_awarded_uids.Add(b.uid))
                {
                    completed_plots.Add(b.bid + "@" + b.x + "," + b.y);
                    xp += prog.xp_build_complete;
                }
            }
            progression_legacy_migrated = true;
            r124_seen_unlocked = null;
            progression_version++;
            UpdateProgression();
        }

        public Dictionary<string, object> ExportProgressionState()
        {
            var qd = new List<string>(quests_done); qd.Sort(StringComparer.Ordinal);
            var plots = new List<string>(completed_plots); plots.Sort(StringComparer.Ordinal);
            var leg = new List<string>(legacy_unlocked); leg.Sort(StringComparer.Ordinal);
            var uids = new List<int>(xp_awarded_uids); uids.Sort();
            var days = new Dictionary<string, object>();
            foreach (var kv in quest_done_day) days[kv.Key] = kv.Value;
            return new Dictionary<string, object>
            {
                ["xp"] = xp, ["level"] = Level,
                ["quests_done"] = ToObjList(qd), ["quest_days"] = days,
                ["rent_collects"] = rent_collects, ["shop_batches"] = shop_batches, ["harvests"] = harvests,
                ["xp_awarded_uids"] = ToObjList(uids), ["completed_plots"] = ToObjList(plots),
                ["legacy_unlocked"] = ToObjList(leg), ["legacy_migrated"] = progression_legacy_migrated,
            };
        }

        static List<object> ToObjList(IEnumerable<string> src)
        {
            var l = new List<object>();
            foreach (var s in src) l.Add(s);
            return l;
        }

        static List<object> ToObjList(IEnumerable<int> src)
        {
            var l = new List<object>();
            foreach (var v in src) l.Add(v);
            return l;
        }

        public List<object> ExportDrops()
        {
            var l = new List<object>();
            foreach (var d in pending_drops)
            {
                l.Add(new Dictionary<string, object>
                {
                    ["id"] = d.id, ["res"] = d.res, ["amount"] = d.amount, ["src_uid"] = d.srcUid,
                    ["src_bid"] = d.srcBid, ["src"] = d.src, ["quest"] = d.quest,
                    ["x"] = d.x, ["y"] = d.y, ["day"] = d.day, ["t"] = d.t, ["is_true"] = d.isTrue,
                });
            }
            return l;
        }

        public void RestoreProgressionState(Dictionary<string, object> p)
        {
            xp = J.Num(p, "xp");
            quests_done = new HashSet<string>(SortedStrings(p.ContainsKey("quests_done") ? p["quests_done"] : null));
            quest_done_day = new Dictionary<string, int>();
            var days = J.Obj(p, "quest_days");
            if (days != null) foreach (var kv in days) quest_done_day[kv.Key] = (int)Math.Round(J.Num(kv.Value));
            rent_collects = J.Int(p, "rent_collects");
            shop_batches = J.Int(p, "shop_batches");
            harvests = J.Int(p, "harvests");
            xp_awarded_uids = new HashSet<int>();
            var uids = J.Arr(p, "xp_awarded_uids");
            if (uids != null) foreach (var o in uids) xp_awarded_uids.Add((int)Math.Round(J.Num(o)));
            completed_plots = new HashSet<string>(SortedStrings(p.ContainsKey("completed_plots") ? p["completed_plots"] : null));
            legacy_unlocked = new HashSet<string>(SortedStrings(p.ContainsKey("legacy_unlocked") ? p["legacy_unlocked"] : null));
            progression_legacy_migrated = J.Bool(p, "legacy_migrated");
            r124_seen_unlocked = null;
            progression_version++;
        }

        public void RestoreDrops(object dropsObj, int nextId)
        {
            pending_drops = new List<ER3Drop>();
            var arr = J.Arr(dropsObj);
            if (arr != null)
            {
                foreach (var o in arr)
                {
                    var d = J.Obj(o);
                    if (d == null) continue;
                    pending_drops.Add(new ER3Drop
                    {
                        id = J.Int(d, "id"), res = J.Str(d, "res"), amount = J.Num(d, "amount"),
                        srcUid = J.Int(d, "src_uid"), srcBid = J.Str(d, "src_bid"), src = J.Str(d, "src"),
                        quest = J.Str(d, "quest"), x = J.Int(d, "x"), y = J.Int(d, "y"),
                        day = J.Int(d, "day"), t = J.Int(d, "t"), isTrue = J.Bool(d, "is_true"), state = 0,
                    });
                }
            }
            next_drop_id = Math.Max(nextId, 1);
            foreach (var d in pending_drops) if (d.id >= next_drop_id) next_drop_id = d.id + 1;
        }

        static List<string> SortedStrings(object o)
        {
            var r = new List<string>();
            if (o is List<string> ls) r.AddRange(ls);
            else
            {
                var a = o as List<object>;
                if (a != null) foreach (var x in a) { var s = x as string; if (s != null) r.Add(s); }
            }
            r.Sort(StringComparer.Ordinal);
            return r;
        }
    }
}
